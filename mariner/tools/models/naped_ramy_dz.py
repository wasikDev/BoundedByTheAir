# Napęd ramy radionamiernika DZ (LOOP DRIVE) jako osobny element pod sufitem przedziału radiooperatora.
#
# AN 01-35ED-1 rozdz. V par. 6 (1)(c): rama obrotowa siedzi w opływowej osłonie na dachu, „an extension drive for
# rotating the loop comes through the skin to within easy reach of the radio operator. On the lower end of the loop
# extension drive is the calibrated loop indicator from which bearings … can be read”.
# W modelu GPT napęd ramy był wcześniej podpięty pod dużą gałkę w skrzynce falomierza LM-7 (PIV_AUX_KNOB0) — to jest
# tarcza strojenia LM-7, więc napęd dostaje własny wał: rura z sufitu nad skrzynką DZ, nieruchoma tarcza z podziałką
# 0–360° (czytana od dołu, z fotela) i koło ręczne ze wskazówką na pivocie PIV_DZ_LOOP_DRIVE.
#
# Bez Blendera (numpy + PIL). Układ jak modele stanowisk: x w prawo (prawa burta), y w górę, z w tył (dziób = −z).
# Pivot ma obrót +90° wokół Z, więc jego lokalna oś X = pion; gra kręci nim Rx(0 … −359,9°) = w prawo patrząc z góry.
#
# Użycie: python3 -I naped_ramy_dz.py <wyjście.glb>

import sys, json, struct, io, math
import numpy as np
from PIL import Image, ImageDraw, ImageFont

WY = sys.argv[1]
X0, Z0 = 0.42, 4.93          # oś wału: nad skrzynką DZ (górna ścianka 3,647 m), przed oczami radiooperatora
SUFIT = 3.99                 # zmierzone promieniem w górę z PBM3D_gra.glb
H_TARCZA = 3.765             # spód tarczy z podziałką
H_KOLO = 3.745               # płaszczyzna koła ręcznego
FONT = "/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf"

def walec(r, y0, y1, n=24, dno=True, gora=True):
    v, f = [], []
    for i in range(n):
        a = 2 * math.pi * i / n
        v += [(r * math.cos(a), y0, r * math.sin(a)), (r * math.cos(a), y1, r * math.sin(a))]
    for i in range(n):
        j = (i + 1) % n
        f += [(2 * i, 2 * j, 2 * i + 1), (2 * j, 2 * j + 1, 2 * i + 1)]
    for y, dol in ((y0, True), (y1, False)):
        if (dol and not dno) or (not dol and not gora): continue
        c = len(v); v.append((0, y, 0))
        for i in range(n):
            j = (i + 1) % n
            f.append((c, 2 * j + (0 if dol else 1), 2 * i + (0 if dol else 1)) if dol else (c, 2 * i + 1, 2 * j + 1))
    return np.array(v, float), np.array(f)

def torus(R, r, n=40, m=10):
    v, f = [], []
    for i in range(n):
        a = 2 * math.pi * i / n
        for k in range(m):
            b = 2 * math.pi * k / m
            v.append(((R + r * math.cos(b)) * math.cos(a), r * math.sin(b), (R + r * math.cos(b)) * math.sin(a)))
    for i in range(n):
        for k in range(m):
            a, b = i * m + k, ((i + 1) % n) * m + k
            c, d = i * m + (k + 1) % m, ((i + 1) % n) * m + (k + 1) % m
            f += [(a, c, b), (b, c, d)]
    return np.array(v, float), np.array(f)

def prost(sx, sy, sz):
    v = np.array([(x, y, z) for x in (-sx / 2, sx / 2) for y in (-sy / 2, sy / 2) for z in (-sz / 2, sz / 2)], float)
    f = np.array([(0, 1, 3), (0, 3, 2), (4, 6, 7), (4, 7, 5), (0, 4, 5), (0, 5, 1), (2, 3, 7), (2, 7, 6), (0, 2, 6), (0, 6, 4), (1, 5, 7), (1, 7, 3)])
    return v, f

def przes(vf, dx=0, dy=0, dz=0): return vf[0] + (dx, dy, dz), vf[1]

def obrotY(vf, kat):
    c, s = math.cos(kat), math.sin(kat)
    R = np.array([[c, 0, s], [0, 1, 0], [-s, 0, c]])
    return vf[0] @ R.T, vf[1]

def zlacz(*cz):
    v, f, o = [], [], 0
    for a, b in cz: v.append(a); f.append(b + o); o += len(a)
    return np.vstack(v), np.vstack(f)

def normalne(v, f):
    n = np.zeros_like(v)
    fn = np.cross(v[f[:, 1]] - v[f[:, 0]], v[f[:, 2]] - v[f[:, 0]])
    for k in range(3): np.add.at(n, f[:, k], fn)
    return n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9)

def plaskie(v, f):
    """Każdy trójkąt osobno (ostre krawędzie)."""
    v2 = v[f.reshape(-1)]; f2 = np.arange(len(v2)).reshape(-1, 3)
    return v2, f2

# ---------------- tarcza z podziałką (nieruchoma, czytana od dołu) ----------------
R_WEW, R_ZEW = 0.050, 0.092
N = 2048
img = Image.new("RGB", (N, N), (24, 24, 22))
dr = ImageDraw.Draw(img)
c0 = N / 2; skala = (N / 2 - 8) / R_ZEW

def px(dx, dz):
    # widok od dołu z fotela (patrzy w +x): dalsza krawędź = +x (prawa burta, 90°), lewo = −z (dziób, 0°);
    # obraz rysowany tak, jak się go czyta od dołu (sprawdzone zrzutem z fotela w grze)
    return c0 - dz * skala, c0 - dx * skala

def kierunek(nam):   # namiar względny [°, w prawo od dziobu] → (dx, dz) w płaszczyźnie poziomej
    a = math.radians(nam); return math.sin(a), -math.cos(a)

dr.ellipse([c0 - R_ZEW * skala, c0 - R_ZEW * skala, c0 + R_ZEW * skala, c0 + R_ZEW * skala], fill=(30, 31, 28), outline=(150, 146, 128), width=6)
for st in range(0, 360, 5):
    dx, dz = kierunek(st)
    dl = 0.014 if st % 30 == 0 else 0.009 if st % 10 == 0 else 0.005
    a, b = px(dx * R_ZEW * 0.985, dz * R_ZEW * 0.985), px(dx * (R_ZEW * 0.985 - dl), dz * (R_ZEW * 0.985 - dl))
    dr.line([a, b], fill=(226, 220, 196), width=10 if st % 30 == 0 else 6)
def napis(xy, t, f):
    """Napis odbity w poziomie: po odwróceniu całej tarczy (niżej) i widoku od spodu czyta się prosto z fotela."""
    w, h = int(dr.textlength(t, font=f)) + 8, f.size + 24
    m = Image.new("L", (w, h), 0); ImageDraw.Draw(m).text((w / 2, h / 2), t, font=f, fill=255, anchor="mm")
    m = m.transpose(Image.FLIP_LEFT_RIGHT)
    img.paste((226, 220, 196), (int(xy[0] - w / 2), int(xy[1] - h / 2)), m)

f_dz = ImageFont.truetype(FONT, 92)
for st in range(0, 360, 30):
    dx, dz = kierunek(st)
    r = R_ZEW - 0.026
    t = {0: "0", 90: "90", 180: "180", 270: "270"}.get(st, str(st // 10))
    napis(px(dx * r, dz * r), t, f_dz)
f_m = ImageFont.truetype(FONT, 54)
dx, dz = kierunek(180); r = R_WEW + 0.010
napis(px(dx * r, dz * r), "LOOP DRIVE", f_m)
dx, dz = kierunek(0)
napis(px(dx * r, dz * r), "BOW", f_m)
dr.ellipse([c0 - R_WEW * skala, c0 - R_WEW * skala, c0 + R_WEW * skala, c0 + R_WEW * skala], fill=(18, 18, 16))
# Godot pokazuje tę tarczę odbitą w pionie względem UV (sprawdzone zrzutami z fotela), więc obraz idzie odwrócony
img = img.transpose(Image.FLIP_TOP_BOTTOM)
buf = io.BytesIO(); img.save(buf, "PNG", optimize=True); PNG = buf.getvalue()

# pierścień tarczy: górna (szara) i dolna (z podziałką) powierzchnia + krawędź
n = 96
v_d, uv_d, f_d = [], [], []
for i in range(n):
    a = 2 * math.pi * i / n
    for r in (R_WEW, R_ZEW):
        dx, dz = r * math.cos(a), r * math.sin(a)
        v_d.append((X0 + dx, H_TARCZA, Z0 + dz))
        u, w = px(dx, dz); uv_d.append((u / N, w / N))
for i in range(n):
    j = (i + 1) % n
    a, b, c, d = 2 * i, 2 * i + 1, 2 * j, 2 * j + 1
    f_d += [(a, b, c), (c, b, d)]          # normalna w dół
v_d = np.array(v_d); uv_d = np.array(uv_d); f_d = np.array(f_d)
f_d = f_d[:, [0, 2, 1]] if np.cross(v_d[f_d[0, 1]] - v_d[f_d[0, 0]], v_d[f_d[0, 2]] - v_d[f_d[0, 0]])[1] > 0 else f_d

# ---------------- nieruchome: wspornik pod sufitem, rura, piasta tarczy ----------------
stal = zlacz(
    przes(prost(0.10, 0.008, 0.10), X0, SUFIT - 0.004, Z0),
    przes(walec(0.014, H_TARCZA + 0.012, SUFIT - 0.008, 20), X0, 0, Z0),
    przes(walec(0.030, H_TARCZA + 0.002, H_TARCZA + 0.016, 32), X0, 0, Z0),
    przes(walec(R_ZEW + 0.002, H_TARCZA + 0.0005, H_TARCZA + 0.006, 96, dno=False), X0, 0, Z0),
)
# ---------------- ruchome (pivot): koło ręczne, szprychy, piasta, rączka, wskazówka ----------------
kolo = zlacz(
    przes(torus(0.058, 0.0065, 48, 10), 0, 0, 0),
    walec(0.016, -0.012, H_TARCZA - H_KOLO - 0.002, 20),
    *[obrotY(przes(prost(0.056, 0.006, 0.010), 0.030, 0, 0), math.radians(k)) for k in (0, 120, 240)],
    przes(walec(0.008, -0.048, -0.006, 14), 0.058 * math.sin(math.radians(150)), 0, -0.058 * math.cos(math.radians(150))),
)
# wskazówka: od piasty do zewnętrznej podziałki, w kierunku 0° (dziób = −z), tuż pod tarczą
wsk = zlacz(
    przes(prost(0.010, 0.003, R_ZEW - 0.012), 0, H_TARCZA - H_KOLO - 0.0035, -(R_ZEW - 0.012) / 2 - 0.004),
    przes(prost(0.004, 0.003, 0.016), 0, H_TARCZA - H_KOLO - 0.0035, -(R_ZEW - 0.006)),
)

# ---------------- zapis GLB ----------------
bin_ = bytearray(); views, accs = [], []

def dodaj(dane, cel=None, typ="VEC3", komp=5126, mm=False):
    global bin_
    while len(bin_) % 4: bin_ += b"\0"
    b = dane.tobytes(); views.append({"buffer": 0, "byteOffset": len(bin_), "byteLength": len(b), **({"target": cel} if cel else {})})
    bin_ += b
    a = {"bufferView": len(views) - 1, "componentType": komp, "count": len(dane), "type": typ}
    if mm: a["min"] = dane.min(0).tolist(); a["max"] = dane.max(0).tolist()
    accs.append(a); return len(accs) - 1

def siatka(v, f, mat, uv=None, ostre=True):
    if ostre and uv is None: v, f = plaskie(v, f)
    v = v.astype(np.float32); nn = normalne(v, f).astype(np.float32)
    at = {"POSITION": dodaj(v, 34962, mm=True), "NORMAL": dodaj(nn, 34962)}
    if uv is not None: at["TEXCOORD_0"] = dodaj(uv.astype(np.float32), 34962, "VEC2")
    return {"primitives": [{"attributes": at, "indices": dodaj(f.astype(np.uint32).reshape(-1), 34963, "SCALAR", 5125), "material": mat}]}

while len(bin_) % 4: bin_ += b"\0"
views.append({"buffer": 0, "byteOffset": len(bin_), "byteLength": len(PNG)}); bin_ += PNG
widok_png = len(views) - 1

materialy = [
    {"name": "MAT_DZ_LOOP_STEEL", "pbrMetallicRoughness": {"baseColorFactor": [0.11, 0.11, 0.10, 1], "metallicFactor": 0.6, "roughnessFactor": 0.55}},
    {"name": "MAT_DZ_LOOP_DIAL_Label", "doubleSided": True, "pbrMetallicRoughness": {"baseColorTexture": {"index": 0}, "metallicFactor": 0, "roughnessFactor": 0.7}},
    {"name": "MAT_DZ_LOOP_POINTER", "pbrMetallicRoughness": {"baseColorFactor": [0.85, 0.82, 0.72, 1], "metallicFactor": 0.2, "roughnessFactor": 0.5}},
]
meshes = [siatka(*stal, 0), siatka(v_d, f_d, 1, uv_d), siatka(*kolo, 0), siatka(*wsk, 2)]
meshes[0]["name"], meshes[1]["name"], meshes[2]["name"], meshes[3]["name"] = "DZ_LOOP_BRACKET", "DZ_LOOP_DIAL", "DZ_LOOP_HANDWHEEL", "DZ_LOOP_POINTER"
s45 = math.sqrt(0.5)
nodes = [
    {"name": "STATION_DZ_LOOP_DRIVE", "children": [1, 2, 3]},
    {"name": "DZ_LOOP_BRACKET", "mesh": 0},
    {"name": "DZ_LOOP_DIAL", "mesh": 1},
    {"name": "PIV_DZ_LOOP_DRIVE", "translation": [X0, H_KOLO, Z0], "rotation": [0, 0, s45, s45], "children": [4, 5]},
    # dzieci pivota odwracają jego obrót, żeby siatki były w osiach świata
    {"name": "DZ_LOOP_HANDWHEEL", "mesh": 2, "rotation": [0, 0, -s45, s45]},
    {"name": "DZ_LOOP_POINTER", "mesh": 3, "rotation": [0, 0, -s45, s45]},
]
js = {"asset": {"version": "2.0", "generator": "naped_ramy_dz.py"}, "scene": 0, "scenes": [{"nodes": [0]}], "nodes": nodes,
      "meshes": meshes, "materials": materialy, "images": [{"bufferView": widok_png, "mimeType": "image/png", "name": "DZ_LOOP_DIAL"}],
      "samplers": [{"magFilter": 9729, "minFilter": 9987}], "textures": [{"source": 0, "sampler": 0}],
      "accessors": accs, "bufferViews": views, "buffers": [{"byteLength": len(bin_)}]}
while len(bin_) % 4: bin_ += b"\0"
js["buffers"][0]["byteLength"] = len(bin_)
j = json.dumps(js, separators=(",", ":")).encode(); j += b" " * (-len(j) % 4)
out = struct.pack("<III", 0x46546C67, 2, 12 + 8 + len(j) + 8 + len(bin_)) + struct.pack("<II", len(j), 0x4E4F534A) + j \
      + struct.pack("<II", len(bin_), 0x004E4942) + bytes(bin_)
open(WY, "wb").write(out)
print(f"{WY}: {len(out)} B, tarcza {N}×{N}")
