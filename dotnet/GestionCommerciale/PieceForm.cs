namespace GestionCommerciale;

public class PieceForm : Form
{
    readonly Piece P;
    readonly bool neuf;
    readonly bool comptoir;
    readonly List<Tiers> tiers;
    readonly ComboBox cTiers = new() { DropDownStyle = ComboBoxStyle.DropDown, AutoCompleteMode = AutoCompleteMode.SuggestAppend, AutoCompleteSource = AutoCompleteSource.ListItems, Width = 280 };
    readonly DateTimePicker dDate = new() { Format = DateTimePickerFormat.Custom, CustomFormat = "dd/MM/yyyy", Width = 120 };
    readonly DateTimePicker dEch = new() { Format = DateTimePickerFormat.Custom, CustomFormat = "dd/MM/yyyy", Width = 130 };
    readonly TextBox tRef = new() { Width = 160 };
    readonly ComboBox cEtat = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 120 };
    readonly CheckBox chkStock = new() { Text = "Met à jour le stock", AutoSize = true };
    readonly CheckBox chkCash = new() { Text = "Payée en espèces", AutoSize = true, Checked = true };
    readonly DataGridView g = new() { Dock = DockStyle.Fill, AutoGenerateColumns = false };
    readonly TextBox tNotes = new() { Multiline = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill };
    readonly Label lTot = new() { Dock = DockStyle.Fill, Font = new Font("Segoe UI", 10f), TextAlign = ContentAlignment.TopRight };
    readonly Label lStatut = new() { AutoSize = true, Font = Theme.Gras, ForeColor = Color.White, BackColor = Color.Transparent, Margin = new Padding(12, 14, 0, 0) };
    bool modifie;
    Piece suivante;

    public static void Ouvrir(IWin32Window owner, Piece p, bool comptoir = false)
    {
        while (p != null)
        {
            using var f = new PieceForm(p, comptoir);
            f.ShowDialog(owner);
            p = f.suivante; comptoir = false;
        }
    }

    PieceForm(Piece p, bool comptoir)
    {
        P = p; neuf = string.IsNullOrEmpty(p.Numero); this.comptoir = comptoir;
        var i = p.Info;
        Text = i.Nom + (neuf ? " (nouveau)" : " " + p.Numero);
        Font = Theme.Police; Icon = Theme.AppIcon(); BackColor = Theme.Fond;
        StartPosition = FormStartPosition.CenterParent; ShowInTaskbar = false;
        Size = new Size(1120, 740); MinimumSize = new Size(820, 560);
        AutoScaleMode = AutoScaleMode.Dpi; KeyPreview = true;
        tiers = (i.Vente ? Data.Clients : Data.Fournisseurs).OrderBy(t => t.Nom).ToList();

        // bandeau
        var band = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 46, BackColor = Theme.Bleu, Padding = new Padding(12, 0, 0, 0) };
        band.Controls.Add(new Label { Text = Text, AutoSize = true, Font = Theme.Titre, ForeColor = Color.White, Margin = new Padding(0, 10, 0, 0) });
        band.Controls.Add(lStatut);

        // en-tête
        var head = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 6, Padding = new Padding(10, 8, 10, 4) };
        Label L(string t) => new() { Text = t, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(3, 7, 3, 3) };
        cTiers.Items.AddRange(tiers.Select(t => (object)t.Nom).ToArray());
        var cur = tiers.FindIndex(t => t.Id == p.TiersId);
        if (cur >= 0) cTiers.SelectedIndex = cur;
        dDate.Value = p.Date;
        dEch.ShowCheckBox = true;
        if (p.Echeance.HasValue) dEch.Value = p.Echeance.Value; else dEch.Checked = false;
        tRef.Text = p.Reference;
        cEtat.Items.AddRange(Types.EtatsDevis);
        cEtat.SelectedItem = Types.EtatsDevis.Contains(p.Etat) ? p.Etat : "Brouillon";
        chkStock.Checked = p.MvtStock;
        var nouveauTiers = new LinkLabel { Text = i.Vente ? "Nouveau client…" : "Nouveau fournisseur…", AutoSize = true, Margin = new Padding(3, 7, 3, 3) };
        nouveauTiers.LinkClicked += (s, e) =>
        {
            if (!Fiches.Tiers(this, null, i.Vente)) return;
            var t = Data.Tiers.Last();
            tiers.Add(t); cTiers.Items.Add(t.Nom); cTiers.SelectedIndex = cTiers.Items.Count - 1;
        };
        head.Controls.Add(L(i.Vente ? "Client" : "Fournisseur"), 0, 0); head.Controls.Add(cTiers, 1, 0); head.Controls.Add(nouveauTiers, 2, 0);
        head.Controls.Add(L("Date"), 3, 0); head.Controls.Add(dDate, 4, 0);
        head.Controls.Add(L("Référence " + (i.Vente ? "client" : "fourn.")), 0, 1); head.Controls.Add(tRef, 1, 1);
        if (i.Payable) { head.Controls.Add(L("Échéance"), 3, 1); head.Controls.Add(dEch, 4, 1); }
        if (p.Type == TypePiece.DV) { head.Controls.Add(L("État"), 3, 1); head.Controls.Add(cEtat, 4, 1); }
        var opts = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0) };
        if (i.Stock != 0) opts.Controls.Add(chkStock);
        if (comptoir) opts.Controls.Add(chkCash);
        head.Controls.Add(opts, 5, 0);
        var orig = Data.PieceById(p.OrigineId);
        var enfants = neuf ? new List<Piece>() : Gc.Enfants(p);
        if (orig != null || enfants.Count > 0)
        {
            var lien = new Label { AutoSize = true, ForeColor = Color.DimGray, Margin = new Padding(3, 7, 3, 3), Text = (orig != null ? $"Issu{(i.Feminin ? "e" : "")} de : {orig.Info.Nom} {orig.Numero}   " : "") + (enfants.Count > 0 ? "Transformé en : " + string.Join(", ", enfants.Select(x => x.Numero)) : "") };
            head.Controls.Add(lien, 0, 2); head.SetColumnSpan(lien, 6);
        }

        // barre d'outils des lignes
        var ts = new ToolStrip { GripStyle = ToolStripGripStyle.Hidden, BackColor = Color.FromArgb(226, 231, 238), Padding = new Padding(8, 2, 0, 2), RenderMode = ToolStripRenderMode.System };
        ts.Items.Add(new ToolStripButton("Ajouter un article (F4)", Theme.Icone("articles", 16), (s, e) => ChoisirArticle()));
        ts.Items.Add(new ToolStripButton("Ligne libre", null, (s, e) => { g.Rows.Add("", "", "1", "0", "0", Gc.Q(Data.Societe.TvaDefaut), ""); g.CurrentCell = g.Rows[g.Rows.Count - 2].Cells[1]; g.BeginEdit(true); }));
        ts.Items.Add(new ToolStripButton("Supprimer la ligne", null, (s, e) => SupprimerLigne()));
        ts.Items.Add(new ToolStripSeparator());
        ts.Items.Add(new ToolStripButton("Monter", null, (s, e) => Deplacer(-1)));
        ts.Items.Add(new ToolStripButton("Descendre", null, (s, e) => Deplacer(1)));

        // grille des lignes
        Theme.Grid(g);
        g.SelectionMode = DataGridViewSelectionMode.CellSelect;
        g.AllowUserToAddRows = true;
        g.EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2;
        g.Columns.Add(Theme.Col("Ref", "Référence", 120));
        g.Columns.Add(Theme.Col("Des", "Désignation", 300, fill: true));
        g.Columns.Add(Theme.Col("Qte", "Quantité", 90, true));
        g.Columns.Add(Theme.Col("PU", "PU HT", 110, true));
        g.Columns.Add(Theme.Col("Rem", "Remise %", 80, true));
        g.Columns.Add(Theme.Col("Tva", "TVA %", 70, true));
        g.Columns.Add(Theme.Col("HT", "Total HT", 120, true));
        foreach (DataGridViewColumn c in g.Columns) { c.SortMode = DataGridViewColumnSortMode.NotSortable; c.DefaultCellStyle.Format = ""; }
        g.Columns["HT"].ReadOnly = true;
        g.Columns["HT"].DefaultCellStyle.BackColor = Color.FromArgb(240, 243, 247);
        g.DefaultCellStyle.SelectionBackColor = Theme.BleuClair;
        g.DefaultCellStyle.SelectionForeColor = Color.Black;
        foreach (var l in p.Lignes) g.Rows.Add(Data.ArticleById(l.ArticleId)?.Ref ?? "", l.Designation, Gc.Q(l.Qte), Gc.N2(l.PU), Gc.Q(l.Remise), Gc.Q(l.Tva), Gc.N2(l.HT));
        g.DefaultValuesNeeded += (s, e) => { e.Row.Cells["Qte"].Value = "1"; e.Row.Cells["Rem"].Value = "0"; e.Row.Cells["Tva"].Value = Gc.Q(Data.Societe.TvaDefaut); e.Row.Cells["PU"].Value = "0,00"; };
        var refs = new AutoCompleteStringCollection();
        refs.AddRange(Data.Articles.Select(a => a.Ref).ToArray());
        g.EditingControlShowing += (s, e) =>
        {
            if (e.Control is TextBox tb)
            {
                var isRef = g.CurrentCell.OwningColumn.Name == "Ref";
                tb.AutoCompleteMode = isRef ? AutoCompleteMode.SuggestAppend : AutoCompleteMode.None;
                tb.AutoCompleteSource = isRef ? AutoCompleteSource.CustomSource : AutoCompleteSource.None;
                if (isRef) tb.AutoCompleteCustomSource = refs;
            }
        };
        g.CellEndEdit += (s, e) =>
        {
            modifie = true;
            var row = g.Rows[e.RowIndex];
            if (g.Columns[e.ColumnIndex].Name == "Ref")
            {
                var a = Data.Articles.FirstOrDefault(x => x.Ref.Equals(Convert.ToString(row.Cells["Ref"].Value), StringComparison.OrdinalIgnoreCase)
                    || (!string.IsNullOrEmpty(x.CodeBarre) && x.CodeBarre == Convert.ToString(row.Cells["Ref"].Value)));
                if (a != null) RemplirLigne(row, a);
            }
            Recalc();
        };
        g.DataError += (s, e) => e.ThrowException = false;
        g.UserDeletedRow += (s, e) => { modifie = true; Recalc(); };

        // bas : notes + totaux
        var bas = new TableLayoutPanel { Dock = DockStyle.Bottom, Height = 170, ColumnCount = 2, Padding = new Padding(10, 6, 10, 0) };
        bas.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55)); bas.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45));
        var gbNotes = new GroupBox { Text = "Notes imprimées sur le document", Dock = DockStyle.Fill };
        tNotes.Text = p.Notes; gbNotes.Controls.Add(tNotes);
        var gbTot = new GroupBox { Text = "Totaux", Dock = DockStyle.Fill };
        gbTot.Controls.Add(lTot);
        bas.Controls.Add(gbNotes, 0, 0); bas.Controls.Add(gbTot, 1, 0);

        // boutons
        var btns = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 50, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(8, 9, 8, 6), BackColor = Color.FromArgb(226, 231, 238) };
        Button B(string t, Action a, bool pri = false)
        {
            var b = new Button { Text = t, AutoSize = true, Height = 30, MinimumSize = new Size(90, 30) };
            if (pri) { b.BackColor = Theme.Bleu; b.ForeColor = Color.White; b.FlatStyle = FlatStyle.Flat; }
            b.Click += (s, e) => a();
            btns.Controls.Add(b); return b;
        }
        B("Fermer", () => Close());
        B("&Enregistrer (Ctrl+S)", () => { if (Enregistrer()) { modifie = false; Theme.Info(this, $"{P.Info.Nom} {P.Numero} enregistré{(P.Info.Feminin ? "e" : "")}."); Close(); } }, true);
        B("Imprimer / PDF (Ctrl+P)", () => { if (Enregistrer()) { modifie = false; Theme.ExporterPdf(this, P.Numero, f => Pdf.Piece(P, f)); } });
        if (i.Payable) B("Règlement…", () => { if (Enregistrer()) { modifie = false; if (Fiches.Reglement(this, null, i.Vente, P)) Recalc(); } });
        if (i.Suivants.Length > 0)
        {
            var bt = B("Transformer en ▾", () => { });
            var menu = new ContextMenuStrip();
            foreach (var t in i.Suivants) { var tt = t; menu.Items.Add(tt.I().Nom, null, (s, e) => Transformer(tt)); }
            bt.Click += (s, e) => menu.Show(bt, new Point(0, bt.Height));
        }
        if (!neuf) B("Dupliquer", () => { var c = Gc.Nouvelle(P.Type, P.TiersId); c.Lignes = P.Lignes.Select(x => x.Clone()).ToList(); c.Notes = P.Notes; suivante = c; Close(); });
        if (!neuf) B("Supprimer", Supprimer);

        Controls.Add(g); Controls.Add(ts); Controls.Add(head); Controls.Add(band); Controls.Add(bas); Controls.Add(btns);
        KeyDown += (s, e) =>
        {
            if (e.KeyCode == Keys.F4) { ChoisirArticle(); e.Handled = true; }
            if (e.Control && e.KeyCode == Keys.S) { g.EndEdit(); if (Enregistrer()) { modifie = false; Close(); } e.Handled = true; }
            if (e.Control && e.KeyCode == Keys.P) { g.EndEdit(); if (Enregistrer()) { modifie = false; Theme.ExporterPdf(this, P.Numero, f => Pdf.Piece(P, f)); } e.Handled = true; }
            if (e.KeyCode == Keys.Escape && !g.IsCurrentCellInEditMode) Close();
        };
        foreach (Control c in new Control[] { cTiers, dDate, dEch, tRef, cEtat, chkStock, tNotes }) { c.TextChanged += (s, e) => modifie = true; }
        cTiers.SelectedIndexChanged += (s, e) =>
        {
            var t = TiersChoisi();
            if (t != null && i.Payable && neuf) dEch.Value = dDate.Value.AddDays(t.Delai > 0 ? t.Delai : Data.Societe.Delai);
        };
        FormClosing += (s, e) =>
        {
            if (modifie && DialogResult != DialogResult.Abort)
            {
                var r = MessageBox.Show(this, "Enregistrer les modifications ?", Text, MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
                if (r == DialogResult.Cancel) e.Cancel = true;
                else if (r == DialogResult.Yes && !Enregistrer()) e.Cancel = true;
            }
        };
        Shown += (s, e) => { modifie = neuf && P.Lignes.Count > 0; if (cTiers.SelectedIndex < 0) cTiers.Focus(); else g.Focus(); };
        Recalc();
    }

    /// Utilisé par l'auto-test : capture d'écran de l'éditeur.
    public static void Capture(Piece p, string fichier)
    {
        using var f = new PieceForm(p, false) { StartPosition = FormStartPosition.Manual, Location = new Point(0, 0) };
        f.Show(); Application.DoEvents();
        using var bmp = new Bitmap(f.Width, f.Height);
        f.DrawToBitmap(bmp, new Rectangle(0, 0, f.Width, f.Height));
        bmp.Save(fichier);
        f.modifie = false; f.Close();
    }

    Tiers TiersChoisi()
    {
        var i = cTiers.Items.IndexOf(cTiers.Text);
        if (i < 0) i = cTiers.SelectedIndex;
        return i >= 0 && i < tiers.Count ? tiers[i] : null;
    }

    void RemplirLigne(DataGridViewRow row, Article a)
    {
        var v = P.Info.Vente;
        row.Cells["Ref"].Value = a.Ref;
        row.Cells["Des"].Value = a.Designation;
        row.Cells["PU"].Value = Gc.N2(v ? a.PrixVente : a.PrixAchat);
        row.Cells["Tva"].Value = Gc.Q(a.Tva);
        var t = TiersChoisi();
        if (v && t != null && t.Remise > 0) row.Cells["Rem"].Value = Gc.Q(t.Remise);
        if (string.IsNullOrEmpty(Convert.ToString(row.Cells["Qte"].Value))) row.Cells["Qte"].Value = "1";
    }

    void ChoisirArticle()
    {
        g.EndEdit();
        var a = Fiches.ChoisirArticle(this, P.Info.Vente);
        if (a == null) return;
        var idx = g.Rows.Add();
        RemplirLigne(g.Rows[idx], a);
        if (string.IsNullOrEmpty(Convert.ToString(g.Rows[idx].Cells["Rem"].Value))) g.Rows[idx].Cells["Rem"].Value = "0";
        g.CurrentCell = g.Rows[idx].Cells["Qte"];
        modifie = true;
        Recalc();
        g.BeginEdit(true);
    }

    void SupprimerLigne()
    {
        if (g.CurrentRow == null || g.CurrentRow.IsNewRow) return;
        g.Rows.Remove(g.CurrentRow); modifie = true; Recalc();
    }

    void Deplacer(int d)
    {
        if (g.CurrentRow == null || g.CurrentRow.IsNewRow) return;
        int i = g.CurrentRow.Index, j = i + d;
        if (j < 0 || j >= g.Rows.Count - 1) return;
        var row = g.Rows[i]; g.Rows.RemoveAt(i); g.Rows.Insert(j, row);
        g.CurrentCell = g.Rows[j].Cells[g.CurrentCell?.ColumnIndex ?? 1];
        modifie = true;
    }

    List<Ligne> LireLignes()
    {
        var l = new List<Ligne>();
        foreach (DataGridViewRow r in g.Rows)
        {
            if (r.IsNewRow) continue;
            string S(string c) => Convert.ToString(r.Cells[c].Value) ?? "";
            var a = Data.Articles.FirstOrDefault(x => x.Ref.Equals(S("Ref"), StringComparison.OrdinalIgnoreCase));
            var li = new Ligne { ArticleId = a?.Id ?? "", Designation = S("Des"), Qte = Theme.Dec(S("Qte")), PU = Theme.Dec(S("PU")), Remise = Theme.Dec(S("Rem")), Tva = Theme.Dec(S("Tva")) };
            if (li.Designation == "" && a == null && li.PU == 0) continue;
            l.Add(li);
        }
        return l;
    }

    void Recalc()
    {
        var tmp = new Piece { Type = P.Type, Lignes = LireLignes() };
        foreach (DataGridViewRow r in g.Rows)
        {
            if (r.IsNewRow) continue;
            var ht = Math.Round(Theme.Dec(Convert.ToString(r.Cells["Qte"].Value)) * Theme.Dec(Convert.ToString(r.Cells["PU"].Value)) * (1 - Theme.Dec(Convert.ToString(r.Cells["Rem"].Value)) / 100m), 2);
            r.Cells["HT"].Value = Gc.N2(ht);
        }
        var t = Gc.Tot(tmp);
        var sb = new System.Text.StringBuilder();
        if (t.Remise != 0) sb.AppendLine($"Remises : {Gc.M(t.Remise)}");
        sb.AppendLine($"Total HT : {Gc.M(t.HT)}");
        foreach (var kv in t.ParTaux) sb.AppendLine($"TVA {Gc.Q(kv.Key)} % : {Gc.M(Gc.R2(kv.Value.Tva))}");
        sb.AppendLine($"TOTAL TTC : {Gc.M(t.TTC)}");
        if (!neuf && P.Info.Payable) { var reg = Gc.Regle(P); sb.AppendLine($"Déjà réglé : {Gc.M(reg)}"); sb.Append($"Reste dû : {Gc.M(t.TTC - reg)}"); }
        lTot.Text = sb.ToString();
        if (!neuf) { var st = Gc.Statut(P); lStatut.Text = "  " + st.Texte + "  "; lStatut.BackColor = st.Couleur; }
    }

    bool Enregistrer()
    {
        g.EndEdit();
        var t = TiersChoisi();
        if (t == null) { Theme.Erreur(this, "Choisissez un " + (P.Info.Vente ? "client" : "fournisseur") + " dans la liste."); cTiers.Focus(); return false; }
        var lignes = LireLignes();
        if (lignes.Count == 0) { Theme.Erreur(this, "Ajoutez au moins une ligne (F4 pour choisir un article)."); return false; }
        if (P.Info.Vente && P.Type == TypePiece.FA && t.Plafond > 0 && neuf)
        {
            var encours = Gc.Solde(t) + Gc.Tot(new Piece { Type = P.Type, Lignes = lignes }).TTC;
            if (encours > t.Plafond && !Theme.Confirmer(this, $"Le plafond de crédit de ce client ({Gc.M(t.Plafond)}) sera dépassé : encours {Gc.M(encours)}. Continuer ?")) return false;
        }
        P.TiersId = t.Id; P.Date = dDate.Value.Date; P.Reference = tRef.Text.Trim(); P.Notes = tNotes.Text;
        P.Echeance = P.Info.Payable && dEch.Checked ? dEch.Value.Date : null;
        if (P.Type == TypePiece.DV) P.Etat = cEtat.SelectedItem?.ToString() ?? "Brouillon";
        P.MvtStock = P.Info.Stock != 0 && chkStock.Checked;
        P.Lignes = lignes;
        var premier = string.IsNullOrEmpty(P.Numero);
        if (premier) P.Numero = Data.NextNumero(P.Type, P.Date);
        Data.Save(P);
        if (premier && comptoir && chkCash.Checked)
            Data.Save(new Reglement { Date = P.Date, Vente = true, TiersId = P.TiersId, PieceId = P.Id, Montant = Gc.Tot(P).TTC, Mode = "Espèces", Reference = "Vente comptoir" });
        Text = P.Info.Nom + " " + P.Numero;
        return true;
    }

    void Transformer(TypePiece t)
    {
        if (!Enregistrer()) return;
        modifie = false;
        if (Gc.Enfants(P).Any(x => x.Type == t) && !Theme.Confirmer(this, $"Cette pièce a déjà été transformée en {t.I().Nom.ToLowerInvariant()}. En créer une autre ?")) return;
        suivante = Gc.Transformer(P, t);
        Close();
    }

    void Supprimer()
    {
        if (Gc.Enfants(P).Count > 0) { Theme.Erreur(this, "Cette pièce a été transformée : supprimez d'abord les pièces qui en sont issues."); return; }
        if (Data.Reglements.Any(r => r.PieceId == P.Id)) { Theme.Erreur(this, "Des règlements sont liés à cette pièce : supprimez-les d'abord."); return; }
        if (!Theme.Confirmer(this, $"Supprimer définitivement {P.Info.Nom.ToLowerInvariant()} {P.Numero} ?")) return;
        Data.Delete(P);
        DialogResult = DialogResult.Abort;
        Close();
    }
}
