# Nadruki (tabliczki z opisem) przy przełącznikach stanowisk załogi, które w modelach GPT nie mają napisu.
#
# Napęd ramy DZ (LOOP DRIVE) ma napis na własnej tarczy (naped_ramy_dz.py); w obecnym GLB tabliczka NADRUK_DZ_RAMA
# odpięta ręcznie od sceny (2026-12-13).
# Nie rusza modeli stanowisk: tworzy osobny NADRUKI_STANOWISK.glb (tabliczki + atlas napisów), który gra
# wczytuje razem z nimi. Puste tabliczki w atlasie mechanika wypełnia wcześniej nadruki_atlas_fe.py.
#
# Miejsce tabliczki:
#  1. płaszczyzna panelu = najbliższa nieruchoma ściana za przełącznikiem, przód = strona fotela,
#  2. obrys przełącznika (siatki pod jego pivotem) rzutowany na panel → tabliczka tuż pod nim
#     (3 mm odstępu), potem nad nim, potem z boków; krok 1,5 mm, aż 3 cm dalej,
#  3. warunki: płasko (raycast 5×3 punktów, ±1,5 mm, potem ±4 mm), nie zasłania napisu z modelu,
#     innej tabliczki ani części, widać ją z fotela (środek i rogi),
#  4. tabliczki w jednym rzędzie (ta sama płaszczyzna, wysokość ±8 mm) wyrównane do wspólnej wysokości,
#     jeśli to nadal spełnia warunki; litery mniejsze (5,5 → 4,5 → 3,6 mm), gdy miejsca brak.
#
# Użycie (bpy 5.3):
#   python3 -I nadruki_stanowisk.py -- <katalog assets/stanowiska> <wiz.json> <geometria.json> <wyjście.glb> [podgląd.json]
# wiz.json = lista elementów z gry: Godot ... -- --solo --wiz-json=plik (kotwice w układzie modelu x, h, s).

import bpy, bmesh, sys, json, math, os
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from PIL import Image, ImageDraw, ImageFont

argv = sys.argv[sys.argv.index("--") + 1:]
KAT, WIZ, GEO, WYJ = argv[:4]
PODGLAD = argv[4] if len(argv) > 4 else None

# * = opis przypuszczalny (brak źródła o przeznaczeniu albo o kolejności) — lista w docs/NADRUKI_STANOWISK.md
OBW = ["INVERTER", "COWL|FLAPS", "STARTER|RELAY", "POWER|BATTERY", "WING|FLAP", "AUX|GEN", "FWD HULL|PWR",
       "PROP|POWER", "FUEL|TRANSFER", "FUEL|GAGES", "PILOT|INSTR.", "RADIO|POWER", "FLARE|RELEASE",
       "PANEL &|FLOOD LTS", "PILOT|PANEL LTS", "CABIN|LIGHTS", "LANDING|LIGHTS", "L WING|PWR", "R WING|PWR",
       "AFT HULL|PWR", "NAV|INSTR.", "SPARE", "SPARE", "SPARE"]   # | = nowa linia          # AN 01-35ED-1 s. 3411–3460; kolejność *
NAPISY = {
    # mechanik (AN 01-35ED-1 rys. 27, 28)
    "FE_TOL_L": "OIL TEMP L", "FE_TOL_P": "OIL TEMP R",
    "FE_ODLODZ_REO": "ANTI-ICER", "FE_APU_ZAP": "APU IGN",
    "FE_TGAZ": "CARB AIR TEMP", "FE_TEST_PAL": "FUEL LOW TEST",
    "FE_PODSW_1": "PANEL LIGHT", "FE_PODSW_2": "PANEL LIGHT",
    "FE_TAPU": "APU OIL TEMP", "FE_TPOW": "FREE AIR TEMP",
    "FE_APU_LINKA": "APU STARTER - PULL",
    "FE_POKRETLO_37": "LIGHT SELECTOR",                                   # *
    **{f"FE_OBW_G{i}": OBW[i - 1] for i in range(1, 15)},
    **{f"FE_OBW_D{i}": OBW[13 + i] for i in range(1, 11)},
    # radio
    "RADIO_KLUCZ": "KEY", "RL24_PTT": "PRESS TO TALK",
    "GO9_ZAS": "FILAMENT", "GO9_KANAL": "CHANNEL", "GO9_PA": "P.A. TUNING",
    "GO9_ANT": "ANT. TUNING", "GO9_EMISJA": "EMISSION", "GO9_WN": "PLATE",
    "GO9_ANTENA": "ANTENNA", "RADIO_ANTENA_WL": "TRAILING ANT. REEL",
    "GO9_S1_DOL_1": "M.O. TUNING", "GO9_S1_DOL_2": "I.P.A. TUNING", "GO9_S1_DOL_3": "METER",          # *
    "GO9_S2_DOL_1": "PRESET 1", "GO9_S2_DOL_2": "PRESET 2", "GO9_S2_DOL_3": "PRESET 3",              # *
    "GO9_S3_GORA_1": "ANT. COUPLING", "GO9_S3_GORA_2": "LOADING", "GO9_S3_SROD_1": "P.A. BAND",      # *
    "GO9_S3_SROD_2": "M.O. BAND", "GO9_S3_ZAKRES": "BAND", "GO9_S3_DOL_1": "TONE",                  # *
    "GO9_S3_DOL_2": "SIDETONE", "GO9_S3_DOL_SW": "TEST",                                             # *
    # nawigator
    "NAV_KOMPAS_ZAS": "AMPLIFIER", "NAV_DEKLINACJA": "VARIATION", "NAV_SZUFLADA": "CHARTS",
    "NAV_DRZWICZKI": "STOWAGE",
    # radar
    "RADAR_ZAS": "POWER", "RADAR_NAD": "STBY - OPERATE", "RADAR_ANT": "ANT. SCAN",
    "RADAR_TRYB": "SRCH - BCN", "RADAR_ZAKRES": "RANGE", "RADAR_WZM": "GAIN",
    "RADAR_JASN": "INTENSITY", "RADAR_OSTR": "FOCUS", "RADAR_STROJ": "TUNING",
    "RADAR_SW_3": "RANGE MARKS", "RADAR_SW_5": "A.F.C.",                                             # *
    "RADAR_POKR_6": "S.T.C.", "RADAR_POKR_7": "BEACON GAIN", "RADAR_POKR_8": "MARKER INT.",           # *
    "RADAR_POKR_9": "SWEEP CENTER", "RADAR_POKR_10": "SECTOR", "RADAR_POKR_11": "DIAL LIGHT",          # *
}
PLIKI = {"mechanik": ["STATION_FE.glb", "STATION_APU.glb", "KONSTRUKCJA_MECHANIK.glb"],
         "radio": ["STATION_RADIO.glb"], "nawigator": ["STATION_NAV.glb"], "radar": ["STATION_RADAR.glb"]}
FOTEL = {"mechanik": "engineer", "radio": "radio", "nawigator": "navigator", "radar": "radar"}
WYSOKOSCI = {"radar": (0.0065, 0.0055, 0.0045)}       # wysokość liter [m] do wypróbowania po kolei
WYS_DOM = (0.0055, 0.0045, 0.0036)
WYS_GESTE = (0.0028, 0.0024)                        # gęsto upakowane wyłączniki obwodów
FONT = "/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf"
TLO, LITERY, RAMKA = (30, 31, 28, 255), (226, 220, 196, 255), (120, 118, 104, 255)
LAB = ("Label", "label", "ATLAS")

def M(p): return Vector((p[0], -p[2], p[1]))          # model (x, h, s) → Blender
def W(v): return [v.x, v.z, -v.y]

W_ATLASIE = {"FE_OBW_G12", "FE_OBW_G13", "FE_OBW_G14", "FE_OBW_D2", "FE_OBW_D3", "FE_OBW_D6"}   # nadruki_atlas_fe.py
wiz = [e for e in json.load(open(WIZ)) if e["id"] in NAPISY and e["id"] not in W_ATLASIE]
geo = json.load(open(GEO))
bpy.ops.wm.read_factory_settings(use_empty=True)
for st in PLIKI:
    for f in PLIKI[st]: bpy.ops.import_scene.gltf(filepath=os.path.join(KAT, f))
bpy.context.view_layer.update()

def ruchomy(o):
    while o:
        if o.name.startswith("PIV_"): return True
        o = o.parent
    return False

def drzewo(pred, tylko_napisy=False):
    v, t = [], []
    for o in bpy.data.objects:
        if o.type != "MESH" or not pred(o): continue
        me = o.data; me.calc_loop_triangles(); mw = o.matrix_world
        mats = me.materials
        for tr in me.loop_triangles:
            if tylko_napisy:
                m = mats[tr.material_index] if mats else None
                if not (m and any(k in m.name for k in LAB)): continue
            b = len(v); v += [mw @ me.vertices[i].co for i in tr.vertices]; t.append((b, b + 1, b + 2))
    return BVHTree.FromPolygons(v, t) if t else None

stale = drzewo(lambda o: not ruchomy(o))
wszystko = drzewo(lambda o: True)
napisy = drzewo(lambda o: True, tylko_napisy=True)

def obrys(nazwa, P, prawo, gora):
    """Zakres (u0, u1, v0, v1) siatek pod pivotem w płaszczyźnie panelu, względem kotwicy."""
    korz = [o for o in bpy.data.objects if o.name == nazwa or o.name.startswith(nazwa + ".")]
    us, vs = [0.0], [0.0]
    def zbierz(o):
        if o.type == "MESH":
            for w in o.data.vertices:
                q = o.matrix_world @ w.co - P
                us.append(q.dot(prawo)); vs.append(q.dot(gora))
        for c in o.children: zbierz(c)
    for k in korz: zbierz(k)
    return min(us), max(us), min(vs), max(vs)

def miejsce_ok(C, n, prawo, gora, szer, wys, oko, zajete, tol, bez_napisow=True):
    siatka = [(sx / 2, sy / 2) for sx in (-2, -1, 0, 1, 2) for sy in (-2, 0, 2)]
    gl = []
    for sx, sy in siatka:
        q = C + prawo * sx * (szer / 2 + 0.0015) + gora * sy * (wys / 2 + 0.0015)
        r = wszystko.ray_cast(q + n * 0.15, -n, 0.25)
        if r[0] is None: return None
        gl.append(n.dot(r[0]))
        if napisy and bez_napisow:
            rn = napisy.ray_cast(q + n * 0.15, -n, 0.25)
            if rn[0] is not None and abs(n.dot(rn[0]) - gl[-1]) < 0.0008 and abs(n.dot(rn[0]) - n.dot(C)) < 0.006:
                return None                                   # leży na napisie z modelu
    if max(gl) - min(gl) > tol: return None
    C = C - n * (n.dot(C) - max(gl)) + n * 0.0006
    for c2, g2, p2, s2, w2 in zajete:
        d = C - c2
        if abs(d.dot(p2)) < (szer + s2) / 2 + 0.002 and abs(d.dot(g2)) < (wys + w2) / 2 + 0.0015 and abs(d.dot(n)) < 0.02:
            return None
    for q in ((C, C + prawo * szer * 0.45, C - prawo * szer * 0.45) if bez_napisow else ()):   # widać z fotela
        k = q - oko
        if wszystko.ray_cast(oko, k.normalized(), k.length - 0.003)[0] is not None: return None
    return C

tabliczki, zajete, braki = [], [], []
for e in wiz:
    st, tekst = e["st"], NAPISY[e["id"]]
    P = M(e["p"])
    hit = stale.find_nearest(P, 0.25)
    if hit[0] is None: braki.append(e["id"]); continue
    n = hit[1].normalized()
    f = geo["siedziska"][FOTEL[st]]
    oko = M((f[0], f[1] + 0.78, f[2]))
    if n.dot(oko - hit[0]) < 0: n = -n
    # normalna panelu: najczęstsza wśród trafień w siatce ±3 cm (najbliższa ściana bywa tuleją przełącznika)
    a0 = n.orthogonal().normalized(); b0 = n.cross(a0)
    norm = []
    for i in range(-3, 4):
        for j in range(-3, 4):
            r = stale.ray_cast(hit[0] + a0 * i * 0.01 + b0 * j * 0.01 + n * 0.08, -n, 0.16)
            if r[0] is not None and r[1].dot(n) > 0.7: norm.append(r[1].normalized())
    if norm:
        n = max(norm, key=lambda m: sum(1 for k in norm if k.dot(m) > 0.996))
    gora = Vector((0, 0, 1)) - n * n.z
    if gora.length < 0.3: gora = (oko - hit[0]) - n * n.dot(oko - hit[0])     # panel poziomy: „góra” = od operatora
    gora.normalize(); prawo = gora.cross(n).normalized()
    d0 = n.dot(hit[0])
    u0, u1, v0, v1 = obrys(e["wezel"], P, prawo, gora)
    u0, u1, v0, v1 = max(u0, -0.04), min(u1, 0.04), max(v0, -0.04), min(v1, 0.04)
    wynik = None
    # ostatnia próba (gdy ciasno): mniejsze litery, dalej od przełącznika, wolno leżeć na pustej tabliczce modelu,
    # nie musi być widoczna z fotela (np. linka agregatu na suficie, szuflada pod stołem)
    for tol, hs, kmax, bn in ((0.0015, WYSOKOSCI.get(st, WYS_DOM), 21, True), (0.004, WYSOKOSCI.get(st, WYS_DOM), 21, True),
                              (0.006, (0.0036, 0.003), 35, False)):
        if e["id"].startswith("FE_OBW_"): hs = WYS_GESTE
        linie = tekst.split("|")
        for h in hs:
            szer, wys = max(map(len, linie)) * 0.64 * h + 1.4 * h, (1.9 + 1.15 * (len(linie) - 1)) * h
            for k in range(kmax):
                dd = 0.003 + k * 0.0015
                for C0 in (P + gora * (v0 - dd - wys / 2) + prawo * (u0 + u1) / 2,          # pod
                           P + gora * (v1 + dd + wys / 2) + prawo * (u0 + u1) / 2,          # nad
                           P + prawo * (u1 + dd + szer / 2), P + prawo * (u0 - dd - szer / 2)):
                    C0 = C0 - n * (n.dot(C0) - d0)
                    C = miejsce_ok(C0, n, prawo, gora, szer, wys, oko, zajete, tol, bn)
                    if C is not None: wynik = (C, h, szer, wys); break
                if wynik: break
            if wynik: break
        if wynik: break
    if not wynik: braki.append(e["id"]); continue
    C, h, szer, wys = wynik
    zajete.append((C, gora, prawo, szer, wys))
    tabliczki.append(dict(id=e["id"], st=st, tekst=tekst, C=C, n=n, gora=gora, prawo=prawo, szer=szer, wys=wys, h=h, oko=oko))

# wyrównanie rzędów: ta sama płaszczyzna, wysokość ±8 mm → wspólna (najniższa) wysokość, jeśli nadal wolno
for i, t in enumerate(tabliczki):
    rzad = [u for u in tabliczki if u["n"].dot(t["n"]) > 0.995 and abs(u["n"].dot(u["C"] - t["C"])) < 0.004
            and abs((u["C"] - t["C"]).dot(t["gora"])) < 0.008 and abs((u["C"] - t["C"]).dot(t["prawo"])) < 0.12]
    if len(rzad) < 2: continue
    cel = min((u["C"] - t["C"]).dot(t["gora"]) for u in rzad)
    if abs(cel) < 1e-4: continue
    C2 = t["C"] + t["gora"] * cel
    inne = [(u["C"], u["gora"], u["prawo"], u["szer"], u["wys"]) for u in tabliczki if u is not t]
    C3 = miejsce_ok(C2 - t["n"] * 0.0006, t["n"], t["prawo"], t["gora"], t["szer"], t["wys"], t["oko"], inne, 0.004)
    if C3 is not None: t["C"] = C3

# atlas
PX = 40
Wd = 2048; x = y = 0; rzad = 0; pola = []
for t in tabliczki:
    nl = len(t["tekst"].split("|"))
    ph = int(PX * (1.9 + 1.15 * (nl - 1))); pw = int(t["szer"] / t["wys"] * ph)
    if x + pw > Wd: x = 0; y += rzad + 4; rzad = 0
    pola.append((x, y, pw, ph)); x += pw + 4; rzad = max(rzad, ph)
H = 1 << max(6, math.ceil(math.log2(y + rzad + 4)))
img = Image.new("RGBA", (Wd, H), TLO); dr = ImageDraw.Draw(img)
for t, (px, py, pw, ph) in zip(tabliczki, pola):
    linie = t["tekst"].split("|")
    fn = ImageFont.truetype(FONT, PX)
    tw = max(dr.textlength(l, font=fn) for l in linie)
    fn = ImageFont.truetype(FONT, max(8, int(PX * min(1.0, (pw - PX * 0.9) / tw))))
    for k, l in enumerate(linie):
        dr.text((px + pw / 2, py + PX * (0.95 + 1.15 * k)), l, font=fn, fill=LITERY, anchor="mm")
    dr.rectangle([px + 3, py + 3, px + pw - 4, py + ph - 4], outline=RAMKA, width=2)
png = os.path.splitext(WYJ)[0] + "_atlas.png"; img.save(png)

for o in list(bpy.data.objects): bpy.data.objects.remove(o)
mat = bpy.data.materials.new("MAT_NADRUKI_STANOWISK")
nt = mat.node_tree; bsdf = nt.nodes["Principled BSDF"]
tex = nt.nodes.new("ShaderNodeTexImage"); tex.image = bpy.data.images.load(png)
nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"]); bsdf.inputs["Roughness"].default_value = 0.7
korzen = bpy.data.objects.new("NADRUKI_STANOWISK", None); bpy.context.scene.collection.objects.link(korzen)
for t, (px, py, pw, ph) in zip(tabliczki, pola):
    me = bpy.data.meshes.new("NADRUK_" + t["id"])
    C, g, p = t["C"], t["gora"], t["prawo"]
    me.from_pydata([C + p * sx * t["szer"] / 2 + g * sy * t["wys"] / 2 for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1))], [], [(0, 1, 2, 3)])
    u0, u1, v0, v1 = px / Wd, (px + pw) / Wd, 1 - (py + ph) / H, 1 - py / H
    uv = me.uv_layers.new()
    for i, ab in enumerate(((u0, v0), (u1, v0), (u1, v1), (u0, v1))): uv.data[i].uv = ab
    me.materials.append(mat)
    o = bpy.data.objects.new("NADRUK_" + t["id"], me); o.parent = korzen
    bpy.context.scene.collection.objects.link(o)
bpy.ops.export_scene.gltf(filepath=WYJ, export_format="GLB", export_apply=False)
print(f"tabliczek {len(tabliczki)} z {len(wiz)}; atlas {Wd}x{H}; bez miejsca: {', '.join(braki) or '-'}")
if PODGLAD:
    json.dump([dict(id=t["id"], st=t["st"], tekst=t["tekst"], C=W(t["C"]), n=W(t["n"]), h=t["h"]) for t in tabliczki], open(PODGLAD, "w"), indent=1)
