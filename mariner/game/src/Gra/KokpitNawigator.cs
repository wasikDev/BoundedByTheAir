// Stanowisko nawigatora w grze: STATION_NAV.glb (tools/models/nawigator_v2.py na układzie GPT NAWIGATOR v10). Tablica przy lewej burcie patrzy
// w stronę przejścia (+X): wskazówki leżą w płaszczyźnie YZ, obrót −θ wokół X = zgodnie z zegarem dla nawigatora.
// Kąty spoczynkowe wskazówek zmierzone z geometrii GLB (najdalszy wierzchołek), od godz. 12 zgodnie z zegarem.
// Deklinacja magnetyczna 8° E (stała w całym świecie). Sprawdzone 2026-12-19 modelem IGRF (DGRF 1940/1945, VI 1944):
// Kwajalein 7,8° E, Majuro 8,6° E, Eniwetok 6,1° E — 8° E pasuje do Marshalli (Mariany mają ok. 1° E).
using System;
using System.Collections.Generic;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class Kokpit
{
    const float DeklinacjaSwiata = 8f;
    static Vector3 Y => new(0, 1, 0);   // właściwość, nie pole: tablice ruchów z innych plików powstają wcześniej i widziały tu (0,0,0)
    static Ruch Ry(string w, params float[] k) => new(w, Y, false, k);
    static Ruch Px(string w, params float[] d) => new(w, X, true, d);

    static readonly Dictionary<string, (Ruch[] Ruchy, string Kotwica, float R)> WizNav = new()
    {
        ["NAV_SWIATLO_STOL"] = (new[] { Rx("PIV_NAV_LIGHT_TABLE", 0, -240) }, "", 0.03f),
        ["NAV_SWIATLO_PANEL"] = (new[] { Rx("PIV_NAV_LIGHT_PANEL", 0, -240) }, "", 0.03f),
        ["NAV_SWIATLO_KOMPAS"] = (new[] { Rx("PIV_NAV_LIGHT_COMPASS", 0, -240) }, "", 0.03f),
        ["NAV_KOMPAS_ZAS"] = (new[] { Rz("PIV_NAV_AMPLIFIER_SWITCH_OPTIONAL", -60, 0) }, "", 0.012f),
        ["NAV_KOMPAS_ARETAZ"] = (new[] { Rz("PIV_NAV_CAGING_SWITCH", -60, 0) }, "", 0.012f),
        ["NAV_DEKLINACJA"] = (new[] { Rx("PIV_NAV_COMPASS_VARIATION_KNOB", 180, -180) }, "", 0.016f),
        ["NAV_D12_PIERSCIEN"] = (new[] { Ry("PIV_NAV_D12_VERGE", 0, -359.9f) }, "", 0.09f),
        ["NAV_SZUFLADA"] = (new[] { Px("PIV_NAV_CHART_DRAWER", 0, 0.30f) }, "", 0.08f),
        ["NAV_DRZWICZKI"] = (new[] { Ry("PIV_NAV_17_DOOR", 0, -95) }, "", 0.12f),
    };

    static readonly Dictionary<string, float> SpoczynekNav = new()
    {
        ["PIV_NAV_ALT_NEEDLE_0"] = 34, ["PIV_NAV_ALT_NEEDLE_1"] = 120, ["PIV_NAV_ASI_NEEDLE_0"] = 251,
        ["PIV_NAV_CLOCK_NEEDLE_0"] = 45, ["PIV_NAV_CLOCK_NEEDLE_1"] = 120, ["PIV_NAV_COMPASS_NEEDLE_0"] = 209,   // z kalibracji na zrzucie (najdalszy wierzchołek to nie czubek)
        ["PIV_NAV_COMPASS_VARIATION_INDEX"] = 182,
    };

    readonly OmniLight3D?[] swiatlaNav = new OmniLight3D?[3];
    float kompasNav = float.NaN;

    void ZbudujNawigatora()
    {
        // pokrętła COMPASS / TABLE / PANEL (PIV_NAV_LIGHT_*) to ściemniacze; światło z lamp MARK_NAV_FLOODLIGHT_* i przy kompasie
        string[] lampy = { "MARK_NAV_FLOODLIGHT_1", "MARK_NAV_FLOODLIGHT_0", "PIV_NAV_COMPASS_NEEDLE_0" };
        float[] zasieg = { 1.0f, 0.8f, 0.3f };
        for (int i = 0; i < 3; i++)
        {
            if (!t0.TryGetValue(lampy[i], out var tl)) continue;
            var l = new OmniLight3D { LightColor = new Color(1f, 0.85f, 0.65f), OmniRange = zasieg[i], LightEnergy = 0, ShadowEnabled = false };
            AddChild(l);
            l.Position = tl.Origin + new Vector3(i == 2 ? 0.08f : 0.03f, i == 2 ? 0.05f : -0.05f, 0);   // STATION_NAV w początku układu modelu
            swiatlaNav[i] = l;
        }
    }

    void WskNav(string piv, float cw)
    {
        if (!wezly.TryGetValue(piv, out var n)) return;
        var t = t0[piv];
        cw = Igla(piv, cw);
        n.Transform = new Transform3D(t.Basis * new Basis(X, -Mathf.DegToRad(cw - SpoczynekNav.GetValueOrDefault(piv))), t.Origin);
    }

    void PokazNawigatora(float[] t, StanKabiny k)
    {
        if (t.Length < Tel.Ile) return;
        bool prad = t[Tel.Napiecie] > 18, przyrz = t[Tel.PradPrzyrz] > 0.5f;
        float ft = t[Tel.Wys] / 0.3048f;
        WskNav("PIV_NAV_ALT_NEEDLE_1", ft % 1000 / 1000 * 360);          // długa: setki stóp
        WskNav("PIV_NAV_ALT_NEEDLE_0", ft % 10000 / 10000 * 360);        // krótka: tysiące
        WskNav("PIV_NAV_ASI_NEEDLE_0", -125 + (Mathf.Clamp(t[Tel.Ias], 30, 250) - 40) * 1.325f);   // tarcza: 40 kt na godz. 8, 140 u góry, 240 na godz. 5
        float h = t[Tel.Zegar] / 3600f;
        WskNav("PIV_NAV_CLOCK_NEEDLE_0", h % 12 / 12 * 360);
        WskNav("PIV_NAV_CLOCK_NEEDLE_1", h % 1 * 360);
        // kompas zdalny: wskazuje kurs magnetyczny + nastawa deklinacji (dobrze nastawiony = kurs rzeczywisty)
        float dekl = k.W[Kabina.I("NAV_DEKLINACJA")];
        bool dziala = przyrz && k.Wl(Kabina.I("NAV_KOMPAS_ZAS")) && !k.Wl(Kabina.I("NAV_KOMPAS_ARETAZ"));
        float kursMag = t[Tel.Kurs] - DeklinacjaSwiata;
        if (dziala || float.IsNaN(kompasNav)) kompasNav = kursMag + dekl;
        WskNav("PIV_NAV_COMPASS_NEEDLE_0", kompasNav);
        WskNav("PIV_NAV_COMPASS_VARIATION_INDEX", 180 + dekl);
        // kompas D-12: róża trzyma północ magnetyczną (lekko się kołysze)
        if (wezly.TryGetValue("PIV_NAV_D12_CARD", out var karta))
        {
            float kol = Mathf.Sin(t[Tel.Zegar] * 0.9f) * 1.2f + t[Tel.Prze] * 0.05f;
            var t1 = t0["PIV_NAV_D12_CARD"];
            // +62°: położenie róży w modelu (z kalibracji na zrzucie)
            karta.Transform = new Transform3D(t1.Basis * new Basis(Y, Mathf.DegToRad(kursMag + 62 + kol)), t1.Origin);
        }
        string[] sw = { "NAV_SWIATLO_STOL", "NAV_SWIATLO_PANEL", "NAV_SWIATLO_KOMPAS" };
        for (int i = 0; i < 3; i++) if (swiatlaNav[i] != null) swiatlaNav[i]!.LightEnergy = prad && Kabina.ObwodWl(k, Kabina.ObwOswTablic) ? 0.45f * k.W[Kabina.I(sw[i])] / Math.Max(1f, Adaptacja) : 0;   // oko przyzwyczajone do ciemności: bez dzielenia arkusz był biały
    }
}
