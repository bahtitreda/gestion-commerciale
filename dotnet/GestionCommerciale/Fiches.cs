namespace GestionCommerciale;

public static class Fiches
{
    public static bool Tiers(IWin32Window owner, Tiers t, bool client)
    {
        var neuf = t == null;
        t ??= new Tiers { Client = client, Code = (client ? "C" : "F") + (Data.Tiers.Count(x => x.Client == client) + 1).ToString("0000"), Delai = Data.Societe.Delai };
        using var f = new FicheForm(neuf ? (client ? "Nouveau client" : "Nouveau fournisseur") : (client ? "Client : " : "Fournisseur : ") + t.Nom, 760);
        f.Texte("code", "Code", t.Code);
        f.Texte("nom", "Nom / raison sociale", t.Nom);
        f.Texte("contact", "Contact", t.Contact);
        f.Texte("tel", "Téléphone", t.Tel);
        f.Texte("email", "E-mail", t.Email);
        f.Texte("ville", "Ville", t.Ville);
        f.Texte("adresse", "Adresse", t.Adresse, true);
        f.Texte("ice", "ICE / SIRET", t.ICE);
        f.Texte("if", "Identifiant fiscal", t.IdFiscal);
        f.Nombre("delai", "Délai paiement (j)", t.Delai);
        if (client) { f.Nombre("plafond", "Plafond de crédit", t.Plafond); f.Nombre("remise", "Remise habituelle %", t.Remise); }
        f.Memo("notes", "Notes", t.Notes);
        if (!neuf) f.Info("Solde actuel : " + Gc.M(Gc.Solde(t)));
        if (!neuf) f.AjouterBouton("Relevé PDF", () => Theme.ExporterPdf(f, "Releve-" + Safe(t.Nom), file => Pdf.Releve(t, file)));
        f.Valider = () =>
        {
            if (f.S("nom") == "") { Theme.Erreur(f, "Le nom est obligatoire."); return false; }
            if (Data.Tiers.Any(x => x.Id != t.Id && x.Client == client && x.Code.Equals(f.S("code"), StringComparison.OrdinalIgnoreCase) && f.S("code") != "")) { Theme.Erreur(f, "Ce code existe déjà."); return false; }
            return true;
        };
        if (f.ShowDialog(owner) != DialogResult.OK) return false;
        t.Code = f.S("code"); t.Nom = f.S("nom"); t.Contact = f.S("contact"); t.Tel = f.S("tel"); t.Email = f.S("email"); t.Ville = f.S("ville");
        t.Adresse = f.S("adresse"); t.ICE = f.S("ice"); t.IdFiscal = f.S("if"); t.Delai = (int)f.D("delai"); t.Notes = f.S("notes");
        if (client) { t.Plafond = f.D("plafond"); t.Remise = f.D("remise"); }
        Data.Save(t);
        return true;
    }

    public static string Safe(string s) => string.Concat((s ?? "").Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));

    public static bool Article(IWin32Window owner, Article a)
    {
        var neuf = a == null;
        a ??= new Article { Ref = "ART" + (Data.Articles.Count + 1).ToString("0000"), Tva = Data.Societe.TvaDefaut };
        using var f = new FicheForm(neuf ? "Nouvel article" : "Article : " + a.Designation, 760);
        f.Texte("ref", "Référence", a.Ref);
        f.Liste("nature", "Nature", new[] { "Produit", "Service" }, a.Nature);
        f.Texte("des", "Désignation", a.Designation, true);
        f.Liste("famille", "Famille", Data.Articles.Select(x => x.Famille).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct().OrderBy(x => x), a.Famille, true);
        f.Texte("unite", "Unité", a.Unite);
        f.Nombre("pa", "Prix d'achat HT", a.PrixAchat);
        f.Nombre("pv", "Prix de vente HT", a.PrixVente);
        f.Liste("tva", "TVA %", Gc.TauxTva().Select(Gc.Q), Gc.Q(a.Tva), true);
        f.Texte("cb", "Code-barres", a.CodeBarre);
        f.Nombre("s0", "Stock initial", a.StockInitial);
        f.Nombre("smin", "Stock minimum", a.StockMin);
        var fours = Data.Fournisseurs.OrderBy(x => x.Nom).ToList();
        f.Liste("four", "Fournisseur", new[] { "" }.Concat(fours.Select(x => x.Nom)), Data.TiersById(a.FournisseurId)?.Nom ?? "");
        if (!neuf) f.Info($"Stock actuel : {Gc.Q(Gc.Stock(a))} {a.Unite}    Marge unitaire : {Gc.M(a.PrixVente - a.PrixAchat)}");
        f.Valider = () =>
        {
            if (f.S("des") == "") { Theme.Erreur(f, "La désignation est obligatoire."); return false; }
            if (Data.Articles.Any(x => x.Id != a.Id && x.Ref.Equals(f.S("ref"), StringComparison.OrdinalIgnoreCase))) { Theme.Erreur(f, "Cette référence existe déjà."); return false; }
            return true;
        };
        if (f.ShowDialog(owner) != DialogResult.OK) return false;
        a.Ref = f.S("ref"); a.Nature = f.S("nature"); a.Designation = f.S("des"); a.Famille = f.S("famille"); a.Unite = f.S("unite");
        a.PrixAchat = f.D("pa"); a.PrixVente = f.D("pv"); a.Tva = f.D("tva"); a.CodeBarre = f.S("cb"); a.StockInitial = f.D("s0"); a.StockMin = f.D("smin");
        a.FournisseurId = f.Idx("four") > 0 ? fours[f.Idx("four") - 1].Id : "";
        Data.Save(a);
        return true;
    }

    public static bool Reglement(IWin32Window owner, Reglement r, bool vente, Piece piece = null)
    {
        var neuf = r == null;
        r ??= new Reglement { Vente = vente };
        if (piece != null) { r.TiersId = piece.TiersId; r.PieceId = piece.Id; r.Montant = Gc.Reste(piece); r.Vente = piece.Info.Vente; }
        vente = r.Vente;
        var tiers = (vente ? Data.Clients : Data.Fournisseurs).OrderBy(t => t.Nom).ToList();
        if (tiers.Count == 0) { Theme.Erreur(owner, vente ? "Créez d'abord un client." : "Créez d'abord un fournisseur."); return false; }
        using var f = new FicheForm(neuf ? (vente ? "Encaissement client" : "Paiement fournisseur") : "Règlement", 760);
        var ct = f.Liste("tiers", vente ? "Client" : "Fournisseur", tiers.Select(t => t.Nom), Data.TiersById(r.TiersId)?.Nom);
        var cp = f.Liste("piece", "Facture réglée", Array.Empty<string>(), null);
        f.Date("date", "Date", r.Date);
        f.Nombre("montant", "Montant", r.Montant);
        f.Liste("mode", "Mode", Types.Modes, r.Mode);
        f.Texte("ref", "Référence (chèque…)", r.Reference);
        List<Piece> ouvertes = new();
        void Remplir()
        {
            var t = ct.SelectedIndex >= 0 ? tiers[ct.SelectedIndex] : null;
            var type = vente ? TypePiece.FA : TypePiece.FF;
            ouvertes = Data.Pieces.Where(p => p.Type == type && p.TiersId == t?.Id && (Gc.Reste(p) > 0.005m || p.Id == r.PieceId)).OrderBy(p => p.Date).ToList();
            cp.Items.Clear();
            cp.Items.Add("Acompte (sans facture)");
            foreach (var p in ouvertes) cp.Items.Add($"{p.Numero} du {p.Date:dd/MM/yyyy} · reste {Gc.M(Gc.Reste(p))}");
            var i = ouvertes.FindIndex(p => p.Id == r.PieceId);
            cp.SelectedIndex = i + 1;
        }
        ct.SelectedIndexChanged += (s, e) => Remplir();
        cp.SelectedIndexChanged += (s, e) => { if (cp.SelectedIndex > 0 && neuf) f.C("montant").Text = Gc.Reste(ouvertes[cp.SelectedIndex - 1]).ToString("0.00"); };
        Remplir();
        f.Valider = () => { if (f.D("montant") <= 0) { Theme.Erreur(f, "Le montant doit être positif."); return false; } return true; };
        if (!neuf) f.AjouterBouton("Supprimer", () => { if (Theme.Confirmer(f, "Supprimer ce règlement ?")) { Data.Delete(r); f.DialogResult = DialogResult.Abort; f.Close(); } });
        var res = f.ShowDialog(owner);
        if (res != DialogResult.OK) return res == DialogResult.Abort;
        r.TiersId = tiers[ct.SelectedIndex].Id;
        r.PieceId = cp.SelectedIndex > 0 ? ouvertes[cp.SelectedIndex - 1].Id : "";
        r.Date = f.Dt("date"); r.Montant = f.D("montant"); r.Mode = f.S("mode"); r.Reference = f.S("ref");
        Data.Save(r);
        return true;
    }

    public static bool OpCaisse(IWin32Window owner, OpCaisse o, int sens)
    {
        var neuf = o == null;
        o ??= new OpCaisse();
        if (!neuf) sens = o.Montant < 0 ? -1 : 1;
        using var f = new FicheForm(sens > 0 ? "Entrée de caisse" : "Sortie de caisse", 560, 1);
        f.Date("date", "Date", o.Date);
        f.Nombre("montant", "Montant", Math.Abs(o.Montant));
        f.Texte("lib", "Libellé", o.Libelle);
        f.Valider = () => { if (f.D("montant") <= 0) { Theme.Erreur(f, "Le montant doit être positif."); return false; } return true; };
        if (!neuf) f.AjouterBouton("Supprimer", () => { if (Theme.Confirmer(f, "Supprimer cette opération ?")) { Data.Delete(o); f.DialogResult = DialogResult.Abort; f.Close(); } });
        var res = f.ShowDialog(owner);
        if (res != DialogResult.OK) return res == DialogResult.Abort;
        o.Date = f.Dt("date"); o.Montant = sens * Math.Abs(f.D("montant")); o.Libelle = f.S("lib");
        Data.Save(o);
        return true;
    }

    public static bool Mvt(IWin32Window owner)
    {
        var arts = Data.Articles.Where(a => !a.EstService).OrderBy(a => a.Ref).ToList();
        if (arts.Count == 0) { Theme.Erreur(owner, "Aucun article stocké."); return false; }
        using var f = new FicheForm("Ajustement / inventaire de stock", 600, 1);
        var ca = f.Liste("art", "Article", arts.Select(a => a.Ref + " · " + a.Designation), null);
        f.Date("date", "Date", DateTime.Today);
        f.Liste("type", "Type", new[] { "Entrée (+)", "Sortie (−)", "Inventaire : quantité comptée" }, null);
        f.Nombre("q", "Quantité", 0);
        f.Texte("motif", "Motif", "");
        var info = f.Info("");
        void Maj() { if (ca.SelectedIndex >= 0) info.Text = "Stock actuel : " + Gc.Q(Gc.Stock(arts[ca.SelectedIndex])); }
        ca.SelectedIndexChanged += (s, e) => Maj(); Maj();
        if (f.ShowDialog(owner) != DialogResult.OK) return false;
        var a = arts[ca.SelectedIndex];
        var q = f.D("q");
        var t = f.Idx("type");
        if (t == 1) q = -Math.Abs(q);
        if (t == 2) q -= Gc.Stock(a);
        Data.Save(new MvtStock { ArticleId = a.Id, Date = f.Dt("date"), Qte = q, Motif = f.S("motif") != "" ? f.S("motif") : t == 2 ? "Inventaire" : "Ajustement" });
        return true;
    }

    public static bool Societe(IWin32Window owner)
    {
        var s = Data.Societe;
        using var f = new FicheForm("Paramètres de la société", 800);
        f.Texte("nom", "Raison sociale", s.Nom, true);
        f.Texte("adresse", "Adresse", s.Adresse, true);
        f.Texte("ville", "Ville", s.Ville);
        f.Texte("tel", "Téléphone", s.Tel);
        f.Texte("email", "E-mail", s.Email);
        f.Texte("ice", "ICE / SIRET", s.ICE);
        f.Texte("rc", "RC", s.RC);
        f.Texte("if", "Identifiant fiscal", s.IdFiscal);
        f.Texte("pat", "Patente", s.Patente);
        f.Texte("cnss", "CNSS", s.CNSS);
        f.Texte("rib", "RIB", s.RIB, true);
        f.Texte("dev", "Devise (code)", s.Devise);
        f.Texte("taux", "Taux de TVA (;)", s.TauxTva);
        f.Nombre("tva", "TVA par défaut %", s.TvaDefaut);
        f.Nombre("delai", "Délai paiement (j)", s.Delai);
        f.Nombre("fond", "Fond de caisse initial", s.FondCaisse);
        f.Memo("pied", "Pied de page", s.PiedPage);
        if (f.ShowDialog(owner) != DialogResult.OK) return false;
        s.Nom = f.S("nom"); s.Adresse = f.S("adresse"); s.Ville = f.S("ville"); s.Tel = f.S("tel"); s.Email = f.S("email"); s.ICE = f.S("ice");
        s.RC = f.S("rc"); s.IdFiscal = f.S("if"); s.Patente = f.S("pat"); s.CNSS = f.S("cnss"); s.RIB = f.S("rib");
        s.Devise = f.S("dev").ToUpperInvariant(); s.TauxTva = f.S("taux"); s.TvaDefaut = f.D("tva"); s.Delai = (int)f.D("delai"); s.FondCaisse = f.D("fond"); s.PiedPage = f.S("pied");
        Data.SaveSociete(s);
        return true;
    }

    /// Sélection d'un article dans une liste filtrable (F4).
    public static Article ChoisirArticle(IWin32Window owner, bool vente)
    {
        using var f = new Form { Text = "Choisir un article", Width = 760, Height = 520, StartPosition = FormStartPosition.CenterParent, Font = Theme.Police, ShowInTaskbar = false, MinimizeBox = false };
        var q = new TextBox { Dock = DockStyle.Top, PlaceholderText = "Rechercher une référence, une désignation, un code-barres…" };
        var g = new DataGridView { Dock = DockStyle.Fill, ReadOnly = true, AutoGenerateColumns = false };
        Theme.Grid(g);
        g.Columns.Add(Theme.Col("Ref", "Référence", 110));
        g.Columns.Add(Theme.Col("Des", "Désignation", 200, fill: true));
        g.Columns.Add(Theme.Col("Prix", vente ? "Prix vente HT" : "Prix achat HT", 110, true));
        g.Columns.Add(Theme.Col("Stock", "Stock", 80, true));
        Article choix = null;
        List<Article> vis = new();
        void Rem()
        {
            var t = q.Text.Trim().ToLowerInvariant();
            vis = Data.Articles.Where(a => t == "" || (a.Ref + " " + a.Designation + " " + a.CodeBarre + " " + a.Famille).ToLowerInvariant().Contains(t)).OrderBy(a => a.Ref).ToList();
            g.Rows.Clear();
            foreach (var a in vis) g.Rows.Add(a.Ref, a.Designation, vente ? a.PrixVente : a.PrixAchat, a.EstService ? "" : Gc.Q(Gc.Stock(a)));
        }
        void Valider() { if (g.CurrentRow != null && g.CurrentRow.Index < vis.Count) { choix = vis[g.CurrentRow.Index]; f.DialogResult = DialogResult.OK; f.Close(); } }
        q.TextChanged += (s, e) => Rem();
        q.KeyDown += (s, e) => { if (e.KeyCode == Keys.Down) { g.Focus(); e.Handled = true; } if (e.KeyCode == Keys.Enter) { Valider(); e.SuppressKeyPress = true; } };
        g.CellDoubleClick += (s, e) => Valider();
        g.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { Valider(); e.Handled = true; } };
        f.KeyPreview = true; f.KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) f.Close(); };
        f.Controls.Add(g); f.Controls.Add(q);
        Rem();
        f.ShowDialog(owner);
        return choix;
    }
}
