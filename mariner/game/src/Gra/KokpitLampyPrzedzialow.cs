// Lampy sufitowe w przedziałach (szyna 28-15 nr 8, obwód D2, pokrętło 37 mechanika: FULL / DIM / RED / OFF).
// Od 2026-12-24 każda lampa ma oprawę: okrągła podstawa na suficie i mleczny klosz, który świeci razem ze światłem (dawniej
// światło brało się z pustego powietrza). Wygląd oprawy i jasności to OCENA (typowa lampa kabinowa 28 V), nie rysunek z PBM.
// Klosz na suficie świeci w dół (reflektor ~ cosinus kąta, zanik z kwadratem odległości): pod lampą jasna plama, dalej półmrok,
// a sufit dostaje tylko poświatę przy kloszu i światło odbite (SwiatloKabiny). Najbliższe lampy rzucają cienie, więc grodzie
// zatrzymują światło, a do sąsiedniego przedziału wpada ono tylko przez drzwi.
using System;
using System.Collections.Generic;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class Kokpit
{
    // stacja, wysokość światła, wysokość sufitu (zmierzona w modelu; 0 = bez oprawy, zwykłe światło punktowe), jasność, zasięg
    static readonly (float S, float H, float Sufit, float Moc, float Zasieg)[] DefLampPrzedzialow =
    {
        (1.8f, 2.0f, 0, 1f, 3.2f), (3.4f, 3.9f, 0, 1f, 3.2f), (5.0f, 3.98f, 4.05f, 4.0f, 4.5f), (4.3f, 2.15f, 2.22f, 3.2f, 4.5f), (6.4f, 2.15f, 2.22f, 3.2f, 4.5f),
        (8.6f, 3.00f, 3.07f, 4.5f, 5.0f), (11.0f, 3.00f, 3.07f, 4.5f, 5.0f), (13.0f, 4.02f, 4.09f, 8.0f, 6.0f), (15.4f, 4.10f, 4.17f, 8.0f, 6.0f),
        (18.5f, 4.48f, 4.55f, 6.5f, 6.0f), (21.5f, 5.07f, 5.14f, 4.0f, 5.0f),
    };
    static readonly Color KolorLampy = new(1f, 0.88f, 0.72f), KolorDim = new(1f, 0.80f, 0.58f), KolorRed = new(1f, 0.10f, 0.05f);

    readonly List<Light3D> lampyPrzedzialow = new();
    readonly List<OmniLight3D> poswiaty = new();
    StandardMaterial3D? kloszLampy;
    /// <summary>Światło lamp sufitowych teraz (kolor × energia przed mnożnikiem lampy) — odbicia w przedziałach (SwiatloKabiny).</summary>
    public Color LampySufitowe;
    /// <summary>Ile najbliższych lamp rzuca cienie przy ustawieniu cieni 0–3 (dwie pierwsze lampy, w kokpicie, nigdy).</summary>
    static int LampZCieniem => Ustawienia.D.Cienie switch { 3 => 4, 2 => 2, 1 => 1, _ => 0 };
    /// <summary>Stacja oczu gracza (NaN = kamera na zewnątrz) — wybór lamp, które rzucają cienie.</summary>
    public float OczyZ = float.NaN;

    public void ZbudujLampyPrzedzialow(Node3D wnetrze)
    {
        kloszLampy = new StandardMaterial3D { AlbedoColor = new Color(0.82f, 0.80f, 0.74f), Roughness = 0.35f, EmissionEnabled = true, Emission = KolorLampy, EmissionEnergyMultiplier = 0 };
        var metal = new StandardMaterial3D { AlbedoColor = new Color(0.55f, 0.56f, 0.55f), Metallic = 0.6f, Roughness = 0.5f };
        var podstawa = new CylinderMesh { TopRadius = 0.085f, BottomRadius = 0.078f, Height = 0.022f, RadialSegments = 24, Rings = 0, Material = metal };
        var klosz = new SphereMesh { Radius = 0.058f, Height = 0.034f, IsHemisphere = true, RadialSegments = 24, Rings = 8, Material = kloszLampy };
        foreach (var d in DefLampPrzedzialow)
        {
            Light3D l;
            if (d.Sufit <= 0) l = new OmniLight3D { OmniRange = d.Zasieg };
            else l = new SpotLight3D { SpotRange = d.Zasieg, SpotAngle = 78, SpotAngleAttenuation = 1, SpotAttenuation = 2, RotationDegrees = new Vector3(-90, 0, 0) };
            l.Position = new Vector3(0, d.H, d.S);
            l.LightColor = KolorLampy; l.LightEnergy = 0; l.LightSpecular = 0.35f; l.ShadowEnabled = false;
            SwiatloKabiny.UstawCien(l);
            wnetrze.AddChild(l);
            lampyPrzedzialow.Add(l);
            if (d.Sufit <= 0) continue;
            var p = new OmniLight3D { Position = new Vector3(0, d.Sufit - 0.12f, d.S), OmniRange = 0.9f, OmniAttenuation = 1, LightEnergy = 0, LightSpecular = 0, ShadowEnabled = false };   // poświata na suficie
            wnetrze.AddChild(p);
            poswiaty.Add(p);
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
        var kol = tryb == 2 ? KolorRed : tryb == 1 ? KolorDim : KolorLampy;
        LampySufitowe = kol.SrgbToLinear() * en;
        for (int i = 0; i < lampyPrzedzialow.Count; i++)
        {
            var l = lampyPrzedzialow[i];
            l.LightEnergy = en * DefLampPrzedzialow[i].Moc; l.LightColor = kol; l.Visible = wl;
        }
        foreach (var p in poswiaty) { p.LightEnergy = en * 0.5f; p.LightColor = kol; p.Visible = wl; }
        SwiatloKabiny.WybierzCienie(lampyPrzedzialow, OczyZ, LampZCieniem, 2);
        if (kloszLampy != null) { kloszLampy.Emission = kol; kloszLampy.EmissionEnergyMultiplier = en * 4f; }
    }
}
