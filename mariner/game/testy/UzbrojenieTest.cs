// Uzbrojenie (Sim/SystemyUzbrojenie.cs): torpeda w okręt, salwa bomb, tarcie kwadrantu. dotnet run -c Release -- uzbrojenie
using System;
using Mariner.Sim;

static class UzbrojenieTest
{
    const double Dt = 1.0 / 120;
    public static int Bledy;
    static void S(string co, double v, double min, double max)
    {
        bool ok = v >= min && v <= max; if (!ok) Bledy++;
        Console.WriteLine($"  [{(ok ? "OK" : "!!")}] {co}: {v:F2} (oczekiwane {min}…{max})");
    }
    static void Krok(Samolot s, Systemy y, double sek)
    {
        for (int i = 0; i < sek * 120; i++)
        {
            s.Q.Katy(out _, out double poch, out double prze);
            s.Ster.Pochylenie = Math.Clamp(0.15 * (0 - poch / Jedn.Deg) - 2.0 * s.Om.X, -1, 1);
            s.Ster.Przechylenie = Math.Clamp(-1.5 * prze + 0.8 * s.Om.Z, -1, 1);
            y.Krok(Dt, s); s.Krok(Dt);
            foreach (var m in y.Meldunki) if (m.Contains("orped") || m.Contains("omb") || m.Contains("kręt") || m.Contains("zrzut")) Console.WriteLine($"    {m}");
            y.Meldunki.Clear();
        }
    }
    public static void Uruchom(Geometria geo)
    {
        var s = new Samolot(geo, 50000);
        var y = new Systemy { LosoweAwarie = false };
        s.UstawWPowietrzu(new W3(0, 150 * Jedn.Ft, 0), 0, 150);   // kurs 000 (północ = −Z)
        y.PoUstawieniu(s, true);
        y.Misja.CelX = 0; y.Misja.CelZ = -1600; y.Misja.CelKursDeg = 90; y.Misja.CelKt = 0;   // okręt burtą 1600 m przed nami
        double m0 = s.Masa;
        Krok(s, y, 1);
        y.K.Ustaw(Kabina.I("KLUCZ_TORP"), 1); y.K.Ustaw(Kabina.I("TORP_OSL_1"), 1); y.K.Ustaw(Kabina.I("KAMERA"), 1); y.K.Ustaw(Kabina.I("PRZELICZNIK"), 1);
        y.K.Ustaw(Kabina.I("TORP_1"), 1);
        Krok(s, y, 0.5);
        S("masa po torpedzie [kg]", m0 - s.Masa, 1000, 1010);
        { var tp = y.Torpedy[0]; y.Misja.CelX = tp.Poz.X + Math.Tan(tp.Kurs) * (tp.Poz.Z + 1600); }   // pilot celował dobrze
        Krok(s, y, 120);
        S("torpeda trafiła (uszkodzenie okrętu)", y.CelUszkodzenie, 0.69, 0.71);
        // salwa bomb uzbrojonych
        y.K.Ustaw(Kabina.I("KLUCZ_BOMB"), 1); y.K.Ustaw(Kabina.I("ZRZUT_AWAR"), 1);
        Krok(s, y, 30);
        S("bomby zrzucone", Systemy.BombNaPoczatek - y.Bomby, 4, 4);
        S("drzwi zamknięte po zrzucie", y.DrzwiBomb, 0, 0.05);
        // tarcie: luźne → przepustnica pełznie
        y.K.Ustaw(Kabina.I("TARCIE"), 0); float p0 = y.K.Wart(Kabina.I("PRZEP_L"));
        Krok(s, y, 20);
        S("przepustnica spełzła przy luźnym tarciu", p0 - y.K.Wart(Kabina.I("PRZEP_L")), 0.05, 0.4);
    }
}
