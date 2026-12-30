namespace TradingPlatform.Models;

public class Asset
{
    public const string Binance = "Binance";
    public const string Casablanca = "Casablanca";

    public int Id { get; set; }
    public string Symbol { get; set; } = "";
    public string Name { get; set; } = "";
    public string Exchange { get; set; } = "";
    public string Sector { get; set; } = "";
    public bool IsActive { get; set; } = true;

    public List<MarketPrice> Prices { get; set; } = [];
}
