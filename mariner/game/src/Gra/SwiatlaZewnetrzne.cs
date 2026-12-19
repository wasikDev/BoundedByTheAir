// Światła zewnętrzne (pulpit 18, SWIATLA_1…10) i rozpoznawcze (pulpit 4, ROZP_1…4 STEADY/OFF/KEY z kluczem KLUCZ_SYG, pulpit 16).
// Świecą przy prądzie na szynie (> 18 V). Pobór liczy Systemy.Krok (reflektory 20 A, reszta po 3 A).
// Rozmieszczenie to założenie gry (C) — model nie ma jeszcze kloszy świateł: pozycyjne na końcach skrzydeł (L czerwone,
// P zielone), ogonowe białe na końcu kadłuba, reflektory lądowania w krawędzi natarcia między gondolą a pływakiem,
// kołowania na dziobie, kotwiczne na grzbiecie, formacji/sekcji niebieskawe przyćmione na grzbiecie i skrzydłach,
// rozpoznawcze w rzędzie pod kadłubem za redanem (biała, czerwona, zielona, bursztynowa).
using System.Collections.Generic;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class SwiatlaZewnetrzne : Node3D
{
    sealed class Lampa { public MeshInstance3D Klosz = null!; public StandardMaterial3D Mat = null!; public Light3D? Swiatlo; public float Energia; }
    readonly Dictionary<string, List<Lampa>> lampy = new();
    float jasnosc;   // żarówki rozgrzewają się i stygną ok. 0,1 s

    public override void _Ready()
    {
        var bialy = new Color(1f, 0.93f, 0.8f); var czerw = new Color(1f, 0.12f, 0.08f); var ziel = new Color(0.2f, 1f, 0.35f);
        var nieb = new Color(0.45f, 0.6f, 1f); var burs = new Color(1f, 0.6f, 0.1f);
        Reflektor("SWIATLA_1", new Vector3(-8.3f, 4.55f, 7.25f), bialy);
        Reflektor("SWIATLA_2", new Vector3(8.3f, 4.55f, 7.25f), bialy);
        Dodaj("SWIATLA_3", new Vector3(-15.5f, 4.92f, 8.6f), nieb, 0.06f, 0.6f, 8);
        Dodaj("SWIATLA_3", new Vector3(15.5f, 4.92f, 8.6f), nieb, 0.06f, 0.6f, 8);
        Dodaj("SWIATLA_4", new Vector3(0, 4.95f, 13.5f), nieb, 0.06f, 0.6f, 8);
        Dodaj("SWIATLA_4", new Vector3(0, 4.6f, 17.5f), nieb, 0.06f, 0.6f, 8);
        Dodaj("SWIATLA_5", new Vector3(-18.0f, 4.77f, 7.4f), czerw, 0.08f, 0.5f, 5);
        Dodaj("SWIATLA_5", new Vector3(18.0f, 4.77f, 7.4f), ziel, 0.08f, 0.5f, 5);
        Dodaj("SWIATLA_6", new Vector3(0, 3.6f, 24.25f), bialy, 0.08f, 0.5f, 5);
        Dodaj("SWIATLA_7", new Vector3(0, 5.25f, 10.6f), bialy, 0.08f, 0.5f, 5);
        Dodaj("SWIATLA_8", new Vector3(0, 2.75f, 0.35f), bialy, 0.07f, 0.5f, 5);
        Reflektor("SWIATLA_9", new Vector3(0, 1.9f, 0.45f), bialy, 0.6f, 160, 14);
        Dodaj("SWIATLA_10", new Vector3(0, 5.1f, 7.0f), bialy, 0.09f, 0.8f, 8);
        Color[] rozp = { bialy, czerw, ziel, burs };
        for (int i = 0; i < 4; i++) Dodaj($"ROZP_{i + 1}", new Vector3(0, 0.75f, 15.2f + 0.45f * i), rozp[i], 0.08f, 0.6f, 6);
    }

    void Dodaj(string id, Vector3 p, Color c, float r, float energia, float zasieg)
    {
        var mat = new StandardMaterial3D { AlbedoColor = c.Darkened(0.5f), EmissionEnabled = true, Emission = c, EmissionEnergyMultiplier = 0 };
        var m = new MeshInstance3D { Mesh = new SphereMesh { Radius = r, Height = 2 * r, RadialSegments = 8, Rings = 4 }, MaterialOverride = mat, Position = p, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        AddChild(m);
        var l = new OmniLight3D { Position = p, LightColor = c, OmniRange = zasieg, LightEnergy = 0, ShadowEnabled = false, Visible = false };
        AddChild(l);
        Lista(id).Add(new Lampa { Klosz = m, Mat = mat, Swiatlo = l, Energia = energia });
    }

    void Reflektor(string id, Vector3 p, Color c, float energia = 3f, float zasieg = 450, float kat = 9)
    {
        var mat = new StandardMaterial3D { AlbedoColor = c.Darkened(0.4f), EmissionEnabled = true, Emission = c, EmissionEnergyMultiplier = 0 };
        var m = new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.13f, BottomRadius = 0.13f, Height = 0.03f }, MaterialOverride = mat, Position = p, RotationDegrees = new Vector3(90, 0, 0), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        AddChild(m);
        // świeci do przodu (−Z) i lekko w dół (reflektory lądowania ustawione na wodę przed samolotem)
        var l = new SpotLight3D { Position = p, LightColor = c, SpotRange = zasieg, SpotAngle = kat, LightEnergy = 0, ShadowEnabled = false, Visible = false, RotationDegrees = new Vector3(-6, 0, 0) };
        AddChild(l);
        Lista(id).Add(new Lampa { Klosz = m, Mat = mat, Swiatlo = l, Energia = energia * 8 });
    }

    List<Lampa> Lista(string id) { if (!lampy.TryGetValue(id, out var l)) lampy[id] = l = new(); return l; }

    public void Aktualizuj(StanKabiny k, float[]? tel, double dt)
    {
        bool prad = tel != null && tel.Length > Tel.Napiecie && tel[Tel.Napiecie] > 18;
        jasnosc = Mathf.MoveToward(jasnosc, prad ? 1 : 0, (float)dt * 10);
        bool klucz = k.W[Kabina.I("KLUCZ_SYG")] > 0.5f;
        foreach (var (id, l) in lampy)
        {
            int e = Kabina.I(id);
            bool wl = id.StartsWith("ROZP_") ? k.Poz(e) == 0 || k.Poz(e) == 2 && klucz
                    : id == "SWIATLA_10" ? k.Wl(e) && klucz
                    : k.Wl(e);
            float j = wl ? jasnosc : 0;
            foreach (var la in l)
            {
                la.Mat.EmissionEnergyMultiplier = 6 * j;
                if (la.Swiatlo != null) { la.Swiatlo.Visible = j > 0.01f; la.Swiatlo.LightEnergy = la.Energia * j; }
            }
        }
    }
}
