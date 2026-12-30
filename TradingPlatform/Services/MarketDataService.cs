using System.Collections.Concurrent;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using TradingPlatform.Data;
using TradingPlatform.Hubs;
using TradingPlatform.Models;

namespace TradingPlatform.Services;

/// <summary>Which price sources failed during their last synchronisation.</summary>
public class SourceStatus
{
    private readonly ConcurrentDictionary<string, bool> _down = new();

    public void Set(string source, bool available) => _down[source] = !available;

    public IEnumerable<string> Unavailable => _down.Where(s => s.Value).Select(s => s.Key).Order();
}

public record AssetPrice(int Id, string Symbol, string Name, string Exchange, string Sector,
    decimal? Price, decimal? Variation, decimal? VariationPercent, decimal? Volume, DateTime? CapturedAt, string? Source);

public class MarketDataService(
    IDbContextFactory<ApplicationDbContext> factory,
    BinanceService binance,
    WebScrapingService scraping,
    SourceStatus status,
    IHubContext<MarketHub> hub,
    ILogger<MarketDataService> logger)
{
    public async Task<List<AssetPrice>> GetAssetsAsync()
    {
        await using var db = await factory.CreateDbContextAsync();
        var rows = await db.Assets.Where(a => a.IsActive).OrderBy(a => a.Id)
            .Select(a => new
            {
                Asset = a,
                Last = a.Prices.OrderByDescending(p => p.CapturedAt).ThenByDescending(p => p.Id).FirstOrDefault()
            })
            .ToListAsync();

        return rows.Select(r => new AssetPrice(r.Asset.Id, r.Asset.Symbol, r.Asset.Name, r.Asset.Exchange, r.Asset.Sector,
            r.Last?.Price, r.Last?.Variation, r.Last?.VariationPercent, r.Last?.Volume,
            r.Last is null ? null : DateTime.SpecifyKind(r.Last.CapturedAt, DateTimeKind.Utc), r.Last?.Source)).ToList();
    }

    public async Task SyncBinanceAsync(CancellationToken cancellationToken)
    {
        var assets = await ActiveAssetsAsync(Asset.Binance, cancellationToken);
        var failures = 0;

        foreach (var asset in assets)
        {
            try
            {
                var ticker = await binance.GetTickerAsync(asset.Symbol, cancellationToken);
                await SaveAsync(asset, ticker.Price, ticker.Variation, ticker.VariationPercent, ticker.Volume, "Binance", cancellationToken);
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
            {
                failures++;
                logger.LogWarning("Binance: source indisponible for {Symbol}: {Error}", asset.Symbol, ex.Message);
            }
        }

        status.Set("Binance", assets.Count == 0 || failures < assets.Count);
    }

    public async Task SyncCasablancaAsync(CancellationToken cancellationToken)
    {
        var assets = await ActiveAssetsAsync(Asset.Casablanca, cancellationToken);
        Dictionary<string, Quote> quotes;
        try
        {
            quotes = await scraping.ScrapeCasablancaQuotesAsync(cancellationToken);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            status.Set("Casablanca", false);
            logger.LogWarning("Casablanca: source indisponible: {Error}", ex.Message);
            return;
        }

        var found = 0;
        foreach (var asset in assets)
        {
            if (!quotes.TryGetValue(asset.Name, out var quote))
            {
                logger.LogWarning("Casablanca: no quote for {Name}", asset.Name);
                continue;
            }

            try
            {
                await SaveAsync(asset, quote.Price, quote.Variation, quote.VariationPercent, null, "Casablanca", cancellationToken);
                found++;
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogWarning("Casablanca: price of {Symbol} not saved: {Error}", asset.Symbol, ex.Message);
            }
        }

        status.Set("Casablanca", assets.Count == 0 || found > 0);
    }

    /// <summary>Deletes old prices but always keeps the latest one of each asset.</summary>
    public async Task<int> PurgeAsync(int retentionDays, CancellationToken cancellationToken)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var limit = DateTime.UtcNow.AddDays(-retentionDays);
        return await db.MarketPrices
            .Where(p => p.CapturedAt < limit
                && db.MarketPrices.Any(n => n.AssetId == p.AssetId && n.CapturedAt > p.CapturedAt))
            .ExecuteDeleteAsync(cancellationToken);
    }

    private async Task<List<Asset>> ActiveAssetsAsync(string exchange, CancellationToken cancellationToken)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        return await db.Assets.Where(a => a.IsActive && a.Exchange == exchange).ToListAsync(cancellationToken);
    }

    private async Task SaveAsync(Asset asset, decimal price, decimal variation, decimal percent, decimal? volume,
        string source, CancellationToken cancellationToken)
    {
        var record = new MarketPrice
        {
            AssetId = asset.Id,
            Price = price,
            Variation = variation,
            VariationPercent = percent,
            Volume = volume,
            CapturedAt = DateTime.UtcNow,
            Source = source
        };
        await using (var db = await factory.CreateDbContextAsync(cancellationToken))
        {
            db.MarketPrices.Add(record);
            await db.SaveChangesAsync(cancellationToken);
        }

        await hub.Clients.All.SendAsync("PriceUpdated", new
        {
            assetId = asset.Id,
            symbol = asset.Symbol,
            price = record.Price,
            variation = record.Variation,
            variationPercent = record.VariationPercent,
            capturedAt = record.CapturedAt,
            source
        }, cancellationToken);
    }
}
