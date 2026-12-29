using System.Linq;
// Testy modelu lotu bez Godota: dotnet run --project testy -- [scenariusz]
// Porównuje wyniki z liczbami z instrukcji AN 01-35ED-1 i danymi PBM-3D (tolerancje w docs/LOT_TESTOWY.md).
using System;
using System.IO;
using System.Collections.Generic;
using Mariner.Sim;
using Mariner.Audio;

static class Program
{
    static Geometria geo = null!;
    static int bledy = 0;
    const double Dt = 1.0 / 120;

    static int Main(string[] a)
    {
        string sciezka = Path.Combine(AppContext.BaseDirectory, "../../../../assets/samolot/PBM3D_geometria.json");
        if (a.Length > 1 && a[1] != "_") sciezka = a[1];
        geo = Geometria.Wczytaj(File.ReadAllText(sciezka));
        string co = a.Length > 0 ? a[0] : "wszystko";
        // na żądanie, poza „wszystko”: ile ran na przelot nad okrętem i na walkę z Zero; ile obić stojącej załogi w burzy
        if (co is "rany_pomiar" or "rany_burza") { if (co == "rany_burza") RanyTest.Burza(geo); else RanyTest.Pomiar(geo); return 0; }
        var t = new Dictionary<string, Action>
        {
            ["geometria"] = Geom, ["silnik"] = SilnikStat, ["silnik_tabela"] = SilnikTabelaTest.Uruchom, ["poziomy"] = LotPoziomy, ["vmax"] = Vmax, ["wznoszenie"] = Wznoszenie,
            ["przeciagniecie"] = Przeciagniecie, ["woda"] = Plywanie, ["start"] = StartZWody, ["wodowanie"] = Wodowanie,
            ["zlom"] = Zlom, ["plywak"] = PlywakTest, ["odsluch"] = Odsluch, ["silnik_podglad"] = SilnikPodglad.Uruchom, ["debug"] = () => Debug.Swobodny(geo), ["wydajnosc"] = Wydajnosc, ["wnetrze"] = WnetrzeTest, ["glosnosci"] = Glosnosci.Uruchom,
            ["systemy"] = () => SystemyTest.Uruchom(geo),
            ["przeglad"] = () => PrzegladFizykiTest.Uruchom(geo),   // przegląd modelu lotu 2026-12-21
            ["autopilot"] = () => AutopilotTest.Uruchom(geo, (co, ok, ile) => Spr($"{co}: {ile}", ok)),   // Sperry przy dużej prędkości, ok. 10 s
            ["autopilot_burza"] = () => AutopilotTest.Burza(geo),   // na żądanie
            ["autopilot_tabela"] = () => AutopilotTest.Tabela(geo),   // na żądanie
            ["zlom_lot_tabela"] = () => ZlomLotTest.Tabela(geo),   // na żądanie
            ["zlom_lot_ogon"] = () => ZlomLotTest.Ogon(geo),   // na żądanie
            ["zlom_lot_bot"] = () => ZlomLotTest.Bot(geo),   // na żądanie
            ["awarie"] = () => AwarieFTest.Uruchom(geo),
            ["pozar_silnika"] = () => AwarieFTest.GaszenieSilnika(geo),   // same czasy gaszenia silnika
            ["zbiorniki"] = () => ZbiornikiTest.Uruchom(geo),   // przestrzelone zbiorniki, sekundy
            ["zbiorniki_walka"] = () => ZbiornikiTest.Walka(geo),   // na żądanie: ile dziur i pożarów na walkę
            ["uderzenie"] = () => AwarieFTest.Uderzenie(geo),
            ["zimny"] = () => ZimnyTest.Uruchom(geo),
            ["wlazy"] = () => WlazyTest.Uruchom(geo),
            ["przelaczniki"] = () => PrzelacznikiTest.Uruchom(geo),
            ["ustawienia"] = UstawieniaTest.Uruchom,
            ["kliki"] = Kliki,
            ["ocean_widmo"] = OceanWidmoTest,
            ["morse"] = MorseTest.Uruchom,
            ["glosy"] = GlosyTest.Uruchom,
            ["interkom_glos"] = () => InterkomGlosTest.Uruchom(geo),
            ["komunikaty"] = () => KomunikatyTest.Uruchom(Spr),
            ["nasluch"] = () => NasluchTest.Uruchom(geo),
            ["km"] = KmTest.Uruchom,
            ["naped"] = NapedWiezyTest.Uruchom,   // rozpęd i hamowanie wieżyczek
            ["pogoda_zmiana"] = PogodaZmianaTest,
            ["pioruny"] = PiorunyTest,
            ["kotwica"] = KotwicaTest,
            ["ponton"] = PontonTest,
            ["awaryjne"] = AwaryjneTest,
            ["toniecie"] = () => ToniecieTest.Uruchom(geo, (co, ok, ile) => Spr($"{co}: {ile}", ok)),   // tonący samolot, tratwa z ludźmi, lina kotwiczna
            ["toniecie_tabela"] = () => ToniecieTest.Uruchom(geo, (co, ok, ile) => Spr($"{co}: {ile}", ok), true),   // na żądanie
            ["naprawa"] = () => NaprawaTest.Uruchom(),   // naprawa krok po kroku
            ["wrog"] = () => WrogTest.Uruchom(geo),
            ["wrog_taktyka"] = () => WrogTaktykaTest.Uruchom(geo),
            ["uzbrojenie"] = () => UzbrojenieTest.Uruchom(geo),
            ["obrona"] = () => ObronaTest.Uruchom(geo),   // działa przeciwlotnicze okrętu
            ["okret_blisko"] = () => ObronaTest.OkretBlisko(geo),   // polecenie testowe z menu: okręt przed dziobem
            ["postawa"] = () => PostawaTest.Uruchom(geo),   // załoga stojąca przy przeciążeniach
            ["rzut"] = () => RzutTest.Uruchom(geo),   // rzucanie załogą: lot, uderzenia, turlanie, wstawanie
            ["bujanie"] = () => ChodTest.Bujanie(geo),   // manewry i turbulencja wobec idącego
            ["chod"] = () => ChodTest.Uruchom(geo),   // chód gracza: rozpęd, omijanie narożników, kołysanie
            ["drazek"] = () => DrazekTest.Uruchom((co, ok) => Spr(co, ok)),   // drążek myszą
            ["czucie"] = () => CzucieTest.Uruchom(geo, (co, ok, ile) => Spr($"{co}: {ile}", ok)),   // ciężar sterów i ruch głowy pilota
            ["przebieg"] = () => PrzebiegTest.Uruchom(geo),   // na żądanie: rozruch, rozbieg i wznoszenie w liczbach
            ["odczucie"] = () => OdczucieTest.Uruchom(geo, (co, ok, ile) => Spr($"{co}: {ile}", ok)),   // rozruch, uderzenia dna, szyba, podrzuty
            ["rany"] = () => RanyTest.Uruchom(geo),   // rany, krwawienie, omdlenia, pierwsza pomoc
            ["atole"] = () => AtoleTest.Uruchom(geo),   // atole Marshalla: laguna bazy, fale, rafa
            ["baza"] = () => BazaTest.Uruchom(geo),   // baza na lądzie: podłogi, ściany, droga do motorówki, odprawa
            ["woda_ruch"] = () => WodaRuchTest.Uruchom(geo, (co, ok, ile) => Spr($"{co}: {ile}", ok)),   // dryf, kotwica na starcie, uderzenia przy wodowaniu
            ["woda_ruch_tabela"] = () => WodaRuchTest.Tabela(geo),   // na żądanie
            ["szyba_chmura"] = () => SzybaChmuraTest.Uruchom(geo, (co, ok, ile) => Spr($"{co}: {ile}", ok)),   // krople na szybach w chmurze
            ["limity"] = () => LimitySilnikaTest.Uruchom(geo, (co, ok, ile) => Spr($"{co}: {ile}", ok)),   // czas mocy startowej, zimny olej, sprężarka
            ["burza"] = () => BurzaTest.Uruchom(geo, (co, ok, ile) => Spr($"{co}: {ile}", ok)),   // podmuchy osobno na każde skrzydło
            ["burza_tabela"] = () => BurzaTest.Tabela(geo),   // na żądanie
            ["start_kadlub"] = () => StartKadlubTest.Uruchom(geo),   // pękanie dna przy rozbiegu (warunki jak w grze)
            ["poza_samolotem"] = () => PozaSamolotemTest.Uruchom(geo),   // wyjście na skrzydło, pływanie, łowienie
            ["rozkazy"] = () => { BotyTest.Rozkazy(); BotyTest.Pytania(geo); },   // kartka pytań i rozkazów pod Tab, kilkanaście sekund
            ["kuchnia"] = () => KuchniaTest.Uruchom(geo),   // palniki, kawa i gulasz, skutki, sekundy
            ["emocje"] = () => EmocjeTest.Uruchom(geo),   // strach i morale załogi, kilka sekund
            ["boty"] = () => BotyTest.Uruchom(geo),   // boty na wolnych stanowiskach
            ["bot_pilot"] = () => BotPilotTest.Uruchom(geo, (co, ok, ile) => Spr($"{co}: {ile}", ok)),   // 2. pilot-bot prowadzi, gdy pilot wstanie
            ["bot_pilot_ziarna"] = () => BotPilotTest.Ziarna(geo),   // na żądanie: krążenie na wielu ziarnach
            ["bot_bombardier"] = () => BotBombardierTest.Uruchom(geo, (co, ok, ile) => Spr($"{co}: {ile}", ok)),   // bot w dziobie i atak 2. pilota-bota
            ["bot_bombardier_tabela"] = () => BotBombardierTest.Tabela(geo),   // na żądanie: celność bomb i torped
            ["boty_celnosc"] = () => BotyCelnoscTest.Uruchom(geo),   // celność botów strzelców przeciw A6M
            ["misja_cala"] = () => MisjaCalaTest.Uruchom(geo),   // cała misja: rozruch, sektor, meldunek, atak, powrót, kotwica
            ["misja_powrot"] = () => MisjaCalaTest.BezMeldunku(geo),   // powrót bez kontaktu albo meldunku kończy lot
            ["prowadzenie"] = () => ProwadzenieTest.Uruchom(geo),   // podpowiedzi misji: sektor, namiar, torpeda
            ["nawigator"] = () => NawigatorTest.Uruchom(geo, Spr),   // wiatr dnia i kartka, kurs z wiatrem, namiary, pozycja z radaru, kurs dla bota
            ["depesze_md"] = () =>   // docs/DEPESZE.md
            {
                Console.WriteLine("| Nr | Grupa | Depesza (klucz automatyczny) | Znaczenie | Wystarczy nadać | Odpowiedzi bazy |");
                Console.WriteLine("|---|---|---|---|---|---|");
                int nr = 1;
                foreach (var d in Mariner.Sim.RadioDepesze.Lista)
                    Console.WriteLine($"| {nr++} | {d.Rodzaj} | `{d.Pelna}` | {d.Opis} | `{string.Join(" ", d.Klucze)}` | {string.Join(" · ", System.Array.ConvertAll(d.Odpowiedzi, i => Mariner.Sim.RadioDepesze.Odpowiedzi[i]))} |");
            },
            ["omowienie"] = () => OmowienieTest.Uruchom(geo),
            ["kabina_md"] = () =>   // tabela elementów do docs/KOKPIT_GRA.md
            {
                Console.WriteLine("| Id | Element | Stany / zakres | Domyślnie |");
                Console.WriteLine("|---|---|---|---|");
                foreach (var d in Mariner.Sim.Kabina.Def)
                {
                    string st = d.Rodzaj == Mariner.Sim.RodzajEl.Ciagly ? $"{d.Opis!(d.Min)} … {d.Opis!(d.Max)}" : string.Join(" / ", d.Stany);
                    string dom = d.Rodzaj == Mariner.Sim.RodzajEl.Ciagly ? d.Opis!(d.Domyslna) : d.Stany.Length > 0 ? d.Stany[(int)d.Domyslna] : "";
                    Console.WriteLine($"| `{d.Id}` | {d.Nazwa}{(d.Oslona != "" ? $" (pod osłoną `{d.Oslona}`)" : "")}{(d.Nieaktywny ? " — *nieaktywny*" : "")} | {st} | {dom} |");
                }
            },
        };
        // CI dzieli całość na dwa równoległe zadania: „walka” (długie symulacje strzelania) i „reszta” (wszystko poza nimi)
        var walka = new HashSet<string> { "wrog", "wrog_taktyka", "uzbrojenie", "obrona", "okret_blisko", "boty", "boty_celnosc", "bot_bombardier" };
        bool Calosc(string k) => co == "wszystko" || co == "walka" && walka.Contains(k) || co == "reszta" && !walka.Contains(k);
        foreach (var kv in t)
            if ((Calosc(kv.Key) && kv.Key != "odsluch" && kv.Key != "silnik_podglad" && kv.Key != "przebieg" && kv.Key != "bot_pilot_ziarna" && kv.Key != "bot_bombardier_tabela" && kv.Key != "woda_ruch_tabela" && kv.Key != "burza_tabela" && kv.Key != "toniecie_tabela" && kv.Key != "zbiorniki_walka" && !kv.Key.StartsWith("zlom_lot_") && !kv.Key.StartsWith("autopilot_")) || co == kv.Key) { Console.WriteLine($"=== {kv.Key} ==="); kv.Value(); }
        bledy += ZbiornikiTest.Bledy + SystemyTest.Bledy + AwarieFTest.Bledy + UstawieniaTest.Bledy;
        bledy += PrzegladFizykiTest.Bledy + EmocjeTest.Bledy + KuchniaTest.Bledy;
        bledy += OmowienieTest.Bledy + ZimnyTest.Bledy + MorseTest.Bledy + NasluchTest.Bledy + KmTest.Bledy + NapedWiezyTest.Bledy + WrogTest.Bledy + UzbrojenieTest.Bledy + StartKadlubTest.Bledy + PostawaTest.Bledy + RzutTest.Bledy + GlosyTest.Bledy + InterkomGlosTest.Bledy + PrzelacznikiTest.Bledy + BotyTest.Bledy + AtoleTest.Bledy + MisjaCalaTest.Bledy + RanyTest.Bledy + WlazyTest.Bledy + PozaSamolotemTest.Bledy + ProwadzenieTest.Bledy + ObronaTest.Bledy + NaprawaTest.Bledy + BazaTest.Bledy;
        Console.WriteLine(bledy == 0 ? "WYNIK: OK" : $"WYNIK: {bledy} niezgodności");
        return bledy == 0 ? 0 : 1;
    }

    public static void Sprawdz(string co, double v, double min, double max, string jedn = "")
    {
        bool ok = v >= min && v <= max;
        if (!ok) bledy++;
        Console.WriteLine($"  [{(ok ? "OK" : "!!")}] {co}: {v:F2} {jedn} (oczekiwane {min}…{max})");
    }

    /// <summary>Dźwięki elementów kabiny: krótkie, bez NaN, znormalizowane, ciche na końcu (bez stuku przy ucięciu).</summary>
    static void Kliki()
    {
        for (int k = 0; k < Synteza.IleKlikow; k++)
        {
            var s = Synteza.Klikniecie((Synteza.Klik)k);
            double m = 0; bool ok = true;
            foreach (var v in s) { if (float.IsNaN(v) || float.IsInfinity(v)) ok = false; m = Math.Max(m, Math.Abs(v)); }
            string n = ((Synteza.Klik)k).ToString();
            Sprawdz($"{n}: długość", s.Length * 1000.0 / Synteza.Fs, 20, 150, "ms");
            Sprawdz($"{n}: szczyt", ok ? m : -1, 0.85, 0.95);
            Sprawdz($"{n}: koniec", Math.Abs(s[^1]), 0, 0.01);
        }
        string plik = Environment.GetCommandLineArgs().Length > 3 ? Environment.GetCommandLineArgs()[3] : "";
        if (plik != "")
        {   // odsłuch: wszystkie po kolei co 0,4 s
            var wy = new float[Synteza.IleKlikow * Synteza.Fs * 2 / 5];
            for (int k = 0; k < Synteza.IleKlikow; k++) { var s = Synteza.Klikniecie((Synteza.Klik)k); Array.Copy(s, 0, wy, k * Synteza.Fs * 2 / 5, s.Length); }
            File.WriteAllBytes(plik, Synteza.Wav(wy));
        }
    }

    static Samolot Nowy(double lb = 50000) { var s = new Samolot(geo, lb); s.Wiatr.Turbulencja = 0; s.Wiatr.PredkoscKt = 0; return s; }

    static void WnetrzeTest()
    {
        var w = new Wnetrze(geo.Wnetrze);
        if (!w.Jest) { Console.WriteLine("  model bez wnętrza — pomijam"); return; }
        Sprawdz("pokład lotniczy pod nogami (s 4,6)", w.Podloga(0, 4.6, 2.3) ?? -1, 2.24, 2.26, "m");
        Sprawdz("podest pilotów (s 3,5)", w.Podloga(0, 3.5, 2.3) ?? -1, 2.54, 2.56, "m");
        Sprawdz("schodki 53 w połowie (x −0,515)", w.Podloga(-0.515, 6.4, 1.6) ?? -1, 1.45, 1.55, "m");
        Sprawdz("dawny otwór przed mechanikiem jest podłogą", w.Podloga(0.45, 6.0, 2.25) ?? -1, 2.24, 2.26, "m");
        Sprawdz("gródź 24 w osi zamknięta (1 = przejście)", w.Przejscie(0, 11.9, 12.2, 1.05) ? 1 : 0, 0, 0);
        Sprawdz("gródź 24 przez drzwi na lewo od osi", w.Przejscie(-0.25, 11.9, 12.2, 1.05) ? 1 : 0, 1, 1);
        (double x, double h, double s) Idz((double x, double h, double s) p, double dx, double ds, int n)
        { for (int i = 0; i < n; i++) p = w.Ruch(p.x, p.h, p.s, dx, ds); return p; }
        {   // 2026-12-21: pilot nie mógł wyjść — między pulpitem trymerów a stołem radaru przechodzi się bokiem
            var wp = Idz((-0.5, 2.55, 3.4), 0, 0.02, 17);     // od fotela pilota do tyłu, s ok. 3,75
            wp = Idz(wp, 0.02, 0, 25);                         // w prawo na oś kadłuba
            wp = Idz(wp, 0, 0.02, 60);                         // do tyłu na pokład lotniczy
            Console.WriteLine($"    fotel pilota → pokład lotniczy: x {wp.x:F2} h {wp.h:F2} s {wp.s:F2}");
            Sprawdz("pilot wychodzi z fotela na pokład lotniczy, stacja", wp.s, 4.5, 6, "m");
            var dp = Idz((0.5, 2.55, 3.4), 0, 0.02, 17);
            dp = Idz(dp, -0.02, 0, 25);
            dp = Idz(dp, 0, 0.02, 60);
            Sprawdz("drugi pilot wychodzi z fotela na pokład lotniczy, stacja", dp.s, 4.5, 6, "m");
        }
        {   // pompy ręczne pod tablicą mechanika (POMPY.glb): dojście z kuchni obok schodków, dźwignie w zasięgu ręki
            var pp = Idz((-0.4, 0.75, 6.0), 0, 0.02, 32);
            pp = Idz(pp, 0.02, 0, 60);
            double oczy = w.Oczy(pp.x, pp.s, pp.h, 1.62) + pp.h;
            double Do(double x, double h, double z) => Math.Sqrt((x - pp.x) * (x - pp.x) + (h - oczy) * (h - oczy) + (z - pp.s) * (z - pp.s));
            Console.WriteLine($"    przy pompach: x {pp.x:F2} h {pp.h:F2} s {pp.s:F2}, oczy {oczy:F2}");
            Sprawdz("dojście do pomp ręcznych, x", pp.x, 0.35, 0.6, "m");
            Sprawdz("zawór pompy zęzowej w zasięgu ręki", Do(0.44, 1.595, 6.85), 0.2, 1.3, "m");
            Sprawdz("dźwignia pompy paliwa w zasięgu ręki", Do(0.70, 1.6, 6.66), 0.2, 1.3, "m");
        }
        var a = Idz((0, 1.05, 9.0), 0, 0.02, 125);       // między łóżkami i obok zbiornika do s 11,5
        a = Idz(a, -0.02, 0, 13);                         // do drzwi 24 (x −0,25)
        a = Idz(a, 0, 0.02, 75);                          // przez gródź 24 do s 13
        a = Idz(a, 0.02, 0, 13);                          // na oś (drzwi 33 są w osi)
        a = Idz(a, 0, 0.02, 500);
        Sprawdz("pokład główny → drzwi 24 i 33 → tunel ogonowy, stacja", a.s, 19, 24, "m");
        {   // z kuchni przez drzwi w dźwigarze (x −0,4) na pokład główny i dalej w osi do s 11,5
            var kd = Idz((-0.4, 0.75, 6.5), 0, 0.02, 60);
            Console.WriteLine($"    kuchnia → dźwigar: x {kd.x:F2} h {kd.h:F2} s {kd.s:F2}");
            kd = Idz(kd, 0.02, 0, 20);
            kd = Idz(kd, 0, 0.02, 200);
            Console.WriteLine($"    → w osi: x {kd.x:F2} h {kd.h:F2} s {kd.s:F2}");
            Sprawdz("kuchnia → dźwigar → FS/RS → gródź 24, stacja", kd.s, 11.5, 12.03, "m");
            Sprawdz("w drzwiach dźwigara oczy nad pokładem głównym (nadproże 1,10)", w.Oczy(-0.4, 7.1, 1.05, 1.62), 0.6, 1.0, "m");
        }
        // 2026-12-14: dojście do strzelców burtowych (fotel waist_L/P: x ±0,57, s 14,48; F działa do 0,9 m)
        foreach (int strona in new[] { -1, 1 })
        {
            var bw = Idz((0, 1.05, 9.0), 0, 0.02, 125);
            bw = Idz(bw, -0.02, 0, 13);
            bw = Idz(bw, 0, 0.02, 60);                      // przez gródź 24 do s ~12,7
            for (int kk = 0; kk < 120; kk++)                 // prosto do stanowiska
            {
                double dx = strona * 0.566 - bw.x, ds = 14.48 - bw.s, l = Math.Sqrt(dx * dx + ds * ds);
                if (l < 0.02) break;
                bw = w.Ruch(bw.x, bw.h, bw.s, 0.02 * dx / l, 0.02 * ds / l);
            }
            double odl = Math.Sqrt(Math.Pow(bw.x - strona * 0.566, 2) + Math.Pow(bw.s - 14.48, 2));
            Console.WriteLine($"    burta {(strona < 0 ? "L" : "P")}: koniec x {bw.x:F2} h {bw.h:F2} s {bw.s:F2}");
            Sprawdz($"dojście do km burtowego {(strona < 0 ? "L" : "P")} (odległość od stanowiska)", odl, 0, 0.6, "m");
        }
        var b = Idz((0, 1.05, 9.0), 0, 0.02, 300);
        Sprawdz("w osi zatrzymuje gródź 24, stacja", b.s, 11, 12.03, "m");
        // 2026-12-26: schodki 53 z lewego przejścia, drzwi za stołem nawigatora (dawniej klapa w podłodze przed mechanikiem)
        var c = Idz((-0.4, 0.75, 5.4), 0, 0.02, 25);      // z kuchni przez drzwi 11 do przejścia
        c = Idz(c, -0.02, 0, 40);                         // do lewej burty
        c = Idz(c, 0, 0.02, (int)Math.Round((6.4 - c.s) / 0.02));
        Sprawdz("z kuchni lewą stroną pod schodki, wysokość", c.h, 0.74, 1.0, "m");
        var gora = Idz(c, 0.01, 0, 100);
        Console.WriteLine($"    schodki: od x {c.x:F2} s {c.s:F2} na x {gora.x:F2} h {gora.h:F2} s {gora.s:F2}");
        Sprawdz("schodki na pokład lotniczy, wysokość", gora.h, 2.24, 2.26, "m");
        Sprawdz("schodki na pokład lotniczy, przez drzwi (x)", gora.x, -0.2, 0.3, "m");
        var dol = Idz((0.0, 2.25, 6.4), -0.01, 0, 120);
        Sprawdz("z pokładu lotniczego schodkami w dół (wysokość)", dol.h, 0.74, 0.76, "m");
        var rufa = Idz(Idz(Idz(dol, 0, 0.02, 15), 0.02, 0, 27), 0, 0.02, 60);
        Sprawdz("spod schodków przez drzwi dźwigara na pokład główny, stacja", rufa.s, 7.2, 8.02, "m");
        foreach (double ss in new[] { 6.2, 6.4, 6.6 })
        {   // idąc prosto w drzwi, do 20 cm obok środka
            var p = (x: 0.05, h: 2.25, s: ss);
            for (int i = 0; i < 160; i++) { p = w.Ruch(p.x, p.h, p.s, -0.01, w.KuDrzwiomPokladu(p.x, p.h, p.s, -0.01)); }
            Sprawdz($"z pokładu prosto w drzwi od s {ss:F1}: na dole", p.h, 0.74, 0.76, "m");
        }
        bool zamk = true;
        w.DrzwiZamkniete = () => zamk;
        var g1 = Idz((0.0, 2.25, 6.4), -0.01, 0, 120);
        Sprawdz("drzwi zamknięte: z pokładu się nie schodzi (x)", g1.x, -0.1, 0, "m");
        var g2 = Idz(c, 0.01, 0, 100);
        Console.WriteLine($"    pod zamkniętymi drzwiami: x {g2.x:F2} h {g2.h:F2}, oczy {g2.h + w.Oczy(g2.x, g2.s, g2.h, 1.62):F2}");
        Sprawdz("drzwi zamknięte: ze schodków się nie wchodzi (wysokość)", g2.h, 1.4, 2.1, "m");
        Sprawdz("drzwi zamknięte: ze schodków sięga się klamki", Math.Sqrt(Math.Pow(g2.x + 0.25, 2) + Math.Pow(g2.h + w.Oczy(g2.x, g2.s, g2.h, 1.62) - 3.10, 2) + Math.Pow(g2.s - 6.59, 2)), 0.1, 1.2, "m");
        var pod = Idz((-0.4, 0.75, 6.9), 0, 0.02, 40);
        Sprawdz("zamknięte drzwi nie przeszkadzają w przejściu pod pokładem, stacja", pod.s, 7.2, 8.02, "m");
        zamk = false;
        Sprawdz("drzwi otwarte: dalej na pokład lotniczy (wysokość)", Idz(g2, 0.01, 0, 60).h, 2.24, 2.26, "m");
        w.DrzwiZamkniete = null;
        // ścianka i róg nad przejściem: nikt nie spada z pokładu lotniczego
        int spadl = 0;
        for (int ix = 0; ix < 9; ix++) for (int iss = 0; iss < 12; iss++) for (int kk = 0; kk < 16; kk++)
        {
            var p = (x: -0.45 + 0.1 * ix, h: 2.25, s: 5.6 + 0.12 * iss);
            if (w.Podloga(p.x, p.s, 2.25) != 2.25 || w.Kolizja(p.x, p.s, 2.25)) continue;
            double kat = kk * Math.PI / 8;
            for (int i = 0; i < 80; i++) { var q = w.Ruch(p.x, p.h, p.s, 0.012 * Math.Cos(kat), 0.012 * Math.Sin(kat)); if (q.h < p.h - (w.NaSchodkach(p.x, p.s, 0.02) ? Wnetrze.Zeskok : 0.15)) { spadl++; break; } p = q; }
        }
        Sprawdz("z pokładu lotniczego nie spada się obok schodków (prób)", spadl, 0, 0);
        // 2026-12-21: przez podłogę siadało się z kuchni na pięć stanowisk pokładu lotniczego; drzwi wymagały trafienia ±14 cm
        foreach (var k0 in new[] { "pilot", "copilot", "engineer", "radio", "navigator", "radar" })
        {
            var f0 = geo.Siedziska[k0];
            Sprawdz($"{k0}: z kuchni pod pokładem nie da się usiąść", w.FotelDostepny(0.75, f0[0], f0[1] + 0.78, f0[2]) ? 1 : 0, 0, 0);
            Sprawdz($"{k0}: z własnego pokładu się da", w.FotelDostepny(k0.EndsWith("pilot") ? 2.55 : 2.25, f0[0], f0[1] + 0.78, f0[2]) ? 1 : 0, 1, 1);
        }
        Sprawdz("wieżyczka grzbietowa: siada się z pokładu głównego", w.FotelDostepny(1.05, 0, 3.86 + 0.78, 14.41) ? 1 : 0, 1, 1);
        var dz = (x: 0.0, h: 1.05, s: 11.5);               // 25 cm obok środka drzwi 24
        for (int i = 0; i < 120; i++) dz = w.Ruch(dz.x, dz.h, dz.s, w.KuDrzwiom(dz.x, dz.h, dz.s, 0.012), 0.012);
        Sprawdz("idąc prosto 25 cm obok środka drzwi 24 przechodzi się, stacja", dz.s, 12.2, 13.5, "m");
        Sprawdz("schodki 53: nachylenie", w.Nachylenie(-0.5, 6.4, w.Podloga(-0.5, 6.4, 1.6) ?? 0, out bool wPoprzek), 2.8, 3.2);
        Sprawdz("schodki 53 idą w poprzek kadłuba", wPoprzek ? 1 : 0, 1, 1);
        // kanał pod sufitem nad stanowiskiem mechanika (x −0,68…0,23, s 6,07–7,05) wisi 1,53 m nad pokładem lotniczym
        var g7 = Idz((0.0, 2.25, 5.6), 0, 0.01, 90);
        Sprawdz("pod kanałem nad mechanikiem da się przejść, stacja", g7.s, 6.4, 7.1, "m");
        Sprawdz("pod kanałem nad mechanikiem: oczy schylonego", w.Oczy(0.0, 6.5, 2.25, 1.62), 1.3, 1.45, "m");
        Sprawdz("przed kanałem (s 5,75): wyprostowany", w.Oczy(0.0, 5.75, 2.25, 1.62), 1.62, 1.62, "m");
        var d = Idz((-0.4, 0.75, 6.5), 0, -0.02, 60);      // przez drzwi 11 (po lewej) do s 5,3
        var d1 = Idz(d, 0, -0.02, 150);                    // dalej po lewej: drzwi 5 są w osi → zatrzymuje gródź
        Sprawdz("kuchnia: drzwi 11 po lewej tak, gródź 5 poza osią nie, stacja", d1.s, 2.86, 3.2, "m");
        d = Idz(d, 0, -0.02, 30);                          // minąć kuchenkę (x 0,02–0,56, s 5,14–5,62)
        d = Idz(d, 0.02, 0, 20);                           // na oś
        d = Idz(d, 0, -0.02, 200);
        Sprawdz("kuchnia → drzwi 5 w osi → dno dziobu, stacja", d.s, 0.9, 2.6, "m");
        Sprawdz("kuchnia pod pokładem lotniczym: oczy nad podłogą", w.Oczy(-0.4, 5.3, 0.75, 1.62), 1.2, 1.45, "m");
        Sprawdz("pokład główny: oczy nad podłogą", w.Oczy(0, 9.0, 1.05, 1.62), 1.62, 1.62, "m");
        // 2026-12-14 audyt skali: postać 1,75 m szła przez drzwi 1,35–1,40 m wyprostowana (kamera przez nadproże)
        Sprawdz("drzwi grodzi 24 (1,40 m): oczy w progu", w.Oczy(-0.25, 12.03, 1.05, 1.62), 1.2, 1.32, "m");
        Sprawdz("drzwi grodzi 33 (1,45 m, wysoki próg): oczy w progu", w.Oczy(0, 16.16, 1.93, 1.62), 1.25, 1.35, "m");
        // 2026-12-29: stopień i próg po 0,44 m, dalej prosty pomost do wieżyczki ogonowej, w obie strony
        var tun = (x: 0.15, h: 1.05, s: 14.9);
        for (int i = 0; i < 750; i++) tun = w.Ruch(tun.x, tun.h, tun.s, w.KuDrzwiom(tun.x, tun.h, tun.s, 0.012), 0.012);
        Sprawdz("przez stopień i drzwi 33 do końca pomostu, stacja", tun.s, 22.5, 22.96, "m");
        Sprawdz("koniec pomostu: wysokość stóp", tun.h, 3.94, 4.08, "m");
        for (int i = 0; i < 750; i++) tun = w.Ruch(tun.x, tun.h, tun.s, w.KuDrzwiom(tun.x, tun.h, tun.s, -0.012), -0.012);
        Sprawdz("z wieżyczki ogonowej z powrotem na pokład główny, wysokość", tun.h, 1.05, 1.05, "m");
        var bok = Idz((0.8, 1.05, 15.85), -0.01, 0, 100);
        Sprawdz("z boku nie wchodzi się w skrzynkę stopnia, x", bok.x, 0.45, 0.8, "m");
        Sprawdz("drzwi FS (1,80 m): bez schylania", w.Oczy(0, 8.015, 1.05, 1.62), 1.62, 1.62, "m");
        Sprawdz("0,7 m przed drzwiami 24: wyprostowany", w.Oczy(-0.25, 11.3, 1.05, 1.62), 1.62, 1.62, "m");
        // 2026-12-13: stojący na podeście pilotów miał oczy nad dachem kabiny (widok z zewnątrz oszklenia)
        double dachMin = 9;
        foreach (var (x0, s0) in new[] { (-0.75, 4.0), (0.6, 4.1), (0.0, 3.5), (-0.5, 3.0) })
        {
            double hp = w.Podloga(x0, s0, 2.55) ?? 2.55, oy = hp + w.Oczy(x0, s0, hp, 1.62);
            dachMin = Math.Min(dachMin, w.PolSzer(s0, oy + Wnetrze.Glowa) - Math.Abs(x0));
        }
        Sprawdz("podest pilotów: głowa pod oszkleniem (zapas z boku)", dachMin, 0.0, 2, "m");
        var f = Idz((-0.5, 2.25, 4.6), 0, -0.01, 250);     // fotele bez przeszkód (2026-12-09): przez fotel pilota aż do grodzi nad podestem
        Sprawdz("fotel pilota nie zatrzymuje, grodź nad podestem tak, stacja", f.s, 2.6, 2.9, "m");
        var k = Idz((0, 1.05, 8.5), 0.02, 0, 60);
        Sprawdz("łóżko zatrzymuje w poprzek przejścia, |x|", Math.Abs(k.x), 0.15, 0.4, "m");
        Sprawdz("stanowisk do siadania w modelu", geo.Siedziska.Count, 12, 20);
        var e = Idz((0, 1.05, 13.0), 0.02, 0, 100);
        Sprawdz("burta na pokładzie głównym, |x|", Math.Abs(e.x), 0.8, 1.15, "m");
        // 2026-12-14: przesuwanie głowy klawiaturą numeryczną (8/2/4/6) — nie przez burtę, oszklenie ani strop
        foreach (var (n, st) in geo.Stanowiska.Concat(geo.Siedziska.Where(p => !p.Key.StartsWith("waist") && p.Key is not ("pilot" or "copilot"))
                     .Select(p => new KeyValuePair<string, double[]>(p.Key, new[] { p.Value[0], p.Value[1] + 0.78, p.Value[2] }))))
        {
            if (st.Length < 3) continue;
            double R(double dx, double dy) => w.PrzesunGlowe(st[0], st[1], st[2], dx, dy, 0, null);
            Console.WriteLine($"  głowa {n}: lewo {R(-0.3, 0) * 0.3:F2} prawo {R(0.3, 0) * 0.3:F2} góra {R(0, 0.15) * 0.15:F2} dół {R(0, -0.35) * 0.35:F2} m");
        }
        var pl = geo.Stanowiska["pilot"];
        Sprawdz("głowa pilota w lewo (do szyby), ile", w.PrzesunGlowe(pl[0], pl[1], pl[2], -0.3, 0, 0, null) * 0.3, 0.03, 0.2, "m");
        Sprawdz("głowa pilota w prawo (do środka) cała", w.PrzesunGlowe(pl[0], pl[1], pl[2], 0.3, 0, 0, null), 1, 1);
        Sprawdz("głowa pilota w dół cała", w.PrzesunGlowe(pl[0], pl[1], pl[2], 0, -0.35, 0, null), 1, 1);
        Sprawdz("stojąc przy burcie pokładu głównego: w bok do burty, ile", w.PrzesunGlowe(-0.9, 1.05 + 1.62, 13.0, -0.3, 0, 0, 1.05) * 0.3, 0, 0.15, "m");
        double ok = 0.75 + w.Oczy(-0.4, 5.3, 0.75, 1.62);
        Sprawdz("kuchnia pod pokładem lotniczym: głowa w górę nie przez strop", w.PrzesunGlowe(-0.4, ok, 5.3, 0, 0.15, 0, 0.75), 0, 0.01);
    }

    static void Geom()
    {
        var s = Nowy();
        Console.WriteLine($"  pole skrzydła {s.Sc:F1} m² (PBM: 130,8), MAC {s.Mac:F2} m, rozpiętość {s.SpanS:F2} m, środek masy {s.SrodekMasyModelu}");
        Sprawdz("pole skrzydła", s.Sc, 120, 140, "m²");
    }

    static void SilnikStat()
    {
        var sl = new Silnik();
        Atmosfera.Stan(0, out double rho, out double p, out double t);
        sl.UstawObroty(700);
        for (int i = 0; i < 120 * 20; i++) sl.Krok(Dt, 1.0, 1.0, rho, p, t, 0);
        Console.WriteLine($"  statycznie pełna moc: {sl.ObrotySilnika:F0} obr/min, MP {sl.Mp:F1}, moc {sl.MocW / Jedn.Hp:F0} KM, ciąg {sl.CiagN / 1000:F1} kN, β {sl.Beta:F1}°");
        Sprawdz("ciąg statyczny jednego silnika", sl.CiagN / 1000, 26, 40, "kN");
        Sprawdz("obroty statyczne", sl.ObrotySilnika, 2500, 2850);
        for (int i = 0; i < 120 * 20; i++) sl.Krok(Dt, 0.0, 1.0, rho, p, t, 0);
        Console.WriteLine($"  bieg jałowy: {sl.ObrotySilnika:F0} obr/min, MP {sl.Mp:F1}, ciąg {sl.CiagN / 1000:F2} kN");
        Sprawdz("obroty jałowe (instrukcja: 400–500)", sl.ObrotySilnika, 400, 550);
        for (int i = 0; i < 120 * 20; i++) sl.Krok(Dt, 0.7, (2600 - 1200) / 1600.0, rho, p, t, 140 * Jedn.Kt);
        Console.WriteLine($"  140 kt, 70%: {sl.ObrotySilnika:F0} obr/min, MP {sl.Mp:F1}, moc {sl.MocW / Jedn.Hp:F0} KM, ciąg {sl.CiagN / 1000:F1} kN, β {sl.Beta:F1}°, sprawność {sl.CiagN * 140 * Jedn.Kt / sl.MocW:F2}");
        Sprawdz("sprawność śmigła w przelocie", sl.CiagN * 140 * Jedn.Kt / sl.MocW, 0.72, 0.9);
    }

    static double iPoch = 0;
    /// <summary>Trzymanie pochylenia (pętla wewnętrzna) + skrzydła poziomo + kula na środku.</summary>
    static void Trzymaj(Samolot s, double celPochDeg)
    {
        s.Q.Katy(out _, out double poch, out double prze);
        double e = celPochDeg - poch / Jedn.Deg;
        iPoch = Math.Clamp(iPoch + e * Dt, -40, 40);
        s.Ster.Pochylenie = Math.Clamp(0.15 * e + 0.08 * iPoch - 2.0 * s.Om.X, -1, 1);
        s.Ster.Przechylenie = Math.Clamp(-1.5 * prze + 0.8 * s.Om.Z, -1, 1);
        s.Ster.Kierunek = Math.Clamp(3 * s.Beta, -1, 1);
    }

    /// <summary>Prosty autopilot: wysokość (drążek), prędkość (przepustnica) albo stała moc.</summary>
    static void Leć(Samolot s, double sek, double? celKt, double? przep, double celVy = 0, Action<double>? co = null)
    {
        double iErr = 0, iV = 0;
        for (int i = 0; i < sek * 120; i++)
        {
            double eVy = celVy - s.Vy;
            iErr = Math.Clamp(iErr + eVy * Dt, -30, 30);
            Trzymaj(s, Math.Clamp(1.0 * eVy + 0.3 * iErr, -10, 15));
            if (celKt.HasValue)
            {
                double eV = celKt.Value - s.IasKt;
                iV = Math.Clamp(iV + eV * Dt, -50, 50);
                double th = Math.Clamp(0.5 + 0.05 * eV + 0.01 * iV, 0, 1);
                s.Ster.Przepustnica[0] = s.Ster.Przepustnica[1] = th;
            }
            else if (przep.HasValue) s.Ster.Przepustnica[0] = s.Ster.Przepustnica[1] = przep.Value;
            s.Krok(Dt);
            co?.Invoke(i * Dt);
        }
    }

    static void LotPoziomy()
    {
        var s = Nowy();
        s.UstawWPowietrzu(new W3(0, 1000 * Jedn.Ft, 0), 0, 140);
        s.Ster.Obroty[0] = s.Ster.Obroty[1] = (2100 - 1200) / 1600.0;
        Leć(s, 90, 140, null);
        s.Q.Katy(out _, out double poch, out _);
        Console.WriteLine($"  140 kt @1000 ft: pochylenie {poch / Jedn.Deg:F1}°, α {s.Alfa / Jedn.Deg:F1}°, ster wys. {s.SterWys / Jedn.Deg:F1}°, przepustnica {s.Ster.Przepustnica[0]:F2}, MP {s.Silniki[0].Mp:F1}, moc {s.Silniki[0].MocW / Jedn.Hp:F0} KM, Nz {s.Nz:F2}, ugięcie {s.Ugiecie[1]:F2} m");
        Sprawdz("ugięcie końcówki w locie poziomym 50 klb", s.Ugiecie[1], 0.38, 0.52, "m");
        Console.WriteLine("  linia ugięcia (prawe, m): " + string.Join(" ", Array.ConvertAll(s.Profil[1], v => v.ToString("F2"))));
        bool rosnie = true; for (int j = 1; j < Samolot.Wezly; j++) rosnie &= s.Profil[1][j] >= s.Profil[1][j - 1] - 1e-4;
        Sprawdz("linia ugięcia rośnie od nasady do końcówki", rosnie ? 1 : 0, 1, 1);
        Sprawdz("ugięcie przy silniku (węzeł 2) / końcówka", s.Profil[1][2] / s.Profil[1][^1], 0.0, 0.15);
        Sprawdz("ugięcie w połowie rozpiętości / końcówka", s.Profil[1][6] / s.Profil[1][^1], 0.2, 0.6);
        Sprawdz("kąt pochylenia w przelocie", poch / Jedn.Deg, -2, 5, "°");
        Sprawdz("wychylenie steru wysokości w przelocie", s.SterWys / Jedn.Deg, -6, 6, "°");
    }

    static void Vmax()
    {
        var s = Nowy();
        s.UstawWPowietrzu(new W3(0, 1500 * Jedn.Ft, 0), 0, 160);
        s.Ster.Obroty[0] = s.Ster.Obroty[1] = (2600 - 1200) / 1600.0;
        Leć(s, 240, null, 0.83);
        Console.WriteLine($"  moc nominalna (MP {s.Silniki[0].Mp:F1}, {s.Silniki[0].ObrotySilnika:F0} obr/min, {s.Silniki[0].MocW / Jedn.Hp:F0} KM): {s.IasKt:F0} kt IAS / {s.TasKt:F0} kt TAS");
        Sprawdz("prędkość maksymalna (PBM-3D ok. 175–180 kt)", s.TasKt, 170, 185, "kt");
        s = Nowy();   // moc bojowa w HIGH przy wysokości krytycznej; źródło wtórne PBM-3D: 183 kt na 16 100 ft
        s.UstawWPowietrzu(new W3(0, 16100 * Jedn.Ft, 0), 0, 140);
        s.Ster.Obroty[0] = s.Ster.Obroty[1] = (2600 - 1200) / 1600.0;
        foreach (var e in s.Silniki) { e.BiegWysoki = true; e.Mieszanka = 1; }
        Leć(s, 240, null, 1);
        Console.WriteLine($"  16 100 ft, HIGH (MP {s.Silniki[0].Mp:F1}, {s.Silniki[0].MocW / Jedn.Hp:F0} KM): {s.IasKt:F0} kt IAS / {s.TasKt:F0} kt TAS");
        Sprawdz("prędkość na 16 100 ft (PBM-3D 183 kt)", s.TasKt, 173, 193, "kt");
    }

    static void Wznoszenie()
    {
        var s = Nowy();
        s.UstawWPowietrzu(new W3(0, 1000 * Jedn.Ft, 0), 0, 120);
        s.Ster.Obroty[0] = s.Ster.Obroty[1] = (2400 - 1200) / 1600.0;   // wznoszenie na mocy ciągłej (AN 01-35EE-1, s. 46)
        double vy = 0;
        // drążek trzyma 120 kt, przepustnica nominalna
        double iE = 0;
        for (int i = 0; i < 120 * 90; i++)
        {
            double e = s.IasKt - 120; iE = Math.Clamp(iE + e * Dt, -60, 60);
            Trzymaj(s, Math.Clamp(3 + 0.4 * e + 0.05 * iE, -5, 15));
            s.Ster.Przepustnica[0] = s.Ster.Przepustnica[1] = s.Silniki[0].GazDla(Silnik.MpCiagla);
            s.Krok(Dt);
            vy = s.Vy;
            if (i % (120 * 10) == 0) Console.WriteLine($"    t={i * Dt:F0} IAS {s.IasKt:F0} Vy {s.Vy:F2} poch {s.KatTrymu / Jedn.Deg:F1} ster {s.SterWys / Jedn.Deg:F1} moc {s.Silniki[0].MocW / Jedn.Hp:F0}");
        }
        Console.WriteLine($"  wznoszenie 120 kt, MP {s.Silniki[0].Mp:F1}: {vy / Jedn.Ft * 60:F0} ft/min");
        Sprawdz("prędkość wznoszenia 50 klb (PBM-3D ok. 600–900 ft/min)", vy / Jedn.Ft * 60, 450, 1000, "ft/min");
    }

    static void Przeciagniecie()
    {
        foreach (var (lb, klapy, ocz) in new[] { (38000.0, 1.0, 67.0), (56000.0, 1.0, 81.0), (50000.0, 0.0, 0.0) })
        {
            var s = Nowy(lb);
            s.UstawWPowietrzu(new W3(0, 3000 * Jedn.Ft, 0), 0, klapy > 0 ? 100 : 115);
            s.Ster.Klapy = klapy; s.KlapyKat = klapy;
            double minKt = 999; double clMax = 0;
            double iErr = 0;
            for (int i = 0; i < 120 * 120; i++)
            {
                double eVy = 0 - s.Vy; iErr = Math.Clamp(iErr + eVy * Dt, -30, 30);
                Trzymaj(s, Math.Clamp(1.0 * eVy + 0.3 * iErr, -10, 25));
                s.Ster.Przepustnica[0] = s.Ster.Przepustnica[1] = 0.0;
                s.Krok(Dt);
                if (i > 120 * 5 && s.ClSkrzydla > clMax) { clMax = s.ClSkrzydla; minKt = s.IasKt; }
                if (s.Vy < -15) break;
            }
            Console.WriteLine($"  {lb:F0} lb, klapy {klapy * 40:F0}°: prędkość przy CLmax {minKt:F0} kt IAS (instrukcja ok. {ocz} kt), CLmax {clMax:F2}");
            if (ocz > 0) Sprawdz($"przeciągnięcie bez mocy, klapy wypuszczone, {lb:F0} lb", minKt, ocz - 8, ocz + 8, "kt");
        }
    }

    static void Plywanie()
    {
        var s = Nowy();
        s.UstawNaWodzie(W3.Zero, 0);
        for (int i = 0; i < 120 * 30; i++) s.Krok(Dt);
        s.Q.Katy(out _, out double poch, out double prze);
        Console.WriteLine($"  spoczynek: zanurzenie kadłuba {s.ZanurzenieKadluba:F2} m, trym {poch / Jedn.Deg:F1}°, przechył {prze / Jedn.Deg:F1}°, wypór/ciężar {s.SilaWyporu / (s.Masa * Jedn.G):F2}, Vy {s.Vy:F2}");
        Sprawdz("zanurzenie w spoczynku", s.ZanurzenieKadluba, 0.8, 1.7, "m");
        Sprawdz("trym na wodzie", poch / Jedn.Deg, -2, 6, "°");
        Sprawdz("spokój pionowy", Math.Abs(s.Vy), 0, 0.5, "m/s");
    }

    static void StartZWody()
    {
        // instrukcja nie podaje czasu rozbiegu; cele z szacunku (moc, opór kadłuba wg Savitsky'ego), spokojna woda, bez wiatru.
        // Technika wg AN 01-35ED-1 rys. 36–37: na redanie trzymać kąt najlepszego przyspieszenia, nie zadzierać nosa.
        foreach (var (lb, tMin, tMax) in new[] { (44000.0, 18.0, 35.0), (50000.0, 28.0, 45.0), (56000.0, 36.0, 60.0) })
        {
            var (t, wah, _) = StartZWody(lb, 4.5);
            int k = (int)(lb / 1000);
            Sprawdz($"czas rozbiegu {k} klb", t, tMin, tMax, "s");
            Sprawdz($"galopowanie na redanie {k} klb, trym 4,5° (odchyłka od średniej)", wah, 0, 1.5, "°");
        }
        // instrukcja (rys. 37): nos za wysoko = woda na kadłubie za redanem, galopowanie i dłuższy rozbieg
        // Na fali czas rozbiegu zależy od tego, na jaką falę samolot trafi (±4 s przy tym samym pilocie), więc jedna para rozbiegów
        // niczego nie mówiła o trymie: średnia z 6 faz fal, z zapasem 1,5 s na resztę rozrzutu (2026-12-24).
        double tW = 0, tD = 0, wahW = 0, wahD = 0, rufa = 0;
        foreach (double faza in new[] { 0.0, 10, 26, 40, 55, 70 })
        {
            var w = StartZWody(56000, 8.5, faza > 0, faza); var d = StartZWody(56000, 4.5, true, faza);
            tW += w.tOderwanie / 6; tD += d.tOderwanie / 6; wahW += w.wahanie / 6; wahD += d.wahanie / 6; rufa = Math.Max(rufa, w.maxRufa);
        }
        Sprawdz("nos za wysoko (8,5°): galopowanie większe niż przy 4,5°", wahW - wahD, 0.3, 10, "°");
        Sprawdz("nos za wysoko: woda na kadłubie za redanem (maks.)", rufa / 1000, 10, 1e9, "kN");
        Sprawdz("nos za wysoko: rozbieg średnio nie krótszy", tW - tD, -1.5, 30, "s");
    }

    static (double tOderwanie, double wahanie, double maxRufa) StartZWody(double lb, double celNaRedanie, bool cicho = false, double faza = 0)
    {
        var s = Nowy(lb); s.Czas = faza;
        s.UstawNaWodzie(W3.Zero, 0);
        for (int i = 0; i < 120 * 10; i++) s.Krok(Dt);
        s.Ster.Klapy = 0.5; s.KlapyKat = 0.5; s.Ster.TrymWys = 0.3;
        double tGarb = -1, tOderwanie = -1, droga = 0, vOderw = 0, calka = 0, maxRufa = 0;
        double wahanie = 0; var bufor = new Queue<double>(); double sumaB = 0;
        var start = s.Poz;
        for (int i = 0; i < 120 * 120; i++)
        {
            double t = i * Dt;
            s.Ster.Przepustnica[0] = s.Ster.Przepustnica[1] = 1.0;
            s.Q.Katy(out _, out double poch, out double prze);
            // pilot: trzyma trym na redanie (z korektą całkującą, jak trymer), po oderwaniu wznoszenie
            double celTrym = tOderwanie > 0 ? 5 : celNaRedanie;
            calka = Math.Clamp(calka + 0.03 * (celTrym - poch / Jedn.Deg) * Dt, -0.6, 0.6);
            s.Ster.Pochylenie = Math.Clamp(0.25 * (celTrym - poch / Jedn.Deg) + calka - 2.0 * s.Om.X, -1, 1);
            s.Ster.Przechylenie = Math.Clamp(-1.5 * prze, -1, 1);
            s.Ster.Kierunek = Math.Clamp(-2 * s.Om.Y, -1, 1);
            s.Krok(Dt);
            // galopowanie = odchyłka trymu od średniej z ostatnich 4 s (bez powolnego wzrostu trymu z prędkością)
            bufor.Enqueue(poch / Jedn.Deg); sumaB += poch / Jedn.Deg; if (bufor.Count > 480) sumaB -= bufor.Dequeue();
            if (tGarb > 0 && tOderwanie < 0 && t > tGarb + 8) { wahanie = Math.Max(wahanie, Math.Abs(poch / Jedn.Deg - sumaB / bufor.Count)); maxRufa = Math.Max(maxRufa, s.SilaRufy); }
            if (tGarb < 0 && s.SilaHydro > s.SilaWyporu && s.IasKt > 20) tGarb = t;
            if (tOderwanie < 0 && !s.NaWodzie && s.IasKt > 50) { tOderwanie = t; vOderw = s.IasKt; droga = (s.Poz - start).Dl; }
            if (tOderwanie > 0 && t > tOderwanie + 5) break;
        }
        int k = (int)(lb / 1000);
        if (!cicho)
        {
            Console.WriteLine($"  start {k} klb, klapy 20°, trym {celNaRedanie:F1}°: na redanie po {tGarb:F0} s, oderwanie po {tOderwanie:F0} s przy {vOderw:F0} kt, rozbieg {droga:F0} m, galopowanie ±{wahanie:F1}°, woda za redanem maks. {maxRufa / 1000:F0} kN");
            // dolna granica 55 kt od RC5A (2026-12-21): pełniejsze V dna przed redanem daje więcej nośności ślizgu i samolot
            // odrywa się przy 56 klb ok. 59 kt (wcześniej 67 kt); granica zgadnięta, instrukcja nie podaje prędkości oderwania
            Sprawdz($"prędkość oderwania {k} klb", vOderw, 55, 95, "kt");
            Sprawdz($"pływaki całe po starcie {k} klb", (s.PlywakUrwany[0] || s.PlywakUrwany[1]) ? 1 : 0, 0, 0);
        }
        return (tOderwanie, wahanie, maxRufa);
    }

    static void KotwicaTest()
    {
        foreach (var (kt, trzyma) in new[] { (12.0, true), (30.0, false) })
        {
            var s = Nowy(48000);
            s.Wiatr.PredkoscKt = kt; s.Wiatr.ZKierunku = 90;
            s.UstawNaWodzie(new W3(0, 0, 0), 90 * Jedn.Deg);
            foreach (var si in s.Silniki) si.Pracuje = false;
            for (int i = 0; i < 120 * 3; i++) s.Krok(Dt);
            string kom = s.KotwicaPrzelacz();
            Spr($"kotwica rzucona ({kom})", s.KotwicaOp);
            if (!trzyma) { s.Poz.X += 70; s.V = new W3(8, 0, 0); }   // szarpnięcie (fala, szkwał): kotwica nie utrzyma, zaczyna się ciągnąć
            double x0 = s.KotwicaX, z0 = s.KotwicaZ, maxT = 0, maxOdl = 0;
            for (int i = 0; i < 120 * 150; i++)
            {
                s.Krok(Dt); maxT = Math.Max(maxT, s.KotwicaNapiecie);
                maxOdl = Math.Max(maxOdl, Math.Sqrt((s.Poz.X - x0) * (s.Poz.X - x0) + (s.Poz.Z - z0) * (s.Poz.Z - z0)));
            }
            double ruchK = Math.Sqrt((s.KotwicaX - x0) * (s.KotwicaX - x0) + (s.KotwicaZ - z0) * (s.KotwicaZ - z0));
            Console.WriteLine($"  wiatr {kt} kt: napięcie max {maxT / 1000:F1} kN, odległość max {maxOdl:F0} m, kotwica przesunięta {ruchK:F1} m, prędkość {s.V.Dl / Jedn.Kt:F2} kt");
            Spr($"wiatr {kt} kt: napięcie skończone", double.IsFinite(maxT) && maxT <= 3 * Samolot.KotwicaTrzyma + 1);
            if (trzyma) { Spr("słaby wiatr: kotwica nie ciągnie się, samolot w obrębie liny", ruchK < 1 && maxOdl < Samolot.KotwicaLina + 20); Spr("słaby wiatr: samolot praktycznie stoi", s.V.Dl < 1.5 * Jedn.Kt); }
            else Spr("szarpnięcie ponad 18 kN: kotwica ciągnie się po dnie", ruchK > 3);
            Spr("podniesienie kotwicy", s.KotwicaPrzelacz().Contains("podniesiona") && !s.KotwicaOp);
        }
        // zbyt duża prędkość / powietrze
        var p = Nowy(48000); p.UstawWPowietrzu(new W3(0, 500, 0), 0, 140);
        Spr("w powietrzu kotwicy nie rzucimy", !p.KotwicaPrzelacz().StartsWith("Kotwica rzucona"));
        // misja: wodowanie, potem kotwiczenie przy tenderze
        Misja.WymagajKotwicy = true;
        var w = Nowy(48000); w.Wiatr.PredkoscKt = 8; w.Wiatr.ZKierunku = 70;
        w.UstawNaWodzie(new W3(Misja.PozTenderaX - 300, 0, Misja.PozTenderaZ + 100), 70 * Jedn.Deg);
        foreach (var si in w.Silniki) si.Pracuje = false;
        var y = new Systemy { LosoweAwarie = false }; y.Misja = new Misja(1); y.Misja.Etap = EtapMisji.Powrot;
        for (int i = 0; i < 120 * 5; i++) { y.Krok(Dt, w); w.Krok(Dt); }
        Spr("po wodowaniu misja czeka na kotwicę", y.Misja.Wodowano && y.Misja.Etap == EtapMisji.Powrot);
        w.KotwicaPrzelacz();
        for (int i = 0; i < 120 * 120 && y.Misja.Etap != EtapMisji.Koniec; i++) { y.Krok(Dt, w); w.Krok(Dt); }
        Spr("zakotwiczenie kończy misję", y.Misja.Etap == EtapMisji.Koniec && y.Misja.CzasKotwicy > 0);
        Misja.WymagajKotwicy = false;
        Pogoda.Ustaw(RodzajPogody.Pogodnie, 1944, false);
    }

    static void PontonTest()
    {
        var s = Nowy(48000); s.Wiatr.PredkoscKt = 20; s.Wiatr.ZKierunku = 90;
        s.UstawNaWodzie(new W3(0, 0, 0), 90 * Jedn.Deg);
        foreach (var si in s.Silniki) si.Pracuje = false;
        var p = new Ponton();
        for (int i = 0; i < 120 * 3; i++) s.Krok(Dt);
        Spr("rzut na wodzie", p.Przelacz(s).StartsWith("Ponton nadmuchany") && p.Stan == StanPontonu.Przy);
        double d0 = p.Odleglosc(s);
        Spr($"ponton przy prawej burcie ({d0:F1} m od luku)", d0 > 2 && d0 < 8);
        double maxD = 0;
        for (int i = 0; i < 120 * 120; i++) { s.Krok(Dt); p.Krok(Dt, s); maxD = Math.Max(maxD, p.Odleglosc(s)); }
        Spr($"lina trzyma ponton w promieniu 12 m (max {maxD:F1} m)", maxD <= Ponton.Lina + 0.5 && p.Stan == StanPontonu.Przy);
        p.Odczep(); double x0 = p.X, z0 = p.Z;
        for (int i = 0; i < 120 * 300; i++) { s.Krok(Dt); p.Krok(Dt, s); }
        double dryf = Math.Sqrt((p.X - x0) * (p.X - x0) + (p.Z - z0) * (p.Z - z0));
        Console.WriteLine($"  po 300 s dryf: {dryf:F0} m (20 kt wiatru ≈ {20 * Jedn.Kt * 0.035 * 300:F0} m)");
        Spr("odczepiony ponton dryfuje z wiatrem", dryf > 50 && dryf < 120);
        Spr("poza zasięgiem nie zbierzemy", p.Odleglosc(s) <= Ponton.ZasiegZebrania || p.Przelacz(s).Contains("poza zasięgiem"));
        var q = new Ponton();
        q.Przelacz(s); s.V = new W3(0, 0, -12 * Jedn.Kt);
        string m = q.Krok(Dt, s) ?? "";
        Spr("ruszenie na holu zrywa linę", q.Stan == StanPontonu.Zgubiony && m.Contains("zerwana"));
        var a = Nowy(48000); a.UstawWPowietrzu(new W3(0, 500, 0), 0, 140);
        Spr("w powietrzu nie rzucimy", !new Ponton().Przelacz(a).StartsWith("Ponton nadmuchany"));
        Pogoda.Ustaw(RodzajPogody.Pogodnie, 1944, false);
    }

    static (Samolot, Systemy) AwaryjneStart(double odlM)
    {
        var s = Nowy(48000);
        s.UstawNaWodzie(new W3(odlM, 0, 0), 90 * Jedn.Deg);
        foreach (var si in s.Silniki) si.Pracuje = false;
        for (int i = 0; i < 120; i++) s.Krok(Dt);   // NaWodzie liczy się w kroku fizyki
        var y = new Systemy { LosoweAwarie = false }; y.Misja = new Misja(5); y.Misja.Etap = EtapMisji.Patrol; y.Misja.Czas = 100;
        return (s, y);
    }

    static string? Do(Misja m, Samolot s, Systemy y, double sek, Func<bool>? stop = null)
    {
        string? ost = null;
        for (double t = 0; t < sek; t += 1) { var r = m.Krok(1.0, s, y); if (r != null) ost = r; if (m.Etap == EtapMisji.Koniec || (stop != null && stop())) break; }
        return ost;
    }

    static void AwaryjneTest()
    {
        // 1) wodowanie 40 km od bazy uruchamia tryb awaryjny
        var (s, y) = AwaryjneStart(40000);
        string? m = Do(y.Misja, s, y, 5);
        Spr("wodowanie 40 km od bazy = awaryjne", y.Misja.Awaryjne && m != null && m.Contains("AWARYJNE") && !y.Misja.Wodowano);
        // 2) bez SOS nikt nie szuka
        Do(y.Misja, s, y, 4000);
        Spr("bez SOS: nieodnalezieni po godzinie", y.Misja.Etap == EtapMisji.Koniec && y.Misja.Wynik == "NIEODNALEZIENI");
        // 3) z SOS: Dumbo
        (s, y) = AwaryjneStart(90000); Do(y.Misja, s, y, 3);
        y.MeldunkiSos++; Do(y.Misja, s, y, 1);
        double za = y.Misja.CzasRatunku - y.Misja.Czas;
        Spr($"ratunek za {za / 60:F0} min (15 + 90 km/150 kt)", za > 25 * 60 && za < 40 * 60);
        Do(y.Misja, s, y, 3000);
        Spr("z SOS: uratowani, samolot na wodzie", y.Misja.Wynik == "URATOWANI" && !y.Misja.Zatonal);
        // 4) kadłub rozbity bez pontonu: zatonięcie po 240 s
        (s, y) = AwaryjneStart(60000); Do(y.Misja, s, y, 3); y.KadlubRozbity = true; y.MeldunkiSos++;
        Do(y.Misja, s, y, 400);
        Spr("rozbity kadłub, brak pontonu: zatonęli", y.Misja.Etap == EtapMisji.Koniec && y.Misja.Wynik == "ZATONĘLI");
        // 5) to samo z pontonem i opuszczeniem samolotu: przeżywają do Dumbo
        (s, y) = AwaryjneStart(60000); Do(y.Misja, s, y, 3); y.KadlubRozbity = true; y.MeldunkiSos++;
        y.Ponton.Przelacz(s); Spr("opuszczenie samolotu", y.Ponton.Opusc(s, 5).Contains("opuściła"));
        Do(y.Misja, s, y, 400);
        Spr("samolot zatonął, załoga w pontonie", y.Misja.Zatonal && y.Misja.Etap != EtapMisji.Koniec && y.Misja.ZalogaWPontonie);
        Do(y.Misja, s, y, 4000);
        Spr("uratowani z pontonu", y.Misja.Wynik == "URATOWANI");
        // 6) wodowanie przy bazie nie jest awaryjne
        (s, y) = AwaryjneStart(1000); y.Misja.Etap = EtapMisji.Powrot; Do(y.Misja, s, y, 3);
        Spr("przy bazie: zwykłe wodowanie", !y.Misja.Awaryjne);
        // 7) rozbicie < 5 km od bazy: ratunek bez SOS-u po kilku minutach; załoga w pontonie przeżywa
        (s, y) = AwaryjneStart(2000); y.Misja.Etap = EtapMisji.Powrot; y.KadlubRozbity = true;
        m = Do(y.Misja, s, y, 3);
        Spr("rozbicie przy bazie = awaryjne z ratunkiem", y.Misja.Awaryjne && y.Misja.CzasRatunku > 0 && y.Misja.CzasRatunku - y.Misja.Czas < 600);
        y.Ponton.Przelacz(s); y.Ponton.Opusc(s, 5);
        Do(y.Misja, s, y, 600);
        Spr("rozbicie przy bazie: uratowani bez SOS", y.Misja.Wynik == "URATOWANI");
        (s, y) = AwaryjneStart(2000); y.Misja.Etap = EtapMisji.Powrot; Do(y.Misja, s, y, 3);
        Spr("przy bazie bez rozbicia nadal zwykłe wodowanie", !y.Misja.Awaryjne);
        Pogoda.Ustaw(RodzajPogody.Pogodnie, 1944, false);
    }

    static void Spr(string co, bool ok) { Console.WriteLine($"  {(ok ? "OK  " : "BŁĄD")} {co}"); if (!ok) bledy++; }

    /// <summary>Wyładowania: częstość, odległości, rodzaje i to, że dwa odczyty tej samej chwili dają to samo (host i klient).</summary>
    static void PiorunyTest()
    {
        Pogoda.Ustaw(RodzajPogody.Burza, 1944, false);
        var p = new Dictionary<int, Pogoda.Piorun>(); bool to_samo = true; double maks = 0;
        for (double t = 0; t < 3600; t += 1 / 30.0)
        {
            double b = Pogoda.Blysk(t, out var a), b2 = Pogoda.Blysk(t, out var a2);
            to_samo &= b == b2 && a == a2; maks = Math.Max(maks, b);
            if (b > 0) p[a.Nr] = a;
        }
        var odl = p.Values.Select(x => x.Odl).OrderBy(x => x).ToList();
        Spr($"pioruny: {p.Count} na godzinę, mediana {odl[odl.Count / 2]:F0} m", p.Count is > 380 and < 520 && odl[odl.Count / 2] is > 3000 and < 6500);
        Spr($"pioruny: odległości {odl[0]:F0}–{odl[^1]:F0} m, bliżej niż 1,8 km {odl.Count(x => x < 1800)}", odl[0] >= 600 && odl[^1] <= 14600 && odl.Count(x => x < 1800) > p.Count / 7);
        Spr("pioruny: rodzaje i strony świata", Enum.GetValues<Pogoda.TypPioruna>().All(k => p.Values.Count(x => x.Typ == k) > p.Count / 12) && Enumerable.Range(0, 4).All(k => p.Values.Count(x => (int)(x.Az / (Math.PI / 2)) == k) > p.Count / 7));
        Spr("pioruny: to samo u hosta i klienta", to_samo && maks > 0.9);
        Pogoda.Ustaw(RodzajPogody.Szkwaly, 1944, false);
        Spr("pioruny: tylko w burzy", Enumerable.Range(0, 600).All(t => Pogoda.Blysk(t, out _) == 0));
    }

    /// <summary>Front pogody: kolejność (wiatr, chmury na horyzoncie, wejście), brak skoków, zgodność klienta, samolot goniony i lecący naprzeciw.</summary>
    static void PogodaZmianaTest()
    {
        Pogoda.Ustaw(RodzajPogody.Pogodnie, 77, false);
        double p0 = Pogoda.Pokrycie, kt0 = Pogoda.WiatrKt, w0 = Pogoda.Wartosc(1000, 2000, 500);
        Spr("zmiana startuje", Pogoda.Zmien(RodzajPogody.Burza));
        Spr("druga zmiana odrzucona w trakcie", !Pogoda.Zmien(RodzajPogody.Szkwaly));
        double tWiatr = -1, tHoryzont = -1, tWejscie = -1, skokKt = 0, skokPokr = 0, skokWidz = 0, kt = Pogoda.WiatrKt, pokr = p0, wi = Pogoda.Widzialnosc;
        bool klient = true, jasnoPrzedFrontem = true; int blyskiZaFrontem = 0, blyskiPrzed = 0, ost = -1;
        for (int t = 1; t <= 900; t++)
        {
            Pogoda.Krok(1);   // samolot stoi w (0, 0)
            skokKt = Math.Max(skokKt, Math.Abs(Pogoda.WiatrKt - kt)); skokPokr = Math.Max(skokPokr, Math.Abs(Pogoda.Pokrycie - pokr)); skokWidz = Math.Max(skokWidz, Math.Abs(Pogoda.Widzialnosc - wi));
            kt = Pogoda.WiatrKt; pokr = Pogoda.Pokrycie; wi = Pogoda.Widzialnosc;
            if (tWiatr < 0 && kt > kt0 + 0.8 * (28 - kt0)) tWiatr = t;
            if (tHoryzont < 0 && Pogoda.Udzial(20000 * Pogoda.FrontX, 20000 * Pogoda.FrontZ) > 0.9) { tHoryzont = t; jasnoPrzedFrontem = Math.Abs(pokr - p0) < 0.01; }
            if (tWejscie < 0 && Pogoda.Rodzaj == RodzajPogody.Burza) tWejscie = t;
            for (int k = 0; k < 20; k++)
                if (Pogoda.Blysk(t + k / 20.0, out var b) > 0 && b.Nr != ost && Pogoda.WTrakcieZmiany)
                { ost = b.Nr; if (Pogoda.Udzial(Math.Sin(b.Az) * b.Odl, -Math.Cos(b.Az) * b.Odl) >= 0.5) blyskiZaFrontem++; else blyskiPrzed++; }
            if (t == 450)
            {   // klient z tej samej telemetrii (float) ma te same parametry
                int kod = Pogoda.Kod; float post = (float)Pogoda.Postep, linia = (float)Pogoda.Linia; double g = Pogoda.Gestosc(15000, -12000, 450), m = Pogoda.Morze;
                double pp = Pogoda.Postep, ll = Pogoda.Linia;
                Pogoda.Ustaw(RodzajPogody.Szkwaly, 5, false);
                Pogoda.Synchronizuj((RodzajPogody)(kod / 100), (RodzajPogody)(kod / 10 % 10), (RodzajPogody)(kod % 10), post, 77, linia);
                klient = Math.Abs(Pogoda.Gestosc(15000, -12000, 450) - g) < 1e-4 && Math.Abs(Pogoda.Morze - m) < 1e-4 && Math.Abs(Pogoda.WiatrKt - kt) < 1e-4;
                Pogoda.Synchronizuj(Pogoda.Baza, Pogoda.Zrodlo, Pogoda.Cel, pp, 77, ll); Pogoda.CzasPrzejscia = Pogoda.CzasPogorszenia;
            }
        }
        Spr($"kolejność: wiatr {tWiatr:F0} s, chmury 20 km przed nami {tHoryzont:F0} s, wejście {tWejscie:F0} s", tWiatr > 60 && tWiatr < tHoryzont && tHoryzont + 120 < tWejscie && tWejscie < 800);
        Spr("nad nami jeszcze pogodnie, gdy na horyzoncie stoi już burza", jasnoPrzedFrontem);
        Spr($"bez skoków: na sekundę najwyżej {skokKt:F2} kt, pokrycie {skokPokr:F3}, widzialność {skokWidz:F0} m", skokKt < 0.15 && skokPokr < 0.03 && skokWidz < 1000);
        Spr("klient zgodny", klient);
        Spr($"pioruny tylko w burzy za frontem ({blyskiZaFrontem}, przed frontem {blyskiPrzed})", blyskiZaFrontem > 10 && blyskiPrzed == 0);
        Spr("pole chmur bez skoku", Math.Abs(Pogoda.Wartosc(1000, 2000, 500) - w0) < 1e-9);
        Spr("koniec zmiany = burza wszędzie", !Pogoda.WTrakcieZmiany && Pogoda.Rodzaj == RodzajPogody.Burza && Math.Abs(Pogoda.Pokrycie - 0.97) < 1e-9 && Pogoda.Udzial(-60000, 60000) == 1);

        // przejaśnienie po burzy: wiatr słabnie dopiero, gdy z nawietrznej widać już jaśniejsze niebo
        Spr("burza przechodzi", Pogoda.Zmien(RodzajPogody.Zachmurzenie) && Pogoda.Poprawa);
        for (int t = 0; t < 545; t++) Pogoda.Krok(1);
        Spr("po burzy zachmurzenie, wiatr słabszy", !Pogoda.WTrakcieZmiany && Pogoda.Rodzaj == RodzajPogody.Zachmurzenie && Math.Abs(Pogoda.WiatrKt - 16) < 1e-9 && !Pogoda.Wyladowania);

        // samolot 130 kt: ucieka przed frontem albo leci mu naprzeciw
        double Wejscie(int znak)
        {
            Pogoda.Ustaw(RodzajPogody.Pogodnie, 77, false); Pogoda.Zmien(RodzajPogody.Burza);
            for (int t = 1; t <= 900; t++) { double d = znak * 67.0 * t; Pogoda.Krok(1, d * Pogoda.FrontX, d * Pogoda.FrontZ); if (Pogoda.Rodzaj == RodzajPogody.Burza) return t; }
            return 9999;
        }
        double ucieka = Wejscie(-1), naprzeciw = Wejscie(1);
        Spr($"front dogania uciekającego ({ucieka:F0} s), a lecący naprzeciw wchodzi wcześniej ({naprzeciw:F0} s)", ucieka < 800 && naprzeciw < ucieka - 60);

        bool inna = true; for (int i = 0; i < 100; i++) inna &= Misja.WybierzNowaPogode(new Random(i), RodzajPogody.Pogodnie) != RodzajPogody.Pogodnie;
        Spr("front zawsze zmienia układ", inna);

        // meldunki misji po kolei i drugi front po burzy
        Pogoda.Ustaw(RodzajPogody.Zachmurzenie, 77, false);
        int zi = 1; while (Misja.WybierzNowaPogode(new Random(zi + 77), RodzajPogody.Zachmurzenie) != RodzajPogody.Burza) zi++;
        var s = Nowy(48000); s.UstawWPowietrzu(new W3(0, 500, 0), 0, 140);
        var y = new Systemy { LosoweAwarie = false }; y.Misja = new Misja(zi) { Etap = EtapMisji.Patrol, CzasZmianyPogody = 10 };
        var mel = new List<string>();
        for (int t = 0; t < 2600; t++) { if (y.Misja.Krok(1, s, y) is string k && k.StartsWith("Pogoda:")) mel.Add($"{t} s: {k}"); Pogoda.Krok(1, s.Poz.X, s.Poz.Z); }
        foreach (var k in mel) Console.WriteLine("  " + k);
        Spr("meldunki: wiatr, ciemne chmury, burza, przejaśnienie", mel.Count == 4 && mel[0].Contains("wiatr tężeje") && mel[1].Contains("ciemne chmury na horyzoncie") && mel[2].Contains("burzę") && mel[3].Contains("przejaśnia"));
        Pogoda.Ustaw(RodzajPogody.Pogodnie, 1944, false);   // stan statyczny nie może wyciec do kolejnych testów
    }

    /// <summary>Pięć wodowań z różnych wysokości i mediana przeciążenia: pojedyncze zależy od fali, w którą trafi dno (ten sam samolot 2,8…4,3 g).</summary>
    static void Wodowanie()
    {
        var g = new List<double>();
        for (int k = 0; k < 5; k++) g.Add(Wodowanie(56 + 2 * k));
        g.Sort();
        Sprawdz($"przeciążenie przy wodowaniu z ok. 480 ft/min, mediana z 5 ({g[0]:F2}…{g[^1]:F2} g)", g[2], 1.0, 4.0, "g");
        Sprawdz("najtwardsze z pięciu wodowań", g[^1], 1.0, 5.0, "g");
    }

    static double Wodowanie(double wysM)
    {
        iPoch = 0;   // całka regulatora z poprzednich testów psuła podejście
        var s = Nowy(48000);
        s.UstawWPowietrzu(new W3(0, wysM, 0), 0, 95);
        s.Ster.Klapy = 0.75; s.KlapyKat = 0.75;
        double maxG = 0; bool dotkniecie = false; double tD = 0;
        for (int i = 0; i < 120 * 90; i++)
        {
            double celVy = s.WysNadWoda > 12 ? -2.5 : -0.5;
            double eVy = celVy - s.Vy;
            Trzymaj(s, dotkniecie ? 6 : Math.Clamp(2 + 1.5 * eVy, -4, 9));
            s.Ster.Przepustnica[0] = s.Ster.Przepustnica[1] = dotkniecie ? 0 : Math.Clamp(0.35 + 0.05 * (85 - s.IasKt), 0, 1);
            s.Krok(Dt);
            if (s.NaWodzie && !dotkniecie) { dotkniecie = true; tD = i * Dt; Console.WriteLine($"    przyziemienie {s.IasKt:F0} kt, Vy {s.Vy:F2} m/s"); }
            if (dotkniecie) maxG = Math.Max(maxG, s.Nz);
        }
        Console.WriteLine($"  po wodowaniu: IAS {s.IasKt:F1} kt, maks. przeciążenie {maxG:F2} g, trym {s.KatTrymu / Jedn.Deg:F1}°");
        Sprawdz("wodowanie zakończone (prędkość spadła)", s.IasKt, 0, 25, "kt");
        Console.WriteLine($"  maks. siła wody na pływak przy wodowaniu: {s.MaxSilaPlywaka / 1000:F0} kN");
        Sprawdz("pływaki całe po wodowaniu", (s.PlywakUrwany[0] || s.PlywakUrwany[1]) ? 1 : 0, 0, 0);
        return maxG;
    }

    static void Zlom()
    {
        var s = Nowy(50000);
        s.UstawWPowietrzu(new W3(0, 2000, 0), 0, 210);
        bool urw = false; double nPrzy = 0; double nLim = 0;
        s.SkrzydloUrwane += _ => { urw = true; nPrzy = s.Nz; };
        for (int i = 0; i < 120 * 6 && !urw; i++)
        {
            s.Ster.Pochylenie = Math.Min(2, i * Dt);   // obaj piloci ciągną z całej siły (jeden sam: test przeglad)
            s.Ster.Przepustnica[0] = s.Ster.Przepustnica[1] = 0.9;
            s.Krok(Dt);
            if (nLim == 0 && s.Ugiecie[1] > Samolot.UgiecieLimit) nLim = s.Nz;
        }
        Console.WriteLine($"  ostre wyrwanie 210 kt: limit ugięcia przy {nLim:F2} g, urwanie: {urw} przy {nPrzy:F2} g, maks. {s.PrzeciazenieMax:F2} g");
        Sprawdz("limit przy n·W ≈ 133 klb (2,66 g przy 50 klb)", nLim, 2.3, 3.0, "g");
        Sprawdz("piloci mogą urwać skrzydło", urw ? 1 : 0, 1, 1);
    }

    static void PlywakTest()
    {
        // spokojne kołysanie przy wysokiej fali: pływak nie może odpaść
        Ocean.UstawStan(1.8);
        var s = Nowy(56000);
        s.UstawNaWodzie(W3.Zero, 0);
        for (int i = 0; i < 120 * 60; i++) s.Krok(Dt);
        Console.WriteLine($"  fala 1,8 m, 60 s w dryfie: maks. siła na pływak {s.MaxSilaPlywaka / 1000:F0} kN");
        Sprawdz("pływaki całe na fali 1,8 m", (s.PlywakUrwany[0] || s.PlywakUrwany[1]) ? 1 : 0, 0, 0);
        Ocean.UstawStan(1.0);
        // wodowanie z przechyłem 12° przy 90 kt: pływak uderza w wodę pierwszy i odpada
        var b = Nowy(48000);
        b.UstawWPowietrzu(new W3(0, 4, 0), 0, 90);
        b.Q = b.Q * Kw.Os(new W3(0, 0, 1), 16 * Jedn.Deg);
        b.V = b.V + new W3(0, -2.5, 0);
        bool odp = false; b.PlywakOderwany += _ => odp = true;
        for (int i = 0; i < 120 * 6 && !odp; i++) { b.Ster.Przepustnica[0] = b.Ster.Przepustnica[1] = 0; b.Krok(Dt); }
        Console.WriteLine($"  wodowanie na pływaku 90 kt, przechył 16°: maks. siła {b.MaxSilaPlywaka / 1000:F0} kN, oderwany: {odp}");
        Sprawdz("twarde wodowanie na pływaku urywa go", odp ? 1 : 0, 1, 1);
    }

    /// <summary>
    /// Odsłuch dźwięku bez gry: prawdziwa symulacja startu z wody (jałowy, pełna moc, oderwanie, wznoszenie),
    /// a z niej warstwy dźwięku tak jak w grze (Miks), z filtrem kabiny. Zapis do WAV (argument 2 = ścieżka).
    /// Nie wchodzi do „wszystko” jako test, tylko na żądanie: dotnet run -- odsluch _ plik.wav
    /// </summary>
    static void Odsluch()
    {
        string plik = Environment.GetCommandLineArgs().Length > 3 ? Environment.GetCommandLineArgs()[3] : "odsluch.wav";
        var t0 = DateTime.Now;
        var warstwy = new[] { Synteza.Silnik(), Synteza.Silnik(7), Synteza.Smiglo(), Synteza.Smiglo(), Synteza.Wiatr(), Synteza.Woda() };
        Console.WriteLine($"  synteza próbek: {(DateTime.Now - t0).TotalMilliseconds:F0} ms");
        var plusk = Synteza.Plusk();
        var s = Nowy();
        s.UstawNaWodzie(W3.Zero, 0);
        foreach (var e in s.Silniki) e.UstawObroty(700);
        s.Ster.Przepustnica[0] = s.Ster.Przepustnica[1] = 0;
        s.Ster.Klapy = 0.5; s.KlapyKat = 0.5; s.Ster.TrymWys = 0.3;
        double calka = 0;
        double czas = 55; int n = (int)(czas * Synteza.Fs);
        var wy = new float[n];
        var faza = new double[6]; var gl = new double[6];
        int krokNa = Synteza.Fs / 120; bool powietrze = false; int pluskOd = -1;
        double lp = 0, a = 1 - Math.Exp(-2 * Math.PI * 2200.0 / Synteza.Fs);
        var cel = new double[6]; var wys = new double[6];
        for (int i = 0; i < n; i++)
        {
            if (i % krokNa == 0)
            {
                double t = (double)i / Synteza.Fs;
                double przep = t < 6 ? 0 : Math.Min(1, (t - 6) / 4);
                s.Ster.Przepustnica[0] = s.Ster.Przepustnica[1] = przep;
                s.Q.Katy(out _, out double poch, out double prze);
                double celTrym = powietrze ? 5 : (s.IasKt < 75 ? 7 : 6);
                calka = Math.Clamp(calka + 0.03 * (celTrym - poch / Jedn.Deg) * Dt, -0.6, 0.6); s.Ster.Pochylenie = Math.Clamp(0.25 * (celTrym - poch / Jedn.Deg) + calka - 2.0 * s.Om.X, -1, 1);
                s.Ster.Przechylenie = Math.Clamp(-1.5 * prze, -1, 1);
                s.Ster.Kierunek = Math.Clamp(-2 * s.Om.Y, -1, 1);
                s.Krok(Dt);
                if (!s.NaWodzie && s.IasKt > 50) powietrze = true;
                for (int k = 0; k < 2; k++)
                {
                    var e = s.Silniki[k];
                    Miks.Silnik(e.ObrotySilnika, e.MocW / Jedn.Hp, out wys[k], out cel[k]);
                    Miks.Smiglo(e.ObrotySilnika, e.MocW / Jedn.Hp, out wys[2 + k], out cel[2 + k]);
                }
                Miks.Wiatr(s.TasKt, out wys[4], out cel[4]); cel[4] *= 0.6;
                Miks.Woda(s.NaWodzie, s.IasKt, out wys[5], out cel[5]);
                if (i % (Synteza.Fs * 5) == 0) Console.WriteLine($"    t={t,4:F0}s obr {s.Silniki[0].ObrotySilnika,5:F0} moc {s.Silniki[0].MocW / Jedn.Hp,5:F0} KM IAS {s.IasKt,5:F1} kt {(s.NaWodzie ? "woda" : "powietrze")}");
            }
            double x = 0;
            for (int k = 0; k < 6; k++)
            {
                gl[k] += (cel[k] - gl[k]) * 0.0004;
                var w = warstwy[k];
                faza[k] += wys[k]; if (faza[k] >= w.Length) faza[k] -= w.Length;
                int j = (int)faza[k]; double u = faza[k] - j;
                x += gl[k] * (w[j] * (1 - u) + w[(j + 1) % w.Length] * u) * (k < 2 ? 1.0 : k < 4 ? 0.8 : 1.0);
            }
            lp += a * (x - lp);
            wy[i] = (float)Math.Tanh(lp * 0.55);
        }
        _ = plusk; _ = pluskOd;
        File.WriteAllBytes(plik, Synteza.Wav(wy));
        Console.WriteLine($"  zapisano {plik} ({czas:F0} s)");
    }

    static void Wydajnosc()
    {
        var s = Nowy();
        s.UstawNaWodzie(W3.Zero, 0);
        var sw = System.Diagnostics.Stopwatch.StartNew();
        int n = 120 * 60;
        for (int i = 0; i < n; i++) { s.Ster.Przepustnica[0] = s.Ster.Przepustnica[1] = 1; s.Krok(Dt); }
        double us = sw.Elapsed.TotalMilliseconds * 1000 / n;
        Console.WriteLine($"  krok 120 Hz (na wodzie, najdroższy przypadek): {us:F1} µs");
        Sprawdz("koszt kroku", us, 0, 400, "µs");
    }

    /// <summary>Widmo krótkich fal do obrazu (OceanWidmo): wariancja z h~ zgadza się z całką widma, pasma rozłączne.</summary>
    static void OceanWidmoTest()
    {
        foreach (double kt in new[] { 12.0, 16, 20, 28 })
        {
            var t = OceanWidmo.Zbuduj(kt, 70, 1944, out var st);
            for (int c = 0; c < OceanWidmo.Kaskady; c++)
            {
                double v = 0;
                for (int i = 0; i < t[c].Length; i += 4)
                {
                    double re = t[c][i] + t[c][i + 2], im = t[c][i + 1] + t[c][i + 3];
                    v += re * re + im * im;
                }
                Console.WriteLine($"wiatr {kt,4} kt kaskada {c}: sigma {Math.Sqrt(st[c].Sigma2) * 100:F2} cm (z h~ {Math.Sqrt(v) * 100:F2} cm), mss {st[c].Mss:F4}");
                if (Math.Abs(Math.Sqrt(v) / Math.Sqrt(st[c].Sigma2) - 1) > 0.15) { Console.WriteLine("  BŁĄD: wariancja nie zgadza się z widmem"); bledy++; }
            }
            // obraz a fizyka: fale z FFT (krótsze niż 3 m) nie mogą być widocznie wyższe niż to, czego kadłub nie czuje
            double sig = Math.Sqrt(st[0].Sigma2 + st[1].Sigma2);
            if (sig > 0.06) { Console.WriteLine($"  BŁĄD: krótkie fale obrazu za wysokie ({sig * 100:F1} cm rms) — rozjazd z fizyką"); bledy++; }
            Console.WriteLine($"   Cox-Munk mss {OceanWidmo.MssCoxMunk(kt):F4}, fizyka mss {OceanWidmo.MssFizyki():F4}, grzywy {OceanWidmo.Grzywy(kt) * 100:F2} %");
        }
    }
}
