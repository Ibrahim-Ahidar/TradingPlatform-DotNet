using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using TradingPlatform.Data;
using TradingPlatform.Hubs;
using TradingPlatform.Models;

namespace TradingPlatform.Services;

/// <summary>Row returned by dbo.usp_AfficherOrdresUtilisateur.</summary>
public record OrderHistoryRow(int Id, string Symbol, string Type, decimal Quantity, decimal? LimitPrice, decimal? Price, decimal? Total, string Status, DateTime CreatedAt);

/// <summary>Row returned by dbo.usp_ObtenirPortefeuille.</summary>
public record PositionRow(int AssetId, string Symbol, string Name, string Exchange, decimal Quantity, decimal AveragePrice, decimal? LastPrice);

public record OrderRow(int Id, string Symbol, OrderSide Type, decimal Quantity, decimal? LimitPrice, decimal? Price, decimal? Total, OrderStatus Status, DateTime CreatedAt);

public class TradingService(
    IDbContextFactory<ApplicationDbContext> factory,
    IHubContext<WalletHub> hub,
    IOptions<TradingOptions> options,
    ILogger<TradingService> logger)
{
    private const decimal MaxQuantity = 99_999_999_999.9999m;
    private const decimal MaxTotal = 9_999_999_999_999_999.99m;
    private const string NoPrice = "Aucun prix récent pour cet actif. Réessayez plus tard.";

    public async Task<List<OrderRow>> GetOrdersAsync(int userId, int take = 10)
    {
        await using var db = await factory.CreateDbContextAsync();
        var rows = await db.Orders.Where(o => o.UserId == userId)
            .OrderByDescending(o => o.CreatedAt).ThenByDescending(o => o.Id)
            .Take(take)
            .Select(o => new OrderRow(o.Id, o.Asset.Symbol, o.Type, o.Quantity, o.LimitPrice, o.Price, o.Total, o.Status, o.CreatedAt))
            .ToListAsync();
        return rows.ConvertAll(o => o with { CreatedAt = DateTime.SpecifyKind(o.CreatedAt, DateTimeKind.Utc) });
    }

    public async Task<List<OrderHistoryRow>> GetOrderHistoryAsync(int userId)
    {
        await using var db = await factory.CreateDbContextAsync();
        var rows = await db.Database
            .SqlQuery<OrderHistoryRow>($"EXEC dbo.usp_AfficherOrdresUtilisateur @UserId = {userId}")
            .ToListAsync();
        return rows.ConvertAll(o => o with { CreatedAt = DateTime.SpecifyKind(o.CreatedAt, DateTimeKind.Utc) });
    }

    public async Task<List<PositionRow>> GetPortfolioAsync(int userId)
    {
        await using var db = await factory.CreateDbContextAsync();
        return await db.Database
            .SqlQuery<PositionRow>($"EXEC dbo.usp_ObtenirPortefeuille @UserId = {userId}")
            .ToListAsync();
    }

    /// <summary>Portfolio value in MAD, computed by dbo.fn_ValeurPortefeuille.</summary>
    public async Task<decimal> GetPortfolioValueAsync(int userId)
    {
        await using var db = await factory.CreateDbContextAsync();
        var rate = options.Value.UsdtToMadRate;
        var values = await db.Database
            .SqlQuery<decimal>($"SELECT dbo.fn_ValeurPortefeuille({userId}, {rate}) AS Value")
            .ToListAsync();
        return values[0];
    }

    public async Task<OperationResult> PlaceOrderAsync(int userId, int assetId, OrderSide side, decimal quantity, decimal? limitPrice)
    {
        if (!Enum.IsDefined(side)) return OperationResult.Fail("Type d'ordre invalide.");
        if (quantity <= 0) return OperationResult.Fail("La quantité doit être supérieure à 0.");
        if (!Numbers.HasAtMostDecimals(quantity, 4)) return OperationResult.Fail("La quantité accepte au plus 4 décimales.");
        if (quantity > MaxQuantity) return OperationResult.Fail("Quantité trop grande.");
        if (limitPrice is { } limit)
        {
            if (limit <= 0) return OperationResult.Fail("Le prix limite doit être supérieur à 0.");
            if (!Numbers.HasAtMostDecimals(limit, 4)) return OperationResult.Fail("Le prix limite accepte au plus 4 décimales.");
            if (limit > MaxQuantity) return OperationResult.Fail("Prix limite trop grand.");
        }

        var executed = false;
        var result = await Retry.OnConflictAsync(async () =>
        {
            await using var db = await factory.CreateDbContextAsync();
            var asset = await db.Assets.SingleOrDefaultAsync(a => a.Id == assetId && a.IsActive);
            if (asset is null) return OperationResult.Fail("Actif inconnu.");

            var market = await FreshPriceAsync(db, asset);
            if (market is null) return OperationResult.Fail(NoPrice);

            var marketable = limitPrice is null || IsMarketable(side, market.Value, limitPrice.Value);
            var reference = marketable ? market.Value : limitPrice!.Value;
            if (!TryTotal(asset, quantity, reference, out var total)) return OperationResult.Fail("Montant de l'ordre hors limites.");

            var refusal = await FundsProblemAsync(db, userId, asset.Id, side, quantity, total);
            if (refusal is not null) return OperationResult.Fail(refusal);

            var order = new Order
            {
                UserId = userId,
                AssetId = asset.Id,
                Type = side,
                Quantity = quantity,
                LimitPrice = limitPrice,
                Status = OrderStatus.Pending,
                CreatedAt = DateTime.UtcNow
            };

            if (!marketable)
            {
                db.Orders.Add(order);
                await db.SaveChangesAsync();
                executed = false;
                return OperationResult.Ok("Ordre limite enregistré, en attente.");
            }

            try
            {
                await using var transaction = await db.Database.BeginTransactionAsync();
                db.Orders.Add(order);
                await ExecuteAsync(db, order, market.Value, total);
                await transaction.CommitAsync();
            }
            catch (Exception ex) when (Retry.SqlNumber(ex) == 51000)
            {
                return OperationResult.Fail("Solde insuffisant.");
            }

            executed = true;
            return OperationResult.Ok(side == OrderSide.Buy ? "Achat exécuté." : "Vente exécutée.");
        });

        if (result.Success && executed) await NotifyAsync(userId);
        return result;
    }

    public async Task<OperationResult> CancelAsync(int userId, int orderId)
    {
        return await Retry.OnConflictAsync(async () =>
        {
            await using var db = await factory.CreateDbContextAsync();
            // The user id is part of the lookup: another user's order is simply not found.
            var order = await db.Orders.SingleOrDefaultAsync(o => o.Id == orderId && o.UserId == userId);
            if (order is null) return OperationResult.Fail("Ordre introuvable.");
            if (order.Status != OrderStatus.Pending) return OperationResult.Fail("Seul un ordre en attente peut être annulé.");

            order.Status = OrderStatus.Cancelled;
            await db.SaveChangesAsync();
            return OperationResult.Ok("Ordre annulé.");
        });
    }

    /// <summary>Called after each price synchronisation.</summary>
    public async Task ExecutePendingAsync(CancellationToken cancellationToken)
    {
        List<int> ids;
        await using (var db = await factory.CreateDbContextAsync(cancellationToken))
        {
            ids = await db.Orders.Where(o => o.Status == OrderStatus.Pending)
                .OrderBy(o => o.CreatedAt).Select(o => o.Id).ToListAsync(cancellationToken);
        }

        foreach (var id in ids)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                await TryExecutePendingAsync(id);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Pending order {OrderId} could not be processed", id);
            }
        }
    }

    private async Task TryExecutePendingAsync(int orderId)
    {
        int? notify = null;
        await Retry.OnConflictAsync(async () =>
        {
            notify = null;
            await using var db = await factory.CreateDbContextAsync();
            var order = await db.Orders.Include(o => o.Asset).SingleOrDefaultAsync(o => o.Id == orderId);
            if (order is not { Status: OrderStatus.Pending, LimitPrice: { } limit }) return OperationResult.Ok("");

            var market = await FreshPriceAsync(db, order.Asset);
            if (market is null || !IsMarketable(order.Type, market.Value, limit)) return OperationResult.Ok("");

            if (!TryTotal(order.Asset, order.Quantity, market.Value, out var total)
                || await FundsProblemAsync(db, order.UserId, order.AssetId, order.Type, order.Quantity, total) is not null)
            {
                order.Status = OrderStatus.Cancelled;
                await db.SaveChangesAsync();
                return OperationResult.Ok("");
            }

            await using var transaction = await db.Database.BeginTransactionAsync();
            await ExecuteAsync(db, order, market.Value, total);
            await transaction.CommitAsync();
            notify = order.UserId;
            return OperationResult.Ok("");
        });

        if (notify is { } userId) await NotifyAsync(userId);
    }

    /// <summary>Must run inside an explicit transaction.</summary>
    private static async Task ExecuteAsync(ApplicationDbContext db, Order order, decimal price, decimal total)
    {
        order.Status = OrderStatus.Executed;
        order.Price = price;
        order.Total = total;
        order.ExecutedAt = DateTime.UtcNow;
        // Saved before the debit: trg_Orders_VerifierSolde compares with the balance before it.
        await db.SaveChangesAsync();

        var wallet = await db.Wallets.SingleAsync(w => w.UserId == order.UserId);
        var position = await db.Portfolios.SingleOrDefaultAsync(p => p.UserId == order.UserId && p.AssetId == order.AssetId);

        if (order.Type == OrderSide.Buy)
        {
            wallet.Balance -= total;
            if (position is null)
            {
                db.Portfolios.Add(new Portfolio
                {
                    UserId = order.UserId,
                    AssetId = order.AssetId,
                    Quantity = order.Quantity,
                    AveragePrice = price
                });
            }
            else
            {
                var quantity = position.Quantity + order.Quantity;
                position.AveragePrice = decimal.Round(
                    (position.Quantity * position.AveragePrice + order.Quantity * price) / quantity, 4, MidpointRounding.AwayFromZero);
                position.Quantity = quantity;
            }
        }
        else
        {
            wallet.Balance += total;
            position!.Quantity -= order.Quantity;
            if (position.Quantity == 0) db.Portfolios.Remove(position);
        }

        await db.SaveChangesAsync();
    }

    private async Task<decimal?> FreshPriceAsync(ApplicationDbContext db, Asset asset)
    {
        var last = await db.MarketPrices.Where(p => p.AssetId == asset.Id)
            .OrderByDescending(p => p.CapturedAt).ThenByDescending(p => p.Id)
            .FirstOrDefaultAsync();
        var maxAge = asset.Exchange == Asset.Casablanca
            ? options.Value.CasablancaMaxPriceAgeMinutes
            : options.Value.MaxPriceAgeMinutes;

        if (last is null || last.CapturedAt < DateTime.UtcNow.AddMinutes(-maxAge)) return null;

        var price = decimal.Round(last.Price, 4, MidpointRounding.AwayFromZero);
        return price > 0 ? price : null;
    }

    private bool TryTotal(Asset asset, decimal quantity, decimal price, out decimal total)
    {
        var rate = asset.Exchange == Asset.Binance ? options.Value.UsdtToMadRate : 1m;
        total = 0;
        if (quantity > MaxTotal / price / rate) return false;
        total = decimal.Round(quantity * price * rate, 2, MidpointRounding.AwayFromZero);
        return total > 0 && total <= MaxTotal;
    }

    private static bool IsMarketable(OrderSide side, decimal market, decimal limit) =>
        side == OrderSide.Buy ? market <= limit : market >= limit;

    private static async Task<string?> FundsProblemAsync(ApplicationDbContext db, int userId, int assetId, OrderSide side, decimal quantity, decimal total)
    {
        if (side == OrderSide.Buy)
        {
            var balance = await db.Wallets.Where(w => w.UserId == userId).Select(w => w.Balance).SingleAsync();
            return total > balance ? "Solde insuffisant." : null;
        }

        var held = await db.Portfolios.Where(p => p.UserId == userId && p.AssetId == assetId)
            .Select(p => (decimal?)p.Quantity).SingleOrDefaultAsync() ?? 0;
        return quantity > held ? "Quantité détenue insuffisante." : null;
    }

    private async Task NotifyAsync(int userId)
    {
        await using var db = await factory.CreateDbContextAsync();
        var balance = await db.Wallets.Where(w => w.UserId == userId).Select(w => w.Balance).SingleAsync();
        await hub.Clients.User(userId.ToString()).SendAsync("WalletUpdated", new { balance, currency = "MAD" });
    }
}
