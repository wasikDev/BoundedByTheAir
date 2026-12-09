// Testy instalacji i kabiny (Systemy.cs, Kabina.cs) bez Godota: dotnet run -c Release -- systemy
using System;
using Mariner.Sim;

static class SystemyTest
{
    const double Dt = 1.0 / 120;
    public static int Bledy;

    static void S(string co, double v, double min, double max, string j = "")
    {
        bool ok = v >= min && v <= max;
        if (!ok) Bledy++;
        Console.WriteLine($"  [{(ok ? "OK" : "!!")}] {co}: {v:F2} {j} (oczekiwane {min}…{max})");
    }

    static (Samolot s, Systemy y) Nowy(Geometria geo, bool powietrze)
    {
        var s = new Samolot(geo, 50000);
        var y = new Systemy { LosoweAwarie = false };
        if (powietrze) s.UstawWPowietrzu(new W3(0, 3000 * Jedn.Ft, 0), 70 * Jedn.Deg, 140); else s.UstawNaWodzie(new W3(0, 0, 0), 70 * Jedn.Deg);
        y.PoUstawieniu(s, powietrze);
        return (s, y);
    }

    static void Krok(Samolot s, Systemy y, double sek, bool trzymaj = true)
    {
        for (int i = 0; i < sek * 120; i++)
        {
            if (trzymaj)
            {   // pilot trzyma skrzydła poziomo i lekkie wznoszenie na drążku
                s.Q.Katy(out _, out double poch, out double prze);
                s.Ster.Pochylenie = Math.Clamp(0.15 * (2 - poch / Jedn.Deg) - 2.0 * s.Om.X, -1, 1);
                s.Ster.Przechylenie = Math.Clamp(-1.5 * prze + 0.8 * s.Om.Z, -1, 1);
                s.Ster.Kierunek = Math.Clamp(-3 * s.Beta, -1, 1);
            }
            else s.Ster.Pochylenie = s.Ster.Przechylenie = s.Ster.Kierunek = 0;   // jak w grze: puste fotele = stery puszczone
            y.Krok(Dt, s);
            s.Krok(Dt);
        }
    }

    public static void Uruchom(Geometria geo)
    {
        if (Environment.GetEnvironmentVariable("AP_K") is string apk) { var p = apk.Split(','); Systemy.ApK1 = double.Parse(p[0], System.Globalization.CultureInfo.InvariantCulture); Systemy.ApK2 = double.Parse(p[1], System.Globalization.CultureInfo.InvariantCulture); }
        int I(string id) => Kabina.I(id);
        // 1. normalny lot: prądnice ładują, podciśnienie w normie, dźwignie z kabiny trafiają do fizyki
        var (s, y) = Nowy(geo, true);
        Krok(s, y, 20);
        S("napięcie szyny w locie", y.Napiecie, 27.5, 28.5, "V");
        S("podciśnienie w locie", y.Podcisnienie, 3.5, 5.0, "inHg");
        S("ciśnienie oleju w locie", y.CisnOleju[0], 60, 90, "psi");
        y.K.Ustaw(I("PRZEP_L"), 0.9f); Krok(s, y, 5);
        S("przepustnica L z kabiny w fizyce", s.Ster.Przepustnica[0], 0.89, 0.91);
        // 2. klapy elektryczne: DOWN przez 6 s, potem OFF — klapy stają w połowie drogi
        y.K.Ustaw(I("KLAPY"), 2); Krok(s, y, 6); y.K.Ustaw(I("KLAPY"), 1); double k1 = s.KlapyKat; Krok(s, y, 4);
        S("klapy ruszyły po DOWN (6 s)", k1, 0.3, 0.7);
        S("klapy stoją po OFF", Math.Abs(s.KlapyKat - k1), 0, 0.01);
        y.K.Ustaw(I("BEZP25_1"), 0); y.K.Ustaw(I("KLAPY"), 0); Krok(s, y, 4);
        S("klapy bez wyłącznika silnika nie chodzą", Math.Abs(s.KlapyKat - k1), 0, 0.01);
        y.K.Ustaw(I("BEZP25_1"), 1); Krok(s, y, 12);
        S("klapy schowane po skasowaniu wyłącznika", s.KlapyKat, 0, 0.02);
        // 3. chorągiewka przez osłonę
        y.K.Ustaw(I("CHOR_L"), 1); Krok(s, y, 1);
        S("chorągiewka bez podniesionej osłony nie działa", y.K.W[I("CHOR_L")], 0, 0);
        y.K.Ustaw(I("CHOR_OSL_L"), 1); y.K.Ustaw(I("CHOR_L"), 1); y.K.Ustaw(I("ZAP_L"), 0); Krok(s, y, 15);
        S("kąt łopat po chorągiewkowaniu", s.Silniki[0].Beta, 85, 90, "°");
        S("obroty lewego po chorągiewce", s.Silniki[0].ObrotySilnika, 0, 150);
        S("lewy stoi", y.Dziala[0] ? 1 : 0, 0, 0);
        // 4. wyciek oleju: bez reakcji silnik się zaciera w ciągu kilkunastu minut
        (s, y) = Nowy(geo, true);
        y.Wywolaj(Awaria.WyciekOlejuP, s);
        double tZat = -1;
        for (int k = 0; k < 20 * 60 && tZat < 0; k += 10) { Krok(s, y, 10); if (s.Silniki[1].Zatarty) tZat = k + 10; }
        S("wyciek oleju bez reakcji: zatarcie po", tZat / 60, 4, 16, "min");
        S("meldunki mechanika przy wycieku", y.Meldunki.Count, 2, 50);
        // 5. obie prądnice: akumulator się wyczerpuje, przyrządy elektryczne gasną
        (s, y) = Nowy(geo, true);
        y.Wywolaj(Awaria.PradnicaL, s); y.Wywolaj(Awaria.PradnicaP, s);
        Krok(s, y, 60);
        S("napięcie po minucie na akumulatorze", y.Napiecie, 20, 26, "V");
        for (int k = 0; k < 40; k++) Krok(s, y, 60, true);
        S("akumulator po 41 min z odbiornikami", y.Akumulator, 0, 0.05);
        S("przyrządy elektryczne bez prądu", y.PradDlaPrzyrzadow ? 1 : 0, 0, 0);
        // 6. zimny start na wodzie: mechanik uruchamia silniki
        (s, y) = Nowy(geo, false);
        y.ZimnyStart(s);
        Krok(s, y, 2, false);
        y.UruchomSilnik(0, s); Krok(s, y, 8, false);
        S("bez zapłonu silnik nie zaskakuje", y.Dziala[0] ? 1 : 0, 0, 0);
        y.K.Ustaw(I("ZAP_L"), 3); y.K.Ustaw(I("BEZP25_2"), 1);
        y.UruchomSilnik(0, s); Krok(s, y, 12, false);
        S("lewy pracuje po rozruchu", y.Dziala[0] ? 1 : 0, 1, 1);
        S("obroty jałowe po rozruchu", s.Silniki[0].ObrotySilnika, 450, 1100);
        // 7. autopilot trzyma kurs
        (s, y) = Nowy(geo, true);
        foreach (var (id, v) in new[] { ("AP_KLATKA_K", 1f), ("AP_KLATKA_H", 1f), ("AP_ZAWOR_1", 1.5f), ("AP_ZAWOR_2", 1.5f), ("AP_ZAWOR_3", 1.5f), ("AP_BLOKADA", 1f), ("AP", 1f) })
            y.K.Ustaw(I(id), v);
        y.K.Ustaw(I("KURS_AP"), 100);
        for (int k = 0; k < 12; k++)
        {
            Krok(s, y, 10, false);
            s.Q.Katy(out double kk, out double pp, out double rr);
            if (Environment.GetEnvironmentVariable("AP_DBG") != null) Console.WriteLine($"    t={k * 10 + 10} kurs {kk / Jedn.Deg:F0} poch {pp / Jedn.Deg:F1} prze {rr / Jedn.Deg:F1} wys {s.Poz.Y / Jedn.Ft:F0} ias {s.IasKt:F0} drazek {s.Ster.Pochylenie:F2} lotki {s.Ster.Przechylenie:F2}");
        }
        s.Q.Katy(out double kurs, out _, out double prze);
        S("autopilot włączony", y.ApWlaczony ? 1 : 0, 1, 1);
        S("autopilot: kurs po 2 min (cel 100°)", kurs / Jedn.Deg, 92, 108, "°");
        S("autopilot: przechylenie", Math.Abs(prze / Jedn.Deg), 0, 8, "°");
        S("autopilot: wysokość utrzymana", s.Poz.Y / Jedn.Ft, 2600, 3500, "ft");
        // 8. regulator: rozbieganie i ratunek stałym skokiem
        (s, y) = Nowy(geo, true);
        y.K.Ustaw(I("PRZEP_L"), 0.85f); y.K.Ustaw(I("OBR_L"), 0.7f);
        y.Wywolaj(Awaria.RegulatorL, s); Krok(s, y, 15);
        S("rozbiegane obroty", s.Silniki[0].ObrotySilnika, 2900, 4000);
        y.K.Ustaw(I("SMIG_TRYB_L"), 0); Krok(s, y, 3); y.K.Ustaw(I("SMIG_TRYB_L"), 1); Krok(s, y, 5);
        S("po DEC RPM i stałym skoku", s.Silniki[0].ObrotySilnika, 1800, 2800);
        // 9. stan kabiny przez sieć: pakowanie
        var b = y.K.Pakuj(); var k2 = new StanKabiny(); k2.Rozpakuj(b);
        S("stan kabiny po pakowaniu (przepustnica L)", k2.W[I("PRZEP_L")], 0.84, 0.86);
        S("elementów kabiny", Kabina.Ile, 100, 200);
    }
}
