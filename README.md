# Gestion Commerciale (gescom)

Logiciel de gestion commerciale en ligne, au look « logiciel PC » : clients, prospects, fournisseurs, articles et stock (multi-dépôts), devis, commandes, bons de livraison, factures (validation conforme à l'art. 145 du CGI marocain), avoirs, acomptes, abonnements, règlements, relances, caisse, tableau de bord, statistiques, export comptable (FEC / plan comptable marocain), export UBL, PDF et CSV.

Version en ligne : https://copie-tetouan.com/gescom/ (PHP + MySQL).

## Contenu

- `web/index.html` : l'application, en un seul fichier. C'est la source principale.
- `web/lib/`, `web/fonts/` : bibliothèques PDF (jsPDF) et polices, servies en local.
- `web/gescom/` : le dossier à publier sur l'hébergement (`api.php`, `db.php`, `install.php`, `.htaccess`, `index.html` généré).
- `build-gescom.py` : régénère `web/gescom/index.html` à partir de `web/index.html` et copie `lib/` et `fonts/`.

## Multi-société

Chaque compte peut gérer plusieurs sociétés, comme les « dossiers » de Ciel :

- à la connexion, la société s'ouvre directement s'il n'y en a qu'une, sinon l'écran « Ouvrir une société » permet de choisir, créer, renommer ou supprimer ;
- dans le logiciel, le nom de la société ouverte est affiché dans le ruban (cliquez dessus, ou sur « Sociétés », pour en changer) ;
- chaque société a ses propres clients, articles, pièces, numérotation, règlements et paramètres ; une nouvelle société peut reprendre les paramètres, les articles et les tiers de la société ouverte ;
- chaque onglet du navigateur peut travailler sur une société différente.

Base de données : `gc_users` (comptes), `gc_societes` (sociétés de chaque compte), `gc_srows` (données, colonne `sid`). À la première ouverture après la mise à jour, les données de chaque compte (ancienne table `gc_rows`) sont recopiées dans sa première société ; `gc_rows` est conservée telle quelle comme copie de sécurité.

## Mise à jour du site

```bash
python3 build-gescom.py
```

Puis envoyez sur l'hébergement le contenu de `web/gescom/` **sauf** `config.php` et `.htaccess` (déjà en place, ils contiennent l'accès à la base).

Les anciennes versions Windows (C# .NET et Electron) ont été retirées du dépôt le 11/12/2026 ; leur code reste dans l'historique git.
