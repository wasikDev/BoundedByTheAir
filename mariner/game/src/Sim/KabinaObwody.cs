// Zasilanie na tablicy elektrycznej mechanika PBM-3D (AN 01-35EE-1, rys. 15): dwanaście wyłączników MAIN BUS (29) i dwadzieścia
// dwa wyłączniki obwodów (22), górny rząd U1–U11, dolny L1–L11, od lewej.
// Z fotografii czytelne: MAIN BUS 1–3 oraz U1, U2, U5, U6, L1–L5, L9 (ABA); L7 prawdopodobny. Większość pozostałych nazw pochodzi z listy
// wyłączników do startu i lotu nocnego (s. 44) i z opisów w tekście instrukcji, ale MIEJSCE każdej z nich przypisała gra. Podział na potwierdzone
// i wymyślone: docs/STANOWISKO_MECHANIKA.md. Nazwa przed przecinkiem = napis na tabliczce (PODPISY w tools/models/tablica_el3d.py), zmieniać razem.
// Wyłączony albo wybity obwód odcina zasilanie: przełączniki z listy „Odcina” przestają działać (StanKabiny.Wl zwraca false,
// dźwigienka zostaje w swoim położeniu), resztę (oświetlenie, paliwomierze, osłony) sprawdzają systemy wprost.
using System;

namespace Mariner.Sim;

public static partial class Kabina
{
    public sealed record Obwod(string Nazwa, string[] Odcina);

    /// <summary>MAIN BUS, pola 1–12 od lewej.</summary>
    public static readonly (string Id, string Nazwa)[] SzynaGlowna =
    {
        ("FE_SZ_BOW", "BOW TURRET, wieżyczka dziobowa"), ("FE_SZ_DECK", "DECK TURRET, wieżyczka grzbietowa"), ("FE_SZ_TAIL", "TAIL TURRET, wieżyczka ogonowa"),
        ("FE_SZ_KUCHNIA", "GALLEY, kuchenka"), ("FE_SZ_RADAR", "RADAR, stanowisko radaru"),
        ("FE_SZ_PRZOD", "POWER FWD HULL, przód kadłuba: tablica bomb, nagrzewnica, wentylatory"), ("FE_SZ_TYL", "POWER AFT HULL, tył kadłuba: zrzut flar"),
        ("FE_SZ_SKRZ_L", "POWER LEFT WING, skrzydło lewe: klapy osłony, odladzacze"), ("FE_SZ_SKRZ_P", "POWER RIGHT WING, skrzydło prawe: klapy osłony, odladzacze"),
        ("FE_RADIO", "RADIO POWER, odbiorniki, ATA, IFF"), ("FE_SZ_NADAJNIK", "GO-9 POWER, nadajnik radia"), ("FE_SZ_BATERIA", "BATTERY BUS, akumulatory do szyny"),
    };

    public static readonly Obwod[] Obwody =
    {
        new("FUEL LEVEL, paliwomierze i lampki paliwa", Array.Empty<string>()),                                   // U1
        new("INSTR. PANEL, przyrządy elektryczne pilotów", new[] { "BEZP_PRZYRZ" }),                              // U2
        new("PANEL & FLOOD LTS, oświetlenie tablic pilotów i mechanika, lampki stanowisk", Array.Empty<string>()), // U3
        new("WING FLAP, silnik klap skrzydeł", new[] { "BEZP_KLAPY" }),                                           // U4
        new("LANDING LIGHTS, reflektor lewy", new[] { "SWIATLA_1" }),                                             // U5
        new("LANDING LIGHTS, reflektor prawy", new[] { "SWIATLA_2" }),                                            // U6
        new("CABIN LIGHTS, oświetlenie przedziałów", new[] { "FE_POKRETLO_37" }),                                 // U7
        new("EXTERIOR LIGHTS, światła zewnętrzne", new[] { "BEZP_SWIATLA" }),                                     // U8
        new("FLARE RELEASE, zrzut flar", new[] { "BEZP_FLARY" }),                                                 // U9
        new("P.D.I. & BOMBSIGHT, celownik bombowy i wskaźnik P.D.I.", Array.Empty<string>()),                     // U10
        new("INVERTER, przetwornica prądu zmiennego", new[] { "FE_INWERTER" }),                                   // U11
        new("STARTER RELAY, przekaźniki rozruszników", new[] { "FE_ROZR_L", "FE_ROZR_P", "FE_CEWKA_L", "FE_CEWKA_P", "FE_POMPKA_L", "FE_POMPKA_P" }), // L1
        new("OIL DILUTION, rozrzedzanie oleju", new[] { "FE_ROZRZ_L", "FE_ROZRZ_P" }),                            // L2
        new("FUEL TRANSFER, pompy przetłaczające", new[] { "FE_ZBIORNIK_L", "FE_ZBIORNIK_P", "FE_PRZETL_START" }), // L3
        new("COWL FLAPS LEFT, klapy osłony lewego silnika", Array.Empty<string>()),                               // L4
        new("COWL FLAPS RIGHT, klapy osłony prawego silnika", Array.Empty<string>()),                             // L5
        new("AUX. GEN., prądnica agregatu", new[] { "FE_GEN_POM" }),                                              // L6
        new("NAVIGATOR'S INSTR., przyrządy nawigatora (kompas zdalny)", new[] { "NAV_KOMPAS_ZAS" }),              // L7
        new("INTERPHONE, interkom i radiostacja pilotów ATA", Array.Empty<string>()),                             // L8
        new("ABA, urządzenie rozpoznawcze IFF", new[] { "IFF_1", "IFF_2" }),                                      // L9
        new("PROPELLER POWER, zasilanie śmigieł (zmiana skoku)", new[] { "FE_SMIG_L", "FE_SMIG_P" }),             // L10
        new("PITOT & WIPERS, grzanie Pitota, wycieraczki, gniazda", new[] { "WYCIER_L", "WYCIER_P", "BEZP_PITOT_L", "BEZP_PITOT_P", "GNIAZDO_L", "GNIAZDO_P", "FE_GNIAZDO" }), // L11
    };

    public const int ObwPaliwomierze = 0, ObwOswTablic = 2, ObwFlary = 8, ObwCelownik = 9, ObwRozruszniki = 11, ObwPrzetlaczanie = 13, ObwOslonyL = 14, ObwOslonyP = 15, ObwInterkom = 18;

    /// <summary>Id wyłącznika obwodu o numerze n (0..21): FE_OBW_U1…U11, FE_OBW_L1…L11.</summary>
    public static string IdObwodu(int n) => n < 11 ? $"FE_OBW_U{n + 1}" : $"FE_OBW_L{n - 10}";

    /// <summary>Dla każdego elementu kabiny indeks przełącznika obwodu, który go zasila (−1 = żaden).</summary>
    public static int[] ObwodElementu = Array.Empty<int>();

    static void ZbudujObwody()
    {
        ObwodElementu = new int[Def.Count];
        Array.Fill(ObwodElementu, -1);
        for (int n = 0; n < Obwody.Length; n++)
            foreach (var id in Obwody[n].Odcina)
                if (Jest(id)) ObwodElementu[I(id)] = I(IdObwodu(n));
    }

    /// <summary>Lampy przedziałów świecą: FLOODLIGHT nie na OFF i obwód U7 włączony.</summary>
    public static bool OswietleniePrzedzialow(StanKabiny k) => k.Poz(I("FE_POKRETLO_37")) != 3 && ObwodWl(k, 6);

    /// <summary>Obwód n (0..21) włączony.</summary>
    public static bool ObwodWl(StanKabiny k, int n) => k.W[I(IdObwodu(n))] > 0.5f;
}
