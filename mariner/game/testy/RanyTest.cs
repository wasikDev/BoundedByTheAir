using System;
using System.Linq;
using Mariner.Sim;

/// <summary>Rany załogi (Sim/ZdrowieZalogi.cs, RanyZalogi.Skutek, 2026-12-22): czas do omdlenia i śmierci z wykrwawienia, opatrunek
/// i przebudzenie, przeciążenie, pakowanie do sieci, rozkład trafień i osuwanie się omdlałego (RagdollZalogi).</summary>
static class RanyTest
{
    public static int Bledy;
    static void S(string co, double v, double min, double max, string j = "")
    {
        bool ok = v >= min && v <= max;
        if (!ok) Bledy++;
        Console.WriteLine($"  [{(ok ? "OK" : "!!")}] {co}: {v:F2} {j} (oczekiwane {min}…{max})");
    }

    public static void Uruchom(Geometria geo)
    {
        Console.WriteLine("== Rany załogi ==");
        const double dt = 1.0 / 60;
        // ciężka rana nogi bez pomocy
        var z = new ZdrowieZalogi(); z.Zran(CzescCiala.NogaL, 2, true, new Random(1));
        double t = 0, tO = -1; bool byl = false;
        while (!z.Zabity && t < 1200) { z.Krok(dt, 1); t += dt; if (z.Krew < 0.6 && !byl) { byl = true; tO = t; } }
        S("ciężka rana nogi: omdlenie po", tO / 60, 2, 4, "min"); S("…śmierć po", t / 60, 4, 7, "min");
        // omdlały z wykrwawienia, opatrzony: budzi się
        z = new ZdrowieZalogi(); z.Zran(CzescCiala.NogaL, 2, true, new Random(1));
        while (z.Krew > 0.55) z.Krok(dt, 1);
        S("przy krwi 0,55 nieprzytomny", z.Sprawny ? 0 : 1, 1, 1); S("siła na sterach nieprzytomnego", z.SilaRak, 0, 0);
        S("opatrzona noga", z.Opatrz(), 5, 5); S("drugi raz nie ma czego", z.Opatrz(), -1, -1);
        t = 0; while (!z.Sprawny && t < 300) { z.Krok(dt, 1); t += dt; }
        S("po opatrunku budzi się po", t, 5, 40, "s");
        for (int i = 0; i < 6000; i++) z.Krok(dt, 1);
        S("krew po odpoczynku", z.Krew, 0.79, 0.81); S("chód z opatrzoną ciężką raną", z.Chod, 0.3, 0.5);
        // przeciążenie
        z = new ZdrowieZalogi(); for (int i = 0; i < 1800; i++) z.Krok(dt, 3.0); S("30 s przy 3 g: przytomny", z.Sprawny ? 1 : 0, 1, 1);
        t = 0; while (z.Sprawny && t < 60) { z.Krok(dt, 4.5); t += dt; } S("4,5 g: traci przytomność po", t, 5, 12, "s");
        t = 0; while (!z.Sprawny && t < 60) { z.Krok(dt, 1); t += dt; } S("…i budzi się po", t, 2, 10, "s");
        // lekka rana nie wyklucza z gry
        z = new ZdrowieZalogi(); z.Zran(CzescCiala.RekaP, 1, true, new Random(3)); S("lekka rana ręki: siła na sterach", z.SilaRak, 0.8, 0.95);
        // sieć
        z.Rana[0] = 3; z.Krwawi[0] = true; z.Opatrzona[4] = true; z.Krew = 0.7; z.Nieprzytomny = true; z.Zamroczenie = 0.4;
        var y = new ZdrowieZalogi(); y.Rozpakuj(z.Bajty());
        S("pakowanie: ten sam stan", y.Bajty().SequenceEqual(z.Bajty()) && y.Rana.SequenceEqual(z.Rana) && y.Krwawi.SequenceEqual(z.Krwawi) && y.Nieprzytomny && Math.Abs(y.Krew - 0.7) < 0.01 ? 1 : 0, 1, 1);
        ApteczkaTest(dt);
        ZimnoTest();
        // rozkład: 7,7 mm przez siedzącego (tor w jego stronę z rozrzutem ±0,4 m)
        foreach (bool siedzi in new[] { true, false })
        {
            var los = new Random(5); int traf = 0, zab = 0, omdl = 0; var cz = new int[7]; int n = 60000;
            var (d, g) = siedzi ? RanyZalogi.CialoSiedzacy(new W3(0, 3.3, 3)) : RanyZalogi.Cialo(new W3(0, 2.1, 6));
            for (int i = 0; i < n; i++)
            {
                double kat = los.NextDouble() * Math.Tau; var k = new W3(Math.Cos(kat), 0, Math.Sin(kat));
                var cel = d + (g - d) * los.NextDouble() + new W3(-k.Z, 0, k.X) * (los.NextDouble() * 0.8 - 0.4);
                var (st, c) = RanyZalogi.Skutek(cel - k * 1.0, k, RodzajBroni.Km77, d, g, los, siedzi);
                if (st == 0) continue;
                traf++; cz[(int)c]++; var h = new ZdrowieZalogi(); if (h.Zran(c, st, true, los)) zab++; if (h.Nieprzytomny) omdl++;
            }
            Console.WriteLine($"  {(siedzi ? "siedzący" : "stojący")}: {string.Join(", ", cz.Select((v, i) => $"{ZdrowieZalogi.Nazwy[i]} {100.0 * v / traf:F0}%"))}; omdlenia od razu {100.0 * omdl / traf:F0}%");
            S("każda część ciała bywa trafiona", cz.Min() / (double)traf, 0.03, 0.3); S("lewo i prawo po równo (nogi)", cz[5] / (double)cz[6], 0.9, 1.1);
            S("jeden pocisk 7,7 nie zabija od razu", zab, 0, 0); S("omdlenia od razu", omdl / (double)traf, 0.03, 0.30);
        }
        PancerzTest();
        // uderzenia (2026-12-24): próg, częstość, wstrząs całego samolotu, stłuczenia przechodzą i nie zabijają
        {
            var los = new Random(8); double P(double v, int st) => Enumerable.Range(0, 20000).Count(_ => RanyZalogi.Uderzenie(v, los) >= st) / 20000.0;
            S("uderzenie 2,9 m/s: ranny", P(2.9, 1), 0, 0); S("uderzenie 5 m/s: ranny", P(5, 1), 0.4, 0.6); S("uderzenie 5 m/s: ciężko", P(5, 2), 0, 0);
            S("uderzenie 8 m/s: ciężko", P(8, 2), 0.15, 0.35); S("uderzenie 10 m/s: zabity", P(10, 3), 0, 0);
            S("zwykły rozbieg i wodowanie (2,4 g): bez wstrząsu dla stojących", RanyZalogi.PredkoscWstrzasu(2.4, false), 0, 0);
            S("dno pęka (3,3 g): stojący ranny", P(RanyZalogi.PredkoscWstrzasu(3.3, false), 1), 0.4, 0.7); S("…siedzący w pasach", P(RanyZalogi.PredkoscWstrzasu(3.3, true), 1), 0.05, 0.3);
            S("rozbicie 8 g: stojący ciężko", P(RanyZalogi.PredkoscWstrzasu(8, false), 2), 0.9, 1); S("…siedzący ranny", P(RanyZalogi.PredkoscWstrzasu(8, true), 1), 0.9, 1);
            // wstrząs z utraty prędkości (2027-01-02): dziób gorzej niż ogon, 300 km/h w ląd zabija, łagodne wodowanie nic nie robi
            double Lad(double kmh, double z) => RanyZalogi.WstrzasNaMiejscu(0, Systemy.WstrzasLadu(kmh / 3.6, 3, true), true, z);
            S("300 km/h w ląd, pilot: zabity", P(Lad(300, 3.5), 3), 0.99, 1); S("…ogon: zwykle zabity", P(0.9 * Lad(300, 23.4), 3), 0.5, 1);
            S("100 km/h w ląd, pilot: ranny", P(Lad(100, 3.5), 1), 0.9, 1); S("…nie ginie", P(Lad(100, 3.5), 3), 0, 0.05);
            S("dobicie do brzegu 15 km/h: nic", P(Lad(15, 3.5), 1), 0, 0); S("łagodne wodowanie (2 m/s): bez wstrząsu", Systemy.WstrzasWody(2, 45), 0, 0);
            var top = new ZdrowieZalogi(); double tt = 0; while (top.Sprawny && tt < 200) { top.KrokOddechu(dt, true); top.Krok(dt, 1); tt += dt; }
            S("pod wodą przytomny przez", tt, 38, 42, "s"); while (!top.Zabity && tt < 300) { top.KrokOddechu(dt, true); top.Krok(dt, 1); tt += dt; }
            S("…tonie po", tt, 80, 90, "s"); var kop = new ZdrowieZalogi(); kop.Rozpakuj(top.Bajty()); S("utopiony w pakiecie", kop.Utopiony && kop.Zabity ? 1 : 0, 1, 1);
            top = new ZdrowieZalogi(); for (int i = 0; i < 45 / dt; i++) top.KrokOddechu(dt, true); tt = 0; while (!top.Sprawny && tt < 200) { top.KrokOddechu(dt, false); top.Krok(dt, 1); tt += dt; }
            S("wyciągnięty w porę budzi się po", tt, 5, 30, "s");
            var h = new ZdrowieZalogi(); for (int i = 0; i < 30; i++) h.Zran(CzescCiala.Glowa, 1, false, los);
            S("30 lekkich obić głowy: żyje, rana lekka", h.Zabity ? 9 : h.Rana[0], 1, 1);
            for (int i = 0; i < 60 * 125; i++) h.Krok(dt, 1); S("…po 2 min przechodzi", h.Stopien, 0, 0);
            h = new ZdrowieZalogi(); h.Zran(CzescCiala.NogaL, 1, true, los); for (int i = 0; i < 60 * 125; i++) h.Krok(dt, 1);
            S("lekka rana od pocisku sama nie przechodzi", h.Rana[5], 1, 1);
            var p = new PostawaZalogi(); for (int i = 0; i < 120; i++) p.Krok(1 / 120.0, new W3(0, -Jedn.G, 0)); S("spokojny lot: żadnego uderzenia", p.OstatnieUderzenie, 0, 0);
            for (int i = 0; i < 60; i++) p.Krok(1 / 120.0, new W3(1.0 * Jedn.G, -Jedn.G, 0)); S("rzut 1 g w bok: upada i uderza", p.OstatnieUderzenie, 3.2, 6, "m/s");
        }
        // odłamki szkła (2026-12-26): pilot 0,7 m za przednią szybą, tylko lekkie rany, za plecami strzału i dalej niż 1,5 m nic
        {
            var los = new Random(12); var (d, g) = RanyZalogi.CialoSiedzacy(new W3(-0.4, 3.6, 3.3)); int n = 20000;
            (double Rany, double TwarzRece, int Maks) Szklo(W3 p, W3 k, RodzajBroni r)
            {
                int ile = 0, tr = 0, mx = 0;
                for (int i = 0; i < n; i++) { var (st, c) = RanyZalogi.SkutekSzkla(p, k, r, d, g, los); if (st == 0) continue; ile++; mx = Math.Max(mx, st); if (c is CzescCiala.Glowa or CzescCiala.RekaL or CzescCiala.RekaP) tr++; }
                return (ile / (double)n, ile == 0 ? 0 : tr / (double)ile, mx);
            }
            var przod = new W3(-0.4, 3.65, 2.6); var doTylu = new W3(0, 0, 1);
            var km = Szklo(przod, doTylu, RodzajBroni.Km77); var dz = Szklo(przod, doTylu, RodzajBroni.Dzialko20);
            S("szkło po 7,7 mm: ranny", km.Rany, 0.1, 0.3); S("szkło po 20 mm: ranny", dz.Rany, 0.3, 0.6); S("…twarz i ręce", dz.TwarzRece, 0.85, 0.95); S("…najcięższa rana", dz.Maks, 1, 1);
            S("szkło leci w drugą stronę", Szklo(przod, new W3(0, 0, -1), RodzajBroni.Dzialko20).Rany, 0, 0); S("szyba 2 m dalej", Szklo(new W3(-0.4, 3.65, 1.3), doTylu, RodzajBroni.Dzialko20).Rany, 0, 0);
        }
        // osuwanie się omdlałego na pokładzie lotniczym
        var wn = new Wnetrze(geo.Wnetrze); var stopy = new W3(0, 2.25, 4.6); int zleKolana = 0; double maxH = 0;
        for (int proba = 0; proba < 12; proba++)
        {
            var r = new RagdollZalogi(); r.ZPostawy(stopy, proba);
            double kat = proba * Math.Tau / 12;
            r.ZPozy((W3[])r.P.Clone(), new W3(Math.Cos(kat), 0, Math.Sin(kat)) * 0.7);
            double h03 = 0;
            for (int i = 0; i < 300; i++) { r.Krok(dt, new W3(0, -Jedn.G, 0), stopy + new W3(0, 0.16, 0), 0.002 + 0.03 * Math.Clamp((r.Wiek - 0.7) / 1.5, 0, 1), null, wn); if (i == 12) h03 = r.P[RagdollZalogi.Glowa].Y - stopy.Y; }
            if (proba == 0) S("omdlenie: po 0,2 s głowa jeszcze wysoko", h03, 1.2, 1.7, "m");
            maxH = Math.Max(maxH, r.P[RagdollZalogi.Glowa].Y - stopy.Y);
            var przod = W3.Cross(r.P[RagdollZalogi.Kark] - r.P[RagdollZalogi.Miednica], r.P[RagdollZalogi.BarkP] - r.P[RagdollZalogi.BarkL]).Norm();
            if (W3.Dot(r.P[RagdollZalogi.KolanoL] - (r.P[RagdollZalogi.BiodroL] + r.P[RagdollZalogi.StopaL]) * 0.5, przod) < -0.06) zleKolana++;
        }
        S("po 5 s głowa najwyżej", maxH, 0.05, 0.6, "m"); S("kolana wygięte do tyłu", zleKolana, 0, 1);
    }

    /// <summary>Apteczka (2026-12-26): każdy środek działa na swoją ranę, zużywa się tylko, gdy coś daje, a za dużo morfiny szkodzi.</summary>
    static void ZimnoTest()
    {
        const double dt = 0.1;
        // min do temperatury ciała, w której dochodzi do progu; 99 = nie dochodzi w ciągu godziny
        (double Min, ZdrowieZalogi Z) Do(double prog, double temp, double wiatr, double moczenie, double mokry = 0, bool koc = false, bool grzany = false, bool woda = false)
        {
            var z = new ZdrowieZalogi { Mokry = mokry, Koc = koc };
            for (double t = 0; t < 3600; t += dt) { z.KrokCiepla(dt, temp, wiatr, moczenie, grzany, woda); z.Krok(dt, 1); if (z.Cieplo < prog) return (t / 60, z); }
            return (99, z);
        }
        S("sucho, cała szyba, 1500 ft (32 °C): po godzinie", Do(20, 32, 0, 0).Z.Cieplo, 36.9, 37, "°C");
        S("wysoko, cała szyba, kabina 15 °C: tylko zimno", Do(20, 15, 0, 0).Z.Cieplo, 34.9, 36, "°C");
        S("wybita szyba, ulewa nisko (22 °C, 10 m/s): dreszcze po", Do(35, 22, 10, 0.02).Min, 3, 10, "min");
        var nisko = Do(20, 22, 10, 0.02).Z; S("…po godzinie słaby", nisko.Zimno, 0.4, 0.95); S("…ale przytomny", nisko.Sprawny ? 1 : 0, 1, 1);
        S("wybita szyba, mokry na 10 000 ft (10 °C): mdleje po", Do(ZdrowieZalogi.CieploOmdlenia, 10, 10, 0.02).Min, 5, 15, "min");
        S("…w kombinezonie grzanym nie mdleje", Do(ZdrowieZalogi.CieploOmdlenia, 10, 10, 0.02, grzany: true).Min, 99, 99);
        S("pływanie 28 °C przez godzinę: tylko zmarznięty", Do(20, 28, 5, 0, woda: true).Z.Cieplo, 35, 36.9, "°C");
        double Ocucenie(bool koc)
        {
            var z = new ZdrowieZalogi { Cieplo = 30.5, Mokry = 1 }; z.Krok(dt, 1);
            if (z.Sprawny) return -1;
            if (koc) z.WezKoc();
            for (double t = 0; t < 3600; t += dt) { z.KrokCiepla(dt, 25, 0, 0, false, false); z.Krok(dt, 1); if (z.Sprawny) return t / 60; }
            return 99;
        }
        double bez = Ocucenie(false), zKocem = Ocucenie(true);
        S("wyziębiony w ciepłym miejscu budzi się bez koca po", bez, 0.5, 5, "min"); S("…z kocem szybciej", zKocem / bez, 0.2, 0.9);
        var a = new ZdrowieZalogi { Cieplo = 33.3, Mokry = 0.7, Koc = true }; var b = new ZdrowieZalogi(); b.Rozpakuj(a.Bajty());
        S("sieć: ciepło", b.Cieplo, 33.25, 33.35); S("sieć: przemoczenie i koc", b.Mokry + (b.Koc ? 1 : 0), 1.69, 1.71);
        a = new ZdrowieZalogi { Cieplo = 26 }; a.Krok(dt, 1); S("26 °C: nie żyje", a.Zabity ? 1 : 0, 1, 1);
    }

    static void ApteczkaTest(double dt)
    {
        ZdrowieZalogi Ranny(CzescCiala c, int st) { var h = new ZdrowieZalogi(); h.Zran(c, st, true, new Random(1)); h.Nieprzytomny = false; return h; }
        void Czekaj(ZdrowieZalogi h, double s) { for (double t = 0; t < s; t += dt) h.Krok(dt, 1); }
        int noga = (int)CzescCiala.NogaL;
        var a = new Apteczka(0); var z = Ranny(CzescCiala.NogaL, 2);
        S("plaster nie pasuje na ciężką ranę i nie znika", a.Uzyj(SrodekMed.Plaster, z, noga) == null ? a.Ile[0] : -1, 16, 16);
        a.Uzyj(SrodekMed.OpatrunekMaly, z, noga); S("mały opatrunek tamuje ciężką ranę", z.Krwawiacy ? 1 : 0, 0, 0); S("…został jeden", a.Ile[1], 1, 1);
        z = Ranny(CzescCiala.Brzuch, 3); var bez = Ranny(CzescCiala.Brzuch, 3); z.OpatrunekOsobisty(); Czekaj(z, 30); Czekaj(bez, 30);
        S("mały opatrunek na krytycznej: część ubytku krwi", (1 - z.Krew) / (1 - bez.Krew), 0.28, 0.32); S("…drugi mały już nic nie da", z.DoOpatrzenia(true), -1, -1);
        z.Uzyj(SrodekMed.OpatrunekDuzy, (int)CzescCiala.Brzuch); S("…duży tamuje", z.Krwawiacy ? 1 : 0, 0, 0);
        // opaska uciskowa
        a = new Apteczka(0); z = Ranny(CzescCiala.NogaL, 3); double k0 = z.Krew; a.Uzyj(SrodekMed.Opaska, z, noga); Czekaj(z, 60);
        S("opaska: krew nie ubywa", z.Krew - k0, -0.001, 0.3); S("…zestaw bez opaski", a.Ile[3], 0, 0); S("…nie na brzuch", z.Pasuje(SrodekMed.Opaska, 2) ? 1 : 0, 0, 0);
        a.Uzyj(SrodekMed.OpatrunekDuzy, z, noga); S("…opatrunek ją zdejmuje, wraca do zestawu", a.Ile[3], 1, 1);
        z = Ranny(CzescCiala.RekaL, 1); z.Uzyj(SrodekMed.Opaska, 3); Czekaj(z, ZdrowieZalogi.CzasOpaski + 5); S("…za długo: rana się pogłębia", z.Rana[3], 2, 2);
        // morfina
        z = Ranny(CzescCiala.NogaL, 2); z.Opatrz(); bez = Ranny(CzescCiala.NogaL, 2); bez.Opatrz(); z.Uzyj(SrodekMed.Morfina, -1); Czekaj(z, 60); Czekaj(bez, 60);
        S("morfina: ból w porównaniu z samym opatrunkiem", z.Bol / bez.Bol, 0.1, 0.35); S("…jedna dawka: przytomny", z.Sprawny ? 1 : 0, 1, 1);
        z.Uzyj(SrodekMed.Morfina, -1); Czekaj(z, 30); S("druga dawka od razu: śpi", z.SpiPoMorfinie && !z.Zabity ? 1 : 0, 1, 1);
        z.Uzyj(SrodekMed.Amoniak, -1); S("…amoniak nie budzi", z.Sprawny ? 1 : 0, 0, 0);
        double t = 0; while (!z.Sprawny && t < 2000) { z.Krok(dt, 1); t += dt; } S("…budzi się po", t / 60, 4, 9, "min");
        z = new ZdrowieZalogi(); for (int i = 0; i < 3; i++) z.Uzyj(SrodekMed.Morfina, -1); Czekaj(z, 90); S("trzy dawki zabijają", z.Zabity ? 1 : 0, 1, 1);
        z = Ranny(CzescCiala.Glowa, 2); z.Opatrz(); z.Uzyj(SrodekMed.Morfina, -1); Czekaj(z, 30); S("jedna przy ciężkiej ranie głowy usypia", z.SpiPoMorfinie ? 1 : 0, 1, 1);
        // zakażenie
        z = Ranny(CzescCiala.RekaP, 2); z.Opatrz(); Czekaj(z, 590); S("zakażenie przed 10 min", z.Zakazony ? 1 : 0, 0, 0); Czekaj(z, 80); S("…po 10 min", z.Zakazony ? 1 : 0, 1, 1); S("…boli", z.Bol, 0.4, 0.6);
        z.Uzyj(SrodekMed.Sulfadiazyna, -1); Czekaj(z, 125); S("…tabletki leczą", z.Zakazony ? 1 : 0, 0, 0);
        z = Ranny(CzescCiala.RekaP, 2); z.Opatrz(); z.Uzyj(SrodekMed.Sulfanilamid, 4); Czekaj(z, 700); S("z sulfanilamidem bez zakażenia", z.Zakazony ? 1 : 0, 0, 0);
        // oparzenie, amoniak
        z = new ZdrowieZalogi(); z.Oparz(CzescCiala.RekaL, 1); Czekaj(z, 200); S("oparzenie samo nie przechodzi, nie krwawi", z.Rana[3] == 1 && !z.Krwawiacy && z.Oparzona[3] ? 1 : 0, 1, 1);
        double b0 = z.Bol; z.Uzyj(SrodekMed.Masc, 3); Czekaj(z, 60); S("…po maści mniej boli", z.Bol / b0, 0.4, 0.7);
        z = new ZdrowieZalogi(); z.Zemdlej(15); z.Uzyj(SrodekMed.Amoniak, -1); S("amoniak budzi omdlałego", z.Sprawny ? 1 : 0, 1, 1);
        z = Ranny(CzescCiala.NogaL, 2); z.Krew = 0.5; z.Krok(dt, 1); z.Uzyj(SrodekMed.Amoniak, -1); S("…wykrwawionego nie", z.Sprawny ? 1 : 0, 0, 0);
        // sieć: nowe pola
        z.Opaska[4] = z.Przesiaka[6] = z.Odkazona[2] = z.Oparzona[3] = z.Zakazony = true; z.Pakiet = false; z.Morfina = 1.2;
        var y = new ZdrowieZalogi(); y.Rozpakuj(z.Bajty());
        S("pakowanie apteczki", y.Bajty().SequenceEqual(z.Bajty()) && y.Opaska[4] && y.IleOpasek == 1 && y.Przesiaka[6] && y.Odkazona[2] && y.Oparzona[3] && y.Zakazony && !y.Pakiet && Math.Abs(y.Morfina - 1.2) < 0.01 ? 1 : 0, 1, 1);
    }

    /// <summary>Płyty pancerne (Sim/Pancerz.cs, 2026-12-26): co zatrzymują, a czego nie.</summary>
    static void PancerzTest()
    {
        var p = new Pancerz(); var tyl = new W3(0, 0, -1);   // pocisk lecący do przodu, czyli od ogona
        var (d, g) = RanyZalogi.CialoSiedzacy(new W3(-0.5, 3.78, 3.37)); var piers = d + (g - d) * 0.6;
        double Ranny(W3 wlot, W3 k, RodzajBroni r, W3 a, W3 b, Pancerz? pp) { var los = new Random(3); int n = 0; for (int i = 0; i < 4000; i++) if (RanyZalogi.Skutek(wlot, k.Norm(), r, a, b, los, true, pp).Stopien > 0) n++; return n / 4000.0; }
        S("7,7 mm od tyłu w pilota bez płyt", Ranny(piers - tyl * 2.5, tyl, RodzajBroni.Km77, d, g, null), 1, 1);
        S("…z płytą za fotelem", Ranny(piers - tyl * 2.5, tyl, RodzajBroni.Km77, d, g, p), 0, 0);
        S("…z przodu płyta nie pomaga", Ranny(piers + tyl * 1.5, -tyl, RodzajBroni.Km77, d, g, p), 1, 1);
        S("…z boku też nie", Ranny(piers + new W3(-0.7, 0, 0), new W3(1, 0, 0), RodzajBroni.Km77, d, g, p), 1, 1);
        S("13,2 mm prosto w płytę przechodzi", Ranny(piers - tyl * 2.5, tyl, RodzajBroni.Km132, d, g, p), 1, 1);
        S("20 mm wybucha 0,8 m za pilotem, bez płyty", Ranny(piers - tyl * 0.8, tyl, RodzajBroni.Dzialko20, d, g, null), 0.5, 1);
        S("…płyta zatrzymuje odłamki", Ranny(piers - tyl * 0.8, tyl, RodzajBroni.Dzialko20, d, g, p), 0, 0.25);
        S("tablica mechanika od ogona za płytą", p.Zatrzyma(new W3(0.5, 3.1, 9), new W3(0.5, 3.1, 7), RodzajBroni.Km77) ? 1 : 0, 1, 1);
        S("…nad płytą (3,6 m) pocisk przechodzi", p.Zatrzyma(new W3(0.5, 3.6, 7.6), new W3(0.5, 3.6, 7), RodzajBroni.Km77) ? 1 : 0, 0, 0);
        // osłona ciała w kuli dziobowej jedzie z nią także w górę i w dół
        var dz = new W3(0, 2.86, 0.58); p.Obroc(0, 0, 0);
        S("dziobowa: od przodu w osłonę ciała", p.Zatrzyma(dz + new W3(0, -0.24, -2), dz + new W3(0, -0.24, 0.2), RodzajBroni.Km132) ? 1 : 0, 1, 1);
        p.Obroc(0, 0, 1.2);
        S("…lufy w górze: płyta odjechała", p.Zatrzyma(dz + new W3(0, -0.24, -2), dz + new W3(0, -0.24, -0.4), RodzajBroni.Km132) ? 1 : 0, 0, 0);
        // osłona strzelca ogonowego jedzie z wieżyczką
        var (td, tg) = RanyZalogi.CialoSiedzacy(new W3(0, 5.30, 23.415)); var brzuch = td + (tg - td) * 0.4;
        S("strzelec ogonowy, ogień z tyłu", Ranny(brzuch - tyl * 1.2, tyl, RodzajBroni.Km77, td, tg, p), 0, 0);
        p.Obroc(2, Math.PI + 1.2, 0);
        S("…wieżyczka obrócona w bok", Ranny(brzuch - tyl * 1.2, tyl, RodzajBroni.Km77, td, tg, p), 1, 1);
    }

    // ---------------- pomiar: ile ran wypada na przelot nad okrętem i na walkę z Zero (na żądanie: rany_pomiar) ----------------
    // Pierwsze uruchomienie zapisuje przebicia poszycia do pliku RANY_PLIK, następne tylko liczą rany (sekundy zamiast minut).
    static readonly string[] Zaloga = { "pilot", "copilot", "radio", "engineer", "turret_bow", "waist_L", "turret_tail" };

    public static void Pomiar(Geometria geo)
    {
        string plik = Environment.GetEnvironmentVariable("RANY_PLIK") ?? System.IO.Path.Combine(System.IO.Path.GetTempPath(), "rany_trafienia.csv");
        var c = System.Globalization.CultureInfo.InvariantCulture;
        if (!System.IO.File.Exists(plik))
        {
            using var f = new System.IO.StreamWriter(plik);
            void Zapisz(string co, int nr, System.Collections.Generic.List<(W3 Wlot, W3 Kier, RodzajBroni R)> l)
            {
                f.WriteLine($"{co};{nr};-1");
                foreach (var (w, k, r) in l) f.WriteLine(string.Join(";", co, nr, (int)r, w.X.ToString(c), w.Y.ToString(c), w.Z.ToString(c), k.X.ToString(c), k.Y.ToString(c), k.Z.ToString(c)));
            }
            foreach (bool uniki in new[] { false, true })
                for (int z = 1; z <= 12; z++) { ObronaTest.Zbior = new(); ObronaTest.PrzelotDoRan(geo, uniki, z * 101); Zapisz(uniki ? "okret_uniki" : "okret_prosto", z, ObronaTest.Zbior); }
            ObronaTest.Zbior = null;
            for (int z = 1; z <= 10; z++) Zapisz("zero_4min", z, WrogTest.TrafieniaDoRan(geo, z * 77));
            BotyCelnoscTest.Zbior = new(); int bl = WrogTest.Bledy; BotyCelnoscTest.Uruchom(geo); WrogTest.Bledy = bl;   // pięciu strzelców-botów się broni
            for (int z = 0; z < BotyCelnoscTest.Zbior.Count; z++) Zapisz("zero_4min_boty", z, BotyCelnoscTest.Zbior[z]);
            BotyCelnoscTest.Zbior = null;
        }
        // RANY_PANCERZ=0: jak przed 2026-12-26, bez płyt; wieżyczki stoją w spoczynku (dziób i grzbiet do przodu, ogon do tyłu)
        Pancerz.Wlaczony = Environment.GetEnvironmentVariable("RANY_PANCERZ") != "0"; var pancerz = new Pancerz();
        var dane = System.IO.File.ReadAllLines(plik).Select(x => x.Split(';')).ToArray();
        foreach (var gr in dane.GroupBy(x => x[0]))
        {
            var biegi = gr.GroupBy(x => x[1]).ToArray(); var los = new Random(11); const int Powt = 200;
            int traf = gr.Count(x => x.Length > 3); double ran = 0, ciezkich = 0, zab = 0, choc = 0, osob = 0, ciezko = 0, wykrw = 0; var kto = new double[Zaloga.Length]; var bron = new double[6];
            foreach (var b in biegi)
                for (int p = 0; p < Powt; p++)
                {
                    var zdr = Zaloga.Select(_ => new ZdrowieZalogi()).ToArray(); int tu = 0;
                    foreach (var x in b)
                    {
                        if (x.Length < 4) continue;
                        double D(int i) => double.Parse(x[i], c);
                        for (int i = 0; i < Zaloga.Length; i++)
                        {
                            if (zdr[i].Zabity) continue;
                            var (d, g, siedzi) = Cialo(geo, Zaloga[i]);
                            var (st, cz) = RanyZalogi.Skutek(new W3(D(3), D(4), D(5)), new W3(D(6), D(7), D(8)), (RodzajBroni)int.Parse(x[2]), d, g, los, siedzi, pancerz);
                            if (st == 0) continue;
                            tu++; kto[i]++; bron[int.Parse(x[2])]++; if (st >= 2) ciezkich++;
                            zdr[i].Zran(cz, st, true, los);
                        }
                    }
                    ran += tu; if (tu > 0) choc++; zab += zdr.Count(z => z.Zabity); osob += zdr.Count(z => z.Stopien > 0); ciezko += zdr.Count(z => z.Stopien == 2);
                    if (p < 20) foreach (var z in zdr) if (!z.Zabity) { for (int i = 0; i < 300 * 5 && !z.Zabity; i++) z.Krok(0.2, 1); if (z.Zabity) wykrw += Powt / 20.0; }   // 5 min po walce bez żadnego opatrunku
                }
            double n = biegi.Length * Powt;
            Console.WriteLine($"  {gr.Key}: przebić {(double)traf / biegi.Length:F1}, ran {ran / n:F2} (ciężkich {ciezkich / n:F2}) na 7 osób, na osobę {ran / n / Zaloga.Length:F2}; ktoś ranny w {100 * choc / n:F0}% przypadków, dana osoba w {100 * osob / n / Zaloga.Length:F0}% (stan ciężki {100 * ciezko / n / Zaloga.Length:F0}%); bez opatrunku po 5 min wykrwawionych {wykrw / n:F2}; od razu zabitych {zab / n:F2}");
            Sprzet(geo, biegi);
            Console.WriteLine($"     kto: {string.Join(", ", kto.Select((v, i) => $"{Zaloga[i]} {v / n:F2}"))}; broń: {string.Join(", ", bron.Select((v, i) => (v, i)).Where(t => t.v > 0).Select(t => $"{(RodzajBroni)t.i} {t.v / n:F2}"))}");
        }
    }

    /// <summary>Ile razy na przelot albo walkę psuje się sprzęt (te same przebicia, każdy bieg 40 razy na sprawnym samolocie).</summary>
    static void Sprzet(Geometria geo, IGrouping<string, string[]>[] biegi)
    {
        var c = System.Globalization.CultureInfo.InvariantCulture; const int Powt = 40; double nad = 0, odb = 0, rad = 0, zeg = 0, tab = 0, inst = 0;
        foreach (var b in biegi)
            for (int p = 0; p < Powt; p++)
            {
                var s = new Samolot(geo, 50000); var y = new Systemy { LosoweAwarie = false }; y.Losuj(p * 31 + 5);
                foreach (var x in b)
                    if (x.Length > 3) { double D(int i) => double.Parse(x[i], c); y.TrafienieWnetrza(s, new W3(D(3), D(4), D(5)), new W3(D(6), D(7), D(8)), (RodzajBroni)int.Parse(x[2])); }
                bool A(Awaria a) => y.Awarie.Contains(a);
                if (A(Awaria.LampaNadajnika)) nad++; if (A(Awaria.OdbiornikRadia)) odb++; if (A(Awaria.Radar)) rad++; if (y.RozbiteZegary != 0) zeg++;
                if (y.Meldunki.Any(m => m.Contains("tablica mechanika, przewody"))) tab++; inst += y.Instalacje.Count(i => i.Stan != StanInstalacji.Sprawna);
            }
        double n = biegi.Length * Powt / 100.0;
        Console.WriteLine($"     sprzęt zepsuty w % przypadków: nadajnik {nad / n:F0}, odbiorniki {odb / n:F0}, radar {rad / n:F0}, zegary mechanika {zeg / n:F0}, przewody jego tablicy {tab / n:F0}; uszkodzonych instalacji {inst / n / 100:F2}");
    }

    static (W3 Dol, W3 Gora, bool Siedzi) Cialo(Geometria geo, string kto)
    {
        var p = geo.Stanowiska.TryGetValue(kto, out var st) ? st : geo.Siedziska[kto];
        if (kto.StartsWith("waist")) { var (a, b) = RanyZalogi.Cialo(new W3(p[0], p[1] + 1.37 - 1.62, p[2])); return (a, b, false); }
        var (d, g) = RanyZalogi.CialoSiedzacy(new W3(p[0], p[1] + (geo.Stanowiska.ContainsKey(kto) ? 0 : 0.78), p[2])); return (d, g, true);
    }

    /// <summary>Upadki i obicia nietrzymającej się załogi przy różnej pogodzie: 8 lotów po 2 min na wysokości 900 m, pilot trzyma prosto i poziomo.</summary>
    public static void Burza(Geometria geo)
    {
        const double Dt = 1.0 / 120; const int Lotow = 8, Minut = 2;
        var miejsca = new[] { ("pokład lotniczy", new W3(0, 2.25, 4.6)), ("burty", new W3(0, 1.05, 14.4)), ("tunel ogonowy", new W3(0, 3.6, 21.5)) };
        var wn = new Wnetrze(geo.Wnetrze);
        foreach (var rp in new[] { RodzajPogody.Szkwaly, RodzajPogody.Burza })
        {
            Pogoda.Ustaw(rp, 5);
            var upadki = new double[Lotow, 3]; var uderzen = new double[Lotow, 3]; var rany = new double[Lotow, 3]; var ciezkie = new double[Lotow, 3]; var maks = new double[Lotow, 3];
            System.Threading.Tasks.Parallel.For(0, Lotow, n =>
            {
                var s = new Samolot(geo, 50000); s.Wiatr.PredkoscKt = Pogoda.WiatrKt; s.Wiatr.Turbulencja = Pogoda.Turb; s.Wiatr.ZKierunku = Pogoda.WiatrZ;
                s.UstawWPowietrzu(new W3(n * 9000, 900, n * -7000), 0, 130);
                var p = new PostawaZalogi[3]; var st = new W3[3]; double calka = 0; var los = new Random(n);
                for (int k = 0; k < 3; k++) { p[k] = new PostawaZalogi(); st[k] = miejsca[k].Item2; }
                for (int i = 0; i < 120 * (60 * Minut + 5); i++)
                {
                    s.Q.Katy(out _, out double poch, out double prze);
                    double cel = Math.Clamp(3 + 0.04 * (900 - s.Poz.Y) - 0.5 * s.Vy, -4, 9);
                    calka = Math.Clamp(calka + 0.03 * (cel - poch / Jedn.Deg) * Dt, -0.6, 0.6);
                    s.Ster.Pochylenie = Math.Clamp(0.12 * (cel - poch / Jedn.Deg) + calka - 2.0 * s.Om.X, -1, 1);
                    s.Ster.Przechylenie = Math.Clamp(-1.5 * prze + 0.8 * s.Om.Z, -1, 1); s.Ster.Kierunek = Math.Clamp(3 * s.Beta, -1, 1);
                    for (int k = 0; k < 2; k++) s.Ster.Przepustnica[k] = Math.Clamp(0.55 + 0.03 * (130 - s.IasKt), 0.2, 1);
                    s.Krok(Dt);
                    if (i < 600) continue;
                    var f = PostawaZalogi.Sila(s.SilaWlasciwa, s.Q);
                    for (int k = 0; k < 3; k++)
                    {
                        if (p[k].S == PostawaZalogi.Stan.Leci) st[k] = p[k].KrokLotu(Dt, f, s.Om, s.Eps, s.SrodekMasyModelu, wn);
                        else
                        {   // jak w grze: zataczanie i ślizg z kolizjami
                            var (dx, ds) = p[k].Krok(Dt, PostawaZalogi.Odczuwana(f, s.Om, s.Eps, st[k] + new W3(0, 1, 0) - s.SrodekMasyModelu), false, st[k], wn);
                            var (x, h, z) = wn.Ruch(st[k].X, st[k].Y, st[k].Z, dx, ds);
                            p[k].Zatrzymane(dx != 0 && Math.Abs(x - st[k].X) < Math.Abs(dx) * 0.5, ds != 0 && Math.Abs(z - st[k].Z) < Math.Abs(ds) * 0.5);
                            st[k] = new W3(x, h, z);
                        }
                        double v = p[k].OstatnieUderzenie; p[k].OstatnieUderzenie = 0;
                        if (v <= 0) continue;
                        uderzen[n, k]++; maks[n, k] = Math.Max(maks[n, k], v);
                        for (int q = 0; q < 200; q++) { int r = RanyZalogi.Uderzenie(v, los); if (r >= 1) rany[n, k] += 1 / 200.0; if (r >= 2) ciezkie[n, k] += 1 / 200.0; }
                    }
                }
                for (int k = 0; k < 3; k++) upadki[n, k] = p[k].Upadki;
            });
            for (int k = 0; k < 3; k++)
            {
                double Sr(double[,] a) => Enumerable.Range(0, Lotow).Sum(n => a[n, k]) / (Lotow * Minut) * 10;
                Console.WriteLine($"  {rp}, {miejsca[k].Item1}: na 10 min upadków {Sr(upadki):F1}, uderzeń {Sr(uderzen):F1} (najmocniejsze {Enumerable.Range(0, Lotow).Max(n => maks[n, k]):F1} m/s), obić {Sr(rany):F2}, w tym ciężkich {Sr(ciezkie):F2}");
            }
        }
        Pogoda.Ustaw(RodzajPogody.Pogodnie, 1944, false);
    }
}
