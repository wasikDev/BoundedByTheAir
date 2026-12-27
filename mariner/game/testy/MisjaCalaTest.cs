// Cała misja w symulacji: zimny start, boty na stanowiskach, pilot i bombardier ze skryptu, sektor, kontakt, meldunek,
// atak na okręt, powrót, wodowanie i kotwica. Wypisuje meldunki z czasem, żeby było widać, co i kiedy słyszy załoga.
// dotnet run -c Release -- misja_cala
using System;
using System.Collections.Generic;
using Mariner.Sim;

static class MisjaCalaTest
{
    const double Dt = 1.0 / 120;
    public static int Bledy;
    static int I(string id) => Kabina.I(id);
    static void S(string co, bool ok) { if (!ok) Bledy++; Console.WriteLine($"  [{(ok ? "OK" : "!!")}] {co}"); }

    sealed class Lot
    {
        public Samolot S = null!; public Systemy Y = null!; public BotyZalogi B = null!;
        public double T, Kurs, WysM = 450, Kt = 145, IPoch, PdiSter;
        public bool Pdi; public string Ty = "";
        public readonly List<string> Meldunki = new();

        /// <summary>Pilot ze skryptu w locie: kurs (albo P.D.I.), wysokość, prędkość.</summary>
        void Pilot()
        {
            S.Q.Katy(out double kurs, out double poch, out double prze);
            double e = ((Kurs - kurs / Jedn.Deg) % 360 + 540) % 360 - 180;
            double celPrze = Math.Clamp(Pdi && Y.CelownikMaCel ? Y.Pdi * 0.6 : e * 0.02, -0.42, 0.42);
            double celVy = Math.Clamp((WysM - S.Poz.Y) * 0.12, -4, 2.5);
            double celPoch = Math.Clamp(3 + 2.0 * (celVy - S.Vy), -5, 9), ep = celPoch - poch / Jedn.Deg;
            IPoch = Math.Clamp(IPoch + ep * Dt, -40, 40);
            S.Ster.Pochylenie = Math.Clamp(0.15 * ep + 0.05 * IPoch - 2.0 * S.Om.X, -1, 1);
            S.Ster.Przechylenie = Math.Clamp(1.5 * (celPrze - prze) + 0.8 * S.Om.Z, -1, 1);
            S.Ster.Kierunek = Math.Clamp(3 * S.Beta, -1, 1);
            float g = (float)Math.Clamp(0.55 + 0.03 * (Kt - S.IasKt), 0.1, 1);
            Y.K.Ustaw(I("PRZEP_L"), g); Y.K.Ustaw(I("PRZEP_P"), g);
        }

        readonly System.Diagnostics.Stopwatch sw = System.Diagnostics.Stopwatch.StartNew(); double tPoprz;
        /// <summary>Koszt symulacji odcinka: s zegara na minutę lotu.</summary>
        public void T0(string co) { Console.WriteLine($"  czas liczenia ({co}): {sw.Elapsed.TotalSeconds / Math.Max(0.1, (T - tPoprz) / 60):F1} s na minutę lotu"); sw.Restart(); tPoprz = T; }

        /// <summary>Skrót: ten sam lot, tylko w odległości km od okrętu na dotychczasowym namiarze (nudny przelot nic nie sprawdza).</summary>
        public void OdOkretu(double km)
        {
            double dx = S.Poz.X - Y.Misja.CelX, dz = S.Poz.Z - Y.Misja.CelZ, d = Math.Sqrt(dx * dx + dz * dz), k = km * 1000 / d;
            S.Poz = new W3(Y.Misja.CelX + dx * k, S.Poz.Y, Y.Misja.CelZ + dz * k);
        }

        public void Krok(bool pilot = true)
        {
            if (pilot) Pilot();
            B.Krok(Dt, S, Y); Y.WrogCzas = -1; Y.Krok(Dt, S);   // bez Zero: strzelców tu nie ma
            S.Krok(Dt); T += Dt;
            foreach (var m in Y.Meldunki)
            {
                Meldunki.Add(m);
                Console.WriteLine($"    {(int)T / 60,3}:{(int)T % 60:00} [{Y.Misja.Etap}] {m}");
                int i = m.StartsWith("Nawigator: kurs ") ? 16 : -1;
                if (i > 0) Kurs = double.Parse(m.Substring(i, 3));   // pilot słucha nawigatora
            }
            Y.Meldunki.Clear();
        }
        public bool Az(double minut, Func<bool> stop, bool pilot = true)
        {
            for (double k = T + minut * 60; T < k;) { Krok(pilot); if (stop()) return true; }
            return false;
        }
    }

    /// <summary>Powrót bez kontaktu i bez meldunku: wodowanie przy bazie i kotwica kończą lot; samo lądowanie zaraz po starcie nie.</summary>
    public static void BezMeldunku(Geometria geo)
    {
        foreach (var (etap, daleko) in new[] { (EtapMisji.Patrol, true), (EtapMisji.Kontakt, true), (EtapMisji.Patrol, false) })
        {
            var l = Start(geo, 3); var (s, y) = (l.S, l.Y);
            s.UstawWPowietrzu(new W3(daleko ? 30000 : 3000, 900, 0), 0, 140); y.PoUstawieniu(s, true);
            y.Misja.Etap = etap; if (etap == EtapMisji.Kontakt) y.Misja.CzasKontaktu = 1;
            l.Az(0.02, () => false);
            y.Misja.Etap = etap;
            s.UstawNaWodzie(new W3(Misja.PozTenderaX - 300, 0, Misja.PozTenderaZ + 100), 70 * Jedn.Deg); y.PoUstawieniu(s, false);
            foreach (var si in s.Silniki) si.Pracuje = false;
            y.K.Ustaw(I("ZAP_L"), 0); y.K.Ustaw(I("ZAP_P"), 0);
            s.Wiatr.PredkoscKt = 8; s.Wiatr.ZKierunku = 70;
            l.Az(0.1, () => false, false);
            if (!daleko) { S("lądowanie zaraz po starcie: misja trwa", y.Misja.Etap == EtapMisji.Patrol); continue; }
            Console.WriteLine($"    {s.KotwicaPrzelacz()}"); l.Az(3, () => y.Misja.Etap == EtapMisji.Koniec, false); Console.WriteLine($"    po {l.T:F0} s: lina {s.KotwicaNapiecie:F0} N, {s.V.Dl / Jedn.Kt:F1} kt");
            S($"powrót z etapu {etap}: lot zakończony, wynik „{RaportMisji.Z(y.Misja, s, y).Wynik()}”", y.Misja.Etap == EtapMisji.Koniec && RaportMisji.Z(y.Misja, s, y).Wynik() == "ZADANIE WYKONANE CZĘŚCIOWO");
        }
        Misja.WymagajKotwicy = false; Misja.ZmianaPogodyPo = null;
    }

    static Lot Start(Geometria geo, int ziarno)
    {
        Misja.WymagajKotwicy = true; Misja.ZmianaPogodyPo = 1e9;
        var s = new Samolot(geo, 50000); s.Wiatr.Turbulencja = 0; s.Wiatr.PredkoscKt = 0;
        var y = new Systemy { LosoweAwarie = false };
        y.Misja = new Misja(ziarno);
        return new Lot { S = s, Y = y, B = new BotyZalogi(7) };
    }

    public static void Uruchom(Geometria geo)
    {
        Systemy.ObronaWlaczona = Environment.GetEnvironmentVariable("MISJA_OBRONA") == "1";   // zwykle wyłączona: pilot ze skryptu nie robi uników; ogień okrętu sprawdza test „obrona”
        try { CalaMisja(geo); } finally { Systemy.ObronaWlaczona = true; }
    }

    static void CalaMisja(Geometria geo)
    {
        var l = Start(geo, 11); var (s, y) = (l.S, l.Y);
        foreach (var st in new[] { "copilot", "engineer", "radio", "radar", "navigator" }) l.B.Aktywne.Add(st);
        bool bot = Environment.GetEnvironmentVariable("MISJA_BOT") == "1"; if (bot) l.B.Aktywne.Add("bombardier");   // celuje bot zamiast skryptu
        s.UstawNaWodzie(W3.Zero, 70 * Jedn.Deg); y.PoUstawieniu(s, false); y.ZimnyCiemny(s); y.MechanikAI = true;
        Console.WriteLine("  -- rozruch");
        S("silniki pracują po rozruchu z botami", l.Az(6, () =>
        {
            if (y.Napiecie > 18 && y.K.Poz(I("ZAP_L")) != 3)
            { y.K.Ustaw(I("ZAP_L"), 3); y.K.Ustaw(I("ZAP_P"), 3); y.K.Ustaw(I("PRZEP_L"), 0.06f); y.K.Ustaw(I("PRZEP_P"), 0.06f); }
            return y.Dziala[0] && y.Dziala[1] && ListaRozruchu.Rozruch("engineer", y.K, BotyZalogi.Wskazania(y)) == null;
        }, false));
        Console.WriteLine("  -- start z wody");
        y.K.Ustaw(I("KLAPY"), 1); s.KlapyKat = 0.5; y.K.Ustaw(I("TRYM_W"), 0.3f);
        y.K.Ustaw(I("PRZEP_L"), 1); y.K.Ustaw(I("PRZEP_P"), 1);
        double calka = 0;
        l.Az(3, () =>
        {
            s.Q.Katy(out _, out double poch, out double prze);
            double cel = s.WysNadWoda > 3 ? 5 : 4.5;
            calka = Math.Clamp(calka + 0.03 * (cel - poch / Jedn.Deg) * Dt, -0.6, 0.6);
            s.Ster.Pochylenie = Math.Clamp(0.25 * (cel - poch / Jedn.Deg) + calka - 2.0 * s.Om.X, -1, 1);
            s.Ster.Przechylenie = Math.Clamp(-1.5 * prze, -1, 1); s.Ster.Kierunek = Math.Clamp(-2 * s.Om.Y, -1, 1);
            return s.WysNadWoda > 40;
        }, false);
        S("w powietrzu, etap patrol", y.Misja.Etap == EtapMisji.Patrol);
        s.KlapyKat = 0;
        Console.WriteLine($"  -- lot do sektora {y.Misja.SektorNamiarDeg:000}° {y.Misja.SektorOdlKm:F0} km");
        l.Az(1, () => false); l.OdOkretu(48);
        S("kontakt z okrętem", l.Az(60, () => y.Misja.Etap == EtapMisji.Kontakt));
        l.T0("rozruch, start, lot do sektora");
        S("baza potwierdziła meldunek bota", l.Az(10, () => y.Misja.Etap == EtapMisji.Zameldowano));
        Console.WriteLine($"  -- atak: okręt {y.Misja.OdlCelu(s.Poz) / 1000:F1} km, baza {y.BazaOdlM / 1000:F0} km");
        S("rozkaz ataku", y.Misja.AtakTrwa);
        l.WysM = 305; l.OdOkretu(12); int podejscie = 0, krok = 0; bool daleko = true; l.Pdi = true;
        bool wynik = l.Az(40, () =>
        {
            if (++krok % 12 != 0) return !y.Misja.AtakTrwa;
            if (y.Bomby == 0 && !y.BombyLeca) { l.Pdi = false; l.Kurs = 350; }   // komory puste: do bazy mimo nawigatora
            // bombardier ze skryptu: tablica wg listy wiersza TY, cel zaznacza z 4,5 km; po pudle samolot odchodzi i wraca
            double odl = y.Misja.OdlCelu(s.Poz);
            if (bot) { if (y.Bomby == 0 && !y.BombyLeca && odl > 2000 && odl < 20000 && y.Misja.AtakTrwa) l.OdOkretu(27); return !y.Misja.AtakTrwa; }
            var r = ListaRozruchu.RuchWLocie("bombardier", y.Misja.Etap, y.K, BotyZalogi.Wskazania(y));
            if (r.Element >= 0) y.K.Ustaw(r.Element, r.Wartosc);
            if (odl > 6500) daleko = true;
            if (daleko && y.Bomby > 0 && !y.CelownikMaCel && odl < 4500)
            { daleko = false; podejscie++; Console.WriteLine($"    podejście {podejscie}: " + y.UstawCelownik(Systemy.KodujCel(y.Misja.CelX - s.Poz.X, y.Misja.CelZ - s.Poz.Z), s)); }
            if (y.Bomby == 0 && !y.BombyLeca && odl > 2000 && odl < 20000 && y.Misja.AtakTrwa) l.OdOkretu(27);
            return !y.Misja.AtakTrwa;
        });
        l.Pdi = false; l.WysM = 450; l.T0("atak");
        Console.WriteLine($"  po {podejscie} podejściach: {Misja.OpisAtaku((int)y.Misja.Atak)}, uszkodzenie {y.CelUszkodzenie:F2}, bomby {y.Bomby}, torpedy {2 - y.ZrzuconeTorpedy}");
        S("celownik i P.D.I. zasilone z tablicy bomb, pilot (bot) włożył klucz", y.CelownikZasilony && y.PdiZasilony && y.K.Wl(I("KLUCZ_BOMB")));
        S("bomby spadły przy okręcie", y.TrafieniaBomb + y.BliskieBomby > 0);
        S("po odejściu od celu jest wynik ataku", wynik && y.Misja.Atak is StanAtaku.Uszkodzony or StanAtaku.Zatopiony);
        S("bot radia zameldował wynik", l.Az(4, () => y.Misja.WynikZameldowany));
        l.OdOkretu(38);
        S("podejście do bazy", l.Az(60, () => y.Misja.Etap == EtapMisji.Powrot));
        S("wywołania wysokości dopiero przy podejściu", !l.Meldunki.Exists(m => m.StartsWith("Drugi pilot: 500 stóp")));
        S("baza nie bierze samolotu za obcy przed powrotem", l.Meldunki.FindIndex(m => m.StartsWith("Baza: NIEZID")) is int nr && (nr < 0 || nr > l.Meldunki.FindIndex(m => m.StartsWith("Misja: baza potwierdziła"))));
        Console.WriteLine($"  koniec lotu po {l.T / 60:F0} min");
        S("IFF włączony z kodem dnia przed bazą", y.IffStan == 2);
        var rap = RaportMisji.Rozpakuj(RaportMisji.Z(y.Misja, s, y).Pakuj())!;
        S($"raport po sieci: {Misja.OpisAtaku((int)rap.Atak)}, ocena {RaportMisji.Slownie(rap.OcenaAtaku())}", rap.Atak == y.Misja.Atak && rap.BombyZrzucone == y.ZrzuconeBomby && rap.WynikZameldowany);
        Misja.WymagajKotwicy = false; Misja.ZmianaPogodyPo = null;
    }
}
