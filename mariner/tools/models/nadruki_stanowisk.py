# Nadruki (tabliczki z opisem) przy przełącznikach stanowisk załogi, które w modelach GPT nie mają napisu.
#
# Nie rusza modeli stanowisk: tworzy osobny NADRUKI_STANOWISK.glb (tabliczki + atlas napisów), który gra
# wczytuje razem z nimi. Miejsce tabliczki liczone samo: płaszczyzna panelu z najbliższej nieruchomej
# ściany za przełącznikiem, potem pierwsze wolne i płaskie miejsce pod / nad / obok (raycast w 5 punktach,
# bez nachodzenia na inne części, napisy z modelu i wcześniej położone tabliczki).
#
# Użycie (bpy 5.3):
#   python3 -I nadruki_stanowisk.py -- <katalog assets/stanowiska> <wiz.json> <geometria.json> <wyjście.glb> [podgląd.json]
# wiz.json = lista elementów z gry: Godot ... -- --solo --wiz-json=plik (kotwice w układzie modelu x, h, s).

import bpy, bmesh, sys, json, math, os
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree
from PIL import Image, ImageDraw, ImageFont

argv = sys.argv[sys.argv.index("--") + 1:]
KAT, WIZ, GEO, WYJ = argv[:4]
PODGLAD = argv[4] if len(argv) > 4 else None

# Wyłączniki obwodów FE_OBW_* (rys. 28-22) i pokrętła bez ustalonego przeznaczenia — bez tabliczek.
# Puste tabliczki atlasu mechanika (szyny, radio, chłodnice) wypełnia nadruki_atlas_fe.py.
# Napisy w stylu tabliczek z epoki (angielski, wersaliki). Brak id = bez tabliczki (ma napis w modelu
# albo przeznaczenie nieustalone).
NAPISY = {
    # mechanik (AN 01-35ED-1 rys. 27, 28)
    "FE_TOL_L": "OIL TEMP L", "FE_TOL_P": "OIL TEMP R",
    "FE_ODLODZ_REO": "DE-ICER", "FE_APU_ZAP": "APU IGN",
    "FE_TGAZ": "CARB AIR TEMP", "FE_TEST_PAL": "FUEL LOW TEST",
    "FE_PODSW_1": "PANEL LIGHT", "FE_PODSW_2": "PANEL LIGHT",
    "FE_TAPU": "APU OIL TEMP", "FE_TPOW": "FREE AIR TEMP",
    "FE_APU_LINKA": "APU STARTER - PULL",
    # radio
    "DZ_RAMA": "LOOP DRIVE",
    "GO9_ZAS": "FILAMENT", "GO9_KANAL": "CHANNEL", "GO9_PA": "P.A. TUNING",
    "GO9_ANT": "ANT. TUNING", "GO9_EMISJA": "EMISSION", "GO9_WN": "PLATE",
    "GO9_ANTENA": "ANTENNA", "RADIO_ANTENA_WL": "TRAILING ANT. REEL",
    # radar
    "RADAR_ZAS": "POWER", "RADAR_NAD": "STBY - OPERATE", "RADAR_ANT": "ANT. SCAN",
    "RADAR_TRYB": "SRCH - BCN", "RADAR_ZAKRES": "RANGE", "RADAR_WZM": "GAIN",
    "RADAR_JASN": "INTENSITY", "RADAR_OSTR": "FOCUS", "RADAR_STROJ": "TUNING",
}
PLIKI = {"mechanik": ["STATION_FE.glb", "STATION_APU.glb", "KONSTRUKCJA_MECHANIK.glb"],
         "radio": ["STATION_RADIO.glb"], "nawigator": ["STATION_NAV.glb"], "radar": ["STATION_RADAR.glb"]}
FOTEL = {"mechanik": "engineer", "radio": "radio", "nawigator": "navigator", "radar": "radar"}
WYS = {"radar": 0.0075}           # wysokość liter [m]; domyślnie
WYS_DOM = 0.0055
FONT = "/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf"
TLO, LITERY = (30, 31, 28, 255), (226, 220, 196, 255)

def M(p):  # model (x, h, s) → Blender
    return Vector((p[0], -p[2], p[1]))

wiz = [e for e in json.load(open(WIZ)) if e["id"] in NAPISY]
geo = json.load(open(GEO))
bpy.ops.wm.read_factory_settings(use_empty=True)
for st in PLIKI:
    for f in PLIKI[st]:
        bpy.ops.import_scene.gltf(filepath=os.path.join(KAT, f))
bpy.context.view_layer.update()

def ruchomy(o):
    while o:
        if o.name.startswith("PIV_"): return True
        o = o.parent
    return False

def bvh(pred):
    bm = bmesh.new()
    for o in bpy.data.objects:
        if o.type == "MESH" and pred(o):
            t = bmesh.new(); t.from_mesh(o.data); t.transform(o.matrix_world)
            me = bpy.data.meshes.new("t"); t.to_mesh(me); bm.from_mesh(me); t.free()
    return BVHTree.FromBMesh(bm), bm

stale, _ = bvh(lambda o: not ruchomy(o))
wszystko, _ = bvh(lambda o: True)
# istniejące napisy z modeli (materiały etykiet / atlasów) — nie zasłaniać
napisy_modelu = []
for o in bpy.data.objects:
    if o.type != "MESH": continue
    for poly in o.data.polygons:
        m = o.data.materials[poly.material_index] if o.data.materials else None
        if m and any(k in m.name for k in ("Label", "ATLAS", "label")):
            napisy_modelu.append(o.matrix_world @ poly.center)

font_cache = {}
def czcionka(px):
    if px not in font_cache: font_cache[px] = ImageFont.truetype(FONT, px)
    return font_cache[px]

PX = 48  # pikseli na wysokość litery w atlasie
tabliczki, zajete = [], []
for e in wiz:
    st, tekst = e["st"], NAPISY[e["id"]]
    h = WYS.get(st, WYS_DOM)
    P = M(e["p"])
    hit = stale.find_nearest(P, 0.25)
    if hit[0] is None: print("brak ściany:", e["id"]); continue
    n = hit[1].normalized()
    f = geo["siedziska"][FOTEL[st]]
    oko = M((f[0], f[1] + 0.78, f[2]))
    if n.dot(oko - hit[0]) < 0: n = -n
    gora = Vector((0, 0, 1)) - n * n.z
    if gora.length < 0.3: gora = (oko - hit[0]) - n * n.dot(oko - hit[0])  # panel poziomy: „góra” = od operatora
    gora.normalize()
    prawo = gora.cross(n).normalized()
    # płaszczyzna panelu w miejscu przełącznika
    d0 = n.dot(hit[0])
    szer = len(tekst) * 0.62 * h + 1.2 * h
    wys = 1.9 * h
    ok = None
    for k, tol in [(k, t) for t in (0.003, 0.008) for k in range(0, 10)]:
        for kier, kd in ((-gora, wys), (gora, wys), (prawo, szer), (-prawo, szer)):
            odl = 0.016 + kd / 2 + k * 0.004
            C = P + kier * odl
            C = C - n * (n.dot(C) - d0)
            siatka = [(sx / 2, sy / 2) for sx in (-2, -1, 0, 1, 2) for sy in (-2, 0, 2)]
            pkt = [C + prawo * sx * (szer / 2 + 0.002) + gora * sy * (wys / 2 + 0.002) for sx, sy in siatka]
            glebs = []
            for q in pkt:
                r = wszystko.ray_cast(q + n * 0.15, -n, 0.25)
                glebs.append(None if r[0] is None else n.dot(r[0]))
            if None in glebs: continue
            if max(glebs) - min(glebs) > tol: continue        # nierówno: zahacza o inną część
            if any((q - C).length < max(szer, wys) * 0.55 + 0.004 for q in napisy_modelu): continue
            if any((C - c2).length < (szer + s2) / 2 + 0.004 and abs((C - c2).dot(g2)) < (wys + w2) / 2 + 0.002 for c2, g2, s2, w2 in zajete): continue
            C = C - n * (n.dot(C) - max(glebs)) + n * 0.0006
            zasl = False                                      # widać z fotela? (środek i dwa rogi)
            for q in (C, C + prawo * szer * 0.45, C - prawo * szer * 0.45):
                kier_o = q - oko
                r = wszystko.ray_cast(oko, kier_o.normalized(), kier_o.length - 0.004)
                if r[0] is not None: zasl = True; break
            if zasl: continue
            ok = C; break
        if ok is not None: break
    if ok is None: print("brak miejsca:", e["id"], tekst); continue
    zajete.append((ok, gora, szer, wys))
    tabliczki.append(dict(id=e["id"], st=st, tekst=tekst, C=ok, n=n, gora=gora, prawo=prawo, szer=szer, wys=wys))

# atlas: rzędy tabliczek
W = 2048
x = y = 0; rzad = 0; pola = []
for t in tabliczki:
    pw, ph = int(t["szer"] / t["wys"] * PX * 1.9), int(PX * 1.9)
    if x + pw > W: x = 0; y += rzad + 4; rzad = 0
    pola.append((x, y, pw, ph)); x += pw + 4; rzad = max(rzad, ph)
H = 1 << max(6, math.ceil(math.log2(y + rzad + 4)))
img = Image.new("RGBA", (W, H), TLO)
dr = ImageDraw.Draw(img)
for t, (px, py, pw, ph) in zip(tabliczki, pola):
    dr.rectangle([px, py, px + pw - 1, py + ph - 1], fill=TLO)
    fn = czcionka(PX)
    tw = dr.textlength(t["tekst"], font=fn)
    sk = min(1.0, (pw - PX * 0.8) / tw)
    fn2 = czcionka(max(8, int(PX * sk)))
    dr.text((px + pw / 2, py + ph / 2), t["tekst"], font=fn2, fill=LITERY, anchor="mm")
    dr.rectangle([px + 3, py + 3, px + pw - 4, py + ph - 4], outline=(120, 118, 104, 255), width=2)
sciezka_png = os.path.splitext(WYJ)[0] + "_atlas.png"
img.save(sciezka_png)

# siatka
for o in list(bpy.data.objects): bpy.data.objects.remove(o)
mat = bpy.data.materials.new("MAT_NADRUKI_STANOWISK")
nt = mat.node_tree
bsdf = nt.nodes["Principled BSDF"]
tex = nt.nodes.new("ShaderNodeTexImage"); tex.image = bpy.data.images.load(sciezka_png)
nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
bsdf.inputs["Roughness"].default_value = 0.7
korzen = bpy.data.objects.new("NADRUKI_STANOWISK", None); bpy.context.scene.collection.objects.link(korzen)
for t, (px, py, pw, ph) in zip(tabliczki, pola):
    me = bpy.data.meshes.new("NADRUK_" + t["id"])
    C, g, p = t["C"], t["gora"], t["prawo"]
    v = [C + p * sx * t["szer"] / 2 + g * sy * t["wys"] / 2 for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    me.from_pydata(v, [], [(0, 1, 2, 3)])
    u0, u1 = px / W, (px + pw) / W
    v0, v1 = 1 - (py + ph) / H, 1 - py / H
    uv = me.uv_layers.new()
    for i, (a, b) in enumerate(((u0, v0), (u1, v0), (u1, v1), (u0, v1))): uv.data[i].uv = (a, b)
    if me.polygons[0].normal.dot(t["n"]) < 0: me.flip_normals()
    me.materials.append(mat)
    o = bpy.data.objects.new("NADRUK_" + t["id"], me); o.parent = korzen
    bpy.context.scene.collection.objects.link(o)
bpy.ops.export_scene.gltf(filepath=WYJ, export_format="GLB", export_apply=False)
print(f"tabliczek {len(tabliczki)} z {len(wiz)}; atlas {W}x{H}")
if PODGLAD:
    json.dump([dict(id=t["id"], st=t["st"], tekst=t["tekst"], C=[t["C"].x, t["C"].z, -t["C"].y], n=[t["n"].x, t["n"].z, -t["n"].y]) for t in tabliczki], open(PODGLAD, "w"), indent=1)
