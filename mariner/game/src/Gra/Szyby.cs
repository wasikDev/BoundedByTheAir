// Przestrzeliny i pęknięcia szyb (od 2026-12-26). Każda tafla oszklenia (spójny kawałek siatki z materiałem szyb) ma numer zapisany
// w kolorze wierzchołków, więc pęknięcie nie przechodzi przez ramę na sąsiednią szybę. Miejsce trafienia jest w układzie własnej siatki
// tafli, dlatego pęknięcia jadą razem z wieżyczką, włazem i przesuwną szybką. Rysuje je shadery/szyby.gdshader; host rozsyła listę razem
// z dziurami w poszyciu (Uszkodzenia.cs). Szyby pancerne w wieżyczkach są poza listą. Rozmiary i progi zgadnięte.
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public sealed class Szyby
{
    /// <summary>Najwięcej przestrzelin naraz (tyle samo w shaderze: MAX_PEK).</summary>
    public const int Max = 32;
    /// <summary>W sieci przestrzelina szyby ma w ostatniej liczbie SiecOd + numer tafli (+0,5 od odłamka granatu); dziury w blasze mają mniej.</summary>
    public const float SiecOd = 10;
    const int BezNumeru = 255;   // siatka bez numerów ma biały kolor wierzchołków

    sealed record Tafla(Node3D Rodzic, MeshInstance3D Mi, Vector3[] W, Aabb Pudlo);
    /// <summary>P, N: miejsce i prostopadła ku strzelcowi w układzie modelu; Pl, Nl to samo w układzie siatki tafli.</summary>
    public readonly record struct Traf(int Nr, Vector3 P, Vector3 N, Vector3 Pl, Vector3 Nl);

    readonly Node3D[] korzenie;
    List<Tafla>? tafle;
    readonly List<Vector4> pek = new(), pekN = new();   // xyz miejsce, w promień otworu; xyz prostopadła, w numer tafli
    readonly Vector4[] pekShader = new Vector4[Max], pekNShader = new Vector4[Max];

    /// <summary>korzenie: węzły, których układ jest układem modelu (płatowiec i wnętrze).</summary>
    public Szyby(params Node3D[] korzenie) { this.korzenie = korzenie; }

    public int Ile => pek.Count;
    public IEnumerable<(Vector4 P, Vector4 N)> Lista => pek.Zip(pekN);

    List<Tafla> Tafle => tafle ??= Zbierz();

    /// <summary>Raz, przy pierwszym trafieniu: numeruje tafle. Kolejność po nazwach węzłów, więc u hosta i klientów jednakowa.</summary>
    List<Tafla> Zbierz()
    {
        var l = new List<Tafla>();
        foreach (var k in korzenie)
        {
            var siatki = new List<MeshInstance3D>(); Szukaj(k, siatki);
            foreach (var mi in siatki.OrderBy(m => m.Name.ToString(), StringComparer.Ordinal))
            {
                if (mi.Mesh is not ArrayMesh stara || mi.Name.ToString().StartsWith("WIEZ_")) continue;
                int ile = stara.GetSurfaceCount();
                if (!Enumerable.Range(0, ile).Any(s => mi.GetActiveMaterial(s) == SamolotWizual.MatSzyby)) continue;
                var nadpisane = Enumerable.Range(0, ile).Select(mi.GetSurfaceOverrideMaterial).ToArray();
                var nowa = new ArrayMesh();
                for (int s = 0; s < ile; s++)
                {
                    var t = stara.SurfaceGetArrays(s);
                    if (mi.GetActiveMaterial(s) == SamolotWizual.MatSzyby) Ponumeruj(t, k, mi, l);
                    nowa.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, t);
                    nowa.SurfaceSetMaterial(s, stara.SurfaceGetMaterial(s));
                }
                mi.Mesh = nowa;
                for (int s = 0; s < ile; s++) mi.SetSurfaceOverrideMaterial(s, nadpisane[s]);
            }
        }
        return l;
    }

    static void Szukaj(Node n, List<MeshInstance3D> l)
    {
        if (n is MeshInstance3D { Mesh: not null } mi) l.Add(mi);
        foreach (var d in n.GetChildren()) Szukaj(d, l);
    }

    static void Ponumeruj(Godot.Collections.Array t, Node3D rodzic, MeshInstance3D mi, List<Tafla> l)
    {
        var w = t[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        var ind = t[(int)Mesh.ArrayType.Index].AsInt32Array();
        if (ind.Length == 0) ind = Enumerable.Range(0, w.Length).ToArray();
        // wierzchołki w tym samym miejscu (co 1 mm) = jedna tafla
        var numer = new Dictionary<Vector3I, int>(); var ojciec = new List<int>(); var id = new int[w.Length];
        int Korzen(int a) { while (ojciec[a] != a) a = ojciec[a] = ojciec[ojciec[a]]; return a; }
        for (int i = 0; i < w.Length; i++)
        {
            var k = new Vector3I(Mathf.RoundToInt(w[i].X * 1000), Mathf.RoundToInt(w[i].Y * 1000), Mathf.RoundToInt(w[i].Z * 1000));
            if (!numer.TryGetValue(k, out id[i])) { numer[k] = id[i] = ojciec.Count; ojciec.Add(id[i]); }
        }
        for (int i = 0; i + 2 < ind.Length; i += 3)
            for (int j = 1; j < 3; j++) ojciec[Korzen(id[ind[i + j]])] = Korzen(id[ind[i]]);
        var tafla = new Dictionary<int, (int Nr, List<Vector3> W)>(); var kol = new Color[w.Length];
        Array.Fill(kol, Colors.White);
        foreach (int i in ind)
        {
            int k = Korzen(id[i]);
            if (!tafla.TryGetValue(k, out var tf)) tafla[k] = tf = (l.Count + tafla.Count, new List<Vector3>());
            tf.W.Add(w[i]);
            kol[i] = new Color(Math.Min(tf.Nr, BezNumeru) / 255f, 0, 0);
        }
        foreach (var (_, tr) in tafla.Values.OrderBy(x => x.Nr))
        {
            var p = new Aabb(tr[0], Vector3.Zero);
            foreach (var v in tr) p = p.Expand(v);
            l.Add(new Tafla(rodzic, mi, tr.ToArray(), p.Grow(0.005f)));
        }
        t[(int)Mesh.ArrayType.Color] = kol;
    }

    /// <summary>To samo co w_szybce w szyby.gdshader: tam szkła kabiny nie widać, bo jest w szybce i włazach z WLAZY.glb.</summary>
    static bool WSzybce(Vector3 p)
    {
        if (p.Y < 3.3f || p.Z < 3.14f || p.Z > 3.90f) return false;
        if (p.Y > 3.768f - 0.148f * (p.Z - 3.36f) + 0.012f) return p.Z > 3.345f && p.Z < 3.877f;
        return Mathf.Abs(p.X) > 0.78f && p.Z > 3.151f + (p.Y - 3.366f) * 0.49f && p.Z < 3.68f;
    }

    /// <summary>Pierwsza szyba na odcinku a→b (układ modelu). przezOtwory: pocisk przelatuje przez miejsca, z których szkło już wypadło.</summary>
    public bool Trafienie(Vector3 a, Vector3 b, bool przezOtwory, out Traf traf)
    {
        traf = default; float tMin = 2;
        for (int nr = 0; nr < Tafle.Count && nr < BezNumeru; nr++)
        {
            var tf = Tafle[nr];
            var doModelu = tf.Rodzic.GlobalTransform.AffineInverse() * tf.Mi.GlobalTransform;
            var doTafli = doModelu.AffineInverse();
            Vector3 la = doTafli * a, d = doTafli * b - la;
            if (!tf.Pudlo.HasPoint(la) && !tf.Pudlo.IntersectsSegment(la, la + d)) continue;
            for (int i = 0; i + 2 < tf.W.Length; i += 3)
            {
                Vector3 v0 = tf.W[i], e1 = tf.W[i + 1] - v0, e2 = tf.W[i + 2] - v0, h = d.Cross(e2);
                float det = e1.Dot(h);
                if (Mathf.Abs(det) < 1e-10f) continue;
                var s = la - v0; float u = s.Dot(h) / det;
                if (u < 0 || u > 1) continue;
                var q = s.Cross(e1); float v = d.Dot(q) / det;
                if (v < 0 || u + v > 1) continue;
                float t = e2.Dot(q) / det;
                if (t < 0 || t > 1 || t >= tMin) continue;
                var p = la + d * t;
                if (tf.Mi.Name == "SZYBY" && WSzybce(p) || przezOtwory && WOtworze(nr, p)) continue;
                var n = e1.Cross(e2).Normalized(); if (n.Dot(d) > 0) n = -n;
                tMin = t; traf = new Traf(nr, doModelu * p, (doModelu.Basis * n).Normalized(), p, n);
            }
        }
        return tMin <= 1;
    }

    bool WOtworze(int nr, Vector3 pl)
    {
        for (int i = 0; i < pek.Count; i++) if ((int)pekN[i].W == nr && Xyz(pek[i]).DistanceTo(pl) < 0.8f * pek[i].W) return true;
        return false;
    }

    static Vector3 Xyz(Vector4 v) => new(v.X, v.Y, v.Z);

    /// <summary>Host: nowa przestrzelina. los 0..1. Trzecie trafienie w ten sam kawałek szyby wybija go w całości.</summary>
    public void Dodaj(Traf t, RodzajBroni broń, float los)
    {
        float r = broń switch
        {
            RodzajBroni.Dzialko20 => Mathf.Lerp(0.075f, 0.110f, los),
            RodzajBroni.Dzialko25 => Mathf.Lerp(0.100f, 0.150f, los),
            RodzajBroni.Km132 => Mathf.Lerp(0.010f, 0.014f, los),
            RodzajBroni.Odlamek => Mathf.Lerp(0.010f, 0.024f, los),
            _ => Mathf.Lerp(0.007f, 0.010f, los),
        };
        int obok = 0;
        for (int i = 0; i < pek.Count; i++) if ((int)pekN[i].W == t.Nr && Xyz(pek[i]).DistanceTo(t.Pl) < 0.25f) obok++;
        if (obok >= 2) r = Math.Max(r, Mathf.Lerp(0.050f, 0.080f, los));
        if (pek.Count >= Max)
        {   // pełno: najpierw znika najstarsza mała
            int k = Math.Max(0, pek.FindIndex(p => p.W < 0.03f));
            pek.RemoveAt(k); pekN.RemoveAt(k);
        }
        pek.Add(new Vector4(t.Pl.X, t.Pl.Y, t.Pl.Z, r));
        pekN.Add(new Vector4(t.Nl.X, t.Nl.Y, t.Nl.Z, t.Nr + (broń == RodzajBroni.Odlamek ? 0.5f : 0)));
    }

    public void Wyczysc() { pek.Clear(); pekN.Clear(); }

    /// <summary>Klient: lista od hosta.</summary>
    public void DodajZSieci(Vector4 p, Vector4 n) { if (pek.Count < Max) { pek.Add(p); pekN.Add(new Vector4(n.X, n.Y, n.Z, n.W - SiecOd)); } }

    /// <summary>Po zmianie listy: do shadera.</summary>
    public void Pokaz()
    {
        if (pek.Count > 0) _ = Tafle;
        for (int i = 0; i < Max; i++) { pekShader[i] = i < pek.Count ? pek[i] : Vector4.Zero; pekNShader[i] = i < pek.Count ? pekN[i] : Vector4.Zero; }
        var m = SamolotWizual.MatSzyby;
        m.SetShaderParameter("pek", pekShader); m.SetShaderParameter("pek_n", pekNShader); m.SetShaderParameter("ile_pek", pek.Count);
    }

    /// <summary>Miejsce i prostopadła przestrzeliny w układzie modelu; false, gdy numer tafli nie pasuje.</summary>
    public bool Miejsce(Vector4 p, Vector4 n, out Vector3 gdzie, out Vector3 norm)
    {
        gdzie = norm = default; int nr = (int)n.W;
        if (nr < 0 || nr >= Tafle.Count) return false;
        var tf = Tafle[nr]; var t = tf.Rodzic.GlobalTransform.AffineInverse() * tf.Mi.GlobalTransform;
        gdzie = t * Xyz(p); norm = (t.Basis * Xyz(n)).Normalized();
        return true;
    }

    /// <summary>0..1: jak mocno słychać opływ przez przestrzeliny w punkcie (układ modelu): mały otwór gwiżdże, wybity kawałek huczy; zanika na ok. 2,5 m.</summary>
    public float Przewiew(Vector3 glowa)
    {
        float suma = 0;
        for (int i = 0; i < pek.Count; i++)
            if (Miejsce(pek[i], pekN[i], out var g, out _)) suma += Mathf.Min(0.06f + 5 * pek[i].W, 0.6f) * Mathf.Clamp(1.1f - glowa.DistanceTo(g) / 2.5f, 0, 1);
        return Mathf.Min(suma, 1);
    }
}
