namespace GestionCommerciale;

/// Auto-test lancé par « GestionCommerciale.exe --selftest fichier.txt » (utilisé à la compilation).
public static class SelfTest
{
    public static int Run(string log)
    {
        var lines = new List<string>();
        int fails = 0;
        void Check(string name, bool ok, string detail = "") { lines.Add((ok ? "OK   " : "FAIL ") + name + (detail != "" ? " : " + detail : "")); if (!ok) fails++; }
        var dir = Path.Combine(Path.GetTempPath(), "gc-selftest-" + Guid.NewGuid().ToString("N")[..8]);
        var outDir = Path.GetDirectoryName(Path.GetFullPath(log)) ?? ".";
        try
        {
            Data.Open(dir);
            Check("base ouverte", File.Exists(Data.DbPath));
            Gc.Demo();
            Check("démo : tiers", Data.Tiers.Count == 8, Data.Tiers.Count.ToString());
            Check("démo : articles", Data.Articles.Count == 10);
            Check("démo : factures", Data.Pieces.Count(p => p.Type == TypePiece.FA) > 20);
            var cl = Data.Clients.First();
            var art = Data.Articles.First(a => !a.EstService);
            var stock0 = Gc.Stock(art);
            var dv = Gc.Nouvelle(TypePiece.DV, cl.Id);
            dv.Lignes.Add(new Ligne { ArticleId = art.Id, Designation = art.Designation, Qte = 3, PU = 100, Remise = 10, Tva = 20 });
            dv.Lignes.Add(new Ligne { Designation = "Prestation", Qte = 1, PU = 50, Tva = 7 });
            dv.Numero = Data.NextNumero(dv.Type, dv.Date); Data.Save(dv);
            var t = Gc.Tot(dv);
            Check("totaux HT", t.HT == 320m, t.HT.ToString());
            Check("totaux TVA", t.TVA == 57.5m, t.TVA.ToString());
            Check("totaux TTC", t.TTC == 377.5m, t.TTC.ToString());
            var bl = Gc.Transformer(dv, TypePiece.BL);
            Check("BL mouvemente le stock", bl.MvtStock);
            bl.Numero = Data.NextNumero(bl.Type, bl.Date); Data.Save(bl);
            Check("stock après BL", Gc.Stock(art) == stock0 - 3, Gc.Stock(art).ToString());
            var fa = Gc.Transformer(bl, TypePiece.FA);
            Check("facture issue du BL ne re-mouvemente pas", !fa.MvtStock);
            fa.Numero = Data.NextNumero(fa.Type, fa.Date); Data.Save(fa);
            Check("stock inchangé après facture", Gc.Stock(art) == stock0 - 3);
            Check("devis transformé", Gc.Statut(dv).Texte.StartsWith("Transformé"), Gc.Statut(dv).Texte);
            Data.Save(new Reglement { Vente = true, TiersId = cl.Id, PieceId = fa.Id, Montant = 100, Mode = "Espèces" });
            Check("facture partielle", Gc.Statut(fa).Texte == "Partielle", Gc.Statut(fa).Texte);
            Data.Save(new Reglement { Vente = true, TiersId = cl.Id, PieceId = fa.Id, Montant = 277.5m, Mode = "Chèque" });
            Check("facture payée", Gc.Statut(fa).Texte == "Payée", Gc.Statut(fa).Texte);
            var av = Gc.Transformer(fa, TypePiece.AV);
            Check("avoir remet en stock", av.MvtStock);
            Check("lettres", Gc.Lettres(1980) == "mille neuf cent quatre-vingts", Gc.Lettres(1980));
            Check("lettres 2", Gc.Lettres(200000) == "deux cent mille", Gc.Lettres(200000));
            Check("montant en lettres", Gc.MontantEnLettres(14401.41m) == "Quatorze mille quatre cent un dirhams et quarante et un centimes", Gc.MontantEnLettres(14401.41m));
            var n1 = Data.NextNumero(TypePiece.DV, DateTime.Today); var n2 = Data.NextNumero(TypePiece.DV, DateTime.Today);
            Check("numérotation", n1 != n2 && n2.StartsWith("DV-" + DateTime.Today.Year), n1 + " / " + n2);
            var R = Gc.Etats(new DateTime(DateTime.Today.Year - 1, 1, 1), DateTime.Today);
            Check("états : CA", R.CA > 0, Gc.M(R.CA));
            Check("caisse", Gc.SoldeCaisse() != 0, Gc.M(Gc.SoldeCaisse()));
            // rechargement depuis la base
            var nbP = Data.Pieces.Count; var nbL = Data.Pieces.Sum(p => p.Lignes.Count);
            Data.Close(); Data.Open(dir);
            Check("persistance pièces", Data.Pieces.Count == nbP && Data.Pieces.Sum(p => p.Lignes.Count) == nbL, $"{Data.Pieces.Count}/{nbP}");
            Check("persistance société", Data.Societe.Nom == "Atlas Distribution SARL");
            fa = Data.PieceById(fa.Id);
            Check("persistance règlement", Gc.Statut(fa).Texte == "Payée");
            // PDF
            var pdf = Path.Combine(outDir, "selftest-facture.pdf");
            Pdf.Piece(Data.Pieces.First(p => p.Type == TypePiece.FA), pdf);
            Check("PDF facture", new FileInfo(pdf).Length > 2000, new FileInfo(pdf).Length + " octets");
            var rel = Path.Combine(outDir, "selftest-releve.pdf");
            Pdf.Releve(cl, rel);
            Check("PDF relevé", new FileInfo(rel).Length > 2000);
            // sauvegarde / import JSON
            var bk = Path.Combine(dir, "bk.db"); Data.BackupTo(bk);
            Check("sauvegarde", new FileInfo(bk).Length > 10000);
            var json = "{\"cfg\":{\"name\":\"Import\",\"curr\":\"MAD\"},\"clients\":[{\"id\":\"c1\",\"code\":\"C9\",\"name\":\"Client JSON\"}],\"articles\":[{\"id\":\"a1\",\"ref\":\"J1\",\"des\":\"Art JSON\",\"pv\":10,\"tva\":20,\"s0\":5}],\"docs\":[{\"id\":\"d1\",\"type\":\"FA\",\"no\":\"FA-2020-0042\",\"date\":\"2020-03-01\",\"pid\":\"c1\",\"stk\":true,\"lines\":[{\"aid\":\"a1\",\"des\":\"Art JSON\",\"q\":2,\"pu\":10,\"r\":0,\"tva\":20}]}],\"regs\":[],\"mvts\":[],\"caisse\":[]}";
            var n = Data.ImportJson(json);
            Check("import JSON", n == 3 && Gc.Stock(Data.ArticleById("a1")) == 3, n.ToString());
            Check("compteur après import", Data.NextNumero(TypePiece.FA, new DateTime(2020, 5, 1)) == "FA-2020-0043");
            // interface : construction des fenêtres et captures
            Application.EnableVisualStyles();
            try
            {
                using var main = new MainForm { WindowState = FormWindowState.Normal, Size = new Size(1366, 800), StartPosition = FormStartPosition.Manual, Location = new Point(0, 0) };
                main.Show(); Application.DoEvents();
                main.Ouvrir("bureau", () => new BureauForm(main)); Application.DoEvents();
                Shot(main, Path.Combine(outDir, "ecran-bureau.png"));
                main.Ouvrir("accueil", () => new DashboardForm(main)); Application.DoEvents();
                Shot(main, Path.Combine(outDir, "ecran-accueil.png"));
                using (var bf = new BureauForm(main) { FormBorderStyle = FormBorderStyle.None, StartPosition = FormStartPosition.Manual, Location = new Point(0, 0) })
                {
                    bf.Show(); bf.Size = new Size(1300, 800); bf.PerformLayout(); Application.DoEvents();
                    using var bmp = new Bitmap(1300, 800);
                    bf.DrawToBitmap(bmp, new Rectangle(0, 0, 1300, 800));
                    bmp.Save(Path.Combine(outDir, "ecran-bureau-grand.png"));
                    bf.Close();
                }
                main.Liste(Listes.Pieces(main, TypePiece.FA)); Application.DoEvents();
                Shot(main, Path.Combine(outDir, "ecran-factures.png"));
                foreach (var s in new[] { Listes.Tiers(main, true), Listes.Tiers(main, false), Listes.Articles(main), Listes.Reglements(main), Listes.Mouvements(main), Listes.Caisse(main, () => { }) }) main.Liste(s);
                foreach (var ty in Types.Ventes.Concat(Types.Achats)) main.Liste(Listes.Pieces(main, ty));
                main.Ouvrir("etats", () => new EtatsForm()); Application.DoEvents();
                Shot(main, Path.Combine(outDir, "ecran-etats.png"));
                Check("fenêtres", main.MdiChildren.Length >= 15, main.MdiChildren.Length.ToString());
                PieceForm.Capture(Data.Pieces.First(p => p.Type == TypePiece.FA && p.Lignes.Count >= 3), Path.Combine(outDir, "ecran-facture.png"));
                Check("éditeur de pièce", true);
                foreach (var f in main.MdiChildren) f.Close();
                main.Close();
            }
            catch (Exception ex) { Check("interface", false, ex.ToString()); }
        }
        catch (Exception ex) { Check("exception", false, ex.ToString()); }
        finally { try { Data.Close(); Directory.Delete(dir, true); } catch { } }
        lines.Add(fails == 0 ? "RESULTAT : tous les tests sont passés" : $"RESULTAT : {fails} échec(s)");
        File.WriteAllLines(log, lines);
        return fails == 0 ? 0 : 1;
    }

    static void Shot(Form f, string file)
    {
        try
        {
            using var bmp = new Bitmap(f.Width, f.Height);
            f.DrawToBitmap(bmp, new Rectangle(0, 0, f.Width, f.Height));
            bmp.Save(file);
        }
        catch { }
    }
}
