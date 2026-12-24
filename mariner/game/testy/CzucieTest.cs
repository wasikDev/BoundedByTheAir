using System;
using Mariner.Sim;

/// <summary>Ciężar sterów i ruch głowy pilota: wolant dochodzi do celu z oporem, porywy szarpią nim, ale nie wytrącają samolotu z lotu;
/// głowa rusza się tyle, żeby było to widać, i nie więcej niż szyja pozwala.</summary>
static class CzucieTest
{
    const double Dt = 1.0 / 120;

    class Pomiar
    {
        public readonly GlowaZalogi Gl = new();
        double sP, sK, sW; int n; public double MaxP, MaxK, MaxW;
        public void Krok(Samolot s)
        {
            Gl.Krok(Dt, s.SilaWlasciwa, s.Om, s.Eps, new W3(-0.5, 3.78, 4.6) - s.SrodekMasyModelu, s.Q, s.Ster.Pochylenie, s.Ster.Przechylenie, !s.NaWodzie);
            double p = Gl.Poz.Dl, k = Gl.Kat.Dl, w = Math.Abs(s.WolantPrze - Math.Clamp(s.Ster.Przechylenie, -1, 1));
            sP += p * p; sK += k * k; sW += w * w; n++;
            MaxP = Math.Max(MaxP, p); MaxK = Math.Max(MaxK, k); MaxW = Math.Max(MaxW, w);
        }
        public double RmsP => Math.Sqrt(sP / n); public double RmsK => Math.Sqrt(sK / n); public double RmsW => Math.Sqrt(sW / n);
        public string Opis => $"głowa {RmsP * 100:F1}/{MaxP * 100:F1} cm, {RmsK / Jedn.Deg:F1}/{MaxK / Jedn.Deg:F1}°; wolant {RmsW * 80:F1}/{MaxW * 80:F1}° (RMS/maks.)";
    }

    static Samolot Lot(Geometria geo, double turb, double szarp = 1)
    {
        var s = new Samolot(geo) { SzarpanieSterow = szarp };
        s.Wiatr.Turbulencja = turb;
        s.UstawWPowietrzu(new W3(0, 600, 0), 0, 140);
        return s;
    }

    static void Pilot(Samolot s, double celPrze = 0)
    {
        s.Q.Katy(out _, out double poch, out double prze);
        s.Ster.Pochylenie = Math.Clamp(0.15 * (2 - poch / Jedn.Deg - s.Vy) - 2.0 * s.Om.X, -1, 1);
        s.Ster.Przechylenie = Math.Clamp(1.5 * (celPrze - prze) + 0.8 * s.Om.Z, -1, 1);
        s.Ster.Kierunek = Math.Clamp(3 * s.Beta, -1, 1);
    }

    public static void Uruchom(Geometria geo, Action<string, bool, string> sprawdz)
    {
        Ocean.UstawStan(1.0);
        // opór: pełna siła na wolancie w spokojnym powietrzu
        var s = Lot(geo, 0);
        double t90 = -1, szczyt = 0; double cel = 0;
        for (int i = 0; i < 240; i++)
        {
            s.Ster.Przechylenie = 0.6; s.Krok(Dt); cel = s.Wychylenie(0.6, s.VPelneLotki); szczyt = Math.Max(szczyt, s.WolantPrze / cel);
            if (t90 < 0 && s.WolantPrze >= 0.9 * cel) t90 = i * Dt;
        }
        sprawdz("wolant rusza z oporem i lekko przelatuje", t90 is > 0.12 and < 0.5 && szczyt is > 1.03 and < 1.25, $"90 % po {t90:F2} s, szczyt {szczyt * 100:F0} %");
        sprawdz("wolant dochodzi do celu", Math.Abs(s.WolantPrze - cel) < 0.02, $"{s.WolantPrze:F2} / {cel:F2}");

        // od 2026-12-24 podmuchy osobno na każde skrzydło: w chmurze burzowej przechył do ok. 16° (było do 12°)
        foreach (var (nazwa, turb, wMin, wMax) in new[] { ("pogodnie", 0.6, 1.0, 8.0), ("burza", 1.4, 2.5, 15.0), ("chmura burzowa", 5.0, 6.0, 30.0) })
        {
            var p = new Pomiar(); s = Lot(geo, turb); double maxPrze = 0;
            for (int i = 0; i < 120 * 60; i++) { Pilot(s); s.Krok(Dt); if (i > 240) p.Krok(s); s.Q.Katy(out _, out _, out double pr); maxPrze = Math.Max(maxPrze, Math.Abs(pr)); }
            // odchylenie wolantu zawiera też sam lag za pilotem testowym
            sprawdz($"{nazwa}: szarpanie widać, samolot daje się prowadzić", p.RmsW * 80 > wMin && p.RmsW * 80 < wMax && maxPrze < (turb > 3 ? 22 : 12) * Jedn.Deg, $"{p.Opis}, przechył do {maxPrze / Jedn.Deg:F1}°");
        }
        {   // puszczone stery w pogodny dzień: szarpanie nie może samo przewracać samolotu
            double[] pr = new double[2];
            for (int k = 0; k < 2; k++) { s = Lot(geo, 0.6, k); for (int i = 0; i < 120 * 20; i++) { s.Ster.Pochylenie = s.Ster.Przechylenie = s.Ster.Kierunek = 0; s.Krok(Dt); } s.Q.Katy(out _, out _, out pr[k]); }
            sprawdz("puszczone stery 20 s: szarpanie zmienia przechył najwyżej o 5°", Math.Abs(pr[1] - pr[0]) < 5 * Jedn.Deg, $"bez {pr[0] / Jedn.Deg:F1}°, z {pr[1] / Jedn.Deg:F1}°");
        }
        {   // zakręt 45°
            var p = new Pomiar(); s = Lot(geo, 0.6);
            for (int i = 0; i < 120 * 15; i++) { Pilot(s, 45 * Jedn.Deg * Math.Min(1, i / 360.0)); s.Ster.Pochylenie = Math.Min(1, s.Ster.Pochylenie + 0.25); s.Krok(Dt); p.Krok(s); }
            sprawdz("zakręt 45°: głowę dociska", p.MaxP > 0.015 && p.MaxK > 1 * Jedn.Deg, p.Opis);
        }
        {   // rozbieg: przyspieszenie i uderzenia o fale
            var p = new Pomiar(); s = new Samolot(geo); s.UstawNaWodzie(new W3(0, 0, 0), 70 * Jedn.Deg);
            for (int i = 0; i < 120 * 5; i++) s.Krok(Dt);
            s.Ster.Przepustnica[0] = s.Ster.Przepustnica[1] = 1; s.Ster.Klapy = 0.5;
            for (int i = 0; i < 120 * 40; i++) { s.Ster.Pochylenie = 0.2; s.Krok(Dt); p.Krok(s); }
            sprawdz("rozbieg: głowa pracuje, nie wali o ograniczniki", p.RmsP is > 0.004 and < 0.045, p.Opis + $", {s.IasKt:F0} kt");
        }
        {   // spokój: po uspokojeniu głowa wraca na miejsce
            var g = new GlowaZalogi(); var sp = new W3(0, Jedn.G, 0);
            for (int i = 0; i < 30; i++) g.Krok(Dt, new W3(0, 3 * Jedn.G, 0), W3.Zero, W3.Zero, W3.Zero, Kw.ZKatow(0, 0, 0));
            double w = g.Poz.Y;
            for (int i = 0; i < 360; i++) g.Krok(Dt, sp, W3.Zero, W3.Zero, W3.Zero, Kw.ZKatow(0, 0, 0));
            sprawdz("uderzenie 3 g dociska głowę, potem wraca", w < -0.03 && g.Poz.Dl < 0.003, $"{w * 100:F1} cm, po 3 s {g.Poz.Dl * 1000:F1} mm");
        }
    }
}
