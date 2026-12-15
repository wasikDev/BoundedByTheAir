# Wpisuje prawdziwe napisy w puste miejsca atlasu tabliczek mechanika (MAT_FE_SwitchLabels w STATION_FE.glb).
# GPT zostawił tam zastępcze kropkowane linie (nieczytelne „.....”). Pozycje w atlasie i przypisanie do
# przełączników sprawdzone przez mapowanie UV → 3D → najbliższy pivot (nadruki_stanowisk.py, wiz.json).
# Podmienia tylko obraz w buforze GLB; siatki i węzły zostają bez zmian.
#
# Użycie: python3 nadruki_atlas_fe.py <STATION_FE.glb> [<wyjście.glb>] [<atlas.png do zapisania obok>]

import sys, json, struct, io
from PIL import Image, ImageDraw, ImageFont

WE = sys.argv[1]
WY = sys.argv[2] if len(sys.argv) > 2 else WE
PNG = sys.argv[3] if len(sys.argv) > 3 else None
MAT = "MAT_FE_SwitchLabels"
FONT = "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf"
TLO, LITERY = (24, 24, 22), (214, 210, 192)

# (x, y, szer, wys) miejsca w atlasie 2048×4096 → tekst (| = nowa linia)
SZYNY = ["COWL FLAP|MOTORS", "OIL COOLER|MOTORS", "FUEL|TRANSFER", "STARTERS", "PRIMER|OIL DIL",
         "WING FUEL|PUMPS", "CABIN|HEATER", "COMPT.|LIGHTS", "VENT|FANS", "RADAR", "RADIO|TRANS.", "GALLEY|STOVE"]
MIEJSCA = {}
for i, t in enumerate(SZYNY):
    x = [199, 341, 483, 625, 768, 910, 1052, 1194, 1336, 1478, 1620, 1763][i]
    MIEJSCA[(x, 1724, 115, 42)] = t
MIEJSCA.update({
    (128, 2206, 128, 41): "RADIO|POWER",
    (305, 2391, 141, 27): "OUTLET",
    (478, 2333, 170, 32): "PROP|DE-ICER",
    (437, 1248, 128, 36): "GEN FIELD|L",          # 28-13 (AN rys. 28: Left Generator Field Switch)
    (1516, 1248, 128, 36): "GEN FIELD|R",          # 28-30 (Right Generator Field Switch)
    (914, 956, 283, 20): "OPEN - CLOSE",
    # tabliczki pod miernikami (AN rys. 28, od lewej: 9, 8, 23, 25, 24) i nad lampką 28 — pewne z legendy rysunku
    (221, 920, 257, 27): "^AUX. GENERATOR",    # 28-9  Auxiliary Generator Ammeter (PIV_FE_SW_9)
    (589, 920, 257, 27): "^LEFT GENERATOR",    # 28-8  Left Generator Ammeter (PIV_FE_SW_8)
    (939, 920, 257, 27): "^VOLTMETER",         # 28-23 Voltmeter (PIV_FE_SW_23, przełącznik 32)
    (1283, 920, 257, 27): "^RIGHT GENERATOR",  # 28-25 Right Generator Ammeter (PIV_FE_SW_25)
    (1610, 920, 257, 27): "^BATTERY",          # 28-24 Battery Ammeter (PIV_FE_SW_24)
    (959, 1124, 181, 59): "POWER ON",         # 28-28 Power on Warning Light
    # wyłączniki obwodów (rys. 28-22): nazwy z listy AN, kolejność przypuszczalna — jak w nadruki_stanowisk.py
    (1319, 3346, 93, 31): "RADIO|POWER",     # FE_OBW_G12
    (1424, 3346, 93, 31): "FLARE|RELEASE",   # FE_OBW_G13
    (1750, 3276, 170, 38): "PANEL &|FLOOD LTS",  # FE_OBW_G14
    (255, 3651, 94, 32): "CABIN|LIGHTS",     # FE_OBW_D2
    (360, 3651, 94, 32): "LANDING|LIGHTS",   # FE_OBW_D3
    (681, 3651, 94, 32): "AFT HULL|PWR",     # FE_OBW_D6
})

def czytaj(p):
    b = open(p, "rb").read()
    assert b[:4] == b"glTF"
    dl = struct.unpack_from("<I", b, 12)[0]
    js = json.loads(b[20:20 + dl])
    o = 20 + dl
    bl = struct.unpack_from("<I", b, o)[0]
    return js, bytearray(b[o + 8:o + 8 + bl])

def zapisz(p, js, bin_):
    j = json.dumps(js, separators=(",", ":")).encode()
    j += b" " * (-len(j) % 4)
    bin_ += b"\0" * (-len(bin_) % 4)
    out = struct.pack("<III", 0x46546C67, 2, 12 + 8 + len(j) + 8 + len(bin_))
    out += struct.pack("<II", len(j), 0x4E4F534A) + j + struct.pack("<II", len(bin_), 0x004E4942) + bytes(bin_)
    open(p, "wb").write(out)

js, bin_ = czytaj(WE)
mi = next(i for i, m in enumerate(js["materials"]) if m["name"] == MAT)
ti = js["materials"][mi]["pbrMetallicRoughness"]["baseColorTexture"]["index"]
ii = js["textures"][ti]["source"]
bv = js["images"][ii]["bufferView"]
v = js["bufferViews"][bv]
img = Image.open(io.BytesIO(bytes(bin_[v.get("byteOffset", 0):v.get("byteOffset", 0) + v["byteLength"]]))).convert("RGB")
assert img.size == (2048, 4096), img.size

dr = ImageDraw.Draw(img)
for (x, y, w, h), tekst in MIEJSCA.items():
    dr.rectangle([x - 3, y - 3, x + w + 3, y + h + 3], fill=TLO)
    duze = tekst.startswith("^")             # ^ = tabliczka pod miernikiem: jedna linia na całą wysokość
    linie = tekst.lstrip("^").split("|")
    lh = (h + 6) / len(linie)
    px = int(h * 0.78) if duze else int(min(lh, (h + 6) / 2) * 0.82)   # jedna linia tej samej wielkości co dwie
    while px > 6:
        f = ImageFont.truetype(FONT, px)
        if max(dr.textlength(l, font=f) for l in linie) <= w + 4: break
        px -= 1
    for k, l in enumerate(linie):
        dr.text((x + w / 2, y - 3 + lh * (k + 0.5)), l, font=f, fill=LITERY, anchor="mm")

buf = io.BytesIO(); img.save(buf, "PNG", optimize=True); nowy = buf.getvalue()
if PNG: img.save(PNG)
# przebuduj bufor: widoki po kolei, podmieniony obraz, wyrównanie 4 B
stare = [(i, w.get("byteOffset", 0), w["byteLength"]) for i, w in enumerate(js["bufferViews"])]
nb = bytearray()
for i, off, ln in sorted(stare, key=lambda t: t[1]):
    nb += b"\0" * (-len(nb) % 4)
    dane = nowy if i == bv else bin_[off:off + ln]
    js["bufferViews"][i]["byteOffset"] = len(nb)
    js["bufferViews"][i]["byteLength"] = len(dane)
    nb += dane
js["buffers"][0]["byteLength"] = len(nb)
zapisz(WY, js, nb)
print(f"podmieniono obraz {ii} ({len(MIEJSCA)} napisów), GLB {len(nb)} B")
