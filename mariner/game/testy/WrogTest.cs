// Testy spotkania z myśliwcami A6M (Sim/Mysliwiec.cs, Sim/SystemyOstrzal.cs): nadlot, ataki, trafienia w nas,
// a potem ogień „idealnego” strzelca burtowego w Zero (trafienia, zestrzelenie).
// dotnet run -c Release -- wrog
using System;
using Mariner.Sim;

static class WrogTest
{
    const double Dt = 1.0 / 120;
    public static int Bledy;

    static void S(string co, double v, double min, double max, string j = "")
    {
        bool ok = v >= min && v <= max;
        if (!ok) Bledy++;
        Console.WriteLine($"  [{(ok ? "OK" : "!!")}] {co}: {v:F2} {j} (oczekiwane {min}…{max})");
    }

    static void Ster(Samolot s)
    {
        s.Q.Katy(out _, out double poch, out double prze);
        s.Ster.Pochylenie = Math.Clamp(0.15 * (1 - poch / Jedn.Deg) - 2.0 * s.Om.X, -1, 1);
        s.Ster.Przechylenie = Math.Clamp(-1.5 * prze + 0.8 * s.Om.Z, -1, 1);
        s.Ster.Kierunek = Math.Clamp(3 * s.Beta, -1, 1);
    }

    public static void Uruchom(Geometria geo)
    {
        Systemy.WrogWymuszony = 5;
        Systemy.ZiarnoWrogow = 2026;
        Systemy.WrogOdleglosc = 5000;
        try
        {
            // 1. bez obrony: para atakuje, trafia, nikt nie strzela
            var s = new Samolot(geo, 50000);
            var y = new Systemy { LosoweAwarie = false };
            s.UstawWPowietrzu(new W3(0, 3000 * Jedn.Ft, 0), 90 * Jedn.Deg, 140);
            y.PoUstawieniu(s, true);
            y.Misja = new Misja(4321);
            double minOdl = 1e9; bool zauwazony = false;
            for (int i = 0; i < 240 * 120; i++)
            {
                Ster(s); y.Krok(Dt, s);
                if (Environment.GetEnvironmentVariable("WROG_DEBUG") == "1" && (double.IsNaN(s.Silniki[0].ObrotySilnika + s.Silniki[1].ObrotySilnika + s.V.X + s.Om.X + s.Masa) || double.IsNaN(s.Ster.Pochylenie + s.Ster.Przechylenie + s.Ster.Kierunek)))
                {
                    Console.WriteLine($"NaN t={i * Dt:F1} obr={s.Silniki[0].ObrotySilnika},{s.Silniki[1].ObrotySilnika} V={s.V.X},{s.V.Y} Om={s.Om.X} masa={s.Masa} ster={s.Ster.Pochylenie},{s.Ster.Przechylenie} spr={s.Silniki[0].Sprawnosc},{s.Silniki[1].Sprawnosc} awarie={string.Join(",", y.Awarie)} paliwo={s.MasaPaliwaKg} wys={s.Poz.Y} urw={s.Urwane[0]},{s.Urwane[1]}");
                    break;
                }
                s.Krok(Dt);
                foreach (var w in y.Wrogowie) if (w.Jest) minOdl = Math.Min(minOdl, (w.P - s.Poz).Dl);
                foreach (var m in y.Meldunki) if (m.Contains("myśliwce")) zauwazony = true;
            }
            int ataki = y.Wrogowie[0].Ataki + y.Wrogowie[1].Ataki;
            Console.WriteLine($"    meldunki: {string.Join(" | ", y.Meldunki.GetRange(Math.Max(0, y.Meldunki.Count - 6), Math.Min(6, y.Meldunki.Count)))}");
            S("meldunek o myśliwcach", zauwazony ? 1 : 0, 1, 1);
            S("ataków w 4 min (para)", ataki, 2, 30);
            S("najbliżej", minOdl, 10, 400, "m");
            Console.WriteLine($"    Zero: pocisków {y.PociskowWroga}, trafień {y.TrafienWNas} ({100.0 * y.TrafienWNas / Math.Max(1, y.PociskowWroga):F1}%), w tym 20 mm {y.Trafien20WNas}, na atak {(double)y.TrafienWNas / Math.Max(1, ataki):F1}");
            S("trafień w nas", y.TrafienWNas, 1, 250);
            int uszk = 0; foreach (var ins in y.Instalacje) if (ins.Stan != StanInstalacji.Sprawna) uszk++;
            Console.WriteLine($"    instalacje: {string.Join(", ", Array.ConvertAll(y.Instalacje, i => $"{i.Id} {i.Zycie:F2}"))}");
            S("uszkodzone instalacje po 4 min", uszk, 1, 6);
            S("trafienia do dziur", y.NoweTrafienia.Count, 1, 256);
            S("Zero nietrafione", y.TrafienWroga, 0, 0);

            // 1b. nisko nad wodą (300 ft): Zero nie mogą wlatywać w wodę — wyrwanie z zapasem, odejście w górę/bok
            foreach (int ziarno in new[] { 2026, 7, 99 })
            {
                Systemy.ZiarnoWrogow = ziarno;
                var sn = new Samolot(geo, 50000);
                var yn = new Systemy { LosoweAwarie = false };
                sn.UstawWPowietrzu(new W3(0, 300 * Jedn.Ft, 0), 90 * Jedn.Deg, 140);
                yn.PoUstawieniu(sn, true);
                yn.Misja = new Misja(4400 + ziarno);
                double minWys = 1e9; int atakiN = 0;
                for (int i = 0; i < 240 * 120; i++)
                {
                    Ster(sn); yn.Krok(Dt, sn); sn.Krok(Dt);
                    foreach (var w in yn.Wrogowie) if (w.Walczy || w.Etap == EtapWroga.Ucieczka) minWys = Math.Min(minWys, w.P.Y);
                }
                foreach (var w in yn.Wrogowie) atakiN += w.Ataki;
                int rozbite = 0; foreach (var w in yn.Wrogowie) if (w.Etap == EtapWroga.Zniszczony || w.Etap == EtapWroga.Spada) rozbite++;
                S($"nisko (ziarno {ziarno}): najniżej Zero", minWys, 15, 1e6, "m");
                S($"nisko (ziarno {ziarno}): Zero w wodzie bez trafień", rozbite, 0, 0);
                S($"nisko (ziarno {ziarno}): ataków", atakiN, 2, 30);
            }
            Systemy.ZiarnoWrogow = 2026;

            // 2. strzelec: celuje idealnie w najbliższe Zero ≤500 m, seria 13/s, rozrzut 3 mrad; pociski z km
            // jedna walka 5 min kończy się zestrzeleniem w ok. 35–40 % przypadków (2026-12-27: 7 z 20 przed zmianą silnika, 8 z 20 po niej),
            // więc przy 4 walkach test padał przypadkiem co szósty raz; stąd do 10 walk
            int wystrz = 0, trafZero = 0;
            // WROG_WALKI="0-39": pomiar na wielu walkach bez przerywania po pierwszym zestrzeleniu (walki są chaotyczne: drobna zmiana lotu zmienia wynik)
            int odWalki = 0, doWalki = 9, zWynikiem = 0; bool pomiar = false;
            if (Environment.GetEnvironmentVariable("WROG_WALKI") is { Length: > 0 } zakres) { var p = zakres.Split('-'); odWalki = int.Parse(p[0]); doWalki = int.Parse(p[1]); pomiar = true; }
            for (int walka = odWalki; walka <= doWalki && (walka == odWalki || pomiar || y.Zestrzelone == 0); walka++)
            {
                s = new Samolot(geo, 50000);
                y = new Systemy { LosoweAwarie = false };
                s.UstawWPowietrzu(new W3(0, 3000 * Jedn.Ft, 0), 90 * Jedn.Deg, 140);
                y.PoUstawieniu(s, true);
                y.Misja = new Misja(4322 + walka);
                var los = new Random(5 + walka);
                var pociski = new System.Collections.Generic.List<Pocisk>();
                double ul = 0;
                for (int i = 0; i < 300 * 120 && y.Zestrzelone == 0; i++)
                {
                    Ster(s); y.Krok(Dt, s); s.Krok(Dt);
                    Mysliwiec? cel = null; double best = 500;
                    foreach (var w in y.Wrogowie)
                        if (w.Walczy && (w.P - s.Poz).Dl < best) { best = (w.P - s.Poz).Dl; cel = w; }
                    if (cel != null)
                    {
                        ul += 800.0 / 60 * Dt;
                        while (ul >= 1)
                        {
                            ul -= 1; wystrz++;
                            var r = cel.P - s.Poz;
                            double t = r.Dl / 860;
                            var kier = (r + (cel.Vw - s.V) * t + new W3(0, 4.9 * t * t, 0)).Norm();
                            kier = (kier + new W3(los.NextDouble() - 0.5, los.NextDouble() - 0.5, los.NextDouble() - 0.5) * 0.006).Norm();
                            pociski.Add(new Pocisk { P = s.Poz, V = s.V + kier * Km.V0 });
                        }
                    }
                    for (int k = pociski.Count - 1; k >= 0; k--)
                    {
                        var p = pociski[k]; var a = p.P; p.Krok(Dt);
                        if (y.NaszPocisk(a, p.P) || p.T > 2) pociski.RemoveAt(k); else pociski[k] = p;
                    }
                }
                trafZero += y.TrafienWroga;
                Console.WriteLine($"    walka {walka + 1}: trafień w Zero {y.TrafienWroga}, w nas {y.TrafienWNas}, zestrzelone {y.Zestrzelone}");
                if (y.Zestrzelone > 0) zWynikiem++;
            }
            if (pomiar) { Console.WriteLine($"    POMIAR walki {odWalki}-{doWalki}: z zestrzeleniem {zWynikiem} z {doWalki - odWalki + 1}, trafień w Zero {trafZero}"); return; }
            S("trafienia w Zero", trafZero, 1, 100000);
            S("zestrzelone przy obronie (do 10 walk po 5 min)", y.Zestrzelone, 1, 2);
            S("celność strzelca idealnego", wystrz > 0 ? 100.0 * trafZero / wystrz : 0, 0.5, 60, "%");

            // 3. instalacje: skutki i naprawy
            Instalacje(geo);
        }
        finally { Systemy.ZiarnoWrogow = null; Systemy.WrogWymuszony = null; Systemy.WrogOdleglosc = 8000; }
    }

    /// <summary>Para Zero atakuje 4 min niebroniony samolot: wszystkie przebicia (pomiar ran, RanyTest.Pomiar).</summary>
    public static System.Collections.Generic.List<(W3 Wlot, W3 Kier, RodzajBroni R)> TrafieniaDoRan(Geometria geo, int ziarno)
    {
        Systemy.WrogWymuszony = 5; Systemy.WrogOdleglosc = 5000; Systemy.ZiarnoWrogow = ziarno;
        try
        {
            var s = new Samolot(geo, 50000); var y = new Systemy { LosoweAwarie = false };
            s.UstawWPowietrzu(new W3(0, 3000 * Jedn.Ft, 0), 90 * Jedn.Deg, 140);
            y.PoUstawieniu(s, true); y.Misja = new Misja(9000 + ziarno);
            for (int i = 0; i < 240 * 120; i++) { Ster(s); y.Krok(Dt, s); s.Krok(Dt); }
            return y.NoweTrafienia;
        }
        finally { Systemy.ZiarnoWrogow = null; Systemy.WrogWymuszony = null; Systemy.WrogOdleglosc = 8000; }
    }

    static void Instalacje(Geometria geo)
    {
        var s = new Samolot(geo, 50000);
        var y = new Systemy { LosoweAwarie = false };
        s.UstawWPowietrzu(new W3(0, 3000 * Jedn.Ft, 0), 90 * Jedn.Deg, 140);
        y.PoUstawieniu(s, true);
        y.Misja = new Misja(77);
        void Krok(double sek) { for (int i = 0; i < sek * 120; i++) { Ster(s); y.Krok(Dt, s); s.Krok(Dt); } }
        int Nr(string id) => y.Instalacja(id);

        // linka steru wysokości przerwana: drążek nic nie robi, trymer działa
        var lw = y.Instalacje[Nr("LINKA_WYS")];
        lw.Zycie = 0; lw.Miejsce = new W3(-0.85, 2.8, 12.0);
        Krok(1);
        S("przerwana linka wys. → drążek", s.SprawnoscSterWys, 0, 0);
        s.Ster.Pochylenie = 1; s.Ster.TrymWys = 0;
        for (int i = 0; i < 240; i++) { y.Krok(Dt, s); s.Krok(Dt); s.Ster.Pochylenie = 1; }
        S("ster wys. przy pełnym drążku (°, sam trymer)", Math.Abs(s.SterWys / Jedn.Deg), 0, 3);
        S("naprawa z daleka odrzucona", y.NaprawInstalacje(Nr("LINKA_WYS"), new W3(0, 2.2, 5.0), s) == null ? 1 : 0, 1, 1);
        S("naprawa na miejscu", y.NaprawInstalacje(Nr("LINKA_WYS"), new W3(-0.6, 2.2, 12.3), s) != null ? 1 : 0, 1, 1);
        Krok(0.1);
        S("po naprawie drążek działa", s.SprawnoscSterWys, 1, 1);

        // przewód paliwa prawego silnika przerwany: silnik gaśnie, paliwo cieknie; zawór OFF zatrzymuje wyciek
        var pp = y.Instalacje[Nr("PALIWO_P")];
        pp.Zycie = 0; pp.Miejsce = new W3(2.0, 4.6, 7.4);
        double pal0 = 0; foreach (var z in y.ZbiornikGal) pal0 += z;
        Krok(40);
        S("silnik P po 40 s bez przewodu", y.Dziala[1] ? 1 : 0, 0, 0);
        S("silnik L dalej pracuje", y.Dziala[0] ? 1 : 0, 1, 1);
        S("miejsce pracy w przejściu przy dźwigarze", pp.MiejscePracy() is W3 m ? m.Z : -9, 7.2, 7.9);
        S("naprawa przewodu przy włazie", y.NaprawInstalacje(Nr("PALIWO_P"), new W3(0.6, 2.4, 7.7), s) != null ? 1 : 0, 1, 1);
        // linka lotki za gondolą — nie do naprawy w locie
        var ll = y.Instalacje[Nr("LINKA_LOT")];
        ll.Zycie = 0; ll.Miejsce = new W3(-8.0, 4.9, 9.3);
        Krok(0.1);
        S("przerwana linka lotek → lotki", s.SprawnoscLotek, 0, 0);
        S("lotka za gondolą: brak miejsca pracy", ll.MiejscePracy() == null ? 1 : 0, 1, 1);
        // wiązka prądnicy → awaria prądnicy, po naprawie znika
        var wl = y.Instalacje[Nr("WIAZKA_L")];
        wl.Zycie = 0; wl.Miejsce = new W3(-1.5, 4.5, 8.4);
        Krok(0.1);
        S("przerwana wiązka L → prądnica L", y.Awarie.Contains(Awaria.PradnicaL) ? 1 : 0, 1, 1);
        y.NaprawInstalacje(Nr("WIAZKA_L"), new W3(-0.9, 2.4, 7.7), s);
        Krok(0.1);
        S("po naprawie wiązki prądnica L", y.Awarie.Contains(Awaria.PradnicaL) ? 1 : 0, 0, 0);
        S("kabel wieżyczki ogonowej przerwany → stoi", y.WiezaZasilana("TAIL") ? 1 : 0, 1, 1);
        y.Instalacje[Nr("KABEL_TAIL")].Zycie = 0;
        S("…po przerwaniu", y.WiezaZasilana("TAIL") ? 1 : 0, 0, 0);
        int w0 = y.WersjaNapraw; y.Napraw(s);
        S("F8: wszystko naprawione", y.WersjaNapraw - w0, 1, 1);
        S("F8: lotki", s.SprawnoscLotek, 1, 1);
    }
}
