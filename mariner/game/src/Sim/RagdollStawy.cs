// Zakresy ruchu stawów ragdolla (2026-12-26, uwaga usera „trochę nienaturalnie się wygina postać, daj limity na stawach”).
// Wcześniej pilnowane były tylko odległości i strona kolan i łokci: noga mogła pójść w szpagat albo za plecy, kolano w bok, głowa na plecy.
// Kąty przybliżone do typowych zakresów człowieka w grubym kombinezonie i kamizelce (na oko, trochę mniej niż anatomiczne maksimum).
using System;

namespace Mariner.Sim;

public partial class RagdollZalogi
{
    const double St = Math.PI / 180;
    // zgięcie = do przodu względem tułowia (0 = noga / ręka wzdłuż tułowia w dół), bok = na zewnątrz
    const double BiodroTyl = -15 * St, BiodroPrzod = 110 * St, BiodroDoSrodka = -12 * St, BiodroNaZewn = 38 * St;
    const double BarkTyl = -45 * St, BarkPrzod = 165 * St, BarkDoSrodka = -30 * St, BarkNaZewn = 95 * St;
    const double KolanoMax = 130 * St, KolanoBok = 6 * St;
    const double LokiecMax = 140 * St, LokiecWTyl = 5 * St;
    const double SzyjaMax = 40 * St;
    // w symulacji: łagodnie, za to w każdej iteracji (cała poprawka naraz rozciągała kości i leżący drżał)
    const double StawWaga = 0.5, StawSila = 0.3;

    /// <summary>false tylko w teście: pomiar, ile limity zmieniają.</summary>
    public bool Limity = true;

    static W3 Obrot(W3 v, W3 z, W3 na)
    {   // najkrótszy obrót z → na (jednostkowe)
        var w = W3.Cross(z, na); double c = Math.Max(-0.98, W3.Dot(z, na));
        return v + W3.Cross(w, v) + W3.Cross(w, W3.Cross(w, v)) * (1 / (1 + c));
    }

    /// <summary>Kończyna od tułowia: prawo, gora = osie tułowia, zn = −1 lewa, 1 prawa.</summary>
    static W3 OgrOdTulowia(W3 d, W3 prawo, W3 gora, double zn, double tyl, double przod, double doSrodka, double naZewn)
    {
        var przodT = W3.Cross(gora, prawo);
        double bok = Math.Asin(Math.Clamp(W3.Dot(d, prawo) * zn, -1, 1)), b2 = Math.Clamp(bok, doSrodka, naZewn);
        double kat = Math.Atan2(W3.Dot(d, przodT), -W3.Dot(d, gora));
        if (kat < tyl) kat = kat < (tyl + przod) / 2 - Math.PI ? przod : tyl; else if (kat > przod) kat = kat > (tyl + przod) / 2 + Math.PI ? tyl : przod;
        double c = Math.Cos(b2);
        return prawo * (zn * Math.Sin(b2)) + (przodT * Math.Sin(kat) - gora * Math.Cos(kat)) * c;
    }

    static W3 OgrKolano(W3 d, W3 udo, W3 prawo, W3 gora)
    {
        var x = Obrot(prawo, -gora, udo); var tyl = W3.Cross(udo, x);
        double bok = Math.Clamp(Math.Asin(Math.Clamp(W3.Dot(d, x), -1, 1)), -KolanoBok, KolanoBok);
        double kat = Math.Atan2(W3.Dot(d, tyl), W3.Dot(d, udo));
        kat = kat < 0 ? (kat < -Math.PI / 2 ? KolanoMax : 0) : Math.Min(kat, KolanoMax);
        return x * Math.Sin(bok) + (tyl * Math.Sin(kat) + udo * Math.Cos(kat)) * Math.Cos(bok);
    }

    static W3 OgrLokiec(W3 d, W3 ramie, W3 prawo, W3 gora)
    {
        var x = Obrot(prawo, -gora, ramie); var tyl = W3.Cross(ramie, x);
        double t = W3.Dot(d, tyl), m = Math.Sin(LokiecWTyl);
        if (t > m) d = (d + tyl * (m - t)).Norm();
        if (d.Dl2 < 0.5) d = -tyl;
        return Stozek(d, ramie, LokiecMax);
    }

    static W3 Stozek(W3 d, W3 os, double max)
    {
        double c = Math.Clamp(W3.Dot(d, os), -1, 1);
        if (c >= Math.Cos(max)) return d;
        var bok = d - os * c; bok = bok.Dl > 1e-6 ? bok.Norm() : W3.Cross(os, Math.Abs(os.X) < 0.9 ? new W3(1, 0, 0) : new W3(0, 1, 0)).Norm();
        return os * Math.Cos(max) + bok * Math.Sin(max);
    }

    /// <summary>Obraca części w stawach do dozwolonego zakresu. waga = jaka część poprawki idzie w kończynę (reszta odpycha tułów);
    /// sila = jaka część przekroczenia znika od razu. Zwraca największe przekroczenie, rad.</summary>
    static double Stawy(W3[] p, double waga, double sila)
    {
        double max = 0;
        var gora = (p[Kark] - p[Miednica]).Norm(); var prawo = p[BarkP] - p[BarkL];
        prawo = (prawo - gora * W3.Dot(prawo, gora)).Norm();
        if (gora.Dl2 < 0.5 || prawo.Dl2 < 0.5) return 0;

        W3 Staw(int s, int k, int dalej, W3 stary, W3 nowy)
        {
            double odch = Math.Acos(Math.Clamp(W3.Dot(stary, nowy), -1, 1));
            if (odch < 1e-4) return nowy;
            max = Math.Max(max, odch);
            var kor = (nowy - stary) * ((p[k] - p[s]).Dl * sila);
            Przesun(k, kor * waga); if (dalej >= 0) Przesun(dalej, kor * waga);
            if (waga < 1) Przesun(s, kor * (waga - 1));
            return nowy;
        }
        void Przesun(int i, W3 d) => p[i] += d;

        foreach (var (bi, ko, st, zn) in new[] { (BiodroL, KolanoL, StopaL, -1.0), (BiodroP, KolanoP, StopaP, 1.0) })
        {
            var u = (p[ko] - p[bi]).Norm(); u = Staw(bi, ko, st, u, OgrOdTulowia(u, prawo, gora, zn, BiodroTyl, BiodroPrzod, BiodroDoSrodka, BiodroNaZewn));
            var l = (p[st] - p[ko]).Norm(); Staw(ko, st, -1, l, OgrKolano(l, u, prawo, gora));
        }
        foreach (var (ba, lo, dl, zn) in new[] { (BarkL, LokiecL, DlonL, -1.0), (BarkP, LokiecP, DlonP, 1.0) })
        {
            var r = (p[lo] - p[ba]).Norm(); r = Staw(ba, lo, dl, r, OgrOdTulowia(r, prawo, gora, zn, BarkTyl, BarkPrzod, BarkDoSrodka, BarkNaZewn));
            var l = (p[dl] - p[lo]).Norm(); Staw(lo, dl, -1, l, OgrLokiec(l, r, prawo, gora));
        }
        var sz = (p[Glowa] - p[Kark]).Norm(); Staw(Kark, Glowa, -1, sz, Stozek(sz, gora, SzyjaMax));
        return max;
    }

    /// <summary>Największe przekroczenie zakresu stawu w bieżącym ułożeniu, stopnie.</summary>
    public double Przekroczenie() => Stawy((W3[])P.Clone(), 1, 1) / St;

    /// <summary>Punkty do rysowania: stawy dokładnie w zakresie (symulacja przy mocnym uderzeniu dopuszcza chwilowe przekroczenie).</summary>
    public W3[] DoRysowania() { var p = (W3[])P.Clone(); if (Limity) Stawy(p, 1, 1); return p; }

    /// <summary>Oś zawiasu (w prawo) kończyny a → b → c: z tułowia przeniesiona najkrótszym obrotem, a gdy staw jest zgięty, z jego zgięcia
    /// (zn = 1 zgina się do przodu, łokieć; −1 do tyłu, kolano).</summary>
    public static W3 OsZawiasu(W3[] p, int a, int b, int c, double zn)
    {
        var gora = (p[Kark] - p[Miednica]).Norm(); var prawo = (p[BarkP] - p[BarkL]).Norm();
        var d1 = (p[b] - p[a]).Norm(); var d2 = (p[c] - p[b]).Norm();
        var x = Obrot(prawo, -gora, d1); var z = W3.Cross(d1, d2) * zn; double s = z.Dl;
        double w = Jedn.Smooth(0.1, 0.4, s);
        return s > 1e-6 ? x * (1 - w) + z * (w / s) : x;
    }
}
