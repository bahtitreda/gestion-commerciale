using System.Drawing.Drawing2D;
using System.Globalization;

namespace GestionCommerciale;

public static class Theme
{
    public static readonly Color Bleu = Color.FromArgb(31, 78, 140);
    public static readonly Color BleuClair = Color.FromArgb(220, 232, 247);
    public static readonly Color Fond = Color.FromArgb(236, 240, 245);
    public static readonly Color Nav = Color.FromArgb(244, 247, 251);
    public static readonly Color Ligne = Color.FromArgb(200, 208, 220);
    public static readonly Color Alerte = Color.FromArgb(190, 20, 40);
    public static readonly Font Police = new("Segoe UI", 9f);
    public static readonly Font Gras = new("Segoe UI", 9f, FontStyle.Bold);
    public static readonly Font Titre = new("Segoe UI Semibold", 13f);

    public static void Grid(DataGridView g)
    {
        g.BackgroundColor = Color.White;
        g.BorderStyle = BorderStyle.None;
        g.AllowUserToAddRows = false;
        g.AllowUserToDeleteRows = false;
        g.AllowUserToResizeRows = false;
        g.RowHeadersVisible = false;
        g.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        g.MultiSelect = false;
        g.EnableHeadersVisualStyles = false;
        g.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(225, 231, 240);
        g.ColumnHeadersDefaultCellStyle.ForeColor = Color.FromArgb(30, 40, 60);
        g.ColumnHeadersDefaultCellStyle.Font = Gras;
        g.ColumnHeadersDefaultCellStyle.SelectionBackColor = Color.FromArgb(225, 231, 240);
        g.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;
        g.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        g.ColumnHeadersHeight = 28;
        g.RowTemplate.Height = 24;
        g.DefaultCellStyle.Font = Police;
        g.DefaultCellStyle.SelectionBackColor = Color.FromArgb(51, 122, 204);
        g.DefaultCellStyle.SelectionForeColor = Color.White;
        g.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(246, 249, 253);
        g.GridColor = Color.FromArgb(226, 230, 236);
        g.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
    }

    public static DataGridViewTextBoxColumn Col(string name, string header, int width, bool montant = false, bool fill = false)
    {
        var c = new DataGridViewTextBoxColumn { Name = name, DataPropertyName = name, HeaderText = header, Width = width, SortMode = DataGridViewColumnSortMode.Automatic };
        if (fill) c.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
        if (montant) { c.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight; c.DefaultCellStyle.Format = "N2"; c.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleRight; }
        return c;
    }

    /// Icônes dessinées (aucune ressource externe).
    public static Bitmap Icone(string kind, int size = 32)
    {
        var bmp = new Bitmap(size, size);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float s = size / 32f;
        g.ScaleTransform(s, s);
        var (c1, c2) = kind switch
        {
            "clients" => (Color.FromArgb(46, 125, 200), Color.FromArgb(25, 85, 150)),
            "fournisseurs" => (Color.FromArgb(120, 90, 180), Color.FromArgb(80, 55, 140)),
            "articles" => (Color.FromArgb(230, 150, 40), Color.FromArgb(185, 110, 20)),
            "devis" => (Color.FromArgb(70, 160, 160), Color.FromArgb(40, 120, 120)),
            "factures" => (Color.FromArgb(40, 150, 80), Color.FromArgb(25, 110, 55)),
            "bl" => (Color.FromArgb(90, 130, 170), Color.FromArgb(60, 95, 135)),
            "achats" => (Color.FromArgb(150, 100, 60), Color.FromArgb(115, 70, 40)),
            "reglements" => (Color.FromArgb(200, 70, 70), Color.FromArgb(160, 40, 45)),
            "caisse" => (Color.FromArgb(210, 170, 40), Color.FromArgb(160, 125, 20)),
            "stock" => (Color.FromArgb(150, 110, 70), Color.FromArgb(110, 80, 50)),
            "etats" => (Color.FromArgb(60, 110, 190), Color.FromArgb(35, 75, 150)),
            "accueil" => (Color.FromArgb(31, 78, 140), Color.FromArgb(20, 55, 105)),
            _ => (Color.Gray, Color.DimGray)
        };
        using var br = new LinearGradientBrush(new Rectangle(0, 0, 32, 32), c1, c2, 90f);
        using var w = new SolidBrush(Color.White);
        using var pw = new Pen(Color.White, 2.2f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        using var path = Arrondi(new RectangleF(2, 2, 28, 28), 6);
        g.FillPath(br, path);
        switch (kind)
        {
            case "clients": g.FillEllipse(w, 11, 6, 10, 10); g.FillPie(w, 6, 17, 20, 18, 180, 180); break;
            case "fournisseurs": g.FillRectangle(w, 6, 12, 14, 10); g.FillRectangle(w, 20, 15, 6, 7); g.FillEllipse(br, 8, 20, 5, 5); g.FillEllipse(br, 19, 20, 5, 5); g.DrawEllipse(pw, 8.5f, 20.5f, 4, 4); g.DrawEllipse(pw, 19.5f, 20.5f, 4, 4); break;
            case "articles": g.FillPolygon(w, new PointF[] { new(16, 6), new(26, 11), new(16, 16), new(6, 11) }); g.FillPolygon(w, new PointF[] { new(6, 13), new(15, 17.5f), new(15, 27), new(6, 22) }); g.FillPolygon(w, new PointF[] { new(26, 13), new(17, 17.5f), new(17, 27), new(26, 22) }); break;
            case "devis": case "factures": case "bl": case "achats":
                g.FillRectangle(w, 9, 6, 14, 20);
                using (var pl = new Pen(c2, 1.6f)) { for (int i = 0; i < 4; i++) g.DrawLine(pl, 12, 11 + i * 4, i == 3 ? 16 : 20, 11 + i * 4); }
                if (kind == "factures") { using var f = new Font("Segoe UI", 7f, FontStyle.Bold); g.FillEllipse(br, 17, 17, 10, 10); g.DrawString("✓", f, w, 18.5f, 17.5f); }
                break;
            case "reglements": g.FillRectangle(w, 5, 10, 22, 14); g.FillRectangle(br, 5, 13, 22, 3); g.FillRectangle(br, 8, 19, 7, 2); break;
            case "caisse": g.FillRectangle(w, 6, 15, 20, 11); g.FillRectangle(w, 9, 7, 14, 7); g.FillRectangle(br, 11, 9, 10, 3); g.FillRectangle(br, 9, 18, 14, 2); break;
            case "stock": g.FillRectangle(w, 6, 17, 9, 9); g.FillRectangle(w, 17, 17, 9, 9); g.FillRectangle(w, 11.5f, 7, 9, 9); break;
            case "etats": g.FillRectangle(w, 7, 18, 4, 8); g.FillRectangle(w, 14, 12, 4, 14); g.FillRectangle(w, 21, 7, 4, 19); break;
            case "accueil": g.FillPolygon(w, new PointF[] { new(16, 6), new(27, 16), new(24, 16), new(24, 26), new(8, 26), new(8, 16), new(5, 16) }); g.FillRectangle(br, 14, 19, 4, 7); break;
        }
        return bmp;
    }

    static GraphicsPath Arrondi(RectangleF r, float rad)
    {
        var p = new GraphicsPath();
        p.AddArc(r.X, r.Y, rad * 2, rad * 2, 180, 90);
        p.AddArc(r.Right - rad * 2, r.Y, rad * 2, rad * 2, 270, 90);
        p.AddArc(r.Right - rad * 2, r.Bottom - rad * 2, rad * 2, rad * 2, 0, 90);
        p.AddArc(r.X, r.Bottom - rad * 2, rad * 2, rad * 2, 90, 90);
        p.CloseFigure();
        return p;
    }

    public static Icon AppIcon()
    {
        try { return Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { return null; }
    }

    public static bool Confirmer(IWin32Window owner, string texte) =>
        MessageBox.Show(owner, texte, "Confirmation", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes;
    public static void Info(IWin32Window owner, string texte) => MessageBox.Show(owner, texte, "Gestion Commerciale", MessageBoxButtons.OK, MessageBoxIcon.Information);
    public static void Erreur(IWin32Window owner, string texte) => MessageBox.Show(owner, texte, "Gestion Commerciale", MessageBoxButtons.OK, MessageBoxIcon.Warning);

    public static decimal Dec(string s) => decimal.TryParse((s ?? "").Replace(" ", "").Replace(" ", "").Replace(" ", "").Replace('.', ','), NumberStyles.Any, new CultureInfo("fr-FR"), out var d) ? d : 0m;

    public static string AskSavePath(IWin32Window owner, string nom, string filtre)
    {
        using var d = new SaveFileDialog { FileName = nom, Filter = filtre, InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), OverwritePrompt = true };
        return d.ShowDialog(owner) == DialogResult.OK ? d.FileName : null;
    }

    public static void Ouvrir(string fichier)
    {
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(fichier) { UseShellExecute = true }); } catch { }
    }

    public static void ExporterCsv(IWin32Window owner, string nom, IEnumerable<string[]> lignes)
    {
        var f = AskSavePath(owner, nom + ".csv", "Fichier CSV (Excel)|*.csv");
        if (f == null) return;
        var sb = new System.Text.StringBuilder();
        foreach (var l in lignes) sb.AppendLine(string.Join(";", l.Select(v => { v ??= ""; return v.IndexOfAny(new[] { ';', '"', '\n' }) >= 0 ? "\"" + v.Replace("\"", "\"\"") + "\"" : v; })));
        File.WriteAllText(f, sb.ToString(), new System.Text.UTF8Encoding(true));
        Ouvrir(f);
    }

    public static void ExporterPdf(IWin32Window owner, string nom, Action<string> generer)
    {
        var f = AskSavePath(owner, nom + ".pdf", "Document PDF|*.pdf");
        if (f == null) return;
        try { Cursor.Current = Cursors.WaitCursor; generer(f); Ouvrir(f); }
        catch (Exception ex) { Erreur(owner, "Le PDF n'a pas pu être créé :\n" + ex.Message); }
        finally { Cursor.Current = Cursors.Default; }
    }
}

/// Fenêtre de saisie « fiche » construite champ par champ.
public class FicheForm : Form
{
    readonly TableLayoutPanel grid;
    readonly Dictionary<string, Control> ctl = new();
    public readonly FlowLayoutPanel Boutons;
    public readonly Button Ok;
    public Func<bool> Valider;
    int row;

    public FicheForm(string titre, int largeur = 560, int colonnes = 2)
    {
        Text = titre;
        Font = Theme.Police;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        AutoScaleMode = AutoScaleMode.Dpi;
        BackColor = Theme.Fond;
        Width = largeur;
        var head = new Label { Text = titre, Dock = DockStyle.Top, Height = 42, Font = Theme.Titre, ForeColor = Color.White, BackColor = Theme.Bleu, Padding = new Padding(14, 0, 0, 0), TextAlign = ContentAlignment.MiddleLeft };
        grid = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = colonnes * 2, Padding = new Padding(12, 12, 12, 6) };
        for (int i = 0; i < colonnes; i++)
        {
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / colonnes));
        }
        Boutons = new FlowLayoutPanel { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft, Height = 48, Padding = new Padding(8, 8, 8, 8), BackColor = Color.FromArgb(226, 231, 238) };
        Ok = new Button { Text = "&Enregistrer", Width = 110, Height = 30, BackColor = Theme.Bleu, ForeColor = Color.White, FlatStyle = FlatStyle.Flat };
        var annuler = new Button { Text = "Annuler", Width = 100, Height = 30, DialogResult = DialogResult.Cancel };
        Boutons.Controls.Add(Ok); Boutons.Controls.Add(annuler);
        AcceptButton = Ok; CancelButton = annuler;
        Ok.Click += (s, e) => { if (Valider == null || Valider()) { DialogResult = DialogResult.OK; Close(); } };
        Controls.Add(grid); Controls.Add(head); Controls.Add(Boutons);
        Load += (s, e) => { ClientSize = new Size(ClientSize.Width, head.Height + grid.Height + Boutons.Height + 8); };
    }

    public Button AjouterBouton(string texte, Action action)
    {
        var b = new Button { Text = texte, AutoSize = true, Height = 30 };
        b.Click += (s, e) => action();
        Boutons.Controls.Add(b);
        return b;
    }

    T Add<T>(string key, string label, T c, bool large) where T : Control
    {
        c.Dock = DockStyle.Fill;
        c.Margin = new Padding(3, 3, 12, 3);
        var l = new Label { Text = label, AutoSize = false, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, Margin = new Padding(3) };
        int cols = grid.ColumnCount;
        int col = row % (cols / 2) * 2;
        if (large && col != 0) { row += cols / 2 - col / 2; col = 0; }
        int r = row / (cols / 2);
        grid.Controls.Add(l, col, r);
        grid.Controls.Add(c, col + 1, r);
        if (large) { grid.SetColumnSpan(c, cols - 1); row += cols / 2; } else row++;
        ctl[key] = c;
        return c;
    }

    public TextBox Texte(string key, string label, string val, bool large = false) => Add(key, label, new TextBox { Text = val ?? "" }, large);
    public TextBox Memo(string key, string label, string val) { var t = Add(key, label, new TextBox { Text = val ?? "", Multiline = true, Height = 54, ScrollBars = ScrollBars.Vertical }, true); return t; }
    public TextBox Nombre(string key, string label, decimal val) => Add(key, label, new TextBox { Text = val.ToString("0.##", new CultureInfo("fr-FR")), TextAlign = HorizontalAlignment.Right }, false);
    public DateTimePicker Date(string key, string label, DateTime val) => Add(key, label, new DateTimePicker { Value = val, Format = DateTimePickerFormat.Custom, CustomFormat = "dd/MM/yyyy" }, false);
    public ComboBox Liste(string key, string label, IEnumerable<string> items, string val, bool libre = false)
    {
        var c = new ComboBox { DropDownStyle = libre ? ComboBoxStyle.DropDown : ComboBoxStyle.DropDownList };
        c.Items.AddRange(items.Cast<object>().ToArray());
        if (val != null && c.Items.Contains(val)) c.SelectedItem = val; else if (libre) c.Text = val ?? ""; else if (c.Items.Count > 0) c.SelectedIndex = 0;
        return Add(key, label, c, false);
    }
    public Label Info(string texte)
    {
        var l = new Label { Text = texte, AutoSize = true, ForeColor = Theme.Bleu, Font = Theme.Gras, Margin = new Padding(3, 8, 3, 3) };
        int cols = grid.ColumnCount;
        if (row % (cols / 2) != 0) row += cols / 2 - row % (cols / 2);
        grid.Controls.Add(l, 0, row / (cols / 2));
        grid.SetColumnSpan(l, cols);
        row += cols / 2;
        return l;
    }

    public string S(string k) => ctl[k] is ComboBox cb ? (cb.DropDownStyle == ComboBoxStyle.DropDownList ? cb.SelectedItem?.ToString() ?? "" : cb.Text) : ctl[k].Text.Trim();
    public decimal D(string k) => Theme.Dec(ctl[k].Text);
    public DateTime Dt(string k) => ((DateTimePicker)ctl[k]).Value.Date;
    public int Idx(string k) => ((ComboBox)ctl[k]).SelectedIndex;
    public Control C(string k) => ctl[k];
}
