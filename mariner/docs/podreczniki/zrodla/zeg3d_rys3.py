"""Rys. 3 podręcznika Nr 2: tablica zegarów mechanika (TABLICA_ZEG3D.glb, rys. 16 PBM-3D).
Render: patrz README (/tmp/r3, shot.js, plik /tmp/pod/z_c.png 1800x3000). Punkty ręczne w pikselach tego renderu."""
import sys, json; sys.path.insert(0, '/tmp/pod')
from gen_common import wytnij, figura
from PIL import Image
BOX = (340, 380, 1500, 2560); SK = .5
# (id, numer, x, y, bok, dy): bok L/R = numer na marginesie, U/D = nad/pod zegarem (dy w px figury)
P = [('h1a','1',990,550,'U',-50),('h1l','1',924,750,'L',0),('h1r','1',1054,750,'R',0),
 ('t2','2',775,980,'L',-20),('t17','17',910,980,'U',-70),('s18','18',1045,980,'R',-20),
 ('m3','3',775,1160,'L',0),('f19','19',1045,1160,'R',0),
 ('o5','5',775,1320,'L',0),('p22','22',905,1340,'D',60),('o20','20',1045,1320,'R',0),('w4','4',712,1345,'L',50),('w21','21',1115,1345,'R',50),
 ('b6','6',908,1580,'L',-20),('q23','23',1048,1580,'R',0),('i7','7',820,1735,'L',0),
 ('o8','8',748,1850,'L',0),('w10','10',760,1958,'L',0),('c9','9',908,1890,'R',70),('f24','24',1050,1830,'R',0),
 ('l11','11',900,2130,'U',-45),('w12','12',730,2130,'L',0),
 ('a13','13',765,2210,'L',0),('w14','14',765,2295,'L',0),('d25','25',908,2210,'R',-45),('k26','26',1068,2228,'R',0),
 ('u27','27',908,2390,'D',50),('a15','15',765,2390,'L',0),('w16','16',765,2470,'L',0),('g28','28',1050,2410,'R',0)]

def zeg_fig(src='/tmp/pod/z_c.png', out='/tmp/pod/m_fig3.png'):
    json.dump({'pts': {}}, open('/tmp/pod/z_empty.json', 'w'))
    wytnij(src, '/tmp/pod/z_empty.json', BOX, out, extra={k: [x, y] for k, _, x, y, _, _ in P}, skala=SK)
    im = Image.open(out); im.point(lambda v: int(255 * (v / 255) ** 0.65)).save(out)
    js = out.replace('.png', '.json'); d = json.load(open(js)); W = d['w']; zn = []
    for k, n, x, y, b, dy in P:
        px = d['pts'][k][0]
        dx = 70 - px if b == 'L' else (W - 70 - px if b == 'R' else 0)
        zn.append((k, n, dx, dy))
    return figura(out, js, zn, 'Rys. 3 — Tablica zegarów (instrukcja PBM-3D, rys. 16)', r=15, fs=18, styl='height:168mm;width:auto')
