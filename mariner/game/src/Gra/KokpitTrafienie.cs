// Klikanie w bryłę: promień spod kursora sprawdzany z siatką samej gałki, dźwigni albo klapki, a nie tylko z punktem jej osi.
// Dawniej liczyła się wyłącznie odległość od osi obrotu (kilka–kilkanaście mm), więc klik w widoczny koniec dźwigni nic nie robił.
// Celuj() bierze najpierw trafioną bryłę; punkt osi zostaje jako zapas dla elementów bez własnej siatki i dla kliku tuż obok.
using System;
using System.Collections.Generic;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class Kokpit
{
    const float NajwiekszaBryla = 0.55f;   // [m] większe części (klapy włazów, bryły zbiorcze) zostają przy punkcie chwytu

    const float Powiekszenie = 100;

    readonly record struct BrylaKlik(MeshInstance3D M, TriangleMesh T, Aabb Ramka)
    {
        /// <summary>Pierwszy punkt odcinka na siatce (układ siatki).</summary>
        public Vector3? Przeciecie(Vector3 a, Vector3 k)
        {
            var w = T.IntersectSegment(a * Powiekszenie, k * Powiekszenie);
            return w.Count == 0 ? null : w["position"].AsVector3() / Powiekszenie;
        }
    }
    readonly Dictionary<Mesh, TriangleMesh?> siatkiTrafien = new();

    TriangleMesh? SiatkaTrafien(Mesh m)
    {
        if (siatkiTrafien.TryGetValue(m, out var t)) return t;
        // powiększenie: Godot odrzuca trójkąty o polu bliskim zera (próg 1e-5), a gałki mają ścianki po 1–2 mm
        var f = m.GetFaces();
        for (int i = 0; i < f.Length; i++) f[i] *= Powiekszenie;
        t = new TriangleMesh();
        return siatkiTrafien[m] = f.Length >= 3 && t.CreateFromFaces(f) ? t : null;
    }

    /// <summary>Siatki części ruchomych (albo samej kotwicy) każdego elementu; część należąca do innego elementu zostaje przy nim.</summary>
    void ZbudujTrafienia()
    {
        var wlasciciel = new Dictionary<Node, ElWiz>();
        foreach (var e in elementy)
        {
            if (e.Promien <= 0 || e.Kotwica == null) continue;
            foreach (var (n, _, _) in e.Czesci) wlasciciel.TryAdd(n, e);
            if (e.Czesci.Count == 0) wlasciciel.TryAdd(e.Kotwica, e);
        }
        foreach (var (n, e) in wlasciciel) ZbierzBryly(n, e, wlasciciel);
    }

    void ZbierzBryly(Node n, ElWiz e, Dictionary<Node, ElWiz> wlasciciel)
    {
        if (n is MeshInstance3D { Mesh: { } mesh } mi && !CzyWlaz(e.Idx) && mesh.GetAabb() is var r
            && r.GetLongestAxisSize() * mi.GlobalBasis.Scale.X <= NajwiekszaBryla && SiatkaTrafien(mesh) is { } t)
            e.Bryly.Add(new BrylaKlik(mi, t, r.Grow(0.001f)));
        foreach (var c in n.GetChildren())
            if (!wlasciciel.TryGetValue(c, out var inny) || inny == e) ZbierzBryly(c, e, wlasciciel);
    }

    bool CzyWlaz(int idx) => Array.IndexOf(iWl, idx) >= 0;

    /// <summary>Wyłączone tylko w przeglądzie klikania, do porównania ze starym sposobem.</summary>
    public static bool KlikWBryle = true;

    /// <summary>Najbliższa klikalna bryła na drodze promienia (układ modelu).</summary>
    (int Idx, float T)? TrafionyBryla(Vector3 poczatek, Vector3 kierunek, float zasieg)
    {
        if (!KlikWBryle) return null;
        Vector3 od = ToGlobal(poczatek), doo = ToGlobal(poczatek + kierunek * zasieg);
        (int, float)? best = null;
        foreach (var e in elementy)
            if (e.Bryly.Count > 0 && TrafionaBryla(e, od, doo) is float t && (best == null || t < best.Value.Item2)) best = (e.Idx, t);
        return best;
    }

    /// <summary>Wyłączone tylko w przeglądzie klikania (--stary-zapas), do porównania.</summary>
    public static bool PoprawionyZapas = true;

    /// <summary>Środek widocznej bryły elementu leżący najbliżej promienia (układ modelu); null = element bez własnej siatki.</summary>
    Vector3? SrodekBryly(ElWiz e, Vector3 poczatek, Vector3 kierunek)
    {
        Vector3? best = null; float bo = 1e9f;
        foreach (var b in e.Bryly)
        {
            if (!b.M.IsVisibleInTree()) continue;
            var p = ToLocal(b.M.GlobalTransform * b.Ramka.GetCenter());
            float o = (p - poczatek).Cross(kierunek).Length();
            if (o < bo) { bo = o; best = p; }
        }
        return best;
    }

    /// <summary>Odległość [m] od początku promienia do bryły elementu; null = promień jej nie trafia.</summary>
    float? TrafionaBryla(ElWiz e, Vector3 od, Vector3 doo)
    {
        float? best = null;
        foreach (var b in e.Bryly)
        {
            if (!b.M.IsVisibleInTree()) continue;
            var inv = b.M.GlobalTransform.AffineInverse();
            Vector3 a = inv * od, k = inv * doo;
            if (!b.Ramka.IntersectsSegment(a, k)) continue;
            if (b.Przeciecie(a, k) is not { } p) continue;
            float t = (b.M.GlobalTransform * p - od).Length();
            if (best == null || t < best) best = t;
        }
        return best;
    }
}
