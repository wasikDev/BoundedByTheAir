// Lista rozruchu z zimnego samolotu dla wiersza „TY” na etapie odprawy (bez Godota, liczy każdy gracz u siebie
// ze wspólnego stanu kabiny i telemetrii). Kolejność wg AN 01-35ED-1 sekcja II ust. 2 i 4, uproszczona do tego, co ma gra.
// Zwraca pierwszy niewykonany krok stanowiska albo null, gdy stanowisko jest gotowe do startu.
using System;
using System.Collections.Generic;

namespace Mariner.Sim;

public static class ListaRozruchu
{
    /// <summary>Wskazania potrzebne do sprawdzenia kroków (z telemetrii).</summary>
    public struct Wsk
    {
        public double Napiecie, Go9Grzanie, RadarGrzanie, ApuCisnOleju;
        public bool DzialaL, DzialaP, PradPrzyrz;
    }

    record Krok(string Tekst, Func<StanKabiny, Wsk, bool> Zrobione);

    static bool W(StanKabiny k, string id) => k.Wl(Kabina.I(id));
    static int P(StanKabiny k, string id) => k.Poz(Kabina.I(id));
    static float V(StanKabiny k, string id) => k.Wart(Kabina.I(id));
    static bool Prad(Wsk w) => w.Napiecie > 18;

    static readonly Krok[] mechanik =
    {
        new("akumulatory BATTERY ON (28-29) — pozostałe wyłączniki szyny jeszcze OFF; lampka 28 świeci", (k, w) => W(k, "FE_AKU")),
        new("wyłączniki szyny (28-15) 1–6 ON: osłony, chłodnice, pompy przetłaczające, rozruszniki, pompki, pompy w skrzydłach",
            (k, w) => W(k, "FE_SZYNA_1") && W(k, "FE_SZYNA_2") && W(k, "FE_SZYNA_3") && W(k, "FE_SZYNA_4") && W(k, "FE_SZYNA_5") && W(k, "FE_SZYNA_6")),
        new("szyna 10 (radar) i 11 (nadajniki) ON, RADIO POWER ON (28-16) — radio i radar czekają na Ciebie",
            (k, w) => W(k, "FE_SZYNA_10") && W(k, "FE_SZYNA_11") && W(k, "FE_RADIO")),
        new("paliwo: zawory silników SERVICE TANK (26-5), zbiornik kadłubowy FORWARD (26-2), zbiorniki skrzydeł AUTOMATIC (28-36)",
            (k, w) => P(k, "FE_PAL_KADL") > 0 && P(k, "FE_ZBIORNIK_L") == 2 && P(k, "FE_ZBIORNIK_P") == 2 && P(k, "FE_PAL_SIL_L") == 1 && P(k, "FE_PAL_SIL_P") == 1),
        new("PROP POWER (28-34) i INVERTER (28-35) ON; termometry oleju (27-4/17) i gaźnika (27-11) ON",
            (k, w) => W(k, "FE_SMIG_L") && W(k, "FE_SMIG_P") && W(k, "FE_INWERTER") && W(k, "FE_TOL_L") && W(k, "FE_TOL_P") && W(k, "FE_TGAZ")),
        new("agregat: zapłon 28-21 ON, paliwo 26-4 ON, pociągnij linkę (agregat pod sufitem przedziału za dźwigarem)",
            (k, w) => w.ApuCisnOleju > 20 || w.DzialaL && w.DzialaP),
        new("prądnica agregatu AUX GEN ON (28-12) — amperomierz 9 pokazuje prąd", (k, w) => W(k, "FE_GEN_POM") || w.DzialaL && w.DzialaP),
        new("czekaj na pilotów: zapłon BOTH, przepustnice lekko otwarte; wtedy „Rozruch lewego!”", (k, w) => P(k, "ZAP_L") == 3 && P(k, "ZAP_P") == 3 || w.DzialaL && w.DzialaP),
        new("rozruch L: booster NORMAL (28-4), mieszanka IDLE CUT-OFF, pompka 1–2 s, rozrusznik trzymaj; zaskoczył → AUTO RICH",
            (k, w) => w.DzialaL && P(k, "FE_MIES_L") == 0),
        new("rozruch P: booster NORMAL, mieszanka IDLE CUT-OFF, pompka 1–2 s, rozrusznik trzymaj; zaskoczył → AUTO RICH",
            (k, w) => w.DzialaP && P(k, "FE_MIES_P") == 0),
        new("pole i prądnice silników ON (28-13/14, 30/31)", (k, w) => W(k, "FE_POLE_L") && W(k, "FE_POLE_P") && W(k, "FE_GEN_L") && W(k, "FE_GEN_P")),
        new("agregat wyłącz: AUX GEN OFF, zapłon agregatu OFF; do pilota „Mechanik gotów”", (k, w) => !W(k, "FE_GEN_POM") && !W(k, "FE_APU_ZAP")),
    };

    static readonly Krok[] pilot =
    {
        new("gałka PULL OFF wciśnięta (pulpit 1), wyłączniki pulpitu 12 i 25 wciśnięte", (k, w) => P(k, "ZAP_GL") == 0 && W(k, "BEZP25_1") && W(k, "BEZP25_4")),
        new("śmigła AUTO (pulpit 7 i 27), regulatory obrotów do przodu — INC RPM (kwadrant)",
            (k, w) => P(k, "SMIG_TRYB_L") == 2 && P(k, "SMIG_TRYB_P") == 2 && V(k, "OBR_L") > 0.95f && V(k, "OBR_P") > 0.95f),
        new("czekaj na prąd od mechanika (akumulatory, agregat); bez gracza-mechanika: zapłon BOTH i U — mechanik komputerowy zrobi resztę", (k, w) => Prad(w) || w.DzialaL && w.DzialaP),
        new("przepustnice lekko uchylone (600–800 obr/min), zapłon L i P na BOTH (pulpit 1)",
            (k, w) => P(k, "ZAP_L") == 3 && P(k, "ZAP_P") == 3 && V(k, "PRZEP_L") >= 0.03f && V(k, "PRZEP_P") >= 0.03f),
        new("mechanik uruchamia silniki (bez gracza-mechanika: klawisz U)", (k, w) => w.DzialaL && w.DzialaP),
    };

    static readonly Krok[] radio =
    {
        new("poproś mechanika o RADIO POWER i szynę 11 (nadajniki)", (k, w) => Prad(w) && W(k, "FE_RADIO") && W(k, "FE_SZYNA_11")),
        new("RAX M: CW, TEL B, zakres 3, 4235 kHz — nasłuch bazy", (k, w) => P(k, "RAX_MEDIUM_WL") == 2 && P(k, "RAX_MEDIUM_TEL") == 2),
        new("RAX L: MCW, TEL B, zakres 2, 355 kHz — radiolatarnia BZ", (k, w) => P(k, "RAX_LOW_WL") == 0 && P(k, "RAX_LOW_TEL") == 2),
        new("GO-9: FILAMENT ON (lampy grzeją się 30 s), kanał 2", (k, w) => W(k, "GO9_ZAS") && P(k, "GO9_KANAL") == 1),
    };

    static readonly Krok[] radar =
    {
        new("mechanik: szyna 10 ON; piloci: bezpiecznik „radar ASG” (pulpit 12) wciśnięty", (k, w) => Prad(w) && W(k, "FE_SZYNA_10") && W(k, "BEZP12_3")),
        new("POWER ON, SRCH, ANT. SCAN ROTATE — lampy grzeją się ok. 60 s", (k, w) => W(k, "RADAR_ZAS") && P(k, "RADAR_ANT") == 1),
        new("czekaj, aż lampy się nagrzeją (ok. 60 s)", (k, w) => w.RadarGrzanie > 0.99),
        new("OPERATE — na wodzie widać statki bazy blisko", (k, w) => W(k, "RADAR_NAD")),
    };

    static readonly Krok[] nawigator =
    {
        new("czekaj na prąd i przetwornicę od mechanika (kompasy zdalne)", (k, w) => Prad(w) && w.PradPrzyrz),
        new("kompas zdalny: wzmacniacz ON, aretaż wolny; oświetlenie stołu wg potrzeby", (k, w) => W(k, "NAV_KOMPAS_ZAS") && !W(k, "NAV_KOMPAS_ARETAZ")),
    };

    static Krok[]? Lista(string stanowisko) => stanowisko switch
    {
        "pilot" or "copilot" => pilot,
        "engineer" => mechanik,
        "radio" => radio,
        "radar" => radar,
        "navigator" => nawigator,
        _ => null,
    };

    /// <summary>Pierwszy niewykonany krok („ROZRUCH 3/9: …”) albo null, gdy stanowisko gotowe (albo nie ma listy).</summary>
    public static string? NastepnyKrok(string stanowisko, StanKabiny k, Wsk w)
    {
        var l = Lista(stanowisko);
        if (l == null) return null;
        for (int i = 0; i < l.Length; i++)
            if (!l[i].Zrobione(k, w)) return $"ROZRUCH {i + 1}/{l.Length}: {l[i].Tekst}";
        return null;
    }

    /// <summary>Do testów: liczba kroków stanowiska.</summary>
    public static int Ile(string stanowisko) => Lista(stanowisko)?.Length ?? 0;
}
