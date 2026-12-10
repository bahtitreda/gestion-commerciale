using System.Net;
using System.Net.Mail;
using System.Security.Cryptography;
using System.Text;

namespace GestionCommerciale;

/// Envoi d'e-mails (SMTP). Le mot de passe est chiffré pour l'utilisateur Windows (DPAPI).
public static class Mail
{
    public static string Proteger(string s) => string.IsNullOrEmpty(s) ? "" : "dpapi:" + Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(s), null, DataProtectionScope.CurrentUser));
    public static string Lire(string s)
    {
        if (s != null && s.StartsWith("dpapi:"))
            try { return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(s[6..]), null, DataProtectionScope.CurrentUser)); } catch { return ""; }
        return s ?? "";
    }
    static string Expediteur => !string.IsNullOrWhiteSpace(Data.Societe.EmailExpediteur) ? Data.Societe.EmailExpediteur.Trim() : Data.Societe.Email?.Trim() ?? "";
    public static bool Configure => !string.IsNullOrWhiteSpace(Data.Societe.SmtpServeur) && Expediteur.Contains('@');

    public static void Envoyer(string a, string objet, string corps, string pieceJointe = null)
    {
        var s = Data.Societe;
        using var m = new MailMessage(new MailAddress(Expediteur, s.Nom), new MailAddress(a.Trim())) { Subject = objet, Body = corps, BodyEncoding = Encoding.UTF8, SubjectEncoding = Encoding.UTF8 };
        if (pieceJointe != null) m.Attachments.Add(new Attachment(pieceJointe));
        using var c = new SmtpClient(s.SmtpServeur.Trim(), s.SmtpPort > 0 ? s.SmtpPort : 587) { EnableSsl = s.SmtpSsl, Timeout = 30000 };
        if (!string.IsNullOrWhiteSpace(s.SmtpUtilisateur)) c.Credentials = new NetworkCredential(s.SmtpUtilisateur.Trim(), Lire(s.SmtpMotDePasse));
        c.Send(m);
    }

    /// Envoie une relance avec la facture en PDF. Renvoie null si tout va bien, sinon le message d'erreur.
    public static string EnvoyerRelance(Gc.Relance r)
    {
        if (r.Client == null || !r.Client.Email.Contains('@')) return $"{r.Facture.Numero} : pas d'adresse e-mail pour {r.Client?.Nom}";
        var pdf = Path.Combine(Path.GetTempPath(), Fiches.Safe(r.Facture.Numero) + ".pdf");
        try
        {
            Pdf.Piece(r.Facture, pdf);
            Envoyer(r.Client.Email, Gc.ObjetRelance(r), Gc.TexteRelance(r), pdf);
            Gc.NoterRelance(r, "Envoyée par e-mail à " + r.Client.Email);
            return null;
        }
        catch (Exception ex) { return $"{r.Facture.Numero} : {ex.Message}"; }
        finally { try { File.Delete(pdf); } catch { } }
    }

    /// Relances automatiques (au démarrage si l'option est cochée). Renvoie (envoyées, erreurs).
    public static (int, List<string>) RelancesAuto()
    {
        var err = new List<string>(); int n = 0;
        if (!Data.Societe.RelanceAuto || !Configure) return (0, err);
        foreach (var r in Gc.Relances(true))
        {
            var e = EnvoyerRelance(r);
            if (e == null) n++; else err.Add(e);
        }
        if (n > 0) Data.NotifyChanged();
        return (n, err);
    }
}

/// Suivi des factures en retard et envoi des relances.
public class RelanceForm : Form
{
    readonly DataGridView g = new() { Dock = DockStyle.Fill, AutoGenerateColumns = false };
    readonly CheckBox toutes = new() { Text = "Afficher toutes les factures en retard (pas seulement les relances à faire)", AutoSize = true, Margin = new Padding(10, 8, 0, 0) };
    readonly Label info = new() { AutoSize = true, ForeColor = Color.DimGray, Margin = new Padding(10, 8, 0, 0) };
    List<Gc.Relance> liste = new();
    readonly Action onChange;

    public RelanceForm()
    {
        Text = "Relances clients"; Font = Theme.Police; BackColor = Color.White;
        Icon = Icon.FromHandle(Theme.Icone("reglements", 16).GetHicon());
        var band = new Label { Text = "Relances des factures impayées", Dock = DockStyle.Top, Height = 38, Font = Theme.Titre, ForeColor = Color.White, BackColor = Theme.Bleu, Padding = new Padding(12, 0, 0, 0), TextAlign = ContentAlignment.MiddleLeft };
        var ts = new ToolStrip { GripStyle = ToolStripGripStyle.Hidden, Padding = new Padding(6, 3, 6, 3), BackColor = Color.FromArgb(236, 240, 245), RenderMode = ToolStripRenderMode.System };
        ts.Items.Add(new ToolStripButton("Envoyer par e-mail", Theme.Icone("reglements", 16), (s, e) => Envoyer()));
        ts.Items.Add(new ToolStripButton("Marquer comme relancée (courrier, appel…)", null, (s, e) => Marquer()));
        ts.Items.Add(new ToolStripButton("Voir le texte", null, (s, e) => Apercu()));
        ts.Items.Add(new ToolStripButton("Ouvrir la facture", null, (s, e) => { var r = Courante(); if (r != null) PieceForm.Ouvrir(this, r.Facture); }));
        ts.Items.Add(new ToolStripSeparator());
        ts.Items.Add(new ToolStripButton("Tout cocher", null, (s, e) => { foreach (DataGridViewRow r in g.Rows) r.Cells[0].Value = true; }));
        ts.Items.Add(new ToolStripButton("Paramètres e-mail et relances…", null, (s, e) => { if (Fiches.ParametresEmail(this)) Charger(); }));
        Theme.Grid(g);
        g.ReadOnly = false;
        g.Columns.Add(new DataGridViewCheckBoxColumn { Name = "X", HeaderText = "", Width = 34 });
        foreach (var c in new[] { Theme.Col("Num", "Facture", 120), Theme.Col("Client", "Client", 200, fill: true), Theme.Col("Mail", "E-mail", 180), Theme.Col("Ech", "Échéance", 90), Theme.Col("Ret", "Retard (j)", 80, true), Theme.Col("Reste", "Reste dû", 110, true), Theme.Col("Deja", "Dernière relance", 120), Theme.Col("Niv", "À envoyer", 120) })
        { c.ReadOnly = true; g.Columns.Add(c); }
        g.Columns["Ret"].DefaultCellStyle.Format = "0";
        var bas = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, BackColor = Color.White };
        bas.Controls.Add(toutes); bas.Controls.Add(info);
        toutes.CheckedChanged += (s, e) => Charger();
        Controls.Add(g); Controls.Add(bas); Controls.Add(ts); Controls.Add(band);
        onChange = () => { if (!IsDisposed) Charger(); };
        Data.Changed += onChange;
        FormClosed += (s, e) => Data.Changed -= onChange;
        Charger();
    }

    static string Niveau(int n) => n switch { 0 => "—", 1 => "1 · Rappel", 2 => "2 · Relance", _ => "3 · Mise en demeure" };

    void Charger()
    {
        liste = Gc.Relances(!toutes.Checked);
        g.Rows.Clear();
        foreach (var r in liste)
            g.Rows.Add(!toutes.Checked, r.Facture.Numero, r.Client?.Nom ?? "—", r.Client?.Email ?? "", r.Facture.Echeance?.ToString("dd/MM/yyyy"), r.Retard, r.Reste, Niveau(r.DejaEnvoye), Niveau(r.Niveau));
        info.Text = $"{liste.Count} facture(s)   ·   Paliers : {string.Join(" / ", Gc.PaliersRelance())} jours après l'échéance   ·   " + (Mail.Configure ? "E-mail configuré" : "E-mail non configuré (Paramètres e-mail)") + (Data.Societe.RelanceAuto ? "   ·   Envoi automatique au démarrage" : "");
    }

    Gc.Relance Courante() => g.CurrentRow != null && g.CurrentRow.Index < liste.Count ? liste[g.CurrentRow.Index] : null;
    List<Gc.Relance> Cochees()
    {
        g.EndEdit();
        var l = g.Rows.Cast<DataGridViewRow>().Where(r => r.Index < liste.Count && r.Cells[0].Value is true).Select(r => liste[r.Index]).ToList();
        if (l.Count == 0 && Courante() != null) l.Add(Courante());
        return l;
    }

    void Envoyer()
    {
        if (!Mail.Configure) { Theme.Erreur(this, "Renseignez d'abord le serveur d'envoi (SMTP) dans « Paramètres e-mail et relances »."); return; }
        var l = Cochees();
        if (l.Count == 0 || !Theme.Confirmer(this, $"Envoyer {l.Count} relance(s) par e-mail, avec la facture en PDF ?")) return;
        Cursor = Cursors.WaitCursor;
        var err = new List<string>(); int n = 0;
        foreach (var r in l) { var e = Mail.EnvoyerRelance(r); if (e == null) n++; else err.Add(e); }
        Cursor = Cursors.Default;
        Data.NotifyChanged();
        Theme.Info(this, $"{n} relance(s) envoyée(s)." + (err.Count > 0 ? "\n\nNon envoyées :\n" + string.Join("\n", err) : ""));
    }

    void Marquer()
    {
        var l = Cochees();
        if (l.Count == 0 || !Theme.Confirmer(this, $"Noter {l.Count} relance(s) comme faite(s) aujourd'hui (sans e-mail) ?")) return;
        foreach (var r in l) Gc.NoterRelance(r, "Relance faite hors logiciel");
        Data.NotifyChanged();
    }

    void Apercu()
    {
        var r = Courante();
        if (r == null) return;
        using var f = new Form { Text = Gc.ObjetRelance(r), Size = new Size(640, 460), StartPosition = FormStartPosition.CenterParent, Font = Theme.Police, ShowInTaskbar = false };
        f.Controls.Add(new TextBox { Multiline = true, ReadOnly = true, Dock = DockStyle.Fill, ScrollBars = ScrollBars.Vertical, Text = Gc.TexteRelance(r).Replace("\n", "\r\n"), Font = new Font("Segoe UI", 10f) });
        f.ShowDialog(this);
    }
}

/// Fenêtres de la liaison comptable et de la facture électronique.
public static class Outils
{
    public static void Dialogue(IWin32Window owner, ListSpec s)
    {
        using var f = new ListForm(s) { Size = new Size(980, 560), StartPosition = FormStartPosition.CenterParent, ShowInTaskbar = false, MinimizeBox = false };
        f.ShowDialog(owner);
    }

    static readonly string[] Journaux = { "Ventes, achats et trésorerie", "Ventes seulement", "Achats seulement", "Trésorerie seulement" };

    public static void ExportCompta(IWin32Window owner)
    {
        using var f = new FicheForm("Export vers la comptabilité", 640, 1);
        var an = DateTime.Today.Year;
        f.Date("du", "Du", new DateTime(an, 1, 1));
        f.Date("au", "Au", DateTime.Today);
        f.Liste("quoi", "Écritures", new[] { "Seulement celles pas encore exportées", "Toutes celles de la période" }, null);
        f.Liste("jnl", "Journaux", Journaux, null);
        f.Liste("marq", "Après l'export", new[] { "Marquer comme exportées", "Ne pas marquer" }, null);
        var info = f.Info("");
        List<Compta.Ecriture> L()
        {
            var j = f.Idx("jnl");
            return Compta.Ecritures(f.Dt("du"), f.Dt("au"), f.Idx("quoi") == 0, j is 0 or 1, j is 0 or 2, j is 0 or 3);
        }
        void Maj() { try { var l = L(); info.Text = $"{l.Count} ligne(s) d'écriture · {l.Select(e => e.Num).Distinct().Count()} mouvement(s) · débit = crédit = {Gc.M(l.Sum(e => e.Debit))}"; } catch { } }
        foreach (var k in new[] { "du", "au" }) ((DateTimePicker)f.C(k)).ValueChanged += (s, e) => Maj();
        foreach (var k in new[] { "quoi", "jnl" }) ((ComboBox)f.C(k)).SelectedIndexChanged += (s, e) => Maj();
        f.Ok.Text = "Exporter…";
        f.Load += (s, e) => Maj();
        f.Valider = () =>
        {
            var l = L();
            if (l.Count == 0) { Theme.Erreur(f, "Aucune écriture à exporter sur cette période."); return false; }
            var deseq = Compta.Desequilibres(l);
            if (deseq.Count > 0) { Theme.Erreur(f, "Écritures déséquilibrées :\n" + string.Join("\n", deseq.Take(10))); return false; }
            var fic = Theme.AskSavePath(f, $"Ecritures-{f.Dt("du"):yyyyMMdd}-{f.Dt("au"):yyyyMMdd}.csv", "Écritures comptables (CSV)|*.csv");
            if (fic == null) return false;
            File.WriteAllText(fic, Compta.Csv(l), new UTF8Encoding(true));
            if (f.Idx("marq") == 0) Compta.MarquerExportees(l);
            Theme.Info(f, $"{l.Count} lignes exportées dans :\n{fic}\n\nDans le logiciel compta : menu Import, choisir ce fichier (format « Fichier avec en-tête CSV / FEC »). Les comptes clients et fournisseurs sont exportés en comptes auxiliaires (code du tiers) rattachés aux collectifs {Data.Societe.CptClient} et {Data.Societe.CptFournisseur}.");
            return true;
        };
        f.ShowDialog(owner);
    }

    public static void ExportUbl(IWin32Window owner, Piece p)
    {
        if (p.Brouillon) { Theme.Erreur(owner, "Validez d'abord la facture : une facture brouillon n'a pas encore de numéro définitif."); return; }
        var fic = Theme.AskSavePath(owner, Fiches.Safe(p.Numero) + ".xml", "Facture électronique UBL (XML)|*.xml");
        if (fic == null) return;
        try { Ubl.Enregistrer(p, fic); Theme.Info(owner, "Fichier XML (UBL 2.1) enregistré :\n" + fic + "\n\n" + AvisUbl); }
        catch (Exception ex) { Theme.Erreur(owner, ex.Message); }
    }

    public const string AvisUbl = "La DGI a annoncé le format UBL, mais le décret et les spécifications techniques de la plateforme ne sont pas encore publiés : ce fichier pourra nécessiter une mise à jour quand ils le seront.";

    public static void ExportUblLot(IWin32Window owner)
    {
        using var f = new FicheForm("Facturation électronique : export XML (UBL)", 600, 1);
        f.Date("du", "Du", new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1));
        f.Date("au", "Au", DateTime.Today);
        f.Info("Exporte un fichier XML par facture, avoir et facture d'acompte validés.");
        f.Ok.Text = "Choisir le dossier…";
        if (f.ShowDialog(owner) != DialogResult.OK) return;
        using var d = new FolderBrowserDialog { Description = "Dossier de destination des fichiers XML", UseDescriptionForTitle = true };
        if (d.ShowDialog(owner) != DialogResult.OK) return;
        int n = 0;
        foreach (var p in Data.Pieces.Where(p => Types.Facture(p.Type) && !p.Brouillon && p.Date.Date >= f.Dt("du") && p.Date.Date <= f.Dt("au")))
        { Ubl.Enregistrer(p, Path.Combine(d.SelectedPath, Fiches.Safe(p.Numero) + ".xml")); n++; }
        Theme.Info(owner, $"{n} fichier(s) XML créé(s).\n\n" + AvisUbl);
        if (n > 0) Theme.Ouvrir(d.SelectedPath);
    }

    public static void Integrite(IWin32Window owner)
    {
        var err = Gc.VerifierChaine();
        var nb = Data.Pieces.Count(p => p.Sequence > 0);
        if (err.Count == 0) Theme.Info(owner, $"Contrôle d'intégrité réussi : {nb} facture(s) validée(s), aucune modification détectée et numérotation continue.");
        else Theme.Erreur(owner, "Anomalies détectées :\n\n" + string.Join("\n", err.Take(30)));
    }

    /// Propositions de réapprovisionnement : cocher, ajuster les quantités, créer les commandes fournisseurs.
    public static void Reappro(IWin32Window owner)
    {
        var props = Gc.Reappro();
        using var f = new Form { Text = "Réapprovisionnement", Size = new Size(900, 520), StartPosition = FormStartPosition.CenterParent, Font = Theme.Police, ShowInTaskbar = false, MinimizeBox = false };
        var g = new DataGridView { Dock = DockStyle.Fill, AutoGenerateColumns = false };
        Theme.Grid(g);
        g.Columns.Add(new DataGridViewCheckBoxColumn { Name = "X", HeaderText = "", Width = 34 });
        foreach (var c in new[] { Theme.Col("Art", "Article", 260, fill: true), Theme.Col("Four", "Fournisseur", 180), Theme.Col("St", "Stock", 70, true), Theme.Col("Ec", "En commande", 90, true), Theme.Col("Min", "Minimum", 70, true), Theme.Col("Max", "Maximum", 70, true) }) { c.ReadOnly = true; g.Columns.Add(c); }
        var cq = Theme.Col("Q", "À commander", 100, true); cq.DefaultCellStyle.BackColor = Color.FromArgb(255, 250, 225); g.Columns.Add(cq);
        foreach (DataGridViewColumn c in g.Columns) if (c.DefaultCellStyle.Format == "N2") c.DefaultCellStyle.Format = "";
        foreach (var p in props) g.Rows.Add(p.Fournisseur != null, p.Article.Ref + " · " + p.Article.Designation, p.Fournisseur?.Nom ?? "(aucun fournisseur sur la fiche)", Gc.Q(p.Stock), Gc.Q(p.EnCommande), Gc.Q(p.Min), Gc.Q(p.Max), Gc.Q(p.AQuantite));
        var info = new Label { Dock = DockStyle.Top, Height = 40, Padding = new Padding(10, 6, 10, 0), ForeColor = Color.DimGray, Text = props.Count == 0 ? "Aucun article sous son stock minimum (en tenant compte des commandes en cours)." : $"{props.Count} article(s) sous le stock minimum. Une commande sera créée par fournisseur ; la quantité proposée ramène le stock au maximum (ou à 2 × le minimum)." };
        var bas = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 46, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(8), BackColor = Color.FromArgb(226, 231, 238) };
        var ok = new Button { Text = "Créer les commandes fournisseurs", AutoSize = true, Height = 30, BackColor = Theme.Bleu, ForeColor = Color.White, FlatStyle = FlatStyle.Flat };
        var fermer = new Button { Text = "Fermer", AutoSize = true, Height = 30 };
        fermer.Click += (s, e) => f.Close();
        ok.Click += (s, e) =>
        {
            g.EndEdit();
            var choix = new List<Gc.Proposition>();
            for (int i = 0; i < props.Count; i++)
                if (g.Rows[i].Cells["X"].Value is true) choix.Add(props[i] with { AQuantite = Theme.Dec(Convert.ToString(g.Rows[i].Cells["Q"].Value)) });
            if (choix.Any(c => c.Fournisseur == null)) { Theme.Erreur(f, "Certains articles cochés n'ont pas de fournisseur : renseignez-le sur la fiche article."); return; }
            var cmd = Gc.CreerCommandes(choix);
            Theme.Info(f, cmd.Count == 0 ? "Aucune commande créée." : $"{cmd.Count} commande(s) fournisseur créée(s) :\n" + string.Join("\n", cmd.Select(c => $"{c.Numero} · {Gc.NomTiers(c)} · {Gc.M(Gc.Tot(c).TTC)}")));
            if (cmd.Count > 0) f.Close();
        };
        bas.Controls.Add(fermer); bas.Controls.Add(ok);
        f.Controls.Add(g); f.Controls.Add(info); f.Controls.Add(bas);
        f.ShowDialog(owner);
    }

    public static void GenererAbonnements(IWin32Window owner, bool silencieux = false)
    {
        var l = Gc.GenererAbonnements(DateTime.Today);
        if (l.Count > 0 || !silencieux)
            Theme.Info(owner, l.Count == 0 ? "Aucune facture d'abonnement à générer aujourd'hui." :
                $"{l.Count} facture(s) d'abonnement créée(s) :\n" + string.Join("\n", l.Take(20).Select(p => $"{p.Numero} · {Gc.NomTiers(p)} · {Gc.M(Gc.Tot(p).TTC)}" + (p.Brouillon ? " (brouillon à valider)" : ""))));
    }
}
