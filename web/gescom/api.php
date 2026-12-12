<?php
// Gestion Commerciale - API serveur (PHP + MySQL). Toutes les données passent par ce fichier.
declare(strict_types=1);
header('Content-Type: application/json; charset=utf-8');
header('X-Content-Type-Options: nosniff');
header('Cache-Control: no-store');

// La configuration (mot de passe MySQL) est gardée HORS de public_html, comme pour la compta et gestion :
// <domaine>/gescom_config.php. Un redéploiement Git du site efface tout ce qui n'est pas dans le dépôt ;
// ce fichier-là n'est jamais touché. Un ancien gescom/config.php est recopié là-bas automatiquement.
$GC_CFG = getenv('GESCOM_CONFIG') ?: dirname(__DIR__, 2) . '/gescom_config.php';
if (!is_file($GC_CFG) && is_file(__DIR__ . '/config.php') && @copy(__DIR__ . '/config.php', $GC_CFG)) @chmod($GC_CFG, 0600);
if (!is_file($GC_CFG)) $GC_CFG = __DIR__ . '/config.php';
if (!is_file($GC_CFG)) { http_response_code(503); echo json_encode(['err' => 'install']); exit; }
require $GC_CFG;
require __DIR__ . '/db.php';

session_name('gescom');
session_set_cookie_params(['lifetime' => 0, 'path' => dirname($_SERVER['SCRIPT_NAME']) ?: '/', 'httponly' => true, 'samesite' => 'Strict', 'secure' => !empty($_SERVER['HTTPS']) && $_SERVER['HTTPS'] !== 'off']);
session_start();

function out($d, int $code = 200): never { http_response_code($code); echo json_encode($d, JSON_UNESCAPED_UNICODE); exit; }
// facture, acompte ou avoir validé : numéro définitif + empreinte SHA-256 (art. 145 du CGI)
function gc_validee($d): bool { return is_array($d) && !empty($d['hash']) && (int)($d['seq'] ?? 0) > 0 && !str_starts_with((string)($d['no'] ?? ''), 'PROV-'); }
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
function nomsoc($v): string {
    $n = trim(preg_replace('/\s+/u', ' ', (string)$v));
    if ($n === '' || mb_strlen($n) > 120) out(['err' => 'Nom de la société : 1 à 120 caractères'], 400);
    return $n;
}
if ($a === 'register') {   // création libre d'un compte : chaque compte a ses propres sociétés
    $b = body();
    $login = trim((string)($b['login'] ?? '')); $pass = (string)($b['pass'] ?? '');
    if (!preg_match('/^[\p{L}0-9._@-]{3,64}$/u', $login)) out(['err' => 'Identifiant : 3 à 64 caractères (lettres, chiffres, . _ @ -), sans espace'], 400);
    if (strlen($pass) < 8) out(['err' => 'Mot de passe : 8 caractères minimum'], 400);
    if (!empty($b['site'])) out(['err' => 'Requête refusée'], 400);      // champ piège anti-robots
    $nom = trim((string)($b['soc'] ?? '')) === '' ? 'Mon entreprise' : nomsoc($b['soc']);
    usleep(400000);
    try { $pdo->prepare('INSERT INTO gc_users (login, hash, admin) VALUES (?, ?, 1)')->execute([$login, password_hash($pass, PASSWORD_DEFAULT)]); }
    catch (PDOException $e) { out(['err' => 'Cet identifiant est déjà pris'], 400); }
    $id = (int)$pdo->lastInsertId();
    $sid = gc_soc_new($pdo, $id, $nom);
    gc_upsert($pdo, $sid, 'cfg', 'main', json_encode(['id' => 'main', 'name' => $nom], JSON_UNESCAPED_UNICODE));
    connecter(['id' => $id, 'login' => $login]);
}
if ($a === 'logout') { $_SESSION = []; session_destroy(); out(['ok' => 1]); }
if (empty($_SESSION['uid'])) out(['err' => 'auth'], 401);
$uid = (int)$_SESSION['uid'];
session_write_close();   // pas de verrou de session pendant les requêtes suivantes

function rev(PDO $pdo, int $sid): int { $st = $pdo->prepare('SELECT n FROM gc_counters WHERE k = ?'); $st->execute(['rev:s' . $sid]); return (int)$st->fetchColumn(); }
function bump(PDO $pdo, int $sid): int {
    $k = 'rev:s' . $sid;
    $pdo->prepare(gc_mysql() ? 'INSERT INTO gc_counters (k, n) VALUES (?, 1) ON DUPLICATE KEY UPDATE n = n + 1' : 'INSERT INTO gc_counters (k, n) VALUES (?, 1) ON CONFLICT(k) DO UPDATE SET n = n + 1')->execute([$k]);
    return rev($pdo, $sid);
}
function socs(PDO $pdo, int $uid): array {
    gc_soc_ensure($pdo, $uid);
    $st = $pdo->prepare("SELECT s.id, s.nom, s.created, (SELECT COUNT(*) FROM gc_srows r WHERE r.sid = s.id AND r.coll = 'docs') AS docs, (SELECT MAX(updated) FROM gc_srows r WHERE r.sid = s.id) AS maj FROM gc_societes s WHERE s.uid = ? ORDER BY s.nom, s.id");
    $st->execute([$uid]);
    return array_map(fn($r) => ['id' => (int)$r['id'], 'nom' => $r['nom'], 'docs' => (int)$r['docs'], 'maj' => $r['maj'] ?: $r['created']], $st->fetchAll());
}
// la société doit appartenir au compte connecté
function mysoc(PDO $pdo, int $uid, $sid): int {
    $sid = (int)$sid;
    $st = $pdo->prepare('SELECT COUNT(*) FROM gc_societes WHERE id = ? AND uid = ?'); $st->execute([$sid, $uid]);
    if (!$sid || !(int)$st->fetchColumn()) out(['err' => 'soc'], 409);
    return $sid;
}
function verifpass(PDO $pdo, int $uid, $pass): void {
    $st = $pdo->prepare('SELECT hash FROM gc_users WHERE id = ?'); $st->execute([$uid]);
    if (!password_verify((string)$pass, (string)$st->fetchColumn())) { usleep(500000); out(['err' => 'Mot de passe incorrect'], 400); }
}
function vider(PDO $pdo, int $sid): void {
    $pdo->prepare('DELETE FROM gc_srows WHERE sid = ?')->execute([$sid]);
    $pdo->prepare('DELETE FROM gc_counters WHERE k = ?')->execute(['rev:s' . $sid]);
    $pdo->prepare('DELETE FROM gc_societes WHERE id = ?')->execute([$sid]);
}

// ----- actions du compte (sans société) -----
switch ($a) {
    case 'me': out(['id' => $uid, 'login' => $_SESSION['login'], 'admin' => 1]);
    case 'socs': out(['socs' => socs($pdo, $uid), 'login' => $_SESSION['login']]);
    case 'socnew':   // nouvelle société, éventuellement avec les paramètres / tiers / articles d'une autre
        $b = body(); $nom = nomsoc($b['nom'] ?? '');
        $pdo->beginTransaction();
        $sid = gc_soc_new($pdo, $uid, $nom);
        $cfg = ['id' => 'main', 'name' => $nom];
        $src = !empty($b['from']) ? mysoc($pdo, $uid, $b['from']) : 0;
        if ($src) {
            $copie = array_values(array_intersect((array)($b['copy'] ?? []), ['cfg', 'clients', 'fournisseurs', 'articles', 'prix', 'commerciaux']));
            foreach ($copie as $k) {
                $st = $pdo->prepare('SELECT id, data FROM gc_srows WHERE sid = ? AND coll = ?'); $st->execute([$src, $k]);
                foreach ($st->fetchAll() as $r) {
                    if ($k === 'cfg') {   // paramètres sans l'identité, la numérotation ni le chaînage des factures
                        $o = json_decode($r['data'], true) ?: [];
                        foreach (['name','addr','city','tel','email','ice','rc','ifi','pat','cnss','rib','logo','cnt','hlast','cash0'] as $x) unset($o[$x]);
                        $cfg = array_merge($o, $cfg);
                    } else gc_upsert($pdo, $sid, $k, $r['id'], $r['data']);
                }
            }
        }
        gc_upsert($pdo, $sid, 'cfg', 'main', json_encode($cfg, JSON_UNESCAPED_UNICODE));
        bump($pdo, $sid);
        $pdo->commit();
        out(['id' => $sid, 'socs' => socs($pdo, $uid)]);
    case 'socren':
        $b = body(); $sid = mysoc($pdo, $uid, $b['id'] ?? 0); $nom = nomsoc($b['nom'] ?? '');
        $pdo->beginTransaction();
        $pdo->prepare('UPDATE gc_societes SET nom = ? WHERE id = ?')->execute([$nom, $sid]);
        $st = $pdo->prepare("SELECT data FROM gc_srows WHERE sid = ? AND coll = 'cfg' AND id = 'main'"); $st->execute([$sid]);
        $o = json_decode((string)$st->fetchColumn(), true) ?: ['id' => 'main'];
        $o['name'] = $nom;
        gc_upsert($pdo, $sid, 'cfg', 'main', json_encode($o, JSON_UNESCAPED_UNICODE));
        bump($pdo, $sid);
        $pdo->commit();
        out(['socs' => socs($pdo, $uid)]);
    case 'socdel':   // supprimer une société et toutes ses données (mot de passe demandé)
        $b = body(); $sid = mysoc($pdo, $uid, $b['id'] ?? 0);
        verifpass($pdo, $uid, $b['pass'] ?? '');
        if (count(socs($pdo, $uid)) < 2) out(['err' => 'Impossible de supprimer la seule société du compte'], 400);
        $pdo->beginTransaction(); vider($pdo, $sid); $pdo->commit();
        out(['socs' => socs($pdo, $uid)]);
    case 'pwd':      // changer son propre mot de passe
        $b = body(); $pass = (string)($b['pass'] ?? '');
        if (strlen($pass) < 8) out(['err' => 'Mot de passe : 8 caractères minimum'], 400);
        $pdo->prepare('UPDATE gc_users SET hash = ? WHERE id = ?')->execute([password_hash($pass, PASSWORD_DEFAULT), $uid]);
        out(['ok' => 1]);
    case 'delaccount':   // supprimer son compte et toutes ses sociétés
        $b = body(); verifpass($pdo, $uid, $b['pass'] ?? '');
        $pdo->beginTransaction();
        $st = $pdo->prepare('SELECT id FROM gc_societes WHERE uid = ?'); $st->execute([$uid]);
        foreach ($st->fetchAll(PDO::FETCH_COLUMN) as $sid) vider($pdo, (int)$sid);
        $pdo->prepare('DELETE FROM gc_rows WHERE uid = ?')->execute([$uid]);
        $pdo->prepare('DELETE FROM gc_counters WHERE k = ?')->execute(['rev:' . $uid]);
        $pdo->prepare('DELETE FROM gc_users WHERE id = ?')->execute([$uid]);
        $pdo->commit();
        session_start(); $_SESSION = []; session_destroy();
        out(['ok' => 1]);
}

// ----- actions sur les données de la société ouverte (en-tête X-GC-S) -----
$sid = mysoc($pdo, $uid, $_SERVER['HTTP_X_GC_S'] ?? 0);
switch ($a) {
    case 'rev': out(['rev' => rev($pdo, $sid)]);
    case 'load':
        $r = array_fill_keys($KEYS, []);
        $st = $pdo->prepare('SELECT coll, data FROM gc_srows WHERE sid = ?'); $st->execute([$sid]);
        foreach ($st as $row) {
            if (!isset($r[$row['coll']])) continue;
            $o = json_decode($row['data'], true);
            if (is_array($o)) $r[$row['coll']][] = $o;
        }
        $n = $pdo->prepare('SELECT nom FROM gc_societes WHERE id = ?'); $n->execute([$sid]);
        out(['data' => $r, 'rev' => rev($pdo, $sid), 'login' => $_SESSION['login'], 'admin' => 1, 'sid' => $sid, 'soc' => $n->fetchColumn()]);
    case 'put':
        $b = body(); $k = (string)($b['k'] ?? ''); $o = $b['o'] ?? null;
        if (!in_array($k, $KEYS, true) || !is_array($o) || empty($o['id']) || strlen((string)$o['id']) > 64) out(['err' => 'Données invalides'], 400);
        $pdo->beginTransaction();
        $ret = [];
        // une pièce validée ne peut plus être modifiée (seuls les suivis : envoi, export, statut DGI…)
        if ($k === 'docs') {
            $st = $pdo->prepare('SELECT data FROM gc_srows WHERE sid = ? AND coll = ? AND id = ?' . gc_lock());
            $st->execute([$sid, 'docs', (string)$o['id']]);
            $old = json_decode((string)$st->fetchColumn(), true);
            if (gc_validee($old)) {
                foreach (['type', 'no', 'date', 'pid', 'seq', 'val', 'lines', 'port', 'tport', 'idt', 'hash'] as $f) {
                    if ($f === 'hash' && !empty($old['_rn'])) continue; // empreinte recalculée après renumérotation d'un doublon
                    if (($old[$f] ?? null) != ($o[$f] ?? null)) { $pdo->rollBack(); out(['err' => 'Pièce validée : elle ne peut plus être modifiée. Pour corriger une facture, établissez un avoir.'], 409); }
                }
            }
            unset($o['_rn']);
        }
        // numérotation : deux postes de la même société ne peuvent pas obtenir le même numéro
        if ($k === 'docs' && !str_starts_with((string)($o['no'] ?? ''), 'PROV-') && preg_match('/^(.*\D)(\d+)$/u', (string)($o['no'] ?? ''), $m)) {
            $pl = strlen($m[1]);
            $st = $pdo->prepare('SELECT id, data FROM gc_srows WHERE sid = ? AND coll = ?' . gc_lock());
            $st->execute([$sid, 'docs']);
            $max = 0; $dup = false;
            foreach ($st as $row) {
                if ($row['id'] === $o['id']) continue;
                $d = json_decode($row['data'], true);
                $no = (string)($d['no'] ?? '');
                if ($no === $o['no']) $dup = true;
                if (str_starts_with($no, $m[1]) && preg_match('/^\d+$/', substr($no, $pl))) $max = max($max, (int)substr($no, $pl));
            }
            if ($dup) { $o['no'] = $m[1] . str_pad((string)($max + 1), strlen($m[2]), '0', STR_PAD_LEFT); $ret['no'] = $o['no']; if (!empty($o['hash'])) $o['_rn'] = 1; }
        }
        // le nom de la société suit celui des paramètres
        if ($k === 'cfg' && trim((string)($o['name'] ?? '')) !== '') $pdo->prepare('UPDATE gc_societes SET nom = ? WHERE id = ?')->execute([mb_substr(trim((string)$o['name']), 0, 120), $sid]);
        gc_upsert($pdo, $sid, $k, (string)$o['id'], json_encode($o, JSON_UNESCAPED_UNICODE));
        $ret['rev'] = bump($pdo, $sid);
        $pdo->commit();
        out($ret);
    case 'del':
        $b = body(); $k = (string)($b['k'] ?? '');
        if (!in_array($k, $KEYS, true)) out(['err' => 'Données invalides'], 400);
        if ($k === 'docs') {
            $st = $pdo->prepare('SELECT data FROM gc_srows WHERE sid = ? AND coll = ? AND id = ?');
            $st->execute([$sid, 'docs', (string)($b['id'] ?? '')]);
            if (gc_validee(json_decode((string)$st->fetchColumn(), true))) out(['err' => 'Pièce validée : elle ne peut pas être supprimée (conservation obligatoire). Établissez un avoir.'], 409);
        }
        $pdo->prepare('DELETE FROM gc_srows WHERE sid = ? AND coll = ? AND id = ?')->execute([$sid, $k, (string)($b['id'] ?? '')]);
        out(['rev' => bump($pdo, $sid)]);
    case 'import':   // restauration d'une sauvegarde JSON dans la société ouverte
        $b = body(); $d = $b['data'] ?? null;
        if (!is_array($d)) out(['err' => 'Fichier invalide'], 400);
        $pdo->beginTransaction();
        if (!empty($b['wipe'])) $pdo->prepare('DELETE FROM gc_srows WHERE sid = ?')->execute([$sid]);
        $n = 0;
        foreach ($KEYS as $k) {
            if (empty($d[$k])) continue;
            $list = $k === 'cfg' ? [array_merge((array)$d[$k], ['id' => 'main'])] : $d[$k];
            foreach ($list as $o) if (is_array($o) && !empty($o['id'])) { gc_upsert($pdo, $sid, $k, (string)$o['id'], json_encode($o, JSON_UNESCAPED_UNICODE)); $n++; }
        }
        if (!empty($d['cfg']['name']) && is_string($d['cfg']['name'])) $pdo->prepare('UPDATE gc_societes SET nom = ? WHERE id = ?')->execute([mb_substr(trim($d['cfg']['name']), 0, 120), $sid]);
        bump($pdo, $sid); $pdo->commit();
        out(['n' => $n]);
}
out(['err' => 'Action inconnue'], 400);
