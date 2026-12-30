using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using TradingPlatform.Models;

namespace TradingPlatform.Data;

public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
    : IdentityUserContext<ApplicationUser, int>(options)
{
    public DbSet<Asset> Assets => Set<Asset>();
    public DbSet<MarketPrice> MarketPrices => Set<MarketPrice>();
    public DbSet<Wallet> Wallets => Set<Wallet>();
    public DbSet<WalletTransaction> WalletTransactions => Set<WalletTransaction>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<Portfolio> Portfolios => Set<Portfolio>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<ApplicationUser>().ToTable("Users");

        builder.Entity<Asset>(e =>
        {
            e.ToTable("Assets");
            e.Property(a => a.Symbol).HasMaxLength(20);
            e.Property(a => a.Name).HasMaxLength(100);
            e.Property(a => a.Exchange).HasMaxLength(20);
            e.Property(a => a.Sector).HasMaxLength(60);
            e.HasIndex(a => a.Symbol).IsUnique();
            e.HasData(
                Seed(1, "ATW", "ATTIJARIWAFA BANK", Asset.Casablanca, "Banques"),
                Seed(2, "IAM", "ITISSALAT AL-MAGHRIB", Asset.Casablanca, "Télécommunications"),
                Seed(3, "BCP", "BCP", Asset.Casablanca, "Banques"),
                Seed(4, "CSR", "COSUMAR", Asset.Casablanca, "Agroalimentaire"),
                Seed(5, "MNG", "MANAGEM", Asset.Casablanca, "Mines"),
                Seed(6, "HPS", "HPS", Asset.Casablanca, "Technologies de l'information"),
                Seed(7, "BTCUSDT", "Bitcoin", Asset.Binance, "Cryptocurrency"),
                Seed(8, "ETHUSDT", "Ethereum", Asset.Binance, "Cryptocurrency"),
                Seed(9, "BNBUSDT", "BNB", Asset.Binance, "Cryptocurrency"),
                Seed(10, "SOLUSDT", "Solana", Asset.Binance, "Cryptocurrency"));
        });

        builder.Entity<MarketPrice>(e =>
        {
            e.ToTable("MarketPrices");
            e.Property(p => p.Price).HasPrecision(24, 8);
            e.Property(p => p.Variation).HasPrecision(24, 8);
            e.Property(p => p.Volume).HasPrecision(24, 8);
            e.Property(p => p.VariationPercent).HasPrecision(12, 6);
            e.Property(p => p.Source).HasMaxLength(30);
            e.HasIndex(p => new { p.AssetId, p.CapturedAt });
            e.HasOne(p => p.Asset).WithMany(a => a.Prices).HasForeignKey(p => p.AssetId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Wallet>(e =>
        {
            e.ToTable("Wallets", t => t.HasCheckConstraint("CK_Wallets_Balance", "[Balance] >= 0"));
            e.Property(w => w.Balance).HasPrecision(18, 2);
            e.Property(w => w.Currency).HasColumnType("char(3)").HasDefaultValue("MAD");
            e.Property(w => w.RowVersion).IsRowVersion();
            e.HasIndex(w => w.UserId).IsUnique();
            e.HasOne(w => w.User).WithOne(u => u.Wallet).HasForeignKey<Wallet>(w => w.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<WalletTransaction>(e =>
        {
            e.ToTable("WalletTransactions", t => t.HasCheckConstraint("CK_WalletTransactions_Amount", "[Amount] > 0"));
            e.Property(t => t.Type).HasConversion<string>().HasMaxLength(20);
            e.Property(t => t.Amount).HasPrecision(18, 2);
            e.Property(t => t.BalanceAfter).HasPrecision(18, 2);
            e.Property(t => t.Description).HasMaxLength(255);
            e.HasOne(t => t.Wallet).WithMany(w => w.Transactions).HasForeignKey(t => t.WalletId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Order>(e =>
        {
            // HasTrigger: EF must not use a plain OUTPUT clause on this table.
            e.ToTable("Orders", t => t.HasTrigger("trg_Orders_VerifierSolde"));
            e.Property(o => o.Type).HasConversion<string>().HasMaxLength(10);
            // Concurrency token: an order cannot be both executed and cancelled.
            e.Property(o => o.Status).HasConversion<string>().HasMaxLength(20).IsConcurrencyToken();
            e.Property(o => o.Quantity).HasPrecision(15, 4);
            e.Property(o => o.Price).HasPrecision(15, 4);
            e.Property(o => o.LimitPrice).HasPrecision(15, 4);
            e.Property(o => o.Total).HasPrecision(18, 2);
            e.HasOne(o => o.User).WithMany(u => u.Orders).HasForeignKey(o => o.UserId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(o => o.Asset).WithMany().HasForeignKey(o => o.AssetId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Portfolio>(e =>
        {
            e.ToTable("Portfolio");
            e.Property(p => p.Quantity).HasPrecision(15, 4);
            e.Property(p => p.AveragePrice).HasPrecision(15, 4);
            e.Property(p => p.RowVersion).IsRowVersion();
            e.HasIndex(p => new { p.UserId, p.AssetId }).IsUnique();
            e.HasOne(p => p.User).WithMany(u => u.Positions).HasForeignKey(p => p.UserId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(p => p.Asset).WithMany().HasForeignKey(p => p.AssetId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }

    private static Asset Seed(int id, string symbol, string name, string exchange, string sector) =>
        new() { Id = id, Symbol = symbol, Name = name, Exchange = exchange, Sector = sector, IsActive = true };
}
