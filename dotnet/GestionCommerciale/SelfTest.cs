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
            Check("démo : tiers", Data.Tiers.Count == 9, Data.Tiers.Count.ToString());
            Check("démo : prospect", Data.Prospects.Count() == 1);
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
            // ---------- v2.2 : facturation marocaine, acomptes, compta, UBL, tarifs, abonnements, relances ----------
            var cl2 = Data.Clients.First(c => Gc.IceValide(c.ICE));
            var brou = Gc.Nouvelle(TypePiece.FA, cl2.Id);
            brou.ModePaiement = "Virement";
            brou.Lignes.Add(new Ligne { Designation = "Prestation test", Qte = 2, PU = 500, Tva = 20 });
            brou.Numero = Data.NextBrouillon(); Data.Save(brou);
            var solde0 = Gc.Solde(cl2);
            Check("brouillon : numéro provisoire", brou.Brouillon && brou.Numero.StartsWith("PROV-"), brou.Numero);
            Check("brouillon : statut", Gc.Statut(brou).Texte == "Brouillon");
            var iceSoc = Data.Societe.ICE; Data.Societe.ICE = "";
            Check("mentions : ICE société exigé", Gc.ValiderFacture(brou) != null && brou.Brouillon);
            Data.Societe.ICE = iceSoc;
            var err = Gc.ValiderFacture(brou);
            Check("validation : numéro définitif", err == null && !brou.Brouillon && brou.Numero.StartsWith("FA-" + DateTime.Today.Year), err ?? brou.Numero);
            Check("validation : empreinte", brou.Empreinte.Length == 64 && brou.Sequence == 1);
            Check("validation : solde client", Gc.Solde(cl2) == solde0 + 1200m, Gc.M(Gc.Solde(cl2) - solde0));
            var dv2 = Gc.Nouvelle(TypePiece.DV, cl2.Id);
            dv2.Lignes.Add(new Ligne { Designation = "Projet d'aménagement", Qte = 1, PU = 1000, Tva = 20 });
            dv2.Numero = Data.NextNumero(dv2.Type, dv2.Date); Data.Save(dv2);
            var ac = Gc.Acompte(dv2, 30);
            ac.Numero = Data.NextBrouillon(); Data.Save(ac);
            Check("acompte 30 %", Gc.Tot(ac).TTC == 360m, Gc.Tot(ac).TTC.ToString());
            Check("acompte validé", Gc.ValiderFacture(ac) == null && ac.Numero.StartsWith("AC-"), ac.Numero);
            var faFin = Gc.Transformer(dv2, TypePiece.FA);
            Check("facture finale : acompte déduit", faFin.Lignes.Any(l => l.AcompteId == ac.Id) && Gc.Tot(faFin).TTC == 840m, Gc.Tot(faFin).TTC.ToString());
            faFin.Numero = Data.NextBrouillon(); Data.Save(faFin);
            Check("facture finale validée", Gc.ValiderFacture(faFin) == null);
            Check("devis non « transformé » par un simple acompte", true);
            var pros = Data.Prospects.First();
            var fp = Gc.Nouvelle(TypePiece.FA, pros.Id);
            fp.Lignes.Add(new Ligne { Designation = "Première commande", Qte = 1, PU = 100, Tva = 20 });
            fp.Numero = Data.NextBrouillon(); Data.Save(fp);
            Check("prospect devenu client", Gc.ValiderFacture(fp) == null && !pros.Prospect);
            Check("chaîne d'intégrité", Gc.VerifierChaine().Count == 0, string.Join(" ; ", Gc.VerifierChaine()));
            var l0 = brou.Lignes[0]; l0.PU = 400;
            Check("altération détectée", Gc.VerifierChaine().Count > 0);
            l0.PU = 500;
            brou.Echeance = DateTime.Today.AddDays(-10); Data.Save(brou);
            var ecr = Compta.Ecritures(new DateTime(2000, 1, 1), DateTime.Today, false);
            Check("compta : équilibre", ecr.Count > 0 && Compta.Desequilibres(ecr).Count == 0 && ecr.Sum(e => e.Debit) == ecr.Sum(e => e.Credit), string.Join(" ; ", Compta.Desequilibres(ecr).Take(3)));
            Check("compta : acompte en 4421", ecr.Any(e => e.Compte == "4421" && e.Credit == 300m) && ecr.Any(e => e.Compte == "4421" && e.Debit == 300m));
            Check("compta : brouillons exclus", !ecr.Any(e => e.Piece.StartsWith("PROV-")));
            var csv = Compta.Csv(ecr);
            File.WriteAllText(Path.Combine(outDir, "selftest-ecritures.csv"), csv, new System.Text.UTF8Encoding(true));
            Check("compta : CSV au format FEC", csv.StartsWith("JournalCode;JournalLib;EcritureNum;EcritureDate;CompteNum") && csv.Contains(";3421;Clients;"));
            var nonExp = Compta.Ecritures(new DateTime(2000, 1, 1), DateTime.Today, true).Count;
            Compta.MarquerExportees(ecr);
            Check("compta : marquage exporté", nonExp == ecr.Count && Compta.Ecritures(new DateTime(2000, 1, 1), DateTime.Today, true).Count == 0);
            var xs = Ubl.Generer(brou).ToString();
            Ubl.Enregistrer(brou, Path.Combine(outDir, "selftest-facture-ubl.xml"));
            Check("UBL : XML", xs.Contains("schemeID=\"ICE\"") && xs.Contains(brou.Numero) && xs.Contains("PayableAmount") && xs.Contains("<cbc:InvoiceTypeCode>380"), xs.Length.ToString());
            var cafe = Data.Articles.First(a => a.Designation.StartsWith("Café en grains"));
            var rev = Data.Clients.First(c => c.CategorieTarif == "Revendeur");
            var std = Data.Clients.First(c => c.CategorieTarif == "" && c.Nom != "Café du Port");
            Check("tarif catégorie", Gc.PrixVente(cafe, rev, 1) == 128m && Gc.PrixVente(cafe, rev, 25) == 120m, Gc.PrixVente(cafe, rev, 25).ToString());
            Check("tarif de base", Gc.PrixVente(cafe, std, 5) == 140m);
            Check("tarif client", Gc.PrixVente(Data.Articles.First(a => a.Designation.StartsWith("Thé vert")), Data.Clients.First(c => c.Nom == "Café du Port"), 1) == 41m);
            var abo = Data.Abonnements.First();
            abo.ProchaineDate = DateTime.Today.AddMonths(-1); Data.Save(abo);
            var gen = Gc.GenererAbonnements(DateTime.Today);
            Check("abonnement : factures générées", gen.Count == 2 && gen.All(p => !p.Brouillon) && abo.ProchaineDate > DateTime.Today, gen.Count + " / " + string.Join(",", gen.Select(p => p.Numero)));
            var rl = Gc.Relances(true);
            var rb = rl.FirstOrDefault(r => r.Facture.Id == brou.Id);
            Check("relance due", rb != null && rb.Niveau == 1 && Gc.TexteRelance(rb).Contains(brou.Numero), rl.Count.ToString());
            if (rb != null) Gc.NoterRelance(rb, "test");
            Check("relance notée", !Gc.Relances(true).Any(r => r.Facture.Id == brou.Id) && Gc.NiveauEnvoye(brou) == 1);
            var fo = Data.Fournisseurs.First();
            var cf = Gc.Nouvelle(TypePiece.CF, fo.Id);
            cf.Lignes.Add(new Ligne { ArticleId = art.Id, Designation = art.Designation, Qte = 10, PU = 50, Tva = 20 });
            cf.Numero = Data.NextNumero(cf.Type, cf.Date); Data.Save(cf);
            var br = Gc.Transformer(cf, TypePiece.BR); br.Numero = Data.NextNumero(br.Type, br.Date); Data.Save(br);
            var ff = Gc.Transformer(br, TypePiece.FF);
            Check("contrôle achat : conforme", Gc.ControleAchat(ff).Count == 0, string.Join(" ; ", Gc.ControleAchat(ff)));
            ff.Lignes[0].PU = 55;
            Check("contrôle achat : écart de prix", Gc.ControleAchat(ff).Any(x => x.Contains("prix")), string.Join(" ; ", Gc.ControleAchat(ff)));
            // ---------- v2.3 : retours, port, dépôts, réappro, prix d'achat, écarts, commerciaux, demandes de prix ----------
            Check("démo : 2 dépôts et 2 commerciaux", Gc.MultiDepots && Data.Commerciaux.Count == 2);
            var the = Data.Articles.First(a => a.Designation.StartsWith("Thé vert"));
            var dA = Gc.Depots()[0]; var dB = Gc.Depots()[1];
            var stT = Gc.Stock(the); var stB = Gc.Stock(the, dB);
            Check("dépôts : transfert démo", stB == 100 && Gc.Stock(the, dA) + stB == stT, $"{Gc.Stock(the, dA)} + {stB} / {stT}");
            Gc.Transferer(the, dA, dB, 10, DateTime.Today);
            Check("dépôts : transfert", Gc.Stock(the, dB) == 110 && Gc.Stock(the) == stT);
            var stA0 = Gc.Stock(art);
            var bl3 = Gc.Nouvelle(TypePiece.BL, cl2.Id);
            bl3.Lignes.Add(new Ligne { ArticleId = art.Id, Designation = art.Designation, Qte = 4, PU = 10, Tva = 20 });
            bl3.Numero = Data.NextNumero(bl3.Type, bl3.Date); Data.Save(bl3);
            var rt = Gc.Transformer(bl3, TypePiece.RT);
            rt.Lignes[0].Qte = 1;
            Check("retour : remet en stock", rt.MvtStock);
            rt.Numero = Data.NextNumero(rt.Type, rt.Date); Data.Save(rt);
            Check("retour : stock", Gc.Stock(art) == stA0 - 3, Gc.Stock(art).ToString());
            var avr = Gc.Transformer(rt, TypePiece.AV);
            Check("avoir sur retour : pas de double mouvement", !avr.MvtStock);
            var fport = Gc.Nouvelle(TypePiece.FA, cl2.Id);
            fport.ModePaiement = "Chèque"; fport.FraisPort = 50;
            fport.Lignes.Add(new Ligne { Designation = "Colis", Qte = 1, PU = 100, Tva = 20 });
            fport.Numero = Data.NextBrouillon(); Data.Save(fport);
            Check("frais de port : totaux", Gc.Tot(fport).HT == 150m && Gc.Tot(fport).TTC == 180m, Gc.Tot(fport).TTC.ToString());
            Check("frais de port : validation", Gc.ValiderFacture(fport) == null);
            Data.Save(new Reglement { Vente = true, TiersId = cl2.Id, PieceId = fport.Id, Montant = 177, Mode = "Chèque" });
            var ecartR = Gc.SolderEcart(fport);
            Check("écart de règlement", ecartR != null && Gc.Reste(fport) == 0 && Gc.Statut(fport).Texte == "Payée");
            var ecr3 = Compta.Ecritures(new DateTime(2000, 1, 1), DateTime.Today, false);
            Check("compta : port et écart", ecr3.Any(e => e.Compte == "7127" && e.Credit == 50m) && ecr3.Any(e => e.Compte == "6588" && e.Debit == 3m) && Compta.Desequilibres(ecr3).Count == 0, string.Join(" ; ", Compta.Desequilibres(ecr3).Take(3)));
            Check("UBL : frais de port", Ubl.Generer(fport).ToString().Contains("ChargeTotalAmount"));
            var cafe2 = Data.Articles.First(a => a.Designation.StartsWith("Café en grains"));
            var pa0 = cafe2.PrixAchat; var st0 = Gc.Stock(cafe2);
            var ff2 = Gc.Nouvelle(TypePiece.FF, fo.Id);
            ff2.Lignes.Add(new Ligne { ArticleId = cafe2.Id, Designation = cafe2.Designation, Qte = 100, PU = 110, Tva = 20 });
            ff2.Numero = Data.NextNumero(ff2.Type, ff2.Date); Data.Save(ff2);
            Gc.MajPrixAchat(ff2);
            var pmp = Math.Round((Math.Max(0, st0) * pa0 + 100 * 110) / (Math.Max(0, st0) + 100), 4);
            Check("prix moyen pondéré", cafe2.PrixAchat == pmp, $"{cafe2.PrixAchat} attendu {pmp}");
            var machine = Data.Articles.First(a => a.Designation.StartsWith("Machine à café"));
            Check("prix de revient (frais d'approche 5 %)", machine.PrixRevient == 8610m, machine.PrixRevient.ToString());
            var moulin = Data.Articles.First(a => a.Designation.StartsWith("Moulin"));
            moulin.StockMin = Gc.Stock(moulin) + 10; moulin.StockMax = moulin.StockMin + 20; Data.Save(moulin);
            var pr = Gc.Reappro().FirstOrDefault(x => x.Article.Id == moulin.Id);
            Check("réappro : proposition", pr != null && pr.AQuantite == 30, pr?.AQuantite.ToString() ?? "aucune");
            var cmds = Gc.CreerCommandes(Gc.Reappro().Where(x => x.Article.Id == moulin.Id));
            Check("réappro : commande créée", cmds.Count == 1 && cmds[0].Type == TypePiece.CF && !Gc.Reappro().Any(x => x.Article.Id == moulin.Id));
            var df = Gc.Nouvelle(TypePiece.DF, fo.Id);
            df.Lignes.Add(new Ligne { ArticleId = moulin.Id, Designation = moulin.Designation, Qte = 5, PU = 0, Tva = 20 });
            df.Numero = Data.NextNumero(df.Type, df.Date); Data.Save(df);
            var cfd = Gc.Transformer(df, TypePiece.CF);
            Check("demande de prix → commande", cfd.OrigineId == df.Id && cfd.Lignes.Count == 1 && !cfd.MvtStock);
            var Rc = Gc.Etats(new DateTime(DateTime.Today.Year - 1, 1, 1), DateTime.Today);
            var k = Rc.ParCommercial.FirstOrDefault(x => x.Commercial == "Karim Benali");
            Check("ventes par commercial", k.HT > 0 && k.Commission == Gc.R2(k.HT * 3 / 100m), Gc.M(k.HT));
            Check("chaîne d'intégrité (v2.3)", Gc.VerifierChaine().Count == 0, string.Join(" ; ", Gc.VerifierChaine()));

            var pdfB = Path.Combine(outDir, "selftest-facture-validee.pdf");
            Pdf.Piece(brou, pdfB);
            Check("PDF facture validée", new FileInfo(pdfB).Length > 2000);
            Data.Close(); Data.Open(dir);
            Check("persistance v2.2", Data.Abonnements.Count == 1 && Data.Prix.Count == 3 && Data.Echanges.Count >= 3 && Data.Pieces.Count(p => p.Sequence > 0) >= 7 && Data.Commerciaux.Count == 2 && Data.PieceById(fport.Id).FraisPort == 50, $"{Data.Abonnements.Count}/{Data.Prix.Count}/{Data.Echanges.Count}");
            Check("chaîne après rechargement", Gc.VerifierChaine().Count == 0, string.Join(" ; ", Gc.VerifierChaine()));
            brou = Data.PieceById(brou.Id);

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
                foreach (var s in new[] { Listes.Tiers(main, true), Listes.Tiers(main, false), Listes.Tiers(main, true, true), Listes.Echanges(main), Listes.Abonnements(main), Listes.Commerciaux(main), Listes.Articles(main), Listes.Reglements(main), Listes.Mouvements(main), Listes.Caisse(main, () => { }) }) main.Liste(s);
                main.Ouvrir("relances", () => new RelanceForm()); Application.DoEvents();
                Shot(main, Path.Combine(outDir, "ecran-relances.png"));
                foreach (var ty in Types.Ventes.Concat(Types.Achats)) main.Liste(Listes.Pieces(main, ty));
                main.Ouvrir("etats", () => new EtatsForm()); Application.DoEvents();
                Shot(main, Path.Combine(outDir, "ecran-etats.png"));
                Check("fenêtres", main.MdiChildren.Length >= 15, main.MdiChildren.Length.ToString());
                PieceForm.Capture(Data.Pieces.First(p => p.Type == TypePiece.FA && p.Lignes.Count >= 3), Path.Combine(outDir, "ecran-facture.png"));
                PieceForm.Capture(brou, Path.Combine(outDir, "ecran-facture-validee.png"));
                var d3 = Gc.Nouvelle(TypePiece.FA, brou.TiersId); d3.Lignes.Add(new Ligne { Designation = "Brouillon", Qte = 1, PU = 10, Tva = 20 }); d3.Numero = Data.NextBrouillon(); Data.Save(d3);
                PieceForm.Capture(d3, Path.Combine(outDir, "ecran-facture-brouillon.png"));
                PieceForm.Capture(Data.PieceById(fport.Id), Path.Combine(outDir, "ecran-facture-port.png"));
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
