namespace TradingPlatform.Models;

public enum OrderSide { Buy, Sell }

public enum OrderStatus { Pending, Executed, Cancelled }

public class Order
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public ApplicationUser User { get; set; } = null!;
    public int AssetId { get; set; }
    public Asset Asset { get; set; } = null!;
    public OrderSide Type { get; set; }
    public decimal Quantity { get; set; }
    /// <summary>Execution price in the asset currency; null while pending.</summary>
    public decimal? Price { get; set; }
    public decimal? LimitPrice { get; set; }
    /// <summary>Executed amount in MAD.</summary>
    public decimal? Total { get; set; }
    public OrderStatus Status { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ExecutedAt { get; set; }
}
