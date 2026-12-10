using System.Drawing.Drawing2D;

namespace GestionCommerciale;

/// Pictogrammes blancs dessinés pour les tuiles et le ruban.
public static class Glyphe
{
    public static Bitmap Dessiner(string k, int size, Color c)
    {
        var bmp = new Bitmap(size, size);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.ScaleTransform(size / 48f, size / 48f);
        using var p = new Pen(c, 3.2f) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round };
        using var b = new SolidBrush(c);
        void Page() { g.DrawPolygon(p, new PointF[] { new(12, 5), new(30, 5), new(37, 12), new(37, 43), new(12, 43) }); g.DrawLines(p, new PointF[] { new(30, 5), new(30, 12), new(37, 12) }); }
        void Lignes(int n) { for (int i = 0; i < n; i++) g.DrawLine(p, 17, 19 + i * 6, i == n - 1 ? 26 : 32, 19 + i * 6); }
        void Boite(float x, float y, float s) { g.DrawPolygon(p, new PointF[] { new(x, y + s * .25f), new(x + s * .5f, y), new(x + s, y + s * .25f), new(x + s, y + s * .8f), new(x + s * .5f, y + s * 1.05f), new(x, y + s * .8f) }); g.DrawLines(p, new PointF[] { new(x, y + s * .25f), new(x + s * .5f, y + s * .5f), new(x + s, y + s * .25f) }); g.DrawLine(p, x + s * .5f, y + s * .5f, x + s * .5f, y + s * 1.05f); }
        switch (k)
        {
            case "devis": Page(); Lignes(4); break;
            case "facture": Page(); Lignes(2); g.FillEllipse(b, 26, 28, 16, 16); using (var pc = new Pen(Color.FromArgb(120, 0, 0, 0), 2.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawLines(pc, new PointF[] { new(29.5f, 36), new(33, 39.5f), new(38.5f, 32.5f) }); break;
            case "avoir": Page(); Lignes(2); g.DrawLine(p, 20, 34, 30, 34); break;
            case "commande": Page(); Lignes(3); g.DrawRectangle(p, 17, 33, 6, 5); break;
            case "camion": g.DrawRectangle(p, 4, 13, 24, 18); g.DrawPolygon(p, new PointF[] { new(28, 18), new(37, 18), new(44, 25), new(44, 31), new(28, 31) }); g.FillEllipse(b, 9, 29, 9, 9); g.FillEllipse(b, 32, 29, 9, 9); break;
            case "boite": Boite(8, 6, 32); break;
            case "boites": Boite(4, 20, 20); Boite(24, 20, 20); Boite(14, 3, 20); break;
            case "plus": g.DrawLine(new Pen(c, 7) { StartCap = LineCap.Round, EndCap = LineCap.Round }, 24, 9, 24, 39); g.DrawLine(new Pen(c, 7) { StartCap = LineCap.Round, EndCap = LineCap.Round }, 9, 24, 39, 24); break;
            case "panier": g.DrawPolygon(p, new PointF[] { new(5, 20), new(43, 20), new(38, 41), new(10, 41) }); g.DrawLine(p, 14, 20, 21, 7); g.DrawLine(p, 34, 20, 27, 7); g.DrawLines(p, new PointF[] { new(17, 30), new(22, 35), new(31, 26) }); break;
            case "carte": g.DrawRectangle(p, 5, 13, 34, 23); g.FillRectangle(b, 5, 18, 34, 5); g.DrawRectangle(p, 11, 7, 32, 23); g.DrawLine(p, 10, 30, 18, 30); break;
            case "graphe": for (int i = 0; i < 5; i++) g.FillRectangle(b, 7 + i * 7.5f, 38 - i * 5.5f, 4.5f, 6 + i * 5.5f); g.DrawLines(p, new PointF[] { new(6, 22), new(16, 16), new(25, 18), new(40, 6) }); g.DrawLines(p, new PointF[] { new(33, 6), new(40, 6), new(40, 13) }); break;
            case "relance": Page(); Lignes(2); g.DrawLines(p, new PointF[] { new(22, 38), new(40, 20), new(44, 24), new(26, 42), new(21, 43), new(22, 38) }); break;
            case "caisse": g.DrawRectangle(p, 6, 24, 36, 16); g.DrawRectangle(p, 12, 8, 24, 11); g.DrawLine(p, 18, 13, 30, 13); g.DrawLine(p, 6, 31, 42, 31); g.FillRectangle(b, 20, 34, 8, 3); break;
            case "client": g.FillEllipse(b, 16, 5, 16, 16); g.FillPie(b, 8, 23, 32, 36, 180, 180); break;
            case "clients": g.FillEllipse(b, 9, 9, 12, 12); g.FillPie(b, 3, 24, 24, 26, 180, 180); g.FillEllipse(b, 27, 7, 13, 13); g.FillPie(b, 21, 23, 26, 28, 180, 180); break;
            case "fournisseur": g.DrawRectangle(p, 4, 13, 24, 18); g.DrawPolygon(p, new PointF[] { new(28, 18), new(37, 18), new(44, 25), new(44, 31), new(28, 31) }); g.FillEllipse(b, 9, 29, 9, 9); g.FillEllipse(b, 32, 29, 9, 9); g.DrawLine(p, 10, 22, 22, 22); break;
            case "inventaire": g.DrawRectangle(p, 10, 8, 28, 35); g.FillRectangle(b, 17, 4, 14, 8); for (int i = 0; i < 3; i++) { g.DrawLines(p, new PointF[] { new(15, 21 + i * 8), new(17.5f, 23.5f + i * 8), new(21, 19 + i * 8) }); g.DrawLine(p, 25, 21 + i * 8, 33, 21 + i * 8); } break;
            case "tableau": g.DrawRectangle(p, 5, 8, 38, 32); g.FillRectangle(b, 9, 12, 13, 10); g.FillRectangle(b, 26, 12, 13, 10); g.FillRectangle(b, 9, 26, 30, 10); break;
            case "parametres": g.DrawEllipse(p, 16, 16, 16, 16); for (int i = 0; i < 8; i++) { var a = i * Math.PI / 4; g.DrawLine(new Pen(c, 5.5f), 24 + (float)Math.Cos(a) * 11, 24 + (float)Math.Sin(a) * 11, 24 + (float)Math.Cos(a) * 18, 24 + (float)Math.Sin(a) * 18); } break;
            case "sauvegarde": g.DrawRectangle(p, 13, 6, 22, 36); g.FillRectangle(b, 17, 32, 14, 6); g.DrawLine(p, 18, 12, 30, 12); g.DrawLine(p, 18, 18, 30, 18); break;
            case "aide": g.DrawEllipse(p, 5, 5, 38, 38); using (var f = new Font("Segoe UI", 20f, FontStyle.Bold, GraphicsUnit.Pixel)) { var sz = g.MeasureString("?", f); g.DrawString("?", f, b, 24 - sz.Width / 2, 24 - sz.Height / 2); } break;
            case "accueil": g.DrawPolygon(p, new PointF[] { new(24, 6), new(43, 23), new(37, 23), new(37, 42), new(11, 42), new(11, 23), new(5, 23) }); g.DrawRectangle(p, 20, 30, 8, 12); break;
            case "compta": g.DrawRectangle(p, 7, 6, 34, 36); g.DrawLine(p, 7, 15, 41, 15); g.DrawLine(p, 24, 15, 24, 42); for (int i = 0; i < 3; i++) { g.DrawLine(p, 11, 22 + i * 7, 20, 22 + i * 7); g.DrawLine(p, 28, 22 + i * 7, 37, 22 + i * 7); } break;
            case "xml": g.DrawLines(p, new PointF[] { new(15, 13), new(5, 24), new(15, 35) }); g.DrawLines(p, new PointF[] { new(33, 13), new(43, 24), new(33, 35) }); g.DrawLine(p, 28, 9, 20, 39); break;
            case "bouclier": g.DrawPolygon(p, new PointF[] { new(24, 4), new(41, 10), new(39, 27), new(24, 44), new(9, 27), new(7, 10) }); g.DrawLines(p, new PointF[] { new(16, 24), new(22, 30), new(33, 18) }); break;
            case "prospect": g.FillEllipse(b, 10, 5, 16, 16); g.FillPie(b, 2, 23, 32, 36, 180, 180); g.DrawLine(new Pen(c, 4.5f), 38, 10, 38, 26); g.DrawLine(new Pen(c, 4.5f), 30, 18, 46, 18); break;
            case "abonnement": g.DrawArc(p, 8, 8, 32, 32, 200, 250); g.DrawLines(p, new PointF[] { new(10, 9), new(10, 18), new(19, 18) }); g.DrawString("1", new Font("Segoe UI", 15f, FontStyle.Bold, GraphicsUnit.Pixel), b, 19, 14); break;
            case "mouvements": g.DrawLines(p, new PointF[] { new(6, 16), new(40, 16) }); g.DrawLines(p, new PointF[] { new(32, 8), new(40, 16), new(32, 24) }); g.DrawLines(p, new PointF[] { new(42, 33), new(8, 33) }); g.DrawLines(p, new PointF[] { new(16, 25), new(8, 33), new(16, 41) }); break;
        }
        return bmp;
    }
}

/// Une tuile colorée cliquable.
public class Tuile : Control
{
    readonly string glyphe, legende;
    Bitmap img;
    bool survol;
    public Tuile(string titre, string legende, string glyphe, Color couleur, Size taille, Action action)
    {
        Text = titre; this.legende = legende; this.glyphe = glyphe;
        BackColor = couleur; ForeColor = Color.White; Size = taille; Margin = new Padding(0, 0, 8, 8);
        Cursor = Cursors.Hand; TabStop = true;
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        Click += (s, e) => action();
        KeyDown += (s, e) => { if (e.KeyCode is Keys.Enter or Keys.Space) action(); };
        MouseEnter += (s, e) => { survol = true; Invalidate(); };
        MouseLeave += (s, e) => { survol = false; Invalidate(); };
        GotFocus += (s, e) => Invalidate(); LostFocus += (s, e) => Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        var fond = survol ? ControlPaint.Light(BackColor, 0.12f) : BackColor;
        using (var br = new SolidBrush(fond)) g.FillRectangle(br, ClientRectangle);
        int band = Math.Max(20, (int)(Height * 0.22f));
        using (var bas = new SolidBrush(Color.FromArgb(38, 0, 0, 0))) g.FillRectangle(bas, 0, Height - band, Width, band);
        var large = Text != "" && Width > Height * 1.5;
        int haut = Height - band;
        img ??= Glyphe.Dessiner(glyphe, 128, Color.White);
        if (large)
        {
            int gs = Math.Max(16, Math.Min(haut - 16, Width / 4));
            int x0 = Math.Max(10, (int)(Height * 0.14f));
            g.DrawImage(img, new Rectangle(x0, (haut - gs) / 2, gs, gs));
            using var f = new Font("Segoe UI", Math.Clamp(Height * 0.165f, 12f, 28f), GraphicsUnit.Pixel);
            var r = new RectangleF(x0 + gs + x0, 2, Width - gs - 3 * x0, haut - 4);
            using var sf = new StringFormat { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisWord };
            g.DrawString(Text, f, Brushes.White, r, sf);
        }
        else
        {
            int gs = Math.Max(16, Math.Min(haut - 14, (int)(Height * 0.55f)));
            g.DrawImage(img, new Rectangle((Width - gs) / 2, (haut - gs) / 2, gs, gs));
        }
        using (var f2 = new Font("Segoe UI", Math.Clamp(band * 0.55f, 11f, 18f), GraphicsUnit.Pixel))
        using (var sf2 = new StringFormat(StringFormatFlags.NoWrap) { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter })
            g.DrawString(legende, f2, Brushes.White, new RectangleF(band * 0.3f, Height - band, Width - band * 0.6f, band), sf2);
        if (Focused && ShowFocusCues) using (var pf = new Pen(Color.White, 2) { DashStyle = DashStyle.Dot }) g.DrawRectangle(pf, 2, 2, Width - 5, Height - 5);
    }
}

/// Bureau d'accueil : tuiles regroupées par rubrique.
public class BureauForm : Form
{
    readonly MainForm main;
    readonly Label resume = new() { AutoSize = true, ForeColor = Color.FromArgb(70, 80, 95), Font = new Font("Segoe UI", 9.5f) };
    readonly Action onChange;
    public static readonly Color Bleu = Color.FromArgb(23, 145, 210), Violet = Color.FromArgb(135, 87, 175), Orange = Color.FromArgb(235, 100, 40), Vert = Color.FromArgb(70, 165, 70), VertFonce = Color.FromArgb(25, 130, 95), Brun = Color.FromArgb(160, 110, 60);

    record Item(string Titre, string Leg, string Gl, Color C, Action A, Tuile Ctl);
    readonly List<(string Titre, Label Lbl, List<List<Item>> Rangs)> rubriques = new();
    readonly Panel page = new() { BackColor = Color.Transparent, Location = new Point(0, 0) };
    readonly Label titre;
    bool enCalcul;

    public BureauForm(MainForm m)
    {
        main = m;
        Text = "Accueil"; Font = Theme.Police; BackColor = Color.FromArgb(232, 234, 236); AutoScroll = true;
        Icon = Icon.FromHandle(Theme.Icone("accueil", 16).GetHicon());
        titre = new Label { Text = Data.Societe.Nom, AutoSize = true, Font = new Font("Segoe UI Light", 20f), ForeColor = Color.FromArgb(40, 50, 65) };
        page.Controls.Add(titre); page.Controls.Add(resume);

        List<List<Item>> R(string t) { var l = new List<List<Item>>(); rubriques.Add((t, null, l)); return l; }
        void G(List<List<Item>> r, string titreT, string leg, string gl, Color c, Action a) => r.Add(new List<Item> { new(titreT, leg, gl, c, a, null) });
        void P(List<List<Item>> r, (string leg, string gl, Color c, Action a) x, (string leg, string gl, Color c, Action a) y) =>
            r.Add(new List<Item> { new("", x.leg, x.gl, x.c, x.a, null), new("", y.leg, y.gl, y.c, y.a, null) });

        var v = R("Ventes");
        G(v, "Préparer un devis", "Devis", "devis", Violet, () => PieceForm.Ouvrir(main, Gc.Nouvelle(TypePiece.DV)));
        G(v, "Préparer une facture", "Facture", "facture", Violet, () => PieceForm.Ouvrir(main, Gc.Nouvelle(TypePiece.FA)));
        P(v, ("Commandes", "commande", VertFonce, () => main.Liste(Listes.Pieces(main, TypePiece.BC))), ("Bons de livraison", "camion", VertFonce, () => main.Liste(Listes.Pieces(main, TypePiece.BL))));
        P(v, ("Avoirs", "avoir", Violet, () => main.Liste(Listes.Pieces(main, TypePiece.AV))), ("Vente comptoir", "caisse", VertFonce, main.VenteComptoir));
        P(v, ("Acomptes", "facture", Violet, () => main.Liste(Listes.Pieces(main, TypePiece.AC))), ("Abonnements", "abonnement", Violet, () => main.Liste(Listes.Abonnements(main))));
        P(v, ("Retours clients", "camion", VertFonce, () => main.Liste(Listes.Pieces(main, TypePiece.RT))), ("Commerciaux", "client", Bleu, () => main.Liste(Listes.Commerciaux(main))));

        var a = R("Achats");
        G(a, "Commander à un fournisseur", "Commandes fournisseurs", "commande", Brun, () => PieceForm.Ouvrir(main, Gc.Nouvelle(TypePiece.CF)));
        P(a, ("Réceptions", "camion", Brun, () => main.Liste(Listes.Pieces(main, TypePiece.BR))), ("Factures fourn.", "facture", Brun, () => main.Liste(Listes.Pieces(main, TypePiece.FF))));
        P(a, ("Demandes de prix", "devis", Brun, () => main.Liste(Listes.Pieces(main, TypePiece.DF))), ("Réappro.", "panier", Brun, () => Outils.Reappro(main)));
        G(a, "Mes fournisseurs", "Fournisseurs", "fournisseur", Bleu, () => main.Liste(Listes.Tiers(main, false)));
        G(a, "Mes clients", "Clients", "clients", Bleu, () => main.Liste(Listes.Tiers(main, true)));
        P(a, ("Prospects", "prospect", Bleu, () => main.Liste(Listes.Tiers(main, true, true))), ("Échanges", "devis", Bleu, () => main.Liste(Listes.Echanges(main))));

        var s = R("Articles / Stock");
        G(s, "Consulter mes articles", "Articles", "boite", Orange, () => main.Liste(Listes.Articles(main)));
        P(s, ("Nouvel article", "plus", Vert, () => Fiches.Article(main, null)), ("Achats", "panier", Vert, () => main.Liste(Listes.Pieces(main, TypePiece.FF))));
        G(s, "Gérer mes stocks", "Stocks", "boites", Vert, () => main.Liste(Listes.Mouvements(main)));
        P(s, ("Inventaire", "inventaire", Vert, () => Fiches.Mvt(main)), ("Mouvements", "mouvements", Vert, () => main.Liste(Listes.Mouvements(main))));

        var rg = R("Règlements & Suivi");
        P(rg, ("Règlements", "carte", Violet, () => main.Liste(Listes.Reglements(main))), ("Relances", "relance", Violet, () => main.Ouvrir("relances", () => new RelanceForm())));
        P(rg, ("Statistiques", "graphe", Violet, () => main.Ouvrir("etats", () => new EtatsForm())), ("Tableau de bord", "tableau", Violet, () => main.Ouvrir("accueil", () => new DashboardForm(main))));
        G(rg, "Caisse du magasin", "Caisse", "caisse", VertFonce, () => main.Liste(Listes.Caisse(main, main.VenteComptoir)));
        G(rg, "Exporter vers la comptabilité", "Comptabilité", "compta", Brun, () => Outils.ExportCompta(main));
        P(rg, ("XML (UBL)", "xml", Brun, () => Outils.ExportUblLot(main)), ("Intégrité", "bouclier", Brun, () => Outils.Integrite(main)));
        G(rg, "Paramètres de la société", "Paramètres", "parametres", Bleu, () => Fiches.Societe(main));

        // création des contrôles
        for (int i = 0; i < rubriques.Count; i++)
        {
            var (t, _, rangs) = rubriques[i];
            var lbl = new Label { Text = t, UseMnemonic = false, AutoSize = true, Font = new Font("Segoe UI", 14f), ForeColor = Color.FromArgb(40, 50, 65) };
            page.Controls.Add(lbl);
            foreach (var rang in rangs)
                for (int j = 0; j < rang.Count; j++)
                {
                    var it = rang[j];
                    var tu = new Tuile(it.Titre, it.Leg, it.Gl, it.C, new Size(100, 100), it.A) { Margin = Padding.Empty };
                    rang[j] = it with { Ctl = tu };
                    page.Controls.Add(tu);
                }
            rubriques[i] = (t, lbl, rangs);
        }
        Controls.Add(page);
        Resize += (o, e) => Disposer();
        Shown += (o, e) => Disposer();
        onChange = () => { if (!IsDisposed) { titre.Text = Data.Societe.Nom; Resumer(); } };
        Data.Changed += onChange;
        FormClosed += (o, e) => Data.Changed -= onChange;
        Resumer();
        Disposer();
    }

    int Sc(double v) => (int)Math.Round(v * DeviceDpi / 96.0);

    /// Place les tuiles pour occuper toute la fenêtre (largeur et hauteur), avec défilement seulement si elle est trop petite.
    void Disposer()
    {
        if (enCalcul || ClientSize.Width < 50 || rubriques.Count == 0) return;
        enCalcul = true;
        try
        {
            SuspendLayout(); page.SuspendLayout();
            int W = ClientSize.Width, H = ClientSize.Height;
            int pad = Sc(30), gap = Sc(8), sg = Sc(26), lg = Sc(16);
            titre.Location = new Point(pad, Sc(12));
            resume.MaximumSize = new Size(Math.Max(200, W - 2 * pad), 0);
            resume.Location = new Point(pad + Sc(2), titre.Bottom + Sc(2));
            int top = resume.Bottom + Sc(14);
            int n = rubriques.Count;
            int TileW(int k) => ((W - 2 * pad - (k - 1) * sg) / k - gap) / 2;
            int cols = n;
            while (cols > 1 && TileW(cols) < Sc(105)) cols = cols > 2 ? 2 : 1;
            int tw = Math.Min(TileW(cols), Sc(320));
            int lignes = (n + cols - 1) / cols;
            int titreH = rubriques[0].Lbl.PreferredHeight + Sc(8);
            var rangsParLigne = Enumerable.Range(0, lignes).Select(l => rubriques.Skip(l * cols).Take(cols).Max(r => r.Rangs.Count)).ToList();
            int totalRangs = rangsParLigne.Sum();
            int dispo = H - top - Sc(16) - lignes * titreH - (lignes - 1) * lg - totalRangs * gap;
            int th = Math.Clamp(dispo / Math.Max(1, totalRangs), Sc(70), Math.Max(Sc(70), Math.Min(Sc(160), tw)));
            int colW = 2 * tw + gap;
            // centre le bloc s'il reste de la place à droite
            int blocW = cols * colW + (cols - 1) * sg;
            int x0 = Math.Max(pad, (W - blocW) / 2);
            int y = top;
            for (int l = 0; l < lignes; l++)
            {
                for (int c = 0; c < cols; c++)
                {
                    int i = l * cols + c; if (i >= n) break;
                    var (_, lbl, rangs) = rubriques[i];
                    int x = x0 + c * (colW + sg);
                    lbl.Location = new Point(x - Sc(2), y);
                    int yy = y + titreH;
                    foreach (var rang in rangs)
                    {
                        if (rang.Count == 1) rang[0].Ctl.Bounds = new Rectangle(x, yy, colW, th);
                        else { rang[0].Ctl.Bounds = new Rectangle(x, yy, tw, th); rang[1].Ctl.Bounds = new Rectangle(x + tw + gap, yy, tw, th); }
                        yy += th + gap;
                    }
                }
                y += titreH + rangsParLigne[l] * (th + gap) + lg;
            }
            var pos = AutoScrollPosition;
            page.Bounds = new Rectangle(pos.X, pos.Y, W, Math.Max(H, y + Sc(8)));
            page.ResumeLayout(); ResumeLayout();
            foreach (Control ct in page.Controls) ct.Invalidate();
        }
        finally { enCalcul = false; }
    }

    void Resumer()
    {
        var imp = Data.Pieces.Where(p => p.Type is TypePiece.FA or TypePiece.AC && !p.Brouillon && Gc.Reste(p) > 0.005m).ToList();
        var ret = imp.Count(p => p.Echeance.HasValue && p.Echeance.Value < DateTime.Today);
        var alertes = Data.Articles.Count(x => !x.EstService && Gc.Stock(x) <= x.StockMin);
        var brouillons = Data.Pieces.Count(p => p.Brouillon);
        resume.Text = $"{DateTime.Today:dddd d MMMM yyyy}   ·   À encaisser : {Gc.M(imp.Sum(Gc.Reste))}   ·   {ret} facture(s) en retard   ·   {alertes} alerte(s) de stock   ·   Caisse : {Gc.M(Gc.SoldeCaisse())}" + (brouillons > 0 ? $"   ·   {brouillons} facture(s) en brouillon à valider" : "");
    }
}

/// Recherche globale (clients, fournisseurs, articles, pièces).
public static class Recherche
{
    public static void Ouvrir(MainForm main, string q)
    {
        q = (q ?? "").Trim().ToLowerInvariant();
        if (q == "") return;
        var res = new List<(string Type, string Libelle, string Detail, Action Act)>();
        foreach (var t in Data.Tiers.Where(t => (t.Code + " " + t.Nom + " " + t.Ville + " " + t.Tel + " " + t.ICE).ToLowerInvariant().Contains(q)))
        { var tt = t; res.Add((t.Client ? "Client" : "Fournisseur", t.Nom, t.Ville, () => Fiches.Tiers(main, tt, tt.Client))); }
        foreach (var a in Data.Articles.Where(a => (a.Ref + " " + a.Designation + " " + a.CodeBarre + " " + a.Famille).ToLowerInvariant().Contains(q)))
        { var aa = a; res.Add(("Article", a.Ref + " · " + a.Designation, Gc.M(a.PrixVente), () => Fiches.Article(main, aa))); }
        foreach (var p in Data.Pieces.Where(p => (p.Numero + " " + Gc.NomTiers(p) + " " + p.Reference).ToLowerInvariant().Contains(q)).OrderByDescending(p => p.Date).Take(200))
        { var pp = p; res.Add((p.Info.Nom, p.Numero + " · " + Gc.NomTiers(p), p.Date.ToString("dd/MM/yyyy") + " · " + Gc.M(Gc.Tot(p).TTC), () => PieceForm.Ouvrir(main, pp))); }
        if (res.Count == 1) { res[0].Act(); return; }
        using var f = new Form { Text = $"Recherche : « {q} » ({res.Count} résultat(s))", Size = new Size(760, 480), StartPosition = FormStartPosition.CenterParent, Font = Theme.Police, ShowInTaskbar = false, MinimizeBox = false, KeyPreview = true };
        var g = new DataGridView { Dock = DockStyle.Fill, ReadOnly = true, AutoGenerateColumns = false };
        Theme.Grid(g);
        g.Columns.Add(Theme.Col("T", "Type", 130)); g.Columns.Add(Theme.Col("L", "Élément", 300, fill: true)); g.Columns.Add(Theme.Col("D", "Détail", 200));
        foreach (var r in res) g.Rows.Add(r.Type, r.Libelle, r.Detail);
        void Go() { if (g.CurrentRow != null && g.CurrentRow.Index < res.Count) { var a = res[g.CurrentRow.Index].Act; f.Close(); a(); } }
        g.CellDoubleClick += (s, e) => Go();
        f.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { Go(); e.Handled = true; } if (e.KeyCode == Keys.Escape) f.Close(); };
        if (res.Count == 0) f.Controls.Add(new Label { Text = "Aucun résultat.", Dock = DockStyle.Top, Height = 40, Padding = new Padding(12), ForeColor = Color.DimGray });
        f.Controls.Add(g);
        f.ShowDialog(main);
    }
}
