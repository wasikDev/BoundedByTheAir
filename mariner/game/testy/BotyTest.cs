// Boty na wolnych stanowiskach (Sim/BotyZalogi.cs): dotnet run -c Release -- boty
// 1) zimny samolot, żywy tylko pilot (zapłon BOTH, przepustnice) — boty mechanika, radia, radaru, nawigatora i 2. pilota kończą rozruch;
// 2) kontakt: bot radia nadaje CONTACT i baza potwierdza (etap misji „zameldowano”); 3) strzelec: wyprzedzenie i seria.
using System;
using Mariner.Sim;

static class BotyTest
{
    const double Dt = 1.0 / 120;
    public static int Bledy;

    static void S(string co, double v, double min, double max, string j = "")
    {
        bool ok = v >= min && v <= max;
        if (!ok) Bledy++;
        Console.WriteLine($"  [{(ok ? "OK" : "!!")}] {co}: {v:F2} {j} (oczekiwane {min}…{max})");
    }

    /// <summary>Rozkazy z kartki pod Tab (Sim/BotyRozkazy.cs): flagi, meldunki zwrotne, odwołanie. Sekundy.</summary>
    public static void Rozkazy()
    {
        var y = new Systemy { LosoweAwarie = false };
        var b = new BotyZalogi(3);
        foreach (var st in new[] { "radio", "engineer", "turret_tail" }) b.Aktywne.Add(st);
        void T(string co, bool ok) { if (!ok) Bledy++; Console.WriteLine($"  [{(ok ? "OK" : "!!")}] {co}"); }
        b.Rozkaz(BotyRozkazy.WstrzymajOgien, y); b.Rozkaz(BotyRozkazy.CiszaRadiowa, y); b.Rozkaz(BotyRozkazy.MechanikPrzyPulpicie, y);
        T("flagi ustawione", b.WstrzymanyOgien && b.CiszaRadio && b.MechanikPrzyPulpicie);
        T("3 meldunki zwrotne", y.Meldunki.Count == 3);
        y.Meldunki.Clear(); b.Rozkaz(BotyRozkazy.RaportMechanika, y);
        T("raport roli: tylko mechanik", y.Meldunki.Count == 1 && y.Meldunki[0].StartsWith("Mechanik"));
        y.Meldunki.Clear(); b.Rozkaz(BotyRozkazy.RaportZalogi, y);
        y.Meldunki.Clear(); b.Rozkaz(BotyRozkazy.RaportZalogi, y);
        T("raport: mechanik, radio, strzelcy", y.Meldunki.Count == 3 && y.Meldunki[1].Contains("cisza") && y.Meldunki[2].Contains("wstrzymany"));
        y.Meldunki.Clear(); b.Rozkaz(BotyRozkazy.Odwolaj, y);
        T("odwołanie zeruje flagi", !b.WstrzymanyOgien && !b.CiszaRadio && !b.MechanikPrzyPulpicie);
        T("każdy rozkaz ma nazwę, opis i rolę", System.Linq.Enumerable.All(BotyRozkazy.Wszystkie, r => r.Nazwa != "" && r.Opis != "" && r.Rola >= 0 && r.Rola < BotyRozkazy.Role.Length));
        T("każda rola ma rozkazy", System.Linq.Enumerable.All(System.Linq.Enumerable.Range(0, BotyRozkazy.Role.Length), r => BotyRozkazy.DlaRoli(r).Length > 0));
        y.Meldunki.Clear(); b.Aktywne.Add("turret_bow"); b.Rozkaz(BotyRozkazy.TylkoWiezyczki, y);
        T("tylko wieżyczki: burtowy wstrzymany, dziobowa strzela", b.OgienWstrzymany("waist_L") && !b.OgienWstrzymany("turret_bow"));
        b.Rozkaz(BotyRozkazy.TylkoBurtowi, y);
        T("tylko burtowi: odwrotnie", !b.OgienWstrzymany("waist_L") && b.OgienWstrzymany("turret_bow"));
        b.Rozkaz(BotyRozkazy.RadarCisza, y); b.Rozkaz(BotyRozkazy.PilotCisza, y);
        T("radar/2. pilot cicho ustawione", b.RadarCicho && b.PilotCicho);
        b.Rozkaz(BotyRozkazy.Odwolaj, y);
        T("odwołanie zeruje też nowe flagi", !b.RadarCicho && !b.PilotCicho && !b.OgienWstrzymany("turret_bow"));
    }

    /// <summary>Pytania i rozkazy z kartki pod Tab (Sim/BotyOdpowiedzi.cs): treść wobec stanu symulacji. Kilka sekund.</summary>
    public static void Pytania(Geometria geo)
    {
        void T(string co, bool ok, string ile = "") { if (!ok) Bledy++; Console.WriteLine($"  [{(ok ? "OK" : "!!")}] {co}{(ile == "" ? "" : ": " + ile)}"); }
        var s = new Samolot(geo, 50000); s.Wiatr.Turbulencja = 0; s.Wiatr.PredkoscKt = 0;
        var y = new Systemy { LosoweAwarie = false, MechanikAI = true };
        var b = new BotyZalogi(5);
        foreach (var st in new[] { "copilot", "engineer", "radio", "radar", "navigator", "bombardier", "turret_tail" }) b.Aktywne.Add(st);
        b.Naboje = _ => (640, 2); b.BezPilota = true;
        // 40 km na wschód od tendra, kursem na północ: baza dokładnie na zachodzie, 90° w lewo, 21,6 Mm
        s.UstawWPowietrzu(new W3(Misja.PozTenderaX + 40000, 600, Misja.PozTenderaZ), 0, 140); y.Gotowy(s, true);
        var wszystkie = new System.Collections.Generic.List<string>();
        void Lec(double sek) { for (int i = 0; i < sek * 120; i++) { b.Krok(Dt, s, y); y.Krok(Dt, s); s.Krok(Dt); wszystkie.AddRange(y.Meldunki); y.Meldunki.Clear(); } }
        string Pytaj(int nr) { y.Meldunki.Clear(); b.Rozkaz(nr, y, s); var r = string.Join(" | ", y.Meldunki); wszystkie.AddRange(y.Meldunki); y.Meldunki.Clear(); return r; }
        double Liczba(string t, string wzor) { var m = System.Text.RegularExpressions.Regex.Match(t, wzor); return m.Success ? double.Parse(m.Groups[1].Value.Replace(',', '.'), System.Globalization.CultureInfo.InvariantCulture) : -999; }
        Lec(2); y.WrogCzas = -1;   // bez Zero: niebroniony samolot bywałby strącany
        string o = Pytaj(BotyRozkazy.NawKursBaza);
        T("nawigator: kurs do bazy ~270° (błąd zliczenia ±3°), w lewo, ~21 Mm", Math.Abs(Liczba(o, @"kurs (\d+)°") - 270) <= 4 && o.Contains("w lewo") && Math.Abs(Liczba(o, @"(\d+) Mm") - 21.6) < 1.1, o);
        double kursNaw = Liczba(o, @"kurs (\d+)°"); o = Pytaj(BotyRozkazy.PilotGdzieBaza);
        T("2. pilot podaje ten sam kurs co nawigator", Math.Abs(Liczba(o, @"kurs (\d+)°") - kursNaw) <= 1, o);
        o = Pytaj(BotyRozkazy.NawPaliwo); T("zapas paliwa na powrót", o.Contains("zapas"), o);
        o = Pytaj(BotyRozkazy.NawKursOkret); T("okręt niewykryty: nawigator nie zdradza pozycji", o.Contains("nie wykryliśmy"), o);
        s.Wiatr.ZKierunku = 270; s.Wiatr.PredkoscKt = 20; Lec(20);
        o = Pytaj(BotyRozkazy.NawWiatr); T("wiatr z zachodu przy kursie na północ znosi w prawo", o.Contains("w prawo") && o.Contains("270°"), o);
        s.Wiatr.PredkoscKt = 0;
        // każda pozycja daje odpowiedź tej roli, w kolejności z tablicy (rozkazy lotu i radia sprawdzane niżej)
        for (int i = 0; i < BotyRozkazy.Wszystkie.Length; i++)
        {
            if (i is >= BotyRozkazy.PilotDoBazy and <= BotyRozkazy.PilotWPrawo or BotyRozkazy.ZalogaWracamy || BotyRozkazy.Wszystkie[i].Rola == BotyRozkazy.RRadio) continue;
            o = Pytaj(i); bool ok = o != "" && !o.Contains("Prośba");
            if (!ok || i >= BotyRozkazy.NawKursBaza) T(BotyRozkazy.Wszystkie[i].Nazwa, ok, o);
        }
        Pytaj(BotyRozkazy.Odwolaj);
        // lot na rozkaz
        double h0 = b.Pilot.CelWys, k0 = b.Pilot.CelKurs; o = Pytaj(BotyRozkazy.PilotWyzej); Pytaj(BotyRozkazy.PilotWPrawo); Lec(90);
        T("wyżej 500 ft i 30° w prawo", Math.Abs(s.Poz.Y - h0 - 152) < 25 && Math.Abs(Math.IEEERemainder(s.KursDeg - k0 / Jedn.Deg - 30, 360)) < 4, $"{o} → {s.Poz.Y:F0} m, kurs {s.KursDeg:F0}°");
        foreach (var (id, v) in new[] { ("AP_KLATKA_K", 1f), ("AP_KLATKA_H", 1f), ("AP_ZAWOR_1", 1.5f), ("AP_ZAWOR_2", 1.5f), ("AP_ZAWOR_3", 1.5f), ("AP_BLOKADA", 1f), ("AP", 1f), ("KURS_AP", 30f) }) y.K.Ustaw(Kabina.I(id), v);
        Lec(20); bool ap = y.ApWlaczony; double k1 = s.KursDeg; Pytaj(BotyRozkazy.PilotWLewo); Lec(40);
        T("skręt przy włączonym autopilocie: wyłącza go i skręca", ap && !y.ApWlaczony && Math.Abs(Math.IEEERemainder(s.KursDeg - k1 + 30, 360)) < 5, $"{k1:F0}° → {s.KursDeg:F0}°");
        o = Pytaj(BotyRozkazy.PilotDoBazy); Lec(60);
        T("leć do bazy: dziób na bazę", Math.Abs(Math.IEEERemainder(s.KursDeg - Math.Atan2(Misja.PozTenderaX - s.Poz.X, -(Misja.PozTenderaZ - s.Poz.Z)) / Jedn.Deg, 360)) < 8, o);
        // radio: prawdziwa depesza i odpowiedź bazy (z pustym zleceniem na czas nadawania drugie jest odmawiane)
        o = Pytaj(BotyRozkazy.RadioKursBaza); T("drugie zlecenie w trakcie pierwszego odmówione", Pytaj(BotyRozkazy.RadioPogoda).Contains("poprzednią"));
        double t0 = y.Misja.Czas; int ile = wszystkie.Count; string odp = "";
        while (y.Misja.Czas - t0 < 240 && odp == "") { Lec(1); odp = wszystkie.FindLast(m => m.StartsWith("Radio: baza") || m.StartsWith("Radio: nadałem")) ?? ""; }
        double prawdziwy = Math.Atan2(Misja.PozTenderaX - s.Poz.X, -(Misja.PozTenderaZ - s.Poz.Z)) / Jedn.Deg;
        T("radio przynosi kurs od bazy", Math.Abs(Math.IEEERemainder(Liczba(odp, @"kurs do bazy (\d+)°") - prawdziwy, 360)) < 8, $"{odp} (po {y.Misja.Czas - t0:F0} s)");
        // prośba o pogodę: po odpowiedzi bazy nawigator ma nową kartkę z wiatrem
        var stara = y.KartkaWiatru; t0 = y.Misja.Czas; Pytaj(BotyRozkazy.RadioPogoda);
        while (y.Misja.Czas - t0 < 240 && y.KartkaWiatru == stara) Lec(1);
        T("radio przynosi nową kartkę z wiatrem", y.KartkaWiatru.Jest && wszystkie.Exists(m => m.Contains("nowa rozpiska wiatru")), $"wydana {y.KartkaWiatru.Wydana}, po {y.Misja.Czas - t0:F0} s");
        // cisza radiowa, człowiek i pusty fotel
        Pytaj(BotyRozkazy.CiszaRadiowa); T("cisza radiowa: nie nadaje", Pytaj(BotyRozkazy.RadioWracamy).Contains("ciszę"));
        b.Aktywne.Remove("navigator"); b.Czlowiek = st => st == "navigator" ? "Ola" : null;
        o = Pytaj(BotyRozkazy.NawKursBaza); T("człowiek na stanowisku dostaje prośbę", o == "Prośba do nawigatora (Ola): Kurs do bazy?" && Komunikaty.Dotyczy(Komunikaty.Rozpoznaj(o).Dla, "navigator"), o);
        b.Czlowiek = null; o = Pytaj(BotyRozkazy.NawKursBaza); T("puste stanowisko", o.Contains("puste"), o);
        b.Aktywne.Add("navigator"); o = Pytaj(BotyRozkazy.ZalogaWracamy);
        T("wracamy do bazy: nawigator i 2. pilot", b.NawDoBazy && b.Pilot.Tryb == TrybPilota.Baza && o.Contains("Nawigator: do bazy"), o);
        Pytaj(BotyRozkazy.Odwolaj); T("odwołanie: kursy z misji, trzyma kurs", !b.NawDoBazy && b.Pilot.Tryb == TrybPilota.Kurs);
        // mechanik: wybór kolejności
        b.Aktywne.Remove("engineer"); Lec(0.1); b.Aktywne.Add("engineer");
        foreach (var id in new[] { "PALIWO_L", "LINKA_WYS" }) { int i = y.Instalacja(id); y.Instalacje[i].Miejsce = new W3(-0.8, 2.8, 9); y.UstawZycie(i, id == "PALIWO_L" ? 0 : 0.5); }
        o = Pytaj(BotyRozkazy.MechStery); Lec(0.1);
        T("najpierw stery: linka przed przerwanym przewodem paliwa", b.Naprawa == y.Instalacja("LINKA_WYS"), o);
        o = Pytaj(BotyRozkazy.MechUsterki); T("lista usterek", o.Contains("linka steru wysokości") && o.Contains("przewód paliwa"), o);
    }

    /// <summary>Strzelcy burtowi: spoczynek bez wroga, gotowość przy Zero bliżej niż 6 km, spoczynek 30 s po jego odejściu.</summary>
    static void Burtowi(Geometria geo)
    {
        var s = new Samolot(geo, 50000); s.UstawWPowietrzu(new W3(0, 1500 * Jedn.Ft, 0), 70 * Jedn.Deg, 140);
        var y = new Systemy { LosoweAwarie = false }; y.PoUstawieniu(s, true);
        var b = new BotyZalogi(3); b.Aktywne.Add("waist_L");
        double Po(double sek) { for (double t = 0; t < sek; t += Dt) b.Krok(Dt, s, y); return b.BurtowiGotowi ? 1 : 0; }
        var w = y.Wrogowie[0];
        S("burtowi: bez wroga w spoczynku", Po(5), 0, 0);
        w.Etap = EtapWroga.Ustawienie; w.P = s.Poz + new W3(7000, 0, 0);
        S("burtowi: Zero 7 km — jeszcze spoczynek", Po(1), 0, 0);
        w.P = s.Poz + new W3(5900, 0, 0);
        S("burtowi: Zero 5,9 km — gotowi", Po(0.1), 1, 1);
        w.Etap = EtapWroga.Brak;
        S("burtowi: 25 s po odejściu nadal gotowi", Po(25), 1, 1);
        S("burtowi: po 35 s znów spoczynek", Po(10), 0, 0);
    }

    public static void Uruchom(Geometria geo)
    {
        Burtowi(geo);
        Mechanik(geo);
        var s = new Samolot(geo, 50000);
        s.Wiatr.Turbulencja = 0; s.Wiatr.PredkoscKt = 0;
        var y = new Systemy { LosoweAwarie = false };
        s.UstawNaWodzie(new W3(0, 0, 0), 70 * Jedn.Deg);
        y.PoUstawieniu(s, false);
        y.ZimnyCiemny(s);
        y.MechanikAI = true;
        y.Misja.Qnh = 30.05;   // QNH misji jest losowe (ziarno z zegara); 29,92 = nastawa domyślna i 2. pilot nie miałby nic do zrobienia (test wtedy padał)
        var b = new BotyZalogi(7);
        foreach (var st in new[] { "copilot", "engineer", "radio", "radar", "navigator" }) b.Aktywne.Add(st);
        int I(string id) => Kabina.I(id);

        // 1. rozruch z zimnego: pilot (człowiek) daje BOTH i uchyla przepustnice, gdy jest prąd; resztę robią boty
        double tSilniki = -1, tRadio = -1, tRadar = -1, tMech = -1, tNaw = -1, tDp = -1;
        var meld = new System.Collections.Generic.List<string>();
        for (int i = 0; i < 420 * 120; i++)
        {
            double t = i * Dt;
            if (y.Napiecie > 18 && y.K.Poz(I("ZAP_L")) != 3)
            { y.K.Ustaw(I("ZAP_L"), 3); y.K.Ustaw(I("ZAP_P"), 3); y.K.Ustaw(I("PRZEP_L"), 0.06f); y.K.Ustaw(I("PRZEP_P"), 0.06f); }
            b.Krok(Dt, s, y);
            y.Krok(Dt, s); s.Krok(Dt);
            meld.AddRange(y.Meldunki); y.Meldunki.Clear();
            var w = BotyZalogi.Wskazania(y);
            if (tSilniki < 0 && y.Dziala[0] && y.Dziala[1]) tSilniki = t;
            if (tMech < 0 && ListaRozruchu.Rozruch("engineer", y.K, w) == null) tMech = t;
            if (tRadio < 0 && ListaRozruchu.Rozruch("radio", y.K, w) == null) tRadio = t;
            if (tRadar < 0 && ListaRozruchu.Rozruch("radar", y.K, w) == null) tRadar = t;
            if (tNaw < 0 && ListaRozruchu.Rozruch("navigator", y.K, w) == null) tNaw = t;
            if (tDp < 0 && ListaRozruchu.RuchRozruchu("pilot", y.K, w, 2).Gotowe && Math.Abs(y.K.W[I("BARO_L")] - y.Misja.Qnh) < 0.01) tDp = t;
            if (tMech > 0 && tRadio > 0 && tRadar > 0 && tNaw > 0 && tDp > 0 && t > tMech + 5) break;
        }
        S("oba silniki pracują po (s)", tSilniki, 30, 300, "s");
        S("mechanik: rozruch skończony (s)", tMech, 30, 360, "s");
        S("radio: rozruch skończony (s)", tRadio, 10, 360, "s");
        S("radar: rozruch skończony (s, lampy 60 s)", tRadar, 60, 360, "s");
        S("nawigator: kompas (s)", tNaw, 5, 360, "s");
        S("2. pilot: pulpit i QNH (s)", tDp, 1, 120, "s");
        S("agregat wyłączony po rozruchu", y.K.Wl(I("FE_GEN_POM")) ? 1 : 0, 0, 0);
        S("prądnice silników włączone (ładują od ~1300 obr/min)", y.K.Wl(I("FE_GEN_L")) && y.K.Wl(I("FE_GEN_P")) ? 1 : 0, 1, 1);
        Console.WriteLine($"  meldunki: {meldunkiOpis(meld)}");

        // 1b. pożar lewego silnika: bot-mechanik odcina paliwo (zawór OFF) i nie próbuje go znów uruchamiać
        y.Wywolaj(Awaria.PozarSilnikaL, s);
        double tZawor = -1; bool znowuOtwarty = false;
        for (int i = 0; i < 150 * 120; i++)
        {
            b.Krok(Dt, s, y);
            y.Krok(Dt, s); s.Krok(Dt);
            meld.AddRange(y.Meldunki); y.Meldunki.Clear();
            bool zam = y.K.Poz(I("FE_PAL_SIL_L")) == 0;
            if (zam && tZawor < 0) tZawor = i * Dt;
            if (tZawor >= 0 && !zam && y.PozarSilnika[0] > 0) znowuOtwarty = true;
        }
        S("pożar L: zawór paliwa OFF po (s)", tZawor, 0, 20, "s");
        S("pożar L: zawór ponownie otwarty przez bota", znowuOtwarty ? 1 : 0, 0, 0);
        S("pożar L: pożar zgasł po odcięciu paliwa", y.PozarSilnika[0], 0, 0.001);

        // 1c. pożar prawego silnika, gdy bot-mechanik nie siedzi przy pulpicie (mechanik komputerowy sam odcina paliwo)
        b.Aktywne.Remove("engineer");
        y.Wywolaj(Awaria.PozarSilnikaP, s);
        double tZawP = -1;
        for (int i = 0; i < 150 * 120; i++)
        {
            b.Krok(Dt, s, y);
            y.Krok(Dt, s); s.Krok(Dt);
            meld.AddRange(y.Meldunki); y.Meldunki.Clear();
            if (tZawP < 0 && y.K.Poz(I("FE_PAL_SIL_P")) == 0) tZawP = i * Dt;
        }
        b.Aktywne.Add("engineer");
        S("pożar P bez bota przy pulpicie: zawór OFF po (s)", tZawP, 0, 5, "s");
        S("pożar P bez bota przy pulpicie: pożar zgasł", y.PozarSilnika[1], 0, 0.001);

        // 2. kontakt: bot radia stroi GO-9, nadaje CONTACT, baza potwierdza → etap Zameldowano
        y.Misja.Etap = EtapMisji.Kontakt;
        double tZam = -1;
        for (int i = 0; i < 240 * 120; i++)
        {
            b.Krok(Dt, s, y);
            y.Krok(Dt, s); s.Krok(Dt);
            meld.AddRange(y.Meldunki); y.Meldunki.Clear();
            if (y.Misja.Etap == EtapMisji.Zameldowano) { tZam = i * Dt; break; }
        }
        S("baza potwierdziła meldunek bota radia po (s)", tZam, 20, 200, "s");
        S("potwierdzenia kontaktu", y.MeldunkiKontaktu, 1, 1);

        // 3. nawigator: poprawka na wiatr (WCA = asin(W·sin(WD−TC)/TAS))
        S("kurs bez wiatru = kurs drogi", BotyZalogi.KursZWiatrem(45, 140, 0, 0), 44.9, 45.1, "°");
        S("wiatr 20 kt z prawej (090°), droga 000°, TAS 140", BotyZalogi.KursZWiatrem(0, 140, 90, 20), 8.0, 8.4, "°");

        // 4. strzelec: punkt wyprzedzenia trafia cel (bez błędu), seria w zasięgu po czasie reakcji
        var wylot = new W3(0, 500, 0); var vN = new W3(0, 0, -70);
        var pC = new W3(400, 520, -200); var vC = new W3(-120, 0, 40);
        var p = BotStrzelca.Wyprzedzenie(wylot, vN, pC, vC);
        double tl = p.Dl / Km.V0;   // pocisk: V0 wzdłuż p + prędkość samolotu, opad
        var pocisk = wylot + (p.Norm() * Km.V0 + vN) * tl - new W3(0, 0.5 * 9.81 * tl * tl, 0);
        var cel = pC + vC * tl;
        S("chybienie przy idealnym celowaniu", (pocisk - cel).Dl, 0, 3, "m");
        var bs = new BotStrzelca(3);
        var zero = new Mysliwiec(5, 0); zero.Pojaw(wylot, 1.2, 600, 30);
        var km = new Km(1);
        int strzal = 0; double pierwszy = -1;
        for (int i = 0; i < 4 * 120; i++)
        {
            var (k, sp, _) = bs.Krok(Dt, wylot, vN, new[] { zero }, km, _ => true);
            if (sp) { strzal++; if (pierwszy < 0) pierwszy = i * Dt; }
            if (k == null) { Bledy++; Console.WriteLine("  [!!] strzelec nie widzi celu"); break; }
        }
        S("pierwsza seria po (s, reakcja)", pierwszy, 0.6, 3.0, "s");
        S("część czasu ze spustem (krótkie serie)", strzal / (4.0 * 120), 0.1, 0.8);
        var bs2 = new BotStrzelca(4);
        var (k2, _, _) = bs2.Krok(Dt, wylot, vN, new[] { zero }, km, _ => false);
        S("cel poza polem ostrzału — brak celu", k2 == null ? 0 : 1, 0, 0);
    }

    /// <summary>2026-12-22: mechanik dochodzi do każdego miejsca naprawy; pełna naprawa kabla ogonowego: wyjście, klapa, praca, powrót.</summary>
    static void Mechanik(Geometria geo)
    {
        var otw = new Wnetrze(geo.Wnetrze); var f = geo.Siedziska["engineer"]; var fotel = new W3(f[0], f[1], f[2]);
        var dom = (W3)otw.MiejsceDoStania(fotel)!;
        var cele = new System.Collections.Generic.Dictionary<string, (W3 P, string Id)>();
        foreach (var ins in new Systemy().Instalacje)
            foreach (var (mn, mx) in ins.Pudla)
                for (int i = 0; i <= 4; i++) for (int j = 0; j <= 2; j++)
                {
                    ins.Miejsce = new W3(mn.X + (mx.X - mn.X) * j / 2, (mn.Y + mx.Y) / 2, mn.Z + (mx.Z - mn.Z) * i / 4);
                    if (ins.CzasNaprawy > 0 && ins.MiejscePracy() is W3 m && otw.MiejsceDoStania(m) is W3 c) cele[$"{c.X:F1}/{c.Y:F1}/{c.Z:F0}"] = (c, ins.Id);
                }
        var chodzacy = new ChodBota(geo.Wnetrze);
        int brak = 0; double najdl = 0, msMax = 0; string kto = "";
        foreach (var (c, id) in cele.Values)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var tr = chodzacy.Trasa(dom, c); msMax = Math.Max(msMax, sw.Elapsed.TotalMilliseconds);
            if (tr == null) { brak++; kto += $" {id} {c}"; continue; }
            double l = 0; for (int i = 1; i < tr.Count; i++) l += (tr[i] - tr[i - 1]).Dl; najdl = Math.Max(najdl, l);
        }
        Console.WriteLine($"  trasy mechanika: {cele.Count} miejsc, najdłuższa {najdl:F1} m, liczenie do {msMax:F0} ms (w tle){kto}");
        S("mechanik: miejsca napraw bez dojścia", brak, 0, 0);

        var s = new Samolot(geo, 50000); s.Wiatr.Turbulencja = 0; s.Wiatr.PredkoscKt = 0;
        var y = new Systemy { LosoweAwarie = false }; s.UstawNaWodzie(W3.Zero, 0); y.PoUstawieniu(s, false);
        var b = new BotyZalogi(7) { FotelMechanika = fotel, Chod = new ChodBota(geo.Wnetrze) { WTle = false } };
        b.Aktywne.Add("engineer");
        var kabel = y.Instalacje[y.Instalacja("KABEL_TAIL")]; var pd = kabel.Pudla[^1];
        kabel.Miejsce = (pd.Min + pd.Max) * 0.5; kabel.Zycie = 0;
        int kl = Kabina.I("WLAZ_53"); bool otwarta = false; double tNaprawa = -1, tPowrot = -1, skok = 0; W3 poz = default; bool byl = false;
        var zamkn = new Wnetrze(geo.Wnetrze) { DrzwiZamkniete = () => y.K.Poz(kl) == 0 }; int wPodlodze = 0;
        for (int i = 0; i < 200 * 120; i++)
        {
            s.Krok(Dt); b.Krok(Dt, s, y); y.Meldunki.Clear();
            var ch = b.Chod!;
            if (ch.PozaFotelem) { if (byl) { double d = (ch.Poz - poz).Dl; if (d > 0.32) Console.WriteLine($"    skok {poz} → {ch.Poz}"); skok = Math.Max(skok, d); } poz = ch.Poz; byl = true; if (zamkn.NaSchodkach(poz.X, poz.Z, 0) && y.K.Poz(kl) == 0) wPodlodze++; }
            otwarta |= y.K.Poz(kl) == 1;
            if (tNaprawa < 0 && kabel.Stan != StanInstalacji.Przerwana) tNaprawa = i * Dt;
            if (tNaprawa > 0 && !ch.PozaFotelem) { tPowrot = i * Dt; break; }
        }
        S("mechanik: kabel ogonowy naprawiony po (dojście + 30 s pracy)", tNaprawa, 40, 90, "s");
        S("mechanik: wrócił na stanowisko po", tPowrot, tNaprawa + 10, 160, "s");
        S("mechanik: największy ruch w klatce (stopień 0,30 m, bez teleportu)", skok, 0, 0.32, "m");
        S("mechanik: otworzył drzwi i zamknął za sobą (1)", otwarta && y.K.Poz(kl) == 0 ? 1 : 0, 1, 1);
        S("mechanik: nie jest na schodkach przy zamkniętych drzwiach (klatki)", wPodlodze, 0, 0);

        {   // gracz stoi w drzwiach na schodkach: bot czeka, prosi o zejście (1 meldunek) i po zejściu idzie naprawiać
            var s4 = new Samolot(geo, 50000); s4.Wiatr.Turbulencja = 0; s4.Wiatr.PredkoscKt = 0;
            var y4 = new Systemy { LosoweAwarie = false }; s4.UstawWPowietrzu(new W3(0, 1500 * Jedn.Ft, 0), 70 * Jedn.Deg, 140); y4.PoUstawieniu(s4, true);
            bool czlowiek = true;
            var b4 = new BotyZalogi(12) { FotelMechanika = fotel, Chod = new ChodBota(geo.Wnetrze) { WTle = false, KtosNaSchodkach = _ => czlowiek } }; b4.Aktywne.Add("engineer");
            var k4 = y4.Instalacje[y4.Instalacja("KABEL_TAIL")]; var q4 = k4.Pudla[^1]; k4.Miejsce = (q4.Min + q4.Max) * 0.5; k4.Zycie = 0;
            int prosb = 0; double t4 = -1;
            for (int i = 0; i < 300 * 120; i++)
            {
                if (i == 60 * 120) czlowiek = false;
                s4.Krok(Dt); b4.Krok(Dt, s4, y4); y4.Krok(Dt, s4);
                if (i % 120 == 0) s4.UstawWPowietrzu(new W3(0, 1500 * Jedn.Ft, 0), 70 * Jedn.Deg, 140);
                foreach (var m in y4.Meldunki) if (m.Contains("stoisz w drzwiach na schodkach")) prosb++;
                y4.Meldunki.Clear();
                if (t4 < 0 && k4.Stan != StanInstalacji.Przerwana) { t4 = i * Dt; break; }
            }
            S("mechanik: gracz w drzwiach — jedna prośba o zejście", prosb, 1, 1);
            S("mechanik: po zejściu ze schodków naprawia (s od zejścia)", t4 - 60, 30, 120, "s");
        }
        {   // kilka uszkodzeń naraz w locie (bez tych, które rozwalają lot): wszystkie naprawione, a bot melduje, że jest na miejscu
            var s3 = new Samolot(geo, 50000); s3.Wiatr.Turbulencja = 0; s3.Wiatr.PredkoscKt = 0;
            var y3 = new Systemy { LosoweAwarie = false }; s3.UstawWPowietrzu(new W3(0, 1500 * Jedn.Ft, 0), 70 * Jedn.Deg, 140); y3.PoUstawieniu(s3, true);
            var b3 = new BotyZalogi(11) { FotelMechanika = fotel, Chod = new ChodBota(geo.Wnetrze) { WTle = false } }; b3.Aktywne.Add("engineer");
            foreach (var id in new[] { "KABEL_TAIL", "KABEL_DORSAL", "KABEL_BOW", "WIAZKA_KAD" }) { var kk = y3.Instalacje[y3.Instalacja(id)]; var qq = kk.Pudla[^1]; kk.Miejsce = (qq.Min + qq.Max) * 0.5; kk.Zycie = 0; }
            double t3 = -1; int naMiejscu = 0;
            for (int i = 0; i < 400 * 120; i++)
            {
                s3.Krok(Dt); b3.Krok(Dt, s3, y3); y3.Krok(Dt, s3);
                if (i % 120 == 0) s3.UstawWPowietrzu(new W3(0, 1500 * Jedn.Ft, 0), 70 * Jedn.Deg, 140);   // bez pilota samolot spada — trzymamy go w poziomie, jak pilot
                foreach (var m in y3.Meldunki) if (m.Contains("jestem na miejscu")) naMiejscu++;
                y3.Meldunki.Clear();
                bool zle = false; foreach (var ins in y3.Instalacje) if (ins.Stan != StanInstalacji.Sprawna && ins.CzasNaprawy > 0) zle = true;
                if (!zle) { t3 = i * Dt; break; }
            }
            S("mechanik: 4 uszkodzone kable/wiązka naprawione po (s)", t3, 100, 400, "s");
            S("mechanik: meldunki „jestem na miejscu”", naMiejscu, 4, 4);
        }
        // obejścia awarii z katalogu: przetwornica → OFF na 10 s i ON, iskrownik → zapłon na drugi (2026-12-25)
        var y2 = new Systemy { LosoweAwarie = false }; var s2 = new Samolot(geo, 50000); s2.Wiatr.Turbulencja = 0; s2.Wiatr.PredkoscKt = 0;
        s2.UstawWPowietrzu(new W3(0, 1500 * Jedn.Ft, 0), 70 * Jedn.Deg, 140); y2.PoUstawieniu(s2, true);
        var b2 = new BotyZalogi(9) { FotelMechanika = fotel }; b2.Aktywne.Add("engineer");
        y2.Wywolaj(Awaria.Przetwornica, s2); y2.Wywolaj(Awaria.IskrownikL, s2);
        for (int i = 0; i < 20 * 120; i++) { s2.Krok(Dt); b2.Krok(Dt, s2, y2); y2.Krok(Dt, s2); }
        S("mechanik: przetwornica znów pracuje", y2.PradDlaPrzyrzadow ? 1 : 0, 1, 1);
        S("mechanik: iskrownik L — zapłon na drugi", y2.K.Poz(Kabina.I("ZAP_L")), 2, 2);

        // pożar w kadłubie (stanowisko radia): bot bierze gaśnicę, idzie do ognia i gasi; potem wraca na fotel
        y.ZapalKadlub(1);
        double tGasi = -1, tZgasl = -1, tDom = -1;
        for (int i = 0; i < 300 * 120; i++)
        {
            s.Krok(Dt); b.Krok(Dt, s, y); y.Krok(Dt, s); y.Meldunki.Clear();
            if (tGasi < 0 && y.K.Wl(Kabina.I("OGIEN"))) tGasi = i * Dt;
            if (tZgasl < 0 && y.PozarMiejsce < 0) tZgasl = i * Dt;
            if (tZgasl > 0 && !b.Chod!.PozaFotelem) { tDom = i * Dt; break; }
        }
        S("pożar w kadłubie: bot zaczął gasić po (s)", tGasi, 0.5, 120, "s");
        S("pożar w kadłubie: ugaszony po (s)", tZgasl, 1, 200, "s");
        S("pożar w kadłubie: bot wrócił na fotel po (s)", tDom, 1, 300, "s");
        S("pożar w kadłubie: gaśnica odłożona", y.K.Wl(Kabina.I("GASNICA_2")) ? 1 : 0, 0, 0);
        for (int mp = 0; mp < Systemy.MiejscaPozaru.Length; mp++)
        {   // w każdym miejscu bot dochodzi i gasi z odstępu, nie stojąc w ogniu
            for (int i = 0; i < 4; i++) y.Gasnice[i] = Systemy.PojemnoscGasnic[i];
            y.ZapalKadlub(mp); double odl = 99;
            for (int i = 0; i < 120 * 120 && y.PozarMiejsce >= 0; i++)
            {
                s.Krok(Dt); b.Krok(Dt, s, y); y.Krok(Dt, s); y.Meldunki.Clear();
                if (y.K.Wl(Kabina.I("OGIEN"))) { var o = Systemy.PozycjePozaru[mp]; odl = Math.Sqrt(Math.Pow(b.Chod!.Poz.X - o[0], 2) + Math.Pow(b.Chod.Poz.Z - o[2], 2)); }
            }
            S($"bot gasi: {Systemy.MiejscaPozaru[mp]}, odległość od ognia", y.PozarMiejsce < 0 ? odl : -1, 0.45, 1.6, "m");
        }
    }

    static string meldunkiOpis(System.Collections.Generic.List<string> m)
    {
        int n = 0; var sb = new System.Text.StringBuilder();
        foreach (var x in m) if (x.StartsWith("Mechanik") || x.StartsWith("Radio") || x.StartsWith("Drugi") || x.StartsWith("Nawigator") || x.StartsWith("Radar")) { if (n++ < 12) sb.Append("\n    ").Append(x); }
        return $"{n}{sb}";
    }
}
