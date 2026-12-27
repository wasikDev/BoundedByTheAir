// Lot po urwaniu skrzydeł na złomie (user 2026-12-26: „czemu bez połówek skrzydeł dalej można jako tako latać”): dotnet run -c Release -- zlom_lot_tabela albo zlom_lot_bot (wyniki sprawdza test przeglad, pkt 12)
// Krótkie skrzydło ma ten sam ciężar do uniesienia przy mniejszej rozpiętości: opór indukowany rośnie, moc przestaje wystarczać.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Mariner.Sim;

static class ZlomLotTest
{
    const double Dt = 1.0 / 120;
    public record Wynik(double Wznosz, double Ias, double Alfa, double Przech, double Drazek, double Wolant, double Pedal, bool Trzyma);

    /// <summary>Ustalony lot z trzymaną prędkością: pochylenie pilnuje prędkości, lotki i ster kierunku skrzydeł. Wznoszenie [ft/min] z ostatnich 30 s.</summary>
    public static Wynik Lec(Geometria geo, double lb, double kt, double gaz, bool lewe, bool prawe)
    {
        var s = new Samolot(geo, lb); s.Wiatr.Turbulencja = 0; s.Wiatr.PredkoscKt = 0;
        s.UstawWPowietrzu(new W3(0, 900, 0), 0, kt);
        if (lewe) s.Urwij(0);
        if (prawe) s.Urwij(1);
        double cP = 0, cR = 0, sumVy = 0, sumV = 0, maxPrz = 0, celP = 4, dr = 0; int n = 0; const int Sek = 90;
        for (int i = 0; i < 120 * Sek; i++)
        {
            s.Poz.Y = 900;   // stała gęstość powietrza, wznoszenie liczone z prędkości
            for (int k = 0; k < 2; k++) { s.Ster.Przepustnica[k] = gaz; s.Ster.Obroty[k] = 1; }
            s.Q.Katy(out _, out double poch, out double prz);
            double eV = s.IasKt - kt;
            cP = Math.Clamp(cP + 0.05 * eV * Dt, -20, 20);
            celP = Jedn.Ku(celP, Math.Clamp(3 + 0.5 * eV + cP, -25, 18), 3 * Dt);
            dr = Math.Clamp(dr + 0.1 * (celP - poch / Jedn.Deg) * Dt, -1, 1);
            cR = Math.Clamp(cR - 0.5 * prz * Dt, -1, 1);
            double wol = -2 * prz + cR + 0.8 * s.Om.Z;
            s.Ster.Pochylenie = Math.Clamp(0.15 * (celP - poch / Jedn.Deg) + dr - 2 * s.Om.X, -1, 1);
            s.Ster.Przechylenie = Math.Clamp(wol, -1, 1);
            s.Ster.Kierunek = Math.Clamp(lewe && prawe ? 0.6 * wol : 3 * s.Beta + (Math.Abs(wol) > 0.9 ? 0.8 * wol : 0), -1, 1);
            s.Krok(Dt);
            if (i > 120 * (Sek - 30)) { sumVy += s.Vy; sumV += s.IasKt; n++; maxPrz = Math.Max(maxPrz, Math.Abs(prz) / Jedn.Deg); }
        }
        return new(sumVy / n / Jedn.Ft * 60, sumV / n, s.Alfa / Jedn.Deg, maxPrz, s.Ster.Pochylenie, s.Ster.Przechylenie, s.Ster.Kierunek, maxPrz < 30 && Math.Abs(sumV / n - kt) < 5);
    }

    /// <summary>Na żądanie (zlom_lot_tabela).</summary>
    public static void Tabela(Geometria geo)
    {
        var z = new List<(double lb, double gaz, int stan, double v)>();
        foreach (int stan in new[] { 0, 1, 2 }) foreach (var lb in new[] { 42000.0, 50000 }) foreach (var gaz in new[] { 0.85, 1.0 }) foreach (var v in stan == 0 ? new[] { 105.0 } : new[] { 105.0, 120 }) z.Add((lb, gaz, stan, v));
        foreach (var x in z.AsParallel().AsOrdered().Select(q => (q, w: Lec(geo, q.lb, q.v, q.gaz, q.stan > 0, q.stan > 1))))
            Console.WriteLine($"  {new[] { "całe  ", "bez L ", "bez LP" }[x.q.stan]} {x.q.lb:F0} lb gaz {x.q.gaz:F2} {x.q.v,3} kt: {x.w.Wznosz,6:F0} ft/min, V {x.w.Ias:F0}, alfa {x.w.Alfa:F1}, przechył {x.w.Przech:F0}, drążek {x.w.Drazek:F2}, wolant {x.w.Wolant:F2}, pedał {x.w.Pedal:F2} {(x.w.Trzyma ? "" : "NIE TRZYMA")}");
    }

    /// <summary>Na żądanie (zlom_lot_bot): drugi pilot-bot i autopilot po urwaniu skrzydeł.</summary>
    public static void Bot(Geometria geo)
    {
        var z = new List<(int stan, double lb, bool ap)>();
        foreach (int stan in new[] { 1, 2 }) foreach (var lb in new[] { 44000.0, 50000 }) foreach (bool ap in new[] { false, true }) z.Add((stan, lb, ap));
        foreach (var w in z.AsParallel().AsOrdered().Select(q => { var l = LotBota(geo, q.stan > 0, q.stan > 1, q.lb, q.ap, 120); return $"  bez {(q.stan == 1 ? "L " : "LP")} {q.lb:F0} lb, {(q.ap ? "autopilot" : "bot      ")}: {l}"; })) Console.WriteLine(w);
    }
    static string LotBota(Geometria geo, bool lewe, bool prawe, double lb, bool ap, double sek)
    {
        var y = new Systemy { LosoweAwarie = false }; var s = new Samolot(geo, lb); var b = new BotyZalogi(7);
        s.Wiatr.Turbulencja = 0.6; s.Wiatr.PredkoscKt = 12; s.UstawWPowietrzu(new W3(0, 900, 0), 1.5, 140);
        y.Misja = new Misja(1); y.Gotowy(s, true); y.MechanikAI = true; y.WrogCzas = -1; b.Aktywne.Add("copilot"); b.BezPilota = !ap;
        if (ap) foreach (var (id, v) in new[] { ("AP_KLATKA_K", 1f), ("AP_KLATKA_H", 1f), ("AP_ZAWOR_1", 1.5f), ("AP_ZAWOR_2", 1.5f), ("AP_ZAWOR_3", 1.5f), ("AP_BLOKADA", 1f), ("AP", 1f), ("KURS_AP", (float)(1.5 / Jedn.Deg)), ("PRZEP_L", 1f), ("PRZEP_P", 1f) }) y.K.Ustaw(Kabina.I(id), v);
        double pMax = 0; string slad = "";
        for (int i = 0; i < sek * 120; i++)
        {
            if (i == 1200) { if (lewe) s.Urwij(0); if (prawe) s.Urwij(1); }
            s.Ster.Pochylenie = s.Ster.Przechylenie = s.Ster.Kierunek = 0;
            b.Krok(Dt, s, y); y.Krok(Dt, s); s.Krok(Dt); y.Meldunki.Clear();
            s.Q.Katy(out _, out _, out double p); pMax = Math.Max(pMax, Math.Abs(p) / Jedn.Deg);
            if (i % 3600 == 3599) slad += $" | h{s.Poz.Y:F0} {s.IasKt:F0}kt prz{p / Jedn.Deg:F0} gaz{s.Ster.Przepustnica[0]:F2}{(y.ApWlaczony ? " AP" : "")}";
        }
        return $"przechył do {pMax:F0}{slad}";
    }

    /// <summary>Na żądanie (zlom_lot_ogon): największe siły na usterzeniu w próbach, z których wzięto Samolot.LimitPoziom i LimitPion.</summary>
    public static void Ogon(Geometria geo)
    {
        var z = new List<(double kt, double p, double k, double trym)>();
        foreach (double kt in new[] { 120.0, 160, 210, 240 }) foreach (var (p, k, t) in new[] { (1.0, 0.0, 0.0), (2, 0, 1), (-2, 0, -1), (0, 1, 0), (0, 2, 0), (1, 2, 0) }) z.Add((kt, p, k, t));
        foreach (var w in z.AsParallel().AsOrdered().Select(q =>
        {
            var s = new Samolot(geo, 50000); s.Wiatr.Turbulencja = 0.6; s.UstawWPowietrzu(new W3(0, 1500, 0), 0, q.kt);
            for (int i = 0; i < 120 * 6 && !s.Urwane[0] && !s.Urwane[1]; i++) { s.Ster.Pochylenie = q.p; s.Ster.Kierunek = i < 360 ? q.k : -q.k; s.Ster.TrymWys = q.trym; s.Krok(Dt); }
            return $"  {q.kt:F0} kt, drążek {q.p}, pedał {q.k}, trymer {q.trym}: poziome {s.MaxSilaPoziom / 1000:F1} kN, pionowy {s.MaxSilaPion / 1000:F1} kN, skrzydła {(s.Urwane[0] || s.Urwane[1] ? "urwane" : "całe")}, ogon {s.OgonMaska}";
        })) Console.WriteLine(w);
    }
}
