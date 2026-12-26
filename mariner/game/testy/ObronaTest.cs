// Obrona przeciwlotnicza okrętu (Sim/ObronaOkretu.cs): przeloty nad okrętem w kilku profilach, trafienia, tłumienie. dotnet run -c Release -- obrona
using System;
using System.Linq;
using Mariner.Sim;

static class ObronaTest
{
    const double Dt = 1.0 / 120;
    public static int Bledy;
    static void S(string co, double v, double min, double max)
    {
        bool ok = v >= min && v <= max; if (!ok) Bledy++;
        Console.WriteLine($"  [{(ok ? "OK" : "!!")}] {co}: {v:F2} (oczekiwane {min}…{max})");
    }

    enum Profil { Bomby, Uniki, Nisko, Torpeda, Daleko, Km, Noc }
    sealed record Wynik(double Traf, double T25, double Odl, double Granaty, double Male, double Cicho, bool Spadl, int Awarie, string Meld, int Wprost);

    /// <summary>Pomiar ran: tu zbierają się przebicia z ostatniego przelotu (null = nie zbieraj).</summary>
    public static System.Collections.Generic.List<(W3 Wlot, W3 Kier, RodzajBroni R)>? Zbior;
    public static void PrzelotDoRan(Geometria geo, bool uniki, int ziarno) => Przelot(geo, uniki ? Profil.Uniki : Profil.Bomby, ziarno);

    static Wynik Przelot(Geometria geo, Profil p, int ziarno, bool wypisz = false, W3? wprost = null)
    {
        Systemy.ZiarnoWrogow = ziarno;
        double ft = p switch { Profil.Nisko => 150, Profil.Torpeda => 300, Profil.Daleko => 3000, _ => 1000 };
        var s = new Samolot(geo, 50000); s.Wiatr.Turbulencja = 0; s.Wiatr.PredkoscKt = 0;
        s.UstawWPowietrzu(new W3(0, ft * Jedn.Ft, 0), 0, p == Profil.Nisko ? 160 : 145);
        var y = new Systemy { LosoweAwarie = false };
        y.PoUstawieniu(s, true); y.WrogCzas = -1; y.Zegar = (p == Profil.Noc ? 22 : 12) * 3600;
        y.Misja = new Misja(ziarno);
        y.Misja.CelX = p == Profil.Daleko ? 7600 : 60; y.Misja.CelZ = p == Profil.Daleko ? 0 : -5500; y.Misja.CelKursDeg = 60 + ziarno * 37 % 360; y.Misja.CelKt = 8;
        y.UzbrojenieOdNowa(s);
        double t25 = 0, cicho = 0; int n0 = 0; bool zawrot = false, spadl = false; string meld = ""; double kursC = 0, ip = 0;
        for (int i = 0; i < 240 * 120; i++)
        {
            y.WrogCzas = -1;
            double t = i * Dt, odl = y.Misja.OdlCelu(s.Poz); bool za = s.Poz.Z < y.Misja.CelZ;
            double wys = ft * Jedn.Ft, prze = 0;
            s.Q.Katy(out double kurs, out double poch, out double pr);
            if (p == Profil.Uniki && odl > 700) { prze = 0.5 * Math.Sign(Math.Sin(2 * Math.PI * t / 14)); wys += 60 * Math.Sin(2 * Math.PI * t / 11); }
            else
            {
                if (p == Profil.Torpeda && odl < 1100) zawrot = true;   // po zrzucie odejście w bok
                if (zawrot) kursC = 110;
                else if (p != Profil.Daleko && !za) kursC = Math.Atan2(y.Misja.CelX - s.Poz.X, -(y.Misja.CelZ - s.Poz.Z)) / Jedn.Deg;
                double e = ((kursC - kurs / Jedn.Deg) % 360 + 540) % 360 - 180;
                prze = Math.Clamp(e * 0.03, -0.7, 0.7);
            }
            double celP = Math.Clamp(3 + 2 * (Math.Clamp((wys - s.Poz.Y) * 0.12, -5, 4) - s.Vy), -6, 10), ep = celP - poch / Jedn.Deg;
            ip = Math.Clamp(ip + ep * Dt, -40, 40);
            s.Ster.Pochylenie = Math.Clamp(0.15 * ep + 0.05 * ip - 2 * s.Om.X, -1, 1);
            s.Ster.Przechylenie = Math.Clamp(1.5 * (prze - pr) + 0.8 * s.Om.Z, -1, 1);
            s.Ster.Kierunek = Math.Clamp(3 * s.Beta, -1, 1);
            y.K.Ustaw(Kabina.I("PRZEP_L"), 0.75f); y.K.Ustaw(Kabina.I("PRZEP_P"), 0.75f);
            if (p == Profil.Km && !za && odl is > 150 and < 900 && i % 12 == 0)   // wieżyczka dziobowa: ok. 10 trafień w okręt na sekundę, rozrzucone po pokładzie
                y.OstrzalOkretu(new W3(y.Misja.CelX, 9, y.Misja.CelZ) + ObronaOkretu.DoSwiata(new W3((i / 12 % 5 - 2) * 2.3, 0, (i / 12 * 7 % 11 - 5) * 7), y.Misja.CelKursDeg));
            if (wprost is W3 w127 && i == 5 * 120) y.BezposrednieTrafienie127(s, s.Poz + s.Q.Obroc(w127 - s.SrodekMasyModelu), s.Q.Obroc(new W3(0, 0.6, 0.8)));
            y.Krok(Dt, s); s.Krok(Dt);
            if (y.Trafien20WNas > n0) { t25 += y.Trafien20WNas - n0; n0 = y.Trafien20WNas; }
            foreach (var d in y.Obrona.Dziala) if (odl < 900 && !d.Czynne) cicho += Dt / 6;
            foreach (var m in y.Meldunki) { if (wypisz) Console.WriteLine($"    {t,5:F1} s {odl,5:F0} m  {m}"); meld += m + "|"; }
            y.Meldunki.Clear(); Zbior?.AddRange(y.NoweTrafienia); y.NoweTrafienia.Clear();
            if (s.Poz.Y < 2 || double.IsNaN(s.Poz.Y)) { spadl = true; break; }
            if (s.Poz.Z < y.Misja.CelZ - 3000 || p == Profil.Torpeda && zawrot && odl > 3000 || p == Profil.Daleko && t > 60) break;
        }
        return new(y.TrafienZOkretu, t25, y.Obrona.OdlamkiWNas, y.Obrona.Granaty, y.Obrona.PociskiMale, cicho, spadl, y.Awarie.Count, meld, y.Obrona.Bezposrednie);
    }

    /// <summary>Polecenie testowe z menu: zatopiony okręt i puste komory → nowy, cały okręt przed dziobem, który sam otwiera ogień.</summary>
    public static void OkretBlisko(Geometria geo)
    {
        var s = new Samolot(geo, 50000); s.Wiatr.Turbulencja = 0; s.Wiatr.PredkoscKt = 0;
        s.UstawWPowietrzu(new W3(2000, 460, -3000), 70 * Jedn.Deg, 140);
        var y = new Systemy { LosoweAwarie = false }; y.PoUstawieniu(s, true); y.Misja = new Misja(5); y.Zegar = 12 * 3600;
        void Lot(double sek) { for (int i = 0; i < sek / Dt; i++) { y.WrogCzas = -1; y.Krok(Dt, s); s.Krok(Dt); y.Meldunki.Clear(); y.NoweTrafienia.Clear(); } }
        Lot(1);
        double masa = s.Masa;
        y.K.Ustaw(Kabina.I("ZRZUT_AWAR"), 1); Lot(8); y.CelTonie = 1;
        S("przed: bomby po zrzucie", y.Bomby, 0, 0);
        Console.WriteLine("  " + y.Misja.OkretWPoblizu(s, y));
        s.Q.Katy(out double kurs, out _, out _);
        double dx = y.Misja.CelX - s.Poz.X, dz = y.Misja.CelZ - s.Poz.Z;
        S("odległość okrętu [m]", y.Misja.OdlCelu(s.Poz), 6900, 7100);
        S("kąt od dziobu [°]", Math.Abs(Math.IEEERemainder(Math.Atan2(dx, -dz) - kurs, 2 * Math.PI)) / Jedn.Deg, 0, 1);
        S("bomby uzupełnione", y.Bomby, 4, 4); S("torpedy uzupełnione", y.Torpedy.Count(t => t.Stan == 1), 2, 2);
        S("masa jak przed zrzutem [kg]", s.Masa - masa, -60, 5);
        S("okręt cały", y.CelTonie + y.CelUszkodzenie, 0, 0); S("atak trwa", y.Misja.AtakTrwa ? 1 : 0, 1, 1);
        Lot(1); S("bomby zostają (przełącznik awaryjny dalej wciśnięty)", y.Bomby, 4, 4);
        for (int k = 0; k < 60 && y.Obrona.Granaty == 0; k++)
        { s.Poz = new W3(y.Misja.CelX - dx * 0.6, 460, y.Misja.CelZ - dz * 0.6); Lot(1); }   // trzymany ok. 4 km od okrętu
        S("okręt otwiera ogień (granaty)", y.Obrona.Granaty, 1, 100);
        S("atak nadal trwa", y.Misja.AtakTrwa ? 1 : 0, 1, 1);
    }

    /// <summary>Jeden granat 127 mm prosto w nas (pilot dalej próbuje lecieć, samolot ma spaść w minutę) i komory amunicyjne okrętu.</summary>
    static void Wprost(Geometria geo)
    {
        foreach (var (co, w) in new[] { ("kadłub", new W3(0.2, 2, 9)), ("lewe skrzydło", new W3(-9, 4.25, 8)), ("gondola prawa", new W3(3.6, 4.3, 7)), ("ogon", new W3(0.2, 4, 21.5)) })
            S($"127 mm wprost, {co}: samolot spada", Przelot(geo, Profil.Daleko, 7, false, w).Spadl ? 1 : 0, 1, 1);
        int wybuchow = 0, dzial = 0;
        for (int z = 1; z <= 20; z++)
        {
            Systemy.ZiarnoWrogow = z * 13;
            var s = new Samolot(geo, 50000); s.UstawWPowietrzu(new W3(0, 300, 0), 0, 145);
            var y = new Systemy { LosoweAwarie = false }; y.PoUstawieniu(s, true); y.Misja = new Misja(z); y.UzbrojenieOdNowa(s); y.CelUszkodzenie = 1;
            for (int i = 0; i < 10 * 20; i++) y.Krok(1 / 20.0, s);
            if (!y.MagazynWybuchl) continue;
            wybuchow++; dzial += y.Obrona.Dziala.Count(d => d.Zniszczone);
        }
        S("tonący okręt: wybuch komór amunicyjnych (na 20)", wybuchow, 7, 18);
        S("po wybuchu komór działa zniszczone", dzial, 6 * wybuchow, 6 * wybuchow);
    }

    public static void Uruchom(Geometria geo)
    {
        int stale = int.TryParse(Environment.GetEnvironmentVariable("OBRONA_ILE"), out int n) ? n : 0;
        int? zi = Systemy.ZiarnoWrogow;
        if (double.TryParse(Environment.GetEnvironmentVariable("OBRONA_NIECELNOSC"), System.Globalization.CultureInfo.InvariantCulture, out double nc)) ObronaOkretu.Niecelnosc = nc;   // strojenie
        try
        {
            var sr = new double[7]; double kmCicho = 0;
            string? tylko = Environment.GetEnvironmentVariable("OBRONA_PROFIL");   // strojenie: jeden profil na proces, bez ocen
            if (tylko == "Wprost") { Wprost(geo); return; }
            foreach (Profil p in Enum.GetValues<Profil>())
            {
                if (tylko != null && tylko != p.ToString()) continue;
                int ile = stale > 0 ? stale : p is Profil.Bomby or Profil.Uniki ? 8 : p == Profil.Km ? 4 : 2;   // porównywane profile: więcej przelotów, bo rozrzut między nimi duży
                var w = Enumerable.Range(1, p == Profil.Daleko ? 1 : ile).Select(z => Przelot(geo, p, z * 101, z == 1 && p == Profil.Bomby && tylko == null)).ToArray();
                sr[(int)p] = w.Average(x => x.Traf); if (p == Profil.Km) kmCicho = w.Average(x => x.Cicho);
                Console.WriteLine($"  {p,-8} trafień {w.Average(x => x.Traf):F1} (najwięcej {w.Max(x => x.Traf)}), 25 mm {w.Average(x => x.T25):F1}, odłamki {w.Average(x => x.Odl):F1}; "
                    + $"granatów {w.Average(x => x.Granaty):F0}, małych {w.Average(x => x.Male):F0}; spadł {w.Count(x => x.Spadl)}/{w.Length}, awarii {w.Average(x => x.Awarie):F1}, wprost 127 mm {w.Sum(x => x.Wprost)}");
            }
            if (tylko != null) return;
            Wprost(geo);
            S("nalot prosto 1000 ft: trafień średnio", sr[(int)Profil.Bomby], 6, 24);
            S("uniki pomagają (część trafień z lotu prosto)", sr[(int)Profil.Uniki] / sr[(int)Profil.Bomby], 0, 0.75);
            S("ogień naszych km pomaga (część trafień)", sr[(int)Profil.Km] / sr[(int)Profil.Bomby], 0, 0.85);
            S("ogień naszych km ucisza działa [s na działo]", kmCicho, 1, 60);
            S("4 Mm od okrętu: trafień", sr[(int)Profil.Daleko], 0, 1);
        }
        finally { Systemy.ZiarnoWrogow = zi; }
    }
}
