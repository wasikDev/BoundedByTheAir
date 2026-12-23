// Światło we wnętrzu kadłuba (2026-12-20): zamiast pełnego światła nieba (dawniej każdy zakamarek kabiny dostawał
// tyle samo otoczenia, co poszycie na zewnątrz — płasko i jasno, a w nocy przedziały szarzały) każdy przedział ma
// własne „światło odbite”: część światła nieba wpadającego przez okna + odbicie plam słońca od podłóg i ścian w kolorze
// Interior Green. Robi to pięć sond odbić (ReflectionProbe) w trybie otoczenia „kolor”, przypiętych do kadłuba:
//  - sondy działają tylko na warstwę 2 (wyposażenie, stanowiska, ściany WNETRZE, postacie) — poszycie z zewnątrz,
//    choć leży w ich pudełkach, nadal widzi niebo;
//  - wewnętrzna strona poszycia (tył ścian w samolot.gdshader) dostaje to samo światło przez uniform amb_kol[],
//    więc ściany i sprzęt w jednym przedziale świecą jednakowo;
//  - odbicia (metal, szkiełka przyrządów) pochodzą z jednego zdjęcia wnętrza przy starcie (UpdateMode Once),
//    a nie z nieba — wnętrze przestaje lśnić błękitem; jasność tego zdjęcia idzie za porą dnia.
// Od 2026-12-24 światło otoczenia jest słabsze, a resztę dają okna: przy każdym oknie, włazie i oszkleniu stoi miękki reflektor
// (Okna) w kolorze nieba, mocniejszy od strony słońca — więc widać, skąd jest dzień, a tunel ogona bez okien ciemnieje w środku.
// Koszt: 5 × 6 widoków 256 px raz przy starcie, potem tylko kilka uniformów na klatkę. Miękkie cienie kontaktowe
// daje SSAO (Ustawienia.cs: przy cieniach „średnie” i „wysokie”), bo lampy kabinowe nie rzucają cieni.
// Wartości a/b w tabeli to OCENA (nie pomiar): ile światła nieba i słońca trafia do przedziału przez jego okna.
using System;
using System.Collections.Generic;
using Godot;

namespace Mariner.Gra;

public partial class SwiatloKabiny : Node3D
{
    public const uint WarstwaWnetrza = 2;

    // przedziały w układzie modelu (z = stacja od nosa, m): koniec przedziału, udział nieba a, udział słońca b
    // nos + kokpit: duże oszklenie; pokład lotniczy: okna radia/nawigatora; koje: małe okienka; burty: włazy H03 z oknami;
    // ogon: prawie bez okien (oszklenie wieżyczki ogonowej daleko)
    public static readonly (float z0, float z1, float a, float b)[] Przedzialy =
    {
        // 2026-12-21 (user: „za ciemno”, potem „powinno być tak ciemno w środku w południe?”): podniesione razem z adaptacją
        // oka (AdaptacjaPrzedzialow). Wszystkie liczby to OCENA, nie pomiar.
        // 2026-12-24: mniej otoczenia, resztę dokładają Okna.
        (-0.6f, 4.20f, 0.38f, 0.062f),
        (4.20f, 7.10f, 0.18f, 0.030f),
        (7.10f, 12.03f, 0.18f, 0.030f),
        (12.03f, 16.16f, 0.13f, 0.021f),
        (16.16f, 25.5f, 0.11f, 0.018f),
    };
    // adaptacja oka w przedziale (mnożnik ekspozycji w dzień, OCENA): im mniej okien, tym szerzej otwarte oko.
    // Kokpit z dużym oszkleniem mało, ogon prawie bez okien najwięcej; za oknami niebo się prześwietla, jak w kabinie naprawdę.
    public static readonly float[] AdaptacjaPrzedzialow = { 2.0f, 2.8f, 3.6f, 3.0f, 3.8f };

    /// <summary>Cel adaptacji oka dla oczu na stacji z (model), płynnie między przedziałami (±0,4 m).</summary>
    public static float AdaptacjaPrzedzialu(float z)
    {
        float suma = 0, wagi = 0;
        for (int i = 0; i < Przedzialy.Length; i++)
        {
            var (z0, z1, _, _) = Przedzialy[i];
            float w = Mathf.SmoothStep(z0 - 0.4f, z0 + 0.4f, z) * (1 - Mathf.SmoothStep(z1 - 0.4f, z1 + 0.4f, z));
            if (i == 0) w = 1 - Mathf.SmoothStep(z1 - 0.4f, z1 + 0.4f, z);   // nos przed kokpitem (bombardier) jak kokpit
            if (i == Przedzialy.Length - 1) w = Mathf.SmoothStep(z0 - 0.4f, z0 + 0.4f, z);
            suma += AdaptacjaPrzedzialow[i] * w; wagi += w;
        }
        return wagi > 1e-4f ? suma / wagi : 1;
    }

    // odbicie od ścian i podłóg w Interior Green (ANA 611 #6f7a4a): światło odbite przybiera ich kolor; im mniej okien, tym więcej
    // odbić po drodze, więc mniej błękitu nieba (udziały to ocena)
    static readonly float[] UdzialOdbity = { 0.35f, 0.5f, 0.6f, 0.55f, 0.65f };
    static readonly Color KolorOdbity = new Color(0.435f, 0.478f, 0.29f);

    /// <summary>Okno jako źródło światła: środek (układ modelu), kierunek do wnętrza, jasność względem nieba, zasięg [m],
    /// część zależna od otwarcia włazu burtowego (−1 lewy, 1 prawy, 0 = zawsze). Jasności to OCENA: małe iluminatory są mocniejsze
    /// niż wynika z ich powierzchni, bo oko w ciemnym przedziale jest szeroko otwarte.</summary>
    readonly record struct Okno(Vector3 Poz, Vector3 Kier, float Sila, float Zasieg, int Wlaz = 0);
    static readonly Okno[] Okna =
    {
        new(new(0, 1.92f, 0.30f), new(0, -0.15f, 1), 0.45f, 3.0f),             // okno celownika bombardiera
        new(new(0, 3.10f, 0.60f), new(0, -0.8f, 0.6f), 0.45f, 3.0f),           // wieżyczka dziobowa
        new(new(0, 3.75f, 2.75f), new(0, -0.55f, 0.85f), 0.60f, 4.5f),         // przednie szyby pilotów
        new(new(0, 4.10f, 3.75f), new(0, -0.75f, -0.65f), 0.50f, 2.6f),        // oszklenie w dachu kabiny: na tablicę i kolana
        new(new(-1.10f, 3.30f, 4.65f), new(1, -0.25f, 0.15f), 0.75f, 3.6f),    // iluminatory pokładu lotniczego
        new(new(1.10f, 3.30f, 4.65f), new(-1, -0.25f, 0.15f), 0.75f, 3.6f),
        new(new(-1.17f, 1.70f, 4.65f), new(1, -0.15f, 0), 0.80f, 3.6f),        // kuchnia
        new(new(1.17f, 1.70f, 4.65f), new(-1, -0.15f, 0), 0.80f, 3.6f),
        new(new(-1.16f, 2.04f, 7.70f), new(1, -0.15f, 0.35f), 0.80f, 3.6f),    // koje
        new(new(1.16f, 2.04f, 7.70f), new(-1, -0.15f, 0.35f), 0.80f, 3.6f),
        new(new(-1.13f, 1.72f, 11.31f), new(1, 0, -0.35f), 0.80f, 3.6f),
        new(new(1.13f, 1.72f, 11.31f), new(-1, 0, -0.35f), 0.80f, 3.6f),
        new(new(-1.05f, 2.28f, 14.33f), new(1, 0.05f, 0), 1.20f, 4.5f, -1),    // włazy strzelców burtowych
        new(new(1.05f, 2.28f, 14.33f), new(-1, 0.05f, 0), 1.20f, 4.5f, 1),
        new(new(0, 4.55f, 14.36f), new(0, -1, 0), 1.00f, 4.0f),                // oszklenie wieżyczki grzbietowej
        new(new(0, 5.05f, 23.10f), new(0, -0.25f, -1), 1.40f, 7.0f),           // oszklenie wieżyczki ogonowej: w głąb tunelu
    };
    readonly SpotLight3D[] swiatlaOkien = new SpotLight3D[Okna.Length];

    readonly ReflectionProbe[] sondy = new ReflectionProbe[5];
    public readonly Vector3[] Kolory = new Vector3[5];
    Node3D? korzen;
    Node? wnetrzeModelu;
    double doPrzegladu;
    float jasnoscZdjecia = -1;

    /// <summary>korzen = węzeł wnętrza w układzie modelu (Gra.wnetrze), wnetrzeModelu = siatka WNETRZE z modelu samolotu.</summary>
    public void Zbuduj(Node3D korzenWnetrza, Node? wnetrzeZModelu)
    {
        korzen = korzenWnetrza;
        wnetrzeModelu = wnetrzeZModelu;
        for (int i = 0; i < sondy.Length; i++)
        {
            var (z0, z1, _, _) = Przedzialy[i];
            var s = new ReflectionProbe
            {
                Name = $"Sonda{i}",
                Position = new Vector3(0, 2.6f, (z0 + z1) * 0.5f),
                // zapas z każdej strony ≥ BlendDistance: bliżej brzegu pudełka sonda słabnie i wpuszczała niebo (do 2026-12-24 grodzie
                // i narożniki były przez to turkusowe). Wzdłuż kadłuba zakładka daje płynne przejście między przedziałami.
                Size = new Vector3(3.8f, 6.6f, z1 - z0 + 1.0f),
                BlendDistance = 0.5f,
                UpdateMode = ReflectionProbe.UpdateModeEnum.Once,
                BoxProjection = true,
                Interior = false,
                EnableShadows = false,
                MaxDistance = 40,
                ReflectionMask = 1u << (int)(WarstwaWnetrza - 1),
                AmbientMode = ReflectionProbe.AmbientModeEnum.Color,
                AmbientColor = new Color(0.05f, 0.05f, 0.05f),
                AmbientColorEnergy = 1,
                Intensity = 0.5f,
            };
            AddChild(s);
            sondy[i] = s;
        }
        for (int i = 0; i < Okna.Length; i++)
        {
            var o = Okna[i];
            var l = new SpotLight3D
            {   // 85° i zanik 1 ≈ płaska świecąca powierzchnia (cosinus kąta); bez cieni i prawie bez połysku
                Name = $"Okno{i}", SpotRange = o.Zasieg, SpotAngle = 85, SpotAngleAttenuation = 1, SpotAttenuation = 1,
                LightSpecular = 0.25f, LightEnergy = 0, Visible = false, ShadowEnabled = false, LightVolumetricFogEnergy = 0,
            };
            var k = o.Kier.Normalized();
            l.Transform = new Transform3D(Basis.LookingAt(k, Mathf.Abs(k.Y) > 0.95f ? Vector3.Forward : Vector3.Up), o.Poz);
            AddChild(l);
            swiatlaOkien[i] = l;
        }
        Oznacz();
    }

    /// <summary>Wnętrze (wszystko pod węzłem wnętrza + siatka WNETRZE) na warstwę 2, którą widzą sondy.</summary>
    void Oznacz()
    {
        uint w = 1u | (1u << (int)(WarstwaWnetrza - 1));
        void Idz(Node n)
        {
            if (n is VisualInstance3D v && n is not Light3D && n is not ReflectionProbe
                && !n.Name.ToString().StartsWith("PIV_WLAZ_DZIOB"))   // skrzydła włazów dziobu to poszycie: światło z zewnątrz
                v.Layers = w | v.Layers & SladyRan.Warstwa;   // warstwa plam krwi zostaje
            foreach (var c in n.GetChildren()) Idz(c);
        }
        if (korzen != null) Idz(korzen);
        if (wnetrzeModelu != null) Idz(wnetrzeModelu);
    }

    /// <summary>Światło z okien: niebo + rozproszone słońce od tej strony, na którą świeci. zOczu = stacja oczu (NaN = kamera na zewnątrz,
    /// okna zgaszone); doSlonca w układzie modelu; wlazL/P = otwarcie włazów burtowych 0..1.</summary>
    public void AktualizujOkna(Color niebo, Color slonce, float blysk, Vector3 doSlonca, float zOczu, float wlazL, float wlazP)
    {
        float lum = niebo.R * 0.3f + niebo.G * 0.55f + niebo.B * 0.15f;
        // przez okno widać też jasny horyzont, chmury i morze: światło bledsze od samego sklepienia
        var kolNieba = niebo.Lerp(new Color(lum, lum, lum), 0.45f) + new Color(0.8f, 0.85f, 1f) * (blysk * 0.8f);
        for (int i = 0; i < Okna.Length; i++)
        {
            var o = Okna[i];
            var l = swiatlaOkien[i];
            float otw = o.Wlaz < 0 ? wlazL : o.Wlaz > 0 ? wlazP : 1;
            var c = kolNieba + slonce * (0.10f * Mathf.Max(0, -o.Kier.Normalized().Dot(doSlonca)));   // 10 % słońca rozprasza się na szkle, ramach i progu (ocena)
            float e = Mathf.Max(c.R, Mathf.Max(c.G, c.B));
            float sila = e * o.Sila * Mathf.Lerp(0.3f, 1, otw);   // zamknięty właz ma małą szybkę
            bool wl = sila > 0.004f && Mathf.Abs(zOczu - o.Poz.Z) < 14;   // NaN → false
            l.Visible = wl;
            if (!wl) continue;
            l.LightColor = new Color(c.R / e, c.G / e, c.B / e).LinearToSrgb();
            l.LightEnergy = sila;
        }
    }

    /// <summary>Co klatkę: światło nieba z góry, słońce/księżyc (kolor × energia), błysk burzy.</summary>
    public void Aktualizuj(Color niebo, Color slonce, float blysk, double dt)
    {
        doPrzegladu -= dt;
        if (doPrzegladu <= 0) { doPrzegladu = 3; Oznacz(); }   // nowe postacie, kartki, efekty
        float lum = niebo.R * 0.3f + niebo.G * 0.55f + niebo.B * 0.15f;
        for (int i = 0; i < sondy.Length; i++)
        {
            var (_, _, a, b) = Przedzialy[i];
            var c = niebo * a + slonce * b + new Color(0.8f, 0.85f, 1f) * (blysk * a * 0.8f);
            float l = c.R * 0.3f + c.G * 0.55f + c.B * 0.15f;
            float lo = KolorOdbity.R * 0.3f + KolorOdbity.G * 0.55f + KolorOdbity.B * 0.15f;
            c = c.Lerp(KolorOdbity * (l / lo), UdzialOdbity[i]);
            c.A = 1;
            // Godot bierze AmbientColor jako sRGB i linearyzuje, a c jest liniowe: podane wprost dawało sprzętowi ok. 10× mniej światła
            // niż poszyciu obok (czarne grodzie i tablice przy jasnych burtach, do 2026-12-24)
            float e = Mathf.Max(1e-5f, Mathf.Max(c.R, Mathf.Max(c.G, c.B)));
            sondy[i].AmbientColor = new Color(c.R / e, c.G / e, c.B / e).LinearToSrgb();
            sondy[i].AmbientColorEnergy = e;
            Kolory[i] = new Vector3(c.R, c.G, c.B);
        }
        // odbicia: zdjęcie wnętrza z chwili startu, przyciemniane razem z niebem (noc po dziennym starcie nie lśni)
        if (jasnoscZdjecia < 0) jasnoscZdjecia = Math.Max(lum, 1e-3f);
        float k = Mathf.Clamp(lum / jasnoscZdjecia, 0.03f, 1.2f) * 0.5f;
        foreach (var s in sondy) s.Intensity = k;
    }
}
