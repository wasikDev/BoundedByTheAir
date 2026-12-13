# Wspólny szablon pokładowych podręczników (A5, styl instrukcji US Navy 1944).
import json, base64, html as H

CSS = open('/tmp/pod/fonts.css').read() + r"""
@page { size: 148mm 210mm; margin: 0 }
* { box-sizing: border-box }
html, body { margin: 0; padding: 0; background: #888 }
body { font-family: 'Old Standard TT', serif; color: #1d1a16; font-size: 9.1pt; line-height: 1.28 }
.page { width: 148mm; height: 210mm; position: relative; overflow: hidden; break-after: page;
  background: #efe6cf; padding: 13mm 12mm 13mm 14mm;
  background-image: radial-gradient(ellipse at 30% 20%, rgba(255,255,255,.35), rgba(0,0,0,0) 60%),
                    radial-gradient(ellipse at 80% 90%, rgba(120,90,40,.10), rgba(0,0,0,0) 55%); }
.page.even { padding: 13mm 14mm 13mm 12mm }
.hdr, .ftr { position: absolute; left: 12mm; right: 12mm; font-family: 'Oswald', sans-serif; font-size: 7pt;
  letter-spacing: .08em; display: flex; justify-content: space-between; color: #3a332a }
.hdr { top: 6mm; border-bottom: .3mm solid #3a332a; padding-bottom: .8mm }
.ftr { bottom: 5.5mm; border-top: .3mm solid #3a332a; padding-top: .8mm }
.hdr .r, .ftr .r { font-weight: 700; letter-spacing: .3em }
h1 { font-family: 'Oswald'; font-weight: 700; font-size: 13pt; letter-spacing: .06em; margin: 0 0 1mm; text-transform: uppercase }
h1 small { display: block; font-weight: 400; font-size: 8pt; letter-spacing: .2em }
h2 { font-family: 'Oswald'; font-weight: 600; font-size: 10pt; letter-spacing: .05em; margin: 3mm 0 1mm; text-transform: uppercase;
  border-bottom: .25mm solid #1d1a16 }
h3 { font-family: 'Oswald'; font-weight: 600; font-size: 8.6pt; margin: 2.2mm 0 .6mm; letter-spacing: .04em }
p { margin: 0 0 1.4mm; text-align: justify; hyphens: auto }
.pl { font-family: 'Courier Prime', monospace; font-weight: 700; font-size: 8pt; letter-spacing: .02em }
ol.chk, ul.chk { margin: .5mm 0 1.5mm; padding-left: 6mm; font-family: 'Courier Prime', monospace; font-size: 8.1pt; line-height: 1.32 }
ol.chk li { margin-bottom: .5mm }
ul.chk { list-style: none; padding-left: 1mm }
ul.chk li::before { content: "\2610\00a0"; }
.note { border: .35mm solid #1d1a16; padding: 1.5mm 2.5mm; margin: 2mm 0; font-size: 8.4pt }
.note b.t { font-family: 'Oswald'; letter-spacing: .25em; display: block; text-align: center; font-size: 8pt; margin-bottom: .6mm }
.warn { border: .6mm double #1d1a16; }
table { border-collapse: collapse; width: 100%; font-size: 7.8pt; margin: 1mm 0 2mm }
th { font-family: 'Oswald'; font-weight: 600; text-align: left; border-bottom: .35mm solid #1d1a16; padding: .4mm 1mm; letter-spacing: .03em }
td { border-bottom: .15mm solid #8a7d66; padding: .5mm 1mm; vertical-align: top }
td.n { font-family: "Oswald"; font-weight: 600; width: 6mm; text-align: center; white-space: nowrap }
.ina { color: #6b6152; font-style: italic }
.fig { margin: 1mm 0 1mm; text-align: center }
.fig .cap { font-family: 'Oswald'; font-size: 7.5pt; letter-spacing: .08em; margin-top: .8mm; text-transform: uppercase }
.fig svg { width: 100%; height: auto; display: block }
.fig image { filter: url(#druk) }
.cols { column-count: 2; column-gap: 5mm }
.cols table, .cols .note { break-inside: avoid }
.stamp { font-family: 'Special Elite', 'Courier Prime', monospace; color: #8c1d18; border: .7mm solid #8c1d18; padding: 1mm 3mm;
  display: inline-block; transform: rotate(-6deg); letter-spacing: .15em; opacity: .82; font-size: 11pt }
.key { font-family: 'Courier Prime'; font-weight: 700; border: .25mm solid #1d1a16; border-radius: .8mm; padding: 0 .9mm; font-size: 7.6pt; background: rgba(255,255,255,.35) }
.sec { font-family: 'Oswald'; text-align: center; letter-spacing: .3em; font-size: 8pt; margin-bottom: .5mm }
"""

SVG_DEFS = """<svg width="0" height="0" style="position:absolute"><defs>
<filter id="druk" color-interpolation-filters="sRGB">
 <feColorMatrix type="matrix" values="0.93 0 0 0 0.02  0 0.88 0 0 0.02  0 0 0.78 0 0.01  0 0 0 1 0"/>
 <feComponentTransfer><feFuncR type="gamma" exponent="1.15"/><feFuncG type="gamma" exponent="1.15"/><feFuncB type="gamma" exponent="1.15"/></feComponentTransfer>
</filter></defs></svg>"""

def b64(path):
    return 'data:image/png;base64,' + base64.b64encode(open(path, 'rb').read()).decode()

def figura(png, js, znaczniki, podpis, r=20, fs=22, obrot=False, styl=''):
    """znaczniki: lista (nazwa_wezla, numer, dx, dy) — kółko z numerem w punkcie węzła przesuniętym o dx, dy (px obrazu)."""
    d = json.load(open(js)); W, Hh = d['w'], d['h']; pts = d['pts']
    s = []
    for node, num, dx, dy in znaczniki:
        if node not in pts: raise SystemExit('brak wezla ' + node)
        x, y = pts[node]; cx, cy = x + dx, y + dy
        if dx or dy:
            s.append(f'<line x1="{x:.0f}" y1="{y:.0f}" x2="{cx:.0f}" y2="{cy:.0f}" stroke="#111" stroke-width="{r*0.16:.1f}"/>'
                     f'<circle cx="{x:.0f}" cy="{y:.0f}" r="{r*0.22:.1f}" fill="#111"/>')
        s.append(f'<circle cx="{cx:.0f}" cy="{cy:.0f}" r="{r}" fill="#f4ecd8" stroke="#111" stroke-width="{r*0.14:.1f}"/>'
                 f'<text x="{cx:.0f}" y="{cy+fs*0.36:.0f}" font-family="Oswald" font-weight="700" font-size="{fs}" text-anchor="middle" fill="#111">{num}</text>')
    svg = (f'<svg viewBox="0 0 {W} {Hh}" xmlns="http://www.w3.org/2000/svg" style="{styl}">'
           f'<image href="{b64(png)}" width="{W}" height="{Hh}"/>' + ''.join(s) + '</svg>')
    return f'<div class="fig">{svg}<div class="cap">{podpis}</div></div>'

def strona(nr, tresc, tytul_l, tytul_p, klasa=''):
    parz = 'even' if nr % 2 == 0 else ''
    lewa, prawa = (str(nr), tytul_l) if nr % 2 == 0 else (tytul_l, str(nr))
    return (f'<section class="page {parz} {klasa}"><div class="hdr"><span>{tytul_p}</span><span class="r">RESTRICTED</span><span>PBM-3D MARINER</span></div>'
            f'{tresc}<div class="ftr"><span>{lewa}</span><span class="r">RESTRICTED</span><span>{prawa}</span></div></section>')

def dokument(tytul, strony):
    return (f'<!DOCTYPE html><html lang="pl"><head><meta charset="utf-8"><title>{H.escape(tytul)}</title>'
            f'<style>{CSS}</style></head><body>{SVG_DEFS}' + ''.join(strony) + '</body></html>')

def wytnij(src_png, src_json, box, out, extra=None, skala=1.0):
    """Wycina fragment renderu (box w px źródła), szarość + autokontrast, przelicza punkty węzłów."""
    from PIL import Image, ImageOps
    im = Image.open(src_png).convert('RGB').crop(box)
    g = ImageOps.autocontrast(ImageOps.grayscale(im), cutoff=0.5)
    if skala != 1.0: g = g.resize((int(g.width * skala), int(g.height * skala)), Image.LANCZOS)
    g.save(out)
    p = json.load(open(src_json))['pts']
    if extra: p.update(extra)
    p = {k: [(v[0] - box[0]) * skala, (v[1] - box[1]) * skala] for k, v in p.items()}
    json.dump({'w': g.width, 'h': g.height, 'pts': p}, open(out.replace('.png', '.json'), 'w'))

def okladka(add, nr_ang, tytul_pl, podtytul, foto, podpis_foto, foto_wh=None):
    from PIL import Image
    w, h = foto_wh or Image.open(foto).size
    add(f"""
<div style="text-align:center;margin-top:4mm">
 <div style="font-family:Oswald;letter-spacing:.35em;font-size:8pt">UNITED STATES NAVY · PATROL SQUADRON VP-202</div>
 <div style="border-top:.6mm solid #1d1a16;border-bottom:.6mm solid #1d1a16;margin:3mm 0;padding:2mm 0">
  <div style="font-family:Oswald;font-weight:700;font-size:21pt;letter-spacing:.08em;line-height:1.05">FLIGHT STATION<br>HANDBOOK</div>
  <div style="font-family:Oswald;font-size:10pt;letter-spacing:.25em;margin-top:1mm">{nr_ang}</div>
 </div>
 <div style="font-family:Oswald;font-size:12pt;letter-spacing:.1em">{tytul_pl}</div>
 <div style="font-size:9pt;margin:1mm 0 3mm">{podtytul}</div>
 <div class="fig" style="margin:0 2mm"><svg viewBox="0 0 {w} {h}" style="height:{"80mm" if h/w > 0.75 else "auto"};width:{"auto" if h/w > 0.75 else "100%"};margin:0 auto"><image href="{b64(foto)}" width="{w}" height="{h}"/></svg>
  <div class="cap">{podpis_foto}</div></div>
 <div style="font-family:Oswald;font-size:15pt;letter-spacing:.12em;margin-top:4mm">PBM-3D MARINER</div>
 <div style="font-size:8.5pt">łódź latająca patrolowa · Pacyfik, Wyspy Marshalla, 1944</div>
 <div style="margin-top:6mm"><span class="stamp">TYLKO DLA ZAŁOGI</span></div>
</div>
<div style="position:absolute;bottom:14mm;left:14mm;right:12mm;font-size:7.2pt;text-align:center;line-height:1.3">
 Niniejszy podręcznik opisuje stanowisko tak, jak działa ono w grze. Nazwy przełączników podano jak na tabliczkach w samolocie
 (po angielsku), numery na rysunkach są te same, które gra pokazuje w tabliczce nad kursorem.
</div>""", 'okladka')
