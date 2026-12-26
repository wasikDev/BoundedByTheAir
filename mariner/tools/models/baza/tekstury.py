# Tekstury kafelkowe bazy na Darrit: jasne i prawie szare, kolor nadaje barwa wierzchołków (baza.py). Wzory własne, z szumu.
#   python3 tekstury.py KATALOG      (pip: numpy, pillow)
import os, sys
import numpy as np
from PIL import Image

WY = sys.argv[1]; os.makedirs(WY, exist_ok=True)
rng = np.random.default_rng(1944)


def szum(n, fx, fy, okt=4, trw=.55):
    """Szum bezszwowy n×n: fx, fy = liczba komórek na bok; 0…1."""
    w = np.zeros((n, n)); a = 1.
    for _ in range(okt):
        g = rng.random((fy, fx))
        u, v = np.arange(n) * fx / n, np.arange(n) * fy / n
        i, j = u.astype(int), v.astype(int); s, t = u - i, v - j; s, t = s * s * (3 - 2 * s), t * t * (3 - 2 * t)
        i1, j1 = (i + 1) % fx, (j + 1) % fy
        a0 = g[j][:, i] * (1 - s) + g[j][:, i1] * s; a1 = g[j1][:, i] * (1 - s) + g[j1][:, i1] * s
        w += a * (a0 * (1 - t)[:, None] + a1 * t[:, None]); a *= trw
        fx, fy = min(fx * 2, n), min(fy * 2, n)
    return (w - w.min()) / (w.max() - w.min())


def zapisz(nazwa, kolor, wys, sila):
    """kolor n×n albo n×n×3 (0…1), wys = wysokość do mapy normalnych (piksele)."""
    k = kolor if kolor.ndim == 3 else np.repeat(kolor[..., None], 3, 2)
    Image.fromarray((np.clip(k, 0, 1) * 255).astype(np.uint8)).save(f"{WY}/{nazwa}_kolor.jpg", quality=90)
    dx, dy = (np.roll(wys, -1, 1) - np.roll(wys, 1, 1)) * sila / 2, (np.roll(wys, -1, 0) - np.roll(wys, 1, 0)) * sila / 2
    nr = np.stack([-dx, dy, np.ones_like(dx)], 2); nr /= np.linalg.norm(nr, axis=2, keepdims=True)   # OpenGL: +Y w górę obrazu
    Image.fromarray(((nr * .5 + .5) * 255).astype(np.uint8)).save(f"{WY}/{nazwa}_normal.png")


def rgb(v, *c): return np.clip(v, 0, 1)[..., None] * np.array(c)[None, None]


# drewno: słoje wzdłuż V obrazu (deska = osobna ściana, więc bez szczelin w teksturze)
n = 512
sl = szum(n, 40, 2, 4, .7); drobne = szum(n, 128, 4, 3); pla = szum(n, 4, 3, 4)
w = .62 + .26 * sl + .12 * drobne
pek = szum(n, 90, 2, 2) > .86
w = w * (.86 + .22 * pla) - .22 * pek
zapisz("drewno", rgb(w, 1, .985, .96), sl * .7 + drobne * .3 - pek * .5, 3)

# blacha falista: 1 kafelek = 8 fal; fala 2 2/3 cala = 68 mm (jak w Quonsetach, skok przyjęty) → kafelek 0,54 m; fale biegną wzdłuż V
u = np.arange(n) / n; f = np.repeat((np.sin(u * 2 * np.pi * 8) * .5 + .5)[None], n, 0)
zac = szum(n, 24, 2, 4); rdza = np.clip(szum(n, 5, 4, 5) * 1.7 - 1.08, 0, 1) * (.4 + .6 * zac) * .3
k = rgb(.80 + .10 * zac - .10 * (1 - f), 1, 1, .98)
k = k * (1 - rdza[..., None]) + np.array([.52, .33, .20]) * rdza[..., None]
zapisz("blacha", k, f * 14, 1)

# farba na sklejce/płycie: gładka, zacieki, kurz
z1, z2 = szum(n, 18, 3, 4), szum(n, 5, 5, 5)
zapisz("farba", rgb(.86 + .09 * z2 - .10 * np.clip(z1 - .55, 0, 1) * 2, 1, .995, .98), szum(n, 60, 60, 3), 1.2)

# płótno namiotowe: splot + fałdy
x = np.arange(n); spl = (np.sin(x * 2 * np.pi * 64 / n)[None] * np.sin(x * 2 * np.pi * 64 / n)[:, None]) * .5 + .5
zapisz("plotno", rgb(.76 + .08 * spl + .16 * szum(n, 4, 4, 5), 1, .99, .95), spl * 1.0 + szum(n, 6, 3, 3) * 10, 1)

# tłuczony koral ubity: jasny, z grudkami i koleinami pyłu
n = 1024; g = szum(n, 90, 90, 3); g2 = szum(n, 9, 9, 5); km = np.clip(szum(n, 150, 150, 2) * 2.4 - 1.35, 0, 1)
zapisz("koral", rgb(.72 + .14 * g + .16 * g2 - .13 * km, 1, .965, .89), g * 4 + km * 5, 1)

# beton: raster płyt robi siatka, tu plamy i pory
b = szum(n, 7, 7, 6); por = szum(n, 200, 200, 2) > .87
zapisz("beton", rgb(.66 + .24 * b - .10 * por, 1, .99, .95), szum(n, 80, 80, 3) * 3 - por * 2, 1)

# metal malowany: prawie gładki, odpryski
n = 512; o = np.clip(szum(n, 30, 30, 4) * 3 - 2.35, 0, 1)
k = rgb(.88 + .08 * szum(n, 6, 6, 4), 1, 1, 1) * (1 - o[..., None]) + np.array([.42, .30, .22]) * o[..., None]
zapisz("metal", k, szum(n, 50, 50, 3) * 1.0 - o * 1.5, 1)
