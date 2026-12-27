// Silnik Wright R-2600-22 (1900 KM startowej) ze śmigłem stałoobrotowym Curtiss Electric (4 łopaty).
// Model: ciśnienie ładowania z przepustnicy i sprężarki (bieg niski), moc ~ ciśnienie × obroty,
// śmigło jako jeden przekrój łopaty na 0,75 R z prędkością indukowaną z teorii strumieniowej,
// regulator obrotów zmienia kąt łopat. Daje: ciąg statyczny, spadek ciągu z prędkością,
// wiatrakowanie, chorągiewkowanie, opóźnienie reakcji na przepustnicę.
using System;

namespace Mariner.Sim;

public class Silnik
{
    // --- dane ---
    public const double MocStartowaHp = 1900;      // R-2600-22, start 2800 obr/min
    public const double ObrotyMax = 2800;          // obr/min silnika
    public const double ObrotyMin = 1200;          // najniższe nastawienie regulatora
    public const double MpStart = 52.5;            // cal Hg — limit startowy (instrukcja: nie przekraczać 52,5)
    public const double Przekladnia = 0.5625;      // reduktor R-2600
    public const double SprezNiski = 1.14, SprezWysoki = 2.0;   // przyrost ciśnienia (× otoczenia) przy 2800 obr/min
    public const double BetaMin = 15, BetaMax = 62, BetaChor = 88; // stopnie na 0,75 R
    public double Srednica = 4.08;                 // z modelu (do potwierdzenia źródłem)
    public double Bezwladnosc = 95;                // kg·m² na wale śmigła (śmigło + wirujące części silnika)
    public double PowierzchniaLopat = 1.0;        // efektywna powierzchnia 4 łopat dla przekroju 0,75 R (strojone testem)

    // --- stan ---
    public double OmegaSmigla;     // rad/s
    public double Beta = BetaMin;  // stopnie
    public double Mp = 29.9;       // cal Hg
    public double MocW;            // moc na wale (W)
    public double CiagN;
    public double MomentSmigla;    // N·m (opór aerodynamiczny śmigła)
    public double PredkoscIndukowana;
    public bool Pracuje = true;
    public bool Choragiewka;
    public double ZuzycieKgS;
    // od 2026-12-09 (kokpit): śmigło Curtiss Electric — tryb z przełącznika na pulpicie, zmiana skoku silnikiem elektrycznym
    public int TrybSmigla = 2;          // 0 DEC RPM (zwiększ skok), 1 stały skok, 2 automat (regulator), 3 INC RPM (zmniejsz skok)
    public bool ZasilanieSkoku = true;  // szyna zasilania i bezpiecznik termiczny śmigła
    public bool RegulatorUszkodzony;    // awaria: regulator ciągnie na najmniejszy skok (rozbieganie)
    public double Sprawnosc = 1;        // 0..1: spadek mocy (głód paliwa, iskrownik, zatarcie)
    public double MomentRozrusznika;    // N·m na wale śmigła, gdy mechanik kręci rozrusznikiem
    public bool Zatarty;                // zatarty silnik: wał stoi (chorągiewka pomaga tylko na opór)
    // od 2026-12-10 (stanowisko mechanika, AN 01-35ED-1 rys. 24): mieszanka, sprężarka dwubiegowa, powietrze gaźnika
    public int Mieszanka = 0;           // 0 AUTO RICH, 1 AUTO LEAN, 2 IDLE CUT-OFF (bez paliwa z gaźnika — tylko pompka rozruchowa)
    public bool BiegWysoki;             // sprężarka HIGH (AN: nie poniżej 11 500 ft, nie do startu)
    public bool PowietrzeAlternatywne;  // ALTERNATE: ciepłe powietrze spod osłony — mniej mocy, brak oblodzenia
    public double Oblodzenie;           // 0..1 lód w gaźniku (dławi ładowanie)
    public double MpLimitUszk = 56;     // powyżej: detonacja (Systemy liczy zużycie)
    public double ZuzycieMnoznik = 1;   // AUTO LEAN: mniejsze zużycie paliwa

    public double ObrotySilnika => OmegaSmigla / Przekladnia * 60 / (2 * Math.PI);
    public double R => Srednica / 2;
    public double PoleTarczy => Math.PI * R * R;

    public void UstawObroty(double obrSilnika) => OmegaSmigla = obrSilnika * Przekladnia * 2 * Math.PI / 60;

    /// <param name="przepustnica">0..1</param>
    /// <param name="dzwigniaObrotow">0..1 (1 = 2800 obr/min)</param>
    /// <param name="vOs">prędkość powietrza wzdłuż osi śmigła (do przodu dodatnia), m/s</param>
    public void Krok(double dt, double przepustnica, double dzwigniaObrotow, double rho, double p, double t, double vOs)
    {
        double obr = ObrotySilnika;
        double wsp = Math.Clamp(obr / ObrotyMax, 0, 1.2);

        // ciśnienie ładowania: sprężarka napędzana od wału (niski bieg), przepustnica dławi
        double pInHg = p / Jedn.InHg;
        // bieg wysoki: wyższy spręż (lepsze ładowanie na wysokości), ale przy ziemi łatwo przekroczyć 52,5 inHg —
        // ograniczenie daje tylko przepustnica. Dobrane do danych R-2600 (en.wikipedia.org/wiki/Wright_R-2600_Twin_Cyclone):
        // 1750 KM na 3200 ft i 1450 KM na 15 000 ft przy 2600 obr/min; przełożenia sprężarki 7,06 i 10,06
        double spr = BiegWysoki ? SprezWysoki : SprezNiski;
        double mpMax = Math.Min(pInHg * (1.0 + spr * wsp * wsp) * (PowietrzeAlternatywne ? 0.97 : 1.0) * (1 - 0.35 * Math.Clamp(Oblodzenie, 0, 1)),
                                BiegWysoki ? 66 : MpStart + 0.5);
        double mpMin = Math.Max(9.0, pInHg * (0.30 + 0.10 * wsp));
        double cel = Pracuje ? mpMin + Math.Clamp(przepustnica, 0, 1) * (mpMax - mpMin) : pInHg * (1.0 + 0.2 * wsp);
        Mp += (cel - Mp) * Math.Min(1, dt / 0.25);

        // moc: proporcjonalna do przepływu mieszanki (MP × obroty), korekta temperatury, tarcie
        double moc = 0;
        if (Pracuje)
            moc = MocStartowaHp * Jedn.Hp * Math.Max(0, (Mp - 9) / (MpStart - 9)) * Math.Pow(wsp, 0.6) * Math.Sqrt(288.15 / t) * Math.Clamp(Sprawnosc, 0, 1)
                  * (PowietrzeAlternatywne ? 0.95 : 1.0) * (Mieszanka == 1 ? 0.97 : 1.0);
        // napęd sprężarki: bieg wysoki zabiera więcej mocy z wału
        double tarcie = (Pracuje ? 60 : 180) * Jedn.Hp * wsp * wsp + (BiegWysoki && Pracuje ? 110 * Jedn.Hp * wsp * wsp * wsp : 0)
                        + (Zatarty ? 2500 * Jedn.Hp * Math.Min(1, wsp * 20) : 0);
        MocW = moc - tarcie;
        // jednostkowe zużycie: AUTO RICH 0,55 lb/KM/h, AUTO LEAN ok. 0,47 (szacunek C wg typowych R-2600)
        ZuzycieKgS = moc / Jedn.Hp * (Mieszanka == 1 ? 0.47 : 0.55) * ZuzycieMnoznik * Jedn.Lb / 3600.0;

        // regulator stałych obrotów: zmienia kąt łopat
        double zadane = ObrotyMin + Math.Clamp(dzwigniaObrotow, 0, 1) * (ObrotyMax - ObrotyMin);
        if (!ZasilanieSkoku) { }                      // bez prądu skok stoi (także chorągiewkowanie)
        else if (Choragiewka)
            Beta = Jedn.Ku(Beta, BetaChor, 15 * dt);
        else if (Beta > BetaMax + 0.5) Beta = Jedn.Ku(Beta, BetaMax, 15 * dt);   // odchorągiewkowanie
        else if (TrybSmigla == 1) { }
        else if (TrybSmigla == 0) Beta = Math.Min(BetaMax, Beta + 4 * dt);
        else if (TrybSmigla == 3) Beta = Math.Max(BetaMin, Beta - 4 * dt);
        else if (RegulatorUszkodzony) Beta = Jedn.Ku(Beta, BetaMin, 6 * dt);
        else
        {
            double blad = obr - zadane;
            double celBeta = Math.Clamp(Beta + blad * 0.02, BetaMin, BetaMax);
            Beta = Jedn.Ku(Beta, celBeta, 12 * dt);
            if (Beta > BetaMax) Beta = Jedn.Ku(Beta, BetaMax, 15 * dt);
        }

        // aerodynamika śmigła: przekrój 0,75 R, prędkość indukowana iteracyjnie
        double vr = OmegaSmigla * 0.75 * R;
        double vi = PredkoscIndukowana;
        double ciag = 0, opor = 0;
        for (int i = 0; i < 3; i++)
        {
            double vt = vOs + vi;
            double fi = Math.Atan2(vt, Math.Max(vr, 0.1));
            double a = Beta * Jedn.Deg - fi;
            double cl = ClLopaty(a);
            double cd = 0.010 + 0.6 * a * a * (Math.Abs(a) < 0.3 ? 0.1 : 1.0);
            double w2 = vt * vt + vr * vr;
            double qA = 0.5 * rho * w2 * PowierzchniaLopat;
            ciag = qA * (cl * Math.Cos(fi) - cd * Math.Sin(fi));
            opor = qA * (cl * Math.Sin(fi) + cd * Math.Cos(fi)) * 0.75 * R;
            double viN = -vOs * 0.5 + Math.Sqrt(Math.Max(0, vOs * vOs * 0.25 + Math.Max(ciag, 0) / (2 * rho * PoleTarczy)));
            vi = 0.5 * vi + 0.5 * viN;
        }
        PredkoscIndukowana = vi;
        CiagN = ciag;
        MomentSmigla = opor;

        double momentSilnika = MocW / Math.Max(OmegaSmigla, 3.0);
        if (!Pracuje && OmegaSmigla < 3) momentSilnika = Math.Min(0, momentSilnika) * OmegaSmigla / 3;
        if (!Zatarty) momentSilnika += MomentRozrusznika;
        OmegaSmigla += (momentSilnika - MomentSmigla) / Bezwladnosc * dt;
        if (OmegaSmigla < 0) OmegaSmigla = 0;
    }

    /// <summary>Silnika nie ma: odleciał z całym skrzydłem.</summary>
    public void Odpadl() { OmegaSmigla = CiagN = MomentSmigla = MocW = ZuzycieKgS = PredkoscIndukowana = 0; Mp = 0; Pracuje = false; }

    static double ClLopaty(double a)
    {
        double lin = 5.7 * a;
        double stall = 0.30 * Math.Sign(a) * 0.9 + Math.Sin(2 * a) * 0.6;
        double s = Jedn.Smooth(0.20, 0.35, Math.Abs(a));
        return (1 - s) * Math.Clamp(lin, -1.2, 1.2) + s * stall;
    }

    /// <summary>Prędkość strumienia za śmigłem (do nadmuchu usterzenia i części płata).</summary>
    public double PredkoscStrumienia(double vOs) => vOs + 1.6 * PredkoscIndukowana;
}
