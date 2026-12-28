// Płyty pancerne PBM: zatrzymują pociski i odłamki, zanim dolecą do ludzi (RanyZalogi) i sprzętu (SystemyInstalacje). Liczy host.
// Które płyty i mniej więcej gdzie: AN 01-35ED-1 (PBM-5), „Gunfire protection”, rys. 3–8: 2 za fotelami pilotów, 6 na stacji 296 za pokładem
// lotniczym (rys. 4: od burty prawej trochę za oś, wysokość ok. 2,0–3,25 m; u nas stacja 296 = z 7,10), po 1 za włazami strzelców burtowych,
// osłona twarzy i ciała strzelca w każdej wieżyczce (jeździ z nią), 2 przy górnym i dolnym przewodzie paliwa.
// ZGADNIĘTE: grubości poza wieżyczkami (instrukcja ich nie podaje), wymiary płyt, miejsce obu płyt przewodów paliwa, zdolność przebijania.
// Pocisk, który przebije płytę, leci dalej jak bez niej. Pociski 20 i 25 mm wybuchają na poszyciu, do płyt dochodzą tylko odłamki.
using System;

namespace Mariner.Sim;

/// <summary>Prostokątna płyta w układzie modelu: środek, prostopadła i dwie osie w jej płaszczyźnie (jednostkowe) z połówkami wymiarów.</summary>
public readonly record struct Plyta(string Nazwa, W3 Srodek, W3 U, double Pu, W3 V, double Pv, double Mm)
{
    public W3 Normalna => W3.Cross(U, V);

    /// <summary>Odległość od a wzdłuż jednostkowego kier do płyty (ujemna: nie trafia) i kosinus kąta z prostopadłą.</summary>
    public double Odleglosc(W3 a, W3 kier, out double kos)
    {
        var n = Normalna;
        double k = W3.Dot(kier, n); kos = Math.Abs(k);
        if (kos < 1e-6) return -1;
        double t = W3.Dot(Srodek - a, n) / k;
        if (t < 0) return -1;
        var d = a + kier * t - Srodek;
        return Math.Abs(W3.Dot(d, U)) <= Pu && Math.Abs(W3.Dot(d, V)) <= Pv ? t : -1;
    }
}

public sealed class Pancerz
{
    /// <summary>Testy i porównania: false = jak przed 2026-12-26, płyt nie ma.</summary>
    public static bool Wlaczony = true;
    public const int Stale = 12;    // ile płyt stoi w miejscu; dalej po dwie (ciało, twarz) na wieżyczkę
    public static readonly string[] Wiezyczki = { "BOW", "DORSAL", "TAIL" };
    static readonly double[] MmWiezy = { 15.9, 12.7, 12.7 };    // 5/8″ dziób, 1/2″ grzbiet; ogon przyjęty jak grzbiet
    // oś obrotu w pionie (PBM3D_geometria.json, WIEZ_*_EL), płyta twarzy z modelu (w przód, w górę od osi), środek osłony ciała nad stępką
    static readonly (W3 Os, double Przod, double Gora, double CialoY)[] Wieza =
        { (new W3(0, 2.86, 0.58), 0.30, 0.06, 2.50), (new W3(0, 4.60, 14.36), 0.18, -0.17, 4.10), (new W3(0, 5.28, 23.665), 0.18, -0.17, 4.78) };

    static readonly W3 X = new(1, 0, 0), Y = new(0, 1, 0);
    static Plyta Poprzeczna(string n, double x0, double x1, double y0, double y1, double z, double mm = 9.5) =>
        new(n, new W3((x0 + x1) / 2, (y0 + y1) / 2, z), X, (x1 - x0) / 2, Y, (y1 - y0) / 2, mm);

    public readonly Plyta[] Plyty = new Plyta[Stale + 6];

    public Pancerz()
    {
        int n = 0;
        foreach (var (nazwa, x) in new[] { ("za fotelem pilota", -0.5), ("za fotelem drugiego pilota", 0.5) })
        {   // 50 × 80 cm za oparciem, pochylona z nim o 10° (m05_24_kokpit.py)
            var v = new W3(0, Math.Cos(10 * Jedn.Deg), Math.Sin(10 * Jedn.Deg));
            Plyty[n++] = new Plyta(nazwa, new W3(x, 2.98, 3.585) + v * 0.40, X, 0.25, v, 0.40, 9.5);
        }
        for (int w = 0; w < 2; w++)
            for (int k = 0; k < 3; k++)
                Plyty[n++] = Poprzeczna("za pokładem lotniczym", -0.35 + 0.467 * k, -0.35 + 0.467 * (k + 1), 2.0 + 0.625 * w, 2.625 + 0.625 * w, 7.12);
        Plyty[n++] = Poprzeczna("przy lewym włazie burtowym", -1.10, -0.55, 1.70, 2.75, 14.80);
        Plyty[n++] = Poprzeczna("przy prawym włazie burtowym", 0.55, 1.10, 1.70, 2.75, 14.80);
        Plyty[n++] = Poprzeczna("przy górnym przewodzie paliwa", -1.05, 1.05, 3.13, 4.0, 7.86);
        Plyty[n++] = Poprzeczna("przy dolnym przewodzie paliwa", -1.20, -0.35, 2.2, 3.08, 7.98);
        for (int i = 0; i < 3; i++) Obroc(i, i == 2 ? Math.PI : 0, 0);
    }

    /// <summary>Wieżyczka i celuje w azymut az (0 = dziób, + w lewo jak Strzelanie.Kierunek) i podniesienie el, rad.</summary>
    public void Obroc(int i, double az, double el)
    {
        var (os, przod, gora, cialoY) = Wieza[i];
        var p0 = new W3(-Math.Sin(az), 0, -Math.Cos(az)); var bok = new W3(Math.Cos(az), 0, -Math.Sin(az));
        var p = p0 * Math.Cos(el) + Y * Math.Sin(el); var g = Y * Math.Cos(el) - p0 * Math.Sin(el);
        Plyty[Stale + 2 * i] = i == 0
            // dziobowa: płyta w kuli, pod szybą pancerną i przed skrzynkami amunicji, jedzie z całą kulą; wymiary z wolnego miejsca w modelu WIEZ_BOW.glb (zgadnięte)
            ? new Plyta("przed strzelcem", os + p * 0.34 - g * 0.24, bok, 0.20, g, 0.10, MmWiezy[i])
            : new Plyta("przed strzelcem", new W3(os.X, cialoY, os.Z) + p0 * 0.34, bok, 0.26, Y, 0.26, MmWiezy[i]);
        Plyty[Stale + 2 * i + 1] = new Plyta("przed twarzą strzelca", os + p * przod + g * gora, bok, i == 0 ? 0.17 : 0.15, g, 0.10, MmWiezy[i]);
    }

    /// <summary>Ile mm płyty przebija pocisk, który trafia w nią prosto, po przejściu przez poszycie (zgadnięte). 20/25 mm: same odłamki.
    /// 9,5 mm zatrzymuje 7,7 mm i odłamki zawsze, a 13,2 mm dopiero przy kącie ponad ok. 30°; płyty wieżyczek zatrzymują wszystko.</summary>
    public static double Przebija(RodzajBroni r) => r switch { RodzajBroni.Km132 => 11, RodzajBroni.Dzialko20 => 4, _ => 6 };

    /// <summary>Droga od a w kierunku kier (jednostkowy) do płyty, która zatrzyma ten pocisk; bez płyty: max.</summary>
    public double Dokad(W3 a, W3 kier, double max, RodzajBroni r) => Dokad(a, kier, max, r, out _);
    public double Dokad(W3 a, W3 kier, double max, RodzajBroni r, out string? plyta)
    {
        plyta = null;
        if (!Wlaczony) return max;
        double pb = Przebija(r);
        foreach (var p in Plyty)
        {
            double t = p.Odleglosc(a, kier, out double kos);
            if (t >= 0 && t < max && p.Mm / kos > pb) { max = t; plyta = p.Nazwa; }
        }
        return max;
    }

    /// <summary>Czy płyta zasłania punkt b przed odłamkami lecącymi z a (każda zatrzymuje odłamki).</summary>
    public bool Zaslania(W3 a, W3 b) => Zatrzyma(a, b, RodzajBroni.Dzialko20);

    /// <summary>Czy pocisk r lecący z a do b zatrzyma się po drodze w płycie.</summary>
    public bool Zatrzyma(W3 a, W3 b, RodzajBroni r)
    {
        var d = b - a; double l = d.Dl;
        return l > 1e-6 && Dokad(a, d / l, l, r) < l;
    }
}
