// Atole Marshalla (Sim/Atole.cs): dane, rzut, laguna bazy, tłumienie fal, rafa i ląd pod kadłubem.
using System;
using System.Diagnostics;
using Mariner.Sim;

static class AtoleTest
{
    public static int Bledy;
    static void Spr(string co, bool ok) { if (!ok) Bledy++; Console.WriteLine($"  [{(ok ? "OK" : "!!")}] {co}"); }

    public static void Uruchom(Geometria geo)
    {
        if (!Atole.WczytajZPliku()) { Spr("assets/swiat/atole.bin wczytany", false); return; }
        try { Testy(geo); }
        finally { Atole.Wyczysc(); }
    }

    static void Testy(Geometria geo)
    {
        int lad = 0, rafa = 0, lag = 0;
        foreach (var p in Atole.Poligony) { if (p.Rodzaj == RodzajTerenu.Lad) lad++; else if (p.Rodzaj == RodzajTerenu.Rafa) rafa++; else lag++; }
        Console.WriteLine($"  atole {Atole.Lista.Length}, poligony: ląd {lad}, rafa {rafa}, laguny {lag}");
        Spr("ponad 30 atoli", Atole.Lista.Length >= 30);
        // rzut: tam i z powrotem; odległości między atolami jak na mapie
        var (la, lo) = Atole.NaGeo(-443800, -219900);
        var (x, z) = Atole.ZGeo(la, lo);
        Spr($"rzut odwracalny ({la:F3}° N, {lo:F3}° E)", Math.Abs(x + 443800) < 0.5 && Math.Abs(z + 219900) < 0.5);
        Atol A(string n) => Array.Find(Atole.Lista, a => a.Nazwa == n)!;
        double Odl(Atol a, Atol b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z)) / 1852;
        double mk = Odl(A("MAJURO"), A("KWAJALEIN")), ma = Odl(A("MAJURO"), A("ARNO")), mm = Odl(A("MAJURO"), A("MALOELAP"));
        Console.WriteLine($"  Majuro–Kwajalein {mk:F0} Mm, Majuro–Arno {ma:F0} Mm, Majuro–Maloelap {mm:F0} Mm");
        Spr("Majuro–Kwajalein ok. 260–290 Mm (środki atoli)", mk > 250 && mk < 295);
        Spr("Arno tuż na wschód od Majuro (< 40 Mm)", ma < 40);
        Spr("stan 1944: Majuro i Kwajalein USA, Maloelap i Wotje Japonia",
            A("MAJURO").Stan == StanAtolu.Usa && A("KWAJALEIN").Stan == StanAtolu.Usa && A("MALOELAP").Stan == StanAtolu.Japonia && A("WOTJE").Stan == StanAtolu.Japonia);
        // baza
        Spr("start bazy w lagunie Majuro", Atole.Rodzaj(0, 0) == RodzajTerenu.Laguna);
        Spr("tender w lagunie", Atole.Rodzaj(Misja.PozTenderaX, Misja.PozTenderaZ) == RodzajTerenu.Laguna);
        Spr("rozbieg 2 km pod wiatr (na 070°) bez rafy i lądu", !Atole.Przeszkoda(0, 0, 2000 * Math.Sin(70 * Jedn.Deg), -2000 * Math.Cos(70 * Jedn.Deg)));
        // fale: laguna spokojniejsza od otwartego morza
        double Rms(double px, double pz) { double s = 0; for (int i = 0; i < 400; i++) { double h = Ocean.Wysokosc(px, pz, i * 0.37); s += h * h; } return Math.Sqrt(s / 400); }
        double rl = Rms(0, 0), ro = Rms(0, 40000);
        Console.WriteLine($"  fala RMS: laguna {rl:F2} m, ocean (40 km na S) {ro:F2} m");
        Spr("ocean 40 km na S od bazy to otwarte morze", Atole.Rodzaj(0, 40000) == RodzajTerenu.Ocean);
        Spr("w lagunie fala ≤ 35 % oceanu", rl < 0.35 * ro);
        // koszt zapytań (fizyka wody woła je setki razy na krok)
        var sw = Stopwatch.StartNew(); int n = 0;
        for (int i = 0; i < 200000; i++) if (Atole.Rodzaj(i % 3000 - 1500, (i / 3000) * 20 - 600) == RodzajTerenu.Lad) n++;
        double us = sw.Elapsed.TotalMilliseconds * 1000 / 200000;
        Console.WriteLine($"  Rodzaj(): {us:F3} µs/zapytanie (z rastrowaniem kafli)");
        Spr("zapytanie o teren < 1 µs średnio", us < 1.0);
        // rafa: z laguny bazy na południe do rafy południowego brzegu Majuro
        double zr = 0; while (zr < 20000 && Atole.Rodzaj(0, zr) == RodzajTerenu.Laguna) zr += 5;
        var tr = Atole.Rodzaj(0, zr);
        Console.WriteLine($"  na S od bazy: {tr} po {zr:F0} m");
        Spr("pierścień atolu na S od bazy (rafa albo ląd)", tr is RodzajTerenu.Rafa or RodzajTerenu.Lad);
        // samolot płynie 10 kt w stronę brzegu: osiada, dno rozdarte
        var s = new Samolot(geo, 48000); s.Wiatr.Turbulencja = 0; s.Wiatr.PredkoscKt = 0;
        var y = new Systemy { LosoweAwarie = false };
        s.UstawNaWodzie(new W3(0, 0, zr - 120), 180 * Jedn.Deg);
        foreach (var si in s.Silniki) si.Pracuje = false;
        for (int i = 0; i < 120 * 2; i++) { y.Krok(1.0 / 120, s); s.Krok(1.0 / 120); }
        bool osiadl = false; double maxF = 0, z0 = s.Poz.Z;
        for (int i = 0; i < 120 * 40; i++)
        {
            if (!osiadl) s.V = new W3(0, s.V.Y, 10 * Jedn.Kt);   // płynie 10 kt (jak na silnikach), do pierwszego oparcia
            y.Krok(1.0 / 120, s); s.Krok(1.0 / 120); osiadl |= s.NaMieliznie; maxF = Math.Max(maxF, s.SilaDna);
        }
        Console.WriteLine($"  przebyta droga {s.Poz.Z - z0:F0} m, z = {s.Poz.Z:F0} ({Atole.Rodzaj(s.Poz.X, s.Poz.Z)})");
        double przeciek = 0; foreach (var p in y.Przeciek) przeciek = Math.Max(przeciek, p);
        Console.WriteLine($"  wejście na brzeg 10 kt: mielizna {osiadl} ({s.TerenKontaktu}), nacisk max {maxF / 1000:F0} kN, prędkość po 40 s {s.V.Dl / Jedn.Kt:F1} kt, przeciek {przeciek:F0} L/s");
        Spr("kadłub osiada na rafie/brzegu", osiadl);
        Spr("samolot zatrzymany przez dno (< 2 kt)", s.V.Dl < 2 * Jedn.Kt);
        Spr("koral rozdarł dno (przeciek)", przeciek > 0);
        Spr("siły skończone", double.IsFinite(s.Poz.Y) && s.Poz.Y > -5 && s.Poz.Y < 10);
    }
}
