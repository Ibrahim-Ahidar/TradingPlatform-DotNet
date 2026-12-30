using System.Globalization;
using System.Text;
using AngleSharp.Html.Parser;

namespace TradingPlatform.Services;

public record Quote(decimal Price, decimal Variation, decimal VariationPercent);

public record ScrapeResult(bool Success, int? HttpCode, string Url, string Title, int HtmlLength, string Message);

public class WebScrapingService(HttpClient http)
{
    public const string AllowedHost = "www.casablanca-bourse.com";
    public const string HomePage = "https://www.casablanca-bourse.com/";

    /// <summary>Only the exchange site may be requested (no arbitrary URL: SSRF).</summary>
    public static bool IsAllowed(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri)
        && uri.Scheme == Uri.UriSchemeHttps
        && uri.IsDefaultPort
        && uri.UserInfo.Length == 0
        && string.Equals(uri.Host, AllowedHost, StringComparison.OrdinalIgnoreCase);

    public async Task<ScrapeResult> ScrapeAsync(string url, CancellationToken cancellationToken = default)
    {
        if (!IsAllowed(url))
            return new(false, null, url, "", 0, $"Seul le site https://{AllowedHost} est autorisé.");

        using var response = await http.GetAsync(url, cancellationToken);
        var html = await response.Content.ReadAsStringAsync(cancellationToken);
        var document = await new HtmlParser().ParseDocumentAsync(html, cancellationToken);
        var title = document.QuerySelector("title")?.TextContent.Trim();
        var success = response.IsSuccessStatusCode;

        return new(success, (int)response.StatusCode, url,
            string.IsNullOrEmpty(title) ? "Titre introuvable" : title,
            html.Length,
            success ? "Scraping réussi" : "La page n'a pas pu être récupérée.");
    }

    /// <summary>Quotes of the home page ticker, keyed by company name.</summary>
    public async Task<Dictionary<string, Quote>> ScrapeCasablancaQuotesAsync(CancellationToken cancellationToken = default)
    {
        var html = await http.GetStringAsync(HomePage, cancellationToken);
        var document = await new HtmlParser().ParseDocumentAsync(html, cancellationToken);
        var quotes = new Dictionary<string, Quote>(StringComparer.OrdinalIgnoreCase);

        foreach (var item in document.QuerySelectorAll("li"))
        {
            var ticker = item.QuerySelector(".ticker");
            var priceElement = item.QuerySelector(".stockprice");
            var changeElement = item.QuerySelector(".stockpricevar");
            if (ticker is null || priceElement is null || changeElement is null) continue;

            var value = ParseNumber(priceElement.TextContent);
            var percent = ParseNumber(changeElement.TextContent);
            if (value is not > 0 || percent is null) continue;

            var signed = changeElement.ClassName?.Contains("decrease") == true ? -Math.Abs(percent.Value) : percent.Value;
            var variation = signed <= -100 ? 0 : decimal.Round(value.Value - value.Value / (1 + signed / 100), 2, MidpointRounding.AwayFromZero);
            quotes[ticker.TextContent.Trim()] = new Quote(value.Value, variation, signed);
        }

        return quotes;
    }

    private static decimal? ParseNumber(string text)
    {
        var clean = new StringBuilder();
        foreach (var c in text)
        {
            if (char.IsAsciiDigit(c) || c == '-') clean.Append(c);
            else if (c == ',') clean.Append('.');
        }

        return decimal.TryParse(clean.ToString(), NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign,
            CultureInfo.InvariantCulture, out var value) ? value : null;
    }
}
