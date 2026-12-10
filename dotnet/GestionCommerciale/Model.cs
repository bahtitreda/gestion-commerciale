namespace GestionCommerciale;

public enum TypePiece { DV, BC, BL, FA, AV, CF, BR, FF, AF, AC, RT, DF }

public class TypeInfo
{
    public string Nom;
    public string Pluriel;
    public bool Vente;
    public int Stock;          // effet sur le stock : -1 sortie, +1 entrée, 0 aucun
    public bool Payable;       // facture
    public bool Avoir;
    public bool Feminin;
    public TypePiece[] Suivants = Array.Empty<TypePiece>();
}

public static class Types
{
    public static readonly Dictionary<TypePiece, TypeInfo> Info = new()
    {
        [TypePiece.DV] = new TypeInfo { Nom = "Devis", Pluriel = "Devis", Vente = true, Suivants = new[] { TypePiece.BC, TypePiece.BL, TypePiece.FA, TypePiece.AC } },
        [TypePiece.BC] = new TypeInfo { Nom = "Commande client", Pluriel = "Commandes clients", Vente = true, Feminin = true, Suivants = new[] { TypePiece.BL, TypePiece.FA, TypePiece.AC } },
        [TypePiece.BL] = new TypeInfo { Nom = "Bon de livraison", Pluriel = "Bons de livraison", Vente = true, Stock = -1, Suivants = new[] { TypePiece.FA, TypePiece.RT } },
        [TypePiece.FA] = new TypeInfo { Nom = "Facture", Pluriel = "Factures", Vente = true, Stock = -1, Payable = true, Feminin = true, Suivants = new[] { TypePiece.AV } },
        [TypePiece.AV] = new TypeInfo { Nom = "Avoir", Pluriel = "Avoirs", Vente = true, Stock = 1, Avoir = true },
        [TypePiece.CF] = new TypeInfo { Nom = "Commande fournisseur", Pluriel = "Commandes fournisseurs", Feminin = true, Suivants = new[] { TypePiece.BR, TypePiece.FF } },
        [TypePiece.BR] = new TypeInfo { Nom = "Bon de réception", Pluriel = "Bons de réception", Stock = 1, Suivants = new[] { TypePiece.FF } },
        [TypePiece.FF] = new TypeInfo { Nom = "Facture fournisseur", Pluriel = "Factures fournisseurs", Stock = 1, Payable = true, Feminin = true, Suivants = new[] { TypePiece.AF } },
        [TypePiece.AF] = new TypeInfo { Nom = "Avoir fournisseur", Pluriel = "Avoirs fournisseurs", Stock = -1, Avoir = true },
        [TypePiece.AC] = new TypeInfo { Nom = "Facture d'acompte", Pluriel = "Factures d'acompte", Vente = true, Payable = true, Feminin = true },
        [TypePiece.RT] = new TypeInfo { Nom = "Bon de retour", Pluriel = "Bons de retour", Vente = true, Stock = 1, Suivants = new[] { TypePiece.AV } },
        [TypePiece.DF] = new TypeInfo { Nom = "Demande de prix", Pluriel = "Demandes de prix", Feminin = true, Suivants = new[] { TypePiece.CF } },
    };
    public static TypeInfo I(this TypePiece t) => Info[t];
    public static readonly TypePiece[] Ventes = { TypePiece.DV, TypePiece.BC, TypePiece.BL, TypePiece.FA, TypePiece.AC, TypePiece.RT, TypePiece.AV };
    /// Factures de vente soumises à la numérotation continue (brouillon puis validation).
    public static bool Facture(TypePiece t) => t is TypePiece.FA or TypePiece.AV or TypePiece.AC;
    public static readonly string[] TypesEchange = { "Appel", "E-mail", "Visite", "Rendez-vous", "Relance", "Note" };
    public static readonly string[] Periodicites = { "Mensuelle", "Trimestrielle", "Semestrielle", "Annuelle" };
    public static readonly TypePiece[] Achats = { TypePiece.DF, TypePiece.CF, TypePiece.BR, TypePiece.FF, TypePiece.AF };
    public static readonly string[] Modes = { "Espèces", "Chèque", "Virement", "Carte bancaire", "Effet / traite", "Prélèvement" };
    public static readonly string[] EtatsDevis = { "Brouillon", "Envoyé", "Accepté", "Refusé" };
}

public class Societe
{
    public string Nom { get; set; } = "Mon entreprise";
    public string Adresse { get; set; } = "";
    public string Ville { get; set; } = "";
    public string Tel { get; set; } = "";
    public string Email { get; set; } = "";
    public string ICE { get; set; } = "";
    public string RC { get; set; } = "";
    public string IdFiscal { get; set; } = "";
    public string Patente { get; set; } = "";
    public string CNSS { get; set; } = "";
    public string RIB { get; set; } = "";
    public string Devise { get; set; } = "MAD";
    public string TauxTva { get; set; } = "0;7;10;14;20";
    public decimal TvaDefaut { get; set; } = 20;
    public int Delai { get; set; } = 30;
    public decimal FondCaisse { get; set; }
    public string PiedPage { get; set; } = "Merci de votre confiance.";
    public string Categories { get; set; } = "Standard;Revendeur;Grossiste";
    public string Depots { get; set; } = "Principal";
    public decimal TvaPort { get; set; } = 20;
    public decimal EcartMax { get; set; } = 10;
    public string MethodePrixAchat { get; set; } = "Prix moyen pondéré";   // ou « Dernier prix d'achat » ou « Aucune mise à jour »
    // comptes CGNC pour la liaison comptable
    public string CptClient { get; set; } = "3421";
    public string CptFournisseur { get; set; } = "4411";
    public string CptVente { get; set; } = "7111";
    public string CptVenteService { get; set; } = "7124";
    public string CptTvaCollectee { get; set; } = "4455";
    public string CptAchat { get; set; } = "6111";
    public string CptAchatService { get; set; } = "6125";
    public string CptTvaDeductible { get; set; } = "34552";
    public string CptAcompteClient { get; set; } = "4421";
    public string CptBanque { get; set; } = "5141";
    public string CptCaisse { get; set; } = "5161";
    public string CptPortVente { get; set; } = "7127";
    public string CptPortAchat { get; set; } = "6142";
    public string CptEcartCharge { get; set; } = "6588";
    public string CptEcartProduit { get; set; } = "7588";
    public string JnlVente { get; set; } = "VT";
    public string JnlAchat { get; set; } = "AC";
    public string JnlBanque { get; set; } = "BQ";
    public string JnlCaisse { get; set; } = "CA";
    public string JnlOD { get; set; } = "OD";
    // e-mail et relances
    public string SmtpServeur { get; set; } = "";
    public int SmtpPort { get; set; } = 587;
    public bool SmtpSsl { get; set; } = true;
    public string SmtpUtilisateur { get; set; } = "";
    public string SmtpMotDePasse { get; set; } = "";
    public string EmailExpediteur { get; set; } = "";
    public bool RelanceAuto { get; set; }
    public string RelanceJours { get; set; } = "7;20;40";
    public string RelanceTexte1 { get; set; } = "Bonjour,\n\nSauf erreur de notre part, la facture {numero} du {date}, d'un montant de {montant}, arrivée à échéance le {echeance}, reste impayée (reste dû : {reste}).\n\nNous vous remercions de bien vouloir procéder à son règlement. Si votre paiement a été effectué entre-temps, merci de ne pas tenir compte de ce message.\n\nCordialement,\n{societe}";
    public string RelanceTexte2 { get; set; } = "Bonjour,\n\nMalgré notre premier rappel, la facture {numero} du {date} (reste dû : {reste}, échéance du {echeance}) n'est toujours pas réglée.\n\nNous vous prions de régulariser cette situation dans les meilleurs délais.\n\nCordialement,\n{societe}";
    public string RelanceTexte3 { get; set; } = "Madame, Monsieur,\n\nMalgré nos relances, la facture {numero} du {date} reste impayée pour un montant de {reste}.\n\nNous vous mettons en demeure de procéder à son règlement sous huit jours. À défaut, nous serons contraints d'engager une procédure de recouvrement.\n\n{societe}";
}

public class Tiers
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public bool Client { get; set; } = true;
    public string Code { get; set; } = "";
    public string Nom { get; set; } = "";
    public string Contact { get; set; } = "";
    public string Tel { get; set; } = "";
    public string Email { get; set; } = "";
    public string Adresse { get; set; } = "";
    public string Ville { get; set; } = "";
    public string ICE { get; set; } = "";
    public string IdFiscal { get; set; } = "";
    public int Delai { get; set; } = 30;
    public decimal Plafond { get; set; }
    public decimal Remise { get; set; }
    public string Notes { get; set; } = "";
    public bool Prospect { get; set; }
    public string CategorieTarif { get; set; } = "";
    public string CommercialId { get; set; } = "";
}

public class Article
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Ref { get; set; } = "";
    public string Designation { get; set; } = "";
    public string Nature { get; set; } = "Produit";
    public string Famille { get; set; } = "";
    public string Unite { get; set; } = "U";
    public string CodeBarre { get; set; } = "";
    public decimal PrixAchat { get; set; }
    public decimal PrixVente { get; set; }
    public decimal Tva { get; set; } = 20;
    public decimal StockInitial { get; set; }
    public decimal StockMin { get; set; }
    public decimal StockMax { get; set; }
    public decimal FraisApproche { get; set; }       // % ajouté au prix d'achat
    public string FournisseurId { get; set; } = "";
    public decimal PrixRevient => Math.Round(PrixAchat * (1 + FraisApproche / 100m), 4);
    public bool EstService => Nature == "Service";
}

public class Ligne
{
    public string PieceId { get; set; } = "";
    public int Ordre { get; set; }
    public string ArticleId { get; set; } = "";
    public string Designation { get; set; } = "";
    public decimal Qte { get; set; } = 1;
    public decimal PU { get; set; }
    public decimal Remise { get; set; }
    public decimal Tva { get; set; }
    public string AcompteId { get; set; } = "";
    public decimal HT => Math.Round(Qte * PU * (1 - Remise / 100m), 2);
    public Ligne Clone() => (Ligne)MemberwiseClone();
}

public class Piece
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public TypePiece Type { get; set; }
    public string Numero { get; set; } = "";
    public DateTime Date { get; set; } = DateTime.Today;
    public DateTime? Echeance { get; set; }
    public string TiersId { get; set; } = "";
    public string Reference { get; set; } = "";
    public string Notes { get; set; } = "";
    public string Etat { get; set; } = "Brouillon";
    public bool MvtStock { get; set; }
    public string OrigineId { get; set; } = "";
    public string ModePaiement { get; set; } = "";
    public string Empreinte { get; set; } = "";
    public string ExporteLe { get; set; } = "";
    public string AbonnementId { get; set; } = "";
    public decimal FraisPort { get; set; }
    public string Depot { get; set; } = "";
    public string CommercialId { get; set; } = "";
    public int Sequence { get; set; }          // ordre de validation (chaînage des empreintes)
    public string ValideeLe { get; set; } = "";
    public List<Ligne> Lignes = new();
    public bool Brouillon => Types.Facture(Type) && (string.IsNullOrEmpty(Numero) || Numero.StartsWith("PROV-"));
    public TypeInfo Info => Types.Info[Type];
}

public class Reglement
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public DateTime Date { get; set; } = DateTime.Today;
    public bool Vente { get; set; } = true;
    public string TiersId { get; set; } = "";
    public string PieceId { get; set; } = "";
    public decimal Montant { get; set; }
    public string Mode { get; set; } = "Espèces";
    public string Reference { get; set; } = "";
    public string ExporteLe { get; set; } = "";
}

public class MvtStock
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string ArticleId { get; set; } = "";
    public DateTime Date { get; set; } = DateTime.Today;
    public decimal Qte { get; set; }
    public string Motif { get; set; } = "";
    public string Depot { get; set; } = "";
}

/// Commercial (vendeur) : clients affectés, ventes et commissions.
public class Commercial
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Nom { get; set; } = "";
    public string Tel { get; set; } = "";
    public string Email { get; set; } = "";
    public decimal Commission { get; set; }     // % du CA HT
    public bool Actif { get; set; } = true;
}

public class OpCaisse
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public DateTime Date { get; set; } = DateTime.Today;
    public decimal Montant { get; set; }
    public string Libelle { get; set; } = "";
}

public class Abonnement
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string TiersId { get; set; } = "";
    public string Libelle { get; set; } = "";
    public string Periodicite { get; set; } = "Mensuelle";
    public DateTime ProchaineDate { get; set; } = DateTime.Today;
    public DateTime? DateFin { get; set; }
    public bool Actif { get; set; } = true;
    public bool Valider { get; set; } = true;
    public string LignesJson { get; set; } = "[]";
    public List<Ligne> GetLignes() { try { return System.Text.Json.JsonSerializer.Deserialize<List<Ligne>>(LignesJson ?? "[]") ?? new(); } catch { return new(); } }
    public void SetLignes(List<Ligne> l) => LignesJson = System.Text.Json.JsonSerializer.Serialize(l ?? new());
    public int Mois => Periodicite switch { "Trimestrielle" => 3, "Semestrielle" => 6, "Annuelle" => 12, _ => 1 };
}

/// Prix spécial : pour un client précis, ou pour une catégorie tarifaire, à partir d'une quantité.
public class PrixArticle
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string ArticleId { get; set; } = "";
    public string TiersId { get; set; } = "";
    public string Categorie { get; set; } = "";
    public decimal QteMin { get; set; } = 1;
    public decimal Prix { get; set; }
}

/// Échange avec un client ou un prospect (appel, e-mail, visite, relance…).
public class Echange
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string TiersId { get; set; } = "";
    public DateTime Date { get; set; } = DateTime.Today;
    public string Genre { get; set; } = "Note";
    public string Objet { get; set; } = "";
    public string Notes { get; set; } = "";
    public string PieceId { get; set; } = "";
    public int Niveau { get; set; }
}
