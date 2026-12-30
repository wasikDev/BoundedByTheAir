# Stanowiska strzelców burtowych wg PBM-3D (modele GPT, 2026-12-30) zamiast przesuwanych włazów H03 i km na słupkach. Opis: docs/STANOWISKO_STRZELCA.md.
#   python3 burty_gpt.py [PBM3D_BURTY.glb PBM3D_KM_BURTOWY.glb PBM3D_RYNNA.glb]     (tylko numpy; potem szkielet_tylu.py; można uruchamiać ponownie)
#
# 1. BURTY_LICO.glb: blacha poszycia na czterech skrzydłach włazów, wycięta z kształtu i UV kadłuba (przed usunięciem starych włazów).
# 2. PBM3D_gra.glb i SRODEK_TYL_WYPOSAZENIE.glb: znikają stare włazy, km, półki, skrzynki, słupek i stopień; wykładzina dostaje większy otwór.
#    Otwór w poszyciu wycina samolot.gdshader (w_burcie), te same granice.
# 3. PBM3D_geometria.json: przeszkody (stopień, złożone skrzydła).
# 4. Modele GPT do assets/stanowiska bez zmian poza kolorami wierzchołków na szybach (shader szyb czyta z nich numer tafli).
import json, os, struct, sys
import numpy as np
from kokpit_1_0 import Glb, Pisarz
from lozka_gpt import GEO, GRA, PLIK, usun

Z0, Z1, Y0, Y1, R = 13.805, 14.855, 1.88, 2.93, 0.12        # otwór w burcie i promień narożników
ZAWIAS_X, ZAWIAS_Z, PODZIAL = 1.07, 14.880, 14.335           # oś tylnego skrzydła, oś łącząca skrzydła
OKNO = (14.09, 2.16, 0.112)                                  # szyba Ø220 w przednim skrzydle
SRODEK = f"{GRA}/stanowiska/SRODEK_TYL_WYPOSAZENIE.glb"


def odejmij(T, wiel, osie=(2, 1)):
    """Trójkąty T (lista tablic 3×k, kolumny osie = współrzędne wielokąta) bez wnętrza wypukłego wielokąta."""
    p = np.asarray(wiel, float); q = np.roll(p, -1, 0)
    if (p[:, 0] * q[:, 1] - q[:, 0] * p[:, 1]).sum() < 0: p = p[::-1]; q = np.roll(p, -1, 0)
    def polowa(W, f, zn):
        r = []
        for i in range(len(W)):
            j = (i + 1) % len(W); a, b = zn * f[i], zn * f[j]
            if a >= 0: r.append(W[i])
            if (a > 0 > b) or (a < 0 < b): r.append(W[i] + (W[j] - W[i]) * (a / (a - b)))
        return r
    wyn = []
    for t in T:
        z = t[:, list(osie)]
        if (z.max(0) <= p.min(0)).any() or (z.min(0) >= p.max(0)).any(): wyn.append(t); continue
        reszta, kaw = list(t), []
        for a, b in zip(p, q):
            f = [(b[0] - a[0]) * (w[osie[1]] - a[1]) - (b[1] - a[1]) * (w[osie[0]] - a[0]) for w in reszta]
            zew, reszta = polowa(reszta, f, -1), polowa(reszta, f, 1)
            if len(zew) > 2: kaw.append(zew)
            if len(reszta) < 3: reszta = []; break
        if not reszta: wyn.append(t); continue                  # cały na zewnątrz
        wyn += [np.array([w[0], w[k], w[k + 1]]) for w in kaw for k in range(1, len(w) - 1)]
    return [t for t in wyn if np.linalg.norm(np.cross(t[1, :3] - t[0, :3], t[2, :3] - t[0, :3])) > 1e-8]


def lico():
    """Blacha skrzydeł: położenie z trójkątów poszycia i starych włazów (szpara po szwie wypełniona liniowo), UV kadłuba (rzut z boku, więc liniowe w z i y)."""
    g = Glb(PLIK); n = {w["name"]: w for w in g.g["nodes"]}
    if "mesh" not in n["WLAZ_H03_L"]: print("lico skrzydeł: stare włazy już usunięte, BURTY_LICO.glb zostaje"); return
    pis = Pisarz(); G = {"asset": {"version": "2.0", "generator": "burty_gpt.py"}, "scene": 0, "scenes": [{"nodes": []}], "nodes": [], "meshes": [],
                         "materials": [{"name": "MAT_Hull", "pbrMetallicRoughness": {}}]}
    for lit, s in (("L", -1), ("P", 1)):
        TT, UU, TG = [], [], []
        for w in ("STATYKA", "WLAZ_H03_" + lit):
            for p in g.g["meshes"][n[w]["mesh"]]["primitives"]:
                if g.g["materials"][p["material"]]["name"] != "MAT_Hull" or "TEXCOORD_0" not in p["attributes"]: continue
                A = lambda k: g.akc(p["attributes"][k]).astype(float)
                P = A("POSITION") + n[w].get("translation", [0, 0, 0]); I = g.akc(p["indices"]).reshape(-1, 3).astype(int); T = P[I]
                m = (T[:, :, 0] * s > .8).all(1) & (T[:, :, 2].max(1) > 13.7) & (T[:, :, 2].min(1) < 14.95) & (T[:, :, 1].max(1) > 1.8) & (T[:, :, 1].min(1) < 3.0) \
                    & (A("NORMAL")[I].mean(1)[:, 0] * s > .1)
                TT.append(T[m]); UU.append(A("TEXCOORD_0")[I[m]]); TG.append(A("TANGENT")[I[m]].reshape(-1, 4))
        T, U, TG = map(np.concatenate, (TT, UU, TG)); V = T.reshape(-1, 3)
        M = np.c_[V[:, 2], V[:, 1], np.ones(len(V))]; ku = np.linalg.lstsq(M, U.reshape(-1, 2), rcond=None)[0]; assert abs(M @ ku - U.reshape(-1, 2)).max() < 1e-4
        zn_t, zn_w = np.sign(TG[:, 2].mean()), np.sign(TG[:, 3].mean())
        zs, ys = np.arange(13.78, 14.885, .01), np.arange(1.86, 2.955, .01); F = np.full((len(ys), len(zs)), np.nan)
        for t in T:                                              # |x| poszycia na siatce co 1 cm
            d = (t[1, 2] - t[0, 2]) * (t[2, 1] - t[0, 1]) - (t[2, 2] - t[0, 2]) * (t[1, 1] - t[0, 1])
            if abs(d) < 1e-10: continue
            Z, Y = np.meshgrid(zs, ys); u = ((Z - t[0, 2]) * (t[2, 1] - t[0, 1]) - (t[2, 2] - t[0, 2]) * (Y - t[0, 1])) / d
            v = ((t[1, 2] - t[0, 2]) * (Y - t[0, 1]) - (Z - t[0, 2]) * (t[1, 1] - t[0, 1])) / d
            ok = (u >= -1e-6) & (v >= -1e-6) & (u + v <= 1 + 1e-6); x = s * (t[0, 0] + u * (t[1, 0] - t[0, 0]) + v * (t[2, 0] - t[0, 0])); F[ok] = np.fmax(F[ok], x[ok])
        print(f"lico {lit}: szpara po szwie {np.isnan(F).mean():.1%}, x {np.nanmin(F):.3f}–{np.nanmax(F):.3f}")
        for r in F: b = np.isnan(r); r[b] = np.interp(zs[b], zs[~b], r[~b])
        Fz, Fy = np.gradient(F, .01, axis=1), np.gradient(F, .01, axis=0)
        def pole(A, z, y):
            i, k = np.clip((z - zs[0]) / .01, 0, len(zs) - 1.001), np.clip((y - ys[0]) / .01, 0, len(ys) - 1.001); a, b = i.astype(int), k.astype(int); fa, fb = i - a, k - b
            return (A[b, a] * (1 - fa) + A[b, a + 1] * fa) * (1 - fb) + (A[b + 1, a] * (1 - fa) + A[b + 1, a + 1] * fa) * fb
        for nazwa, a, b, os_z in (("PRZOD", Z0 + .003, PODZIAL - .001, PODZIAL), ("TYL", PODZIAL + .001, Z1 - .003, ZAWIAS_Z)):
            kat = np.linspace(0, np.pi / 2, 7); dol, gora, r = Y0 + .003, Y1 - .003, R - .003
            yy = np.unique(np.round(np.r_[dol + r * (1 - np.cos(kat)), np.linspace(dol + r, gora - r, 30), gora - r * (1 - np.cos(kat))], 5))
            w = np.array([r - np.sqrt(max(0, r * r - max(dol + r - y, y - gora + r, 0) ** 2)) for y in yy])      # ile zabiera zaokrąglony narożnik
            u = np.linspace(0, 1, 22); Zs = (a + w)[:, None] + u * (b - a - w)[:, None] if nazwa == "PRZOD" else a + u * (b - w - a)[:, None]
            K = np.stack([Zs, np.repeat(yy[:, None], len(u), 1)], -1); tr = []
            for j in range(len(yy) - 1):
                for i in range(len(u) - 1):
                    q = [np.array([0, K[c][1], K[c][0]]) for c in ((j, i), (j, i + 1), (j + 1, i + 1), (j + 1, i))]; tr += [np.array([q[0], q[1], q[2]]), np.array([q[0], q[2], q[3]])]
            if nazwa == "PRZOD":
                k = np.arange(40) * np.pi / 20; tr = odejmij([t + np.array([0, 0, 0]) for t in tr], np.c_[OKNO[0] + OKNO[2] * np.cos(k), OKNO[1] + OKNO[2] * np.sin(k)])
            Q = np.array(tr).reshape(-1, 3); z, y = Q[:, 2], Q[:, 1]
            P = np.c_[s * pole(F, z, y), y, z]; N = np.c_[np.full(len(z), float(s)), -pole(Fy, z, y), -pole(Fz, z, y)]; N /= np.linalg.norm(N, axis=1)[:, None]
            t = np.c_[s * pole(Fz, z, y), 0 * z, np.ones(len(z))] * zn_t; t -= N * (t * N).sum(1)[:, None]; t /= np.linalg.norm(t, axis=1)[:, None]
            I = np.arange(len(P)).reshape(-1, 3); c = np.cross(P[I[:, 1]] - P[I[:, 0]], P[I[:, 2]] - P[I[:, 0]]); zle = (c * N[I[:, 0]]).sum(1) < 0; I[zle] = I[zle][:, ::-1]
            W, od = np.unique(np.round(np.c_[P, N, np.c_[z, y, np.ones(len(z))] @ ku, t], 6), axis=0, return_inverse=True); I = od.ravel()[I].astype(np.uint32)
            os_ = np.array([s * ZAWIAS_X, Y0, os_z])
            G["meshes"].append({"name": f"LICO_WLAZ_{lit}_{nazwa}", "primitives": [{"material": 0, "indices": pis.tab(I.reshape(-1, 1), "SCALAR", 34963), "attributes": {
                "POSITION": pis.tab((W[:, :3] - os_).astype(np.float32), "VEC3"), "NORMAL": pis.tab(W[:, 3:6].astype(np.float32), "VEC3"),
                "TEXCOORD_0": pis.tab(W[:, 6:8].astype(np.float32), "VEC2"), "TANGENT": pis.tab(np.c_[W[:, 8:11], np.full(len(W), zn_w)].astype(np.float32), "VEC4")}}]})
            G["nodes"].append({"name": f"LICO_WLAZ_{lit}_{nazwa}", "mesh": len(G["nodes"]), "translation": os_.tolist()}); G["scenes"][0]["nodes"].append(len(G["nodes"]) - 1); print(f"  {nazwa}: {len(I)} trójkątów")
    pis.zapisz(G, f"{GRA}/stanowiska/BURTY_LICO.glb")


def przy_otworze(lo, hi): return (lo[:, 2] > 13.80) & (hi[:, 2] < 14.95) & (hi[:, 1] > 1.80) & (lo[:, 1] < 2.93) & (hi[:, 1] < 3.0) & (np.minimum(abs(lo[:, 0]), abs(hi[:, 0])) > .75)


def stare_gra(w, mat, lo, hi):
    if "WAIST" in w or "WLAZ_H03" in w: return np.ones(len(lo), bool)
    if w == "STATYKA" and mat in ("MAT_HATCH_SEAM", "PBM3C | Blue Gray", "DETAL_Lakier", "DETAL_Okucia"): return przy_otworze(lo, hi)
    if w != "WNETRZE": return np.zeros(len(lo), bool)
    if mat == "MAT_INT_Amunicja": return lo[:, 2] > 14
    return (mat == "MAT_INT_InteriorGreen") & (lo[:, 2] > 14.2) & (hi[:, 2] < 15.2) & (hi[:, 1] < 2.3) & (np.minimum(abs(lo[:, 0]), abs(hi[:, 0])) > .3)


def stare_srodek(w, mat, lo, hi):
    if any(q in mat for q in ("FLOOR", "floor", "CEILING", "liner")) or mat == "rivet": return np.zeros(len(lo), bool)
    return (lo[:, 2] > 13.2) & (hi[:, 2] < 15.5) & (np.maximum(abs(lo[:, 0]), abs(hi[:, 0])) > .3) & (lo[:, 1] < 2.95)


def wykladzina():
    """Większy otwór w wykładzinie burt: trójkąty przycięte, nowe wierzchołki dopisane na końcu pliku."""
    b = open(SRODEK, "rb").read(); n = struct.unpack("<I", b[12:16])[0]; j = json.loads(b[20:20 + n]); g = Glb(SRODEK); d = bytearray(b[28 + n:])
    d += b"\0" * (-len(d) % 4); ile = 0
    def dopisz(a, cel, wz):
        j["bufferViews"].append({"buffer": 0, "byteOffset": len(d), "byteLength": a.nbytes, "target": cel}); d.extend(a.tobytes()); d.extend(b"\0" * (-len(d) % 4))
        q = {"bufferView": len(j["bufferViews"]) - 1, "componentType": wz["componentType"], "count": len(a), "type": wz["type"]}
        if wz.get("normalized"): q["normalized"] = True
        if wz["type"] == "VEC3" and "min" in wz: q["min"], q["max"] = a.min(0).tolist(), a.max(0).tolist()
        j["accessors"].append(q); return len(j["accessors"]) - 1
    for w in j["nodes"]:
        if "mesh" not in w: continue
        for p in j["meshes"][w["mesh"]]["primitives"]:
            if "liner" not in j["materials"][p["material"]]["name"]: continue
            K = list(p["attributes"]); A = [g.akc(p["attributes"][k]) for k in K]; I = g.akc(p["indices"]).reshape(-1, 3).astype(int); ip = K.index("POSITION")
            P = A[ip].astype(float) + w.get("translation", [0, 0, 0]); T = P[I]
            m = (abs(T[:, :, 0]) > .75).all(1) & (T[:, :, 2].max(1) > Z0 + 1e-4) & (T[:, :, 2].min(1) < Z1 - 1e-4) & (T[:, :, 1].max(1) > Y0 + 1e-4) & (T[:, :, 1].min(1) < Y1 - 1e-4)
            if not m.any(): continue
            kol = [ip] + [i for i in range(len(K)) if i != ip]; X = np.concatenate([P] + [A[i].reshape(len(P), -1).astype(float) for i in kol[1:]], 1)
            N = np.array(odejmij(list(X[I[m]]), [(Z0, Y0), (Z1, Y0), (Z1, Y1), (Z0, Y1)])).reshape(-1, X.shape[1]); N[:, :3] -= w.get("translation", [0, 0, 0])
            c = 0; nowe = {}
            for i in kol:
                sz = A[i].reshape(len(P), -1).shape[1]; q = N[:, c:c + sz]; c += sz; q = np.concatenate([A[i].reshape(len(P), -1), q.astype(A[i].dtype) if A[i].dtype.kind == "f" else np.round(q).astype(A[i].dtype)])
                nowe[K[i]] = dopisz(np.ascontiguousarray(q), 34962, j["accessors"][p["attributes"][K[i]]])
            J = np.concatenate([I[~m], np.arange(len(N)).reshape(-1, 3) + len(P)]).astype(np.uint32); p["attributes"] = nowe
            p["indices"] = dopisz(J.reshape(-1, 1), 34963, {"componentType": 5125, "type": "SCALAR"}); ile += int(m.sum()); print(f"  wykładzina {w['name']}: {m.sum()} trójkątów przyciętych na {len(N) // 3}")
    if not ile: return
    j["buffers"][0]["byteLength"] = len(d); t = json.dumps(j, ensure_ascii=False, separators=(",", ":")).encode(); t += b" " * (-len(t) % 4)
    open(SRODEK, "wb").write(struct.pack("<III", 0x46546C67, 2, 28 + len(t) + len(d)) + struct.pack("<II", len(t), 0x4E4F534A) + t + struct.pack("<II", len(d), 0x004E4942) + d)


def geometria():
    g = json.loads(open(GEO, encoding="utf-8").read()); w = g["wnetrze"]; nowe = []
    for s in (-1, 1):
        nowe.append([*sorted((s * .76, s * .96)), 13.85, 14.85, 1.05, 1.45])       # stopień pod włazem
        nowe.append([*sorted((s * .70, s * 1.02)), 14.90, 15.70, 1.88, 2.93])      # złożone skrzydła włazu
    w["przeszkody"] = [p for p in w["przeszkody"] if not (13.8 < p[2] < 15.0 and p[3] < 15.75)] + nowe
    open(GEO, "w", encoding="utf-8").write(json.dumps(g, indent=1, ensure_ascii=False)); print("przeszkody:", len(w["przeszkody"]))


def modele(pliki):
    for plik, nazwa in zip(pliki, ("BURTY", "KM_BURTOWY", "RYNNA")):
        b = open(plik, "rb").read(); n = struct.unpack("<I", b[12:16])[0]; j = json.loads(b[20:20 + n])
        for m in j["meshes"]:
            for p in m["primitives"]:
                if j["materials"][p["material"]]["name"] == "BU_szklo": p["attributes"].pop("COLOR_0", None)
        t = json.dumps(j, ensure_ascii=False, separators=(",", ":")).encode(); assert len(t) <= n; open(f"{GRA}/stanowiska/{nazwa}.glb", "wb").write(b[:20] + t.ljust(n) + b[20 + n:])


if __name__ == "__main__":
    lico(); usun(PLIK, stare_gra); usun(SRODEK, stare_srodek); wykladzina(); geometria(); modele(sys.argv[1:])
