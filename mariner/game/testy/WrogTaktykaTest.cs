// Taktyka pary A6M (Sim/Mysliwiec.cs): kierunki ataku, szyk/kleszcze/rozdzielne, umiejętności, reakcja na ogień obrony.
// Kilka ziaren po 4 min: bez obrony (celność jak dotąd, różne kierunki, kleszcze naraz z dwóch burt) i z „idealnym” strzelcem
// (presja, płoszenie, kierunki pod ogniem wybierane rzadziej). dotnet run -c Release -- wrog_taktyka
using System;
using System.Collections.Generic;
using Mariner.Sim;

static class WrogTaktykaTest
{
    const double Dt = 1.0 / 120;

    static void S(string co, double v, double min, double max, string j = "")
    {
        bool ok = v >= min && v <= max;
        if (!ok) WrogTest.Bledy++;
        Console.WriteLine($"  [{(ok ? "OK" : "!!")}] {co}: {v:F2} {j} (oczekiwane {min}…{max})");
    }

    static void Ster(Samolot s)
    {
        s.Q.Katy(out _, out double poch, out double prze);
        s.Ster.Pochylenie = Math.Clamp(0.15 * (1 - poch / Jedn.Deg) - 2.0 * s.Om.X, -1, 1);
        s.Ster.Przechylenie = Math.Clamp(-1.5 * prze + 0.8 * s.Om.Z, -1, 1);
        s.Ster.Kierunek = Math.Clamp(3 * s.Beta, -1, 1);
    }

    public static void Uruchom(Geometria geo)
    {
        Systemy.WrogWymuszony = 5;
        Systemy.WrogOdleglosc = 5000;
        try
        {
            var rodzaje = new int[6]; var taktyki = new int[3];
            int pociski = 0, trafienia = 0, ataki = 0, kleszczeRazem = 0, kleszczeProb = 0, okrzyki = 0;
            double umMin = 1, umMax = 0;
            int[] ziarna = { 11, 23, 37, 41, 53, 67, 201, 202, 203, 204, 205, 206 };
            // TAKTYKA_ZIARNA="101,102,…": inne walki (6 ziaren dawało tak duży rozrzut, że każda drobna zmiana lotu mogła zapalić test; od 2026-12-22 jest 12)
            if (Environment.GetEnvironmentVariable("TAKTYKA_ZIARNA") is { Length: > 0 } inne) ziarna = Array.ConvertAll(inne.Split(','), int.Parse);
            foreach (int z in ziarna)
            {
                Systemy.ZiarnoWrogow = z;
                var s = new Samolot(geo, 50000);
                var y = new Systemy { LosoweAwarie = false };
                s.UstawWPowietrzu(new W3(0, 3000 * Jedn.Ft, 0), 90 * Jedn.Deg, 140);
                y.PoUstawieniu(s, true);
                y.Misja = new Misja(5000 + z);
                var poprz = new EtapWroga[2]; var startProw = new List<double>(); var startKleszczy = new List<double>();
                for (int i = 0; i < 240 * 120; i++)
                {
                    Ster(s); y.Krok(Dt, s); s.Krok(Dt);
                    for (int k = 0; k < 2; k++)
                    {
                        var w = y.Wrogowie[k];
                        if (w.Etap == EtapWroga.Atak && poprz[k] != EtapWroga.Atak)
                        {
                            rodzaje[(int)w.Atak]++;
                            if (k == 0) { taktyki[(int)w.Taktyka]++; startProw.Add(i * Dt); }
                            else if (w.Taktyka == TaktykaPary.Kleszcze) startKleszczy.Add(i * Dt);
                        }
                        poprz[k] = w.Etap;
                    }
                }
                // razem = prowadzący ruszył do 6 s przed skrzydłowym albo po nim (skrzydłowy bywa pierwszy o jeden krok)
                kleszczeProb += startKleszczy.Count;
                foreach (double t in startKleszczy) if (startProw.Exists(p => Math.Abs(p - t) < 6)) kleszczeRazem++;
                foreach (var w in y.Wrogowie) { ataki += w.Ataki; umMin = Math.Min(umMin, w.Umiejetnosc); umMax = Math.Max(umMax, w.Umiejetnosc); }
                pociski += y.PociskowWroga; trafienia += y.TrafienWNas;
                foreach (var m in y.Meldunki) if (m.Contains("atakuj")) okrzyki++;
            }
            Console.WriteLine($"    rodzaje ataków: {string.Join(", ", Array.ConvertAll(new[] { 0, 1, 2, 3, 4, 5 }, i => $"{(RodzajAtaku)i} {rodzaje[i]}"))}");
            Console.WriteLine($"    taktyki prowadzącego: szyk {taktyki[0]}, kleszcze {taktyki[1]}, rozdzielne {taktyki[2]}; kleszcze skrzydłowego {kleszczeProb} (razem ≤6 s: {kleszczeRazem})");
            Console.WriteLine($"    bez obrony, {ziarna.Length}×4 min: pocisków {pociski}, trafień {trafienia} ({100.0 * trafienia / Math.Max(1, pociski):F1}%), ataków {ataki}, na atak {(double)trafienia / Math.Max(1, ataki):F1}");
            S("celność Zero bez obrony", 100.0 * trafienia / Math.Max(1, pociski), 16, 28, "%");   // od 2026-12-25 strzela też z bliska (150–400 m), wcześniej 11…19
            int rozne = 0; foreach (var r in rodzaje) if (r > 0) rozne++;
            S("różnych kierunków ataku", rozne, 5, 6);
            S("kleszcze użyte", taktyki[1], 1, 1000);
            S("szyk użyty", taktyki[0], 1, 1000);
            S("kleszcze: obaj ruszają razem", kleszczeProb > 0 ? (double)kleszczeRazem / kleszczeProb : 0, 0.6, 1);
            S("okrzyki o nalocie", okrzyki, ataki / 2, 1000);
            S("rozrzut umiejętności pilotów", umMax - umMin, 0.3, 1);

            // pod ogniem: idealny strzelec (jak w teście wrog) — presja, płoszenie, kierunki pod ogniem rzadziej
            int przerwane = 0, atakiO = 0; double wagaMin = 1; int trafNasO = 0, pociskiO = 0;
            foreach (int z in ziarna)
            {
                Systemy.ZiarnoWrogow = z;
                var s = new Samolot(geo, 50000);
                var y = new Systemy { LosoweAwarie = false };
                s.UstawWPowietrzu(new W3(0, 3000 * Jedn.Ft, 0), 90 * Jedn.Deg, 140);
                y.PoUstawieniu(s, true);
                y.Misja = new Misja(5000 + z);
                var los = new Random(z);
                var lista = new List<Pocisk>();
                double ul = 0;
                var poprz = new EtapWroga[2];
                for (int i = 0; i < 240 * 120; i++)
                {
                    Ster(s); y.Krok(Dt, s); s.Krok(Dt);
                    Mysliwiec? cel = null; double best = 700;
                    foreach (var w in y.Wrogowie) if (w.Walczy && (w.P - s.Poz).Dl < best) { best = (w.P - s.Poz).Dl; cel = w; }
                    if (cel != null)
                    {
                        ul += 800.0 / 60 * Dt;
                        while (ul >= 1)
                        {
                            ul -= 1;
                            var r = cel.P - s.Poz; double t = r.Dl / 860;
                            var kier = (r + (cel.Vw - s.V) * t + new W3(0, 4.9 * t * t, 0)).Norm();
                            kier = (kier + new W3(los.NextDouble() - 0.5, los.NextDouble() - 0.5, los.NextDouble() - 0.5) * 0.03).Norm();
                            lista.Add(new Pocisk { P = s.Poz, V = s.V + kier * Km.V0 });
                        }
                    }
                    for (int k = lista.Count - 1; k >= 0; k--)
                    {
                        var p = lista[k]; var a = p.P; p.Krok(Dt);
                        if (y.NaszPocisk(a, p.P) || p.T > 2.5) lista.RemoveAt(k); else lista[k] = p;
                    }
                    for (int k = 0; k < 2; k++)
                    {
                        var w = y.Wrogowie[k];
                        if (poprz[k] == EtapWroga.Atak && w.Etap == EtapWroga.Odejscie && (w.P - s.Poz).Dl > 300) przerwane++;
                        poprz[k] = w.Etap;
                    }
                }
                foreach (var w in y.Wrogowie) { atakiO += w.Ataki; foreach (var g in w.WagaAtaku) wagaMin = Math.Min(wagaMin, g); }
                trafNasO += y.TrafienWNas; pociskiO += y.PociskowWroga;
            }
            Console.WriteLine($"    pod ogniem: ataków {atakiO}, przerwanych z daleka {przerwane}, najmniejsza waga kierunku {wagaMin:F2}, trafień w nas {trafNasO} z {pociskiO} ({100.0 * trafNasO / Math.Max(1, pociskiO):F1}%)");
            S("przerwane naloty pod ogniem", przerwane, 1, 1000);
            S("kierunek pod ogniem rzadziej (waga)", wagaMin, 0.25, 0.9);
            S("trafień na nalot pod ogniem < bez obrony", (double)trafNasO / Math.Max(1, atakiO), 0, 0.95 * trafienia / Math.Max(1, ataki));   // 48 walk: ok. 0,83; próbka 12 walk do 0,91
        }
        finally { Systemy.ZiarnoWrogow = null; Systemy.WrogWymuszony = null; Systemy.WrogOdleglosc = 8000; }
    }
}
