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
try { if ((int)gc_db()->query('SELECT COUNT(*) FROM gc_users')->fetchColumn() === 0) out(['err' => 'install'], 503); } catch (PDOException $e) { out(['err' => 'install'], 503); }
if ($_SERVER['REQUEST_METHOD'] === 'POST' && ($_SERVER['HTTP_X_GC'] ?? '') !== '1') out(['err' => 'Requête refusée'], 403);
$pdo = gc_db();
$KEYS = ['cfg','clients','fournisseurs','articles','docs','regs','mvts','caisse','abos','prix','echanges','commerciaux'];

if ($a === 'login') {
    $b = body();
    $st = $pdo->prepare('SELECT id, login, hash, admin FROM gc_users WHERE login = ?');
    $st->execute([trim((string)($b['login'] ?? ''))]);
    $u = $st->fetch();
    if (!$u || !password_verify((string)($b['pass'] ?? ''), $u['hash'])) { usleep(800000); out(['err' => 'Identifiant ou mot de passe incorrect'], 401); }
    session_regenerate_id(true);
    $_SESSION['uid'] = (int)$u['id']; $_SESSION['login'] = $u['login']; $_SESSION['admin'] = (int)$u['admin'];
    out(['login' => $u['login'], 'admin' => (int)$u['admin']]);
}
if ($a === 'logout') { $_SESSION = []; session_destroy(); out(['ok' => 1]); }
if (empty($_SESSION['uid'])) out(['err' => 'auth'], 401);
session_write_close();   // pas de verrou de session pendant les requêtes suivantes

function rev(PDO $pdo): int { return (int)$pdo->query("SELECT n FROM gc_counters WHERE k = 'rev'")->fetchColumn(); }
function bump(PDO $pdo): int { $pdo->exec("UPDATE gc_counters SET n = n + 1 WHERE k = 'rev'"); return rev($pdo); }

switch ($a) {
    case 'me': out(['id' => $_SESSION['uid'], 'login' => $_SESSION['login'], 'admin' => $_SESSION['admin']]);
    case 'rev': out(['rev' => rev($pdo)]);
    case 'load':
        $r = array_fill_keys($KEYS, []);
        foreach ($pdo->query('SELECT coll, data FROM gc_data') as $row) {
            if (!isset($r[$row['coll']])) continue;
            $o = json_decode($row['data'], true);
            if (is_array($o)) $r[$row['coll']][] = $o;
        }
        out(['data' => $r, 'rev' => rev($pdo), 'login' => $_SESSION['login'], 'admin' => $_SESSION['admin']]);
    case 'put':
        $b = body(); $k = (string)($b['k'] ?? ''); $o = $b['o'] ?? null;
        if (!in_array($k, $KEYS, true) || !is_array($o) || empty($o['id']) || strlen((string)$o['id']) > 64) out(['err' => 'Données invalides'], 400);
        $pdo->beginTransaction();
        $ret = [];
        // numérotation : deux postes qui créent une pièce en même temps ne peuvent pas obtenir le même numéro
        if ($k === 'docs' && preg_match('/^([A-Z]{2})-(\d{4})-(\d+)$/', (string)($o['no'] ?? ''), $m)) {
            $st = $pdo->prepare('SELECT id, data FROM gc_data WHERE coll = ?' . gc_lock());
            $st->execute(['docs']);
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
        gc_upsert($pdo, $k, (string)$o['id'], json_encode($o, JSON_UNESCAPED_UNICODE));
        $ret['rev'] = bump($pdo);
        $pdo->commit();
        out($ret);
    case 'del':
        $b = body(); $k = (string)($b['k'] ?? '');
        if (!in_array($k, $KEYS, true)) out(['err' => 'Données invalides'], 400);
        $st = $pdo->prepare('DELETE FROM gc_data WHERE coll = ? AND id = ?');
        $st->execute([$k, (string)($b['id'] ?? '')]);
        out(['rev' => bump($pdo)]);
    case 'import':   // remplace toutes les données (restauration d'une sauvegarde JSON) : administrateur seulement
        if (!$_SESSION['admin']) out(['err' => 'Réservé à l\'administrateur'], 403);
        $b = body(); $d = $b['data'] ?? null;
        if (!is_array($d)) out(['err' => 'Fichier invalide'], 400);
        $pdo->beginTransaction();
        if (!empty($b['wipe'])) $pdo->exec('DELETE FROM gc_data');
        $n = 0;
        foreach ($KEYS as $k) {
            if (empty($d[$k])) continue;
            $list = $k === 'cfg' ? [array_merge(['id' => 'main'], (array)$d[$k])] : $d[$k];
            foreach ($list as $o) if (is_array($o) && !empty($o['id'])) { gc_upsert($pdo, $k, (string)$o['id'], json_encode($o, JSON_UNESCAPED_UNICODE)); $n++; }
        }
        bump($pdo); $pdo->commit();
        out(['n' => $n]);
    case 'users':
        if (!$_SESSION['admin']) out(['err' => 'Réservé à l\'administrateur'], 403);
        out(['users' => $pdo->query('SELECT id, login, admin FROM gc_users ORDER BY login')->fetchAll()]);
    case 'user':     // créer / modifier / supprimer un utilisateur
        $b = body();
        $self = (int)($b['id'] ?? 0) === (int)$_SESSION['uid'];
        if (!$_SESSION['admin'] && !($self && isset($b['pass']) && count($b) <= 3)) out(['err' => 'Réservé à l\'administrateur'], 403);
        if (!empty($b['delete'])) {
            if ($self) out(['err' => 'Vous ne pouvez pas supprimer votre propre compte'], 400);
            $pdo->prepare('DELETE FROM gc_users WHERE id = ?')->execute([(int)$b['id']]); out(['ok' => 1]);
        }
        $login = trim((string)($b['login'] ?? ''));
        $pass = (string)($b['pass'] ?? '');
        if ($pass !== '' && strlen($pass) < 8) out(['err' => 'Mot de passe : 8 caractères minimum'], 400);
        if (empty($b['id'])) {
            if ($login === '' || $pass === '') out(['err' => 'Identifiant et mot de passe obligatoires'], 400);
            try { $pdo->prepare('INSERT INTO gc_users (login, hash, admin) VALUES (?, ?, ?)')->execute([$login, password_hash($pass, PASSWORD_DEFAULT), empty($b['admin']) ? 0 : 1]); }
            catch (PDOException $e) { out(['err' => 'Cet identifiant existe déjà'], 400); }
        } else {
            if ($pass !== '') $pdo->prepare('UPDATE gc_users SET hash = ? WHERE id = ?')->execute([password_hash($pass, PASSWORD_DEFAULT), (int)$b['id']]);
            if ($_SESSION['admin'] && !$self && isset($b['admin'])) $pdo->prepare('UPDATE gc_users SET admin = ? WHERE id = ?')->execute([$b['admin'] ? 1 : 0, (int)$b['id']]);
        }
        out(['ok' => 1]);
}
out(['err' => 'Action inconnue'], 400);
