namespace TradingPlatform.Models;

public enum TransactionType { Deposit, Withdrawal }

public class WalletTransaction
{
    public int Id { get; set; }
    public int WalletId { get; set; }
    public Wallet Wallet { get; set; } = null!;
    public TransactionType Type { get; set; }
    public decimal Amount { get; set; }
    public decimal BalanceAfter { get; set; }
    public string Description { get; set; } = "";
    public DateTime CreatedAt { get; set; }
}
