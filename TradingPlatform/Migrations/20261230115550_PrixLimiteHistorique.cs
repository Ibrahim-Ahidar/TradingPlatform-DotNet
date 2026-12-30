using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TradingPlatform.Migrations
{
    /// <inheritdoc />
    public partial class PrixLimiteHistorique : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                EXEC(N'
                CREATE OR ALTER PROCEDURE dbo.usp_AfficherOrdresUtilisateur
                    @UserId INT
                AS
                BEGIN
                    SET NOCOUNT ON;

                    -- Ordres d''achat et de vente de l''utilisateur, du plus récent au plus ancien.
                    SELECT o.Id, a.Symbol, o.[Type], o.Quantity, o.LimitPrice, o.Price, o.Total, o.[Status], o.CreatedAt
                    FROM dbo.Orders AS o
                    INNER JOIN dbo.Assets AS a ON a.Id = o.AssetId
                    WHERE o.UserId = @UserId
                    ORDER BY o.CreatedAt DESC, o.Id DESC;
                END
                ');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                EXEC(N'
                CREATE OR ALTER PROCEDURE dbo.usp_AfficherOrdresUtilisateur
                    @UserId INT
                AS
                BEGIN
                    SET NOCOUNT ON;

                    -- Ordres d''achat et de vente de l''utilisateur, du plus récent au plus ancien.
                    SELECT o.Id, a.Symbol, o.[Type], o.Quantity, o.Price, o.Total, o.[Status], o.CreatedAt
                    FROM dbo.Orders AS o
                    INNER JOIN dbo.Assets AS a ON a.Id = o.AssetId
                    WHERE o.UserId = @UserId
                    ORDER BY o.CreatedAt DESC, o.Id DESC;
                END
                ');
                """);
        }
    }
}
