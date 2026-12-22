"""Wspólne: siatki z numpy, światła, kamery i rendery podglądu (bpy z PyPI, Cycles CPU)."""
import bpy, math, numpy as np
from mathutils import Vector

def czysto():
    bpy.ops.wm.read_factory_settings(use_empty=True)

def siatka(nazwa, v, f, uv=None, uvf=None, mat=None, gladkie=True):
    me = bpy.data.meshes.new(nazwa)
    me.from_pydata([tuple(x) for x in v], [], [list(x) for x in f]); me.update()
    if uv is not None:
        l = me.uv_layers.new(name="UVMap")
        l.data.foreach_set("uv", np.concatenate([uv[list(q)] for q in uvf]).astype(np.float32).ravel())
    o = bpy.data.objects.new(nazwa, me); bpy.context.scene.collection.objects.link(o)
    if mat: me.materials.append(mat)
    if gladkie: me.shade_smooth()
    return o

def wytnij(v, sciany, uv=None):
    """Podzbiór ścian [(iv, ivt)] z przenumerowaniem. Zwraca (v2, f2, mapa_starych_indeksów, uvf)."""
    st = np.unique([i for f, _ in sciany for i in f]); m = -np.ones(len(v), int); m[st] = np.arange(len(st))
    return v[st], [[int(m[i]) for i in f] for f, _ in sciany], st, [t for _, t in sciany]

def material(nazwa, kolor, ro=0.85, me=0.0):
    m = bpy.data.materials.new(nazwa); m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*kolor, 1); b.inputs["Roughness"].default_value = ro; b.inputs["Metallic"].default_value = me
    return m

def studio(tlo=(0.32, 0.34, 0.36), sila=1.0):
    s = bpy.context.scene
    s.render.engine = "CYCLES"; s.cycles.device = "CPU"; s.cycles.use_denoising = True; s.cycles.max_bounces = 4
    s.view_settings.view_transform = "AgX"
    w = bpy.data.worlds.new("W"); s.world = w; w.use_nodes = True
    w.node_tree.nodes["Background"].inputs[0].default_value = (*tlo, 1); w.node_tree.nodes["Background"].inputs[1].default_value = 0.7 * sila
    for (poz, e, r, k) in (((-2.5, 3.5, 3.5), 260, 1.6, (1, .95, .88)), ((3.5, 2.0, 2.2), 90, 2.0, (.85, .92, 1)), ((0.5, -3.5, 3.2), 200, 1.2, (1, 1, 1))):
        l = bpy.data.lights.new("L", "AREA"); l.energy = e * sila; l.size = r; l.color = k
        o = bpy.data.objects.new("L", l); s.collection.objects.link(o); o.location = poz
        o.rotation_euler = (Vector((0, 0, 1.0)) - Vector(poz)).to_track_quat("-Z", "Y").to_euler()

def kamera(poz, cel, ogn=70):
    s = bpy.context.scene
    c = bpy.data.objects.get("Kam")
    if not c:
        c = bpy.data.objects.new("Kam", bpy.data.cameras.new("Kam")); s.collection.objects.link(c)
    c.data.lens = ogn; c.location = poz
    c.rotation_euler = (Vector(cel) - Vector(poz)).to_track_quat("-Z", "Y").to_euler(); s.camera = c

def render(plik, w=500, h=900, probki=24):
    s = bpy.context.scene
    s.render.resolution_x, s.render.resolution_y, s.cycles.samples = w, h, probki
    s.render.image_settings.file_format = "PNG"; s.render.filepath = plik
    bpy.ops.render.render(write_still=True)

def zloz(pliki, wyj, kol=None):
    from PIL import Image
    im = [Image.open(p).convert("RGB") for p in pliki]; kol = kol or len(im)
    w, h = im[0].size; wr = -(-len(im) // kol)
    a = Image.new("RGB", (w * kol, h * wr))
    for i, x in enumerate(im): a.paste(x, (w * (i % kol), h * (i // kol)))
    a.save(wyj, quality=90)
