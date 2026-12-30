using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TradingPlatform.Services;

namespace TradingPlatform.Controllers;

[ApiController]
[Route("api/market")]
public class MarketController(MarketDataService market, BinanceService binance, WebScrapingService scraping,
    ILogger<MarketController> logger) : ControllerBase
{
    [HttpGet("assets")]
    public async Task<IActionResult> Assets() => Ok(await market.GetAssetsAsync());

    [HttpGet("price")]
    public async Task<IActionResult> Price(string? symbol)
    {
        if (!BinanceService.Symbols.Contains(symbol)) return Invalid("symbol");

        return await FromBinance("Unable to retrieve cryptocurrency price.", async () =>
            Ok(new { success = true, symbol, price = await binance.GetPriceAsync(symbol!), source = "Binance" }));
    }

    [HttpGet("klines")]
    public async Task<IActionResult> Klines(string? symbol, string? interval, int? limit)
    {
        if (!BinanceService.Symbols.Contains(symbol)) return Invalid("symbol");
        if (!BinanceService.Intervals.Contains(interval)) return Invalid("interval");
        if (limit is < 1 or > 1000) return Invalid("limit");

        return await FromBinance("Unable to retrieve candlestick data.", async () =>
        {
            var candles = await binance.GetKlinesAsync(symbol!, interval!, limit ?? 200);
            return Ok(new { success = true, source = "Binance", symbol, interval, count = candles.Count, candles });
        });
    }

    public record ScrapeRequest(string? Url);

    [HttpPost("scrape")]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Scrape(ScrapeRequest request)
    {
        if (!WebScrapingService.IsAllowed(request.Url))
            return BadRequest(new { success = false, message = $"Seul le site https://{WebScrapingService.AllowedHost} est autorisé." });

        try
        {
            var result = await scraping.ScrapeAsync(request.Url!);
            if (!result.Success) return StatusCode(500, new { success = false, message = "Unable to import market data." });

            return Ok(new
            {
                success = true,
                http_code = result.HttpCode,
                message = "Website successfully retrieved.",
                title = result.Title,
                note = "Financial data extraction is the next implementation step."
            });
        }
        catch (Exception ex)
        {
            logger.LogWarning("Scrape failed: {Error}", ex.Message);
            return StatusCode(500, new { success = false, message = "Unable to import market data." });
        }
    }

    private BadRequestObjectResult Invalid(string field) =>
        BadRequest(new { success = false, error = $"Invalid {field}." });

    private async Task<IActionResult> FromBinance(string failure, Func<Task<IActionResult>> call)
    {
        try
        {
            return await call();
        }
        catch (Exception ex) when (ex is HttpRequestException { StatusCode: null } or TaskCanceledException)
        {
            return StatusCode(503, new { success = false, error = "Unable to connect to Binance." });
        }
        catch (Exception ex)
        {
            logger.LogWarning("Binance call failed: {Error}", ex.Message);
            return StatusCode(502, new { success = false, error = failure });
        }
    }
}
