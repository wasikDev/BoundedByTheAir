# Tunel do wieżyczki ogonowej z grodzią 33 (model GPT, 2026-12-29) zamiast niskich drzwi i pomostu po dnie. Opis: docs/WNETRZE_TYLU.md.
#   python3 tunel_gpt.py [PBM3D_TUNEL.glb]     (tylko numpy; można uruchamiać ponownie; potem szkielet_tylu.py)
#
# 1. Usuwa stare bryły: gródź 33, pomost, pudełka i dwa stopnie z PBM3D_gra.glb (WNETRZE), poszycie grodzi z drzwiami z SRODEK_TYL_WYPOSAZENIE.glb.
# 2. PBM3D_geometria.json: drzwi z wysokim progiem, stopień, prosty pomost, sprzęty po bokach jako przeszkody.
# 3. Kopiuje model do assets/stanowiska/TUNEL.glb bez zmian.
import json, shutil, sys
import numpy as np
from lozka_gpt import GEO, GRA, PLIK, usun

PROG, NACH = 1.93, (4.07 - 1.93) / (22.90 - 16.16)
def pomost(z): return round(PROG + NACH * (z - 16.16), 3)


def stare_gra(w, mat, lo, hi):
    if w != "WNETRZE": return np.zeros(len(lo), bool)
    return ((lo[:, 2] > 16.1) & (hi[:, 2] < 23.0)) | ((mat == "MAT_INT_Aluminium") & (lo[:, 2] > 15.1) & (hi[:, 2] < 15.8))


def stare_srodek(w, mat, lo, hi):
    return ((lo[:, 2] > 16.04) & (hi[:, 1] > 1.06)) | ((lo[:, 2] > 16.1) & (mat != "MID18_floor_fasteners"))   # wkręty podłogi zostają


def geometria():
    g = json.loads(open(GEO, encoding="utf-8").read()); w = g["wnetrze"]
    next(q for q in w["grodzie"] if q["nazwa"] == "BHD_33")["drzwi"] = [[0.0, 0.55, PROG, 1.45]]
    w["podlogi"] = [p for p in w["podlogi"] if p["nazwa"] not in ("FLOOR_pomost_76", "FLOOR_stopien_33")]
    # stopnie mają po 0,44 m, a krok 0,40: wysokość narasta tuż przed stopniem i tuż przed progiem
    w["podlogi"].append({"nazwa": "FLOOR_stopien_33", "s": [15.22, 16.16], "h": 1.05, "x": [-0.38, 0.38],
                         "profil": [[15.22, 1.05], [15.42, 1.24], [15.62, 1.49], [16.02, 1.49], [16.11, PROG], [16.16, PROG]]})
    w["podlogi"].append({"nazwa": "FLOOR_pomost_76", "s": [16.16, 22.90], "h": PROG, "profil": [[16.16, PROG], [22.90, 4.07]]})
    nowe = [[-0.30, 0.30, 15.62, 16.10, 1.05, 1.49]]                     # stopień: z boku nie przechodzi się przez skrzynkę
    for z in (16.35, 16.85, 17.35, 17.85):                                # sprzęty po obu stronach; za nimi nie ma podłogi, tylko dno 1 m niżej
        for x in ((-1.10, -0.36), (0.36, 1.10)): nowe.append([*x, z, z + 0.5, pomost(z), round(pomost(z + 0.5) + 0.9, 3)])
    w["przeszkody"] = [p for p in w["przeszkody"] if p[2] < 15.6] + nowe
    open(GEO, "w", encoding="utf-8").write(json.dumps(g, indent=1, ensure_ascii=False)); print("przeszkody:", len(w["przeszkody"]))


usun(PLIK, stare_gra); usun(f"{GRA}/stanowiska/SRODEK_TYL_WYPOSAZENIE.glb", stare_srodek); geometria()
for plik in sys.argv[1:]: shutil.copyfile(plik, f"{GRA}/stanowiska/TUNEL.glb")
