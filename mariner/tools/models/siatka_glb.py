# Mała biblioteka do modeli liczonych skryptem (tylko numpy): bryły z fazką, toczenie, rurki, nity, zapis GLB. Układ = układ gry.
import json, struct
import numpy as np

OBR = np.array([[1, 1], [-1, 1], [-1, -1], [1, -1]], float)


class Siatka:
    def __init__(s): s.G = {}

    def quad(s, m, a, b, c, d, n=None):
        a, b, c, d = map(np.asarray, (a, b, c, d))
        if n is None:
            n = np.cross(b - a, c - a) + np.cross(c - a, d - a); l = np.linalg.norm(n)
            if l < 1e-12: return
            n = [n / l] * 4
        elif np.cross(c - a, d - b) @ np.asarray(n, float).sum(0) < 0:   # kolejność wierzchołków zgodna z normalną (dwustronny materiał)
            a, b, c, d = d, c, b, a; n = np.asarray(n, float)[::-1]
        s.G.setdefault(m, []).append((np.stack([a, b, c, d]).astype(float), np.asarray(n, float)))

    def pasek(s, m, prof):
        """Skóra między kolejnymi przekrojami; płaskie ścianki (blacha gięta)."""
        for p, q in zip(prof[:-1], prof[1:]):
            for k in range(len(p) - 1): s.quad(m, p[k], q[k], q[k + 1], p[k + 1])

    def rurka(s, m, pts, r, n=8, zamknij=False):
        pts = np.asarray(pts, float); pier = []; u = None
        for i, p in enumerate(pts):
            t = pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]; t = t / np.linalg.norm(t)
            if u is None: u = np.cross(t, (0, 1, 0) if abs(t[1]) < .9 else (1, 0, 0))
            u = u - t * (u @ t); u = u / np.linalg.norm(u); v = np.cross(t, u)
            k = np.arange(n + 1) * 2 * np.pi / n; N = np.cos(k)[:, None] * u + np.sin(k)[:, None] * v
            pier.append((p + (r[i] if np.ndim(r) else r) * N, N))
        for (P, N), (Q, M) in zip(pier[:-1], pier[1:]):
            for k in range(n): s.quad(m, P[k], P[k + 1], Q[k + 1], Q[k], [N[k], N[k + 1], M[k + 1], M[k]])
        if zamknij:
            for (P, _), zn, c in ((pier[0], -1, pts[0]), (pier[-1], 1, pts[-1])):
                t = (pts[1] - pts[0]) if zn < 0 else (pts[-1] - pts[-2]); nn = [zn * t / np.linalg.norm(t)] * 4
                for k in range(0, n - 1, 2): s.quad(m, c, P[k], P[k + 1], P[(k + 2)], nn)

    def walec(s, m, a, b, r, n=20, r2=None, faz=0.0015, krawedz=None):
        """Walec z fazką i dnami."""
        a, b = np.asarray(a, float), np.asarray(b, float); t = (b - a) / np.linalg.norm(b - a); r2 = r if r2 is None else r2
        s.rurka(m, [a + t * faz, b - t * faz], np.array([r, r2]), n)
        u = np.cross(t, (0, 1, 0) if abs(t[1]) < .9 else (1, 0, 0)); u /= np.linalg.norm(u); v = np.cross(t, u)
        k = np.arange(n + 1) * 2 * np.pi / n; K = np.cos(k)[:, None] * u + np.sin(k)[:, None] * v
        for c, ra, zn in ((a, r, -1), (b, r2, 1)):
            Z = c - zn * t * faz + ra * K; W = c + (ra - faz) * K
            for i in range(n): s.quad(krawedz or m, Z[i], Z[i + 1], W[i + 1], W[i])
            for i in range(0, n - 1, 2): s.quad(m, c, W[i], W[i + 1], W[i + 2], [zn * t] * 4)

    def klocek(s, m, c, w, faz=0.002, krawedz=None, os=None):
        """Prostopadłościan z fazką; w = wymiary, os = macierz osi (wiersze)."""
        c = np.asarray(c, float); h = np.asarray(w, float) / 2; O = np.eye(3) if os is None else np.asarray(os, float)
        kr = krawedz or m; f = min(faz, h.min() * .9)
        P = lambda q: c + np.asarray(q, float) @ O
        for ax in range(3):
            i, j = (ax + 1) % 3, (ax + 2) % 3
            for zn in (-1, 1):
                q = np.zeros((4, 3)); q[:, ax] = zn * h[ax]; q[:, i] = OBR[:, 0] * (h[i] - f); q[:, j] = OBR[:, 1] * (h[j] - f)
                n = np.zeros(3); n[ax] = zn; s.quad(m, *P(q), [n @ O] * 4)
        for ax in range(3):                                      # fazki krawędzi równoległych do ax
            i, j = (ax + 1) % 3, (ax + 2) % 3
            for a in (-1, 1):
                for b in (-1, 1):
                    q = np.zeros((4, 3)); q[:, ax] = [-h[ax] + f, h[ax] - f, h[ax] - f, -h[ax] + f]
                    q[:2, i] = a * h[i]; q[:2, j] = b * (h[j] - f); q[2:, i] = a * (h[i] - f); q[2:, j] = b * h[j]
                    n = np.zeros(3); n[i] = a; n[j] = b; s.quad(kr, *P(q), [(n @ O) / 2 ** .5] * 4)

    def nit(s, m, p, n, t, r=0.0042, wys=0.0022):
        n = np.asarray(n, float); t = np.asarray(t, float); b = np.cross(n, t)
        o = [p + r * (np.cos(a) * t + np.sin(a) * b) for a in np.arange(4) * np.pi / 2]
        for k in (0, 2): s.quad(m, p + n * wys, o[k], o[k + 1], o[(k + 2) % 4], [n] * 4)

    def tarcza(s, m, c, n, r, ile=10, wys=0.0):
        """Płaskie koło (np. otwór w osłonie lufy)."""
        n = np.asarray(n, float); u = np.cross(n, (0, 0, 1) if abs(n[2]) < .9 else (0, 1, 0)); u /= np.linalg.norm(u); v = np.cross(n, u)
        c = np.asarray(c, float) + n * wys; k = np.arange(ile + 1) * 2 * np.pi / ile; W = c + r * (np.cos(k)[:, None] * u + np.sin(k)[:, None] * v)
        for i in range(0, ile - 1, 2): s.quad(m, c, W[i], W[i + 1], W[i + 2], [n] * 4)


def lin(c): return [((v / 255 + .055) / 1.055) ** 2.4 for v in c] + [1.0]


def zapisz(plik, wezly, MAT):
    """wezly = {nazwa: Siatka}; MAT = {klucz: (nazwa, sRGB, metal, szorstkość)}."""
    buf = b""; bv = []; ac = []; mats = []; ktory = {}; siatki = []; tr = 0
    for S in wezly.values():
        prim = []
        for m, q in S.G.items():
            P = np.concatenate([a for a, _ in q]).astype(np.float32); N = np.concatenate([b for _, b in q]).astype(np.float32)
            I = (np.arange(len(q), dtype=np.uint32)[:, None] * 4 + np.array([0, 1, 2, 0, 2, 3], np.uint32)).ravel(); tr += len(I) // 3
            ix = []
            for arr, typ, cel in ((P, "VEC3", 34962), (N, "VEC3", 34962), (I, "SCALAR", 34963)):
                bv.append({"buffer": 0, "byteOffset": len(buf), "byteLength": arr.nbytes, "target": cel}); buf += arr.tobytes()
                ac.append({"bufferView": len(bv) - 1, "componentType": 5125 if typ == "SCALAR" else 5126, "count": len(arr), "type": typ})
                if arr is P: ac[-1].update(min=P.min(0).tolist(), max=P.max(0).tolist())
                ix.append(len(ac) - 1)
            if m not in ktory:
                n, k, me, ro = MAT[m]; ktory[m] = len(mats)
                mats.append({"name": n, "doubleSided": True, "pbrMetallicRoughness": {"baseColorFactor": lin(k), "metallicFactor": me, "roughnessFactor": ro}})
            prim.append({"attributes": {"POSITION": ix[0], "NORMAL": ix[1]}, "indices": ix[2], "material": ktory[m]})
        siatki.append({"primitives": prim})
    j = {"asset": {"version": "2.0", "generator": "siatka_glb.py"}, "scene": 0, "scenes": [{"nodes": list(range(len(wezly)))}],
         "nodes": [{"name": n, "mesh": i} for i, n in enumerate(wezly)], "meshes": siatki, "materials": mats, "accessors": ac,
         "bufferViews": bv, "buffers": [{"byteLength": len(buf)}]}
    js = json.dumps(j, separators=(",", ":")).encode(); js += b" " * (-len(js) % 4)
    open(plik, "wb").write(struct.pack("<III", 0x46546C67, 2, 28 + len(js) + len(buf)) + struct.pack("<II", len(js), 0x4E4F534A) + js + struct.pack("<II", len(buf), 0x004E4942) + buf)
    print(plik, "trojkaty", tr, "MB", round((len(js) + len(buf)) / 1e6, 1))
