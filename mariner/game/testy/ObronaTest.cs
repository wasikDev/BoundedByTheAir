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
    sealed record Wynik(double Traf, double T25, double Odl, double Granaty, double Male, double Cicho, bool Spadl, int Awarie, string Meld);

    static Wynik Przelot(Geometria geo, Profil p, int ziarno, bool wypisz = false)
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
            y.Krok(Dt, s); s.Krok(Dt);
            if (y.Trafien20WNas > n0) { t25 += y.Trafien20WNas - n0; n0 = y.Trafien20WNas; }
            foreach (var d in y.Obrona.Dziala) if (odl < 900 && !d.Czynne) cicho += Dt / 6;
            foreach (var m in y.Meldunki) { if (wypisz) Console.WriteLine($"    {t,5:F1} s {odl,5:F0} m  {m}"); meld += m + "|"; }
            y.Meldunki.Clear(); y.NoweTrafienia.Clear();
            if (s.Poz.Y < 2 || double.IsNaN(s.Poz.Y)) { spadl = true; break; }
            if (s.Poz.Z < y.Misja.CelZ - 3000 || p == Profil.Torpeda && zawrot && odl > 3000 || p == Profil.Daleko && t > 60) break;
        }
        return new(y.TrafienZOkretu, t25, y.Obrona.OdlamkiWNas, y.Obrona.Granaty, y.Obrona.PociskiMale, cicho, spadl, y.Awarie.Count, meld);
    }

    public static void Uruchom(Geometria geo)
    {
        int stale = int.TryParse(Environment.GetEnvironmentVariable("OBRONA_ILE"), out int n) ? n : 0;
        int? zi = Systemy.ZiarnoWrogow;
        try
        {
            var sr = new double[7]; double kmCicho = 0;
            string? tylko = Environment.GetEnvironmentVariable("OBRONA_PROFIL");   // strojenie: jeden profil na proces, bez ocen
            foreach (Profil p in Enum.GetValues<Profil>())
            {
                if (tylko != null && tylko != p.ToString()) continue;
                int ile = stale > 0 ? stale : p is Profil.Bomby or Profil.Uniki ? 8 : p == Profil.Km ? 4 : 2;   // porównywane profile: więcej przelotów, bo rozrzut między nimi duży
                var w = Enumerable.Range(1, p == Profil.Daleko ? 1 : ile).Select(z => Przelot(geo, p, z * 101, z == 1 && p == Profil.Bomby && tylko == null)).ToArray();
                sr[(int)p] = w.Average(x => x.Traf); if (p == Profil.Km) kmCicho = w.Average(x => x.Cicho);
                Console.WriteLine($"  {p,-8} trafień {w.Average(x => x.Traf):F1} (najwięcej {w.Max(x => x.Traf)}), 25 mm {w.Average(x => x.T25):F1}, odłamki {w.Average(x => x.Odl):F1}; "
                    + $"granatów {w.Average(x => x.Granaty):F0}, małych {w.Average(x => x.Male):F0}; spadł {w.Count(x => x.Spadl)}/{w.Length}, awarii {w.Average(x => x.Awarie):F1}");
            }
            if (tylko != null) return;
            S("nalot prosto 1000 ft: trafień średnio", sr[(int)Profil.Bomby], 3, 14);
            S("uniki pomagają (część trafień z lotu prosto)", sr[(int)Profil.Uniki] / sr[(int)Profil.Bomby], 0, 0.75);
            S("ogień naszych km pomaga (część trafień)", sr[(int)Profil.Km] / sr[(int)Profil.Bomby], 0, 0.85);
            S("ogień naszych km ucisza działa [s na działo]", kmCicho, 1, 60);
            S("4 Mm od okrętu: trafień", sr[(int)Profil.Daleko], 0, 1);
        }
        finally { Systemy.ZiarnoWrogow = zi; }
    }
}
