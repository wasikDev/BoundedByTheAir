// Silnik Wright R-2600-22 (1900 KM startowej) ze śmigłem stałoobrotowym Curtiss Electric (4 łopaty).
// Moce, ciśnienia ładowania, wysokości i zużycie paliwa z tabeli silnika w instrukcji PBM-3D (AN 01-35EE-1, s. 55, przełożenie s. 1).
// Model: ciśnienie ładowania z przepustnicy i sprężarki, moc z ciśnienia i obrotów (KrzywaMocy),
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
    public const double MpStart = 49;              // inHg, moc startowa: 2800 obr/min, najwyżej 5 min (AN 01-35EE-1, s. 46 i 55)
    public const double MpWojenna = 40.5, MpWojennaHigh = 41.5;    // inHg, 2600 obr/min, 1750/1450 KM, najwyżej 5 min
    public const double MpCiagla = 38.5, MpCiaglaHigh = 39.5;      // inHg, 2400 obr/min, 1600/1350 KM, bez limitu czasu
    public const double Przekladnia = 7.0 / 16;    // reduktor 16:7 (AN 01-35EE-1, s. 1): śmigło najwyżej 1225 obr/min
    public const double SprezNiski = 0.65, SprezWysoki = 1.6;   // przyrost ciśnienia (× otoczenia) przy 2800 obr/min; dobrane do wysokości krytycznych z tabeli
    /// <summary>Moc (KM, z tarciem) przy 2800 obr/min na poziomie morza dla ciśnienia ładowania. Punkty od 32 inHg odtwarzają tabelę z AN 01-35EE-1:
    /// 32/1975 → 975 KM, 33,5/2150 → 1130, 38,5/2400 → 1600, 40,5/2600 → 1750, 49/2800 → 1900. Niżej dobrane (C): 15 inHg → 240 KM,
    /// żeby ciąg na wolnych obrotach nie pchał zakotwiczonego samolotu.</summary>
    static readonly (double Mp, double Km)[] KrzywaMocy = { (9, 15), (15, 240), (32, 1239), (33.5, 1365), (38.5, 1803), (40.5, 1884), (49, 1960), (66, 1990) };
    /// <summary>Jednostkowe zużycie (lb/KM/h) z tej samej tabeli: gal/h × 6 lb przez moc; poniżej 975 KM dobrane (C).</summary>
    static readonly (double Km, double Sfc)[] KrzywaZuzycia = { (0, 0.60), (500, 0.50), (975, 0.468), (1130, 0.483), (1600, 0.7125), (1750, 0.765), (1900, 0.78) };
    const double MocNaWysokosci = 0.38;   // przyrost mocy przy tym samym ładowaniu, gdy spada ciśnienie wydechu (AN: −0,9 inHg na 3000 ft)
    const double MocBieguWysokiego = 0.703, ZuzycieBieguWysokiego = 1.15;   // dobrane do 1450 i 1350 KM, 205 i 180 gal/h w HIGH
    public const double BetaMin = 19, BetaMax = 62, BetaChor = 88; // stopnie na 0,75 R
    public double Srednica = 4.08;                 // z modelu (do potwierdzenia źródłem)
    public double Bezwladnosc = 95;                // kg·m² na wale śmigła (śmigło + wirujące części silnika)
    public double PowierzchniaLopat = 1.65;       // efektywna powierzchnia 4 łopat dla przekroju 0,75 R (strojone testem)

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
    public double MpLimitUszk = 52;     // powyżej: detonacja (C; limit startowy 49) (Systemy liczy zużycie)
    public double ZuzycieMnoznik = 1;   // AUTO LEAN: mniejsze zużycie paliwa

    double mpMinT = 9, mpMaxT = 30;     // zakres ładowania w ostatnim kroku
    /// <summary>Położenie przepustnicy (0..1), które przy bieżących obrotach i wysokości da to ciśnienie ładowania.</summary>
    public double GazDla(double mp) => Math.Clamp((mp - mpMinT) / Math.Max(1, mpMaxT - mpMinT), 0, 1);

    static double Krzywa((double X, double Y)[] k, double x)
    {
        if (x <= k[0].X) return k[0].Y;
        for (int i = 1; i < k.Length; i++)
            if (x < k[i].X) return k[i - 1].Y + (k[i].Y - k[i - 1].Y) * (x - k[i - 1].X) / (k[i].X - k[i - 1].X);
        return k[^1].Y;
    }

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
        // wysokości krytyczne z tabeli AN 01-35EE-1: 5000–5300 ft w LOW, 16 500 ft w HIGH.
        // bieg wysoki: wyższy spręż, ale przy ziemi łatwo przekroczyć 49 inHg — ograniczenie daje tylko przepustnica
        double spr = BiegWysoki ? SprezWysoki : SprezNiski;
        double mpMax = Math.Min(pInHg * (1.0 + spr * wsp) * (PowietrzeAlternatywne ? 0.97 : 1.0) * (1 - 0.35 * Math.Clamp(Oblodzenie, 0, 1)),
                                BiegWysoki ? 66 : MpStart + 0.5);
        double mpMin = Math.Max(9.0, pInHg * (0.30 + 0.10 * wsp));
        (mpMinT, mpMaxT) = (mpMin, mpMax);
        double cel = Pracuje ? mpMin + Math.Clamp(przepustnica, 0, 1) * (mpMax - mpMin) : pInHg * (1.0 + 0.2 * wsp);
        Mp += (cel - Mp) * Math.Min(1, dt / 0.25);

        // moc: z ciśnienia ładowania i obrotów, korekta temperatury i ciśnienia wydechu, tarcie. Tabela podaje moce na AUTO LEAN,
        // więc uboga mieszanka mocy nie zabiera
        double moc = 0;
        if (Pracuje)
            moc = Krzywa(KrzywaMocy, Mp) * Jedn.Hp * Math.Pow(wsp, 0.6) * Math.Sqrt(288.15 / t) * (1 + MocNaWysokosci * (1 - p / 101325)) * Math.Clamp(Sprawnosc, 0, 1)
                  * (PowietrzeAlternatywne ? 0.95 : 1.0) * (BiegWysoki ? MocBieguWysokiego : 1.0);
        double tarcie = (Pracuje ? 60 : 180) * Jedn.Hp * wsp * wsp
                        + (Zatarty ? 2500 * Jedn.Hp * Math.Min(1, wsp * 20) : 0);
        MocW = moc - tarcie;
        // zużycie z tabeli (AUTO LEAN); AUTO RICH na małej mocy o 17 % więcej (C), przy startowej tyle samo
        double km = Math.Max(0, MocW / Jedn.Hp) * (BiegWysoki ? ZuzycieBieguWysokiego : 1);
        double bogata = Mieszanka == 1 ? 1 : 1 + 0.17 * Math.Clamp((MocStartowaHp - km) / 800, 0, 1);
        ZuzycieKgS = Math.Max(km, moc / Jedn.Hp * 0.5) * Krzywa(KrzywaZuzycia, km) * bogata * ZuzycieMnoznik * Jedn.Lb / 3600.0;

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
