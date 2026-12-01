#!/usr/bin/env python3
"""Wspólne kroki obróbki modeli Rodin Gen-2.5-Max (connector, tekstury 6144 px,
setki tysięcy trójkątów) do gry: wczytanie GLB bez trimesh (pamięć), wycinanie
trójkątów maską, odchudzanie meshoptimizer (zachowuje wierzchołki i UV, szwy
tekstur bez dziur), tekstury 2048 px JPEG z poprawką pod CinematicLook i zapis.
Używają: trim_rodin_engine.py, prep_rodin_max.py.
"""
import io, json, struct
import numpy as np
from PIL import Image, ImageEnhance
import meshoptimizer
import trimesh


class Rodin:
    def __init__(self, path):
        d = open(path, 'rb').read()
        jl = struct.unpack('<I', d[12:16])[0]
        self.js = json.loads(d[20:20 + jl]); self.bin = d[20 + jl + 8:]
        p = self.js['meshes'][0]['primitives'][0]
        self.V = self._acc(p['attributes']['POSITION']).astype(np.float64)
        self.F = self._acc(p['indices']).reshape(-1, 3).astype(np.int64)
        uv = self._acc(p['attributes']['TEXCOORD_0']).copy()
        self.UV = uv  # układ glTF (v w dół)
        m = self.js['materials'][0]
        self.tex = {k: self.img(v['index']) for k, v in (
            ('base', m['pbrMetallicRoughness']['baseColorTexture']),
            ('mr', m['pbrMetallicRoughness']['metallicRoughnessTexture']), ('normal', m['normalTexture']))}

    def _acc(self, i):
        a = self.js['accessors'][i]; bv = self.js['bufferViews'][a['bufferView']]
        n = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3, 'VEC4': 4}[a['type']]
        dt = {5126: np.float32, 5125: np.uint32, 5123: np.uint16}[a['componentType']]
        off = bv.get('byteOffset', 0) + a.get('byteOffset', 0)
        r = np.frombuffer(self.bin, dt, a['count'] * n, off)
        return r.reshape(-1, n) if n > 1 else r

    def img(self, tex_index):
        src = self.js['textures'][tex_index]['source']
        bv = self.js['bufferViews'][self.js['images'][src]['bufferView']]; o = bv.get('byteOffset', 0)
        return Image.open(io.BytesIO(self.bin[o:o + bv['byteLength']]))

    def face_hsv(self, size=1024):
        """Barwa tekstury w środku każdego trójkąta (H, S, V 0..255)."""
        t = np.asarray(self.tex['base'].convert('RGB').resize((size, size)).convert('HSV')).astype(int)
        uc = self.UV[self.F].mean(1)
        px = (uc[:, 0] * (size - 1)).clip(0, size - 1).astype(int); py = (uc[:, 1] * (size - 1)).clip(0, size - 1).astype(int)
        return t[py, px]

    def keep(self, mask):
        self.F = self.F[mask]
        used = np.unique(self.F); rm = -np.ones(len(self.V), np.int64); rm[used] = np.arange(len(used))
        self.V, self.UV, self.F = self.V[used], self.UV[used], rm[self.F]

    def simplify(self, target_tris, error=0.02):
        if target_tris >= len(self.F):
            return
        idx = self.F.astype(np.uint32).ravel()
        dst = np.zeros_like(idx)
        n = meshoptimizer.simplify(dst, idx, self.V.astype(np.float32), target_index_count=target_tris * 3,
                                   target_error=error)
        self.F = dst[:n].reshape(-1, 3).astype(np.int64)
        self.keep(np.ones(len(self.F), bool))

    def transform(self, M):
        self.V = self.V @ M[:3, :3].T + M[:3, 3]

    def export(self, out, name, tex=2048, saturation=1.0, brightness=1.0, min_rough=0.5, metal_scale=1.0, recolor=None):
        bc = self.tex['base'].convert('RGB').resize((tex, tex), Image.LANCZOS)
        if recolor is not None:
            bc = recolor(bc)
        bc = ImageEnhance.Brightness(ImageEnhance.Color(bc).enhance(saturation)).enhance(brightness)
        a = np.asarray(self.tex['mr'].convert('RGB').resize((tex, tex), Image.LANCZOS)).copy()
        a[..., 1] = np.maximum(a[..., 1], int(min_rough * 255)); a[..., 2] = (a[..., 2] * metal_scale).astype(np.uint8)
        mat = trimesh.visual.material.PBRMaterial(name='Rodin_' + name, baseColorTexture=_jpeg(bc),
                metallicRoughnessTexture=_jpeg(Image.fromarray(a)),
                normalTexture=_jpeg(self.tex['normal'].convert('RGB').resize((tex, tex), Image.LANCZOS)),
                metallicFactor=1.0, roughnessFactor=1.0)
        uv = self.UV.copy(); uv[:, 1] = 1 - uv[:, 1]  # trimesh: v w górę
        m = trimesh.Trimesh(self.V, self.F, process=False)
        m.visual = trimesh.visual.TextureVisuals(uv=uv, material=mat)
        trimesh.Scene({name: m}).export(out)
        print(f"{out}: {len(self.F)} trójkątów, {np.round(m.bounds, 3).tolist()}")


def _jpeg(im):
    b = io.BytesIO(); im.save(b, 'JPEG', quality=90); b.seek(0); return Image.open(b)
