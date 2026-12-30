namespace TradingPlatform.Models;

public class Portfolio
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public ApplicationUser User { get; set; } = null!;
    public int AssetId { get; set; }
    public Asset Asset { get; set; } = null!;
    public decimal Quantity { get; set; }
    public decimal AveragePrice { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
