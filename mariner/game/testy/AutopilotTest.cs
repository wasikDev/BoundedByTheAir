using System;
using System.Collections.Generic;
using System.Linq;
using Mariner.Sim;

/// <summary>Autopilot Sperry (Systemy.cs) przy różnych prędkościach: ma trzymać kurs i pochylenie tak samo pewnie szybko jak wolno,
/// ale siłą najwyżej jednego pilota, więc ciężko uszkodzonego samolotu nie uratuje.</summary>
static class AutopilotTest
{
    const double Dt = 1.0 / 120;
    static readonly string[] Zawory = { "AP_ZAWOR_1", "AP_ZAWOR_2", "AP_ZAWOR_3" };

    public record Wynik(double Kt, double KtKon, double CzasZakretu, double BladKon, double OdchPoch, double Przechyl, double Bezruch, double MaxSila, double OsiagnietyG, bool Ap, double PochPo)
    {
        public override string ToString() => $"{Kt:F0}→{KtKon:F0} kt: zakręt 30° w {CzasZakretu:F0} s, kurs na końcu ±{BladKon:F1}°, pochylenie ±{OdchPoch:F1}°, po dodaniu gazu/zdjęciu {PochPo:F1}°, przechył {Przechyl:F1}°, drżenie {Bezruch:F2}°/s, siła {MaxSila:F2}, {OsiagnietyG:F2} g{(Ap ? "" : ", AP ODPADŁ")}";
    }

    /// <summary>40 s ręcznie w zadanym pochyleniu, trymer wysokości „hands-off” (jak każe instrukcja), włączenie, 20 s prosto, zakręt o 30°, zmiana gazu.</summary>
    public static Wynik Lec(Geometria geo, double kt, double pochDeg, double gaz, double lb, double turb, float zawor = 1.5f, string proba = "", double miejsce = 0, double sek = 100)
    {
        var s = new Samolot(geo, lb); var y = new Systemy { LosoweAwarie = false };
        s.Wiatr.Turbulencja = turb; s.Wiatr.PredkoscKt = turb > 0 ? 12 : 0;
        s.UstawWPowietrzu(new W3(miejsce, 2000, 0), 100 * Jedn.Deg, kt); y.Gotowy(s, true); y.WrogCzas = -1;
        void U(string id, double v) => y.K.Ustaw(Kabina.I(id), (float)v);
        double T(string id) => y.K.Wart(Kabina.I(id));
        U("AP_KLATKA_K", 1); U("AP_KLATKA_H", 1); U("KURS_AP", 100); foreach (var z in Zawory) U(z, zawor);
        U("PRZEP_L", gaz); U("PRZEP_P", gaz);
        double kurs = 0, poch = 0, prze = 0, calka = 0;
        void Krok() { y.Krok(Dt, s); s.Krok(Dt); s.Q.Katy(out kurs, out poch, out prze); }
        for (int i = 0; i < 120 * 40; i++)
        {
            double e = pochDeg * Jedn.Deg - poch; calka = Math.Clamp(calka + e * Dt, -0.5, 0.5);
            double op = Math.Max(1, s.IasKt * s.IasKt / 13225);
            s.Ster.Pochylenie = Math.Clamp(op * (6 * e + 2 * calka - 2 * s.Om.X), -2, 2);
            s.Ster.Przechylenie = Math.Clamp(op * (-2 * prze + 1.4 * s.Om.Z), -1, 1); s.Ster.Kierunek = 0;
            Krok();
            if (i > 120 * 10) U("TRYM_W", Math.Clamp(T("TRYM_W") + 0.5 * Dt * s.Wychylenie(s.Ster.Pochylenie, s.VPelnySterWys), -1, 1));
        }
        double ktS = s.IasKt; U("AP_BLOKADA", 1); U("AP", 1);
        double odch = 0, bezr = 0, sila = 0, pm = 0, czas = 99, bl = 0, g = 1, popo = 0; double cel = pochDeg;
        for (int i = 0; i < 120 * sek; i++)
        {
            double t = i * Dt;
            if (i == 120 * 20 && proba == "silnik") { U("ZAP_L", 0); U("CHOR_OSL_L", 1); U("CHOR_L", 1); }
            if (i == 120 * 20 && proba == "skrzydlo") s.Urwij(0);
            if (i == 0 && proba == "trymer") { U("TRYM_W", T("TRYM_W") + 0.15); U("TRYM_L", T("TRYM_L") + 0.15); }
            if (i == 120 * 20) U("KURS_AP", 130);
            if (i == 120 * 70) { U("PRZEP_L", gaz > 0.6 ? gaz - 0.3 : gaz + 0.3); U("PRZEP_P", gaz > 0.6 ? gaz - 0.3 : gaz + 0.3); }
            s.Ster.Pochylenie = s.Ster.Przechylenie = s.Ster.Kierunek = 0; Krok();
            double b = Math.Abs(130 - kurs / Jedn.Deg), op = Math.Abs(poch / Jedn.Deg - cel);
            if (t < 20) odch = Math.Max(odch, op);
            if (t > 5 && t < 20) bezr = Math.Max(bezr, Math.Max(Math.Abs(s.Om.X), Math.Abs(s.Om.Z)) / Jedn.Deg);
            if (t > 20) { pm = Math.Max(pm, Math.Abs(prze) / Jedn.Deg); if (t > 70) { } else if (b > 3) czas = 99; else if (czas > 98) czas = t - 20; }
            if (t > 60 && t < 70) bl = Math.Max(bl, b);
            if (t > 70) popo = Math.Max(popo, op);
            sila = Math.Max(sila, Math.Max(Math.Abs(s.Ster.Pochylenie), Math.Abs(s.Ster.Przechylenie)));
            g = Math.Max(g, s.Nz);
        }
        return new(ktS, s.IasKt, czas, bl, odch, pm, bezr, sila, g, y.ApWlaczony, popo);
    }

    public static readonly (double kt, double poch, double gaz)[] Przypadki = { (115, 6, 0.45), (140, 3, 0.6), (155, 1.5, 0.75), (175, 0, 0.9), (190, -4, 0.8), (205, -7, 0.75) };

    public static void Uruchom(Geometria geo, Action<string, bool, string> sprawdz)
    {
        var w = new Func<Wynik>[]
        {
            () => Lec(geo, 175, 0, 0.9, 50000, 0, 1.5f, "trymer", 0, 70),
            () => Lec(geo, 205, -7, 0.75, 50000, 0, 1.5f, "trymer", 0, 70),
            () => Lec(geo, 175, 0, 0.9, 50000, 0, 0, "", 0, 25), () => Lec(geo, 140, 3, 0.6, 44000, 0, 1.5f, "skrzydlo", 0, 40),
        }.AsParallel().AsOrdered().Select(f => f()).ToArray();
        for (int i = 0; i < 2; i++)   // przed poprawką z 2026-12-27: 1,3° i 2,3°
            sprawdz($"autopilot, {w[i].Kt:F0} kt, trymer źle ustawiony: trzyma pochylenie do 1° i kurs do 3°", w[i].Ap && w[i].OdchPoch < 1 && w[i].BladKon < 3, $"{w[i]}");
        sprawdz("autopilot, zawory serw zamknięte: nie rusza sterami", w[2].Ap && w[2].MaxSila == 0, $"{w[2]}");
        sprawdz("autopilot bez lewego skrzydła: nie utrzyma samolotu", w[3].Przechyl > 60, $"{w[3]}");
    }

    /// <summary>Na żądanie (autopilot_burza): największe przeciążenie i urwane skrzydła w kilkunastu różnych burzach.</summary>
    public static void Burza(Geometria geo)
    {
        foreach (var p in new[] { (kt: 140.0, poch: 3.0, gaz: 0.6), (175, 0, 0.9), (195, -5, 0.75) })
        {
            var w = Enumerable.Range(0, 12).AsParallel().Select(i => Lec(geo, p.kt, p.poch, p.gaz, 50000, 4.6, 1.5f, "", 3000 + i * 1700)).ToArray();
            Console.WriteLine($"  burza {w.Average(x => x.Kt):F0} kt: przeciążenie śr. {w.Average(x => Math.Min(x.OsiagnietyG, 5)):F2}, maks. {w.Max(x => x.OsiagnietyG):F2} g, pochylenie ±{w.Average(x => x.OdchPoch):F2}°, przechył {w.Average(x => x.Przechyl):F1}°, rozbite {w.Count(x => !x.Ap)}/12");
        }
    }

    /// <summary>Na żądanie (autopilot_tabela): liczby bez oceny.</summary>
    public static void Tabela(Geometria geo)
    {
        var z = from q in new[] { (0.0, ""), (1.5, ""), (4.6, ""), (0, "silnik"), (0, "trymer") } from p in Przypadki select (q, p);
        foreach (var w in z.ToArray().AsParallel().AsOrdered().Select(x => $"  turb {x.q.Item1} {x.q.Item2}: {Lec(geo, x.p.kt, x.p.poch, x.p.gaz, 50000, x.q.Item1, 1.5f, x.q.Item2)}")) Console.WriteLine(w);
    }
}
