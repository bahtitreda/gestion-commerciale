<?php
// Connexion et requêtes compatibles MySQL / MariaDB (hébergement) et SQLite (tests).
declare(strict_types=1);
function gc_db(): PDO {
    static $pdo = null;
    if ($pdo) return $pdo;
    $pdo = new PDO(GC_DSN, defined('GC_USER') ? GC_USER : null, defined('GC_PASS') ? GC_PASS : null,
        [PDO::ATTR_ERRMODE => PDO::ERRMODE_EXCEPTION, PDO::ATTR_DEFAULT_FETCH_MODE => PDO::FETCH_ASSOC]);
    if (gc_mysql()) $pdo->exec("SET NAMES utf8mb4");
    return $pdo;
}
function gc_mysql(): bool { return str_starts_with(GC_DSN, 'mysql:'); }
function gc_lock(): string { return gc_mysql() ? ' FOR UPDATE' : ''; }
function gc_upsert(PDO $pdo, int $sid, string $k, string $id, string $json): void {
    $sql = gc_mysql()
        ? 'INSERT INTO gc_srows (sid, coll, id, data, updated) VALUES (?, ?, ?, ?, NOW()) ON DUPLICATE KEY UPDATE data = VALUES(data), updated = NOW()'
        : "INSERT INTO gc_srows (sid, coll, id, data, updated) VALUES (?, ?, ?, ?, datetime('now')) ON CONFLICT(sid, coll, id) DO UPDATE SET data = excluded.data, updated = excluded.updated";
    $pdo->prepare($sql)->execute([$sid, $k, $id, $json]);
}
function gc_now(): string { return gc_mysql() ? 'NOW()' : "datetime('now')"; }
// Crée une société pour un compte, renvoie son numéro.
function gc_soc_new(PDO $pdo, int $uid, string $nom): int {
    $pdo->prepare('INSERT INTO gc_societes (uid, nom, created) VALUES (?, ?, ' . gc_now() . ')')->execute([$uid, $nom]);
    return (int)$pdo->lastInsertId();
}
// Un compte a toujours au moins une société.
function gc_soc_ensure(PDO $pdo, int $uid): void {
    $st = $pdo->prepare('SELECT COUNT(*) FROM gc_societes WHERE uid = ?'); $st->execute([$uid]);
    if (!(int)$st->fetchColumn()) gc_soc_new($pdo, $uid, 'Mon entreprise');
}
/* Multi-société : un compte (gc_users) possède plusieurs sociétés (gc_societes) ;
   chaque société a ses propres données, sa numérotation et ses paramètres (gc_srows, colonne sid).
   La table gc_rows (une seule société par compte, version précédente) est conservée telle quelle
   comme copie de sécurité : son contenu est recopié dans la première société de chaque compte. */
function gc_schema(PDO $pdo): void {
    $my = gc_mysql();
    $e = $my ? ' ENGINE=InnoDB DEFAULT CHARSET=utf8mb4' : '';
    $ai = $my ? 'INT AUTO_INCREMENT PRIMARY KEY' : 'INTEGER PRIMARY KEY AUTOINCREMENT';
    $txt = $my ? 'MEDIUMTEXT' : 'TEXT';
    $pdo->exec("CREATE TABLE IF NOT EXISTS gc_users (id $ai, login VARCHAR(64) NOT NULL UNIQUE, hash VARCHAR(255) NOT NULL, admin TINYINT NOT NULL DEFAULT 0)$e");
    $pdo->exec("CREATE TABLE IF NOT EXISTS gc_rows (uid INT NOT NULL, coll VARCHAR(32) NOT NULL, id VARCHAR(64) NOT NULL, data $txt NOT NULL, updated DATETIME NOT NULL, PRIMARY KEY (uid, coll, id))$e");
    $pdo->exec("CREATE TABLE IF NOT EXISTS gc_counters (k VARCHAR(64) PRIMARY KEY, n BIGINT NOT NULL)$e");
    $pdo->exec("CREATE TABLE IF NOT EXISTS gc_societes (id $ai, uid INT NOT NULL, nom VARCHAR(120) NOT NULL, created DATETIME NOT NULL)$e");
    $pdo->exec("CREATE TABLE IF NOT EXISTS gc_srows (sid INT NOT NULL, coll VARCHAR(32) NOT NULL, id VARCHAR(64) NOT NULL, data $txt NOT NULL, updated DATETIME NOT NULL, PRIMARY KEY (sid, coll, id))$e");
    if ($my) { if ((int)$pdo->query("SELECT GET_LOCK('gescom_schema', 30)")->fetchColumn() !== 1) throw new RuntimeException('Mise à jour en cours, réessayez'); }
    try {
        try { if ((int)$pdo->query("SELECT n FROM gc_counters WHERE k = 'schema'")->fetchColumn() >= 3) return; } catch (PDOException $x) {}
        // très ancienne version (données communes) : rattachées au premier compte
        try {
            $old = $pdo->query('SELECT coll, id, data, updated FROM gc_data')->fetchAll();
            $first = (int)$pdo->query('SELECT MIN(id) FROM gc_users')->fetchColumn();
            if ($old && $first && !(int)$pdo->query('SELECT COUNT(*) FROM gc_rows')->fetchColumn()) {
                $st = $pdo->prepare('INSERT INTO gc_rows (uid, coll, id, data, updated) VALUES (?, ?, ?, ?, ?)');
                foreach ($old as $r) $st->execute([$first, $r['coll'], $r['id'], $r['data'], $r['updated']]);
            }
        } catch (PDOException $x) { /* pas d'ancienne table */ }
        // version 2 -> 3 : les données de chaque compte deviennent sa première société
        $pdo->beginTransaction();
        $users = $pdo->query('SELECT id FROM gc_users WHERE id NOT IN (SELECT uid FROM gc_societes)')->fetchAll(PDO::FETCH_COLUMN);
        $cfg = $pdo->prepare("SELECT data FROM gc_rows WHERE uid = ? AND coll = 'cfg' AND id = 'main'");
        $cp = $pdo->prepare('INSERT INTO gc_srows (sid, coll, id, data, updated) SELECT ?, coll, id, data, updated FROM gc_rows WHERE uid = ?');
        $rv = $pdo->prepare('SELECT n FROM gc_counters WHERE k = ?');
        $set = $pdo->prepare(($my ? 'REPLACE' : 'INSERT OR REPLACE') . ' INTO gc_counters (k, n) VALUES (?, ?)');
        foreach ($users as $u) {
            $u = (int)$u;
            $cfg->execute([$u]); $c = json_decode((string)$cfg->fetchColumn(), true);
            $nom = trim((string)(is_array($c) ? ($c['name'] ?? '') : '')) ?: 'Mon entreprise';
            $sid = gc_soc_new($pdo, $u, mb_substr($nom, 0, 120));
            $cp->execute([$sid, $u]);
            $rv->execute(['rev:' . $u]); $set->execute(['rev:s' . $sid, (int)$rv->fetchColumn() + 1]);
        }
        $pdo->exec(($my ? 'REPLACE' : 'INSERT OR REPLACE') . " INTO gc_counters (k, n) VALUES ('schema', 3)");
        $pdo->commit();
    } finally {
        if ($pdo->inTransaction()) $pdo->rollBack();
        if ($my) $pdo->query("SELECT RELEASE_LOCK('gescom_schema')");
    }
}
function gc_ready(PDO $pdo): void {
    try { if ((int)$pdo->query("SELECT n FROM gc_counters WHERE k = 'schema'")->fetchColumn() >= 3) return; } catch (PDOException $x) {}
    gc_schema($pdo);
}
