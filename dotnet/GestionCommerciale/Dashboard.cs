using System.Drawing.Drawing2D;

namespace GestionCommerciale;

public class DashboardForm : Form
{
    readonly MainForm main;
    readonly FlowLayoutPanel kpis = new() { Dock = DockStyle.Top, Height = 104, Padding = new Padding(10, 10, 10, 0), BackColor = Theme.Fond, WrapContents = false, AutoScroll = true };
    readonly Panel chart = new() { Dock = DockStyle.Fill, BackColor = Color.White };
    readonly DataGridView gRetard = new() { Dock = DockStyle.Fill, ReadOnly = true, AutoGenerateColumns = false };
    readonly DataGridView gTop = new() { Dock = DockStyle.Fill, ReadOnly = true, AutoGenerateColumns = false };
    readonly DataGridView gStock = new() { Dock = DockStyle.Fill, ReadOnly = true, AutoGenerateColumns = false };
    readonly List<string> retardIds = new();
    List<(string Label, decimal V)> mois = new();
    readonly Action onChange;

    public DashboardForm(MainForm m)
    {
        main = m;
        Text = "Tableau de bord"; Font = Theme.Police; BackColor = Theme.Fond;
        Icon = Icon.FromHandle(Theme.Icone("accueil", 16).GetHicon());
        var band = new Label { Dock = DockStyle.Top, Height = 38, Font = Theme.Titre, ForeColor = Color.White, BackColor = Theme.Bleu, Padding = new Padding(12, 0, 0, 0), TextAlign = ContentAlignment.MiddleLeft };
        band.Text = "Tableau de bord · " + DateTime.Today.ToString("dddd d MMMM yyyy");

        var actions = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 44, Padding = new Padding(10, 6, 10, 0), BackColor = Theme.Fond };
        void A(string t, string ico, Action a)
        {
            var b = new Button { Text = "  " + t, Image = Theme.Icone(ico, 20), ImageAlign = ContentAlignment.MiddleLeft, TextImageRelation = TextImageRelation.ImageBeforeText, AutoSize = true, Height = 32, BackColor = Color.White, FlatStyle = FlatStyle.Flat };
            b.FlatAppearance.BorderColor = Theme.Ligne;
            b.Click += (s, e) => a(); actions.Controls.Add(b);
        }
        A("Nouveau devis", "devis", () => PieceForm.Ouvrir(main, Gc.Nouvelle(TypePiece.DV)));
        A("Nouvelle facture", "factures", () => PieceForm.Ouvrir(main, Gc.Nouvelle(TypePiece.FA)));
        A("Vente comptoir", "caisse", main.VenteComptoir);
        A("Encaisser", "reglements", () => Fiches.Reglement(main, null, true));
        A("Nouveau client", "clients", () => Fiches.Tiers(main, null, true));
        A("Nouvel article", "articles", () => Fiches.Article(main, null));

        foreach (var g in new[] { gRetard, gTop, gStock }) Theme.Grid(g);
        gRetard.Columns.Add(Theme.Col("No", "Facture", 110)); gRetard.Columns.Add(Theme.Col("Cl", "Client", 160, fill: true)); gRetard.Columns.Add(Theme.Col("Ech", "Échéance", 90)); gRetard.Columns.Add(Theme.Col("J", "Retard", 70)); gRetard.Columns.Add(Theme.Col("R", "Reste dû", 110, true));
        gTop.Columns.Add(Theme.Col("Cl", "Client", 160, fill: true)); gTop.Columns.Add(Theme.Col("CA", "CA HT", 120, true));
        gStock.Columns.Add(Theme.Col("Art", "Article", 160, fill: true)); gStock.Columns.Add(Theme.Col("St", "Stock", 70, true)); gStock.Columns.Add(Theme.Col("Mi", "Minimum", 70, true));
        gRetard.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0 && e.RowIndex < retardIds.Count) { var p = Data.PieceById(retardIds[e.RowIndex]); if (p != null) PieceForm.Ouvrir(main, p); } };

        GroupBox Box(string t, Control c) { var b = new GroupBox { Text = t, Dock = DockStyle.Fill, Font = Theme.Gras, Padding = new Padding(6), BackColor = Color.White }; c.Font = Theme.Police; b.Controls.Add(c); return b; }
        var grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2, Padding = new Padding(10), BackColor = Theme.Fond };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60)); grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40));
        grid.RowStyles.Add(new RowStyle(SizeType.Percent, 55)); grid.RowStyles.Add(new RowStyle(SizeType.Percent, 45));
        grid.Controls.Add(Box("Chiffre d'affaires HT des 12 derniers mois", chart), 0, 0);
        grid.Controls.Add(Box("Meilleurs clients de l'année", gTop), 1, 0);
        grid.Controls.Add(Box("Factures en retard (double-clic pour ouvrir)", gRetard), 0, 1);
        grid.Controls.Add(Box("Alertes de stock", gStock), 1, 1);
        chart.Paint += DessinerGraphe;
        chart.Resize += (s, e) => chart.Invalidate();

        Controls.Add(grid); Controls.Add(actions); Controls.Add(kpis); Controls.Add(band);
        onChange = () => { if (!IsDisposed) Charger(); };
        Data.Changed += onChange;
        FormClosed += (s, e) => Data.Changed -= onChange;
        Charger();
    }

    void Kpi(string titre, string val, string sous, Color c)
    {
        var p = new Panel { Width = 215, Height = 84, BackColor = Color.White, Margin = new Padding(0, 0, 10, 0) };
        p.Paint += (s, e) => { using var br = new SolidBrush(c); e.Graphics.FillRectangle(br, 0, 0, 5, p.Height); using var pen = new Pen(Theme.Ligne); e.Graphics.DrawRectangle(pen, 0, 0, p.Width - 1, p.Height - 1); };
        p.Controls.Add(new Label { Text = titre, Location = new Point(14, 8), AutoSize = true, ForeColor = Color.DimGray });
        p.Controls.Add(new Label { Text = val, Location = new Point(12, 28), AutoSize = true, Font = new Font("Segoe UI Semibold", 14f), ForeColor = Color.FromArgb(25, 35, 55) });
        p.Controls.Add(new Label { Text = sous, Location = new Point(14, 60), AutoSize = true, ForeColor = c });
        kpis.Controls.Add(p);
    }

    void Charger()
    {
        var today = DateTime.Today;
        var ventes = Data.Pieces.Where(p => (p.Type is TypePiece.FA or TypePiece.AV or TypePiece.AC) && !p.Brouillon).ToList();
        decimal Ca(Func<Piece, bool> f) => Gc.R2(ventes.Where(f).Sum(p => Gc.Signe(p) * Gc.Tot(p).HT));
        var debutMois = new DateTime(today.Year, today.Month, 1);
        var caMois = Ca(p => p.Date >= debutMois && p.Date <= today.AddDays(1));
        var caPrec = Ca(p => p.Date >= debutMois.AddMonths(-1) && p.Date < debutMois);
        var caAn = Ca(p => p.Date.Year == today.Year);
        var impayees = Data.Pieces.Where(p => p.Type is TypePiece.FA or TypePiece.AC && !p.Brouillon && Gc.Reste(p) > 0.005m).ToList();
        var retards = impayees.Where(p => p.Echeance.HasValue && p.Echeance.Value < today).OrderBy(p => p.Echeance).ToList();
        var dette = Data.Pieces.Where(p => p.Type == TypePiece.FF).Sum(p => Math.Max(0, Gc.Reste(p)));
        var devis = Data.Pieces.Where(p => p.Type == TypePiece.DV && Gc.Enfants(p).Count == 0 && p.Etat != "Refusé").ToList();

        kpis.SuspendLayout();
        kpis.Controls.Clear();
        var delta = caPrec != 0 ? $"{(caMois - caPrec) / Math.Abs(caPrec) * 100:+0;-0} % vs mois précédent" : "";
        Kpi("CA du mois (HT)", Gc.M(caMois), delta, Theme.Bleu);
        Kpi("CA de l'année (HT)", Gc.M(caAn), today.Year.ToString(), Color.FromArgb(40, 150, 80));
        Kpi("À encaisser", Gc.M(impayees.Sum(Gc.Reste)), $"{retards.Count} facture(s) en retard", retards.Count > 0 ? Theme.Alerte : Color.DimGray);
        Kpi("À payer fournisseurs", Gc.M(dette), "", Color.FromArgb(150, 100, 60));
        Kpi("Solde de caisse", Gc.M(Gc.SoldeCaisse()), "", Color.FromArgb(210, 170, 40));
        Kpi("Devis en cours", devis.Count.ToString(), Gc.M(devis.Sum(p => Gc.Tot(p).HT)) + " HT", Color.FromArgb(70, 160, 160));
        kpis.ResumeLayout();

        mois = Enumerable.Range(0, 12).Select(i => debutMois.AddMonths(i - 11)).Select(d => (d.ToString("MMM", new System.Globalization.CultureInfo("fr-FR")).TrimEnd('.'), Ca(p => p.Date.Year == d.Year && p.Date.Month == d.Month))).ToList();
        chart.Invalidate();

        gRetard.Rows.Clear(); retardIds.Clear();
        foreach (var p in retards.Take(50)) { gRetard.Rows.Add(p.Numero, Gc.NomTiers(p), p.Echeance.Value.ToString("dd/MM/yyyy"), (today - p.Echeance.Value).Days + " j", Gc.Reste(p)); retardIds.Add(p.Id); }
        gTop.Rows.Clear();
        foreach (var x in ventes.Where(p => p.Date.Year == today.Year).GroupBy(p => p.TiersId).Select(g => (Nom: Data.TiersById(g.Key)?.Nom ?? "—", V: g.Sum(p => Gc.Signe(p) * Gc.Tot(p).HT))).OrderByDescending(x => x.V).Take(10))
            gTop.Rows.Add(x.Nom, x.V);
        gStock.Rows.Clear();
        foreach (var a in Data.Articles.Where(a => !a.EstService).Select(a => (a, s: Gc.Stock(a))).Where(x => x.s <= x.a.StockMin).OrderBy(x => x.s))
        { var i = gStock.Rows.Add(a.a.Designation, Gc.Q(a.s), Gc.Q(a.a.StockMin)); gStock.Rows[i].DefaultCellStyle.ForeColor = Theme.Alerte; }
    }

    void DessinerGraphe(object sender, PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        var r = chart.ClientRectangle;
        if (mois.Count == 0 || r.Width < 50 || r.Height < 60) return;
        int left = 10, right = 10, top = 24, bottom = 26;
        var max = Math.Max(1m, mois.Max(x => x.V));
        float w = (r.Width - left - right) / (float)mois.Count;
        float h = r.Height - top - bottom;
        using var axe = new Pen(Color.FromArgb(60, 70, 90), 1.5f);
        using var grille = new Pen(Color.FromArgb(232, 236, 242));
        using var f = new Font("Segoe UI", 8f);
        using var gris = new SolidBrush(Color.FromArgb(90, 100, 115));
        for (int k = 1; k <= 3; k++) { var y = top + h - h * k / 4f; g.DrawLine(grille, left, y, r.Width - right, y); }
        for (int i = 0; i < mois.Count; i++)
        {
            var v = Math.Max(0, mois[i].V);
            var bh = (float)(v / max) * h * 0.92f;
            var x = left + i * w + w * 0.15f;
            var rect = new RectangleF(x, top + h - bh, w * 0.7f, Math.Max(1, bh));
            using (var br = new LinearGradientBrush(new RectangleF(rect.X, top, rect.Width, h + 1), i == mois.Count - 1 ? Color.FromArgb(230, 120, 40) : Color.FromArgb(70, 130, 210), i == mois.Count - 1 ? Color.FromArgb(190, 80, 20) : Color.FromArgb(31, 78, 140), 90f))
                g.FillRectangle(br, rect);
            var lab = v >= 1000 ? (v / 1000m).ToString("0.#") + "k" : v.ToString("0");
            var sz = g.MeasureString(lab, f);
            if (v > 0 && w > 28) g.DrawString(lab, f, gris, x + w * 0.35f - sz.Width / 2, rect.Y - sz.Height - 1);
            var ml = mois[i].Label;
            var ms = g.MeasureString(ml, f);
            g.DrawString(ml, f, gris, x + w * 0.35f - ms.Width / 2, top + h + 5);
        }
        g.DrawLine(axe, left, top + h, r.Width - right, top + h);
    }
}

public class EtatsForm : Form
{
    readonly DateTimePicker du = new() { Format = DateTimePickerFormat.Custom, CustomFormat = "dd/MM/yyyy", Width = 110 }, au = new() { Format = DateTimePickerFormat.Custom, CustomFormat = "dd/MM/yyyy", Width = 110 };
    readonly TabControl tabs = new() { Dock = DockStyle.Fill };
    readonly Label synth = new() { Dock = DockStyle.Top, Height = 64, Font = new Font("Segoe UI", 10.5f), Padding = new Padding(14, 8, 8, 4), BackColor = Color.White };
    readonly Dictionary<string, DataGridView> grilles = new();
    readonly Action onChange;

    public EtatsForm()
    {
        Text = "Statistiques et états"; Font = Theme.Police; BackColor = Theme.Fond;
        Icon = Icon.FromHandle(Theme.Icone("etats", 16).GetHicon());
        var band = new Label { Text = "Statistiques et états", Dock = DockStyle.Top, Height = 38, Font = Theme.Titre, ForeColor = Color.White, BackColor = Theme.Bleu, Padding = new Padding(12, 0, 0, 0), TextAlign = ContentAlignment.MiddleLeft };
        var ts = new ToolStrip { GripStyle = ToolStripGripStyle.Hidden, Padding = new Padding(6, 3, 6, 3), BackColor = Color.FromArgb(236, 240, 245), RenderMode = ToolStripRenderMode.System };
        du.Value = new DateTime(DateTime.Today.Year, 1, 1); au.Value = new DateTime(DateTime.Today.Year, 12, 31);
        ts.Items.Add(new ToolStripLabel("Période du"));
        ts.Items.Add(new ToolStripControlHost(du));
        ts.Items.Add(new ToolStripLabel("au"));
        ts.Items.Add(new ToolStripControlHost(au));
        var periodes = new ToolStripDropDownButton("Période ▾");
        void Per(string t, DateTime a, DateTime b) => periodes.DropDownItems.Add(t, null, (s, e) => { du.Value = a; au.Value = b; Charger(); });
        var t0 = DateTime.Today; var m0 = new DateTime(t0.Year, t0.Month, 1); var q0 = new DateTime(t0.Year, (t0.Month - 1) / 3 * 3 + 1, 1);
        Per("Ce mois-ci", m0, m0.AddMonths(1).AddDays(-1));
        Per("Mois précédent", m0.AddMonths(-1), m0.AddDays(-1));
        Per("Ce trimestre", q0, q0.AddMonths(3).AddDays(-1));
        Per("Trimestre précédent", q0.AddMonths(-3), q0.AddDays(-1));
        Per("Cette année", new DateTime(t0.Year, 1, 1), new DateTime(t0.Year, 12, 31));
        Per("Année précédente", new DateTime(t0.Year - 1, 1, 1), new DateTime(t0.Year - 1, 12, 31));
        ts.Items.Add(periodes);
        ts.Items.Add(new ToolStripButton("Actualiser", null, (s, e) => Charger()));
        ts.Items.Add(new ToolStripSeparator());
        ts.Items.Add(new ToolStripButton("Exporter l'onglet (Excel)", null, (s, e) => Exporter()));
        foreach (var (k, cols) in new (string, string[])[]
        {
            ("TVA", new[] { "Taux", "Base ventes", "TVA collectée", "Base achats", "TVA déductible", "Solde" }),
            ("Ventes par client", new[] { "Client", "Pièces", "CA HT", "CA TTC" }),
            ("Ventes par article", new[] { "Article", "Quantité", "CA HT", "Marge", "Taux de marque" }),
            ("Ventes par commercial", new[] { "Commercial", "Pièces", "CA HT", "Marge", "Commission %", "Commission" }),
            ("Réapprovisionnement", new[] { "Article", "Fournisseur", "Stock", "En commande", "Minimum", "À commander" }),
            ("Balance âgée clients", new[] { "Client", "Non échu", "1 à 30 j", "31 à 60 j", "61 à 90 j", "Plus de 90 j", "Total" }),
            ("Valeur du stock", new[] { "Référence", "Article", "Stock", "Prix de revient", "Valeur" }),
        })
        {
            var g = new DataGridView { Dock = DockStyle.Fill, ReadOnly = true, AutoGenerateColumns = false };
            Theme.Grid(g);
            for (int i = 0; i < cols.Length; i++) g.Columns.Add(Theme.Col("c" + i, cols[i], i == 0 ? 220 : 130, i > 0, i == 0));
            var tp = new TabPage(k); tp.Controls.Add(g); tabs.TabPages.Add(tp);
            grilles[k] = g;
        }
        du.ValueChanged += (s, e) => Charger(); au.ValueChanged += (s, e) => Charger();
        Controls.Add(tabs); Controls.Add(synth); Controls.Add(ts); Controls.Add(band);
        onChange = () => { if (!IsDisposed) Charger(); };
        Data.Changed += onChange;
        FormClosed += (s, e) => Data.Changed -= onChange;
        Charger();
    }

    void Charger()
    {
        var R = Gc.Etats(du.Value.Date, au.Value.Date);
        var marge = R.CA - R.Cout;
        var tc = R.TvaCollectee.Values.Sum(v => v.T); var td = R.TvaDeductible.Values.Sum(v => v.T);
        synth.Text = $"Ventes HT : {Gc.M(R.CA)}     Achats HT : {Gc.M(R.Achats)}     Marge brute : {Gc.M(marge)} ({(R.CA != 0 ? marge / R.CA * 100 : 0):0} %)\nTVA collectée : {Gc.M(tc)}     TVA déductible : {Gc.M(td)}     TVA à reverser : {Gc.M(tc - td)}";
        var g = grilles["TVA"]; g.Rows.Clear();
        foreach (var k in R.TvaCollectee.Keys.Union(R.TvaDeductible.Keys).OrderBy(x => x))
        {
            R.TvaCollectee.TryGetValue(k, out var c); R.TvaDeductible.TryGetValue(k, out var d);
            g.Rows.Add(Gc.Q(k) + " %", Gc.R2(c.B), Gc.R2(c.T), Gc.R2(d.B), Gc.R2(d.T), Gc.R2(c.T - d.T));
        }
        g = grilles["Ventes par client"]; g.Rows.Clear();
        foreach (var c in R.ParClient) g.Rows.Add(c.Client, c.Nb.ToString(), c.HT, c.TTC);
        g = grilles["Ventes par article"]; g.Rows.Clear();
        foreach (var a in R.ParArticle) g.Rows.Add(a.Article, Gc.Q(a.Qte), a.HT, a.Marge, a.HT != 0 ? (a.Marge / a.HT * 100).ToString("0") + " %" : "");
        g = grilles["Ventes par commercial"]; g.Rows.Clear();
        foreach (var c in R.ParCommercial) g.Rows.Add(c.Commercial, c.Nb.ToString(), c.HT, c.Marge, Gc.Q(c.Taux) + " %", c.Commission);
        g = grilles["Réapprovisionnement"]; g.Rows.Clear();
        foreach (var p in Gc.Reappro()) g.Rows.Add(p.Article.Ref + " · " + p.Article.Designation, p.Fournisseur?.Nom ?? "(aucun)", Gc.Q(p.Stock), Gc.Q(p.EnCommande), Gc.Q(p.Min), Gc.Q(p.AQuantite));
        g = grilles["Balance âgée clients"]; g.Rows.Clear();
        foreach (var b in R.Balance) g.Rows.Add(new object[] { b.Client }.Concat(b.Tranches.Select(x => (object)Gc.R2(x))).Append(Gc.R2(b.Tranches.Sum())).ToArray());
        g = grilles["Valeur du stock"]; g.Rows.Clear();
        decimal tot = 0;
        foreach (var a in Data.Articles.Where(a => !a.EstService).OrderBy(a => a.Ref))
        {
            var s = Gc.Stock(a); var v = Gc.R2(Math.Max(0, s) * a.PrixRevient); tot += v;
            g.Rows.Add(a.Ref, a.Designation, Gc.Q(s), Gc.R2(a.PrixRevient), v);
        }
        var i = g.Rows.Add("", "TOTAL", "", null, tot); g.Rows[i].DefaultCellStyle.Font = Theme.Gras;
    }

    void Exporter()
    {
        var g = (DataGridView)tabs.SelectedTab.Controls[0];
        var l = new List<string[]> { g.Columns.Cast<DataGridViewColumn>().Select(c => c.HeaderText).ToArray() };
        foreach (DataGridViewRow r in g.Rows) l.Add(r.Cells.Cast<DataGridViewCell>().Select(c => c.Value is decimal d ? d.ToString("0.00") : Convert.ToString(c.Value)).ToArray());
        Theme.ExporterCsv(this, Fiches.Safe(tabs.SelectedTab.Text), l);
    }
}
