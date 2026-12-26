// Chodzenie po pustych przedziałach (od M05.23): podłogi na kilku poziomach, schodki, pomost w tunelu ogonowym,
// grodzie przepuszczają tylko przez drzwi, ściany = wewnętrzna strona poszycia (półszerokość z modelu).
// Dane z PBM3D_geometria.json → "wnetrze" (tworzy je tools/models/m05_23_wnetrze.py, przenosi przygotuj_do_gry.py).
// Układ jak w modelu/grze: x w prawo, h (Y gry) nad stępką, s (Z gry) od nosa do tyłu. Bez Godota (testy w testy/).
using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Mariner.Sim;

public class GeoPodloga
{
    [JsonPropertyName("nazwa")] public string Nazwa { get; set; } = "";
    [JsonPropertyName("s")] public double[] S { get; set; } = Array.Empty<double>();
    [JsonPropertyName("h")] public double H { get; set; }
    [JsonPropertyName("x")] public double[]? X { get; set; }
    [JsonPropertyName("profil")] public double[][]? Profil { get; set; }     // schodki, pomost: [stacja, wysokość]
    [JsonPropertyName("profil_x")] public double[][]? ProfilX { get; set; }  // schodki w poprzek kadłuba: [x, wysokość]
    [JsonIgnore] public bool Pochyla => Profil is { Length: > 1 } || ProfilX is { Length: > 1 };
}

public class GeoGrodz
{
    [JsonPropertyName("nazwa")] public string Nazwa { get; set; } = "";
    [JsonPropertyName("s")] public double S { get; set; }
    [JsonPropertyName("h")] public double[] H { get; set; } = Array.Empty<double>();
    [JsonPropertyName("drzwi")] public double[][] Drzwi { get; set; } = Array.Empty<double[]>();   // [x środka, szerokość, próg h, wysokość]
}

public class GeoOtworPodlogi
{
    [JsonPropertyName("podloga")] public string Podloga { get; set; } = "";
    [JsonPropertyName("x")] public double[] X { get; set; } = Array.Empty<double>();
    [JsonPropertyName("s")] public double[] S { get; set; } = Array.Empty<double>();
}

public class GeoPolszer
{
    [JsonPropertyName("s")] public double[] S { get; set; } = Array.Empty<double>();
    [JsonPropertyName("h")] public double[] H { get; set; } = Array.Empty<double>();
    [JsonPropertyName("w")] public double[][] W { get; set; } = Array.Empty<double[]>();
}

public class GeoWnetrze
{
    [JsonPropertyName("podlogi")] public List<GeoPodloga> Podlogi { get; set; } = new();
    [JsonPropertyName("grodzie")] public List<GeoGrodz> Grodzie { get; set; } = new();
    [JsonPropertyName("otwory_podlog")] public List<GeoOtworPodlogi> OtworyPodlog { get; set; } = new();
    [JsonPropertyName("polszer")] public GeoPolszer Polszer { get; set; } = new();
    [JsonPropertyName("przeszkody")] public double[][] Przeszkody { get; set; } = Array.Empty<double[]>();   // meble: [x0, x1, s0, s1, h0, h1]
    [JsonPropertyName("drzwi_pokladu")] public double[]? DrzwiPokladu { get; set; }   // skrzydło drzwi nad schodkami 53, gdy zamknięte: jak mebel
}

public class Wnetrze
{
    public const double Krok = 0.40;
    public const double Schylony = 1.10;    // wysokość schylonego (stopy → czubek głowy) przy przechodzeniu pod belką grodzi        // najwyższy stopień, na który się wchodzi bez skakania
    public const double Promien = 0.22;     // pół szerokości ciała (odstęp od ścian i futryn)
    /// <summary>Odstęp ciała od mebli (pulpit, stoły, konsole). Mniejszy niż od ścian: między meblami przechodzi się bokiem.
    /// 2026-12-21: pilot nie mógł wyjść z fotela — między pulpitem trymerów (s 3,56) a stołem radaru (s 3,97) jest 0,41 m,
    /// a przy 0,22 potrzeba było 0,44 m.</summary>
    public const double PromienMebli = 0.18;
    public const double Biodro = 0.9;       // wysokość nad stopami, na której liczymy szerokość kadłuba
    readonly GeoWnetrze d;

    readonly double[][] zDrzwiami;          // meble i zamknięte drzwi na pokład lotniczy
    readonly GeoPodloga? schodki;           // schodki 53 (w poprzek kadłuba)

    public Wnetrze(GeoWnetrze dane)
    {
        d = dane;
        zDrzwiami = d.DrzwiPokladu is { Length: 6 } dp ? [.. d.Przeszkody, dp] : d.Przeszkody;
        schodki = d.Podlogi.Find(p => p.ProfilX is { Length: > 1 } && p.X is { Length: 2 });
    }
    public bool Jest => d.Podlogi.Count > 0;
    public double[][] Przeszkody => DrzwiZamkniete?.Invoke() == true ? zDrzwiami : d.Przeszkody;
    public (double Od, double Do) ZakresS => d.Polszer.S.Length > 1 ? (d.Polszer.S[0], d.Polszer.S[^1]) : (0, 0);

    /// <summary>Drzwi u góry schodków 53, w ściance między lewym przejściem a pokładem lotniczym (od 2026-12-26 zamiast klapy
    /// w podłodze): true = zamknięte, zatrzymują jak mebel. null = zawsze otwarte (testy, trasa bota).</summary>
    public Func<bool>? DrzwiZamkniete;

    /// <summary>Największy uskok w dół, na który da się zejść idąc (nie spada się przez otwór schodków ani z podestu;
    /// schodki pokonuje się po stopniach z profilu).</summary>
    public const double Zeskok = 0.6;

    /// <summary>Jaką część przesunięcia głowy (dx, dy, dz) od oczu (x, h, s) da się wykonać, 0…1: głowa nie wchodzi
    /// w poszycie (burty, dach, oszklenie), a stojącemu (stopy = wysokość stóp) nie w strop. Gdy oczy już są przy samym
    /// oszkleniu (fotel pilota), pilnuje tylko samych oczu, żeby dało się ruszyć głową w bok i w dół.</summary>
    public double PrzesunGlowe(double x, double h, double s, double dx, double dy, double dz, double? stopy)
    {
        double g = Miesci(x, h, s, h, stopy, Glowa) ? Glowa : 0.02;
        const int N = 12;
        for (int i = N; i > 0; i--)
        {
            double t = (double)i / N;
            if (Miesci(x + dx * t, h + dy * t, s + dz * t, h, stopy, g)) return t;
        }
        return 0;
    }

    bool Miesci(double x, double h, double s, double h0, double? stopy, double g)
    {
        if (PolSzer(s, h + g) < Math.Abs(x) + g || PolSzer(s, h) < Math.Abs(x) + g) return false;
        if (stopy is double st && h > h0 && Strop(x, s, st) is double sp && h + g > sp) return false;
        return true;
    }

    /// <summary>Wysokość podłogi w punkcie (x, s) dla kogoś, kto stoi na wysokości stop h; null = brak podłogi.
    /// Wybiera najwyższą podłogę nie wyżej niż h + stopień (schodki i pomost: wysokość z profilu).</summary>
    public double? Podloga(double x, double s, double h)
    {
        double? best = null;
        foreach (var p in d.Podlogi)
        {
            double zapas = p.ProfilX == null ? 0.05 : 0;   // szczeliny przy grodziach; schodki 53 kończą się na policzkach
            if (s < p.S[0] - zapas || s > p.S[1] + zapas) continue;
            if (p.X is { Length: 2 } && (x < p.X[0] || x > p.X[1])) continue;
            if (WOtworze(p.Nazwa, x, s)) continue;
            double hp = Wysokosc(p, x, s);
            if (PolSzer(s, hp + 0.05) < Math.Abs(x) + 0.02) continue;   // poza obrysem podłogi przy burcie
            if (hp <= h + Krok && (best == null || hp > best)) best = hp;
        }
        return best;
    }

    /// <summary>Najniższy strop nad głową (spód podłogi wyższego poziomu) albo null; pod pokładem lotniczym w kuchni trzeba się schylić.</summary>
    public double? Strop(double x, double s, double h)
    {
        double? best = null;
        foreach (var p in d.Podlogi)
        {
            if (s < p.S[0] || s > p.S[1] || p.Pochyla) continue;
            if (p.X is { Length: 2 } && (x < p.X[0] || x > p.X[1])) continue;
            if (WOtworze(p.Nazwa, x, s)) continue;
            double spod = p.H - 0.03;
            if (spod > h + Krok + 0.1 && (best == null || spod < best)) best = spod;
        }
        return best;
    }

    public const double Glowa = 0.12;      // promień głowy (odstęp oczu od poszycia nad głową i z boku)
    public const double OczyMin = 1.0;     // najniżej schylony
    public const double Schyl = 1.40;      // przeszkoda wisząca wyżej niż tyle nad stopami nie zatrzymuje, tylko każe się schylić

    /// <summary>Wysokość oczu nad stopami: normalnie ‘oczy’, pod niskim stropem albo pod dachem kadłuba
    /// (oszklenie kabiny nad podestem pilotów) schylony, nie niżej niż 1,0 m.</summary>
    public double Oczy(double x, double s, double h, double oczy)
    {
        double lim = oczy;
        if (Strop(x, s, h) is double st) lim = Math.Min(lim, st - h - Glowa);
        lim = Math.Min(lim, Dach(x, s, h + OczyMin) - h - Glowa);
        double min = OczyMin;
        // to, co wisi pod sufitem nisko (kanał nad mechanikiem 1,53 m nad pokładem): przechodzi się pod tym schylonym
        foreach (var p in Przeszkody)
        {
            double dol = p[4] - h;
            if (dol < Schyl || dol > oczy + Glowa + 0.05) continue;
            double dx = Math.Max(Math.Max(p[0] - x, x - p[1]), 0), ds = Math.Max(Math.Max(p[2] - s, s - p[3]), 0);
            double odl = Math.Sqrt(dx * dx + ds * ds);
            if (odl < 0.3) lim = Math.Min(lim, dol - Glowa + odl * 1.5);   // schylanie narasta płynnie od 0,3 m przed krawędzią
        }
        // drzwi grodzi (1,35–1,40 m, ogon 0,90 m): człowiek 1,75 m przechodzi schylony; wcześniej kamera szła przez nadproże.
        // Schylanie narasta od 0,6 m przed grodzią (2 m oczu na 1 m drogi), w progu oczy pod nadprożem.
        foreach (var g in d.Grodzie)
        {
            double ds = Math.Abs(s - g.S);
            if (ds > 0.6) continue;
            foreach (var dr in g.Drzwi)
            {
                if (Math.Abs(x - dr[0]) > dr[1] / 2 + 0.15 || h < dr[2] - 0.5 || h > dr[2] + 0.3) continue;
                double wDrzwiach = dr[2] + dr[3] - h - Glowa - 0.03 + Math.Max(0, ds - 0.1) * 2;
                if (wDrzwiach < lim) { lim = wDrzwiach; min = Math.Min(min, OczyWDrzwiachMin); }
            }
        }
        return Math.Clamp(lim, min, oczy);
    }

    public const double OczyWDrzwiachMin = 0.62;   // przez niskie drzwi ogonowe na ugiętych nogach

    /// <summary>Najwyższa wysokość nad punktem (x, s), na której głowa (oczy ± Glowa) mieści się jeszcze w poszyciu,
    /// szukana od wysokości 'od' w górę. Bez tego stojący na podeście pilotów miał oczy nad dachem kabiny.</summary>
    public double Dach(double x, double s, double od)
    {
        double ax = Math.Abs(x) + Glowa, h = od;
        if (PolSzer(s, h) < ax) return od;
        while (h < 6 && PolSzer(s, h + 0.05) >= ax) h += 0.05;
        // dokładnie, nie co 5 cm: przy schylaniu kamera szła w dół skokami
        double a = 0, b = 0.05;
        for (int i = 0; i < 6; i++) { double m = (a + b) / 2; if (PolSzer(s, h + m) >= ax) a = m; else b = m; }
        return h + a;
    }

    static double Wysokosc(GeoPodloga p, double x, double s) =>
        p.Profil is { Length: > 1 } ? Profil(p.Profil, s) : p.ProfilX is { Length: > 1 } ? Profil(p.ProfilX, x) : p.H;

    /// <summary>Czy (x, s) leży na schodkach 53 (pod drzwiami na pokład lotniczy), z zapasem m.</summary>
    public bool NaSchodkach(double x, double s, double m) =>
        schodki is { } p && x > p.X![0] - m && x < p.X[1] + m && s > p.S[0] - m && s < p.S[1] + m;

    /// <summary>Na schodkach 53, ale bliżej niż m od ich bocznej krawędzi (stamtąd spada się obok).</summary>
    public bool PrzyKrawedziSchodkow(double x, double s, double m) => NaSchodkach(x, s, 0) && (s < schodki!.S[0] + m || s > schodki.S[1] - m);

    bool WOtworze(string podl, double x, double s)
    {
        foreach (var o in d.OtworyPodlog)
            if (o.Podloga == podl && x > o.X[0] && x < o.X[1] && s > o.S[0] && s < o.S[1]) return true;
        return false;
    }

    /// <summary>Podprowadzenie do drzwi nad schodkami 53: idący w poprzek (dx) na wysokości drzwi dostaje krok wzdłuż kadłuba
    /// (nie dłuższy niż |dx|) w stronę ich środka. Przejście ma ±10 cm luzu.</summary>
    public double KuDrzwiomPokladu(double x, double h, double s, double dx)
    {
        if (schodki is not { } p || Math.Abs(dx) < 1e-9) return 0;
        double r = (p.S[0] + p.S[1]) / 2 - s, xd = p.X![1], wejscie = dx > 0 ? p.X[0] - 0.15 : xd - 0.1;
        if (Math.Abs(r) < 0.05 || Math.Abs(r) > (p.S[1] - p.S[0]) / 2 + 0.05 || x < wejscie || x > (dx > 0 ? xd : xd + 0.35) || dx < 0 && h < p.ProfilX![^1][1] - 0.1) return 0;
        return Math.Clamp(r, -Math.Abs(dx), Math.Abs(dx));
    }

    static double Profil(double[][] pr, double s)
    {
        if (s <= pr[0][0]) return pr[0][1];
        for (int i = 0; i < pr.Length - 1; i++)
            if (s <= pr[i + 1][0]) { double t = (s - pr[i][0]) / Math.Max(pr[i + 1][0] - pr[i][0], 1e-6); return pr[i][1] + (pr[i + 1][1] - pr[i][1]) * t; }
        return pr[^1][1];
    }

    /// <summary>Półszerokość wnętrza (do wewnętrznej strony poszycia) na stacji s i wysokości h; interpolacja dwuliniowa.</summary>
    public double PolSzer(double s, double h)
    {
        var g = d.Polszer;
        if (g.S.Length < 2 || g.H.Length < 2) return 0;
        static (int, double) Ind(double[] a, double v)
        {
            if (v <= a[0]) return (0, 0);
            if (v >= a[^1]) return (a.Length - 2, 1);
            int i = Math.Clamp((int)((v - a[0]) / (a[1] - a[0])), 0, a.Length - 2);
            return (i, (v - a[i]) / (a[i + 1] - a[i]));
        }
        var (i, ts) = Ind(g.S, s);
        var (j, th) = Ind(g.H, h);
        double w00 = g.W[i][j], w01 = g.W[i][j + 1], w10 = g.W[i + 1][j], w11 = g.W[i + 1][j + 1];
        return (w00 * (1 - th) + w01 * th) * (1 - ts) + (w10 * (1 - th) + w11 * th) * ts;
    }

    /// <summary>Czy z s0 do s1 na wysokości stop h i w poprzek x da się przejść (grodź tylko przez drzwi).</summary>
    public bool Przejscie(double x, double s0, double s1, double h)
    {
        foreach (var g in d.Grodzie)
        {
            if ((s0 - g.S) * (s1 - g.S) > 0) continue;     // nie przecina tej grodzi
            // gródź jest pod stopami albo nad głową schylonego (od 2026-12-14: górna część grodzi dźwigara, 1,17 m nad pokładem
            // głównym, blokowała przejście z kuchni na pokład główny — przez niskie drzwi idzie się schylonym, Oczy() schyla)
            if (h > g.H[1] - 0.05 || h + Schylony < g.H[0]) continue;
            bool drzwi = false;
            foreach (var dr in g.Drzwi)
                if (Math.Abs(x - dr[0]) < dr[1] / 2 - Promien * 0.6 && h > dr[2] - Krok && h < dr[2] + dr[3] - 0.5) { drzwi = true; break; }
            if (!drzwi) return false;
        }
        return true;
    }

    /// <summary>Najbliższe miejsce, gdzie da się stać (stopy na podłodze, ciało w kadłubie, nie w meblu) przy punkcie m
    /// (np. ręce przy naprawie, ~1,2 m nad stopami): szuka podłogi pod m, potem bliżej osi i coraz dalej do przodu
    /// (ogon i dziób zwężają się). Od 2026-12-21: bot-mechanik przy kablu wieżyczki ogonowej stał pod kadłubem, w powietrzu.</summary>
    public W3? MiejsceDoStania(W3 m)
    {
        for (int k = 0; k <= 150; k++)
        {
            foreach (int kier in k == 0 ? new[] { 0 } : new[] { -1, 1 })
            {
                double s = m.Z + kier * k * 0.1;
                foreach (double x in new[] { m.X, m.X * 0.5, 0.0 })
                {
                    if (Podloga(x, s, m.Y) is not double fl) continue;
                    if (Math.Abs(x) > PolSzer(s, fl + Biodro) - Promien || Kolizja(x, s, fl)) continue;
                    return new W3(x, fl, s);
                }
            }
        }
        return null;
    }

    bool DaSieStac(double x, double fl, double s) => Math.Abs(x) <= PolSzer(s, fl + Biodro) - Promien && !Kolizja(x, s, fl);

    /// <summary>Najbliższe wolne miejsce do stania przy ciele o środku (x, y, s), w tym samym przedziale (przez gródź tylko
    /// drzwiami), do maxR w poziomie; null = nie ma. Od 2026-12-21: po locie ciało zostawało w zęzie za s 15 albo „wstawało”
    /// w koi i w stole (Sim/PostawaZalogi.cs).</summary>
    public W3? WolneMiejsce(double x, double y, double s, double maxR = 1.5)
    {
        W3? best = null; double bk = 1e9;
        int n = (int)Math.Ceiling(maxR / 0.05);
        for (int i = -n; i <= n; i++)
            for (int j = -n; j <= n; j++)
            {
                double dx = i * 0.05, ds = j * 0.05, r = Math.Sqrt(dx * dx + ds * ds);
                if (r > maxR || r >= bk) continue;
                double px = x + dx, ps = s + ds;
                if (Podloga(px, ps, y - Krok) is not double fl) continue;
                double koszt = r + 0.5 * Math.Max(0, y - fl - 0.3);   // wolimy ten sam pokład niż spadek przez otwór
                if (koszt >= bk || !DaSieStac(px, fl, ps) || !Przejscie(px, s, ps, fl)) continue;
                bk = koszt; best = new W3(px, fl, ps);
            }
        return best;
    }

    /// <summary>Czy fotel (oczy siedzącego ox, oh, os) jest na tym samym poziomie co stojący na wysokości stóp h — nie nad stropem.
    /// Do 2026-12-21 z kuchni siadało się przez podłogę na miejsce pilota, mechanika, radia, nawigatora i radaru.</summary>
    public bool FotelDostepny(double h, double ox, double oh, double os) => !(Strop(ox, os, h) is double st && st < oh - 0.5);

    /// <summary>Nachylenie schodków / pomostu pod stopami (m w górę na m drogi); 0 na płaskiej podłodze.
    /// wPoprzek = schodki wznoszą się w poprzek kadłuba (53), a nie wzdłuż.</summary>
    public double Nachylenie(double x, double s, double h, out bool wPoprzek)
    {
        wPoprzek = false;
        foreach (var p in d.Podlogi)
        {
            if (!p.Pochyla || s < p.S[0] || s > p.S[1]) continue;
            if (p.X is { Length: 2 } && (x < p.X[0] || x > p.X[1])) continue;
            if (Math.Abs(Wysokosc(p, x, s) - h) > 0.05) continue;
            wPoprzek = p.Profil == null;
            var pr = p.Profil ?? p.ProfilX!; double q = wPoprzek ? x : s;
            double a = Math.Max(q - 0.05, pr[0][0]), b = Math.Min(q + 0.05, pr[^1][0]);
            return Math.Abs(Profil(pr, b) - Profil(pr, a)) / Math.Max(b - a, 1e-6);
        }
        return 0;
    }

    public double Nachylenie(double x, double s, double h) => Nachylenie(x, s, h, out _);

    /// <summary>Podprowadzenie do drzwi: idący wzdłuż (ds) stanął na grodzi, a zahacza ciałem o otwór drzwi — zwraca krok w bok
    /// (nie dłuższy niż |ds|) w stronę ich środka. Bez tego trzeba było trafić w drzwi z dokładnością ±14 cm.</summary>
    public double KuDrzwiom(double x, double h, double s, double ds)
    {
        if (Math.Abs(ds) < 1e-9 || Przejscie(x, s, s + ds, h)) return 0;
        foreach (var g in d.Grodzie)
        {
            if ((s - g.S) * (s + ds - g.S) > 0) continue;
            foreach (var dr in g.Drzwi)
            {
                double r = dr[0] - x;
                if (Math.Abs(r) > dr[1] / 2 + 0.10 || h <= dr[2] - Krok || h >= dr[2] + dr[3] - 0.5) continue;
                return Math.Clamp(r, -Math.Abs(ds), Math.Abs(ds));
            }
        }
        return 0;
    }

    /// <summary>Najbliższa powierzchnia, której można się chwycić (wręgi i podłużnice poszycia, podłoga, strop, gródź
    /// z futryną drzwi, mebel) od punktu (x, y, s) — odległość w m i punkt chwytu. Od 2026-12-21 (Sim/PostawaZalogi.cs).</summary>
    public double Uchwyt(double x, double y, double s, out W3 pkt)
    {
        double best = 99; W3 bp = new(x, y, s);
        void K(double d, W3 p) { if (d >= -0.05 && d < best) { best = Math.Max(d, 0); bp = p; } }
        double w = PolSzer(s, y), sx = x < 0 ? -1 : 1;
        K(w - Math.Abs(x), new W3(sx * w, y, s));
        if (Podloga(x, s, y - Krok) is double fl) K(y - fl, new W3(x, fl, s));
        if (Strop(x, s, y - 0.5) is double st) K(st - y, new W3(x, st, s));
        for (double dh = 0.05; dh <= 1.2; dh += 0.05)
        {   // dach kabiny / sufit poszycia i zęza (przekrój zwęża się nad i pod)
            if (PolSzer(s, y + dh) < Math.Abs(x) + 0.02) { K(dh, new W3(x, y + dh, s)); break; }
        }
        for (double dh = 0.05; dh <= 1.2; dh += 0.05)
            if (PolSzer(s, y - dh) < Math.Abs(x) + 0.02) { K(dh, new W3(x, y - dh, s)); break; }
        foreach (var g in d.Grodzie)
        {
            if (y < g.H[0] - 0.1 || y > g.H[1] + 0.1) continue;
            double ds = Math.Abs(s - g.S), dx = 0;
            foreach (var dr in g.Drzwi)
                if (Math.Abs(x - dr[0]) < dr[1] / 2 && y > dr[2] && y < dr[2] + dr[3]) dx = dr[1] / 2 - Math.Abs(x - dr[0]);   // w drzwiach: futryna
            K(Math.Sqrt(ds * ds + dx * dx), new W3(x, y, g.S));
        }
        foreach (var p in Przeszkody)
        {
            double cx = Math.Clamp(x, p[0], p[1]), cy = Math.Clamp(y, p[4], p[5]), cs = Math.Clamp(s, p[2], p[3]);
            K(Math.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy) + (s - cs) * (s - cs)), new W3(cx, cy, cs));
        }
        pkt = bp;
        return best;
    }

    /// <summary>Odległość od punktu p wzdłuż osi modelu n (±x, ±y albo ±z) do pierwszej przeszkody: poszycie, podłoga, strop,
    /// gródź (drzwi przepuszczają) albo mebel; najwyżej max. Od 2026-12-22 (chodzenie po burcie i suficie).</summary>
    public double Odleglosc(W3 p, W3 n, double max)
    {
        double best = max;
        if (n.X != 0) best = Math.Min(best, Math.Max(0, PolSzer(p.Z, p.Y) - Math.Sign(n.X) * p.X));
        else if (n.Y < 0) { if (Podloga(p.X, p.Z, p.Y - Krok) is double fl) best = Math.Min(best, Math.Max(0, p.Y - fl)); }
        else if (n.Y > 0) { if (Strop(p.X, p.Z, p.Y - 0.5) is double st) best = Math.Min(best, Math.Max(0, st - p.Y)); }
        if (n.X == 0)
            for (double q = 0.02; q < best; q += 0.02)
                if (PolSzer(p.Z + n.Z * q, p.Y + n.Y * q) < Math.Abs(p.X) + 0.02 || n.Z != 0 && !Przejscie(p.X, p.Z, p.Z + n.Z * q, p.Y - 0.4)) { best = q; break; }
        foreach (var b in Przeszkody)
        {   // promień wzdłuż osi: pozostałe dwie współrzędne w pudle
            bool wx = p.X > b[0] && p.X < b[1], ws = p.Z > b[2] && p.Z < b[3], wy = p.Y > b[4] && p.Y < b[5];
            double q = n.X != 0 ? (wy && ws ? (n.X > 0 ? b[0] - p.X : p.X - b[1]) : -1)
                     : n.Y != 0 ? (wx && ws ? (n.Y > 0 ? b[4] - p.Y : p.Y - b[5]) : -1)
                     : wx && wy ? (n.Z > 0 ? b[2] - p.Z : p.Z - b[3]) : -1;
            if (q >= 0 && q < best) best = q;
        }
        return best;
    }

    /// <summary>Gródź najwyżej 0,6 m przed ciałem o środku p (w stronę kier = ±1 wzdłuż kadłuba) albo tuż za nim:
    /// punkt, w którym ciało mieści się w najbliższych drzwiach; null = nie ma grodzi albo drzwi. Od 2026-12-22.</summary>
    public W3? DrzwiPrzy(W3 p, int kier)
    {
        W3? best = null; double bd = 1e9;
        foreach (var g in d.Grodzie)
        {
            double przed = (g.S - p.Z) * kier, h = p.Y - 0.4;
            if (przed > 0.6 || przed < -0.32 || h > g.H[1] - 0.05 || h + Schylony < g.H[0]) continue;
            foreach (var dr in g.Drzwi)
            {
                double pol = Math.Max(0, dr[1] / 2 - Promien * 0.6 - 0.03), dol = dr[2] + 0.3, gora = Math.Max(dol, dr[2] + dr[3] - 0.3);
                var c = new W3(Math.Clamp(p.X, dr[0] - pol, dr[0] + pol), Math.Clamp(p.Y, dol, Math.Min(gora, dr[2] + dr[3] - 0.15)), g.S);
                // nad drzwiami dźwigara wisi druga gródź: niżej, aż przejdzie pod nią
                while (c.Y > dol && !Przejscie(c.X, g.S - 0.01, g.S + 0.01, c.Y - 0.4)) c = new W3(c.X, c.Y - 0.05, c.Z);
                double k = Math.Abs(c.X - p.X) + Math.Abs(c.Y - p.Y);
                if (k < bd) { bd = k; best = c; }
            }
        }
        return best;
    }

    /// <summary>Czy ciało (walec o promieniu Promien, od stóp h + 0,3 do h + 1,7) w (x, s) wchodzi w mebel.</summary>
    public bool Kolizja(double x, double s, double h)
    {
        double glowa = Math.Min(h + 1.7, Strop(x, s, h) ?? double.MaxValue);   // meble piętro wyżej nie przeszkadzają
        foreach (var p in Przeszkody)
        {
            if (p[5] < h + 0.3 || p[4] > glowa) continue;
            if (p[4] - h >= Schyl) continue;   // wisi nad głową — pod spodem przechodzi się schylonym (Oczy)
            // mebel stoi piętro wyżej (nad stropem w swoim miejscu) — nie dotyczy idącego pod spodem
            if (Strop((p[0] + p[1]) / 2, (p[2] + p[3]) / 2, h) is double st && p[4] >= st - 0.01) continue;
            double dx = Math.Max(Math.Max(p[0] - x, x - p[1]), 0), ds = Math.Max(Math.Max(p[2] - s, s - p[3]), 0);
            if (dx * dx + ds * ds < PromienMebli * PromienMebli) return true;
        }
        return false;
    }

    /// <summary>Jeden krok gracza: zwraca nowe (x, h, s). Ruch wzdłuż kadłuba i w poprzek osobno, żeby ślizgać się po ścianach.</summary>
    public (double x, double h, double s) Ruch(double x, double h, double s, double dx, double ds)
    {
        // wzdłuż
        double s1 = s + ds;
        var hp = Podloga(x, s1, h);
        if (hp != null && h - hp.Value <= Zeskok && Przejscie(x, s, s1, h) && Math.Abs(x) < PolSzer(s1, hp.Value + Biodro) - Promien + 0.05
            && (!Kolizja(x, s1, hp.Value) || Kolizja(x, s, h))) { s = s1; h = hp.Value; }
        // w poprzek
        double x1 = x + dx;
        double lim = PolSzer(s, h + Biodro) - Promien;
        if (Math.Abs(x1) > lim) x1 = Math.Sign(x1) * Math.Max(Math.Min(Math.Abs(x), lim), 0);
        hp = Podloga(x1, s, h);
        if (hp != null && h - hp.Value <= Zeskok && (!Kolizja(x1, s, hp.Value) || Kolizja(x, s, h))) { x = x1; h = hp.Value; }
        else if (Podloga(x, s, h) is double h0) h = h0;
        return (x, h, s);
    }
}
