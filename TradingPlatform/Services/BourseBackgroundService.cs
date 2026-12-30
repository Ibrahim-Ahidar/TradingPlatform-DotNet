using Microsoft.Extensions.Options;

namespace TradingPlatform.Services;

public class BourseBackgroundService(
    IServiceScopeFactory scopes,
    IOptions<MarketSyncOptions> options,
    ILogger<BourseBackgroundService> logger) : BackgroundService
{
    private readonly SemaphoreSlim _ordersGate = new(1, 1);

    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var settings = options.Value;
        var loops = new List<Task>();

        if (settings.BinanceEnabled)
            loops.Add(LoopAsync(settings.BinanceIntervalSeconds,
                (market, token) => market.SyncBinanceAsync(token), stoppingToken));

        if (settings.CasablancaEnabled)
            loops.Add(LoopAsync(settings.CasablancaIntervalSeconds,
                (market, token) => market.SyncCasablancaAsync(token), stoppingToken));

        return Task.WhenAll(loops);
    }

    private async Task LoopAsync(int seconds, Func<MarketDataService, CancellationToken, Task> sync, CancellationToken stoppingToken)
    {
        await Task.Yield();
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(Math.Max(1, seconds)));
        try
        {
            do
            {
                try
                {
                    using var scope = scopes.CreateScope();
                    var market = scope.ServiceProvider.GetRequiredService<MarketDataService>();
                    await sync(market, stoppingToken);

                    await _ordersGate.WaitAsync(stoppingToken);
                    try
                    {
                        await scope.ServiceProvider.GetRequiredService<TradingService>().ExecutePendingAsync(stoppingToken);
                    }
                    finally
                    {
                        _ordersGate.Release();
                    }

                    await market.PurgeAsync(options.Value.RetentionDays, stoppingToken);
                }
                catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
                {
                    // Nothing may stop the loop.
                    logger.LogError(ex, "Price synchronisation failed");
                }
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }
}
