using System.Globalization;
using System.Text;
using System.Xml.Linq;

namespace GestionCommerciale;

/// Liaison comptable : écritures au plan comptable marocain (CGNC), export CSV au format FEC
/// lisible par le module d'import du logiciel « compta ».
public static class Compta
{
    static readonly CultureInfo FR = new("fr-FR");
    static readonly CultureInfo IC = CultureInfo.InvariantCulture;

    public class Ecriture
    {
        public string Journal, Num, Compte, CompteLib, Aux = "", AuxLib = "", Piece, Libelle;
        public DateTime Date;
        public DateTime? Echeance;
        public decimal Debit, Credit;
        public object Source;
    }

    static string Lib(string compte)
    {
        var s = Data.Societe;
        if (compte == s.CptClient) return "Clients";
        if (compte == s.CptFournisseur) return "Fournisseurs";
        if (compte == s.CptVente) return "Ventes de marchandises";
        if (compte == s.CptVenteService) return "Ventes de services";
        if (compte == s.CptTvaCollectee) return "État - TVA facturée";
        if (compte == s.CptAchat) return "Achats de marchandises";
        if (compte == s.CptAchatService) return "Achats non stockés";
        if (compte == s.CptTvaDeductible) return "État - TVA récupérable sur charges";
        if (compte == s.CptAcompteClient) return "Clients - avances et acomptes reçus";
        if (compte == s.CptBanque) return "Banque";
        if (compte == s.CptCaisse) return "Caisse";
        if (compte == s.CptPortVente) return "Ventes et produits accessoires (port)";
        if (compte == s.CptPortAchat) return "Transports sur achats";
        if (compte == s.CptEcartCharge) return "Écarts de règlement (charges)";
        if (compte == s.CptEcartProduit) return "Écarts de règlement (produits)";
        return "";
    }

    /// Écritures d'une pièce (facture, avoir, acompte, facture fournisseur, avoir fournisseur).
    public static List<Ecriture> DePiece(Piece p)
    {
        var s = Data.Societe;
        var res = new List<Ecriture>();
        if (!p.Info.Payable && !p.Info.Avoir) return res;
        if (p.Brouillon) return res;
        var t = Data.TiersById(p.TiersId);
        var v = p.Info.Vente;
        int sg = p.Info.Avoir ? -1 : 1;                 // un avoir inverse les sens
        var jnl = v ? s.JnlVente : s.JnlAchat;
        var lib = $"{p.Info.Nom} {p.Numero} {t?.Nom}".Trim();
        void Add(string compte, decimal montant, bool tiers)   // montant > 0 = débit
        {
            montant = Gc.R2(montant);
            if (montant == 0) return;
            res.Add(new Ecriture
            {
                Journal = jnl, Date = p.Date, Piece = p.Numero, Libelle = lib, Compte = compte, CompteLib = Lib(compte),
                Aux = tiers ? t?.Code ?? "" : "", AuxLib = tiers ? t?.Nom ?? "" : "", Echeance = tiers ? p.Echeance : null,
                Debit = montant > 0 ? montant : 0, Credit = montant < 0 ? -montant : 0, Source = p
            });
        }
        var tot = Gc.Tot(p);
        // comptes de produits / charges, par ligne
        var hc = new Dictionary<string, decimal>();
        foreach (var l in p.Lignes)
        {
            var a = Data.ArticleById(l.ArticleId);
            string c;
            if (!string.IsNullOrEmpty(l.AcompteId) || p.Type == TypePiece.AC) c = s.CptAcompteClient;
            else if (v) c = a != null && a.EstService ? s.CptVenteService : s.CptVente;
            else c = a != null && a.EstService ? s.CptAchatService : s.CptAchat;
            hc.TryGetValue(c, out var x); hc[c] = x + l.HT;
        }
        if (p.FraisPort != 0) { var cp = v ? s.CptPortVente : s.CptPortAchat; hc.TryGetValue(cp, out var x0); hc[cp] = x0 + p.FraisPort; }
        // écart d'arrondi éventuel sur le HT
        var diff = tot.HT - hc.Values.Sum();
        if (diff != 0 && hc.Count > 0) { var k = hc.OrderByDescending(kv => Math.Abs(kv.Value)).First().Key; hc[k] += diff; }
        if (v)
        {
            Add(s.CptClient, sg * tot.TTC, true);
            foreach (var kv in hc) Add(kv.Key, -sg * kv.Value, false);
            Add(s.CptTvaCollectee, -sg * tot.TVA, false);
        }
        else
        {
            foreach (var kv in hc) Add(kv.Key, sg * kv.Value, false);
            Add(s.CptTvaDeductible, sg * tot.TVA, false);
            Add(s.CptFournisseur, -sg * tot.TTC, true);
        }
        return res;
    }

    public static List<Ecriture> DeReglement(Reglement r)
    {
        var s = Data.Societe;
        var t = Data.TiersById(r.TiersId);
        var p = Data.PieceById(r.PieceId);
        var esp = r.Mode == "Espèces";
        var ecart = r.Mode == Gc.ModeEcart;
        var tre = ecart ? (r.Vente ? s.CptEcartCharge : s.CptEcartProduit) : esp ? s.CptCaisse : s.CptBanque;
        var jnl = ecart ? s.JnlOD : esp ? s.JnlCaisse : s.JnlBanque;
        var lib = (r.Vente ? "Règlement " : "Paiement ") + (t?.Nom ?? "") + (p != null ? " " + p.Numero : "") + (string.IsNullOrWhiteSpace(r.Reference) ? "" : " " + r.Reference);
        var piece = p?.Numero ?? (r.Reference != "" ? r.Reference : "REG");
        var m = Gc.R2(r.Montant);
        var tiersCpt = r.Vente ? s.CptClient : s.CptFournisseur;
        Ecriture E(string c, bool tiers, decimal d, decimal cr) => new()
        {
            Journal = jnl, Date = r.Date, Piece = piece, Libelle = lib.Trim(), Compte = c, CompteLib = Lib(c),
            Aux = tiers ? t?.Code ?? "" : "", AuxLib = tiers ? t?.Nom ?? "" : "", Debit = d, Credit = cr, Source = r
        };
        return r.Vente
            ? new List<Ecriture> { E(tre, false, m, 0), E(tiersCpt, true, 0, m) }
            : new List<Ecriture> { E(tiersCpt, true, m, 0), E(tre, false, 0, m) };
    }

    /// Toutes les écritures d'une période (pièces validées et règlements).
    public static List<Ecriture> Ecritures(DateTime du, DateTime au, bool seulementNonExportees, bool ventes = true, bool achats = true, bool tresorerie = true)
    {
        bool In(DateTime d) => d.Date >= du.Date && d.Date <= au.Date;
        var res = new List<Ecriture>();
        foreach (var p in Data.Pieces.Where(p => In(p.Date) && !p.Brouillon && (p.Info.Payable || p.Info.Avoir) && (!seulementNonExportees || p.ExporteLe == "")).OrderBy(p => p.Date).ThenBy(p => p.Numero))
            if (p.Info.Vente ? ventes : achats) res.AddRange(DePiece(p));
        if (tresorerie)
            foreach (var r in Data.Reglements.Where(r => In(r.Date) && (!seulementNonExportees || r.ExporteLe == "")).OrderBy(r => r.Date))
                res.AddRange(DeReglement(r));
        // numéro de mouvement par journal
        var n = new Dictionary<string, int>();
        object prec = null;
        foreach (var e in res.OrderBy(e => e.Journal).ThenBy(e => e.Date))
        {
            if (!ReferenceEquals(e.Source, prec)) { n.TryGetValue(e.Journal, out var k); n[e.Journal] = ++k; prec = e.Source; }
            e.Num = e.Journal + n[e.Journal].ToString("00000", IC);
        }
        return res.OrderBy(e => e.Journal).ThenBy(e => e.Date).ThenBy(e => e.Num).ToList();
    }

    static string Nom(string jnl)
    {
        var s = Data.Societe;
        return jnl == s.JnlVente ? "Ventes" : jnl == s.JnlAchat ? "Achats" : jnl == s.JnlBanque ? "Banque" : jnl == s.JnlCaisse ? "Caisse" : jnl == s.JnlOD ? "Opérations diverses" : jnl;
    }

    /// Fichier CSV « ; » avec en-tête FEC : importable dans compta (Import > fichier d'écritures).
    public static string Csv(List<Ecriture> l)
    {
        string Cl(string v) { v ??= ""; return v.IndexOfAny(new[] { ';', '"', '\n', '\r' }) >= 0 ? "\"" + v.Replace("\"", "\"\"").Replace('\n', ' ').Replace('\r', ' ') + "\"" : v; }
        var sb = new StringBuilder();
        sb.AppendLine("JournalCode;JournalLib;EcritureNum;EcritureDate;CompteNum;CompteLib;CompAuxNum;CompAuxLib;PieceRef;PieceDate;EcritureLib;Debit;Credit;EcritureLet;DateLet;ValidDate;DateEcheance");
        foreach (var e in l)
            sb.AppendLine(string.Join(";", new[] { e.Journal, Nom(e.Journal), e.Num, e.Date.ToString("yyyyMMdd", IC), e.Compte, e.CompteLib, e.Aux, e.AuxLib, e.Piece, e.Date.ToString("yyyyMMdd", IC), e.Libelle,
                e.Debit.ToString("0.00", FR), e.Credit.ToString("0.00", FR), "", "", DateTime.Today.ToString("yyyyMMdd", IC), e.Echeance?.ToString("yyyyMMdd", IC) ?? "" }.Select(Cl)));
        return sb.ToString();
    }

    public static void MarquerExportees(List<Ecriture> l)
    {
        var date = DateTime.Today.ToString("yyyy-MM-dd", IC);
        foreach (var src in l.Select(e => e.Source).Distinct())
        {
            if (src is Piece p) { p.ExporteLe = date; Data.Save(p, false); }
            if (src is Reglement r) { r.ExporteLe = date; Data.Save(r, false); }
        }
        Data.NotifyChanged();
    }

    /// Mouvements déséquilibrés (doit être vide).
    public static List<string> Desequilibres(List<Ecriture> l) =>
        l.GroupBy(e => e.Num).Where(g => g.Sum(e => e.Debit) != g.Sum(e => e.Credit)).Select(g => $"{g.Key} : débit {Gc.N2(g.Sum(e => e.Debit))} ≠ crédit {Gc.N2(g.Sum(e => e.Credit))}").ToList();
}

/// Facture électronique au format UBL 2.1 (structure annoncée par la DGI ; spécifications officielles non encore publiées).
public static class Ubl
{
    static readonly XNamespace inv = "urn:oasis:names:specification:ubl:schema:xsd:Invoice-2";
    static readonly XNamespace cn = "urn:oasis:names:specification:ubl:schema:xsd:CreditNote-2";
    static readonly XNamespace cac = "urn:oasis:names:specification:ubl:schema:xsd:CommonAggregateComponents-2";
    static readonly XNamespace cbc = "urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2";
    static readonly CultureInfo IC = CultureInfo.InvariantCulture;
    static string A(decimal v) => Gc.R2(v).ToString("0.00", IC);

    static XElement Partie(string balise, string nom, string adresse, string ville, string ice, string idf, string rc, string tel, string email)
    {
        var party = new XElement(cac + "Party");
        if (!string.IsNullOrWhiteSpace(ice)) party.Add(new XElement(cac + "PartyIdentification", new XElement(cbc + "ID", new XAttribute("schemeID", "ICE"), ice.Trim())));
        if (!string.IsNullOrWhiteSpace(rc)) party.Add(new XElement(cac + "PartyIdentification", new XElement(cbc + "ID", new XAttribute("schemeID", "RC"), rc.Trim())));
        party.Add(new XElement(cac + "PartyName", new XElement(cbc + "Name", nom)));
        party.Add(new XElement(cac + "PostalAddress",
            new XElement(cbc + "StreetName", adresse ?? ""), new XElement(cbc + "CityName", ville ?? ""),
            new XElement(cac + "Country", new XElement(cbc + "IdentificationCode", "MA"))));
        if (!string.IsNullOrWhiteSpace(idf))
            party.Add(new XElement(cac + "PartyTaxScheme", new XElement(cbc + "CompanyID", new XAttribute("schemeID", "IF"), idf.Trim()), new XElement(cac + "TaxScheme", new XElement(cbc + "ID", "TVA"))));
        party.Add(new XElement(cac + "PartyLegalEntity", new XElement(cbc + "RegistrationName", nom), string.IsNullOrWhiteSpace(ice) ? null : new XElement(cbc + "CompanyID", new XAttribute("schemeID", "ICE"), ice.Trim())));
        if (!string.IsNullOrWhiteSpace(tel) || !string.IsNullOrWhiteSpace(email))
            party.Add(new XElement(cac + "Contact", string.IsNullOrWhiteSpace(tel) ? null : new XElement(cbc + "Telephone", tel), string.IsNullOrWhiteSpace(email) ? null : new XElement(cbc + "ElectronicMail", email)));
        return new XElement(cac + balise, party);
    }

    static string CodeMode(string m) => m switch { "Espèces" => "10", "Chèque" => "20", "Virement" => "30", "Carte bancaire" => "48", "Prélèvement" => "49", "Effet / traite" => "23", _ => "1" };

    public static XDocument Generer(Piece p)
    {
        var s = Data.Societe;
        var t = Data.TiersById(p.TiersId) ?? new Tiers();
        var avoir = p.Type == TypePiece.AV;
        var ns = avoir ? cn : inv;
        var tot = Gc.Tot(p);
        var root = new XElement(ns + (avoir ? "CreditNote" : "Invoice"),
            new XAttribute(XNamespace.Xmlns + "cac", cac), new XAttribute(XNamespace.Xmlns + "cbc", cbc),
            new XElement(cbc + "UBLVersionID", "2.1"),
            new XElement(cbc + "CustomizationID", "urn:ma:dgi:facture-electronique:provisoire"),
            new XElement(cbc + "ID", p.Numero),
            new XElement(cbc + "IssueDate", p.Date.ToString("yyyy-MM-dd", IC)));
        if (!avoir && p.Echeance.HasValue) root.Add(new XElement(cbc + "DueDate", p.Echeance.Value.ToString("yyyy-MM-dd", IC)));
        root.Add(new XElement(cbc + (avoir ? "CreditNoteTypeCode" : "InvoiceTypeCode"), avoir ? "381" : p.Type == TypePiece.AC ? "386" : "380"));
        if (!string.IsNullOrWhiteSpace(p.Notes)) root.Add(new XElement(cbc + "Note", p.Notes));
        if (!string.IsNullOrWhiteSpace(p.Empreinte)) root.Add(new XElement(cbc + "Note", "Empreinte SHA-256 : " + p.Empreinte));
        root.Add(new XElement(cbc + "DocumentCurrencyCode", Gc.Dev));
        if (!string.IsNullOrWhiteSpace(p.Reference)) root.Add(new XElement(cac + "OrderReference", new XElement(cbc + "ID", p.Reference)));
        var orig = Data.PieceById(p.OrigineId);
        if (avoir && orig != null) root.Add(new XElement(cac + "BillingReference", new XElement(cac + "InvoiceDocumentReference", new XElement(cbc + "ID", orig.Numero), new XElement(cbc + "IssueDate", orig.Date.ToString("yyyy-MM-dd", IC)))));
        root.Add(Partie("AccountingSupplierParty", s.Nom, s.Adresse, s.Ville, s.ICE, s.IdFiscal, s.RC, s.Tel, s.Email));
        root.Add(Partie("AccountingCustomerParty", t.Nom, t.Adresse, t.Ville, t.ICE, t.IdFiscal, "", t.Tel, t.Email));
        if (!string.IsNullOrWhiteSpace(p.ModePaiement))
        {
            var pm = new XElement(cac + "PaymentMeans", new XElement(cbc + "PaymentMeansCode", new XAttribute("name", p.ModePaiement), CodeMode(p.ModePaiement)));
            if (!string.IsNullOrWhiteSpace(s.RIB)) pm.Add(new XElement(cac + "PayeeFinancialAccount", new XElement(cbc + "ID", s.RIB.Replace(" ", ""))));
            root.Add(pm);
        }
        XElement Cat(decimal taux) => new(cac + "TaxCategory", new XElement(cbc + "ID", taux == 0 ? "Z" : "S"), new XElement(cbc + "Percent", taux.ToString("0.##", IC)), new XElement(cac + "TaxScheme", new XElement(cbc + "ID", "TVA")));
        if (p.FraisPort != 0)
            root.Add(new XElement(cac + "AllowanceCharge", new XElement(cbc + "ChargeIndicator", "true"), new XElement(cbc + "AllowanceChargeReason", "Frais de port"),
                new XElement(cbc + "Amount", new XAttribute("currencyID", Gc.Dev), A(p.FraisPort)), Cat(Data.Societe.TvaPort)));
        var tax = new XElement(cac + "TaxTotal", new XElement(cbc + "TaxAmount", new XAttribute("currencyID", Gc.Dev), A(tot.TVA)));
        foreach (var kv in tot.ParTaux)
            tax.Add(new XElement(cac + "TaxSubtotal",
                new XElement(cbc + "TaxableAmount", new XAttribute("currencyID", Gc.Dev), A(kv.Value.Base)),
                new XElement(cbc + "TaxAmount", new XAttribute("currencyID", Gc.Dev), A(kv.Value.Tva)), Cat(kv.Key)));
        root.Add(tax);
        var regle = Gc.Regle(p);
        root.Add(new XElement(cac + "LegalMonetaryTotal",
            new XElement(cbc + "LineExtensionAmount", new XAttribute("currencyID", Gc.Dev), A(tot.HT - p.FraisPort)),
            new XElement(cbc + "TaxExclusiveAmount", new XAttribute("currencyID", Gc.Dev), A(tot.HT)),
            new XElement(cbc + "TaxInclusiveAmount", new XAttribute("currencyID", Gc.Dev), A(tot.TTC)),
            p.FraisPort != 0 ? new XElement(cbc + "ChargeTotalAmount", new XAttribute("currencyID", Gc.Dev), A(p.FraisPort)) : null,
            regle > 0 ? new XElement(cbc + "PrepaidAmount", new XAttribute("currencyID", Gc.Dev), A(regle)) : null,
            new XElement(cbc + "PayableAmount", new XAttribute("currencyID", Gc.Dev), A(tot.TTC - regle))));
        int i = 0;
        foreach (var l in p.Lignes)
        {
            var a = Data.ArticleById(l.ArticleId);
            var item = new XElement(cac + "Item", new XElement(cbc + "Name", l.Designation ?? ""));
            if (a != null) item.Add(new XElement(cac + "SellersItemIdentification", new XElement(cbc + "ID", a.Ref)));
            item.Add(new XElement(cac + "ClassifiedTaxCategory", new XElement(cbc + "ID", l.Tva == 0 ? "Z" : "S"), new XElement(cbc + "Percent", l.Tva.ToString("0.##", IC)), new XElement(cac + "TaxScheme", new XElement(cbc + "ID", "TVA"))));
            var price = new XElement(cac + "Price", new XElement(cbc + "PriceAmount", new XAttribute("currencyID", Gc.Dev), l.PU.ToString("0.00##", IC)));
            root.Add(new XElement(cac + (avoir ? "CreditNoteLine" : "InvoiceLine"),
                new XElement(cbc + "ID", (++i).ToString(IC)),
                new XElement(cbc + (avoir ? "CreditedQuantity" : "InvoicedQuantity"), new XAttribute("unitCode", "C62"), l.Qte.ToString("0.###", IC)),
                new XElement(cbc + "LineExtensionAmount", new XAttribute("currencyID", Gc.Dev), A(l.HT)),
                l.Remise != 0 ? new XElement(cac + "AllowanceCharge", new XElement(cbc + "ChargeIndicator", "false"), new XElement(cbc + "MultiplierFactorNumeric", l.Remise.ToString("0.##", IC)), new XElement(cbc + "Amount", new XAttribute("currencyID", Gc.Dev), A(l.Qte * l.PU - l.HT))) : null,
                item, price));
        }
        return new XDocument(new XDeclaration("1.0", "UTF-8", null), root);
    }

    public static void Enregistrer(Piece p, string fichier)
    {
        using var w = System.Xml.XmlWriter.Create(fichier, new System.Xml.XmlWriterSettings { Indent = true, Encoding = new UTF8Encoding(false) });
        Generer(p).Save(w);
    }
}
