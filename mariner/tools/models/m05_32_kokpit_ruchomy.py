"""M05.32 — ruchomy kokpit w grze (panel v1.2 i panele boczne v1.1, wczytywane w grze osobno):
 1. usuwa bryły z M05.24, które zastępują modele szczegółowe: COCKPIT_PANEL, COCKPIT_PEDESTAL, QUAD_overhead,
    COCKPIT_SIDE_PANELS (gra wstawia w ich miejsce assets/kokpit/PANEL_v1.2.glb i PANELE_BOCZNE_v1.1.glb);
 2. dodaje osie ruchu sterów w kabinie (PIV_ z lokalną osią X = oś obrotu, jak przy sterach od M05.20):
    PIV_COLUMN_<fotel>  — kolumna sterowa przechyla się wokół osi poprzecznej przy podłodze podestu (drążek od/do siebie),
    PIV_WHEEL_<fotel>   — wolant obraca się wokół osi kolumny (wzdłuż kadłuba).
Uruchomienie: blender -b --python m05_32_kokpit_ruchomy.py -- M05_31.blend M05_32.blend   (po m05_31_zamkniecie_kokpitu)
"""
import math
import sys

import bpy
from mathutils import Euler, Vector

argv = sys.argv[sys.argv.index("--") + 1:]
WEJ, WYJ = argv[0], argv[1]
bpy.ops.wm.open_mainfile(filepath=WEJ)

ZASTAPIONE = ("COCKPIT_PANEL", "COCKPIT_PEDESTAL", "QUAD_overhead", "COCKPIT_SIDE_PANELS")
for n in ZASTAPIONE:
    o = bpy.data.objects.get(n)
    if o is not None:
        bpy.data.objects.remove(o, do_unlink=True)
        print("usunięto", n)

H_PODEST = 2.55      # podłoga podestu pilotów (K-1)
DS = 0.25            # stanowisko pilotów przesunięte do przodu w M05.31 (m05_31_zamkniecie_kokpitu.py)
S_KOLUMNY = 3.165 - DS    # środek podstawy kolumny (stacja)
S_WOLANTU, H_WOLANTU = 3.22 - DS, 3.30


def piv(nazwa, poz, rot):
    o = bpy.data.objects.get(nazwa)
    if o is None:
        o = bpy.data.objects.new(nazwa, None)
        bpy.context.scene.collection.objects.link(o)
    o.empty_display_type = "ARROWS"
    o.empty_display_size = 0.15
    o.location = poz
    o.rotation_euler = rot
    o["kokpit"] = 1


for fotel, x in (("pilot", -0.5), ("copilot", 0.5)):
    # kolumna: oś obrotu = X świata (w prawo); dodatni obrót = góra kolumny do przodu (od siebie)
    piv(f"PIV_COLUMN_{fotel}", Vector((x, -S_KOLUMNY, H_PODEST)), Euler((0, 0, 0)))
    # wolant: lokalne X wzdłuż kadłuba do przodu (+Y Blendera)
    piv(f"PIV_WHEEL_{fotel}", Vector((x, -S_WOLANTU, H_WOLANTU)), Euler((0, 0, math.radians(90))))

bpy.ops.wm.save_as_mainfile(filepath=WYJ)
print("zapisano", WYJ)
