"""Przygotowanie modelu PBM-3D do gry (Blender 5.3 / bpy).

Uzycie:
  blender -b -P przygotuj_do_gry.py -- <wejscie.glb> <katalog_wyjsciowy>
  python -I przygotuj_do_gry.py -- <wejscie.glb> <katalog_wyjsciowy> [uszkodzenia_DAMAGE.glb]   (pip install bpy==5.3.0)

Wynik:
  PBM3D_gra.glb          - statyka scalona w kilka siatek (malo wywolan rysowania),
                            ruchome czesci jako osobne wezly z osia obrotu w zawiasie
  PBM3D_geometria.json   - geometria dla fizyki (uklad Godot: X w prawo, Y w gore, Z do tylu, metry):
                            przekroje kadluba (hydrodynamika), pasy skrzydla (aerodynamika),
                            usterzenie, plywaki, smigla.

Podmiana modelu: wystarczy uruchomic narzedzie na nowym GLB, ktory trzyma sie nazw z
docs/KONTRAKT_MODELU.md i z tabeli GRUPY ponizej. Gra czyta tylko te dwa pliki.
"""
import bpy, sys, json, math
import numpy as np
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:]
WEJ, WYJ = argv[0], argv[1]
# pliki towarzyszące (od M05.17): <nazwa>_DAMAGE.glb (FRG_/BRK_WING_*) i <nazwa>_RIG.glb (szkielet skrzydła 2×12 kości);
# można podać jawnie jako 3. i 4. argument, inaczej szukane obok wejścia
import os
_baza = WEJ[:-4] if WEJ.lower().endswith(".glb") else WEJ
USZK = argv[2] if len(argv) > 2 else (_baza + "_DAMAGE.glb" if os.path.exists(_baza + "_DAMAGE.glb") else "")
RIG = argv[3] if len(argv) > 3 else (_baza + "_RIG.glb" if os.path.exists(_baza + "_RIG.glb") else "")
XZLOM = 9.6   # stacja złomu skrzydła (jak w grze i w FRG_/BRK_ modelu)

# Ruchome grupy: nazwa w grze -> (obiekty zrodlowe, rodzaj osi)
GRUPY = {
    "PIV_SMIGLO_L": (["PROP_L", "SPINNER_L"], "smiglo"),
    "PIV_SMIGLO_R": (["PROP_R", "SPINNER_R"], "smiglo"),
    "PIV_STER_WYS_L": (["M024_ELEVATOR_L"], "zawias_przod", "PIV_ELEVATOR_L"),
    "PIV_STER_WYS_R": (["M024_ELEVATOR_R"], "zawias_przod", "PIV_ELEVATOR_R"),
    "PIV_STER_KIER_L": (["M024_RUDDER_L", "TAB_RUDDER_L"], "zawias_przod", "PIV_RUDDER_L"),
    "PIV_STER_KIER_R": (["M024_RUDDER_R", "TAB_RUDDER_R"], "zawias_przod", "PIV_RUDDER_R"),
    # od M05.15: lotki i klapy jako osobne obiekty (brak w starszych modelach = zostają w statyce)
    "PIV_LOTKA_L": (["AILERON_L"], "zawias_przod", "PIV_AILERON_L"),
    "PIV_LOTKA_R": (["AILERON_R"], "zawias_przod", "PIV_AILERON_R"),
    "PIV_KLAPA_L": (["FLAP_L"], "zawias_przod", "PIV_FLAP_L"),
    "PIV_KLAPA_R": (["FLAP_R"], "zawias_przod", "PIV_FLAP_R"),
    # od M05.31: kolumny i wolanty pilotów (oś X PIV_ = oś obrotu)
    "PIV_KOLUMNA_pilot": (["COLUMN_pilot"], "zawias_przod", "PIV_COLUMN_pilot"),
    "PIV_KOLUMNA_copilot": (["COLUMN_copilot"], "zawias_przod", "PIV_COLUMN_copilot"),
    "PIV_WOLANT_pilot": (["WHEEL_pilot"], "zawias_przod", "PIV_WHEEL_pilot"),
    "PIV_WOLANT_copilot": (["WHEEL_copilot"], "zawias_przod", "PIV_WHEEL_copilot"),
}
# od M05.20: PIV_ w modelu z lokalną osią X wzdłuż zawiasu (w prawo / w górę) -> "os" w geometrii;
# bez nich gra obraca wokół osi X/Y gry, a punkt obrotu jest liczony z obrysu części
KADLUB = "METAL"
SKRZYDLA = ["SKIN_skrzydlo", "M0310_CONTINUOUS_WING"]   # pierwsza nazwa, która jest w modelu
PLYWAKI = {"L": "FLOAT_L", "R": "FLOAT_R"}
STATECZNIK_POZ = ["M024_H_FIXED_L", "M024_H_FIXED_R", "M024_ELEVATOR_L", "M024_ELEVATOR_R", "M024_H_TIP_L", "M024_H_TIP_R"]
STATECZNIK_PION = ["M024_FIN_FIXED_L", "M024_FIN_FIXED_R", "M024_RUDDER_L", "M024_RUDDER_R", "TAB_RUDDER_L", "TAB_RUDDER_R"]


def g(v):
    """Blender (X prawo, Y przod, Z gora) -> Godot (X prawo, Y gora, Z do tylu)."""
    return [round(float(v[0]), 4), round(float(v[2]), 4), round(float(-v[1]), 4)]


def wierzcholki(o):
    me = o.data
    n = len(me.vertices)
    a = np.empty(n * 3, dtype=np.float64)
    me.vertices.foreach_get("co", a)
    a = a.reshape(n, 3)
    m = np.array(o.matrix_world)
    return a @ m[:3, :3].T + m[:3, 3]


import re
# szyby: materiał z GLASS albo panele osłony kabiny z M05 (L01..RU03, FU01/02, S-L/S-R)
SZYBY_NAZWY = re.compile(r"^((L|R|U|RU|FU)\d\d|S-[LR])$")


def czy_szyba(o):
    if SZYBY_NAZWY.match(o.name):
        return True
    if o.name.startswith("GLASS_") and "RIM" not in o.name:
        return True
    # M05.15: oszklenie wieżyczek ma materiały "Rear glazing" i "MAT_M0505_oslony"
    return any(m and (("GLASS" in m.name and "RIM" not in m.name) or "glazing" in m.name.lower() or "oslony" in m.name.lower())
               for m in o.data.materials)


bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=WEJ)
sc = bpy.context.scene
obj = {o.name: o for o in sc.objects}
siatki = [o for o in sc.objects if o.type == "MESH"]

# ---------- geometria dla fizyki (przed scalaniem) ----------
geo = {"zrodlo": WEJ.split("/")[-1], "uklad": "Godot: X prawo, Y gora, Z do tylu; nos kadluba Z=0, stepka Y=0"}

V = wierzcholki(obj[KADLUB])
ymin, ymax = V[:, 1].min(), V[:, 1].max()
stacje = []
krok = 0.5
poziomy = [round(0.2 * i, 2) for i in range(0, 26)]  # 0..5 m nad stepka stacji
y = ymax - 0.25
while y > ymin + 0.1:
    s = V[np.abs(V[:, 1] - y) < krok * 0.5]
    if len(s) > 10:
        kil = s[:, 2].min()
        gora = s[:, 2].max()
        sz = []
        for h in poziomy:
            w = s[np.abs(s[:, 2] - (kil + h)) < 0.12]
            sz.append(round(float(np.abs(w[:, 0]).max()), 3) if len(w) else (sz[-1] if sz else 0.0))
        stacje.append({"z": round(float(-y), 3), "kil": round(float(kil), 3), "gora": round(float(gora), 3), "polszerokosc": sz})
    y -= krok
geo["kadlub"] = {"krok_z": krok, "poziomy_nad_kilem": poziomy, "stacje": stacje,
                 "dlugosc": round(float(ymax - ymin), 3), "szerokosc_max": round(float(2 * np.abs(V[:, 0]).max()), 3)}

SKRZYDLO = next(n for n in SKRZYDLA if n in obj)
# obrys skrzydła razem z lotkami i klapami (od M05.15 są osobno), żeby cięciwy pasów były pełne
W = np.vstack([wierzcholki(obj[n]) for n in [SKRZYDLO, "AILERON_L", "AILERON_R", "FLAP_L", "FLAP_R"] if n in obj])
xpol = float(np.abs(W[:, 0]).max())
xkad = float(np.abs(V[:, 0]).max())
pasy = []
N = 12
for strona, zn in (("L", -1), ("R", 1)):
    for i in range(N):
        x0 = xkad + (xpol - xkad) * i / N
        x1 = xkad + (xpol - xkad) * (i + 1) / N
        s = W[(W[:, 0] * zn >= x0 - 0.05) & (W[:, 0] * zn <= x1 + 0.05)]
        przod, tyl = s[:, 1].max(), s[:, 1].min()
        cieciwa = float(przod - tyl)
        # wysokosc cieciwy: srednia z gornej i dolnej powierzchni przy 25% cieciwy
        yc = przod - 0.25 * cieciwa
        p = s[np.abs(s[:, 1] - yc) < 0.3]
        zc = float((p[:, 2].max() + p[:, 2].min()) / 2) if len(p) else float(s[:, 2].mean())
        xm = zn * (x0 + x1) / 2
        pasy.append({"strona": strona, "nr": i, "x": round(xm, 3), "szerokosc": round(x1 - x0, 3),
                     "cieciwa": round(cieciwa, 3), "c4": g((xm, yc, zc)), "y_cieciwy": round(zc, 3)})
# wznios lokalny z roznicy wysokosci sasiednich pasow
for strona in ("L", "R"):
    ps = [p for p in pasy if p["strona"] == strona]
    for i, p in enumerate(ps):
        a = ps[max(i - 1, 0)]; b = ps[min(i + 1, len(ps) - 1)]
        dz = b["c4"][1] - a["c4"][1]; dx = abs(b["c4"][0] - a["c4"][0])
        p["wznios_deg"] = round(math.degrees(math.atan2(dz, dx)), 2)
geo["skrzydlo"] = {"rozpietosc": round(2 * xpol, 3), "x_nasady": round(xkad, 3), "pasy": pasy}


def obrys(nazwy):
    P = np.vstack([wierzcholki(obj[n]) for n in nazwy if n in obj])
    return P.min(0), P.max(0)


mn, mx = obrys(STATECZNIK_POZ)
mne, mxe = obrys(["M024_ELEVATOR_L", "M024_ELEVATOR_R"])
geo["usterzenie_poziome"] = {"srodek": g(((mn + mx) / 2)), "rozpietosc": round(float(mx[0] - mn[0]), 3),
                             "cieciwa": round(float(mx[1] - mn[1]), 3), "cieciwa_steru": round(float(mxe[1] - mne[1]), 3)}
mn, mx = obrys(STATECZNIK_PION)
mnr, mxr = obrys(["M024_RUDDER_L", "M024_RUDDER_R"])
geo["usterzenie_pionowe"] = {"liczba": 2, "srodek": g((mn + mx) / 2),
                             "x_statecznikow": round(float(mx[0] - 0.45), 3), "wysokosc": round(float(mx[2] - mn[2]), 3),
                             "cieciwa": round(float(mx[1] - mn[1]), 3), "cieciwa_steru": round(float(mxr[1] - mnr[1]), 3)}
pl = {}
for s, n in PLYWAKI.items():
    P = wierzcholki(obj[n])
    pl[s] = {"min": g((P[:, 0].min(), P[:, 1].max(), P[:, 2].min())), "max": g((P[:, 0].max(), P[:, 1].min(), P[:, 2].max()))}
geo["plywaki"] = pl
sm = {}
for s in ("L", "R"):
    P = wierzcholki(obj["PROP_" + s])
    c = (P.min(0) + P.max(0)) / 2
    r = np.sqrt((P[:, 0] - c[0]) ** 2 + (P[:, 2] - c[2]) ** 2).max()   # promień końcówek (łopaty mogą stać ukośnie)
    sm[s] = {"srodek": g(c), "srednica": round(float(2 * r), 3)}
geo["smigla"] = sm
# punkty oczu stanowisk (puste obiekty ST_*, od M05.17): gra stawia tam kamerę po zajęciu fotela
st = {o.name[3:]: g(o.matrix_world.translation) for o in sc.objects if o.name.startswith("ST_") and o.type == "EMPTY"}
if st:
    geo["stanowiska"] = st

# ---------- scalanie ----------
uzyte = set()
wynik = []


def scal(nazwy, nowa):
    os_ = [obj[n] for n in nazwy if n in obj]
    if not os_:
        return None
    bpy.ops.object.select_all(action="DESELECT")
    kopie = []
    for o in os_:
        c = o.copy(); c.data = o.data.copy(); c.parent = None
        c.matrix_world = o.matrix_world.copy()
        sc.collection.objects.link(c); kopie.append(c)
    for c in kopie:
        c.select_set(True)
    bpy.context.view_layer.objects.active = kopie[0]
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    if len(kopie) > 1:
        bpy.ops.object.join()
    o = bpy.context.view_layer.objects.active
    o.name = nowa
    uzyte.update(nazwy)
    wynik.append(o)
    return o


osie = {}
for nowa, (nazwy, rodzaj, *piv_zaw) in GRUPY.items():
    zaw = obj.get(piv_zaw[0]) if piv_zaw else None
    o = scal(nazwy, nowa)
    if o is None:
        continue
    P = wierzcholki(o)
    if rodzaj == "smiglo":
        piv = obj.get("PIV_" + nazwy[0])
        c = piv.matrix_world.translation if piv else Vector((P.min(0) + P.max(0)) / 2)
    elif zaw is not None and abs(zaw.matrix_world.to_3x3().determinant()) > 1e-6:
        c = zaw.matrix_world.translation.copy()
        osie[nowa] = g((zaw.matrix_world.to_3x3() @ Vector((1, 0, 0))).normalized())
    else:
        c = Vector(((P[:, 0].min() + P[:, 0].max()) / 2, P[:, 1].max() - 0.03, (P[:, 2].min() + P[:, 2].max()) / 2))
    sc.cursor.location = c
    bpy.ops.object.select_all(action="DESELECT"); o.select_set(True)
    bpy.context.view_layer.objects.active = o
    bpy.ops.object.origin_set(type="ORIGIN_CURSOR")

# od M05.28: wieżyczki i km burtowe — części pod pustymi PIV_ (azymut, elewacja), właz burtowy przesuwany;
# szkło każdej grupy osobno (SZYBY_<węzeł>), bo gra rysuje szyby innym materiałem
RUCHOME = {"PIV_TURRET_BOW": "WIEZ_BOW_AZ", "PIV_TURRET_BOW_EL": "WIEZ_BOW_EL",
           "PIV_TURRET_DORSAL": "WIEZ_DORSAL_AZ", "PIV_TURRET_DORSAL_EL": "WIEZ_DORSAL_EL",
           "PIV_TURRET_TAIL": "WIEZ_TAIL_AZ", "PIV_TURRET_TAIL_EL": "WIEZ_TAIL_EL",
           "PIV_WAIST_L": "WIEZ_WAIST_L_AZ", "PIV_WAIST_L_EL": "WIEZ_WAIST_L_EL",
           "PIV_WAIST_P": "WIEZ_WAIST_P_AZ", "PIV_WAIST_P_EL": "WIEZ_WAIST_P_EL",
           "PIV_WLAZ_H03_L": "WLAZ_H03_L", "PIV_WLAZ_H03_P": "WLAZ_H03_P"}


def najblizszy_piv(o):
    p = o.parent
    while p is not None:
        if p.name in RUCHOME:
            return p.name
        p = p.parent
    return None


geo_bron = {}
if all(n in obj for n in ("PIV_TURRET_DORSAL_EL", "PIV_WAIST_L")):
    for piv, nowa in RUCHOME.items():
        if piv not in obj:
            continue
        czesci = [o for o in siatki if o.name not in uzyte and najblizszy_piv(o) == piv]
        pk = obj[piv].matrix_world.translation.copy()
        for nazwy, nn in (([o.name for o in czesci if not czy_szyba(o)], nowa), ([o.name for o in czesci if czy_szyba(o)], "SZYBY_" + nowa)):
            if not nazwy:
                continue
            o = scal(nazwy, nn)
            sc.cursor.location = pk
            bpy.ops.object.select_all(action="DESELECT"); o.select_set(True)
            bpy.context.view_layer.objects.active = o
            bpy.ops.object.origin_set(type="ORIGIN_CURSOR")
        geo_bron[nowa] = g(pk)
    geo["bron"] = geo_bron

# skrzydło na szkielecie zastępuje statyczne poszycie
if RIG:
    uzyte.add(SKRZYDLO)
# od M05.23: puste przedziały (kolekcja WNETRZE: grodzie BHD_, podłogi FLOOR_, schodki) jako osobny węzeł;
# objętości przedziałów CMP_P1..P5 idą do geometrii (woda w kadłubie)
PREF_WNETRZA = ("BHD_", "FLOOR_", "CEIL_", "STEP_", "LADDER_")
wn = [o.name for o in siatki if (o.name.startswith(PREF_WNETRZA) or "wnetrze" in o) and o.name not in uzyte]   # bez części już ruchomych (kolumny, wolanty)
if wn:
    scal(wn, "WNETRZE")
    geo["przedzialy"] = {o.name: [round(float(o["s_od"]), 3), round(float(o["s_do"]), 3)]
                         for o in sc.objects if o.name.startswith("CMP_") and "s_od" in o}
nav = next((o for o in sc.objects if o.name.startswith("NAV_WNETRZE") and "nav" in o), None)
if nav is not None:   # podłogi, grodzie z drzwiami, półszerokość wnętrza: chodzenie w grze (s = Z gry, h = Y gry)
    d = json.loads(nav["nav"])
    d["przeszkody"] = [p for k in sorted(d) if k.startswith("przeszkody_") for p in d[k]]   # meble (od M05.26)
    geo["wnetrze"] = {k: v for k, v in d.items() if not k.startswith("przeszkody_")}
# punkty siadania SEAT_* (od M05.24): punkt biodra (strzelcy burtowi: punkt stania na podłodze) i kierunek patrzenia
# w stopniach od przodu (+ w prawo)
geo["siedziska"] = {o.name[5:]: g(o.matrix_world.translation) + [float(o.get("kier", 0))]
                    for o in sc.objects if o.type == "EMPTY" and o.name.startswith("SEAT_")}
reszta = [o for o in siatki if o.name not in uzyte]
scal([o.name for o in reszta if czy_szyba(o)], "SZYBY")
# osprzęt całkowicie za stacją złomu (pływak, zastrzały, światła): osobny węzeł na stronę,
# żeby odlatujący kawałek nie musiał kopiować całej statyki
for nazwa, zn in (("ZEWN_L", -1), ("ZEWN_R", 1)):
    zew = [o.name for o in reszta if not czy_szyba(o) and o.name not in uzyte and (wierzcholki(o)[:, 0] * zn).min() > XZLOM]
    scal(zew, nazwa)
reszta = [o for o in siatki if o.name not in uzyte]
scal([o.name for o in reszta if not czy_szyba(o)], "STATYKA")

# zaślepki złomu z osobnego pliku: osobne węzły (gra pokazuje je dopiero po urwaniu skrzydła)
if USZK:
    przed = set(sc.objects)
    bpy.ops.import_scene.gltf(filepath=USZK)
    for o in [o for o in sc.objects if o not in przed]:
        if o.type == "MESH" and (o.name.startswith("BRK_WING_") or o.name.startswith("FRG_WING_")):
            o.parent = None
            wynik.append(o)
if RIG:
    przed = set(sc.objects)
    bpy.ops.import_scene.gltf(filepath=RIG)
    nowe = [o for o in sc.objects if o not in przed]
    arm = next(o for o in nowe if o.type == "ARMATURE")
    skora = [o for o in nowe if o.type == "MESH" and o.parent == arm]
    wynik.append(arm); wynik.extend(skora)
    geo["szkielet"] = {"kosci": [b.name for b in arm.data.bones]}

for o in list(sc.objects):
    if o not in wynik:
        bpy.data.objects.remove(o, do_unlink=True)

tr = {o.name: sum(len(p.vertices) - 2 for p in o.data.polygons) for o in wynik if o.type == "MESH"}
geo["wezly"] = {o.name: {"poczatek": g(o.location), "trojkaty": tr[o.name]} for o in wynik if o.name in tr}
for n, v in osie.items():
    if n in geo["wezly"]:
        geo["wezly"][n]["os"] = v
geo["trojkaty_razem"] = sum(tr.values())

import os
os.makedirs(WYJ, exist_ok=True)
bpy.ops.export_scene.gltf(filepath=os.path.join(WYJ, "PBM3D_gra.glb"), export_format="GLB", export_yup=True,
                          export_apply=not RIG, export_texcoords=True, export_normals=True, export_skins=True)
with open(os.path.join(WYJ, "PBM3D_geometria.json"), "w") as f:
    json.dump(geo, f, indent=1, ensure_ascii=False)
print("OK", tr, geo["trojkaty_razem"])
