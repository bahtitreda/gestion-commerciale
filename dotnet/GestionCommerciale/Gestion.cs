namespace GestionCommerciale;

/// Dépôts, réapprovisionnement, prix d'achat et prix de revient, écarts de règlement.
public static partial class Gc
{
    public const string ModeEcart = "Écart de règlement";

    // ---------- dépôts ----------
    public static string[] Depots()
    {
        var l = (Data.Societe.Depots ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct().ToArray();
        return l.Length > 0 ? l : new[] { "Principal" };
    }
    public static string DepotPrincipal => Depots()[0];
    public static bool MultiDepots => Depots().Length > 1;
    public static string NomDepot(string d) => string.IsNullOrEmpty(d) ? DepotPrincipal : d;

    /// Transfert de stock entre deux dépôts (deux mouvements liés).
    public static void Transferer(Article a, string de, string vers, decimal q, DateTime date)
    {
        var motif = $"Transfert {de} → {vers}";
        Data.Save(new MvtStock { ArticleId = a.Id, Date = date, Qte = -q, Motif = motif, Depot = de }, false);
        Data.Save(new MvtStock { ArticleId = a.Id, Date = date, Qte = q, Motif = motif, Depot = vers }, false);
        Data.NotifyChanged();
    }

    // ---------- réapprovisionnement ----------
    public record Proposition(Article Article, Tiers Fournisseur, decimal Stock, decimal EnCommande, decimal Min, decimal Max, decimal AQuantite);

    /// Quantité commandée aux fournisseurs et pas encore reçue (commandes sans réception ni facture).
    public static decimal EnCommande(Article a) =>
        Data.Pieces.Where(p => p.Type == TypePiece.CF && !Enfants(p).Any(x => x.Type is TypePiece.BR or TypePiece.FF))
            .SelectMany(p => p.Lignes).Where(l => l.ArticleId == a.Id).Sum(l => l.Qte);

    /// Articles sous le stock minimum : quantité à commander pour revenir au stock maximum (ou 2 × minimum).
    public static List<Proposition> Reappro()
    {
        var res = new List<Proposition>();
        foreach (var a in Data.Articles.Where(a => !a.EstService && a.StockMin > 0))
        {
            var st = Stock(a); var ec = EnCommande(a);
            if (st + ec > a.StockMin) continue;
            var max = a.StockMax > a.StockMin ? a.StockMax : a.StockMin * 2;
            var q = Math.Ceiling(max - st - ec);
            if (q <= 0) continue;
            res.Add(new Proposition(a, Data.TiersById(a.FournisseurId), st, ec, a.StockMin, max, q));
        }
        return res.OrderBy(p => p.Fournisseur?.Nom ?? "~").ThenBy(p => p.Article.Ref).ToList();
    }

    /// Crée une commande fournisseur par fournisseur. Renvoie les commandes créées (enregistrées).
    public static List<Piece> CreerCommandes(IEnumerable<Proposition> props)
    {
        var res = new List<Piece>();
        foreach (var g in props.Where(p => p.Fournisseur != null && p.AQuantite > 0).GroupBy(p => p.Fournisseur.Id))
        {
            var cf = Nouvelle(TypePiece.CF, g.Key);
            cf.Reference = "Réapprovisionnement";
            foreach (var p in g) cf.Lignes.Add(new Ligne { ArticleId = p.Article.Id, Designation = p.Article.Designation, Qte = p.AQuantite, PU = p.Article.PrixAchat, Tva = p.Article.Tva });
            cf.Numero = Data.NextNumero(cf.Type, cf.Date);
            Data.Save(cf, false);
            res.Add(cf);
        }
        if (res.Count > 0) Data.NotifyChanged();
        return res;
    }

    // ---------- prix d'achat ----------
    /// Met à jour le prix d'achat des articles d'une facture fournisseur (dernier prix ou prix moyen pondéré).
    public static List<string> MajPrixAchat(Piece ff)
    {
        var res = new List<string>();
        var meth = Data.Societe.MethodePrixAchat ?? "";
        if (ff.Type != TypePiece.FF || meth.StartsWith("Aucune")) return res;
        foreach (var g in ff.Lignes.Where(l => l.ArticleId != "" && l.Qte > 0).GroupBy(l => l.ArticleId))
        {
            var a = Data.ArticleById(g.Key);
            if (a == null) continue;
            var q = g.Sum(l => l.Qte);
            var pu = Math.Round(g.Sum(l => l.HT) / q, 4);
            decimal nouveau;
            if (meth.StartsWith("Dernier") || a.EstService) nouveau = pu;
            else
            {
                var avant = Math.Max(0, Stock(a) - (ff.MvtStock ? q : 0));
                nouveau = avant + q > 0 ? Math.Round((avant * a.PrixAchat + q * pu) / (avant + q), 4) : pu;
            }
            if (nouveau == a.PrixAchat) continue;
            res.Add($"{a.Ref} {a.Designation} : {N2(a.PrixAchat)} → {N2(nouveau)}");
            a.PrixAchat = nouveau;
            Data.Save(a, false);
        }
        if (res.Count > 0) Data.NotifyChanged();
        return res;
    }

    /// Taux de marge (marge / prix de revient) et taux de marque (marge / prix de vente).
    public static (decimal Marge, decimal TauxMarge, decimal TauxMarque) Marges(Article a)
    {
        var m = a.PrixVente - a.PrixRevient;
        return (R2(m), a.PrixRevient != 0 ? R2(m / a.PrixRevient * 100) : 0, a.PrixVente != 0 ? R2(m / a.PrixVente * 100) : 0);
    }

    // ---------- écarts de règlement ----------
    /// Solde le petit reste d'une facture par un « écart de règlement » (passé en charge ou produit en comptabilité).
    public static Reglement SolderEcart(Piece p)
    {
        var reste = Reste(p);
        if (reste <= 0.005m || reste > Data.Societe.EcartMax) return null;
        var r = new Reglement { Date = DateTime.Today, Vente = p.Info.Vente, TiersId = p.TiersId, PieceId = p.Id, Montant = reste, Mode = ModeEcart, Reference = "Écart" };
        Data.Save(r);
        return r;
    }
}
