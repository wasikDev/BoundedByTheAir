// Które części samolotu tną wodę: kadłub i pływaki dla mapy śladu (SladWody.cs). Z pozycji samolotu i fal, więc host i klienci widzą to samo.
// ZGADNIĘTE: wysokość wału wody przy burcie, siła piany i zasięg bryzgu w zależności od prędkości.
using System;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class Gra
{
    int CialaWWodzie(SladWody.Cialo[] c, double v, W3 poz, Kw q, double czas)
    {
        int n = 0;
        W3 Punkt(double x, double y, double z) => poz + q.Obroc(new W3(x, y, z) - sim.SrodekMasyModelu);
        double Glebokosc(double x, double y, double z) { var p = Punkt(x, y, z); return Ocean.Wysokosc(p.X, p.Z, czas) - p.Y; }

        // kadłub: od pierwszej mokrej stacji do rufy; w ślizgu (od ok. 12 m/s) woda odrywa się na redanie i rufa jej nie dotyka
        const double redan = 11.5;
        double zPrzod = -1, pol = 0, zanurz = 0;
        foreach (var st in geo.Kadlub.Stacje)
        {
            if (st.Z > redan) break;
            double g = Glebokosc(0, st.Kil, st.Z);
            if (g < 0.05) continue;
            if (zPrzod < 0) zPrzod = st.Z;
            zanurz = Math.Max(zanurz, g);
            if (st.Polszerokosc.Length > 0) pol = Math.Max(pol, st.Polszerokosc[Math.Clamp((int)Math.Round(g / 0.2), 0, st.Polszerokosc.Length - 1)]);
        }
        if (zPrzod >= 0)
        {
            double zTyl = redan + 5.5 * (1 - Jedn.Smooth(6, 12, v));
            double sila = Jedn.Smooth(0.05, 0.35, zanurz);
            double garb = Jedn.Smooth(6, 12, v) * (1 - 0.65 * Jedn.Smooth(20, 34, v));   // garb oporu: najwyższa fala i najszerszy bryzg
            c[n++] = new SladWody.Cialo
            {
                Przod = Punkt(0, 0, zPrzod), Tyl = Punkt(0, 0, zTyl), Pol = (float)Math.Max(pol, 0.3),
                Fala = (float)(sila * (0.30 * Jedn.Smooth(1, 6, v) + 0.50 * garb)),
                Piana = (float)(sila * (0.45 * Jedn.Smooth(1.5, 5, v) + 0.55 * Jedn.Smooth(5, 12, v))),
                Bryzg = (float)(1.5 * Jedn.Smooth(3, 8, v) + 4.5 * garb),
            };
        }
        for (int s = 0; s < 2; s++)
        {
            if (sim.PlywakUrwany[s] || sim.Urwane[s] || !geo.Plywaki.TryGetValue(s == 0 ? "L" : "R", out var o)) continue;
            double x = (o.Min[0] + o.Max[0]) / 2, z = (o.Min[2] + o.Max[2]) / 2;
            double g = Glebokosc(x, o.Min[1], z);
            if (g < 0.03) continue;
            double sila = Jedn.Smooth(0.03, 0.30, g);
            c[n++] = new SladWody.Cialo
            {
                Przod = Punkt(x, 0, o.Min[2] + 0.4), Tyl = Punkt(x, 0, o.Max[2] - 0.3), Pol = 0.40f,
                Fala = (float)(sila * 0.32 * Jedn.Smooth(1, 8, v)), Piana = (float)(sila * 0.8 * Jedn.Smooth(1.5, 9, v)),
                Bryzg = (float)(1.2 * Jedn.Smooth(6, 14, v)),
            };
        }
        return n;
    }
}
