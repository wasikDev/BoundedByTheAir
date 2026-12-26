// Temperatura ciała załogi (od 2026-12-26). Liczy host w ZdrowieHost (Gra/Zimno.cs podaje otoczenie), wynik idzie razem z ranami.
// Ciało dąży do temperatury zależnej od chłodu odczuwalnego: sucho i bez wiatru nic się nie dzieje, mokre ubranie na wietrze zabiera ciepło najszybciej.
// Prawdziwe wychłodzenie w takich warunkach trwa od kilkudziesięciu minut do godzin; tu jest skrócone do kilku–kilkunastu minut, żeby miało znaczenie w locie.
// Wszystkie liczby to założenia gry (C); progi objawów wg ogólnie znanych stopni hipotermii (dreszcze 35–32 °C, utrata przytomności ok. 30 °C).
using System;

namespace Mariner.Sim;

public partial class ZdrowieZalogi
{
    public const double CieploOmdlenia = 31, CieploPrzebudzenia = 32, CieploSmierci = 27;   // °C
    const double Komfort = 18, NaStopien = 0.6;                 // °C odczuwalne bez strat; °C ciała na każdy brakujący stopień
    const double CzasStygniecia = 600, CzasGrzania = 300, CzasGrzaniaKoc = 180, CzasSchniecia = 900;   // s

    public double Cieplo = 37, Mokry;    // °C wewnątrz ciała; 0..1 przemoczenie ubrania
    public bool Koc;

    /// <summary>0..1: jak bardzo zimno osłabia ręce i nogi.</summary>
    public double Zimno => Math.Clamp((35.5 - Cieplo) / 4.5, 0, 1);
    /// <summary>0..1: dreszcze. Najmocniejsze ok. 34 °C, przy głębokim wychłodzeniu ustają.</summary>
    public double Dreszcze => !Sprawny ? 0 : Math.Clamp((36 - Cieplo) / 1.5, 0, 1) * Math.Clamp((Cieplo - 31) / 1.5, 0.15, 1);
    public string OpisCiepla => Cieplo >= 36 ? "" : Cieplo >= 35 ? "zmarznięty" : Cieplo >= 32.5 ? "trzęsie się z zimna" : "wyziębiony, senny";

    /// <summary>Chłód odczuwalny, °C. wiatr w m/s przy ciele; grzany = kombinezon podłączony do gniazda.</summary>
    public double Odczuwalna(double temp, double wiatr, bool grzany)
    {
        if (Koc) wiatr *= 0.4;
        return temp - 0.25 * wiatr - Mokry * (4 + 0.45 * wiatr) + (Koc ? 8 : 0) + (grzany ? 15 : 0) + (Rozgrzany > 0 ? GrzanieOdSrodka : 0);
    }

    /// <summary>Upływ czasu: moczenie = przyrost przemoczenia na sekundę (deszcz, bryzgi przez dziurę), woda = pływa.</summary>
    public void KrokCiepla(double dt, double temp, double wiatr, double moczenie, bool grzany, bool woda)
    {
        if (Zabity) return;
        Rozgrzany = Math.Max(0, Rozgrzany - dt);
        if (woda) { Mokry = 1; Koc = false; }
        else Mokry = Math.Clamp(Mokry + (moczenie * (Koc ? 0.5 : 1) - (moczenie > 0.002 ? 0 : (1 + 0.05 * wiatr + (temp > 22 || grzany ? 0.5 : 0)) / CzasSchniecia)) * dt, 0, 1);
        double cel = Math.Min(37, 37 - NaStopien * (Komfort - (woda ? temp - 12 : Odczuwalna(temp, wiatr, grzany))));
        Cieplo += (cel - Cieplo) * Math.Min(1, dt / (cel < Cieplo ? CzasStygniecia : Koc || Rozgrzany > 0 ? CzasGrzaniaKoc : CzasGrzania));
    }

    /// <summary>Owija się kocem: przy okazji zdejmuje najgorszą wodę.</summary>
    public void WezKoc() { Koc = true; Mokry = Math.Min(Mokry, 0.4); }
}
