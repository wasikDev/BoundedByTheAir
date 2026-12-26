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

        RejsTest();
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
