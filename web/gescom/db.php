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
function gc_upsert(PDO $pdo, string $k, string $id, string $json): void {
    $sql = gc_mysql()
        ? 'INSERT INTO gc_data (coll, id, data, updated) VALUES (?, ?, ?, NOW()) ON DUPLICATE KEY UPDATE data = VALUES(data), updated = NOW()'
        : "INSERT INTO gc_data (coll, id, data, updated) VALUES (?, ?, ?, datetime('now')) ON CONFLICT(coll, id) DO UPDATE SET data = excluded.data, updated = excluded.updated";
    $pdo->prepare($sql)->execute([$k, $id, $json]);
}
function gc_schema(PDO $pdo): void {
    if (gc_mysql()) {
        $pdo->exec('CREATE TABLE IF NOT EXISTS gc_data (coll VARCHAR(32) NOT NULL, id VARCHAR(64) NOT NULL, data MEDIUMTEXT NOT NULL, updated DATETIME NOT NULL, PRIMARY KEY (coll, id)) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4');
        $pdo->exec('CREATE TABLE IF NOT EXISTS gc_users (id INT AUTO_INCREMENT PRIMARY KEY, login VARCHAR(64) NOT NULL UNIQUE, hash VARCHAR(255) NOT NULL, admin TINYINT NOT NULL DEFAULT 0) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4');
        $pdo->exec('CREATE TABLE IF NOT EXISTS gc_counters (k VARCHAR(64) PRIMARY KEY, n BIGINT NOT NULL) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4');
        $pdo->exec("INSERT IGNORE INTO gc_counters (k, n) VALUES ('rev', 0)");
    } else {
        $pdo->exec('CREATE TABLE IF NOT EXISTS gc_data (coll TEXT NOT NULL, id TEXT NOT NULL, data TEXT NOT NULL, updated TEXT NOT NULL, PRIMARY KEY (coll, id))');
        $pdo->exec('CREATE TABLE IF NOT EXISTS gc_users (id INTEGER PRIMARY KEY AUTOINCREMENT, login TEXT NOT NULL UNIQUE, hash TEXT NOT NULL, admin INTEGER NOT NULL DEFAULT 0)');
        $pdo->exec('CREATE TABLE IF NOT EXISTS gc_counters (k TEXT PRIMARY KEY, n INTEGER NOT NULL)');
        $pdo->exec("INSERT OR IGNORE INTO gc_counters (k, n) VALUES ('rev', 0)");
    }
}
