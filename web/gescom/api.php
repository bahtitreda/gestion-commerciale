<?php
// Gestion Commerciale - API serveur (PHP + MySQL). Toutes les données passent par ce fichier.
declare(strict_types=1);
header('Content-Type: application/json; charset=utf-8');
header('X-Content-Type-Options: nosniff');
header('Cache-Control: no-store');

if (!is_file(__DIR__ . '/config.php')) { http_response_code(503); echo json_encode(['err' => 'install']); exit; }
require __DIR__ . '/config.php';
require __DIR__ . '/db.php';

session_name('gescom');
session_set_cookie_params(['lifetime' => 0, 'path' => dirname($_SERVER['SCRIPT_NAME']) ?: '/', 'httponly' => true, 'samesite' => 'Strict', 'secure' => !empty($_SERVER['HTTPS']) && $_SERVER['HTTPS'] !== 'off']);
session_start();

function out($d, int $code = 200): never { http_response_code($code); echo json_encode($d, JSON_UNESCAPED_UNICODE); exit; }
function body(): array { $j = json_decode(file_get_contents('php://input') ?: '{}', true); return is_array($j) ? $j : []; }

$a = $_GET['a'] ?? '';
if ($_SERVER['REQUEST_METHOD'] === 'POST' && ($_SERVER['HTTP_X_GC'] ?? '') !== '1') out(['err' => 'Requête refusée'], 403);
$pdo = gc_db();
gc_ready($pdo);
$KEYS = ['cfg','clients','fournisseurs','articles','docs','regs','mvts','caisse','abos','prix','echanges','commerciaux'];

function connecter(array $u): never {
    session_regenerate_id(true);
    $_SESSION['uid'] = (int)$u['id']; $_SESSION['login'] = $u['login'];
    out(['login' => $u['login'], 'admin' => 1]);
}
if ($a === 'login') {
    $b = body();
    $st = $pdo->prepare('SELECT id, login, hash FROM gc_users WHERE login = ?');
    $st->execute([trim((string)($b['login'] ?? ''))]);
    $u = $st->fetch();
    if (!$u || !password_verify((string)($b['pass'] ?? ''), $u['hash'])) { usleep(800000); out(['err' => 'Identifiant ou mot de passe incorrect'], 401); }
    connecter($u);
}
if ($a === 'register') {   // création libre d'un compte : chaque compte a ses propres données
    $b = body();
    $login = trim((string)($b['login'] ?? '')); $pass = (string)($b['pass'] ?? '');
    if (!preg_match('/^[\p{L}0-9._@-]{3,64}$/u', $login)) out(['err' => 'Identifiant : 3 à 64 caractères (lettres, chiffres, . _ @ -), sans espace'], 400);
    if (strlen($pass) < 8) out(['err' => 'Mot de passe : 8 caractères minimum'], 400);
    if (!empty($b['site'])) out(['err' => 'Requête refusée'], 400);      // champ piège anti-robots
    usleep(400000);
    try { $pdo->prepare('INSERT INTO gc_users (login, hash, admin) VALUES (?, ?, 1)')->execute([$login, password_hash($pass, PASSWORD_DEFAULT)]); }
    catch (PDOException $e) { out(['err' => 'Cet identifiant est déjà pris'], 400); }
    connecter(['id' => (int)$pdo->lastInsertId(), 'login' => $login]);
}
if ($a === 'logout') { $_SESSION = []; session_destroy(); out(['ok' => 1]); }
if (empty($_SESSION['uid'])) out(['err' => 'auth'], 401);
$uid = (int)$_SESSION['uid'];
session_write_close();   // pas de verrou de session pendant les requêtes suivantes

function rev(PDO $pdo, int $uid): int { $st = $pdo->prepare('SELECT n FROM gc_counters WHERE k = ?'); $st->execute(['rev:' . $uid]); return (int)$st->fetchColumn(); }
function bump(PDO $pdo, int $uid): int {
    $k = 'rev:' . $uid;
    $pdo->prepare(gc_mysql() ? 'INSERT INTO gc_counters (k, n) VALUES (?, 1) ON DUPLICATE KEY UPDATE n = n + 1' : 'INSERT INTO gc_counters (k, n) VALUES (?, 1) ON CONFLICT(k) DO UPDATE SET n = n + 1')->execute([$k]);
    return rev($pdo, $uid);
}

switch ($a) {
    case 'me': out(['id' => $uid, 'login' => $_SESSION['login'], 'admin' => 1]);
    case 'rev': out(['rev' => rev($pdo, $uid)]);
    case 'load':
        $r = array_fill_keys($KEYS, []);
        $st = $pdo->prepare('SELECT coll, data FROM gc_rows WHERE uid = ?'); $st->execute([$uid]);
        foreach ($st as $row) {
            if (!isset($r[$row['coll']])) continue;
            $o = json_decode($row['data'], true);
            if (is_array($o)) $r[$row['coll']][] = $o;
        }
        out(['data' => $r, 'rev' => rev($pdo, $uid), 'login' => $_SESSION['login'], 'admin' => 1]);
    case 'put':
        $b = body(); $k = (string)($b['k'] ?? ''); $o = $b['o'] ?? null;
        if (!in_array($k, $KEYS, true) || !is_array($o) || empty($o['id']) || strlen((string)$o['id']) > 64) out(['err' => 'Données invalides'], 400);
        $pdo->beginTransaction();
        $ret = [];
        // numérotation : deux postes du même compte ne peuvent pas obtenir le même numéro
        if ($k === 'docs' && preg_match('/^([A-Z]{2})-(\d{4})-(\d+)$/', (string)($o['no'] ?? ''), $m)) {
            $st = $pdo->prepare('SELECT id, data FROM gc_rows WHERE uid = ? AND coll = ?' . gc_lock());
            $st->execute([$uid, 'docs']);
            $max = 0; $dup = false;
            foreach ($st as $row) {
                if ($row['id'] === $o['id']) continue;
                $d = json_decode($row['data'], true);
                $no = (string)($d['no'] ?? '');
                if ($no === $o['no']) $dup = true;
                if (str_starts_with($no, $m[1] . '-' . $m[2] . '-')) $max = max($max, (int)substr($no, 8));
            }
            if ($dup) { $o['no'] = sprintf('%s-%s-%04d', $m[1], $m[2], $max + 1); $ret['no'] = $o['no']; }
        }
        gc_upsert($pdo, $uid, $k, (string)$o['id'], json_encode($o, JSON_UNESCAPED_UNICODE));
        $ret['rev'] = bump($pdo, $uid);
        $pdo->commit();
        out($ret);
    case 'del':
        $b = body(); $k = (string)($b['k'] ?? '');
        if (!in_array($k, $KEYS, true)) out(['err' => 'Données invalides'], 400);
        $pdo->prepare('DELETE FROM gc_rows WHERE uid = ? AND coll = ? AND id = ?')->execute([$uid, $k, (string)($b['id'] ?? '')]);
        out(['rev' => bump($pdo, $uid)]);
    case 'import':   // restauration d'une sauvegarde JSON dans le compte connecté
        $b = body(); $d = $b['data'] ?? null;
        if (!is_array($d)) out(['err' => 'Fichier invalide'], 400);
        $pdo->beginTransaction();
        if (!empty($b['wipe'])) $pdo->prepare('DELETE FROM gc_rows WHERE uid = ?')->execute([$uid]);
        $n = 0;
        foreach ($KEYS as $k) {
            if (empty($d[$k])) continue;
            $list = $k === 'cfg' ? [array_merge(['id' => 'main'], (array)$d[$k])] : $d[$k];
            foreach ($list as $o) if (is_array($o) && !empty($o['id'])) { gc_upsert($pdo, $uid, $k, (string)$o['id'], json_encode($o, JSON_UNESCAPED_UNICODE)); $n++; }
        }
        bump($pdo, $uid); $pdo->commit();
        out(['n' => $n]);
    case 'pwd':      // changer son propre mot de passe
        $b = body(); $pass = (string)($b['pass'] ?? '');
        if (strlen($pass) < 8) out(['err' => 'Mot de passe : 8 caractères minimum'], 400);
        $pdo->prepare('UPDATE gc_users SET hash = ? WHERE id = ?')->execute([password_hash($pass, PASSWORD_DEFAULT), $uid]);
        out(['ok' => 1]);
    case 'delaccount':   // supprimer son compte et toutes ses données
        $b = body(); $st = $pdo->prepare('SELECT hash FROM gc_users WHERE id = ?'); $st->execute([$uid]);
        if (!password_verify((string)($b['pass'] ?? ''), (string)$st->fetchColumn())) out(['err' => 'Mot de passe incorrect'], 400);
        $pdo->prepare('DELETE FROM gc_rows WHERE uid = ?')->execute([$uid]);
        $pdo->prepare('DELETE FROM gc_counters WHERE k = ?')->execute(['rev:' . $uid]);
        $pdo->prepare('DELETE FROM gc_users WHERE id = ?')->execute([$uid]);
        session_start(); $_SESSION = []; session_destroy();
        out(['ok' => 1]);
}
out(['err' => 'Action inconnue'], 400);
