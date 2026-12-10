using System.Globalization;
using System.Reflection;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace GestionCommerciale;

/// Base SQLite locale + copie en mémoire des données.
public static class Data
{
    static readonly CultureInfo IC = CultureInfo.InvariantCulture;
    public static string Folder { get; private set; } = "";
    public static string DbPath => Path.Combine(Folder, "gestion.db");
    public static string DefaultFolder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Gestion Commerciale");
    static SqliteConnection cn;

    public static Societe Societe = new();
    public static List<Tiers> Tiers = new();
    public static List<Article> Articles = new();
    public static List<Piece> Pieces = new();
    public static List<Reglement> Reglements = new();
    public static List<MvtStock> Mvts = new();
    public static List<OpCaisse> Caisse = new();
    public static List<Abonnement> Abonnements = new();
    public static List<PrixArticle> Prix = new();
    public static List<Echange> Echanges = new();
    public static List<Commercial> Commerciaux = new();
    public static event Action Changed;
    public static void NotifyChanged() => Changed?.Invoke();

    public static IEnumerable<Tiers> Clients => Tiers.Where(t => t.Client && !t.Prospect);
    public static IEnumerable<Tiers> Prospects => Tiers.Where(t => t.Client && t.Prospect);
    public static IEnumerable<Tiers> ClientsEtProspects => Tiers.Where(t => t.Client);
    public static IEnumerable<Tiers> Fournisseurs => Tiers.Where(t => !t.Client);
    public static Tiers TiersById(string id) => Tiers.FirstOrDefault(t => t.Id == id);
    public static Article ArticleById(string id) => string.IsNullOrEmpty(id) ? null : Articles.FirstOrDefault(a => a.Id == id);
    public static Piece PieceById(string id) => string.IsNullOrEmpty(id) ? null : Pieces.FirstOrDefault(p => p.Id == id);

    static readonly (Type type, string table)[] Tables =
    {
        (typeof(Tiers), "tiers"), (typeof(Article), "articles"), (typeof(Piece), "pieces"), (typeof(Ligne), "lignes"),
        (typeof(Reglement), "reglements"), (typeof(MvtStock), "mvts"), (typeof(OpCaisse), "caisse"),
        (typeof(Abonnement), "abonnements"), (typeof(PrixArticle), "prix"), (typeof(Echange), "echanges"), (typeof(Commercial), "commerciaux")
    };
    static bool Simple(Type t) { t = Nullable.GetUnderlyingType(t) ?? t; return t == typeof(string) || t == typeof(decimal) || t == typeof(int) || t == typeof(bool) || t == typeof(DateTime) || t.IsEnum; }
    static PropertyInfo[] Props(Type t) => t.GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(p => p.CanWrite && p.CanRead && Simple(p.PropertyType)).ToArray();

    public static void Open(string folder)
    {
        Folder = folder;
        Directory.CreateDirectory(Folder);
        Directory.CreateDirectory(Path.Combine(Folder, "sauvegardes"));
        BackupDaily();
        cn?.Dispose();
        SqliteConnection.ClearAllPools();
        cn = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = DbPath, Pooling = false }.ToString());
        cn.Open();
        Exec("PRAGMA journal_mode=WAL; PRAGMA synchronous=NORMAL;");
        Exec("CREATE TABLE IF NOT EXISTS parametres (cle TEXT PRIMARY KEY, valeur TEXT)");
        Exec("CREATE TABLE IF NOT EXISTS compteurs (cle TEXT PRIMARY KEY, n INTEGER)");
        foreach (var (type, table) in Tables)
        {
            var cols = Props(type).Select(p => p.Name).ToList();
            var key = type == typeof(Ligne) ? ", PRIMARY KEY (PieceId, Ordre)" : "";
            Exec($"CREATE TABLE IF NOT EXISTS {table} ({string.Join(", ", cols.Select(c => c == "Id" ? "Id TEXT PRIMARY KEY" : c + " TEXT"))}{key})");
            var existing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using (var cmd = new SqliteCommand($"PRAGMA table_info({table})", cn))
            using (var r = cmd.ExecuteReader()) while (r.Read()) existing.Add(r.GetString(1));
            foreach (var c in cols.Where(c => !existing.Contains(c))) Exec($"ALTER TABLE {table} ADD COLUMN {c} TEXT");
        }
        Exec("CREATE INDEX IF NOT EXISTS ix_lignes ON lignes(PieceId)");
        LoadAll();
        var legacy = Path.Combine(Folder, "donnees.json");
        if (Pieces.Count == 0 && Tiers.Count == 0 && Articles.Count == 0 && File.Exists(legacy))
        {
            try { ImportJson(File.ReadAllText(legacy)); } catch { }
        }
    }

    public static void Close() { cn?.Dispose(); cn = null; SqliteConnection.ClearAllPools(); }

    static void BackupDaily()
    {
        try
        {
            if (!File.Exists(DbPath)) return;
            var b = Path.Combine(Folder, "sauvegardes", $"gestion-{DateTime.Today:yyyy-MM-dd}.db");
            if (!File.Exists(b)) File.Copy(DbPath, b);
            var all = Directory.GetFiles(Path.Combine(Folder, "sauvegardes"), "gestion-*.db").OrderBy(f => f).ToList();
            while (all.Count > 60) { File.Delete(all[0]); all.RemoveAt(0); }
        }
        catch { }
    }

    /// Copie cohérente de la base vers un fichier (sauvegarde manuelle).
    public static void BackupTo(string file)
    {
        if (File.Exists(file)) File.Delete(file);
        using var dst = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = file, Pooling = false }.ToString());
        dst.Open();
        cn.BackupDatabase(dst);
    }

    /// Restaure une sauvegarde .db (remplace la base courante).
    public static void RestoreFrom(string file)
    {
        var tmp = DbPath + ".restore";
        File.Copy(file, tmp, true);
        Close();
        foreach (var ext in new[] { "-wal", "-shm" }) if (File.Exists(DbPath + ext)) File.Delete(DbPath + ext);
        File.Copy(tmp, DbPath, true);
        File.Delete(tmp);
        Open(Folder);
        NotifyChanged();
    }

    static void Exec(string sql, SqliteTransaction tx = null)
    {
        using var cmd = new SqliteCommand(sql, cn, tx);
        cmd.ExecuteNonQuery();
    }

    static string ToDb(object v) => v switch
    {
        null => null,
        string s => s,
        decimal d => d.ToString(IC),
        int i => i.ToString(IC),
        bool b => b ? "1" : "0",
        DateTime dt => dt.ToString("yyyy-MM-dd", IC),
        Enum e => e.ToString(),
        _ => Convert.ToString(v, IC)
    };

    static object FromDb(string s, Type t)
    {
        var u = Nullable.GetUnderlyingType(t);
        if (s == null) return u != null ? null : t == typeof(string) ? "" : t.IsValueType ? Activator.CreateInstance(t) : null;
        t = u ?? t;
        if (t == typeof(string)) return s;
        if (t == typeof(decimal)) return decimal.TryParse(s, NumberStyles.Any, IC, out var d) ? d : 0m;
        if (t == typeof(int)) return int.TryParse(s, NumberStyles.Any, IC, out var i) ? i : 0;
        if (t == typeof(bool)) return s == "1" || s.Equals("true", StringComparison.OrdinalIgnoreCase);
        if (t == typeof(DateTime)) return DateTime.TryParseExact(s, "yyyy-MM-dd", IC, DateTimeStyles.None, out var dt) ? dt : (u != null ? null : DateTime.Today);
        if (t.IsEnum) return Enum.TryParse(t, s, out var e) ? e : Activator.CreateInstance(t);
        return Convert.ChangeType(s, t, IC);
    }

    static List<T> Load<T>(string table) where T : new()
    {
        var list = new List<T>();
        var props = Props(typeof(T)).ToDictionary(p => p.Name, StringComparer.OrdinalIgnoreCase);
        using var cmd = new SqliteCommand($"SELECT * FROM {table}", cn);
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            var o = new T();
            for (int i = 0; i < r.FieldCount; i++)
                if (props.TryGetValue(r.GetName(i), out var p))
                    p.SetValue(o, FromDb(r.IsDBNull(i) ? null : r.GetValue(i).ToString(), p.PropertyType));
            list.Add(o);
        }
        return list;
    }

    static void LoadAll()
    {
        Societe = new Societe();
        using (var cmd = new SqliteCommand("SELECT cle, valeur FROM parametres", cn))
        using (var r = cmd.ExecuteReader())
        {
            var props = Props(typeof(Societe)).ToDictionary(p => p.Name);
            while (r.Read())
                if (props.TryGetValue(r.GetString(0), out var p))
                    p.SetValue(Societe, FromDb(r.IsDBNull(1) ? null : r.GetString(1), p.PropertyType));
        }
        Tiers = Load<Tiers>("tiers");
        Articles = Load<Article>("articles");
        Pieces = Load<Piece>("pieces");
        var lignes = Load<Ligne>("lignes").GroupBy(l => l.PieceId).ToDictionary(g => g.Key, g => g.OrderBy(l => l.Ordre).ToList());
        foreach (var p in Pieces) p.Lignes = lignes.TryGetValue(p.Id, out var ls) ? ls : new List<Ligne>();
        Reglements = Load<Reglement>("reglements");
        Mvts = Load<MvtStock>("mvts");
        Caisse = Load<OpCaisse>("caisse");
        Abonnements = Load<Abonnement>("abonnements");
        Prix = Load<PrixArticle>("prix");
        Echanges = Load<Echange>("echanges");
        Commerciaux = Load<Commercial>("commerciaux");
    }

    static void Upsert(object o, string table, SqliteTransaction tx)
    {
        var props = Props(o.GetType());
        using var cmd = new SqliteCommand($"INSERT OR REPLACE INTO {table} ({string.Join(",", props.Select(p => p.Name))}) VALUES ({string.Join(",", props.Select(p => "$" + p.Name))})", cn, tx);
        foreach (var p in props) cmd.Parameters.AddWithValue("$" + p.Name, (object)ToDb(p.GetValue(o)) ?? DBNull.Value);
        cmd.ExecuteNonQuery();
    }

    static void DeleteRow(string table, string id, SqliteTransaction tx = null)
    {
        using var cmd = new SqliteCommand($"DELETE FROM {table} WHERE Id=$id", cn, tx);
        cmd.Parameters.AddWithValue("$id", id);
        cmd.ExecuteNonQuery();
    }

    static void Replace<T>(List<T> list, T o, Func<T, string> id)
    {
        var i = list.FindIndex(x => id(x) == id(o));
        if (i >= 0) list[i] = o; else list.Add(o);
    }

    public static void SaveSociete(Societe s, bool notify = true)
    {
        using var tx = cn.BeginTransaction();
        foreach (var p in Props(typeof(Societe)))
        {
            using var cmd = new SqliteCommand("INSERT OR REPLACE INTO parametres (cle, valeur) VALUES ($k, $v)", cn, tx);
            cmd.Parameters.AddWithValue("$k", p.Name);
            cmd.Parameters.AddWithValue("$v", (object)ToDb(p.GetValue(s)) ?? DBNull.Value);
            cmd.ExecuteNonQuery();
        }
        tx.Commit();
        Societe = s;
        if (notify) NotifyChanged();
    }

    public static void Save(Tiers t, bool notify = true) { using var tx = cn.BeginTransaction(); Upsert(t, "tiers", tx); tx.Commit(); Replace(Tiers, t, x => x.Id); if (notify) NotifyChanged(); }
    public static void Save(Article a, bool notify = true) { using var tx = cn.BeginTransaction(); Upsert(a, "articles", tx); tx.Commit(); Replace(Articles, a, x => x.Id); if (notify) NotifyChanged(); }
    public static void Save(Reglement r, bool notify = true) { using var tx = cn.BeginTransaction(); Upsert(r, "reglements", tx); tx.Commit(); Replace(Reglements, r, x => x.Id); if (notify) NotifyChanged(); }
    public static void Save(MvtStock m, bool notify = true) { using var tx = cn.BeginTransaction(); Upsert(m, "mvts", tx); tx.Commit(); Replace(Mvts, m, x => x.Id); if (notify) NotifyChanged(); }
    public static void Save(OpCaisse c, bool notify = true) { using var tx = cn.BeginTransaction(); Upsert(c, "caisse", tx); tx.Commit(); Replace(Caisse, c, x => x.Id); if (notify) NotifyChanged(); }
    public static void Save(Abonnement a, bool notify = true) { using var tx = cn.BeginTransaction(); Upsert(a, "abonnements", tx); tx.Commit(); Replace(Abonnements, a, x => x.Id); if (notify) NotifyChanged(); }
    public static void Save(PrixArticle a, bool notify = true) { using var tx = cn.BeginTransaction(); Upsert(a, "prix", tx); tx.Commit(); Replace(Prix, a, x => x.Id); if (notify) NotifyChanged(); }
    public static void Save(Echange a, bool notify = true) { using var tx = cn.BeginTransaction(); Upsert(a, "echanges", tx); tx.Commit(); Replace(Echanges, a, x => x.Id); if (notify) NotifyChanged(); }
    public static void Save(Commercial a, bool notify = true) { using var tx = cn.BeginTransaction(); Upsert(a, "commerciaux", tx); tx.Commit(); Replace(Commerciaux, a, x => x.Id); if (notify) NotifyChanged(); }
    public static void Delete(Commercial a) { DeleteRow("commerciaux", a.Id); Commerciaux.Remove(a); NotifyChanged(); }
    public static Commercial CommercialById(string id) => string.IsNullOrEmpty(id) ? null : Commerciaux.FirstOrDefault(c => c.Id == id);
    public static void Delete(Abonnement a) { DeleteRow("abonnements", a.Id); Abonnements.Remove(a); NotifyChanged(); }
    public static void Delete(PrixArticle a, bool notify = true) { DeleteRow("prix", a.Id); Prix.Remove(a); if (notify) NotifyChanged(); }
    public static void Delete(Echange a) { DeleteRow("echanges", a.Id); Echanges.Remove(a); NotifyChanged(); }
    public static void Save(Piece p, bool notify = true)
    {
        using var tx = cn.BeginTransaction();
        Upsert(p, "pieces", tx);
        using (var cmd = new SqliteCommand("DELETE FROM lignes WHERE PieceId=$id", cn, tx)) { cmd.Parameters.AddWithValue("$id", p.Id); cmd.ExecuteNonQuery(); }
        for (int i = 0; i < p.Lignes.Count; i++) { p.Lignes[i].PieceId = p.Id; p.Lignes[i].Ordre = i; Upsert(p.Lignes[i], "lignes", tx); }
        tx.Commit();
        Replace(Pieces, p, x => x.Id);
        if (notify) NotifyChanged();
    }

    public static void Delete(Tiers t) { DeleteRow("tiers", t.Id); Tiers.Remove(t); NotifyChanged(); }
    public static void Delete(Article a) { DeleteRow("articles", a.Id); Articles.Remove(a); NotifyChanged(); }
    public static void Delete(Reglement r) { DeleteRow("reglements", r.Id); Reglements.Remove(r); NotifyChanged(); }
    public static void Delete(MvtStock m) { DeleteRow("mvts", m.Id); Mvts.Remove(m); NotifyChanged(); }
    public static void Delete(OpCaisse c) { DeleteRow("caisse", c.Id); Caisse.Remove(c); NotifyChanged(); }
    public static void Delete(Piece p)
    {
        using var tx = cn.BeginTransaction();
        DeleteRow("pieces", p.Id, tx);
        using (var cmd = new SqliteCommand("DELETE FROM lignes WHERE PieceId=$id", cn, tx)) { cmd.Parameters.AddWithValue("$id", p.Id); cmd.ExecuteNonQuery(); }
        tx.Commit();
        Pieces.Remove(p);
        NotifyChanged();
    }

    /// Prochain numéro de pièce : FA-2026-0001
    public static string NextNumero(TypePiece t, DateTime date)
    {
        var key = t + date.Year.ToString(IC);
        using var tx = cn.BeginTransaction();
        long n;
        using (var cmd = new SqliteCommand("SELECT n FROM compteurs WHERE cle=$k", cn, tx)) { cmd.Parameters.AddWithValue("$k", key); n = (cmd.ExecuteScalar() as long?) ?? 0; }
        var used = Pieces.Where(p => p.Type == t && p.Date.Year == date.Year).Select(p => p.Numero).ToHashSet();
        string num;
        do { n++; num = $"{t}-{date.Year}-{n:0000}"; } while (used.Contains(num));
        using (var cmd = new SqliteCommand("INSERT OR REPLACE INTO compteurs (cle, n) VALUES ($k, $n)", cn, tx)) { cmd.Parameters.AddWithValue("$k", key); cmd.Parameters.AddWithValue("$n", n); cmd.ExecuteNonQuery(); }
        tx.Commit();
        return num;
    }

    /// Numéro provisoire d'une facture non encore validée : PROV-00001
    public static string NextBrouillon()
    {
        using var tx = cn.BeginTransaction();
        long n;
        using (var cmd = new SqliteCommand("SELECT n FROM compteurs WHERE cle='PROV'", cn, tx)) n = (cmd.ExecuteScalar() as long?) ?? 0;
        var used = Pieces.Select(p => p.Numero).Where(x => x.StartsWith("PROV-")).ToHashSet();
        string num;
        do { n++; num = $"PROV-{n:00000}"; } while (used.Contains(num));
        using (var cmd = new SqliteCommand("INSERT OR REPLACE INTO compteurs (cle, n) VALUES ('PROV', $n)", cn, tx)) { cmd.Parameters.AddWithValue("$n", n); cmd.ExecuteNonQuery(); }
        tx.Commit();
        return num;
    }

    public static void WipeAll()
    {
        using var tx = cn.BeginTransaction();
        foreach (var (_, table) in Tables) Exec($"DELETE FROM {table}", tx);
        Exec("DELETE FROM compteurs", tx);
        tx.Commit();
        LoadAll();
        NotifyChanged();
    }

    // ---------- import de la sauvegarde JSON (version web ou bureau 1.0) ----------
    static string S(JsonElement e, string k) => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(k, out var v) ? v.ValueKind switch { JsonValueKind.String => v.GetString(), JsonValueKind.Number => v.GetRawText(), JsonValueKind.True => "1", JsonValueKind.False => "0", _ => "" } : "";
    static decimal N(JsonElement e, string k) => decimal.TryParse(S(e, k).Replace(',', '.'), NumberStyles.Any, IC, out var d) ? d : 0m;
    static DateTime D(JsonElement e, string k) => DateTime.TryParseExact(S(e, k), "yyyy-MM-dd", IC, DateTimeStyles.None, out var d) ? d : DateTime.Today;
    static IEnumerable<JsonElement> Arr(JsonElement root, string k) => root.TryGetProperty(k, out var a) && a.ValueKind == JsonValueKind.Array ? a.EnumerateArray() : Enumerable.Empty<JsonElement>();

    public static int ImportJson(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var r = doc.RootElement;
        int n = 0;
        if (r.TryGetProperty("cfg", out var c) && c.ValueKind == JsonValueKind.Object)
        {
            var s = Societe;
            void Set(string k, Action<string> a) { var v = S(c, k); if (!string.IsNullOrEmpty(v)) a(v); }
            Set("name", v => s.Nom = v); Set("addr", v => s.Adresse = v); Set("city", v => s.Ville = v); Set("tel", v => s.Tel = v);
            Set("email", v => s.Email = v); Set("ice", v => s.ICE = v); Set("rc", v => s.RC = v); Set("ifi", v => s.IdFiscal = v);
            Set("pat", v => s.Patente = v); Set("cnss", v => s.CNSS = v); Set("rib", v => s.RIB = v); Set("curr", v => s.Devise = v);
            Set("tvas", v => s.TauxTva = v.Replace(',', ';')); Set("foot", v => s.PiedPage = v);
            if (S(c, "tva") != "") s.TvaDefaut = N(c, "tva");
            if (S(c, "delai") != "") s.Delai = (int)N(c, "delai");
            if (S(c, "cash0") != "") s.FondCaisse = N(c, "cash0");
            SaveSociete(s, false);
        }
        foreach (var (k, client) in new[] { ("clients", true), ("fournisseurs", false) })
            foreach (var e in Arr(r, k))
            {
                Save(new Tiers { Id = S(e, "id"), Client = client, Code = S(e, "code"), Nom = S(e, "name"), Contact = S(e, "contact"), Tel = S(e, "tel"), Email = S(e, "email"), Adresse = S(e, "addr"), Ville = S(e, "city"), ICE = S(e, "ice"), IdFiscal = S(e, "ifi"), Delai = (int)N(e, "delai"), Plafond = N(e, "plafond"), Remise = N(e, "remise"), Notes = S(e, "note") }, false); n++;
            }
        foreach (var e in Arr(r, "articles"))
        {
            var four = Fournisseurs.FirstOrDefault(f => f.Nom == S(e, "four"));
            Save(new Article { Id = S(e, "id"), Ref = S(e, "ref"), Designation = S(e, "des"), Nature = S(e, "type") == "Service" ? "Service" : "Produit", Famille = S(e, "fam"), Unite = S(e, "un"), CodeBarre = S(e, "cb"), PrixAchat = N(e, "pa"), PrixVente = N(e, "pv"), Tva = N(e, "tva"), StockInitial = N(e, "s0"), StockMin = N(e, "smin"), FournisseurId = four?.Id ?? "" }, false); n++;
        }
        foreach (var e in Arr(r, "docs"))
        {
            if (!Enum.TryParse<TypePiece>(S(e, "type"), out var t)) continue;
            var p = new Piece { Id = S(e, "id"), Type = t, Numero = S(e, "no"), Date = D(e, "date"), Echeance = S(e, "ech") == "" ? null : D(e, "ech"), TiersId = S(e, "pid"), Reference = S(e, "ref"), Notes = S(e, "note"), Etat = S(e, "st") == "" ? "Brouillon" : S(e, "st"), MvtStock = S(e, "stk") == "1", OrigineId = S(e, "orig") };
            if (e.TryGetProperty("lines", out var ls) && ls.ValueKind == JsonValueKind.Array)
                foreach (var l in ls.EnumerateArray())
                    p.Lignes.Add(new Ligne { ArticleId = S(l, "aid"), Designation = S(l, "des"), Qte = N(l, "q"), PU = N(l, "pu"), Remise = N(l, "r"), Tva = N(l, "tva") });
            Save(p, false); n++;
            var m = System.Text.RegularExpressions.Regex.Match(p.Numero, @"^([A-Z]{2})-(\d{4})-(\d+)$");
            if (m.Success)
            {
                using var cmd = new SqliteCommand("INSERT INTO compteurs (cle, n) VALUES ($k, $n) ON CONFLICT(cle) DO UPDATE SET n=MAX(n, $n)", cn);
                cmd.Parameters.AddWithValue("$k", m.Groups[1].Value + m.Groups[2].Value);
                cmd.Parameters.AddWithValue("$n", long.Parse(m.Groups[3].Value, IC));
                cmd.ExecuteNonQuery();
            }
        }
        foreach (var e in Arr(r, "regs"))
        {
            Save(new Reglement { Id = S(e, "id"), Date = D(e, "date"), Vente = S(e, "side") != "a", TiersId = S(e, "pid"), PieceId = S(e, "did"), Montant = N(e, "amt"), Mode = S(e, "mode"), Reference = S(e, "ref") }, false); n++;
        }
        foreach (var e in Arr(r, "mvts")) { Save(new MvtStock { Id = S(e, "id"), ArticleId = S(e, "aid"), Date = D(e, "date"), Qte = N(e, "q"), Motif = S(e, "lab") }, false); n++; }
        foreach (var e in Arr(r, "caisse")) { Save(new OpCaisse { Id = S(e, "id"), Date = D(e, "date"), Montant = N(e, "amt"), Libelle = S(e, "lab") }, false); n++; }
        NotifyChanged();
        return n;
    }
}
