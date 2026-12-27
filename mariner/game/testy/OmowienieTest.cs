// Testy omówienia po misji (Sim/Omowienie.cs): dotnet run -c Release -- omowienie
// Cała misja w skrócie: start w powietrzu, awarie (jedna opanowana, jedna zostawiona, jedna nienaprawialna),
// kontakt radarem, meldunek, podejście i prawdziwe wodowanie przy bazie; potem raport, oceny i pakowanie do sieci.
using System;
using Mariner.Sim;

static class OmowienieTest
{
    const double Dt = 1.0 / 120;
    public static int Bledy;
    static int I(string id) => Kabina.I(id);
    static double iPoch;

    static void S(string co, double v, double min, double max, string j = "")
    {
        bool ok = v >= min && v <= max;
        if (!ok) Bledy++;
        Console.WriteLine($"  [{(ok ? "OK" : "!!")}] {co}: {v:F2} {j} (oczekiwane {min}…{max})");
    }

    static void Krok(Samolot s, Systemy y, double sek, double celPoch = 2, Func<bool>? stop = null)
    {
        for (int i = 0; i < sek * 120; i++)
        {
            s.Q.Katy(out _, out double poch, out double prze);
            double e = celPoch - poch / Jedn.Deg;
            iPoch = Math.Clamp(iPoch + e * Dt, -40, 40);
            s.Ster.Pochylenie = Math.Clamp(0.15 * e + 0.08 * iPoch - 2.0 * s.Om.X, -1, 1);
            s.Ster.Przechylenie = Math.Clamp(-1.5 * prze + 0.8 * s.Om.Z, -1, 1);
            s.Ster.Kierunek = Math.Clamp(3 * s.Beta, -1, 1);
            y.Krok(Dt, s);
            s.Krok(Dt);
            if (stop != null && stop()) return;
        }
    }

    /// <summary>Podejście i wodowanie: zadane opadanie przy wodzie, mały gaz, aż samolot stanie.</summary>
    static void Wodowanie(Samolot s, Systemy y, double vyBlisko, double klapy = 0.75, double kt = 90, double pochPo = 3.5)
    {
        iPoch = 0;
        s.KlapyKat = klapy; y.K.Ustaw(I("KLAPY"), 1);   // przełącznik w środku (klapy stoją)
        for (int i = 0; i < 120 * 120 && y.Misja.Etap != EtapMisji.Koniec; i++)
        {
            bool woda = y.Misja.Dziennik.Przyziemienie;
            double celVy = s.WysNadWoda > 12 ? -2.5 : vyBlisko;
            double eVy = celVy - s.Vy;
            float gaz = woda ? 0 : (float)Math.Clamp(0.35 + 0.05 * (kt - s.IasKt), 0.05, 1);
            y.K.Ustaw(I("PRZEP_L"), gaz); y.K.Ustaw(I("PRZEP_P"), gaz);
            Krok(s, y, Dt, woda ? pochPo : Math.Clamp(3 + 0.8 * eVy, -1, 8));
            if (Environment.GetEnvironmentVariable("OM_DBG") != null && i % 60 == 0) Console.WriteLine($"    t={i * Dt:F1} h={s.WysNadWoda:F1} vy={s.Vy:F2} ias={s.IasKt:F0} woda={s.NaWodzie}");
        }
    }

    static double UderzenieWody(Geometria geo, double lb)
    {
        var s = new Samolot(geo, lb); s.Wiatr.Turbulencja = 0; s.Wiatr.PredkoscKt = 0;
        var y = new Systemy { LosoweAwarie = false };
        s.UstawWPowietrzu(new W3(1500, 60, 1500), 0, 95); y.PoUstawieniu(s, true); y.Misja = new Misja(4242);
        Krok(s, y, 0.2); Wodowanie(s, y, -0.6);
        return y.Misja.Dziennik.PrzyzG;
    }

    public static void Uruchom(Geometria geo)
    {
        var s = new Samolot(geo, 48000); s.Wiatr.Turbulencja = 0; s.Wiatr.PredkoscKt = 0;
        var y = new Systemy { LosoweAwarie = false };
        Misja.WymagajKotwicy = false;   // ten test kończy się na wodowaniu; kotwiczenie ma osobny test (kotwica)
        s.UstawWPowietrzu(new W3(0, 1500 * Jedn.Ft, 0), 70 * Jedn.Deg, 140);
        y.PoUstawieniu(s, true);
        y.Misja = new Misja(4242);
        Krok(s, y, 1);
        var d = y.Misja.Dziennik;
        S("dziennik: start zapisany", d.CzasStartu, 0, 1, "s");
        // awarie: przetwornica (mechanik wyłącza INVERTER na 10 s), pompa podciśnienia L (nienaprawialna), regulator P (nikt nie reaguje)
        y.Wywolaj(Awaria.Przetwornica, s); y.Wywolaj(Awaria.PompaPodcisnienia, s); y.Wywolaj(Awaria.RegulatorP, s);
        Krok(s, y, 5);
        y.K.Ustaw(I("FE_INWERTER"), 0);
        for (int i = 0; i < 11 * 120; i++) y.Krok(1.0 / 120, s);   // samolot stoi w miejscu: 11 s przerwy nie zmienia wodowania niżej
        y.K.Ustaw(I("FE_INWERTER"), 1); Krok(s, y, 1);
        S("awarie w dzienniku", d.Awarie.Count, 3, 3);
        S("przetwornica usunięta (INVERTER OFF na 10 s)", d.Awarie.Find(w => w.A == Awaria.Przetwornica)!.Usunieta, 14, 17, "s");
        S("regulator P nieopanowany", d.Awarie.Find(w => w.A == Awaria.RegulatorP)!.Opanowana, -1, -1);
        // kontakt radarem (30 km od okrętu, radar ciepły)
        s.Poz = new W3(y.Misja.CelX + 30000, s.Poz.Y, y.Misja.CelZ);
        y.K.Ustaw(I("RADAR_ZAS"), 1); y.K.Ustaw(I("RADAR_NAD"), 1); y.K.Ustaw(I("RADAR_ZAKRES"), 2); y.K.Ustaw(I("RADAR_STROJ"), 0.3f);
        y.RadarGrzanie = 1; Krok(s, y, 0.5);
        S("kontakt", (int)y.Misja.Etap, 2, 2);
        S("odległość wykrycia", d.OdlWykryciaM / 1000, 28, 32, "km");
        Krok(s, y, 180);   // 3 min do meldunku
        y.PotwierdzeniaBazy++; y.MeldunkiKontaktu++; Krok(s, y, 0.1);
        S("meldunek przyjęty", (int)y.Misja.Etap, 3, 3);
        // podejście: blisko bazy, nisko
        s.UstawWPowietrzu(new W3(1500, 60, 1500), 0, 95);
        Krok(s, y, 0.2);
        S("podejście", (int)y.Misja.Etap, 4, 4);
        Wodowanie(s, y, -0.6);
        S("misja zakończona wodowaniem", (int)y.Misja.Etap, 5, 5);
        S("przyziemienie: opadanie (cel ~120 ft/min, prosty regulator)", d.PrzyzVyFpm, 40, 450, "ft/min");
        // jedno wodowanie to loteria (100 lb masy zmienia uderzenie z 1,1 na 2,1 g), więc liczy się mediana pięciu
        var gLad = new double[5];
        for (int i = 0; i < 5; i++) gLad[i] = UderzenieWody(geo, 47600 + 200 * i);
        Array.Sort(gLad);
        S($"przyziemienie: uderzenie wody, mediana z 5 ({gLad[0]:F2}…{gLad[4]:F2} g)", gLad[2], 0.5, 1.8, "g");
        var r = RaportMisji.Z(y.Misja, s, y);
        r.Zaloga.Add(("pilot", "Jan", 0)); r.Zaloga.Add(("nawigator", "Ola", 2));
        r.UstawNawigacje("Ola", 2.5f, 6f, 1.2f, 4.0f, 3);
        Console.WriteLine($"    wynik: {r.Wynik()}, wodowanie {r.OpisWodowania()} ({RaportMisji.Slownie(r.OcenaWodowania())}), meldunek {RaportMisji.Slownie(r.OcenaMeldunku())}, "
            + $"nawigacja {RaportMisji.Slownie(r.OcenaNawigacji())}, wykrycie {RaportMisji.Slownie(r.OcenaWykrycia())}, awarie {RaportMisji.Slownie(r.OcenaAwarii())}");
        foreach (var a in r.Awarie) Console.WriteLine($"    awaria {DziennikLotu.Nazwa((Awaria)a.A)}: od {a.Od:F0} s, usunięta {a.Usunieta:F0}, opanowana {a.Opanowana:F0}, skutek „{a.Skutek}”");
        S("wynik: zadanie wykonane", r.Wynik() == "ZADANIE WYKONANE" ? 1 : 0, 1, 1);
        S("ocena meldunku (3 min) = bardzo dobrze", (int)r.OcenaMeldunku(), 1, 1);
        S("ocena wodowania co najmniej dobrze", (int)r.OcenaWodowania(), 1, 2);
        S("ocena nawigacji (4 km przy kontakcie) = dobrze", (int)r.OcenaNawigacji(), 2, 2);
        S("ocena awarii: regulator zostawiony = nie bardzo dobrze", (int)r.OcenaAwarii(), 2, 4);
        // (podejście ustawione na nowo — UstawWPowietrzu przelicza masę paliwa, więc zużycie z testu jest małe)
        S("zużyte paliwo policzone", r.PaliwoZuzyteGal, 0, 500, "gal");
        // sieć: pakowanie i rozpakowanie
        var b = r.Pakuj();
        var r2 = RaportMisji.Rozpakuj(b)!;
        S("raport po sieci: rozmiar", b.Length, 100, 2000, "B");
        S("raport po sieci: awarie", r2.Awarie.Count, 3, 3);
        S("raport po sieci: załoga", r2.Zaloga.Count, 2, 2); S("raport po sieci: ranny nawigator", r2.Zaloga[1].Stan, 2, 2);
        S("raport po sieci: opadanie", r2.PrzyzVyFpm, r.PrzyzVyFpm - 0.01, r.PrzyzVyFpm + 0.01, "ft/min");
        S("raport po sieci: nawigacja", r2.NawPrzyKontakcieKm, 4, 4, "km");
        S("raport po sieci: ten sam wynik", r2.Wynik() == r.Wynik() && r2.OcenaAwarii() == r.OcenaAwarii() ? 1 : 0, 1, 1);
        S("zepsute dane nie wywalają gry", RaportMisji.Rozpakuj(new byte[] { 1, 2, 3 }) == null ? 1 : 0, 1, 1);

        // twarde wodowanie: 900 ft/min przy wodzie → niedostatecznie, pęknięte dno
        s = new Samolot(geo, 48000); s.Wiatr.Turbulencja = 0; s.Wiatr.PredkoscKt = 0;
        y = new Systemy { LosoweAwarie = false };
        s.UstawWPowietrzu(new W3(1500, 60, 1500), 0, 95); y.PoUstawieniu(s, true);
        y.Misja = new Misja(7); y.Misja.Etap = EtapMisji.Powrot;
        Krok(s, y, 0.1);
        Wodowanie(s, y, -6);
        r = RaportMisji.Z(y.Misja, s, y);
        Console.WriteLine($"    twarde: {r.PrzyzVyFpm:F0} ft/min, {r.PrzyzG:F2} g, odbicia {r.Odbicia}, {r.OpisWodowania()}, woda {r.WodaT:F1} t");
        S("twarde wodowanie: opadanie", r.PrzyzVyFpm, 600, 1200, "ft/min");
        S("twarde wodowanie: ocena niedostatecznie", (int)r.OcenaWodowania(), 4, 4);
        S("twarde wodowanie: zadanie częściowo (bez meldunku)", r.Wynik() == "ZADANIE WYKONANE CZĘŚCIOWO" ? 1 : 0, 1, 1);
    }
}
