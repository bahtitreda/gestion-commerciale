using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace GestionCommerciale;

/// Règles de facturation marocaines, acomptes, tarifs, abonnements, relances, contrôle des achats.
public static partial class Gc
{
    static readonly CultureInfo IC = CultureInfo.InvariantCulture;

    // ---------- mentions obligatoires (article 145 du CGI) ----------
    public static bool IceValide(string ice) => !string.IsNullOrWhiteSpace(ice) && ice.Trim().Length == 15 && ice.Trim().All(char.IsDigit);

    /// Renvoie les manques bloquants et les avertissements avant validation d'une facture.
    public static (List<string> Bloquants, List<string> Avertissements) Mentions(Piece p)
    {
        var b = new List<string>(); var a = new List<string>();
        var s = Data.Societe;
        if (string.IsNullOrWhiteSpace(s.Nom) || s.Nom == "Mon entreprise") b.Add("Raison sociale de votre société");
        if (!IceValide(s.ICE)) b.Add("ICE de votre société (15 chiffres)");
        if (string.IsNullOrWhiteSpace(s.IdFiscal)) b.Add("Identifiant fiscal (IF) de votre société");
        if (string.IsNullOrWhiteSpace(s.Adresse)) a.Add("Adresse de votre société");
        if (string.IsNullOrWhiteSpace(s.Patente)) a.Add("Numéro de taxe professionnelle (patente)");
        if (string.IsNullOrWhiteSpace(s.RC)) a.Add("Numéro de registre du commerce (RC)");
        var t = Data.TiersById(p.TiersId);
        if (t == null) b.Add("Client");
        else
        {
            if (string.IsNullOrWhiteSpace(t.Adresse) && string.IsNullOrWhiteSpace(t.Ville)) a.Add("Adresse du client");
            if (!IceValide(t.ICE) && t.Nom != "Client comptoir") a.Add("ICE du client (obligatoire si le client est une entreprise)");
        }
        if (p.Lignes.Count == 0) b.Add("Au moins une ligne");
        if (p.Info.Payable && string.IsNullOrWhiteSpace(p.ModePaiement)) a.Add("Mode de paiement");
        return (b, a);
    }

    // ---------- validation et empreinte chaînée ----------
    public static string Contenu(Piece p)
    {
        var t = Tot(p);
        var sb = new StringBuilder();
        sb.Append(p.Type).Append('|').Append(p.Numero).Append('|').Append(p.Date.ToString("yyyy-MM-dd", IC)).Append('|')
          .Append(p.TiersId).Append('|')
          .Append(t.HT.ToString("0.00", IC)).Append('|').Append(t.TVA.ToString("0.00", IC)).Append('|').Append(t.TTC.ToString("0.00", IC));
        if (p.FraisPort != 0) sb.Append("|port:").Append(p.FraisPort.ToString("0.00", IC));
        foreach (var l in p.Lignes)
            sb.Append('|').Append(l.Designation).Append(';').Append(l.Qte.ToString("0.####", IC)).Append(';').Append(l.PU.ToString("0.####", IC))
              .Append(';').Append(l.Remise.ToString("0.####", IC)).Append(';').Append(l.Tva.ToString("0.####", IC));
        return sb.ToString();
    }

    static string Sha(string s) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(s))).ToLowerInvariant();

    static List<Piece> Chaine() => Data.Pieces.Where(x => x.Sequence > 0).OrderBy(x => x.Sequence).ToList();

    /// Donne à une facture brouillon son numéro définitif et la verrouille.
    public static string ValiderFacture(Piece p)
    {
        if (!Types.Facture(p.Type)) return "Seules les factures et avoirs se valident.";
        if (!p.Brouillon) return "Cette pièce est déjà validée.";
        var (bl, _) = Mentions(p);
        if (bl.Count > 0) return "Mentions obligatoires manquantes :\n- " + string.Join("\n- ", bl);
        var derniere = Data.Pieces.Where(x => x.Type == p.Type && !x.Brouillon && x.Date.Year == p.Date.Year).Select(x => x.Date).DefaultIfEmpty(DateTime.MinValue).Max();
        if (p.Date.Date < derniere.Date) return $"La date ({p.Date:dd/MM/yyyy}) est antérieure à la dernière {p.Info.Nom.ToLowerInvariant()} validée ({derniere:dd/MM/yyyy}). La numérotation doit rester chronologique : changez la date.";
        var chaine = Chaine();
        p.Numero = Data.NextNumero(p.Type, p.Date);
        p.Sequence = chaine.Count == 0 ? 1 : chaine[^1].Sequence + 1;
        p.ValideeLe = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", IC);
        p.Etat = "Validée";
        p.Empreinte = Sha((chaine.Count == 0 ? "" : chaine[^1].Empreinte) + "\n" + Contenu(p));
        Data.Save(p, false);
        var t = Data.TiersById(p.TiersId);
        if (t != null && t.Prospect) { t.Prospect = false; Data.Save(t, false); }
        Data.NotifyChanged();
        return null;
    }

    /// Vérifie que les factures validées n'ont pas été modifiées. Renvoie la liste des anomalies.
    public static List<string> VerifierChaine()
    {
        var err = new List<string>();
        string prec = "";
        foreach (var p in Chaine())
        {
            var attendu = Sha(prec + "\n" + Contenu(p));
            if (attendu != p.Empreinte) err.Add($"{p.Info.Nom} {p.Numero} : contenu modifié après validation (ou chaîne rompue)");
            prec = p.Empreinte;
        }
        foreach (var g in Data.Pieces.Where(x => Types.Facture(x.Type) && !x.Brouillon).GroupBy(x => (x.Type, x.Date.Year)))
        {
            var nums = g.Select(x => System.Text.RegularExpressions.Regex.Match(x.Numero, @"-(\d+)$")).Where(m => m.Success).Select(m => int.Parse(m.Groups[1].Value, IC)).OrderBy(n => n).ToList();
            for (int i = 1; i < nums.Count; i++)
                if (nums[i] != nums[i - 1] + 1) err.Add($"{g.Key.Type.I().Pluriel} {g.Key.Year} : rupture de numérotation entre {nums[i - 1]} et {nums[i]}");
        }
        return err;
    }

    // ---------- acomptes ----------
    /// Facture d'acompte (brouillon) sur un devis ou une commande : pourcentage du TTC ou montant TTC.
    public static Piece Acompte(Piece src, decimal pourcentage, decimal montantTtc = 0)
    {
        var t = Tot(src);
        if (t.TTC <= 0) return null;
        var pct = montantTtc > 0 ? montantTtc / t.TTC : pourcentage / 100m;
        var p = Nouvelle(TypePiece.AC, src.TiersId);
        p.OrigineId = src.Id; p.Reference = src.Reference;
        foreach (var kv in t.ParTaux)
            p.Lignes.Add(new Ligne { Designation = $"Acompte de {Q(R2(pct * 100))} % sur {src.Info.Nom.ToLowerInvariant()} {src.Numero}" + (t.ParTaux.Count > 1 ? $" (TVA {Q(kv.Key)} %)" : ""), Qte = 1, PU = R2(kv.Value.Base * pct), Tva = kv.Key });
        return p;
    }

    /// Ids de la pièce et de tous ses ancêtres.
    public static List<Piece> Ancetres(Piece p)
    {
        var l = new List<Piece>();
        for (var x = p; x != null && l.Count < 20; x = Data.PieceById(x.OrigineId)) l.Add(x);
        return l;
    }

    /// Lignes de déduction des acomptes validés liés à la chaîne de la pièce source.
    public static List<Ligne> Deductions(Piece src)
    {
        var ids = Ancetres(src).Select(x => x.Id).ToHashSet();
        var deja = Data.Pieces.Where(x => x.Type == TypePiece.FA).SelectMany(x => x.Lignes).Select(l => l.AcompteId).Where(x => x != "").ToHashSet();
        var res = new List<Ligne>();
        foreach (var ac in Data.Pieces.Where(x => x.Type == TypePiece.AC && !x.Brouillon && ids.Contains(x.OrigineId) && !deja.Contains(x.Id)).OrderBy(x => x.Date))
            foreach (var l in ac.Lignes)
                res.Add(new Ligne { Designation = $"Déduction acompte {ac.Numero} du {ac.Date:dd/MM/yyyy}", Qte = -1, PU = l.HT, Tva = l.Tva, AcompteId = ac.Id });
        return res;
    }

    // ---------- grilles tarifaires ----------
    public static string[] Categories() => (Data.Societe.Categories ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    /// Prix de vente HT : prix client, sinon prix de la catégorie du client, sinon prix de la fiche (avec paliers de quantité).
    public static decimal PrixVente(Article a, Tiers t, decimal qte)
    {
        if (a == null) return 0;
        qte = Math.Abs(qte);
        var cand = Data.Prix.Where(x => x.ArticleId == a.Id && x.QteMin <= Math.Max(qte, 1)).ToList();
        if (t != null)
        {
            var c = cand.Where(x => x.TiersId == t.Id).OrderByDescending(x => x.QteMin).FirstOrDefault();
            if (c != null) return c.Prix;
            if (!string.IsNullOrWhiteSpace(t.CategorieTarif))
            {
                c = cand.Where(x => x.TiersId == "" && x.Categorie == t.CategorieTarif).OrderByDescending(x => x.QteMin).FirstOrDefault();
                if (c != null) return c.Prix;
            }
        }
        var g = cand.Where(x => x.TiersId == "" && x.Categorie == "").OrderByDescending(x => x.QteMin).FirstOrDefault();
        return g?.Prix ?? a.PrixVente;
    }

    // ---------- contrôle des factures d'achat ----------
    /// Compare une facture fournisseur avec la commande et la réception d'origine.
    public static List<string> ControleAchat(Piece ff)
    {
        var r = new List<string>();
        var anc = Ancetres(ff).Skip(1).ToList();
        var br = anc.FirstOrDefault(x => x.Type == TypePiece.BR);
        var cf = anc.FirstOrDefault(x => x.Type == TypePiece.CF);
        if (br == null && cf == null) { r.Add("Facture sans commande ni réception d'origine : rien à comparer."); return r; }
        string K(Ligne l) => l.ArticleId != "" ? l.ArticleId : l.Designation;
        string Nom(string k) => Data.ArticleById(k)?.Designation ?? k;
        var fq = ff.Lignes.GroupBy(K).ToDictionary(g => g.Key, g => g.Sum(l => l.Qte));
        var refq = (br ?? cf).Lignes.GroupBy(K).ToDictionary(g => g.Key, g => g.Sum(l => l.Qte));
        var refNom = br != null ? "reçue" : "commandée";
        foreach (var k in fq.Keys.Union(refq.Keys))
        {
            fq.TryGetValue(k, out var qf); refq.TryGetValue(k, out var qr);
            if (qf != qr) r.Add($"{Nom(k)} : quantité facturée {Q(qf)}, quantité {refNom} {Q(qr)}");
        }
        if (cf != null)
        {
            var pc = cf.Lignes.GroupBy(K).ToDictionary(g => g.Key, g => g.First());
            foreach (var l in ff.Lignes)
                if (pc.TryGetValue(K(l), out var c) && (c.PU != l.PU || c.Remise != l.Remise))
                    r.Add($"{Nom(K(l))} : prix facturé {N2(l.PU)} (remise {Q(l.Remise)} %), prix commandé {N2(c.PU)} (remise {Q(c.Remise)} %)");
            var tc = Tot(cf).TTC; var tf = Tot(ff).TTC;
            if (tc != tf) r.Add($"Total TTC facturé {M(tf)} pour un total commandé de {M(tc)}");
        }
        return r;
    }

    public static string EtatControle(Piece ff)
    {
        if (ff.Type != TypePiece.FF) return "";
        if (string.IsNullOrEmpty(ff.OrigineId)) return "—";
        return ControleAchat(ff).Count == 0 ? "Conforme" : "Écarts";
    }

    // ---------- facturation récurrente ----------
    public static Piece CreerFactureAbonnement(Abonnement ab, DateTime periode)
    {
        var p = Nouvelle(TypePiece.FA, ab.TiersId);
        p.AbonnementId = ab.Id;
        p.Lignes = ab.GetLignes();
        p.Reference = ab.Libelle;
        p.Notes = $"Période du {periode:dd/MM/yyyy} au {periode.AddMonths(ab.Mois).AddDays(-1):dd/MM/yyyy}";
        p.Numero = Data.NextBrouillon();
        Data.Save(p, false);
        return p;
    }

    /// Crée les factures des abonnements arrivés à échéance. Renvoie les factures créées.
    public static List<Piece> GenererAbonnements(DateTime jusqua)
    {
        var res = new List<Piece>();
        foreach (var ab in Data.Abonnements.Where(a => a.Actif).ToList())
        {
            int garde = 0;
            while (ab.ProchaineDate.Date <= jusqua.Date && (!ab.DateFin.HasValue || ab.ProchaineDate.Date <= ab.DateFin.Value.Date) && garde++ < 36)
            {
                if (Data.TiersById(ab.TiersId) == null || ab.GetLignes().Count == 0) break;
                var p = CreerFactureAbonnement(ab, ab.ProchaineDate);
                if (ab.Valider) ValiderFacture(p);
                res.Add(p);
                ab.ProchaineDate = ab.ProchaineDate.AddMonths(ab.Mois);
                Data.Save(ab, false);
            }
        }
        if (res.Count > 0) Data.NotifyChanged();
        return res;
    }

    // ---------- relances ----------
    public record Relance(Piece Facture, Tiers Client, int Retard, int Niveau, int DejaEnvoye, decimal Reste);

    public static int[] PaliersRelance()
    {
        var l = (Data.Societe.RelanceJours ?? "").Split(new[] { ';', ',', ' ' }, StringSplitOptions.RemoveEmptyEntries).Select(x => int.TryParse(x, out var n) ? n : -1).Where(n => n >= 0).Take(3).ToArray();
        return l.Length > 0 ? l : new[] { 7, 20, 40 };
    }

    public static int NiveauEnvoye(Piece p) => Data.Echanges.Where(e => e.PieceId == p.Id && e.Genre == "Relance").Select(e => e.Niveau).DefaultIfEmpty(0).Max();

    /// Factures en retard. dues = seulement celles dont le niveau de relance suivant est atteint.
    public static List<Relance> Relances(bool dues)
    {
        var pal = PaliersRelance();
        var res = new List<Relance>();
        foreach (var p in Data.Pieces.Where(p => p.Type is TypePiece.FA or TypePiece.AC && !p.Brouillon && p.Echeance.HasValue && p.Echeance.Value.Date < DateTime.Today))
        {
            var reste = Reste(p);
            if (reste <= 0.005m) continue;
            var retard = (DateTime.Today - p.Echeance.Value.Date).Days;
            var niv = pal.Count(j => retard >= j);
            var deja = NiveauEnvoye(p);
            if (dues && (niv == 0 || niv <= deja)) continue;
            res.Add(new Relance(p, Data.TiersById(p.TiersId), retard, Math.Max(niv, Math.Min(deja + 1, pal.Length)), deja, reste));
        }
        return res.OrderByDescending(r => r.Retard).ToList();
    }

    public static string TexteRelance(Relance r)
    {
        var s = Data.Societe;
        var modele = r.Niveau switch { >= 3 => s.RelanceTexte3, 2 => s.RelanceTexte2, _ => s.RelanceTexte1 };
        return (modele ?? "").Replace("\\n", "\n")
            .Replace("{numero}", r.Facture.Numero).Replace("{date}", r.Facture.Date.ToString("dd/MM/yyyy"))
            .Replace("{montant}", M(Tot(r.Facture).TTC)).Replace("{echeance}", r.Facture.Echeance?.ToString("dd/MM/yyyy") ?? "")
            .Replace("{reste}", M(r.Reste)).Replace("{societe}", s.Nom).Replace("{client}", r.Client?.Nom ?? "");
    }

    public static string ObjetRelance(Relance r) => (r.Niveau >= 3 ? "Mise en demeure" : r.Niveau == 2 ? "Deuxième relance" : "Rappel") + $" : facture {r.Facture.Numero} - {Data.Societe.Nom}";

    public static void NoterRelance(Relance r, string mode)
    {
        Data.Save(new Echange { TiersId = r.Facture.TiersId, Date = DateTime.Today, Genre = "Relance", PieceId = r.Facture.Id, Niveau = r.Niveau, Objet = ObjetRelance(r), Notes = mode }, false);
    }
}
