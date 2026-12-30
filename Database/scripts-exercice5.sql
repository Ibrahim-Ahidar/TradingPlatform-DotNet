-- Exercice 5 : requêtes et objets SQL de la base TradingPlatformDB.
-- Prérequis : la base a été créée par « dotnet ef database update ».
-- Exécution : sqlcmd -S .\SQLEXPRESS01 -E -C -I -f 65001 -i Database\scripts-exercice5.sql
-- Le script peut être relancé : les objets sont recréés (CREATE OR ALTER) et
-- toutes les données de démonstration sont annulées par ROLLBACK TRANSACTION.

USE TradingPlatformDB;
GO
SET NOCOUNT ON;
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

-- 1. Tables, procédures stockées et triggers
SELECT name AS [Table] FROM sys.tables ORDER BY name;
SELECT name AS [Procedure] FROM sys.procedures ORDER BY name;
SELECT name AS [Trigger], OBJECT_NAME(parent_id) AS [Table] FROM sys.triggers ORDER BY name;
GO

-- 2. Clés étrangères et suppression en cascade (ON DELETE CASCADE)
SELECT name AS CleEtrangere,
       OBJECT_NAME(parent_object_id) AS TableEnfant,
       OBJECT_NAME(referenced_object_id) AS TableParent,
       delete_referential_action_desc AS ActionSuppression
FROM sys.foreign_keys
ORDER BY TableEnfant, name;
GO

-- 3. Fonction, trigger et procédures
CREATE OR ALTER FUNCTION dbo.fn_ValeurPortefeuille (@UserId INT, @UsdtToMad DECIMAL(18,4))
RETURNS DECIMAL(18,2)
AS
BEGIN
    -- Positions au dernier prix connu ; les cryptomonnaies (USDT) sont converties en MAD.
    RETURN (
        SELECT CAST(ISNULL(SUM(p.Quantity * ISNULL(dernier.Price, 0)
                   * CASE WHEN a.Exchange = 'Binance' THEN @UsdtToMad ELSE 1 END), 0) AS DECIMAL(18,2))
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
GO

CREATE OR ALTER TRIGGER dbo.trg_Orders_VerifierSolde
ON dbo.Orders
AFTER INSERT, UPDATE
AS
BEGIN
    SET NOCOUNT ON;

    -- Achats qui viennent de passer au statut 'Executed' (une ou plusieurs lignes).
    IF EXISTS (
        SELECT 1
        FROM (
            SELECT i.UserId, SUM(ISNULL(i.Total, 0)) AS TotalAchats
            FROM inserted AS i
            LEFT JOIN deleted AS d ON d.Id = i.Id
            WHERE i.[Type] = 'Buy'
              AND i.[Status] = 'Executed'
              AND (d.Id IS NULL OR d.[Status] <> 'Executed')
            GROUP BY i.UserId
        ) AS achats
        LEFT JOIN dbo.Wallets AS w WITH (UPDLOCK) ON w.UserId = achats.UserId
        WHERE w.Id IS NULL OR achats.TotalAchats > w.Balance
    )
    BEGIN
        ROLLBACK TRANSACTION;
        THROW 51000, N'Solde insuffisant pour exécuter cet achat.', 1;
    END
END
GO

CREATE OR ALTER PROCEDURE dbo.usp_ObtenirPortefeuille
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
GO

CREATE OR ALTER PROCEDURE dbo.usp_HistoriqueTransactions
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
GO

CREATE OR ALTER PROCEDURE dbo.usp_AfficherOrdresUtilisateur
    @UserId INT
AS
BEGIN
    SET NOCOUNT ON;

    -- Ordres d'achat et de vente de l'utilisateur, du plus récent au plus ancien.
    SELECT o.Id, a.Symbol, o.[Type], o.Quantity, o.LimitPrice, o.Price, o.Total, o.[Status], o.CreatedAt
    FROM dbo.Orders AS o
    INNER JOIN dbo.Assets AS a ON a.Id = o.AssetId
    WHERE o.UserId = @UserId
    ORDER BY o.CreatedAt DESC, o.Id DESC;
END
GO

CREATE OR ALTER PROCEDURE dbo.usp_SupprimerUtilisateur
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
            THROW 51001, N'Utilisateur introuvable.', 1;

        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0
            ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END
GO

-- 4. Exemples d'exécution et démonstrations (données annulées à la fin)
BEGIN TRANSACTION;

DECLARE @Cle NVARCHAR(40) = REPLACE(CONVERT(NVARCHAR(36), NEWID()), '-', '');
DECLARE @Email NVARCHAR(256) = N'demo-' + @Cle + N'@example.com';

INSERT INTO dbo.Users (Name, UserName, NormalizedUserName, Email, NormalizedEmail,
                       EmailConfirmed, SecurityStamp, PhoneNumberConfirmed, TwoFactorEnabled, LockoutEnabled, AccessFailedCount)
VALUES (N'Démo SQL', @Email, UPPER(@Email), @Email, UPPER(@Email), 0, @Cle, 0, 0, 1, 0);

DECLARE @UserId INT = SCOPE_IDENTITY();
INSERT INTO dbo.Wallets (UserId, Balance, Currency) VALUES (@UserId, 1000, 'MAD');
DECLARE @WalletId INT = SCOPE_IDENTITY();
INSERT INTO dbo.WalletTransactions (WalletId, [Type], Amount, BalanceAfter, [Description], CreatedAt)
VALUES (@WalletId, 'Deposit', 1000, 1000, N'Dépôt de démonstration', SYSUTCDATETIME());

DECLARE @AssetId INT = (SELECT Id FROM dbo.Assets WHERE Symbol = 'ATW');
INSERT INTO dbo.Portfolio (UserId, AssetId, Quantity, AveragePrice) VALUES (@UserId, @AssetId, 2, 100);
INSERT INTO dbo.Orders (UserId, AssetId, [Type], Quantity, Price, Total, [Status], CreatedAt)
VALUES (@UserId, @AssetId, 'Buy', 2, 100, 200, 'Executed', SYSUTCDATETIME());

EXEC dbo.usp_ObtenirPortefeuille @UserId = @UserId;
EXEC dbo.usp_HistoriqueTransactions @UserId = @UserId;
EXEC dbo.usp_AfficherOrdresUtilisateur @UserId = @UserId;
SELECT dbo.fn_ValeurPortefeuille(@UserId, 10.00) AS ValeurPortefeuilleMAD;

-- Suppression d'un utilisateur : les lignes liées partent par ON DELETE CASCADE
EXEC dbo.usp_SupprimerUtilisateur @UserId = @UserId;
SELECT (SELECT COUNT(*) FROM dbo.Wallets WHERE UserId = @UserId) AS PortefeuillesRestants,
       (SELECT COUNT(*) FROM dbo.WalletTransactions WHERE WalletId = @WalletId) AS TransactionsRestantes,
       (SELECT COUNT(*) FROM dbo.Orders WHERE UserId = @UserId) AS OrdresRestants,
       (SELECT COUNT(*) FROM dbo.Portfolio WHERE UserId = @UserId) AS PositionsRestantes;

ROLLBACK TRANSACTION;
GO

-- 5. Le trigger refuse un achat exécuté supérieur au solde (ROLLBACK TRANSACTION)
BEGIN TRY
    BEGIN TRANSACTION;

    DECLARE @Cle NVARCHAR(40) = REPLACE(CONVERT(NVARCHAR(36), NEWID()), '-', '');
    DECLARE @Email NVARCHAR(256) = N'demo-' + @Cle + N'@example.com';

    INSERT INTO dbo.Users (Name, UserName, NormalizedUserName, Email, NormalizedEmail,
                           EmailConfirmed, SecurityStamp, PhoneNumberConfirmed, TwoFactorEnabled, LockoutEnabled, AccessFailedCount)
    VALUES (N'Démo trigger', @Email, UPPER(@Email), @Email, UPPER(@Email), 0, @Cle, 0, 0, 1, 0);

    DECLARE @UserId INT = SCOPE_IDENTITY();
    INSERT INTO dbo.Wallets (UserId, Balance, Currency) VALUES (@UserId, 100, 'MAD');

    INSERT INTO dbo.Orders (UserId, AssetId, [Type], Quantity, Price, Total, [Status], CreatedAt)
    VALUES (@UserId, 1, 'Buy', 10, 100, 1000, 'Executed', SYSUTCDATETIME());

    ROLLBACK TRANSACTION;
    PRINT N'ERREUR : l''achat au-dessus du solde a été accepté.';
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0
        ROLLBACK TRANSACTION;
    PRINT N'Achat refusé par le trigger : ' + ERROR_MESSAGE();
END CATCH
GO

-- 6. Boucle WHILE sur les actifs
DECLARE @Id INT = (SELECT MIN(Id) FROM dbo.Assets);
WHILE @Id IS NOT NULL
BEGIN
    SELECT Id, Symbol, Name, Exchange FROM dbo.Assets WHERE Id = @Id;
    SET @Id = (SELECT MIN(Id) FROM dbo.Assets WHERE Id > @Id);
END
GO

-- 7. Curseur : dernier prix connu de chaque actif
DECLARE @Symbole NVARCHAR(20), @Prix DECIMAL(24,8);

DECLARE curseurPrix CURSOR LOCAL FAST_FORWARD FOR
    SELECT a.Symbol,
           (SELECT TOP (1) m.Price FROM dbo.MarketPrices AS m
            WHERE m.AssetId = a.Id ORDER BY m.CapturedAt DESC, m.Id DESC)
    FROM dbo.Assets AS a
    ORDER BY a.Symbol;

OPEN curseurPrix;
FETCH NEXT FROM curseurPrix INTO @Symbole, @Prix;
WHILE @@FETCH_STATUS = 0
BEGIN
    PRINT @Symbole + N' : ' + ISNULL(CONVERT(NVARCHAR(40), @Prix), N'aucun prix');
    FETCH NEXT FROM curseurPrix INTO @Symbole, @Prix;
END
CLOSE curseurPrix;
DEALLOCATE curseurPrix;
GO
