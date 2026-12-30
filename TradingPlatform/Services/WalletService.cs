using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using TradingPlatform.Data;
using TradingPlatform.Hubs;
using TradingPlatform.Models;

namespace TradingPlatform.Services;

public record WalletView(decimal Balance, string Currency);

/// <summary>Row returned by dbo.usp_HistoriqueTransactions.</summary>
public record TransactionRow(int Id, string Type, decimal Amount, decimal BalanceAfter, string Description, DateTime CreatedAt);

public class WalletService(
    IDbContextFactory<ApplicationDbContext> factory,
    IHubContext<WalletHub> hub,
    IOptions<WalletOptions> options)
{
    public async Task<WalletView> GetAsync(int userId)
    {
        await using var db = await factory.CreateDbContextAsync();
        return await db.Wallets.Where(w => w.UserId == userId)
            .Select(w => new WalletView(w.Balance, w.Currency))
            .SingleAsync();
    }

    public async Task<List<TransactionRow>> GetTransactionsAsync(int userId)
    {
        await using var db = await factory.CreateDbContextAsync();
        var rows = await db.Database
            .SqlQuery<TransactionRow>($"EXEC dbo.usp_HistoriqueTransactions @UserId = {userId}")
            .ToListAsync();
        return rows.ConvertAll(t => t with { CreatedAt = DateTime.SpecifyKind(t.CreatedAt, DateTimeKind.Utc) });
    }

    public Task<OperationResult> DepositAsync(int userId, decimal amount) =>
        MoveAsync(userId, amount, TransactionType.Deposit);

    public Task<OperationResult> WithdrawAsync(int userId, decimal amount) =>
        MoveAsync(userId, amount, TransactionType.Withdrawal);

    private async Task<OperationResult> MoveAsync(int userId, decimal amount, TransactionType type)
    {
        if (amount <= 0) return OperationResult.Fail("Le montant doit être supérieur à 0.");
        if (!Numbers.HasAtMostDecimals(amount, 2)) return OperationResult.Fail("Le montant accepte au plus 2 décimales.");
        var max = options.Value.MaxOperationAmount;
        if (amount > max) return OperationResult.Fail($"Le montant maximal par opération est {max:N2} MAD.");

        var balance = 0m;
        var result = await Retry.OnConflictAsync(async () =>
        {
            await using var db = await factory.CreateDbContextAsync();
            var wallet = await db.Wallets.SingleAsync(w => w.UserId == userId);
            var deposit = type == TransactionType.Deposit;

            if (!deposit && amount > wallet.Balance) return OperationResult.Fail("Solde insuffisant.");

            wallet.Balance += deposit ? amount : -amount;
            db.WalletTransactions.Add(new WalletTransaction
            {
                WalletId = wallet.Id,
                Type = type,
                Amount = amount,
                BalanceAfter = wallet.Balance,
                Description = deposit ? "Dépôt" : "Retrait",
                CreatedAt = DateTime.UtcNow
            });
            await db.SaveChangesAsync(); // one transaction, checked against the wallet rowversion
            balance = wallet.Balance;
            return OperationResult.Ok(deposit ? "Dépôt effectué." : "Retrait effectué.");
        });

        if (result.Success)
            await hub.Clients.User(userId.ToString()).SendAsync("WalletUpdated", new { balance, currency = "MAD" });

        return result;
    }
}
