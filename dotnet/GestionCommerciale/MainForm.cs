namespace GestionCommerciale;

public class MainForm : Form
{
    readonly Dictionary<string, Form> fenetres = new();
    readonly ToolStripStatusLabel sSociete = new() { Font = Theme.Gras }, sBase = new() { Spring = true, TextAlign = ContentAlignment.MiddleLeft }, sInfo = new(), sDate = new();
    readonly TreeView nav = new() { Dock = DockStyle.Fill, BorderStyle = BorderStyle.None, ShowLines = false, FullRowSelect = true, HotTracking = true, ItemHeight = 26, Indent = 16, BackColor = Theme.Nav };

    public MainForm()
    {
        Text = "Gestion Commerciale";
        Font = Theme.Police; Icon = Theme.AppIcon();
        IsMdiContainer = true; WindowState = FormWindowState.Maximized; MinimumSize = new Size(900, 600);
        AutoScaleMode = AutoScaleMode.Dpi; KeyPreview = true;

        var menu = new MenuStrip { BackColor = Color.FromArgb(246, 248, 251) };
        ToolStripMenuItem M(string t, params ToolStripItem[] items) { var m = new ToolStripMenuItem(t); m.DropDownItems.AddRange(items); menu.Items.Add(m); return m; }
        ToolStripMenuItem I(string t, Action a, Keys k = Keys.None, string ico = null) { var m = new ToolStripMenuItem(t, ico != null ? Theme.Icone(ico, 16) : null, (s, e) => a()); if (k != Keys.None) m.ShortcutKeys = k; return m; }
        ToolStripSeparator Sep() => new();

        M("&Fichier",
            I("Paramètres de la &société…", () => Fiches.Societe(this)),
            Sep(),
            I("&Sauvegarder la base…", Sauvegarder),
            I("&Restaurer une sauvegarde…", Restaurer),
            I("&Importer une sauvegarde de la version web (JSON)…", ImporterJson),
            I("&Ouvrir le dossier des données", () => Theme.Ouvrir(Data.Folder)),
            Sep(),
            I("Charger les données de &démonstration", () => { if (Theme.Confirmer(this, "Ajouter les données de démonstration à vos données ?")) Gc.Demo(); }),
            I("&Effacer toutes les données…", Effacer),
            Sep(),
            I("&Quitter", Close));
        M("&Listes",
            I("&Clients", () => Liste(Listes.Tiers(this, true)), Keys.F2, "clients"),
            I("&Fournisseurs", () => Liste(Listes.Tiers(this, false)), Keys.None, "fournisseurs"),
            I("&Articles", () => Liste(Listes.Articles(this)), Keys.F3, "articles"));
        var ventes = M("&Ventes");
        foreach (var t in Types.Ventes) { var tt = t; ventes.DropDownItems.Add(I(tt.I().Pluriel, () => Liste(Listes.Pieces(this, tt)), tt == TypePiece.FA ? Keys.F6 : tt == TypePiece.DV ? Keys.F7 : Keys.None, Listes.Pieces(this, tt).Icone)); }
        ventes.DropDownItems.Add(Sep());
        ventes.DropDownItems.Add(I("Nouveau &devis", () => PieceForm.Ouvrir(this, Gc.Nouvelle(TypePiece.DV))));
        ventes.DropDownItems.Add(I("Nouvelle &facture", () => PieceForm.Ouvrir(this, Gc.Nouvelle(TypePiece.FA)), Keys.Control | Keys.F6));
        ventes.DropDownItems.Add(I("Vente &comptoir", VenteComptoir, Keys.F8, "caisse"));
        var achats = M("&Achats");
        foreach (var t in Types.Achats) { var tt = t; achats.DropDownItems.Add(I(tt.I().Pluriel, () => Liste(Listes.Pieces(this, tt)), Keys.None, "achats")); }
        achats.DropDownItems.Add(Sep());
        achats.DropDownItems.Add(I("Nouvelle commande fournisseur", () => PieceForm.Ouvrir(this, Gc.Nouvelle(TypePiece.CF))));
        achats.DropDownItems.Add(I("Nouvelle facture fournisseur", () => PieceForm.Ouvrir(this, Gc.Nouvelle(TypePiece.FF))));
        M("&Stock",
            I("&Articles", () => Liste(Listes.Articles(this)), Keys.None, "articles"),
            I("&Mouvements de stock", () => Liste(Listes.Mouvements(this)), Keys.None, "stock"),
            I("A&justement / inventaire…", () => Fiches.Mvt(this)));
        M("&Trésorerie",
            I("&Règlements", () => Liste(Listes.Reglements(this)), Keys.F9, "reglements"),
            I("&Encaisser un client…", () => Fiches.Reglement(this, null, true)),
            I("&Payer un fournisseur…", () => Fiches.Reglement(this, null, false)),
            Sep(),
            I("&Caisse", () => Liste(Listes.Caisse(this, VenteComptoir)), Keys.F10, "caisse"),
            I("Entrée de caisse…", () => Fiches.OpCaisse(this, null, 1)),
            I("Sortie de caisse…", () => Fiches.OpCaisse(this, null, -1)));
        M("É&tats",
            I("&Tableau de bord", () => Ouvrir("accueil", () => new DashboardForm(this)), Keys.F11, "accueil"),
            I("&Statistiques et états", () => Ouvrir("etats", () => new EtatsForm()), Keys.F12, "etats"));
        var fen = M("Fe&nêtres",
            I("&Cascade", () => LayoutMdi(MdiLayout.Cascade)),
            I("Mosaïque &horizontale", () => LayoutMdi(MdiLayout.TileHorizontal)),
            I("Mosaïque &verticale", () => LayoutMdi(MdiLayout.TileVertical)),
            I("&Fermer toutes les fenêtres", () => { foreach (var f in MdiChildren) f.Close(); }));
        menu.MdiWindowListItem = fen;
        M("&Aide",
            I("&Raccourcis clavier", () => Theme.Info(this, "F2 Clients · F3 Articles · F6 Factures · F7 Devis · F8 Vente comptoir · F9 Règlements · F10 Caisse · F11 Tableau de bord · F12 États\n\nDans une liste : Inser nouveau · Entrée modifier · Suppr supprimer · Ctrl+F rechercher · F5 actualiser\n\nDans une pièce : F4 choisir un article · Ctrl+S enregistrer · Ctrl+P imprimer / PDF · Échap fermer")),
            I("À &propos", () => Theme.Info(this, $"Gestion Commerciale {Application.ProductVersion.Split('+')[0]}\n\nBase de données : {Data.DbPath}")));
        MainMenuStrip = menu;

        // barre d'outils principale
        var tb = new ToolStrip { ImageScalingSize = new Size(32, 32), GripStyle = ToolStripGripStyle.Hidden, Padding = new Padding(6, 2, 6, 2), BackColor = Color.FromArgb(236, 240, 245), RenderMode = ToolStripRenderMode.System };
        void Tb(string t, string ico, Action a, string tip) { tb.Items.Add(new ToolStripButton(t, Theme.Icone(ico, 32), (s, e) => a()) { TextImageRelation = TextImageRelation.ImageAboveText, ImageScaling = ToolStripItemImageScaling.None, ToolTipText = tip, AutoSize = false, Width = 82, Height = 58 }); }
        Tb("Accueil", "accueil", () => Ouvrir("accueil", () => new DashboardForm(this)), "Tableau de bord (F11)");
        tb.Items.Add(new ToolStripSeparator());
        Tb("Clients", "clients", () => Liste(Listes.Tiers(this, true)), "Clients (F2)");
        Tb("Articles", "articles", () => Liste(Listes.Articles(this)), "Articles (F3)");
        tb.Items.Add(new ToolStripSeparator());
        Tb("Devis", "devis", () => Liste(Listes.Pieces(this, TypePiece.DV)), "Devis (F7)");
        Tb("Livraisons", "bl", () => Liste(Listes.Pieces(this, TypePiece.BL)), "Bons de livraison");
        Tb("Factures", "factures", () => Liste(Listes.Pieces(this, TypePiece.FA)), "Factures (F6)");
        Tb("Achats", "achats", () => Liste(Listes.Pieces(this, TypePiece.FF)), "Factures fournisseurs");
        tb.Items.Add(new ToolStripSeparator());
        Tb("Règlements", "reglements", () => Liste(Listes.Reglements(this)), "Règlements (F9)");
        Tb("Caisse", "caisse", () => Liste(Listes.Caisse(this, VenteComptoir)), "Caisse (F10)");
        Tb("Stock", "stock", () => Liste(Listes.Mouvements(this)), "Mouvements de stock");
        Tb("États", "etats", () => Ouvrir("etats", () => new EtatsForm()), "Statistiques et états (F12)");

        // barre de navigation
        var navPanel = new Panel { Dock = DockStyle.Left, Width = 215, BackColor = Theme.Nav };
        var navHead = new Label { Text = "Navigation", Dock = DockStyle.Top, Height = 30, Font = Theme.Gras, ForeColor = Color.White, BackColor = Color.FromArgb(52, 92, 150), Padding = new Padding(10, 0, 0, 0), TextAlign = ContentAlignment.MiddleLeft };
        var il = new ImageList { ImageSize = new Size(18, 18), ColorDepth = ColorDepth.Depth32Bit };
        foreach (var k in new[] { "accueil", "clients", "fournisseurs", "articles", "devis", "factures", "bl", "achats", "reglements", "caisse", "stock", "etats" }) il.Images.Add(k, Theme.Icone(k, 18));
        nav.ImageList = il;
        TreeNode N(string t, string ico, Action a = null, params TreeNode[] kids)
        {
            var n = new TreeNode(t, kids) { ImageKey = ico, SelectedImageKey = ico, Tag = a };
            if (kids.Length > 0) n.NodeFont = Theme.Gras;
            return n;
        }
        nav.Nodes.AddRange(new[]
        {
            N("Tableau de bord", "accueil", () => Ouvrir("accueil", () => new DashboardForm(this))),
            N("Ventes", "factures", null,
                N("Devis", "devis", () => Liste(Listes.Pieces(this, TypePiece.DV))),
                N("Commandes clients", "bl", () => Liste(Listes.Pieces(this, TypePiece.BC))),
                N("Bons de livraison", "bl", () => Liste(Listes.Pieces(this, TypePiece.BL))),
                N("Factures", "factures", () => Liste(Listes.Pieces(this, TypePiece.FA))),
                N("Avoirs", "factures", () => Liste(Listes.Pieces(this, TypePiece.AV))),
                N("Vente comptoir", "caisse", VenteComptoir)),
            N("Achats", "achats", null,
                N("Commandes fournisseurs", "achats", () => Liste(Listes.Pieces(this, TypePiece.CF))),
                N("Bons de réception", "achats", () => Liste(Listes.Pieces(this, TypePiece.BR))),
                N("Factures fournisseurs", "achats", () => Liste(Listes.Pieces(this, TypePiece.FF))),
                N("Avoirs fournisseurs", "achats", () => Liste(Listes.Pieces(this, TypePiece.AF)))),
            N("Tiers", "clients", null,
                N("Clients", "clients", () => Liste(Listes.Tiers(this, true))),
                N("Fournisseurs", "fournisseurs", () => Liste(Listes.Tiers(this, false)))),
            N("Stock", "stock", null,
                N("Articles", "articles", () => Liste(Listes.Articles(this))),
                N("Mouvements", "stock", () => Liste(Listes.Mouvements(this))),
                N("Inventaire…", "stock", () => Fiches.Mvt(this))),
            N("Trésorerie", "reglements", null,
                N("Règlements", "reglements", () => Liste(Listes.Reglements(this))),
                N("Caisse", "caisse", () => Liste(Listes.Caisse(this, VenteComptoir)))),
            N("États", "etats", null,
                N("Statistiques et états", "etats", () => Ouvrir("etats", () => new EtatsForm()))),
        });
        nav.ExpandAll();
        nav.NodeMouseClick += (s, e) => { if (e.Node.Tag is Action a) a(); else e.Node.Toggle(); };
        nav.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter && nav.SelectedNode?.Tag is Action a) { a(); e.Handled = true; } };
        navPanel.Controls.Add(nav); navPanel.Controls.Add(navHead);
        var split = new Splitter { Dock = DockStyle.Left, Width = 4, BackColor = Theme.Ligne };

        var ss = new StatusStrip { BackColor = Color.FromArgb(225, 231, 240) };
        ss.Items.AddRange(new ToolStripItem[] { sSociete, new ToolStripSeparator(), sBase, sInfo, new ToolStripSeparator(), sDate });

        Controls.Add(split); Controls.Add(navPanel); Controls.Add(tb); Controls.Add(menu); Controls.Add(ss);
        foreach (Control c in Controls) if (c is MdiClient mc) mc.BackColor = Color.FromArgb(214, 221, 231);

        Data.Changed += MajStatut;
        MajStatut();
        Shown += (s, e) =>
        {
            Ouvrir("accueil", () => new DashboardForm(this));
            if (Data.Tiers.Count == 0 && Data.Articles.Count == 0 && Data.Pieces.Count == 0)
            {
                var r = MessageBox.Show(this, "Bienvenue dans Gestion Commerciale.\n\nVotre base est vide. Voulez-vous charger des données de démonstration pour découvrir le logiciel ?\n\n(Oui : données d'exemple, que vous pourrez effacer ensuite dans Fichier.\nNon : renseigner d'abord votre société.)", "Bienvenue", MessageBoxButtons.YesNo, MessageBoxIcon.Information);
                if (r == DialogResult.Yes) Gc.Demo(); else Fiches.Societe(this);
            }
        };
        FormClosed += (s, e) => Data.Close();
    }

    void MajStatut()
    {
        Text = "Gestion Commerciale - " + Data.Societe.Nom;
        sSociete.Text = Data.Societe.Nom;
        sBase.Text = "Base : " + Data.DbPath;
        sInfo.Text = $"{Data.Clients.Count()} clients · {Data.Articles.Count} articles · {Data.Pieces.Count} pièces";
        sDate.Text = DateTime.Today.ToString("dddd d MMMM yyyy");
    }

    public void Ouvrir(string cle, Func<Form> creer)
    {
        if (fenetres.TryGetValue(cle, out var f) && !f.IsDisposed) { f.Activate(); if (f.WindowState == FormWindowState.Minimized) f.WindowState = FormWindowState.Maximized; return; }
        f = creer();
        f.MdiParent = this;
        f.FormClosed += (s, e) => fenetres.Remove(cle);
        fenetres[cle] = f;
        f.WindowState = FormWindowState.Maximized;
        f.Show();
    }

    public void Liste(ListSpec s) => Ouvrir(s.Cle, () => new ListForm(s));

    public void VenteComptoir()
    {
        var c = Data.Clients.FirstOrDefault(x => x.Nom == "Client comptoir");
        if (c == null) { c = new Tiers { Client = true, Code = "C0000", Nom = "Client comptoir", Delai = 0 }; Data.Save(c); }
        var p = Gc.Nouvelle(TypePiece.FA, c.Id);
        p.Echeance = DateTime.Today;
        PieceForm.Ouvrir(this, p, true);
    }

    void Sauvegarder()
    {
        var f = Theme.AskSavePath(this, $"GestionCommerciale-{DateTime.Today:yyyy-MM-dd}.db", "Sauvegarde Gestion Commerciale|*.db");
        if (f == null) return;
        try { Data.BackupTo(f); Theme.Info(this, "Sauvegarde enregistrée :\n" + f); }
        catch (Exception ex) { Theme.Erreur(this, "Échec de la sauvegarde : " + ex.Message); }
    }

    void Restaurer()
    {
        using var d = new OpenFileDialog { Filter = "Sauvegarde Gestion Commerciale|*.db", InitialDirectory = Path.Combine(Data.Folder, "sauvegardes") };
        if (d.ShowDialog(this) != DialogResult.OK) return;
        if (!Theme.Confirmer(this, "La base actuelle va être remplacée par cette sauvegarde. Continuer ?")) return;
        foreach (var f in MdiChildren) f.Close();
        try { Data.BackupTo(Path.Combine(Data.Folder, "sauvegardes", $"avant-restauration-{DateTime.Now:yyyyMMdd-HHmmss}.db")); Data.RestoreFrom(d.FileName); Theme.Info(this, "Sauvegarde restaurée."); }
        catch (Exception ex) { Theme.Erreur(this, "Échec de la restauration : " + ex.Message); }
        Ouvrir("accueil", () => new DashboardForm(this));
    }

    void ImporterJson()
    {
        using var d = new OpenFileDialog { Filter = "Sauvegarde JSON|*.json" };
        if (d.ShowDialog(this) != DialogResult.OK) return;
        try { var n = Data.ImportJson(File.ReadAllText(d.FileName)); Theme.Info(this, $"{n} éléments importés."); }
        catch (Exception ex) { Theme.Erreur(this, "Fichier invalide : " + ex.Message); }
    }

    void Effacer()
    {
        if (!Theme.Confirmer(this, "Effacer définitivement toutes les données (tiers, articles, pièces, règlements, caisse) ?\nUne sauvegarde automatique sera faite avant.")) return;
        try { Data.BackupTo(Path.Combine(Data.Folder, "sauvegardes", $"avant-effacement-{DateTime.Now:yyyyMMdd-HHmmss}.db")); } catch { }
        Data.WipeAll();
        Theme.Info(this, "Toutes les données ont été effacées.");
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
    }
}
