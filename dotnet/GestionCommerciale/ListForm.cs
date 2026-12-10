using System.Data;

namespace GestionCommerciale;

public class ListSpec
{
    public string Cle, Titre, Icone, Fill, Somme, NouveauTexte = "Nouveau";
    public Func<DataTable> Charger;
    public Action Nouveau;
    public Action<string> Ouvrir, Supprimer;
    public List<(string Texte, string Icone, Action<string> Action)> Extras = new();
    public Func<DataRow, Color?> Couleur;
}

/// Fenêtre de liste (fille MDI) : barre d'outils, recherche, grille triable.
public class ListForm : Form
{
    readonly ListSpec spec;
    readonly DataGridView g = new() { Dock = DockStyle.Fill, ReadOnly = true, AutoGenerateColumns = true };
    readonly ToolStripTextBox recherche = new() { Width = 260, BorderStyle = BorderStyle.FixedSingle };
    readonly ToolStripStatusLabel pied = new() { Spring = true, TextAlign = ContentAlignment.MiddleLeft };
    DataTable table;
    readonly Action onChange;

    public ListForm(ListSpec s)
    {
        spec = s;
        Text = s.Titre; Font = Theme.Police; KeyPreview = true; BackColor = Color.White;
        Icon = Icon.FromHandle(Theme.Icone(s.Icone ?? "accueil", 16).GetHicon());
        var band = new Label { Text = s.Titre, Dock = DockStyle.Top, Height = 38, Font = Theme.Titre, ForeColor = Color.White, BackColor = Theme.Bleu, Padding = new Padding(12, 0, 0, 0), TextAlign = ContentAlignment.MiddleLeft };
        var ts = new ToolStrip { GripStyle = ToolStripGripStyle.Hidden, Padding = new Padding(6, 3, 6, 3), BackColor = Color.FromArgb(236, 240, 245), ImageScalingSize = new Size(16, 16), RenderMode = ToolStripRenderMode.System };
        if (s.Nouveau != null) ts.Items.Add(new ToolStripButton(s.NouveauTexte + " (Inser)", Theme.Icone(s.Icone, 16), (o, e) => s.Nouveau()) { DisplayStyle = ToolStripItemDisplayStyle.ImageAndText });
        if (s.Ouvrir != null) ts.Items.Add(new ToolStripButton("Modifier (Entrée)", null, (o, e) => Act(s.Ouvrir)));
        if (s.Supprimer != null) ts.Items.Add(new ToolStripButton("Supprimer (Suppr)", null, (o, e) => Act(s.Supprimer)));
        if (s.Extras.Count > 0) ts.Items.Add(new ToolStripSeparator());
        foreach (var x in s.Extras) { var xx = x; ts.Items.Add(new ToolStripButton(xx.Texte, xx.Icone != null ? Theme.Icone(xx.Icone, 16) : null, (o, e) => Act(xx.Action, true))); }
        ts.Items.Add(new ToolStripSeparator());
        ts.Items.Add(new ToolStripButton("Exporter (Excel)", null, (o, e) => Exporter()));
        ts.Items.Add(new ToolStripButton("Actualiser (F5)", null, (o, e) => Recharger()));
        ts.Items.Add(new ToolStripSeparator());
        ts.Items.Add(new ToolStripLabel("Rechercher :"));
        ts.Items.Add(recherche);
        recherche.TextChanged += (o, e) => Filtrer();
        recherche.KeyDown += (o, e) => { if (e.KeyCode == Keys.Down || e.KeyCode == Keys.Enter) { g.Focus(); e.SuppressKeyPress = true; } };
        Theme.Grid(g);
        g.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        g.CellDoubleClick += (o, e) => { if (e.RowIndex >= 0 && s.Ouvrir != null) Act(s.Ouvrir); };
        g.DataBindingComplete += (o, e) => Styler();
        var ss = new StatusStrip { SizingGrip = false, BackColor = Color.FromArgb(236, 240, 245) };
        ss.Items.Add(pied);
        Controls.Add(g); Controls.Add(ts); Controls.Add(band); Controls.Add(ss);
        KeyDown += (o, e) =>
        {
            if (e.KeyCode == Keys.Enter && g.Focused && s.Ouvrir != null) { Act(s.Ouvrir); e.Handled = true; e.SuppressKeyPress = true; }
            else if (e.KeyCode == Keys.Delete && g.Focused && s.Supprimer != null) { Act(s.Supprimer); e.Handled = true; }
            else if ((e.KeyCode == Keys.Insert || (e.Control && e.KeyCode == Keys.N)) && s.Nouveau != null) { s.Nouveau(); e.Handled = true; }
            else if (e.KeyCode == Keys.F5) { Recharger(); e.Handled = true; }
            else if (e.Control && e.KeyCode == Keys.F) { recherche.Focus(); e.Handled = true; }
        };
        onChange = () => { if (!IsDisposed) Recharger(); };
        Data.Changed += onChange;
        FormClosed += (o, e) => Data.Changed -= onChange;
        Recharger();
    }

    string Courant() => g.CurrentRow?.DataBoundItem is DataRowView v ? v.Row["Id"]?.ToString() : null;

    void Act(Action<string> a, bool sansSelection = false)
    {
        var id = Courant();
        if (id == null && !sansSelection) return;
        a(id);
    }

    public void Recharger()
    {
        var id = Courant();
        var sort = (g.DataSource as DataView)?.Sort;
        int first = g.FirstDisplayedScrollingRowIndex;
        table = spec.Charger();
        var s = new DataColumn("_s", typeof(string));
        table.Columns.Add(s);
        foreach (DataRow r in table.Rows) r["_s"] = string.Join(" ", r.ItemArray.Select(x => Convert.ToString(x))).ToLowerInvariant();
        var view = new DataView(table) { Sort = sort ?? "" };
        g.DataSource = view;
        Filtrer();
        if (id != null)
            foreach (DataGridViewRow r in g.Rows)
                if (r.DataBoundItem is DataRowView v && v.Row["Id"].ToString() == id) { g.CurrentCell = r.Cells.Cast<DataGridViewCell>().First(c => c.Visible); break; }
        if (first >= 0 && first < g.RowCount) try { g.FirstDisplayedScrollingRowIndex = first; } catch { }
    }

    void Filtrer()
    {
        if (g.DataSource is not DataView v) return;
        var t = recherche.Text.Trim().ToLowerInvariant().Replace("'", "''").Replace("[", "[[]").Replace("*", "[*]").Replace("%", "[%]");
        v.RowFilter = t == "" ? "" : $"_s LIKE '%{t}%'";
        var txt = $"{v.Count} élément{(v.Count > 1 ? "s" : "")}";
        if (spec.Somme != null && table.Columns.Contains(spec.Somme))
            txt += $"    {(spec.Somme.StartsWith("Total") ? "" : "Total ")}{spec.Somme} : {Gc.M(v.Cast<DataRowView>().Sum(r => r[spec.Somme] is decimal d ? d : 0))}";
        pied.Text = txt;
    }

    void Styler()
    {
        foreach (DataGridViewColumn c in g.Columns)
        {
            c.SortMode = DataGridViewColumnSortMode.Automatic;
            if (c.Name == "Id" || c.Name == "_s") { c.Visible = false; continue; }
            var t = table.Columns[c.Name].DataType;
            if (t == typeof(decimal)) { c.DefaultCellStyle.Format = "N2"; c.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight; c.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleRight; c.FillWeight = 90; }
            else if (t == typeof(double)) { c.DefaultCellStyle.Format = "0.###"; c.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight; c.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleRight; c.FillWeight = 70; }
            else if (t == typeof(DateTime)) { c.DefaultCellStyle.Format = "dd/MM/yyyy"; c.FillWeight = 75; }
            else c.FillWeight = 100;
            if (c.Name == spec.Fill) c.FillWeight = 220;
        }
        if (spec.Couleur != null)
            foreach (DataGridViewRow r in g.Rows)
                if (r.DataBoundItem is DataRowView v && spec.Couleur(v.Row) is Color col) r.DefaultCellStyle.ForeColor = col;
    }

    void Exporter()
    {
        var cols = g.Columns.Cast<DataGridViewColumn>().Where(c => c.Visible).OrderBy(c => c.DisplayIndex).ToList();
        var lignes = new List<string[]> { cols.Select(c => c.HeaderText).ToArray() };
        foreach (DataGridViewRow r in g.Rows)
            lignes.Add(cols.Select(c => r.Cells[c.Index].Value switch { decimal d => d.ToString("0.00"), DateTime dt => dt.ToString("dd/MM/yyyy"), var o => Convert.ToString(o) }).ToArray());
        Theme.ExporterCsv(this, Fiches.Safe(spec.Titre), lignes);
    }
}

/// Définition de toutes les listes du logiciel.
public static class Listes
{
    static DataTable T(params (string n, Type t)[] cols)
    {
        var d = new DataTable();
        d.Columns.Add("Id", typeof(string));
        foreach (var c in cols) d.Columns.Add(c.n, c.t);
        return d;
    }
    static readonly Type S = typeof(string), M = typeof(decimal), D = typeof(DateTime), Q = typeof(double);

    public static ListSpec Tiers(IWin32Window owner, bool client, bool prospects = false)
    {
      var spec = new ListSpec
      {
        Cle = prospects ? "prospects" : client ? "clients" : "fournisseurs", Titre = prospects ? "Prospects" : client ? "Clients" : "Fournisseurs", Icone = client ? "clients" : "fournisseurs", Fill = "Nom", Somme = prospects ? null : "Solde",
        NouveauTexte = prospects ? "Nouveau prospect" : client ? "Nouveau client" : "Nouveau fournisseur",
        Charger = () =>
        {
            var d = prospects ? T(("Code", S), ("Nom", S), ("Ville", S), ("Téléphone", S), ("E-mail", S), ("Dernier échange", D), ("Devis", Q))
                              : T(("Code", S), ("Nom", S), ("Ville", S), ("Téléphone", S), ("E-mail", S), ("ICE", S), ("Catégorie", S), ("Solde", M));
            foreach (var t in Data.Tiers.Where(x => x.Client == client && (!client || x.Prospect == prospects)).OrderBy(x => x.Nom))
            {
                if (prospects)
                {
                    var der = Data.Echanges.Where(e => e.TiersId == t.Id).Select(e => (DateTime?)e.Date).Max();
                    d.Rows.Add(t.Id, t.Code, t.Nom, t.Ville, t.Tel, t.Email, der.HasValue ? der.Value : DBNull.Value, (double)Data.Pieces.Count(p => p.TiersId == t.Id && p.Type == TypePiece.DV));
                }
                else d.Rows.Add(t.Id, t.Code, t.Nom, t.Ville, t.Tel, t.Email, t.ICE, t.CategorieTarif, Gc.Solde(t));
            }
            return d;
        },
        Nouveau = () => Fiches.Tiers(owner, null, client, prospects),
        Ouvrir = id => Fiches.Tiers(owner, Data.TiersById(id), client),
        Supprimer = id =>
        {
            var t = Data.TiersById(id);
            if (Data.Pieces.Any(p => p.TiersId == id) || Data.Reglements.Any(r => r.TiersId == id)) { Theme.Erreur(owner, "Ce tiers a des pièces ou des règlements : suppression impossible."); return; }
            if (Theme.Confirmer(owner, $"Supprimer « {t.Nom} » ?")) Data.Delete(t);
        },
        Couleur = r => !prospects && r["Solde"] is decimal d && d > 0.005m && client ? Theme.Alerte : null
      };
      if (!prospects) spec.Extras.Add(("Relevé PDF", "etats", id => { var t = Data.TiersById(id); if (t != null) Theme.ExporterPdf(owner, "Releve-" + Fiches.Safe(t.Nom), f => Pdf.Releve(t, f)); }));
      spec.Extras.Add((client ? "Nouveau devis" : "Nouvelle commande", client ? "devis" : "achats", id => PieceForm.Ouvrir(owner, Gc.Nouvelle(client ? TypePiece.DV : TypePiece.CF, id ?? ""))));
      if (!prospects) spec.Extras.Add(("Nouvelle facture", "factures", id => PieceForm.Ouvrir(owner, Gc.Nouvelle(client ? TypePiece.FA : TypePiece.FF, id ?? ""))));
      if (client) spec.Extras.Add(("Échanges", "clients", id => { if (id != null) Outils.Dialogue(owner, Echanges(owner, id)); }));
      if (prospects) spec.Extras.Add(("Convertir en client", "clients", id => { var t = Data.TiersById(id); if (t != null && Theme.Confirmer(owner, $"Passer « {t.Nom} » en client ?")) { t.Prospect = false; Data.Save(t); } }));
      return spec;
    }

    public static ListSpec Echanges(IWin32Window owner, string tiersId = null) => new()
    {
        Cle = "echanges" + tiersId, Titre = tiersId == null ? "Journal des échanges clients" : "Échanges : " + Data.TiersById(tiersId)?.Nom, Icone = "clients", Fill = "Objet", NouveauTexte = "Nouvel échange",
        Charger = () =>
        {
            var d = T(("Date", D), ("Client", S), ("Type", S), ("Objet", S), ("Pièce", S), ("Compte rendu", S));
            foreach (var e in Data.Echanges.Where(e => tiersId == null || e.TiersId == tiersId).OrderByDescending(e => e.Date))
                d.Rows.Add(e.Id, e.Date, Data.TiersById(e.TiersId)?.Nom ?? "—", e.Genre, e.Objet, Data.PieceById(e.PieceId)?.Numero ?? "", (e.Notes ?? "").Replace("\n", " "));
            return d;
        },
        Nouveau = () => Fiches.Echange(owner, null, tiersId),
        Ouvrir = id => Fiches.Echange(owner, Data.Echanges.FirstOrDefault(e => e.Id == id), tiersId),
        Supprimer = id => { var e = Data.Echanges.FirstOrDefault(x => x.Id == id); if (e != null && Theme.Confirmer(owner, "Supprimer cet échange ?")) Data.Delete(e); },
        Couleur = r => r["Type"] as string == "Relance" ? Theme.Alerte : null
    };

    public static ListSpec Commerciaux(IWin32Window owner) => new()
    {
        Cle = "commerciaux", Titre = "Commerciaux", Icone = "clients", Fill = "Nom", NouveauTexte = "Nouveau commercial", Somme = "CA HT de l'année",
        Charger = () =>
        {
            var d = T(("Nom", S), ("Téléphone", S), ("E-mail", S), ("Clients", Q), ("Commission %", Q), ("CA HT de l'année", M), ("Commission", M), ("Actif", S));
            var R = Gc.Etats(new DateTime(DateTime.Today.Year, 1, 1), DateTime.Today);
            foreach (var c in Data.Commerciaux.OrderBy(c => c.Nom))
            {
                var x = R.ParCommercial.FirstOrDefault(v => v.Commercial == c.Nom);
                d.Rows.Add(c.Id, c.Nom, c.Tel, c.Email, (double)Data.Tiers.Count(t => t.CommercialId == c.Id), (double)c.Commission, x.HT, x.Commission, c.Actif ? "Oui" : "Non");
            }
            return d;
        },
        Nouveau = () => Fiches.Commercial(owner, null),
        Ouvrir = id => Fiches.Commercial(owner, Data.CommercialById(id)),
        Couleur = r => r["Actif"] as string == "Non" ? Color.Gray : null
    };

    public static ListSpec Abonnements(IWin32Window owner) => new()
    {
        Cle = "abonnements", Titre = "Abonnements (facturation récurrente)", Icone = "factures", Fill = "Libellé", NouveauTexte = "Nouvel abonnement", Somme = "Montant HT",
        Charger = () =>
        {
            var d = T(("Client", S), ("Libellé", S), ("Périodicité", S), ("Prochaine facture", D), ("Fin", D), ("Montant HT", M), ("Factures", Q), ("Actif", S));
            foreach (var a in Data.Abonnements.OrderBy(a => a.ProchaineDate))
                d.Rows.Add(a.Id, Data.TiersById(a.TiersId)?.Nom ?? "—", a.Libelle, a.Periodicite, a.ProchaineDate, a.DateFin.HasValue ? a.DateFin.Value : DBNull.Value, Gc.Tot(new Piece { Lignes = a.GetLignes() }).HT, (double)Data.Pieces.Count(p => p.AbonnementId == a.Id), a.Actif ? "Oui" : "Non");
            return d;
        },
        Nouveau = () => Fiches.Abonnement(owner, null),
        Ouvrir = id => Fiches.Abonnement(owner, Data.Abonnements.FirstOrDefault(a => a.Id == id)),
        Supprimer = id => { var a = Data.Abonnements.FirstOrDefault(x => x.Id == id); if (a != null && Theme.Confirmer(owner, "Supprimer cet abonnement ? Les factures déjà créées sont conservées.")) Data.Delete(a); },
        Extras = { ("Générer les factures échues", "factures", id => Outils.GenererAbonnements(owner)) },
        Couleur = r => r["Actif"] as string == "Non" ? (Color?)Color.Gray : r["Prochaine facture"] is DateTime dt && dt <= DateTime.Today ? Theme.Alerte : null
    };

    public static ListSpec Articles(IWin32Window owner) => new()
    {
        Cle = "articles", Titre = "Articles", Icone = "articles", Fill = "Désignation", NouveauTexte = "Nouvel article",
        Charger = () =>
        {
            var d = T(("Référence", S), ("Désignation", S), ("Famille", S), ("Prix achat HT", M), ("Prix revient", M), ("Prix vente HT", M), ("Taux marque %", Q), ("TVA %", Q), ("Stock", Q), ("Stock mini", Q), ("Valeur stock", M), ("_alerte", typeof(bool)));
            foreach (var a in Data.Articles.OrderBy(x => x.Ref))
            {
                var st = Gc.Stock(a);
                d.Rows.Add(a.Id, a.Ref, a.Designation, a.Famille, a.PrixAchat, Gc.R2(a.PrixRevient), a.PrixVente, (double)Gc.Marges(a).TauxMarque, (double)a.Tva, a.EstService ? DBNull.Value : (double)st, a.EstService ? DBNull.Value : (double)a.StockMin, a.EstService ? 0m : Gc.R2(Math.Max(0, st) * a.PrixRevient), !a.EstService && st <= a.StockMin);
            }
            return d;
        },
        Somme = "Valeur stock",
        Nouveau = () => Fiches.Article(owner, null),
        Ouvrir = id => Fiches.Article(owner, Data.ArticleById(id)),
        Supprimer = id =>
        {
            var a = Data.ArticleById(id);
            if (Data.Pieces.Any(p => p.Lignes.Any(l => l.ArticleId == id))) { Theme.Erreur(owner, "Cet article est utilisé dans des pièces : suppression impossible."); return; }
            if (Theme.Confirmer(owner, $"Supprimer l'article « {a.Designation} » ?")) { foreach (var m in Data.Mvts.Where(m => m.ArticleId == id).ToList()) Data.Delete(m); Data.Delete(a); }
        },
        Extras = { ("Ajustement / inventaire…", "stock", id => Fiches.Mvt(owner)), ("Réapprovisionnement…", "achats", id => Outils.Reappro(owner)) },
        Couleur = r => r["_alerte"] is true ? Theme.Alerte : null
    };

    public static ListSpec Pieces(IWin32Window owner, TypePiece type)
    {
        var i = type.I();
        var spec = new ListSpec
        {
            Cle = "pieces-" + type, Titre = i.Pluriel, Icone = type switch { TypePiece.DV or TypePiece.DF => "devis", TypePiece.FA or TypePiece.AV or TypePiece.AC => "factures", TypePiece.BL or TypePiece.BC or TypePiece.RT => "bl", _ => "achats" },
            Fill = i.Vente ? "Client" : "Fournisseur", Somme = "Total TTC", NouveauTexte = "Nouveau" + (i.Feminin ? "elle " : " ") + i.Nom.ToLowerInvariant(),
            Charger = () =>
            {
                var cols = new List<(string, Type)> { ("Numéro", S), ("Date", D), (i.Vente ? "Client" : "Fournisseur", S), ("Référence", S), ("Total HT", M), ("TVA", M), ("Total TTC", M) };
                if (i.Payable) { cols.Add(("Échéance", D)); cols.Add(("Reste dû", M)); }
                if (type == TypePiece.FF) cols.Add(("Contrôle", S));
                cols.Add(("Statut", S));
                var d = T(cols.ToArray());
                foreach (var p in Data.Pieces.Where(p => p.Type == type).OrderByDescending(p => p.Date).ThenByDescending(p => p.Numero))
                {
                    var t = Gc.Tot(p);
                    var vals = new List<object> { p.Id, p.Numero, p.Date, Gc.NomTiers(p), p.Reference, t.HT, t.TVA, t.TTC };
                    if (i.Payable) { vals.Add(p.Echeance.HasValue ? p.Echeance.Value : DBNull.Value); vals.Add(p.Brouillon ? 0m : Gc.Reste(p)); }
                    if (type == TypePiece.FF) vals.Add(Gc.EtatControle(p));
                    vals.Add(Gc.Statut(p).Texte);
                    d.Rows.Add(vals.ToArray());
                }
                return d;
            },
            Nouveau = () => PieceForm.Ouvrir(owner, Gc.Nouvelle(type)),
            Ouvrir = id => { var p = Data.PieceById(id); if (p != null) PieceForm.Ouvrir(owner, p); },
            Supprimer = id =>
            {
                var p = Data.PieceById(id);
                if (Types.Facture(p.Type) && !p.Brouillon) { Theme.Erreur(owner, "Une facture validée ne peut pas être supprimée (numérotation continue obligatoire). Pour l'annuler, établissez un avoir."); return; }
                if (Gc.Enfants(p).Count > 0) { Theme.Erreur(owner, "Cette pièce a été transformée : supprimez d'abord les pièces qui en sont issues."); return; }
                if (Data.Reglements.Any(r => r.PieceId == id)) { Theme.Erreur(owner, "Des règlements sont liés à cette pièce : supprimez-les d'abord."); return; }
                if (Theme.Confirmer(owner, $"Supprimer {p.Info.Nom.ToLowerInvariant()} {p.Numero} ?")) Data.Delete(p);
            },
            Couleur = r => r["Statut"] as string switch { "En retard" => Theme.Alerte, "Payée" => Color.FromArgb(30, 120, 40), "Brouillon" => Color.Gray, _ => null }
        };
        spec.Extras.Add(("Imprimer / PDF", "etats", id => { var p = Data.PieceById(id); if (p != null) Theme.ExporterPdf(owner, p.Numero, f => Pdf.Piece(p, f)); }));
        if (i.Payable) spec.Extras.Add(("Règlement…", "reglements", id => { var p = Data.PieceById(id); if (p == null) return; if (p.Brouillon) Theme.Erreur(owner, "Validez d'abord la facture."); else Fiches.Reglement(owner, null, i.Vente, p); }));
        if (Types.Facture(type))
        {
            spec.Extras.Add(("Valider", "factures", id =>
            {
                var p = Data.PieceById(id);
                if (p == null || !p.Brouillon) return;
                if (!Theme.Confirmer(owner, $"Valider {p.Info.Nom.ToLowerInvariant()} {p.Numero} ? Elle recevra son numéro définitif et ne pourra plus être modifiée.")) return;
                var e = Gc.ValiderFacture(p); if (e != null) Theme.Erreur(owner, e);
            }));
            spec.Extras.Add(("XML (UBL)", "etats", id => { var p = Data.PieceById(id); if (p != null) Outils.ExportUbl(owner, p); }));
        }
        return spec;
    }

    public static ListSpec Reglements(IWin32Window owner) => new()
    {
        Cle = "reglements", Titre = "Règlements", Icone = "reglements", Fill = "Tiers", NouveauTexte = "Encaisser un client",
        Charger = () =>
        {
            var d = T(("Date", D), ("Sens", S), ("Tiers", S), ("Pièce", S), ("Mode", S), ("Référence", S), ("Montant", M));
            foreach (var r in Data.Reglements.OrderByDescending(r => r.Date))
                d.Rows.Add(r.Id, r.Date, r.Vente ? "Encaissement" : "Décaissement", Data.TiersById(r.TiersId)?.Nom ?? "—", Data.PieceById(r.PieceId)?.Numero ?? "Acompte", r.Mode, r.Reference, r.Montant);
            return d;
        },
        Nouveau = () => Fiches.Reglement(owner, null, true),
        Ouvrir = id => Fiches.Reglement(owner, Data.Reglements.FirstOrDefault(r => r.Id == id), true),
        Supprimer = id => { var r = Data.Reglements.FirstOrDefault(x => x.Id == id); if (r != null && Theme.Confirmer(owner, "Supprimer ce règlement ?")) Data.Delete(r); },
        Extras = { ("Payer un fournisseur…", "achats", id => Fiches.Reglement(owner, null, false)) },
        Couleur = r => r["Sens"] as string == "Décaissement" ? Theme.Alerte : null
    };

    public static ListSpec Mouvements(IWin32Window owner) => new()
    {
        Cle = "mvts", Titre = "Mouvements de stock", Icone = "stock", Fill = "Origine", NouveauTexte = "Ajustement / inventaire",
        Charger = () =>
        {
            var d = T(("Date", D), ("Référence", S), ("Article", S), ("Origine", S), ("Dépôt", S), ("Quantité", Q));
            foreach (var p in Data.Pieces.Where(p => p.MvtStock && p.Info.Stock != 0 && !p.Brouillon))
                foreach (var l in p.Lignes.Where(l => l.ArticleId != ""))
                {
                    var a = Data.ArticleById(l.ArticleId);
                    d.Rows.Add("p:" + p.Id, p.Date, a?.Ref ?? "", a?.Designation ?? l.Designation, $"{p.Info.Nom} {p.Numero} · {Gc.NomTiers(p)}", Gc.NomDepot(p.Depot), (double)(p.Info.Stock * l.Qte));
                }
            foreach (var m in Data.Mvts) { var a = Data.ArticleById(m.ArticleId); d.Rows.Add("m:" + m.Id, m.Date, a?.Ref ?? "", a?.Designation ?? "", m.Motif, Gc.NomDepot(m.Depot), (double)m.Qte); }
            d.DefaultView.Sort = "Date DESC";
            return d.DefaultView.ToTable();
        },
        Nouveau = () => Fiches.Mvt(owner),
        Ouvrir = id => { if (id.StartsWith("p:")) { var p = Data.PieceById(id[2..]); if (p != null) PieceForm.Ouvrir(owner, p); } },
        Supprimer = id =>
        {
            if (!id.StartsWith("m:")) { Theme.Erreur(owner, "Ce mouvement vient d'une pièce : modifiez ou supprimez la pièce."); return; }
            var m = Data.Mvts.FirstOrDefault(x => x.Id == id[2..]);
            if (m != null && Theme.Confirmer(owner, "Supprimer cet ajustement de stock ?")) Data.Delete(m);
        },
        Couleur = r => r["Quantité"] is double q && q < 0 ? Theme.Alerte : Color.FromArgb(30, 120, 40)
    };

    public static ListSpec Caisse(IWin32Window owner, Action venteComptoir) => new()
    {
        Cle = "caisse", Titre = "Caisse", Icone = "caisse", Fill = "Libellé", NouveauTexte = "Entrée de caisse",
        Charger = () =>
        {
            var d = T(("Date", D), ("Libellé", S), ("Entrée", M), ("Sortie", M), ("Solde", M));
            decimal b = Data.Societe.FondCaisse;
            var rows = new List<object[]>();
            foreach (var l in Gc.JournalCaisse())
            {
                b += l.Montant;
                rows.Add(new object[] { l.OpId ?? "auto:" + Guid.NewGuid().ToString("N"), l.Date, l.Libelle + (l.OpId == null ? "  (auto)" : ""), l.Montant > 0 ? l.Montant : DBNull.Value, l.Montant < 0 ? -l.Montant : DBNull.Value, Gc.R2(b) });
            }
            for (int k = rows.Count - 1; k >= 0; k--) d.Rows.Add(rows[k]);
            return d;
        },
        Nouveau = () => Fiches.OpCaisse(owner, null, 1),
        Ouvrir = id => { var o = Data.Caisse.FirstOrDefault(x => x.Id == id); if (o != null) Fiches.OpCaisse(owner, o, 1); else Theme.Info(owner, "Cette ligne vient d'un règlement en espèces : modifiez-la depuis les règlements."); },
        Extras = { ("Sortie de caisse…", "reglements", id => Fiches.OpCaisse(owner, null, -1)), ("Vente comptoir…", "caisse", id => venteComptoir()) },
    };
}
