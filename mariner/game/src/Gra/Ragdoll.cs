// Ragdoll awatarów (od 2026-12-21, etap 4 ruchu załogi): leżący, lecący i wiszący gracz u innych (i własny w widoku
// z zewnątrz) to 15 punktów z Sim/RagdollZalogi.cs, liczonych u każdego tylko do wyglądu. Miednica idzie do środka ciała
// z sieci (InfoGracza.Srodek), leżący do podłogi pod stopami; wiszący trzyma się lewą dłonią najbliższego uchwytu.
// Omdlenie (2026-12-22): ciało zaczyna z pozy, w której było, i osuwa się; w fotelu trzyma je pas — tułów, głowa i ręce zwisają.
using System;
using System.Collections.Generic;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class Gra
{
    readonly Dictionary<Node3D, RagdollZalogi> ragdolle = new();

    static W3 W(Vector3 v) => new(v.X, v.Y, v.Z);
    static Vector3 V3(W3 v) => new((float)v.X, (float)v.Y, (float)v.Z);

    /// <summary>True = awatar ustawiony z ragdolla (postawa ≠ stoi); false = zwykła poza (UstawAwatar).</summary>
    bool RagdollAwatara(Node3D a, byte postawa, Vector3 stopy, Vector3 srodek, float yaw, bool sprawny = true, int fotel = -1, float pitch = 0)
    {
        if (!sprawny && fotel >= 0) { RagdollFotel(a, fotel, stopy, yaw, pitch); return true; }
        if (postawa == 0 || !wn.Jest)
        {
            if (ragdolle.Remove(a)) { ZapamietajLezacego(a); PrzywrocCzesci(a); }
            return false;
        }
        if (!ragdolle.TryGetValue(a, out var r)) { r = new RagdollZalogi(); r.ZPostawy(W(stopy), yaw); ZBiezacejPozy(a, r, stopy, sprawny); ragdolle[a] = r; }
        r.Kotwy = null;   // ściągnięty z fotela: dalej z tego miejsca
        var g = new W3(0, -Jedn.G, 0);
        if (ostatniaTel is { } tp && tp.Length >= Tel.Ile)
            g = PostawaZalogi.Odczuwana(PostawaZalogi.Sila(new W3(tp[Tel.SilaX], tp[Tel.SilaY], tp[Tel.SilaZ]), qKlatki), new W3(tp[Tel.OmX], tp[Tel.OmY], tp[Tel.OmZ]),
                new W3(tp[Tel.EpsX], tp[Tel.EpsY], tp[Tel.EpsZ]), W(srodek) - sim.SrodekMasyModelu);
        W3 cel = W(srodek); double k = 0.25; W3? reka = null;
        if (postawa == (byte)PostawaZalogi.Stan.Upadl) { cel = W(stopy) + new W3(0, 0.16, 0); k = sprawny ? 0.06 : 0.002 + 0.03 * Math.Clamp((r.Wiek - 0.7) / 1.5, 0, 1); }
        else if (postawa == (byte)PostawaZalogi.Stan.Trzyma && wn.Uchwyt(srodek.X, srodek.Y, srodek.Z, out var pk) <= PostawaZalogi.Zasieg + 0.1) reka = pk;
        r.Krok(GetProcessDeltaTime(), g, cel, k, reka, wn);
        if (!r.Skonczone()) r.ZPostawy(W(stopy), yaw);
        UstawZRagdolla(a, r);
        return true;
    }

    // wstawanie (2026-12-26): do tego dnia postać z ragdolla w jednej klatce stała wyprostowana; teraz przechodzi z ułożenia, w jakim leżała
    const float CzasWstawania = 0.7f;   // s (C)
    static readonly string[] CzesciPostaci = { "Biodra", "Biodra/Glowa", "Biodra/RekaL", "Biodra/RekaP", "Biodra/RekaL/Przedramie", "Biodra/RekaP/Przedramie", "UdoL", "UdoP", "UdoL/Lydka", "UdoP/Lydka" };
    readonly Dictionary<Node3D, (Transform3D[] T, float Wiek)> wstajacy = new();

    void ZapamietajLezacego(Node3D a)
    {
        var t = new Transform3D[CzesciPostaci.Length + 1];
        t[^1] = a.Transform;
        for (int i = 0; i < CzesciPostaci.Length; i++) t[i] = a.GetNodeOrNull<Node3D>(CzesciPostaci[i])?.Transform ?? Transform3D.Identity;
        wstajacy[a] = (t, 0);
    }

    /// <summary>Po UstawAwatar: miesza pozę leżącą ze stojącą. Części przyczepione do korzenia (biodra, uda) są w ragdollu w układzie wnętrza.</summary>
    void WstajeAwatar(Node3D a, int fotel)
    {
        if (!wstajacy.TryGetValue(a, out var w)) return;
        float wiek = w.Wiek + (float)GetProcessDeltaTime(), k = Mathf.SmoothStep(0, 1, wiek / CzasWstawania);
        if (fotel >= 0 || k >= 1 || a.GetNodeOrNull<Node3D>("Biodra") is not Node3D b || (w.T[^1] * w.T[0]).Origin.DistanceTo(a.Transform * b.Position) > 2) { wstajacy.Remove(a); return; }
        wstajacy[a] = (w.T, wiek);
        var doKorzenia = a.Transform.AffineInverse() * w.T[^1];
        for (int i = 0; i < CzesciPostaci.Length; i++)
            if (a.GetNodeOrNull<Node3D>(CzesciPostaci[i]) is Node3D n)
                n.Transform = (CzesciPostaci[i] is "Biodra" or "UdoL" or "UdoP" ? doKorzenia * w.T[i] : w.T[i]).InterpolateWith(n.Transform, k);
    }

    static readonly (int Pkt, string Wezel, Vector3 P)[] PunktyPostaci =
    {
        (RagdollZalogi.Miednica, "Biodra", Vector3.Zero), (RagdollZalogi.Kark, "Biodra", new(0, 0.56f, 0)), (RagdollZalogi.Glowa, "Biodra/Glowa", Vector3.Zero),
        (RagdollZalogi.BarkL, "Biodra/RekaL", Vector3.Zero), (RagdollZalogi.BarkP, "Biodra/RekaP", Vector3.Zero),
        (RagdollZalogi.LokiecL, "Biodra/RekaL/Przedramie", Vector3.Zero), (RagdollZalogi.LokiecP, "Biodra/RekaP/Przedramie", Vector3.Zero),
        (RagdollZalogi.DlonL, "Biodra/RekaL/Przedramie", new(0, -0.30f, 0)), (RagdollZalogi.DlonP, "Biodra/RekaP/Przedramie", new(0, -0.30f, 0)),
        (RagdollZalogi.BiodroL, "UdoL", Vector3.Zero), (RagdollZalogi.BiodroP, "UdoP", Vector3.Zero),
        (RagdollZalogi.KolanoL, "UdoL/Lydka", Vector3.Zero), (RagdollZalogi.KolanoP, "UdoP/Lydka", Vector3.Zero),
        (RagdollZalogi.StopaL, "UdoL/Lydka", new(0, -0.45f, 0)), (RagdollZalogi.StopaP, "UdoP/Lydka", new(0, -0.45f, 0)),
    };

    /// <summary>Punkty z węzłów postaci (układ wnętrza); null, gdy czegoś brakuje.</summary>
    static W3[]? PunktyZWezlow(Node3D a)
    {
        var w = new W3[RagdollZalogi.Ile];
        foreach (var (pkt, sciezka, p) in PunktyPostaci)
        {
            if (a.GetNodeOrNull<Node3D>(sciezka) is not Node3D n) return null;
            var t = n.Transform;
            for (var r = n.GetParent() as Node3D; r != null && r != a; r = r.GetParent() as Node3D) t = r.Transform * t;
            w[pkt] = W(a.Transform * (t * p));
        }
        return w;
    }

    static void ZBiezacejPozy(Node3D a, RagdollZalogi r, Vector3 stopy, bool sprawny)
    {
        if (PunktyZWezlow(a) is not W3[] p || (p[RagdollZalogi.Miednica] - W(stopy)).Dl > 1.8) return;   // świeża postać: zostaje postawa stojąca
        double kat = GD.Randf() * Math.Tau;   // nogi miękną, tułów leci w losową stronę
        r.ZPozy(p, sprawny ? W3.Zero : new W3(Math.Cos(kat), 0, Math.Sin(kat)) * 0.7);
    }

    /// <summary>Bezwładny w fotelu: pas i siedzisko trzymają biodra i nogi, tułów pochyla się w pasach, głowa i ręce zwisają.
    /// Strzelec burtowy (stoi) zawisa na pasie z ugiętymi nogami.</summary>
    void RagdollFotel(Node3D a, int fotel, Vector3 stopy, float yaw, float pitch)
    {
        bool stoi = KluczeFoteli[fotel].StartsWith("waist");
        if (!ragdolle.TryGetValue(a, out var r) || r.Kotwy == null)
        {
            if (r != null) PrzywrocCzesci(a);
            UstawAwatar(a, fotel, stopy, yaw, pitch, true);
            if (PunktyZWezlow(a) is not W3[] p) return;
            r = new RagdollZalogi(); r.ZPostawy(W(stopy), yaw); r.ZPozy(p, W3.Zero); ragdolle[a] = r;
            var przod = -V3(p[RagdollZalogi.BarkP] - p[RagdollZalogi.BarkL]).Cross(Vector3.Up).Normalized();
            if (stoi) r.Kotwy = new[] { (RagdollZalogi.Miednica, p[RagdollZalogi.Miednica] - new W3(0, 0.30, 0), 0.05), (RagdollZalogi.Kark, p[RagdollZalogi.Kark] + W(przod * 0.25f) - new W3(0, 0.40, 0), 0.01) };
            else r.Kotwy = new[]
            {
                (RagdollZalogi.Miednica, p[RagdollZalogi.Miednica], 1.0), (RagdollZalogi.BiodroL, p[RagdollZalogi.BiodroL], 1.0), (RagdollZalogi.BiodroP, p[RagdollZalogi.BiodroP], 1.0),
                (RagdollZalogi.KolanoL, p[RagdollZalogi.KolanoL], 1.0), (RagdollZalogi.KolanoP, p[RagdollZalogi.KolanoP], 1.0),
                (RagdollZalogi.StopaL, p[RagdollZalogi.StopaL], 0.2), (RagdollZalogi.StopaP, p[RagdollZalogi.StopaP], 0.2),
                (RagdollZalogi.Kark, p[RagdollZalogi.Miednica] + W(przod * 0.24f + new Vector3(0, 0.505f, 0)), 0.03),   // pasy barkowe: pochylony ~25°
                (RagdollZalogi.Glowa, p[RagdollZalogi.Miednica] + W(przod * 0.35f + new Vector3(0, 0.525f, 0)), 0.01),   // głowa opada na pierś, nie na zagłówek
            };
        }
        var srodek = Fotele[fotel] - new Vector3(0, 0.5f, 0);
        var g = new W3(0, -Jedn.G, 0);
        if (ostatniaTel is { } tp && tp.Length >= Tel.Ile)
            g = PostawaZalogi.Odczuwana(PostawaZalogi.Sila(new W3(tp[Tel.SilaX], tp[Tel.SilaY], tp[Tel.SilaZ]), qKlatki), new W3(tp[Tel.OmX], tp[Tel.OmY], tp[Tel.OmZ]),
                new W3(tp[Tel.EpsX], tp[Tel.EpsY], tp[Tel.EpsZ]), W(srodek) - sim.SrodekMasyModelu);
        r.Krok(GetProcessDeltaTime(), g, r.P[0], 0, null, stoi && wn.Jest ? wn : null);
        if (!r.Skonczone()) { ragdolle.Remove(a); PrzywrocCzesci(a); return; }
        UstawZRagdolla(a, r);
    }

    static Basis OsY(Vector3 y, Vector3 prawo)
    {
        y = y.LengthSquared() > 1e-8f ? y.Normalized() : Vector3.Up;
        var x = prawo - y * prawo.Dot(y);
        x = x.LengthSquared() > 1e-8f ? x.Normalized() : y.Cross(Vector3.Back).Normalized();
        return new Basis(x, y, x.Cross(y));
    }

    static void UstawZRagdolla(Node3D a, RagdollZalogi r)
    {
        var pkt = r.DoRysowania();
        Vector3 P(int i) => V3(pkt[i]);
        a.Transform = Transform3D.Identity;
        var prawo = P(RagdollZalogi.BarkP) - P(RagdollZalogi.BarkL);
        var tb = new Transform3D(OsY(P(RagdollZalogi.Kark) - P(RagdollZalogi.Miednica), prawo), P(RagdollZalogi.Miednica));
        if (a.GetNodeOrNull<Node3D>("Biodra") is Node3D bi)
        {
            bi.Transform = tb;
            var inv = tb.AffineInverse();
            if (bi.GetNodeOrNull<Node3D>("Glowa") is Node3D gl)
                gl.Transform = inv * new Transform3D(OsY(P(RagdollZalogi.Glowa) - P(RagdollZalogi.Kark), prawo), P(RagdollZalogi.Glowa));
            foreach (var (lit, bark, lokiec, dlon) in new[] { ("L", RagdollZalogi.BarkL, RagdollZalogi.LokiecL, RagdollZalogi.DlonL), ("P", RagdollZalogi.BarkP, RagdollZalogi.LokiecP, RagdollZalogi.DlonP) })
                if (bi.GetNodeOrNull<Node3D>("Reka" + lit) is Node3D rk)
                {
                    var os = V3(RagdollZalogi.OsZawiasu(pkt, bark, lokiec, dlon, 1));   // bez tego ręka uniesiona w bok skręcała się wokół własnej osi
                    var tr = new Transform3D(OsY(P(bark) - P(lokiec), os), P(bark));
                    rk.Transform = inv * tr;
                    if (rk.GetNodeOrNull<Node3D>("Przedramie") is Node3D pr)
                        pr.Transform = tr.AffineInverse() * new Transform3D(OsY(P(lokiec) - P(dlon), os), P(lokiec));
                }
        }
        foreach (var (lit, biodro, kolano, stopa) in new[] { ("L", RagdollZalogi.BiodroL, RagdollZalogi.KolanoL, RagdollZalogi.StopaL), ("P", RagdollZalogi.BiodroP, RagdollZalogi.KolanoP, RagdollZalogi.StopaP) })
            if (a.GetNodeOrNull<Node3D>("Udo" + lit) is Node3D ud)
            {
                var os = V3(RagdollZalogi.OsZawiasu(pkt, biodro, kolano, stopa, -1));
                var tu = new Transform3D(OsY(P(biodro) - P(kolano), os), P(biodro));
                ud.Transform = tu;
                if (ud.GetNodeOrNull<Node3D>("Lydka") is Node3D ly)
                    ly.Transform = tu.AffineInverse() * new Transform3D(OsY(P(kolano) - P(stopa), os), P(kolano));
            }
        if (a.GetNodeOrNull<Label3D>("Nazwa") is Label3D l) l.Position = P(RagdollZalogi.Miednica) + new Vector3(0, 0.7f, 0);
    }

    /// <summary>Po ragdollu: części wracają na miejsca z ZrobAwatar (obroty i biodra ustawia potem UstawAwatar).</summary>
    static void PrzywrocCzesci(Node3D a)
    {
        foreach (var (lit, zn) in new[] { ("L", -1f), ("P", 1f) })
        {
            if (a.GetNodeOrNull<Node3D>("Biodra/Reka" + lit) is Node3D rk) rk.Transform = new Transform3D(Basis.Identity, new Vector3(0.23f * zn, 0.56f, 0));
            if (a.GetNodeOrNull<Node3D>("Biodra/Reka" + lit + "/Przedramie") is Node3D pr) pr.Transform = new Transform3D(Basis.Identity, new Vector3(0, -0.29f, 0));
            if (a.GetNodeOrNull<Node3D>("Udo" + lit) is Node3D ud)
            {
                ud.Transform = new Transform3D(Basis.Identity, new Vector3(0.10f * zn, HBiodra, 0));
                if (ud.GetNodeOrNull<Node3D>("Lydka") is Node3D ly) ly.Transform = new Transform3D(Basis.Identity, new Vector3(0, -0.45f, 0));
            }
        }
        if (a.GetNodeOrNull<Node3D>("Biodra/Glowa") is Node3D gl) gl.Transform = new Transform3D(Basis.Identity, new Vector3(0, BiodraOczy, 0));
        if (a.GetNodeOrNull<Label3D>("Nazwa") is Label3D l) l.Position = new Vector3(0, 1.85f, 0);
    }
}
