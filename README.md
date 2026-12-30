# TradingPlatform

Plateforme de trading fictive en ASP.NET Core 10 : Blazor Server, SignalR, Entity Framework Core et SQL Server.

## Logiciels requis

- SDK .NET 10
- SQL Server (Express suffit), avec authentification Windows
- sqlcmd ou SQL Server Management Studio pour le script de l'exercice 5

## Installation

```
git clone https://github.com/Ibrahim-Ahidar/TradingPlatform-DotNet.git
cd TradingPlatform-DotNet
dotnet tool restore
dotnet build TradingPlatform.slnx
```

## Configuration de la base

La chaîne de connexion `TradingPlatformDB` se trouve dans `TradingPlatform/appsettings.json` :

```
Server=.\SQLEXPRESS01;Database=TradingPlatformDB;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=True
```

Remplacez `.\SQLEXPRESS01` par le nom de votre instance si nécessaire. L'application n'applique aucune migration au démarrage.

## Commandes de migration

```
dotnet ef database update --project TradingPlatform
```

Cette commande crée la base, les tables, les 10 actifs, la fonction, le trigger et les procédures stockées.

Script de l'exercice 5 (peut être relancé, ne laisse aucune donnée de test) :

```
sqlcmd -S .\SQLEXPRESS01 -E -C -I -f 65001 -i Database\scripts-exercice5.sql
```

## Lancement

```
dotnet run --project TradingPlatform --launch-profile http
```

Puis ouvrir http://localhost:5288 et créer un compte.

## Limites

- L'argent est fictif ; aucun ordre réel n'est transmis à un marché.
- Les prix viennent de l'API publique de Binance et du site casablanca-bourse.com. Si une source est indisponible, aucun prix n'est inventé et les ordres sur ses actifs sont refusés quand le dernier prix est trop ancien.
- Les prix en USDT sont convertis en dirhams à un taux fixe indicatif (`Trading:UsdtToMadRate`, 10,00).
- Un ordre à cours limité ne bloque ni solde ni actifs. Les fonds sont vérifiés à l'exécution : s'ils ne suffisent plus, l'ordre est annulé.
- `WalletTransactions` contient uniquement les dépôts et les retraits. Les achats et les ventes modifient aussi le solde et figurent dans l'historique des ordres.
