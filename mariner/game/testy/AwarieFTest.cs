// Testy awarii z katalogu, sekcja F (Sim/SystemyAwarieF.cs): dotnet run -c Release -- awarie
using System;
using Mariner.Sim;

static class AwarieFTest
{
    const double Dt = 1.0 / 120;
    public static int Bledy;
    static int I(string id) => Kabina.I(id);

    static void S(string co, double v, double min, double max, string j = "")
    {
        bool ok = v >= min && v <= max;
        if (!ok) Bledy++;
        Console.WriteLine($"  [{(ok ? "OK" : "!!")}] {co}: {v:F2} {j} (oczekiwane {min}…{max})");
    }

    static (Samolot s, Systemy y) Nowy(Geometria geo, bool powietrze, double wysFt = 3000, double kt = 140)
    {
        var s = new Samolot(geo, 50000);
        var y = new Systemy { LosoweAwarie = false };
        if (powietrze) s.UstawWPowietrzu(new W3(0, wysFt * Jedn.Ft, 0), 70 * Jedn.Deg, kt); else s.UstawNaWodzie(new W3(0, 0, 0), 70 * Jedn.Deg);
        y.PoUstawieniu(s, powietrze);
        return (s, y);
    }

    static void Krok(Samolot s, Systemy y, double sek, Action? co = null)
    {
        for (int i = 0; i < sek * 120; i++)
        {
            s.Q.Katy(out _, out double poch, out double prze);
            s.Ster.Pochylenie = Math.Clamp(0.15 * (2 - poch / Jedn.Deg) - 2.0 * s.Om.X, -1, 1);
            s.Ster.Przechylenie = Math.Clamp(-1.5 * prze + 0.8 * s.Om.Z, -1, 1);
            s.Ster.Kierunek = Math.Clamp(3 * s.Beta, -1, 1);
            co?.Invoke();
            y.Krok(Dt, s);
            s.Krok(Dt);
        }
    }

    static double Wodowanie(Geometria geo, double vyCel, out Systemy y, out Samolot s)
    {
        s = new Samolot(geo, 48000);
        y = new Systemy { LosoweAwarie = false };
        s.UstawWPowietrzu(new W3(0, 40, 0), 0, 95);
        y.PoUstawieniu(s, true);
        y.K.Ustaw(I("KLAPY"), 2); s.KlapyKat = 0.75;
        double maxG = 0; bool dot = false;
        for (int i = 0; i < 120 * 40; i++)
        {
            double celVy = s.WysNadWoda > 8 ? -2.5 : vyCel;
            s.Q.Katy(out _, out double poch, out double prze);
            double cel = dot ? 6 : Math.Clamp(2 + 2.5 * (celVy - s.Vy), -4, 9);
            s.Ster.Pochylenie = Math.Clamp(0.12 * (cel - poch / Jedn.Deg) - 1.5 * s.Om.X, -1, 1);
            s.Ster.Przechylenie = Math.Clamp(-1.5 * prze + 0.8 * s.Om.Z, -1, 1);
            float g = (float)(dot ? 0 : Math.Clamp(0.35 + 0.05 * (85 - s.IasKt), 0, 1));
            y.K.Ustaw(I("PRZEP_L"), g); y.K.Ustaw(I("PRZEP_P"), g);
            y.Krok(Dt, s); s.Krok(Dt);
            if (s.NaWodzie) { dot = true; maxG = Math.Max(maxG, s.SilaHydro / (s.Masa * Jedn.G)); }
        }
        return maxG;
    }

    /// <summary>Uderzenie w wodę: normalne wodowanie nic nie niszczy; lot w wodę z dużą prędkością niszczy silniki i kadłub, samolot tonie.</summary>
    public static void Uderzenie(Geometria geo)
    {
        Console.WriteLine("Uderzenie w wodę: silniki, śmigła, kadłub");
        double g = Wodowanie(geo, -1.0, out var y, out var s);
        S("normalne wodowanie: silniki całe", (y.SilnikZniszczony[0] ? 1 : 0) + (y.SilnikZniszczony[1] ? 1 : 0), 0, 0);
        S("normalne wodowanie: kadłub cały", y.KadlubRozbity ? 1 : 0, 0, 0);
        S("normalne wodowanie: załoga bez wstrząsu", y.UderzenieZalogi, 0, 0, "g");
        Console.WriteLine($"  (wodowanie {g:F1} g)");

        s = new Samolot(geo, 48000);
        y = new Systemy { LosoweAwarie = false };
        s.UstawWPowietrzu(new W3(0, 400 * Jedn.Ft, 0), 0, 200);
        y.PoUstawieniu(s, true);
        y.K.Ustaw(I("PRZEP_L"), 1); y.K.Ustaw(I("PRZEP_P"), 1);
        double maxG = 0, tUderz = -1, minY = 0, kt = 0;
        for (int i = 0; i < 120 * 200; i++)
        {
            s.Q.Katy(out _, out double poch, out double prze);
            if (tUderz < 0)
            {
                s.Ster.Pochylenie = Math.Clamp(0.1 * (-12 - poch / Jedn.Deg) - 1.0 * s.Om.X, -1, 1);   // nurkowanie w wodę
                s.Ster.Przechylenie = Math.Clamp(-1.5 * prze + 0.8 * s.Om.Z, -1, 1);
            }
            else { s.Ster.Pochylenie = 0; s.Ster.Przechylenie = 0; }
            y.Krok(Dt, s); s.Krok(Dt);
            if (s.NaWodzie && tUderz < 0) { tUderz = i * Dt; kt = s.IasKt; }
            if (tUderz >= 0) { maxG = Math.Max(maxG, s.SilaHydro / (s.Masa * Jedn.G)); minY = Math.Min(minY, s.WysNadWoda); }
        }
        Console.WriteLine($"  (uderzenie przy {kt:F0} kt, {maxG:F1} g, woda w kadłubie {DziennikLotu.SumaWody(y):F1} t)");
        S("uderzenie: kadłub rozbity", y.KadlubRozbity ? 1 : 0, 1, 1);
        S("uderzenie: wstrząs dla załogi", y.UderzenieZalogi, 5, 100, "g");
        S("uderzenie: utrata prędkości groźna dla życia", RanyZalogi.WstrzasNaMiejscu(0, y.WstrzasZalogi, true, 3.5), 13, 1000, "m/s");
        S("uderzenie: oba silniki zniszczone", (y.SilnikZniszczony[0] ? 1 : 0) + (y.SilnikZniszczony[1] ? 1 : 0), 2, 2);
        S("uderzenie: śmigła stoją", Math.Max(s.Silniki[0].ObrotySilnika, s.Silniki[1].ObrotySilnika), 0, 100, "obr/min");
        S("po 3 min samolot zatonął (środek masy pod wodą)", -s.WysNadWoda, 1, 1000, "m");
        y.UruchomSilnik(0, s);
        for (int i = 0; i < 120 * 10; i++) { y.Krok(Dt, s); s.Krok(Dt); }
        S("zniszczony silnik nie rusza", s.Silniki[0].ObrotySilnika, 0, 100, "obr/min");
        y.PoUstawieniu(s, false);
        S("nowy lot: zniszczenia i woda wyczyszczone", (y.KadlubRozbity ? 1 : 0) + DziennikLotu.SumaWody(y), 0, 0);
    }

    /// <summary>Ile trwa gaszenie silnika od odcięcia paliwa: świeży, rozwinięty i pełny ogień, sam zawór albo cała procedura (user 2026-12-27: samo odcięcie gasiło w 2 s).</summary>
    public static void GaszenieSilnika(Geometria geo)
    {
        Console.WriteLine("F1a. gaszenie silnika: samo odcięcie paliwa jest powolne, cała procedura szybka, zwłoka kosztuje silnik");
        (double Czas, bool Silnik, bool Skrzydlo) Gas(double ogien, bool paliwo, bool procedura, double zwloka = 0, bool olej = false)
        {
            var (s, y) = Nowy(geo, true);
            y.MechanikAI = false;
            y.Wywolaj(Awaria.PozarSilnikaL, s);
            if (olej) y.Wywolaj(Awaria.WyciekOlejuL, s);
            y.PozarSilnika[0] = ogien;
            Krok(s, y, zwloka);
            if (paliwo) y.K.Ustaw(I("FE_PAL_SIL_L"), 0);
            if (procedura) { y.K.Ustaw(I("CHOR_OSL_L"), 1); y.K.Ustaw(I("CHOR_L"), 1); y.K.Ustaw(I("FE_OSLONY_L"), 0); }
            double t = 0;
            while (t < 400 && y.PozarSilnika[0] > 0 && !s.UrwaneCale[0]) { Krok(s, y, 1); t++; }
            Console.WriteLine($"  ogień {ogien:P0}, zwłoka {zwloka:F0} s, {(procedura ? "cała procedura" : "sam zawór")}{(olej ? ", wyciek oleju" : "")}: {t:F0} s, {s.IasKt:F0} kt, silnik {(s.SilnikUrwany[0] ? "odpadł" : "cały")}, skrzydło {(s.UrwaneCale[0] ? "odpadło" : "całe")}");
            return (t, s.SilnikUrwany[0], s.UrwaneCale[0]);
        }
        var a = Gas(0.15, true, false); var b = Gas(0.15, true, true);
        S("świeży ogień, sam zawór", a.Czas, 35, 70, "s");
        S("świeży ogień, cała procedura", b.Czas, 12, 25, "s");
        var c = Gas(0.5, true, false); var d = Gas(0.5, true, true);
        S("rozwinięty ogień, sam zawór", c.Czas, 90, 180, "s");
        S("rozwinięty ogień, cała procedura", d.Czas, 30, 60, "s");
        var e = Gas(1, true, true, 10); var f = Gas(1, true, false, 10); var g = Gas(1, true, true, 25);
        S("pełny ogień, 10 s zwłoki, cała procedura: silnik zostaje", e.Silnik ? 1 : 0, 0, 0);
        S("pełny ogień, 25 s zwłoki, cała procedura też nie ratuje silnika", g.Silnik ? 1 : 0, 1, 1);
        S("pełny ogień, 10 s zwłoki, sam zawór: silnik odpada", f.Silnik ? 1 : 0, 1, 1);
        S("pełny ogień, 25 s zwłoki: skrzydło jeszcze całe", g.Skrzydlo ? 1 : 0, 0, 0);
        S("wyciek oleju wydłuża gaszenie samym zaworem", Gas(0.15, true, false, 0, true).Czas - a.Czas, 5, 60, "s");
    }

    public static void Uruchom(Geometria geo)
    {
        Console.WriteLine("F1. pożar silnika: odcięcie paliwa i chorągiewka gasi, zignorowany przepala skrzydło");
        var (s, y) = Nowy(geo, true);
        y.MechanikAI = false;   // nikt nie reaguje na pożar: mechanik komputerowy sam odcinałby paliwo (sprawdza to test boty)
        Krok(s, y, 1);
        y.Wywolaj(Awaria.PozarSilnikaL, s);
        Krok(s, y, 20);
        double p20 = y.PozarSilnika[0];
        S("pożar rośnie, gdy paliwo idzie", p20, 0.2, 0.4);
        y.K.Ustaw(I("FE_PAL_SIL_L"), 0); y.K.Ustaw(I("CHOR_OSL_L"), 1); y.K.Ustaw(I("CHOR_L"), 1); y.K.Ustaw(I("ZAP_L"), 0);
        Krok(s, y, 60);
        S("po pełnej procedurze pożar gaśnie", y.PozarSilnika[0], 0, 0);
        S("po ugaszeniu osłona zostaje osmolona", y.Osmolenie[0], 0.05, 1);
        S("druga osłona czysta", y.Osmolenie[1], 0, 0);
        S("awaria zdjęta z listy", y.Awarie.Contains(Awaria.PozarSilnikaL) ? 1 : 0, 0, 0);
        (s, y) = Nowy(geo, true);
        y.MechanikAI = false;
        y.Wywolaj(Awaria.PozarSilnikaP, s);
        Krok(s, y, 200);
        S("zignorowany pożar: skrzydło urwane w ok. 3 min", s.Urwane[1] ? 1 : 0, 1, 1);

        GaszenieSilnika(geo);

        Console.WriteLine("F2. pożar w kadłubie: gaśnica gasi, bez gaśnicy nie; zwarcie prądnicy przy wzbudzeniu ON");
        (s, y) = Nowy(geo, true);
        y.Wywolaj(Awaria.PozarKadluba, s);
        int m = y.PozarMiejsce;
        S("pożar ma miejsce", m, 0, Systemy.MiejscaPozaru.Length - 1);
        y.K.Ustaw(I("OGIEN"), 1); Krok(s, y, 3);
        S("bez gaśnicy w ręku ogień nie maleje", y.PozarKadluba, 0.15, 1);
        y.K.Ustaw(I("GASNICA_2"), 1); Krok(s, y, 4);
        y.K.Ustaw(I("OGIEN"), 0);
        S("gaśnica ugasiła w kilka sekund", y.PozarKadluba, 0, 0);
        S("gaśnica częściowo zużyta", y.Gasnice[1], 1, 11.9, "s");
        (s, y) = Nowy(geo, true);
        y.MechanikAI = false;
        y.Wywolaj(Awaria.PradnicaL, s);
        Krok(s, y, 95);
        S("zwarcie prądnicy przy polu ON: bez losowych pożarów nie ma pożaru", y.PozarMiejsce, -1, -1);
        Systemy.LosowePozary = true;
        (s, y) = Nowy(geo, true);
        y.MechanikAI = false;
        y.Wywolaj(Awaria.PradnicaL, s);
        Krok(s, y, 95);
        Systemy.LosowePozary = false;
        S("zwarcie prądnicy przy polu ON (losowe pożary włączone): pożar u mechanika", y.PozarMiejsce, 0, 0);
        (s, y) = Nowy(geo, true);
        y.MechanikAI = false;
        y.Wywolaj(Awaria.PradnicaL, s); y.K.Ustaw(I("FE_GEN_L"), 0);
        Krok(s, y, 95);
        S("wzbudzenie OFF: bez pożaru", y.PozarMiejsce, -1, -1);

        Console.WriteLine("F2b. gaszenie w każdym miejscu pożaru; losowanie nie wybiera pożarów, resztę zostawia");
        for (int mp = 0; mp < Systemy.MiejscaPozaru.Length; mp++)
        {
            (s, y) = Nowy(geo, true);
            y.MechanikAI = false;
            y.ZapalKadlub(mp);
            int g = Array.IndexOf(new[] { 0, 1, 2, 3 }, mp switch { 1 => 2, 3 => 3, 5 => 2, _ => 1 });   // najbliższa gaśnica
            y.K.Ustaw(I($"GASNICA_{g + 1}"), 1); y.K.Ustaw(I("OGIEN"), 1);
            Krok(s, y, 10);
            S($"{Systemy.MiejscaPozaru[mp]}: ugaszony gaśnicą {g + 1}", y.PozarMiejsce, -1, -1);
        }
        (s, y) = Nowy(geo, true);
        y.K.Ustaw(I("FE_PAL_SIL_L"), 0);
        S("zawór paliwa OFF: w przewodzie nie ma się co palić", y.ZrodloOgnia(2) ? 1 : 0, 0, 0);
        S("prąd w sieci: tablica mechanika ma się od czego zapalić", y.ZrodloOgnia(0) ? 1 : 0, 1, 1);
        // pożar tylko z trafienia w sprzęt: pocisk obok (przedział koi) nie zapala nigdy, przez tablicę mechanika czasem
        int PozaryOd(W3 g, W3 kier) { int n = 0; for (int i = 0; i < 400; i++) { y.TrafienieWnetrza(s, g, kier, RodzajBroni.Km77); if (y.PozarMiejsce >= 0) { n++; y.PozarMiejsce = -1; } } y.Meldunki.Clear(); y.Awarie.Clear(); return n; }
        S("400 pocisków w przedział bez sprzętu: pożarów", PozaryOd(new W3(-1.2, 1.9, 10.5), new W3(1, 0, 0)), 0, 0);
        S("400 pocisków przez tablicę mechanika: pożarów", PozaryOd(new W3(1.25, 3.2, 6.9), new W3(-1, 0, 0)), 5, 40);
        Console.WriteLine("Sprzęt psuje się od przestrzelenia, płyty go chronią");
        double Zepsuty(W3 g, W3 kier, Func<bool> czy) { int n = 0; for (int i = 0; i < 400; i++) { (s, y) = Nowy(geo, true); y.Losuj(i); y.TrafienieWnetrza(s, g, kier, RodzajBroni.Km77); if (czy()) n++; } return n / 400.0; }
        S("7,7 mm przez nadajnik", Zepsuty(new W3(1.25, 2.8, 5.7), new W3(-1, 0, 0), () => y.Awarie.Contains(Awaria.LampaNadajnika)), 0.15, 0.4);
        S("7,7 mm przez odbiorniki", Zepsuty(new W3(1.25, 3.5, 4.65), new W3(-1, 0, 0), () => y.OdbiornikZepsuty >= 0), 0.15, 0.4);
        S("7,7 mm przez radar", Zepsuty(new W3(-1.25, 3.2, 4.5), new W3(1, 0, 0), () => y.RadarUsterka == 1 && y.RadarPrzestrzelony), 0.15, 0.4);
        S("7,7 mm z boku w tablicę mechanika", Zepsuty(new W3(1.25, 3.1, 6.95), new W3(-1, 0, 0), () => y.RozbiteZegary != 0), 0.15, 0.4);
        S("…od ogona zatrzymuje płyta", Zepsuty(new W3(0.6, 3.1, 8.5), new W3(0, 0, -1), () => y.RozbiteZegary != 0), 0, 0);
        S("pocisk obok sprzętu nic nie psuje", Zepsuty(new W3(-1.2, 1.9, 10.5), new W3(1, 0, 0), () => y.Awarie.Count > 0 || y.RozbiteZegary != 0), 0, 0);
        (s, y) = Nowy(geo, true);
        var los = new System.Collections.Generic.HashSet<Awaria>();
        for (int i = 0; i < 400; i++) { var t = y.LosowaAwaria(s); if (t is Awaria a0) los.Add(a0); y.Awarie.Clear(); }
        S("losowanie nie daje pożarów", los.Overlaps(new[] { Awaria.PozarSilnikaL, Awaria.PozarSilnikaP, Awaria.PozarKadluba }) ? 1 : 0, 0, 0);
        S("losowanie daje inne awarie (przetwornica, iskrownik, pompy)", los.Contains(Awaria.Przetwornica) && los.Contains(Awaria.IskrownikL) && los.Contains(Awaria.PompaPaliwaL) ? 1 : 0, 1, 1);

        Console.WriteLine("F3. korba klap");
        (s, y) = Nowy(geo, true, 3000, 100);
        y.Wywolaj(Awaria.SilnikKlap, s);
        y.K.Ustaw(I("KLAPY"), 1); y.K.Ustaw(I("KLAPY_KORBA"), 1); y.K.Ustaw(I("KLAPY_KORBA_KREC"), 1);
        var sk = s; Krok(s, y, 30, () => sk.Ster.Pochylenie += 0.6);   // nos wyżej: zostać poniżej 108 kt, szybciej klapy się niszczą
        S("30 s kręcenia opuszcza klapy o ok. 40 %", s.KlapyKat, 0.3, 0.5);
        y.K.Ustaw(I("KLAPY_KORBA_KREC"), 0); double kk = s.KlapyKat; Krok(s, y, 5);
        S("bez kręcenia klapy stoją", Math.Abs(s.KlapyKat - kk), 0, 0.001);

        Console.WriteLine("F4. ręczna pompa paliwa");
        (s, y) = Nowy(geo, true);
        y.MechanikAI = false;
        y.ZbiornikGal[0] = 50; s.MasaPaliwaKg = y.SumaPaliwaKg; y.K.Ustaw(I("FE_PAL_KRZYZ"), 1); y.K.Ustaw(I("FE_PAL_KADL"), 2); y.K.Ustaw(I("FE_ZBIORNIK_L"), 1); y.K.Ustaw(I("FE_ZBIORNIK_P"), 1);
        double l0 = y.ZbiornikGal[0];
        y.K.Ustaw(I("POMPA_PAL_RECZNA"), 1); Krok(s, y, 60); y.K.Ustaw(I("POMPA_PAL_RECZNA"), 0);
        S("minuta pompowania dolewa do skrzydła (minus spalanie)", y.ZbiornikGal[0] - l0, 4, 9, "gal");

        Console.WriteLine("F5. zrzut paliwa");
        (s, y) = Nowy(geo, true);
        double sr0 = y.ZbiornikGal[3] + y.ZbiornikGal[4];
        foreach (var id in new[] { "FE_ZRZUT_OSL_SR", "FE_ZRZUT_OSL_TYL", "FE_ZRZUT_SR", "FE_ZRZUT_TYL" }) y.K.Ustaw(I(id), 1);
        Krok(s, y, 60);
        S("minuta zrzutu z dwóch zbiorników", y.ZrzuconoGal, 78, 82, "gal");
        S("zbiorniki kadłubowe ubyło", sr0 - y.ZbiornikGal[3] - y.ZbiornikGal[4], 78, 88, "gal");
        S("samolot lżejszy o zrzucone paliwo", (50000 * Jedn.Lb - s.Masa), y.ZrzuconoGal * Systemy.KgNaGal, y.ZrzuconoGal * Systemy.KgNaGal + 200, "kg");

        Console.WriteLine("F6/F12. woda w kadłubie: twarde wodowanie, pompa zęzowa, uszczelnianie");
        double gNorm = Wodowanie(geo, -0.5, out y, out s);
        S("normalne wodowanie: przeciążenie od wody", gNorm, 0.5, 2.9, "g");
        S("normalne wodowanie: bez przecieku", y.PrzeciekMiejsce, -1, -1);
        double gTw = Wodowanie(geo, -4.0, out y, out s);
        Console.WriteLine($"    twarde wodowanie (4 m/s): {gTw:F2} g");
        S("twarde wodowanie przebija dno", y.PrzeciekMiejsce, 1, 2);
        // nadwyrężenie zostaje (2027-01-02)
        { var n = new Samolot(geo, 48000); double wPrzed = n.WytrzymaloscSkrzydla(0); n.NadwyrezOdUderzenia(4.2); S("uderzenie 4,2 g: tyle wytrzymałości zostaje skrzydłu", n.WytrzymaloscSkrzydla(0) / wPrzed, 0.7, 0.85);
          S("łagodniejsze (3 g) nic nie nadwyręża", new Samolot(geo, 48000).NadwyrezOdUderzenia(3.0) ? 1 : 0, 0, 0); n.Napraw(); S("naprawa przywraca", n.WytrzymaloscSkrzydla(0), 1, 1); }
        // gładka woda: na fali zanurzenie w jednej chwili skacze o ±0,1 m, a przeciek daje kilka cm
        Ocean.UstawStan(0);
        (s, y) = Nowy(geo, false);
        Krok(s, y, 30);
        double z0 = s.ZanurzenieKadluba;
        y.Wywolaj(Awaria.PrzeciekKadluba, s);
        Krok(s, y, 120);
        S("2 min przecieku na wodzie: woda w kadłubie", y.Woda[1], 0.3, 1.0, "m³");
        S("samolot siedzi głębiej", s.ZanurzenieKadluba - z0, 0.005, 0.5, "m");
        Ocean.UstawStan(1.0);
        double w0 = y.Woda[1];
        y.K.Ustaw(I("PRZECIEK"), 1); Krok(s, y, 26); y.K.Ustaw(I("PRZECIEK"), 0);
        y.K.Ustaw(I("ZEZA_WYBOR"), 2); y.K.Ustaw(I("ZEZA_POMPA"), 1); Krok(s, y, 120);
        S("uszczelnione + pompa: wody ubywa", y.Woda[1] - (w0 + 0.006 * 26), -1, 0, "m³");

        S("wszystko uszczelnione", y.Uszczelnienie, 1, 1);
        {   // dziury w kilku przedziałach naraz: uszczelnia się je po kolei, od największej
            y.Przeciek[3] = 5; y.Przeciek[2] = Math.Max(y.Przeciek[2], 0) + 2; y.PrzeciekMiejsce = 3;
            y.K.Ustaw(I("PRZECIEK"), 1); Krok(s, y, 26);
            S("po pierwszej dziurze kolej na następną", y.PrzeciekMiejsce, 2, 2);
            Krok(s, y, 26);
            S("bez nowego chwytu druga dziura cieknie dalej", y.Uszczelnienie, 0, 0);
            y.K.Ustaw(I("PRZECIEK"), 1); Krok(s, y, 26);
            S("obie dziury uszczelnione", y.Uszczelnienie, 1, 1);
            S("po uszczelnieniu cieknie 15%", y.Przeciek[3], 0.74, 0.76, "L/s");
            y.Przeciek[3] += 2.5; y.PrzeciekMiejsce = 3;
            S("nowa dziura w tym samym przedziale znowu do uszczelnienia", y.Uszczelnienie, 0, 0);
            y.K.Ustaw(I("PRZECIEK"), 1); Krok(s, y, 26); y.K.Ustaw(I("PRZECIEK"), 0);
        }
        y.K.Ustaw(I("PRZECIEK"), 0); y.K.Ustaw(I("ZEZA_WYBOR"), 0); y.Meldunki.Clear(); Krok(s, y, 1);
        S("zawór na OFF: pompa mówi dlaczego i dokąd przestawić", y.Meldunki.Exists(m => m.StartsWith("Pompa zęzowa: zawór wyboru na OFF") && m.Contains("przestawić zawór na")) ? 1 : 0, 1, 1);
        y.K.Ustaw(I("ZEZA_POMPA"), 0); y.K.Ustaw(I("FE_PAL_KRZYZ"), 0); y.K.Ustaw(I("POMPA_PAL_RECZNA"), 1); y.Meldunki.Clear(); Krok(s, y, 1);
        S("ręczna pompa paliwa bez CROSSOVER mówi dlaczego nie tłoczy", y.Meldunki.Exists(m => m.Contains("CROSSOVER")) ? 1 : 0, 1, 1);
        y.K.Ustaw(I("POMPA_PAL_RECZNA"), 0);
        Console.WriteLine("F9. pompa podciśnienia jednej strony");
        (s, y) = Nowy(geo, true);
        y.Wywolaj(Awaria.PompaPodcisnienia, s); Krok(s, y, 10);
        S("jedna pompa: podciśnienie spada, ale żyroskopy żyją", y.Podcisnienie, 2.5, 3.2, "inHg");

        Console.WriteLine("F11. klapy powyżej 108 kt");
        (s, y) = Nowy(geo, true, 3000, 150);
        s.KlapyKat = 0.5; y.K.Ustaw(I("KLAPY"), 1); Krok(s, y, 8);
        S("klapy przy 150 kt: uszkodzone", y.Awarie.Contains(Awaria.KlapyUszkodzone) ? 1 : 0, 1, 1);
        double kz = s.KlapyKat; y.K.Ustaw(I("BEZP_KLAPY"), 1); y.K.Ustaw(I("KLAPY"), 0); Krok(s, y, 5);
        S("uszkodzone klapy się nie chowają", Math.Abs(s.KlapyKat - kz), 0, 0.001);

        Console.WriteLine("F13. radio: przegrzana lampa nadajnika i wymiana z zapasu");
        (s, y) = Nowy(geo, true);
        y.K.Ustaw(I("GO9_ZAS"), 1); Krok(s, y, 35); y.K.Ustaw(I("GO9_WN"), 1);
        y.K.Ustaw(I("GO9_PA"), 0.0f); y.K.Ustaw(I("RADIO_KLUCZ"), 1); Krok(s, y, 30); y.K.Ustaw(I("RADIO_KLUCZ"), 0);
        S("klucz przy rozstrojonym PA: lampa spalona", y.Awarie.Contains(Awaria.LampaNadajnika) ? 1 : 0, 1, 1);
        y.K.Ustaw(I("RADIO_LAMPY"), 1); Krok(s, y, 13);
        S("wymiana przy włączonym nadajniku nie idzie", y.Awarie.Contains(Awaria.LampaNadajnika) ? 1 : 0, 1, 1);
        y.K.Ustaw(I("GO9_ZAS"), 0); Krok(s, y, 13); y.K.Ustaw(I("RADIO_LAMPY"), 0);
        S("po wymianie nadajnik sprawny", y.Awarie.Contains(Awaria.LampaNadajnika) ? 1 : 0, 0, 0);
        S("zapas lamp", y.LampyZapasowe, 2, 2);

        Console.WriteLine("F14. radar: restart po zaniku");
        (s, y) = Nowy(geo, true);
        y.K.Ustaw(I("RADAR_ZAS"), 1); y.K.Ustaw(I("RADAR_NAD"), 1); Krok(s, y, 65);
        y.Wywolaj(Awaria.Radar, s); Krok(s, y, 1);
        S("zanik: radar nie nadaje", y.RadarNadaje ? 1 : 0, 0, 0);
        y.K.Ustaw(I("RADAR_ZAS"), 0); Krok(s, y, 62); y.K.Ustaw(I("RADAR_ZAS"), 1); Krok(s, y, 65);
        S("po restarcie nadaje (pełny albo słaby)", y.RadarNadaje ? 1 : 0, 1, 1);

        Console.WriteLine("F16. olej autopilota");
        (s, y) = Nowy(geo, true);
        y.Wywolaj(Awaria.OlejAutopilota, s); Krok(s, y, 120);
        S("ciśnienie oleju AP poniżej progu 100 psi", y.OlejAp, 0, 99, "psi");

        Console.WriteLine("F17. oblodzenie w chmurze nad izotermą 0 °C");
        (s, y) = Nowy(geo, true, 17000, 150);
        y.ChmuraCzas = 300; Krok(s, y, 150);
        S("lód na skrzydłach po 2,5 min w chmurze", y.LodPlatowca, 0.4, 0.6);
        y.K.Ustaw(I("FE_ODLODZ_SKRZ"), 1); Krok(s, y, 40);
        S("odladzacze zbijają lód", y.LodPlatowca, 0, 0.1);

        Console.WriteLine("F20. woda w paliwie: spust osadnika");
        (s, y) = Nowy(geo, true);
        y.MechanikAI = false;
        y.Wywolaj(Awaria.WodaWPaliwie, s); Krok(s, y, 20);
        S("silnik przerywa (awaria trwa)", y.Awarie.Contains(Awaria.WodaWPaliwie) ? 1 : 0, 1, 1);
        y.K.Ustaw(I("FE_PAL_SPUST"), 1); Krok(s, y, 27);
        S("spust 25 s usuwa wodę", y.Awarie.Contains(Awaria.WodaWPaliwie) ? 1 : 0, 0, 0);

        Console.WriteLine("Losowanie: awarie tylko z warunków się nie losują");
        (s, y) = Nowy(geo, true);
        bool zly = false;
        for (int k = 0; k < 200; k++) { y.Napraw(s); var a = y.LosowaAwaria(s); if (a is Awaria.KlapyUszkodzone or Awaria.PrzeciekKadluba) zly = true; }
        S("klapy uszkodzone i przeciek nie z losowania", zly ? 1 : 0, 0, 0);
        y.Napraw(s);
        S("F8 zeruje wodę, pożary i osmolenie", y.Woda[1] + y.PozarKadluba + y.PozarSilnika[0] + y.Osmolenie[0] + y.Osmolenie[1], 0, 0);
    }
}
