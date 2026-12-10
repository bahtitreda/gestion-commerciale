namespace GestionCommerciale;

public static class Fiches
{
    public static bool Tiers(IWin32Window owner, Tiers t, bool client, bool prospect = false)
    {
        var neuf = t == null;
        t ??= new Tiers { Client = client, Prospect = prospect, Code = (client ? "C" : "F") + (Data.Tiers.Count(x => x.Client == client) + 1).ToString("0000"), Delai = Data.Societe.Delai };
        using var f = new FicheForm(neuf ? (client ? (t.Prospect ? "Nouveau prospect" : "Nouveau client") : "Nouveau fournisseur") : (client ? (t.Prospect ? "Prospect : " : "Client : ") : "Fournisseur : ") + t.Nom, 760);
        f.Texte("code", "Code", t.Code);
        f.Texte("nom", "Nom / raison sociale", t.Nom);
        f.Texte("contact", "Contact", t.Contact);
        f.Texte("tel", "Téléphone", t.Tel);
        f.Texte("email", "E-mail", t.Email);
        f.Texte("ville", "Ville", t.Ville);
        f.Texte("adresse", "Adresse", t.Adresse, true);
        f.Texte("ice", "ICE (15 chiffres)", t.ICE);
        f.Texte("if", "Identifiant fiscal", t.IdFiscal);
        f.Nombre("delai", "Délai paiement (j)", t.Delai);
        if (client)
        {
            f.Nombre("plafond", "Plafond de crédit", t.Plafond); f.Nombre("remise", "Remise habituelle %", t.Remise);
            f.Liste("cat", "Catégorie tarifaire", new[] { "" }.Concat(Gc.Categories()), t.CategorieTarif);
            f.Liste("statut", "Statut", new[] { "Client", "Prospect" }, t.Prospect ? "Prospect" : "Client");
            f.Liste("com", "Commercial", new[] { "" }.Concat(Data.Commerciaux.Where(c => c.Actif || c.Id == t.CommercialId).OrderBy(c => c.Nom).Select(c => c.Nom)), Data.CommercialById(t.CommercialId)?.Nom ?? "");
        }
        f.Memo("notes", "Notes", t.Notes);
        if (!neuf) f.Info("Solde actuel : " + Gc.M(Gc.Solde(t)));
        if (!neuf && client) f.AjouterBouton("Échanges…", () => Outils.Dialogue(f, Listes.Echanges(f, t.Id)));
        if (!neuf) f.AjouterBouton("Relevé PDF", () => Theme.ExporterPdf(f, "Releve-" + Safe(t.Nom), file => Pdf.Releve(t, file)));
        f.Valider = () =>
        {
            if (f.S("nom") == "") { Theme.Erreur(f, "Le nom est obligatoire."); return false; }
            if (f.S("ice") != "" && !Gc.IceValide(f.S("ice")) && !Theme.Confirmer(f, "L'ICE marocain comporte 15 chiffres. Enregistrer quand même ?")) return false;
            if (Data.Tiers.Any(x => x.Id != t.Id && x.Client == client && x.Code.Equals(f.S("code"), StringComparison.OrdinalIgnoreCase) && f.S("code") != "")) { Theme.Erreur(f, "Ce code existe déjà."); return false; }
            return true;
        };
        if (f.ShowDialog(owner) != DialogResult.OK) return false;
        t.Code = f.S("code"); t.Nom = f.S("nom"); t.Contact = f.S("contact"); t.Tel = f.S("tel"); t.Email = f.S("email"); t.Ville = f.S("ville");
        t.Adresse = f.S("adresse"); t.ICE = f.S("ice"); t.IdFiscal = f.S("if"); t.Delai = (int)f.D("delai"); t.Notes = f.S("notes");
        if (client) { t.Plafond = f.D("plafond"); t.Remise = f.D("remise"); t.CategorieTarif = f.S("cat"); t.Prospect = f.S("statut") == "Prospect"; t.CommercialId = Data.Commerciaux.FirstOrDefault(c => c.Nom == f.S("com"))?.Id ?? ""; }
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
        f.Nombre("smax", "Stock maximum", a.StockMax);
        f.Nombre("frais", "Frais d'approche %", a.FraisApproche);
        var fours = Data.Fournisseurs.OrderBy(x => x.Nom).ToList();
        f.Liste("four", "Fournisseur", new[] { "" }.Concat(fours.Select(x => x.Nom)), Data.TiersById(a.FournisseurId)?.Nom ?? "");
        if (!neuf)
        {
            var mg = Gc.Marges(a);
            f.Info($"Stock actuel : {Gc.Q(Gc.Stock(a))} {a.Unite}" + (Gc.MultiDepots ? " (" + string.Join(", ", Gc.Depots().Select(d => d + " : " + Gc.Q(Gc.Stock(a, d)))) + ")" : "") + $"    En commande : {Gc.Q(Gc.EnCommande(a))}");
            f.Info($"Prix de revient : {Gc.M(a.PrixRevient)}    Marge : {Gc.M(mg.Marge)}    Taux de marge : {Gc.Q(mg.TauxMarge)} %    Taux de marque : {Gc.Q(mg.TauxMarque)} %    Tarifs spéciaux : {Data.Prix.Count(x => x.ArticleId == a.Id)}");
        }
        f.AjouterBouton("Calculer le prix de vente…", () =>
        {
            using var c = new FicheForm("Prix de vente à partir de la marge", 520, 1);
            c.Liste("mode", "Calcul", new[] { "Taux de marge (sur prix de revient)", "Taux de marque (sur prix de vente)", "Coefficient multiplicateur" }, null);
            c.Nombre("v", "Valeur", 30);
            if (c.ShowDialog(f) != DialogResult.OK) return;
            var pr = Math.Round(f.D("pa") * (1 + f.D("frais") / 100m), 4);
            var v = c.D("v");
            var pv = c.Idx("mode") switch { 0 => pr * (1 + v / 100m), 1 => v < 100 ? pr / (1 - v / 100m) : 0, _ => pr * v };
            f.C("pv").Text = Gc.R2(pv).ToString("0.00");
        });
        if (!neuf) f.AjouterBouton("Tarifs…", () => Tarifs(f, a));
        f.Valider = () =>
        {
            if (f.S("des") == "") { Theme.Erreur(f, "La désignation est obligatoire."); return false; }
            if (Data.Articles.Any(x => x.Id != a.Id && x.Ref.Equals(f.S("ref"), StringComparison.OrdinalIgnoreCase))) { Theme.Erreur(f, "Cette référence existe déjà."); return false; }
            return true;
        };
        if (f.ShowDialog(owner) != DialogResult.OK) return false;
        a.Ref = f.S("ref"); a.Nature = f.S("nature"); a.Designation = f.S("des"); a.Famille = f.S("famille"); a.Unite = f.S("unite");
        a.PrixAchat = f.D("pa"); a.PrixVente = f.D("pv"); a.Tva = f.D("tva"); a.CodeBarre = f.S("cb"); a.StockInitial = f.D("s0"); a.StockMin = f.D("smin"); a.StockMax = f.D("smax"); a.FraisApproche = f.D("frais");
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
        var tiers = (vente ? Data.ClientsEtProspects : Data.Fournisseurs).OrderBy(t => t.Nom).ToList();
        if (tiers.Count == 0) { Theme.Erreur(owner, vente ? "Créez d'abord un client." : "Créez d'abord un fournisseur."); return false; }
        using var f = new FicheForm(neuf ? (vente ? "Encaissement client" : "Paiement fournisseur") : "Règlement", 760);
        var ct = f.Liste("tiers", vente ? "Client" : "Fournisseur", tiers.Select(t => t.Nom), Data.TiersById(r.TiersId)?.Nom);
        var cp = f.Liste("piece", "Facture réglée", Array.Empty<string>(), null);
        f.Date("date", "Date", r.Date);
        f.Nombre("montant", "Montant", r.Montant);
        f.Liste("mode", "Mode", r.Mode == Gc.ModeEcart ? Types.Modes.Append(Gc.ModeEcart) : Types.Modes, r.Mode);
        f.Texte("ref", "Référence (chèque…)", r.Reference);
        List<Piece> ouvertes = new();
        void Remplir()
        {
            var t = ct.SelectedIndex >= 0 ? tiers[ct.SelectedIndex] : null;
            var type = vente ? TypePiece.FA : TypePiece.FF;
            ouvertes = Data.Pieces.Where(p => (p.Type == type || (vente && p.Type == TypePiece.AC)) && !p.Brouillon && p.TiersId == t?.Id && (Gc.Reste(p) > 0.005m || p.Id == r.PieceId)).OrderBy(p => p.Date).ToList();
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
        var pr = Data.PieceById(r.PieceId);
        if (pr != null && r.Mode != Gc.ModeEcart)
        {
            var reste = Gc.Reste(pr);
            if (reste > 0.005m && reste <= Data.Societe.EcartMax && Theme.Confirmer(owner, $"Il reste {Gc.M(reste)} sur {pr.Numero}. Solder cet écart de règlement (passé en {(vente ? "charge" : "produit")} en comptabilité) ?"))
                Gc.SolderEcart(pr);
        }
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
        var multi = Gc.MultiDepots;
        var deps = Gc.Depots();
        using var f = new FicheForm(multi ? "Ajustement, inventaire ou transfert de stock" : "Ajustement / inventaire de stock", 600, 1);
        var ca = f.Liste("art", "Article", arts.Select(a => a.Ref + " · " + a.Designation), null);
        f.Date("date", "Date", DateTime.Today);
        var types = new List<string> { "Entrée (+)", "Sortie (−)", "Inventaire : quantité comptée" };
        if (multi) types.Add("Transfert vers un autre dépôt");
        var ct = f.Liste("type", "Type", types, null);
        var cd = multi ? f.Liste("dep", "Dépôt", deps, deps[0]) : null;
        var cv = multi ? f.Liste("vers", "Vers le dépôt", deps, deps.Length > 1 ? deps[1] : deps[0]) : null;
        f.Nombre("q", "Quantité", 0);
        f.Texte("motif", "Motif", "");
        var info = f.Info("");
        string Dep() => multi ? f.S("dep") : null;
        void Maj()
        {
            if (ca.SelectedIndex < 0) return;
            var a = arts[ca.SelectedIndex];
            info.Text = "Stock actuel : " + Gc.Q(Gc.Stock(a)) + (multi ? "   (" + string.Join(", ", deps.Select(d => d + " : " + Gc.Q(Gc.Stock(a, d)))) + ")" : "");
            if (cv != null) cv.Enabled = ct.SelectedIndex == 3;
        }
        ca.SelectedIndexChanged += (s, e) => Maj(); ct.SelectedIndexChanged += (s, e) => Maj(); Maj();
        f.Valider = () =>
        {
            if (ct.SelectedIndex == 3 && f.S("dep") == f.S("vers")) { Theme.Erreur(f, "Choisissez deux dépôts différents."); return false; }
            if (ct.SelectedIndex == 3 && f.D("q") <= 0) { Theme.Erreur(f, "Indiquez la quantité à transférer."); return false; }
            return true;
        };
        if (f.ShowDialog(owner) != DialogResult.OK) return false;
        var art = arts[ca.SelectedIndex];
        var q = f.D("q");
        var t = f.Idx("type");
        if (t == 3) { Gc.Transferer(art, f.S("dep"), f.S("vers"), Math.Abs(q), f.Dt("date")); return true; }
        if (t == 1) q = -Math.Abs(q);
        if (t == 2) q -= Gc.Stock(art, multi ? Dep() : null);
        var dep = multi && f.S("dep") != Gc.DepotPrincipal ? f.S("dep") : "";
        Data.Save(new MvtStock { ArticleId = art.Id, Date = f.Dt("date"), Qte = q, Depot = dep, Motif = f.S("motif") != "" ? f.S("motif") : t == 2 ? "Inventaire" : "Ajustement" });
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
        f.Texte("ice", "ICE (15 chiffres)", s.ICE);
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
        f.Texte("cats", "Catégories tarifaires (;)", s.Categories, true);
        f.Texte("deps", "Dépôts (;)", s.Depots, true);
        f.Nombre("tport", "TVA frais de port %", s.TvaPort);
        f.Nombre("ecart", "Écart de règlement max", s.EcartMax);
        f.Liste("mpa", "Mise à jour prix d'achat", new[] { "Prix moyen pondéré", "Dernier prix d'achat", "Aucune mise à jour" }, s.MethodePrixAchat);
        f.Memo("pied", "Pied de page", s.PiedPage);
        f.AjouterBouton("Comptabilité…", () => ParametresCompta(f));
        f.AjouterBouton("E-mail et relances…", () => ParametresEmail(f));
        if (f.ShowDialog(owner) != DialogResult.OK) return false;
        s.Nom = f.S("nom"); s.Adresse = f.S("adresse"); s.Ville = f.S("ville"); s.Tel = f.S("tel"); s.Email = f.S("email"); s.ICE = f.S("ice");
        s.RC = f.S("rc"); s.IdFiscal = f.S("if"); s.Patente = f.S("pat"); s.CNSS = f.S("cnss"); s.RIB = f.S("rib");
        s.Devise = f.S("dev").ToUpperInvariant(); s.TauxTva = f.S("taux"); s.TvaDefaut = f.D("tva"); s.Delai = (int)f.D("delai"); s.FondCaisse = f.D("fond"); s.PiedPage = f.S("pied"); s.Categories = f.S("cats");
        s.Depots = string.IsNullOrWhiteSpace(f.S("deps")) ? "Principal" : f.S("deps"); s.TvaPort = f.D("tport"); s.EcartMax = f.D("ecart"); s.MethodePrixAchat = f.S("mpa");
        Data.SaveSociete(s);
        return true;
    }

    // ---------- nouvelles fiches (v2.2) ----------

    public static bool Echange(IWin32Window owner, Echange e, string tiersId)
    {
        var neuf = e == null;
        e ??= new Echange { TiersId = tiersId ?? "" };
        var tiers = Data.ClientsEtProspects.OrderBy(t => t.Nom).ToList();
        if (tiers.Count == 0) { Theme.Erreur(owner, "Créez d'abord un client ou un prospect."); return false; }
        using var f = new FicheForm(neuf ? "Nouvel échange" : "Échange", 700);
        var ct = f.Liste("tiers", "Client / prospect", tiers.Select(t => t.Nom + (t.Prospect ? " (prospect)" : "")), null);
        var i = tiers.FindIndex(t => t.Id == e.TiersId); if (i >= 0) ct.SelectedIndex = i;
        f.Date("date", "Date", e.Date);
        f.Liste("genre", "Type", Types.TypesEchange, e.Genre);
        f.Texte("objet", "Objet", e.Objet, true);
        f.Memo("notes", "Compte rendu", e.Notes);
        var p = Data.PieceById(e.PieceId);
        if (p != null) f.Info($"Pièce liée : {p.Info.Nom} {p.Numero}" + (e.Niveau > 0 ? $" · relance niveau {e.Niveau}" : ""));
        if (!neuf) f.AjouterBouton("Supprimer", () => { if (Theme.Confirmer(f, "Supprimer cet échange ?")) { Data.Delete(e); f.DialogResult = DialogResult.Abort; f.Close(); } });
        f.Valider = () => { if (ct.SelectedIndex < 0) { Theme.Erreur(f, "Choisissez le client."); return false; } return true; };
        var res = f.ShowDialog(owner);
        if (res != DialogResult.OK) return res == DialogResult.Abort;
        e.TiersId = tiers[ct.SelectedIndex].Id; e.Date = f.Dt("date"); e.Genre = f.S("genre"); e.Objet = f.S("objet"); e.Notes = f.S("notes");
        Data.Save(e);
        return true;
    }

    public static bool Abonnement(IWin32Window owner, Abonnement a, Piece modele = null)
    {
        var neuf = a == null;
        if (a == null)
        {
            if (modele == null) { Theme.Info(owner, "Pour créer un abonnement, ouvrez la facture ou le devis qui sert de modèle et cliquez sur « Abonnement… ».\nLes lignes de cette pièce seront facturées à chaque période."); return false; }
            a = new Abonnement { TiersId = modele.TiersId, Libelle = string.Join(", ", modele.Lignes.Select(l => l.Designation).Take(2)), ProchaineDate = DateTime.Today.AddMonths(1) };
            a.SetLignes(modele.Lignes.Where(l => l.AcompteId == "").Select(l => l.Clone()).ToList());
        }
        var tiers = Data.Clients.OrderBy(t => t.Nom).ToList();
        if (tiers.Count == 0) { Theme.Erreur(owner, "Créez d'abord un client."); return false; }
        using var f = new FicheForm(neuf ? "Nouvel abonnement" : "Abonnement : " + a.Libelle, 720);
        var ct = f.Liste("tiers", "Client", tiers.Select(t => t.Nom), Data.TiersById(a.TiersId)?.Nom);
        f.Texte("lib", "Libellé", a.Libelle, true);
        f.Liste("per", "Périodicité", Types.Periodicites, a.Periodicite);
        f.Date("next", "Prochaine facture", a.ProchaineDate);
        var fin = f.Date("fin", "Fin (facultative)", a.DateFin ?? DateTime.Today.AddYears(1));
        fin.ShowCheckBox = true; fin.Checked = a.DateFin.HasValue;
        f.Liste("actif", "Actif", new[] { "Oui", "Non" }, a.Actif ? "Oui" : "Non");
        f.Liste("val", "Factures créées", new[] { "Validées automatiquement", "En brouillon (à vérifier)" }, a.Valider ? "Validées automatiquement" : "En brouillon (à vérifier)");
        var l = a.GetLignes();
        var tmp = new Piece { Type = TypePiece.FA, Lignes = l };
        f.Info($"{l.Count} ligne(s) facturée(s) à chaque période : {Gc.M(Gc.Tot(tmp).HT)} HT, {Gc.M(Gc.Tot(tmp).TTC)} TTC");
        var nb = Data.Pieces.Count(p => p.AbonnementId == a.Id);
        if (nb > 0) f.Info($"{nb} facture(s) déjà générée(s)");
        if (!neuf) f.AjouterBouton("Supprimer", () => { if (Theme.Confirmer(f, "Supprimer cet abonnement ? Les factures déjà créées sont conservées.")) { Data.Delete(a); f.DialogResult = DialogResult.Abort; f.Close(); } });
        var res = f.ShowDialog(owner);
        if (res != DialogResult.OK) return res == DialogResult.Abort;
        a.TiersId = tiers[ct.SelectedIndex].Id; a.Libelle = f.S("lib"); a.Periodicite = f.S("per"); a.ProchaineDate = f.Dt("next");
        a.DateFin = fin.Checked ? fin.Value.Date : null; a.Actif = f.S("actif") == "Oui"; a.Valider = f.Idx("val") == 0;
        Data.Save(a);
        return true;
    }

    /// Grille tarifaire d'un article : prix par client ou par catégorie, avec paliers de quantité.
    public static void Tarifs(IWin32Window owner, Article a)
    {
        using var f = new Form { Text = "Tarifs : " + a.Designation, Size = new Size(720, 440), StartPosition = FormStartPosition.CenterParent, Font = Theme.Police, ShowInTaskbar = false, MinimizeBox = false };
        var g = new DataGridView { Dock = DockStyle.Fill, ReadOnly = true, AutoGenerateColumns = false };
        Theme.Grid(g);
        g.Columns.Add(Theme.Col("Pour", "S'applique à", 260, fill: true)); g.Columns.Add(Theme.Col("Q", "À partir de (qté)", 120, true)); g.Columns.Add(Theme.Col("P", "Prix HT", 120, true));
        var info = new Label { Dock = DockStyle.Top, Height = 44, Padding = new Padding(10, 6, 10, 0), ForeColor = Color.DimGray, Text = $"Prix de base (fiche article) : {Gc.M(a.PrixVente)}. Priorité : prix du client, puis prix de sa catégorie tarifaire, puis prix général par quantité, puis prix de base." };
        var ts = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 46, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(8), BackColor = Color.FromArgb(226, 231, 238) };
        List<PrixArticle> l = new();
        string Pour(PrixArticle p) => p.TiersId != "" ? "Client : " + (Data.TiersById(p.TiersId)?.Nom ?? "?") : p.Categorie != "" ? "Catégorie : " + p.Categorie : "Tous les clients";
        void Rem()
        {
            l = Data.Prix.Where(x => x.ArticleId == a.Id).OrderBy(x => x.TiersId == "" ? 1 : 0).ThenBy(Pour).ThenBy(x => x.QteMin).ToList();
            g.Rows.Clear(); foreach (var p in l) g.Rows.Add(Pour(p), p.QteMin, p.Prix);
        }
        void Edit(PrixArticle p)
        {
            var neuf = p == null; p ??= new PrixArticle { ArticleId = a.Id, Prix = a.PrixVente };
            var clients = Data.Clients.OrderBy(t => t.Nom).ToList();
            var choix = new List<string> { "Tous les clients" }; choix.AddRange(Gc.Categories().Select(c => "Catégorie : " + c)); choix.AddRange(clients.Select(c => "Client : " + c.Nom));
            using var e = new FicheForm(neuf ? "Nouveau tarif" : "Tarif", 620, 1);
            e.Liste("pour", "S'applique à", choix, Pour(p));
            e.Nombre("q", "À partir de (qté)", p.QteMin);
            e.Nombre("p", "Prix HT", p.Prix);
            if (e.ShowDialog(f) != DialogResult.OK) return;
            var i = e.Idx("pour"); var nc = Gc.Categories().Length;
            p.TiersId = i > nc ? clients[i - nc - 1].Id : ""; p.Categorie = i >= 1 && i <= nc ? Gc.Categories()[i - 1] : "";
            p.QteMin = Math.Max(1, e.D("q")); p.Prix = e.D("p");
            Data.Save(p); Rem();
        }
        PrixArticle Cur() => g.CurrentRow != null && g.CurrentRow.Index < l.Count ? l[g.CurrentRow.Index] : null;
        void B(string t, Action act) { var b = new Button { Text = t, AutoSize = true, Height = 30 }; b.Click += (s, e) => act(); ts.Controls.Add(b); }
        B("Fermer", f.Close);
        B("Supprimer", () => { var p = Cur(); if (p != null && Theme.Confirmer(f, "Supprimer ce tarif ?")) { Data.Delete(p); Rem(); } });
        B("Modifier", () => { var p = Cur(); if (p != null) Edit(p); });
        B("Ajouter", () => Edit(null));
        g.CellDoubleClick += (s, e) => { var p = Cur(); if (p != null) Edit(p); };
        f.Controls.Add(g); f.Controls.Add(info); f.Controls.Add(ts);
        Rem();
        f.ShowDialog(owner);
    }

    public static bool ParametresCompta(IWin32Window owner)
    {
        var s = Data.Societe;
        using var f = new FicheForm("Paramètres comptables (plan comptable marocain)", 760);
        f.Info("Comptes généraux");
        f.Texte("cli", "Clients", s.CptClient); f.Texte("fou", "Fournisseurs", s.CptFournisseur);
        f.Texte("vte", "Ventes marchandises", s.CptVente); f.Texte("vts", "Ventes services", s.CptVenteService);
        f.Texte("ach", "Achats marchandises", s.CptAchat); f.Texte("acs", "Achats non stockés", s.CptAchatService);
        f.Texte("tvc", "TVA facturée", s.CptTvaCollectee); f.Texte("tvd", "TVA récupérable", s.CptTvaDeductible);
        f.Texte("aco", "Acomptes clients", s.CptAcompteClient); f.Texte("bq", "Banque", s.CptBanque);
        f.Texte("ca", "Caisse", s.CptCaisse);
        f.Texte("pv", "Port facturé", s.CptPortVente); f.Texte("pa", "Port sur achats", s.CptPortAchat);
        f.Texte("ec", "Écarts (charges)", s.CptEcartCharge); f.Texte("ep", "Écarts (produits)", s.CptEcartProduit);
        f.Info("Journaux");
        f.Texte("jv", "Ventes", s.JnlVente); f.Texte("ja", "Achats", s.JnlAchat);
        f.Texte("jb", "Banque", s.JnlBanque); f.Texte("jc", "Caisse", s.JnlCaisse);
        f.Texte("jo", "Opérations diverses", s.JnlOD);
        if (f.ShowDialog(owner) != DialogResult.OK) return false;
        s.CptClient = f.S("cli"); s.CptFournisseur = f.S("fou"); s.CptVente = f.S("vte"); s.CptVenteService = f.S("vts"); s.CptAchat = f.S("ach"); s.CptAchatService = f.S("acs");
        s.CptTvaCollectee = f.S("tvc"); s.CptTvaDeductible = f.S("tvd"); s.CptAcompteClient = f.S("aco"); s.CptBanque = f.S("bq"); s.CptCaisse = f.S("ca");
        s.CptPortVente = f.S("pv"); s.CptPortAchat = f.S("pa"); s.CptEcartCharge = f.S("ec"); s.CptEcartProduit = f.S("ep"); s.JnlOD = f.S("jo").ToUpperInvariant();
        s.JnlVente = f.S("jv").ToUpperInvariant(); s.JnlAchat = f.S("ja").ToUpperInvariant(); s.JnlBanque = f.S("jb").ToUpperInvariant(); s.JnlCaisse = f.S("jc").ToUpperInvariant();
        Data.SaveSociete(s);
        return true;
    }

    public static bool ParametresEmail(IWin32Window owner)
    {
        var s = Data.Societe;
        static string Aff(string t) => (t ?? "").Replace("\\n", "\n").Replace("\r\n", "\n").Replace("\n", "\r\n");
        using var f = new FicheForm("E-mail et relances", 820);
        f.Info("Serveur d'envoi (SMTP) : demandez ces informations à votre hébergeur de messagerie");
        f.Texte("srv", "Serveur SMTP", s.SmtpServeur); f.Nombre("port", "Port", s.SmtpPort);
        f.Liste("ssl", "Connexion sécurisée", new[] { "Oui (SSL/TLS)", "Non" }, s.SmtpSsl ? "Oui (SSL/TLS)" : "Non");
        f.Texte("exp", "Adresse d'envoi", s.EmailExpediteur != "" ? s.EmailExpediteur : s.Email);
        f.Texte("user", "Identifiant", s.SmtpUtilisateur);
        var pw = f.Texte("pw", "Mot de passe", Mail.Lire(s.SmtpMotDePasse)); pw.UseSystemPasswordChar = true;
        f.Info("Relances");
        f.Texte("jours", "Paliers (jours de retard)", s.RelanceJours);
        f.Liste("auto", "Envoi automatique", new[] { "Non", "Oui, au démarrage du logiciel" }, s.RelanceAuto ? "Oui, au démarrage du logiciel" : "Non");
        var t1 = f.Memo("t1", "Texte relance 1", Aff(s.RelanceTexte1)); var t2 = f.Memo("t2", "Texte relance 2", Aff(s.RelanceTexte2)); var t3 = f.Memo("t3", "Texte relance 3", Aff(s.RelanceTexte3));
        foreach (var t in new[] { t1, t2, t3 }) t.Height = 80;
        f.Info("Champs : {numero} {date} {montant} {echeance} {reste} {client} {societe}");
        f.AjouterBouton("Envoyer un test", () =>
        {
            var old = (s.SmtpServeur, s.SmtpPort, s.SmtpSsl, s.EmailExpediteur, s.SmtpUtilisateur, s.SmtpMotDePasse);
            try
            {
                s.SmtpServeur = f.S("srv"); s.SmtpPort = (int)f.D("port"); s.SmtpSsl = f.Idx("ssl") == 0; s.EmailExpediteur = f.S("exp"); s.SmtpUtilisateur = f.S("user"); s.SmtpMotDePasse = pw.Text;
                Cursor.Current = Cursors.WaitCursor;
                Mail.Envoyer(f.S("exp"), "Test Gestion Commerciale", "Ce message confirme que l'envoi d'e-mails fonctionne.");
                Theme.Info(f, "Message de test envoyé à " + f.S("exp") + ".");
            }
            catch (Exception ex) { Theme.Erreur(f, "Échec de l'envoi : " + ex.Message); }
            finally { (s.SmtpServeur, s.SmtpPort, s.SmtpSsl, s.EmailExpediteur, s.SmtpUtilisateur, s.SmtpMotDePasse) = old; Cursor.Current = Cursors.Default; }
        });
        if (f.ShowDialog(owner) != DialogResult.OK) return false;
        s.SmtpServeur = f.S("srv"); s.SmtpPort = (int)f.D("port"); s.SmtpSsl = f.Idx("ssl") == 0; s.EmailExpediteur = f.S("exp"); s.SmtpUtilisateur = f.S("user");
        s.SmtpMotDePasse = Mail.Proteger(pw.Text);
        s.RelanceJours = f.S("jours"); s.RelanceAuto = f.Idx("auto") == 1;
        s.RelanceTexte1 = t1.Text.Replace("\r\n", "\n"); s.RelanceTexte2 = t2.Text.Replace("\r\n", "\n"); s.RelanceTexte3 = t3.Text.Replace("\r\n", "\n");
        Data.SaveSociete(s);
        return true;
    }

    public static bool Commercial(IWin32Window owner, Commercial c)
    {
        var neuf = c == null;
        c ??= new Commercial();
        using var f = new FicheForm(neuf ? "Nouveau commercial" : "Commercial : " + c.Nom, 640);
        f.Texte("nom", "Nom", c.Nom, true);
        f.Texte("tel", "Téléphone", c.Tel); f.Texte("email", "E-mail", c.Email);
        f.Nombre("com", "Commission % du CA HT", c.Commission);
        f.Liste("actif", "Actif", new[] { "Oui", "Non" }, c.Actif ? "Oui" : "Non");
        if (!neuf) f.Info($"{Data.Tiers.Count(t => t.CommercialId == c.Id)} client(s) affecté(s)");
        f.Valider = () => { if (f.S("nom") == "") { Theme.Erreur(f, "Le nom est obligatoire."); return false; } return true; };
        if (!neuf) f.AjouterBouton("Supprimer", () =>
        {
            if (Data.Tiers.Any(t => t.CommercialId == c.Id) || Data.Pieces.Any(p => p.CommercialId == c.Id)) { Theme.Erreur(f, "Ce commercial a des clients ou des pièces : passez-le plutôt en inactif."); return; }
            if (Theme.Confirmer(f, "Supprimer ce commercial ?")) { Data.Delete(c); f.DialogResult = DialogResult.Abort; f.Close(); }
        });
        var res = f.ShowDialog(owner);
        if (res != DialogResult.OK) return res == DialogResult.Abort;
        c.Nom = f.S("nom"); c.Tel = f.S("tel"); c.Email = f.S("email"); c.Commission = f.D("com"); c.Actif = f.S("actif") == "Oui";
        Data.Save(c);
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
