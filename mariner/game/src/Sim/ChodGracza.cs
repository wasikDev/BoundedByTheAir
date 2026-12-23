// Chód gracza po wnętrzu (2026-12-23, uwaga z testu we czwórkę: „poruszanie jest toporne”): rozpęd i hamowanie zamiast
// stałej prędkości od pierwszej klatki, omijanie narożników mebli i zwężających się burt zamiast stawania na nich,
// lekkie kołysanie głowy w rytm kroków. Bez Godota (test `chod`). Wszystkie liczby (C) dobrane na oko.
using System;

namespace Mariner.Sim;

public class ChodGracza
{
    public const double Predkosc = 1.8;          // m/s, żwawy krok; do 2026-12-23 było 1,4 (z nosa do ogona ponad 15 s)
    public const double PionSchodki = 0.7;       // m/s w pionie na stromych schodkach
    public const double TauRozpedu = 0.09, TauHamowania = 0.06;   // s: 90 % prędkości po ok. 0,2 s, stoi po ok. 0,15 s
    public const double KrokM = 0.7;             // m drogi na krok (tak samo stawia nogi awatar)
    public const double KolysaniePion = 0.012, KolysanieBok = 0.008;   // m, oczy przy pełnej prędkości

    public double VX, VS;                        // m/s, własny chód (bez dryfu od przeciążeń)
    public double Faza;                          // rad, π = jeden krok
    public double Sila;                          // 0…1, ile kołysania
    int bok = 1;                                 // w którą stronę ostatnio ominął przeszkodę (bez drgania między stronami)

    public void Reset() { VX = VS = 0; Sila = 0; }

    /// <summary>Prędkość dochodzi do zadanej (cx, cs), m/s. Zwraca drogę w tej klatce.</summary>
    public (double dx, double ds) Rozped(double dt, double cx, double cs)
    {
        bool hamuje = cx * cx + cs * cs < VX * VX + VS * VS;
        double k = 1 - Math.Exp(-dt / (hamuje ? TauHamowania : TauRozpedu));
        VX += (cx - VX) * k; VS += (cs - VS) * k;
        if (cx == 0 && cs == 0 && VX * VX + VS * VS < 0.0025) VX = VS = 0;
        return (VX * dt, VS * dt);
    }

    static readonly double[] Katy = { 15, 30, 45, 60 };

    /// <summary>Krok z kolizjami. Gdy róg mebla albo skos burty zatrzymuje, próbuje pójść obok (do 60° w bok, wolniej): tylko
    /// w kierunku, w którym cały krok się mieści, więc idąc prosto w ścianę albo w środek mebla stoi się jak dotąd.</summary>
    public (double x, double h, double s) Krok(Wnetrze wn, double x, double h, double s, double dx, double ds)
    {
        var r = wn.Ruch(x, h, s, dx, ds);
        double dl = Math.Sqrt(dx * dx + ds * ds);
        if (dl < 1e-6 || Postep(r) > 0.75) return r;
        foreach (double kat in Katy)
            for (int i = 0; i < 2; i++)
            {
                int b = i == 0 ? bok : -bok;
                double a = b * kat * Jedn.Deg, c = Math.Cos(a), sn = Math.Sin(a);
                double ox = (dx * c - ds * sn) * c, os = (dx * sn + ds * c) * c;
                var q = wn.Ruch(x, h, s, ox, os);
                // cały krok, nie sam jego kawałek wzdłuż ściany
                if (Math.Abs(q.x - x - ox) > 0.1 * dl || Math.Abs(q.s - s - os) > 0.1 * dl) continue;
                if (Postep(q) <= Postep(r) + 0.05) continue;
                bok = b;
                return q;
            }
        return r;

        double Postep((double x, double h, double s) p) => ((p.x - x) * dx + (p.s - s) * ds) / (dl * dl);
    }

    /// <summary>Po ruchu: rytm kroków z przebytej drogi (m). True = stopa uderza o podłogę (dźwięk kroku).</summary>
    public bool Kroki(double dt, double droga)
    {
        double v = dt > 0 ? droga / dt : 0;
        Sila += (Math.Clamp(v / Predkosc, 0, 1) - Sila) * Math.Min(1, dt / 0.15);
        double przed = Math.Floor(Faza / Math.PI);
        Faza += droga * Math.PI / KrokM;
        bool stopa = Math.Floor(Faza / Math.PI) > przed;
        if (Faza > 2000 * Math.PI) Faza -= 2000 * Math.PI;
        return stopa;
    }

    /// <summary>Przesunięcie oczu (w prawo, w górę) w m: najniżej, gdy stopa uderza o podłogę, w bok nad nogę, na której stoi.</summary>
    public (double Prawo, double Gora) Kolysanie() =>
        (KolysanieBok * Sila * Math.Sin(Faza), -KolysaniePion * Sila * Math.Cos(2 * Faza));
}
