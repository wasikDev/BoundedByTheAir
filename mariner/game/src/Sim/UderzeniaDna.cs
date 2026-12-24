// Uderzenia dna o fale na rozbiegu i przy wodowaniu, wykrywane z telemetrii (siła właściwa w osi pionowej samolotu), więc host
// i klienci dostają je w tej samej chwili bez dodatkowego ruchu w sieci. Z jednego zdarzenia biorą się huk, wstrząs kabiny,
// bryzg spod dziobu i woda na szybie: wcześniej każdy z tych efektów żył osobnym szumem, niezwiązanym z tym, co robi samolot.
// Bez Godota (test: odczucie). Progi dobrane do przebiegów rozbiegu (test przebieg), nie z pomiarów PBM.
using System;

namespace Mariner.Sim;

public class UderzeniaDna
{
    /// <summary>Siła uderzenia z tej klatki (0 = brak), 1 = ok. 1 g ponad spokojną jazdę.</summary>
    public double Nowe;
    /// <summary>0..1,5: wstrząs po ostatnich uderzeniach, gaśnie w ok. 0,3 s.</summary>
    public double Wstrzas;
    /// <summary>s od oderwania (0 na wodzie); długie = przyziemienie, a nie kolejny skok po falach.</summary>
    public double WPowietrzu;
    /// <summary>s od początku wstrząsu, do drgań własnych kadłuba.</summary>
    public double OdUderzenia = 99;

    public const double Prog = 0.16, MinKt = 12, Zanik = 0.30;   // g ponad średnią; kt; s
    double wolna = Jedn.G, szybka = Jedn.G, szczyt, trwa; bool w, uzbrojony = true;

    public void Reset() { wolna = szybka = Jedn.G; szczyt = trwa = Nowe = Wstrzas = WPowietrzu = 0; w = false; uzbrojony = true; OdUderzenia = 99; }

    public void Krok(double dt, double silaY, bool naWodzie, double poWodzieKt)
    {
        Nowe = 0;
        if (dt <= 0) return;
        if (dt > 0.25) { Reset(); return; }
        OdUderzenia += dt;
        Wstrzas *= Math.Exp(-dt / Zanik);
        wolna += (silaY - wolna) * (1 - Math.Exp(-dt / 0.45));
        szybka += (silaY - szybka) * (1 - Math.Exp(-dt / 0.02));
        double x = (szybka - wolna) / Jedn.G;
        WPowietrzu = naWodzie ? 0 : WPowietrzu + dt;
        if (!w)
        {
            if (x < Prog * 0.5) uzbrojony = true;
            if (uzbrojony && x > Prog && naWodzie && poWodzieKt > MinKt) { w = true; uzbrojony = false; szczyt = x; trwa = 0; }
            if (!w) return;
        }
        // siła znana jest dopiero na szczycie: zdarzenie najpóźniej 50 ms po przekroczeniu progu, huk nie spóźnia się za wstrząsem
        trwa += dt; szczyt = Math.Max(szczyt, x);
        if (x > 0.92 * szczyt && trwa < 0.05) return;
        w = false;
        Nowe = Math.Clamp(szczyt, 0, 1.5);
        Wstrzas = Math.Min(1.5, Math.Max(Wstrzas, Nowe)); OdUderzenia = 0;
    }
}

/// <summary>Dziób wbija się w falę: chwila, w której woda najszybciej podnosi się na dziobie. Wolno (postój, kołowanie) daje klaśnięcie
/// o obło, szybciej chlust na szyby. Liczone z położenia i fal, więc każdy gracz ma je z migawki. Progi zgadnięte.</summary>
public class NurekDziobu
{
    /// <summary>Szybkość wbijania z tej klatki, m/s (0 = nic się nie stało).</summary>
    public double Nowe;
    public const double Stacja = 2.25, Prog = 0.45, Uzbrojenie = 0.15;   // m od nosa; m/s
    double poprz, v, szczyt; bool ma, w, uzbrojony = true;

    public void Reset() { ma = w = false; uzbrojony = true; v = szczyt = Nowe = 0; }

    /// <summary>glebokosc: stępka dziobu pod wodą, m (ujemna = nad wodą).</summary>
    public void Krok(double dt, double glebokosc)
    {
        Nowe = 0;
        if (dt <= 0) return;
        if (!ma || dt > 0.25 || Math.Abs(glebokosc - poprz) > 2) { Reset(); poprz = glebokosc; ma = true; return; }
        v += ((glebokosc - poprz) / dt - v) * (1 - Math.Exp(-dt / 0.05)); poprz = glebokosc;
        if (glebokosc <= 0) { w = false; if (v < Uzbrojenie) uzbrojony = true; return; }   // dziób w powietrzu: jeszcze nic nie chlapie
        if (v < Uzbrojenie) uzbrojony = true;
        if (!w && uzbrojony && v > Prog) { w = true; uzbrojony = false; szczyt = v; }
        if (!w) return;
        if (v >= szczyt) { szczyt = v; return; }
        w = false; Nowe = szczyt;
    }
}
