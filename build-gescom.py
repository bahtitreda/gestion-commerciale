# Construit le dossier web/gescom (version serveur PHP + MySQL) à partir de web/index.html
import shutil, os, re
root = os.path.dirname(os.path.abspath(__file__))
s = open(os.path.join(root, 'web/index.html'), encoding='utf-8').read()
a = '<link rel="preconnect" href="https://fonts.googleapis.com">\n<link rel="stylesheet" href="https://fonts.googleapis.com/css2?family=Libre+Franklin:wght@400;500;600;800&display=swap">'
assert a in s
ff = ''.join(f"@font-face{{font-family:'Libre Franklin';font-weight:{w};font-display:swap;src:url(fonts/libre-franklin-latin{x}-{w}-normal.woff2) format('woff2');unicode-range:{r}}}" for w in (400,600,800) for x,r in (('','U+0000-00FF,U+0131,U+0152-0153,U+02BB-02BC,U+02C6,U+02DA,U+02DC,U+2000-206F,U+20AC,U+2122,U+2212'),('-ext','U+0100-02AF,U+1E00-1EFF,U+20A0-20C0,U+2C60-2C7F')))
s = s.replace(a, '<meta name="robots" content="noindex">\n<style>' + ff + '</style>\n<script>window.GC_SERVER=1</script>')
dst = os.path.join(root, 'web/gescom')
open(os.path.join(dst, 'index.html'), 'w', encoding='utf-8').write(s)
for d in ('lib', 'fonts'):
    shutil.copytree(os.path.join(root, 'app', d), os.path.join(dst, d), dirs_exist_ok=True)
print('ok', len(s))
