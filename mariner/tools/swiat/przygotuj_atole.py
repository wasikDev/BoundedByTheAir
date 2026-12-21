#!/usr/bin/env python3
"""Atole Wysp Marshalla do gry: ląd (wysepki), rafy i laguny w układzie świata gry.

Źródło: Overture Maps, motyw base, typ land (dane z OpenStreetMap, licencja ODbL — atrybucja w grze:
"© OpenStreetMap contributors, Overture Maps Foundation"). Pobieranie przez pyarrow z publicznego S3 (bez klucza).
Rzut: azymutalny równoodległy (kula R = 6 371 008,8 m) ze środkiem w kotwicowisku bazy w lagunie Majuro,
oś X na wschód, Z na południe (północ = −Z), jak w grze. Ten sam rzut liczy Sim/Atole.cs (Geo↔świat).

Wynik: game/assets/swiat/atole.bin (format opisany w Sim/Atole.cs).
Użycie: python3 -I przygotuj_atole.py [katalog_cache]
"""
import math, os, struct, sys
import pyarrow.dataset as ds, pyarrow.compute as pc, pyarrow.fs as pfs, pyarrow.parquet as pq
import shapely
from shapely import wkb
from shapely.geometry import Polygon, MultiPolygon, Point
from shapely.ops import unary_union
import shapely.ops

WYDANIE = "2026-12-16.0"
OKNO = (160.5, 4.0, 173.5, 12.5)          # lon/lat: Wyspy Marshalla z Eniwetok i Ujelang (Kosrae odrzucane niżej)
LAT0, LON0 = 7.1000, 171.3420            # kotwicowisko bazy (początek świata gry), laguna Majuro, ok. 2,4 km na W od Darrit
R = 6371008.8

# Nazwy jak na mapach US Navy 1944 i stan w połowie lutego 1944 (po Flintlock i Catchpole):
# U = w rękach USA, J = garnizon japoński (ominięty), N = bez garnizonu/nieznany.
ATOLE = [
    # nazwa 1944, lat, lon, stan
    ("MAJURO", 7.10, 171.25, "U"), ("ARNO", 7.12, 171.70, "N"), ("MILI", 6.08, 171.85, "J"),
    ("JALUIT", 6.00, 169.55, "J"), ("MALOELAP", 8.75, 171.10, "J"), ("AUR", 8.22, 171.10, "N"),
    ("WOTJE", 9.45, 170.00, "J"), ("ERIKUB", 9.15, 170.03, "N"), ("LIKIEP", 9.90, 169.15, "N"),
    ("AILUK", 10.30, 169.95, "N"), ("UTIRIK", 11.25, 169.80, "N"), ("MEJIT", 10.28, 170.87, "N"),
    ("JEMO", 10.08, 169.53, "N"), ("BIKAR", 12.25, 170.10, "N"), ("TAKA", 11.15, 169.65, "N"),
    ("KWAJALEIN", 9.10, 167.40, "U"), ("LIB", 8.31, 167.38, "N"), ("NAMU", 7.95, 168.20, "N"),
    ("AILINGLAPALAP", 7.40, 168.75, "N"), ("JABWOT", 7.75, 168.98, "N"), ("KILI", 5.64, 169.12, "N"),
    ("NAMORIK", 5.60, 168.12, "N"), ("EBON", 4.60, 168.70, "N"), ("LAE", 8.93, 166.25, "N"),
    ("UJAE", 8.93, 165.75, "N"), ("WOTHO", 10.10, 166.00, "N"), ("RONGELAP", 11.25, 166.80, "N"),
    ("RONGERIK", 11.35, 167.45, "N"), ("AILINGINAE", 11.13, 166.40, "N"), ("BIKINI", 11.60, 165.45, "N"),
    ("ENIWETOK", 11.45, 162.25, "J"), ("UJELANG", 9.82, 160.90, "N"), ("KNOX", 5.98, 172.15, "N"),
]
STANY = {"N": 0, "U": 1, "J": 2}

def geo_na_swiat(lon, lat):
    """Azymutalny równoodległy (kula): → (x wschód, z południe) [m]."""
    f0, l0 = math.radians(LAT0), math.radians(LON0)
    f, l = math.radians(lat), math.radians(lon)
    c = math.acos(max(-1.0, min(1.0, math.sin(f0) * math.sin(f) + math.cos(f0) * math.cos(f) * math.cos(l - l0))))
    k = 1.0 if c < 1e-12 else c / math.sin(c)
    x = R * k * math.cos(f) * math.sin(l - l0)
    y = R * k * (math.cos(f0) * math.sin(f) - math.sin(f0) * math.cos(f) * math.cos(l - l0))
    return x, -y

def rzut(g):
    return shapely.transform(g, geo_na_swiat_np)

def geo_na_swiat_np(a):
    """Jak geo_na_swiat, dla tablicy (n, 2) [lon, lat]."""
    import numpy as np
    f0, l0 = math.radians(LAT0), math.radians(LON0)
    l, f = np.radians(a[:, 0]), np.radians(a[:, 1])
    c = np.arccos(np.clip(np.sin(f0) * np.sin(f) + np.cos(f0) * np.cos(f) * np.cos(l - l0), -1, 1))
    k = np.where(c < 1e-12, 1.0, c / np.where(c < 1e-12, 1.0, np.sin(c)))
    x = R * k * np.cos(f) * np.sin(l - l0)
    y = R * k * (np.cos(f0) * np.sin(f) - np.sin(f0) * np.cos(f) * np.cos(l - l0))
    return np.stack([x, -y], axis=1)

def pobierz(cache):
    plik = os.path.join(cache, f"overture_land_{WYDANIE}.parquet")
    if not os.path.exists(plik):
        s3 = pfs.S3FileSystem(anonymous=True, region="us-west-2")
        d = ds.dataset(f"overturemaps-us-west-2/release/{WYDANIE}/theme=base/type=land/", filesystem=s3, format="parquet")
        x0, y0, x1, y1 = OKNO
        f = (pc.field("bbox", "xmin") > x0) & (pc.field("bbox", "xmax") < x1) & (pc.field("bbox", "ymin") > y0) & (pc.field("bbox", "ymax") < y1)
        f = f & pc.field("subtype").isin(["land", "reef"])
        t = d.to_table(filter=f, columns=["id", "subtype", "class", "names", "geometry"])
        pq.write_table(t, plik)
    return pq.read_table(plik).to_pylist()

def poligony(g):
    if g.is_empty: return []
    if isinstance(g, Polygon): return [g]
    if isinstance(g, MultiPolygon): return list(g.geoms)
    return [p for p in getattr(g, "geoms", []) if isinstance(p, Polygon)]

def main():
    cache = sys.argv[1] if len(sys.argv) > 1 else "/tmp/atole_cache"
    os.makedirs(cache, exist_ok=True)
    wiersze = pobierz(cache)
    lad, rafa, nazwy = [], [], []
    for w in wiersze:
        g = wkb.loads(w["geometry"])
        if g.geom_type not in ("Polygon", "MultiPolygon"): continue
        c = g.representative_point()
        if c.x < 164.0 and c.y < 7.0: continue   # Kosrae (Karoliny)
        g = rzut(g).buffer(0)
        if w["subtype"] == "reef": rafa.append(g)
        elif w["class"] in ("land", "islet", "island"):
            lad.append(g)
            n = (w["names"] or {}).get("primary")
            if n and w["class"] in ("islet", "island"):
                c = g.representative_point(); nazwy.append((n, c.x, c.y, g.area))
    lad = unary_union(lad).buffer(0)
    rafa_all = unary_union(rafa).buffer(0)
    tab = [(n, *geo_na_swiat(lon, lat), STANY[s]) for n, lat, lon, s in ATOLE]
    # każdy kawałek lądu/rafy → najbliższy atol z tabeli (≤ 70 km od środka; Kwajalein ma 97 km długości)
    kaw = {i: [] for i in range(len(tab))}
    for g in poligony(unary_union([lad, rafa_all])):
        c = g.representative_point()
        i = min(range(len(tab)), key=lambda i: (tab[i][1] - c.x) ** 2 + (tab[i][2] - c.y) ** 2)
        if math.hypot(tab[i][1] - c.x, tab[i][2] - c.y) < 70000: kaw[i].append(g)
    # laguna: najmniejsze domknięcie pierścienia (przejścia, przerwy w rafie), przy którym powstaje wnętrze ≥ 15 % obrysu;
    # laguna = obrys − pierścień, tylko części stykające się z tym wnętrzem (bez wypełnionych zatok od strony oceanu)
    laguny, atole = [], []
    for i, t in enumerate(tab):
        if not kaw[i]: continue
        pier = unary_union(kaw[i])
        x0, y0, x1, y1 = pier.bounds
        atole.append([t[0], t[3], (x0 + x1) / 2, (y0 + y1) / 2, 0.5 * math.hypot(x1 - x0, y1 - y0), i])
        for d in (800, 1500, 2500, 4000, 6000):
            z = pier.buffer(d, quad_segs=4).buffer(-d, quad_segs=4)
            wn = [Polygon(h) for p in poligony(z) for h in p.interiors]
            obrys = unary_union([Polygon(p.exterior) for p in poligony(z)])
            if wn and sum(h.area for h in wn) > 0.15 * obrys.area:
                wnetrze = unary_union(wn)
                for kawalek in poligony(obrys.difference(pier).buffer(0)):
                    if kawalek.area > 0.3e6 and kawalek.intersects(wnetrze): laguny.append(kawalek)
                break
    laguna = unary_union(laguny).buffer(0) if laguny else Polygon()
    rafa = rafa_all.difference(lad).buffer(0)
    # laguna i rafa poszerzone (40 / 6 m) przed upraszczaniem: bez szczelin „oceanu” przy brzegu; ląd ma pierwszeństwo przy rastrowaniu
    lad_s = lad.simplify(3.0); rafa_s = rafa.buffer(6, quad_segs=2).simplify(8.0); lag_s = laguna.buffer(40, quad_segs=2).simplify(25.0)
    nazwane = list(range(len(atole)))
    def atol_dla(g):
        c = g.representative_point()
        return min(nazwane, key=lambda j: (tab[atole[j][5]][1] - c.x) ** 2 + (tab[atole[j][5]][2] - c.y) ** 2)
    out = bytearray()
    def s16(s): b = s.encode("utf-8"); out.extend(struct.pack("<H", len(b))); out.extend(b)
    out.extend(b"ATOL"); out.extend(struct.pack("<iff", 1, LAT0, LON0))
    out.extend(struct.pack("<i", len(nazwane)))
    mapa = {}
    for k, j in enumerate(nazwane):
        a = atole[j]; mapa[j] = k
        s16(a[0]); out.extend(struct.pack("<Bfff", a[1], a[2], a[3], a[4]))
    lista = []
    for rodz, g in ((0, lad_s), (1, rafa_s), (2, lag_s)):
        for p in poligony(g):
            if p.area < (60 if rodz == 0 else 400): continue
            lista.append((rodz, mapa[atol_dla(p)], p))
    out.extend(struct.pack("<i", len(lista)))
    nw = 0
    for rodz, a, p in lista:
        pier = [p.exterior] + list(p.interiors)
        pier = [r for r in pier if len(r.coords) >= 4]
        out.extend(struct.pack("<BHH", rodz, a, len(pier)))
        for r in pier:
            xy = list(r.coords)[:-1]
            out.extend(struct.pack("<i", len(xy))); nw += len(xy)
            for x, z in xy: out.extend(struct.pack("<ff", x, z))
    # nazwy wysepek (do mapy z bliska): tylko większe
    nazwy = [n for n in nazwy if n[3] > 0.15e6]
    out.extend(struct.pack("<i", len(nazwy)))
    for n, x, z, _ in nazwy: s16(n); out.extend(struct.pack("<ff", x, z))
    cel = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "game", "assets", "swiat", "atole.bin")
    os.makedirs(os.path.dirname(cel), exist_ok=True)
    open(cel, "wb").write(out)
    print(f"atole {len(nazwane)}, poligony {len(lista)} (ląd {sum(1 for l in lista if l[0]==0)}, rafa {sum(1 for l in lista if l[0]==1)}, "
          f"laguna {sum(1 for l in lista if l[0]==2)}), wierzchołki {nw}, wysepki z nazwą {len(nazwy)}, {len(out)/1e6:.2f} MB")
    print("pole: ląd %.1f km², rafa %.1f km², laguny %.0f km²" % (lad_s.area / 1e6, rafa_s.area / 1e6, lag_s.area / 1e6))
    for j in nazwane:
        a = atole[j]; lg = sum(p.area for p in poligony(lag_s) if atol_dla(p) == j) / 1e6
        print(f"  {a[0]:14s} laguna {lg:6.0f} km²", end="")
        print(f"  {a[0]:14s} stan {a[1]} x {a[2]/1000:8.1f} km z {a[3]/1000:8.1f} km r {a[4]/1000:5.1f} km")
    for p in (Point(0, 0), Point(450, -650)):
        print("punkt", p.x, p.y, "laguna" if laguna.contains(p) else "NIE laguna", "do lądu %.0f m, do rafy %.0f m" % (lad.distance(p), rafa.distance(p)))
    print("Darrit: najbliższy ląd do tendera", shapely.ops.nearest_points(lad, Point(450, -650))[0])

if __name__ == "__main__":
    main()
