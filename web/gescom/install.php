<?php
// Installation de Gestion Commerciale (à ouvrir une seule fois : https://votre-site/gescom/install.php)
declare(strict_types=1);
require __DIR__ . '/db.php';
$GC_CFG = getenv('GESCOM_CONFIG') ?: dirname(__DIR__, 2) . '/gescom_config.php';   // hors de public_html (voir api.php)
if (!is_file($GC_CFG) && is_file(__DIR__ . '/config.php')) $GC_CFG = __DIR__ . '/config.php';
$cfgOk = is_file($GC_CFG);
$msg = ''; $ok = false; $nb = 0; $pdo = null;
if ($cfgOk) {
    require $GC_CFG;
    try { $pdo = gc_db(); gc_schema($pdo); $nb = (int)$pdo->query('SELECT COUNT(*) FROM gc_users')->fetchColumn(); }
    catch (Throwable $e) { $msg = 'Connexion à MySQL impossible : ' . $e->getMessage(); }
}
// base déjà configurée (par ex. par l'hébergeur) mais aucun compte : il ne reste qu'à créer l'administrateur
$adminSeul = $cfgOk && $pdo && $nb === 0;
$deja = $cfgOk && $nb > 0;
$v = fn($k, $d = '') => htmlspecialchars((string)($_POST[$k] ?? $d), ENT_QUOTES);
if ($adminSeul && $_SERVER['REQUEST_METHOD'] === 'POST') {
    $login = trim($_POST['login'] ?? ''); $apass = (string)($_POST['apass'] ?? '');
    try {
        if (defined('GC_SETUP') && !hash_equals(GC_SETUP, trim((string)($_POST['code'] ?? '')))) throw new Exception('Code d\'installation incorrect.');
        if ($login === '' || strlen($apass) < 8) throw new Exception('Choisissez un identifiant et un mot de passe administrateur (8 caractères minimum).');
        if ($apass !== ($_POST['apass2'] ?? '')) throw new Exception('Les deux mots de passe administrateur ne sont pas identiques.');
        $pdo->prepare('INSERT INTO gc_users (login, hash, admin) VALUES (?, ?, 1)')->execute([$login, password_hash($apass, PASSWORD_DEFAULT)]);
        $ok = true;
    } catch (Throwable $e) { $msg = $e->getMessage(); }
} elseif (!$cfgOk && $_SERVER['REQUEST_METHOD'] === 'POST') {
    $host = trim($_POST['host'] ?? 'localhost'); $name = trim($_POST['name'] ?? ''); $user = trim($_POST['user'] ?? ''); $pass = (string)($_POST['pass'] ?? '');
    $login = trim($_POST['login'] ?? ''); $apass = (string)($_POST['apass'] ?? '');
    try {
        if ($name === '' || $user === '') throw new Exception('Indiquez le nom de la base et l\'utilisateur MySQL.');
        if ($login === '' || strlen($apass) < 8) throw new Exception('Choisissez un identifiant et un mot de passe administrateur (8 caractères minimum).');
        if ($apass !== ($_POST['apass2'] ?? '')) throw new Exception('Les deux mots de passe administrateur ne sont pas identiques.');
        $dsn = 'mysql:host=' . $host . ';dbname=' . $name . ';charset=utf8mb4';
        define('GC_DSN', $dsn); define('GC_USER', $user); define('GC_PASS', $pass);
        $pdo = gc_db();
        gc_schema($pdo);
        $pdo->prepare('INSERT INTO gc_users (login, hash, admin) VALUES (?, ?, 1)')->execute([$login, password_hash($apass, PASSWORD_DEFAULT)]);
        $cfg = "<?php\n// Fichier créé par install.php - ne pas publier\ndefine('GC_DSN', " . var_export($dsn, true) . ");\ndefine('GC_USER', " . var_export($user, true) . ");\ndefine('GC_PASS', " . var_export($pass, true) . ");\n";
        if (@file_put_contents($GC_CFG, $cfg) !== false) @chmod($GC_CFG, 0600);
        elseif (file_put_contents(__DIR__ . '/config.php', $cfg) === false) throw new Exception('Impossible d\'écrire config.php : vérifiez les droits d\'écriture du dossier gescom.');
        $ok = true;
    } catch (Throwable $e) {
        $msg = $e instanceof PDOException ? 'Connexion à MySQL impossible : ' . $e->getMessage() : $e->getMessage();
    }
}
?><!DOCTYPE html>
<html lang="fr"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><meta name="robots" content="noindex">
<title>Installation - Gestion Commerciale</title>
<style>body{font:15px system-ui,Segoe UI,sans-serif;background:#eef1f5;margin:0;color:#1d2733}main{max-width:520px;margin:40px auto;background:#fff;border-radius:10px;box-shadow:0 2px 12px #0002;overflow:hidden}h1{margin:0;padding:18px 24px;background:#1f4e8c;color:#fff;font-size:20px}form,.p{padding:20px 24px}label{display:block;margin:12px 0 4px;font-weight:600}input{width:100%;box-sizing:border-box;padding:9px;border:1px solid #c5ced9;border-radius:6px;font:inherit}h2{font-size:15px;margin:22px 0 0;color:#1f4e8c}button,.b{margin-top:20px;background:#1f4e8c;color:#fff;border:0;border-radius:6px;padding:11px 18px;font:inherit;cursor:pointer;text-decoration:none;display:inline-block}.e{background:#fde8ea;color:#9b1c2c;padding:10px;border-radius:6px}.ok{background:#e6f4ea;color:#1e6b34;padding:10px;border-radius:6px}small{color:#667}</style></head>
<body><main><h1>Installation de Gestion Commerciale</h1>
<?php if ($deja && !$ok): ?>
<div class="p"><p class="ok">Le logiciel est déjà installé.</p><p>Pour des raisons de sécurité, <b>supprimez le fichier install.php</b> de votre hébergement.</p><a class="b" href="./">Ouvrir le logiciel</a></div>
<?php elseif ($ok): ?>
<div class="p"><p class="ok">Installation terminée.</p><p>Supprimez maintenant le fichier <b>install.php</b> de votre hébergement, puis connectez-vous avec l'identifiant administrateur choisi.</p><a class="b" href="./">Ouvrir le logiciel</a></div>
<?php elseif ($adminSeul): ?>
<form method="post">
<?php if ($msg): ?><p class="e"><?= htmlspecialchars($msg) ?></p><?php endif; ?>
<small>La base de données est déjà prête. Il reste à créer votre compte administrateur.</small>
<?php if (defined('GC_SETUP')): ?><label>Code d'installation</label><input name="code" required autocomplete="off"><?php endif; ?>
<h2>Compte administrateur du logiciel</h2>
<label>Identifiant</label><input name="login" value="<?= $v('login', 'admin') ?>" required>
<label>Mot de passe (8 caractères minimum)</label><input name="apass" type="password" minlength="8" required autocomplete="new-password">
<label>Confirmer le mot de passe</label><input name="apass2" type="password" minlength="8" required autocomplete="new-password">
<button>Créer le compte</button>
</form>
<?php elseif ($cfgOk): ?>
<div class="p"><p class="e"><?= htmlspecialchars($msg ?: 'Configuration invalide.') ?></p></div>
<?php else: ?>
<form method="post">
<?php if ($msg): ?><p class="e"><?= htmlspecialchars($msg) ?></p><?php endif; ?>
<small>Créez d'abord une base MySQL et son utilisateur dans le panneau de votre hébergeur, puis recopiez ici les informations.</small>
<h2>Base de données MySQL</h2>
<label>Serveur</label><input name="host" value="<?= $v('host', 'localhost') ?>">
<label>Nom de la base</label><input name="name" value="<?= $v('name') ?>" required>
<label>Utilisateur</label><input name="user" value="<?= $v('user') ?>" required>
<label>Mot de passe</label><input name="pass" type="password">
<h2>Compte administrateur du logiciel</h2>
<label>Identifiant</label><input name="login" value="<?= $v('login', 'admin') ?>" required>
<label>Mot de passe (8 caractères minimum)</label><input name="apass" type="password" minlength="8" required>
<label>Confirmer le mot de passe</label><input name="apass2" type="password" minlength="8" required>
<button>Installer</button>
</form>
<?php endif; ?>
</main></body></html>
