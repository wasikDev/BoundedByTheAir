// Przestrzelone zbiorniki paliwa (Sim/SystemyZbiorniki.cs): dotnet run -c Release -- zbiorniki
// Na żądanie: zbiorniki_walka = ile dziur, wycieków i pożarów wypada na walkę z parą Zero i na przelot przez ogień 25 mm.
using System;
using System.Linq;
using System.Threading.Tasks;
using Mariner.Sim;

static class ZbiornikiTest
{
    const double Dt = 1.0 / 120;
    public static int Bledy;

    static void S(string co, double v, double min, double max, string j = "")
    {
        bool ok = v >= min && v <= max;
        if (!ok) Bledy++;
        Console.WriteLine($"  [{(ok ? "OK" : "!!")}] {co}: {v:F2} {j} (oczekiwane {min}…{max})");
    }

    static (Samolot s, Systemy y) Nowy(Geometria geo, double wysFt = 5000, double kt = 140)
    {
        var s = new Samolot(geo, 50000); var y = new Systemy { LosoweAwarie = false, MechanikAI = false };
        s.UstawWPowietrzu(new W3(0, wysFt * Jedn.Ft, 0), 90 * Jedn.Deg, kt); y.PoUstawieniu(s, true); y.Misja = new Misja(5);
        return (s, y);
    }

    static void Lec(Samolot s, Systemy y, double sek, double pochDeg = 1, Func<bool>? stop = null)
    {
        for (int i = 0; i < sek * 120 && stop?.Invoke() != true; i++)
        {
            s.Q.Katy(out _, out double poch, out double prze);
            s.Ster.Pochylenie = Math.Clamp(0.15 * (pochDeg - poch / Jedn.Deg) - 2.0 * s.Om.X, -1, 1);
            s.Ster.Przechylenie = Math.Clamp(-1.5 * prze + 0.8 * s.Om.Z, -1, 1); s.Ster.Kierunek = Math.Clamp(3 * s.Beta, -1, 1);
            y.Krok(Dt, s); s.Krok(Dt);
        }
    }

    /// <summary>Ile z n pojedynczych trafień w pełny zbiornik zostawia stały wyciek i ile zapala.</summary>
    static (double Duze, double Ognie) Losy(Geometria geo, int k, RodzajBroni r, double co2, int n = 4000)
    {
        var (s, y) = Nowy(geo); y.Losuj(3); int duze = 0, ognie = 0; var d = Systemy.DaneZbiornikow[k];
        for (int i = 0; i < n; i++)
        {
            y.Napraw(s); y.ZbiornikGal[k] = Systemy.PojemnoscGal[k]; y.Co2Kadlub = co2;
            y.PrzebijZbiornik(k, (d.Mn + d.Mx) * 0.5, r);
            if (y.Meldunki.Any(m => m.Contains("Dziura za duża"))) duze++;
            if (y.PozarowZbiornikow > 0) ognie++;
            y.Meldunki.Clear();
        }
        return (100.0 * duze / n, 100.0 * ognie / n);
    }

    public static void Uruchom(Geometria geo)
    {
        var (s, y) = Nowy(geo);
        for (int k = 0; k < 5; k++)
        {
            var d = Systemy.DaneZbiornikow[k]; var w = d.Mx - d.Mn;
            S($"{Systemy.NazwyZbiornikow[k]}: obrys mieści pojemność", w.X * w.Y * w.Z / (Systemy.PojemnoscGal[k] * 0.0037854), 0.9, 1.6, "×");
        }
        Console.WriteLine("Szanse z jednego trafienia (skrzydło; kadłub z CO₂)");
        foreach (var (r, d0, d1, o0, o1) in new[] { (RodzajBroni.Km77, 2.0, 6.0, 0.4, 1.8), (RodzajBroni.Km132, 12, 18, 2, 4.2), (RodzajBroni.Dzialko20, 61, 69, 10, 14), (RodzajBroni.Dzialko25, 82, 88, 13.5, 18.5) })
        {
            var (duze, ognie) = Losy(geo, 0, r, 0); var (_, zCo2) = Losy(geo, 3, r, 1);
            S($"{r}: dziura się nie zasklepia", duze, d0, d1, "%"); S($"{r}: ogień", ognie, o0, o1, "%"); S($"{r}: ogień w kadłubie przy CO₂", zCo2, 0, o1 * 0.25, "%");
        }

        Console.WriteLine("Tor pocisku");
        y.TrafienieWnetrza(s, new W3(-2.1, 4.4, 8.0), new W3(0, 1, 0), RodzajBroni.Km77);
        S("od dołu w skrzydło przy kadłubie: zbiornik L", y.TrafienWZbiorniki, 1, 1);
        y.TrafienieWnetrza(s, new W3(-8, 4.4, 8.0), new W3(0, 1, 0), RodzajBroni.Dzialko20);
        y.TrafienieWnetrza(s, new W3(1.2, 3.0, 9.0), new W3(-1, 0, 0), RodzajBroni.Km77);
        S("za gondolą i nad podłogą kadłuba: nic", y.TrafienWZbiorniki, 1, 1);
        y.TrafienieWnetrza(s, new W3(1.2, 0.6, 10.0), new W3(-1, 0, 0), RodzajBroni.Km77);
        S("w burtę pod podłogą: zbiornik kadłubowy tylko, gdy ma paliwo", y.TrafienWZbiorniki - (y.ZbiornikGal[4] > 1 ? 1 : 0), 1, 1);

        Console.WriteLine("Mała dziura się zasklepia, duża cieknie do poziomu dziury");
        (s, y) = Nowy(geo); y.Losuj(1);
        do { y.Napraw(s); y.PrzebijZbiornik(3, new W3(0, 0.3, 8.5), RodzajBroni.Km77); } while (y.PozarowZbiornikow > 0 || y.Meldunki[^1].Contains("za duża"));
        S("zaraz po 7,7 mm", y.WyciekZbiornika(3), 0.5, 6, "gal/h");
        Lec(s, y, 90); S("po 90 s", y.WyciekZbiornika(3), 0, 0, "gal/h");
        do { y.Napraw(s); y.PrzebijZbiornik(3, new W3(0, 0.6, 8.5), RodzajBroni.Dzialko20); } while (y.PozarowZbiornikow > 0 || !y.Awarie.Contains(Awaria.WyciekPaliwa) && Krok1(s, y));
        S("20 mm: awaria „wyciek paliwa”", y.Awarie.Contains(Awaria.WyciekPaliwa) ? 1 : 0, 1, 1);
        double g0 = y.ZbiornikGal[3], w0 = y.WyciekZbiornika(3); y.K.Ustaw(Kabina.I("FE_ZBIORNIK_L"), 1); y.K.Ustaw(Kabina.I("FE_ZBIORNIK_P"), 1);
        Lec(s, y, 60); S("ubyło w minutę wobec wycieku", (g0 - y.ZbiornikGal[3]) / (w0 / 60), 0.95, 1.05, "×");
        y.ZbiornikGal[3] = 0.45 * Systemy.PojemnoscGal[3]; s.MasaPaliwaKg = y.SumaPaliwaKg; Lec(s, y, 1);
        S("poziom poniżej dziury: nie cieknie", y.WyciekZbiornika(3), 0, 0); S("…i awaria znika", y.Awarie.Contains(Awaria.WyciekPaliwa) ? 1 : 0, 0, 0);

        Console.WriteLine("Ogień w skrzydle");
        (s, y) = Nowy(geo); y.Wywolaj(Awaria.PozarZbiornikaL, s);
        double t = 0; while (t < 400 && !s.UrwaneCale[0]) { Lec(s, y, 1); t++; }
        S("lot poziomy bez reakcji: skrzydło odpada po", t, 120, 200, "s"); S("…z nim znika ogień i paliwo", y.PozarSkrzydla[0] + y.ZbiornikGal[0], 0, 0);
        (s, y) = Nowy(geo, 9000); y.Wywolaj(Awaria.PozarZbiornikaL, s); Lec(s, y, 15);
        double h0 = s.Poz.Y; t = 0; double vMax = 0; while (t < 200 && y.PozarSkrzydla[0] > 0) { Lec(s, y, 1, s.IasKt < 182 ? -7 : -3); t++; vMax = Math.Max(vMax, s.IasKt); }
        S("nurkowanie po 15 s: ogień gaśnie po", t, 5, 70, "s"); S("…kosztem wysokości", (h0 - s.Poz.Y) / Jedn.Ft, 300, 4000, "ft"); S("…przy prędkości do", vMax, 160, 195, "kt");
        S("skrzydło zostaje", s.UrwaneCale[0] ? 1 : 0, 0, 0);

        Console.WriteLine("Ogień zbiornika w kadłubie i CO₂");
        double DoWybuchu(bool co2)
        {
            var (a, b) = Nowy(geo); b.K.Ustaw(Kabina.I("FE_CO2"), co2 ? 1 : 0); Lec(a, b, 25);
            do { b.Napraw(a); b.Co2Kadlub = co2 ? 1 : 0; b.PrzebijZbiornik(2, new W3(0, 0.2, 7.5), RodzajBroni.Dzialko25); } while (!Ciek(b));
            if (b.PozarMiejsce < 0) b.ZapalZbiornik(2);
            double c = 0; while (c < 900 && !a.UrwaneCale[0] && !a.UrwaneCale[1]) { Lec(a, b, 1); c++; }
            return c;
        }
        static bool Ciek(Systemy b) => b.Meldunki.Count > 0 && b.Meldunki.Any(m => m.Contains("za duża"));
        double bez = DoWybuchu(false), z = DoWybuchu(true);
        S("bez CO₂ wybuch po", bez, 120, 220, "s"); S("z CO₂ wybuch po", z, bez * 1.8, 600, "s");
        (s, y) = Nowy(geo); y.ZapalZbiornik(3); y.K.Ustaw(Kabina.I("GASNICA_2"), 1); y.K.Ustaw(Kabina.I("OGIEN"), 1); Lec(s, y, 10);
        S("gaśnica ręczna gasi", y.PozarMiejsce, -1, -1);
        S("CO₂ działa dopiero po zalaniu: po 5 s", Zalane(geo, 5), 0.2, 0.3); S("po 25 s", Zalane(geo, 25), 1, 1);

        Console.WriteLine("Naprawa wszystkiego");
        (s, y) = Nowy(geo); y.Wywolaj(Awaria.PozarZbiornikaP, s); y.Napraw(s); Lec(s, y, 1);
        S("F8: ogień, wyciek i awarie znikają", y.PozarSkrzydla[1] + y.WyciekZbiornika(1) + y.Awarie.Count, 0, 0);
        int zle = 0; for (int i = 0; i < 300; i++) { y.Awarie.Clear(); if (y.LosowaAwaria(s) is Awaria.PozarZbiornikaL or Awaria.PozarZbiornikaP) zle++; y.Napraw(s); }
        S("losowanie awarii nie zapala zbiorników", zle, 0, 0);
    }
    static bool Krok1(Samolot s, Systemy y) { Lec(s, y, 0.05); return !y.Awarie.Contains(Awaria.WyciekPaliwa); }
    static double Zalane(Geometria geo, double sek) { var (s, y) = Nowy(geo); y.K.Ustaw(Kabina.I("FE_CO2"), 1); Lec(s, y, sek); return y.Co2Kadlub; }

    /// <summary>24 walki po 4 min, niebroniony samolot w poziomie, bez reakcji pilota; mechanik-bot ciągnie CO₂.</summary>
    public static void Walka(Geometria geo)
    {
        Systemy.WrogWymuszony = 5; Systemy.WrogOdleglosc = 5000;
        const int N = 24; var w = new (int Traf, int Zb, int Ognie, double Gal, bool Urw)[N]; var zamek = new object();
        Parallel.For(0, N, i =>
        {
            Systemy y; lock (zamek) { Systemy.ZiarnoWrogow = 100 + i; y = new Systemy { LosoweAwarie = false }; Systemy.ZiarnoWrogow = null; }
            var s = new Samolot(geo, 50000); s.UstawWPowietrzu(new W3(0, 3000 * Jedn.Ft, 0), 90 * Jedn.Deg, 140);
            y.PoUstawieniu(s, true); y.Misja = new Misja(9000 + i); y.Losuj(500 + i);
            Lec(s, y, 240, 1, () => s.Urwane[0] || s.Urwane[1]);
            double g = 0; for (int k = 0; k < 5; k++) g += y.WyciekZbiornika(k);
            w[i] = (y.TrafienWNas, y.TrafienWZbiorniki, y.PozarowZbiornikow, g, s.Urwane[0] || s.Urwane[1]);
        });
        Systemy.WrogWymuszony = null; Systemy.WrogOdleglosc = 8000;
        foreach (var x in w) Console.WriteLine($"  trafień {x.Traf}, w zbiorniki {x.Zb}, pożarów {x.Ognie}, wyciek na koniec {x.Gal:F0} gal/h{(x.Urw ? ", skrzydło urwane" : "")}");
        Console.WriteLine($"  średnio: trafień {w.Average(x => x.Traf):F1}, w zbiorniki {w.Average(x => x.Zb):F1}; walk z pożarem zbiornika {w.Count(x => x.Ognie > 0)}/{N}, z wyciekiem > 20 gal/h {w.Count(x => x.Gal > 20)}/{N}, z urwanym skrzydłem {w.Count(x => x.Urw)}/{N}");
    }
}
