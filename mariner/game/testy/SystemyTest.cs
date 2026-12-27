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

    static (Samolot s, Systemy y) Nowy(Geometria geo, bool powietrze, double kt = 140)
    {
        var s = new Samolot(geo, 50000);
        var y = new Systemy { LosoweAwarie = false };
        if (powietrze) s.UstawWPowietrzu(new W3(0, 3000 * Jedn.Ft, 0), 70 * Jedn.Deg, kt); else s.UstawNaWodzie(new W3(0, 0, 0), 70 * Jedn.Deg);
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
                s.Ster.Kierunek = Math.Clamp(3 * s.Beta, -1, 1);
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
        // 2. klapy elektryczne: DOWN przez 6 s, potem OFF — klapy stają w połowie drogi (poniżej limitu 108 kt, katalog F11)
        (s, y) = Nowy(geo, true, 100); Krok(s, y, 2);
        y.K.Ustaw(I("KLAPY"), 2); Krok(s, y, 6); y.K.Ustaw(I("KLAPY"), 1); double k1 = s.KlapyKat; Krok(s, y, 4);
        S("klapy ruszyły po DOWN (6 s)", k1, 0.3, 0.7);
        S("klapy stoją po OFF", Math.Abs(s.KlapyKat - k1), 0, 0.01);
        y.K.Ustaw(I("BEZP_KLAPY"), 0); y.K.Ustaw(I("KLAPY"), 0); Krok(s, y, 4);
        S("klapy bez wyłącznika silnika nie chodzą", Math.Abs(s.KlapyKat - k1), 0, 0.01);
        y.K.Ustaw(I("BEZP_KLAPY"), 1); Krok(s, y, 12);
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
        y.K.Ustaw(I("ZAP_L"), 3);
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
        S("elementów kabiny", Kabina.Ile, 150, 600);   // tylko kontrola, czy tabele się wczytały; sieć nie ma tu granicy
        Mechanik(geo);
        Radio(geo);
        Radar(geo);
        MisjaPatrol(geo);
        MechanikWLocie(geo);
    }

    // ---------------- stanowisko mechanika (SystemyMechanik.cs, KabinaMechanik.cs) ----------------
    static void Radar(Geometria geo)
    {
        int I(string id) => Kabina.I(id);
        // 25. radar: rozgrzewanie ok. 60 s, nadajnik dopiero po rozgrzaniu, pobór prądu, odległość do bazy
        var (s, y) = Nowy(geo, true);
        s.Poz = new W3(30000, s.Poz.Y, -40000);
        y.K.Ustaw(I("RADAR_ZAS"), 1); y.K.Ustaw(I("RADAR_NAD"), 1); Krok(s, y, 20);
        S("radar zimny: nie nadaje", y.RadarNadaje ? 1 : 0, 0, 0);
        Krok(s, y, 50);
        S("radar po 70 s nadaje", y.RadarNadaje ? 1 : 0, 1, 1);
        S("odległość do bazy (start 50 km, 70 s lotu)", y.BazaOdlM / 1000, 45, 60, "km");
        y.K.Ustaw(I("FE_SZ_RADAR"), 0); Krok(s, y, 1);
        S("wyłącznik szyny radaru: nie nadaje", y.RadarNadaje ? 1 : 0, 0, 0);
    }

    static void MisjaPatrol(Geometria geo)
    {
        int I(string id) => Kabina.I(id);
        // 26. misja patrolowa: rozkaz, w powietrzu → patrol, radar SEARCH obok okrętu → kontakt, R z bazy → meldunek, wodowanie przy bazie → koniec
        var (s, y) = Nowy(geo, true);
        y.Misja = new Misja(12345);
        Krok(s, y, 0.1);
        S("misja: patrol po starcie w powietrzu", (int)y.Misja.Etap, 1, 1);
        S("sektor 70–110 km", y.Misja.SektorOdlKm, 70, 110, "km");
        S("okręt w sektorze (±17 km)", Math.Sqrt(Math.Pow(y.Misja.CelX - Math.Sin(y.Misja.SektorNamiarDeg * Math.PI / 180) * y.Misja.SektorOdlKm * 1000, 2)
            + Math.Pow(y.Misja.CelZ + Math.Cos(y.Misja.SektorNamiarDeg * Math.PI / 180) * y.Misja.SektorOdlKm * 1000, 2)) / 1000, 0, 17, "km");
        s.Poz = new W3(y.Misja.CelX + 30000, s.Poz.Y, y.Misja.CelZ);
        y.K.Ustaw(I("RADAR_ZAS"), 1); y.K.Ustaw(I("RADAR_NAD"), 1); y.K.Ustaw(I("RADAR_ZAKRES"), 2); y.K.Ustaw(I("RADAR_STROJ"), 0.3f);
        y.RadarGrzanie = 1; Krok(s, y, 0.5);
        s.Poz = new W3(y.Misja.CelX + 30000, s.Poz.Y, y.Misja.CelZ); Krok(s, y, 0.2);
        S("okręt 30 km, radar SEARCH 50 Mm: kontakt", (int)y.Misja.Etap, 2, 2);
        y.PotwierdzeniaBazy++; y.MeldunkiKontaktu++; Krok(s, y, 0.1);
        S("R z bazy: meldunek przyjęty", (int)y.Misja.Etap, 3, 3);
        s.Poz = new W3(2000, s.Poz.Y, 1000); Krok(s, y, 0.1);
        S("baza bliżej niż 30 km: podejście", (int)y.Misja.Etap, 4, 4);
        s.UstawNaWodzie(new W3(2000, 0, 1000), 0); Krok(s, y, 2);
        S("wodowanie przy bazie: misja wykonana", (int)y.Misja.Etap, 5, 5);
        Console.WriteLine("    " + y.Misja.Podsumowanie());
    }

    static void Radio(Geometria geo)
    {
        int I(string id) => Kabina.I(id);
        // 20. odbiór radiolatarni bazy (355 kHz) na odbiorniku długofalowym, 50 km od bazy
        var (s, y) = Nowy(geo, true);
        s.Poz = new W3(50000, s.Poz.Y, 0);
        y.K.Ustaw(I("RAX_LOW_WL"), 0); y.K.Ustaw(I("RAX_LOW_ZAKRES"), 1);   // MCW, zakres 2: 300–500 kHz
        float st355 = (float)Mariner.Sim.Radio.Skala(0, 1, 355);
        y.K.Ustaw(I("RAX_LOW_STROJ"), st355);
        y.K.Ustaw(I("RAX_LOW_TRYM"), (float)Systemy.TrymOpt(0, 1, st355));
        y.K.Ustaw(I("FE_RADIO"), 0); Krok(s, y, 1);
        S("bez zasilania radia cisza", y.RadioSygnal, 0, 0);
        y.K.Ustaw(I("FE_RADIO"), 1); Krok(s, y, 1);
        S("radiolatarnia słychać (sygnał)", y.RadioSygnal, 0.3, 1);
        S("radiolatarnia = stacja 0", y.RadioStacja, 0, 0);
        y.K.Ustaw(I("RAX_LOW_TRYM"), 0.95f); Krok(s, y, 0.5);
        double rozstr = y.RadioSygnal;
        y.K.Ustaw(I("RAX_LOW_ARW"), 1); Krok(s, y, 0.5);
        S("ANT. TRIM rozstrojony, MAN: słabiej", y.RadioSygnal, 0.01, 0.3);
        Console.WriteLine($"    (rozstrojony trym z AVC {rozstr:F2})");
        y.K.Ustaw(I("RAX_LOW_TRYM"), (float)Systemy.TrymOpt(0, 1, st355)); y.K.Ustaw(I("RAX_LOW_ARW"), 0);
        y.K.Ustaw(I("RAX_LOW_TEL"), 0); Krok(s, y, 0.5);
        S("wyjście TEL A: w słuchawkach cisza", y.RadioSygnal, 0, 0);
        y.K.Ustaw(I("RAX_LOW_TEL"), 2);
        y.K.Ustaw(I("RAX_LOW_STROJ"), (float)Mariner.Sim.Radio.Skala(0, 1, 340)); Krok(s, y, 0.5);
        S("odstrojony o 15 kHz: słabo", y.RadioSygnal, 0, 0.05);
        // 20b. stacja bazy 4235 kHz (CW) na RAX MEDIUM: słychać tylko z generatorem dudnień (CW)
        s.Poz = new W3(5000, s.Poz.Y, 0);
        y.K.Ustaw(I("RAX_LOW_WL"), 1);
        float st4235 = (float)Mariner.Sim.Radio.Skala(1, 2, 4235);
        y.K.Ustaw(I("RAX_MEDIUM_ZAKRES"), 2); y.K.Ustaw(I("RAX_MEDIUM_STROJ"), st4235);
        y.K.Ustaw(I("RAX_MEDIUM_TRYM"), (float)Systemy.TrymOpt(1, 2, st4235));
        y.K.Ustaw(I("RAX_MEDIUM_WL"), 0); Krok(s, y, 0.5);
        S("4235 kHz na MCW: nośnej CW nie słychać", y.RadioSygnal, 0, 0);
        y.K.Ustaw(I("RAX_MEDIUM_WL"), 2); Krok(s, y, 0.5);
        S("4235 kHz na CW: słychać bazę", y.RadioStacja, 1, 1);
        y.K.Ustaw(I("RAX_MEDIUM_WL"), 1);
        // 21. radionamiernik: rama w kierunku stacji = cisza, prostopadle = głośno
        s.Poz = new W3(50000, s.Poz.Y, 0);
        y.K.Ustaw(I("RAX_LOW_WL"), 1);
        y.K.Ustaw(I("DZ_ZAS"), 1); y.K.Ustaw(I("DZ_TRYB"), 1); y.K.Ustaw(I("DZ_ZAKRES"), 0);
        y.K.Ustaw(I("DZ_STROJ"), (float)((355 - 200) / 200.0));
        Krok(s, y, 0.2);
        double nam = Systemy.NamiarWzgledny(s, Mariner.Sim.Radio.Stacje[0]);
        y.K.Ustaw(I("DZ_RAMA"), (float)((nam + 360) % 360)); Krok(s, y, 0.05);
        double cisza = y.RadioSygnal;
        y.K.Ustaw(I("DZ_RAMA"), (float)((nam + 450) % 360)); Krok(s, y, 0.05);
        double glosno = y.RadioSygnal;
        Console.WriteLine($"    (namiar względny {nam:F0}°, minimum {cisza:F3}, maksimum {glosno:F3})");
        S("rama na stację: minimum", cisza / Math.Max(glosno, 1e-6), 0, 0.1);
        // 22. GO-9: rozgrzewanie, strojenie, prąd anteny
        (s, y) = Nowy(geo, true);
        y.K.Ustaw(I("GO9_ZAS"), 1); y.K.Ustaw(I("GO9_WN"), 1); y.K.Ustaw(I("GO9_KANAL"), 1);
        y.K.Ustaw(I("RADIO_KLUCZ"), 1); Krok(s, y, 5);
        S("zimne lampy: bez prądu anteny", y.Go9PradAnteny, 0, 0.01);
        y.K.Ustaw(I("RADIO_KLUCZ"), 0); Krok(s, y, 30);
        double u0 = y.Napiecie, a0 = y.PradGen[0];
        y.K.Ustaw(I("GO9_PA"), 0.27f); y.K.Ustaw(I("GO9_ANT"), 0.34f);
        y.K.Ustaw(I("RADIO_KLUCZ"), 1); Krok(s, y, 2);
        S("dostrojony: prąd anteny", y.Go9PradAnteny, 0.6, 0.8);
        S("kluczowanie bierze prąd", y.PradGen[0] - a0, 10, 30, "A");
        y.K.Ustaw(I("GO9_ANT"), 0.6f); Krok(s, y, 1);
        S("odstrojona antena: mały prąd", y.Go9PradAnteny, 0, 0.1);
        // 23. depesza do bazy: kanał 2, kilka sekund klucza, baza odpowiada
        y.K.Ustaw(I("GO9_ANT"), 0.34f); Krok(s, y, 3);
        y.K.Ustaw(I("RADIO_KLUCZ"), 0); Krok(s, y, 16);
        S("ciągła nośna to nie depesza: baza prosi o powtórzenie", y.RadioKomunikat == 5 && y.BazaOdpowiada ? 1 : 0, 1, 1);
        Krok(s, y, 30);
        int potw = y.PotwierdzeniaBazy;
        y.NadajDepesze(0);   // CONTACT ENEMY SHIP kluczem automatycznym
        Krok(s, y, 40);
        Console.WriteLine($"    (baza odczytała: „{y.OstatniaDepesza}”, odpowiada: „{RadioDepesze.TekstOdpowiedzi(y.BazaOdpId, y.OdpParam)}”)");
        S("depesza CONTACT z listy: baza potwierdza", y.PotwierdzeniaBazy - potw, 1, 1);
        S("depesza CONTACT liczy się jako meldunek kontaktu", y.MeldunkiKontaktu, 1, 1);
        S("odpowiedź z listy odpowiedzi na CONTACT", Array.IndexOf(RadioDepesze.Lista[0].Odpowiedzi, y.BazaOdpId), 0, 10);
        // prośba o pozycję (QTH): baza podaje namiar i odległość z namierzania (samolot ok. 100 km na wschód od bazy)
        Krok(s, y, 40);
        s.Poz = new W3(100000, s.Poz.Y, 0);
        y.NadajDepesze(RadioDepesze.Lista.FindIndex(d => d.Tresc.StartsWith("QTH")));
        Krok(s, y, 70);   // ok. 35 s klucza + 6 s ciszy + 6–10 s do odpowiedzi
        s.Q.Katy(out _, out _, out _);
        Console.WriteLine($"    (QTH: baza odczytała „{y.OstatniaDepesza}”, kom {y.RadioKomunikat}, odpowiada „{RadioDepesze.TekstOdpowiedzi(y.BazaOdpId, y.OdpParam)}”)");
        S("QTH: namiar od bazy (wschód, w locie trochę dalej)", y.OdpParam[RadioDepesze.PQte], 80, 100, "°");
        S("QTH: odległość z namierzania", y.OdpParam[RadioDepesze.PNm], 50, 75, "Mm");
        // 24. antena wleczona zerwana na wodzie
        (s, y) = Nowy(geo, false);
        y.K.Ustaw(I("RADIO_ANTENA_WL"), 1); Krok(s, y, 10, false);
        S("antena wleczona na wodzie: zerwana", y.AntenaUrwana ? 1 : 0, 1, 1);
    }

    static void Mechanik(Geometria geo)
    {
        int I(string id) => Kabina.I(id);
        // 10. IDLE CUT-OFF gasi silnik w locie
        var (s, y) = Nowy(geo, true);
        y.MechanikAI = false; y.K.Ustaw(I("FE_MIES_L"), 2); Krok(s, y, 6);
        S("IDLE CUT-OFF gasi lewy", y.Dziala[0] ? 1 : 0, 0, 0);
        // 11. ręczny rozruch przez gracza-mechanika: pompka w IDLE CUT-OFF, rozrusznik, po zaskoczeniu AUTO RICH
        (s, y) = Nowy(geo, false);
        y.ZimnyStart(s); y.MechanikAI = false;
        y.K.Ustaw(I("ZAP_L"), 3); y.K.Ustaw(I("FE_PAL_SIL_L"), 2);
        Krok(s, y, 1, false);
        y.K.Ustaw(I("FE_POMPKA_L"), 1); Krok(s, y, 2, false); y.K.Ustaw(I("FE_POMPKA_L"), 0); y.K.Ustaw(I("FE_ROZR_L"), 1); Krok(s, y, 10, false); y.K.Ustaw(I("FE_ROZR_L"), 0);
        S("z samych akumulatorów nie rusza, jest meldunek", !y.Dziala[0] && y.Meldunki.Exists(m => m.Contains("najpierw agregat")) ? 1 : 0, 1, 1);
        y.K.Ustaw(I("FE_PAL_APU"), 1); y.K.Ustaw(I("FE_APU_ZAP"), 1); y.ApuPracuje = true; y.K.Ustaw(I("FE_GEN_POM"), 1); Krok(s, y, 60, false);
        y.K.Ustaw(I("FE_ROZR_L"), 1); Krok(s, y, 4, false); y.K.Ustaw(I("FE_ROZR_L"), 0); Krok(s, y, 2, false);
        S("bez pompki i w IDLE CUT-OFF nie zaskakuje", y.Dziala[0] ? 1 : 0, 0, 0);
        y.K.Ustaw(I("FE_POMPKA_L"), 1); Krok(s, y, 2, false); y.K.Ustaw(I("FE_POMPKA_L"), 0);
        y.K.Ustaw(I("FE_ROZR_L"), 1);
        for (int k = 0; k < 120 * 8 && !y.Dziala[0]; k++) Krok(s, y, 1.0 / 120, false);
        y.K.Ustaw(I("FE_ROZR_L"), 0);
        Console.WriteLine($"    (obr {s.Silniki[0].ObrotySilnika:F0}, pompka {y.Pompka[0]:F2}, ciśn. {y.CisnPaliwa[0]:F1}, U {y.Napiecie:F1})");
        S("po pompce i rozruszniku zaskoczył", y.Dziala[0] ? 1 : 0, 1, 1);
        y.K.Ustaw(I("FE_MIES_L"), 0); Krok(s, y, 15, false);
        S("na AUTO RICH pracuje dalej", y.Dziala[0] ? 1 : 0, 1, 1);
        S("obroty jałowe", s.Silniki[0].ObrotySilnika, 450, 1100);
        // 12. zawór silnika OFF w locie: silnik wypija przewód (~1 l) i gaśnie mimo obracania wiatrem; po otwarciu zaskakuje z wiatraka
        (s, y) = Nowy(geo, true);
        y.MechanikAI = false; Krok(s, y, 2);
        double moc0 = s.Silniki[1].MocW / Jedn.Hp;
        y.K.Ustaw(I("FE_PAL_SIL_P"), 0);
        double tMoc = -1, tZgasl = -1;
        for (int k = 0; k < 120 * 60 && tZgasl < 0; k++)
        {
            Krok(s, y, 1.0 / 120);
            if (tMoc < 0 && s.Silniki[1].MocW < 0.5 * moc0 * Jedn.Hp) tMoc = k / 120.0;
            if (!y.Dziala[1]) tZgasl = k / 120.0;
        }
        Console.WriteLine($"    (moc przelotowa {moc0:F0} KM, spadek mocy po {tMoc:F1} s, zgasł po {tZgasl:F1} s, obr {s.Silniki[1].ObrotySilnika:F0})");
        S("zawór paliwa OFF, moc przelotowa: moc trzyma się kilka s (paliwo w przewodzie)", tMoc, 4, 20, "s");
        S("zawór paliwa OFF: silnik zgasł (mimo wiatraka)", tZgasl, 4, 25, "s");
        S("meldunek o zgaśnięciu", y.Meldunki.Exists(m => m.Contains("prawy zgasł")) ? 1 : 0, 1, 1);
        Krok(s, y, 5);
        S("zawór paliwa OFF: prawy bez mocy", s.Silniki[1].MocW / Jedn.Hp, -1e9, 50, "KM");
        y.K.Ustaw(I("FE_PAL_SIL_P"), 1); Krok(s, y, 6);
        S("po otwarciu zaworu zaskoczył z wiatraka", y.Dziala[1] ? 1 : 0, 1, 1);
        S("i daje moc", s.Silniki[1].MocW / Jedn.Hp, 0.6 * moc0, 1e9, "KM");
        // 12b. na wodzie na małym gazie przewód starcza na dłużej niż minutę
        (s, y) = Nowy(geo, false);
        y.MechanikAI = false; Krok(s, y, 3, false);
        bool pracowal = y.Dziala[1];
        y.K.Ustaw(I("FE_PAL_SIL_P"), 0); Krok(s, y, 40, false);
        S("mały gaz, zawór OFF: po 40 s jeszcze pracuje", pracowal && y.Dziala[1] ? 1 : 0, 1, 1);
        Krok(s, y, 150, false);
        S("mały gaz, zawór OFF: po 3 min zgasł", y.Dziala[1] ? 1 : 0, 0, 0);
        // 13. przetłaczanie: skrzydło poniżej 175 gal uzupełnia się z kadłuba (AUTOMATIC)
        (s, y) = Nowy(geo, true);
        y.ZbiornikGal[0] = 150; s.MasaPaliwaKg = y.SumaPaliwaKg; double kadl0 = y.ZbiornikGal[2];
        Krok(s, y, 240);
        S("skrzydło L po 4 min dolewania (20 gal/min)", y.ZbiornikGal[0], 205, 252, "gal");
        S("ubyło z kadłuba przedniego", kadl0 - y.ZbiornikGal[2], 60, 110, "gal");
        S("masa paliwa = suma zbiorników", Math.Abs(s.MasaPaliwaKg - y.SumaPaliwaKg), 0, 1, "kg");
        // 14. pompa na pustym zbiorniku: lampka, po 5 min awaria
        (s, y) = Nowy(geo, true);
        y.MechanikAI = false; y.ZbiornikGal[2] = 0; y.ZbiornikGal[0] = 150; s.MasaPaliwaKg = y.SumaPaliwaKg;
        Krok(s, y, 10);
        S("lampka pompy na sucho", y.PompaNaSucho[0] ? 1 : 0, 1, 1);
        Krok(s, y, 300);
        S("pompa spalona po 5 min na sucho", y.Awarie.Contains(Awaria.PompaPrzetlL) ? 1 : 0, 1, 1);
        // 15. osłony zamknięte we wznoszeniu na pełnej mocy: głowice za gorące; mechanik komputerowy je chłodzi
        (s, y) = Nowy(geo, true);
        y.MechanikAI = false; y.K.Ustaw(I("FE_OSLONY_L"), 0); y.K.Ustaw(I("PRZEP_L"), 1); y.K.Ustaw(I("PRZEP_P"), 1);
        Krok(s, y, 75);   // dłużej silnik by się zatarł
        S("głowice L przy zamkniętych osłonach", y.TempGlowic[0], 240, 330, "°C");
        S("osłony L zamknięte", y.Oslony[0], 0, 0.01);
        y.MechanikAI = true; Krok(s, y, 150);
        S("głowice L po otwarciu osłon przez mechanika", y.TempGlowic[0], 150, 235, "°C");
        S("olej L (klapy chłodnicy AUTO)", y.TempOleju[0], 55, 92, "°C");
        // 16. akumulator odłączony, prądnice wyłączone: szyna martwa
        (s, y) = Nowy(geo, true);
        foreach (var id in new[] { "FE_AKU", "FE_GEN_L", "FE_GEN_P" }) y.K.Ustaw(I(id), 0);
        Krok(s, y, 3);
        S("szyna bez źródeł", y.Napiecie, 0, 2, "V");
        y.K.Ustaw(I("FE_GEN_L"), 1); Krok(s, y, 3);
        S("prądnica L do szyny", y.Napiecie, 27, 29, "V");
        // 17. agregat: zapłon, paliwo, linka — prądnica agregatu zasila szynę na wodzie przy stojących silnikach
        (s, y) = Nowy(geo, false);
        y.ZimnyStart(s);
        y.K.Ustaw(I("FE_APU_ZAP"), 1); y.K.Ustaw(I("FE_PAL_APU"), 1); y.K.Ustaw(I("FE_GEN_POM"), 1);
        for (int k = 0; k < 10 && !y.ApuPracuje; k++) { y.K.Ustaw(I("FE_APU_LINKA"), 1); Krok(s, y, 0.5, false); y.K.Ustaw(I("FE_APU_LINKA"), 0); Krok(s, y, 0.5, false); }
        Krok(s, y, 15, false);
        S("agregat pracuje", y.ApuPracuje ? 1 : 0, 1, 1);
        S("prąd z agregatu", y.PradGen[2], 5, 150, "A");
        S("szyna na agregacie", y.Napiecie, 25, 29, "V");
        // 18. oblodzenie gaźnika na 11 000 ft (ISA+13: ok. 6°C) (DIRECT), ciepłe powietrze je usuwa
        (s, y) = Nowy(geo, true);
        s.UstawWPowietrzu(new W3(0, 11000 * Jedn.Ft, 0), 70 * Jedn.Deg, 140); y.PoUstawieniu(s, true);
        y.MechanikAI = false; y.K.Ustaw(I("PRZEP_L"), 0.6f);
        Krok(s, y, 120);
        S("lód w gaźniku L po 2 min", s.Silniki[0].Oblodzenie, 0.2, 1);
        y.K.Ustaw(I("FE_POW_L"), 1); Krok(s, y, 40);
        S("ALTERNATE usuwa lód", s.Silniki[0].Oblodzenie, 0, 0.05);
        // 19. bieg wysoki nisko: przeładowanie przy pełnej przepustnicy
        (s, y) = Nowy(geo, true);
        y.MechanikAI = false; y.K.Ustaw(I("FE_SPR_L"), 1); y.K.Ustaw(I("PRZEP_L"), 1); Krok(s, y, 5);
        S("ładowanie na biegu wysokim na 3000 ft (limit 52,5)", s.Silniki[0].Mp, 53, 70, "inHg");
    }

    static void MechanikWLocie(Geometria geo)
    {
        int I(string id) => Kabina.I(id);
        Console.WriteLine("27. mechanik w locie (katalog awarii E1, E2, E10, F15)");
        var (s, y) = Nowy(geo, true);
        Krok(s, y, 2);
        y.Wywolaj(Awaria.WyciekPaliwa, s);
        double sumaPrzed = 0; foreach (var z in y.ZbiornikGal) sumaPrzed += z;
        double zuzPrzed = sumaPrzed;
        Krok(s, y, 60);
        double sumaPo = 0; foreach (var z in y.ZbiornikGal) sumaPo += z;
        var (s2, y2) = Nowy(geo, true);
        double a0 = 0; foreach (var z in y2.ZbiornikGal) a0 += z;
        Krok(s2, y2, 62);
        double a1 = 0; foreach (var z in y2.ZbiornikGal) a1 += z;
        S("wyciek paliwa ponad normalne zużycie", ((sumaPrzed - sumaPo) - (a0 - a1)) * 60, 60, 100, "gal/h");
        S("wyciek: meldunek wskazuje zbiornik", y.Meldunki.Exists(m => m.Contains("cieknie zbiornik")) ? 1 : 0, 1, 1);
        // przetwornica pada, przyrządy stoją; INVERTER OFF na 10 s i ON przywraca
        (s, y) = Nowy(geo, true);
        Krok(s, y, 1);
        y.Wywolaj(Awaria.Przetwornica, s); Krok(s, y, 1);
        S("przetwornica padła: brak prądu przyrządów", y.PradDlaPrzyrzadow ? 1 : 0, 0, 0);
        y.K.Ustaw(I("FE_INWERTER"), 0); Krok(s, y, 5); y.K.Ustaw(I("FE_INWERTER"), 1); Krok(s, y, 1);
        S("INVERTER OFF tylko 5 s: dalej stoi", y.PradDlaPrzyrzadow ? 1 : 0, 0, 0);
        y.K.Ustaw(I("FE_INWERTER"), 0); Krok(s, y, 11); y.K.Ustaw(I("FE_INWERTER"), 1); Krok(s, y, 1);
        S("INVERTER OFF 10 s i ON: przyrządy mają prąd", y.PradDlaPrzyrzadow ? 1 : 0, 1, 1);
        // zgaśnięcie silnika: meldunek
        y.Meldunki.Clear();
        y.K.Ustaw(I("ZAP_L"), 0); Krok(s, y, 5);
        S("zgasł lewy: meldunek", y.Meldunki.Exists(m => m.Contains("lewy zgasł")) ? 1 : 0, 1, 1);
        // F8 naprawia zerwaną antenę wleczoną
        y.AntenaUrwana = true; y.Napraw(s);
        S("F8: antena wleczona znów jest", y.AntenaUrwana ? 1 : 0, 0, 0);
    }
}
