using System;
using System.Linq;
using Mariner.Sim;

/// <summary>Rany załogi (Sim/ZdrowieZalogi.cs, RanyZalogi.Skutek, 2026-12-22): czas do omdlenia i śmierci z wykrwawienia, opatrunek
/// i przebudzenie, przeciążenie, pakowanie do sieci, rozkład trafień i osuwanie się omdlałego (RagdollZalogi).</summary>
static class RanyTest
{
    public static int Bledy;
    static void S(string co, double v, double min, double max, string j = "")
    {
        bool ok = v >= min && v <= max;
        if (!ok) Bledy++;
        Console.WriteLine($"  [{(ok ? "OK" : "!!")}] {co}: {v:F2} {j} (oczekiwane {min}…{max})");
    }

    public static void Uruchom(Geometria geo)
    {
        Console.WriteLine("== Rany załogi ==");
        const double dt = 1.0 / 60;
        // ciężka rana nogi bez pomocy
        var z = new ZdrowieZalogi(); z.Zran(CzescCiala.NogaL, 2, true, new Random(1));
        double t = 0, tO = -1; bool byl = false;
        while (!z.Zabity && t < 1200) { z.Krok(dt, 1); t += dt; if (z.Krew < 0.6 && !byl) { byl = true; tO = t; } }
        S("ciężka rana nogi: omdlenie po", tO / 60, 2, 4, "min"); S("…śmierć po", t / 60, 4, 7, "min");
        // omdlały z wykrwawienia, opatrzony: budzi się
        z = new ZdrowieZalogi(); z.Zran(CzescCiala.NogaL, 2, true, new Random(1));
        while (z.Krew > 0.55) z.Krok(dt, 1);
        S("przy krwi 0,55 nieprzytomny", z.Sprawny ? 0 : 1, 1, 1); S("siła na sterach nieprzytomnego", z.SilaRak, 0, 0);
        S("opatrzona noga", z.Opatrz(), 5, 5); S("drugi raz nie ma czego", z.Opatrz(), -1, -1);
        t = 0; while (!z.Sprawny && t < 300) { z.Krok(dt, 1); t += dt; }
        S("po opatrunku budzi się po", t, 5, 40, "s");
        for (int i = 0; i < 6000; i++) z.Krok(dt, 1);
        S("krew po odpoczynku", z.Krew, 0.79, 0.81); S("chód z opatrzoną ciężką raną", z.Chod, 0.3, 0.5);
        // przeciążenie
        z = new ZdrowieZalogi(); for (int i = 0; i < 1800; i++) z.Krok(dt, 3.0); S("30 s przy 3 g: przytomny", z.Sprawny ? 1 : 0, 1, 1);
        t = 0; while (z.Sprawny && t < 60) { z.Krok(dt, 4.5); t += dt; } S("4,5 g: traci przytomność po", t, 5, 12, "s");
        t = 0; while (!z.Sprawny && t < 60) { z.Krok(dt, 1); t += dt; } S("…i budzi się po", t, 2, 10, "s");
        // lekka rana nie wyklucza z gry
        z = new ZdrowieZalogi(); z.Zran(CzescCiala.RekaP, 1, true, new Random(3)); S("lekka rana ręki: siła na sterach", z.SilaRak, 0.8, 0.95);
        // sieć
        z.Rana[0] = 3; z.Krwawi[0] = true; z.Opatrzona[4] = true; z.Krew = 0.7; z.Nieprzytomny = true; z.Zamroczenie = 0.4;
        var y = new ZdrowieZalogi(); y.Rozpakuj(z.Bajty());
        S("pakowanie: ten sam stan", y.Bajty().SequenceEqual(z.Bajty()) && y.Rana.SequenceEqual(z.Rana) && y.Krwawi.SequenceEqual(z.Krwawi) && y.Nieprzytomny && Math.Abs(y.Krew - 0.7) < 0.01 ? 1 : 0, 1, 1);
        // rozkład: 7,7 mm przez siedzącego (tor w jego stronę z rozrzutem ±0,4 m)
        foreach (bool siedzi in new[] { true, false })
        {
            var los = new Random(5); int traf = 0, zab = 0, omdl = 0; var cz = new int[7]; int n = 60000;
            var (d, g) = siedzi ? RanyZalogi.CialoSiedzacy(new W3(0, 3.3, 3)) : RanyZalogi.Cialo(new W3(0, 2.1, 6));
            for (int i = 0; i < n; i++)
            {
                double kat = los.NextDouble() * Math.Tau; var k = new W3(Math.Cos(kat), 0, Math.Sin(kat));
                var cel = d + (g - d) * los.NextDouble() + new W3(-k.Z, 0, k.X) * (los.NextDouble() * 0.8 - 0.4);
                var (st, c) = RanyZalogi.Skutek(cel - k * 1.0, k, RodzajBroni.Km77, d, g, los, siedzi);
                if (st == 0) continue;
                traf++; cz[(int)c]++; var h = new ZdrowieZalogi(); if (h.Zran(c, st, true, los)) zab++; if (h.Nieprzytomny) omdl++;
            }
            Console.WriteLine($"  {(siedzi ? "siedzący" : "stojący")}: {string.Join(", ", cz.Select((v, i) => $"{ZdrowieZalogi.Nazwy[i]} {100.0 * v / traf:F0}%"))}; omdlenia od razu {100.0 * omdl / traf:F0}%");
            S("każda część ciała bywa trafiona", cz.Min() / (double)traf, 0.03, 0.3); S("lewo i prawo po równo (nogi)", cz[5] / (double)cz[6], 0.9, 1.1);
            S("jeden pocisk 7,7 nie zabija od razu", zab, 0, 0); S("omdlenia od razu", omdl / (double)traf, 0.03, 0.30);
        }
        // osuwanie się omdlałego na pokładzie lotniczym
        var wn = new Wnetrze(geo.Wnetrze); var stopy = new W3(0, 2.25, 4.6); int zleKolana = 0; double maxH = 0;
        for (int proba = 0; proba < 12; proba++)
        {
            var r = new RagdollZalogi(); r.ZPostawy(stopy, proba);
            double kat = proba * Math.Tau / 12;
            r.ZPozy((W3[])r.P.Clone(), new W3(Math.Cos(kat), 0, Math.Sin(kat)) * 0.7);
            double h03 = 0;
            for (int i = 0; i < 300; i++) { r.Krok(dt, new W3(0, -Jedn.G, 0), stopy + new W3(0, 0.16, 0), 0.002 + 0.03 * Math.Clamp((r.Wiek - 0.7) / 1.5, 0, 1), null, wn); if (i == 12) h03 = r.P[RagdollZalogi.Glowa].Y - stopy.Y; }
            if (proba == 0) S("omdlenie: po 0,2 s głowa jeszcze wysoko", h03, 1.2, 1.7, "m");
            maxH = Math.Max(maxH, r.P[RagdollZalogi.Glowa].Y - stopy.Y);
            var przod = W3.Cross(r.P[RagdollZalogi.Kark] - r.P[RagdollZalogi.Miednica], r.P[RagdollZalogi.BarkP] - r.P[RagdollZalogi.BarkL]).Norm();
            if (W3.Dot(r.P[RagdollZalogi.KolanoL] - (r.P[RagdollZalogi.BiodroL] + r.P[RagdollZalogi.StopaL]) * 0.5, przod) < -0.06) zleKolana++;
        }
        S("po 5 s głowa najwyżej", maxH, 0.05, 0.6, "m"); S("kolana wygięte do tyłu", zleKolana, 0, 1);
    }
}
