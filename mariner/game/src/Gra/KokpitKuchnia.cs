// Kuchnia w grze: model KUCHNIA.glb (tools/models/kuchnia.py), rozżarzone palniki, para, bulgotanie i naczynia do rąk.
// Pokrętła palników to zwykłe przełączniki kabiny, w imbryk, garnek i racje się klika (Gra/KuchniaGra.cs). Liczby w Sim/Kuchnia.cs.
using System;
using System.Collections.Generic;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class Kokpit
{
    const string SciezkaKuchni = "res://assets/stanowiska/KUCHNIA.glb";
    static readonly float[] KatyPalnika = { 0, 55, 110, 165 };

    static readonly Dictionary<string, (Ruch[] Ruchy, string Kotwica, float R)> WizKuchnia = new()
    {
        ["KU_PALNIK_1"] = (new[] { new Ruch("KU_GALKA_1", new Vector3(0, 0, 1), false, KatyPalnika) }, "", 0.028f),
        ["KU_PALNIK_2"] = (new[] { new Ruch("KU_GALKA_2", new Vector3(0, 0, 1), false, KatyPalnika) }, "", 0.028f),
        ["KU_IMBRYK"] = (Array.Empty<Ruch>(), "KU_IMBRYK_SRODEK", 0.10f),
        ["KU_GARNEK"] = (Array.Empty<Ruch>(), "KU_GARNEK_SRODEK", 0.11f),
        ["KU_RACJE"] = (Array.Empty<Ruch>(), "KU_RACJE_SRODEK", 0.11f),
    };

    readonly StandardMaterial3D?[] zarPalnika = new StandardMaterial3D?[2];
    readonly CpuParticles3D?[] paraNaczynia = new CpuParticles3D?[2];
    readonly List<Node3D> tabliczkiCzekolady = new();
    AudioStreamPlayer3D? gotowanie; double glosGotowania;
    static readonly Node3D?[] wzorProwiantu = new Node3D?[4];

    /// <summary>Zaraz po wczytaniu stanowisk (węzły KU_* trafiają potem do zwykłej listy elementów).</summary>
    void ZbudujKuchnie()
    {
        for (int i = 0; i < 2; i++)
        {
            if (FindChild($"KU_PLYTKA_{i + 1}", true, false) is MeshInstance3D { Mesh: { } m } p && m.SurfaceGetMaterial(0) is StandardMaterial3D z)
            {
                var k = (StandardMaterial3D)z.Duplicate(); k.EmissionEnabled = true; k.Emission = Colors.Black; zarPalnika[i] = k;
                p.SetSurfaceOverrideMaterial(0, k);
            }
            if (FindChild(i == 0 ? "KU_IMBRYK_SRODEK" : "KU_GARNEK_SRODEK", true, false) is not Node3D sr) continue;
            AddChild(paraNaczynia[i] = new CpuParticles3D
            {
                Position = ToLocal(sr.GlobalPosition) + new Vector3(0, i == 0 ? 0.11f : 0.09f, 0), Emitting = false, Amount = 22, Lifetime = 1.9f, Randomness = 0.5f, LocalCoords = true,
                EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere, EmissionSphereRadius = i == 0 ? 0.012f : 0.05f,
                Direction = Vector3.Up, Spread = 14, Gravity = new Vector3(0, 0.06f, 0), InitialVelocityMin = 0.10f, InitialVelocityMax = 0.20f,
                ScaleAmountMin = 0.11f, ScaleAmountMax = 0.20f, ScaleAmountCurve = Czastki.Rosnie(),
                ColorRamp = Czastki.Grad((0, new Color(0.80f, 0.90f, 1f, 0)), (0.2f, new Color(0.80f, 0.90f, 1f, 0.09f)), (1, new Color(0.80f, 0.90f, 1f, 0))),
                Mesh = new QuadMesh { Size = Vector2.One, Material = Czastki.MatDym(0.09f) }, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, VisibilityRangeEnd = 8,
            });
        }
        for (int i = 0; FindChild($"KU_TABLICZKA_{i}", true, false) is Node3D t; i++) tabliczkiCzekolady.Add(t);
        foreach (var (p, wezel) in new[] { (Prowiant.Kawa, "KU_WZOR_KUBEK"), (Prowiant.Gulasz, "KU_WZOR_MENAZKA"), (Prowiant.Czekolada, "KU_WZOR_CZEKOLADA") })
            if (FindChild(wezel, true, false) is Node3D n) { n.Visible = false; wzorProwiantu[(int)p] = n; }

        const string plik = "res://assets/audio/biblioteka/kuchnia_gotowanie.ogg";
        if (ResourceLoader.Exists(plik) && GD.Load<AudioStream>(plik) is AudioStreamOggVorbis o && FindChild("KU_IMBRYK_SRODEK", true, false) is Node3D im)
        {
            o.Loop = true;
            AddChild(gotowanie = new AudioStreamPlayer3D { Stream = o, Position = ToLocal(im.GlobalPosition), VolumeDb = -60, UnitSize = 1.2f, MaxDistance = 6, Bus = Ustawienia.SzynaEfekty });
        }
    }

    void PokazKuchnie(float[] t, float dt)
    {
        if (t.Length < Tel.Ile) return;
        float wrze = 0;
        for (int i = 0; i < 2; i++)
        {
            float zar = t[Tel.KuZar0 + i], temp = t[Tel.KuTemp0 + i]; var (stan, _) = Kuchnia.Rozpakuj(t[Tel.KuStan0 + i]);
            if (zarPalnika[i] is { } m)
            {   // ciemna czerwień dopiero powyżej jednej trzeciej mocy, przy pełnej pomarańczowa
                float c = Mathf.Clamp((zar - 0.2f) / 0.8f, 0, 1);
                m.Emission = new Color(1, 0.10f + 0.22f * c, 0.02f + 0.03f * c); m.EmissionEnergyMultiplier = 2.2f * c * c + 0.25f * c;
            }
            bool para = stan != StanGarnka.Pusty && temp > 60;
            if (paraNaczynia[i] is { } p)
            {
                p.Emitting = para;
                if (para) p.InitialVelocityMax = 0.12f + 0.25f * Mathf.Clamp((temp - 60) / 40, 0, 1);
            }
            if (stan != StanGarnka.Pusty) wrze = Mathf.Max(wrze, Mathf.Clamp((temp - 88) / 10, 0, 1));
        }
        for (int i = 0; i < tabliczkiCzekolady.Count; i++) tabliczkiCzekolady[i].Visible = 2 * i < t[Tel.KuRacje];   // węzeł = dwie tabliczki
        if (gotowanie == null) return;
        glosGotowania = Mathf.MoveToward((float)glosGotowania, wrze, dt * 0.5f);
        bool gra = glosGotowania > 0.02;
        if (gra != gotowanie.Playing) { if (gra) gotowanie.Play(); else gotowanie.Stop(); }
        if (gra) gotowanie.VolumeDb = Mathf.LinearToDb((float)glosGotowania * 0.8f);
    }

    /// <summary>Kubek, menażka albo tabliczka do ręki; środek dna w zerze.</summary>
    public static Node3D? NowyProwiant(Prowiant p)
    {
        if (wzorProwiantu[(int)p] is not { } w || !IsInstanceValid(w)) return null;
        var n = (Node3D)w.Duplicate(); n.Visible = true; n.Transform = Transform3D.Identity;
        foreach (var mi in Siatki(n)) mi.VisibilityRangeEnd = 10;
        return n;
    }
}
