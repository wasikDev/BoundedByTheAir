using System;
using Mariner.Sim;

/// <summary>Pękanie dna przy rozbiegu: poprawny start wg instrukcji (trym 4,5° na redanie) nie może uszkadzać kadłuba,
/// także na wysokim morzu; pchanie nosa w falę przez cały rozbieg na wysokim morzu dalej przebija dno.
/// Warunki jak w grze: wiatr pasatowy 12 kt z 70°, turbulencja, start pod wiatr.</summary>
static class StartKadlubTest
{
    public static int Bledy;
    const double Dt = 1.0 / 120;
    static int I(string id) => Kabina.I(id);

    static void S(string co, double v, double min, double max, string j = "")
    {
        bool ok = v >= min && v <= max;
        if (!ok) Bledy++;
        Console.WriteLine($"  [{(ok ? "OK" : "!!")}] {co}: {v:F2} {j} (oczekiwane {min}…{max})");
    }

    public static void Uruchom(Geometria geo)
    {
        foreach (double morze in new[] { 1.0, 1.8 })
        foreach (double lb in new[] { 50000.0, 56000.0 })
        {
            var (t, g, przeciek) = Rozbieg(geo, morze, lb, false);
            S($"morze {morze:F1}, {lb / 1000:F0} klb, trym 4,5°: dno całe (oderwanie po {t:F0} s, dno maks. {g:F2} g)", przeciek, -1, -1);
        }
        // czy fala akurat przebije dno, zależy od 100 lb masy, więc pięć prób: pchanie nosa ma być ryzykiem, a nie pewnikiem
        int przebite = 0; double gZ = 0;
        for (int i = 0; i < 5; i++)
        {
            var (_, g, p) = Rozbieg(geo, 1.8, 49600 + 200 * i, true);
            gZ = Math.Max(gZ, g); if (p >= 0) przebite++;
        }
        S($"morze 1,8, ok. 50 klb, nos pchany w falę: dno przebite w próbach z 5 (dno maks. {gZ:F2} g)", przebite, 1, 5);
        Ocean.UstawStan(1.0);
    }

    static (double tOderwanie, double maxG, int przeciek) Rozbieg(Geometria geo, double morze, double lb, bool zle)
    {
        Ocean.UstawStan(morze);
        var s = new Samolot(geo, lb);
        var y = new Systemy { LosoweAwarie = false };
        s.UstawNaWodzie(W3.Zero, 70 * Jedn.Deg);
        y.PoUstawieniu(s, false);
        for (int i = 0; i < 120 * 10; i++) { y.Krok(Dt, s); s.Krok(Dt); }
        y.K.Ustaw(I("KLAPY"), 2); s.KlapyKat = 0.5; s.Ster.TrymWys = 0.3;
        y.K.Ustaw(I("PRZEP_L"), 1); y.K.Ustaw(I("PRZEP_P"), 1);
        double calka = 0, tOd = -1, tPow = 0, maxG = 0;
        for (int i = 0; i < 120 * 120; i++)
        {
            double t = i * Dt;
            s.Q.Katy(out _, out double poch, out double prze);
            double cel = tOd > 0 ? 5 : 4.5;
            calka = Math.Clamp(calka + 0.03 * (cel - poch / Jedn.Deg) * Dt, -0.6, 0.6);
            s.Ster.Pochylenie = zle && tOd < 0 ? -0.5 : Math.Clamp(0.25 * (cel - poch / Jedn.Deg) + calka - 2.0 * s.Om.X, -1, 1);
            s.Ster.Przechylenie = Math.Clamp(-1.5 * prze, -1, 1);
            s.Ster.Kierunek = Math.Clamp(-2 * s.Om.Y, -1, 1);
            y.Krok(Dt, s); s.Krok(Dt);
            if (s.NaWodzie) maxG = Math.Max(maxG, s.GDnaKadluba);
            tPow = s.NaWodzie ? 0 : tPow + Dt;
            if (tOd < 0 && tPow > 3 && s.IasKt > 50) tOd = t;
            if (tOd > 0 && t > tOd + 3) break;
        }
        return (tOd, maxG, y.PrzeciekMiejsce);
    }
}
