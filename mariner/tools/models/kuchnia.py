# Kuchnia pod pokładem lotniczym: kuchenka elektryczna z piekarnikiem, lodówka skrzyniowa, stół z ławką, półki, beczułka z wodą i naczynia (Claude, 2026-12-26).
#   python3 kuchnia.py [WYJSCIE.glb]     (numpy + embreex; układ modelu gry: x w prawo, y w górę od stępki, z od nosa do tyłu)
#
# Źródła: A = przekrój prasowy PBM (pbm3d/zrodla/PBM_cutaway_przekroj_wnetrza.png): kuchenka z dwoma palnikami, czterema pokrętłami i drzwiczkami
#   piekarnika przy tylnej grodzi, obok niższa skrzynia z klapą, przy prawej burcie długi wąski stół na cienkich nogach, za nim dwie półki
#   (u góry pudełka, niżej okrągłe talerze i garnki) i słupek; B = SAD s. 85 (GALLEY między wręgami 5 i 11); C = AN 01-35ED-1 rys. 2 poz. 18:
#   beczułka z wodą na półce w kuchni, 4,5 galona.
# D = założenia: wszystkie wymiary, kolory, kształt naczyń, ławka, miejsce beczułki na blacie po lewej, napisy na puszkach i paczkach.
# Farby KP_* bierze gra z kokpitu (Kokpit.FarbyKokpitu); nazwy, których kokpit nie ma, dostają własny kolor i te same mapy.
import json, os, struct, sys
import numpy as np
from siatka_glb import Siatka, lin

TU = os.path.dirname(os.path.abspath(__file__)); GRA = os.path.join(TU, "../../game/assets")
OUT = sys.argv[1] if len(sys.argv) > 1 else os.path.join(GRA, "stanowiska/KUCHNIA.glb")
RNG = np.random.default_rng(26)
#        nazwa: (sRGB, metal, szorstkość)
FARBY = {"KP_green": ((105, 121, 88), .18, .83), "KP_rail": ((103, 120, 88), .22, .68), "KP_flange": ((153, 161, 125), .25, .68), "KP_rivet": ((150, 156, 122), .34, .54),
         "KP_steel": ((161, 166, 162), .75, .33), "KP_satin": ((173, 173, 162), .7, .39), "KP_alloy": ((139, 148, 141), .77, .49), "KP_brass": ((170, 142, 89), .7, .42),
         "KP_bakelite": ((30, 33, 32), .12, .28), "KP_ox": ((48, 53, 54), .56, .46), "KP_rubber": ((28, 31, 31), .01, .84), "KP_canvas": ((210, 187, 135), 0, .89),
         "KP_hose": ((52, 48, 40), .11, .77), "KP_kuchnia": ((246, 246, 236), .02, .36), "KP_blat": ((226, 222, 200), .02, .55), "KP_beczulka": ((122, 86, 52), 0, .80),
         "KP_denko": ((78, 54, 34), 0, .85), "KP_karton": ((150, 124, 84), 0, .92), "KP_puszka": ((92, 98, 62), .10, .55), "KP_etykieta": ((158, 60, 42), 0, .75), "KP_papierK": ((206, 198, 170), 0, .88),
         "KU_emalia": ((224, 221, 208), 0, .22), "KU_rant": ((38, 52, 78), 0, .25), "KU_kawa": ((34, 20, 12), 0, .12), "KU_gulasz": ((112, 58, 28), 0, .35),
         "KU_grzalka": ((40, 38, 37), .35, .62), "KU_napis": ((222, 214, 188), 0, .7), "KU_czekolada": ((74, 48, 30), 0, .6)}

W = {}      # nazwa węzła -> (Siatka, oś obrotu / środek)
def wez(n, o=(0, 0, 0)): W[n] = (Siatka(), np.array(o, float)); return W[n][0]
B = wez("KU_BAZA"); D = wez("KU_DETAL")

PODL = .75
def K(S, m, x0, x1, h0, h1, z0, z1, f=.003, kr=None): S.klocek(m, ((x0 + x1) / 2, (h0 + h1) / 2, (z0 + z1) / 2), (x1 - x0, h1 - h0, z1 - z0), f, kr)
def toczony(S, m, c, prof, n=24):
    """bryła obrotowa wokół pionu: prof = [(promień, wysokość)]; ostre załamania dostają własne normalne"""
    c = np.asarray(c, float); a = np.arange(n + 1) * 2 * np.pi / n; k = np.c_[np.cos(a), np.zeros(n + 1), np.sin(a)]
    for (r0, h0), (r1, h1) in zip(prof[:-1], prof[1:]):
        nr = np.array([h1 - h0, r0 - r1]); nr = nr / max(np.linalg.norm(nr), 1e-9); N = k * nr[0] + np.array([0, nr[1], 0])
        P, Q = c + k * r0 + (0, h0, 0), c + k * r1 + (0, h1, 0)
        for i in range(n): S.quad(m, P[i], P[i + 1], Q[i + 1], Q[i], [N[i], N[i + 1], N[i + 1], N[i]])
def ucho(S, m, c, kat, r, h0, h1, wys, g=.0035):
    c = np.asarray(c, float); d = np.array([np.cos(kat), 0, np.sin(kat)]); t = np.linspace(-np.pi / 2, np.pi / 2, 9)
    S.rurka(m, [c + d * (r - .002 + wys * np.cos(q)) + (0, (h0 + h1) / 2 + (h1 - h0) / 2 * np.sin(q), 0) for q in t], g, 8)

# ---------------------------------------------------------------- kuchenka: przód do nosa, tył przy grodzi 11 (z 5,65)
X0, X1, Z0, Z1, HB = .02, .56, 5.145, 5.615, 1.63
K(B, "KP_kuchnia", X0, X1, PODL + .06, HB - .02, Z0 + .012, Z1, .010)
K(B, "KP_ox", X0 + .03, X1 - .03, PODL, PODL + .06, Z0 + .05, Z1 - .02, .002)                                    # cokół
K(B, "KP_kuchnia", X0 - .006, X1 + .006, HB - .020, HB, Z0 - .002, Z1, .008, "KP_steel")                          # płyta
for x in (X0 + .004, X1 - .004): D.rurka("KP_steel", [(x, HB, Z0 + .02), (x, HB + .055, Z0 + .02), (x, HB + .055, Z1 - .02), (x, HB, Z1 - .02)], .0045, 10)   # relingi sztormowe
D.rurka("KP_steel", [(X0 + .004, HB + .055, Z0 + .02), (X1 - .004, HB + .055, Z0 + .02)], .0045, 10)
K(B, "KP_kuchnia", X0, X1, HB, HB + .085, Z1 - .018, Z1, .005, "KP_steel")                                         # tylna ścianka
# panel z czterema pokrętłami
HP = 1.545
K(B, "KP_ox", X0 + .015, X1 - .015, HP - .040, HP + .040, Z0 + .002, Z0 + .016, .003)
GX = [X0 + .095, X0 + .200, X0 + .345, X0 + .450]           # 1 i 2 palniki, 3 i 4 piekarnik (nieczynny)
def galka(S, c):
    c = np.asarray(c, float); S.walec("KP_steel", c + (0, 0, 0), c - (0, 0, .004), .024, 28)
    S.walec("KP_bakelite", c - (0, 0, .004), c - (0, 0, .022), .019, 28, .0165, .003); S.klocek("KP_bakelite", c - (0, 0, .026), (.009, .036, .014), .003)
    S.klocek("KU_napis", c + (0, .012, -.0335), (.0025, .011, .0010), .0002)
for i, x in enumerate(GX):
    c = (x, HP, Z0 + .001)
    galka(wez(f"KU_GALKA_{i + 1}", c) if i < 2 else D, c)
    for k in range(4 if i < 2 else 6):                       # kreski położeń; patrzący stoi od strony nosa, więc obrót +θ idzie w jego prawo
        a = np.deg2rad(55 * k if i < 2 else 48 * k); r = np.array([-np.sin(a), np.cos(a), 0]); t = np.array([np.cos(a), np.sin(a), 0])
        D.klocek("KU_napis", np.array(c) + r * .030 + (0, 0, .0005), (.0016, .006, .0010), .0002, None, np.array([t, r, [0, 0, 1]]))
# drzwiczki piekarnika z ramą i klamką
K(B, "KP_kuchnia", X0 + .045, X1 - .045, .90, 1.475, Z0 - .006, Z0 + .014, .008)
for x0, x1, h0, h1 in ((X0 + .085, X1 - .085, 1.395, 1.415), (X0 + .085, X1 - .085, .960, .980), (X0 + .085, X0 + .105, .960, 1.415), (X1 - .105, X1 - .085, .960, 1.415)): K(D, "KP_kuchnia", x0, x1, h0, h1, Z0 - .012, Z0 - .004, .003)
D.rurka("KP_steel", [(X0 + .13, 1.445, Z0 - .004), (X0 + .13, 1.445, Z0 - .036), (X1 - .13, 1.445, Z0 - .036), (X1 - .13, 1.445, Z0 - .004)], .0065, 12)
for h in (1.02, 1.36): D.walec("KP_steel", (X0 + .040, h - .025, Z0 - .004), (X0 + .040, h + .025, Z0 - .004), .007, 12)     # zawiasy
for x in (X0 + .012, X1 - .012):
    for h in np.arange(.86, 1.50, .09): D.nit("KP_rivet", np.array([x, h, Z0 + .012]), (0, 0, -1), (1, 0, 0), .004)
# palniki: czarna misa i spirala grzejna
PAL = [(X0 + .145, Z0 + .215), (X0 + .395, Z0 + .215)]
for i, (x, z) in enumerate(PAL):
    toczony(B, "KP_steel", (x, HB, z), [(.108, 0), (.108, .005), (.098, .007), (.094, .003)], 36)
    toczony(B, "KP_ox", (x, HB, z), [(.094, .003), (.080, -.006), (0, -.007)], 36)
    S = wez(f"KU_PLYTKA_{i + 1}", (x, HB + .006, z)); a = np.linspace(0, 2 * np.pi * 4.25, 120); r = .020 + .066 * a / a[-1]
    S.rurka("KU_grzalka", np.c_[x + r * np.cos(a), np.full(120, HB + .0065), z + r * np.sin(a)], .0052, 8, True)
    for q in range(3):
        c, s = np.cos(q * 2 * np.pi / 3), np.sin(q * 2 * np.pi / 3); D.klocek("KP_steel", (x + .052 * c, HB + .0005, z + .052 * s), (.076, .004, .004), .0005, None, np.array([[c, 0, s], [0, 1, 0], [-s, 0, c]]))
HN = HB + .0125                                               # dno naczyń

# ---------------------------------------------------------------- imbryk i garnek
def imbryk(S, c):
    toczony(S, "KU_emalia", c, [(.066, 0), (.078, .003), (.080, .012), (.076, .060), (.062, .118), (.052, .140), (.052, .147)], 32)
    toczony(S, "KU_rant", c, [(.0525, .147), (.055, .150), (.0525, .153), (.046, .153)], 32)
    toczony(S, "KU_emalia", c, [(.050, .152), (.048, .158), (.030, .170), (.012, .174), (.012, .178)], 28); toczony(S, "KP_bakelite", c, [(.007, .176), (.009, .186), (.014, .190), (.013, .200), (0, .204)], 16)
    c = np.asarray(c, float); S.rurka("KU_emalia", [c + (-.070, .040, 0), c + (-.092, .062, 0), c + (-.108, .100, 0), c + (-.124, .142, 0), c + (-.134, .150, 0)], np.array([.021, .017, .013, .0095, .0095]), 14)
    ucho(S, "KU_rant", c, 0, .062, .030, .128, .052, .0055)
def garnek(S, c):
    toczony(S, "KP_satin", c, [(0, .001), (.088, .001), (.093, .008), (.094, .098), (.099, .100), (.099, .103), (.092, .103), (.090, .096), (.088, .030)], 36); toczony(S, "KU_gulasz", c, [(.0905, .070), (0, .072)], 30)
    for k in (0, np.pi): ucho(S, "KP_steel", np.asarray(c, float), k, .094, .062, .092, .030, .0045)
    # pokrywka uchylona, oparta o rant: widać, że coś jest w środku
    c = np.asarray(c, float); a = np.deg2rad(13); O = np.array([[np.cos(a), np.sin(a), 0], [-np.sin(a), np.cos(a), 0], [0, 0, 1]]); T = Siatka()
    toczony(T, "KP_satin", (0, 0, 0), [(.098, 0), (.098, .004), (.080, .012), (.020, .020), (0, .021)], 36); toczony(T, "KP_bakelite", (0, 0, 0), [(.006, .020), (.007, .030), (.015, .034), (.014, .042), (0, .045)], 16)
    for m, q in T.G.items(): S.G.setdefault(m, []).extend((p @ O + c + (.012, .125, 0), n @ O) for p, n in q)
ci, cg = (PAL[0][0], HN, PAL[0][1]), (PAL[1][0], HN, PAL[1][1])
imbryk(wez("KU_IMBRYK_SRODEK", (ci[0], HN + .08, ci[2])), ci); garnek(wez("KU_GARNEK_SRODEK", (cg[0], HN + .06, cg[2])), cg)

# ---------------------------------------------------------------- lodówka skrzyniowa z klapą obok kuchenki
L0, L1, LZ, LH = .580, .858, 5.175, 1.40
K(B, "KP_kuchnia", L0, L1, PODL, LH - .045, LZ, Z1, .008); K(B, "KP_kuchnia", L0 - .005, L1 + .005, LH - .042, LH, LZ - .008, Z1, .010)
D.rurka("KP_rubber", [(L0 + .004, LH - .0435, LZ - .002), (L1 - .004, LH - .0435, LZ - .002)], .003, 8)
D.klocek("KP_steel", ((L0 + L1) / 2, LH - .055, LZ - .010), (.040, .060, .010), .002); D.walec("KP_steel", ((L0 + L1) / 2, LH - .085, LZ - .012), ((L0 + L1) / 2, LH - .085, LZ - .030), .008, 14)
for x in (L0 + .06, L1 - .06): K(D, "KP_steel", x - .022, x + .022, LH - .004, LH + .004, Z1 - .055, Z1 - .005, .001)

# ---------------------------------------------------------------- stół przy prawej burcie i ławka za nim
T0, T1, S0, S1, TH = .43, .80, 3.42, 4.42, 1.46
K(B, "KP_blat", T0, T1, TH - .022, TH, S0, S1, .004, "KP_alloy")
for x0, x1, z0, z1 in ((T0 - .004, T0 + .006, S0, S1), (T0, T1, S0 - .004, S0 + .006), (T0, T1, S1 - .006, S1 + .004)): K(D, "KP_alloy", x0, x1, TH - .024, TH + .016, z0, z1, .002)    # rant, żeby nic nie zjechało
def dno(x, z):                                                # podłoga albo skos burty
    return max(PODL, float(H_burta(x, z)))
def H_burta(x, z):
    d = PR.odl(np.array([[x, TH - .1, z]]), np.array([[0., -1, 0]]))[0]; return TH - .1 - d if d < 2 else 0
NOGI = [(T0 + .035, z) for z in (S0 + .06, S1 - .06)] + [(T1 - .055, z) for z in (S0 + .06, S1 - .06)]

# ================================================================ promienie: poszycie i zacienienie
class Promienie:
    def __init__(s, tr):
        from embreex import rtcore_scene as rs
        from embreex.mesh_construction import TriangleMesh
        s.sc = rs.EmbreeScene(); s.m = TriangleMesh(s.sc, tr.astype(np.float32))
    def odl(s, o, d):
        r = s.sc.run(np.asarray(o, np.float32), np.asarray(d, np.float32), query="DISTANCE"); return np.where(r > 1e6, 1e9, r)
def siatki(plik, warunek):
    b = open(plik, "rb").read(); n = struct.unpack("<I", b[12:16])[0]; j = json.loads(b[20:20 + n]); d = b[28 + n:]
    def acc(i, k):
        a = j["accessors"][i]; v = j["bufferViews"][a["bufferView"]]; dt = {5126: np.float32, 5125: np.uint32, 5123: np.uint16}[a["componentType"]]
        st = v.get("byteStride", 0) or k * dt().itemsize; ix = (np.arange(a["count"])[:, None] * st + np.arange(k * dt().itemsize)[None]).ravel() + v.get("byteOffset", 0) + a.get("byteOffset", 0)
        return np.frombuffer(np.frombuffer(d, np.uint8)[ix].tobytes(), dt).reshape(-1, k)
    w = []
    for q in j["nodes"]:
        if "mesh" not in q or q.get("name", "").startswith(("PIV_", "RIG_", "FRG_", "WIEZ_", "WLAZ_")): continue
        for p in j["meshes"][q["mesh"]]["primitives"]:
            if not warunek(q.get("name", ""), j["materials"][p["material"]]["name"]): continue
            P = acc(p["attributes"]["POSITION"], 3).astype(float) + np.array(q.get("translation", [0, 0, 0])); T = P[acc(p["indices"], 1).ravel().reshape(-1, 3)]
            w.append(T[(T[:, :, 2].max(1) > 2.5) & (T[:, :, 2].min(1) < 6.2)])
    return np.concatenate(w)
PLIK = f"{GRA}/samolot/PBM3D_gra.glb"
POSZ = siatki(PLIK, lambda n, m: m in ("MAT_Hull", "MAT_HATCH_SEAM")); PR = Promienie(POSZ)
WSZ = siatki(PLIK, lambda n, m: True)
def burta(h, z, zn=1): return float(PR.odl([[0, h, z]], [[zn, 0, 0]])[0])

for x, z in NOGI:
    h = dno(x, z) + .004; D.rurka("KP_satin", [(x, h, z), (x, TH - .022, z)], .013, 14); toczony(D, "KP_rubber", (x, h, z), [(.020, 0), (.020, .012), (.014, .016)], 16); K(D, "KP_satin", x - .028, x + .028, TH - .028, TH - .022, z - .028, z + .028, .001)
for z in (S0 + .06, S1 - .06): D.rurka("KP_satin", [(T0 + .035, 1.18, z), (T1 - .055, 1.18, z)], .008, 10)
D.rurka("KP_satin", [(T0 + .035, 1.18, S0 + .06), (T0 + .035, 1.18, S1 - .06)], .008, 10)
# słupek od podłogi do stropu przed stołem (A), z kołnierzami
SX, SZ, STROP = T0 - .035, 3.92, 2.165
S_ = [(SX, PODL, SZ), (SX, STROP, SZ)]; B.rurka("KP_rail", S_, .019, 20)
for h, zn in ((PODL, 1), (STROP, -1)): B.walec("KP_flange", (SX, h, SZ), (SX, h + zn * .008, SZ), .042, 24); [D.nit("KP_rivet", np.array([SX + .031 * np.cos(a), h + zn * .008, SZ + .031 * np.sin(a)]), (0, zn, 0), (1, 0, 0)) for a in np.arange(6) * np.pi / 3]

# półki przy burcie: ramka z blachy, listwy przytrzymujące
P0, P1 = 3.36, 4.40
def polka(h, gl, m="KP_green"):
    x1 = min(burta(h, z) for z in np.linspace(P0, P1, 9)) - .034; x0 = x1 - gl
    K(B, m, x0, x1, h - .006, h, P0, P1, .001); K(B, "KP_rail", x0 - .004, x0, h - .022, h + .012, P0, P1, .001)
    D.rurka("KP_satin", [(x0 - .002, h + .050, P0 + .008), (x0 - .002, h + .050, P1 - .008)], .004, 8); return x0, x1
HD, HG, HT = 1.575, 1.855, 2.105
a0, a1 = polka(HD, .235); b0, b1 = polka(HG, .235); K(B, "KP_rail", b0, b1, HT, HT + .006, P0, P1, .001)
for z in (P0, (P0 + P1) / 2, P1):
    for h0, h1, x0, x1 in ((HD - .02, HG, a0, a1), (HG, HT, b0, b1)): K(B, "KP_green", x0, x1, h0, h1, z - .0015, z + .0015, .0004); K(B, "KP_rail", x0 - .004, x0 + .016, h0, h1, z - .009, z + .009, .001)
    for h in np.arange(HD + .02, HT, .045): D.nit("KP_rivet", np.array([b0 - .004, h, z]), (-1, 0, 0), (0, 0, 1), .003)
# dolna półka: talerze na sztorc, miski, kubki; górna: pudełka i puszki
zs = P0 + .045
for i in range(7):
    c = np.array([a0 + .125, HD + .108, zs + i * .024]); D.walec("KU_emalia", c, c + (0, 0, .007), .105, 32, .094, .002); D.rurka("KU_rant", [c + (0, 0, .001), c + (0, 0, .004)], .1058, 32)
for i in range(3): toczony(D, "KU_emalia" if i % 2 == 0 else "KP_satin", (a0 + .115, HD + i * .020, P0 + .325), [(.040, 0), (.052, .006), (.078, .046), (.081, .047), (.076, .046), (.045, .010), (0, .008)], 32)
def kubek(S, c, kawa=True, kat=0., n=24):
    toczony(S, "KU_emalia", c, [(0, .001), (.036, .001), (.039, .005), (.040, .078)], n); toczony(S, "KU_rant", c, [(.040, .078), (.0418, .080), (.040, .082), (.037, .080)], n); toczony(S, "KU_emalia", c, [(.0372, .080), (.0365, .010), (0, .008)], n)
    if kawa: toczony(S, "KU_kawa", c, [(.0368, .066), (0, .066)], n)
    ucho(S, "KU_rant", c, kat, .040, .018, .066, .026, .0038)
def menazka(S, c):
    toczony(S, "KP_satin", c, [(0, .001), (.066, .001), (.074, .008), (.078, .046), (.082, .048), (.076, .046), (.071, .012), (0, .010)], 30); toczony(S, "KU_gulasz", c, [(.0745, .034), (0, .038)], 24)
    c = np.asarray(c, float); r = np.random.default_rng(4)
    for i in range(9): a = r.uniform(0, 6.28); q = r.uniform(.01, .055); S.klocek("KU_gulasz" if i % 3 else "KP_blat", c + (q * np.cos(a), .038, q * np.sin(a)), (.016, .012, .014), .004)
    S.rurka("KP_steel", [c + (.060, .050, .05), c + (.075, .054, .065), c + (.120, .075, .100), c + (.150, .090, .125)], np.array([.010, .004, .003, .0055]), 8)      # łyżka
def czekolada(S, c):
    c = np.asarray(c, float); S.klocek("KU_czekolada", c + (0, .010, 0), (.052, .020, .104), .003); S.klocek("KP_papierK", c + (0, .010, 0), (.0528, .0208, .050), .003); S.klocek("KP_etykieta", c + (0, .0206, 0), (.040, .0006, .008), .0001)
for i, z in enumerate(np.linspace(P0 + .57, P1 - .06, 5)): kubek(D, (a0 + .075 + .06 * (i % 2), HD, z), False, .7 + i * 1.3)
z = P0 + .03; m_ = ["KP_karton", "KP_puszka", "KP_papierK"]; i = 0
while z < P0 + .50:                                           # pudełka jak na przekroju
    s = float(RNG.uniform(.095, .125)); h = float(RNG.uniform(.15, .20)); B.klocek(m_[i % 3], (b0 + .115, HG + h / 2, z + s / 2), (.17, h, s), .002)
    B.klocek("KP_papierK" if i % 3 != 2 else "KP_etykieta", (b0 + .029, HG + h * .55, z + s / 2), (.0015, h * .30, s * .62), .0003); z += s + .012; i += 1
z = P0 + .56
while z < P0 + .76:                                           # puszki (z nich jest gulasz)
    r = .037; h = float(RNG.choice([.100, .118])); c = (b0 + .070, HG, z + r)
    for q in range(2): c = (b0 + .062 + q * .080, HG, z + r); toczony(D, "KP_satin", c, [(r - .002, 0), (r, .002), (r, h - .002), (r - .002, h), (r - .004, h - .003), (0, h - .003)], 20); toczony(D, "KP_puszka" if q else "KP_etykieta", c, [(r + .0006, h * .14), (r + .0006, h * .86)], 20)
    z += 2 * r + .006
# skrzynka z racjami: czekolada
RX, RZ = b0 + .105, P1 - .125
for x0, x1, z0, z1 in ((RX - .085, RX + .085, RZ - .105, RZ - .099), (RX - .085, RX + .085, RZ + .099, RZ + .105), (RX - .085, RX - .079, RZ - .105, RZ + .105), (RX + .079, RX + .085, RZ - .105, RZ + .105)): K(B, "KP_karton", x0, x1, HG, HG + .058, z0, z1, .001)
K(B, "KP_karton", RX - .08, RX + .08, HG, HG + .003, RZ - .10, RZ + .10, .001)
K(D, "KP_papierK", RX - .0862, RX - .0850, HG + .012, HG + .048, RZ - .070, RZ + .070, .0002); K(D, "KP_etykieta", RX - .0868, RX - .0862, HG + .025, HG + .034, RZ - .055, RZ + .055, .0001)
for i in range(6):                                            # węzeł = dwie tabliczki, w grze znikają parami (KokpitKuchnia.cs)
    c = np.array([RX, HG + .004 + .0215 * (i // 2), RZ + (.049 if i % 2 else -.049)]); S = wez(f"KU_TABLICZKA_{i}", c)
    for zn in (-1, 1): czekolada(S, c + (zn * .0275, 0, 0))
wez("KU_RACJE_SRODEK", (RX, HG + .035, RZ))

# ławka: wąskie siedzisko wzdłuż burty, pod półką
LW = 1.12; lx1 = min(burta(LW, z) for z in np.linspace(S0, S1, 9)) - .036; lx0 = lx1 - .235
K(B, "KP_green", lx0, lx1, LW - .020, LW, S0 + .02, S1 - .02, .003)
K(B, "KP_canvas", lx0 + .004, lx1 - .004, LW, LW + .042, S0 + .03, S1 - .03, .016)
for z in (S0 + .10, (S0 + S1) / 2, S1 - .10): D.rurka("KP_rail", [(lx0 + .02, LW - .02, z), (burta(LW - .22, z) - .012, LW - .22, z)], .009, 10)

# na stole: dwa kubki i deska
kubek(D, (T0 + .115, TH, 4.05), False, 2.4); kubek(D, (T0 + .245, TH, 4.17), False, 4.1)
toczony(D, "KU_emalia", (T0 + .185, TH, 3.66), [(0, .002), (.090, .002), (.112, .014), (.114, .013), (.092, .0), (0, .0)], 36)
D.klocek("KP_steel", (T0 + .185, TH + .012, 3.655), (.008, .003, .17), .001)

# ---------------------------------------------------------------- blat po lewej: beczułka z wodą na podstawie, kran, deska z chlebem
BX, BZ, BH = -.955, 4.30, 1.585; R = .118                     # 4,5 galona = 17 l
for z in (BZ - .115, BZ + .115):
    B.klocek("KP_beczulka", (BX, BH + .020, z), (.250, .040, .030), .004)
    for zn in (-1, 1): B.klocek("KP_beczulka", (BX + zn * .098, BH + .055, z), (.040, .070, .030), .006)
cy = BH + .036 + R; zz = np.linspace(-.185, .185, 13); rr = R * (1 - .16 * (zz / .185) ** 2)
B.rurka("KP_beczulka", np.c_[np.full(13, BX), np.full(13, cy), BZ + zz], rr, 28)
for zn in (-1, 1): B.walec("KP_denko", (BX, cy, BZ + zn * .150), (BX, cy, BZ + zn * .172), R * .845, 28)
for zp in (-.165, -.085, .085, .165):
    r = R * (1 - .16 * (zp / .185) ** 2) + .0015; D.rurka("KP_satin", np.c_[np.full(3, BX), np.full(3, cy), BZ + zp + np.array([-.011, 0, .011])], np.array([r, r + .0012, r]), 28)
for k in np.arange(14) * 2 * np.pi / 14:                       # szpary między klepkami
    D.rurka("KP_ox", np.c_[BX + rr * np.cos(k), cy + rr * np.sin(k), BZ + zz], .0011, 4)
D.walec("KP_beczulka", (BX, cy + R - .002, BZ), (BX, cy + R + .016, BZ), .020, 18, .017)
kz = BZ - .172; kh = cy - .062
D.walec("KP_brass", (BX, kh, kz), (BX, kh, kz - .050), .0085, 14); D.walec("KP_brass", (BX, kh + .012, kz - .036), (BX, kh - .030, kz - .036), .0085, 14); D.klocek("KP_brass", (BX, kh + .020, kz - .036), (.044, .007, .010), .002)
kubek(D, (BX + .085, 1.581, BZ - .275), False, -.4)
K(D, "KP_beczulka", -1.05, -.84, 1.581, 1.597, 3.66, 3.92, .003)
D.rurka("KP_karton", [(-.945, 1.640, q) for q in np.linspace(3.690, 3.890, 11)], np.array([.012, .032, .042, .046, .047, .046, .047, .046, .042, .032, .012]), 18)
D.klocek("KP_steel", (-.868, 1.599, 3.80), (.022, .002, .15), .0006); D.klocek("KP_beczulka", (-.868, 1.602, 3.692), (.020, .012, .085), .004)
# fronty szafki pod blatem (było w szkielet_tylu.py)
for i in range(3):
    z = 3.72 + i * .33
    K(B, "KP_green", -.784, -.771, 1.140, 1.510, z - .150, z + .150, .004); D.rurka("KP_satin", [(-.772, 1.42, z - .05), (-.747, 1.42, z - .045), (-.747, 1.42, z + .045), (-.772, 1.42, z + .05)], .005, 10)
    for h in (1.18, 1.47): K(D, "KP_satin", -.773, -.766, h - .020, h + .020, z - .143, z - .117, .001)

# obudowy skrzyń, które stały tu gołe: akumulator po lewej (z odpowietrzeniem), przetwornica po prawej (z żaluzjami)
K(B, "KP_green", -1.13, -.808, 1.345, 1.665, 3.095, 3.505, .008); K(B, "KP_rail", -1.12, -.803, 1.668, 1.706, 3.090, 3.510, .008)
for z in (3.18, 3.42): D.klocek("KP_steel", (-.800, 1.655, z), (.008, .060, .026), .002); D.rurka("KP_satin", [(-.796, 1.630, z - .012), (-.785, 1.618, z - .012), (-.785, 1.618, z + .012), (-.796, 1.630, z + .012)], .0025, 8)
D.rurka("KP_hose", [(-1.00, 1.70, 3.16), (-1.00, 1.76, 3.16), (-1.03, 1.80, 3.13), (-1.05, 1.88, 3.10)], .011, 12)
K(B, "KP_green", .860, 1.120, 1.094, 1.806, 4.543, 5.557, .008)
for z in (4.80, 5.30):
    for h in np.arange(1.24, 1.52, .030): B.klocek("KP_ox", (.8595, h, z), (.002, .010, .300), .0003); D.klocek("KP_green", (.855, h + .010, z), (.014, .003, .310), .001)
for z in (4.565, 5.05, 5.535):
    for h in np.arange(1.13, 1.79, .073): D.nit("KP_rivet", np.array([.860, h, z]), (-1, 0, 0), (0, 0, 1), .004)
K(B, "KP_rail", .855, .862, 1.094, 1.125, 4.543, 5.557, .002); K(B, "KP_rail", .855, .862, 1.775, 1.806, 4.543, 5.557, .002)

# drugi stół (życzenie usera 2026-12-26): przy lewej burcie pod okienkiem, składany, z taboretem; na nim ślady życia (D)
U0, U1, V0, V1 = -1.115, -.735, 4.66, 5.50
K(B, "KP_beczulka", U0, U1, TH - .024, TH, V0, V1, .005)
for x0, x1, z0, z1 in ((U1 - .006, U1 + .004, V0, V1), (U0, U1, V0 - .004, V0 + .006), (U0, U1, V1 - .006, V1 + .004)): K(D, "KP_alloy", x0, x1, TH - .026, TH + .012, z0, z1, .002)
for z in (V0 + .08, V1 - .08):                                 # noga od przejścia i zastrzał do burty
    x = U1 - .035; h = max(PODL, H_burta(x, z)) + .004
    D.rurka("KP_satin", [(x, h, z), (x, TH - .024, z)], .013, 14); toczony(D, "KP_rubber", (x, h, z), [(.020, 0), (.020, .012), (.014, .016)], 16)
    xb = -(burta(1.17, z, -1) - .030); D.rurka("KP_rail", [(U1 - .10, TH - .026, z), (xb, 1.17, z)], .009, 10); K(D, "KP_flange", xb - .012, xb + .004, 1.13, 1.21, z - .03, z + .03, .002)
kubek(D, (-.84, TH, 4.84), True, 1.2); menazka(D, (-.90, TH, 5.06))
r_ = np.random.default_rng(7)
for i in range(9):                                             # karty: talia i kilka rozłożonych
    q = r_.uniform(-.5, .5) + i * .12; O = np.array([[np.cos(q), 0, np.sin(q)], [0, 1, 0], [-np.sin(q), 0, np.cos(q)]])
    D.klocek("KP_papierK", (-.83 - .028 * (i % 3) - r_.uniform(0, .02), TH + .0012 + i * .0009, 5.26 + .040 * (i // 3)), (.058, .0007, .088), .0002, None, O)
D.klocek("KP_etykieta", (-1.005, TH + .009, 5.36), (.060, .018, .090), .002)
K(D, "KP_papierK", -1.09, -.97, TH + .0002, TH + .005, 4.72, 4.90, .001); K(D, "KP_puszka", -1.085, -.975, TH + .005, TH + .011, 4.725, 4.895, .002)      # notes
TX, TZ, SH = -.830, 5.08, 1.195                                # taboret wsunięty pod blat
toczony(B, "KP_canvas", (TX, SH, TZ), [(.128, -.030), (.134, -.020), (.132, .004), (.110, .016), (0, .020)], 32); toczony(B, "KP_rail", (TX, SH, TZ), [(.0, -.034), (.124, -.034), (.130, -.026)], 32)
for q in np.arange(4) * np.pi / 2 + np.pi / 4:
    x, z = TX + .085 * np.cos(q), TZ + .115 * np.sin(q); h = max(PODL, H_burta(x, z)) + .004
    D.rurka("KP_satin", [(x, h, z), (TX + .070 * np.cos(q), SH - .032, TZ + .085 * np.sin(q))], .010, 12); toczony(D, "KP_rubber", (x, h, z), [(.015, 0), (.015, .012), (.011, .015)], 14)

# wzory do rąk: dno w zerze
kubek(wez("KU_WZOR_KUBEK"), (0, 0, 0), True, 0.); menazka(wez("KU_WZOR_MENAZKA"), (0, 0, 0)); czekolada(wez("KU_WZOR_CZEKOLADA"), (0, 0, 0))

# ================================================================ kontrola: nic nie wychodzi przez poszycie
for n, (S, _) in W.items():
    if n.startswith("KU_WZOR"): continue
    for m, q in S.G.items():
        P = np.concatenate([a for a, _ in q]); o = np.c_[np.zeros(len(P)), P[:, 1], P[:, 2]]; d = PR.odl(o, np.c_[np.sign(P[:, 0]), np.zeros((len(P), 2))]); zle = np.abs(P[:, 0]) > d - .004
        if zle.any(): print("PRZEZ POSZYCIE:", n, m, zle.sum(), "o", round(float((np.abs(P[:, 0]) - d)[zle].max()), 3), P[zle][0].round(2))

# ================================================================ zapis z UV farb i zacienieniem zakamarków w kolorze wierzchołków
def podziel(P, N, dl=.14):
    """duże czworokąty dzieli na kratkę, żeby cień z zakamarków miał gdzie leżeć"""
    a = max(np.linalg.norm(P[1] - P[0]), np.linalg.norm(P[2] - P[3])); b = max(np.linalg.norm(P[3] - P[0]), np.linalg.norm(P[2] - P[1])); na, nb = min(12, int(np.ceil(a / dl))), min(12, int(np.ceil(b / dl)))
    if na * nb <= 1: yield P, N; return
    f = lambda Q, u, v: (Q[0] * (1 - u) + Q[1] * u) * (1 - v) + (Q[3] * (1 - u) + Q[2] * u) * v
    for i in range(na):
        for j in range(nb):
            k = [(i / na, j / nb), ((i + 1) / na, j / nb), ((i + 1) / na, (j + 1) / nb), (i / na, (j + 1) / nb)]; yield np.array([f(P, *q) for q in k]), np.array([f(N, *q) for q in k])
def uv_farby(P): return (np.c_[P[:, 0] + .74 * P[:, 2] + .103 * P[:, 1], -P[:, 1] + .65 * P[:, 2] - .28 * P[:, 0]] / .56).astype(np.float32)   # jak kokpit_1_0.py
wlasne = [np.concatenate([a[[0, 1, 2, 0, 2, 3]].reshape(2, 3, 3) for q in S.G.values() for a, _ in q]) for n, (S, _) in W.items() if S.G and not n.startswith("KU_WZOR")]
cien = Promienie(np.concatenate(wlasne + [WSZ]))
def zacienienie(P, N, ile=48, zasieg=.22):
    w = np.zeros(len(P)); i = np.arange(ile) + .5; r = np.sqrt(i / ile); f = i * 2.399963; h = np.c_[r * np.cos(f), r * np.sin(f), np.sqrt(1 - r * r)]
    N = N / np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-9); a = np.where(np.abs(N[:, :1]) < .8, [[1., 0, 0]], [[0, 1., 0]]); t = np.cross(N, a); t /= np.maximum(np.linalg.norm(t, axis=1, keepdims=True), 1e-9); b = np.cross(N, t); o = P + N * .0012
    for q in h: k = cien.odl(o, t * q[0] + b * q[1] + N * q[2]); w += np.where(k < zasieg, (np.clip(k, 0, zasieg) / zasieg) ** .7, 1.)
    return w / ile

buf = bytearray(); bv = []; ac = []; mats = []; nr = {}; meshes = []; nodes = []; tr = 0
def tab(a, typ, cel=34962, norm=False):
    while len(buf) % 4: buf.append(0)
    bv.append({"buffer": 0, "byteOffset": len(buf), "byteLength": a.nbytes, "target": cel}); buf.extend(a.tobytes())
    ac.append({"bufferView": len(bv) - 1, "componentType": {"float32": 5126, "uint32": 5125, "uint8": 5121}[str(a.dtype)], "count": len(a), "type": typ, **({"normalized": True} if norm else {})})
    return len(ac) - 1
for n, (S, o) in W.items():
    w = {"name": n, "translation": o.tolist()}; pr = []
    for m, q in S.G.items():
        q = [p for a, b in q for p in podziel(a, b)]; P = np.concatenate([a for a, _ in q]); N = np.concatenate([b for _, b in q])
        s = np.ones(len(P)) if n.startswith("KU_WZOR") or m == "KU_grzalka" else zacienienie(P, N); c = .26 + .74 * np.clip(s * 1.06, 0, 1) ** 1.25
        klucz = np.round(np.c_[P - o, N * .1] * 20000).astype(np.int64); _, pier, odw = np.unique(klucz, axis=0, return_index=True, return_inverse=True)     # scalenie wspólnych wierzchołków
        c = np.bincount(odw.ravel(), c) / np.bincount(odw.ravel()); P, N = P[pier], N[pier]; I = (np.arange(len(q))[:, None] * 4 + [0, 1, 2, 0, 2, 3]).ravel(); I = odw.ravel()[I].astype(np.uint32); tr += len(I) // 3
        N = N / np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-9); L = (P - o).astype(np.float32)
        a = {"POSITION": tab(L, "VEC3")}; ac[-1].update(min=L.min(0).tolist(), max=L.max(0).tolist()); a["NORMAL"] = tab(N.astype(np.float32), "VEC3"); a["TEXCOORD_0"] = tab(uv_farby(P), "VEC2")
        a["COLOR_0"] = tab(np.c_[np.repeat(np.rint(c * 255)[:, None], 3, 1), np.full(len(P), 255)].astype(np.uint8), "VEC4", norm=True)
        if m not in nr: k, me, ro = FARBY[m]; nr[m] = len(mats); mats.append({"name": m, "doubleSided": True, "pbrMetallicRoughness": {"baseColorFactor": lin(k), "metallicFactor": me, "roughnessFactor": ro}})
        pr.append({"attributes": a, "indices": tab(I, "SCALAR", 34963), "material": nr[m]})
    if pr: w["mesh"] = len(meshes); meshes.append({"name": n, "primitives": pr})
    nodes.append(w)
while len(buf) % 4: buf.append(0)
j = {"asset": {"version": "2.0", "generator": "kuchnia.py"}, "scene": 0, "scenes": [{"nodes": list(range(len(nodes)))}], "nodes": nodes, "meshes": meshes, "materials": mats, "accessors": ac, "bufferViews": bv, "buffers": [{"byteLength": len(buf)}]}
js = json.dumps(j, separators=(",", ":")).encode(); js += b" " * (-len(js) % 4)
open(OUT, "wb").write(struct.pack("<III", 0x46546C67, 2, 28 + len(js) + len(buf)) + struct.pack("<II", len(js), 0x4E4F534A) + js + struct.pack("<II", len(buf), 0x004E4942) + bytes(buf))
print(OUT, "trojkaty", tr, "powierzchni", sum(len(m["primitives"]) for m in meshes), "MB", round(os.path.getsize(OUT) / 1e6, 2), "| polki x", round(a0, 2), round(a1, 2), "lawka", round(lx0, 2), round(lx1, 2))
