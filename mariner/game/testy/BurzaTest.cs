using System;
using Mariner.Sim;

/// <summary>Lot w burzy: osobne podmuchy na każdym pasie skrzydła i na ogonie przechylają i rzucają samolotem, ale pilot
/// i autopilot go utrzymują, a skrzydło wytrzymuje przy prędkości przelotowej. W pogodny dzień nic się nie zmienia.</summary>
static class BurzaTest
{
    const double Dt = 1.0 / 120;

    public class Wynik
    {
        public double GRms, GMin = 9, GMax = -9, PrzeRms, PrzeMax, PochMax, OmZRms, OmZMax, WysMin = 1e9, WysMax, IasMin = 1e9, IasMax, RoznRms, SredNat; public bool Urwane; public double Pogiete;
        public override string ToString() => $"nat {SredNat:F1} m/s | g RMS {GRms:F3} ({GMin:F2}…{GMax:F2}) | przechył RMS {PrzeRms:F1}° maks. {PrzeMax:F1}°, prędkość przechyłu RMS {OmZRms:F1} maks. {OmZMax:F1} °/s | pochylenie do {PochMax:F1}° | różnica skrzydeł {RoznRms:F2} g | wys. {WysMin:F0}…{WysMax:F0} m, {IasMin:F0}…{IasMax:F0} kt{(Pogiete > 0 ? $" | pogięcie {Pogiete:F2}" : "")}{(Urwane ? " | URWANE SKRZYDŁO" : "")}";
    }

    /// <summary>Pilot trzyma skrzydła poziomo i wysokość; sterowanie = 0 to puszczone przechylenie.</summary>
    public static Wynik Lot(Geometria geo, double turb, double wys, double sek, double x = 0, double z = 0, double pilot = 1, double kt = 130, bool pogoda = false, double lb = 50000)
    {
        var s = new Samolot(geo, lb); s.Wiatr.Turbulencja = pogoda ? Pogoda.Turb : turb; s.Wiatr.PredkoscKt = pogoda ? Pogoda.WiatrKt : 12; s.Wiatr.ZKierunku = Pogoda.WiatrZ;
        s.UstawWPowietrzu(new W3(x, wys, z), 0, kt);
        var w = new Wynik(); int n = 0; double calka = 0;
        for (int i = 0; i < 120 * sek; i++)
        {
            s.Q.Katy(out _, out double poch, out double prze);
            double celPoch = Math.Clamp(3 + 0.04 * (wys - s.Poz.Y) - 0.5 * s.Vy, -4, 9);
            calka = Math.Clamp(calka + 0.03 * (celPoch - poch / Jedn.Deg) * Dt, -0.6, 0.6);
            s.Ster.Pochylenie = Math.Clamp(0.12 * (celPoch - poch / Jedn.Deg) + calka - 2.0 * s.Om.X, -1, 1);
            s.Ster.Przechylenie = pilot * Math.Clamp(-1.5 * prze + 0.8 * s.Om.Z, -1, 1);
            s.Ster.Kierunek = Math.Clamp(3 * s.Beta, -1, 1);
            for (int k = 0; k < 2; k++) s.Ster.Przepustnica[k] = Math.Clamp(0.55 + 0.03 * (kt - s.IasKt), 0.2, 1);
            s.Krok(Dt);
            if (i < 360) continue;
            n++; double g = s.Nz, pr = prze / Jedn.Deg, om = s.Om.Z / Jedn.Deg, r = (s.SilaNosnaStrony[1] - s.SilaNosnaStrony[0]) / (s.Masa * Jedn.G);
            w.GRms += (g - 1) * (g - 1); w.GMin = Math.Min(w.GMin, g); w.GMax = Math.Max(w.GMax, g);
            w.PrzeRms += pr * pr; w.PrzeMax = Math.Max(w.PrzeMax, Math.Abs(pr)); w.OmZRms += om * om; w.OmZMax = Math.Max(w.OmZMax, Math.Abs(om));
            w.PochMax = Math.Max(w.PochMax, Math.Abs(poch / Jedn.Deg - 3)); w.RoznRms += r * r; w.SredNat += s.Wiatr.Natezenie(s.Poz.Y, s.Czas, s.Poz);
            w.WysMin = Math.Min(w.WysMin, s.Poz.Y); w.WysMax = Math.Max(w.WysMax, s.Poz.Y); w.IasMin = Math.Min(w.IasMin, s.IasKt); w.IasMax = Math.Max(w.IasMax, s.IasKt);
        }
        w.GRms = Math.Sqrt(w.GRms / n); w.PrzeRms = Math.Sqrt(w.PrzeRms / n); w.OmZRms = Math.Sqrt(w.OmZRms / n); w.RoznRms = Math.Sqrt(w.RoznRms / n); w.SredNat /= n;
        foreach (var p in s.Pasy) if (!p.Aktywny) w.Urwane = true; w.Pogiete = Math.Max(Math.Abs(s.Pogiecie[0]), Math.Abs(s.Pogiecie[1]));
        return w;
    }

    public static void Uruchom(Geometria geo, Action<string, bool, string> sprawdz)
    {
        // Pogoda wyłączona: turbulencja podana wprost, więc każdy lot jest osobny i mogą iść równolegle
        var zad = new Func<Wynik>[]
        {
            () => Lot(geo, 0.6, 600, 40), () => Lot(geo, 1.9, 600, 60), () => Lot(geo, 4.6, 600, 60), () => Lot(geo, 5.6, 600, 60, lb: 56000),
            () => Lot(geo, 4.6, 600, 60, kt: 100), () => Lot(geo, 4.6, 600, 60, 40000, -25000), () => Lot(geo, 4.6, 600, 15, pilot: 0),
        };
        var w = new Wynik[zad.Length];
        System.Threading.Tasks.Parallel.For(0, zad.Length, i => w[i] = zad[i]());
        sprawdz("pogodnie: bez podmuchów burzowych", w[0].PrzeMax < 1.5 && w[0].GRms < 0.04, $"{w[0]}");
        sprawdz("burza pod chmurą: przechyla i podrzuca, ale nie wytrąca", w[1].PrzeMax is > 3 and < 15 && w[1].GRms is > 0.09 and < 0.2, $"{w[1]}");
        foreach (int i in new[] { 2, 5 })
            sprawdz("chmura burzowa: rzuca mocno, pilot utrzymuje", w[i].PrzeMax is > 4 and < 30 && w[i].GRms is > 0.15 and < 0.4 && w[i].OmZMax > 6, $"{w[i]}");
        sprawdz("ciężki samolot przy 130 kt wytrzymuje chmurę burzową", !w[3].Urwane && w[3].Pogiete == 0 && w[2].Pogiete == 0, $"{w[3]}");
        sprawdz("wolny lot 100 kt w chmurze burzowej: bez utraty panowania", w[4].PrzeMax < 35 && w[4].WysMin > 400, $"{w[4]}");
        sprawdz("puszczone lotki: podmuchy same przechylają samolot", w[6].PrzeMax > 6, $"{w[6]}");
        Autopilot(geo, sprawdz);
    }

    /// <summary>Autopilot z gry (Sperry) w chmurze burzowej przez 2 min, stery puszczone.</summary>
    static void Autopilot(Geometria geo, Action<string, bool, string> sprawdz)
    {
        var s = new Samolot(geo, 50000); s.Wiatr.Turbulencja = 4.6; s.Wiatr.PredkoscKt = 12; s.UstawWPowietrzu(new W3(0, 900, 0), 100 * Jedn.Deg, 135);
        var y = new Systemy { LosoweAwarie = false }; y.Gotowy(s, true);
        foreach (var (id, v) in new[] { ("AP_KLATKA_K", 1f), ("AP_KLATKA_H", 1f), ("AP_ZAWOR_1", 1.5f), ("AP_ZAWOR_2", 1.5f), ("AP_ZAWOR_3", 1.5f), ("AP_BLOKADA", 1f), ("AP", 1f), ("KURS_AP", 100f) })
            y.K.Ustaw(Kabina.I(id), v);
        double maks = 0, blad = 0;
        for (int i = 0; i < 120 * 120; i++)
        {
            s.Ster.Pochylenie = s.Ster.Przechylenie = s.Ster.Kierunek = 0; y.Krok(Dt, s); s.Krok(Dt);
            s.Q.Katy(out double kurs, out _, out double prze); maks = Math.Max(maks, Math.Abs(prze) / Jedn.Deg); blad = Math.Max(blad, Math.Abs(kurs / Jedn.Deg - 100));
        }
        sprawdz("autopilot w chmurze burzowej trzyma samolot", y.ApWlaczony && maks < 35 && blad < 25 && s.Poz.Y > 600, $"przechył do {maks:F1}°, kurs ±{blad:F0}°, wysokość {s.Poz.Y:F0} m (z 900), {s.IasKt:F0} kt");
    }

    /// <summary>Na żądanie: liczby bez oceny.</summary>
    public static void Tabela(Geometria geo)
    {
        void Rob((string, Func<Wynik>)[] z) { var w = new string[z.Length]; System.Threading.Tasks.Parallel.For(0, z.Length, i => w[i] = $"  {z[i].Item1}: {z[i].Item2()}"); foreach (var x in w) Console.WriteLine(x); }
        Rob(new (string, Func<Wynik>)[]
        {
            ("turb 0,6", () => Lot(geo, 0.6, 600, 60)), ("turb 1,5", () => Lot(geo, 1.5, 600, 60)), ("turb 3", () => Lot(geo, 3, 600, 60)), ("turb 4,6", () => Lot(geo, 4.6, 600, 60)), ("turb 5,6", () => Lot(geo, 5.6, 600, 60)),
            ("5,6, 165 kt", () => Lot(geo, 5.6, 600, 60, kt: 165)), ("5,6, 56 000 lb", () => Lot(geo, 5.6, 600, 60, lb: 56000)), ("5,6, 190 kt", () => Lot(geo, 5.6, 1500, 60, kt: 190)), ("4,6, 100 kt", () => Lot(geo, 4.6, 600, 60, kt: 100)), ("4,6, puszczone lotki 10 s", () => Lot(geo, 4.6, 600, 10, pilot: 0)),
        });
        try
        {
            foreach (var r in new[] { RodzajPogody.Pogodnie, RodzajPogody.Szkwaly, RodzajPogody.Burza })
            {
                Pogoda.Ustaw(r, 1944);
                Rob(new (string, Func<Wynik>)[] { ($"{r}, 200 m", () => Lot(geo, 0, 200, 240, pogoda: true)), ($"{r}, 900 m", () => Lot(geo, 0, 900, 240, pogoda: true)) });
            }
        }
        finally { Pogoda.Ustaw(RodzajPogody.Pogodnie, 1944, false); }
    }
}
