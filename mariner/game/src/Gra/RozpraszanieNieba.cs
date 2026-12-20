// Te same wzory rozpraszania co shadery/niebo.gdshader (Rayleigh + Mie, pojedyncze rozpraszanie, cień Ziemi), liczone
// na procesorze kilka razy na sekundę: kolor mgły (horyzont uśredniony po kierunkach), światło nieba dla chmur i kabiny,
// kolor i siła słońca po przejściu przez atmosferę (o zachodzie pomarańczowe i słabe). Dzięki temu mgła, chmury
// i niebo mają ten sam kolor, a nie trzy osobno dobierane tabele.
using System;
using Godot;

namespace Mariner.Gra;

public static class RozpraszanieNieba
{
    const double RZ = 6371e3, RA = 6471e3, HR = 8000, HM = 1200, GM = 0.76;
    static readonly Vector3 BR = new(5.8e-6f, 13.5e-6f, 33.1e-6f), BO = new(1.3e-6f, 3.76e-6f, 0.17e-6f);
    /// <summary>Współczynnik Mie przy wodzie (wilgotne, słone powietrze — więcej niż w standardowej atmosferze 21e-6).</summary>
    public static double Mie = 2.0e-5;
    public static double Sila = 24;

    static (double a, double b) Kula(Vector3 o, Vector3 d, double r)
    {
        double b = o.Dot(d), c = o.Dot(o) - r * r, del = b * b - c;
        if (del < 0) return (1e9, -1e9);
        del = Math.Sqrt(del);
        return (-b - del, -b + del);
    }

    static Vector3 Exp(Vector3 v) => new((float)Math.Exp(v.X), (float)Math.Exp(v.Y), (float)Math.Exp(v.Z));

    /// <summary>Radiancja nieba w kierunku d (bez tarczy słońca, bez nocy), s = kierunek ku słońcu, h = wysokość kamery [m].</summary>
    public static Vector3 Niebo(Vector3 d, Vector3 s, double h)
    {
        var o = new Vector3(0, (float)(RZ + h), 0);
        double tmax = Kula(o, d, RA).b;
        var g = Kula(o, d, RZ);
        if (g.a > 0 && g.a < 1e8) tmax = Math.Min(tmax, g.a);
        double mu = d.Dot(s);
        double pR = 3.0 / (16 * Math.PI) * (1 + mu * mu);
        double pM = 3.0 / (8 * Math.PI) * ((1 - GM * GM) * (1 + mu * mu)) / ((2 + GM * GM) * Math.Pow(1 + GM * GM - 2 * GM * mu, 1.5));
        Vector3 sR = Vector3.Zero, sM = Vector3.Zero;
        double odR = 0, odM = 0, t0 = 0;
        const int N = 12;
        for (int i = 0; i < N; i++)
        {
            double u1 = (i + 1.0) / N, t1 = tmax * u1 * u1, ds = t1 - t0;
            var p = o + d * (float)(t0 + ds * 0.5);
            t0 = t1;
            double hh = p.Length() - RZ;
            double hr = Math.Exp(-hh / HR) * ds, hm = Math.Exp(-hh / HM) * ds;
            odR += hr; odM += hm;
            var cz = Kula(p, s, RZ).a;
            if (cz > 0 && cz < 1e8) continue;
            var (lR, lM) = Glebokosc(p, s);
            var a = Exp(-((BR + BO) * (float)(odR + lR) + Vector3.One * (float)(Mie * 1.1 * (odM + lM))));
            sR += a * (float)hr; sM += a * (float)hm;
        }
        return (float)Sila * (sR * BR * (float)pR + sM * (float)(Mie * pM));
    }

    static (double r, double m) Glebokosc(Vector3 p, Vector3 s)
    {
        double tl = Kula(p, s, RA).b, lR = 0, lM = 0, l0 = 0;
        for (int j = 0; j < 4; j++)
        {
            double v1 = (j + 1) / 4.0, l1 = tl * v1 * v1;
            var q = p + s * (float)((l0 + l1) * 0.5);
            double hq = Math.Max(q.Length() - RZ, 0);
            lR += Math.Exp(-hq / HR) * (l1 - l0); lM += Math.Exp(-hq / HM) * (l1 - l0);
            l0 = l1;
        }
        return (lR, lM);
    }

    /// <summary>Przepuszczalność atmosfery od punktu na wysokości h ku słońcu (0 = słońce pod horyzontem).</summary>
    public static Vector3 Slonce(Vector3 s, double h)
    {
        var o = new Vector3(0, (float)(RZ + h), 0);
        var cs = Kula(o, s, RZ).a;
        if (cs > 0 && cs < 1e8) return Vector3.Zero;
        var (r, m) = Glebokosc(o, s);
        return Exp(-((BR + BO) * (float)r + Vector3.One * (float)(Mie * 1.1 * m)));
    }

    /// <summary>Średnia radiancja pasa nad horyzontem (wys. 1–4°) z 8 azymutów — kolor mgły i dalekich chmur.</summary>
    public static Vector3 Horyzont(Vector3 s, double h, out Vector3 kuSloncu)
    {
        var sum = Vector3.Zero; kuSloncu = Vector3.Zero; float best = -2;
        for (int i = 0; i < 8; i++)
        {
            double a = i * Math.PI / 4;
            var d = new Vector3((float)Math.Sin(a), 0.045f, (float)-Math.Cos(a)).Normalized();
            var c = Niebo(d, s, h);
            sum += c;
            float dd = d.Dot(s);
            if (dd > best) { best = dd; kuSloncu = c; }
        }
        return sum / 8;
    }

    /// <summary>Średnie światło nieba z górnej półsfery (zenit i 4 kierunki na 35°) — oświetlenie chmur z góry.</summary>
    public static Vector3 Sklepienie(Vector3 s, double h)
    {
        var sum = Niebo(Vector3.Up, s, h);
        for (int i = 0; i < 4; i++)
        {
            double a = i * Math.PI / 2 + 0.4;
            sum += Niebo(new Vector3((float)(Math.Sin(a) * 0.82), 0.57f, (float)(-Math.Cos(a) * 0.82)), s, h);
        }
        return sum / 5;
    }
}
