// Stanowisko bombardiera: BOMBARDIER.glb (tools/models/bombardier_gpt.py; instrukcja PBM-3D rys. 42–53) i STATION_BOMBARDIER.glb (celownik, interkom). Osie pivotów PIV_BOM_*:
// X = normalna płyty (do bombardiera), Y = w górę, Z = w lewo; obrót +θ wokół X = w lewo (przeciwnie do zegara), dźwigienka
// w spoczynku 36° w dół, +72° wokół Z = do góry. Wskazówki w spoczynku na godz. 12. Działanie: Sim/SystemyBombardier.cs.
using System;
using System.Collections.Generic;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class Kokpit
{
    static readonly Dictionary<string, (Ruch[] Ruchy, string Kotwica, float R)> WizBom = UtworzBombardiera();

    static Dictionary<string, (Ruch[] Ruchy, string Kotwica, float R)> UtworzBombardiera()
    {
        var d = new Dictionary<string, (Ruch[] Ruchy, string Kotwica, float R)>();
        void A(string id, Ruch r, float rad = 0.010f) => d[id] = (new[] { r }, "", rad);
        Ruch D2(string w) => Rz(w, 0, 72);
        foreach (var id in new[] { "SZYNA_1", "SZYNA_2", "SZYNA_3", "SZYNA_4", "GLOWNY", "RECZNY", "AUTOMAT", "STABILIZATOR", "GNIAZDO",
                                   "REFLEKTOREK", "TERMOMETR", "JB_SWIATLO", "JB_WIEZYCZKA", "JB_GNIAZDO" })
            A("BOM_" + id, D2("PIV_BOM_" + id));
        A("BOM_DRZWI_L", Rz("PIV_BOM_DRZWI_L", 0, 36, 72)); A("BOM_DRZWI_P", Rz("PIV_BOM_DRZWI_P", 0, 36, 72));
        A("BOM_SELECT_TRAIN", Rz("PIV_BOM_SELECT_TRAIN", 0, 72));                   // napisy: SEL. u góry, TRAIN u dołu
        A("BOM_RECZNY_OSL", Rz("PIV_BOM_RECZNY_KLAPKA", 0, 115), 0.013f); A("BOM_AUTOMAT_OSL", Rz("PIV_BOM_AUTOMAT_KLAPKA", 0, 115), 0.013f);
        A("BOM_WSKAZNIKI", Rx("PIV_BOM_WSKAZNIKI", 48, 0, -48), 0.014f);             // ON / DIM / TEST
        A("BOM_ZAPALNIKI", Rx("PIV_BOM_ZAPALNIKI", 50, -50), 0.014f);                // SAFE / NOSE & TAIL
        A("BOM_SWIATLO_TABLICY", Rx("PIV_BOM_SWIATLO_TABLICY", 140, -48), 0.014f);   // OFF … BRT
        A("BOM_SWIATLO_PRZYRZADOW", Rx("PIV_BOM_SWIATLO_PRZYRZADOW", 140, -60), 0.014f);
        A("BOM_SALWA", Px("PIV_BOM_SALWA", 0, -0.006f), 0.018f);
        A("BOM_KLUCZ", Px("PIV_BOM_KLUCZ", 0, -0.006f), 0.020f);
        A("BOM_ZAMKI", Rx("PIV_BOM_ZAMKI", 0, 45), 0.045f);                 // w modelu LOCK 20° pod poziomem, UNLOCK 25° nad
        A("BOM_LICZBA", Rx("PIV_BOM_LICZBA", 150, -150), 0.015f);
        A("BOM_ODSTEP", Rx("PIV_BOM_ODSTEP", 150, -150), 0.026f);
        A("BOM_CISNIENIE", Rx("PIV_BOM_CISNIENIE", 0, -720), 0.010f);
        A("BOM_GLOSNOSC", Rx("PIV_BOM_GLOSNOSC", 135, -135), 0.013f);
        d["BOM_IC_PRZYCISK"] = (Array.Empty<Ruch>(), "KOTW_BOM_IC_PRZYCISK", 0.011f);
        return d;
    }

    readonly Dictionary<string, StandardMaterial3D> lampkiBom = new();
    readonly Dictionary<string, float> zarBom = new();
    OmniLight3D? swTablicyBom, swPrzyrzBom, swPrzedzialuBom;
    SpotLight3D? swReflBom;
    StandardMaterial3D? kloszBom;

    void ZbudujBombardiera()
    {
        // szkiełka lampek: własna kopia materiału, barwa z modelu
        foreach (var (nazwa, wezel) in wezly)
        {
            bool klosz = nazwa == "LAMPA_BOM_klosz";
            if (!klosz && !(nazwa.StartsWith("LAMPKA_BOM_") && nazwa.EndsWith("_szklo"))) continue;
            if (wezel is not MeshInstance3D mi || mi.Mesh?.SurfaceGetMaterial(0) is not StandardMaterial3D wz) continue;
            var m = (StandardMaterial3D)wz.Duplicate();
            var c = m.AlbedoColor; float mx = Mathf.Max(0.05f, Mathf.Max(c.R, Mathf.Max(c.G, c.B)));
            m.EmissionEnabled = true; m.Emission = klosz ? new Color(1f, 0.86f, 0.66f) : new Color(c.R / mx, c.G / mx, c.B / mx); m.EmissionEnergyMultiplier = 0;
            mi.SetSurfaceOverrideMaterial(0, m);
            if (klosz) kloszBom = m; else lampkiBom[nazwa["LAMPKA_BOM_".Length..^"_szklo".Length]] = m;
        }
        var ciepla = new Color(1f, 0.82f, 0.62f);
        // miejsca lampek pod daszkami względem pokręteł tej samej płyty (układ pivota: do bombardiera, w górę, w lewo)
        swTablicyBom = Lampa("PIV_BOM_WSKAZNIKI", new Vector3(0.10f, 0.03f, -0.105f), ciepla, 0.55f);
        swPrzyrzBom = Lampa("PIV_BOM_SWIATLO_PRZYRZADOW", new Vector3(0.08f, 0.17f, 0.034f), ciepla, 0.45f);
        swPrzedzialuBom = Lampa("LAMPA_BOM", new Vector3(0.10f, 0, 0), new Color(1f, 0.88f, 0.72f), 2.2f);
        if (wezly.TryGetValue("PIV_BOM_SWIATLO_PRZYRZADOW", out var n))
        {   // reflektorek na przegubie pod tablicą przyrządów (rys. 47-9): świeci do tyłu i w dół, na tablicę celownika
            swReflBom = new SpotLight3D { LightColor = ciepla, SpotRange = 1.5f, SpotAngle = 24, SpotAttenuation = 1.1f, LightEnergy = 0, ShadowEnabled = false };
            AddChild(swReflBom);
            swReflBom.GlobalPosition = n.GlobalTransform * new Vector3(0.03f, -0.099f, 0.184f);
            swReflBom.LookAt(swReflBom.GlobalPosition + n.GlobalBasis * new Vector3(0.85f, -0.38f, -0.35f), Vector3.Up);
        }
    }

    OmniLight3D? Lampa(string wezel, Vector3 lok, Color kol, float zasieg)
    {
        if (!wezly.TryGetValue(wezel, out var n)) return null;
        var l = new OmniLight3D { LightColor = kol, OmniRange = zasieg, LightEnergy = 0, ShadowEnabled = false };
        AddChild(l);
        l.GlobalPosition = n.GlobalTransform * lok;
        return l;
    }

    void PokazBombardiera(float[] t, StanKabiny k)
    {
        if (t.Length < Tel.Ile) return;
        bool Wl(string id) => k.Wl(Kabina.I(id));
        float W(string id) => k.W[Kabina.I(id)];
        bool prad = t[Tel.Napiecie] > 18 && Wl("FE_SZ_PRZOD"), tabl = prad && Wl("BOM_GLOWNY");
        // przyrządy: prędkościomierz (0 u góry, 40 kt = 24°, potem 1,2°/kt), wysokościomierz z własną nastawą, termometr (prąd)
        float ias = t[Tel.Ias] * (1 - Mathf.Clamp(t[Tel.Pitot] * 1.3f - 0.2f, 0, 1));
        void Wsk(string piv, float cw) => ObrocX(piv, -Igla(piv, cw));
        Wsk("PIV_BOM_PREDKOSC", ias < 40 ? Mathf.Max(0, ias) * 0.6f : 24 + (Mathf.Min(ias, 310) - 40) * 1.2f);
        float h = t[Tel.Wys] / (float)Jedn.Ft + (W("BOM_CISNIENIE") - t[Tel.Qnh]) * 1000;
        Wsk("PIV_BOM_WYSOKOSC_100", Mathf.PosMod(h, 1000) * 0.36f); Wsk("PIV_BOM_WYSOKOSC_1000", Mathf.PosMod(h, 10000) * 0.036f);
        Wsk("PIV_BOM_TEMPERATURA", prad && Wl("BOM_TERMOMETR") ? Mathf.Clamp(t[Tel.TempPow] + 10, -60, 60) * 70f / 60f : -76);
        // lampki tablicy (rys. 46): bomby na szynach (dolny rząd = pierwsza stacja szyny), obwody zrzutu, drzwi, seria
        int tryb = k.Poz(Kabina.I("BOM_WSKAZNIKI")), uz = (int)t[Tel.Uzbr], cel = (int)t[Tel.Celownik];
        float jas = tryb == 1 ? 0.35f : 1f, adapt = 1f / Mathf.Sqrt(Math.Max(1f, Adaptacja)), krok = 1 - Mathf.Exp(-Mathf.Min(dtWsk, 0.1f) / 0.05f);
        int[] bombaKolumny = { 0, 2, 3, 1 };   // kolumny lampek = szyny od lewej; numer bomby jak w Systemy.BombaJest
        foreach (var (nazwa, m) in lampkiBom)
        {
            bool sw = nazwa switch
            {
                "RECZNY" => Wl("BOM_RECZNY"),
                "AUTOMAT" => Wl("BOM_AUTOMAT"),
                "DRZWI_L_ZAMK" => t[Tel.DrzwiBomb] < 0.01f,
                "DRZWI_P_ZAMK" => t[Tel.DrzwiBombP] < 0.01f,
                "DRZWI_L_OTW" => t[Tel.DrzwiBomb] > 0.99f,
                "DRZWI_P_OTW" => t[Tel.DrzwiBombP] > 0.99f,
                "INTERWAL" => (cel & Tel.CelSeria) != 0,
                "KLUCZ_TEST" => prad && !tabl && Wl("BOM_KLUCZ"),
                _ => int.TryParse(nazwa.AsSpan("BOMBA_".Length), out int nr) && nr is >= 9 and <= 12 && (uz & (4 << bombaKolumny[nr - 9])) != 0,
            };
            float j = nazwa == "KLUCZ_TEST" ? (sw ? 1 : 0)
                : !tabl ? 0 : nazwa == "INTERWAL" ? (sw ? 1 : 0) : sw || tryb == 2 ? jas : 0;
            float z = zarBom.GetValueOrDefault(nazwa); z += (j - z) * krok; zarBom[nazwa] = z;
            m.EmissionEnergyMultiplier = 2.2f * z * adapt;
        }
        if (swTablicyBom != null) swTablicyBom.LightEnergy = prad ? 0.35f * W("BOM_SWIATLO_TABLICY") * adapt : 0;
        if (swPrzyrzBom != null) swPrzyrzBom.LightEnergy = prad ? 0.30f * W("BOM_SWIATLO_PRZYRZADOW") * adapt : 0;
        if (swReflBom != null) swReflBom.LightEnergy = prad && Wl("BOM_REFLEKTOREK") ? 1.2f * adapt : 0;
        bool lampa = prad && Wl("BOM_JB_SWIATLO");
        if (swPrzedzialuBom != null) swPrzedzialuBom.LightEnergy = lampa ? 0.55f * adapt : 0;
        if (kloszBom != null) kloszBom.EmissionEnergyMultiplier = lampa ? 2f * adapt : 0;
    }
}
