# Migration de TradingPlatform : Laravel vers ASP.NET Core

## Objectif
Reproduire la plateforme Laravel (dépôt Ibrahim-Ahidar/TradingPlatform) avec ASP.NET Core, Blazor Server, SignalR, EF Core et SQL Server (TradingPlatformDB), et ajouter les pages demandées par l'énoncé.

## Conservé de Laravel
- Actifs suivis : ATW, IAM, BCP, CSR, MNG, HPS (Casablanca) et BTCUSDT, ETHUSDT, BNBUSDT, SOLUSDT (Binance).
- Prix : API publique Binance (sans clé) et lecture de la page d'accueil de casablanca-bourse.com, mêmes sélecteurs et mêmes calculs.
- Bougies Binance, historique des prix, diffusion temps réel (Reverb devient SignalR).
- Inscription (portefeuille créé dans la même transaction), connexion, déconnexion, ordres achat/vente avec prix.
- Précisions décimales : prix (24,8), quantité et prix d'ordre (15,4), solde (18,2).

## Ajouté
Dépôt et retrait fictifs, historique, positions (Portfolio), exécution des ordres. Aucun argent réel, aucun ordre envoyé à une bourse.

## Règles des ordres
- Ordre au marché : exécuté tout de suite au dernier prix connu.
- Ordre avec prix limite : exécuté tout de suite si le prix du marché le permet, sinon « Pending » jusqu'à ce que le prix soit atteint ; annulable.
- Exécution = une transaction : ordre, solde, position. Solde ou quantité insuffisants : refus, ou annulation si l'ordre était en attente.
- Portefeuille en MAD. Les cryptos sont cotées en USDT : conversion au taux fixe de configuration, affiché à l'utilisateur.

## Approche et alternatives rejetées
Identity avec clés int et table Users ; IDbContextFactory ; rowversion sur Wallet et Portfolio. Rejeté : client SignalR .NET côté serveur (il ne porte pas le cookie de l'utilisateur) ; un petit client JS s'en charge. Rejeté : écraser le dépôt Laravel.

## Cas limites
Source de prix indisponible, prix absent ou trop ancien, double clic, deux ordres simultanés, retrait supérieur au solde, montants négatifs ou à plus de 2 décimales, culture fr-FR, accès aux données d'un autre utilisateur.

## Phases et preuves
1. Schéma : migration appliquée, tables, clés étrangères, trigger, procédures et fonction visibles.
2. Compte et portefeuille : inscription, connexion, dépôt, retrait, refus vérifiés.
3. Marché et temps réel : prix enregistrés et reçus par un client SignalR.
4. Ordres : achat, vente, refus, ordre en attente, annulation.
5. README : commandes identiques à celles exécutées.
