// Otwierane szybki i włazy (Sim/Wlazy.cs): dotnet run -c Release -- wlazy
using System;
using Mariner.Sim;

static class WlazyTest
{
    public static int Bledy;
    static void S(string co, bool ok, string ile) { if (!ok) Bledy++; Console.WriteLine($"  [{(ok ? "OK" : "!!")}] {co}: {ile}"); }

    public static void Uruchom(Geometria geo)
    {
        double Woda(string id, double kt, double sek)
        {
            var s = new Samolot(geo, 50000); s.Wiatr.Turbulencja = 0; s.Wiatr.PredkoscKt = 0;
            var y = new Systemy { LosoweAwarie = false, MechanikAI = false };
            s.UstawNaWodzie(new W3(0, 0, 0), 70 * Jedn.Deg); y.PoUstawieniu(s, false);
            if (id != "") y.K.Ustaw(Kabina.I(id), 1);
            double g = -9;
            for (int i = 0; i < sek * 120; i++)
            {
                if (kt > 0) { var v = s.Q.Obroc(W3.Przod); double l = Math.Sqrt(v.X * v.X + v.Z * v.Z); s.V = new W3(v.X / l * kt * Jedn.Kt, s.V.Y, v.Z / l * kt * Jedn.Kt); }
                y.Krok(1.0 / 120, s); s.Krok(1.0 / 120);
                if (id != "" && i > 600) { int n = Array.FindIndex(Wlazy.Def, w => w.Id == id); var d = Wlazy.Def[n]; var p = s.Poz + s.Q.Obroc(new W3(d.Poz.X, d.Prog, d.Poz.Z) - s.SrodekMasyModelu); g = Math.Max(g, Ocean.Wysokosc(p.X, p.Z, s.Czas) - p.Y); }
            }
            double w = 0; foreach (var v in y.Woda) w += v;
            if (id != "") Console.WriteLine($"      {id}, {kt:F0} kt: najwyższa fala {g:F2} m względem progu, w kadłubie {w * 1000:F0} L po {sek:F0} s");
            return w * 1000;
        }
        double burta = Woda("WLAZ_BURTA_L", 0, 60), dziob = Woda("WLAZ_DZIOB_P", 0, 60), kol = Woda("WLAZ_DZIOB_P", 20, 30), zero = Woda("", 0, 10), szyb = Woda("SZYBKA_L", 0, 10);
        S("zamknięte: sucho", zero == 0, $"{zero:F1} L"); S("szybka pilota: sucho", szyb == 0, $"{szyb:F1} L");
        S("postój przy otwartych włazach nie zatapia", burta < 500 && dziob < 500, $"{burta:F0} / {dziob:F0} L");
        S("kołowanie 20 kt z otwartym włazem dziobu nabiera wody", kol > 50, $"{kol:F0} L");

        // tafla wody nie wystaje pod dno: w dziobie przy 0,28 m dno jest wyżej, w środku kadłuba woda się mieści
        double dz = 0; for (double x = 0; x < 2.4; x += 0.1) dz = Math.Max(dz, ObrysKadluba.Polszerokosc(x, 0.28));
        S("tafla wody w obrysie kadłuba", dz == 0 && ObrysKadluba.Polszerokosc(8, 0.28) is > 0.4 and < 0.6 && ObrysKadluba.Polszerokosc(20, 1.2) == 0, $"dziób {dz:F2} m, s 8: {ObrysKadluba.Polszerokosc(8, 0.28):F2} m");

        double Vk(params string[] id)
        {
            var s = new Samolot(geo, 50000); var y = new Systemy { LosoweAwarie = false, MechanikAI = false };
            s.Wiatr.Turbulencja = 0; s.UstawWPowietrzu(new W3(0, 500, 0), 0, 130); y.PoUstawieniu(s, true);
            foreach (var x in id) y.K.Ustaw(Kabina.I(x), 1);
            y.Krok(1.0 / 120, s); s.Krok(1.0 / 120); y.Krok(1.0 / 120, s);
            foreach (var x in id) if (x.StartsWith("WLAZ_DZIOB")) S("właz dziobu zatrzaśnięty w locie", y.K.Poz(Kabina.I(x)) == 0, $"stan {y.K.Poz(Kabina.I(x))}");
            return s.PoleOporuDodatkowe;
        }
        double o0 = Vk(), o1 = Vk("SZYBKA_L", "WLAZ_62_L"), o2 = Vk("WLAZ_DZIOB_P");
        S("opór otwartych", Math.Abs(o1 - o0 - 0.13) < 1e-6 && Math.Abs(o2 - o0) < 1e-6, $"+{o1 - o0:F3} m²");
    }
}
