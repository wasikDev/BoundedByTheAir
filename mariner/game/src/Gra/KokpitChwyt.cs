// Ręce załogi przy elementach kabiny (PostacSieganie.cs): miejsce, w które idzie dłoń, i wstrzymanie widocznego ruchu elementu,
// dopóki dłoń innego członka załogi do niego nie dojdzie. Stan kabiny (StanKabiny) działa od razu, opóźnia się tylko obraz i dźwięk.
using System;
using System.Collections.Generic;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class Kokpit
{
    const float DlugaDzwignia = 0.035f;     // [m] od osi do końca: dłuższą chwyta się całą dłonią za koniec, krótszą rusza palcami

    readonly Dictionary<int, List<(Node3D N, Vector3 P, bool Chwyt)>> chwyty = new();
    Dictionary<int, ElWiz>? elWg;

    /// <summary>Miejsce chwytu elementu (układ kokpitu = wnętrza) najbliższe punktowi <paramref name="skad"/>; null = nie ma go w modelu.</summary>
    public (Vector3 P, bool Chwyt)? MiejsceChwytu(int idx, Vector3 skad)
    {
        if (!chwyty.TryGetValue(idx, out var l)) chwyty[idx] = l = ZnajdzChwyty(idx);
        (Vector3, bool)? best = null; float bo = 1e9f;
        foreach (var (n, p, ch) in l)
        {
            var q = ToLocal(n.GlobalTransform * p); float o = q.DistanceTo(skad);
            if (o < bo) { bo = o; best = (q, ch); }
        }
        return best;
    }

    List<(Node3D, Vector3, bool)> ZnajdzChwyty(int idx)
    {
        var l = new List<(Node3D, Vector3, bool)>();
        if (elWg == null) { elWg = new(); foreach (var x in elementy) elWg.TryAdd(x.Idx, x); }
        if (!elWg.TryGetValue(idx, out var e) || e.Kotwica == null) return l;
        var czesci = new List<Node3D>();
        foreach (var (n, _, _) in e.Czesci) czesci.Add(n);
        if (czesci.Count == 0) czesci.Add(e.Kotwica);
        foreach (var n in czesci)
        {
            var pkt = new List<Vector3>(); float r = 0; var inv = n.GlobalTransform.AffineInverse();
            foreach (var b in e.Bryly)
            {
                if (b.M != n && !n.IsAncestorOf(b.M)) continue;
                var t = inv * b.M.GlobalTransform;
                foreach (var v in b.M.Mesh.GetFaces()) { var p = t * v; pkt.Add(p); r = Math.Max(r, p.Length()); }
            }
            if (pkt.Count == 0) continue;
            Vector3 suma = Vector3.Zero, mn = pkt[0], mx = pkt[0]; int ile = 0;
            foreach (var p in pkt) { mn = mn.Min(p); mx = mx.Max(p); if (p.Length() > r * 0.85f) { suma += p; ile++; } }
            var koniec = suma / ile; var srodek = (mn + mx) / 2;
            bool dluga = r > DlugaDzwignia && koniec.Length() > r * 0.6f;   // koło i pokrętło: końce znoszą się do środka
            l.Add((n, dluga ? koniec : srodek, dluga));
        }
        if (l.Count == 0) l.Add((e.Kotwica, Vector3.Zero, false));   // właz albo element bez własnej siatki
        return l;
    }

    // ---------------- obraz elementu czeka na dłoń ----------------
    float[] pokazane = Array.Empty<float>();
    readonly Dictionary<int, double> czekaNaDlon = new();
    readonly Dictionary<int, double> pokazWcisk = new();
    double czasPokazu;

    /// <summary>Element rusza się w obrazie dopiero po <paramref name="s"/> sekundach (tyle idzie do niego dłoń).</summary>
    public void CzekajNaDlon(int idx, float s) { if (s > 0.02f) czekaNaDlon.TryAdd(idx, czasPokazu + Math.Min(s, 1.5f)); }
    /// <summary>Ten gracz sam rusza elementem: widzi to od razu.</summary>
    public void BezCzekania(int idx) { czekaNaDlon.Remove(idx); pokazWcisk.Remove(idx); }
    public bool Wcisniety(int idx) => Kabina.Def[idx].Rodzaj == RodzajEl.Chwilowy && idx < pokazane.Length && pokazane[idx] > 0.5f;

    void OdswiezPokazane(StanKabiny k)
    {
        czasPokazu += GetProcessDeltaTime();
        if (pokazane.Length != k.W.Length) { pokazane = (float[])k.W.Clone(); czekaNaDlon.Clear(); }
        for (int i = 0; i < pokazane.Length; i++)
        {
            if (czekaNaDlon.Count > 0 && czekaNaDlon.TryGetValue(i, out var kiedy))
            {
                if (czasPokazu < kiedy) continue;
                czekaNaDlon.Remove(i);
                // krótkie naciśnięcie skończyło się, zanim dłoń doszła: przycisk i tak widać wciśnięty
                if (Kabina.Def[i].Rodzaj == RodzajEl.Chwilowy && k.W[i] < 0.5f && pokazane[i] < 0.5f) pokazWcisk[i] = czasPokazu + 0.12;
            }
            pokazane[i] = k.W[i];
            if (pokazWcisk.Count > 0 && pokazWcisk.TryGetValue(i, out var doK)) { if (czasPokazu < doK) pokazane[i] = 1; else pokazWcisk.Remove(i); }
        }
    }
}
