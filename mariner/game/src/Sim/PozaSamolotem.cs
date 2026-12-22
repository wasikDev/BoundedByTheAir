// Załoga poza samolotem na kotwicy (od 2026-12-22): wyjście włazem na skrzydło i grzbiet kadłuba, skok do wody, pływanie
// i powrót włazem burtowym. Bez Godota (testy: testy/PozaSamolotemTest.cs).
// Powierzchnia do chodzenia = mapa wysokości z modelu (assets/samolot/PBM3D_gora.bin, tools/models/powierzchnia_gora.py).
// Stojący i chodzący liczony jest w układzie modelu (jedzie z samolotem), spadający i pływający w świecie (samolot
// wodzi się na linie kotwicznej niezależnie od pływaka). Położenia włazów 27, 42, 62: docs/Z1_PLAN_WNETRZA.md.
// Wartości ruchu (prędkości, progi) to założenia gry (C).
using System;
using System.Collections.Generic;

namespace Mariner.Sim;

/// <summary>Najwyższy punkt poszycia nad każdym polem siatki 10 cm (m nad stępką); 0 = pod spodem nic nie ma.</summary>
public class PowierzchniaGory
{
    readonly int nx, nz; readonly float x0, z0, krok; readonly ushort[] mm;

    public PowierzchniaGory(byte[] b)
    {
        nx = BitConverter.ToInt32(b, 0); nz = BitConverter.ToInt32(b, 4);
        x0 = BitConverter.ToSingle(b, 8); z0 = BitConverter.ToSingle(b, 12); krok = BitConverter.ToSingle(b, 16);
        mm = new ushort[nx * nz];
        Buffer.BlockCopy(b, 20, mm, 0, mm.Length * 2);
    }

    /// <summary>Wysokość (dwuliniowo po polach, które mają poszycie); 0 = obok samolotu.</summary>
    public double H(double x, double z)
    {
        double u = (x - x0) / krok, w = (z - z0) / krok;
        int i = (int)Math.Floor(u), k = (int)Math.Floor(w);
        if (i < 0 || k < 0 || i >= nx - 1 || k >= nz - 1) return 0;
        u -= i; w -= k;
        if (mm[(w < 0.5 ? k : k + 1) * nx + (u < 0.5 ? i : i + 1)] == 0) return 0;
        double s = 0, sw = 0;
        for (int a = 0; a < 2; a++) for (int c = 0; c < 2; c++)
        {
            int v = mm[(k + a) * nx + i + c]; if (v == 0) continue;
            double q = (a == 0 ? 1 - w : w) * (c == 0 ? 1 - u : u);
            s += q * v; sw += q;
        }
        return sw > 1e-9 ? s / sw / 1000 : 0;
    }
}

/// <summary>Właz, którym da się wyjść. Wewn i Zewn: stopy w układzie modelu; DoWody = na zewnątrz jest woda (właz burtowy H03).</summary>
public record WlazZalogi(string Nazwa, W3 Wewn, W3 Zewn, bool DoWody);

/// <summary>Położenie samolotu w świecie w tej klatce.</summary>
public readonly record struct Rama(W3 Poz, Kw Q, W3 Cm, W3 V)
{
    public W3 Swiat(W3 m) => Poz + Q.Obroc(m - Cm);
    public W3 Model(W3 s) => Q.Sprzezony.Obroc(s - Poz) + Cm;
}

public class PozaSamolotem
{
    public enum Stan { Wewnatrz, Stoi, Spada, Plywa }

    // postawa w sieci (InfoGracza.Postawa); 0–9 zajmuje PostawaZalogi.Kod
    public const byte KodStoi = 10, KodLowi = 11, KodPlywa = 12, KodRyba = 13;   // 13: stoi i trzyma rybę

    public const double Chod = 1.2;              // m/s, mokra blacha — wolniej niż w kadłubie (1,4)
    public const double Plywanie = 0.9, Kraul = 1.5;   // m/s, w kamizelce i kombinezonie
    public const double Stopien = 0.35;          // m, najwyższy próg (na 25 cm drogi); stromiej = krawędź
    public const double SkokGora = 2.4, SkokPrzod = 1.8;   // m/s
    public const double OczyPlywaka = 0.22;      // m nad wodą
    public const double PredkoscZrzutu = 3.0;    // m/s: szybszy samolot zrzuca stojących do wody
    public const double PredkoscWlazu = 1.5;     // m/s: szybszego samolotu nie da się opuścić ani dogonić
    public const double ZaDaleko = 200;          // m od samolotu: podpływa motorówka z tendra
    public const double ZasiegWlazu = 0.9, ZasiegZWody = 1.8;

    public Stan S = Stan.Wewnatrz;
    public W3 M;                 // stopy (Stoi) — układ modelu; w wodzie i w powietrzu przeliczane z Swiat
    public W3 Swiat;             // Spada: stopy, Plywa: punkt na powierzchni przy głowie; świat
    public W3 V;                 // świat, m/s
    public bool PrzyKrawedzi;    // dalej jest krawędź (podpowiedź: skok)
    public double Plusk;         // m/s, uderzenie o wodę w tej klatce (0 = nie było)
    public bool Zrzucony;        // w tej klatce samolot ruszył i zrzucił stojącego
    public double Droga;         // m przebyte w tej klatce (kroki, ruchy pływaka)
    public Func<double, double> Ugiecie = _ => 0;   // ugięcie skrzydła w x, m

    readonly PowierzchniaGory gora; readonly Geometria geo;
    public readonly List<WlazZalogi> Wlazy = new();

    public PozaSamolotem(PowierzchniaGory g, Geometria geo, Wnetrze wn)
    {
        gora = g; this.geo = geo;
        void Dach(string n, double z, double hPodlogi)
        {
            if (wn.MiejsceDoStania(new W3(0, hPodlogi, z)) is W3 w && g.H(0, z) > 0) Wlazy.Add(new(n, w, new W3(0, g.H(0, z), z), false));
        }
        Dach("właz ewakuacyjny kabiny", 3.5, 2.55);
        Dach("właz na skrzydło", 9.5, 1.05);
        Dach("właz wyjściowy za skrzydłem", 13.0, 1.05);
        foreach (var (k, n) in new[] { ("WLAZ_H03_L", "lewy właz burtowy"), ("WLAZ_H03_P", "prawy właz burtowy") })
            if (geo.Bron.TryGetValue(k, out var p) && wn.MiejsceDoStania(new W3(p[0] * 0.5, 1.05, p[2])) is W3 w)
                Wlazy.Add(new(n, w, new W3(p[0], p[1], p[2]), true));
        foreach (var (id, n) in new[] { ("WLAZ_DZIOB_L", "właz kotwiczny w dziobie"), ("WLAZ_DZIOB_P", "właz wejściowy w dziobie") })
        {
            var o = Array.Find(Sim.Wlazy.Def, d => d.Id == id).Poz;
            if (wn.MiejsceDoStania(new W3(o.X * 0.5, 1.05, o.Z)) is W3 w && Math.Abs(w.Z - o.Z) < 1.2) Wlazy.Add(new(n, w, o, true));
        }
    }

    public bool Na => S != Stan.Wewnatrz;

    /// <summary>Właz w zasięgu: stojącego w środku (stopy, układ modelu) albo będącego na zewnątrz; null = żaden. Z kilku ten, na który patrzy (kier).</summary>
    public WlazZalogi? WlazObok(W3 stopy, W3 kier = default)
    {
        WlazZalogi? best = null; double bd = 1e9;
        foreach (var w in Wlazy)
        {
            if (S is Stan.Stoi && w.DoWody || S == Stan.Plywa && !w.DoWody || S == Stan.Spada) continue;
            var c = S == Stan.Wewnatrz ? w.Wewn : w.Zewn;
            double dx = stopy.X - c.X, dz = stopy.Z - c.Z, d = Math.Sqrt(dx * dx + dz * dz);
            if (S == Stan.Wewnatrz && Math.Abs(stopy.Y - c.Y) > 0.5) continue;
            double ox = w.Zewn.X - stopy.X, oz = w.Zewn.Z - stopy.Z, od = Math.Sqrt(ox * ox + oz * oz);
            if (S == Stan.Wewnatrz && w.DoWody) d = Math.Min(d, od * 0.85);   // w drzwiach: liczy się też odległość od otworu
            if (d >= (S == Stan.Plywa ? ZasiegZWody : ZasiegWlazu)) continue;
            if (w.DoWody && od > 0.05) d -= 0.5 * (ox * kier.X + oz * kier.Z) / od;
            if (d < bd) { bd = d; best = w; }
        }
        return best;
    }

    /// <summary>Czemu nie można teraz wyjść; "" = można.</summary>
    public static string Przeszkoda(bool naWodzie, double predkosc, bool kotwica, double obrotyMax) =>
        !naWodzie ? "samolot nie stoi na wodzie" : obrotyMax > 30 ? "najpierw zatrzymajcie silniki" : !kotwica ? "najpierw rzućcie kotwicę (pilot, klawisz 4 lub Insert)"
        : predkosc > PredkoscWlazu ? "samolot jeszcze płynie" : "";

    public void Wyjdz(WlazZalogi w, Rama r)
    {
        V = r.V; Plusk = 0;
        if (w.DoWody)
        {   // przez burtę: głową na zewnątrz poszycia i skok
            S = Stan.Spada;
            double zn = Math.Sign(w.Zewn.X);
            M = new W3(w.Zewn.X + zn * 0.45, w.Zewn.Y - 0.3, w.Zewn.Z);
            Swiat = r.Swiat(M); V += r.Q.Obroc(new W3(zn * 1.0, 0.3, 0));
        }
        else { S = Stan.Stoi; M = w.Zewn; Swiat = r.Swiat(M); }
    }

    /// <summary>Wraca do środka przez właz; zwraca stopy w kadłubie.</summary>
    public W3 Wejdz(WlazZalogi w) { S = Stan.Wewnatrz; V = W3.Zero; return w.Wewn; }
    /// <summary>Punkt modelu tuż pod poszyciem skrzydła lub kadłuba (haczyk rzucony na samolot).</summary>
    public bool NaPoszyciu(W3 m) => Gora(m.X, m.Z) is > 0 and double g && m.Y < g && m.Y > g - 0.6;

    /// <summary>Próby i zrzuty: od razu na poszyciu albo w wodzie w (x, z) modelu.</summary>
    public void Postaw(double x, double z, bool wWodzie, Rama r, Func<double, double, double> woda)
    {
        V = W3.Zero; M = new W3(x, wWodzie ? 1.2 : Gora(x, z), z); Swiat = r.Swiat(M); S = wWodzie ? Stan.Plywa : Stan.Stoi;
        if (wWodzie) { Swiat = new W3(Swiat.X, woda(Swiat.X, Swiat.Z), Swiat.Z); M = r.Model(Swiat); }
    }

    public void Reset() { S = Stan.Wewnatrz; V = W3.Zero; }

    double Gora(double x, double z) { double h = gora.H(x, z); return h > 0 ? h + Ugiecie(x) : 0; }

    /// <summary>Czy z (x, z) da się postawić krok w stronę (dx, dz): 25 cm dalej jest poszycie i nie ma progu.</summary>
    bool Krok1(double x, double z, double dx, double dz, out bool wDol)
    {
        double l = Math.Sqrt(dx * dx + dz * dz), h = Gora(x, z); wDol = false;
        if (l < 1e-9) return true;
        double hd = Gora(x + dx / l * 0.25, z + dz / l * 0.25), hk = Gora(x + dx, z + dz);
        wDol = hd == 0 || hd < h - Stopien;
        return hk > 0 && hd > 0 && Math.Abs(hd - h) <= Stopien;
    }

    /// <summary>Krok. ruch = kierunek w poziomie w układzie modelu (Stoi) albo świata (Spada, Plywa), długość 0…1;
    /// mnoznik = rana; woda(x, z) = wysokość fali w świecie.</summary>
    public void Krok(double dt, Rama r, W3 ruch, bool skok, bool szybko, double mnoznik, Func<double, double, double> woda)
    {
        Plusk = 0; Zrzucony = false; Droga = 0;
        if (S == Stan.Wewnatrz || dt <= 0) return;
        if (S == Stan.Stoi) KrokStoi(dt, r, ruch, skok, mnoznik, woda);
        else if (S == Stan.Spada) KrokSpada(dt, r, woda);
        else KrokPlywa(dt, r, ruch, szybko, mnoznik, woda);
    }

    void KrokStoi(double dt, Rama r, W3 ruch, bool skok, double mn, Func<double, double, double> woda)
    {
        PrzyKrawedzi = false;
        double dx = ruch.X * Chod * mn * dt, dz = ruch.Z * Chod * mn * dt, x = M.X, z = M.Z;
        if (dx != 0 || dz != 0)
        {
            if (Krok1(x, z, dx, dz, out bool w1)) { x += dx; z += dz; }
            else
            {   // wzdłuż krawędzi albo przeszkody — po jednej osi
                PrzyKrawedzi = w1;
                if (dx != 0 && Krok1(x, z, dx, 0, out _)) x += dx;
                else if (dz != 0 && Krok1(x, z, 0, dz, out _)) z += dz;
            }
        }
        Droga = Math.Sqrt((x - M.X) * (x - M.X) + (z - M.Z) * (z - M.Z));
        double h = Gora(x, z);
        if (h > 0) M = new W3(x, h, z);
        Swiat = r.Swiat(M);
        if (skok && mn > 0)
        {
            var k = ruch.Dl > 0.1 ? ruch * (1 / ruch.Dl) : W3.Zero;
            S = Stan.Spada; V = r.V + r.Q.Obroc(k * SkokPrzod) + new W3(0, SkokGora, 0);
        }
        else if (Math.Sqrt(r.V.X * r.V.X + r.V.Z * r.V.Z) > PredkoscZrzutu) { S = Stan.Spada; V = r.V + new W3(0, 1, 0); Zrzucony = true; }
        else if (Swiat.Y < woda(Swiat.X, Swiat.Z) - 0.6) Wpadl(woda);   // samolot tonie albo końcówka skrzydła pod wodą
    }

    void KrokSpada(double dt, Rama r, Func<double, double, double> woda)
    {
        int n = Math.Max(1, (int)Math.Ceiling(dt / 0.01)); double h = dt / n;
        for (int i = 0; i < n; i++)
        {
            double yPrzed = r.Model(Swiat).Y;
            V += new W3(0, -Jedn.G, 0) * h;
            Swiat += V * h;
            var m = r.Model(Swiat); double g = Gora(m.X, m.Z);
            if (g > 0 && m.Y <= g && yPrzed >= g - 0.15 && (V - r.V).Y < 0)
            {   // stopy na poszyciu: płasko — staje, na stromej burcie zsuwa się dalej na zewnątrz
                if (Plaskie(m.X, m.Z)) { S = Stan.Stoi; M = new W3(m.X, g, m.Z); Swiat = r.Swiat(M); V = W3.Zero; return; }
                double hx = 0.1, gx = (Gora(m.X - hx, m.Z) is > 0 and double a ? a : g - 0.2) - (Gora(m.X + hx, m.Z) is > 0 and double b ? b : g - 0.2);
                double gz = (Gora(m.X, m.Z - hx) is > 0 and double c ? c : g - 0.2) - (Gora(m.X, m.Z + hx) is > 0 and double d ? d : g - 0.2);
                double l = Math.Sqrt(gx * gx + gz * gz);
                var bok = l > 1e-6 ? new W3(gx / l, 0, gz / l) : new W3(m.X < 0 ? -1 : 1, 0, 0);
                Swiat = r.Swiat(new W3(m.X, g + 0.01, m.Z) + bok * 0.02);
                V = r.V + r.Q.Obroc(bok * 1.2) + new W3(0, -0.6, 0);
            }
            if (Swiat.Y < woda(Swiat.X, Swiat.Z) - 0.5) { Plusk = Math.Max(0.5, r.V.Y - V.Y); Wpadl(woda); return; }
        }
        M = r.Model(Swiat);
    }

    /// <summary>Da się stać: w promieniu 25 cm w którąś stronę da się postawić krok w obie strony tej osi.</summary>
    bool Plaskie(double x, double z) =>
        Krok1(x, z, 0.01, 0, out _) && Krok1(x, z, -0.01, 0, out _) || Krok1(x, z, 0, 0.01, out _) && Krok1(x, z, 0, -0.01, out _);

    void Wpadl(Func<double, double, double> woda)
    {
        S = Stan.Plywa; V = new W3(V.X * 0.4, 0, V.Z * 0.4);
        Swiat = new W3(Swiat.X, woda(Swiat.X, Swiat.Z) - 0.6, Swiat.Z);   // zanurza się i wypływa
    }

    void KrokPlywa(double dt, Rama r, W3 ruch, bool szybko, double mn, Func<double, double, double> woda)
    {
        double v = (szybko ? Kraul : Plywanie) * mn, k = Math.Min(1, dt / 0.5);
        V += new W3((ruch.X * v - V.X) * k, 0, (ruch.Z * v - V.Z) * k);
        double x = Swiat.X + V.X * dt, z = Swiat.Z + V.Z * dt;
        Droga = Math.Sqrt(V.X * V.X + V.Z * V.Z) * dt;
        double eta = woda(x, z);
        double y = Swiat.Y + (eta - Swiat.Y) * Math.Min(1, dt / 0.25);   // kamizelka: idzie z falą
        Swiat = new W3(x, y, z);
        M = r.Model(Swiat);
        var m2 = Wypchnij(M);
        if ((m2 - M).Dl > 1e-9) { M = m2; var s = r.Swiat(M); Swiat = new W3(s.X, y, s.Z); }
    }

    /// <summary>Pół szerokości kadłuba z zewnątrz na stacji z i wysokości y nad stępką; 0 = nad albo pod kadłubem.</summary>
    public double PolKadluba(double z, double y)
    {
        var st = geo.Kadlub.Stacje; var p = geo.Kadlub.Poziomy;
        if (st.Count < 2 || z < 0 || z > geo.Kadlub.Dlugosc) return 0;
        double W(GeoStacja s)
        {
            double h = y - s.Kil;
            if (h < 0 || y > s.Gora) return 0;
            int j = 0; while (j < p.Length - 2 && p[j + 1] < h) j++;
            double t = Math.Clamp((h - p[j]) / (p[j + 1] - p[j]), 0, 1);
            return s.Polszerokosc[j] * (1 - t) + s.Polszerokosc[j + 1] * t;
        }
        int i = 0; while (i < st.Count - 2 && st[i + 1].Z < z) i++;
        double u = Math.Clamp((z - st[i].Z) / (st[i + 1].Z - st[i].Z), 0, 1);
        return W(st[i]) * (1 - u) + W(st[i + 1]) * u;
    }

    const double RPlywaka = 0.35;
    /// <summary>Pływak nie wchodzi w kadłub ani w pływaki skrzydłowe.</summary>
    W3 Wypchnij(W3 m)
    {
        double w = 0;
        foreach (double dy in new[] { -0.7, -0.35, 0, 0.25 }) w = Math.Max(w, PolKadluba(m.Z, m.Y + dy));
        if (w > 0 && Math.Abs(m.X) < w + RPlywaka) m.X = (m.X < 0 ? -1 : 1) * (w + RPlywaka);
        foreach (var f in geo.Plywaki.Values)
        {
            if (m.Y + 0.25 < f.Min[1] || m.Y - 0.7 > f.Max[1]) continue;
            double cx = (f.Min[0] + f.Max[0]) / 2, cz = (f.Min[2] + f.Max[2]) / 2, a = (f.Max[0] - f.Min[0]) / 2 + RPlywaka, b = (f.Max[2] - f.Min[2]) / 2 + RPlywaka;
            double u = (m.X - cx) / a, q = (m.Z - cz) / b, d = Math.Sqrt(u * u + q * q);
            if (d >= 1) continue;
            if (d < 1e-6) { u = 1; q = 0; d = 1; }
            m = new W3(cx + u / d * a, m.Y, cz + q / d * b);
        }
        return m;
    }

    /// <summary>Kod postawy do sieci (0 = w środku).</summary>
    public byte Kod(bool lowi) => S switch { Stan.Wewnatrz => 0, Stan.Plywa => KodPlywa, _ => lowi ? KodLowi : KodStoi };
}
