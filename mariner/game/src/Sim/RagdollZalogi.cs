// Prosty ragdoll członka załogi (od 2026-12-21, etap 4): 13 punktów (Verlet) połączonych odległościami, te same kolizje
// z wnętrzem co kula ciała (PostawaZalogi.Zderz). Tylko do wyglądu: każdy komputer liczy go u siebie dla awatarów innych
// graczy (i własnego w widoku z zewnątrz); sieć wysyła tylko stan postawy i środek ciała, do którego miednica jest przyciągana.
// Wymiary jak awatar z Gra.ZrobAwatar: biodra 0,95 nad stopami, barki +0,56, oczy +0,67, ręka 0,60, udo i łydka po 0,45.
using System;
using System.Collections.Generic;

namespace Mariner.Sim;

public class RagdollZalogi
{
    public const int Miednica = 0, Kark = 1, Glowa = 2, BarkL = 3, BarkP = 4, DlonL = 5, DlonP = 6,
        BiodroL = 7, BiodroP = 8, KolanoL = 9, KolanoP = 10, StopaL = 11, StopaP = 12, Ile = 13;
    static readonly double[] Promien = { 0.15, 0.14, 0.12, 0.07, 0.07, 0.06, 0.06, 0.08, 0.08, 0.07, 0.07, 0.07, 0.07 };
    static readonly (int A, int B)[] Wiezy =
    {
        // tułów jako bryła (przekątne, żeby się nie składał)
        (Miednica, Kark), (Miednica, BarkL), (Miednica, BarkP), (Kark, BarkL), (Kark, BarkP), (BarkL, BarkP),
        (Miednica, BiodroL), (Miednica, BiodroP), (BiodroL, BiodroP), (Kark, BiodroL), (Kark, BiodroP), (BarkL, BiodroP), (BarkP, BiodroL),
        (Kark, Glowa), (Glowa, BarkL), (Glowa, BarkP),
        (BarkL, DlonL), (BarkP, DlonP),
        (BiodroL, KolanoL), (KolanoL, StopaL), (BiodroP, KolanoP), (KolanoP, StopaP),
    };
    // kolana i łokcie nie zginają się „do tyłu” za bardzo: minimalna odległość stopa–biodro
    static readonly (int A, int B, double Min)[] Minima = { (BiodroL, StopaL, 0.45), (BiodroP, StopaP, 0.45), (DlonL, BiodroP, 0.25), (DlonP, BiodroL, 0.25) };

    public readonly W3[] P = new W3[Ile], Poprz = new W3[Ile];
    readonly double[] dl = new double[Wiezy.Length];
    double reszta;

    /// <summary>Punkty z postawy stojącej: stopy (układ modelu) i obrót tułowia yaw (jak awatar: 0 = przodem do −Z).</summary>
    public void ZPostawy(W3 stopy, double yaw)
    {
        double c = Math.Cos(yaw), s = Math.Sin(yaw);
        W3 L(double x, double y, double z) => stopy + new W3(x * c + z * s, y, -x * s + z * c);
        P[Miednica] = L(0, 0.95, 0); P[Kark] = L(0, 1.51, 0); P[Glowa] = L(0, 1.62, 0);
        P[BarkL] = L(-0.23, 1.51, 0); P[BarkP] = L(0.23, 1.51, 0); P[DlonL] = L(-0.25, 0.92, 0); P[DlonP] = L(0.25, 0.92, 0);
        P[BiodroL] = L(-0.10, 0.95, 0); P[BiodroP] = L(0.10, 0.95, 0); P[KolanoL] = L(-0.10, 0.50, -0.02); P[KolanoP] = L(0.10, 0.50, -0.02);
        P[StopaL] = L(-0.10, 0.05, 0); P[StopaP] = L(0.10, 0.05, 0);
        for (int i = 0; i < Ile; i++) Poprz[i] = P[i];
        for (int k = 0; k < Wiezy.Length; k++) dl[k] = (P[Wiezy[k].A] - P[Wiezy[k].B]).Dl;
    }

    /// <summary>Krok: g = odczuwana grawitacja (m/s², układ modelu), miednica przyciągana do celu ze sztywnością k (0..1 na
    /// krok 1/120 s), reka = punkt, którego trzyma się lewa dłoń (wiszący), albo null.</summary>
    public void Krok(double dt, W3 g, W3 cel, double k, W3? reka, Wnetrze? wn)
    {
        const double h = 1.0 / 120;
        reszta += Math.Min(dt, 0.1);
        while (reszta >= h)
        {
            reszta -= h;
            for (int i = 0; i < Ile; i++)
            {
                var v = (P[i] - Poprz[i]) * 0.985;
                Poprz[i] = P[i];
                P[i] += v + g * (h * h);
            }
            P[Miednica] += (cel - P[Miednica]) * k;
            // więzy i kolizje na przemian (same więzy po kolizjach rozciągały kości przy 3 g o 0,24 m)
            for (int runda = 0; runda < 3; runda++)
            {
                Wiaz(reka, 3);
                if (wn == null) continue;
                for (int i = 0; i < Ile; i++)
                {
                    var p = P[i]; bool styk = false;
                    PostawaZalogi.Zderz(wn, ref p, Poprz[i], Promien[i], _ => styk = true);
                    if (!styk) continue;
                    P[i] = p;
                    if (runda == 0) Poprz[i] = Poprz[i] + (p - Poprz[i]) * 0.4;   // tarcie: część prędkości znika przy styku
                }
            }
            if (reka is W3 r2) P[DlonL] = r2;
        }
    }

    void Wiaz(W3? reka, int iteracje)
    {
        for (int it = 0; it < iteracje; it++)
        {
            if (reka is W3 r) P[DlonL] = r;
            for (int j = 0; j < Wiezy.Length; j++)
            {
                var (a, b) = Wiezy[j];
                var d = P[b] - P[a]; double l = d.Dl;
                if (l < 1e-9) continue;
                var kor = d * ((l - dl[j]) / l * 0.5);
                bool pa = reka != null && a == DlonL, pb = reka != null && b == DlonL;
                if (pa) P[b] -= kor * 2; else if (pb) P[a] += kor * 2; else { P[a] += kor; P[b] -= kor; }
            }
            foreach (var (a, b, mn) in Minima)
            {
                var d = P[b] - P[a]; double l = d.Dl;
                if (l >= mn || l < 1e-9) continue;
                var kor = d * ((l - mn) / l * 0.5);
                P[a] += kor; P[b] -= kor;
            }
        }
    }

    public bool Skonczone() { foreach (var p in P) if (double.IsNaN(p.X + p.Y + p.Z)) return false; return true; }
}
