using System;
using Mariner.Sim;

/// <summary>Rzucanie załogą (Sim/PostawaRzut.cs, 2026-12-26): stojący nie kładzie się w miejscu, tylko leci, uderza, turla się i wstaje;
/// oczy zawsze w kadłubie i bez skoków.</summary>
static class RzutTest
{
    public static int Bledy;
    const double Dt = 1.0 / 60;

    static void S(string co, double v, double min, double max, string j = "")
    {
        bool ok = v >= min && v <= max;
        if (!ok) Bledy++;
        Console.WriteLine($"  [{(ok ? "OK" : "!!")}] {co}: {v:F2} {j} (oczekiwane {min}…{max})");
    }

    /// <summary>Krok jak w grze (Gra.RuchCiala): lot osobno, stojący i leżący z kolizjami chodu.</summary>
    static W3 Krok(PostawaZalogi p, W3 f, W3 cm, Wnetrze wn, W3 st)
    {
        if (p.S == PostawaZalogi.Stan.Leci) return p.KrokLotu(Dt, f, W3.Zero, W3.Zero, cm, wn);
        var (dx, ds) = p.Krok(Dt, PostawaZalogi.Odczuwana(f, W3.Zero, W3.Zero, st - cm), false, st, wn);
        if (p.S == PostawaZalogi.Stan.Leci) return st;
        var (x, h, z) = wn.Ruch(st.X, st.Y, st.Z, dx, ds);
        p.Zatrzymane(dx != 0 && Math.Abs(x - st.X) < Math.Abs(dx) * 0.5, ds != 0 && Math.Abs(z - st.Z) < Math.Abs(ds) * 0.5);
        return new W3(x, h, z);
    }

    public static void Uruchom(Geometria geo)
    {
        var wn = new Wnetrze(geo.Wnetrze);
        if (!wn.Jest) return;
        var cm = new Samolot(geo, 50000).SrodekMasyModelu;
        foreach (var (opis, start, gx, gz, czas) in new[] {
            ("szarpnięcie w bok 1,2 g przez 0,25 s, pokład główny", new W3(0, 1.05, 13.6), 1.2, 0.0, 0.25),
            ("szarpnięcie do przodu 1,2 g przez 0,3 s, pokład główny", new W3(0.4, 1.05, 14.4), 0.0, -1.2, 0.3),
            ("szarpnięcie w bok 1,2 g przez 0,25 s, pokład lotniczy", new W3(0, 2.25, 4.6), 1.2, 0.0, 0.25),
            ("przechył 60° przez 3 s, pokład główny", new W3(-0.6, 1.05, 13.6), 1.5, 0.0, 3.0) })
        {
            var p = new PostawaZalogi(); var st = start; W3? oko0 = null;
            double skok = 0, droga = 0, tLezy = -1, tWstal = -1, przechyl = 0, lomot = 0, poza = 0; int uderzen = 0; string slad = "";
            for (int i = 0; i < 60 * 12; i++)
            {
                double t = i * Dt - 0.5; bool rzuca = t >= 0 && t < czas;
                var poprz = p.S; var stP = st;
                st = Krok(p, new W3(rzuca ? -gx * Jedn.G : 0, Jedn.G, rzuca ? -gz * Jedn.G : 0), cm, wn, st);
                var oko = p.OczyRzuconego(st, 1.62);
                if (oko0 is W3 oo && poprz == p.S && (oko - oo).Dl > 0.16) Console.WriteLine($"    skok {t:F2} {p.S} {oo} {oko}");
                if (oko0 is W3 o && poprz == p.S) skok = Math.Max(skok, (oko - o).Dl);   // zmianę stanu wygładza gra (oczyDojscie)
                oko0 = oko;
                droga = Math.Max(droga, Math.Sqrt(Math.Pow(st.X - start.X, 2) + Math.Pow(st.Z - start.Z, 2)));
                przechyl = Math.Max(przechyl, Math.Acos(Math.Clamp(p.Cialo.Obroc(new W3(0, 1, 0)).Y, -1, 1)) / Jedn.Deg);
                if (p.S != PostawaZalogi.Stan.Stoi && wn.PolSzer(oko.Z, oko.Y) < Math.Abs(oko.X)) poza++;
                if (p.S != PostawaZalogi.Stan.Stoi && wn.Podloga(oko.X, oko.Z, oko.Y) is null) poza++;
                if (p.Lomot > 0) { uderzen++; lomot = Math.Max(lomot, p.Lomot); p.Lomot = 0; }
                if (p.S == PostawaZalogi.Stan.Upadl && tLezy < 0 && t > 0) tLezy = t;
                if (p.S == PostawaZalogi.Stan.Stoi && tLezy > 0 && tWstal < 0) tWstal = t;
                if (t >= 0 && t < 4 && i % 12 == 6) slad += $" {t:F1}s:{p.S.ToString()[0]} oko {oko.X:F2}/{oko.Y - start.Y:F2}/{oko.Z:F2} {Math.Acos(Math.Clamp(p.Cialo.Obroc(new W3(0, 1, 0)).Y, -1, 1)) / Jedn.Deg:F0}°;";
            }
            Console.WriteLine($"  {opis}:\n   {slad}");
            S("przeleciał, przeturlał się", droga, start.Y > 2 ? 0.3 : 0.5, 6, "m");   // pokład lotniczy jest wąski: odbija się od burty
            S("przewrócił się (największe odchylenie ciała)", przechyl, 60, 181, "°");
            S("uderzeń o kadłub", uderzen, 1, 12); S("najmocniejsze uderzenie", lomot, 1.5, 8, "m/s");
            S("najpierw leci, dopiero potem leży", tLezy, 0.5, czas + 3, "s"); S("wstał", tWstal, tLezy + 1, tLezy + 6, "s");
            S("oczy: największy ruch na klatkę 1/60 s", skok, 0, 0.17, "m"); S("oczy poza kadłubem albo pod podłogą (klatek)", poza, 0, 0);
        }
        foreach (bool lim in new[] { false, true })
        {   // stawy: postać widziana z boku, rzucana w 40 kierunkach; bez limitów tylko do porównania
            var los = new Random(8); int klatek = 0, zle = 0, wKadlubie = 1; double max = 0, kosc = 0, drzy = 0, drzyMax = 0; int punktow = 0, drzacych = 0; var sw = new System.Diagnostics.Stopwatch();
            for (int k = 0; k < 40; k++)
            {
                var st = new W3(0, 1.05, 13.8); double kat = los.NextDouble() * Math.Tau, yaw = los.NextDouble() * Math.Tau;
                var p = new PostawaZalogi(); var r = new RagdollZalogi { Limity = lim }; r.ZPostawy(st, yaw); bool rusza = false;
                for (int i = 0; i < 180; i++)
                {
                    double g = i is > 10 and < 28 ? 1.4 * Jedn.G : 0; var f = new W3(-Math.Cos(kat) * g, Jedn.G, -Math.Sin(kat) * g);
                    st = Krok(p, f, cm, wn, st);
                    if (p.S == PostawaZalogi.Stan.Stoi) { if (rusza) break; continue; }
                    rusza = true; bool lezy = p.S == PostawaZalogi.Stan.Upadl;
                    sw.Start(); r.Krok(Dt, -f, lezy ? st + new W3(0, 0.16, 0) : p.Srodek, lezy ? 0.06 : 0.25, null, wn); var rys = r.DoRysowania(); sw.Stop();
                    klatek++; double prz = r.Przekroczenie(); if (prz > 15) zle++; max = Math.Max(max, prz);
                    foreach (var (a, b, l) in new[] { (RagdollZalogi.BiodroL, RagdollZalogi.KolanoL, 0.45), (RagdollZalogi.KolanoP, RagdollZalogi.StopaP, 0.45) }) kosc = Math.Max(kosc, Math.Abs((r.P[a] - r.P[b]).Dl - l));
                    foreach (var q in r.P) if (!(Math.Abs(q.X) <= wn.PolSzer(q.Z, q.Y) + 0.02)) wKadlubie = 0;
                }
                // potem leży 3 s nieprzytomny; w ostatniej sekundzie droga minus przesunięcie = drganie (powolne układanie się jest w porządku)
                W3[] pp = r.DoRysowania(), p0 = pp; var droga = new double[RagdollZalogi.Ile];
                for (int i = 0; i < 180; i++)
                {
                    r.Krok(Dt, new W3(0, -Jedn.G, 0), st + new W3(0, 0.16, 0), 0.06, null, wn); var rys = r.DoRysowania();
                    if (i < 120) p0 = rys; else for (int q = 0; q < rys.Length; q++) droga[q] += (rys[q] - pp[q]).Dl;
                    pp = rys;
                }
                for (int q = 0; q < pp.Length; q++) { double m = 1000 * (droga[q] - (pp[q] - p0[q]).Dl) / 60; drzy += m; punktow++; if (m > 3) drzacych++; drzyMax = Math.Max(drzyMax, m); }
            }
            Console.WriteLine($"  stawy, {(lim ? "z limitami" : "bez limitów")}: poza zakresem o ponad 15° {100.0 * zle / klatek:F0}% klatek, najwięcej {max:F0}°, kości ±{kosc:F2} m, leżący drży {drzy / punktow:F1} (ponad 3: {100.0 * drzacych / punktow:F0}% punktów, najgorszy {drzyMax:F0}) mm/klatkę, {sw.Elapsed.TotalMilliseconds / klatek:F3} ms");
            if (!lim) continue;
            S("stawy poza zakresem o ponad 15° (ułamek klatek)", (double)zle / klatek, 0, 0.05); S("kości trzymają długość", kosc, 0, 0.12, "m"); S("ragdoll w kadłubie (1)", wKadlubie, 1, 1);
            S("leżący nie drga", drzy / punktow, 0, 1.5, "mm/klatkę"); S("koszt na klatkę", sw.Elapsed.TotalMilliseconds / klatek, 0, 0.25, "ms");
        }
        {   // różne miejsca i kierunki: nikt się nie klinuje, oczy nie wychodzą
            var los = new Random(5); int nieWstal = 0, poza = 0, n = 0; double najdl = 0;
            for (int k = 0; k < 150; k++)
            {
                double s0 = 3.3 + los.NextDouble() * 12.5, kat = los.NextDouble() * Math.Tau, sila = 1 + los.NextDouble() * 1.5;
                if (wn.Podloga(0, s0, s0 < 7.1 ? 2.6 : 1.1) is not double fl || wn.WolneMiejsce(0, fl + 0.3, s0) is not W3 st) continue;
                var p = new PostawaZalogi(); n++; int i = 0;
                for (; i < 60 * 14; i++)
                {
                    double g = i is > 10 and < 40 ? sila * Jedn.G : 0;
                    st = Krok(p, new W3(-Math.Cos(kat) * g, Jedn.G * (g > 0 ? 0.6 : 1), -Math.Sin(kat) * g), cm, wn, st);
                    var oko = p.OczyRzuconego(st, 1.62);
                    if (p.S != PostawaZalogi.Stan.Stoi && wn.PolSzer(oko.Z, oko.Y) < Math.Abs(oko.X) - 0.001) { poza++; Console.WriteLine($"    {k} {i} {p.S} oko {oko} polszer {wn.PolSzer(oko.Z, oko.Y):F3} srodek {p.Srodek} podn {p.Podnoszenie:F2}"); }
                    if (i > 60 && p.S == PostawaZalogi.Stan.Stoi) break;
                }
                if (p.S != PostawaZalogi.Stan.Stoi) nieWstal++;
                najdl = Math.Max(najdl, i * Dt);
            }
            Console.WriteLine($"  rzuty z {n} miejsc: najdłużej do wstania {najdl:F1} s");
            S("wszyscy w końcu wstają (nie wstało)", nieWstal, 0, 0); S("oczy poza poszyciem (klatek)", poza, 0, 0);
        }
    }
}
