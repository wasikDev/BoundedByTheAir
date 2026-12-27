// Testy km .50 strzelców (Sim/Km.cs): kadencja, skrzynka, zacięcia przy długich seriach, wymiana skrzynki, balistyka pocisku.
// dotnet run -c Release -- km
using System;
using Mariner.Sim;

static class KmTest
{
    public static int Bledy;

    static void S(string co, double v, double min, double max, string j = "")
    {
        bool ok = v >= min && v <= max;
        if (!ok) Bledy++;
        Console.WriteLine($"  [{(ok ? "OK" : "!!")}] {co}: {v:F2} {j} (oczekiwane {min}…{max})");
    }

    static void Czekaj(Km k) { for (int i = 0; i < 2000 && k.Czynnosc > 0; i++) k.Krok(1 / 60.0, false); }

    /// <summary>Wieżyczka: gałka napinania FIRE/SAFE, niewypał i utkwiona łuska (AN 01-35EE-1, s. 67).</summary>
    static void Napinanie()
    {
        static int J(StanKm a, StanKm b) => a == b ? 1 : 0;
        const double dt = 1 / 60.0;
        var k = Km.Wiezyczka(3); k.Zaciecia[1] = Zaciecie.Niewypal; int n = 0;
        for (int i = 0; i < 60; i++) { n += k.Krok(dt, true); foreach (int l in k.LufyStrzalow) if (l == 1) Bledy++; }
        S("zacięta lewa lufa: prawa strzela dalej", n, 12, 14, "szt./s");
        int przed = k.Amunicja; k.Obsluga(); Czekaj(k);
        S("  napięcie usuwa niewypał", k.SprawneLufy, 2, 2); S("  nabój z drugiej komory wypada", przed - k.Amunicja, 1, 1);
        k.Zaciecia[0] = Zaciecie.Luska;
        k.Napnij(false); Czekaj(k); S("łuska: samo napięcie nie pomaga", k.SprawneLufy, 1, 1);
        S("  ręka bez cofniętego zamka nic nie robi", k.WyjmijLuske(0) ? 1 : 0, 0, 0);
        k.Napnij(true); Czekaj(k); S("  SAFE: zamki z tyłu", J(k.Stan, StanKm.ZamekZTylu), 1, 1); S("  i nie strzela", k.Krok(dt, true), 0, 0);
        S("  ręka wyjmuje łuskę", k.WyjmijLuske(0) ? 1 : 0, 1, 1); Czekaj(k); S("  zamki dalej z tyłu", J(k.Stan, StanKm.ZamekZTylu), 1, 1);
        k.Napnij(false); Czekaj(k); S("  FIRE: gotowa", J(k.Stan, StanKm.Gotowy) * k.SprawneLufy, 2, 2);
        k.Amunicja = 0; k.Stan = StanKm.Pusty; k.Obsluga(); Czekaj(k); S("nowa taśma czeka na napięcie", J(k.Stan, StanKm.Nienapiety), 1, 1);
        k.Obsluga(); Czekaj(k); S("  po napięciu gotowa", J(k.Stan, StanKm.Gotowy), 1, 1);
        k.Zaciecia[0] = k.Zaciecia[1] = Zaciecie.Luska; k.Stan = StanKm.Zaciety;
        var z = Km.Wiezyczka(1); z.Rozpakuj(k.Pakuj()); S("zacięcia przez sieć", z.Zaciecia[0] == Zaciecie.Luska && z.Zaciecia[1] == Zaciecie.Luska && z.Stan == StanKm.Zaciety ? 1 : 0, 1, 1);
        k.ObslugaBota(); Czekaj(k); S("bot usuwa łuski", J(k.Stan, StanKm.Gotowy) * k.SprawneLufy, 2, 2);
        int zac = 0, luski = 0;
        for (int i = 0; i < 200; i++)
        {
            var b = Km.Wiezyczka(1000 + i);
            for (int t = 0; t < 60 * 20 && b.SprawneLufy == 2; t++) b.Krok(dt, true);
            if (b.JestZaciecie) zac++; if (b.JestLuska) luski++;
        }
        S("wieżyczka, 20 s ciągłego ognia: zacięcia", zac / 2.0, 30, 100, "%"); S("  w tym utkwione łuski", 100.0 * luski / zac, 20, 60, "%");
        var np = new NapedWiezy { Cisnienie = 1 }; int ile = 0; while (np.Napnij()) ile++;
        S("napięć bez pompy z pełnego ciśnienia", ile, 3, 5);
    }

    public static void Uruchom()
    {
        const double dt = 1.0 / 60;
        // kadencja: 3 s ciągłego ognia z zimnej lufy (zacięcie możliwe, więc kilka prób z różnym ziarnem)
        int najw = 0;
        for (int z = 1; z <= 5; z++)
        {
            var k = new Km(z); int n = 0;
            for (int i = 0; i < 180; i++) n += k.Krok(dt, true);
            najw = Math.Max(najw, n);
        }
        S("strzałów w 3 s ognia", najw, 38, 41, "szt. (800/min)");

        // seria krótka: pierwszy strzał od razu po naciśnięciu
        var kk = new Km(3);
        S("strzałów w pierwszej klatce", kk.Krok(dt, true), 1, 1);

        // długie serie: zacięcia (średnio, 200 prób po 250 strzałów ciągiem) vs krótkie serie z przerwami
        int zacDlugie = 0, zacKrotkie = 0;
        for (int z = 0; z < 200; z++)
        {
            var k = new Km(100 + z);
            for (int i = 0; i < 60 * 20 && k.Stan == StanKm.Gotowy; i++) k.Krok(dt, true);
            if (k.Stan == StanKm.Zaciety) zacDlugie++;
            var k2 = new Km(500 + z);
            for (int s = 0; s < 20 && k2.Stan == StanKm.Gotowy; s++)   // 20 serii po ~0,75 s (10 strzałów), 4 s przerwy
            {
                for (int i = 0; i < 45; i++) k2.Krok(dt, true);
                for (int i = 0; i < 240; i++) k2.Krok(dt, false);
            }
            if (k2.Stan == StanKm.Zaciety) zacKrotkie++;
        }
        S("zacięcia: cała skrzynka jedną serią", zacDlugie / 2.0, 50, 100, "%");
        S("zacięcia: 20 krótkich serii", zacKrotkie / 2.0, 0, 15, "%");

        // pusta skrzynka → R = nowa (7 s), potem pełna; po 3 zapasowych koniec
        var kw = new Km(9);
        int razem = 0;
        for (int i = 0; i < 60 * 1500 && (kw.Skrzynki > 0 || kw.Amunicja > 0); i++)
        {
            razem += kw.Krok(dt, kw.Stan == StanKm.Gotowy && i % 600 < 60);   // serie 1 s co 10 s (25 min)
            if (kw.Stan is StanKm.Pusty or StanKm.Zaciety) kw.Obsluga();
        }
        S("wystrzelone: 400 na początek + 3 skrzynki", razem, 1300, 1300, "szt.");
        S("pełny km burtowy nie wymienia skrzynki", new Km(9).Obsluga() ? 1 : 0, 0, 0);
        var kp = new Km(4); kp.Amunicja = 0; kp.Stan = StanKm.Pusty; kp.Obsluga();
        double t = 0; while (kp.Stan == StanKm.WymianaSkrzynki) { kp.Krok(dt, false); t += dt; }
        S("czas wymiany skrzynki", t, 6.9, 7.1, "s");
        S("po wymianie w skrzynce", kp.Amunicja, 300, 300, "szt.");
        var kt = Km.Wiezyczka(5); kt.Amunicja = 0; kt.Stan = StanKm.Pusty;
        double Laduj(Km k) { double c = 0; k.Obsluga(); while (k.Stan == StanKm.WymianaSkrzynki) { k.Krok(dt, false); c += dt; } return c; }
        S("wieżyczka: pusta → pełna z 3 skrzynek", Laduj(kt), 24.5, 25.5, "s"); S("  naboje", kt.Amunicja, 800, 800); S("  zapas", kt.Skrzynki, 0, 0);
        kt.Amunicja = 0; kt.Stan = StanKm.Pusty; S("  bez zapasu nie ładuje", Laduj(kt), 0, 0);
        kt.Skrzynki++; S("  jedna doniesiona skrzynka", Laduj(kt), 8, 9, "s"); S("  naboje", kt.Amunicja, 300, 300);
        kt.Skrzynki++; kt.Amunicja = 250; kt.Stan = StanKm.Gotowy; Laduj(kt); S("  dokłada do reszty taśmy", kt.Amunicja, 550, 550);
        S("  pełny zapas nie przyjmuje", new Km(1).PrzyjmieSkrzynke ? 1 : 0, 0, 0);
        Napinanie();
        var kr = new Km(4); kr.Rozpakuj(new Km(7) { Amunicja = 123, Skrzynki = 2, Stan = StanKm.Zaciety }.Pakuj());
        S("pakowanie stanu (amunicja)", kr.Amunicja, 123, 123); S("pakowanie stanu (zacięty)", kr.Stan == StanKm.Zaciety ? 1 : 0, 1, 1);

        // balistyka: pocisk M2 z 866 m/s poziomo z 300 m — prędkość i opad po 500 m (FM 23-65: ~ 2 220 ft/s na 600 yd)
        var p = new Pocisk { P = new W3(0, 300, 0), V = new W3(866, 0, 0) };
        while (p.P.X < 500) p.Krok(0.001);
        S("prędkość po 500 m", p.V.Dl, 650, 730, "m/s");
        S("opad po 500 m", 300 - p.P.Y, 1.2, 2.0, "m");
        S("czas lotu 500 m", p.T, 0.62, 0.72, "s");
        while (p.P.X < 1000) p.Krok(0.001);
        S("prędkość po 1000 m", p.V.Dl, 470, 600, "m/s");
    }
}
