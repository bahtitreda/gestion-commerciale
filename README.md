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
