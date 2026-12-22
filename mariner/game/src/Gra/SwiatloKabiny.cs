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
        (-0.6f, 4.20f, 0.55f, 0.090f),
        (4.20f, 7.10f, 0.30f, 0.050f),
        (7.10f, 12.03f, 0.30f, 0.050f),
        (12.03f, 16.16f, 0.28f, 0.045f),
        (16.16f, 25.5f, 0.20f, 0.032f),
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

    // odbicie od ścian i podłóg w Interior Green (ANA 611 #6f7a4a): światło odbite przybiera ich kolor (35 % — ocena)
    static readonly Color KolorOdbity = new Color(0.435f, 0.478f, 0.29f);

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
                Size = new Vector3(2.7f, 5.4f, z1 - z0 + 0.5f),   // pół metra zakładki — płynne przejście między przedziałami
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
            c = c.Lerp(KolorOdbity * (l / lo), 0.35f);
            c.A = 1;
            sondy[i].AmbientColor = c;
            Kolory[i] = new Vector3(c.R, c.G, c.B);
        }
        // odbicia: zdjęcie wnętrza z chwili startu, przyciemniane razem z niebem (noc po dziennym starcie nie lśni)
        if (jasnoscZdjecia < 0) jasnoscZdjecia = Math.Max(lum, 1e-3f);
        float k = Mathf.Clamp(lum / jasnoscZdjecia, 0.03f, 1.2f) * 0.5f;
        foreach (var s in sondy) s.Intensity = k;
    }
}
