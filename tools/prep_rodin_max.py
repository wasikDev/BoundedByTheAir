#!/usr/bin/env python3
"""Modele Rodin Gen-2.5-Max ze zdjęć użytkownika (2026-11-30) do gry.
Źródła: /mnt/project-files/rodin/partia_max/<nazwa>.glb. Uruchom z tools/:
  python3 prep_rodin_max.py [m2 norden wiezyczka lopata]
"""
import math, sys
import numpy as np
from PIL import Image, ImageEnhance
from rodin_max_prep import Rodin

SRC = "/mnt/project-files/rodin/partia_max/"
ROOT = "../assets/models/b17g/"


def rot_y(deg):
    c, s = math.cos(math.radians(deg)), math.sin(math.radians(deg))
    return np.array([[c, 0, s, 0], [0, 1, 0, 0], [-s, 0, c, 0], [0, 0, 0, 1.0]])


def m2():
    """Browning AN/M2 w układzie mg50_detail.glb (FlexibleGun): -Z strzał,
    oś lufy w (0, 0), wylot z = -0.88, długość 1.487 m. Rodin: beż -> oksyda."""
    r = Rodin(SRC + "m2.glb")
    r.simplify(14000, error=0.06)
    s = 1.487 / (r.V[:, 2].max() - r.V[:, 2].min())
    r.transform(rot_y(180) @ np.diag([s, s, s, 1.0]))
    muzzle = r.V[r.V[:, 2] < r.V[:, 2].min() + 0.05]
    r.V -= np.array([muzzle[:, 0].mean(), muzzle[:, 1].mean(), r.V[:, 2].min() + 0.88])
    dark = lambda im: ImageEnhance.Brightness(ImageEnhance.Color(im).enhance(0.25)).enhance(0.38)
    # węzeł "Prop_jacket": PoweredTurret bierze wylot z AABB "<prefiks>jacket" (oś ~0, przód = wylot)
    r.export(ROOT + "guns/mg50_rodin.glb", "Prop_jacket", tex=1024, recolor=dark, min_rough=0.45, metal_scale=0.8)


JOBS = {"m2": m2}


def norden():
    """Celownik Norden M-9 (głowica + stabilizator): okno optyki w -Z (przód
    samolotu), początek w środku podstawy na dole. Skala w grze dopasowana do
    celownika R75 (FuselageModel._rodin_norden)."""
    r = Rodin(SRC + "norden.glb")
    r.simplify(30000, error=0.02)
    lo, hi = r.V.min(0), r.V.max(0)
    r.V -= np.array([(lo[0] + hi[0]) / 2, lo[1], (lo[2] + hi[2]) / 2])
    r.export(ROOT + "details/norden_rodin.glb", "Norden_rodin", tex=1024, saturation=1.2, brightness=0.85, min_rough=0.5,
             metal_scale=0.7)


JOBS["norden"] = norden


def lopata():
    """Łopata Hamilton Standard: długa oś +Y od nasady (y = 0) do końcówki,
    1.6 m (śmigło 23E50 ma 3.5 m średnicy z piastą), cięciwa wzdłuż X,
    grubość wzdłuż Z. Rodin zrobił ją grubą jak kij (zdjęcie pod skosem):
    spłaszczona do ok. 6 cm, aluminium -> czarna farba, żółta końcówka zostaje."""
    r = Rodin(SRC + "lopata.glb")
    r.simplify(4000, error=0.02)
    lo, hi = r.V.min(0), r.V.max(0)
    s = 1.6 / (hi[1] - lo[1])
    r.V -= np.array([(lo[0] + hi[0]) / 2, lo[1], (lo[2] + hi[2]) / 2])
    r.V *= np.array([s * 0.85, s, s * 0.16])

    def paint(im):
        h, sat, v = [np.asarray(c, float) for c in im.convert("HSV").split()]
        grey = sat < 60  # aluminium -> czarna farba (B-17: czarne łopaty, żółte końcówki)
        v = np.where(grey, v * 0.11, v)
        return Image.merge("HSV", [Image.fromarray(c.astype(np.uint8)) for c in (h, sat, v)]).convert("RGB")
    r.export(ROOT + "exterior/r1820/lopata_hs.glb", "Lopata_rodin", tex=1024, recolor=paint, min_rough=0.6, metal_scale=0.3)


JOBS["lopata"] = lopata


def fotel():
    """Fotel pilota (wersja robocza): sam kubełek z poduszką. Zdjęcie miało obok
    wentylator (Rodin zrobił z niego koło), pedały i deskę za oparciem: wycięte
    po wysokości (pod siedziskiem) i kolorze (szare/białe = tło). Przód +Z
    (poduszka), początek w środku spodu siedziska."""
    r = Rodin(SRC + "fotel.glb")
    hsv = r.face_hsv()
    c = r.V[r.F].mean(1)
    r.keep((c[:, 1] > -0.12) & (hsv[:, 1] > 35))
    # najdłuższa spójna część (resztki deski i nóg odpadają)
    import scipy.sparse as sp, scipy.sparse.csgraph as cg
    q = np.round(r.V / 1e-5).astype(np.int64); _, inv = np.unique(q, axis=0, return_inverse=True); inv = inv.ravel()
    Fm = inv[r.F]; n = inv.max() + 1
    a = np.concatenate([Fm[:, 0], Fm[:, 1], Fm[:, 2]]); b = np.concatenate([Fm[:, 1], Fm[:, 2], Fm[:, 0]])
    _, lab = cg.connected_components(sp.coo_matrix((np.ones(len(a)), (a, b)), shape=(n, n)), directed=False)
    fl = lab[Fm[:, 0]]; cnt = np.bincount(fl)
    big = cnt >= 0.02 * len(r.F)
    r.keep(big[fl])
    r.simplify(20000, error=0.02)
    lo, hi = r.V.min(0), r.V.max(0)
    r.V -= np.array([(lo[0] + hi[0]) / 2, lo[1], (lo[2] + hi[2]) / 2])
    _back_plate(r)

    def olive(im):  # odnowiony niebieski z muzeum -> oliwkowa farba B-17
        h, sat, v = [np.asarray(c, float) for c in im.convert("HSV").split()]
        blue = (h > 110) & (h < 190)
        h = np.where(blue, 38.0, h); sat = np.where(blue, 110.0, sat); v = np.where(blue, v * 0.55, v)
        return Image.merge("HSV", [Image.fromarray(c.astype(np.uint8)) for c in (h, sat, v)]).convert("RGB")
    r.export(ROOT + "details/fotel_rodin.glb", "Fotel_rodin", tex=1024, recolor=olive, saturation=0.9, brightness=0.9, min_rough=0.6)


def _back_plate(r):
    """Tył oparcia z Rodin jest dziurawy (szare tło zdjęcia wycięte razem z
    deską): płyta pancerna za oparciem jak w B-17, w kolorze kubełka
    (UV wierzchołka oparcia), 1 cm za tyłem oparcia na dwóch wysokościach."""
    lo, hi = r.V.min(0), r.V.max(0)
    h = hi[1] - lo[1]
    pts = []
    for y in (hi[1] - 0.04 * h, lo[1] + 0.3 * h):
        band = r.V[np.abs(r.V[:, 1] - y) < 0.03 * h]
        band = band[band[:, 2] < np.percentile(band[:, 2], 40)]  # tylna część pasa (oparcie)
        x0, x1 = np.percentile(band[:, 0], 3), np.percentile(band[:, 0], 97)
        z = band[:, 2].min() - 0.01
        pts.append((x0, x1, y, z))
    (a0, a1, ya, za), (b0, b1, yb, zb) = pts
    corners = np.array([[a0, ya, za], [a1, ya, za], [b1, yb, zb], [b0, yb, zb]])
    k = len(r.V)
    back = r.V[(r.V[:, 1] > yb) & (r.V[:, 2] < np.percentile(r.V[:, 2], 30))]
    i = np.argmin(np.linalg.norm(r.V - back.mean(0), axis=1))
    r.V = np.vstack([r.V, corners])
    r.UV = np.vstack([r.UV, np.repeat(r.UV[i:i + 1], 4, 0)])
    r.F = np.vstack([r.F, [[k, k + 1, k + 2], [k, k + 2, k + 3], [k, k + 2, k + 1], [k, k + 3, k + 2]]])


JOBS["fotel"] = fotel


def worek():
    """Worek na łuski (Rodin Low, partia 6) wisiał pod karabinem, który Rodin
    dorobił: zostaje część pod lufą (oliwkowe płótno i łuski w środku)."""
    src = "/mnt/project-files/rodin/partia_6/"
    r = Rodin(src + "wiadro_lusek.glb")
    h = r.face_hsv(); c = r.V[r.F].mean(1)
    bag = (h[:, 0] >= 35) & (h[:, 0] < 70) & (h[:, 1] > 50) & (c[:, 1] < -0.15)
    z0, z1 = c[bag, 2].min(), c[bag, 2].max()
    r.keep((c[:, 1] < -0.10) & (c[:, 2] > z0 - 0.03) & (c[:, 2] < z1 + 0.03))
    r.export(src + "worek_lusek.glb", "worek_lusek", tex=2048)


JOBS["worek"] = worek


if __name__ == "__main__":
    for n in sys.argv[1:] or JOBS:
        JOBS[n]()
