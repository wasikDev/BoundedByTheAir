using System;
using Mariner.Sim;

/// <summary>Samolot na wodzie bez napędu: dryf z wiatrem, ustawianie się dziobem pod wiatr, kołysanie na fali; przyziemienie na fali.</summary>
static class WodaRuchTest
{
    const double Dt = 1.0 / 120;

    /// <summary>Bez silników, 5 min: średnia prędkość z wiatrem i w poprzek [kt] z ostatnich 2 min, odchylenie dziobu od wiatru, kołysanie.</summary>
    public static (double zWiatrem, double wBok, double odWiatru, double poch, double prze, double pion, double maxG, int ud) Dryf(Geometria geo, double wiatrKt, double zKier, double morze, double kursDeg, double czas = 300)
    {
        Ocean.UstawStan(morze);
        var s = new Samolot(geo, 50000); s.Wiatr.PredkoscKt = wiatrKt; s.Wiatr.ZKierunku = zKier; s.Wiatr.Turbulencja = 0;
        s.UstawNaWodzie(W3.Zero, kursDeg * Jedn.Deg);
        for (int k = 0; k < 2; k++) { s.Ster.Zaplon[k] = false; s.Ster.Przepustnica[k] = 0; s.Silniki[k].UstawObroty(0); }
        var d = new UderzeniaDna(); int ud = 0, n = 0; W3 p0 = default; double t0 = czas * 0.6, sp = 0, sr = 0, sy = 0, mp = 0, mg = 0, rozn = 0;
        for (int i = 0; i < 120 * czas; i++)
        {
            s.Krok(Dt); d.Krok(Dt, s.SilaWlasciwa.Y, s.NaWodzie, s.PoWodzieKt); if (d.Nowe > 0) ud++;
            if (i * Dt < t0) { p0 = s.Poz; continue; }
            s.Q.Katy(out double kurs, out double poch, out double prze); n++;
            sp += poch * poch; mp += poch; sr += prze * prze; sy += s.V.Y * s.V.Y; mg = Math.Max(mg, s.Nz);
            rozn += Math.Abs(Math.IEEERemainder(kurs / Jedn.Deg - zKier, 360));
        }
        double T = czas - t0, a = zKier * Jedn.Deg; var dp = s.Poz - p0;
        double z = (-Math.Sin(a) * dp.X + Math.Cos(a) * dp.Z) / T / Jedn.Kt, b = (Math.Cos(a) * dp.X + Math.Sin(a) * dp.Z) / T / Jedn.Kt;
        return (z, b, rozn / n, Math.Sqrt(sp / n - mp / n * (mp / n)) / Jedn.Deg, Math.Sqrt(sr / n) / Jedn.Deg, Math.Sqrt(sy / n), mg, ud);
    }

    public static void Uruchom(Geometria geo, Action<string, bool, string> spr)
    {
        foreach (var (kt, z, morze, od, min, max) in new[] { (12.0, 70.0, 1.0, 0.0, 0.6, 1.8), (28.0, 40.0, 1.8, 90.0, 1.8, 4.0) })
        {
            var r = Dryf(geo, kt, z, morze, z + od, 150);
            spr($"wiatr {kt:F0} kt: samolot dryfuje z wiatrem", r.zWiatrem >= min && r.zWiatrem <= max && Math.Abs(r.wBok) < 0.6, $"{r.zWiatrem:F2} kt z wiatrem, {r.wBok:F2} kt w bok");
            spr($"wiatr {kt:F0} kt: sam ustawia się dziobem pod wiatr", r.odWiatru < 15, $"odchylenie {r.odWiatru:F0}°");
        }
        {   // początek misji w burzy: kotwica trzyma na wolnych obrotach, dziób klaszcze o fale, szyba sucha; gaz wybiera kotwicę
            Ocean.UstawStan(2.6);
            var s = new Samolot(geo, 50000); var y = new Systemy { LosoweAwarie = false }; var n = new NurekDziobu();
            s.Wiatr.PredkoscKt = 28; s.Wiatr.ZKierunku = 40; s.Wiatr.Turbulencja = 1.4;
            s.UstawNaWodzie(W3.Zero, 40 * Jedn.Deg); s.ZakotwiczPrzedLotem(); y.PoUstawieniu(s, false);
            double kx = s.KotwicaX, kz = s.KotwicaZ, maxT = 0, maxOdl = 0; int klas = 0; double kil = 0, ciag = 0;
            foreach (var st in geo.Kadlub.Stacje) if (st.Z <= NurekDziobu.Stacja) kil = st.Kil;
            for (int i = 0; i < 120 * 120; i++)
            {
                y.Krok(Dt, s); s.Krok(Dt); maxT = Math.Max(maxT, s.KotwicaNapiecie); ciag = Math.Max(ciag, s.Silniki[0].CiagN);
                maxOdl = Math.Max(maxOdl, Math.Sqrt(Math.Pow(s.Poz.X - s.KotwicaX, 2) + Math.Pow(s.Poz.Z - s.KotwicaZ, 2)));
                var d = s.Poz + s.Q.Obroc(new W3(0, kil, NurekDziobu.Stacja) - s.SrodekMasyModelu);
                n.Krok(Dt, Ocean.Wysokosc(d.X, d.Z, s.Czas) - d.Y); if (n.Nowe > 0) klas++;
            }
            double ruch = Math.Sqrt(Math.Pow(s.KotwicaX - kx, 2) + Math.Pow(s.KotwicaZ - kz, 2));
            spr("start w burzy: kotwica trzyma", s.KotwicaOp && ruch < 3 && maxOdl < Samolot.KotwicaLina + 12, $"przesunięta {ruch:F1} m, samolot do {maxOdl:F0} m od kotwicy, lina do {maxT / 1000:F1} kN, ciąg na wolnych {ciag:F0} N");
            spr("na kotwicy fale klaszczą o dziób", klas is >= 10 and <= 70, $"{klas} w 2 min");
            spr("na kotwicy w wietrze szyba nie zalewa się sama", y.Mokro < 0.3, $"{y.Mokro:F2}, IAS {s.IasKt:F0} kt");
            y.K.Ustaw(Kabina.I("PRZEP_L"), 0.5f); y.K.Ustaw(Kabina.I("PRZEP_P"), 0.5f); double tG = -1; bool meld = false;
            for (int i = 0; i < 120 * 15 && !meld; i++) { y.Krok(Dt, s); s.Krok(Dt); if (!s.KotwicaOp && tG < 0) tG = i * Dt; meld = y.Meldunki.Contains("Kotwica wybrana, samolot swobodny."); }
            spr("gaz wybiera kotwicę", !s.KotwicaOp && meld, $"po {tG:F1} s");
        }
        foreach (double morze in new[] { 1.0, 1.8 })
        {   // wodowanie: przyziemienie i dobieg dają osobne uderzenia
            Ocean.UstawStan(morze);
            var s = new Samolot(geo, 46000); s.Wiatr.PredkoscKt = 12; s.Wiatr.ZKierunku = 70; s.Wiatr.Turbulencja = 0.6; var d = new UderzeniaDna();
            s.UstawWPowietrzu(new W3(0, 25, 0), 70 * Jedn.Deg, 88); s.Ster.Klapy = s.KlapyKat = 1; double calka = 0, maks = 0, g = 0; int n = 0; bool dotknal = false;
            for (int i = 0; i < 120 * 60; i++)
            {
                s.Q.Katy(out _, out double poch, out double pr); if (s.NaWodzie) dotknal = true;
                double cel = dotknal ? 4 : Math.Clamp(4 + 2.2 * (-1.0 - s.Vy), 0, 8);
                calka = Math.Clamp(calka + 0.03 * (cel - poch / Jedn.Deg) * Dt, -0.6, 0.6);
                s.Ster.Pochylenie = Math.Clamp(0.25 * (cel - poch / Jedn.Deg) + calka - 2.0 * s.Om.X, -1, 1); s.Ster.Przechylenie = Math.Clamp(-1.5 * pr + 0.8 * s.Om.Z, -1, 1); s.Ster.Kierunek = Math.Clamp(-2 * s.Om.Y, -1, 1);
                s.Ster.Przepustnica[0] = s.Ster.Przepustnica[1] = dotknal ? 0.05 : 0.25;
                s.Krok(Dt); d.Krok(Dt, s.SilaWlasciwa.Y, s.NaWodzie, s.PoWodzieKt); g = Math.Max(g, s.GDnaKadluba);
                if (d.Nowe > 0) { n++; maks = Math.Max(maks, d.Nowe); }
            }
            spr($"wodowanie, morze {morze:F1}: seria uderzeń o fale", dotknal && n >= 4 && maks > 0.4, $"{n} uderzeń, najmocniejsze {maks:F2}, dno {g:F1} g, na końcu {s.PoWodzieKt:F1} kt po wodzie");
        }
        foreach (var (nazwa, d) in new[] { ("huk dna", Mariner.Audio.Synteza.HukDna()), ("chlust na szyby", Mariner.Audio.Synteza.ChlustSzyba()) })
        {
            double m = 0; foreach (var v in d) m = Math.Max(m, float.IsNaN(v) ? 9 : Math.Abs(v));
            spr($"dźwięk {nazwa}: poprawny, wygasa", m is > 0.8 and < 1 && Math.Abs(d[^1]) < 0.02, $"szczyt {m:F2}, koniec {Math.Abs(d[^1]):F3}");
        }
        Ocean.UstawStan(1.0);
    }

    public static void Tabela(Geometria geo)
    {
        Console.WriteLine(" wiatr morze kurs-wiatr | z wiatrem  w bok kt | od wiatru ° | poch prze ° RMS | Vy RMS | Nz max | uderzenia");
        var w = new (double, double, double, double)[] { (0, 70, 0.01, 0), (0, 70, 1, 0), (0, 70, 1.8, 0), (0, 70, 1.8, 90), (12, 70, 0.01, 0), (12, 70, 1, 0), (12, 70, 1, 90), (28, 70, 0.01, 0), (28, 40, 1.8, 0), (28, 40, 1.8, 90), (28, 40, 1.8, 180) };
        // morze jest wspólne dla procesu (Ocean.Fale), więc przypadki idą po kolei
        string? czesc = Environment.GetEnvironmentVariable("CZESC"); int nr = 0;   // np. 1/4: równolegle w kilku procesach
        foreach (var (k, z, m, o) in w)
        {
            if (czesc != null && nr++ % (czesc[2] - '0') != czesc[0] - '0') continue;
            var r = Dryf(geo, k, z, m, z + o, 200);
            Console.WriteLine($"{k,5:F0} {m,5:F2} {o,5:F0} | {r.zWiatrem,6:F2} {r.wBok,6:F2} | {r.odWiatru,5:F0} | {r.poch,5:F2} {r.prze,5:F2} | {r.pion,5:F2} | {r.maxG,5:F2} | {r.ud}");
        }
        Ocean.UstawStan(1.0);
    }
}
