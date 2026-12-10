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
            I("Paramètres &e-mail et relances…", () => Fiches.ParametresEmail(this)),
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
            I("&Articles", () => Liste(Listes.Articles(this)), Keys.F3, "articles"),
            Sep(),
            I("&Prospects", () => Liste(Listes.Tiers(this, true, true)), Keys.None, "clients"),
            I("&Journal des échanges clients", () => Liste(Listes.Echanges(this)), Keys.None, "clients"),
            I("Co&mmerciaux", () => Liste(Listes.Commerciaux(this)), Keys.None, "clients"));
        var ventes = M("&Ventes");
        foreach (var t in Types.Ventes) { var tt = t; ventes.DropDownItems.Add(I(tt.I().Pluriel, () => Liste(Listes.Pieces(this, tt)), tt == TypePiece.FA ? Keys.F6 : tt == TypePiece.DV ? Keys.F7 : Keys.None, Listes.Pieces(this, tt).Icone)); }
        ventes.DropDownItems.Add(Sep());
        ventes.DropDownItems.Add(I("Nouveau &devis", () => PieceForm.Ouvrir(this, Gc.Nouvelle(TypePiece.DV))));
        ventes.DropDownItems.Add(I("Nouvelle &facture", () => PieceForm.Ouvrir(this, Gc.Nouvelle(TypePiece.FA)), Keys.Control | Keys.F6));
        ventes.DropDownItems.Add(I("Vente &comptoir", VenteComptoir, Keys.F8, "caisse"));
        ventes.DropDownItems.Add(Sep());
        ventes.DropDownItems.Add(I("A&bonnements (facturation récurrente)", () => Liste(Listes.Abonnements(this)), Keys.None, "factures"));
        ventes.DropDownItems.Add(I("&Générer les factures d'abonnement", () => Outils.GenererAbonnements(this)));
        ventes.DropDownItems.Add(I("&Relances clients", () => Ouvrir("relances", () => new RelanceForm()), Keys.Control | Keys.R, "reglements"));
        var achats = M("&Achats");
        foreach (var t in Types.Achats) { var tt = t; achats.DropDownItems.Add(I(tt.I().Pluriel, () => Liste(Listes.Pieces(this, tt)), Keys.None, "achats")); }
        achats.DropDownItems.Add(Sep());
        achats.DropDownItems.Add(I("Nouvelle demande de prix", () => PieceForm.Ouvrir(this, Gc.Nouvelle(TypePiece.DF))));
        achats.DropDownItems.Add(I("Nouvelle commande fournisseur", () => PieceForm.Ouvrir(this, Gc.Nouvelle(TypePiece.CF))));
        achats.DropDownItems.Add(I("&Réapprovisionnement…", () => Outils.Reappro(this)));
        achats.DropDownItems.Add(I("Nouvelle facture fournisseur", () => PieceForm.Ouvrir(this, Gc.Nouvelle(TypePiece.FF))));
        M("&Stock",
            I("&Articles", () => Liste(Listes.Articles(this)), Keys.None, "articles"),
            I("&Mouvements de stock", () => Liste(Listes.Mouvements(this)), Keys.None, "stock"),
            I("A&justement / inventaire / transfert…", () => Fiches.Mvt(this)),
            I("&Réapprovisionnement…", () => Outils.Reappro(this), Keys.None, "achats"));
        M("&Trésorerie",
            I("&Règlements", () => Liste(Listes.Reglements(this)), Keys.F9, "reglements"),
            I("&Encaisser un client…", () => Fiches.Reglement(this, null, true)),
            I("&Payer un fournisseur…", () => Fiches.Reglement(this, null, false)),
            Sep(),
            I("&Caisse", () => Liste(Listes.Caisse(this, VenteComptoir)), Keys.F10, "caisse"),
            I("Entrée de caisse…", () => Fiches.OpCaisse(this, null, 1)),
            I("Sortie de caisse…", () => Fiches.OpCaisse(this, null, -1)));
        M("&Comptabilité",
            I("&Export des écritures vers la comptabilité…", () => Outils.ExportCompta(this), Keys.Control | Keys.E, "etats"),
            I("Paramètres &comptables (comptes et journaux)…", () => Fiches.ParametresCompta(this)),
            Sep(),
            I("Facturation électronique : export &XML (UBL)…", () => Outils.ExportUblLot(this)),
            I("Contrôle d'&intégrité des factures", () => Outils.Integrite(this)),
            I("À propos de la facture électronique au &Maroc", () => Theme.Info(this, "Facturation conforme à l'article 145 du CGI :\n- numérotation continue attribuée à la validation (brouillons « PROV- » avant),\n- factures validées non modifiables ni supprimables (corrections par avoir),\n- mentions obligatoires contrôlées (ICE, IF, RC, patente, ICE du client, mode de paiement),\n- empreinte SHA-256 chaînée pour prouver l'intégrité.\n\nFacture électronique : la DGI a annoncé une plateforme nationale au format UBL (XML) avec signature et validation en temps réel. Le décret et les spécifications ne sont pas encore publiés ; l'export XML UBL 2.1 fourni ici sera adapté quand ils le seront.")));
        M("É&tats",
            I("&Accueil (bureau)", () => Ouvrir("bureau", () => new BureauForm(this)), Keys.Control | Keys.Home, "accueil"),
            I("&Tableau de bord", () => Ouvrir("accueil", () => new DashboardForm(this)), Keys.F11, "etats"),
            I("&Statistiques et états", () => Ouvrir("etats", () => new EtatsForm()), Keys.F12, "etats"));
        var fen = M("Fe&nêtres",
            I("&Cascade", () => LayoutMdi(MdiLayout.Cascade)),
            I("Mosaïque &horizontale", () => LayoutMdi(MdiLayout.TileHorizontal)),
            I("Mosaïque &verticale", () => LayoutMdi(MdiLayout.TileVertical)),
            I("&Fermer toutes les fenêtres", () => { foreach (var f in MdiChildren) f.Close(); }));
        menu.MdiWindowListItem = fen;
        M("&Aide",
            I("&Raccourcis clavier", Raccourcis),
            I("À &propos", () => Theme.Info(this, $"Gestion Commerciale {Application.ProductVersion.Split('+')[0]}\n\nBase de données : {Data.DbPath}")));
        MainMenuStrip = menu;
        var rech = new ToolStripTextBox { Alignment = ToolStripItemAlignment.Right, Width = 220, BorderStyle = BorderStyle.FixedSingle, ToolTipText = "Recherche (client, article, numéro de pièce…) puis Entrée" };
        rech.TextBox.PlaceholderText = "Recherche…";
        rech.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Recherche.Ouvrir(this, rech.Text); } };
        menu.Items.Add(rech);

        // ruban : icônes groupées par thème
        var ruban = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 98, BackColor = Color.FromArgb(247, 248, 250), WrapContents = false, Padding = new Padding(4, 4, 4, 0), AutoScroll = false };
        var boutons = new List<(Button B, string T)>(); var groupes = new List<(Panel Gp, FlowLayoutPanel Flow, Label Cap)>();
        ruban.Paint += (s, e) => { using var pen = new Pen(Theme.Ligne); e.Graphics.DrawLine(pen, 0, ruban.Height - 1, ruban.Width, ruban.Height - 1); };
        void Groupe(string titre, params (string t, string gl, Action a, string tip)[] btns)
        {
            var gp = new Panel { Height = 90, Margin = new Padding(0, 0, 2, 0), BackColor = Color.Transparent };
            var flow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Location = new Point(2, 0), BackColor = Color.Transparent };
            var tt = new ToolTip();
            foreach (var (t, gl, a, tip) in btns)
            {
                var b = new Button { Text = t, Image = Glyphe.Dessiner(gl, 30, Color.FromArgb(52, 62, 78)), TextImageRelation = TextImageRelation.ImageAboveText, ImageAlign = ContentAlignment.TopCenter, TextAlign = ContentAlignment.BottomCenter, FlatStyle = FlatStyle.Flat, AutoSize = true, MinimumSize = new Size(62, 66), Font = new Font("Segoe UI", 8.5f), Margin = new Padding(1), Padding = new Padding(2, 4, 2, 2), Cursor = Cursors.Hand };
                b.FlatAppearance.BorderSize = 0; b.FlatAppearance.MouseOverBackColor = Theme.BleuClair; b.FlatAppearance.MouseDownBackColor = Color.FromArgb(190, 210, 238);
                b.Click += (s, e) => a();
                tt.SetToolTip(b, tip ?? t.Replace("\n", " "));
                boutons.Add((b, t));
                flow.Controls.Add(b);
            }
            var cap = new Label { Text = titre, Dock = DockStyle.Bottom, Height = 18, TextAlign = ContentAlignment.MiddleCenter, ForeColor = Color.Gray, Font = new Font("Segoe UI", 7.5f) };
            gp.Controls.Add(flow); gp.Controls.Add(cap);
            gp.Width = flow.PreferredSize.Width + 8;
            groupes.Add((gp, flow, cap));
            gp.Paint += (s, e) => { using var pen = new Pen(Color.FromArgb(214, 219, 226)); e.Graphics.DrawLine(pen, gp.Width - 1, 6, gp.Width - 1, gp.Height - 6); };
            ruban.Controls.Add(gp);
        }
        Groupe("Mon bureau",
            ("Accueil", "accueil", () => Ouvrir("bureau", () => new BureauForm(this)), "Bureau d'accueil"),
            ("Tableau de bord", "tableau", () => Ouvrir("accueil", () => new DashboardForm(this)), "Tableau de bord (F11)"),
            ("Statistiques", "graphe", () => Ouvrir("etats", () => new EtatsForm()), "Statistiques et états (F12)"),
            ("Réglages", "parametres", () => Fiches.Societe(this), "Paramètres de la société"));
        Groupe("Tiers",
            ("Clients", "client", () => Liste(Listes.Tiers(this, true)), "Clients (F2)"),
            ("Prospects", "prospect", () => Liste(Listes.Tiers(this, true, true)), "Prospects"),
            ("Fournisseurs", "fournisseur", () => Liste(Listes.Tiers(this, false)), "Fournisseurs"));
        Groupe("Articles",
            ("Liste des\narticles", "boite", () => Liste(Listes.Articles(this)), "Articles (F3)"),
            ("Mouvements\nde stock", "mouvements", () => Liste(Listes.Mouvements(this)), "Mouvements de stock"),
            ("Réappro-\nvisionner", "panier", () => Outils.Reappro(this), "Propositions de commandes fournisseurs"));
        Groupe("Facturation",
            ("Devis", "devis", () => Liste(Listes.Pieces(this, TypePiece.DV)), "Devis (F7)"),
            ("Factures", "facture", () => Liste(Listes.Pieces(this, TypePiece.FA)), "Factures (F6)"),
            ("Livraisons", "camion", () => Liste(Listes.Pieces(this, TypePiece.BL)), "Bons de livraison"),
            ("Pièces\nfournisseurs", "commande", () => Liste(Listes.Pieces(this, TypePiece.FF)), "Factures fournisseurs"));
        Groupe("Trésorerie",
            ("Règlements", "carte", () => Liste(Listes.Reglements(this)), "Règlements (F9)"),
            ("Relances", "relance", () => Ouvrir("relances", () => new RelanceForm()), "Relances clients (Ctrl+R)"),
            ("Caisse", "caisse", () => Liste(Listes.Caisse(this, VenteComptoir)), "Caisse (F10)"));
        Groupe("Comptabilité",
            ("Export\ncompta", "compta", () => Outils.ExportCompta(this), "Export des écritures vers la comptabilité (Ctrl+E)"),
            ("XML\nUBL", "xml", () => Outils.ExportUblLot(this), "Facturation électronique : export XML (UBL)"),
            ("Intégrité", "bouclier", () => Outils.Integrite(this), "Contrôle d'intégrité des factures validées"));
        Groupe("Sauvegarde", ("Sauvegarde", "sauvegarde", Sauvegarder, "Sauvegarder la base"));
        // le ruban s'adapte : libellés sous les icônes si la place suffit, sinon icônes seules (avec info-bulle)
        bool calcul = false;
        void Appliquer(bool compact)
        {
            float k = DeviceDpi / 96f;
            int hMax = 0;
            foreach (var (gp, flow, cap) in groupes)
            {
                int w = 0, h = 0;
                foreach (Control c in flow.Controls)
                {
                    if (c is not Button b) continue;
                    var t = boutons.First(x => x.B == b).T;
                    b.AutoSize = false;
                    b.Text = compact ? "" : t;
                    b.Padding = compact ? new Padding(2) : new Padding(2, 4, 2, 2);
                    Size sz;
                    if (compact) sz = new Size((int)(46 * k), (int)(46 * k));
                    else
                    {
                        var m = TextRenderer.MeasureText(t, b.Font);
                        sz = new Size(Math.Max((int)(62 * k), m.Width + (int)(14 * k)), (int)(40 * k) + m.Height + (int)(8 * k));
                    }
                    b.MinimumSize = Size.Empty; b.Size = sz;
                    w += sz.Width + b.Margin.Horizontal; h = Math.Max(h, sz.Height + b.Margin.Vertical);
                }
                flow.AutoSize = false; flow.Size = new Size(w, h);
                gp.Size = new Size(w + 8, h + cap.Height + 2);
                hMax = Math.Max(hMax, gp.Height);
            }
            ruban.Height = hMax + ruban.Padding.Vertical + 2;
        }
        void Ajuster()
        {
            if (calcul) return; calcul = true;
            try
            {
                ruban.SuspendLayout();
                Appliquer(false);
                int total = groupes.Sum(g => g.Gp.Width + g.Gp.Margin.Horizontal) + ruban.Padding.Horizontal;
                if (total > ruban.ClientSize.Width) Appliquer(true);
                bool deborde = groupes.Sum(g => g.Gp.Width + g.Gp.Margin.Horizontal) + ruban.Padding.Horizontal > ruban.ClientSize.Width;
                ruban.AutoScroll = deborde;
                if (deborde) ruban.Height += SystemInformation.HorizontalScrollBarHeight;
                ruban.ResumeLayout();
            }
            finally { calcul = false; }
        }
        ruban.SizeChanged += (s, e) => Ajuster();
        Shown += (s, e) => Ajuster();
        Ajuster();

        // barre de navigation
        var navPanel = new Panel { Dock = DockStyle.Left, Width = 215, BackColor = Theme.Nav, Visible = false };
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
        var split = new Splitter { Dock = DockStyle.Left, Width = 4, BackColor = Theme.Ligne, Visible = false };
        var navItem = new ToolStripMenuItem("Barre de &navigation") { CheckOnClick = true, ShortcutKeys = Keys.Control | Keys.B };
        navItem.CheckedChanged += (s, e) => { navPanel.Visible = split.Visible = navItem.Checked; };
        fen.DropDownItems.Insert(0, new ToolStripSeparator());
        fen.DropDownItems.Insert(0, navItem);

        var ss = new StatusStrip { BackColor = Color.FromArgb(225, 231, 240) };
        ss.Items.AddRange(new ToolStripItem[] { sSociete, new ToolStripSeparator(), sBase, sInfo, new ToolStripSeparator(), sDate });

        Controls.Add(split); Controls.Add(navPanel); Controls.Add(ruban); Controls.Add(menu); Controls.Add(ss);
        foreach (Control c in Controls) if (c is MdiClient mc) mc.BackColor = Color.FromArgb(214, 221, 231);

        Data.Changed += MajStatut;
        MajStatut();
        Shown += (s, e) =>
        {
            Ouvrir("bureau", () => new BureauForm(this));
            if (Data.Tiers.Count == 0 && Data.Articles.Count == 0 && Data.Pieces.Count == 0)
            {
                var r = MessageBox.Show(this, "Bienvenue dans Gestion Commerciale.\n\nVotre base est vide. Voulez-vous charger des données de démonstration pour découvrir le logiciel ?\n\n(Oui : données d'exemple, que vous pourrez effacer ensuite dans Fichier.\nNon : renseigner d'abord votre société.)", "Bienvenue", MessageBoxButtons.YesNo, MessageBoxIcon.Information);
                if (r == DialogResult.Yes) Gc.Demo(); else Fiches.Societe(this);
            }
            try
            {
                Outils.GenererAbonnements(this, true);
                if (Data.Societe.RelanceAuto && Mail.Configure)
                {
                    Cursor = Cursors.WaitCursor;
                    var (n, err) = Mail.RelancesAuto();
                    Cursor = Cursors.Default;
                    if (n > 0 || err.Count > 0) Theme.Info(this, $"Relances automatiques : {n} e-mail(s) envoyé(s)." + (err.Count > 0 ? "\n\nNon envoyées :\n" + string.Join("\n", err.Take(10)) : ""));
                }
            }
            catch (Exception ex) { Theme.Erreur(this, ex.Message); }
        };
        FormClosed += (s, e) => Data.Close();
    }

    void Raccourcis() => Theme.Info(this, "F2 Clients · F3 Articles · F6 Factures · F7 Devis · F8 Vente comptoir · F9 Règlements · F10 Caisse · F11 Tableau de bord · F12 États · Ctrl+R Relances · Ctrl+E Export comptable · Ctrl+Origine Accueil · Ctrl+B barre de navigation\n\nDans une liste : Inser nouveau · Entrée modifier · Suppr supprimer · Ctrl+F rechercher · F5 actualiser\n\nDans une pièce : F4 choisir un article · Ctrl+S enregistrer · Ctrl+P imprimer / PDF · Échap fermer\n\nRecherche globale : zone « Recherche… » en haut à droite, puis Entrée.");

    void MajStatut()
    {
        Text = "Gestion Commerciale - " + Data.Societe.Nom;
        sSociete.Text = Data.Societe.Nom;
        sBase.Text = "Base : " + Data.DbPath;
        sInfo.Text = $"{Data.Clients.Count()} clients · {Data.Articles.Count} articles · {Data.Pieces.Count} pièces";
        sDate.Text = $"Exercice du 01/01/{DateTime.Today.Year} au 31/12/{DateTime.Today.Year}    {DateTime.Today:dd/MM/yyyy}";
    }

    public void Ouvrir(string cle, Func<Form> creer)
    {
        if (fenetres.TryGetValue(cle, out var f) && !f.IsDisposed) { f.Activate(); if (f.WindowState == FormWindowState.Minimized) f.WindowState = FormWindowState.Maximized; return; }
        f = creer();
        f.MdiParent = this;
        f.FormClosed += (s, e) => fenetres.Remove(cle);
        fenetres[cle] = f;
        f.Show();
        f.WindowState = FormWindowState.Maximized;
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
