// Błędy znalezione w przeglądzie modelu lotu i wytrzymałości (2026-12-21): test, żeby nie wróciły.
using System;
using Mariner.Sim;

static class PrzegladFizykiTest
{
    public static int Bledy;
    const double Dt = 1.0 / 120;

    static void S(string co, double v, double min, double max, string jedn = "")
    {
        bool ok = v >= min && v <= max;
        if (!ok) Bledy++;
        Console.WriteLine($"  [{(ok ? "OK" : "!!")}] {co}: {v:F2} {jedn} (oczekiwane {min}…{max})");
    }

    static Samolot Nowy(Geometria geo, double lb)
    {
        var s = new Samolot(geo, lb); s.Wiatr.Turbulencja = 0; s.Wiatr.PredkoscKt = 0;
        return s;
    }

    public static void Uruchom(Geometria geo)
    {
        // 1. utrata obu skrzydeł (i wcześniej pływaków): bezwładność dodatnia, wrak spada bez rozpędzania obrotu do nieskończoności
        foreach (var lb in new[] { 38000.0, 44000, 56000 })
        {
            var s = Nowy(geo, lb);
            s.UstawWPowietrzu(new W3(0, 2400, 0), 0, 140);
            double m0 = s.Masa;
            s.UrwijPlywak(0); s.Urwij(0); s.Urwij(1);
            S($"{lb:F0} lb bez obu skrzydeł: bezwładność przechylania", s.Inercja.Z / 1000, 100, 600, "t·m²");
            S($"{lb:F0} lb: ubyło masy (pływak odjęty raz)", m0 - s.Masa, 2000, 3500, "kg");
            S($"{lb:F0} lb: środek masy znów na osi", Math.Abs(s.PrzesuniecieMasy.X), 0, 0.02, "m");
            double om = 0;
            for (int i = 0; i < 120 * 20 && double.IsFinite(s.Om.Dl); i++) { s.Krok(Dt); om = Math.Max(om, s.Om.Dl / Jedn.Deg); }
            S($"{lb:F0} lb: obrót wraku w 20 s", double.IsFinite(s.Om.Dl) ? om : 1e9, 0, 200, "°/s");
        }
        // trymer lotek: na starcie równoważy reakcję śmigieł (bez niego w 60 s przechył ok. 20° w lewo), koło w kabinie działa w obie strony
        foreach (var (trym, min, max) in new[] { (float.NaN, -5.0, 5.0), (0f, -40.0, -10.0), (0.3f, 10.0, 90.0) })
        {
            var s = Nowy(geo, 50000); var y = new Systemy { LosoweAwarie = false };
            s.UstawWPowietrzu(new W3(0, 600, 0), 0, 130); y.PoUstawieniu(s, true); y.WrogCzas = -1;
            if (!float.IsNaN(trym)) y.K.Ustaw(Kabina.I("TRYM_L"), trym);
            double prze = 0, sek = trym > 0.1f ? 20 : 60;
            for (int i = 0; i < 120 * sek; i++)
            {
                s.Q.Katy(out _, out double poch, out prze);
                s.Ster.Pochylenie = Math.Clamp(-4 * poch + 0.1 - 2 * s.Om.X, -1, 1); s.Ster.Przechylenie = s.Ster.Kierunek = 0;
                y.Krok(Dt, s); s.Krok(Dt);
            }
            S($"wolant puszczony {sek:F0} s, trymer lotek {(float.IsNaN(trym) ? "jak na starcie" : trym.ToString("F1"))}: przechył", prze / Jedn.Deg, min, max, "°");
        }
        // 2. autopilot kasuje ślizg pedałem we właściwą stronę
        {
            var s = Nowy(geo, 48000); s.UstawWPowietrzu(new W3(0, 1200, 0), 0, 140);
            var y = new Systemy { LosoweAwarie = false }; y.PoUstawieniu(s, true);
            foreach (var (id, v) in new[] { ("AP_KLATKA_K", 1f), ("AP_KLATKA_H", 1f), ("AP_ZAWOR_1", 1.5f), ("AP_ZAWOR_2", 1.5f), ("AP_ZAWOR_3", 1.5f), ("AP_BLOKADA", 1f), ("AP", 1f), ("KURS_AP", 0f) })
                y.K.Ustaw(Kabina.I(id), v);
            void Lec(double sek) { for (int i = 0; i < sek * 120; i++) { s.Ster.Pochylenie = s.Ster.Przechylenie = s.Ster.Kierunek = 0; y.Krok(Dt, s); s.Krok(Dt); } }
            Lec(10);
            S("autopilot włączony", y.ApWlaczony ? 1 : 0, 1, 1);
            y.K.Ustaw(Kabina.I("ZAP_L"), 0); y.K.Ustaw(Kabina.I("CHOR_OSL_L"), 1); y.K.Ustaw(Kabina.I("CHOR_L"), 1);
            Lec(40);
            S("autopilot bez lewego silnika: prawy pedał", s.Ster.Kierunek, 0.005, 0.5);
            S("autopilot bez lewego silnika: ślizg (było 1,6°)", s.Beta / Jedn.Deg, 0, 1.0, "°");
        }
        // 3. drążek od siebie: skrzydło na ujemnym kącie ma mniejszą siłę nośną niż na dodatnim
        {
            double Szczyt(double drazek)
            {
                var s = Nowy(geo, 44000); s.UstawWPowietrzu(new W3(0, 1500, 0), 0, 120);
                double cl = 0;
                for (int i = 0; i < 120 * 2.5; i++) { s.Ster.Pochylenie = drazek; s.Krok(Dt); cl = Math.Max(cl, Math.Sign(drazek) * s.ClSkrzydla); }
                return cl;
            }
            double plus = Szczyt(1), minus = Szczyt(-1);
            S("największe CL ujemne / dodatnie", minus / plus, 0.5, 0.85);
        }
        // 4. urwane skrzydło nie opiera się o wodę nieistniejącą końcówką: ten sam przechył, siła tylko od złomu
        {
            W3 Sila(bool urwane, double wys)
            {   // przechył 40° w lewo, bez prędkości: na 7,5 m dawna końcówka jest pod wodą, złom i kadłub nad nią
                var s = Nowy(geo, 48000); Ocean.UstawStan(0);
                s.UstawWPowietrzu(new W3(0, wys, 0), 0, 100);
                if (urwane) s.Urwij(0);
                s.Q = s.Q * Kw.Os(new W3(0, 0, 1), 40 * Jedn.Deg); s.V = W3.Zero;
                s.Krok(1e-6);
                Ocean.UstawStan(1.0);
                return s.SilaWlasciwa;
            }
            S("całe skrzydło: woda podpiera końcówkę", (Sila(false, 7.5) - Sila(false, 60)).Dl, 0.1, 10, "m/s²");
            S("urwane skrzydło: brak siły w miejscu dawnej końcówki", (Sila(true, 7.5) - Sila(true, 60)).Dl, 0, 0.05, "m/s²");
        }
        // 5. kołowanie: klapy zasłaniają stery kierunku (AN 01-35ED-1, sekcja II § 8b)
        {
            double Skret(double klapy)
            {
                double Kurs(double pedal)
                {
                    var s = Nowy(geo, 48000); s.UstawNaWodzie(W3.Zero, 0); s.Ster.Klapy = s.KlapyKat = klapy;
                    for (int i = 0; i < 120 * 20; i++) { s.Ster.Przepustnica[0] = s.Ster.Przepustnica[1] = 0.2; s.Ster.Kierunek = i > 600 ? pedal : 0; s.Krok(Dt); }
                    return s.KursDeg;
                }
                return Math.Abs(Math.IEEERemainder(Kurs(1) - Kurs(-1), 360));
            }
            S("kołowanie z klapami schowanymi: stery kierunku działają", Skret(0), 15, 180, "°");
            S("kołowanie z klapami wypuszczonymi: stery kierunku martwe", Skret(1), 0, 3, "°");
        }
        // 6. moc na wysokości: R-2600 1750 KM na 3200 ft (bieg niski) i 1450 KM na 15 000 ft (wysoki), 2600 obr/min
        {
            double Moc(double ft, bool wysoki)
            {
                var sil = new Silnik { BiegWysoki = wysoki, Mp = 45 };
                Atmosfera.Stan(ft * Jedn.Ft, out double rho, out double p, out double t);
                for (int i = 0; i < 240; i++) { sil.UstawObroty(2600); sil.Krok(Dt, 1, 1, rho, p, t, 80); }
                return sil.MocW / Jedn.Hp;
            }
            S("moc 3200 ft, bieg niski", Moc(3200, false), 1680, 1820, "KM");
            S("moc 15 000 ft, bieg wysoki", Moc(15000, true), 1390, 1510, "KM");
        }
        // 7. siły na sterach: przy 210 kt jeden pilot najwyżej pogina skrzydło, z trymerem na nos w górę albo we dwóch je urywa
        {
            bool Urywa(double kt, double sila, double trym)
            {
                var s = Nowy(geo, 50000); s.UstawWPowietrzu(new W3(0, 1500, 0), 0, kt); s.Ster.TrymWys = 0;
                for (int i = 0; i < 120 * 4; i++) { s.Ster.Pochylenie = sila; s.Ster.TrymWys = trym; s.Krok(Dt); }
                return s.Urwane[0] || s.Urwane[1];
            }
            S("210 kt, jeden pilot ciągnie: skrzydło urwane", Urywa(210, 1, 0) ? 1 : 0, 0, 0);
            S("210 kt, jeden pilot i pełny trymer do góry: urwane", Urywa(210, 1, 1) ? 1 : 0, 1, 1);
            S("210 kt, dwóch pilotów: urwane", Urywa(210, 2, 0) ? 1 : 0, 1, 1);
            S("140 kt, dwóch pilotów: urwane", Urywa(140, 2, 0) ? 1 : 0, 0, 0);
        }
        // 8. przechylanie przy pełnych lotkach
        {
            var s = Nowy(geo, 48000); s.UstawWPowietrzu(new W3(0, 1500, 0), 0, 120);
            double om = 0;
            for (int i = 0; i < 360; i++) { s.Ster.Przechylenie = 1; s.Krok(Dt); om = Math.Max(om, Math.Abs(s.Om.Z) / Jedn.Deg); }
            S("prędkość przechylania, 120 kt", om, 12, 20, "°/s");
        }
        // 9. prędkość dopuszczalna z tabeli § 17
        S("Vne 50 000 lb", Samolot.VneKt(50000), 210, 210, "kt");
        S("Vne 54 000 lb", Samolot.VneKt(54000), 205, 205, "kt");
        S("Vne 56 000 lb", Samolot.VneKt(56000), 195, 195, "kt");
        // 10. trafienia: postrzelane skrzydło pęka przy wyrwaniu, które całe wytrzymuje; tylko po trafionej stronie
        {
            Samolot Wyrwij(int trafien)
            {
                var s = Nowy(geo, 50000); s.UstawWPowietrzu(new W3(0, 1500, 0), 0, 160); s.Ster.TrymWys = 0;
                for (int i = 0; i < trafien; i++) s.Postrzel(new W3(-7, 5, 8), 0.126);   // 20 mm × 1,4
                for (int i = 0; i < 120 * 3; i++) { s.Ster.Pochylenie = 1; s.Krok(Dt); }
                return s;
            }
            var caly = Wyrwij(0); var dziury = Wyrwij(6);
            S("wyrwanie ze 160 kt: całe skrzydło trzyma", caly.Urwane[0] ? 1 : 0, 0, 0);
            S("to samo po 6 trafieniach 20 mm w lewe: urwane lewe", dziury.Urwane[0] ? 1 : 0, 1, 1);
            S("prawe zostaje", dziury.Urwane[1] ? 1 : 0, 0, 0);
            var lot = Nowy(geo, 50000); lot.UstawWPowietrzu(new W3(0, 1500, 0), 0, 140);
            for (int i = 0; i < 6; i++) lot.Postrzel(new W3(-7, 5, 8), 0.126);
            double prz = 0;
            for (int i = 0; i < 360; i++) { lot.Krok(Dt); lot.Q.Katy(out _, out _, out prz); }
            S("lot poziomy po 6 trafieniach: skrzydło trzyma", lot.Urwane[0] ? 1 : 0, 0, 0);
            S("i samolot ściąga w lewo", prz / Jedn.Deg, -40, -1, "°");
        }
        // 11. dodanie gazu przy klapach 40° i trymerze 0 zadziera nos (odejście na drugi krąg)
        {
            double Nos(double gaz)
            {
                var s = Nowy(geo, 48000); s.UstawWPowietrzu(new W3(0, 900, 0), 0, 98); s.Ster.Klapy = s.KlapyKat = 1; s.Ster.TrymWys = 0;
                double p = 0;
                for (int i = 0; i < 120 * 26; i++)
                {
                    s.Q.Katy(out _, out p, out double r);
                    s.Ster.Przepustnica[0] = s.Ster.Przepustnica[1] = i > 120 * 20 ? gaz : 0;
                    s.Ster.Przechylenie = Math.Clamp(-1.5 * r + 0.8 * s.Om.Z, -1, 1); s.Krok(Dt);
                }
                return p / Jedn.Deg;
            }
            S("nos po 6 s pełnej mocy względem lotu bez mocy", Nos(1) - Nos(0), 8, 45, "°");
        }
        // 12. bez obu połówek skrzydeł przy 50 000 lb pełna moc ledwo wystarcza, na 85% gazu opada; cały samolot jak przed zmianą (2026-12-26)
        {
            var z = new[] { (1.0, false), (1.0, true), (0.85, true) };
            var w = new ZlomLotTest.Wynik[z.Length];
            System.Threading.Tasks.Parallel.For(0, z.Length, i => w[i] = ZlomLotTest.Lec(geo, 50000, z[i].Item2 ? 115 : 105, z[i].Item1, z[i].Item2, z[i].Item2));
            S("cały samolot, pełna moc, 105 kt: wznoszenie", w[0].Wznosz, 1040, 1075, "ft/min");
            S("bez obu połówek skrzydeł, pełna moc: wznoszenie", w[1].Wznosz, -150, 150, "ft/min");
            S("bez obu połówek skrzydeł, 85% gazu: wznoszenie", w[2].Wznosz, -600, -150, "ft/min");
            S("i daje się utrzymać prosto (największy przechył)", w[1].Przech, 0, 10, "°");
            var s = Nowy(geo, 50000); s.Urwij(0); s.Urwij(1); double kikut = s.Wydluzenie; s.Napraw();
            S("wydłużenie bez obu połówek", kikut, 4, 5.5);
            S("po naprawie znów całe", s.Wydluzenie, 9.8999, 9.9001);
        }
        // 13. odpadanie całych części (user 2026-12-26)
        {
            var geoCale = geo;
            (Samolot s, double wys, double przech, bool ok) Lot(Action<Samolot> co, double sek = 8, double p = 0, double kt = 140)
            {
                var s = Nowy(geoCale, 50000); s.UstawWPowietrzu(new W3(0, 1500, 0), 0, kt); co(s);
                double r = 0; bool ok = true;
                for (int i = 0; i < 120 * sek; i++) { s.Ster.Pochylenie = p; s.Krok(Dt); s.Q.Katy(out _, out _, out r); ok &= double.IsFinite(s.Poz.Y + s.Om.Dl) && s.Om.Dl < 12; }
                return (s, s.Poz.Y, r / Jedn.Deg, ok);
            }
            double B(bool b) => b ? 1 : 0;
            var a = Lot(s => s.Urwij(0, true));
            S("całe lewe skrzydło: nie ma silnika ani ciągu", B(a.s.SilnikUrwany[0] && a.s.GondolaUrwana[0] && a.s.Silniki[0].CiagN == 0), 1, 1);
            S("całe lewe skrzydło: ruch skończony, obrót < 12 rad/s", B(a.ok), 1, 1);
            S("całe lewe skrzydło: w 8 s traci", 1500 - a.wys, 60, 700, "m");
            var m = Nowy(geo, 50000); double m0 = m.Masa; m.Urwij(1, true); double jednym = m0 - m.Masa;
            var m2 = Nowy(geo, 50000); m2.UrwijPlywak(1); m2.UrwijSilnik(1); m2.UrwijSilnik(1, true); m2.Urwij(1); m2.Urwij(1, true);
            S("masa całego skrzydła taka sama po kawałku i naraz", (m0 - m2.Masa) / jednym, 0.999, 1.001);
            S("masa całego skrzydła z silnikiem", jednym, 2500, 6000, "kg");
            var dwa = Lot(s => { s.Urwij(0, true); s.Urwij(1, true); });
            S("bez obu skrzydeł: spada bez wybuchu liczb", B(dwa.ok && dwa.wys < 1350), 1, 1);
            var sil = Lot(s => s.UrwijSilnik(0), 10); var cho = Lot(s => { s.Ster.Zaplon[0] = false; s.Ster.Choragiewka[0] = true; }, 10);
            S("bez lewego silnika lżejsze lewe skrzydło idzie w górę", sil.przech, 1, 60, "°");
            S("bez silnika samolot jest lżejszy niż z chorągiewką", cho.s.Masa - sil.s.Masa, 1300, 1600, "kg");
            var st = Lot(s => { s.UrwijStatecznik(0); s.UrwijStatecznik(1); }, 10); var caly = Lot(_ => { }, 10);
            S("bez obu pionowych największy ślizg większy niż w całym", B(Math.Abs(st.s.Beta) > Math.Abs(caly.s.Beta)), 1, 1);
            var po = Lot(s => { s.UrwijPoziom(0); s.UrwijPoziom(1); }, 6);
            S("urwane poziome zabierają pionowe", po.s.OgonMaska, 15, 15);
            S("bez poziomych samolot traci sterowność (ruch skończony)", B(po.ok), 1, 1);
            // całe usterzenie wytrzymuje wszystko, co mogą zrobić piloci do Vne; postrzelane odpada
            int braki = 0;
            foreach (var kt in new[] { 160.0, 210 }) foreach (var p in new[] { 2.0, -2 })
            {
                var s = Nowy(geo, 50000); s.UstawWPowietrzu(new W3(0, 1500, 0), 0, kt);
                for (int i = 0; i < 480 && !s.Urwane[0] && !s.Urwane[1]; i++) { s.Ster.Pochylenie = p; s.Ster.TrymWys = Math.Sign(p); s.Ster.Kierunek = i < 240 ? 2 : -2; s.Krok(Dt); }
                braki |= s.Braki;
            }
            S("całe usterzenie i silniki trzymają do 210 kt przy pełnych sterach", braki, 0, 0);
            var ps = Lot(s => { for (int i = 0; i < 9; i++) s.Postrzel(new W3(-4.0, 6.5, 21.6), 0.126); }, 1);
            S("lewy pionowy po 9 trafieniach 20 mm odpada, reszta zostaje", ps.s.Braki, 1, 1);
            ps.s.Napraw(); S("po naprawie wszystko na miejscu", ps.s.Braki + B(ps.s.UrwaneCale[0]), 0, 0);
            // 7,7 mm (user 2026-12-27): same nie urywają dużych części; działko 20 mm urywa, a ładunek komory przepada z gondolą
            (Samolot s, Systemy y) Ostrzal(RodzajBroni r, int ile, params W3[] cele)
            {
                var s = Nowy(geo, 50000); var y = new Systemy(); s.UstawWPowietrzu(new W3(0, 1500, 0), 0, 140);
                foreach (var c in cele) for (int i = 0; i < ile; i++) y.Postrzal(s, c, r);
                for (int i = 0; i < 240; i++) { y.Krok(Dt, s); s.Krok(Dt); }
                return (s, y);
            }
            W3 loze = new(-3.6, 4.3, 6.5), gond = new(3.6, 4.3, 8.5), skrz = new(-7, 4.9, 8), pozi = new(2, 4.7, 22), stat = new(-4.1, 6.5, 21.6);
            var k7 = Ostrzal(RodzajBroni.Km77, 400, loze, gond, skrz, pozi, stat);
            S("po 400 trafień 7,7 mm w każdą część: nic nie odpada", k7.s.Braki + B(k7.s.Urwane[0] || k7.s.Urwane[1]) * 1000, 0, 0);
            foreach (var (r, n) in new[] { (RodzajBroni.Km132, "13,2"), (RodzajBroni.Dzialko20, "20"), (RodzajBroni.Dzialko25, "25") })
            {
                int Ile(W3 c, int maska) { for (int i = 1; i < 100; i++) if ((Ostrzal(r, i, c).s.Braki & maska) != 0) return i; return 100; }
                Console.WriteLine($"  {n} mm, trafień w jedno miejsce: silnik {Ile(loze, 16)}, gondola {Ile(gond, 128)}, poziome {Ile(pozi, 8)}, pionowe {Ile(stat, 1)}");
            }
            var k20 = Ostrzal(RodzajBroni.Dzialko20, 8, gond);
            S("8 trafień 20 mm w tył prawej gondoli ją urywa", B(k20.s.GondolaUrwana[1]), 1, 1);
            S("ładunek prawej komory przepadł, lewej został", B(k20.y.BombaJest[1] || k20.y.BombaJest[3] || k20.y.Torpedy[1].Stan == 1) + B(k20.y.BombaJest[0] && k20.y.BombaJest[2]), 1, 1);
            S("trafienie w brakujące miejsce", B(Samolot.Brak(new W3(-3.6, 4.3, 6.5), 0, 0, 16)) + B(Samolot.Brak(new W3(3.6, 4.3, 6.5), 0, 0, 16)), 1, 1);
        }
    }
}
