// Testy spotkania z myśliwcami A6M (Sim/Mysliwiec.cs, Sim/SystemyOstrzal.cs): nadlot, ataki, trafienia w nas,
// a potem ogień „idealnego” strzelca burtowego w Zero (trafienia, zestrzelenie).
// dotnet run -c Release -- wrog
using System;
using Mariner.Sim;

static class WrogTest
{
    const double Dt = 1.0 / 120;
    public static int Bledy;

    static void S(string co, double v, double min, double max, string j = "")
    {
        bool ok = v >= min && v <= max;
        if (!ok) Bledy++;
        Console.WriteLine($"  [{(ok ? "OK" : "!!")}] {co}: {v:F2} {j} (oczekiwane {min}…{max})");
    }

    static void Ster(Samolot s)
    {
        s.Q.Katy(out _, out double poch, out double prze);
        s.Ster.Pochylenie = Math.Clamp(0.15 * (1 - poch / Jedn.Deg) - 2.0 * s.Om.X, -1, 1);
        s.Ster.Przechylenie = Math.Clamp(-1.5 * prze + 0.8 * s.Om.Z, -1, 1);
        s.Ster.Kierunek = Math.Clamp(-3 * s.Beta, -1, 1);
    }

    public static void Uruchom(Geometria geo)
    {
        Systemy.WrogWymuszony = 5;
        Systemy.WrogOdleglosc = 5000;
        try
        {
            // 1. bez obrony: para atakuje, trafia, nikt nie strzela
            var s = new Samolot(geo, 50000);
            var y = new Systemy { LosoweAwarie = false };
            s.UstawWPowietrzu(new W3(0, 3000 * Jedn.Ft, 0), 90 * Jedn.Deg, 140);
            y.PoUstawieniu(s, true);
            y.Misja = new Misja(4321);
            double minOdl = 1e9; bool zauwazony = false;
            for (int i = 0; i < 240 * 120; i++)
            {
                Ster(s); y.Krok(Dt, s); s.Krok(Dt);
                foreach (var w in y.Wrogowie) if (w.Jest) minOdl = Math.Min(minOdl, (w.P - s.Poz).Dl);
                foreach (var m in y.Meldunki) if (m.Contains("myśliwce")) zauwazony = true;
            }
            int ataki = y.Wrogowie[0].Ataki + y.Wrogowie[1].Ataki;
            Console.WriteLine($"    meldunki: {string.Join(" | ", y.Meldunki.GetRange(Math.Max(0, y.Meldunki.Count - 6), Math.Min(6, y.Meldunki.Count)))}");
            S("meldunek o myśliwcach", zauwazony ? 1 : 0, 1, 1);
            S("ataków w 4 min (para)", ataki, 2, 30);
            S("najbliżej", minOdl, 10, 400, "m");
            S("trafień w nas", y.TrafienWNas, 1, 250);
            S("Zero nietrafione", y.TrafienWroga, 0, 0);

            // 2. strzelec: celuje idealnie w najbliższe Zero ≤500 m, seria 13/s, rozrzut 3 mrad; pociski z km
            s = new Samolot(geo, 50000);
            y = new Systemy { LosoweAwarie = false };
            s.UstawWPowietrzu(new W3(0, 3000 * Jedn.Ft, 0), 90 * Jedn.Deg, 140);
            y.PoUstawieniu(s, true);
            y.Misja = new Misja(4322);
            var los = new Random(5);
            var pociski = new System.Collections.Generic.List<Pocisk>();
            double ul = 0; int wystrz = 0;
            for (int i = 0; i < 300 * 120 && y.Zestrzelone == 0; i++)
            {
                Ster(s); y.Krok(Dt, s); s.Krok(Dt);
                Mysliwiec? cel = null; double best = 500;
                foreach (var w in y.Wrogowie)
                    if (w.Walczy && (w.P - s.Poz).Dl < best) { best = (w.P - s.Poz).Dl; cel = w; }
                if (cel != null)
                {
                    ul += 800.0 / 60 * Dt;
                    while (ul >= 1)
                    {
                        ul -= 1; wystrz++;
                        var r = cel.P - s.Poz;
                        double t = r.Dl / 860;
                        var kier = (r + (cel.Vw - s.V) * t + new W3(0, 4.9 * t * t, 0)).Norm();
                        kier = (kier + new W3(los.NextDouble() - 0.5, los.NextDouble() - 0.5, los.NextDouble() - 0.5) * 0.006).Norm();
                        pociski.Add(new Pocisk { P = s.Poz, V = s.V + kier * Km.V0 });
                    }
                }
                for (int k = pociski.Count - 1; k >= 0; k--)
                {
                    var p = pociski[k]; var a = p.P; p.Krok(Dt);
                    if (y.NaszPocisk(a, p.P) || p.T > 2) pociski.RemoveAt(k); else pociski[k] = p;
                }
            }
            Console.WriteLine($"    wystrzałów {wystrz}, trafień w Zero {y.TrafienWroga}, w nas {y.TrafienWNas}");
            S("trafienia w Zero", y.TrafienWroga, 3, 100000);
            S("zestrzelone przy obronie (≤5 min)", y.Zestrzelone, 1, 2);
            S("celność strzelca idealnego", wystrz > 0 ? 100.0 * y.TrafienWroga / wystrz : 0, 0.5, 60, "%");
        }
        finally { Systemy.WrogWymuszony = null; Systemy.WrogOdleglosc = 8000; }
    }
}
