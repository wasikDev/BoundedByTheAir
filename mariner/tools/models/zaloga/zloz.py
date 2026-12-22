"""Składa części w ZALOGA.glb: wspólny szkielet 29 kości i osobne siatki do włączania. python3 zloz.py <katalog części> <wyjście.glb>"""
import sys, os; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy, numpy as np
import scena, cialo, ubrania as U
from ubrania import gladki

GLOWA = {"wlosy", "czapka", "czapka_khaki", "helm", "sluchawki", "sluchawki_czapka", "oczy_A", "oczy_B", "oczy_C", "oczy_D"}
CZESCI = {  # siatka: (kolor, normal, orm, chropowatość)
    **{f"cialo_{t}": (f"cialo_{t}", f"cialo_{t}", None, .52) for t in "ABCD"}, **{f"oczy_{t}": (f"oczy_{t}", None, None, .12) for t in "ABCD"},
    "kombinezon": ("kombinezon", "kombinezon", None, .92), "koszula": ("koszula", "koszula", None, .92), "spodnie": ("spodnie", "spodnie", None, .92),
    **{k: (k, k, k, 1) for k in ("kamizelka", "kamizelka_koszula", "buty", "wlosy", "czapka", "czapka_khaki", "helm", "sluchawki", "sluchawki_czapka", "pas", "pas_koszula", "kolnierz_kombinezon", "kolnierz_koszula", "kolnierz_khaki")},
}
WARIANTY = {"koszula_khaki": "koszula", "spodnie_khaki": "spodnie"}   # ta sama siatka, inny kolor

def szkielet():
    st = cialo.stawy_gry(cialo.do_metrow(cialo.ksztalt(None))); a = bpy.data.armatures.new("Szkielet"); o = bpy.data.objects.new("Zaloga", a); bpy.context.scene.collection.objects.link(o)
    bpy.context.view_layer.objects.active = o; bpy.ops.object.mode_set(mode="EDIT")
    for n, (p, k, r) in st.items():
        b = a.edit_bones.new(n); b.head, b.tail = p, k; b.roll = 0
        if r: b.parent = a.edit_bones[r]
    bpy.ops.object.mode_set(mode="OBJECT"); return o

def obraz(p, kolor):
    i = bpy.data.images.load(p); i.colorspace_settings.name = "sRGB" if kolor else "Non-Color"; return i

def material(kat, n, kol, nor, orm, ro):
    m = bpy.data.materials.new("MAT_" + n); m.use_nodes = True; t = m.node_tree; b = t.nodes["Principled BSDF"]; L = t.links
    def tex(p, k): x = t.nodes.new("ShaderNodeTexImage"); x.image = obraz(f"{kat}/{p}.jpg", k); return x
    L.new(tex(kol + "_kolor", True).outputs[0], b.inputs["Base Color"]); b.inputs["Roughness"].default_value = ro
    if nor: x = t.nodes.new("ShaderNodeNormalMap"); L.new(tex(nor + "_normal", False).outputs[0], x.inputs["Color"]); L.new(x.outputs[0], b.inputs["Normal"])
    if orm: s = t.nodes.new("ShaderNodeSeparateColor"); L.new(tex(orm + "_orm", False).outputs[0], s.inputs[0]); L.new(s.outputs["Green"], b.inputs["Roughness"]); L.new(s.outputs["Blue"], b.inputs["Metallic"])
    return m

def wagi(n, v):
    if n.startswith("sluchawki"):
        t = gladki(v[:, 2], 1.36, 1.56); return {"Glowa": t, "Klatka": 1 - t}
    if n in GLOWA: return {"Glowa": np.ones(len(v))}
    W = U.wagi_z_ciala(v, 2 if n.startswith("cialo") else 8)
    if n.startswith(("kamizelka", "pas", "kolnierz")):   # sztywniejsze od ciała: bez ramion, przejścia rozmyte po wysokości
        for s in "LP":
            for k in ("Ramie", "Przedramie", "Dlon"): W["Klatka"] = W["Klatka"] + W.pop(f"{k}_{s}", 0)
            W["Miednica"] = W["Miednica"] + W.pop(f"Udo_{s}", 0)
        if n.startswith("kamizelka"):
            z = v[:, 2]; ob = W["Obojczyk_L"] + W["Obojczyk_P"]; W = {"Miednica": .35 * (1 - gladki(z, .98, 1.10)), "Brzuch": 0, "Klatka": 0, "Obojczyk_L": W["Obojczyk_L"] * .5, "Obojczyk_P": W["Obojczyk_P"] * .5}
            r = 1 - W["Miednica"] - W["Obojczyk_L"] - W["Obojczyk_P"]; t = gladki(z, 1.08, 1.26); W["Brzuch"] = r * (1 - t); W["Klatka"] = r * t
        if n.startswith("kolnierz"): W = {"Klatka": W["Klatka"] + W["Glowa"] + W["Brzuch"] + .6 * W["Szyja"], "Szyja": .4 * W["Szyja"], "Obojczyk_L": W["Obojczyk_L"], "Obojczyk_P": W["Obojczyk_P"]}
    return W

if __name__ == "__main__":
    kat, wyj = sys.argv[1:3]; scena.czysto(); arm = szkielet(); razem = 0
    for n, (kol, nor, orm, ro) in CZESCI.items():
        d = np.load(f"{kat}/{n}.npz"); v, t, uv = d["v"], d["t"], d["uv"]; razem += len(t)
        fn = np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]]); nv = np.zeros_like(v); [np.add.at(nv, t[:, i], fn) for i in range(3)]; nv /= np.linalg.norm(nv, axis=1, keepdims=True) + 1e-12
        def dodaj(nn, mat, maska=None):
            T, uw = (t, uv.reshape(-1, 3, 2)) if maska is None else (t[maska], uv.reshape(-1, 3, 2)[maska])
            o = scena.siatka(nn, v, T.tolist(), uw.reshape(-1, 2), np.arange(len(T) * 3).reshape(-1, 3), mat);
            if maska is not None: o.data.normals_split_custom_set_from_vertices(nv.tolist())   # bez szwu w cieniowaniu
            o.parent = arm; o.modifiers.new("A", "ARMATURE").object = arm
            W = wagi(n, v); K = list(W); M = np.stack([np.broadcast_to(W[k], (len(v),)) for k in K], 1).copy()
            if M.shape[1] > 4: M[M < np.sort(M, 1)[:, [-4]]] = 0
            M /= M.sum(1, keepdims=True)
            for j, k in enumerate(K):
                g = o.vertex_groups.new(name=k)
                for i in np.nonzero(M[:, j] > .004)[0]: g.add([int(i)], float(M[i, j]), "REPLACE")
        if n.startswith("cialo"):   # ramiona do 70% przedramienia osobno (rece_A..D): pod kombinezonem wyłączone, nie przebijają przez rękaw
            st = {k: np.array(x[0]) for k, x in cialo.stawy_gry(cialo.do_metrow(cialo.ksztalt(None))).items()}; W = U.wagi_z_ciala(v, 2); m = np.zeros(len(v), bool)
            for s in "LP":
                a, b = st[f"Przedramie_{s}"], st[f"Dlon_{s}"]; u = (v - a) @ (b - a) / ((b - a) @ (b - a)); r = W[f"Ramie_{s}"] + W[f"Przedramie_{s}"] + W[f"Dlon_{s}"]
                m |= (r > .5) & (u < .70)
            m = m[t].all(1); M0 = material(kat, n, kol, nor, orm, ro); dodaj(n, M0, ~m); dodaj("rece" + n[5:], M0, m); print(n, "ręce", m.sum(), "tr")
        else: dodaj(n, material(kat, n, kol, nor, orm, ro))
        for w, b in WARIANTY.items():
            if b == n: dodaj(w, material(kat, w, w, nor, orm, ro))
    bpy.ops.export_scene.gltf(filepath=wyj, export_format="GLB", export_yup=True, export_apply=False, export_animations=False, export_image_format="JPEG", export_jpeg_quality=90, export_tangents=True)
    print("ZALOGA", razem, "tr,", os.path.getsize(wyj) // 1024, "KB")
