// Zrzuty i próby: --rozbieg=kt od razu przewija rozbieg do zadanej prędkości i dalej prowadzi go pilot testowy (pełny gaz, klapy 20°,
// trym 4,5° na redanie, potem 5° w powietrzu). Bez tego nie dało się obejrzeć wody, szyby ani drgań w czasie startu.
using System;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class Gra
{
    double? rozbiegKt;
    double rozbiegCalka; bool rozbiegPrzewiniety, rozbiegNaWodzie = true;

    /// <summary>Host, po złożeniu sterów załogi, przed krokiem fizyki.</summary>
    void RozbiegProba(double delta)
    {
        if (rozbiegKt is not double kt) return;
        if (!rozbiegPrzewiniety)
        {
            rozbiegPrzewiniety = true;
            sim.KlapyKat = 0.5; sys.K.Ustaw(Kabina.I("KLAPY"), 2); sim.Ster.TrymWys = 0.3;
            for (int i = 0; i < 120 * 90 && sim.IasKt < kt; i++) { RozbiegStery(1.0 / 120); sys.Krok(1.0 / 120, sim); sim.Krok(1.0 / 120); }
            prevPoz = sim.Poz; prevQ = sim.Q;
            GD.Print($"ROZBIEG przewinięty: {sim.IasKt:F0} kt, t {sim.Czas:F1} s, mokro {sys.Mokro:F2}");
        }
        RozbiegStery(delta);
        if (Drgania.Dno.Nowe > 0) GD.Print($"ROZBIEG uderzenie {Drgania.Dno.Nowe:F2} przy {sim.IasKt:F0} kt, t {sim.Czas:F1} s");
        if (rozbiegNaWodzie != sim.NaWodzie && (rozbiegNaWodzie = sim.NaWodzie) is var w) GD.Print($"ROZBIEG {(w ? "woda" : "powietrze")} {sim.IasKt:F0} kt, klapy {sim.KlapyKat:F2}, t {sim.Czas:F1} s");
    }

    void RozbiegStery(double dt)
    {
        sys.K.Ustaw(Kabina.I("PRZEP_L"), 1); sys.K.Ustaw(Kabina.I("PRZEP_P"), 1);
        sim.Q.Katy(out _, out double poch, out double prze);
        double cel = (sim.NaWodzie ? 4.5 : 5) - poch / Jedn.Deg;
        rozbiegCalka = Math.Clamp(rozbiegCalka + 0.03 * cel * dt, -0.6, 0.6);
        sim.Ster.Pochylenie = Math.Clamp(0.25 * cel + rozbiegCalka - 2.0 * sim.Om.X, -1, 1);
        sim.Ster.Przechylenie = Math.Clamp(-1.5 * prze + 0.8 * sim.Om.Z, -1, 1);
        sim.Ster.Kierunek = Math.Clamp(-2 * sim.Om.Y, -1, 1);
    }
}
