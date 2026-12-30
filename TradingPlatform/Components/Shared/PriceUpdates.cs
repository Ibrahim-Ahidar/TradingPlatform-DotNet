using System.Text.Json;
using TradingPlatform.Services;

namespace TradingPlatform.Components.Shared;

public static class PriceUpdates
{
    /// <summary>Applies a "PriceUpdated" message to the list shown on a page.</summary>
    public static List<AssetPrice> Apply(List<AssetPrice> assets, JsonElement p)
    {
        var id = p.GetProperty("assetId").GetInt32();
        return assets.Select(a => a.Id != id ? a : a with
        {
            Price = p.GetProperty("price").GetDecimal(),
            Variation = Optional(p, "variation"),
            VariationPercent = Optional(p, "variationPercent"),
            CapturedAt = p.GetProperty("capturedAt").GetDateTime(),
            Source = p.GetProperty("source").GetString()
        }).ToList();
    }

    private static decimal? Optional(JsonElement p, string name) =>
        p.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDecimal() : null;
}
