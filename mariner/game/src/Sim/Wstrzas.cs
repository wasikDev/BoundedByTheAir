// Skutki uderzenia dnem (od 2027-01-02, etap 1 uwag usera): ile prędkości samolot traci naraz (wstrząs dla załogi) i trwałe
// nadwyrężenie konstrukcji. Do tego dnia po uderzeniu, które nie zahaczyło silnikiem ani skrzydłem, samolot leciał dalej jak nowy.
// ZGADNIĘTE: wszystkie progi i współczynniki w tym pliku.
using System;

namespace Mariner.Sim;

public partial class Samolot
{
    /// <summary>0..0,65: ile wytrzymałości skrzydeł zabrały uderzenia dnem (mnoży się z dziurami od trafień).</summary>
    public double OslabienieSkrzydel;
    /// <summary>0..0,65: to samo dla usterzenia.</summary>
    public double OslabienieOgona;
    /// <summary>0..0,7: nadwyrężone łoża silników; silnik odpada przy przeciążeniu GLoza · (1 − osłabienie).</summary>
    public double OslabienieLoz;
    public const double GLoza = 6;
    /// <summary>m/s: prędkość pionowa przy pierwszym dotknięciu rafy albo lądu.</summary>
    public double OpadanieNaDno;
    /// <summary>m/s: prędkość stracona w ostatnim uderzeniu ponad to, co znosi człowiek w pasach (Systemy odbiera i zeruje).</summary>
    public double WstrzasDv;
    public const double GZnosne = 4;      // g, których siedzący nie odczuwa jako uderzenia
    double dvNarasta, dvCisza, nzLoza = 1;

    void OslabienieOdNowa() { OslabienieSkrzydel = OslabienieOgona = OslabienieLoz = OpadanieNaDno = WstrzasDv = dvNarasta = dvCisza = 0; nzLoza = 1; }

    void KrokWstrzasu(double dt)
    {
        double nad = NaWodzie || NaMieliznie ? SilaWlasciwa.Dl - GZnosne * Jedn.G : 0;
        if (nad > 0) { dvNarasta += nad * dt; dvCisza = 0; }
        else if (dvNarasta > 0 && (dvCisza += dt) > 0.15) { WstrzasDv = Math.Max(WstrzasDv, dvNarasta); dvNarasta = 0; }

        nzLoza += (Math.Abs(Nz) - nzLoza) * (1 - Math.Exp(-dt / 0.1));   // krótki szczyt z jednej fali silnika nie wyrywa
        if (OslabienieLoz < 0.03 || nzLoza < GLoza * (1 - OslabienieLoz)) return;
        int i = SilnikUrwany[0] ? 1 : SilnikUrwany[1] ? 0 : Czas % 2 < 1 ? 0 : 1;   // jeden naraz
        if (SilnikUrwany[i] || UrwaneCale[i]) return;
        nzLoza = 1;
        UrwijSilnik(i);
    }

    /// <summary>Uderzenie dnem o szczycie g: nity i wręgi puszczają, a to zostaje do naprawy. Zwraca true, gdy konstrukcja ucierpiała.</summary>
    public bool NadwyrezOdUderzenia(double g)
    {
        double nad = g - Systemy.GPekniecieDna;
        if (nad <= 0) return false;
        OslabienieSkrzydel = Math.Min(0.65, OslabienieSkrzydel + 0.06 + 0.15 * nad);
        OslabienieOgona = Math.Min(0.65, OslabienieOgona + 0.06 + 0.15 * nad);
        OslabienieLoz = Math.Min(0.70, OslabienieLoz + 0.08 + 0.18 * nad);
        return true;
    }
}

public partial class Systemy
{
    /// <summary>m/s: uderzenie całego samolotu widziane przez siedzącego w środku kadłuba (Gra/Rany.cs odbiera i zeruje).</summary>
    public double WstrzasZalogi;
    /// <summary>0..1: dno nadwyrężone dawnymi uderzeniami; następne pęka przy mniejszym przeciążeniu.</summary>
    public double OslabienieDna;
    double czasNaWodzie;
    double szczytPekania;   // ile ponad próg pękania było w tym szczycie (jedno uderzenie = jedno pęknięcie)
    double MnDna => 1 - 0.4 * OslabienieDna;

    void OslabienieDnaOdNowa() { OslabienieDna = szczytPekania = szczytDna = WstrzasZalogi = UderzenieZalogi = 0; }

    void Nadwyrezenie(Samolot s, double g)
    {
        if (!s.NadwyrezOdUderzenia(g)) return;
        OslabienieDna = Math.Min(1, OslabienieDna + 0.25 + 0.3 * (g - GPekniecieDna));
        if (!KadlubRozbity) Meldunki.Add($"Mocne uderzenie dnem ({g:F1} g): skrzydła, ogon i łoża silników nadwyrężone. W powietrzu tylko łagodnie, drugie takie uderzenie może je urwać!");
    }

    /// <summary>Wejście w wodę z powietrza (m/s: opadanie, prędkość pozioma): łagodne wodowanie 0, lot w wodę przy 300 km/h ponad 20.</summary>
    public static double WstrzasWody(double opadanie, double v) => opadanie <= OpadaniePekniecia ? 0
        : 1.2 * (opadanie - OpadaniePekniecia) + 0.2 * Math.Max(0, v - 50);

    /// <summary>Uderzenie w ląd albo rafę: samolot traci większość prędkości na pierwszych metrach (fizyka liczy tam tylko ślizg po dnie).</summary>
    public static double WstrzasLadu(double v, double opadanie, bool lad) => (lad ? 0.35 : 0.20) * v + 0.8 * Math.Max(0, opadanie - 2);

    /// <summary>Ile metrów wody jest nad punktem wnętrza (układ modelu; ujemne = nad wodą). Przedział zalany po strop ma poziom morza na zewnątrz.</summary>
    public double WodaNad(Samolot s, W3 m)
    {
        int k = 0; while (k < 4 && m.Z > PrzedzialS[k + 1]) k++;
        double d = Woda[k] > 0.02 ? 0.25 + Woda[k] / ((PrzedzialS[k + 1] - PrzedzialS[k]) * 1.6) - m.Y : -9;
        if (!s.Tonie && !(s.NaWodzie && Woda[k] > 0.85 * PojemnoscPrzedzialu(k))) return d;
        var p = s.Poz + s.Q.Obroc(m - s.SrodekMasyModelu);
        return Math.Max(d, Ocean.Wysokosc(p.X, p.Z, s.Czas) - p.Y);
    }
}
