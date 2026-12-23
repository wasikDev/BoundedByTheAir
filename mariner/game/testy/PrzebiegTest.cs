using System;
using Mariner.Sim;

/// <summary>Przebieg liczbowy odcinka rozruch, kołowanie, rozbieg, wznoszenie: co czuje pilot w fotelu, co 2 s (na żądanie: przebieg).
/// Pasma ruchu fotela [m/s² RMS]: 0,3–2 Hz (kołysanie, fale), 2–10 Hz (uderzenia, trzęsienie).</summary>
static class PrzebiegTest
{
    const double Dt = 1.0 / 120;

    sealed class Pasmo
    {
        readonly double a1, a2; double l1, l2, s; int n;
        public Pasmo(double f1, double f2) { a1 = 1 - Math.Exp(-Dt * 2 * Math.PI * f1); a2 = 1 - Math.Exp(-Dt * 2 * Math.PI * f2); }
        public void Krok(double x) { l1 += (x - l1) * a1; l2 += (x - l2) * a2; double d = l2 - l1; s += d * d; n++; }
        public double Rms() { double r = n == 0 ? 0 : Math.Sqrt(s / n); s = 0; n = 0; return r; }
    }

    public static void Uruchom(Geometria geo)
    {
        Ocean.UstawStan(1.0);
        int I(string id) => Kabina.I(id);
        var s = new Samolot(geo, 50000);
        var y = new Systemy { LosoweAwarie = false };
        s.UstawNaWodzie(W3.Zero, 70 * Jedn.Deg);
        y.PoUstawieniu(s, false);
        y.ZimnyCiemny(s);
        y.K.Ustaw(I("ZAP_L"), 3); y.K.Ustaw(I("ZAP_P"), 3);
        var oczy = new W3(-0.5, 3.78, 4.6) - s.SrodekMasyModelu;
        var gl = new GlowaZalogi();
        var vN = new Pasmo(0.3, 2); var vW = new Pasmo(2, 10); var bN = new Pasmo(0.3, 2); var bW = new Pasmo(2, 10); var om = new Pasmo(0.1, 5);
        double[] pObr = new double[2]; bool[] pDz = new bool[2]; double tGaz = 45, calka = 0, tOd = -1, tPow = 0, glMax = 0, glK = 0, dnoMax = 0, pV = 0, axS = 0;
        int uderz = 0; bool wUd = false;
        Console.WriteLine("  t   IAS  obrL obrP  MP   poch  prze  Vy  | pion 0,3-2 2-10 | bok 0,3-2 2-10 | obrót °/s | głowa cm ° | dno g, uderzenia | przysp. m/s²");
        for (int i = 0; i < 120 * 190; i++)
        {
            double t = i * Dt;
            if (i == 120 * 3) y.UruchomSilnik(0, s);
            if (i == 120 * 18) y.UruchomSilnik(1, s);
            double g = t < 35 ? 0.08 : t < tGaz ? 0.25 : Math.Min(1, 0.25 + (t - tGaz) * 0.45);
            if (tOd > 0 && t > tOd + 25) g = 0.8;
            y.K.Ustaw(I("PRZEP_L"), (float)g); y.K.Ustaw(I("PRZEP_P"), (float)g);
            if (i == (int)(tGaz * 120)) { y.K.Ustaw(I("KLAPY"), 2); s.KlapyKat = 0.5; s.Ster.TrymWys = 0.3; }
            s.Q.Katy(out _, out double poch, out double prze);
            if (t > tGaz)
            {
                double cel = tOd > 0 ? 5 : 4.5;
                calka = Math.Clamp(calka + 0.03 * (cel - poch / Jedn.Deg) * Dt, -0.6, 0.6);
                s.Ster.Pochylenie = Math.Clamp(0.25 * (cel - poch / Jedn.Deg) + calka - 2.0 * s.Om.X, -1, 1);
                s.Ster.Przechylenie = Math.Clamp(-1.5 * prze, -1, 1);
                s.Ster.Kierunek = Math.Clamp(-2 * s.Om.Y, -1, 1);
            }
            y.Krok(Dt, s); s.Krok(Dt);
            tPow = s.NaWodzie ? 0 : tPow + Dt;
            if (tOd < 0 && tPow > 3 && s.IasKt > 50) { tOd = t; Console.WriteLine($"      -- oderwanie {t - 3 - tGaz:F0} s po gazie"); }
            var a = -PostawaZalogi.Odczuwana(s.SilaWlasciwa, s.Om, s.Eps, oczy);
            vN.Krok(a.Y); vW.Krok(a.Y); bN.Krok(a.X); bW.Krok(a.X); om.Krok(s.Om.Dl / Jedn.Deg);
            gl.Krok(Dt, s.SilaWlasciwa, s.Om, s.Eps, oczy, s.Q, 0, 0, !s.NaWodzie);
            glMax = Math.Max(glMax, gl.Poz.Dl); glK = Math.Max(glK, gl.Kat.Dl);
            dnoMax = Math.Max(dnoMax, s.GDnaKadluba);
            if (s.IasKt > 15 && s.NaWodzie && !wUd && a.Y > Jedn.G * 1.25) { uderz++; wUd = true; } else if (a.Y < Jedn.G * 1.1) wUd = false;
            for (int k = 0; k < 2; k++)
            {
                if (y.Dziala[k] != pDz[k]) Console.WriteLine($"      -- {t:F1} s silnik {k} działa={y.Dziala[k]} przy {s.Silniki[k].ObrotySilnika:F0} obr/min");
                pDz[k] = y.Dziala[k];
                double ob = s.Silniki[k].ObrotySilnika;
                if (y.Dziala[k] && t < 35) foreach (int pr in new[] { 300, 500, 700 }) if (pObr[k] < pr && ob >= pr) Console.WriteLine($"      -- {t:F2} s silnik {k}: {pr} obr/min");
                pObr[k] = ob;
            }
            if (i % 240 == 239)
            {
                double ax = (s.V.Dl - pV) / 2; pV = s.V.Dl; axS = ax;
                Console.WriteLine($"{t,5:F0} {s.IasKt,4:F0} {s.Silniki[0].ObrotySilnika,5:F0}{s.Silniki[1].ObrotySilnika,5:F0} {s.Silniki[0].Mp,5:F1} {poch / Jedn.Deg,5:F1} {prze / Jedn.Deg,5:F1} {s.Vy,5:F1} |  {vN.Rms(),5:F2} {vW.Rms(),5:F2}    |  {bN.Rms(),5:F2} {bW.Rms(),5:F2}   |  {om.Rms(),5:F2}   | {glMax * 100,4:F1} {glK / Jedn.Deg,4:F1} | {dnoMax,4:F2} {uderz,2}       | {axS,5:F2}");
                glMax = glK = dnoMax = 0; uderz = 0;
            }
        }
    }
}
