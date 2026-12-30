using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace TradingPlatform.Models;

public class ApplicationUser : IdentityUser<int>
{
    [Required, MaxLength(255)]
    public string Name { get; set; } = "";

    public Wallet? Wallet { get; set; }
    public List<Order> Orders { get; set; } = [];
    public List<Portfolio> Positions { get; set; } = [];
}
