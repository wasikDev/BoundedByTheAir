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
        // bez ognia okrętu: losowe trafienia w skrzydło spychały samolot z kursu i bomby czasem chybiały; obronę sprawdza test „obrona”
        Systemy.ObronaWlaczona = false;
        try { Uzbrojenie(geo); } finally { Systemy.ObronaWlaczona = true; }
    }

    static void Uzbrojenie(Geometria geo)
    {
        var s = new Samolot(geo, 50000);
        var y = new Systemy { LosoweAwarie = false };
        s.UstawWPowietrzu(new W3(0, 150 * Jedn.Ft, 0), 0, 150);   // kurs 000 (północ = −Z)
        y.PoUstawieniu(s, true);
        y.Misja.CelX = 0; y.Misja.CelZ = -1600; y.Misja.CelKursDeg = 90; y.Misja.CelKt = 0;   // okręt burtą 1600 m przed nami
        double m0 = s.Masa;
        Krok(s, y, 1);
        y.K.Ustaw(Kabina.I("KLUCZ_TORP"), 1); y.K.Ustaw(Kabina.I("TORP_OSL_1"), 1); y.K.Ustaw(Kabina.I("KAMERA"), 1); y.K.Ustaw(Kabina.I("PRZELICZNIK_WL"), 1);
        // blokada wyrzutników (tablica 18): zamknięta trzyma torpedę
        y.K.Ustaw(Kabina.I("RYGIEL_TORP"), 0); y.K.Ustaw(Kabina.I("TORP_1"), 1); Krok(s, y, 0.2);
        S("torpeda przy RACK LOCK: wisi", y.Torpedy[0].Stan, 1, 1);
        y.K.Ustaw(Kabina.I("TORP_1"), 0); y.K.Ustaw(Kabina.I("RYGIEL_TORP"), 1); Krok(s, y, 0.1);
        y.K.Ustaw(Kabina.I("TORP_1"), 1);
        Krok(s, y, 0.5);
        S("masa po torpedzie [kg]", m0 - s.Masa, 1000, 1010);
        { var tp = y.Torpedy[0]; y.Misja.CelX = tp.Poz.X + Math.Tan(tp.Kurs) * (tp.Poz.Z + 1600); }   // pilot celował dobrze
        Krok(s, y, 120);
        S("torpeda trafiła (uszkodzenie okrętu)", y.CelUszkodzenie, 0.69, 0.71);
        // salwa bomb uzbrojonych
        y.K.Ustaw(Kabina.I("KLUCZ_BOMB"), 1);
        y.K.Ustaw(Kabina.I("RYGIEL_BOMB"), 0); y.K.Ustaw(Kabina.I("RYGIEL_TORP"), 0); y.K.Ustaw(Kabina.I("ZRZUT_AWAR"), 1); Krok(s, y, 5);
        S("salwa przy RACK LOCK: bomby zostają", y.Bomby, 4, 4);
        y.K.Ustaw(Kabina.I("ZRZUT_AWAR"), 0); y.K.Ustaw(Kabina.I("RYGIEL_BOMB"), 1); Krok(s, y, 0.1);
        y.K.Ustaw(Kabina.I("ZRZUT_AWAR"), 1);
        Krok(s, y, 30);
        S("torpeda P zablokowana: wisi po salwie", y.Torpedy[1].Stan, 1, 1);
        S("bomby zrzucone", Systemy.BombNaPoczatek - y.Bomby, 4, 4);
        S("drzwi zamknięte po zrzucie", y.DrzwiBomb, 0, 0.05);
        // tarcie: luźne → przepustnica pełznie
        y.K.Ustaw(Kabina.I("TARCIE"), 0); float p0 = y.K.Wart(Kabina.I("PRZEP_L"));
        Krok(s, y, 20);
        S("przepustnica spełzła przy luźnym tarciu", p0 - y.K.Wart(Kabina.I("PRZEP_L")), 0.05, 0.4);
        Bombardier(geo);
    }

    /// <summary>Tablica bombardiera: brak MASTER, pierwszy impuls = drzwi, SELECT, seria z odstępem, drzwi ręcznie, celownik, zrzut awaryjny.</summary>
    static void Bombardier(Geometria geo)
    {
        Console.WriteLine("  -- tablica bombardiera");
        var s = new Samolot(geo, 50000);
        var y = new Systemy { LosoweAwarie = false };
        s.Wiatr.Turbulencja = 0; s.Wiatr.PredkoscKt = 0;
        s.UstawWPowietrzu(new W3(0, 1000 * Jedn.Ft, 0), 0, 150);
        y.PoUstawieniu(s, true);
        y.Misja.CelX = 9000; y.Misja.CelZ = 0; y.Misja.CelKt = 0;
        void U(string id, float v) => y.K.Ustaw(Kabina.I(id), v);
        void Klucz() { U("BOM_KLUCZ", 1); Krok(s, y, 0.1); U("BOM_KLUCZ", 0); Krok(s, y, 0.1); }
        Krok(s, y, 1);
        Klucz(); Krok(s, y, 4);
        S("bez MASTER: bomby zostają", y.Bomby, 4, 4); S("bez MASTER: drzwi zamknięte", y.DrzwiBomb, 0, 0);
        U("BOM_GLOWNY", 1); U("BOM_RECZNY", 1);
        S("wyłącznik pod osłoną nie rusza", y.K.Wart(Kabina.I("BOM_RECZNY")), 0, 0);
        U("BOM_RECZNY_OSL", 1); U("BOM_RECZNY", 1); U("BOM_SZYNA_2", 1); U("BOM_SELECT_TRAIN", 1);
        Klucz(); S("zamki zablokowane: bomby zostają", y.Bomby, 4, 4);
        U("BOM_ZAMKI", 1);
        Klucz(); Krok(s, y, 3.5);
        S("pierwszy impuls otwiera drzwi", y.DrzwiBomb, 1, 1); S("pierwszy impuls nie zrzuca", y.Bomby, 4, 4);
        Klucz();
        S("SELECT: jedna bomba", y.Bomby, 3, 3); S("z wybranej szyny (L wewnętrzna)", y.BombaJest[2] ? 1 : 0, 0, 0);
        Klucz(); S("pusta szyna: nic nie spada", y.Bomby, 3, 3);
        // seria 3 bomb co 200 ft
        U("BOM_SELECT_TRAIN", 0); U("BOM_LICZBA", 3); U("BOM_ODSTEP", 6); foreach (int i in new[] { 1, 3, 4 }) U($"BOM_SZYNA_{i}", 1);
        double odst = 200 * Jedn.Ft / Math.Sqrt(s.V.X * s.V.X + s.V.Z * s.V.Z), t0 = 0, t1 = 0;
        U("BOM_KLUCZ", 1);
        for (int i = 0; i < 1200 && y.Bomby > 0; i++) { int b = y.Bomby; Krok(s, y, Dt); if (y.Bomby != b) { if (b == 3) t0 = i * Dt; t1 = i * Dt; } }
        U("BOM_KLUCZ", 0);
        S("TRAIN: komory puste", y.Bomby, 0, 0); S("TRAIN: czas serii / 2 odstępy", (t1 - t0) / (2 * odst), 0.9, 1.1);
        Krok(s, y, 12); S("drzwi zamknęły się po serii", y.DrzwiBomb, 0, 0);
        // drzwi przełącznikami osobno
        U("BOM_DRZWI_L", 2); Krok(s, y, 3.5);
        S("drzwi L otwarte", y.DrzwiKomor[0], 1, 1); S("drzwi P zamknięte", y.DrzwiKomor[1], 0, 0);
        U("BOM_DRZWI_L", 1); Krok(s, y, 5); S("po puszczeniu stoją otwarte", y.DrzwiKomor[0], 1, 1);
        U("BOM_DRZWI_L", 0); Krok(s, y, 1.5); U("BOM_DRZWI_L", 1); Krok(s, y, 2); S("CLOSE puszczone w połowie: stoją", y.DrzwiKomor[0], 0.45, 0.55);
        U("BOM_DRZWI_L", 0); Krok(s, y, 2); S("CLOSE trzymane: zamknięte", y.DrzwiKomor[0], 0, 0); U("BOM_DRZWI_L", 1);
        // celownik: najpierw bez AUTO, potem gotowa tablica
        foreach (bool auto in new[] { false, true })
        {
            s.UstawWPowietrzu(new W3(0, 1000 * Jedn.Ft, 0), 0, 150); y.PoUstawieniu(s, true); y.UzbrojenieOdNowa(s);
            y.Misja.CelX = 0; y.Misja.CelZ = -3500; y.Misja.CelKursDeg = 90; y.Misja.CelKt = 0;
            foreach (var id in new[] { "KLUCZ_BOMB", "BOM_GLOWNY", "BOM_STABILIZATOR", "BOM_ZAMKI", "BOM_ZAPALNIKI", "BOM_SZYNA_1", "BOM_SZYNA_2", "BOM_SZYNA_3", "BOM_SZYNA_4" }) U(id, 1);
            U("BOM_LICZBA", 2); U("BOM_ODSTEP", 0); U("BOM_AUTOMAT_OSL", auto ? 1 : 0); U("BOM_AUTOMAT", auto ? 1 : 0);
            Krok(s, y, 0.5);
            Console.WriteLine("    " + y.UstawCelownik(Systemy.KodujCel(0 - s.Poz.X, -3500 - s.Poz.Z), s));
            for (int i = 0; i < 700; i++) { y.Misja.CelX = s.Poz.X; Krok(s, y, 0.1); }   // cel na torze lotu: test zrzutu, nie pilotażu
            S(auto ? "celownik: zostały 2 bomby" : "celownik bez AUTO: bomby zostają", y.Bomby, auto ? 2 : 4, auto ? 2 : 4);
            S(auto ? "celownik: uszkodzenie okrętu" : "bez AUTO: okręt cały", y.CelUszkodzenie, auto ? 0.1 : 0, auto ? 1 : 0);
        }
        // zrzut awaryjny: zamki, potem wszystko
        U("BOM_ZAMKI", 0); U("BOM_SALWA", 1); Krok(s, y, 0.2); U("BOM_SALWA", 0); Krok(s, y, 4); S("salwa przy zablokowanych zamkach", y.Bomby, 2, 2);
        U("BOM_ZAMKI", 1); U("RYGIEL_BOMB", 0); U("BOM_SALWA", 1); Krok(s, y, 0.2); U("BOM_SALWA", 0); Krok(s, y, 4); S("salwa przy RACK LOCK pilotów", y.Bomby, 2, 2); U("RYGIEL_BOMB", 1);
        U("BOM_SALWA", 1); Krok(s, y, 0.2); U("BOM_SALWA", 0); Krok(s, y, 4); S("salwa: komory puste", y.Bomby, 0, 0);
        // MAIN BUS 6 mechanika
        U("FE_SZ_PRZOD", 0); Krok(s, y, 0.1); S("MAIN BUS 6 OFF: tablica martwa", y.TablicaBomb ? 1 : 0, 0, 0);
        double m = 0; for (int i = 0; i < 4; i++) m += y.BombaJest[i] ? 1 : 0; S("licznik bomb zgodny", m, y.Bomby, y.Bomby);
    }
}
