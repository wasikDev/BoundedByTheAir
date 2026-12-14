// Testy nasłuchu nieprzyjaciela (Sim/NasluchWroga.cs): Wabun, harmonogram nadawania okrętu, odbiór na RAX/DZ, namiar ramą.
// dotnet run -c Release -- nasluch
using System;
using Mariner.Sim;

static class NasluchTest
{
    const double Dt = 1.0 / 120;
    public static int Bledy;

    static void S(string co, double v, double min, double max, string j = "")
    {
        bool ok = v >= min && v <= max;
        if (!ok) Bledy++;
        Console.WriteLine($"  [{(ok ? "OK" : "!!")}] {co}: {v:F2} {j} (oczekiwane {min}…{max})");
    }

    static void Krok(Samolot s, Systemy y, double sek)
    {
        for (int i = 0; i < sek * 120; i++)
        {
            s.Q.Katy(out _, out double poch, out double prze);
            s.Ster.Pochylenie = Math.Clamp(0.15 * (1 - poch / Jedn.Deg) - 2.0 * s.Om.X, -1, 1);
            s.Ster.Przechylenie = Math.Clamp(-1.5 * prze + 0.8 * s.Om.Z, -1, 1);
            s.Ster.Kierunek = Math.Clamp(-3 * s.Beta, -1, 1);
            y.Krok(Dt, s);
            s.Krok(Dt);
        }
    }

    /// <summary>Krok aż okręt zacznie nadawać (najwyżej limit s). Zwraca czas czekania.</summary>
    static double CzekajNaNadawanie(Samolot s, Systemy y, double limit)
    {
        double t = 0;
        while (y.Misja.Nadawanie.NadT < 0 && t < limit) { Krok(s, y, 1); t += 1; }
        return t;
    }

    public static void Uruchom(Geometria geo)
    {
        int I(string id) => Kabina.I(id);
        // 1. Wabun: początek depeszy ホレ to „DO” w zapisie łacińskim, kana bez odpowiednika = „#”
        S("ホレ = DO (ten sam wzór)", Wabun.Odebrane("ホレ", 99, 0.06) == "DO" ? 1 : 0, 1, 1);
        S("ロ (.-.-) bez odpowiednika = #", Wabun.Odebrane("ロ", 99, 0.06) == "#" ? 1 : 0, 1, 1);
        string d = Wabun.Depesza(40), a = Wabun.Depesza(41);
        Console.WriteLine($"    depesza 40: {d}\n    odpis:      {Wabun.Odebrane(d, 999, 0.06)}");
        S("depesza zwykła trwa", NadawanieOkretu.CzasDepeszy(d), 30, 75, "s");
        S("meldunek alarmowy trwa", NadawanieOkretu.CzasDepeszy(a), 15, 50, "s");
        S("ten sam numer = ten sam tekst (klienci)", Wabun.Depesza(40) == d ? 1 : 0, 1, 1);

        // 2. samolot 70 km na zachód od okrętu, radio włączone
        var s = new Samolot(geo, 50000);
        var y = new Systemy { LosoweAwarie = false };
        s.UstawWPowietrzu(new W3(0, 3000 * Jedn.Ft, 0), 90 * Jedn.Deg, 140);
        y.PoUstawieniu(s, true);
        y.Misja = new Misja(1234);
        var m = y.Misja;
        s.Poz = new W3(m.CelX - 70000, s.Poz.Y, m.CelZ);
        double khz = m.Nadawanie.Khz;
        Console.WriteLine($"    okręt nadaje na {khz:F0} kHz");
        S("częstotliwość okrętu w paśmie wywiadu", khz, 380, 520, "kHz");
        double czek = CzekajNaNadawanie(s, y, 400);
        S("pierwsza depesza po", czek, 120, 300, "s");
        // RAX LOW na CW, zakres 2 (300–500) lub 3 (500–900)
        int z = khz <= 500 ? 1 : 2;
        float st = (float)Mariner.Sim.Radio.Skala(0, z, khz);
        y.K.Ustaw(I("RAX_LOW_WL"), 0); y.K.Ustaw(I("RAX_LOW_TEL"), 2); y.K.Ustaw(I("RAX_LOW_ZAKRES"), z);
        y.K.Ustaw(I("RAX_LOW_STROJ"), st); y.K.Ustaw(I("RAX_LOW_TRYM"), (float)Systemy.TrymOpt(0, z, st));
        Krok(s, y, 0.5);
        S("RAX LOW na MCW: nośnej okrętu nie słychać", y.RadioStacja == Systemy.StacjaOkret ? 1 : 0, 0, 0);
        y.K.Ustaw(I("RAX_LOW_WL"), 2); Krok(s, y, 0.5);
        S("RAX LOW na CW: słychać okręt", y.RadioStacja, Systemy.StacjaOkret, Systemy.StacjaOkret);
        S("siła sygnału z 70 km", y.RadioSygnal, 0.3, 1);
        y.K.Ustaw(I("RAX_LOW_WL"), 1);
        // 3. DZ: ta sama częstotliwość, BFO, LOOP, rama na minimum
        int zd = khz < 400 ? 0 : 1;
        var (od, doo) = Mariner.Sim.Radio.ZakresyDz[zd];
        y.K.Ustaw(I("DZ_ZAS"), 1); y.K.Ustaw(I("DZ_ZAKRES"), zd); y.K.Ustaw(I("DZ_STROJ"), (float)((khz - od) / (doo - od)));
        y.K.Ustaw(I("DZ_BFO"), 1); y.K.Ustaw(I("DZ_TRYB"), 0); Krok(s, y, 0.2);
        var w0 = y.ZdejmijNamiar(s);
        S("namiar na ANT odrzucony", w0.Ok ? 1 : 0, 0, 0);
        y.K.Ustaw(I("DZ_TRYB"), 1);
        double nam = Systemy.NamiarWzgledny(s, new Mariner.Sim.Radio.Stacja { X = m.CelX, Z = m.CelZ });
        y.K.Ustaw(I("DZ_RAMA"), (float)((nam + 360) % 360)); Krok(s, y, 0.05);
        double cisza = y.RadioSygnal;
        y.K.Ustaw(I("DZ_RAMA"), (float)((nam + 450) % 360)); Krok(s, y, 0.05);
        double glosno = y.RadioSygnal;
        S("rama na okręt: minimum / maksimum", cisza / Math.Max(glosno, 1e-6), 0, 0.15);
        y.K.Ustaw(I("DZ_RAMA"), (float)((nam + 360) % 360)); Krok(s, y, 0.05);
        var w = y.ZdejmijNamiar(s);
        Console.WriteLine("    " + w.Meldunek);
        S("namiar przyjęty, stacja = okręt", w.Ok && w.Stacja == Systemy.StacjaOkret ? 1 : 0, 1, 1);
        S("błąd namiaru rzeczywistego", w.Blad, 0, 2, "°");
        S("minimum wyraźne", w.Pewny ? 1 : 0, 1, 1);
        double prawdziwy = Math.Atan2(m.CelX - s.Poz.X, -(m.CelZ - s.Poz.Z)) / Jedn.Deg;
        double r = Math.Abs(((w.Rzecz - prawdziwy) % 180 + 180) % 180);
        S("namiar rzeczywisty ≈ kierunek do okrętu (mod 180°)", Math.Min(r, 180 - r), 0, 2, "°");
        y.K.Ustaw(I("DZ_RAMA"), (float)((nam + 400) % 360)); Krok(s, y, 0.05);
        S("rama 40° od minimum: niewyraźne", y.ZdejmijNamiar(s).Pewny ? 1 : 0, 0, 0);
        S("namiary okrętu w misji", m.NamiaryOkretu, 2, 2);

        // 4. okręt milknie po depeszy; po 30 s ciszy namiaru nie ma
        while (m.Nadawanie.NadT >= 0) Krok(s, y, 1);
        Krok(s, y, 31);
        S("po depeszy cisza: namiar niemożliwy", y.ZdejmijNamiar(s).Ok ? 1 : 0, 0, 0);

        // 5. kontakt radarowy (B przy radarze, 2026-12-14): echo okrętu → namiar rzeczywisty i odległość dla nawigatora i radia
        s.Poz = new W3(m.CelX - 25000, s.Poz.Y, m.CelZ);
        y.K.Ustaw(I("RADAR_NAD"), 0); Krok(s, y, 0.1);
        S("radar wyłączony: kontaktu nie ma", y.ZglosKontakt(s).Ok ? 1 : 0, 0, 0);
        y.K.Ustaw(I("FE_SZYNA_10"), 1); y.K.Ustaw(I("BEZP12_3"), 1); y.K.Ustaw(I("RADAR_ZAS"), 1); y.K.Ustaw(I("RADAR_ANT"), 1);
        y.K.Ustaw(I("RADAR_TRYB"), 0); y.K.Ustaw(I("RADAR_STROJ"), 0.30f); y.K.Ustaw(I("RADAR_ZAKRES"), 2); y.K.Ustaw(I("RADAR_NAD"), 1);
        y.RadarGrzanie = 1; Krok(s, y, 0.2);
        var kr = y.ZglosKontakt(s);
        Console.WriteLine("    " + kr.Meldunek);
        S("echo na ekranie: kontakt przyjęty", kr.Ok ? 1 : 0, 1, 1);
        double prawd = (Math.Atan2(m.CelX - s.Poz.X, -(m.CelZ - s.Poz.Z)) / Jedn.Deg + 360) % 360;
        double dr = Math.Abs(((kr.Rzecz - prawd) % 360 + 540) % 360 - 180);
        S("namiar rzeczywisty kontaktu ≈ kierunek do okrętu", dr, 0, 2.5, "°");
        S("odległość kontaktu", kr.OdlMm * 1852 / 1000, 21, 29, "km");
        y.K.Ustaw(I("RADAR_STROJ"), 0.62f); Krok(s, y, 0.1);
        S("rozstrojony: brak echa, brak kontaktu", y.ZglosKontakt(s).Ok ? 1 : 0, 0, 0);
        y.K.Ustaw(I("RAX_LOW_WL"), 2); Krok(s, y, 0.5);
        S("RAX: okręt milczy", y.RadioStacja == Systemy.StacjaOkret ? 1 : 0, 0, 0);

        // 5. okręt widzi samolot (20 km) — meldunek alarmowy w ciągu ok. 20 s
        s.Poz = new W3(m.CelX - 20000, s.Poz.Y, m.CelZ);
        double czA = CzekajNaNadawanie(s, y, 60);
        S("widzi samolot: depesza po", czA, 0, 25, "s");
        S("depesza alarmowa (nieparzysty numer)", m.Nadawanie.Nr & 1, 1, 1);
        // 6. daleko poza zasięgiem: cisza
        s.Poz = new W3(m.CelX - 400000, s.Poz.Y, m.CelZ);
        Krok(s, y, 0.5);
        S("400 km: okrętu nie słychać", y.RadioStacja == Systemy.StacjaOkret ? 1 : 0, 0, 0);
    }
}
