// Celność botów strzelców (Sim/BotyZalogi.cs, BotStrzelca) przeciw parze A6M: 5 stanowisk (wieżyczki dziób/grzbiet/ogon,
// 2 burtowe), pociski z oporem i rozrzutem lufy jak w Gra/Strzelanie (2,5 mrad), trafienia przez SystemyOstrzal.NaszPocisk.
// Pole ostrzału uproszczone: półsfera wokół osi stanowiska. Kilka ziaren po 4 min. dotnet run -c Release -- boty_celnosc
using System;
using System.Collections.Generic;
using Mariner.Sim;

static class BotyCelnoscTest
{
    const double Dt = 1.0 / 120;

    static void S(string co, double v, double min, double max, string j = "")
    {
        bool ok = v >= min && v <= max;
        if (!ok) WrogTest.Bledy++;
        Console.WriteLine($"  [{(ok ? "OK" : "!!")}] {co}: {v:F2} {j} (oczekiwane {min}…{max})");
    }

    static void Ster(Samolot s)
    {
        s.Q.Katy(out _, out double poch, out double prze);
        s.Ster.Pochylenie = Math.Clamp(0.15 * (1 - poch / Jedn.Deg) - 2.0 * s.Om.X, -1, 1);
        s.Ster.Przechylenie = Math.Clamp(-1.5 * prze + 0.8 * s.Om.Z, -1, 1);
        s.Ster.Kierunek = Math.Clamp(3 * s.Beta, -1, 1);
    }

    // (położenie względem środka masy, oś pola ostrzału) w układzie modelu: X prawo, Y góra, Z do tyłu
    static readonly (string Nazwa, W3 Os, W3 Kier, bool Wieza)[] Stanowiska =
    {
        ("BOW", new W3(0, 0.5, -11), new W3(0, 0, -1), true),
        ("DORSAL", new W3(0, 2.2, 1), new W3(0, 1, 0), true),
        ("TAIL", new W3(0, 1.5, 14), new W3(0, 0, 1), true),
        ("WAIST_L", new W3(-1.2, 0.8, 7), new W3(-1, 0, 0), false),
        ("WAIST_P", new W3(1.2, 0.8, 7), new W3(1, 0, 0), false),
    };

    static readonly string[] StEmocji = { "turret_bow", "turret_dorsal", "turret_tail", "waist_L", "waist_P" };

    /// <summary>Nie null: przebicia każdej walki trafiają tutaj (pomiar ran załogi przy broniącym się samolocie, RanyTest.Pomiar).</summary>
    public static List<List<(W3 Wlot, W3 Kier, RodzajBroni R)>>? Zbior;

    /// <summary>Skutek walki: 0 lekko (dziury, przeciek, szyba), 1 średnio (padł jakiś układ), 2 ciężko (pożar, silnik do wyłączenia,
    /// przerwana linka sterów albo skrzydło poniżej 60 % wytrzymałości) — załoga ma co robić, żeby wrócić.</summary>
    static int Ocena(HashSet<Awaria> a, List<string> inst, double skrzydlo)
    {
        if (skrzydlo < 0.6 || a.Overlaps(new[] { Awaria.PozarSilnikaL, Awaria.PozarSilnikaP, Awaria.PozarKadluba, Awaria.WyciekOlejuL, Awaria.WyciekOlejuP, Awaria.PompaPaliwaL, Awaria.PompaPaliwaP })
            || inst.Exists(i => i.EndsWith('!') && (i.StartsWith("LINKA") || i.StartsWith("PALIWO")))) return 2;
        foreach (var x in a) if (x is not (Awaria.PrzeciekKadluba or Awaria.SzybaPeknieta)) return 1;
        return inst.Count > 0 ? 1 : 0;
    }

    public static void Uruchom(Geometria geo)
    {
        Systemy.WrogWymuszony = 5;
        Systemy.WrogOdleglosc = 5000;
        var gl = new Random(7);
        double Gauss() { double u = 1 - gl.NextDouble(), v = gl.NextDouble(); return Math.Sqrt(-2 * Math.Log(u)) * Math.Cos(2 * Math.PI * v); }
        try
        {
            long strzaly = 0, trafienia = 0; int zestrzelone = 0, ataki = 0, trafWNas = 0;
            int[] ziarna = { 11, 23, 37, 41, 53, 67, 101, 102, 103, 104, 105, 106 };
            // BOTY_ZIARNA="101,102,…": inne walki (12 ziaren daje nadal spory rozrzut — do strojenia brać kilkadziesiąt)
            if (Environment.GetEnvironmentVariable("BOTY_ZIARNA") is { Length: > 0 } inne) ziarna = Array.ConvertAll(inne.Split(','), int.Parse);
            int lekkie = 0, ciezkie = 0, traf20 = 0;
            bool bezBotow = Environment.GetEnvironmentVariable("BOTY_BEZ") == "1";   // niebroniony samolot: górna granica skutków
            foreach (int z in ziarna)
            {
                Systemy.ZiarnoWrogow = z;
                var s = new Samolot(geo, 50000);
                var y = new Systemy { LosoweAwarie = false };
                s.UstawWPowietrzu(new W3(0, 3000 * Jedn.Ft, 0), 90 * Jedn.Deg, 140);
                y.PoUstawieniu(s, true);
                y.Misja = new Misja(5000 + z);
                var boty = new BotStrzelca[Stanowiska.Length]; var km = new Km[Stanowiska.Length];
                for (int b = 0; b < boty.Length; b++) { boty[b] = new BotStrzelca(z * 10 + b); km[b] = Stanowiska[b].Wieza ? Km.Wiezyczka(z + b) : new Km(z + b); }
                var pociski = new List<Pocisk>(); var awarie = new HashSet<Awaria>(); double czas = 0, najblizej = 1e9;
                // emocje jak w grze (BOTY_SPOKOJNE=1: bez nich, do porównania)
                var emocje = new EmocjeZalogi(z); var aktywne = new HashSet<string>(StEmocji);
                emocje.Miejsce = st => Stanowiska[Array.IndexOf(StEmocji, st)].Os + s.SrodekMasyModelu;
                for (int i = 0; i < 240 * 120; i++)
                {
                    emocje.Krok(Dt, s, y, aktywne);
                    if (i == 0 && Environment.GetEnvironmentVariable("BOTY_SPOKOJNE") != "1") for (int b = 0; b < boty.Length; b++) boty[b].Stan = emocje.Kto(StEmocji[b]);
                    Ster(s); y.Krok(Dt, s); s.Krok(Dt);
                    if (y.WrogJest) czas = i * Dt;
                    foreach (var w in y.Wrogowie) if (w.Walczy) najblizej = Math.Min(najblizej, (w.P - s.Poz).Dl);
                    foreach (var a in y.Awarie) awarie.Add(a);
                    for (int b = 0; b < boty.Length && !bezBotow; b++)
                    {
                        var st = Stanowiska[b];
                        var wylot = s.Poz + s.Q.Obroc(st.Os); var osSw = s.Q.Obroc(st.Kier);
                        var (kier, spust, obsl) = boty[b].Krok(Dt, wylot, s.V, y.Wrogowie, km[b], k => W3.Dot(k, osSw) > 0.05);
                        if (obsl) km[b].Obsluga();
                        int n = km[b].Krok(Dt, spust && kier != null);
                        for (int j = 0; j < n && kier is W3 k; j++)
                        {
                            var d = (k + new W3(Gauss(), Gauss(), Gauss()) * 0.0025).Norm();
                            pociski.Add(new Pocisk { P = wylot, V = s.V + d * Km.V0 });
                            strzaly++;
                        }
                    }
                    for (int p = pociski.Count - 1; p >= 0; p--)
                    {
                        var q = pociski[p]; var a = q.P; q.Krok(Dt);
                        if (y.NaszPocisk(a, q.P)) { trafienia++; pociski.RemoveAt(p); continue; }
                        if (q.T > Pocisk.CzasZycia) { pociski.RemoveAt(p); continue; }
                        pociski[p] = q;
                    }
                }
                foreach (var w in y.Wrogowie) ataki += w.Ataki;
                zestrzelone += y.Zestrzelone; trafWNas += y.TrafienWNas; traf20 += y.Trafien20WNas;
                double skrz = Math.Min(s.WytrzymaloscSkrzydla(0), s.WytrzymaloscSkrzydla(1));
                var inst = new List<string>();
                foreach (var ins in y.Instalacje) if (ins.Stan != StanInstalacji.Sprawna) inst.Add(ins.Id + (ins.Stan == StanInstalacji.Przerwana ? "!" : ""));
                Zbior?.Add(y.NoweTrafienia);
                var skutek = Ocena(awarie, inst, skrz);
                if (skutek == 0) lekkie++; else if (skutek == 2) ciezkie++;
                Console.WriteLine($"    walka {z}: {(skutek == 0 ? "lekko " : skutek == 1 ? "średnio" : "CIĘŻKO")} nalotów {y.Wrogowie[0].Ataki}+{y.Wrogowie[1].Ataki}, {czas:F0} s, pocisków {y.PociskowWroga}, w nas {y.TrafienWNas} (20 mm: {y.Trafien20WNas}), skrzydło {skrz:F2}{(s.Urwane[0] || s.Urwane[1] ? " URWANE" : "")}, najbliżej {najblizej:F0} m, {string.Join(" ", awarie)} | {string.Join(" ", inst)}");
            }
            double proc = 100.0 * trafienia / Math.Max(1, strzaly);
            Console.WriteLine($"    {ziarna.Length}×4 min, 5 botów: strzałów {strzaly}, trafień w Zero {trafienia} ({proc:F2}%), zestrzelonych {zestrzelone}, nalotów {ataki}, trafień Zero w nas {trafWNas} (20 mm: {traf20})");
            Console.WriteLine($"    skutki: lekko {lekkie}, średnio {ziarna.Length - lekkie - ciezkie}, ciężko {ciezkie} z {ziarna.Length} walk");
            if (bezBotow) return;
            S("celność botów (trafienia / strzały)", proc, 0.3, 3.5, "%");   // od 2026-12-25 do 3,5: Zero podchodzi bliżej, więc łatwiej je trafić;   // średnio ok. 1,5 % (24 walki); próbki po 6 walk dają 0,9–2,5, więc granica 2,0 padała od samego szumu
            S("zestrzeleń na 4 min walki", (double)zestrzelone / ziarna.Length, 0, 0.7);
            S("trafień Zero w nas na 6 walk", 6.0 * trafWNas / ziarna.Length, 110, 320);   // od 2026-12-25 (Zero dochodzi do 150–250 m zamiast 400): ok. 200 na 6 walk. Wcześniej 30…130; średnia ok. 80 na 6 walk (24 inne walki: 79 przed zmianami fizyki z 2026-12-22, 80 po nich); próbki po 12 walk dawały 55–122; przed PR 195 ok. 140
        }
        finally { Systemy.ZiarnoWrogow = null; Systemy.WrogWymuszony = null; Systemy.WrogOdleglosc = 8000; }
    }
}
