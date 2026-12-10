# Gestion Commerciale

Logiciel de gestion commerciale : clients, fournisseurs, articles et stock, devis, commandes, bons de livraison, factures, avoirs, règlements, caisse, tableau de bord, rapports (TVA, marges, balance âgée), export PDF et CSV.

## Contenu

- `web/index.html` : l'application, en un seul fichier (version en ligne). C'est la source principale.
- `app/` : la même application pour la version bureau, avec les polices et les bibliothèques PDF en local (générée par `sync.py`).
- `main.js`, `preload.js` : l'enveloppe Electron. Les données sont enregistrées dans `Documents\Gestion Commerciale\donnees.json`, avec une copie par jour dans `sauvegardes\`.
- `installer.nsi` : le script de l'installateur Windows (NSIS).

## Reconstruire l'installateur Windows

```bash
npm install
python3 sync.py            # copie web/index.html vers app/index.html (polices locales)
npx electron-builder --win dir --x64   # produit dist/win-unpacked
node seticon.mjs           # met l'icône sur l'exécutable (npm i --no-save resedit pe-library)
makensis installer.nsi     # produit dist/Gestion-Commerciale-Installation-<version>.exe
```

Sous Windows, `makensis` vient de NSIS (https://nsis.sourceforge.io).

## Version Windows native (C# .NET) — `dotnet/`

Depuis la version 2.0, le logiciel Windows est un vrai programme natif écrit en C# (.NET 10, WinForms) :

- interface classique : barre de menus, barre d'outils, barre de navigation, fenêtres multiples (MDI), barre d'état, raccourcis clavier (F2 clients, F3 articles, F6 factures, F7 devis, F8 vente comptoir, F9 règlements, F10 caisse, F11 tableau de bord, F12 états) ;
- base de données SQLite : `Documents\Gestion Commerciale\gestion.db`, avec une copie automatique chaque jour dans `sauvegardes\` ;
- PDF des pièces et relevés de compte (PDFsharp / MigraDoc), exports CSV pour Excel ;
- reprise automatique des données de la version 1.0 (`donnees.json`) et import des sauvegardes JSON de la version web.

La compilation, l'auto-test (`GestionCommerciale.exe --selftest resultat.txt`) et la création de l'installateur se font sur GitHub Actions (`.github/workflows/windows.yml`). L'installateur est publié dans les *Releases* du dépôt ; les captures de l'auto-test sont sur la branche `captures`.

Pour compiler sur un PC Windows : installez le SDK .NET 10, puis
`dotnet publish dotnet/GestionCommerciale -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -o publish`.

### Nouveautés 2.2 (adaptation au Maroc)

- Factures conformes à l'article 145 du CGI : brouillon `PROV-…`, numéro définitif continu à la validation, facture validée verrouillée (corrections par avoir), contrôle des mentions obligatoires (ICE, IF, RC, patente, ICE client, mode de paiement), empreinte SHA-256 chaînée et contrôle d'intégrité.
- Factures d'acompte (déduites automatiquement de la facture finale), abonnements (facturation récurrente), prospects et journal des échanges, grilles tarifaires par client / catégorie / quantité, contrôle des factures fournisseurs (commande / réception), relances e-mail à 3 niveaux (SMTP, mot de passe chiffré DPAPI).
- Liaison comptable : export des écritures (plan comptable marocain, journaux VT / AC / BQ / CA, comptes auxiliaires clients et fournisseurs) en CSV au format FEC, importable dans le logiciel `compta`.
- Facture électronique : export XML UBL 2.1 (format annoncé par la DGI ; décret et spécifications non encore publiés, le fichier sera adapté).

### Nouveautés 2.3

- Bons de retour clients (remise en stock, puis avoir), demandes de prix fournisseurs (transformables en commandes).
- Multi-dépôts (stock par dépôt, transferts), réapprovisionnement automatique (propositions et création des commandes fournisseurs par fournisseur, stock mini / maxi, quantités en commande).
- Mise à jour automatique des prix d'achat à la saisie des factures fournisseurs (prix moyen pondéré ou dernier prix), frais d'approche, prix de revient, taux de marge / de marque, calcul du prix de vente.
- Frais de port dans les pièces (TVA paramétrable, compte 7127 / 6142 en comptabilité, UBL).
- Écarts de règlement (soldés en 6588 / 7588, journal OD).
- Commerciaux : affectation des clients, commercial sur les pièces, ventes, marge et commissions par vendeur.
