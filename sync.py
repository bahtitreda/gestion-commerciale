import sys
s=open('web/index.html').read()
a='<link rel="preconnect" href="https://fonts.googleapis.com">\n<link rel="stylesheet" href="https://fonts.googleapis.com/css2?family=Libre+Franklin:wght@400;500;600;800&display=swap">'
assert a in s
ff=''.join(f"@font-face{{font-family:'Libre Franklin';font-weight:{w};font-display:swap;src:url(fonts/libre-franklin-latin{x}-{w}-normal.woff2) format('woff2');unicode-range:{r}}}" for w in (400,600,800) for x,r in (('','U+0000-00FF,U+0131,U+0152-0153,U+02BB-02BC,U+02C6,U+02DA,U+02DC,U+2000-206F,U+20AC,U+2122,U+2212'),('-ext','U+0100-02AF,U+1E00-1EFF,U+20A0-20C0,U+2C60-2C7F')))
s=s.replace(a,'<meta http-equiv="Content-Security-Policy" content="default-src \'self\' \'unsafe-inline\' data: blob:">\n<style>'+ff+'</style>')
open('app/index.html','w').write(s)
