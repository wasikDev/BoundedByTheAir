// Lampki na giętkim ramieniu przy stole radiooperatora i tablicy mechanika (Sim/KabinaLampki.cs). Modelu od GPT nie ma —
// bryła z prymitywów w kodzie: podstawa, giętka rura (przeguby jak w pancernym wężu), klosz, żarówka. Klik w klosz =
// OFF / przyciemniona / pełna. Światło: reflektorek (SpotLight3D) w kloszu, ciepłe jak żarówka 28 V.
// Położenia dobrane do brył STATION_RADIO.glb i STATION_FE.glb (blat radia y 2,98, x 0,63–1,19, z 4,45–5,30, odbiorniki nad nim do z 5,31 — lampka stoi na GO-9;
// tablica mechanika z ≈ 6,92, x 0,03–1,02, y 2,92–3,69; lampka mechanika przy lewym górnym rogu tablicy, z dala od skrzynki nad głową) — założenie gry (C), jasności zgadnięte i sprawdzone na zrzutach.
using System;
using System.Collections.Generic;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class Kokpit
{
    static readonly Dictionary<string, (Ruch[] Ruchy, string Kotwica, float R)> WizLampki = new()
    {
        ["RADIO_LAMPA"] = (Array.Empty<Ruch>(), "LAMPA_RADIO_KLOSZ", 0.05f),
        ["FE_LAMPA"] = (Array.Empty<Ruch>(), "LAMPA_FE_KLOSZ", 0.05f),
        ["FE_LAMPY_A"] = (new[] { Rz("PIV_FE_LAMPY_A", 0, 270) }, "", 0.014f),
        ["FE_LAMPY_B"] = (new[] { Rz("PIV_FE_LAMPY_B", 0, 270) }, "", 0.014f),
        ["FE_LAMPY_C"] = (new[] { Rz("PIV_FE_LAMPY_C", 0, 270) }, "", 0.014f),
    };

    // podstawa, punkt kontrolny łuku ramienia, klosz, cel światła (układ modelu)
    static readonly (string Nazwa, Vector3 Podstawa, Vector3 Luk, Vector3 Klosz, Vector3 Cel)[] LampyRamion =
    {
        ("LAMPA_RADIO", new(0.765f, 3.2135f, 5.615f), new(0.66f, 3.56f, 5.50f), new(0.60f, 3.35f, 5.30f), new(0.82f, 2.98f, 5.00f)),
        ("LAMPA_FE", new(0.98f, 3.70f, 6.90f), new(0.97f, 3.92f, 6.84f), new(0.83f, 3.70f, 6.75f), new(0.45f, 3.22f, 6.93f)),
    };

    readonly SpotLight3D?[] swiatlaRamion = new SpotLight3D?[2];
    readonly StandardMaterial3D?[] zarowkiRamion = new StandardMaterial3D?[2];

    void ZbudujLampyRamion()
    {
        var farba = new StandardMaterial3D { AlbedoColor = new Color(0.20f, 0.22f, 0.16f), Roughness = 0.6f, Metallic = 0.2f };     // oliwkowy lakier
        var rura = new StandardMaterial3D { AlbedoColor = new Color(0.30f, 0.30f, 0.29f), Roughness = 0.45f, Metallic = 0.8f };    // stalowa giętka rura
        var srodek = new StandardMaterial3D { AlbedoColor = new Color(0.85f, 0.83f, 0.78f), Roughness = 0.5f, CullMode = BaseMaterial3D.CullModeEnum.Front }; // biały środek klosza
        for (int i = 0; i < LampyRamion.Length; i++)
        {
            var (nazwa, a, b, c, cel) = LampyRamion[i];
            var root = new Node3D { Name = nazwa };
            AddChild(root);
            // podstawa (zacisk z wyłącznikiem pod spodem)
            root.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.018f, BottomRadius = 0.024f, Height = 0.018f, RadialSegments = 14 }, MaterialOverride = farba, Position = a + new Vector3(0, 0.009f, 0) });
            // giętkie ramię: łuk Béziera z krótkich ogniw (co drugie grubsze — karbowanie)
            const int n = 18;
            Vector3 P(float t) => (1 - t) * (1 - t) * a + 2 * (1 - t) * t * b + t * t * c;
            for (int s = 0; s < n; s++)
            {
                Vector3 p0 = P(s / (float)n), p1 = P((s + 1) / (float)n), d = p1 - p0;
                var seg = new MeshInstance3D
                {
                    Mesh = new CylinderMesh { TopRadius = s % 2 == 0 ? 0.0062f : 0.0052f, BottomRadius = s % 2 == 0 ? 0.0062f : 0.0052f, Height = d.Length() * 1.02f, RadialSegments = 8, Rings = 1 },
                    MaterialOverride = rura, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                };
                seg.Transform = new Transform3D(OsY(d.Normalized()), (p0 + p1) / 2);
                root.AddChild(seg);
            }
            // klosz: stożek otwarty w stronę celu, oś Y klosza = od celu do lampy
            var kier = (cel - c).Normalized();
            var klosz = new Node3D { Name = nazwa + "_KLOSZ", Transform = new Transform3D(OsY(-kier), c + kier * 0.035f) };
            root.AddChild(klosz);
            klosz.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.014f, BottomRadius = 0.042f, Height = 0.07f, RadialSegments = 20, Rings = 1, CapBottom = false }, MaterialOverride = farba });
            klosz.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.013f, BottomRadius = 0.040f, Height = 0.068f, RadialSegments = 20, Rings = 1, CapBottom = false, CapTop = false }, MaterialOverride = srodek, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
            klosz.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.007f, BottomRadius = 0.007f, Height = 0.012f, RadialSegments = 10 }, MaterialOverride = farba, Position = new Vector3(0.012f, 0.038f, 0) });   // pokrętło wyłącznika
            var zar = new StandardMaterial3D { AlbedoColor = new Color(0.9f, 0.88f, 0.8f), EmissionEnabled = true, Emission = new Color(1f, 0.78f, 0.5f), EmissionEnergyMultiplier = 0, Roughness = 0.2f };
            klosz.AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.011f, Height = 0.022f, RadialSegments = 12, Rings = 6 }, MaterialOverride = zar, Position = new Vector3(0, -0.012f, 0), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
            zarowkiRamion[i] = zar;
            var sw = new SpotLight3D
            {
                LightColor = new Color(1f, 0.80f, 0.58f), LightEnergy = 0, SpotRange = 1.6f, SpotAngle = 48, SpotAngleAttenuation = 1.6f, SpotAttenuation = 1.2f,
                ShadowEnabled = false, Position = c + kier * 0.02f, Basis = Basis.LookingAt(kier, Mathf.Abs(kier.Y) > 0.95f ? Vector3.Right : Vector3.Up),
            };
            root.AddChild(sw);
            swiatlaRamion[i] = sw;
        }
    }

    // świetlówki pod daszkami tablic mechanika: rurka z modelu (RURKA_FE_*) i słabe światło na tablicę pod nią
    static readonly string[] GalkiSwietlowek = { "A", "B", "C" };
    readonly StandardMaterial3D?[] rurki = new StandardMaterial3D?[3];
    readonly OmniLight3D?[] swiatlaRurek = new OmniLight3D?[3];

    void ZbudujSwietlowki()
    {
        for (int i = 0; i < 3; i++)
        {
            if (!wezly.TryGetValue($"RURKA_FE_{GalkiSwietlowek[i]}", out var n) || n is not MeshInstance3D mi) { GD.PrintErr($"Kokpit: brak RURKA_FE_{GalkiSwietlowek[i]}"); continue; }
            rurki[i] = new StandardMaterial3D { AlbedoColor = new Color(0.8f, 0.78f, 0.74f), Roughness = 0.35f, Emission = new Color(1f, 0.82f, 0.56f) };
            mi.MaterialOverride = rurki[i];
            // przed tablicą i niżej od rurki, żeby światło nie wypalało plamy pod samym daszkiem
            swiatlaRurek[i] = new OmniLight3D { Position = t0[mi.Name].Origin + new Vector3(0, -0.12f, -0.16f), LightColor = new Color(1f, 0.85f, 0.65f), OmniRange = 0.7f, LightEnergy = 0, ShadowEnabled = false, Visible = false };
            AddChild(swiatlaRurek[i]);
        }
    }

    void PokazSwietlowki(StanKabiny k, bool zasil, float adapt)
    {
        for (int i = 0; i < 3; i++)
        {
            float j = zasil ? k.W[Kabina.I($"FE_LAMPY_{GalkiSwietlowek[i]}")] : 0;
            if (rurki[i] is { } r) { r.EmissionEnabled = j > 0.01f; r.EmissionEnergyMultiplier = 1.5f * j; }
            if (swiatlaRurek[i] is { } s) { s.LightEnergy = 0.35f * j * adapt; s.Visible = j > 0.01f; }
        }
    }

    /// <summary>Baza, której oś Y wskazuje kierunek d.</summary>
    static Basis OsY(Vector3 d)
    {
        var pom = Mathf.Abs(d.Dot(Vector3.Up)) > 0.95f ? Vector3.Right : Vector3.Up;
        var x = pom.Cross(d).Normalized();
        var z = x.Cross(d).Normalized();
        return new Basis(x, d, z);
    }

    void PokazLampyRamion(float[] t, StanKabiny k)
    {
        bool zasil = t[Tel.Napiecie] > 18 && Kabina.ObwodWl(k, Kabina.ObwOswTablic);
        float adapt = 1f / Mathf.Sqrt(Math.Max(1f, Adaptacja));
        PokazSwietlowki(k, zasil, adapt);
        string[] id = { "RADIO_LAMPA", "FE_LAMPA" };
        for (int i = 0; i < 2; i++)
        {
            float j = zasil ? Kabina.JasnoscLampki(k.Poz(Kabina.I(id[i]))) : 0;
            if (swiatlaRamion[i] is { } sw) { sw.LightEnergy = 1.0f * j * adapt; sw.Visible = j > 0; }
            if (zarowkiRamion[i] is { } z) z.EmissionEnergyMultiplier = 3f * j;
        }
    }
}
