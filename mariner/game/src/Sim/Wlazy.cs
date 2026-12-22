// Otwierane szybki pilotów i włazy (2026-12-22): elementy kabiny (stan wspólny, przez sieć jak przełączniki) i ich skutki w symulacji:
// opór, woda wlewająca się przez otwarty właz, pęd powietrza zatrzaskujący włazy dziobu. Wygląd: Gra/KokpitWlazy.cs, model i źródła:
// docs/WLAZY_I_SZYBKI.md. Wartości oporu, strumienia rozbryzgu i prędkości zatrzaśnięcia są ZGADNIĘTE.
using System;

namespace Mariner.Sim;

public static partial class Kabina
{
    /// <summary>Kolejność jak w Wlazy.Def.</summary>
    static void DodajWlazy()
    {
        int od = Def.Count;
        foreach (var (st, kto) in new[] { ("L", "pilota"), ("P", "drugiego pilota") })
            P($"SZYBKA_{st}", $"Boczna szybka {kto} (przesuwna)", 0, "ZAMKNIĘTA", "OTWARTA");
        foreach (var (st, kto) in new[] { ("L", "pilotem"), ("P", "drugim pilotem") })
            P($"WLAZ_62_{st}", $"Właz ewakuacyjny w dachu kabiny nad {kto}", 0, "ZAMKNIĘTY", "OTWARTY");
        P("WLAZ_DZIOB_L", "Właz kotwiczny (lewa burta dziobu)", 0, "ZAMKNIĘTY", "OTWARTY");
        P("WLAZ_DZIOB_P", "Główny właz wejściowy (prawa burta dziobu)", 0, "ZAMKNIĘTY", "OTWARTY");
        P("WLAZ_BURTA_L", "Właz burtowy strzelca, lewy", 0, "ZAMKNIĘTY", "OTWARTY");
        P("WLAZ_BURTA_P", "Właz burtowy strzelca, prawy", 0, "ZAMKNIĘTY", "OTWARTY");
        for (int i = od; i < Def.Count; i++) Def[i].Stanowisko = "wyposażenie";
    }
}

public static class Wlazy
{
    /// <summary>Id, środek otworu w modelu (x, h, s), próg (h; 0 = woda się nie wlewa), szerokość otworu, przedział wody, opór otwartego [m²].</summary>
    public static readonly (string Id, W3 Poz, double Prog, double Szer, int Przedzial, double Opor)[] Def =
    {
        ("SZYBKA_L", new W3(-0.95, 3.57, 3.42), 0, 0.40, 1, 0.01), ("SZYBKA_P", new W3(0.95, 3.57, 3.42), 0, 0.40, 1, 0.01),
        ("WLAZ_62_L", new W3(-0.47, 4.05, 3.61), 0, 0.50, 1, 0.12), ("WLAZ_62_P", new W3(0.47, 4.05, 3.61), 0, 0.50, 1, 0.12),
        ("WLAZ_DZIOB_L", new W3(-0.98, 1.95, 1.72), 1.40, 0.60, 0, 0.25), ("WLAZ_DZIOB_P", new W3(0.98, 1.95, 1.72), 1.40, 0.60, 0, 0.25),
        ("WLAZ_BURTA_L", new W3(-1.14, 2.26, 14.33), 1.88, 0.62, 3, 0.05), ("WLAZ_BURTA_P", new W3(1.14, 2.26, 14.33), 1.88, 0.62, 3, 0.05),
    };
    public const double ZatrzaskKt = 60;   // włazy dziobu mają zawias z przodu: powyżej tej prędkości pęd powietrza je zatrzaskuje

    /// <summary>Strumień wody przez otwarty właz [m³/s]: przelew przez próg (fala wyżej niż próg) i bryzgi przy kołowaniu (dziób).</summary>
    public static double Doplyw(Samolot s, int i)
    {
        var d = Def[i];
        if (d.Prog <= 0) return 0;
        var p = s.Poz + s.Q.Obroc(new W3(d.Poz.X, d.Prog, d.Poz.Z) - s.SrodekMasyModelu);
        double g = Math.Min(Ocean.Wysokosc(p.X, p.Z, s.Czas) - p.Y, 0.6);
        double q = g > 0 ? 1.7 * d.Szer * Math.Pow(g, 1.5) : 0;
        if (d.Przedzial == 0 && s.NaWodzie) q += 0.010 * Math.Clamp((s.IasKt - 8) / 15, 0, 1) * Math.Clamp((g + 1.4) / 1.0, 0, 1);   // bryzgi spod dziobu: słabną, gdy dziób idzie wysoko
        return q;
    }
}

public partial class Systemy
{
    int[]? iWlazow;

    /// <summary>Opór otwartych włazów [m²] i zatrzaskiwanie włazów dziobu pędem powietrza.</summary>
    double OporWlazow(Samolot s)
    {
        iWlazow ??= Array.ConvertAll(Wlazy.Def, w => Kabina.I(w.Id));
        double o = 0;
        for (int i = 0; i < iWlazow.Length; i++)
        {
            if (K.Poz(iWlazow[i]) == 0) continue;
            if (Wlazy.Def[i].Przedzial == 0 && s.IasKt > Wlazy.ZatrzaskKt)
            {
                K.Ustaw(iWlazow[i], 0);
                Melduj("wlaz_zatrzask", "Pęd powietrza zatrzasnął właz w dziobie.", 5);
                continue;
            }
            o += Wlazy.Def[i].Opor;
        }
        return o;
    }

    /// <summary>Woda wlewająca się do przedziału k przez otwarte włazy [m³/s].</summary>
    double WodaPrzezWlazy(Samolot s, int k)
    {
        if (iWlazow == null) return 0;
        double q = 0;
        for (int i = 0; i < iWlazow.Length; i++)
            if (Wlazy.Def[i].Przedzial == k && K.Poz(iWlazow[i]) != 0) q += Wlazy.Doplyw(s, i);
        if (q > 0.002) Melduj("wlaz_woda", $"Woda wlewa się przez otwarty właz ({NazwyPrzedzialow[k]})! Zamknąć właz!", 20);
        return q;
    }
}
