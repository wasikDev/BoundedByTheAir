// Ograniczenia czasowe silników: moc startowa, zimny olej, gorące głowice i zmiana biegu sprężarki. Przekroczenie dolicza Zuzycie (przy 1 silnik się zaciera).
// Z instrukcji PBM-3D (AN 01-35EE-1, s. 46 i 55): moc startowa 49 inHg/2800 obr/min najwyżej 5 min, potem bojowa 40,5/2600 najwyżej 5 min,
//   bez limitu dopiero ciągła 38,5/2400 (w HIGH 41,5 i 39,5 inHg); olej 30 °C przed wejściem na obroty.
//   Głowice 218 °C bez limitu, do 235 °C godzina, przy mocy startowej do 248 °C (s. 49 i 55).
// Nadal z AN 01-35ED-1 (PBM-5, silniki R-2800):
//   bieg sprężarki najwyżej raz na 5 min w locie, sprzęgła muszą ostygnąć (s. 23). Podręcznik B-25 (R-2600-13) też każe zmieniać bieg przy 1700 obr/min.
// Tempo zużycia po przekroczeniu, zapas 1 inHg (50 KM) nad progiem i odliczanie wstecz są dobrane do gry (C).
using System;

namespace Mariner.Sim;

public partial class Systemy
{
    const double ZapasMp = 1, ZapasKm = 50;                         // (C)
    public const double LimitMocyStartowej = 5 * 60, LimitGoracych = 60 * 60, OdstepSprezarki = 5 * 60;   // s
    const double ZatarcieMocStartowa = 5 * 60, ZatarcieMocBojowa = 10 * 60, ZatarcieGorace = 10 * 60, ZatarcieZimnyOlej = 4 * 60;   // s od limitu do zatarcia (C)
    const double KaraSprezarki = 0.08;                              // zużycie za jedną zbyt wczesną zmianę biegu (C)

    /// <summary>0 moc ciągła, 1 bojowa (ponad 38,5 inHg albo 1600 KM), 2 startowa (ponad 40,5 inHg); w HIGH progi o 1 inHg wyższe.</summary>
    public static int StopienMocy(Silnik sil)
    {
        double hi = sil.BiegWysoki ? 1 : 0;
        return sil.Mp > Silnik.MpWojenna + hi + ZapasMp ? 2 : sil.Mp > Silnik.MpCiagla + hi + ZapasMp || sil.MocW / Jedn.Hp > 1600 + ZapasKm ? 1 : 0;
    }

    /// <summary>Ile sekund silnik pracuje na mocy bojowej (liczniki startowej i bojowej cofają się dopiero na mocy ciągłej).</summary>
    public readonly double[] CzasMocyBojowej = new double[2];
    /// <summary>Ile sekund silnik pracuje na mocy startowej i z głowicami powyżej 218 °C; poniżej progu licznik cofa się w tym samym tempie.</summary>
    public readonly double[] CzasMocyStartowej = new double[2], CzasGoracych = new double[2];
    readonly double[] odZmianySprezarki = { 1e6, 1e6 };
    readonly bool[] biegPoprz = new bool[2];
    readonly int[] progZuzycia = new int[2];

    void LimityOdNowa(Samolot s)
    {
        for (int i = 0; i < 2; i++)
        {
            CzasMocyStartowej[i] = CzasMocyBojowej[i] = CzasGoracych[i] = 0; odZmianySprezarki[i] = 1e6; progZuzycia[i] = 0;
            biegPoprz[i] = Pz(i == 0 ? "FE_SPR_L" : "FE_SPR_P") == 1;
        }
    }

    void LimitySilnika(int i, double dt, Samolot s)
    {
        var sil = s.Silniki[i];
        string ktory = i == 0 ? "lewy" : "prawy", ktorego = i == 0 ? "lewego" : "prawego";
        double Licz(double t, bool ponad) => ponad ? t + dt : Math.Max(0, t - dt);

        // moc startowa, potem bojowa: po 5 minut, minutę wcześniej mechanik uprzedza
        int stopien = Dziala[i] ? StopienMocy(sil) : 0;
        bool start = stopien == 2, bojowa = stopien == 1;
        if (!bojowa) CzasMocyStartowej[i] = Licz(CzasMocyStartowej[i], start);
        if (!start) CzasMocyBojowej[i] = Licz(CzasMocyBojowej[i], bojowa);
        if (start && CzasMocyStartowej[i] > LimitMocyStartowej)
        {
            Zuzycie[i] += dt / ZatarcieMocStartowa;
            Melduj($"start{i}", $"Mechanik: {ktory} za długo na mocy startowej, zużywa się! Zejdź na 2400 obrotów i 38 cali.", 60);
        }
        else if (start && CzasMocyStartowej[i] > LimitMocyStartowej - 60)
            Melduj($"start4{i}", $"Mechanik: {ktory} od czterech minut na mocy startowej, za minutę koniec limitu.", 120);
        if (bojowa && CzasMocyBojowej[i] > LimitMocyStartowej)
        {
            Zuzycie[i] += dt / ZatarcieMocBojowa;
            Melduj($"boj{i}", $"Mechanik: {ktory} za długo na mocy bojowej, zużywa się! Zejdź na 2400 obrotów i 38 cali.", 60);
        }
        else if (bojowa && CzasMocyBojowej[i] > LimitMocyStartowej - 60)
            Melduj($"boj4{i}", $"Mechanik: {ktory} od czterech minut na mocy bojowej, za minutę koniec limitu. Zejdź na 2400 obrotów i 38 cali.", 120);

        // głowice między 218 a 235 °C: godzina; wyżej zużycie liczy CieploSilnika
        bool gorace = Dziala[i] && TempGlowic[i] > Granice.GlowiceUwaga;
        CzasGoracych[i] = Licz(CzasGoracych[i], gorace);
        if (gorace && CzasGoracych[i] > LimitGoracych)
        {
            Zuzycie[i] += dt / ZatarcieGorace;
            Melduj($"gor{i}", $"Mechanik: głowice {ktorego} ponad godzinę powyżej {Granice.GlowiceUwaga:F0}°C, silnik się zużywa! Więcej chłodzenia albo mniej mocy.", 120);
        }

        // zimny olej: na wolnych obrotach i małym gazie wolno, pod obciążeniem brakuje smarowania
        double obc = Math.Clamp((sil.ObrotySilnika - 1300) / 1000, 0, 1) * Math.Clamp(sil.MocW / Jedn.Hp / Silnik.MocStartowaHp * 2, 0, 1);
        if (Dziala[i] && TempOleju[i] < Granice.OlejTempZimny && obc > 0.1)
        {
            Zuzycie[i] += dt / ZatarcieZimnyOlej * obc * (Granice.OlejTempZimny - TempOleju[i]) / Granice.OlejTempZimny;
            Melduj($"zimny{i}", $"Mechanik: olej {ktorego} ma dopiero {TempOleju[i]:F0}°C, za wcześnie na gaz! Trzymaj do 1300 obr/min, aż będzie {Granice.OlejTempZimny:F0}.", 30);
        }

        // sprężarka: próba na wodzie i zejście na LOW poniżej 11 500 ft (konieczne) nie szkodzą
        odZmianySprezarki[i] += dt;
        if (sil.BiegWysoki != biegPoprz[i])
        {
            biegPoprz[i] = sil.BiegWysoki;
            bool konieczna = !sil.BiegWysoki && s.Poz.Y < 11500 * Jedn.Ft;
            if (Dziala[i] && !s.NaWodzie && !konieczna && odZmianySprezarki[i] < OdstepSprezarki)
            {
                Zuzycie[i] += KaraSprezarki;
                Melduj($"spr{i}", $"Mechanik: sprzęgła sprężarki {ktorego} nie ostygły! Bieg zmieniać najwyżej raz na 5 minut.", 5);
            }
            odZmianySprezarki[i] = 0;
        }

        // zużycie nie cofa się w locie, więc załoga musi o nim wiedzieć, zanim silnik stanie
        int prog = Zuzycie[i] >= 0.75 ? 3 : Zuzycie[i] >= 0.5 ? 2 : Zuzycie[i] >= 0.25 ? 1 : 0;
        if (prog > progZuzycia[i] && Dziala[i] && Zuzycie[i] < 1)
            Meldunki.Add($"Mechanik: {ktory} zużyty w {prog * 25} procentach, traci moc.{(prog == 3 ? " Oszczędzaj go, bo się zatrze!" : "")}");
        progZuzycia[i] = Math.Max(progZuzycia[i], prog);
    }
}
