namespace TradingPlatform.Components.Shared;

/// <summary>Display formats (current culture: fr-FR).</summary>
public static class Format
{
    public static string Mad(decimal value) => $"{value:N2} MAD";

    public static string Price(decimal? value) => value is null ? "-" : value.Value.ToString("#,##0.00######");

    public static string Quantity(decimal value) => value.ToString("#,##0.####");

    public static string Percent(decimal? value) => value is null ? "-" : $"{(value > 0 ? "+" : "")}{value:0.00} %";

    public static string Sign(decimal? value) => value is null or 0 ? "" : value > 0 ? "positive" : "negative";

    /// <summary>Dates are stored in UTC and shown in the server's local time.</summary>
    public static string Date(DateTime? utc) =>
        utc is null ? "-" : DateTime.SpecifyKind(utc.Value, DateTimeKind.Utc).ToLocalTime().ToString("dd/MM/yyyy HH:mm:ss");

    public static string Currency(string exchange) => exchange == "Binance" ? "USDT" : "MAD";

    public static string Status(string status) => status switch
    {
        "Pending" => "En attente",
        "Executed" => "Exécuté",
        "Cancelled" => "Annulé",
        _ => status
    };

    public static string Side(string side) => side == "Buy" ? "Achat" : "Vente";

    public static string Transaction(string type) => type == "Deposit" ? "Dépôt" : "Retrait";
}
