# M05.34 — stanowiska załogi v10 (modele GPT po porządkach Claude, pbm3d/modele/STANOWISKA_v10/) zamiast brył zastępczych M05.25.
# Szczegółowe modele stanowisk nie wchodzą do kadłuba: gra wczytuje je osobno (game/assets/stanowiska/STATION_*.glb,
# ten sam układ współrzędnych co model samolotu). Ten skrypt tylko:
#  1. usuwa bryły zastępcze wybranych stanowisk (STATION_<x>, CHAIR_<x>),
#  2. przenosi punkt siadania SEAT_<x> na fotel z modelu v10 (pusty SEAT_* w GLB stanowiska),
#  3. zastępuje przeszkody chodzenia (NAV_WNETRZE, przeszkody_stanowiska) w obrysie usuniętej bryły
#     prostopadłościanami szafek/stołów nowego stanowiska (bez foteli — decyzja użytkownika 2026-12-09).
# Uruchom: python -I m05_34_stanowiska_v10.py -- WE.blend WY.blend engineer[,radio,navigator,radar]   (po m05_33)
import bpy, sys, json

argv = sys.argv[sys.argv.index("--") + 1:]
WE, WY = argv[0], argv[1]
WYBRANE = argv[2].split(",") if len(argv) > 2 else ["engineer"]
bpy.ops.wm.open_mainfile(filepath=WE)

# stanowisko: (punkt siadania z modelu v10: x, s, h, kierunek patrzenia), przeszkody [x0, x1, s0, s1, h0, h1]
# (s = stacja od nosa, h = od stępki; z obrysów siatek STATION_*.glb bez foteli)
V10 = {
    # mechanik: SEAT_mechanik (0,52; 6,52; 2,70), twarzą do tyłu; szafka i tablice przy grodzi st. 6,71–7,09
    "engineer": ((0.52, 6.52, 2.70, 180), [[0.00, 1.06, 6.71, 7.09, 2.25, 3.75]]),
    # radio: fotel PIV_RADIO_CHAIR (0,43; 4,95) twarzą w prawo, ale radionamiernik DZ wisi na wys. oczu od x 0,36,
    # więc siedzisko odsunięte do x 0,10 (gra przesuwa też fotel o −0,32 m na prowadnicy PIV_RADIO_CHAIR_SLIDE)
    "radio": ((0.10, 4.95, 2.70, 90), [[0.67, 1.19, 4.40, 6.05, 2.25, 3.76]]),
    # nawigator: taboret z modelu GPT (ST_NAV −0,36; 5,60) twarzą w lewo; stół, szafka i tablica przy lewej burcie
    "navigator": ((-0.36, 5.60, 2.70, -90), [[-1.22, -0.55, 5.15, 6.05, 2.25, 3.76]]),
    # radar (v04, zastępca): fotel PIV_RADAR_SEAT (−0,75; 4,87) twarzą do przodu; konsola na stole s 3,97–4,70
    "radar": ((-0.75, 4.87, 2.70, 0), [[-1.09, -0.41, 3.97, 4.70, 2.25, 3.34]]),
}

nav = bpy.data.objects["NAV_WNETRZE"]
d = json.loads(nav["nav"])
for st in WYBRANE:
    (x, s, h, kier), nowe = V10[st]
    bryla = bpy.data.objects.get("STATION_" + st)
    obrys = None
    if bryla is not None:
        bb = [bryla.matrix_world @ v.co for v in bryla.data.vertices]
        obrys = (min(p.x for p in bb), max(p.x for p in bb), min(-p.y for p in bb), max(-p.y for p in bb))
    for n in ("STATION_" + st, "CHAIR_" + st):
        o = bpy.data.objects.get(n)
        if o is not None:
            bpy.data.objects.remove(o, do_unlink=True)
    seat = bpy.data.objects.get("SEAT_" + st)
    if seat is not None:
        seat.location = (x, -s, h)
    if obrys is not None:
        x0, x1, s0, s1 = obrys
        przed = len(d["przeszkody_stanowiska"])
        d["przeszkody_stanowiska"] = [b for b in d["przeszkody_stanowiska"]
                                      if not (x0 - 0.02 <= (b[0] + b[1]) / 2 <= x1 + 0.02 and s0 - 0.02 <= (b[2] + b[3]) / 2 <= s1 + 0.02)]
        print(st, "usunięte przeszkody:", przed - len(d["przeszkody_stanowiska"]))
    d["przeszkody_stanowiska"] += nowe
    print(st, "SEAT", (x, s, h, kier), "nowe przeszkody", nowe)
nav["nav"] = json.dumps(d, separators=(",", ":"))
bpy.ops.wm.save_as_mainfile(filepath=WY)
print("zapisano", WY)
