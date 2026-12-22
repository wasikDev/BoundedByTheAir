// Linka ręczna w dłoni i złowiona ryba na haczyku (modele: tools/models/wedkarstwo.py, zatwierdzone 2026-12-22).
// Do innych graczy idzie w zwykłej pozie: Postawa 11 = łowi (listewka w lewej dłoni), 13 = pokazuje rybę (Srodek = gatunek, kg).
using System;
using System.Collections.Generic;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class Gra
{
    static readonly string[] PlikiRyb = { "lucjan_czerwony", "lucjan_garbaty", "karanks", "granik_pawi", "letrinus_dlugopyski", "letrinus_wielkooki", "barakuda" };   // kolejność jak Wedkowanie.Ryby
    const double CzasRyby = 6;            // s: tak długo rybę trzyma się w ręku (zgadnięte)
    int rybaNr; double rybaKg, rybaT;     // moja ostatnia zdobycz; rybaT > 0 = trzymam ją

    sealed class Sprzet { public Node3D? Listewka, Ryba; public int Nr = -1; }
    readonly Dictionary<long, Sprzet> sprzety = new();
    readonly HashSet<long> sprzetTeraz = new();

    /// <summary>Długość ryby (m) z masy: m = k·L³, k zgadnięte: ryby wysokie 14, barakuda 6 kg/m³.</summary>
    static float DlugoscRyby(int nr, double kg) => (float)Math.Pow(kg / (nr == 6 ? 6 : 14), 1 / 3.0);

    /// <summary>Model z kolorami na wierzchołkach (import GLB sam ich nie włącza).</summary>
    static Node3D ModelWedk(string nazwa)
    {
        var n = GD.Load<PackedScene>($"res://assets/wedkarstwo/{nazwa}.glb").Instantiate<Node3D>();
        foreach (var w in n.FindChildren("*", "MeshInstance3D", true, false))
            if (w is MeshInstance3D mi)
                for (int i = 0; i < mi.Mesh.GetSurfaceCount(); i++) if (mi.Mesh.SurfaceGetMaterial(i) is BaseMaterial3D m) m.VertexColorUseAsAlbedo = true;
        return n;
    }

    void PokazSprzet(long id, Transform3D? listewka, bool haczyk, Vector3 pysk, float yaw, int ryba, double kg)
    {
        sprzetTeraz.Add(id);
        if (!sprzety.TryGetValue(id, out var s)) sprzety[id] = s = new Sprzet();
        if (listewka is { } tl)
        {
            if (s.Listewka == null) wnetrze.AddChild(s.Listewka = ModelWedk("LINKA_RECZNA"));
            s.Listewka.Transform = tl;
            foreach (var n in new[] { "LINKA_OLOW", "LINKA_PRZYPON", "LINKA_HACZYK", "LINKA_PIORA" })
                if (s.Listewka.FindChild(n, true, false) is Node3D c) c.Visible = haczyk;
        }
        if (s.Listewka != null) s.Listewka.Visible = listewka != null;
        if (ryba != s.Nr)
        {
            s.Ryba?.QueueFree(); s.Ryba = null; s.Nr = ryba;
            if (ryba >= 0 && ryba < PlikiRyb.Length) wnetrze.AddChild(s.Ryba = ModelWedk("RYBA_" + PlikiRyb[ryba]));
        }
        if (s.Ryba == null) return;
        // wisi pyskiem do góry, bokiem do trzymającego, lekko się kołysze
        float t = (float)czasGry;
        var b = new Basis(Vector3.Up, yaw + Mathf.Pi / 2 + 0.35f * Mathf.Sin(t * 1.7f)) * new Basis(Vector3.Right, Mathf.Pi / 2 + 0.06f * Mathf.Sin(t * 9));
        s.Ryba.Transform = new Transform3D(b.Scaled(Vector3.One * DlugoscRyby(ryba, kg)), pysk);
    }

    /// <summary>Listewka w lewej dłoni i ryba w prawej: moje i innych łowiących.</summary>
    void RysujSprzet()
    {
        sprzetTeraz.Clear();
        rybaT = NaZewnatrz && zew!.S == PozaSamolotem.Stan.Stoi ? Math.Max(0, rybaT - GetProcessDeltaTime()) : 0;
        if (NaZewnatrz && (wed.E != Wedkowanie.Etap.Brak || rybaT > 0))
        {
            var by = new Basis(Vector3.Up, ja.Yaw); var o = OczyPoza();
            var l = new Transform3D(by * new Basis(Vector3.Back, 0.35f) * new Basis(Vector3.Right, -0.5f), o + by * new Vector3(-0.20f, -0.30f, -0.50f));
            bool haczyk = wed.E == Wedkowanie.Etap.Gotowa && rybaT <= 0;
            PokazSprzet(siec.MojeId, l, haczyk, o + by * new Vector3(0.14f, -0.02f, -0.80f), ja.Yaw, rybaT > 0 ? rybaNr : -1, rybaKg);
        }
        foreach (var g in siec.Gracze.Values) if (g.Id != siec.MojeId && g.Fotel < 0) SprzetInnego(g.Id, g.Postawa, g.Poz, g.Yaw, g.Srodek);
        for (int i = 0; i < pozaObok.Count; i++) SprzetInnego(-100 - i, pozaObok[i].Kod, pozaObok[i].Poz, pozaObok[i].Yaw, new Vector3(2, 3, 0));   // zrzuty
        foreach (var id in new List<long>(sprzety.Keys))
            if (!sprzetTeraz.Contains(id)) { sprzety[id].Listewka?.QueueFree(); sprzety[id].Ryba?.QueueFree(); sprzety.Remove(id); }
    }

    void SprzetInnego(long id, byte postawa, Vector3 poz, float yaw, Vector3 srodek)
    {
        if (postawa is not (PozaSamolotem.KodLowi or PozaSamolotem.KodRyba)) return;
        var by = new Basis(Vector3.Up, yaw); bool r = postawa == PozaSamolotem.KodRyba;
        PokazSprzet(id, new Transform3D(by, poz + by * new Vector3(-0.22f, 0.98f, -0.45f)), false, DlonModel(poz, yaw) + new Vector3(0, 0.10f, 0), yaw, r ? Mathf.RoundToInt(srodek.X) : -1, r ? Math.Clamp(srodek.Y, 0.1, 20) : 1);
    }
}
