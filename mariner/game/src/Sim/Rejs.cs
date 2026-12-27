// Rejs motorówką z mola na Darrit do samolotu: rozstawienie okrętów i samolotów w lagunie, droga łodzi między nimi i jej ruch.
// Bez Godota (test: baza). Układ bazy jak w BazaLadowa.cs: x wschód, z południe od Poczatek. Kierunki w stopniach: 0 północ, 90 wschód.
// Wartości ruchu łodzi i odstępy to założenia gry (C).
using System;
using System.Collections.Generic;

namespace Mariner.Sim;

/// <summary>Kto stoi w lagunie: (X, Z) to boja albo kotwica, czyli dziób; wszyscy stoją dziobem do wiatru, każdy z małym odchyleniem.</summary>
public static class Laguna
{
    public const double DlDd = 114.8, SzerDd = 12.1, DlPbm = 24.3;
    // miejsca zgadnięte: głęboka laguna na zachód od mola
    public static readonly (double X, double Z, double Odchyl)[] Pbm = { (-114, 146, 0), (-235, 95, 4), (-275, 215, -3), (-150, 300, 2), (-390, 135, -5) };
    public static readonly (double X, double Z, double Odchyl, bool M21)[] Dd = { (-560, -10, 3, false), (-760, 330, -2, true), (-430, 560, 1, false), (-1150, 120, -4, false) };

    /// <summary>Gdzie stoi na kotwicy samolot załogi, gdy misja zaczyna się w bazie: za okrętami, ok. 650 m od tendera, z wolną
    /// wodą na rozbieg pod wiatr (test: baza).</summary>
    public static readonly W3 Samolot = new(-1350, 0, 1250);

    /// <summary>Oś kadłuba (dziób, rufa) i odległość od niej, na którą łódź nie podpływa.</summary>
    public readonly record struct Kadlub(W3 A, W3 B, double Odstep, bool Okret);

    public static W3 Kierunek(double deg) => new(Math.Sin(deg * Jedn.Deg), 0, -Math.Cos(deg * Jedn.Deg));

    public static List<Kadlub> Kadluby(double wiatrZ)
    {
        var l = new List<Kadlub>();
        foreach (var (x, z, o) in Pbm) { var a = new W3(x, 0, z); l.Add(new(a, a - Kierunek(wiatrZ + o) * DlPbm, 32, false)); }   // skrzydło ma 18 m
        foreach (var (x, z, o, _) in Dd) { var a = new W3(x, 0, z); l.Add(new(a, a - Kierunek(wiatrZ + o) * DlDd, 34, true)); }
        if (BazaLadowa.Jest)
        {   // tender przy punkcie zerowym (Gra/Okrety.cs: środek, kurs 070°, 132 × 17 m); samolot po misji kotwiczy koło niego
            var t = BazaLadowa.Lokalnie(new W3(Misja.PozTenderaX, 0, Misja.PozTenderaZ)); var o = Kierunek(70) * 66; l.Add(new(t + o, t - o, 36, true));
        }
        return l;
    }

    /// <summary>Najbliższy punkt odcinka AB w poziomie.</summary>
    public static W3 Rzut(W3 p, W3 a, W3 b)
    {
        double ex = b.X - a.X, ez = b.Z - a.Z, t = Math.Clamp(((p.X - a.X) * ex + (p.Z - a.Z) * ez) / Math.Max(1e-9, ex * ex + ez * ez), 0, 1);
        return new W3(a.X + ex * t, 0, a.Z + ez * t);
    }
}

/// <summary>Jeden rejs: droga ustalona przy odbiciu od mola, przy samolocie poprawiana na bieżąco, bo samolot wodzi się na kotwicy.</summary>
public class Rejs
{
    public const double Przelotowa = 12;          // m/s (23 kt)
    public const double Obok = 1.75;              // m od burty przy włazie do osi łodzi (szerokość 2,6 m i odbijacze)
    const double Krok1 = 10, Probka = 2, RZwrotu = 23, Prosta = 38;
    const double Rozped = 0.9, Hamowanie = 0.45, Boczne = 1.5;   // m/s²
    const double Poprawka = 210;                  // m przed końcem droga zaczyna iść za prawdziwym położeniem samolotu

    readonly List<W3> droga = new(); readonly List<double> kurs = new(), vMax = new();
    readonly W3 celPlan; readonly double kursPlan;
    W3 cel; double kursCel;

    public IReadOnlyList<W3> Droga => droga;
    /// <summary>Środek łodzi w układzie bazy, na poziomie morza.</summary>
    public W3 Poz { get; private set; }
    /// <summary>Kurs dziobu, stopnie.</summary>
    public double Kurs { get; private set; }
    public double V { get; private set; }
    public double S { get; private set; }
    public double Dlugosc => (droga.Count - 1) * Probka;
    /// <summary>Prędkość zwrotu, °/s (przechył w zakręcie).</summary>
    public double Zwrot { get; private set; }
    public bool Doplynal => S >= Dlugosc - 0.05;
    public double Zostalo => Math.Max(0, Dlugosc - S);

    /// <summary>Rejs z powrotem: ta sama droga od samolotu do mola, łódź stoi przy włazie dziobem do ogona samolotu.</summary>
    public readonly bool Powrot;
    /// <summary>Droga nigdzie nie tnie kadłubów ani płycizny. false = lepiej jej nie pokazywać.</summary>
    public bool Wolna { get; }

    /// <summary>cel = środek łodzi przy włazie, kursSamolotu = dziób samolotu (łódź staje równolegle, prawą burtą do jego lewej).</summary>
    public Rejs(double wiatrZ, W3 cel, double kursSamolotu, bool powrot = false)
    {
        Powrot = powrot;
        this.cel = celPlan = cel; kursCel = kursPlan = kursSamolotu;
        var kadluby = Laguna.Kadluby(wiatrZ); var f = Laguna.Kierunek(kursSamolotu); var lewo = new W3(f.Z, 0, -f.X);
        // punkty: wzdłuż mola, między samolotami, potem przy burtach dwóch pierwszych niszczycieli
        var pkt = new List<W3> { BazaLadowa.Lodz, new(-60, 0, 66), new(-130, 0, 74), new(-310, 0, 48) };
        var d1 = kadluby[Laguna.Pbm.Length]; var d2 = kadluby[Laguna.Pbm.Length + 1]; 
        // przepływa wzdłuż burty niszczyciela: która burta i w którą stronę, wybiera najkrótsza droga nietnąca żadnego kadłuba
        List<W3> Przy(Laguna.Kadlub k, int w)
        {
            var l = new List<W3>(); if (w == 0) return l;   // 0 = z daleka od tego okrętu
            var o = (k.A - k.B).Norm(); var n = new W3(-o.Z, 0, o.X) * (w > 2 ? -44 : 44); l.Add(k.A + o * 15 + n); l.Add(k.B - o * 15 + n);
            if (w % 2 == 0) l.Reverse(); return l;
        }
        var warianty = new List<(double Suma, List<W3> Pkt)>();
        for (int a = 0; a < 5; a++) for (int b = 0; b < 5; b++)
        {
            var l = new List<W3> { pkt[^1] }; l.AddRange(Przy(d1, a)); l.AddRange(Przy(d2, b)); l.Add(cel);
            double suma = (a == 0 ? 400 : 0) + (b == 0 ? 400 : 0);
            for (int i = 1; i < l.Count; i++)
            {
                suma += (l[i] - l[i - 1]).Dl; foreach (var k in kadluby) if (Tnie(l[i - 1], l[i], k)) suma += 1e6;
                if (i > 1) { var u = (l[i - 1] - l[i - 2]).Norm(); var v = (l[i] - l[i - 1]).Norm(); suma += 120 * (1 - (u.X * v.X + u.Z * v.Z)); }   // bez ostrych nawrotów
            }
            l.RemoveAt(0); l.RemoveAt(l.Count - 1); warianty.Add((suma, l));
        }
        warianty.Sort((x, y) => x.Suma.CompareTo(y.Suma)); List<W3>? p = null;
        foreach (var w in warianty) { var (q, ok) = Punkty(pkt, w.Pkt, kadluby, cel, f, lewo); if (ok || p == null) p = q; if (ok) { Wolna = true; break; } }
        Probkuj(p!);
        Ustaw(0);
    }

    /// <summary>Punkty drogi co ok. 10 m dla jednego wariantu; Ok = nigdzie za blisko kadłuba ani na płyciźnie.</summary>
    static (List<W3> P, bool Ok) Punkty(List<W3> start, List<W3> obok, List<Laguna.Kadlub> okrety, W3 cel, W3 f, W3 lewo)
    {
        var pkt = new List<W3>(start); pkt.AddRange(obok); var kadluby = new List<Laguna.Kadlub>(okrety); var zOkretow = pkt[^1];
        // samolot: gdy łódź nadpływa od jego dziobu, mija go lewą stroną i zawraca za ogonem
        var tyl = cel - f * Prosta; bool odDziobu = (zOkretow.X - cel.X) * f.X + (zOkretow.Z - cel.Z) * f.Z > 0; var koniec = new List<W3>();
        if (odDziobu)
        {
            var c = tyl + lewo * RZwrotu;
            for (double u = 60; u > 0; u -= Krok1) koniec.Add(tyl + lewo * (2 * RZwrotu) + f * u);
            for (int i = 0; i <= 8; i++) { double a = Math.PI * i / 8; koniec.Add(c + lewo * (RZwrotu * Math.Cos(a)) - f * (RZwrotu * Math.Sin(a))); }
        }
        else for (double u = 70; u >= 0; u -= Krok1) koniec.Add(tyl - f * u);
        for (double u = Krok1; u < Prosta - 1; u += Krok1) koniec.Add(tyl + f * u);
        koniec.Add(cel);
        // wolna część: gęste punkty, wygładzanie i odpychanie od kadłubów (także od samolotu załogi)
        var nos = cel + f * 14 - lewo * 3; kadluby.Add(new(nos, nos - f * Laguna.DlPbm, 32, false));
        pkt.Add(koniec[0]); var p = new List<W3> { pkt[0] };
        for (int i = 1; i < pkt.Count; i++)
        {
            var d = pkt[i] - pkt[i - 1]; int n = Math.Max(1, (int)Math.Ceiling(d.Dl / Krok1));
            for (int j = 1; j <= n; j++) p.Add(pkt[i - 1] + d * ((double)j / n));
        }
        int wolne = p.Count - 1; p.RemoveAt(wolne); p.AddRange(koniec);
        for (int it = 0; it < 60; it++)
        {
            if (it < 45) for (int i = 4; i < wolne; i++) p[i] = p[i] * 0.4 + (p[i - 1] + p[i + 1]) * 0.3;
            for (int i = 4; i < wolne; i++)
                foreach (var k in kadluby)
                {
                    var r = p[i] - Laguna.Rzut(p[i], k.A, k.B); r.Y = 0; double o = r.Dl;
                    if (o < k.Odstep) p[i] += (o > 0.1 ? r * (1 / o) : lewo) * (k.Odstep - o);
                }
        }
        for (int i = 4; i < wolne; i++)
        {
            var u = (p[i] - p[i - 1]).Norm(); var v = (p[i + 1] - p[i]).Norm(); if (i > 5 && u.X * v.X + u.Z * v.Z < 0.4) return (p, false);   // załamana o ponad 65°
            if ((p[i + 1] - p[i]).Dl > 25) return (p, false);   // rozerwana: część punktów odepchnięta na drugą burtę
            foreach (var k in kadluby) if ((p[i] - Laguna.Rzut(p[i], k.A, k.B)).Dl < k.Odstep - 3) return (p, false);
            if (i > 14 && Atole.WysokoscDna(p[i].X + BazaLadowa.Poczatek.X, p[i].Z + BazaLadowa.Poczatek.Z) is > -1.5) return (p, false);
        }
        return (p, true);
    }

    void Probkuj(List<W3> p)
    {
        // próbki co 2 m po krzywej przez punkty (Catmull-Rom)
        var g = new List<W3>();
        for (int i = 0; i + 1 < p.Count; i++)
        {
            W3 a = p[Math.Max(0, i - 1)], b = p[i], c = p[i + 1], d = p[Math.Min(p.Count - 1, i + 2)];
            for (int j = 0; j < 20; j++)
            {
                double t = j / 20.0;
                g.Add((b * 2 + (c - a) * t + (a * 2 - b * 5 + c * 4 - d) * (t * t) + (b * 3 - a - c * 3 + d) * (t * t * t)) * 0.5);
            }
        }
        g.Add(p[^1]); double zapas = 0; droga.Add(g[0]);
        for (int i = 1; i < g.Count; i++)
        {
            var od = g[i - 1]; double l = (g[i] - od).Dl, u = Probka - zapas;
            while (u <= l) { droga.Add(od + (g[i] - od) * (u / l)); u += Probka; }
            zapas = l - (u - Probka);
        }
        droga[^1] = celPlan;
        for (int it = 0; it < 30; it++) for (int i = 8; i < droga.Count - 16; i++) droga[i] = droga[i] * 0.4 + (droga[i - 1] + droga[i + 1]) * 0.3;
        if (Powrot) droga.Reverse();
        // kurs z odcinka 8 m wokół próbki, prędkość z krzywizny, potem rozpęd i hamowanie
        int m = droga.Count;
        for (int i = 0; i < m; i++) { var d = droga[Math.Min(m - 1, i + 2)] - droga[Math.Max(0, i - 2)]; kurs.Add(Math.Atan2(d.X, -d.Z) / Jedn.Deg); }
        for (int i = 0; i < m; i++)
        {
            double sk = Math.Abs(Katy(kurs[Math.Min(m - 1, i + 3)] - kurs[Math.Max(0, i - 3)])) * Jedn.Deg / (6 * Probka);
            double v = Math.Min(Przelotowa, Math.Sqrt(Boczne / Math.Max(sk, 1e-4)));
            if (i * Probka < 45 || Powrot && (m - 1 - i) * Probka < 45) v = Math.Min(v, 3.5);        // odbija powoli, wzdłuż mola
            vMax.Add(v);
        }
        vMax[^1] = 0.2;
        for (int i = m - 2; i >= 0; i--) vMax[i] = Math.Min(vMax[i], Math.Sqrt(vMax[i + 1] * vMax[i + 1] + 2 * Hamowanie * Probka));
    }

    /// <summary>Czy odcinek PQ przechodzi bliżej niż 30 m od osi kadłuba.</summary>
    static bool Tnie(W3 p, W3 q, Laguna.Kadlub k)
    {
        for (double t = 0; t <= 1; t += 0.01) { var x = p + (q - p) * t; if ((x - Laguna.Rzut(x, k.A, k.B)).Dl < 30) return true; }
        return false;
    }

    static double Katy(double a) => a - 360 * Math.Round(a / 360);

    /// <summary>Gdzie jest teraz miejsce przy włazie i dziób samolotu (układ bazy).</summary>
    public void UstawCel(W3 c, double kursSamolotu) { cel = c; kursCel = kursSamolotu; }

    /// <summary>najwyzej = ograniczenie prędkości (inna łódź przed dziobem).</summary>
    public void Krok(double dt, double najwyzej = Przelotowa)
    {
        if (dt <= 0) return;
        double k0 = Kurs, vm = Math.Min(najwyzej, vMax[Math.Min(vMax.Count - 1, (int)(S / Probka))]);
        V = V < vm ? Math.Min(vm, V + Rozped * dt) : Math.Max(vm, V - 4 * Hamowanie * dt);
        Ustaw(Math.Min(Dlugosc, S + V * dt)); if (Doplynal) V = 0;
        Zwrot = Katy(Kurs - k0) / dt;
    }

    /// <summary>Próby i zrzuty: od razu w miejscu drogi.</summary>
    public void Przeskocz(double s) { Ustaw(Math.Clamp(s, 0, Dlugosc)); V = vMax[Math.Min(vMax.Count - 1, (int)(S / Probka))]; }

    void Ustaw(double s)
    {
        S = s; int i = Math.Min((int)(s / Probka), droga.Count - 2); double t = s / Probka - i;
        double k = kurs[i] + Katy(kurs[i + 1] - kurs[i]) * t, w = Jedn.Smooth(Poprawka, 60, Powrot ? S : Zostalo);
        // koniec drogi obraca się razem z samolotem wokół włazu
        double ob = Katy(kursCel - kursPlan) * w, c = Math.Cos(ob * Jedn.Deg), sn = Math.Sin(ob * Jedn.Deg); var p = droga[i] * (1 - t) + droga[i + 1] * t - celPlan;
        Poz = celPlan + (cel - celPlan) * w + new W3(p.X * c - p.Z * sn, 0, p.X * sn + p.Z * c); Kurs = k + ob;
    }
}
