using System.Globalization;

namespace GestionCommerciale;

public class Totaux
{
    public decimal HT, Remise, TVA, TTC;
    public SortedDictionary<decimal, (decimal Base, decimal Tva)> ParTaux = new();
}

public static partial class Gc
{
    static readonly CultureInfo FR = new("fr-FR");
    public static string Dev => string.IsNullOrWhiteSpace(Data.Societe.Devise) ? "MAD" : Data.Societe.Devise;
    public static string M(decimal v) => v.ToString("N2", FR) + " " + Dev;
    public static string N2(decimal v) => v.ToString("N2", FR);
    public static string Q(decimal v) => v.ToString("0.###", FR);
    public static decimal R2(decimal v) => Math.Round(v, 2, MidpointRounding.AwayFromZero);

    public static decimal[] TauxTva()
    {
        var l = (Data.Societe.TauxTva ?? "").Split(new[] { ';', ',', ' ' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(s => decimal.TryParse(s.Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out var d) ? d : -1).Where(d => d >= 0).Distinct().OrderBy(d => d).ToArray();
        return l.Length > 0 ? l : new[] { 20m };
    }

    public static Totaux Tot(Piece p)
    {
        var t = new Totaux();
        foreach (var l in p.Lignes)
        {
            var brut = l.Qte * l.PU;
            var ht = l.HT;
            t.Remise += brut - ht;
            t.HT += ht;
            var tv = ht * l.Tva / 100m;
            t.ParTaux.TryGetValue(l.Tva, out var cur);
            t.ParTaux[l.Tva] = (cur.Base + ht, cur.Tva + tv);
        }
        if (p.FraisPort != 0)
        {
            var tp = Data.Societe.TvaPort;
            t.HT += p.FraisPort;
            t.ParTaux.TryGetValue(tp, out var cp);
            t.ParTaux[tp] = (cp.Base + p.FraisPort, cp.Tva + p.FraisPort * tp / 100m);
        }
        t.HT = R2(t.HT); t.Remise = R2(t.Remise);
        t.TVA = R2(t.ParTaux.Values.Sum(v => R2(v.Tva)));
        t.TTC = t.HT + t.TVA;
        return t;
    }

    public static string NomTiers(Piece p) => Data.TiersById(p.TiersId)?.Nom ?? "—";
    public static decimal Regle(Piece p) => R2(Data.Reglements.Where(r => r.PieceId == p.Id).Sum(r => r.Montant));
    public static decimal Reste(Piece p) => R2(Tot(p).TTC - Regle(p));
    public static List<Piece> Enfants(Piece p) => Data.Pieces.Where(x => x.OrigineId == p.Id).ToList();
    public static int Signe(Piece p) => p.Info.Avoir ? -1 : 1;

    public static (string Texte, Color Couleur) Statut(Piece p)
    {
        var i = p.Info;
        if (p.Brouillon) return ("Brouillon", Color.Gray);
        if (i.Payable)
        {
            var ttc = Tot(p).TTC; var re = Reste(p);
            if (ttc > 0 && re <= 0.005m) return ("Payée", Color.FromArgb(30, 120, 40));
            if (p.Echeance.HasValue && p.Echeance.Value.Date < DateTime.Today) return ("En retard", Color.FromArgb(190, 20, 40));
            if (re < ttc) return ("Partielle", Color.FromArgb(0, 100, 170));
            return ("Non payée", Color.FromArgb(120, 90, 0));
        }
        if (Enfants(p).Any(x => x.Type != TypePiece.AC)) return ("Transformé" + (i.Feminin ? "e" : ""), Color.FromArgb(30, 120, 40));
        if (p.Type == TypePiece.DV) return (p.Etat, p.Etat == "Accepté" ? Color.FromArgb(30, 120, 40) : p.Etat == "Refusé" ? Color.FromArgb(190, 20, 40) : Color.DimGray);
        if (p.Type is TypePiece.BC or TypePiece.CF) return ("En cours", Color.FromArgb(0, 100, 170));
        return ("Validé" + (i.Feminin ? "e" : ""), Color.DimGray);
    }

    /// Stock d'un article, tous dépôts confondus (depot = null) ou pour un dépôt.
    public static decimal Stock(Article a, string depot = null)
    {
        var d0 = DepotPrincipal;
        bool Ok(string d) => depot == null || (string.IsNullOrEmpty(d) ? d0 : d) == depot;
        var s = Ok("") ? a.StockInitial : 0;
        foreach (var p in Data.Pieces)
        {
            if (!p.MvtStock || p.Info.Stock == 0 || p.Brouillon || !Ok(p.Depot)) continue;
            foreach (var l in p.Lignes) if (l.ArticleId == a.Id) s += p.Info.Stock * l.Qte;
        }
        foreach (var m in Data.Mvts) if (m.ArticleId == a.Id && Ok(m.Depot)) s += m.Qte;
        return s;
    }

    public static decimal Solde(Tiers t)
    {
        decimal b = 0;
        foreach (var p in Data.Pieces.Where(p => p.TiersId == t.Id && !p.Brouillon))
        {
            if (p.Info.Payable) b += Tot(p).TTC;
            if (p.Info.Avoir) b -= Tot(p).TTC;
        }
        b -= Data.Reglements.Where(r => r.TiersId == t.Id).Sum(r => r.Montant);
        return R2(b);
    }

    public record LigneCaisse(DateTime Date, string Libelle, decimal Montant, string OpId);
    public static List<LigneCaisse> JournalCaisse()
    {
        var l = new List<LigneCaisse>();
        foreach (var r in Data.Reglements.Where(r => r.Mode == "Espèces"))
        {
            var p = Data.PieceById(r.PieceId);
            l.Add(new LigneCaisse(r.Date, (r.Vente ? "Encaissement " : "Paiement ") + (p?.Numero ?? "acompte") + " · " + (Data.TiersById(r.TiersId)?.Nom ?? ""), r.Vente ? r.Montant : -r.Montant, null));
        }
        foreach (var c in Data.Caisse) l.Add(new LigneCaisse(c.Date, c.Libelle, c.Montant, c.Id));
        return l.OrderBy(x => x.Date).ToList();
    }
    public static decimal SoldeCaisse() => R2(Data.Societe.FondCaisse + JournalCaisse().Sum(x => x.Montant));

    public static Piece Nouvelle(TypePiece t, string tiersId = "")
    {
        var p = new Piece { Type = t, Date = DateTime.Today, TiersId = tiersId ?? "", MvtStock = t.I().Stock != 0, CommercialId = t.I().Vente ? Data.TiersById(tiersId)?.CommercialId ?? "" : "" };
        if (t.I().Payable)
        {
            var tiers = Data.TiersById(tiersId);
            p.Echeance = DateTime.Today.AddDays(tiers != null && tiers.Delai > 0 ? tiers.Delai : Data.Societe.Delai);
        }
        return p;
    }

    /// Crée (sans l'enregistrer) la pièce suivante à partir d'une pièce source.
    public static Piece Transformer(Piece src, TypePiece dest)
    {
        var p = Nouvelle(dest, src.TiersId);
        p.OrigineId = src.Id;
        p.Reference = src.Reference;
        p.Notes = src.Notes;
        p.FraisPort = src.FraisPort; p.Depot = src.Depot;
        if (src.CommercialId != "") p.CommercialId = src.CommercialId;
        p.Lignes = src.Lignes.Select(l => l.Clone()).ToList();
        if (dest == TypePiece.FA) p.Lignes.AddRange(Deductions(src));
        if (dest.I().Vente && src.Info.Payable) p.ModePaiement = src.ModePaiement;
        var chaine = new List<Piece>();
        for (var x = src; x != null && chaine.Count < 20; x = Data.PieceById(x.OrigineId)) chaine.Add(x);
        p.MvtStock = dest.I().Stock != 0 && !chaine.Any(c => c.MvtStock && c.Info.Stock == dest.I().Stock);
        return p;
    }

    public static string Arrete(Piece p) => "Arrêté" + (p.Info.Feminin ? "e la présente " : " le présent ") + p.Info.Nom.ToLowerInvariant();

    // ---------- montant en lettres ----------
    static readonly string[] U = { "zéro", "un", "deux", "trois", "quatre", "cinq", "six", "sept", "huit", "neuf", "dix", "onze", "douze", "treize", "quatorze", "quinze", "seize", "dix-sept", "dix-huit", "dix-neuf" };
    static readonly string[] Dz = { "", "dix", "vingt", "trente", "quarante", "cinquante", "soixante", "soixante", "quatre-vingt", "quatre-vingt" };
    static string B100(int n)
    {
        if (n < 20) return U[n];
        int d = n / 10, r = n % 10;
        if (d == 7 || d == 9) return Dz[d] + (d == 7 && r == 1 ? " et " : "-") + U[10 + r];
        if (r == 0) return Dz[d] + (d == 8 ? "s" : "");
        if (r == 1 && d != 8) return Dz[d] + " et un";
        return Dz[d] + "-" + U[r];
    }
    static string B1000(int n, bool invariable = false)
    {
        int c = n / 100, r = n % 100;
        var s = "";
        if (c > 0) s = (c > 1 ? U[c] + " " : "") + "cent" + (c > 1 && r == 0 && !invariable ? "s" : "");
        if (r > 0) s += (s.Length > 0 ? " " : "") + B100(r);
        if (invariable && s.EndsWith("vingts")) s = s[..^1];
        return s;
    }
    public static string Lettres(long n)
    {
        if (n == 0) return "zéro";
        var s = "";
        long mds = n / 1_000_000_000; n %= 1_000_000_000;
        int mi = (int)(n / 1_000_000), k = (int)(n % 1_000_000 / 1000), r = (int)(n % 1000);
        if (mds > 0) s += Lettres(mds) + " milliard" + (mds > 1 ? "s" : "") + " ";
        if (mi > 0) s += B1000(mi) + " million" + (mi > 1 ? "s" : "") + " ";
        if (k > 0) s += (k == 1 ? "" : B1000(k, true) + " ") + "mille ";
        if (r > 0) s += B1000(r);
        return s.Trim();
    }
    public static string MontantEnLettres(decimal x)
    {
        var w = Dev.ToUpperInvariant() switch
        {
            "MAD" => ("dirhams", "centimes"), "EUR" => ("euros", "centimes"), "DZD" => ("dinars", "centimes"), "TND" => ("dinars", "millimes"),
            "XOF" or "XAF" => ("francs CFA", "centimes"), "USD" or "CAD" => ("dollars", "cents"), "CHF" => ("francs", "centimes"), _ => (Dev, "centimes")
        };
        x = Math.Abs(x);
        long e = (long)Math.Floor(x);
        int c = (int)Math.Round((x - e) * 100);
        if (c == 100) { e++; c = 0; }
        var s = Lettres(e) + " " + w.Item1 + (c > 0 ? " et " + Lettres(c) + " " + w.Item2 : "");
        return char.ToUpper(s[0]) + s[1..];
    }

    // ---------- états ----------
    public class Rapport
    {
        public decimal CA, Achats, Cout;
        public SortedDictionary<decimal, (decimal B, decimal T)> TvaCollectee = new(), TvaDeductible = new();
        public List<(string Client, int Nb, decimal HT, decimal TTC)> ParClient = new();
        public List<(string Article, decimal Qte, decimal HT, decimal Marge)> ParArticle = new();
        public List<(string Client, decimal[] Tranches)> Balance = new();
        public List<(string Commercial, int Nb, decimal HT, decimal Marge, decimal Taux, decimal Commission)> ParCommercial = new();
    }

    public static Rapport Etats(DateTime du, DateTime au)
    {
        var R = new Rapport();
        bool In(Piece p) => p.Date.Date >= du.Date && p.Date.Date <= au.Date;
        var ventes = Data.Pieces.Where(p => (p.Type is TypePiece.FA or TypePiece.AV or TypePiece.AC) && !p.Brouillon && In(p)).ToList();
        var achats = Data.Pieces.Where(p => (p.Type == TypePiece.FF || p.Type == TypePiece.AF) && In(p)).ToList();
        void AddTva(SortedDictionary<decimal, (decimal B, decimal T)> d, Piece p)
        {
            foreach (var kv in Tot(p).ParTaux) { d.TryGetValue(kv.Key, out var c); d[kv.Key] = (c.B + Signe(p) * kv.Value.Base, c.T + Signe(p) * kv.Value.Tva); }
        }
        foreach (var p in ventes) { R.CA += Signe(p) * Tot(p).HT; AddTva(R.TvaCollectee, p); }
        foreach (var p in achats) { R.Achats += Signe(p) * Tot(p).HT; AddTva(R.TvaDeductible, p); }
        var pa = new Dictionary<string, (string N, decimal Q, decimal HT, decimal C)>();
        foreach (var p in ventes)
            foreach (var l in p.Lignes)
            {
                var a = Data.ArticleById(l.ArticleId);
                var k = a?.Id ?? l.Designation;
                pa.TryGetValue(k, out var c);
                var cout = Signe(p) * l.Qte * (a?.PrixRevient ?? 0);
                R.Cout += cout;
                pa[k] = (a?.Designation ?? l.Designation, c.Q + Signe(p) * l.Qte, c.HT + Signe(p) * l.HT, c.C + cout);
            }
        R.ParArticle = pa.Values.OrderByDescending(v => v.HT).Select(v => (v.N, v.Q, R2(v.HT), R2(v.HT - v.C))).ToList();
        R.ParClient = ventes.GroupBy(p => p.TiersId).Select(g => (Data.TiersById(g.Key)?.Nom ?? "—", g.Count(), R2(g.Sum(p => Signe(p) * Tot(p).HT)), R2(g.Sum(p => Signe(p) * Tot(p).TTC)))).OrderByDescending(x => x.Item3).ToList();
        var bal = new Dictionary<string, decimal[]>();
        foreach (var p in Data.Pieces.Where(p => p.Type is TypePiece.FA or TypePiece.AC && !p.Brouillon))
        {
            var re = Reste(p);
            if (re <= 0.005m) continue;
            var retard = p.Echeance.HasValue ? (DateTime.Today - p.Echeance.Value.Date).Days : 0;
            int b = retard <= 0 ? 0 : retard <= 30 ? 1 : retard <= 60 ? 2 : retard <= 90 ? 3 : 4;
            if (!bal.TryGetValue(p.TiersId, out var arr)) bal[p.TiersId] = arr = new decimal[5];
            arr[b] += re;
        }
        R.Balance = bal.Select(kv => (Data.TiersById(kv.Key)?.Nom ?? "—", kv.Value)).OrderByDescending(x => x.Value.Sum()).ToList();
        R.ParCommercial = ventes.GroupBy(p => p.CommercialId ?? "").Select(g =>
        {
            var c = Data.CommercialById(g.Key);
            var ht = R2(g.Sum(p => Signe(p) * Tot(p).HT));
            var cout = g.Sum(p => Signe(p) * p.Lignes.Sum(l => l.Qte * (Data.ArticleById(l.ArticleId)?.PrixRevient ?? 0)));
            var taux = c?.Commission ?? 0;
            return (c?.Nom ?? "(sans commercial)", g.Count(), ht, R2(ht - cout), taux, R2(ht * taux / 100m));
        }).OrderByDescending(x => x.Item3).ToList();
        R.CA = R2(R.CA); R.Achats = R2(R.Achats); R.Cout = R2(R.Cout);
        return R;
    }

    // ---------- données de démonstration ----------
    public static void Demo()
    {
        var s = Data.Societe;
        if (string.IsNullOrWhiteSpace(s.Nom) || s.Nom == "Mon entreprise")
        {
            s.Nom = "Atlas Distribution SARL"; s.Adresse = "45 rue des Orangers"; s.Ville = "Casablanca"; s.Tel = "05 22 00 00 00";
            s.Email = "contact@exemple.ma"; s.ICE = "001234567000089"; s.RC = "123456"; s.IdFiscal = "4567890"; s.Patente = "34567812"; s.RIB = "011 780 0000123456789012 34"; s.PiedPage = "Merci de votre confiance. Paiement à 30 jours.";
            if (s.Depots == "Principal") s.Depots = "Magasin;Entrepôt";
            Data.SaveSociete(s, false);
        }
        var vend = new[] { new Commercial { Nom = "Karim Benali", Tel = "06 61 00 00 01", Commission = 3 }, new Commercial { Nom = "Salma Idrissi", Tel = "06 61 00 00 02", Commission = 2.5m } };
        foreach (var v in vend) Data.Save(v, false);
        var cl = new[] { ("Café du Port", "Casablanca"), ("Hôtel Les Palmiers", "Marrakech"), ("Boulangerie Al Amal", "Rabat"), ("Épicerie Centrale", "Fès"), ("Restaurant La Corniche", "Tanger") }
            .Select((x, i) => new Tiers { Client = true, Code = "C" + (Data.Clients.Count() + i + 1).ToString("0000"), Nom = x.Item1, Ville = x.Item2, Tel = $"06 00 00 0{i} 0{i}", Delai = 30, Adresse = $"{10 + i * 7} avenue Hassan II", ICE = $"00{2345678 + i * 1111}00000{i + 1}", CategorieTarif = i == 3 ? "Revendeur" : "", CommercialId = vend[i % 2].Id }).ToList();
        var fo = new[] { ("Grossiste Nord Import", "Tanger"), ("Emballages du Maghreb", "Casablanca"), ("Équipements Pro Cuisine", "Agadir") }
            .Select((x, i) => new Tiers { Client = false, Code = "F" + (Data.Fournisseurs.Count() + i + 1).ToString("0000"), Nom = x.Item1, Ville = x.Item2, Delai = 60 }).ToList();
        foreach (var t in cl.Concat(fo)) Data.Save(t, false);
        var defs = new (string D, string F, string U, decimal PA, decimal PV, decimal T, decimal S)[]
        {
            ("Café en grains 1 kg","Épicerie","kg",95,140,20,400), ("Thé vert 500 g","Épicerie","U",28,45,20,600), ("Sucre en morceaux 1 kg","Épicerie","U",9,13,20,1200),
            ("Gobelets carton x100","Emballage","U",22,38,20,700), ("Serviettes papier x500","Emballage","U",30,52,20,500), ("Machine à café pro","Équipement","U",8200,11900,20,40),
            ("Moulin à café","Équipement","U",1450,2290,20,16), ("Lait UHT 1 L","Épicerie","U",6.5m,9,7,1500), ("Bouteilles eau 1,5 L x6","Boissons","U",14,21,20,900), ("Maintenance machine (heure)","Service","h",0,350,20,0)
        };
        var n0 = Data.Articles.Count;
        var ar = defs.Select((d, i) => new Article { Ref = "ART" + (n0 + i + 1).ToString("0000"), Designation = d.D, Famille = d.F, Unite = d.U, PrixAchat = d.PA, PrixVente = d.PV, Tva = d.T, StockInitial = d.S, StockMin = i == 5 ? 5 : Math.Round(d.S / 10), Nature = d.F == "Service" ? "Service" : "Produit", FournisseurId = fo[i % 3].Id, FraisApproche = d.F == "Équipement" ? 5 : 0, StockMax = d.F == "Service" ? 0 : d.S }).ToList();
        foreach (var a in ar) Data.Save(a, false);
        var rnd = new Random(7);
        Ligne L(int i, decimal q) => new() { ArticleId = ar[i].Id, Designation = ar[i].Designation, Qte = q, PU = ar[i].PrixVente, Tva = ar[i].Tva };
        var today = DateTime.Today;
        for (int k = 11; k >= 0; k--)
        {
            int nb = 2 + rnd.Next(3) + (11 - k > 6 ? 1 : 0);
            for (int j = 0; j < nb; j++)
            {
                var first = new DateTime(today.Year, today.Month, 1).AddMonths(-k);
                var maxDay = k == 0 ? today.Day : DateTime.DaysInMonth(first.Year, first.Month);
                var date = first.AddDays(rnd.Next(maxDay));
                var c = cl[rnd.Next(5)];
                var p = new Piece { Type = TypePiece.FA, Date = date, Echeance = date.AddDays(30), TiersId = c.Id, MvtStock = true, CommercialId = c.CommercialId, ModePaiement = "Virement", Lignes = { L(rnd.Next(5), 1 + rnd.Next(12)), L(5 + rnd.Next(5), 1 + rnd.Next(2)), L(7 + rnd.Next(2), 5 + rnd.Next(20)) } };
                p.Numero = Data.NextNumero(p.Type, p.Date);
                Data.Save(p, false);
                var age = (today - date).Days;
                if (age > 40 || (rnd.Next(3) == 0 && age > 5))
                    Data.Save(new Reglement { Date = date.AddDays(Math.Min(age, 10 + rnd.Next(25))), Vente = true, TiersId = c.Id, PieceId = p.Id, Montant = age > 70 || rnd.Next(2) == 0 ? Tot(p).TTC : R2(Tot(p).TTC / 2), Mode = Types.Modes[rnd.Next(4)] }, false);
            }
        }
        for (int k = 0; k < 4; k++)
        {
            var p = new Piece { Type = TypePiece.DV, Date = today.AddDays(-rnd.Next(20)), TiersId = cl[rnd.Next(5)].Id, Etat = Types.EtatsDevis[new[] { 0, 1, 2, 1 }[k]], Notes = "Validité de l'offre : 30 jours.", Lignes = { L(5, 1), L(6, 1), L(9, 2) } };
            p.Numero = Data.NextNumero(p.Type, p.Date); Data.Save(p, false);
        }
        for (int k = 0; k < 3; k++)
        {
            var date = today.AddDays(-15 * k - 5);
            var p = new Piece { Type = TypePiece.FF, Date = date, Echeance = date.AddDays(60), TiersId = fo[k].Id, MvtStock = true, Lignes = {
                new Ligne { ArticleId = ar[k].Id, Designation = ar[k].Designation, Qte = 30, PU = ar[k].PrixAchat, Tva = ar[k].Tva },
                new Ligne { ArticleId = ar[k + 3].Id, Designation = ar[k + 3].Designation, Qte = 20, PU = ar[k + 3].PrixAchat, Remise = 5, Tva = ar[k + 3].Tva } } };
            p.Numero = Data.NextNumero(p.Type, p.Date); Data.Save(p, false);
            if (k > 0) Data.Save(new Reglement { Date = date.AddDays(10), Vente = false, TiersId = fo[k].Id, PieceId = p.Id, Montant = Tot(p).TTC, Mode = "Virement", Reference = "VIR" + (1000 + k) }, false);
        }
        Data.Save(new OpCaisse { Date = today.AddDays(-3), Montant = -180, Libelle = "Achat fournitures de bureau" }, false);
        // prospect, échanges, tarifs, abonnement
        var pr = new Tiers { Client = true, Prospect = true, Code = "P0001", Nom = "Café Le Jardin", Ville = "Meknès", Tel = "06 11 22 33 44", Delai = 30 };
        Data.Save(pr, false);
        Data.Save(new Echange { TiersId = pr.Id, Date = today.AddDays(-6), Genre = "Visite", Objet = "Présentation de la gamme café", Notes = "Intéressé par la machine pro, rappeler la semaine prochaine." }, false);
        Data.Save(new Echange { TiersId = cl[1].Id, Date = today.AddDays(-2), Genre = "Appel", Objet = "Commande de fin de mois", Notes = "Livraison souhaitée avant le 30." }, false);
        Data.Save(new PrixArticle { ArticleId = ar[0].Id, Categorie = "Revendeur", QteMin = 1, Prix = 128 }, false);
        Data.Save(new PrixArticle { ArticleId = ar[0].Id, Categorie = "Revendeur", QteMin = 20, Prix = 120 }, false);
        Data.Save(new PrixArticle { ArticleId = ar[1].Id, TiersId = cl[0].Id, QteMin = 1, Prix = 41 }, false);
        var ab = new Abonnement { TiersId = cl[1].Id, Libelle = "Contrat de maintenance machine", Periodicite = "Mensuelle", ProchaineDate = new DateTime(today.Year, today.Month, 1).AddMonths(1), Valider = true };
        ab.SetLignes(new List<Ligne> { new() { ArticleId = ar[9].Id, Designation = "Maintenance mensuelle machine à café", Qte = 2, PU = ar[9].PrixVente, Tva = ar[9].Tva } });
        Data.Save(ab, false);
        if (Gc.MultiDepots) Gc.Transferer(ar[1], Gc.Depots()[0], Gc.Depots()[1], 100, today.AddDays(-4));
        Data.NotifyChanged();
    }
}
