using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TradingPlatform.Migrations
{
    /// <summary>Exercice 5 : fonction, trigger et procédures stockées (mêmes textes que Database/scripts-exercice5.sql).</summary>
    public partial class ObjetsSqlExercice5 : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                EXEC(N'
                CREATE FUNCTION dbo.fn_ValeurPortefeuille (@UserId INT, @UsdtToMad DECIMAL(18,4))
                RETURNS DECIMAL(18,2)
                AS
                BEGIN
                    -- Positions au dernier prix connu ; les cryptomonnaies (USDT) sont converties en MAD.
                    RETURN (
                        SELECT CAST(ISNULL(SUM(p.Quantity * ISNULL(dernier.Price, 0)
                                   * CASE WHEN a.Exchange = ''Binance'' THEN @UsdtToMad ELSE 1 END), 0) AS DECIMAL(18,2))
                        FROM dbo.Portfolio AS p
                        INNER JOIN dbo.Assets AS a ON a.Id = p.AssetId
                        OUTER APPLY (
                            SELECT TOP (1) m.Price
                            FROM dbo.MarketPrices AS m
                            WHERE m.AssetId = p.AssetId
                            ORDER BY m.CapturedAt DESC, m.Id DESC
                        ) AS dernier
                        WHERE p.UserId = @UserId
                    );
                END
                ');
                """);

            migrationBuilder.Sql("""
                EXEC(N'
                CREATE TRIGGER dbo.trg_Orders_VerifierSolde
                ON dbo.Orders
                AFTER INSERT, UPDATE
                AS
                BEGIN
                    SET NOCOUNT ON;

                    -- Achats qui viennent de passer au statut ''Executed'' (une ou plusieurs lignes).
                    IF EXISTS (
                        SELECT 1
                        FROM (
                            SELECT i.UserId, SUM(ISNULL(i.Total, 0)) AS TotalAchats
                            FROM inserted AS i
                            LEFT JOIN deleted AS d ON d.Id = i.Id
                            WHERE i.[Type] = ''Buy''
                              AND i.[Status] = ''Executed''
                              AND (d.Id IS NULL OR d.[Status] <> ''Executed'')
                            GROUP BY i.UserId
                        ) AS achats
                        LEFT JOIN dbo.Wallets AS w WITH (UPDLOCK) ON w.UserId = achats.UserId
                        WHERE w.Id IS NULL OR achats.TotalAchats > w.Balance
                    )
                    BEGIN
                        ROLLBACK TRANSACTION;
                        THROW 51000, N''Solde insuffisant pour exécuter cet achat.'', 1;
                    END
                END
                ');
                """);

            migrationBuilder.Sql("""
                EXEC(N'
                CREATE PROCEDURE dbo.usp_ObtenirPortefeuille
                    @UserId INT
                AS
                BEGIN
                    SET NOCOUNT ON;

                    SELECT p.AssetId, a.Symbol, a.Name, a.Exchange, p.Quantity, p.AveragePrice, dernier.Price AS LastPrice
                    FROM dbo.Portfolio AS p
                    INNER JOIN dbo.Assets AS a ON a.Id = p.AssetId
                    OUTER APPLY (
                        SELECT TOP (1) CAST(m.Price AS DECIMAL(24,8)) AS Price
                        FROM dbo.MarketPrices AS m
                        WHERE m.AssetId = p.AssetId
                        ORDER BY m.CapturedAt DESC, m.Id DESC
                    ) AS dernier
                    WHERE p.UserId = @UserId AND p.Quantity > 0
                    ORDER BY a.Symbol;
                END
                ');
                """);

            migrationBuilder.Sql("""
                EXEC(N'
                CREATE PROCEDURE dbo.usp_HistoriqueTransactions
                    @UserId INT
                AS
                BEGIN
                    SET NOCOUNT ON;

                    SELECT t.Id, t.[Type], t.Amount, t.BalanceAfter, t.[Description], t.CreatedAt
                    FROM dbo.WalletTransactions AS t
                    INNER JOIN dbo.Wallets AS w ON w.Id = t.WalletId
                    WHERE w.UserId = @UserId
                    ORDER BY t.CreatedAt DESC, t.Id DESC;
                END
                ');
                """);

            migrationBuilder.Sql("""
                EXEC(N'
                CREATE PROCEDURE dbo.usp_AfficherOrdresUtilisateur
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

            migrationBuilder.Sql("""
                EXEC(N'
                CREATE PROCEDURE dbo.usp_SupprimerUtilisateur
                    @UserId INT
                AS
                BEGIN
                    SET NOCOUNT ON;
                    SET XACT_ABORT ON;

                    BEGIN TRY
                        BEGIN TRANSACTION;

                        -- Portefeuille, transactions, ordres et positions suivent par ON DELETE CASCADE.
                        DELETE FROM dbo.Users WHERE Id = @UserId;

                        IF @@ROWCOUNT = 0
                            THROW 51001, N''Utilisateur introuvable.'', 1;

                        COMMIT TRANSACTION;
                    END TRY
                    BEGIN CATCH
                        IF @@TRANCOUNT > 0
                            ROLLBACK TRANSACTION;
                        THROW;
                    END CATCH
                END
                ');
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP PROCEDURE IF EXISTS dbo.usp_SupprimerUtilisateur;");
            migrationBuilder.Sql("DROP PROCEDURE IF EXISTS dbo.usp_AfficherOrdresUtilisateur;");
            migrationBuilder.Sql("DROP PROCEDURE IF EXISTS dbo.usp_HistoriqueTransactions;");
            migrationBuilder.Sql("DROP PROCEDURE IF EXISTS dbo.usp_ObtenirPortefeuille;");
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS dbo.trg_Orders_VerifierSolde;");
            migrationBuilder.Sql("DROP FUNCTION IF EXISTS dbo.fn_ValeurPortefeuille;");
        }
    }
}
