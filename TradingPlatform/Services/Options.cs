namespace TradingPlatform.Services;

public class TradingOptions
{
    public decimal UsdtToMadRate { get; set; } = 10.00m;
    public int MaxPriceAgeMinutes { get; set; } = 30;
    public int CasablancaMaxPriceAgeMinutes { get; set; } = 5760;
}

public class WalletOptions
{
    public decimal MaxOperationAmount { get; set; } = 1_000_000m;
}

public class MarketSyncOptions
{
    public bool BinanceEnabled { get; set; } = true;
    public int BinanceIntervalSeconds { get; set; } = 15;
    public bool CasablancaEnabled { get; set; } = true;
    public int CasablancaIntervalSeconds { get; set; } = 300;
    public int RetentionDays { get; set; } = 7;
}
