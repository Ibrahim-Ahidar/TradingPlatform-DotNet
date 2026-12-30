using System.Globalization;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace TradingPlatform.Services;

public record OperationResult(bool Success, string Message)
{
    public static OperationResult Ok(string message) => new(true, message);
    public static OperationResult Fail(string message) => new(false, message);
}

public static class Numbers
{
    /// <summary>Accepts "10.5" and "10,5" whatever the current culture.</summary>
    public static bool TryParse(string? text, out decimal value) =>
        decimal.TryParse(
            (text ?? "").Trim().Replace(" ", "").Replace(',', '.'),
            NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign,
            CultureInfo.InvariantCulture, out value);

    public static bool HasAtMostDecimals(decimal value, int decimals) =>
        decimal.Round(value, decimals) == value;
}

public static class Retry
{
    public const string Busy = "Opération concurrente en cours. Veuillez réessayer.";

    /// <summary>Runs an operation that creates its own context; up to 3 retries on a write conflict.</summary>
    public static async Task<OperationResult> OnConflictAsync(Func<Task<OperationResult>> operation)
    {
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                return await operation();
            }
            catch (Exception ex) when (IsConflict(ex))
            {
                if (attempt == 3) return OperationResult.Fail(Busy);
                await Task.Delay(Random.Shared.Next(10, 60));
            }
        }
    }

    private static bool IsConflict(Exception ex) =>
        ex is DbUpdateConcurrencyException
        // deadlock victim, or two first positions inserted at once
        || SqlNumber(ex) is 1205 or 2601 or 2627;

    public static int? SqlNumber(Exception ex) =>
        ex as SqlException is { } sql ? sql.Number
        : ex.InnerException is null ? null : SqlNumber(ex.InnerException);
}
