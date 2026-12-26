// Reszta stanowiska mechanika (dawniej elementy „nieaktywne”): wyłączniki obwodów 28-22 z wybijaniem, rozrzedzanie oleju
// (28-3/5), nagrzewnica dziobowa i wentylacja (zawór 26-1, szyny 28-15 nr 7 i 9), oświetlenie przedziałów (szyna 8,
// pokrętło 37), kuchenka (szyna 12), gniazdo użytkowe (28-18), opróżnianie zbiorników (26-6 DEFUEL, 26-5 DRAIN WING TANK).
// Źródło: AN 01-35ED-1 sekcja I 1f(4)(c) (rozrzedzanie), II (wyłączniki), V-7 (nagrzewnica: benzyna ze zbiornika skrzydła P,
// grzeje pokład lotniczy i kuchnię, odmraża szyby, dmuchawa może pracować sama jako wentylacja; zabezpieczenie przed
// przegrzaniem). Założenia gry (C): wydajność nagrzewnicy, temperatury kabiny, częstość wybijania wyłączników, prądy.
using System;

namespace Mariner.Sim;

public partial class Systemy
{
    // ---- rozrzedzanie oleju ----
    public readonly double[] Rozrzedzenie = new double[2];     // 0..1: udział paliwa w oleju (1 = mocno rozrzedzony)
    readonly double[] olejZaGesty = new double[2];

    // ---- nagrzewnica, wentylacja, kabina ----
    public double TempKabiny = 20;                              // °C, pokład lotniczy
    public bool NagrzewnicaPracuje, Wentylacja, NagrzewnicaWylaczonaTermicznie;
    public double TempNagrzewnicy = 20;                         // °C wymiennika
    double zaplonNagrzewnicy;                                   // s od włączenia (zapalarka ok. 25 s)

    // ---- kuchenka ----
    double kuchenkaCzas, kuchenkaOstatnio = -9999;

    // ---- wyłączniki obwodów ----
    readonly double[] obwWybityO = new double[24];             // Zegar w chwili wybicia (−1 = nie wybity)
    double doWybicia = 900;
    readonly double[] rozrusznikCiagle = new double[2];
    bool obwGotowe;
    readonly Random losObw = new(4128);   // własny generator: nie przesuwa losowań walki i awarii (testy z ziarnem)

    bool Obw(int n) => Kabina.ObwodWl(K, n);
    /// <summary>Zasilanie odbiorników jednej strony (D4 skrzydło lewe, D5 prawe).</summary>
    public bool ObwSkrzydla(int i) => Obw(i == 0 ? 17 : 18);
    public bool ObwPaliwomierzy => Obw(9);

    void ResetMechanikaObwody()
    {
        Array.Clear(Rozrzedzenie); Array.Clear(olejZaGesty); Array.Clear(rozrusznikCiagle);
        TempKabiny = 20; TempNagrzewnicy = 20; NagrzewnicaPracuje = false; NagrzewnicaWylaczonaTermicznie = false; zaplonNagrzewnicy = 0;
        kuchenkaCzas = 0; kuchenkaOstatnio = -9999;
        Array.Fill(obwWybityO, -1); doWybicia = 900 + losObw.NextDouble() * 900; obwGotowe = true;
    }

    /// <summary>Dodatkowy pobór prądu odbiorników z tej części stanowiska, A.</summary>
    double PoborMechanikaDod()
    {
        double a = 0;
        if (Wentylacja) a += 12;
        if (NagrzewnicaPracuje || zaplonNagrzewnicy > 0) a += 8;
        if (K.Wl(Kabina.I("FE_SZYNA_8")) && K.Poz(Kabina.I("FE_POKRETLO_37")) != 3) a += K.Poz(Kabina.I("FE_POKRETLO_37")) == 0 ? 10 : 4;
        if (K.Wl(Kabina.I("FE_SZYNA_12"))) a += 30;
        if (K.Wl(Kabina.I("FE_GNIAZDO"))) a += 15;
        for (int i = 0; i < 2; i++) if (K.Wl(Kabina.I(i == 0 ? "FE_ROZRZ_L" : "FE_ROZRZ_P")) && K.Wl(Kabina.I("FE_SZYNA_5"))) a += 2;
        return a;
    }

    /// <summary>Lepkość oleju: zimny olej daje za wysokie ciśnienie, rozrzedzony — za niskie (mnożnik ciśnienia).</summary>
    double MnoznikCisnieniaOleju(int i)
    {
        double zimny = Math.Clamp((45 - TempOleju[i]) / 45, 0, 1) * 0.45;
        return (1 + zimny) * (1 - 0.45 * Rozrzedzenie[i]);
    }

    /// <summary>Krok instalacji mechanika spoza paliwa i silników (wołany co klatkę z Krok, po elektryce).</summary>
    void InstalacjeMechanika(double dt, Samolot s, bool prad, double tPowC)
    {
        if (!obwGotowe) ResetMechanikaObwody();
        RozrzedzanieOleju(dt, s, prad);
        NagrzewnicaIKabina(dt, s, prad, tPowC);
        Kuchenka(dt, prad);
        WylacznikiObwodow(dt, s);
    }

    void RozrzedzanieOleju(double dt, Samolot s, bool prad)
    {
        bool zas = prad && K.Wl(Kabina.I("FE_SZYNA_5"));
        for (int i = 0; i < 2; i++)
        {
            string S = i == 0 ? "L" : "P";
            // zawór elektromagnetyczny wpuszcza paliwo z przewodu pod ciśnieniem (pompa w skrzydle albo silnikowa) do oleju
            if (zas && K.Wl(Kabina.I($"FE_ROZRZ_{S}")) && CisnPaliwa[i] > 6 && ZbiornikGal[i] > 0.5)
            {
                double ile = dt / 90;   // ok. 1,5 min trzymania = olej mocno rozrzedzony (C)
                Rozrzedzenie[i] = Math.Min(1, Rozrzedzenie[i] + ile);
                ZbiornikGal[i] = Math.Max(0, ZbiornikGal[i] - 0.15 * dt);   // ok. 9 gal/min do 75-galonowego zbiornika oleju
            }
            // paliwo odparowuje z gorącego oleju (powyżej ok. 50°C), po ok. 15–30 min pracy olej wraca do normy
            if (TempOleju[i] > 50 && Dziala[i]) Rozrzedzenie[i] = Math.Max(0, Rozrzedzenie[i] - dt / 1200 * (TempOleju[i] - 45) / 25);
            if (Rozrzedzenie[i] > 0.5 && Dziala[i])
                Melduj($"rozrz{i}", $"Mechanik: olej {(i == 0 ? "lewego" : "prawego")} mocno rozrzedzony paliwem — ciśnienie oleju {CisnOleju[i]:F0} psi. Nie dawać dużej mocy, aż się rozgrzeje.", 90);
            // zimny, gęsty olej: ciśnienie za wysokie i skacze (AN V: wtedy rozrzedzać krótkimi impulsami)
            if (Dziala[i] && CisnOleju[i] > 100) { olejZaGesty[i] += dt; if (olejZaGesty[i] > 5) Melduj($"gesty{i}", $"Mechanik: {(i == 0 ? "lewy" : "prawy")} — ciśnienie oleju {CisnOleju[i]:F0} psi, olej za gęsty. Rozgrzać na 1000–1200 obr/min albo krótko rozrzedzić (28-{(i == 0 ? 3 : 5)}).", 120); }
            else olejZaGesty[i] = 0;
            if (Dziala[i] && CisnOleju[i] > 110 && s.Silniki[i].ObrotySilnika > 1800) Zuzycie[i] += dt * 0.0005;   // za gęsty olej przy dużych obrotach (C)
        }
    }

    void NagrzewnicaIKabina(double dt, Samolot s, bool prad, double tPowC)
    {
        bool szynaGrz = prad && K.Wl(Kabina.I("FE_SZYNA_7"));
        Wentylacja = prad && K.Wl(Kabina.I("FE_SZYNA_9"));
        bool paliwo = K.Wl(Kabina.I("FE_PAL_GRZ")) && ZbiornikGal[1] > 0.5;   // benzyna ze zbiornika skrzydła prawego (AN V-7)
        if (!szynaGrz) { NagrzewnicaWylaczonaTermicznie = false; zaplonNagrzewnicy = 0; }   // reset zabezpieczenia: wyłączyć i włączyć
        bool chce = szynaGrz && paliwo && !NagrzewnicaWylaczonaTermicznie;
        if (chce && !NagrzewnicaPracuje)
        {
            zaplonNagrzewnicy += dt;
            if (zaplonNagrzewnicy > 25) { NagrzewnicaPracuje = true; zaplonNagrzewnicy = 0; Meldunki.Add("Mechanik: nagrzewnica dziobowa się zapaliła."); }
        }
        if (!chce) { if (NagrzewnicaPracuje && szynaGrz && !paliwo) Meldunki.Add("Mechanik: nagrzewnica zgasła — brak paliwa (zawór 26-1 / zbiornik skrzydła P)."); NagrzewnicaPracuje = false; zaplonNagrzewnicy = 0; }
        if (NagrzewnicaPracuje) ZbiornikGal[1] = Math.Max(0, ZbiornikGal[1] - 1.5 / 3600 * dt);   // ok. 1,5 gal/h (C)
        // wymiennik: bez dmuchawy (wentylatory, szyna 9) ciepło nie ma ujścia — po ok. minucie zadziała wyłącznik termiczny
        double celGrz = NagrzewnicaPracuje ? (Wentylacja ? 120 : 320) : TempKabiny;
        TempNagrzewnicy = Jedn.Ku(TempNagrzewnicy, celGrz, dt * (NagrzewnicaPracuje ? 4 : 1.5));
        if (NagrzewnicaPracuje && TempNagrzewnicy > 230)
        {
            NagrzewnicaPracuje = false; NagrzewnicaWylaczonaTermicznie = true;
            if (LosowePozary && losObw.NextDouble() < 0.08) { ZapalKadlub(1); Meldunki.Add("Mechanik: nagrzewnica przegrzana — POŻAR przy stanowisku radia! Gaśnica!"); }
            else Meldunki.Add("Mechanik: nagrzewnica przegrzana, wyłącznik termiczny ją zgasił. Najpierw wentylatory (szyna 9), potem szyna 7 OFF i ON.");
        }
        // kabina: słońce i sprzęt grzeją (+7°C bez wentylacji, +3°C z wentylacją), nagrzewnica do +28°C, otwarte włazy wychładzają (C)
        double cel = tPowC + (Wentylacja ? 3 : 7) + (NagrzewnicaPracuje ? (Wentylacja ? 28 : 10) : 0);
        TempKabiny = Jedn.Ku(TempKabiny, cel, Math.Abs(cel - TempKabiny) * dt / 300);
        bool kombinezony = prad && K.Wl(Kabina.I("FE_GNIAZDO"));
        if (TempKabiny < 5 && CzasLotu > 0 && !kombinezony)
            Melduj("zimno", $"Załoga: w kabinie {TempKabiny:F0}°C — marzniemy. Nagrzewnica (zawór 26-1, szyny 7 i 9) albo gniazdo 28-18 dla kombinezonów grzewczych.", 300);
        if (TempKabiny > 33 && !Wentylacja)
            Melduj("upal", $"Załoga: w kabinie {TempKabiny:F0}°C, duszno — wentylatory (szyna 9).", 300);
        // nagrzewnica odmraża szyby (AN V-7): szron z chmury schodzi szybciej
        if (NagrzewnicaPracuje && Wentylacja && ChmuraCzas > 0 && tPowC < 1) Melduj("szronNagrz", "Mechanik: nawiew z nagrzewnicy na szyby — szron schodzi.", 600);
    }

    /// <summary>Kiedy (Zegar) ostatnio zaparzono kawę.</summary>
    public double KawaCzas => kuchenkaOstatnio;

    void Kuchenka(double dt, bool prad)
    {
        if (prad && K.Wl(Kabina.I("FE_SZYNA_12")))
        {
            kuchenkaCzas += dt;
            if (kuchenkaCzas > 480 && Zegar - kuchenkaOstatnio > 2400)
            {
                kuchenkaOstatnio = Zegar; kuchenkaCzas = 0;
                Meldunki.Add("Kuchnia: kawa i gorący posiłek gotowe — kto może, niech zejdzie do kuchni.");
            }
        }
        else kuchenkaCzas = Math.Max(0, kuchenkaCzas - dt * 0.5);
    }

    void WylacznikiObwodow(double dt, Samolot s)
    {
        // rozrusznik trzymany ponad 40 s bez przerwy przegrzewa przekaźnik — wybija G3 (C)
        for (int i = 0; i < 2; i++)
        {
            bool krec = s.Silniki[i].MomentRozrusznika > 0;
            rozrusznikCiagle[i] = krec ? rozrusznikCiagle[i] + dt : Math.Max(0, rozrusznikCiagle[i] - dt * 0.5);
            if (rozrusznikCiagle[i] > 40) { Wybij(2, "rozrusznik kręcił za długo"); rozrusznikCiagle[i] = 0; }
        }
        // losowe wybicie (zwarcie, przeciążenie) w locie raz na ok. 15–30 min, tylko obwód, który jest włączony
        if (LosoweAwarie && CzasLotu > 0 && !s.NaWodzie)
        {
            doWybicia -= dt;
            if (doWybicia <= 0)
            {
                doWybicia = 900 + losObw.NextDouble() * 900;
                int[] kandydaci = { 0, 1, 4, 5, 6, 7, 8, 9, 10, 11, 13, 14, 15, 17, 18, 19, 20 };
                int n = kandydaci[losObw.Next(kandydaci.Length)];
                if (Obw(n)) Wybij(n, "zwarcie albo przeciążenie");
            }
        }
        for (int n = 0; n < 24; n++)
        {
            if (obwWybityO[n] < 0) continue;
            double odWybicia = Zegar - obwWybityO[n];
            // za wcześnie wciśnięty (bimetal jeszcze gorący, ok. 20 s) wyskakuje znowu
            if (Obw(n) && odWybicia < 20) { K.Ustaw(Kabina.I(Kabina.IdObwodu(n)), 0); Melduj($"obwz{n}", $"Bezpiecznik {Kabina.IdObwodu(n)[7..]} znów wyskoczył — odczekać, aż ostygnie (ok. 20 s).", 8); continue; }
            if (Obw(n)) { obwWybityO[n] = -1; Meldunki.Add($"Mechanik: bezpiecznik {Kabina.IdObwodu(n)[7..]} ({Kabina.Obwody[n].Nazwa}) wciśnięty, trzyma."); continue; }
            // mechanik komputerowy wciska wybity bezpiecznik po ok. 25 s
            if (MechanikAI && odWybicia > 25) K.Ustaw(Kabina.I(Kabina.IdObwodu(n)), 1);
        }
    }

    /// <summary>Ostatnio wybity bezpiecznik do pokazania: numer obwodu + 1, wyżej licznik wybić (·32).</summary>
    public int WybityNr;

    void Wybij(int n, string przyczyna)
    {
        int id = Kabina.I(Kabina.IdObwodu(n));
        if (!K.Wl(id) && K.W[id] < 0.5f) return;
        K.Ustaw(id, 0);
        obwWybityO[n] = Zegar;
        WybityNr = n + 1 + 32 * ((WybityNr / 32 + 1) % 64);
        Meldunki.Add($"Mechanik: wybiło bezpiecznik {Kabina.IdObwodu(n)[7..]} na tablicy 28-22 ({Kabina.Obwody[n].Nazwa}) — {przyczyna}.{(MechanikAI ? " Za chwilę wcisnę." : " Odczekać ok. 20 s i wcisnąć.")}");
    }

    /// <summary>Opróżnianie zbiorników pompami przetłaczającymi: 26-6 DEFUEL HULL TANKS (za burtę), 26-5 DRAIN WING TANK (skrzydło → kadłub).</summary>
    void OproznianieZbiornikow(double dt, bool zasPrzetl, int zKadl, bool[] sprawna)
    {
        if (!zasPrzetl) return;
        if (Pz("FE_PAL_KRZYZ") == 2 && zKadl >= 0 && ZbiornikGal[zKadl] > 0)
        {
            int pompy = (sprawna[0] ? 1 : 0) + (sprawna[1] ? 1 : 0);
            ZbiornikGal[zKadl] = Math.Max(0, ZbiornikGal[zKadl] - pompy * 20.0 / 60 * dt);
            Melduj("defuel", $"Mechanik: zrzucam paliwo ze zbiornika {NazwyZbiornikow[zKadl]} za burtę ({pompy * 20} gal/min, zostało {ZbiornikGal[zKadl]:F0} gal).", 30);
        }
        for (int i = 0; i < 2; i++)
        {
            if (Pz(i == 0 ? "FE_PAL_SIL_L" : "FE_PAL_SIL_P") != 4 || !sprawna[i] || zKadl < 0) continue;
            double gal = Math.Min(20.0 / 60 * dt, Math.Min(ZbiornikGal[i], PojemnoscGal[zKadl] - ZbiornikGal[zKadl]));
            if (gal <= 0) continue;
            ZbiornikGal[i] -= gal; ZbiornikGal[zKadl] += gal;
            Melduj($"drain{i}", $"Mechanik: przepompowuję skrzydło {(i == 0 ? "lewe" : "prawe")} do zbiornika {NazwyZbiornikow[zKadl]} — silnik nie ma teraz paliwa!", 30);
        }
    }
}
