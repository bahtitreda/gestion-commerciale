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
function gc_upsert(PDO $pdo, int $uid, string $k, string $id, string $json): void {
    $sql = gc_mysql()
        ? 'INSERT INTO gc_rows (uid, coll, id, data, updated) VALUES (?, ?, ?, ?, NOW()) ON DUPLICATE KEY UPDATE data = VALUES(data), updated = NOW()'
        : "INSERT INTO gc_rows (uid, coll, id, data, updated) VALUES (?, ?, ?, ?, datetime('now')) ON CONFLICT(uid, coll, id) DO UPDATE SET data = excluded.data, updated = excluded.updated";
    $pdo->prepare($sql)->execute([$uid, $k, $id, $json]);
}
// Chaque compte a ses propres données (colonne uid) : un utilisateur ne voit jamais celles d'un autre.
function gc_schema(PDO $pdo): void {
    $my = gc_mysql();
    $e = $my ? ' ENGINE=InnoDB DEFAULT CHARSET=utf8mb4' : '';
    $ai = $my ? 'INT AUTO_INCREMENT PRIMARY KEY' : 'INTEGER PRIMARY KEY AUTOINCREMENT';
    $txt = $my ? 'MEDIUMTEXT' : 'TEXT';
    $pdo->exec("CREATE TABLE IF NOT EXISTS gc_users (id $ai, login VARCHAR(64) NOT NULL UNIQUE, hash VARCHAR(255) NOT NULL, admin TINYINT NOT NULL DEFAULT 0)$e");
    $pdo->exec("CREATE TABLE IF NOT EXISTS gc_rows (uid INT NOT NULL, coll VARCHAR(32) NOT NULL, id VARCHAR(64) NOT NULL, data $txt NOT NULL, updated DATETIME NOT NULL, PRIMARY KEY (uid, coll, id))$e");
    $pdo->exec("CREATE TABLE IF NOT EXISTS gc_counters (k VARCHAR(64) PRIMARY KEY, n BIGINT NOT NULL)$e");
    // ancienne version (données communes) : rattachées au premier compte
    try {
        $old = $pdo->query('SELECT coll, id, data, updated FROM gc_data')->fetchAll();
        $first = (int)$pdo->query('SELECT MIN(id) FROM gc_users')->fetchColumn();
        if ($old && $first && !(int)$pdo->query('SELECT COUNT(*) FROM gc_rows')->fetchColumn()) {
            $st = $pdo->prepare('INSERT INTO gc_rows (uid, coll, id, data, updated) VALUES (?, ?, ?, ?, ?)');
            foreach ($old as $r) $st->execute([$first, $r['coll'], $r['id'], $r['data'], $r['updated']]);
        }
    } catch (PDOException $x) { /* pas d'ancienne table */ }
    $pdo->exec(($my ? 'REPLACE' : 'INSERT OR REPLACE') . " INTO gc_counters (k, n) VALUES ('schema', 2)");
}
function gc_ready(PDO $pdo): void {
    try { if ((int)$pdo->query("SELECT n FROM gc_counters WHERE k = 'schema'")->fetchColumn() >= 2) return; } catch (PDOException $x) {}
    gc_schema($pdo);
}
