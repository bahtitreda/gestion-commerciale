using MD = MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using MigraDoc.Rendering;

namespace GestionCommerciale;

public static class Pdf
{
    static readonly MD.Color Bleu = MD.Color.FromRgb(31, 78, 140);
    static readonly MD.Color Gris = MD.Color.FromRgb(235, 239, 245);

    static MD.Document NewDoc(out MD.Section sec)
    {
        var doc = new MD.Document();
        doc.Info.Title = "Gestion Commerciale";
        var st = doc.Styles["Normal"];
        st.Font.Name = "Arial";
        st.Font.Size = 9;
        sec = doc.AddSection();
        sec.PageSetup = doc.DefaultPageSetup.Clone();
        sec.PageSetup.PageFormat = MD.PageFormat.A4;
        sec.PageSetup.TopMargin = MD.Unit.FromCentimeter(1.5);
        sec.PageSetup.BottomMargin = MD.Unit.FromCentimeter(2.2);
        sec.PageSetup.LeftMargin = MD.Unit.FromCentimeter(1.6);
        sec.PageSetup.RightMargin = MD.Unit.FromCentimeter(1.6);
        var s = Data.Societe;
        var legal = string.Join(" - ", new[] { s.PiedPage, s.ICE != "" ? "ICE " + s.ICE : "", s.RC != "" ? "RC " + s.RC : "", s.IdFiscal != "" ? "IF " + s.IdFiscal : "", s.Patente != "" ? "Patente " + s.Patente : "", s.CNSS != "" ? "CNSS " + s.CNSS : "", s.RIB != "" ? "RIB " + s.RIB : "" }.Where(x => !string.IsNullOrWhiteSpace(x)));
        var f = sec.Footers.Primary.AddParagraph(legal);
        f.Format.Font.Size = 7; f.Format.Font.Color = MD.Colors.DimGray; f.Format.Alignment = MD.ParagraphAlignment.Center;
        var pg = sec.Footers.Primary.AddParagraph();
        pg.Format.Alignment = MD.ParagraphAlignment.Right; pg.Format.Font.Size = 7;
        pg.AddText("Page "); pg.AddPageField(); pg.AddText(" / "); pg.AddNumPagesField();
        return doc;
    }

    static void Entete(MD.Section sec, string titre, IEnumerable<string> infos, Tiers tiers)
    {
        var s = Data.Societe;
        var t = sec.AddTable();
        t.AddColumn(MD.Unit.FromCentimeter(9.4));
        t.AddColumn(MD.Unit.FromCentimeter(8.4));
        var r = t.AddRow();
        var p = r.Cells[0].AddParagraph(s.Nom);
        p.Format.Font.Size = 15; p.Format.Font.Bold = true; p.Format.Font.Color = Bleu;
        foreach (var x in new[] { s.Adresse, s.Ville, string.Join("  ", new[] { s.Tel, s.Email }.Where(v => !string.IsNullOrWhiteSpace(v))) }.Where(v => !string.IsNullOrWhiteSpace(v)))
            r.Cells[0].AddParagraph(x);
        var h = r.Cells[1].AddParagraph(titre.ToUpperInvariant());
        h.Format.Font.Size = 17; h.Format.Font.Bold = true; h.Format.Alignment = MD.ParagraphAlignment.Right; h.Format.Font.Color = Bleu;
        foreach (var x in infos) { var q = r.Cells[1].AddParagraph(x); q.Format.Alignment = MD.ParagraphAlignment.Right; }
        sec.AddParagraph().Format.SpaceAfter = MD.Unit.FromCentimeter(0.4);
        if (tiers != null)
        {
            var b = sec.AddTable();
            b.AddColumn(MD.Unit.FromCentimeter(9.8));
            b.AddColumn(MD.Unit.FromCentimeter(8));
            var br = b.AddRow();
            br.Cells[1].Borders.Width = 0.6; br.Cells[1].Borders.Color = MD.Colors.Gray;
            br.Cells[1].Format.LeftIndent = MD.Unit.FromMillimeter(2);
            var n = br.Cells[1].AddParagraph(tiers.Nom); n.Format.Font.Bold = true; n.Format.SpaceBefore = MD.Unit.FromMillimeter(2);
            foreach (var x in new[] { tiers.Adresse, tiers.Ville, tiers.ICE != "" ? "ICE : " + tiers.ICE : "", tiers.Tel }.Where(v => !string.IsNullOrWhiteSpace(v))) br.Cells[1].AddParagraph(x);
            br.Cells[1].AddParagraph().Format.SpaceAfter = MD.Unit.FromMillimeter(1);
            sec.AddParagraph().Format.SpaceAfter = MD.Unit.FromCentimeter(0.5);
        }
    }

    static Table Grille(MD.Section sec, (string titre, double cm, bool droite)[] cols)
    {
        var t = sec.AddTable();
        t.Borders.Bottom.Width = 0.4; t.Borders.Bottom.Color = MD.Colors.LightGray;
        t.TopPadding = MD.Unit.FromMillimeter(1.2); t.BottomPadding = MD.Unit.FromMillimeter(1.2);
        foreach (var c in cols) { var col = t.AddColumn(MD.Unit.FromCentimeter(c.cm)); col.Format.Alignment = c.droite ? MD.ParagraphAlignment.Right : MD.ParagraphAlignment.Left; }
        var h = t.AddRow();
        h.HeadingFormat = true; h.Shading.Color = Bleu; h.Format.Font.Color = MD.Colors.White; h.Format.Font.Bold = true;
        for (int i = 0; i < cols.Length; i++) h.Cells[i].AddParagraph(cols[i].titre);
        return t;
    }

    static void Rendre(MD.Document doc, string fichier)
    {
        var r = new PdfDocumentRenderer { Document = doc };
        r.RenderDocument();
        r.PdfDocument.Save(fichier);
    }

    public static void Piece(Piece p, string fichier)
    {
        var doc = NewDoc(out var sec);
        var infos = new List<string> { p.Brouillon ? "PROJET - non validé" : "N° " + p.Numero, "Date : " + p.Date.ToString("dd/MM/yyyy") };
        if (p.Echeance.HasValue && p.Info.Payable) infos.Add("Échéance : " + p.Echeance.Value.ToString("dd/MM/yyyy"));
        if (!string.IsNullOrWhiteSpace(p.Reference)) infos.Add("Réf. : " + p.Reference);
        if (p.Info.Payable && !string.IsNullOrWhiteSpace(p.ModePaiement)) infos.Add("Paiement : " + p.ModePaiement);
        var com = Data.CommercialById(p.CommercialId);
        if (p.Info.Vente && com != null) infos.Add("Commercial : " + com.Nom);
        var orig = Data.PieceById(p.OrigineId);
        if (p.Type == TypePiece.AV && orig != null) infos.Add("Sur facture " + orig.Numero);
        if (p.Type == TypePiece.AC && orig != null) infos.Add($"Sur {orig.Info.Nom.ToLowerInvariant()} {orig.Numero}");
        Entete(sec, p.Info.Nom + (p.Brouillon ? " (projet)" : ""), infos, Data.TiersById(p.TiersId));
        if (p.Brouillon)
        {
            var wm = sec.AddParagraph("DOCUMENT PROVISOIRE - SANS VALEUR FISCALE");
            wm.Format.Font.Bold = true; wm.Format.Font.Color = MD.Colors.Firebrick; wm.Format.Alignment = MD.ParagraphAlignment.Center; wm.Format.SpaceAfter = MD.Unit.FromCentimeter(0.3);
        }
        var t = Grille(sec, new[] { ("Réf.", 2.2, false), ("Désignation", 6.6, false), ("Qté", 1.4, true), ("PU HT", 2.3, true), ("Rem.", 1.3, true), ("TVA", 1.3, true), ("Total HT", 2.7, true) });
        int i = 0;
        foreach (var l in p.Lignes)
        {
            var r = t.AddRow();
            if (i++ % 2 == 1) r.Shading.Color = Gris;
            r.Cells[0].AddParagraph(Data.ArticleById(l.ArticleId)?.Ref ?? "");
            r.Cells[1].AddParagraph(l.Designation ?? "");
            r.Cells[2].AddParagraph(Gc.Q(l.Qte));
            r.Cells[3].AddParagraph(Gc.N2(l.PU));
            r.Cells[4].AddParagraph(l.Remise != 0 ? Gc.Q(l.Remise) + " %" : "");
            r.Cells[5].AddParagraph(Gc.Q(l.Tva) + " %");
            r.Cells[6].AddParagraph(Gc.N2(l.HT));
        }
        sec.AddParagraph().Format.SpaceAfter = MD.Unit.FromCentimeter(0.3);
        var tot = Gc.Tot(p);
        var tt = sec.AddTable();
        tt.AddColumn(MD.Unit.FromCentimeter(10.8));
        tt.AddColumn(MD.Unit.FromCentimeter(3.5));
        tt.AddColumn(MD.Unit.FromCentimeter(3.5)).Format.Alignment = MD.ParagraphAlignment.Right;
        void Tl(string a, decimal v, bool fort = false)
        {
            var r = tt.AddRow();
            r.TopPadding = MD.Unit.FromMillimeter(0.8); r.BottomPadding = MD.Unit.FromMillimeter(0.8);
            r.Cells[1].AddParagraph(a); r.Cells[2].AddParagraph(Gc.M(v));
            if (fort) { r.Format.Font.Bold = true; r.Format.Font.Size = 10.5; r.Cells[1].Shading.Color = Gris; r.Cells[2].Shading.Color = Gris; }
        }
        if (tot.Remise != 0) Tl("Remises", tot.Remise);
        if (p.FraisPort != 0) Tl("Frais de port HT", p.FraisPort);
        Tl("Total HT", tot.HT);
        foreach (var kv in tot.ParTaux) Tl("TVA " + Gc.Q(kv.Key) + " %", Gc.R2(kv.Value.Tva));
        Tl("Total TTC", tot.TTC, true);
        if (p.Info.Payable && Gc.Regle(p) > 0) { Tl("Déjà réglé", Gc.Regle(p)); Tl("Reste dû", Gc.Reste(p), true); }
        var w = sec.AddParagraph();
        w.Format.SpaceBefore = MD.Unit.FromCentimeter(0.6);
        w.AddText(Gc.Arrete(p) + " à la somme de : ");
        w.AddFormattedText(Gc.MontantEnLettres(tot.TTC) + " TTC.", MD.TextFormat.Bold);
        if (!string.IsNullOrWhiteSpace(p.Notes)) { var n = sec.AddParagraph(p.Notes); n.Format.SpaceBefore = MD.Unit.FromCentimeter(0.4); }
        if (!string.IsNullOrWhiteSpace(p.Empreinte))
        {
            var e = sec.AddParagraph("Empreinte d'intégrité (SHA-256) : " + p.Empreinte);
            e.Format.Font.Size = 6.5; e.Format.Font.Color = MD.Colors.Gray; e.Format.SpaceBefore = MD.Unit.FromCentimeter(0.6);
        }
        Rendre(doc, fichier);
    }

    public static void Releve(Tiers c, string fichier)
    {
        var doc = NewDoc(out var sec);
        Entete(sec, "Relevé de compte", new[] { "Au " + DateTime.Today.ToString("dd/MM/yyyy"), c.Client ? "Client" : "Fournisseur" }, c);
        var mv = new List<(DateTime D, string L, decimal Deb, decimal Cre)>();
        foreach (var p in Data.Pieces.Where(p => p.TiersId == c.Id && !p.Brouillon && (p.Info.Payable || p.Info.Avoir)))
            mv.Add((p.Date, p.Info.Nom + " " + p.Numero, p.Info.Avoir ? 0 : Gc.Tot(p).TTC, p.Info.Avoir ? Gc.Tot(p).TTC : 0));
        foreach (var r in Data.Reglements.Where(r => r.TiersId == c.Id))
            mv.Add((r.Date, "Règlement " + r.Mode + (string.IsNullOrWhiteSpace(r.Reference) ? "" : " " + r.Reference), 0, r.Montant));
        var t = Grille(sec, new[] { ("Date", 2.3, false), ("Libellé", 7.3, false), ("Débit", 2.7, true), ("Crédit", 2.7, true), ("Solde", 2.8, true) });
        decimal b = 0; int i = 0;
        foreach (var m in mv.OrderBy(x => x.D))
        {
            b += m.Deb - m.Cre;
            var r = t.AddRow(); if (i++ % 2 == 1) r.Shading.Color = Gris;
            r.Cells[0].AddParagraph(m.D.ToString("dd/MM/yyyy")); r.Cells[1].AddParagraph(m.L);
            r.Cells[2].AddParagraph(m.Deb != 0 ? Gc.N2(m.Deb) : ""); r.Cells[3].AddParagraph(m.Cre != 0 ? Gc.N2(m.Cre) : ""); r.Cells[4].AddParagraph(Gc.N2(b));
        }
        var s = sec.AddParagraph("Solde dû : " + Gc.M(b));
        s.Format.Alignment = MD.ParagraphAlignment.Right; s.Format.Font.Bold = true; s.Format.Font.Size = 11; s.Format.SpaceBefore = MD.Unit.FromCentimeter(0.5);
        Rendre(doc, fichier);
    }
}
