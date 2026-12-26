// Baza na lądzie na Darrit (atol Majuro): po czym się chodzi (podłogi, molo, schody) i o co się obija (ściany, meble, burty).
// Bez Godota (test: baza). Wymiary przepisane z tools/models/baza/baza.py; układ bazy: x wschód, z południe od Poczatek, y nad poziomem morza.
using System;
using System.Collections.Generic;

namespace Mariner.Sim;

public static class BazaLadowa
{
    /// <summary>Początek układu bazy w świecie: 36 m w głąb lądu od brzegu laguny na wysokości pochylni (brzeg biegnie na skos, więc niżej jest plaża dopiero za molem). Zero, gdy nie ma atoli.</summary>
    public static W3 Poczatek { get; private set; }
    public static bool Jest { get; private set; }

    public const double Grunt = 2.5;
    public static readonly W3 StartGracza = new(80.2, 2.75, 40.0), Oficer = new(90.05, 2.75, 40.75), Lodz = new(-19.2, 0, 65.2);
    public const double KursStartu = Math.PI / 2;     // twarzą na wschód, do mapy
    public const double ZasiegLodzi = 2.6, ZasiegOdprawy = 9;
    const double R = 0.24;                            // m, promień chodzącego
    const double Prog = 0.42;                         // m, najwyższy stopień w górę; niżej o więcej niż Uskok = krawędź, nie wchodzi się
    const double Uskok = 0.75;

    // podłogi: prostokąt i wysokość na końcach x0 i x1 (schody jako pochylnia)
    readonly record struct Podl(double X0, double X1, double Z0, double Z1, double H0, double H1);
    readonly record struct Klocek(double X0, double X1, double Z0, double Z1, double Dol, double Gora);
    static readonly List<Podl> podlogi = new();
    static readonly List<Klocek> klocki = new();
    static readonly List<(double X0, double Z0, double X1, double Z1, double W)> drogi = new();   // odcinki dróg z koralu, W = pół szerokości

    static BazaLadowa()
    {
        void P(double x0, double x1, double z0, double z1, double h0, double? h1 = null) => podlogi.Add(new(x0, x1, z0, z1, h0, h1 ?? h0));
        void K(double x0, double x1, double z0, double z1, double g = 9, double d = 0) => klocki.Add(new(x0, x1, z0, z1, d, g));
        // barak odpraw: środek (84; 40), 14,6 × 6,1 m, przód na zachód
        P(76.7, 91.3, 37.05, 42.95, 2.75); P(75.9, 76.7, 39.3, 40.7, 2.62);
        K(75.4, 92.6, 36.9, 37.6); K(75.4, 92.6, 42.4, 43.1);              // boki (blacha pochyla się ku środkowi)
        K(91.15, 91.4, 37, 43); K(76.6, 76.8, 37, 39.52); K(76.6, 76.8, 40.48, 43);
        K(75.75, 76.65, 39.36, 39.50);                                     // otwarte drzwi
        for (int r = 0; r < 5; r++) for (int s = -1; s <= 1; s += 2) { double x = 80.4 + 1.12 * r, z = 40 + s * 1.62; K(x - .17, x + .17, z - .98, z + .98, 3.2); }
        K(89.1, 89.9, 41.0, 42.5, 3.6); K(88.9, 89.8, 37.6, 38.9);         // stół oficera, tablica
        K(77.1, 77.8, 41.3, 42.65, 3.6);                                   // stolik z kawą
        // molo, schody, pomost
        P(-85, 62, 57.85, 62.2, 2.6); P(-16.1, -12.0, 62.2, 63.75, 0.95, 2.6); P(-22.2, -16.1, 62.2, 63.75, 0.95);
        foreach (double x in new double[] { 40, 14, -12, -38, -64, -83 }) K(x - .06, x + .06, 57.8, 58.0);
        K(-31.8, -29.4, 58.2, 59.1); K(-58.7, -57.3, 58.0, 59.0); K(-56.4, -54.3, 58.0, 58.8); K(-11.4, -11.1, 61.9, 62.1);
        // biuro kapitana portu: 6,4 × 10 m, weranda od zachodu
        P(38.9, 47.2, 27, 37, 2.95); P(38.2, 38.9, 31.2, 32.8, 2.72); K(40.8, 47.2, 27, 37);
        // baraki, hangar
        foreach (double z in new double[] { -34, -22, -10, 60 }) K(98.7, 113.3, z - 3.05, z + 3.05);
        K(31.9, 44.1, -58.2, -33.8);
        // namioty: podest i prycze
        foreach (var (x, z) in new (double, double)[] { (100, 78), (109, 79), (118, 77), (101, 89), (110, 90), (119, 88) })
        {
            P(x - 2.44, x + 2.44, z - 2.44, z + 2.44, 2.64); K(x - .06, x + .06, z - .06, z + .06);
            foreach (int a in new[] { -1, 1 }) { K(x + a * 1.7 - .34, x + a * 1.7 + .34, z - 1.85, z + .05, 3.2); K(x + a * 1.7 - .34, x + a * 1.7 + .34, z + .3, z + 2.2, 3.2); }
        }
        // drobiazgi na gruncie
        foreach (double t in new[] { -1.2, -0.4, 0.4, 1.2 }) { double x = 66.7 + t * Math.Cos(62 * Jedn.Deg), z = 42.6 - t * Math.Sin(62 * Jedn.Deg); K(x - .62, x + .62, z - .62, z + .62, 3.6); }   // łazik
        K(60.1, 62.7, 65.6, 67.7); K(59.1, 59.3, 65.6, 66.8); K(74.0, 75.3, 45.0, 47.0); K(70.1, 70.3, 50.3, 50.5); K(53.8, 54.2, 44.8, 45.2); K(71.6, 73.6, 34.5, 34.9, 3);
        foreach (var (x, z) in new (double, double)[] { (66, 57), (76.3, 33.5), (92, 31), (96, 12), (96, -14), (96, -40) }) K(x - .13, x + .13, z - .13, z + .13);
        for (int i = 0; i < 12; i++) { double a = (-100 + 200 * (i + .5) / 12) * Jedn.Deg, x = 57.5 + 2.4 * Math.Cos(a), z = 22 + 2.4 * Math.Sin(a); K(x - .25, x + .25, z - .25, z + .25, 3.4); }
        // plac z betonu i pochylnia
        P(8, 68, -25, 23, 2.6); P(-14, 8, -7, 7, 2.6); P(-59, -14, -7, 7, -1.8, 2.6);
        void D(double sz, params (double X, double Z)[] p) { for (int i = 1; i < p.Length; i++) drogi.Add((p[i - 1].X, p[i - 1].Z, p[i].X, p[i].Z, sz / 2)); }
        D(2.6, (75.2, 40), (72.5, 42.5), (68.5, 52), (65.5, 58), (61.5, 60)); D(2.4, (68.8, 51), (63, 40), (57, 30), (50, 20));
        D(2.6, (66, 58.5), (80, 66), (97, 68.5), (112, 68), (124, 70)); D(3.4, (97, 68.5), (97.5, 40), (97.5, 0), (97.5, -40)); D(3.4, (97.5, 8), (80, 8), (66, 6));
    }

    /// <summary>Po wczytaniu atoli: od laguny na wschód wzdłuż z = −2300 m (ok. 7,12° N) do pierwszego lądu.</summary>
    public static void Ustaw()
    {
        Jest = false; Poczatek = W3.Zero;
        if (!Atole.Wczytane) return;
        double x = 0; while (x < 6000 && Atole.Rodzaj(x, -2300) != RodzajTerenu.Lad) x += 2;
        Poczatek = new W3(x + 36, 0, -2300); Jest = true;
    }

    public static W3 Swiat(W3 b) => b + Poczatek;
    public static W3 Lokalnie(W3 s) => s - Poczatek;
    /// <summary>Punkt świata na terenie bazy (z molem i zapasem).</summary>
    public static bool Teren(double x, double z) { x -= Poczatek.X; z -= Poczatek.Z; return Jest && x > -95 && x < 145 && z > -75 && z < 105; }

    /// <summary>Roślinność nie rośnie na budynkach, drogach i placu. Między namiotami i przy barakach zostają pojedyncze palmy.</summary>
    public static bool BezRoslin(double x, double z, double promien)
    {
        if (!Teren(x, z)) return false;
        x -= Poczatek.X; z -= Poczatek.Z; double r = promien;
        bool W(double x0, double x1, double z0, double z1) => x > x0 - r && x < x1 + r && z > z0 - r && z < z1 + r;
        return W(-62, 70, -26, 72) || W(68, 93, 34, 56) || W(94, 114, -40, 66) || W(66, 98, 3, 12) || W(64, 126, 56, 95) || W(28, 47, -62, -30) || W(110, 126, 20, 36);
    }

    /// <summary>Punkt układu bazy, gdzie nie rośnie trawa: droga, plac, molo, podłoga albo mebel (z zapasem m).</summary>
    public static bool Goly(double u, double w, double zapas)
    {
        foreach (var p in podlogi) if (u > p.X0 - zapas && u < p.X1 + zapas && w > p.Z0 - zapas && w < p.Z1 + zapas) return true;
        foreach (var k in klocki) if (k.Dol < 1 && u > k.X0 && u < k.X1 && w > k.Z0 && w < k.Z1) return true;
        foreach (var d in drogi) if (OdDrogi(d, u, w) < zapas) return true;
        return false;
    }

    static double OdDrogi((double X0, double Z0, double X1, double Z1, double W) d, double u, double w)
    {
        double ex = d.X1 - d.X0, ez = d.Z1 - d.Z0, s = Math.Clamp(((u - d.X0) * ex + (w - d.Z0) * ez) / (ex * ex + ez * ez), 0, 1), a = u - d.X0 - s * ex, b = w - d.Z0 - s * ez;
        return Math.Sqrt(a * a + b * b) - d.W;
    }

    /// <summary>Wysokość podłogi albo gruntu pod kimś, kto ma stopy na y (układ świata); null = głęboka woda. Pod molem się przechodzi.</summary>
    public static double? Wysokosc(double x, double z, double y)
    {
        double? t = Atole.WysokoscDna(x, z);
        if (!Teren(x, z)) return t;
        double u = x - Poczatek.X, w = z - Poczatek.Z;
        foreach (var p in podlogi)
        {
            if (u < p.X0 || u > p.X1 || w < p.Z0 || w > p.Z1) continue;
            double h = p.H0 + (p.H1 - p.H0) * (u - p.X0) / (p.X1 - p.X0);
            if (h <= y + Prog && (t == null || h > t)) t = h;
        }
        foreach (var d in drogi)                       // droga usypana z koralu: płaska, na brzegach skarpa do gruntu
        {
            double odl = OdDrogi(d, u, w), h = Grunt + 0.04 - Math.Max(0, odl) * 1.2;
            if (odl < 0.5 && h <= y + Prog && (t == null || h > t)) t = h;
        }
        return t;
    }

    /// <summary>Krok z (x, z) o (dx, dz) ze stopami na y: ślizga się po ścianach i zatrzymuje na krawędzi mola.</summary>
    public static (double X, double Z) Krok(double x, double z, double y, double dx, double dz)
    {
        if (!Teren(x, z)) return (x + dx, z + dz);
        bool Wolno(double a, double b)
        {
            double h0 = Wysokosc(x, z, y) ?? -1, h = Wysokosc(a, b, y) ?? -1;
            return h >= h0 - Uskok || h0 < 0.5;       // z plaży do wody wolno, z mola i pomostu nie
        }
        if (!Wolno(x + dx, z + dz)) { if (Wolno(x + dx, z)) dz = 0; else if (Wolno(x, z + dz)) dx = 0; else dx = dz = 0; }
        double u = x + dx - Poczatek.X, w = z + dz - Poczatek.Z;
        foreach (var k in klocki)
        {
            if (y > k.Gora - 0.05 || y + 1.7 < k.Dol) continue;
            double px = Math.Clamp(u, k.X0, k.X1), pz = Math.Clamp(w, k.Z0, k.Z1), ex = u - px, ez = w - pz, d = Math.Sqrt(ex * ex + ez * ez);
            if (d >= R) continue;
            if (d > 1e-6) { u = px + ex / d * R; w = pz + ez / d * R; continue; }
            double l = u - k.X0, p = k.X1 - u, g = w - k.Z0, s = k.Z1 - w, m = Math.Min(Math.Min(l, p), Math.Min(g, s));   // środek w klocku: najkrótszą drogą na zewnątrz
            if (m == l) u = k.X0 - R; else if (m == p) u = k.X1 + R; else if (m == g) w = k.Z0 - R; else w = k.Z1 + R;
        }
        if (!Wolno(u + Poczatek.X, w + Poczatek.Z)) return (x, z);   // przeszkoda nie może zepchnąć z mola
        return (u + Poczatek.X, w + Poczatek.Z);
    }

    /// <summary>Stoi na pomoście albo schodach przy motorówce.</summary>
    public static bool PrzyLodzi(W3 s)
    {
        if (!Jest) return false;
        var b = Lokalnie(s); double dx = Math.Max(0, Math.Abs(b.X - Lodz.X) - 3), dz = b.Z - Lodz.Z;
        return Math.Sqrt(dx * dx + dz * dz) < ZasiegLodzi && b.Y < 2;
    }
    public static bool WBaraku(W3 s) { var b = Lokalnie(s); return Jest && b.X > 76.7 && b.X < 91.3 && b.Z > 37 && b.Z < 43; }
}
