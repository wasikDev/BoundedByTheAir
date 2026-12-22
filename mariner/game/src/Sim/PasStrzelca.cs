// Strzelec burtowy stoi przy km przypięty pasem (od 2026-12-22): nie upada i nie odlatuje, ale rzuty samolotu go wychylają,
// a przy braku ciężaru albo dużym g w bok wisi na pasie i nie strzela. Wychylenie przesuwa oczy i zbija celowanie.
// Liczby są założeniem gry (C): sprężyna 4 rad/s z tłumieniem 0,6 (nogi i pas), nogi same trzymają do 0,05 g, luz pasa 0,35 m.
using System;

namespace Mariner.Sim;

public class PasStrzelca
{
    public const double Luz = 0.35, NogiTrzymaja = 0.05, Omega = 4, Tlumienie = 0.6;
    public const double KatNaMetr = 0.25;    // rad błędu celowania na metr wychylenia w bok
    public W3 Wychylenie;                    // m, układ modelu (Y = uniesienie, gdy brak ciężaru)
    W3 v;
    public bool WisiNaPasie { get; private set; }
    double wisi;

    public void Reset() { Wychylenie = v = W3.Zero; WisiNaPasie = false; wisi = 0; }

    /// <summary>g = PostawaZalogi.Odczuwana na wysokości tułowia, m/s².</summary>
    public void Krok(double dt, W3 g)
    {
        double pion = -g.Y / Jedn.G, poz = Math.Sqrt(g.X * g.X + g.Z * g.Z) / Jedn.G;
        double k = poz > 1e-6 ? Math.Max(0, poz - NogiTrzymaja) / poz : 0;
        double gora = pion < PostawaZalogi.MinPion ? (PostawaZalogi.MinPion - pion) * Jedn.G : 0;
        int n = Math.Max(1, (int)Math.Ceiling(dt * 120)); double h = dt / n;
        for (int i = 0; i < n; i++)
        {
            v += (new W3(g.X * k, gora, g.Z * k) - Wychylenie * (Omega * Omega) - v * (2 * Tlumienie * Omega)) * h;
            Wychylenie += v * h;
            if (Wychylenie.Y < 0) { Wychylenie.Y = 0; if (v.Y < 0) v.Y = 0; }
            if (Wychylenie.Dl > Luz)
            {   // pas napięty
                var kier = Wychylenie.Norm(); Wychylenie = kier * Luz;
                double vn = W3.Dot(v, kier); if (vn > 0) v -= kier * vn;
            }
        }
        wisi = pion < PostawaZalogi.MinPion || poz > PostawaZalogi.ProgUpadku * Math.Max(pion, 0.05) ? 0.5 : Math.Max(0, wisi - dt);
        WisiNaPasie = wisi > 0;              // pół sekundy na złapanie rękojeści z powrotem
    }
}
