#!/usr/bin/env python3
"""Tablica elektryczna mechanika PBM-3D (AN 01-35EE-1, rys. 15) z modelu GPT RC6B.

    python3 tablica_el3d.py PBM3D_TABLICA_EL3D.glb ../../game/assets

1. Ze STATION_FE.glb wycina starą tablicę (układ PBM-5, węzły PIV_FE_SW_*) i górny uchwyt klapy pod nią (miejsce na rączkę CO₂). Drugi przebieg niczego już nie wycina.
2. Zapisuje assets/stanowiska/TABLICA_EL3D.glb:
   - osie dźwigni, gałek i wskazówek dostają układ jak reszta stanowiska: lokalne X w lewo patrzącego, Y w górę, Z w głąb tablicy
     (obrót + wokół X podnosi dźwignię, obrót + wokół Z = zgodnie z zegarem dla patrzącego);
   - dwa daszki lampek nad L.H. i R.H., których w modelu GPT nie było (są na rys. 15);
   - tarcze pięciu mierników z podziałką. Zakresy i kąty = WskFE w KokpitMechanik.cs, zmieniać razem;
   - napis MAIN BUS przy dolnym położeniu przełącznika woltomierza;
   - podpisy tabliczek, które w modelu GPT były puste (PODPISY); źródło każdej nazwy: docs/STANOWISKO_MECHANIKA.md;
   - bez trzech map farby: materiały KP_* daje Kokpit.FarbyKokpitu.
Po mechanik_gpt.py trzeba puścić ten skrypt jeszcze raz.
"""
import io, math, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFont
from kokpit_1_0 import Glb, Pisarz

# układ rysunku tablicy: mm, x w prawo i y w dół od lewego górnego rogu, z od lica do mechanika
KAT = math.radians(9)
R = np.array([-math.cos(KAT), 0, -math.sin(KAT)]); D = np.array([0, -1.0, 0]); N = np.cross(D, R)
OS = np.stack([R, D, N])
def swiat(p): return np.array([.4165, 3.660, 6.945226]) + (np.asarray(p, float) - [152, 0, 0]) @ OS * .001
LOK = np.stack([-R, -D, -N])          # wiersze = osie lokalne ruchomych części w układzie samolotu
KWAT = [0.0, math.sin(-KAT / 2), 0.0, math.cos(-KAT / 2)]

ZEGARY = [  # węzeł wskazówki, środek tarczy (mm), zakres, liczby, drobne co, jednostka
    ("09", 47.7, 0, 150, (0, 50, 100, 150), 10, "AMPERES"), ("08", 99.7, 0, 300, (0, 100, 200, 300), 20, "AMPERES"),
    ("23", 151.7, 0, 30, (0, 10, 20, 30), 2, "VOLTS"), ("25", 202.8, 0, 300, (0, 100, 200, 300), 20, "AMPERES"),
    ("24", 252.9, -150, 150, (-150, 0, 150), 30, "AMPERES")]
SRODEK_Y, OS_WSK, PROM = 128.0, 3.4, 18.9     # oś wskazówki 3,4 mm pod środkiem tarczy
DASZKI = [(57, 25.5), (247, 25.5)]
FONT = "/usr/share/fonts/truetype/dejavu/DejaVuSansCondensed-Bold.ttf"
FONT_TABL = "/usr/share/fonts/opentype/urw-base35/NimbusSansNarrow-Bold.otf"     # krój napisów GPT (pakiet fonts-urw-base35)
KREM = (232, 226, 203)
KREM_TABL, CZERN_TABL = (241, 235, 211, 255), (24, 24, 21, 255)     # litery na czarnej i na jasnej płytce, jak w atlasie GPT
PXMM = 17     # rozdzielczość atlasu napisów, px na mm

# Podpisy dopisane do modelu: (wiersze, środek x, środek y, szerokość, wysokość, z nad licem, kolor), mm.
# Zmiana nazwy = zmiana też w KabinaObwody.cs (podpowiedź przy kursorze).
PODPISY = [(t, 36.8 + 20.8 * (n - 1), 285.8, 18.4, 9.0, 1.6, CZERN_TABL) for n, t in (     # MAIN BUS (29), pola 4–12
    (4, "GALLEY"), (5, "RADAR"), (6, "POWER/FWD HULL"), (7, "POWER/AFT HULL"), (8, "POWER/LEFT WING"), (9, "POWER/RIGHT WING"),
    (10, "RADIO/POWER"), (11, "GO-9/POWER"), (12, "BATTERY/BUS"))]
PODPISY += [(t, x, 568.0, 14.2, 7.0, .5, KREM_TABL) for x, t in (     # wyłączniki obwodów (22), górny rząd: U3, U4, U7–U11
    (58.4, "PANEL &/FLOOD LTS"), (74.5, "WING/FLAP"), (121.3, "CABIN/LIGHTS"), (137.1, "EXTERIOR/LIGHTS"), (168.1, "FLARE/RELEASE"),
    (183.6, "P.D.I. &/BOMBSIGHT"), (229.8, "INVERTER"))]
PODPISY += [(t, x, 612.0, 13.2 if t[:3] == "NAV" else 14.2, 7.0, z, k) for x, t, z, k in (     # dolny rząd: L6–L9 (L8 na jasnej płytce)
    (120.4, "AUX./GEN.", .5, KREM_TABL), (151.7, "NAVIGATOR'S/INSTR.", .5, KREM_TABL), (183.3, "INTER-/PHONE", 1.6, CZERN_TABL),
    (245.9, "ABA", .5, KREM_TABL))]
PODPISY += [(t, x, 645.2, 14.2, 7.0, .5, KREM_TABL) for x, t in ((261.0, "PROPELLER/POWER"), (276.3, "PITOT &/WIPERS"))]     # L10, L11: pod dźwigniami, bo wyżej zasłaniają je osłonki FUEL JETTISON
PODPISY += [("PROPELLER/POWER", 265.7, 376.3, 14.4, 7.1, 1.6, CZERN_TABL), ("LEFT", 247.8, 412.0, 14.4, 3.4, 1.6, CZERN_TABL), ("RIGHT", 265.7, 416.0, 14.4, 3.4, 1.6, CZERN_TABL),     # 32
            ("FUEL JETTISON", 271.3, 542.4, 30.0, 4.4, 1.6, CZERN_TABL), ("CENTER", 263.3, 547.6, 15.0, 3.4, 1.6, CZERN_TABL), ("AFTER HULL", 279.0, 547.6, 14.2, 3.4, 1.6, CZERN_TABL)]     # 36


def font(px): return ImageFont.truetype(FONT, px)


def tarcza(v0, v1, cyfry, drobne, jedn, bok=512, s=4):
    """Kwadrat 2·PROM: czarna tarcza, łuk ±45° wokół osi wskazówki, cyfry nad łukiem."""
    n = bok * s; k = n / (2 * PROM); im = Image.new("RGB", (n, n), (14, 16, 15)); d = ImageDraw.Draw(im)
    def p(a, r): a = math.radians(a); return (PROM + r * math.sin(a)) * k, (PROM + OS_WSK - r * math.cos(a)) * k
    kat = lambda v: -45 + 90 * (v - v0) / (v1 - v0)
    ox, oy = p(0, 0); r = 14.4 * k; d.arc([ox - r, oy - r, ox + r, oy + r], -135, -45, fill=KREM, width=round(.28 * k))
    for i in range(round((v1 - v0) / drobne) + 1): d.line([p(kat(v0 + i * drobne), 13.0), p(kat(v0 + i * drobne), 14.4)], fill=KREM, width=round(.26 * k))
    for v in cyfry:
        d.line([p(kat(v), 12.2), p(kat(v), 14.4)], fill=KREM, width=round(.5 * k))
        d.text(p(kat(v) * .97, 17.0), str(abs(v)), fill=KREM, font=font(round((3.0 if v1 > 99 else 3.4) * k)), anchor="mm")
    if v0 < 0: d.text((PROM * .62 * k, PROM * 1.22 * k), "DIS.", fill=KREM, font=font(round(2.4 * k)), anchor="mm"); d.text((PROM * 1.38 * k, PROM * 1.22 * k), "CHG.", fill=KREM, font=font(round(2.4 * k)), anchor="mm")
    d.text((PROM * k, PROM * 1.55 * k), jedn, fill=KREM, font=font(round(2.7 * k)), anchor="mm")
    return im.resize((bok, bok), Image.LANCZOS)


def podpis(tekst, szer, wys, kolor):
    """Napis w jednym albo dwóch wierszach; każdy wiersz sam dobiera wielkość liter do szerokości, jak na tabliczkach GPT."""
    W, H = round(szer * PXMM), round(wys * PXMM); im = Image.new("RGBA", (W, H), kolor[:3] + (0,)); d = ImageDraw.Draw(im); wiersze = tekst.split("/")
    for i, t in enumerate(wiersze):
        r = round(min(H * (.58 if len(wiersze) > 1 else 1), 5.3 * PXMM))
        while ImageFont.truetype(FONT_TABL, r).getlength(t) > W - 6: r -= 1
        d.text((W / 2, H * (i + .5) / len(wiersze) + .365 * r), t, font=ImageFont.truetype(FONT_TABL, r), fill=kolor, anchor="ms")     # wersaliki w środku wiersza
    return im


class Bryly:
    """Trójkąty w układzie rysunku dopisywane do prymitywu (węzeł, materiał)."""
    def __init__(s): s.t = {}
    def dodaj(s, wezel, mat, P, Nn, I, uv=None):
        P = swiat(P); Nn = np.asarray(Nn, float) @ OS; Nn /= np.linalg.norm(Nn, axis=1, keepdims=True); I = np.asarray(I).reshape(-1, 3).copy()
        zle = (np.cross(P[I[:, 1]] - P[I[:, 0]], P[I[:, 2]] - P[I[:, 0]]) * Nn[I].mean(1)).sum(1) < 0; I[zle] = I[zle][:, ::-1]
        s.t.setdefault((wezel, mat), []).append((P, Nn, I, uv))
    def obrot(s, wezel, mat, x, y, profil, k, a0=0.0, a1=2 * math.pi, dno=True):
        """Bryła obrotowa o osi z; profil = [(z, r), …]; dno = zaślepka na ostatnim pierścieniu."""
        a = np.linspace(a0, a1, k + 1); kier = np.c_[np.cos(a), np.sin(a), 0 * a]; j = np.arange(k)
        for (z0, r0), (z1, r1) in zip(profil, profil[1:]):
            P = np.vstack([kier * r0 + [x, y, z0], kier * r1 + [x, y, z1]]); Nn = kier * (z1 - z0) + [0, 0, r0 - r1]
            s.dodaj(wezel, mat, P, np.vstack([Nn, Nn]), np.c_[j, j + 1, j + k + 2, j, j + k + 2, j + k + 1])
        if dno:
            z, r = profil[-1]; s.dodaj(wezel, mat, np.vstack([kier * r + [x, y, z], [[x, y, z]]]), np.tile([0, 0, 1.0], (k + 2, 1)), np.c_[j, j + 1, np.full(k, k + 1)])


def daszek(b, x, y):
    """Lampka z daszkiem o wymiarach dziewięciu pozostałych: krążek, mleczna soczewka, półkopuła otwarta w dół."""
    b.obrot("EL3D_BAZA", "KP_gun", x, y, [(0, 8.5), (1.2, 8.5), (1.85, 7.6)], 20)
    b.obrot("EL3D_SZKLA", "FE_kosc", x, y + 1, [(2, 5), (6, 4.7), (7.5, 3.2)], 14)
    b.obrot("EL3D_BAZA", "KP_enamel", x, y + 1, [(1.6, 7.6), (6, 7.5), (9, 6.3), (11, 4), (12, .6)], 14, math.pi, 2 * math.pi, dno=False)
    b.obrot("EL3D_BAZA", "FEO_guma", x, y + 1, [(1.6, 7.2), (6, 7.1), (8.8, 5.9), (10.7, 3.7)], 14, math.pi, 2 * math.pi, dno=False)


def uv_farby(P, Nn):
    """UV i styczne farby kabiny (okres 0,56 m), ten sam wzór co w modelu GPT i kokpit_1_0.py."""
    x, y, z = P.T; uv = np.c_[(x + .74 * z + .103 * y) / .56, (-y + .65 * z - .28 * x) / .56]
    t = np.cross(Nn, [-.28, -1, .65]); t /= np.linalg.norm(t, axis=1, keepdims=True); t *= np.where(t @ [1, .103, .74] < 0, -1, 1)[:, None]
    return uv, np.c_[t, np.sign(np.cross(Nn, t) @ [-.28, -1, .65])]


def tablica(zrodlo, wyj):
    z, w = Glb(zrodlo), Pisarz(); g = z.g; mat = [m["name"] for m in g["materials"]]; b = Bryly()
    for x, y in DASZKI: daszek(b, x, y)
    # napis MAIN BUS w wolnym dole atlasu napisów
    atlas = Image.open(io.BytesIO(z.obraz(next(i for i, o in enumerate(g["images"]) if o["name"] == "EL3D_liternictwo")))).convert("RGBA")
    dol = atlas.getbbox()[3] + 8; assert dol + 80 < atlas.height; NW, NH = 15.0, 3.6; pw, ph = round(NW * 17), round(NH * 17)
    r = round(ph * .9)
    while font(r).getlength("MAIN BUS") > pw - 8: r -= 1
    ImageDraw.Draw(atlas).text((8 + pw / 2, dol + ph / 2), "MAIN BUS", font=font(r), fill=(241, 235, 211, 255), anchor="mm")
    q = np.array([[-1, -1], [1, -1], [1, 1], [-1, 1]]); czworo = [[0, 1, 2], [0, 2, 3]]
    b.dodaj("EL3D_NAPISY", "FEG_TABLICZKI", np.c_[150 + q[:, 0] * NW / 2, 253.6 + q[:, 1] * NH / 2, np.full(4, 1.7)], np.tile([0, 0, 1.0], (4, 1)), czworo,
            (np.array([[0, 0], [pw, 0], [pw, ph], [0, ph]]) + [8, dol]) / 2048)
    # podpisy pustych tabliczek: atlas przedłużony w dół, stare UV przeliczone niżej (SV)
    x, y, rzad, miejsca = 8, dol + ph + 12, 0, []
    for t, _, _, sz, wy, _, k in PODPISY:
        im = podpis(t, sz, wy, k)
        if x + im.width > 2040: x, y, rzad = 8, y + rzad + 12, 0
        miejsca.append((im, x, y)); x += im.width + 12; rzad = max(rzad, im.height)
    nowy = Image.new("RGBA", (2048, -(-(y + rzad + 8) // 256) * 256)); nowy.paste(atlas, (0, 0)); atlas = nowy; SV = np.array([1, 2048 / atlas.height])
    for (_, sx, sy, sz, wy, h, _), (im, x, y) in zip(PODPISY, miejsca):
        atlas.paste(im, (x, y))
        b.dodaj("EL3D_NAPISY", "FEG_TABLICZKI", np.c_[sx + q[:, 0] * sz / 2, sy + q[:, 1] * wy / 2, np.full(4, h)], np.tile([0, 0, 1.0], (4, 1)), czworo,
                (np.array([[0, 0], [im.width, 0], [im.width, im.height], [0, im.height]]) + [x, y]) / 2048)
    # tarcze
    pas = Image.new("RGB", (512 * 5, 512)); a = np.linspace(0, 2 * math.pi, 41)[:-1]; kolo = np.c_[np.cos(a), np.sin(a)]
    for i, (_, x, v0, v1, cyfry, drobne, jedn) in enumerate(ZEGARY):
        pas.paste(tarcza(v0, v1, cyfry, drobne, jedn), (512 * i, 0))
        b.dodaj("EL3D_TARCZE", "FEG_TARCZE", np.c_[x + kolo[:, 0] * PROM, SRODEK_Y + kolo[:, 1] * PROM, np.full(40, 3.12)], np.tile([0, 0, 1.0], (40, 1)),
                [[0, j, j + 1] for j in range(1, 39)], np.c_[(i + .5 + kolo[:, 0] * .498) / 5, .5 + kolo[:, 1] * .498])
    # materiały
    nowe = []
    for m in g["materials"]:
        p = {k: v for k, v in m["pbrMetallicRoughness"].items() if not k.endswith("Texture")}; n = {**{k: v for k, v in m.items() if k != "normalTexture"}, "pbrMetallicRoughness": p}
        if m["name"] == "FEG_TABLICZKI": p["baseColorTexture"] = {"index": 0}
        nowe.append(n)
    mat.append("FEG_TARCZE"); nowe.append({"name": "FEG_TARCZE", "pbrMetallicRoughness": {"baseColorTexture": {"index": 1}, "metallicFactor": 0, "roughnessFactor": .6}})
    farba = {"KP_black", "KP_enamel", "KP_gun", "KP_satin"}

    wezly, siatki = [], []
    for n in g["nodes"] + [{"name": "EL3D_TARCZE"}]:
        nazwa = n["name"]; ruch = nazwa.startswith(("PIV_", "NEEDLE_", "LAMP_")); o = np.array(n.get("translation", [0, 0, 0]), float); grupy = {}
        for q in g["meshes"][n["mesh"]]["primitives"] if "mesh" in n else []:
            A = {k: z.akc(i) for k, i in q["attributes"].items()}; grupy[mat[q["material"]]] = [(A["POSITION"] + o, A["NORMAL"], z.akc(q["indices"]).reshape(-1, 3), A.get("TEXCOORD_0") if mat[q["material"]] not in farba else None)]
        for (wz, m), lista in b.t.items():
            if wz == nazwa: grupy.setdefault(m, []).extend(lista)
        prym = []
        for m, lista in grupy.items():
            if m == "FEG_TABLICZKI":     # wspólny napis FUEL JETTISON zastępuje nowy, z nazwami zbiorników
                stary = np.linalg.norm(lista[0][0][lista[0][2]].mean(1) - swiat([271.3, 545, 1.6]), axis=1) < .012; assert stary.sum() == 2
                lista[0] = (*lista[0][:2], lista[0][2][~stary], lista[0][3])
            P = np.vstack([t[0] for t in lista]); Nn = np.vstack([t[1] for t in lista]); ile = np.cumsum([0] + [len(t[0]) for t in lista[:-1]]); I = np.vstack([t[2].astype(int) + k for t, k in zip(lista, ile)])
            at = {}; uv = np.vstack([t[3] for t in lista]) if lista[0][3] is not None else None
            if m in farba: uv, st = uv_farby(P, Nn)
            if m == "FEG_TABLICZKI": uv = uv * SV
            L = (P - o) @ LOK.T if ruch else P; Ln = Nn @ LOK.T if ruch else Nn
            at["POSITION"] = w.tab(L.astype("<f4"), "VEC3"); at["NORMAL"] = w.tab(Ln.astype("<f4"), "VEC3")
            if m in farba: at["TANGENT"] = w.tab((np.c_[st[:, :3] @ LOK.T, st[:, 3]] if ruch else st).astype("<f4"), "VEC4")
            if uv is not None: at["TEXCOORD_0"] = w.tab(uv.astype("<f4"), "VEC2")
            prym.append({"attributes": at, "indices": w.tab(I.reshape(-1, 1).astype("<u2" if len(P) < 65536 else "<u4"), "SCALAR", 34963), "material": mat.index(m)})
        nn = {"name": nazwa, "mesh": len(siatki)}
        if ruch: nn.update(translation=o.tolist(), rotation=KWAT)
        siatki.append({"name": nazwa, "primitives": prym}); wezly.append(nn)
    buf = io.BytesIO(); atlas.save(buf, "PNG"); buf2 = io.BytesIO(); pas.save(buf2, "PNG")
    obrazy = [{"name": "EL3D_NAPISY", "mimeType": "image/png", "bufferView": w.bajty(buf.getvalue())}, {"name": "EL3D_TARCZE", "mimeType": "image/png", "bufferView": w.bajty(buf2.getvalue())}]
    w.zapisz({"asset": {"version": "2.0", "generator": "tools/models/tablica_el3d.py"}, "scene": 0, "scenes": [{"nodes": list(range(len(wezly)))}], "nodes": wezly, "meshes": siatki,
              "materials": nowe, "images": obrazy, "samplers": [{"magFilter": 9729, "minFilter": 9987, "wrapS": 10497, "wrapT": 10497}],
              "textures": [{"source": i, "sampler": 0} for i in range(2)]}, wyj)
    print("tablica:", len(wezly), "węzłów,", sum(len(z2) for t in b.t.values() for z2 in [np.vstack([x[2] for x in t])]), "trójkątów dodanych")


def uchwyt_klapy(c):
    """Środki ścian górnego uchwytu klapy MAIN BUS pod tablicą (klapa skręcona o 9°): w tym miejscu gra wiesza rączkę CO₂ (KokpitAwarie.cs)."""
    dx, y, dz = c[:, 0] - .4145, c[:, 1], c[:, 2] - 7.009; przed = .156 * dx - .988 * dz; bok = -.988 * dx - .156 * dz
    return (abs(bok) < .075) & (abs(y - 2.745) < .03) & (przed > .0004) & (przed < .06)


def wytnij(plik, zbedny, maska):
    """STATION_FE.glb bez węzłów zbedny(nazwa) i bez ścian maska(trójkąty n×3×3, materiał) z brył zbiorczych; materiały i obrazy bez nieużywanych."""
    z, w = Glb(plik), Pisarz(); g = z.g
    nowy = {}; zostaje = []; usuniete = 0
    for i, n in enumerate(g["nodes"]):
        if not zbedny(n["name"]): nowy[i] = len(zostaje); zostaje.append(n)
    for n in zostaje:
        if "children" in n: n["children"] = [nowy[c] for c in n["children"] if c in nowy]
    siatki, uzyte = [], set()
    for n in zostaje:
        if "mesh" not in n: continue
        m = g["meshes"][n["mesh"]]; prym = []
        for q in m["primitives"]:
            I = z.akc(q["indices"]).reshape(-1, 3); A = {k: z.akc(i) for k, i in q["attributes"].items()}
            if n["name"] in ("STATION_FE_BAZA", "STATION_FE_DETAL"):
                assert "translation" not in n and "matrix" not in n
                w_pudle = maska(A["POSITION"][I], g["materials"][q["material"]]["name"])
                usuniete += w_pudle.sum(); I = I[~w_pudle]
            if not len(I): continue
            u, J = np.unique(I, return_inverse=True); at = {}
            for k, i in q["attributes"].items():
                a = g["accessors"][i]; at[k] = w.tab(A[k][u], a["type"], norm=a.get("normalized", False))
            uzyte.add(q["material"]); prym.append({**q, "attributes": at, "indices": w.tab(J.reshape(-1, 1).astype("<u2" if len(u) < 65536 else "<u4"), "SCALAR", 34963)})
        n["mesh"] = len(siatki); siatki.append({**m, "primitives": prym})
    # materiały, tekstury i obrazy bez nieużywanych (stary atlas wyłączników)
    mk = sorted(uzyte); mm = {s: i for i, s in enumerate(mk)}
    for s in siatki:
        for q in s["primitives"]: q["material"] = mm[q["material"]]
    materialy = [g["materials"][i] for i in mk]; tek, obr, obrazy, tekstury = {}, {}, [], []
    def przenies(d):
        for k, v in d.items():
            if k.endswith("Texture"):
                t = v["index"]
                if t not in tek:
                    s = g["textures"][t]["source"]
                    if s not in obr: obr[s] = len(obrazy); obrazy.append({**{k2: v2 for k2, v2 in g["images"][s].items() if k2 != "bufferView"}, "bufferView": w.bajty(z.obraz(s))})
                    tek[t] = len(tekstury); tekstury.append({**g["textures"][t], "source": obr[s]})
                v["index"] = tek[t]
            elif isinstance(v, dict): przenies(v)
    for m in materialy: przenies(m)
    w.zapisz({"asset": g["asset"], "scene": 0, "scenes": [{"nodes": [nowy[i] for i in g["scenes"][0]["nodes"] if i in nowy]}], "nodes": zostaje, "meshes": siatki, "materials": materialy, "images": obrazy, "samplers": g.get("samplers"), "textures": tekstury}, plik)
    print("STATION_FE: usunięto", usuniete, "ścian i", len(g["nodes"]) - len(zostaje), "węzłów; obrazy", [o["name"] for o in obrazy])


def wytnij_stara(plik):
    """Stara tablica przełączników: ściany w pudle tablicy i węzły PIV_FE_SW_*."""
    z = Glb(plik); g = z.g
    uchwyt = any(uchwyt_klapy(z.akc(q["attributes"]["POSITION"])[z.akc(q["indices"]).reshape(-1, 3)].mean(1)).any()
                 for n in g["nodes"] if n["name"] in ("STATION_FE_BAZA", "STATION_FE_DETAL") for q in g["meshes"][n["mesh"]]["primitives"])
    if not uchwyt and not any(n["name"].startswith("PIV_FE_SW_") for n in g["nodes"]): print("STATION_FE: stara tablica już wycięta"); return
    def maska(t, _):
        c = t.mean(1); x, y, s = c.T; return uchwyt_klapy(c) | (x > .25) & (x < .60) & (y > 2.93) & (y < 3.665) & (s > 6.85) & (s < 7.0)
    wytnij(plik, lambda n: n.startswith("PIV_FE_SW_"), maska)


if __name__ == "__main__":
    wytnij_stara(sys.argv[2] + "/stanowiska/STATION_FE.glb"); tablica(sys.argv[1], sys.argv[2] + "/stanowiska/TABLICA_EL3D.glb")
