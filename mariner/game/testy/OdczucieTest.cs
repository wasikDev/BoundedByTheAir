using System;
using Mariner.Sim;

/// <summary>Odcinek rozruch, rozbieg, wznoszenie: silnik kaszle i się wyrównuje, każde mocne uderzenie dna daje jedno zdarzenie,
/// szyba moknie na garbie i przesycha po oderwaniu, w powietrzu są krótkie podrzuty.</summary>
static class OdczucieTest
{
    const double Dt = 1.0 / 120;

    public static void Uruchom(Geometria geo, Action<string, bool, string> sprawdz)
    {
        Ocean.UstawStan(1.0);
        int I(string id) => Kabina.I(id);
        foreach (bool zimny in new[] { true, false })
        {   // rozruch obu silników
            var s = new Samolot(geo); var y = new Systemy { LosoweAwarie = false };
            s.UstawNaWodzie(W3.Zero, 70 * Jedn.Deg); y.PoUstawieniu(s, false); y.ZimnyCiemny(s);
            y.K.Ustaw(I("ZAP_L"), 3); y.K.Ustaw(I("ZAP_P"), 3);
            if (!zimny) for (int i = 0; i < 2; i++) y.TempGlowic[i] = 160;
            y.UruchomSilnik(0, s); y.UruchomSilnik(1, s);
            double tZ = -1, tRowno = 0; int potk = 0; bool dol = false, zgasl = false;
            for (int i = 0; i < 120 * 25; i++)
            {
                y.Krok(Dt, s); s.Krok(Dt);
                if (y.Dziala[0] && tZ < 0) tZ = i * Dt;
                if (tZ < 0) continue;
                if (!y.Dziala[0]) zgasl = true;
                if (s.Silniki[0].Sprawnosc < 0.4) { if (!dol) potk++; dol = true; tRowno = i * Dt - tZ; } else dol = false;
            }
            sprawdz($"{(zimny ? "zimny" : "ciepły")} rozruch: kaszle, nie gaśnie, wyrównuje", y.Dziala[0] && y.Dziala[1] && !zgasl && potk >= 2 && tRowno < 8 && s.Silniki[0].Sprawnosc > 0.95,
                $"{potk} potknięć, ostatnie {tRowno:F1} s po zaskoczeniu, po 25 s {s.Silniki[0].ObrotySilnika:F0} obr/min");
        }
        {   // rozbieg: uderzenia, szyba
            var s = new Samolot(geo); var y = new Systemy { LosoweAwarie = false }; var d = new UderzeniaDna(); var d30 = new UderzeniaDna();
            s.UstawNaWodzie(W3.Zero, 70 * Jedn.Deg); y.PoUstawieniu(s, false);
            for (int i = 0; i < 1200; i++) { y.Krok(Dt, s); s.Krok(Dt); }
            y.K.Ustaw(I("KLAPY"), 2); s.KlapyKat = 0.5; s.Ster.TrymWys = 0.3; y.K.Ustaw(I("PRZEP_L"), 1); y.K.Ustaw(I("PRZEP_P"), 1);
            double calka = 0, tPow = 0, tOd = -1, mGarb = 0, mOd = 0, mPo = 0, suma = 0, maks = 0, szcz = 0; int n = 0, n30 = 0, mocne = 0;
            for (int i = 0; i < 120 * 90; i++)
            {
                double t = i * Dt; s.Q.Katy(out _, out double poch, out double prze); double cel = tOd > 0 ? 5 : 4.5;
                calka = Math.Clamp(calka + 0.03 * (cel - poch / Jedn.Deg) * Dt, -0.6, 0.6);
                s.Ster.Pochylenie = Math.Clamp(0.25 * (cel - poch / Jedn.Deg) + calka - 2.0 * s.Om.X, -1, 1);
                s.Ster.Przechylenie = Math.Clamp(-1.5 * prze + 0.8 * s.Om.Z, -1, 1); s.Ster.Kierunek = Math.Clamp(-2 * s.Om.Y, -1, 1);
                y.Krok(Dt, s); s.Krok(Dt);
                d.Krok(Dt, s.SilaWlasciwa.Y, s.NaWodzie, s.PoWodzieKt);
                if (i % 4 == 0) { d30.Krok(4 * Dt, s.SilaWlasciwa.Y, s.NaWodzie, s.PoWodzieKt); if (d30.Nowe > 0) n30++; }   // klient: 30 migawek na sekundę
                if (d.Nowe > 0) { n++; suma += d.Nowe; maks = Math.Max(maks, d.Nowe); if (d.Nowe > 0.6) mocne++; }
                szcz = Math.Max(szcz, s.SilaWlasciwa.Y / Jedn.G);
                tPow = s.NaWodzie ? 0 : tPow + Dt;
                if (s.NaWodzie) { mOd = y.Mokro; if (s.IasKt < 45) mGarb = Math.Max(mGarb, y.Mokro); }
                if (tOd < 0 && tPow > 3 && s.IasKt > 50) tOd = t - 3;
                if (tOd > 0 && t > tOd + 20) { mPo = y.Mokro; break; }
            }
            sprawdz("rozbieg: uderzenia dna jako zdarzenia", n is >= 8 and <= 60 && maks > 0.4, $"{n} uderzeń (u klienta {n30}), w tym {mocne} mocnych, średnio {suma / Math.Max(1, n):F2}, maks. {maks:F2}, szczyt {szcz:F1} g, oderwanie {tOd:F0} s");
            sprawdz("rozbieg: klient widzi podobną liczbę uderzeń", Math.Abs(n30 - n) <= 0.35 * n + 2, $"{n30} / {n}");
            sprawdz("szyba zalana na garbie, 20 s po oderwaniu sucha", mGarb > 0.8 && mPo < 0.15, $"garb {mGarb:F2}, oderwanie {mOd:F2}, po 20 s {mPo:F2}");
        }
        double[] rms = new double[2], prz = new double[2], szczyt = new double[2];
        for (int k = 0; k < 2; k++)
        {   // pogodny lot 120 kt, 300 m: drgania fotela powyżej 0,7 Hz
            var s = new Samolot(geo); s.Wiatr.Turbulencja = 0.6; s.Wiatr.SilaPodrzutow *= k; s.UstawWPowietrzu(new W3(0, 300, 0), 0, 120);
            var d = new UderzeniaDna(); double l = Jedn.G, sum = 0; int n = 0, ud = 0;
            for (int i = 0; i < 120 * 90; i++)
            {
                s.Q.Katy(out _, out double poch, out double pr);
                s.Ster.Pochylenie = Math.Clamp(0.15 * (3 - poch / Jedn.Deg - s.Vy) - 2.0 * s.Om.X, -1, 1); s.Ster.Przechylenie = Math.Clamp(-1.5 * pr + 0.8 * s.Om.Z, -1, 1); s.Ster.Kierunek = Math.Clamp(3 * s.Beta, -1, 1);
                s.Krok(Dt); l += (s.SilaWlasciwa.Y - l) * (1 - Math.Exp(-Dt * 2 * Math.PI * 0.7));
                d.Krok(Dt, s.SilaWlasciwa.Y, s.NaWodzie, s.PoWodzieKt); if (d.Nowe > 0) ud++;
                if (i < 600) continue;
                double x = s.SilaWlasciwa.Y - l; sum += x * x; n++; szczyt[k] = Math.Max(szczyt[k], Math.Abs(x)); prz[k] = Math.Max(prz[k], Math.Abs(pr));
            }
            rms[k] = Math.Sqrt(sum / n);
            if (k == 1) sprawdz("w powietrzu nie ma uderzeń dna", ud == 0, $"{ud}");
        }
        sprawdz("pogodny lot: krótkie podrzuty czuć, ale to nie burza", rms[1] > 1.5 * rms[0] && rms[1] / Jedn.G is > 0.012 and < 0.05 && prz[1] < 8 * Jedn.Deg,
            $"{rms[0] / Jedn.G:F3} → {rms[1] / Jedn.G:F3} g RMS powyżej 0,7 Hz, szczyty {szczyt[0] / Jedn.G:F2} → {szczyt[1] / Jedn.G:F2} g, przechył do {prz[1] / Jedn.Deg:F1}°");
    }
}
