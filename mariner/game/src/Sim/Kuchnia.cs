// Działająca kuchnia (od 2026-12-26): kuchenka elektryczna z dwoma palnikami, imbryk z kawą, garnek z gulaszem z puszek i czekolada z racji.
// Prąd: MAIN BUS 4 u mechanika. Liczy host (Systemy), stan idzie telemetrią (Tel.Ku…); kto co niesie, prowadzi Gra/KuchniaGra.cs.
// Źródła: przekrój prasowy PBM i SAD s. 85 (kuchenka z dwoma palnikami i piekarnikiem przy grodzi, stół, półki). Smak życia, nie rysunek:
// wszystkie czasy, moce, liczba porcji i skutki to założenia gry (C). Czajnik gotuje się naprawdę ok. 10 min, tu ok. 4 min.
using System;

namespace Mariner.Sim;

public enum StanGarnka { Pusty, Grzeje, Gotowe, Przypalone }

public class Garnek
{
    public readonly string Nazwa; public readonly int Pelny;
    readonly double prog, czasGotowania;
    public StanGarnka Stan; public double Temp = 20, Postep, Przypalanie; public int Porcje;

    public Garnek(string nazwa, int pelny, double prog, double czas) { Nazwa = nazwa; Pelny = pelny; this.prog = prog; czasGotowania = czas; }

    /// <summary>Świeża woda z kawą albo zawartość puszek: zimna, do ugotowania.</summary>
    public void Nastaw(double temp) { Stan = StanGarnka.Grzeje; Temp = temp; Postep = Przypalanie = 0; Porcje = Pelny; }
    public void Oproznij() { Stan = StanGarnka.Pusty; Postep = Przypalanie = 0; Porcje = 0; }

    /// <summary>Krok; zar 0..1 = jak gorący jest palnik. True = właśnie doszło albo właśnie się przypaliło.</summary>
    public bool Krok(double dt, double zar, double otoczenie)
    {
        double pelnia = Stan == StanGarnka.Pusty ? 0.3 : 0.35 + 0.65 * Porcje / Pelny;       // mniej w środku = szybciej się grzeje i stygnie
        Temp = Math.Min(Stan == StanGarnka.Pusty ? 160 : 100, Temp + (Kuchnia.GrzanieMax * zar - Kuchnia.Stygniecie * (Temp - otoczenie)) / pelnia * dt);
        if (Stan == StanGarnka.Grzeje)
        {
            if (Temp >= prog) Postep = Math.Min(1, Postep + dt / czasGotowania);
            if (Postep >= 1) { Stan = StanGarnka.Gotowe; return true; }
        }
        else if (Stan == StanGarnka.Gotowe && Temp > 97)
        {
            Przypalanie += dt * zar;
            if (Przypalanie >= Kuchnia.CzasPrzypalenia) { Stan = StanGarnka.Przypalone; return true; }
        }
        return false;
    }
}

public class Kuchnia
{
    public const int Imbryk = 0, GarnekGulaszu = 1;
    public const double GrzanieMax = 0.62, Stygniecie = 0.0022;          // °C/s przy pełnym żarze; 1/s
    public const double CzasPrzypalenia = 240, CzasRozgrzania = 20;      // s przy pełnym żarze; s bezwładności palnika
    public const double Goraca = 55, PrzerwaMeldunku = 2400;             // °C: od tylu naprawdę rozgrzewa; s
    public const double RozlewaPowyzej = 2.4, RozlewaPonizej = 0.05;     // g pionowe, przy których garnki lecą po kuchence
    public const int PelneRacje = 12;
    static readonly double[] Moc = { 0, 0.25, 0.6, 1 };                  // OFF, LOW (trzyma ciepło), MEDIUM (gotuje), HIGH
    public const double AmperyPalnika = 22;

    public readonly double[] Zar = new double[2];
    double nzGladkie = 1;      // pojedyncze szarpnięcie niczego nie wylewa, musi potrwać ok. 0,2 s
    public readonly Garnek[] Naczynia = { new("kawa", 10, 92, 60), new("gulasz", 8, 84, 75) };
    public int Racje = PelneRacje;

    /// <summary>Nowy lot: czyste, puste naczynia i pełna półka.</summary>
    public void Reset() { Zar[0] = Zar[1] = 0; nzGladkie = 1; Racje = PelneRacje; foreach (var g in Naczynia) { g.Oproznij(); g.Temp = 20; } }

    public static double Pobor(int poz) => AmperyPalnika * Moc[Math.Clamp(poz, 0, 3)];

    /// <summary>Krok hosta; poz = pokrętła palników, nz = przeciążenie. Meldunki przez podaną funkcję.</summary>
    public void Krok(double dt, bool prad, ReadOnlySpan<int> poz, double tempKabiny, double nz, Action<string> melduj)
    {
        nzGladkie += (nz - nzGladkie) * Math.Min(1, dt / 0.2);
        for (int i = 0; i < 2; i++)
        {
            double cel = prad ? Moc[Math.Clamp(poz[i], 0, 3)] : 0;
            Zar[i] += (cel - Zar[i]) * Math.Min(1, dt / (cel > Zar[i] ? CzasRozgrzania : 3 * CzasRozgrzania));
            var g = Naczynia[i];
            if (g.Krok(dt, Zar[i], tempKabiny))
                melduj(g.Stan == StanGarnka.Gotowe
                    ? i == Imbryk ? "Kuchnia: kawa gotowa. Kto może, niech zejdzie do kuchni." : "Kuchnia: gorący gulasz gotowy. Kto może, niech zejdzie do kuchni."
                    : i == Imbryk ? "Z kuchni śmierdzi spaloną kawą, ktoś zapomniał o palniku." : "Z kuchni śmierdzi spalenizną, gulasz przywarł do garnka.");
            if (g.Porcje > 0 && (nzGladkie > RozlewaPowyzej || nzGladkie < RozlewaPonizej))
            {
                g.Oproznij();
                melduj(i == Imbryk ? "Imbryk poleciał po kuchence, kawa rozlana." : "Garnek poleciał po kuchence, gulasz na podłodze.");
            }
        }
    }

    /// <summary>Bierze porcję z naczynia; false = nie ma czego.</summary>
    public bool Nalej(int i)
    {
        var g = Naczynia[i];
        if (g.Stan != StanGarnka.Gotowe || g.Porcje <= 0) return false;
        if (--g.Porcje == 0) g.Oproznij();
        return true;
    }

    // ---- telemetria ----
    public static float Spakuj(Garnek g) => (int)g.Stan + 4 * g.Porcje;
    public static (StanGarnka Stan, int Porcje) Rozpakuj(float v) => ((StanGarnka)((int)v & 3), (int)v >> 2);

    /// <summary>Opis naczynia do dymka nad kursorem.</summary>
    public static string Opis(int i, float spakowane, double temp)
    {
        var (s, p) = Rozpakuj(spakowane);
        string t = temp >= 97 ? "wrze" : temp >= Goraca ? "gorące" : temp >= 35 ? "letnie" : "zimne";
        return s switch
        {
            StanGarnka.Pusty => i == Imbryk ? "pusty — kliknij: woda i kawa" : "pusty — kliknij: otwórz puszki",
            StanGarnka.Grzeje => temp >= 35 ? $"{(i == Imbryk ? "parzy się" : "gotuje się")}, {temp:F0}°C" : "zimne — włącz palnik",
            StanGarnka.Gotowe => $"{t}, porcji {p} — kliknij: {(i == Imbryk ? "nalej" : "nałóż")}",
            _ => "przypalone — kliknij: wylej i umyj",
        };
    }
}
