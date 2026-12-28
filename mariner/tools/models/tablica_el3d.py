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
KREM = (232, 226, 203)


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
            P = np.vstack([t[0] for t in lista]); Nn = np.vstack([t[1] for t in lista]); ile = np.cumsum([0] + [len(t[0]) for t in lista[:-1]]); I = np.vstack([t[2].astype(int) + k for t, k in zip(lista, ile)])
            at = {}; uv = np.vstack([t[3] for t in lista]) if lista[0][3] is not None else None
            if m in farba: uv, st = uv_farby(P, Nn)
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
