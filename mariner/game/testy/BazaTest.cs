// Baza na lądzie (Sim/BazaLadowa.cs) i odprawa (Sim/Odprawa.cs): podłogi, ściany, przejście z baraku do motorówki, treść.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mariner.Sim;

static class BazaTest
{
    public static int Bledy;
    static void Spr(string co, bool ok) { if (!ok) Bledy++; Console.WriteLine($"  [{(ok ? "OK" : "!!")}] {co}"); }

    public static void Uruchom(Geometria geo)
    {
        Spr("bez atoli nie ma bazy", !BazaLadowa.Jest && !BazaLadowa.WBaraku(W3.Zero) && !BazaLadowa.PrzyLodzi(W3.Zero));
        if (!Atole.WczytajZPliku()) { Spr("assets/swiat/atole.bin wczytany", false); return; }
        try { Testy(geo); }
        finally { Atole.Wyczysc(); }
    }

    static void Testy(Geometria geo)
    {
        var p0 = BazaLadowa.Poczatek; Console.WriteLine($"  początek bazy {p0.X:F0}; {p0.Z:F0}");
        Spr("baza na Darrit", BazaLadowa.Jest && p0.X > 1500 && p0.X < 4000);
        double? H(double x, double z, double y) => BazaLadowa.Wysokosc(p0.X + x, p0.Z + z, y);
        Spr("podłoga baraku, molo, pomost", H(80.2, 40, 2.75) == 2.75 && H(0, 60, 2.6) == 2.6 && H(-19, 63, 0.95) == 0.95);
        Spr($"grunt przed barakiem na wysokość kroku od podłogi ({H(74, 40, 2.6):F2} m)", H(74, 40, 2.6) is double g && Math.Abs(g - 2.62) < 0.4);

        var gora = new PowierzchniaGory(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "../../../../assets/samolot/PBM3D_gora.bin")));
        var poza = new PozaSamolotem(gora, geo, new Wnetrze(geo.Wnetrze)) { Lad = Atole.WysokoscDna }; var r = new Rama(W3.Zero, Kw.ZKatow(0, 0, 0), W3.Zero, W3.Zero);
        // idzie do punktu (układ bazy); zwraca, czy doszedł w czasie
        bool Idz(double x, double z, bool bieg, double limit = 60, double blisko = 0.35)
        {
            for (double t = 0; t < limit; t += 1 / 60.0)
            {
                var b = BazaLadowa.Lokalnie(poza.Swiat); double dx = x - b.X, dz = z - b.Z, d = Math.Sqrt(dx * dx + dz * dz);
                if (d < blisko) return true;
                poza.Krok(1 / 60.0, r, new W3(dx / d, 0, dz / d), false, bieg, 1, (_, _) => 0);
                if (poza.S != PozaSamolotem.Stan.NaLadzie) return false;
            }
            return false;
        }
        poza.PostawNaLadzie(BazaLadowa.Swiat(BazaLadowa.StartGracza), r);
        Spr("start w baraku", BazaLadowa.WBaraku(poza.Swiat));
        Spr("ściana baraku zatrzymuje", !Idz(80.2, 46, false, 4) && BazaLadowa.WBaraku(poza.Swiat));
        poza.PostawNaLadzie(BazaLadowa.Swiat(BazaLadowa.StartGracza), r);
        bool doszedl = true;
        foreach (var (x, z) in new[] { (78.6, 40.0), (74.5, 40.0), (70.0, 45.0), (64.5, 58.5), (58.0, 60.0), (-10.0, 60.0), (-12.9, 61.5), (-12.9, 63.0), (-17.5, 63.0) })
        {
            bool ok = Idz(x, z, false); var b = BazaLadowa.Lokalnie(poza.Swiat);
            if (!ok) Console.WriteLine($"  utknął przed ({x}; {z}): {b.X:F1}; {b.Y:F2}; {b.Z:F1}, stan {poza.S}");
            else Console.WriteLine($"  ({x}; {z}): {b.X:F1}; {b.Y:F2}; {b.Z:F1}");
            doszedl &= ok;
        }
        Spr("z baraku ścieżką i molem do pomostu na piechotę", doszedl);
        Spr("na pomoście przy motorówce", BazaLadowa.PrzyLodzi(poza.Swiat) && Math.Abs(poza.Swiat.Y - 0.95) < 0.1);
        Spr("na górze mola motorówka jeszcze nie w zasięgu", !BazaLadowa.PrzyLodzi(BazaLadowa.Swiat(new W3(-19, 2.6, 61))));
        poza.PostawNaLadzie(BazaLadowa.Swiat(new W3(-50, 2.6, 60)), r);
        Idz(-50, 40, true, 4); Spr("z krawędzi mola się nie spada", poza.S == PozaSamolotem.Stan.NaLadzie && Math.Abs(poza.Swiat.Y - 2.6) < 0.05);
        poza.PostawNaLadzie(BazaLadowa.Swiat(new W3(-10.9, 2.6, 60)), r); Idz(-10.9, 66, true, 4); Spr("ani odepchnięty przez pachołek", poza.S == PozaSamolotem.Stan.NaLadzie && poza.Swiat.Y > 2.5);
        Spr("palmy nie rosną na drodze i w baraku", BazaLadowa.BezRoslin(p0.X + 84, p0.Z + 40, 1) && BazaLadowa.BezRoslin(p0.X + 60, p0.Z + 60, 1));

        // wnętrza: wejście drzwiami z drogi i dojście w głąb każdego budynku, wyjście, ściany
        foreach (var (nazwa, trasa) in new (string, (double X, double Z)[])[]
        {
            ("barak załogi", new[] { (97.5, 60.0), (100.0, 60.0), (109.0, 60.0), (109.4, 61.3), (111.8, 61.2) }),
            ("mesa", new[] { (97.5, -10.0), (100.0, -10.0), (107.6, -10.0), (107.7, -11.7), (109.6, -11.7), (110.0, -10.3) }),
            ("barak meteo", new[] { (97.5, -22.0), (100.0, -22.0), (107.0, -22.0), (107.2, -20.7), (111.8, -20.8) }),
            ("spadochroniarnia", new[] { (97.5, -34.0), (99.4, -33.9), (102.0, -33.5), (108.6, -34.0), (109.2, -34.5), (110.2, -34.4), (110.4, -33.6), (111.9, -33.5) }),
            ("biuro kapitana portu", new[] { (36.5, 32.0), (39.6, 32.0), (42.0, 32.0), (45.8, 32.0), (45.0, 30.5) }),
        })
        {
            poza.PostawNaLadzie(BazaLadowa.Swiat(new W3(trasa[0].X, 2.55, trasa[0].Z)), r); bool ok = true;
            for (int k = 0; k < 2 && ok; k++)
            {   // tam i z powrotem
                foreach (var (x, z) in k == 0 ? trasa : trasa.Reverse()) if (!Idz(x, z, false, 20)) { var b = BazaLadowa.Lokalnie(poza.Swiat); Console.WriteLine($"  {nazwa}: utknął przed ({x}; {z}): {b.X:F2}; {b.Y:F2}; {b.Z:F2}"); ok = false; break; }
                if (k == 0) ok &= BazaLadowa.WeWnetrzu(poza.Swiat) && BazaLadowa.PoCzym(poza.Swiat, 0) == BazaLadowa.Podloze.Deski;
            }
            Spr($"{nazwa}: wejście, przejście i wyjście", ok && !BazaLadowa.WeWnetrzu(poza.Swiat));
        }
        poza.PostawNaLadzie(BazaLadowa.Swiat(new W3(109, 2.75, -22)), r); Idz(109, -28, true, 4); Spr("ściana wnętrza zatrzymuje", BazaLadowa.WeWnetrzu(poza.Swiat));
        var podl = new (double X, double Y, double Z, BazaLadowa.Podloze P)[] { (80.2, 2.75, 40, BazaLadowa.Podloze.Deski), (0, 2.6, 60, BazaLadowa.Podloze.Deski), (30, 2.6, 0, BazaLadowa.Podloze.Beton), (97.5, 2.54, 20, BazaLadowa.Podloze.Koral), (105, 2.5, 20, BazaLadowa.Podloze.Trawa) };
        Spr("podłoże: " + string.Join(", ", podl.Select(q => BazaLadowa.PoCzym(BazaLadowa.Swiat(new W3(q.X, q.Y, q.Z)), 0))), podl.All(q => BazaLadowa.PoCzym(BazaLadowa.Swiat(new W3(q.X, q.Y, q.Z)), 0) == q.P));
        // siedzenie: do każdego miejsca da się dojść (obok jest wolne miejsce do stania), a wstaje się tam, skąd się usiadło
        int zle = 0, nr = -1;
        foreach (var q in BazaLadowa.Siedzenia)
        {
            nr++; bool jest = false; var s = BazaLadowa.Swiat(q.Poz);
            for (int i = 0; i < 24 && !jest; i++) for (double d = .4; d < BazaLadowa.ZasiegSiedzenia && !jest; d += .1)
            {
                double x = s.X + d * Math.Cos(i * Math.PI / 12), z = s.Z + d * Math.Sin(i * Math.PI / 12); var (x1, z1) = BazaLadowa.Krok(x, z, s.Y, 0, 0);
                jest = Math.Abs(x1 - x) + Math.Abs(z1 - z) < 1e-6 && Math.Abs((BazaLadowa.Wysokosc(x, z, s.Y) ?? -9) - s.Y) < .3;
            }
            if (!jest) { zle++; Console.WriteLine($"  miejsce {nr} ({q.Poz.X:F2}; {q.Poz.Z:F2}) niedostępne"); }
        }
        Spr($"miejsca do siedzenia: {BazaLadowa.Siedzenia.Count}, niedostępne {zle}", zle == 0 && BazaLadowa.Siedzenia.Count is > 60 and < 500);
        poza.PostawNaLadzie(BazaLadowa.Swiat(new W3(79.4, 2.75, 41.6)), r); var skad = poza.Swiat; int ms = BazaLadowa.SiedzenieObok(poza.Swiat, new W3(1, 0, 0));
        bool siadl = poza.Usiadz(ms); for (int i = 0; i < 60; i++) poza.Krok(1 / 60.0, r, W3.Zero, false, false, 1, (_, _) => 0);
        Spr($"siada na ławce ({ms}), oczy {poza.OczyNadStopami(1.62, .67):F2} m", siadl && poza.Kod(false) == PozaSamolotem.KodSiedzi && Math.Abs(poza.OczyNadStopami(1.62, .67) - 1.22) < .03 && BazaLadowa.WBaraku(poza.Swiat));
        for (int i = 0; i < 40; i++) poza.Krok(1 / 60.0, r, i < 3 ? new W3(1, 0, 0) : W3.Zero, false, false, 1, (_, _) => 0);
        Spr("wstaje tam, gdzie stał", poza.Siedzi < 0 && (poza.Swiat - skad).Dl < .05 && poza.OczyNadStopami(1.62, .67) == 1.62);
        Spr("z miejsca przy wejściu nie da się usiąść", BazaLadowa.SiedzenieObok(BazaLadowa.Swiat(new W3(78, 2.75, 40)), new W3(1, 0, 0)) < 0);

        RejsTest();
        PowrotTest();
        OficerPoLocieTest();
        var z0 = Odprawa.Zdania(35, 160, 2, RodzajPogody.Szkwaly, 70, 14, 6 * 3600);
        foreach (var z in z0) Console.WriteLine($"  {z.Czas,5:F1} s [{z.Wskazuje}] {z.Tekst}");
        double suma = z0.Sum(z => z.Czas);
        Spr($"odprawa trwa {suma:F0} s (40–120)", suma is > 40 and < 120);
        Spr("w treści sektor, wiatr i IFF", z0.Any(z => z.Tekst.Contains("035")) && z0.Any(z => z.Tekst.Contains("070 stopni")) && z0.Any(z => z.Tekst.Contains("tryb 2")));
        // głos oficera: każdy rozkaz, jaki może wylosować Misja, ma komplet nagrań
        string kat = Path.Combine(AppContext.BaseDirectory, "../../../../assets/audio/glosy/oficer/"); var brak = new SortedSet<string>(); int nieme = 0, ile = 0;
        for (int nam = 0; nam <= 360; nam += 10) for (int km = 70; km <= 110; km += 10) for (int i = 0; i < 4; i++)
            foreach (var z in Odprawa.Zdania(nam, km, 1 + i, (RodzajPogody)i, nam, 4 + i * 11, i * 6 * 3600))
            { ile++; if (z.Glos.Length == 0) nieme++; foreach (var n in z.Glos) if (!File.Exists(kat + n + ".ogg")) brak.Add(n); }
        Spr($"głos oficera: {ile} zdań, bez głosu {nieme}, brakujące nagrania: {(brak.Count == 0 ? "brak" : string.Join(" ", brak))}", nieme == 0 && brak.Count == 0);
        Spr("tablica mieści się (≤ 8 wierszy po 33 znaki)", Odprawa.Tablica(35, 160, 2, RodzajPogody.Szkwaly, 70, 14).Split('\n') is { Length: <= 8 } w && w.All(q => q.Length <= 33));
    }

    /// <summary>Po misji samolot kotwiczy gdziekolwiek przy tenderze: łódź po załogę i z powrotem do mola (prawdziwe miejsca, każdy wiatr).</summary>
    static void PowrotTest()
    {
        var los = new Random(5); int ile = 0, wolne = 0, skoki = 0, zly = 0; double minWoda = 1e9, minOdst = 1e9, minTender = 1e9, maxCzas = 0, minCzas = 1e9, maxZwrot = 0, maxMolo = 0, maxStart = 0, maxKoniec = 0;
        for (int i = 0; i < 150; i++)
        {
            double wz = los.NextDouble() * 360, a = los.NextDouble() * 2 * Math.PI, od = 150 + los.NextDouble() * (Misja.PromienKotwiczenia - 150);
            var nos = BazaLadowa.Lokalnie(new W3(Misja.PozTenderaX + Math.Sin(a) * od, 0, Misja.PozTenderaZ + Math.Cos(a) * od));
            if (i % 5 == 0) nos = Laguna.Samolot;
            var sw = BazaLadowa.Swiat(nos); if (Atole.WysokoscDna(sw.X, sw.Z) is > -3) continue;   // tu samolot nie zakotwiczy
            var kad = Laguna.Kadluby(wz); if (kad.Any(q => (nos - Laguna.Rzut(nos, q.A, q.B)).Dl < 60)) continue;
            ile++; var f = Laguna.Kierunek(wz); var cel = nos - f * 14.3 + new W3(f.Z, 0, -f.X) * (1.14 + Rejs.Obok);
            var tam = new Rejs(wz, cel, wz); var r = new Rejs(wz, cel, wz, powrot: true);
            if (!r.Wolna) continue;
            wolne++; if (!tam.Wolna) zly++;
            maxStart = Math.Max(maxStart, (r.Poz - cel).Dl + 0.05 * Math.Abs(Math.IEEERemainder(r.Kurs - wz - 180, 360)));
            double t = 0; var p = r.Poz;
            for (; t < 1200 && !r.Doplynal; t += 0.05)
            {
                r.UstawCel(cel, wz); r.Krok(0.05); if ((r.Poz - p).Dl > 1) skoki++; p = r.Poz; var s = BazaLadowa.Swiat(p);
                if (Math.Abs(r.Zwrot) > 30 && r.Zostalo > 20 && Environment.GetEnvironmentVariable("BZ") != null) Console.WriteLine($"ZW {i} wz {wz:F0} nos {nos.X:F0};{nos.Z:F0} s {r.S:F0}/{r.Dlugosc:F0} v {r.V:F1} zw {r.Zwrot:F0} poz {p.X:F0};{p.Z:F0}"); if (r.Zostalo > 20) maxZwrot = Math.Max(maxZwrot, Math.Abs(r.Zwrot)); else maxMolo = Math.Max(maxMolo, Math.Abs(r.Zwrot));
                if (r.Zostalo > 130) minWoda = Math.Min(minWoda, -(Atole.WysokoscDna(s.X, s.Z) ?? -9));
                for (int k = 0; k < kad.Count; k++) { double d = (p - Laguna.Rzut(p, kad[k].A, kad[k].B)).Dl; if (k == kad.Count - 1) minTender = Math.Min(minTender, d); else minOdst = Math.Min(minOdst, d - (kad[k].Okret ? 6 : 18)); }
            }
            maxCzas = Math.Max(maxCzas, t); minCzas = Math.Min(minCzas, t); maxKoniec = Math.Max(maxKoniec, (r.Poz - BazaLadowa.Lodz).Dl);
        }
        Spr($"powrót: wolna droga w {wolne} z {ile} miejsc (≥ 95 %), tam i z powrotem tak samo", wolne >= ile * 0.95 && ile > 60 && zly == 0);
        Spr($"powrót trwa {minCzas:F0}–{maxCzas:F0} s (≤ 420), bez skoków", maxCzas < 420 && skoki == 0);
        Spr($"powrót: woda {minWoda:F1} m, odstęp od okrętów i skrzydeł {minOdst:F0} m, od osi tendera {minTender:F0} m, zwrot {maxZwrot:F0}°/s (przy pomoście {maxMolo:F0})", minWoda > 1.2 && minOdst >= 8 && minTender > 20 && maxZwrot < 30);
        Spr($"powrót: odbija od włazu dziobem do ogona ({maxStart:F2}), staje przy pomoście ({maxKoniec:F2})", maxStart < 0.4 && maxKoniec < 0.1);
    }

    static void OficerPoLocieTest()
    {
        string kat = Path.Combine(AppContext.BaseDirectory, "../../../../assets/audio/glosy/oficer/");
        var brak = OmowienieOficera.Kwestie.Keys.Where(n => !File.Exists(kat + n + ".ogg")).ToList();
        Spr($"omówienie: {OmowienieOficera.Kwestie.Count} kwestii, brakujące nagrania: {(brak.Count == 0 ? "brak" : string.Join(" ", brak))}", brak.Count == 0);
        RaportMisji R(Action<RaportMisji> co)
        {
            var r = new RaportMisji { Koncowy = true, CzasStartu = 90, CzasKontaktu = 2000, CzasMeldunku = 2200, Wykrycie = "radar", OdlWykryciaKm = 30, ZasiegRadaruKm = 38, Atak = StanAtaku.Zatopiony, WynikZameldowany = true,
                Przyziemienie = true, PrzyzVyFpm = 150, PrzyzG = 1.3, PrzyzPochDeg = 5, SektorNam = 230, SektorOdlKm = 90 };
            r.Zaloga.Add(("pilot", "Jan", 0)); r.Zaloga.Add(("mechanik", "Ola", 0)); co(r); return r;
        }
        void P(string co, RaportMisji r, string ma, string nieMa, RaportMisji.Ocena o)
        {
            r = RaportMisji.Rozpakuj(r.Pakuj())!; var g = OmowienieOficera.Zdania(r).SelectMany(z => z.Glos).ToList(); var tab = OmowienieOficera.Tablica(r).Split('\n');
            Console.WriteLine($"  {co}: {string.Join(" ", g)} | {r.Wynik()} | {RaportMisji.Slownie(r.OcenaLotu())}");
            Spr(co, ma.Split(' ').All(g.Contains) && !nieMa.Split(' ').Any(g.Contains) && r.OcenaLotu() == o && g.Count <= 10 && tab.Length <= 8 && tab.All(q => q.Length <= 33));
        }
        var BD = RaportMisji.Ocena.BardzoDobrze; var DB = RaportMisji.Ocena.Dobrze; var DST = RaportMisji.Ocena.Dostatecznie; var NDST = RaportMisji.Ocena.Niedostatecznie;
        P("lot wzorowy", R(_ => { }), "om_powrot om_zatopiony om_wodowanie_1 om_ocena_1 om_koniec", "om_wynik_radiem om_zabity om_ranni om_radio", BD);
        P("wynik niezameldowany", R(r => r.WynikZameldowany = false), "om_zatopiony om_wynik_radiem", "om_zabity", BD);
        P("zabity i ranny", R(r => { r.Zaloga.Add(("radio", "X", 3)); r.Zaloga.Add(("strzelec", "Y", 1)); }), "om_zabity om_ranni om_ocena_2", "om_zabici", DB);
        P("bez kontaktu", R(r => { r.CzasKontaktu = r.CzasMeldunku = -1; r.Wykrycie = ""; r.Atak = StanAtaku.Brak; }), "om_brak_kontaktu", "om_wynik_radiem om_bez_meldunku om_zaniechany", DST);
        P("bez meldunku, twarde wodowanie", R(r => { r.CzasMeldunku = -1; r.Atak = StanAtaku.Brak; r.PrzyzVyFpm = 650; r.PrzyzG = 2.8; }), "om_bez_meldunku om_wodowanie_3", "om_radio om_zaniechany", DST);
        P("późny meldunek, atak zaniechany", R(r => { r.CzasMeldunku = 4000; r.Atak = StanAtaku.Zaniechany; r.WynikZameldowany = false; }), "om_zaniechany om_radio", "om_wynik_radiem", DB);
        P("Dumbo, samolot pływa", R(r => { r.Awaryjne = true; r.WynikAwaryjny = "URATOWANI"; }), "om_dumbo om_na_morzu", "om_powrot om_wodowanie_1", BD);
        P("Dumbo, samolot zatonął", R(r => { r.Awaryjne = r.Zatonal = true; r.WynikAwaryjny = "URATOWANI"; r.KadlubRozbity = true; }), "om_dumbo om_samolot_stracony om_ocena_3", "om_na_morzu", DST);
        P("zatonęli", R(r => { r.Awaryjne = r.Zatonal = true; r.WynikAwaryjny = "ZATONĘLI"; }), "om_ocena_4", "om_dumbo", NDST);
        P("lot przerwany przed startem", R(r => { r.CzasStartu = r.CzasKontaktu = r.CzasMeldunku = -1; r.Przyziemienie = false; r.Atak = StanAtaku.Brak; }), "om_powrot om_koniec", "om_brak_kontaktu om_ocena_4", RaportMisji.Ocena.Brak);
    }

    /// <summary>Rejs motorówką dla każdego wiatru: głęboka woda, odstęp od kadłubów, gładki kurs, dobicie do włazu; do tego wolny rozbieg samolotu.</summary>
    static void RejsTest()
    {
        double minWoda = 1e9, minOdst = 1e9, minNasz = 1e9, maxZwrot = 0, maxCzas = 0, minCzas = 1e9, maxKoniec = 0, minRozbieg = 1e9, najOkret = 0; string gdzie = "";
        for (int wz = 0; wz < 360; wz += 10)
        {
            var kad = Laguna.Kadluby(wz); var f = Laguna.Kierunek(wz); var lewo = new W3(f.Z, 0, -f.X); var nos = Laguna.Samolot;
            var cel = nos - f * 14.3 + lewo * (1.14 + Rejs.Obok); var r = new Rejs(wz, cel, wz);
            // w połowie rejsu samolot obraca się na kotwicy o 6° i przesuwa o 3 m
            var f2 = Laguna.Kierunek(wz + 6); var lewo2 = new W3(f2.Z, 0, -f2.X); var nos2 = nos + new W3(2, 0, 2.2); var cel2 = nos2 - f2 * 14.3 + lewo2 * (1.14 + Rejs.Obok);
            double t = 0, okret = 1e9; var poprz = r.Poz;
            for (; t < 900 && !r.Doplynal; t += 0.05)
            {
                r.UstawCel(cel2, wz + 6); r.Krok(0.05);
                if ((r.Poz - poprz).Dl > 1) { Spr($"skok łodzi przy {r.S:F0} m", false); break; }
                poprz = r.Poz; var s = BazaLadowa.Swiat(r.Poz);
                if (r.S > 20) maxZwrot = Math.Max(maxZwrot, Math.Abs(r.Zwrot));
                if (r.S > 130) minWoda = Math.Min(minWoda, -(Atole.WysokoscDna(s.X, s.Z) ?? -9));
                foreach (var k in kad)
                {
                    double d = (r.Poz - Laguna.Rzut(r.Poz, k.A, k.B)).Dl - (k.Okret ? Laguna.SzerDd / 2 : 18); if (k.Okret) okret = Math.Min(okret, d);
                    if (d < minOdst) { minOdst = d; gdzie = $"wiatr {wz}, {r.Poz.X:F0}; {r.Poz.Z:F0}"; }
                }
                minNasz = Math.Min(minNasz, (r.Poz - Laguna.Rzut(r.Poz, nos2, nos2 - f2 * Laguna.DlPbm)).Dl);
            }
            if (wz is >= 40 and <= 120) najOkret = Math.Max(najOkret, okret); maxCzas = Math.Max(maxCzas, t); minCzas = Math.Min(minCzas, t);
            maxKoniec = Math.Max(maxKoniec, (r.Poz - cel2).Dl + Math.Abs(Math.IEEERemainder(r.Kurs - wz - 6, 360)) * 0.05);
            if (wz is >= 60 and <= 100) foreach (var k in kad) for (double u = 0; u < 1600; u += 20) { var q = nos + f * u; minRozbieg = Math.Min(minRozbieg, (q - Laguna.Rzut(q, k.A, k.B)).Dl); }
        }
        Spr($"rejs trwa {minCzas:F0}–{maxCzas:F0} s (120–300)", minCzas > 120 && maxCzas < 300);
        Spr($"głęboka woda za molem ({minWoda:F1} m)", minWoda > 1.2);
        Spr($"odstęp od okrętów i skrzydeł na bojach {minOdst:F0} m (≥ 8; {gdzie}), przy wiatrach 040–120 najbliższy niszczyciel nie dalej niż {najOkret:F0} m (≤ 60)", minOdst >= 8 && najOkret <= 60);
        Spr($"nie wpływa w samolot załogi (od osi {minNasz:F2} m)", minNasz > 2.6);
        Spr($"gładki kurs (najszybszy zwrot {maxZwrot:F0}°/s)", maxZwrot < 30);
        Spr($"staje przy włazie, burta w burtę (błąd {maxKoniec:F2})", maxKoniec < 0.1);
        var sam = BazaLadowa.Swiat(Laguna.Samolot); double tender = Math.Sqrt(Math.Pow(sam.X - Misja.PozTenderaX, 2) + Math.Pow(sam.Z - Misja.PozTenderaZ, 2));
        Spr($"samolot na głębokiej wodzie, tender {tender:F0} m, wolne {minRozbieg:F0} m po bokach rozbiegu przy wiatrach 060–100", Atole.Rodzaj(sam.X, sam.Z) == RodzajTerenu.Laguna && tender is > 400 and < 1200 && minRozbieg > 80);
    }
}
