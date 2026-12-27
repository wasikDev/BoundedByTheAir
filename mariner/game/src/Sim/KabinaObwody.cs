// Wyłączniki obwodów na tablicy mechanika (AN 01-35ED-1 rys. 28-22): górny rząd G1–G14, dolny D1–D10.
// Nazwy z listy wyłączników obwodów w AN (start, noc); przypisanie do miejsc na tablicy i do odbiorników — przypuszczalne.
// D8–D10 w samolocie były puste; w grze (2026-12-20) niosą wyłączniki pulpitu pilotów dodanych w PR 155 (założenie gry, C).
// D4/D5 (pompy w skrzydłach), D8 (celownik, P.D.I.) i D9 (interkom, ATA) sprawdzają systemy wprost: na pulpicie PBM-3D nie mają swoich wyłączników.
// Wyłączony albo wybity obwód odcina zasilanie: przełączniki z listy „Odcina” przestają działać (StanKabiny.Wl zwraca false,
// dźwigienka zostaje w swoim położeniu), resztę (oświetlenie, paliwomierze, wieżyczki, osłony) sprawdzają systemy wprost.
using System;

namespace Mariner.Sim;

public static partial class Kabina
{
    public sealed record Obwod(string Nazwa, string[] Odcina, bool Wybijalny = true);

    public static readonly Obwod[] Obwody =
    {
        new("przetwornica prądu zmiennego", new[] { "FE_INWERTER" }),                                         // G1
        new("silniki osłon silników", new[] { "FE_SZYNA_1" }),                                                // G2
        new("przekaźniki rozruszników", new[] { "FE_SZYNA_4" }),                                              // G3
        new("akumulatory", new[] { "FE_AKU" }),                                                               // G4
        new("silnik klap skrzydeł", new[] { "BEZP_KLAPY" }),                                                    // G5
        new("prądnica agregatu", new[] { "FE_GEN_POM" }),                                                     // G6
        new("przód kadłuba (nagrzewnica, wentylatory, wieżyczka dziobowa)", new[] { "FE_SZYNA_7", "FE_SZYNA_9" }), // G7
        new("zasilanie śmigieł (zmiana skoku)", new[] { "FE_SMIG_L", "FE_SMIG_P" }),                         // G8
        new("pompy przetłaczające paliwo", new[] { "FE_SZYNA_3" }),                                           // G9
        new("paliwomierze i lampki paliwa", Array.Empty<string>()),                                           // G10
        new("przyrządy elektryczne pilotów", new[] { "BEZP_PRZYRZ" }),                                           // G11
        new("zasilanie radia i nadajników", new[] { "FE_RADIO", "FE_SZYNA_11" }),                             // G12
        new("zrzut flar (pulpit 22)", new[] { "BEZP_FLARY" }),                                                      // G13
        new("oświetlenie tablicy mechanika i lampki stanowisk (nawigator, radio, mechanik)", Array.Empty<string>()), // G14
        new("oświetlenie tablicy pilotów i lampy UV", Array.Empty<string>()),                                 // D1
        new("oświetlenie przedziałów", new[] { "FE_SZYNA_8" }),                                               // D2
        new("reflektory lądowania", new[] { "SWIATLA_1", "SWIATLA_2" }),                                      // D3
        new("skrzydło lewe (pompa w zbiorniku, osłony i chłodnica L)", Array.Empty<string>()),                 // D4
        new("skrzydło prawe (pompa w zbiorniku, osłony i chłodnica P)", Array.Empty<string>()),                // D5
        new("tył kadłuba (wieżyczki grzbietowa i ogonowa, kuchenka)", new[] { "FE_SZYNA_12" }),               // D6
        new("przyrządy nawigatora (kompas zdalny)", new[] { "NAV_KOMPAS_ZAS" }),                              // D7
        new("celownik bombowy i P.D.I. (przypuszczalnie)", Array.Empty<string>()),                       // D8
        new("interkom i radio pilotów ATA (przypuszczalnie)", Array.Empty<string>()),              // D9
        new("grzanie Pitota, wycieraczki, gniazda (przypuszczalnie)", new[] { "WYCIER_L", "WYCIER_P", "BEZP_PITOT_L", "BEZP_PITOT_P", "GNIAZDO_L", "GNIAZDO_P" }), // D10
    };

    /// <summary>Id przełącznika wyłącznika obwodu o numerze n (0..23): FE_OBW_G1…G14, FE_OBW_D1…D10.</summary>
    public static string IdObwodu(int n) => n < 14 ? $"FE_OBW_G{n + 1}" : $"FE_OBW_D{n - 13}";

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

    public const int ObwCelownik = 21, ObwInterkom = 22;   // D8, D9

    /// <summary>Obwód n (0..23) włączony.</summary>
    public static bool ObwodWl(StanKabiny k, int n) => k.W[I(IdObwodu(n))] > 0.5f;
}
