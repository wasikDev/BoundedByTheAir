// Lampy sufitowe w przedziałach (szyna 28-15 nr 8, obwód D2, pokrętło 37 mechanika: FULL / DIM / RED / OFF).
// Od 2026-12-24 każda lampa ma oprawę: okrągła podstawa na suficie i mleczny klosz, który świeci razem ze światłem (dawniej
// światło brało się z pustego powietrza). Wygląd oprawy i jasności to OCENA (typowa lampa kabinowa 28 V), nie rysunek z PBM.
// Najbliższa lampa za grodzią dźwigara rzuca cienie, gdy cienie w ustawieniach są „wysokie”.
using System;
using System.Collections.Generic;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class Kokpit
{
    // stacja, wysokość światła, wysokość sufitu (zmierzona w modelu; 0 = bez oprawy, bo świeci tam inna lampa albo oszklenie), mnożnik, zasięg
    static readonly (float S, float H, float Sufit, float Moc, float Zasieg)[] DefLampPrzedzialow =
    {
        (1.8f, 2.0f, 0, 1f, 3.2f), (3.4f, 3.9f, 0, 1f, 3.2f), (5.0f, 3.86f, 4.05f, 1.2f, 3.4f), (4.3f, 2.03f, 2.22f, 1f, 3.2f), (6.4f, 2.03f, 2.22f, 1f, 3.2f),
        (8.6f, 2.88f, 3.07f, 1.1f, 3.4f), (11.0f, 2.88f, 3.07f, 1.1f, 3.4f), (13.0f, 3.90f, 4.09f, 1.6f, 4.4f), (15.4f, 3.98f, 4.17f, 1.6f, 4.4f),
        (18.5f, 4.35f, 4.55f, 1.5f, 4.2f), (21.5f, 4.94f, 5.14f, 1.3f, 3.6f),
    };
    const float ZaDzwigarem = 7.1f;
    static readonly Color KolorLampy = new(1f, 0.86f, 0.68f), KolorRed = new(1f, 0.10f, 0.05f);

    readonly List<OmniLight3D> lampyPrzedzialow = new();
    StandardMaterial3D? kloszLampy;
    /// <summary>Stacja oczu gracza (NaN = kamera na zewnątrz) — wybór lampy, która rzuca cienie.</summary>
    public float OczyZ = float.NaN;

    public void ZbudujLampyPrzedzialow(Node3D wnetrze)
    {
        kloszLampy = new StandardMaterial3D { AlbedoColor = new Color(0.82f, 0.80f, 0.74f), Roughness = 0.35f, EmissionEnabled = true, Emission = KolorLampy, EmissionEnergyMultiplier = 0 };
        var metal = new StandardMaterial3D { AlbedoColor = new Color(0.55f, 0.56f, 0.55f), Metallic = 0.6f, Roughness = 0.5f };
        var podstawa = new CylinderMesh { TopRadius = 0.085f, BottomRadius = 0.078f, Height = 0.022f, RadialSegments = 24, Rings = 0, Material = metal };
        var klosz = new SphereMesh { Radius = 0.058f, Height = 0.034f, IsHemisphere = true, RadialSegments = 24, Rings = 8, Material = kloszLampy };
        foreach (var d in DefLampPrzedzialow)
        {
            var l = new OmniLight3D { Position = new Vector3(0, d.H, d.S), LightColor = KolorLampy, LightEnergy = 0, OmniRange = d.Zasieg, OmniAttenuation = 1.1f, LightSpecular = 0.35f, ShadowEnabled = false, ShadowBlur = 2f, ShadowOpacity = 0.85f, OmniShadowMode = OmniLight3D.ShadowMode.DualParaboloid };
            wnetrze.AddChild(l);
            lampyPrzedzialow.Add(l);
            if (d.Sufit <= 0) continue;
            wnetrze.AddChild(new MeshInstance3D { Mesh = podstawa, Position = new Vector3(0, d.Sufit - 0.011f, d.S), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
            wnetrze.AddChild(new MeshInstance3D { Mesh = klosz, Position = new Vector3(0, d.Sufit - 0.022f, d.S), Rotation = new Vector3(Mathf.Pi, 0, 0), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        }
    }

    void ZarzLampyPrzedzialow(StanKabiny k, bool prad)
    {
        // Bez prądu lampy gasną; światło z okien daje SwiatloKabiny. Przy podbitej ekspozycji (noc albo ciemny przedział w dzień) lampy
        // słabsze (1/√ekspozycji): w dzień przegrywają ze światłem z okien, jak żarówka 28 V naprawdę,
        // a RED to głęboka czerwień filtra (mniej zieleni), żeby nie psuć nocnego widzenia.
        int tryb = k.Poz(Kabina.I("FE_POKRETLO_37"));
        bool wl = prad && k.Wl(Kabina.I("FE_SZYNA_8")) && tryb != 3;
        float en = !wl ? 0f : (tryb == 0 ? 0.55f : tryb == 1 ? 0.22f : 0.30f) / Mathf.Sqrt(Math.Max(1f, Ekspozycja));
        var kol = tryb == 2 ? KolorRed : KolorLampy;
        int cien = -1;
        if (wl && Ustawienia.D.Cienie >= 3 && OczyZ > ZaDzwigarem)
            for (int i = 0; i < lampyPrzedzialow.Count; i++)
                if (DefLampPrzedzialow[i].S > ZaDzwigarem && (cien < 0 || Mathf.Abs(DefLampPrzedzialow[i].S - OczyZ) < Mathf.Abs(DefLampPrzedzialow[cien].S - OczyZ))) cien = i;
        for (int i = 0; i < lampyPrzedzialow.Count; i++)
        {
            var l = lampyPrzedzialow[i];
            l.LightEnergy = en * DefLampPrzedzialow[i].Moc; l.LightColor = kol; l.Visible = wl; l.ShadowEnabled = i == cien;
        }
        if (kloszLampy != null) { kloszLampy.Emission = kol; kloszLampy.EmissionEnergyMultiplier = en * 4f; }
    }
}
