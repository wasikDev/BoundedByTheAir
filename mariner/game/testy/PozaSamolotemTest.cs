// Wyjście na kadłub i skrzydło, pływanie (Sim/PozaSamolotem.cs) i łowienie (Sim/Wedkowanie.cs).
using System;
using System.IO;
using Mariner.Sim;

static class PozaSamolotemTest
{
    public static int Bledy;
    static void Spr(string co, bool ok) { if (!ok) Bledy++; Console.WriteLine($"  [{(ok ? "OK" : "!!")}] {co}"); }

    public static void Uruchom(Geometria geo)
    {
        var wn = new Wnetrze(geo.Wnetrze);
        var g = new PowierzchniaGory(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "../../../../assets/samolot/PBM3D_gora.bin")));
        // samolot na kotwicy: prawdziwe położenie na wodzie
        var sim = new Samolot(geo, 50000); sim.UstawNaWodzie(new W3(0, 0, 0), 0);
        foreach (var si in sim.Silniki) si.Pracuje = false;
        for (int i = 0; i < 120 * 5; i++) sim.Krok(1.0 / 120);
        var r = new Rama(sim.Poz, sim.Q, sim.SrodekMasyModelu, W3.Zero);
        double Woda(double x, double z) => 0;
        var p = new PozaSamolotem(g, geo, wn);
        foreach (var w in p.Wlazy) Console.WriteLine($"  {w.Nazwa}: wewn {w.Wewn.X:F2},{w.Wewn.Y:F2},{w.Wewn.Z:F2}  zewn {w.Zewn.X:F2},{w.Zewn.Y:F2},{w.Zewn.Z:F2}, {r.Swiat(w.Zewn).Y:F2} m nad wodą");
        Spr("siedem włazów", p.Wlazy.Count == 7);
        // z każdego miejsca, gdzie stoi się w drzwiach (do 1 m od otworu burtowego lub dziobowego), E musi łapać
        foreach (var w in p.Wlazy) if (w.DoWody)
        {
            int ile = 0, lapie = 0; double naj = 9; W3 zly = default;
            for (double x = -1.2; x <= 1.2; x += 0.05) for (double z = w.Zewn.Z - 1; z <= w.Zewn.Z + 1; z += 0.05)
            {
                if (wn.MiejsceDoStania(new W3(x, w.Wewn.Y, z)) is not W3 m || Math.Abs(m.X - x) > 1e-6 || Math.Abs(m.Z - z) > 1e-6) continue;
                double d = Math.Sqrt((x - w.Zewn.X) * (x - w.Zewn.X) + (z - w.Zewn.Z) * (z - w.Zewn.Z)); naj = Math.Min(naj, d);
                if (d > 1.0) continue;
                double kl = Math.Max(d, 0.01);
                ile++; if (p.WlazObok(m, new W3((w.Zewn.X - x) / kl, 0, (w.Zewn.Z - z) / kl)) == w) lapie++; else zly = m;
            }
            Console.WriteLine($"  {w.Nazwa}: najbliżej otworu staje się {naj:F2} m, miejsc do 1 m: {ile}, E łapie {lapie}, np. nie: {zly.X:F2},{zly.Y:F2},{zly.Z:F2}");
            Spr($"{w.Nazwa}: E działa wszędzie w drzwiach", ile > 0 && ile == lapie);
        }
        foreach (var w in p.Wlazy) if (w.DoWody) Spr($"{w.Nazwa}: środek 0,3–1,6 m nad wodą", r.Swiat(w.Zewn).Y is > 0.3 and < 1.6);
        var skrz = p.Wlazy.Find(w => w.Nazwa.Contains("skrzydło"))!;
        Spr("właz na skrzydło w zasięgu stojącego pod nim", p.WlazObok(skrz.Wewn) == skrz);

        const double Dt = 1.0 / 60;
        void Idz(W3 k, double s) { for (int i = 0; i < s * 60 && p.S != PozaSamolotem.Stan.Wewnatrz; i++) p.Krok(Dt, r, k, false, false, 1, Woda); }
        p.Wyjdz(skrz, r);
        Idz(new W3(1, 0, 0), 30);
        Console.WriteLine($"  po 30 s w prawo: x {p.M.X:F1} h {p.M.Y:F2} z {p.M.Z:F1}, {p.S}");
        Spr("dochodzi do końcówki skrzydła i zatrzymuje się na krawędzi", p.S == PozaSamolotem.Stan.Stoi && p.M.X > 16 && p.PrzyKrawedzi);
        Idz(new W3(0, 0, 1), 10);
        Spr("krawędź spływu też zatrzymuje", p.S == PozaSamolotem.Stan.Stoi);
        p.Krok(Dt, r, new W3(0, 0, 1), true, false, 1, Woda); double plusk = 0;
        for (int i = 0; i < 300; i++) { p.Krok(Dt, r, W3.Zero, false, false, 1, Woda); plusk = Math.Max(plusk, p.Plusk); }
        Console.WriteLine($"  skok ze skrzydła: uderzenie o wodę {plusk:F1} m/s, {p.S}, głowa {p.Swiat.Y:F2} m");
        Spr("skok ze skrzydła kończy się w wodzie, wypływa", p.S == PozaSamolotem.Stan.Plywa && plusk is > 5 and < 11 && Math.Abs(p.Swiat.Y) < 0.05);
        // powrót: płynie wprost do prawego włazu burtowego
        var bur = p.Wlazy.Find(w => w.Nazwa.StartsWith("prawy"))!; double t = 0;
        while (p.WlazObok(p.M) != bur && t < 60) { var d = r.Swiat(bur.Zewn) - p.Swiat; d.Y = 0; p.Krok(Dt, r, d * (1 / d.Dl), false, true, 1, Woda); t += Dt; }
        Console.WriteLine($"  dopłynął do włazu w {t:F0} s");
        Spr("dopływa do włazu burtowego i wchodzi", t < 30);
        var w0 = p.Wejdz(bur);
        Spr("w środku stoi na podłodze", wn.Podloga(w0.X, w0.Z, w0.Y) is double fl && Math.Abs(fl - w0.Y) < 0.05 && !p.Na);
        // skok przez burtę i próba przepłynięcia przez kadłub
        p.Wyjdz(bur, r); Idz(W3.Zero, 3);
        Spr("wyjście burtą = woda", p.S == PozaSamolotem.Stan.Plywa && p.M.X > 1.1);
        double minX = 99;
        for (int i = 0; i < 600; i++) { p.Krok(Dt, r, new W3(-1, 0, 0), false, true, 1, Woda); minX = Math.Min(minX, p.M.X); }
        Spr($"nie przepływa przez kadłub (x min {minX:F2})", minX > 0.9);
        // grzbiet kadłuba: od włazu za skrzydłem obok wieżyczki do ogona
        var tyl = p.Wlazy.Find(w => w.Nazwa.Contains("za skrzydłem"))!; p.Reset(); p.Wyjdz(tyl, r);
        Idz(new W3(1, 0, 0), 0.7); Idz(new W3(0, 0, 1), 2.5); Idz(new W3(-1, 0, 0), 0.6); Idz(new W3(0, 0, 1), 6);
        Console.WriteLine($"  grzbietem do tyłu: x {p.M.X:F2} z {p.M.Z:F1}");
        Spr("obok wieżyczki grzbietowej da się przejść do ogona", p.S == PozaSamolotem.Stan.Stoi && p.M.Z > 20);
        p.Reset(); p.Wyjdz(tyl, r); Idz(new W3(0, 0, -1), 4);
        Spr($"z grzbietu na skrzydło (z {p.M.Z:F1})", p.S == PozaSamolotem.Stan.Stoi && p.M.Z < 11);
        p.Krok(Dt, r with { V = new W3(0, 0, -10) }, W3.Zero, false, false, 1, Woda);
        Spr("ruszający samolot zrzuca stojącego", p.S == PozaSamolotem.Stan.Spada && p.Zrzucony);
        var ram = new Rama(new W3(100, 1, 50), Kw.Os(new W3(0, 1, 0), 0.7), sim.SrodekMasyModelu, W3.Zero); var mm = new W3(3, 4, 9);
        Spr("świat ↔ model odwracalne", (ram.Model(ram.Swiat(mm)) - mm).Dl < 1e-9);
        Spadochron(p, sim.SrodekMasyModelu, geo);
        Lowienie();
    }

    /// <summary>Wyjście w locie każdym włazem, spadanie, czasza, lądowanie w wodzie i na wysepce.</summary>
    static void Spadochron(PozaSamolotem p, W3 cm, Geometria geo)
    {
        const double Dt = 1.0 / 60; double Woda(double x, double z) => 0;
        // zwraca: prędkość tuż przed końcem, groźne uderzenie, największe przeciążenie [g], najmniejszy odstęp od osi kadłuba po minięciu ogona, czas
        (double Vy, double Ud, double G, double T, bool Czysto) Skok(WlazZalogi w, double h, double vSam, double pochylenie, double ciagnijPo)
        {
            var q = Kw.ZKatow(0, pochylenie * Jedn.Deg, 0); var v = q.Obroc(new W3(0, 0, -vSam)); var poz = new W3(0, h, 0);
            Rama R() => new(poz, q, cm, v);
            p.Reset(); p.Wyjdz(w, R()); double t = 0, vy = 0, g = 0; bool czysto = true;
            while (p.S == PozaSamolotem.Stan.Spada && t < 600)
            {
                vy = -p.V.Y; poz += v * Dt; if (poz.Y < 5) { v.Y = 0; poz.Y = 5; }
                p.Krok(Dt, R(), W3.Zero, false, false, 1, Woda); t += Dt;
                if (t > ciagnijPo) p.Pociagnij();
                // czasza nie może wyjść, dopóki skoczek jest przy samolocie
                if (p.CzasOtwarcia > 0 && p.CzasOtwarcia < 0.05 && p.M.Z < geo.Kadlub.Dlugosc && p.M.Z > -8 && Math.Abs(p.M.X) < 21 && p.M.Y is > -4 and < 13) czysto = false;
                g = Math.Max(g, p.PrzeciazenieLinek / Jedn.G);
            }
            return (vy, p.Uderzenie, g, t, czysto);
        }
        foreach (var w in p.Wlazy)
        {
            var s = Skok(w, 500, 65, 0, 0.1);
            Console.WriteLine($"  skok, {w.Nazwa}: {s.T:F0} s pod czaszą i w spadaniu, koniec {s.Vy:F1} m/s, szarpnięcie {s.G:F1} g, {p.S}");
            Spr($"{w.Nazwa}: w locie 126 kt spadochron ratuje, czasza po minięciu samolotu", p.S == PozaSamolotem.Stan.Plywa && s.Ud == 0 && s.Czysto && s.Vy is > 5 and < 8 && s.G is > 2 and < 15);
        }
        var burta = p.Wlazy.Find(w => w.Nazwa.StartsWith("prawy"))!; var dach = p.Wlazy[0];
        var nur = Skok(dach, 1000, 90, -40, 1); Spr($"z nurkującego samolotu też ({nur.Vy:F1} m/s)", nur.Ud == 0 && nur.Czysto);
        var bez = Skok(burta, 1000, 65, 0, 1e9); Spr($"bez spadochronu: {bez.Vy:F0} m/s, śmiertelne", bez.Vy is > 50 and < 60 && bez.Ud > 21);
        double hMin = 0; for (double h = 30; h <= 300 && hMin == 0; h += 10) if (Skok(burta, h, 65, 0, 0.5) is { Ud: 0, Vy: < 9 }) hMin = h;
        Console.WriteLine($"  najniższy bezpieczny skok w locie poziomym: ok. {hMin:F0} m");
        Spr("najniższa bezpieczna wysokość 40–150 m", hMin is >= 40 and <= 150);
        // wiatr niesie skoczka
        p.Wiatr = _ => new W3(8, 0, 0); Skok(burta, 700, 65, 0, 1); Spr($"wiatr 8 m/s znosi ({p.Swiat.X:F0} m)", p.Swiat.X > 500); p.Wiatr = _ => W3.Zero;
        // wysepka: ląduje na nogach, schodzi do wody, płynie i wraca na brzeg
        p.Lad = (x, z) => x < 200 ? 2 : x < 230 ? 2 - (x - 200) * 0.1 : null;
        var l = Skok(burta, 300, 65, 0, 1); Spr("na wysepce staje na nogach bez rany", p.S == PozaSamolotem.Stan.NaLadzie && l.Ud == 0 && Math.Abs(p.Swiat.Y - 2) < 0.01);
        var ram = new Rama(new W3(5000, 300, 0), Kw.ZKatow(0, 0, 0), cm, W3.Zero); double tt = 0;
        while (p.S == PozaSamolotem.Stan.NaLadzie && tt < 400) { p.Krok(Dt, ram, new W3(1, 0, 0), false, false, 1, Woda); tt += Dt; }
        Spr($"z plaży wchodzi do wody (x {p.Swiat.X:F0})", p.S == PozaSamolotem.Stan.Plywa && p.Swiat.X is > 225 and < 235);
        for (int i = 0; i < 60 * 20 && p.S == PozaSamolotem.Stan.Plywa; i++) p.Krok(Dt, ram, new W3(-1, 0, 0), false, true, 1, Woda);
        Spr("i wraca na brzeg", p.S == PozaSamolotem.Stan.NaLadzie); p.Lad = (_, _) => null;
        // kołowanie i praca silników nie blokują wyjścia; stoi na skrzydle do ok. 15 kt
        var kol = new Rama(new W3(0, 2, 0), Kw.ZKatow(0, 0, 0), cm, new W3(0, 0, -5)); var sk = p.Wlazy.Find(w => w.Nazwa.Contains("skrzydło"))!;
        p.Reset(); p.Wyjdz(sk, kol); p.Krok(Dt, kol, W3.Zero, false, false, 1, Woda); Spr("przy kołowaniu 10 kt stoi na skrzydle", p.S == PozaSamolotem.Stan.Stoi);
        p.Reset();
    }

    static void Lowienie()
    {
        const double Dt = 1.0 / 60; double Woda(double x, double z) => 0;
        // rozsądny gracz: zacina po 0,4 s, popuszcza, gdy ryba odjeżdża z napięciem > 0,8; drugi ciągnie zawsze; trzeci śpi
        (int zl, int zerw, int inne, double czas, double maxKg) Gracz(int tryb, double godz)
        {
            var w = new Wedkowanie(new Random(7 + tryb)); var reka = new W3(0, 4, 0); var k = new W3(0, 0, -1);
            w.Przelacz(); int zl = 0, zerw = 0, inne = 0; double t = 0, br = 0, maxKg = 0;
            for (; t < 3600; t += Dt)
            {
                br = w.E == Wedkowanie.Etap.Branie ? br + Dt : 0;
                bool c = w.E switch { Wedkowanie.Etap.Gotowa => w.Zamach < 0.8, Wedkowanie.Etap.Branie => tryb != 2 && br > 0.4, Wedkowanie.Etap.Hol => tryb == 1 || w.Napiecie < 0.8, _ => false };
                var z = w.Krok(Dt, reka, k, c, godz, Woda);
                if (z == Wedkowanie.Zdarzenie.Plusk && Math.Abs(w.Haczyk.Dl - 13.6) > 1.0) Spr($"rzut 80 % ≈ 13,6 m ({w.Haczyk.Dl:F1})", false);
                if (z == Wedkowanie.Zdarzenie.Zlowiona) { zl++; maxKg = Math.Max(maxKg, w.Kg); }
                if (z == Wedkowanie.Zdarzenie.Zerwana) zerw++;
                if (z is Wedkowanie.Zdarzenie.Uciekla or Wedkowanie.Zdarzenie.Spadla) inne++;
            }
            Console.WriteLine($"  godz {godz}: {new[] { "uważny", "ciągnie na siłę", "śpi" }[tryb]} — {zl} ryb/h, zerwań {zerw}, uciekło {inne}, największa {maxKg:F1} kg");
            return (zl, zerw, inne, t, maxKg);
        }
        var a = Gracz(0, 12); var b = Gracz(1, 12); var s = Gracz(2, 12); var sw = Gracz(0, 6.5);
        Spr("uważny w południe łowi 20–70 ryb na godzinę gry", a.zl is >= 20 and <= 70);
        Spr("ciągnięcie na siłę zrywa linkę częściej", b.zerw > a.zerw && b.zerw >= 3);
        Spr("kto nie zacina, nic nie łowi", s.zl == 0 && s.inne > 10);
        Spr("o świcie bierze lepiej", sw.zl > a.zl);
    }
}
