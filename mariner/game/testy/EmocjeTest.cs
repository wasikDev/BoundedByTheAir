// Emocje i morale załogi (Sim/EmocjeZalogi.cs): dotnet run -c Release -- emocje (kilka sekund)
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mariner.Sim;

static class EmocjeTest
{
    const double Dt = 1.0 / 30;
    public static int Bledy;
    static void T(string co, bool ok, string ile = "") { if (!ok) Bledy++; Console.WriteLine($"  [{(ok ? "OK" : "!!")}] {co}{(ile == "" ? "" : ": " + ile)}"); }

    public static void Uruchom(Geometria geo)
    {
        W3? Miejsce(string st) => geo.Siedziska.TryGetValue(st, out var f) ? new W3(f[0], f[1], f[2]) : null;
        (EmocjeZalogi E, Samolot S, Systemy Y, HashSet<string> A) Nowa(int z)
        {
            var s = new Samolot(geo, 50000); s.Wiatr.Turbulencja = 0;
            var y = new Systemy { LosoweAwarie = false };
            s.UstawWPowietrzu(new W3(0, 900, 0), 0, 140); y.PoUstawieniu(s, true); y.Misja.Etap = EtapMisji.Patrol; y.WrogCzas = -1;
            for (int i = 0; i < 2; i++) y.Dziala[i] = true;
            return (new EmocjeZalogi(z) { Miejsce = Miejsce }, s, y, new HashSet<string>(BotyZalogi.Stanowiska));
        }
        var mowa = new List<string>();
        void Lec((EmocjeZalogi E, Samolot S, Systemy Y, HashSet<string> A) g, double sek, Action<double>? co = null)
        { for (double t = 0; t < sek; t += Dt) { co?.Invoke(t); g.E.Krok(Dt, g.S, g.Y, g.A); mowa.AddRange(g.Y.Meldunki); g.Y.Meldunki.Clear(); } }
        double Sr((EmocjeZalogi E, Samolot S, Systemy Y, HashSet<string> A) g, Func<Emocje, double> f) => g.A.Average(st => f(g.E.Kto(st)));

        var g = Nowa(1); Lec(g, 1200);
        T("spokojny lot 20 min: nikt się nie boi", g.A.All(st => g.E.Kto(st).Strach < 0.05), $"{Sr(g, e => e.Strach):F2}");
        T("spokojny lot: rozmowa rzadko (1–4 na 20 min)", mowa.Count is >= 1 and <= 4, string.Join(" | ", mowa));

        // atak pary Zero: 4 min, trafienia w ogon seriami, obok strzelca ogonowego
        var nastroje = new HashSet<Nastroj>(); double szczyt = 0, ogon = 0, dziob = 0; int probek = 0, zastygniec = 0, wypowiedzi = 0;
        for (int z = 1; z <= 20; z++)
        {
            g = Nowa(z); mowa.Clear(); var byl = new HashSet<string>();
            foreach (var w in g.Y.Wrogowie) w.Etap = EtapWroga.Ustawienie;
            var ogonM = Miejsce("turret_tail")!.Value;
            Lec(g, 240, t =>
            {
                bool nalot = t % 40 < 8;
                foreach (var w in g.Y.Wrogowie) w.Etap = nalot ? EtapWroga.Atak : EtapWroga.Ustawienie;
                if (nalot && (int)(t / Dt) % 60 == 0) g.Y.Huki.Add(ogonM + new W3(0.5, 0, -0.8));
                double sr = Sr(g, e => e.Strach); szczyt = Math.Max(szczyt, sr); ogon += g.E.Kto("turret_tail").Strach; dziob += g.E.Kto("turret_bow").Strach; probek++;
                foreach (var st in g.A) { nastroje.Add(g.E.Kto(st).Nastroj); if (g.E.Kto(st).Zastygl > 0) byl.Add(st); }
            });
            zastygniec += byl.Count; wypowiedzi += mowa.Count;
        }
        T("walka: strach rośnie, ale nie u wszystkich do końca skali", szczyt is > 0.25 and < 0.85, $"średnio w szczycie {szczyt:F2}");
        T("ten, obok kogo trafia, boi się bardziej", ogon > dziob * 1.15, $"ogon {ogon / probek:F2}, dziób {dziob / probek:F2}");
        T("ludzie reagują różnie", nastroje.Contains(Nastroj.Spiety) && nastroje.Contains(Nastroj.Zaciety) && nastroje.Contains(Nastroj.Zdenerwowany) && nastroje.Contains(Nastroj.Przerazony), string.Join(", ", nastroje));
        T("zastyga rzadko (20 walk × 10 ludzi)", zastygniec is >= 1 and <= 40, $"{zastygniec}");
        T("wypowiedzi na 4 min walki", wypowiedzi / 20.0 is > 1 and < 10, $"{wypowiedzi / 20.0:F1}");

        foreach (var w in g.Y.Wrogowie) w.Etap = EtapWroga.Atak; Lec(g, 20);
        double przed = Sr(g, e => e.Strach), m0 = Sr(g, e => e.Morale); string o = g.E.Uspokoj(g.A);
        T("uspokojenie zmniejsza strach", Sr(g, e => e.Strach) < przed * 0.6, o);
        double po = Sr(g, e => e.Strach); g.E.Uspokoj(g.A);
        T("powtórzone od razu prawie nie działa", Sr(g, e => e.Strach) > po * 0.9);
        m0 = Sr(g, e => e.Morale); g.Y.Zestrzelone++; Lec(g, 0.1);
        T("zestrzelenie podnosi ducha", Sr(g, e => e.Morale) > m0 + 0.1);
        foreach (var w in g.Y.Wrogowie) w.Etap = EtapWroga.Brak; mowa.Clear(); Lec(g, 150);
        T("po walce strach opada w 2,5 min", Sr(g, e => e.Strach) < 0.1, $"{Sr(g, e => e.Strach):F2}");
        T("opis nastroju", g.E.Opis(g.A).StartsWith("Załoga: "), g.E.Opis(g.A));

        // skutki
        var spok = new Emocje { Morale = 0.65 }; var boi = new Emocje { Strach = 0.9, Charakter = Charakter.Nerwowy, Morale = 0.5 }; var zly = new Emocje { Strach = 0.7, Charakter = Charakter.Zapalczywy };
        T("przerażony: gorszy rozrzut, wolniejszy, dłuższe serie", boi.Rozrzut > spok.Rozrzut * 1.3 && boi.Zwloka > 1.3 && boi.Seria > 1.5, $"×{boi.Rozrzut / spok.Rozrzut:F2}, ×{boi.Zwloka:F2}, ×{boi.Seria:F2}");
        T("zacięty: szybszy, ale mniej celny", zly.Nastroj == Nastroj.Zaciety && zly.Zwloka < 1 && zly.Rozrzut > spok.Rozrzut, $"×{zly.Zwloka:F2}, ×{zly.Rozrzut / spok.Rozrzut:F2}");
        bool pak = true; foreach (Nastroj _ in Enum.GetValues<Nastroj>()) { var (n, st) = Emocje.Rozpakuj(boi.Pakuj()); pak &= n == boi.Nastroj && Math.Abs(st - boi.Strach) < 0.02; }
        T("bajt sieciowy", pak);

        string kat = Path.Combine(AppContext.BaseDirectory, "../../../../assets/audio/glosy/");
        foreach (var k in EmocjeZalogi.Kwestie)
        {
            string mow = k.Glos == "mechanik" ? "Mechanik" : k.Glos == "strzelec" ? "Burtowy lewy" : "Nawigator", tekst = $"{mow}: {k.Tekst}";
            var gl = GlosyRadia.Interkom(tekst); var (et, _, alarm) = Komunikaty.Rozpoznaj(tekst);
            if (gl.Count != 1 || gl[0].kawalek != k.Plik || !File.Exists(Path.Combine(kat, k.Glos, k.Plik + ".ogg")) || et == "" || alarm) T(tekst, false, $"głosów {gl.Count}, etykieta „{et}”, alarm {alarm}, plik {k.Glos}/{k.Plik}");
        }
        T("kwestie mają nadawcę i nagranie", Bledy == 0, $"{EmocjeZalogi.Kwestie.Length}");
    }
}
