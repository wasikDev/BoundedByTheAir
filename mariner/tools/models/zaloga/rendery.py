"""Rendery z gotowego ZALOGA.glb w próbnych pozach. python3 rendery.py <glb> <katalog> <ujęcie…>  (rzad tyl twarze siedzi kabina)"""
import sys, os, math; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy, scena
from mathutils import Matrix, Vector, Quaternion
KB = ["kombinezon", "kolnierz_kombinezon", "pas", "buty"]
KSZ = lambda a, b: [a, "kolnierz_" + ("khaki" if a.endswith("khaki") else "koszula"), b, "pas_koszula", "buty"]
ZALOGA = {
    "pilot": ["cialo_A", "oczy_A", "czapka_khaki", "wlosy", "sluchawki_czapka", "kamizelka_koszula"] + KSZ("koszula_khaki", "spodnie_khaki"),
    "mechanik": ["cialo_C", "oczy_C", "czapka", "wlosy", "sluchawki_czapka"] + KSZ("koszula", "spodnie"),
    "radio": ["cialo_B", "oczy_B", "wlosy", "sluchawki", "kamizelka_koszula"] + KSZ("koszula", "spodnie"),
    "strzelec": ["cialo_D", "oczy_D", "helm", "kamizelka"] + KB,
}
# pozy: obroty w osiach postaci (stopnie): x + = do tyłu/zgięcie w przód ujemne; kolejność x,y,z wokół osi świata w stawie
def obroc(a, k, x=0, y=0, z=0):
    b = a.pose.bones[k]; bpy.context.view_layer.update(); M = b.matrix.copy(); h = M.translation.copy()
    R = (Matrix.Rotation(math.radians(z), 4, "Z") @ Matrix.Rotation(math.radians(y), 4, "Y") @ Matrix.Rotation(math.radians(x), 4, "X"))
    b.matrix = Matrix.Translation(h) @ R @ Matrix.Translation(-h) @ M; bpy.context.view_layer.update()
SK = float(os.environ.get('SK', '-45'))
def celuj(a, k, kier):
    """Kieruje kość wzdłuż wektora (układ postaci: x w prawo, y w przód, z w górę)."""
    b = a.pose.bones[k]; bpy.context.view_layer.update(); M = b.matrix.copy(); h = M.translation.copy(); q = (b.tail - b.head).rotation_difference(Vector(kier)); b.matrix = Matrix.Translation(h) @ q.to_matrix().to_4x4() @ Matrix.Translation(-h) @ M; bpy.context.view_layer.update()
def skrec(a, k, kat):
    """Obrót kości wokół własnej osi (nawracanie przedramienia)."""
    b = a.pose.bones[k]; bpy.context.view_layer.update(); b.matrix = b.matrix @ Matrix.Rotation(math.radians(kat), 4, "Y"); bpy.context.view_layer.update()
def poza(a, r):
    if r == "stoi":
        for s, zn in (("_L", -1), ("_P", 1)):
            celuj(a, "Udo" + s, (zn * .04, .02, -1)); celuj(a, "Lydka" + s, (zn * .03, -.05, -1)); obroc(a, "Stopa" + s, 0, zn * 0, 0); celuj(a, "Stopa" + s, (zn * .25, 1, -.35))
            obroc(a, "Obojczyk" + s, 0, zn * 10); celuj(a, "Ramie" + s, (zn * .24, -.03, -1)); celuj(a, "Przedramie" + s, (zn * .10, .28, -1)); skrec(a, "Przedramie" + s, zn * SK); celuj(a, "Dlon" + s, (zn * .02, .20, -1)); obroc(a, "Palce1" + s, 0, zn * 22); obroc(a, "Palce2" + s, 0, zn * 28)
    if r == "siedzi":
        obroc(a, "Miednica", 8)
        for s, zn in (("_L", -1), ("_P", 1)):
            celuj(a, "Udo" + s, (zn * .16, 1, .10)); celuj(a, "Lydka" + s, (zn * .02, .30, -1)); celuj(a, "Stopa" + s, (zn * .1, 1, -.10))
            celuj(a, "Ramie" + s, (zn * .22, .50, -1)); celuj(a, "Przedramie" + s, (-zn * .10, 1, .12)); celuj(a, "Dlon" + s, (-zn * .25, 1, .05)); obroc(a, "Palce1" + s, -45); obroc(a, "Palce2" + s, -50)
        obroc(a, "Glowa", 0, 0, 12)
    if r == "pochyl":
        for s, zn in (("_L", -1), ("_P", 1)):
            celuj(a, "Udo" + s, (zn * .08, .45 if zn < 0 else .15, -1)); celuj(a, "Lydka" + s, (zn * .04, -.30, -1)); celuj(a, "Stopa" + s, (zn * .15, 1, -.3))
        obroc(a, "Miednica", -12); obroc(a, "Brzuch", -14); obroc(a, "Klatka", -10); obroc(a, "Szyja", 12); obroc(a, "Glowa", 10)
        for s, zn in (("_L", -1), ("_P", 1)): celuj(a, "Ramie" + s, (zn * .30, .9, -.55)); celuj(a, "Przedramie" + s, (-zn * .10, 1, .10)); celuj(a, "Dlon" + s, (-zn * .15, 1, .0)); obroc(a, "Palce1" + s, -50); obroc(a, "Palce2" + s, -50)
def postac(glb, czesci, x, r, kat=0):
    przed = set(bpy.data.objects); bpy.ops.import_scene.gltf(filepath=glb); nowe = [o for o in bpy.data.objects if o not in przed]
    a = next(o for o in nowe if o.type == "ARMATURE"); 
    for o in nowe:
        if o.type == "MESH" and o.name.split(".")[0] not in czesci: bpy.data.objects.remove(o)
    poza(a, r); a.location = (x, 0, 0); a.rotation_mode = "XYZ"; a.rotation_euler.z += math.radians(kat); return a
if __name__ == "__main__":
    glb, kat = sys.argv[1:3]
    for u in sys.argv[3:]:
        scena.czysto(); scena.studio((.30, .31, .33)); K = scena.kamera
        pod = scena.siatka("podloga", [(-9, -9, -.022), (9, -9, -.022), (9, 9, -.022), (-9, 9, -.022)], [[0, 1, 2, 3]], mat=scena.material("p", (.16, .165, .17), .9))
        if u in ("rzad", "tyl"):
            for i, (n, c) in enumerate(ZALOGA.items()): postac(glb, c, 1.35 - i * .9, "stoi", 180 if u == "tyl" else (12 - 8 * i))
            K((0, 5.6, 1.25), (0, 0, .90), 50); scena.render(f"{kat}/{u}.png", 1600, 900, 40)
        if u == "twarze":
            for i, (n, c) in enumerate(ZALOGA.items()): postac(glb, c, .81 - i * .54, "stoi", 14 - 9 * i)
            K((0, 2.6, 1.62), (0, 0, 1.52), 50); scena.render(f"{kat}/{u}.png", 1800, 700, 48)
        if u == "siedzi":
            postac(glb, ZALOGA["pilot"], .75, "siedzi", -50); postac(glb, ZALOGA["strzelec"], -.75, "pochyl", -60)
            K((0, 4.6, 1.5), (0, 0, .85), 50); scena.render(f"{kat}/{u}.png", 1400, 900, 40)
