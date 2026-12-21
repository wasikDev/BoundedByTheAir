using System;
using Mariner.Sim;

/// <summary>Postawa stojącej załogi przy przeciążeniach (Sim/PostawaZalogi.cs, 2026-12-21): lot spokojny i zakręt skoordynowany
/// nie przewracają; popchnięcie drążka (bliskie 0 g) i ostry ślizg tak; ciężkie g spowalnia chód; kołysanie na wodzie nie przewraca.</summary>
static class PostawaTest
{
    public static int Bledy;
    const double Dt = 1.0 / 120;

    static void S(string co, double v, double min, double max, string j = "")
    {
        bool ok = v >= min && v <= max;
        if (!ok) Bledy++;
        Console.WriteLine($"  [{(ok ? "OK" : "!!")}] {co}: {v:F2} {j} (oczekiwane {min}…{max})");
    }

    // stojący: pokład lotniczy za pilotami (s 4,6) i pokład główny przy strzelcach burtowych (s 14,4)
    static readonly (string Nazwa, W3 Stopy)[] Miejsca = { ("pokład lotniczy", new W3(0, 2.25, 4.6)), ("burty", new W3(0, 1.05, 14.4)) };

    class Obs
    {
        public PostawaZalogi[] P = { new(), new() };
        public double MinPion = 9, MaxPion = -9, MaxBok, MinChod = 1;
        public void Krok(Samolot s)
        {
            for (int i = 0; i < P.Length; i++)
            {
                var r = Miejsca[i].Stopy + new W3(0, 1.0, 0) - s.SrodekMasyModelu;
                P[i].Krok(Dt, PostawaZalogi.Odczuwana(s.SilaWlasciwa, s.Om, s.Eps, r));
                MinPion = Math.Min(MinPion, P[i].Pion); MaxPion = Math.Max(MaxPion, P[i].Pion);
                MaxBok = Math.Max(MaxBok, P[i].Bok); MinChod = Math.Min(MinChod, P[i].MnoznikChodu);
            }
        }
        public int Upadki => P[0].Upadki + P[1].Upadki;
        public override string ToString() => $"pion {MinPion:F2}…{MaxPion:F2} g, odchylenie maks. {Math.Atan(MaxBok) / Jedn.Deg:F0}°, chód min. {MinChod:F2}, upadki {P[0].Upadki}/{P[1].Upadki}";
    }

    static Samolot Lot()
    {
        Ocean.UstawStan(1.0);
        var s = new Samolot(Program_Geo, 50000);
        s.Wiatr.Turbulencja = 0; s.Wiatr.PredkoscKt = 0;
        s.UstawWPowietrzu(new W3(0, 3000 * Jedn.Ft, 0), 0, 140);
        s.Ster.Obroty[0] = s.Ster.Obroty[1] = (2300 - 1200) / 1600.0;
        s.Ster.Przepustnica[0] = s.Ster.Przepustnica[1] = 0.7;
        return s;
    }

    static double iP;
    /// <summary>Drążek trzyma Vy ≈ 0, lotki przechylenie celPrze, ster kierunku zeruje ślizg.</summary>
    static void Autopilot(Samolot s, double celPrzeDeg)
    {
        s.Q.Katy(out _, out double poch, out double prze);
        double e = -s.Vy; iP = Math.Clamp(iP + e * Dt, -30, 30);
        double celPoch = Math.Clamp(1.0 * e + 0.3 * iP, -10, 15);
        s.Ster.Pochylenie = Math.Clamp(0.15 * (celPoch - poch / Jedn.Deg) - 2.0 * s.Om.X + 0.02 * Math.Abs(celPrzeDeg), -1, 1);
        s.Ster.Przechylenie = Math.Clamp(1.5 * (celPrzeDeg * Jedn.Deg - prze) + 0.8 * s.Om.Z, -1, 1);
        s.Ster.Kierunek = Math.Clamp(-3 * s.Beta, -1, 1);
    }

    public static Geometria Program_Geo = null!;

    public static void Uruchom(Geometria geo)
    {
        Program_Geo = geo;
        {   // analitycznie: lot poziomy = 1 g w dół; obrót wokół osi pionowej ciągnie na zewnątrz
            var g = PostawaZalogi.Odczuwana(new W3(0, Jedn.G, 0), W3.Zero, W3.Zero, new W3(0, 0, -10));
            S("lot poziomy: odczuwane g w dół", -g.Y / Jedn.G, 0.999, 1.001, "g");
            var gw = PostawaZalogi.Odczuwana(new W3(0, Jedn.G, 0), new W3(0, 0.5, 0), W3.Zero, new W3(0, 0, -10));
            S("odchylanie 0,5 rad/s, 10 m przed środkiem masy: ciągnie do przodu", -gw.Z, 2.4, 2.6, "m/s²");
        }
        {
            var s = Lot(); var o = new Obs(); iP = 0;
            for (int i = 0; i < 120 * 25; i++) { Autopilot(s, 0); s.Krok(Dt); if (i > 120 * 5) o.Krok(s); }
            Console.WriteLine($"  lot poziomy 140 kt: {o}");
            S("lot poziomy: nikt się nie przewraca", o.Upadki, 0, 0);
            S("lot poziomy: najmniej g w podłogę", o.MinPion, 0.9, 1.1, "g");
        }
        {
            var s = Lot(); var o = new Obs(); iP = 0;
            for (int i = 0; i < 120 * 5; i++) { Autopilot(s, 0); s.Krok(Dt); }
            for (int i = 0; i < 120 * 30; i++) { Autopilot(s, 45); s.Krok(Dt); if (i > 120 * 8) o.Krok(s); }
            s.Q.Katy(out _, out _, out double prze);
            Console.WriteLine($"  zakręt skoordynowany (przechylenie {prze / Jedn.Deg:F0}°, ślizg {s.Beta / Jedn.Deg:F1}°): {o}");
            S("zakręt 45° skoordynowany: nikt się nie przewraca", o.Upadki, 0, 0);
            S("zakręt 45°: g w podłogę", o.MaxPion, 1.25, 1.6, "g");
        }
        {
            var s = Lot(); var o = new Obs(); iP = 0;
            for (int i = 0; i < 120 * 5; i++) { Autopilot(s, 0); s.Krok(Dt); }
            for (int i = 0; i < 120 * 3; i++) { s.Ster.Pochylenie = -1; s.Krok(Dt); o.Krok(s); }
            Console.WriteLine($"  drążek do przodu 3 s: {o}");
            S("popchnięcie drążka: przewraca stojących (prawie 0 g)", o.Upadki, 1, 99);
            S("popchnięcie drążka: najmniej g w podłogę", o.MinPion, -3, 0.35, "g");
            for (int i = 0; i < 120 * 12; i++) { Autopilot(s, 0); s.Krok(Dt); o.Krok(s); }
            S("po wyrównaniu wstają (0 = obaj stoją)", (int)o.P[0].S + (int)o.P[1].S, 0, 0);
        }
        {
            var s = Lot(); var o = new Obs(); iP = 0;
            for (int i = 0; i < 120 * 5; i++) { Autopilot(s, 0); s.Krok(Dt); }
            for (int i = 0; i < 120 * 1.5; i++) { s.Ster.Pochylenie = 0.8; s.Krok(Dt); o.Krok(s); }
            Console.WriteLine($"  ściągnięcie drążka 1,5 s (Nz maks. {s.PrzeciazenieMax:F1}): {o}");
            S("ściągnięcie: g w podłogę rośnie", o.MaxPion, 1.8, 3.5, "g");
            S("ściągnięcie: chód wolniejszy", o.MinChod, 0, 0.9);
        }
        {
            var s = Lot(); var o = new Obs(); iP = 0;
            for (int i = 0; i < 120 * 5; i++) { Autopilot(s, 0); s.Krok(Dt); }
            for (int i = 0; i < 120 * 4; i++) { s.Ster.Kierunek = 1; s.Ster.Przechylenie = 0; s.Krok(Dt); o.Krok(s); }
            Console.WriteLine($"  pełny ster kierunku 4 s (ślizg {s.Beta / Jedn.Deg:F0}°): {o}");
        }
        foreach (double morze in new[] { 1.0, 1.8 })
        {   // na wodzie, silniki na biegu jałowym, 60 s kołysania
            Ocean.UstawStan(morze);
            var s = new Samolot(geo, 50000); var o = new Obs();
            s.UstawNaWodzie(W3.Zero, 0);
            for (int i = 0; i < 120 * 70; i++) { s.Krok(Dt); if (i > 120 * 10) o.Krok(s); }
            Console.WriteLine($"  na wodzie, morze {morze:F1}: {o}");
            S($"kołysanie na wodzie (morze {morze:F1}): nikt się nie przewraca", o.Upadki, 0, 0);
        }
        Ocean.UstawStan(1.0);
    }
}
