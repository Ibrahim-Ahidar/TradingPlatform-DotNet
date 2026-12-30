using System.Globalization;
using System.Text.Json;

namespace TradingPlatform.Services;

public record Ticker(string Symbol, decimal Price, decimal Variation, decimal VariationPercent, decimal Volume);

public record Candle(long Time, double Open, double High, double Low, double Close, double Volume);

/// <summary>Public Binance API, no key.</summary>
public class BinanceService(HttpClient http)
{
    public static readonly string[] Symbols = ["BTCUSDT", "ETHUSDT", "BNBUSDT", "SOLUSDT"];
    public static readonly string[] Intervals = ["1m", "5m", "15m", "1h", "4h", "1d"];

    public async Task<decimal> GetPriceAsync(string symbol, CancellationToken cancellationToken = default)
    {
        var json = await GetAsync($"/api/v3/ticker/price?symbol={Uri.EscapeDataString(symbol)}", cancellationToken);
        return Number(json.GetProperty("price"));
    }

    public async Task<Ticker> GetTickerAsync(string symbol, CancellationToken cancellationToken = default)
    {
        var json = await GetAsync($"/api/v3/ticker/24hr?symbol={Uri.EscapeDataString(symbol)}", cancellationToken);
        return new Ticker(
            symbol,
            Number(json.GetProperty("lastPrice")),
            Number(json.GetProperty("priceChange")),
            Number(json.GetProperty("priceChangePercent")),
            Number(json.GetProperty("volume")));
    }

    public async Task<List<Candle>> GetKlinesAsync(string symbol, string interval, int limit, CancellationToken cancellationToken = default)
    {
        var json = await GetAsync(
            $"/api/v3/klines?symbol={Uri.EscapeDataString(symbol)}&interval={Uri.EscapeDataString(interval)}&limit={limit}",
            cancellationToken);

        return json.EnumerateArray()
            .Where(c => c.GetArrayLength() >= 6)
            .Select(c => new Candle(
                c[0].GetInt64() / 1000,
                (double)Number(c[1]), (double)Number(c[2]), (double)Number(c[3]), (double)Number(c[4]), (double)Number(c[5])))
            .ToList();
    }

    private async Task<JsonElement> GetAsync(string url, CancellationToken cancellationToken) =>
        await http.GetFromJsonAsync<JsonElement>(url, cancellationToken);

    private static decimal Number(JsonElement value) =>
        decimal.Parse(value.GetString()!, NumberStyles.Float, CultureInfo.InvariantCulture);
}
