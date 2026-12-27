// Kształt liny kotwicznej: luźna leży częściowo na dnie i wznosi się krzywą łańcuchową, napięta jest prosta. Sam wygląd, siły liczy Samolot.
using System;
using System.Collections.Generic;

namespace Mariner.Sim;

public static class LinaKotwicy
{
    /// <summary>n + 1 punktów od przewłoki na dziobie w stronę kotwicy (świat), najwyżej do głębokości „doY” (niżej nic nie widać).</summary>
    public static List<W3> Punkty(W3 dziob, W3 kotwica, double lina, int n, double doY = -3)
    {
        double dx = kotwica.X - dziob.X, dz = kotwica.Z - dziob.Z, D = Math.Sqrt(dx * dx + dz * dz), h = dziob.Y - kotwica.Y;
        double ux = D > 1e-6 ? dx / D : 0, uz = D > 1e-6 ? dz / D : 1;
        var l = new List<W3>(n + 1);
        double koniec = Math.Max(kotwica.Y, Math.Min(doY, dziob.Y - 0.5));
        // a = siła pozioma / ciężar metra liny; x od miejsca, w którym lina odrywa się od dna: y = a (cosh(x/a) − 1)
        double Zasieg(double a) => lina - Math.Sqrt(h * h + 2 * h * a) + a * Math.Acosh(1 + h / a);
        double lo = 1e-3, hi = 1e-3;
        while (hi < 1e5 && Zasieg(hi) < D && h * h + 2 * h * hi < lina * lina) hi *= 2;
        bool prosta = h <= 0.1 || Zasieg(hi) < D && h * h + 2 * h * hi >= lina * lina && Math.Sqrt(h * h + D * D) > lina * 0.985;
        if (!prosta) for (int i = 0; i < 50; i++) { double m = (lo + hi) / 2; if (Zasieg(m) < D) lo = m; else hi = m; }
        double xs = hi * Math.Acosh(1 + h / hi);
        for (int i = 0; i <= n; i++)
        {
            double y = dziob.Y + (koniec - dziob.Y) * i / n, x;
            if (prosta) x = D * (dziob.Y - y) / Math.Max(h, 0.1);
            else x = xs - hi * Math.Acosh(1 + Math.Max(0, y - kotwica.Y) / hi);
            l.Add(new W3(dziob.X + ux * x, y, dziob.Z + uz * x));
        }
        return l;
    }
}
