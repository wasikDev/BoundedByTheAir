# M05.25 — pozostałe stanowiska i wyposażenie kadłuba w ogólnych bryłach (bez przyrządów i drobnych paneli).
# Miejsca: Z1 v2 (Z1_PLAN_WNETRZA.md, Z1_pozycje_147.csv — numery legendy s85 w opisach), przeliczone na kadłub M05
# bez wstawek (z < 6,40 bez zmian, 6,82–15,32 −0,42, dalej −0,84); pewność A/B/C z Z1, wymiary brył C, jeśli nie podano.
# Obiekty mają cechę "wnetrze" (węzeł WNETRZE w grze) i "stanowiska"=1 (skrypt usuwa je i tworzy od nowa).
#
# Uruchom: python -I m05_25_stanowiska.py -- WEJSCIE_M05_24.blend WYJSCIE.blend
import bpy, bmesh, sys, math, json
import numpy as np
from mathutils import Matrix, Vector

argv = sys.argv[sys.argv.index("--") + 1:]
bpy.ops.wm.open_mainfile(filepath=argv[0])
WY = argv[1]

H_LOTN, H_KUCH, H_GLOWNY, H_P1 = 2.25, 0.75, 1.05, 0.90

kol = bpy.data.collections["WNETRZE"]
for ob in list(kol.objects):
    if ob.get("stanowiska"):
        bpy.data.objects.remove(ob, do_unlink=True)
rodzic = bpy.data.objects.get("world")

nav = json.loads(bpy.data.objects["NAV_WNETRZE"]["nav"])
NS, NH, NW = np.array(nav["polszer"]["s"]), np.array(nav["polszer"]["h"]), np.array(nav["polszer"]["w"])


def sciana(s, h):
    """Półszerokość wnętrza (do wewnętrznej strony poszycia) na stacji s i wysokości h."""
    i = int(np.clip(np.searchsorted(NS, s) - 1, 0, len(NS) - 2))
    w = [np.interp(h, NH, NW[k]) for k in (i, i + 1)]
    t = (s - NS[i]) / (NS[i + 1] - NS[i])
    return float(w[0] * (1 - t) + w[1] * t)


def mat(nazwa, hexkol, rough=0.7, metal=0.0):
    m = bpy.data.materials.get(nazwa) or bpy.data.materials.new(nazwa)
    m.use_nodes = True
    b = m.node_tree.nodes.get("Principled BSDF")
    c = tuple((int(hexkol[i:i + 2], 16) / 255) ** 2.2 for i in (1, 3, 5))
    b.inputs["Base Color"].default_value = (*c, 1)
    b.inputs["Roughness"].default_value = rough
    b.inputs["Metallic"].default_value = metal
    m.diffuse_color = (*c, 1)
    return m


M_IG = mat("MAT_INT_InteriorGreen", "#6f7a4a")
M_CZARNY = mat("MAT_INT_CzarnyMat", "#1c1c1b", 0.8)
M_KHAKI = mat("MAT_INT_Khaki", "#86795a", 0.9)
M_AL = mat("MAT_INT_Aluminium", "#a7a9a6", 0.45, 0.8)
M_SKL = mat("MAT_INT_Sklejka", "#8a6c43", 0.6)
M_SZARY = mat("MAT_INT_SzaryRadio", "#3d4140", 0.6, 0.3)     # skrzynki radiowe (crackle black/szare, C)
M_CZERW = mat("MAT_INT_Gasnica", "#9b1c17", 0.5)
M_BIALY = mat("MAT_INT_Bialy", "#cfcac0", 0.5)                # toaleta, umywalka (C)
M_OLIWKA = mat("MAT_INT_Amunicja", "#4a4f2f", 0.7)            # skrzynki amunicji (C)


def W(x, s, h):
    return Vector((x, -s, h))


PRZ = []   # przeszkody dla chodzenia w grze: [x0, x1, s0, s1, h0, h1]


def skrzynka(bm, x0, x1, s0, s1, h0, h1, mi=0, p=False):
    if x0 > x1:
        x0, x1 = x1, x0
    if p:
        PRZ.append([round(v, 3) for v in (x0, x1, s0, s1, h0, h1)])
    r = bmesh.ops.create_cube(bm, size=1.0)
    vs = r["verts"]
    bmesh.ops.scale(bm, vec=(x1 - x0, s1 - s0, h1 - h0), verts=vs)
    bmesh.ops.translate(bm, vec=((x0 + x1) / 2, -(s0 + s1) / 2, (h0 + h1) / 2), verts=vs)
    for f in {f for v in vs for f in v.link_faces}:
        f.material_index = mi
    return vs


def rura(bm, a, b, r, seg=8, mi=0):
    a, b = Vector(a), Vector(b)
    d = b - a
    rr = bmesh.ops.create_cone(bm, cap_ends=True, segments=seg, radius1=r, radius2=r, depth=d.length)
    vs = rr["verts"]
    bmesh.ops.rotate(bm, cent=(0, 0, 0), matrix=Vector((0, 0, 1)).rotation_difference(d.normalized()).to_matrix(), verts=vs)
    bmesh.ops.translate(bm, vec=(a + b) / 2, verts=vs)
    for f in {f for v in vs for f in v.link_faces}:
        f.material_index = mi
    return vs


def przy_scianie(bm, strona, s0, s1, h0, h1, glebokosc, mi=0, odstep=0.01, p=True):
    """Skrzynka dosunięta do burty (strona −1 lewa, +1 prawa); szerokość burty liczona na środku wysokości."""
    w = min(sciana(s0, (h0 + h1) / 2), sciana(s1, (h0 + h1) / 2), sciana(s0, h0 + 0.02), sciana(s1, h0 + 0.02)) - odstep
    return skrzynka(bm, strona * w, strona * (w - glebokosc), s0, s1, h0, h1, mi, p=p)


def dodaj(nazwa, bm, material, opis):
    me = bpy.data.meshes.new(nazwa)
    bm.normal_update()
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(nazwa, me)
    kol.objects.link(ob)
    for m in (material if isinstance(material, list) else [material]):
        me.materials.append(m)
    ob["wnetrze"] = opis
    ob["stanowiska"] = 1
    if rodzic is not None:
        mw = ob.matrix_world.copy()
        ob.parent = rodzic
        ob.matrix_world = mw
    return ob


def punkt(nazwa, x, s, h, kier):
    """Pusty SEAT_<stanowisko>: punkt biodra (albo stania), lokalne −Y świata = kierunek patrzenia (kier w stopniach od przodu, + w prawo)."""
    e = bpy.data.objects.new(nazwa, None)
    kol.objects.link(e)
    e.empty_display_type = "SINGLE_ARROW"
    e.location = W(x, s, h)
    e.rotation_euler = (0, 0, -math.radians(kier))
    e["stanowiska"] = 1
    e["kier"] = kier


def stolek(bm, x, s, h0, h_siedz=0.45, r=0.19):
    """Fotel/stołek obrotowy: kolumna + siedzisko + niskie oparcie (C)."""
    PRZ.append([round(v, 3) for v in (x - 0.2, x + 0.2, s - 0.2, s + 0.2, h0, h0 + h_siedz)])
    rura(bm, (x, -s, h0), (x, -s, h0 + h_siedz - 0.06), 0.03, seg=10)
    rura(bm, (x, -s, h0 + h_siedz - 0.06), (x, -s, h0 + h_siedz), r, seg=16, mi=1)


# ============ pokład lotniczy (h 2,25): radio, radar, nawigator, mechanik ==================
# Radiooperator (22, 87, 102–108, 140, 145): prawa burta st. 4,5–5,4, twarzą w prawo [A s85 plan RADIO]
bm = bmesh.new()
przy_scianie(bm, +1, 4.45, 5.40, H_LOTN + 0.70, H_LOTN + 0.74, 0.50)        # blat stolika 87, h 0,72
przy_scianie(bm, +1, 4.45, 4.50, H_LOTN, H_LOTN + 0.70, 0.50)               # noga przednia
przy_scianie(bm, +1, 4.60, 5.40, H_LOTN + 0.74, H_LOTN + 1.45, 0.30, mi=1)  # szafa radiowa 102 i odbiorniki 103–108 nad blatem
przy_scianie(bm, +1, 5.05, 5.40, H_LOTN, H_LOTN + 0.70, 0.45, mi=1)         # skrzynka pod blatem (bęben anteny 23, przetwornica)
dodaj("STATION_radio", bm, [M_SKL, M_SZARY], "22/87/102–108 stolik i szafa radiooperatora, prawa burta st. 4,45–5,40 (A miejsce, C bryły)")
bm = bmesh.new()
stolek(bm, 0.42, 4.95, H_LOTN)
dodaj("CHAIR_radio", bm, [M_IG, M_KHAKI], "22 fotel radiooperatora (A)")
punkt("SEAT_radio", 0.42, 4.95, H_LOTN + 0.45, 90)

# Operator radaru (73, 144): lewa burta st. 4,30–4,90, twarzą w lewo [A s85 plan RADAR OP]
bm = bmesh.new()
przy_scianie(bm, -1, 4.30, 4.90, H_LOTN + 0.68, H_LOTN + 0.72, 0.42)
przy_scianie(bm, -1, 4.35, 4.85, H_LOTN + 0.72, H_LOTN + 1.25, 0.34, mi=1)  # konsola z ekranem ASG
przy_scianie(bm, -1, 4.30, 4.90, H_LOTN, H_LOTN + 0.68, 0.30, mi=1)         # odbiornik 144 pod blatem
dodaj("STATION_radar", bm, [M_SKL, M_SZARY], "73/144 konsola i odbiornik radaru, lewa burta st. 4,30–4,90 (A miejsce, C bryły)")
bm = bmesh.new()
stolek(bm, -0.42, 4.65, H_LOTN)
dodaj("CHAIR_radar", bm, [M_IG, M_KHAKI], "73 fotel operatora radaru (A)")
punkt("SEAT_radar", -0.42, 4.65, H_LOTN + 0.45, -90)

# Nawigator (82, 89, 122–124, 17, 19, 69, 118): lewa burta st. 5,15–6,05, stół 89 z mapą, twarzą w lewo [A]
bm = bmesh.new()
przy_scianie(bm, -1, 5.15, 6.05, H_LOTN + 0.74, H_LOTN + 0.78, 0.62)        # stół nawigacyjny 89
przy_scianie(bm, -1, 5.15, 5.20, H_LOTN, H_LOTN + 0.74, 0.62)
przy_scianie(bm, -1, 5.40, 6.05, H_LOTN + 0.78, H_LOTN + 1.15, 0.16, mi=1)  # tablica przyrządów 122, skrzynki 19/69
przy_scianie(bm, -1, 5.40, 6.05, H_LOTN + 1.35, H_LOTN + 1.38, 0.24)        # półki oktantu i książek 123/124
przy_scianie(bm, -1, 5.70, 6.05, H_LOTN, H_LOTN + 0.74, 0.40, mi=1)         # schowek sprzętu 17 pod stołem
dodaj("STATION_navigator", bm, [M_SKL, M_SZARY], "82/89/122–124/17/19/69 stół nawigacyjny, tablica, półki, lewa burta st. 5,15–6,05 (A miejsce, C bryły)")
bm = bmesh.new()
stolek(bm, -0.36, 5.60, H_LOTN)
dodaj("CHAIR_navigator", bm, [M_IG, M_KHAKI], "82 stołek nawigatora (A)")
punkt("SEAT_navigator", -0.36, 5.60, H_LOTN + 0.45, -90)

# Mechanik (90, 25, 120, 36, 119, 129, 30): koniec pokładu lotniczego, prawa strona, twarzą do tyłu [A AN]
bm = bmesh.new()
skrzynka(bm, 0.05, 1.05, 6.92, 7.06, H_LOTN, H_LOTN + 0.70, mi=0, p=True)            # szafka 119 pod tablicą
skrzynka(bm, 0.05, 1.00, 6.96, 7.06, H_LOTN + 0.70, H_LOTN + 1.55, mi=1)     # tablica przyrządów 25 i panel silników 120
skrzynka(bm, 0.10, 0.95, 6.80, 6.96, H_LOTN + 0.70, H_LOTN + 0.82, mi=1, p=True)     # kwadrant przepustnic mechanika (16) — pulpit
przy_scianie(bm, +1, 6.40, 6.85, H_LOTN, H_LOTN + 0.55, 0.22)                # butle tlenowe 30 / apteczka 129
dodaj("STATION_engineer", bm, [M_IG, M_CZARNY], "90/25/120/119 tablica mechanika na końcu pokładu lotniczego, pulpit, szafki (A miejsce, C bryły)")
bm = bmesh.new()
stolek(bm, 0.52, 6.62, H_LOTN)
dodaj("CHAIR_engineer", bm, [M_IG, M_KHAKI], "90 fotel mechanika, twarzą do tyłu (A)")
punkt("SEAT_engineer", 0.52, 6.62, H_LOTN + 0.45, 180)

# ============ kuchnia (h 0,75, pod pokładem lotniczym) ======================================
bm = bmesh.new()
przy_scianie(bm, -1, 3.55, 4.55, H_KUCH + 0.35, H_KUCH + 0.80, 0.35)         # szafka-blat na burcie (dno V za wąskie na szafkę od podłogi), zbiornik wody 28
przy_scianie(bm, -1, 3.60, 4.50, H_KUCH + 0.80, H_KUCH + 0.83, 0.35, mi=1)
przy_scianie(bm, -1, 3.10, 3.50, H_KUCH + 0.60, H_KUCH + 0.95, 0.30, mi=1)   # akumulator 52 (na półce, poza przejściem)
przy_scianie(bm, +1, 4.55, 5.55, H_KUCH + 0.35, H_KUCH + 1.05, 0.32, mi=1)   # przetwornice 101, nadajnik 145 na burcie
dodaj("GALLEY", bm, [M_IG, M_AL], "kuchnia: blat z kuchenką i zbiornikiem wody 28 (L), akumulator 52, przetwornice 101 i nadajnik 145 (P) (B miejsce, C bryły)")

# ============ P3: toaleta, umywalka, koje ===================================================
bm = bmesh.new()
skrzynka(bm, 0.45, 0.47, 7.20, 8.00, H_GLOWNY, H_GLOWNY + 1.80, p=True)              # ścianka kabiny toalety
skrzynka(bm, 0.47, sciana(7.6, 1.5) - 0.02, 7.98, 8.00, H_GLOWNY, H_GLOWNY + 1.80, p=True)
dodaj("LAV_WALL", bm, M_IG, "ścianka kabiny toalety, prawa strona st. 7,20–8,00 (C)")
bm = bmesh.new()
skrzynka(bm, 0.70, 1.05, 7.50, 7.90, H_GLOWNY, H_GLOWNY + 0.42)               # toaleta chemiczna 32
przy_scianie(bm, +1, 7.22, 7.45, H_GLOWNY + 0.75, H_GLOWNY + 0.90, 0.32)       # umywalka 31
dodaj("LAV", bm, M_BIALY, "32 toaleta chemiczna i 31 umywalka (A/B)")

KOJ_DL, KOJ_SZ = 1.90, 0.62
bm = bmesh.new()
bm2 = bmesh.new()
for s0 in (8.05, 10.05):                         # 2 przedziały koi (s85 BUNK ×4 na stronę; AN: 4 koje oficerskie)
    for zn in (-1, 1):
        for h in (1.30, 2.20):                  # dolna / górna (górna składa się w oparcie — 65)
            w = min(sciana(s0, h + 0.05), sciana(s0 + KOJ_DL, h + 0.05)) - 0.02
            x_w = zn * (w - KOJ_SZ)
            skrzynka(bm, zn * w, x_w, s0, s0 + KOJ_DL, h - 0.04, h, p=True)               # dno koi
            skrzynka(bm2, zn * (w - 0.02), zn * (w - KOJ_SZ + 0.02), s0 + 0.02, s0 + KOJ_DL - 0.02, h, h + 0.12)   # materac
            rura(bm, (x_w, -(s0 + KOJ_DL), H_GLOWNY), (x_w, -(s0 + KOJ_DL), 2.45), 0.017)  # słupki przy przejściu
            rura(bm, (x_w, -s0, H_GLOWNY), (x_w, -s0, 2.45), 0.017)
dodaj("BUNKS", bm, M_IG, "70/65 koje: 2 przedziały × 2 burty × dół (h 1,30) / góra (h 2,20), 190×62, st. 8,05–11,95; przejście 1,1 m (A ilość, B miejsce)")
dodaj("BUNKS_MATTRESS", bm2, M_KHAKI, "materace koi (C)")
bm = bmesh.new()
for zn in (-1, 1):
    przy_scianie(bm, zn, 9.96, 10.04, H_GLOWNY, 3.05, 0.65)                   # przegroda między przedziałami koi
dodaj("BUNKS_DIVIDER", bm, M_IG, "przegrody między przedziałami koi (C)")
bm = bmesh.new()
skrzynka(bm, -0.06, 0.06, 9.40, 9.50, H_GLOWNY, 3.10)                        # drabinka 85 do włazu na skrzydło
for k in range(7):
    skrzynka(bm, -0.22, 0.22, 9.42, 9.48, H_GLOWNY + 0.28 * (k + 1) - 0.02, H_GLOWNY + 0.28 * (k + 1))
dodaj("LADDER_85", bm, M_AL, "85 drabinka do włazu 27 na skrzydło, oś st. 9,45 (B)")

# ============ P4: stanowiska burtowe, amunicja, rozdzielnica ================================
S_WAIST = 14.33                                  # środek włazów burtowych H03 w modelu (Z1: 15,6 → 14,8)
bm = bmesh.new()
bm2 = bmesh.new()
for zn, nz in ((-1, "L"), (1, "P")):
    w = sciana(S_WAIST, 2.2)
    xs = zn * (w - 0.22)
    rura(bm, (xs, -S_WAIST, H_GLOWNY), (xs, -S_WAIST, 2.15), 0.035, seg=10)       # łoże km 38 (słupek)
    skrzynka(bm, xs - 0.06, xs + 0.06, S_WAIST - 0.10, S_WAIST + 0.10, 2.15, 2.25)  # kołyska
    PRZ.append([round(v, 3) for v in (xs - 0.05, xs + 0.05, S_WAIST - 0.05, S_WAIST + 0.05, H_GLOWNY, 2.25)])
    skrzynka(bm, zn * (w - 0.10), zn * (w - 0.75), S_WAIST + 0.25, S_WAIST + 0.75, H_GLOWNY, H_GLOWNY + 0.18)   # stopień 39
    przy_scianie(bm2, zn, S_WAIST + 0.50, S_WAIST + 0.95, H_GLOWNY + 0.55, H_GLOWNY + 0.93, 0.28)  # skrzynki amunicji 40 na półce przy burcie (dno wąskie)
    punkt(f"SEAT_waist_{nz}", zn * (w - 0.55), S_WAIST + 0.15, H_GLOWNY, 90 * zn)          # punkt stania strzelca
dodaj("STATION_waist", bm, M_IG, "38/39 łoża km burtowych i stopnie strzelców przy włazach 37 (A)")
dodaj("AMMO_waist", bm2, M_OLIWKA, "40 skrzynki amunicji .50 przy stanowiskach burtowych (B)")
bm = bmesh.new()
przy_scianie(bm, -1, 12.10, 12.55, H_GLOWNY + 0.60, H_GLOWNY + 1.45, 0.20)          # tylna rozdzielnica 43
przy_scianie(bm, -1, 12.55, 13.00, H_GLOWNY, H_GLOWNY + 0.60, 0.40)                 # destylator 44 / wytwornica dymu 142
dodaj("STATION_aft_electric", bm, M_SZARY, "43 tylna rozdzielnica, 44/142 destylator i wytwornica dymu, lewa burta P4 (B)")
bm = bmesh.new()
xg = -sciana(13.0, 1.6) + 0.09
rura(bm, (xg, -13.0, H_GLOWNY + 0.02), (xg, -13.0, H_GLOWNY + 0.47), 0.055, seg=14)
xg = 0.60
rura(bm, (xg, -7.05 + 0.15, H_LOTN + 0.02), (xg, -7.05 + 0.15, H_LOTN + 0.47), 0.055, seg=14)
dodaj("EXTINGUISHERS", bm, M_CZERW, "29/143 gaśnice: P4 lewa burta st. 13,0 i koniec pokładu lotniczego (B)")

# ============ P5: bieżnia amunicji do wieżyczki ogonowej, IFF ===============================
bm = bmesh.new()
prof = next(p["profil"] for p in nav["podlogi"] if p["nazwa"] == "FLOOR_pomost_76")
for (s0, h0), (s1, h1) in zip(prof[:-1], prof[1:]):
    if s0 < 16.6 or s1 > 22.4:
        continue
    skrzynka(bm, 0.26, 0.38, s0, s1, min(h0, h1), min(h0, h1) + 0.10)             # rynna z taśmą amunicyjną 133
dodaj("AMMO_TRACK_133", bm, M_AL, "133 bieżnia amunicji do wieżyczki ogonowej wzdłuż pomostu, prawa strona (A istnienie, C kształt)")
bm = bmesh.new()
przy_scianie(bm, -1, 18.10, 18.45, 2.10, 2.40, 0.20, p=False)  # nad głową w tunelu, nie blokuje
dodaj("IFF_138", bm, M_SZARY, "138 urządzenie IFF, lewa burta P5 (B)")

# ============ P1: bombardier ================================================================
bm = bmesh.new()
skrzynka(bm, -0.25, 0.25, 1.55, 2.00, H_P1, H_P1 + 0.06)                          # podkładka do klęczenia 91
dodaj("BOMBARDIER_PAD", bm, M_KHAKI, "91 podkładka bombardiera do klęczenia (A)")
bm = bmesh.new()
skrzynka(bm, -0.10, 0.10, 1.12, 1.40, H_P1, H_P1 + 0.32, mi=1)                   # celownik 8 nad klapą 75
przy_scianie(bm, -1, 1.10, 1.45, H_P1 + 0.45, H_P1 + 0.90, 0.12)                 # tablica bombardiera 95, interwałometr 94
przy_scianie(bm, +1, 1.15, 1.45, H_P1 + 0.45, H_P1 + 0.80, 0.10)                 # panel przełączników 96
dodaj("STATION_bombardier", bm, [M_CZARNY, M_SZARY], "8/94/95/96 celownik nad klapą 75, tablica i panel bombardiera (A miejsce, C bryły)")
punkt("SEAT_bombardier", 0.0, 1.70, H_P1 + 0.06, 0)

e = bpy.data.objects["NAV_WNETRZE"]
d = json.loads(e["nav"])
d["przeszkody_stanowiska"] = PRZ
e["nav"] = json.dumps(d, separators=(",", ":"))
print("przeszkody", len(PRZ))

tr = 0
for ob in kol.objects:
    if ob.get("stanowiska") and ob.type == "MESH":
        n = sum(len(p.vertices) - 2 for p in ob.data.polygons)
        tr += n
        print(f"{ob.name:24s} {n:6d} tr")
print("stanowiska razem", tr)
bpy.ops.wm.save_as_mainfile(filepath=WY)
print("zapisano", WY)
