// Lista kroków dla wiersza „TY” (bez Godota, liczy każdy gracz u siebie ze wspólnego stanu kabiny i telemetrii).
// Na odprawie: rozruch z zimnego samolotu, kolejność wg AN 01-35EE-1 (PBM-3D) s. 32 i 38: agregat zaraz po akumulatorach, silnik rusza na HULL TANK; uproszczona do tego, co ma gra.
// W locie (tryb nauki): procedury radaru i radia na etapach patrolu, kontaktu i powrotu.
// Każdy krok to kilka warunków; pierwszy niespełniony daje „brak: …” i element kabiny do podświetlenia (tryb nauki).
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
        public double AntenaWl, BazaOdlM;   // antena wleczona 0..1, odległość od bazy [m]
        public bool Atak;                   // trwa rozkaz ataku na okręt (Misja.AtakTrwa)
        public int KodIff;                  // tryb IFF dnia z rozkazu (1–4)
        // nasłuch wroga i atak: tylko dla podpowiedzi gracza (boty tego nie dostają)
        public double OkretKhz, OkretKat;   // częstotliwość okrętu (0 = nie prowadź), kąt okrętu od dziobu (do minimum ramy)
        public bool OkretNadaje;
        public int Bomby;
        public bool Noc;                    // Pogoda.Ciemno(zegar): lampki stanowisk i czerwone światło przedziałów
    }

    /// <summary>Co teraz zrobić: tekst kroku („ROZRUCH 3/9: …”), czego brakuje i który element podświetlić (−1 = żaden).</summary>
    public readonly record struct Podpowiedz(string Tekst, string Brak, int Element, bool Teraz = false)
    {
        public string Pelna => Brak == "" ? Tekst : $"{Tekst} — {(Teraz ? "TERAZ" : "BRAK")}: {Brak}";
    }

    /// <summary>Warunek kroku: element kabiny (null = tylko wskazanie, np. czekanie na lampy) i krótki opis braku.
    /// Cel = położenie, które spełnia warunek (bot na wolnym stanowisku ustawia je sam, Sim/BotyZalogi.cs);
    /// Akcja = co bot robi, gdy warunek to czekanie na coś, czego nie da się ustawić jednym elementem (linka agregatu, rozruch).</summary>
    record War(string? Id, Func<StanKabiny, Wsk, bool> Ok, string Brak, Func<StanKabiny, float>? Cel = null, string? Akcja = null,
        Func<StanKabiny, Wsk, string>? BrakTeraz = null);   // BrakTeraz: opis braku zależny od chwili (w którą stronę kręcić)
    record Krok(string Tekst, War[] W, Func<StanKabiny, Wsk, bool>? Pomin = null)
    {
        public War? PierwszyBrak(StanKabiny k, Wsk w)
        {
            if (Pomin != null && Pomin(k, w)) return null;
            foreach (var x in W) if (!x.Ok(k, w)) return x;
            return null;
        }
    }

    static bool W(StanKabiny k, string id) => k.Wl(Kabina.I(id));
    static int P(StanKabiny k, string id) => k.Poz(Kabina.I(id));
    static float V(StanKabiny k, string id) => k.Wart(Kabina.I(id));
    static bool Prad(Wsk w) => w.Napiecie > 18;
    static bool Silniki(StanKabiny k, Wsk w) => w.DzialaL && w.DzialaP;

    // --- warunki (krótko) ---
    static War On(string id, string brak) => new(id, (k, w) => W(k, id), brak, k => 1);
    static War Off(string id, string brak) => new(id, (k, w) => !W(k, id), brak, k => 0);
    static War Poz(string id, int p, string brak) => new(id, (k, w) => P(k, id) == p, brak, k => p);
    static War Min(string id, float v, string brak, float? cel = null) => new(id, (k, w) => V(k, id) >= v, brak, k => cel ?? v);
    static War Blisko(string id, Func<StanKabiny, double> cel, double tol, string brak) => new(id, (k, w) => Math.Abs(V(k, id) - cel(k)) <= tol, brak, k => (float)cel(k));
    static War Czekaj(Func<StanKabiny, Wsk, bool> ok, string brak, string? akcja = null) => new(null, ok, brak, null, akcja);
    /// <summary>Zawór silnika na HULL TANK do rozruchu; przy pracującym silniku warunek nie obowiązuje (dalej SERVICE TANK).</summary>
    static War DoRozruchu(string id, Func<Wsk, bool> dziala, string brak) => new(id, (k, w) => dziala(w) || P(k, id) == 2, brak, k => 2);
    static War PradOd(string brak) => Czekaj((k, w) => Prad(w), brak);

    static readonly Krok[] mechanik =
    {
        new("akumulatory BATTERY ON (28-29) — pozostałe wyłączniki szyny jeszcze OFF; lampka 28 świeci",
            new[] { On("FE_AKU", "BATTERY ON") }),
        new("agregat (z samych akumulatorów rozrusznik nie obróci silnika): zapłon 28-21 ON, paliwo 26-4 ON, pociągnij linkę (agregat pod sufitem przedziału za dźwigarem)",
            new[] { On("FE_APU_ZAP", "zapłon agregatu"), On("FE_PAL_APU", "paliwo agregatu"), Czekaj((k, w) => w.ApuCisnOleju > 20, "pociągnij linkę agregatu (kilka razy)", "linka") }, Silniki),
        new("prądnica agregatu AUX GEN ON (28-12) — amperomierz 9 pokazuje prąd", new[] { On("FE_GEN_POM", "AUX GEN") }, Silniki),
        new("wyłączniki szyny (28-15) 1–6 ON: osłony, chłodnice, pompy przetłaczające, rozruszniki, pompki, pompy w skrzydłach; szyna 8 ON — oświetlenie przedziałów",
            new[] { On("FE_SZYNA_1", "szyna 1"), On("FE_SZYNA_2", "szyna 2"), On("FE_SZYNA_3", "szyna 3"), On("FE_SZYNA_4", "szyna 4"), On("FE_SZYNA_5", "szyna 5"), On("FE_SZYNA_6", "szyna 6"),
                    On("FE_SZYNA_8", "szyna 8 (oświetlenie przedziałów)") }),
        new("po zmroku: oświetlenie przedziałów DIM (pokrętło 37), podświetlenie tablicy (27-13) i lampka na ramieniu",
            new[] { Poz("FE_POKRETLO_37", 1, "pokrętło 37 na DIM (przyciemnione)"), Min("FE_PODSW_1", 0.3f, "podświetlenie tablicy mechanika (27-13)", 0.5f),
                    Min("FE_LAMPA", 1, "lampka mechanika na ramieniu (przyciemniona)") }, (k, w) => !w.Noc),
        new("szyna 10 (radar) i 11 (nadajniki) ON, RADIO POWER ON (28-16) — radio i radar czekają na Ciebie",
            new[] { On("FE_SZYNA_10", "szyna 10 (radar)"), On("FE_SZYNA_11", "szyna 11 (nadajniki)"), On("FE_RADIO", "RADIO POWER") }),
        new("paliwo: zawory silników HULL TANK (26-5), zbiornik kadłubowy FORWARD (26-2), zbiorniki skrzydeł AUTOMATIC (28-36)",
            new[] { new War("FE_PAL_KADL", (k, w) => P(k, "FE_PAL_KADL") > 0, "zbiornik kadłubowy FORWARD", k => 1), Poz("FE_ZBIORNIK_L", 2, "lewy zbiornik skrzydła AUTOMATIC"),
                    Poz("FE_ZBIORNIK_P", 2, "prawy zbiornik skrzydła AUTOMATIC"), DoRozruchu("FE_PAL_SIL_L", w => w.DzialaL, "zawór lewego silnika HULL TANK"), DoRozruchu("FE_PAL_SIL_P", w => w.DzialaP, "zawór prawego silnika HULL TANK") }),
        new("PROP POWER (28-34) i INVERTER (28-35) ON; termometry oleju (27-4/17) i gaźnika (27-11) ON",
            new[] { On("FE_SMIG_L", "PROP POWER lewy"), On("FE_SMIG_P", "PROP POWER prawy"), On("FE_INWERTER", "INVERTER"), On("FE_TOL_L", "termometr oleju L"), On("FE_TOL_P", "termometr oleju P"), On("FE_TGAZ", "termometr gaźnika") }),
        new("czekaj na pilotów: zapłon BOTH, przepustnice lekko otwarte; wtedy „Rozruch lewego!”",
            new[] { Czekaj((k, w) => P(k, "ZAP_L") == 3 && P(k, "ZAP_P") == 3, "piloci: zapłon BOTH") }, Silniki),
        new("rozruch L: mieszanka IDLE CUT-OFF, pompka 1–2 s, rozrusznik trzymaj; zaskoczył → AUTO RICH, zawór na SERVICE TANK, booster NORMAL (28-4)",
            new[] { Czekaj((k, w) => w.DzialaL, "lewy silnik nie pracuje (pompka, rozrusznik)", "rozruch_L"), Poz("FE_MIES_L", 0, "mieszanka L AUTO RICH"), Poz("FE_PAL_SIL_L", 1, "zawór L z HULL na SERVICE TANK") }),
        new("rozruch P: mieszanka IDLE CUT-OFF, pompka 1–2 s, rozrusznik trzymaj; zaskoczył → AUTO RICH, zawór na SERVICE TANK, booster NORMAL",
            new[] { Czekaj((k, w) => w.DzialaP, "prawy silnik nie pracuje (pompka, rozrusznik)", "rozruch_P"), Poz("FE_MIES_P", 0, "mieszanka P AUTO RICH"), Poz("FE_PAL_SIL_P", 1, "zawór P z HULL na SERVICE TANK") }),
        new("pole i prądnice silników ON (28-13/14, 30/31)",
            new[] { On("FE_POLE_L", "pole prądnicy L"), On("FE_POLE_P", "pole prądnicy P"), On("FE_GEN_L", "prądnica L"), On("FE_GEN_P", "prądnica P") }),
        new("agregat wyłącz: AUX GEN OFF, zapłon agregatu OFF; do pilota „Mechanik gotów”",
            new[] { Off("FE_GEN_POM", "AUX GEN OFF"), Off("FE_APU_ZAP", "zapłon agregatu OFF") }),
    };

    static readonly Krok[] pilot =
    {
        new("gałka PULL OFF wciśnięta (pulpit 1), wyłączniki pulpitu 12 i 25 wciśnięte",
            new[] { Poz("ZAP_GL", 0, "gałka PULL OFF wciśnięta"), On("BEZP25_1", "wyłącznik 25-1"), On("BEZP25_4", "wyłącznik 25-4") }),
        new("śmigła AUTO (pulpit 7 i 27), regulatory obrotów do przodu — INC RPM (kwadrant)",
            new[] { Poz("SMIG_TRYB_L", 2, "śmigło L AUTO"), Poz("SMIG_TRYB_P", 2, "śmigło P AUTO"), Min("OBR_L", 0.95f, "regulator obrotów L do przodu", 1f), Min("OBR_P", 0.95f, "regulator obrotów P do przodu", 1f) }),
        new("czekaj na prąd od mechanika (akumulatory, agregat); bez gracza-mechanika: zapłon BOTH i U — mechanik komputerowy zrobi resztę",
            new[] { PradOd("prąd na szynie (mechanik)") }, Silniki),
        new("przepustnice lekko uchylone (600–800 obr/min), zapłon L i P na BOTH (pulpit 1)",
            new[] { Poz("ZAP_L", 3, "zapłon L BOTH"), Poz("ZAP_P", 3, "zapłon P BOTH"), Min("PRZEP_L", 0.03f, "przepustnica L lekko uchylona", 0.06f), Min("PRZEP_P", 0.03f, "przepustnica P lekko uchylona", 0.06f) }),
        new("mechanik uruchamia silniki (bez gracza-mechanika: klawisz U)", new[] { Czekaj(Silniki, "silniki nie pracują (mechanik albo U)") }),
    };

    // RAX MEDIUM: zakres 3 (3800–6000 kHz), 4235 kHz; ANT. TRIM wg Systemy.TrymOpt
    static readonly double SkalaBazy = Radio.Skala(1, 2, Radio.Stacje[1].Khz);
    static readonly double SkalaBz = Radio.Skala(0, 1, Radio.Stacje[0].Khz);
    static double TrymBazy(StanKabiny k) => Systemy.TrymOpt(1, 2, V(k, "RAX_MEDIUM_STROJ"));
    static double TrymBz(StanKabiny k) => Systemy.TrymOpt(0, 1, V(k, "RAX_LOW_STROJ"));
    const double TolRax = 2.5 / 2200;   // ±2,5 kHz na zakresie 3 odbiornika MEDIUM
    const double TolBz = 1.0 / 200;     // ±1 kHz na zakresie 2 odbiornika LOW

    static War RadioPrad() => Czekaj((k, w) => Prad(w) && W(k, "FE_RADIO") && W(k, "FE_SZYNA_11"), "mechanik: RADIO POWER i szyna 11");

    static readonly War[] nasluchBazy =
    {
        new("RAX_MEDIUM_WL", (k, w) => P(k, "RAX_MEDIUM_WL") == 2, "RAX M na CW", k => 2),
        Poz("RAX_MEDIUM_TEL", 2, "RAX M wyjście TEL B"),
        Poz("RAX_MEDIUM_ZAKRES", 2, "RAX M zakres 3 (3800–6000 kHz)"),
        Blisko("RAX_MEDIUM_STROJ", k => SkalaBazy, TolRax, "RAX M strojenie 4235 kHz (ok. 20 %; kółko przy wciśniętym LPM = dokładnie)"),
        Blisko("RAX_MEDIUM_TRYM", TrymBazy, 0.08, "RAX M ANT. TRIM — kręć, aż wskaźnik sygnału najwyżej"),
    };

    static readonly Krok[] radio =
    {
        new("poproś mechanika o RADIO POWER i szynę 11 (nadajniki)", new[] { RadioPrad() }),
        new("po zmroku: lampka nad stołem (klosz na ramieniu, przyciemniona)", new[] { Min("RADIO_LAMPA", 1, "lampka stołu radia") }, (k, w) => !w.Noc),
        new("RAX M: CW, TEL B, zakres 3, 4235 kHz — nasłuch bazy", nasluchBazy),
        new("RAX L: MCW, TEL B, zakres 2, 355 kHz — radiolatarnia BZ",
            new[] { Poz("RAX_LOW_WL", 0, "RAX L na MCW"), Poz("RAX_LOW_TEL", 2, "RAX L wyjście TEL B"), Poz("RAX_LOW_ZAKRES", 1, "RAX L zakres 2 (300–500 kHz)"),
                    Blisko("RAX_LOW_STROJ", k => SkalaBz, TolBz, "RAX L strojenie 355 kHz (ok. 28 %)") }),
        new("GO-9: FILAMENT ON (lampy grzeją się 30 s), kanał 2", new[] { On("GO9_ZAS", "GO-9 zasilanie ON"), Poz("GO9_KANAL", 1, "GO-9 kanał 2 (4235 kHz)") }),
    };

    static readonly Krok[] radioPatrol =
    {
        new("zasilanie radia", new[] { RadioPrad() }),
        new("nasłuch bazy 4235 kHz na RAX MEDIUM", nasluchBazy),
        new("GO-9 gotowy do meldunku: FILAMENT, kanał 2, po 30 s PLATE (sekcja 2, obok EMISSION)",
            new[] { On("GO9_ZAS", "GO-9 FILAMENT ON"), Poz("GO9_KANAL", 1, "GO-9 kanał 2 (4235 kHz)"),
                    Czekaj((k, w) => w.Go9Grzanie > 0.99, "lampy GO-9 się grzeją (ok. 30 s od FILAMENT)"), On("GO9_WN", "GO-9 PLATE ON (wysokie napięcie)") }),
    };

    // nasłuch wroga (NasluchWroga.cs) krok po kroku; tylko gracz, bot namiarów nie robi
    static double DoOkretu(StanKabiny k, Wsk w) => w.OkretKhz - Radio.Czestotliwosc(0, P(k, "RAX_LOW_ZAKRES"), V(k, "RAX_LOW_STROJ"));
    static double DzDoOkretu(StanKabiny k, Wsk w) => w.OkretKhz - Radio.CzestDz(P(k, "DZ_ZAKRES"), V(k, "DZ_STROJ"));
    /// <summary>O ile stopni obrócić ramę DZ do bliższego z dwóch minimów (+ = większa liczba na tarczy).</summary>
    static double DoMinimum(StanKabiny k, Wsk w) { double d = ((w.OkretKat - V(k, "DZ_RAMA")) % 180 + 180) % 180; return d > 90 ? d - 180 : d; }

    static readonly Krok[] nasluchWroga =
    {
        new("NASŁUCH WROGA 1/3: dolny odbiornik (RAX LOW) na CW", new[] { Poz("RAX_LOW_WL", 2, "RAX LOW na CW"), Poz("RAX_LOW_TEL", 2, "RAX LOW wyjście TEL B"),
            new War("RAX_LOW_ZAKRES", (k, w) => P(k, "RAX_LOW_ZAKRES") == (w.OkretKhz < 500 ? 1 : 2), "", null, null, (k, w) => w.OkretKhz < 500 ? "zakres 2 (300–500 kHz)" : "zakres 3 (500–900 kHz)") }, (k, w) => w.OkretKhz <= 0),
        new("NASŁUCH WROGA 2/3: strojeniem RAX LOW znajdź obcą telegrafię", new[] {
            new War("RAX_LOW_STROJ", (k, w) => Math.Abs(DoOkretu(k, w)) <= 1, "", null, null, (k, w) => !w.OkretNadaje ? "okręt milczy, nadaje co kilka minut; czekaj"
                : $"okręt NADAJE, kręć {(DoOkretu(k, w) > 0 ? "wyżej" : "niżej")} o ok. {Math.Max(1, Math.Abs(DoOkretu(k, w))):F0} kHz") }, (k, w) => w.OkretKhz <= 0),
        new("NASŁUCH WROGA 3/3: namiernik DZ na tę samą częstotliwość, rama na ciszę", new[] {
            On("DZ_ZAS", "DZ POWER ON"), new War("DZ_ZAKRES", (k, w) => P(k, "DZ_ZAKRES") == (w.OkretKhz < 400 ? 0 : 1), "", null, null, (k, w) => w.OkretKhz < 400 ? "DZ zakres 200–400 kHz" : "DZ zakres 400–800 kHz"),
            Poz("DZ_TRYB", 1, "DZ SELECTOR na LOOP"), On("DZ_BFO", "DZ CW ON"),
            new War("DZ_STROJ", (k, w) => Math.Abs(DzDoOkretu(k, w)) <= 0.8, "", null, null, (k, w) => $"DZ strojenie {w.OkretKhz:F0} kHz ({(DzDoOkretu(k, w) > 0 ? "wyżej" : "niżej")})"),
            Czekaj((k, w) => w.OkretNadaje, "okręt milczy, czekaj na następną depeszę"),
            new War("DZ_RAMA", (k, w) => Math.Abs(DoMinimum(k, w)) <= 6, "", null, null, (k, w) => $"kręć ramą {(DoMinimum(k, w) > 0 ? "w prawo" : "w lewo")}, aż sygnał zniknie") }, (k, w) => w.OkretKhz <= 0),
    };

    static readonly Krok[] radioKontakt =
    {
        new("zasilanie radia", new[] { RadioPrad() }),
        new("GO-9: zasilanie, kanał 2, lampy nagrzane, wysokie napięcie",
            new[] { On("GO9_ZAS", "GO-9 zasilanie ON"), Poz("GO9_KANAL", 1, "GO-9 kanał 2 (4235 kHz)"),
                    Czekaj((k, w) => w.Go9Grzanie > 0.99, "lampy GO-9 się grzeją"), On("GO9_WN", "GO-9 PLATE ON (wysokie napięcie)") }),
        new("GO-9 strojenie: trzymaj klucz (Spacja) i kręć — stopień mocy na spadek prądu anody, antena na największy prąd anteny",
            new[] { Blisko("GO9_PA", k => Systemy.Pa(1), 0.04, "GO-9 strojenie stopnia mocy (ok. 27)"),
                    Blisko("GO9_ANT", k => Systemy.Ant(1, P(k, "GO9_ANTENA") == 1, 0), 0.05, "GO-9 strojenie anteny (ok. 34 przy antenie stałej)") }),
        new("nasłuch odpowiedzi na RAX MEDIUM 4235 kHz", nasluchBazy),
    };

    static readonly Krok[] radioPowrot =
    {
        new("zasilanie radia", new[] { RadioPrad() }),
        new("radionamiernik DZ na radiolatarnię BZ 355 kHz: POWER, LOOP, zakres 1",
            new[] { On("DZ_ZAS", "DZ POWER ON"), Poz("DZ_TRYB", 1, "DZ SELECTOR na LOOP"), Poz("DZ_ZAKRES", 0, "DZ zakres 200–400 kHz"),
                    Blisko("DZ_STROJ", k => (Radio.Stacje[0].Khz - 200) / 200.0, 1.0 / 200, "DZ strojenie 355 kHz (ok. 78 %)") }),
        new("zwiń antenę wleczoną przed wodowaniem",
            new[] { new War("RADIO_ANTENA_WL", (k, w) => w.AntenaWl < 0.02 || w.BazaOdlM > 20000, "zwiń antenę wleczoną (bęben)", k => 0) }),
    };

    static War RadarPrad() => Czekaj((k, w) => Prad(w) && W(k, "FE_SZYNA_10") && W(k, "BEZP12_3"), "mechanik: szyna 10; piloci: bezpiecznik radaru (pulpit 12)");

    static readonly Krok[] radar =
    {
        new("mechanik: szyna 10 ON; piloci: bezpiecznik „radar ASG” (pulpit 12) wciśnięty", new[] { RadarPrad() }),
        new("POWER ON, SRCH, ANT. SCAN ROTATE — lampy grzeją się ok. 60 s",
            new[] { On("RADAR_ZAS", "POWER ON"), Poz("RADAR_TRYB", 0, "tryb SEARCH"), On("RADAR_ANT", "ANT. SCAN ROTATE") }),
        new("czekaj, aż lampy się nagrzeją (ok. 60 s)", new[] { Czekaj((k, w) => w.RadarGrzanie > 0.99, "lampy radaru się grzeją") }),
        new("OPERATE — na wodzie widać statki bazy blisko", new[] { On("RADAR_NAD", "OPERATE") }),
    };

    static readonly War[] radarWlaczony =
    {
        RadarPrad(), On("RADAR_ZAS", "POWER ON"), On("RADAR_ANT", "ANT. SCAN ROTATE"),
        Czekaj((k, w) => w.RadarGrzanie > 0.99, "lampy radaru się grzeją"), On("RADAR_NAD", "OPERATE"),
    };

    static readonly Krok[] radarPatrol =
    {
        new("radar włączony: POWER, ROTATE, lampy nagrzane, OPERATE", radarWlaczony),
        new("SEARCH, strojenie ok. 30 %, zakres 20–50 Mm — szukaj echa okrętu",
            new[] { Poz("RADAR_TRYB", 0, "tryb SEARCH"), Blisko("RADAR_STROJ", k => 0.30, 0.06, "strojenie ok. 30 %"),
                    new War("RADAR_ZAKRES", (k, w) => P(k, "RADAR_ZAKRES") is 1 or 2, "zakres 20 albo 50 Mm", k => 2) }),
    };

    static readonly Krok[] radarObraz =   // ustawienia, przy których echa nie widać, choć radar pracuje
    {
        new("obraz: jasność i wzmocnienie w górę, pełny obrót anteny", new[] { Min("RADAR_JASN", 0.35f, "INTENSITY wyżej", 0.6f), Min("RADAR_WZM", 0.3f, "RCVR GAIN wyżej", 0.5f),
            new War("RADAR_POKR_10", (k, w) => V(k, "RADAR_POKR_10") < 0.05f, "SECTOR na zero (pełny obrót)"), new War("RADAR_POKR_9", (k, w) => V(k, "RADAR_POKR_9") < 0.3f, "OPEN CENTER na zero") }),
    };

    static readonly Krok[] radarPowrot =
    {
        new("radar włączony: POWER, ROTATE, lampy nagrzane, OPERATE", radarWlaczony),
        new("BEACON, strojenie ok. 62 %, zakres 50–100 Mm — radiolatarnia radarowa bazy",
            new[] { Poz("RADAR_TRYB", 1, "tryb BEACON"), Blisko("RADAR_STROJ", k => 0.62, 0.06, "strojenie ok. 62 %"),
                    new War("RADAR_ZAKRES", (k, w) => P(k, "RADAR_ZAKRES") >= 2 || w.BazaOdlM < 30000, "zakres 50 albo 100 Mm", k => 2) }),
    };

    static readonly Krok[] nawigator =
    {
        new("czekaj na prąd i przetwornicę od mechanika (kompasy zdalne)", new[] { Czekaj((k, w) => Prad(w) && w.PradPrzyrz, "prąd i przetwornica (mechanik)") }),
        new("kompas zdalny: wzmacniacz ON, aretaż wolny; oświetlenie stołu wg potrzeby",
            new[] { On("NAV_KOMPAS_ZAS", "wzmacniacz kompasu ON"), Off("NAV_KOMPAS_ARETAZ", "aretaż kompasu zwolniony") }),
    };

    // tablica bomb do zrzutu z celownika (AN rozdz. V par. 1c–1e; BOMB AUTO zamiast klucza)
    static readonly Krok[] bombardier =
    {
        new("tablica bomb: MASTER ON, stabilizator celownika ON", new[] { Czekaj((k, w) => Prad(w) && Kabina.ObwodWl(k, 6), "prąd na dziobie (mechanik: szyna, obwód G7)"),
            On("BOM_GLOWNY", "MASTER ON"), On("BOM_STABILIZATOR", "STABIL. POWER ON") }),
        new("szyny bomb ON, zamki UNLOCK, zapalniki NOSE & TAIL",
            new[] { On("BOM_SZYNA_1", "szyna 1 ON"), On("BOM_SZYNA_2", "szyna 2 ON"), On("BOM_SZYNA_3", "szyna 3 ON"), On("BOM_SZYNA_4", "szyna 4 ON"),
                    On("BOM_ZAMKI", "dźwignia zamków w górę"), On("BOM_ZAPALNIKI", "BOMB FUSING na NOSE & TAIL") }),
        new("podnieś osłonę i włącz BOMB RELEASE AUTO.", new[] { On("BOM_AUTOMAT_OSL", "osłona AUTO."), On("BOM_AUTOMAT", "AUTO. ON") }),
    };

    // piloci: to, bez czego celownik i bomby nie działają (SystemyPulpit.cs)
    static readonly Krok[] pilotAtak =
    {
        new("do ataku: CELOWNIK (pulpit 35), P.D.I. (34), klucz bomb w gnieździe (32)",
            new[] { On("CELOWNIK", "CELOWNIK ON"), On("PDI", "P.D.I. ON"), On("KLUCZ_BOMB", "klucz bomb w gnieździe 32 (bez niego bomby nie wybuchają)") }),
    };

    static readonly Krok[] torpeda =
    {
        new("torpedy zrzucają piloci: klucz w gnieździe (pulpit 13), przelicznik (19)",
            new[] { On("KLUCZ_TORP", "klucz torpedy w gnieździe 13"), Min("PRZELICZNIK", 0.1f, "przelicznik torpedowy ON (pulpit 19)", 1) }),
    };
    static readonly Krok[] celownikPrad = { new("tablica bomb gotowa", new[] { Czekaj((k, w) => W(k, "CELOWNIK"), "piloci: CELOWNIK ON (pulpit 35)") }) };

    static readonly Krok[] radioPatrolG = Razem(radioPatrol, nasluchWroga), radarPatrolG = Razem(radarPatrol, radarObraz),
        bombardierG = Razem(bombardier, celownikPrad);

    static Krok[] Razem(Krok[] a, Krok[] b) { var r = new Krok[a.Length + b.Length]; a.CopyTo(r, 0); b.CopyTo(r, a.Length); return r; }

    /// <summary>Lista dla gracza: jak ListaLotu, z dodatkami, których bot nie robi (nasłuch wroga, torpedy, obraz radaru).</summary>
    static Krok[]? ListaGracza(string stanowisko, EtapMisji etap, Wsk w)
    {
        var l = ListaLotu(stanowisko, etap, w);
        if (stanowisko == "pilot" && w.Atak && w.Bomby == 0) return torpeda;
        if (stanowisko == "bombardier" && w.Bomby == 0) return null;
        return l == null ? null : l == radarPatrol ? radarPatrolG : l == bombardier ? bombardierG
            : l == radioPatrol && etap == EtapMisji.Patrol ? radioPatrolG : l == pilotAtak && w.Atak && stanowisko == "copilot" ? torpeda : l;   // drugi pilot: torpedy, bomby przygotowuje pilot
    }

    static Krok[] PilotPowrot(int kod) => new Krok[]
    {
        new($"IFF na powrót: zasilanie, nadawanie, tryb {kod} (kod dnia), inaczej baza weźmie nas za obcych",
            new[] { On("BEZP12_4", "wyłącznik IFF i ATA (pulpit 12)"), On("IFF_OSL_1", "osłona IFF 1"), On("IFF_1", "IFF zasilanie"),
                    On("IFF_OSL_2", "osłona IFF 2"), On("IFF_2", "IFF nadawanie"), Poz("IFF_TRYB", kod - 1, $"IFF tryb {kod}") }),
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

    /// <summary>Procedury w locie (radar, radio i bombardier; reszta stanowisk ma ogólne zadanie w Hud).</summary>
    static Krok[]? ListaLotu(string stanowisko, EtapMisji etap, Wsk w) => (stanowisko, etap) switch
    {
        ("pilot" or "copilot", EtapMisji.Kontakt) => pilotAtak,
        ("pilot" or "copilot", EtapMisji.Zameldowano) when w.Atak => pilotAtak,
        ("pilot" or "copilot", EtapMisji.Zameldowano or EtapMisji.Powrot) when w.KodIff > 0 => PilotPowrot(w.KodIff),
        ("bombardier", EtapMisji.Zameldowano) when w.Atak => bombardier,
        ("radar", EtapMisji.Kontakt) => radarPatrol,
        ("radar", EtapMisji.Zameldowano) when w.Atak => radarPatrol,
        ("radio", EtapMisji.Zameldowano) when w.Atak => radioPatrol,
        ("radar", EtapMisji.Patrol) => radarPatrol,
        ("radar", EtapMisji.Zameldowano or EtapMisji.Powrot) => radarPowrot,
        ("radio", EtapMisji.Patrol) => radioPatrol,
        ("radio", EtapMisji.Kontakt) => radioKontakt,
        ("radio", EtapMisji.Zameldowano or EtapMisji.Powrot) => radioPowrot,
        ("bombardier", EtapMisji.Kontakt) => bombardier,
        _ => null,
    };

    static Podpowiedz? Pierwszy(Krok[]? l, string naglowek, StanKabiny k, Wsk w, bool numer)
    {
        if (l == null) return null;
        for (int i = 0; i < l.Length; i++)
        {
            var b = l[i].PierwszyBrak(k, w);
            if (b == null) continue;
            string t = numer ? $"{naglowek} {i + 1}/{l.Length}: {l[i].Tekst}" : l[i].Tekst.StartsWith("NASŁUCH") ? l[i].Tekst : $"{naglowek}: {l[i].Tekst}";
            return new Podpowiedz(t, b.BrakTeraz?.Invoke(k, w) ?? b.Brak, b.Id == null ? -1 : Kabina.I(b.Id), b.BrakTeraz != null || b.Brak.StartsWith("okręt milczy"));
        }
        return null;
    }

    /// <summary>Pierwszy niewykonany krok rozruchu albo null, gdy stanowisko gotowe (albo nie ma listy).</summary>
    public static Podpowiedz? Rozruch(string stanowisko, StanKabiny k, Wsk w) => Pierwszy(Lista(stanowisko), "ROZRUCH", k, w, true);

    /// <summary>Pierwszy niewykonany krok procedury radaru / radia na danym etapie lotu albo null.</summary>
    public static Podpowiedz? WLocie(string stanowisko, EtapMisji etap, StanKabiny k, Wsk w) => Pierwszy(ListaGracza(stanowisko, etap, w), "PROCEDURA", k, w, false);

    /// <summary>Pierwszy niewykonany krok („ROZRUCH 3/9: …”) albo null, gdy stanowisko gotowe (albo nie ma listy).</summary>
    public static string? NastepnyKrok(string stanowisko, StanKabiny k, Wsk w) => Rozruch(stanowisko, k, w)?.Tekst;

    /// <summary>Ruch bota: element do ustawienia (−1 = brak) na wartość, albo akcja (linka, rozruch) albo czekanie (Czeka = opis braku).</summary>
    public readonly record struct Ruch(int Element, float Wartosc, string? Akcja, string Czeka)
    {
        public bool Gotowe => Element < 0 && Akcja == null && Czeka == "";
    }

    static Ruch NastepnyRuch(Krok[]? l, StanKabiny k, Wsk w, int maxKrokow)
    {
        if (l == null) return new Ruch(-1, 0, null, "");
        for (int i = 0; i < l.Length && i < maxKrokow; i++)
        {
            var b = l[i].PierwszyBrak(k, w);
            if (b == null) continue;
            if (b.Id != null && b.Cel != null)
            {
                int e = Kabina.I(b.Id);
                float cel = b.Cel(k);
                // włączony, ale za wyłączonym bezpiecznikiem obwodu (tablica 28-22): najpierw wciśnij bezpiecznik
                if (cel > 0.5f && k.W[e] > 0.5f && e < Kabina.ObwodElementu.Length && Kabina.ObwodElementu[e] >= 0)
                    return new Ruch(Kabina.ObwodElementu[e], 1, null, "");
                return new Ruch(e, cel, null, "");
            }
            return new Ruch(-1, 0, b.Akcja, b.Brak);
        }
        return new Ruch(-1, 0, null, "");
    }

    /// <summary>Bot: następny ruch rozruchu stanowiska (maxKrokow ogranicza listę, np. drugi pilot robi tylko przygotowanie pulpitu).</summary>
    public static Ruch RuchRozruchu(string stanowisko, StanKabiny k, Wsk w, int maxKrokow = 99) => NastepnyRuch(Lista(stanowisko), k, w, maxKrokow);

    /// <summary>Bot: następny ruch procedury w locie (radar, radio) na danym etapie misji.</summary>
    public static Ruch RuchWLocie(string stanowisko, EtapMisji etap, StanKabiny k, Wsk w) => NastepnyRuch(ListaLotu(stanowisko, etap, w), k, w, 99);

    /// <summary>Bot radia: gotowość nadajnika do meldunku (procedura z etapu kontaktu, też przy wodowaniu awaryjnym).</summary>
    public static Ruch RuchNadajnika(StanKabiny k, Wsk w) => NastepnyRuch(radioKontakt, k, w, 3);

    /// <summary>Do testów: wszystkie elementy kabiny, które listy sprawdzają (muszą istnieć w Kabina).</summary>
    public static IEnumerable<string> Elementy()
    {
        foreach (var l in new[] { mechanik, pilot, radio, radioPatrol, radioKontakt, radioPowrot, radar, radarPatrol, radarPowrot, nawigator, bombardier, pilotAtak, PilotPowrot(1), nasluchWroga, radarObraz, torpeda, celownikPrad })
            foreach (var k in l) foreach (var w in k.W) if (w.Id != null) yield return w.Id;
    }

    /// <summary>Do testów: liczba kroków stanowiska.</summary>
    public static int Ile(string stanowisko) => Lista(stanowisko)?.Length ?? 0;

    /// <summary>Wszystkie kroki rozruchu stanowiska z odhaczeniem (checklista na podkładce, Gra/Checklisty.cs).</summary>
    public static IEnumerable<(string Tekst, bool Zrobione)> Kroki(string stanowisko, StanKabiny k, Wsk w)
    {
        if (Lista(stanowisko) is not Krok[] l) yield break;
        foreach (var x in l) yield return (x.Tekst, x.PierwszyBrak(k, w) == null);
    }
}
