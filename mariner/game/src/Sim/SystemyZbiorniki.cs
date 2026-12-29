// Przestrzeliwane zbiorniki paliwa (2026-12-27, wybór usera: „małe dziury się zasklepiają, duże ciekną i mogą się zapalić”), liczy host.
// Źródło: AN 01-35EE-1 (PBM-3D, 15 I 1944): pojemności, zbiorniki w kadłubie i skrzydłach samouszczelniające (Martin Mareng), dodatkowe w komorach
// bombowych nie (gra ich nie ma; zbiornik 225 gal za łóżkami to na razie sam wygląd); CO₂ zalewa tylko przedziały zbiorników kadłubowych, ciągnie się go PRZED walką,
// zapobiega pożarowi, a nie gasi. Co z tego dotyczy którego zbiornika, stoi w jednej tabeli DaneZbiornikow, żeby łatwo to zmienić.
// ZGADNIĘTE: położenie zbiorników (instrukcja daje tylko schemat; objętości zgadzają się z pojemnością), wszystkie szanse, wycieki i czasy.
using System;
using System.Collections.Generic;

namespace Mariner.Sim;

public partial class Systemy
{
    /// <summary>Obrys w modelu, samouszczelnienie, czy sięga go CO₂; kolejność jak ZbiornikGal.</summary>
    public readonly record struct DaneZbiornika(W3 Mn, W3 Mx, bool Samouszczelniajacy, bool Co2);
    public static readonly DaneZbiornika[] DaneZbiornikow =
    {
        new(new W3(-2.75, 4.42, 6.9), new W3(-1.50, 4.92, 8.9), true, false),   // skrzydło L, między kadłubem a gondolą
        new(new W3(1.50, 4.42, 6.9), new W3(2.75, 4.92, 8.9), true, false),     // skrzydło P
        new(new W3(-1.0, 0.18, 7.20), new W3(1.0, 1.02, 7.80), true, true),     // kadłub: pod podłogą przedziału za dźwigarem (st. 7,1–12)
        new(new W3(-1.0, 0.18, 7.85), new W3(1.0, 1.02, 9.05), true, true),
        new(new W3(-1.0, 0.18, 9.10), new W3(1.0, 1.02, 10.35), true, true),
    };

    /// <summary>Skutek pocisku w zbiorniku. Duza: szansa, że guma dziury nie zaciągnie; Wyciek: gal/h z takiej dziury przy pełnym zbiorniku;
    /// Maly: gal/h zaraz po trafieniu z dziury, która się zasklepia; Zaplon: szansa zapłonu przy cieknącym paliwie bez CO₂.</summary>
    public readonly record struct SilaWZbiornik(double Duza, double Wyciek, double Maly, double Zaplon);
    public static SilaWZbiornik WZbiornik(RodzajBroni r) => r switch
    {
        RodzajBroni.Dzialko25 or RodzajBroni.Granat127 => new(0.85, 180, 80, 0.16),
        RodzajBroni.Dzialko20 => new(0.65, 110, 60, 0.12),
        RodzajBroni.Km132 or RodzajBroni.Km50 => new(0.15, 40, 12, 0.03),
        RodzajBroni.Odlamek => new(0.10, 35, 8, 0.01),
        _ => new(0.04, 25, 6, 0.01),   // 7,7 mm
    };
    public const double CzasZasklepiania = 25;       // s: w tyle mała dziura cieknie e razy słabiej
    public const double WyciekDoOgnia = 5;           // gal/h: mniejszy wyciek nie zapali się i nie podtrzyma ognia
    public const double WyciekPodwaja = 100;         // gal/h: przy takim wycieku następny pocisk zapala dwa razy łatwiej (najwyżej × 2)
    public const double Co2Zaplon = 0.15;            // × szansa zapłonu w kadłubie przy pełnym CO₂
    public const double Co2Zalewanie = 20;           // s od pociągnięcia rączki do pełnego działania
    public const double SkrzydloRosnie = 120;        // s: ogień zbiornika skrzydłowego 0 → 100 %
    public const double SkrzydloDogasa = 25;         // s: 100 % → 0 bez paliwa
    public const double SkrzydloZdmuch = 150;        // kt: od tylu pęd powietrza zaczyna zdmuchiwać ogień; od ok. 160 kt ogień maleje
    public const double SkrzydloPrzepala = 45;       // s ognia od PozarNiszczy do przepalenia dźwigara

    /// <summary>Dziury: na jakiej wysokości zbiornika (0 dno, 1 góra), ile cieknie, czy się zasklepia.</summary>
    readonly List<(double H, double GalH, bool Mala)>[] dziury = { new(), new(), new(), new(), new() };
    /// <summary>Ogień zbiornika w skrzydle L/P, 0..1. Zbiorniki kadłubowe palą się jako miejsce pożaru MiejsceZbiornik.</summary>
    public readonly double[] PozarSkrzydla = new double[2];
    readonly double[] skrzydloPelnyCzas = new double[2];
    public double Co2Kadlub;                         // 0..1: ile CO₂ jest w przedziałach zbiorników
    public int TrafienWZbiorniki, PozarowZbiornikow; // do testów
    bool wyciekZTrafien;                             // Awaria.WyciekPaliwa pochodzi z dziur, a nie z losu
    public const int MiejsceZbiornik = 6;            // indeks w MiejscaPozaru

    static Awaria PozarSkrz(int i) => i == 0 ? Awaria.PozarZbiornikaL : Awaria.PozarZbiornikaP;

    /// <summary>Ile teraz cieknie z przestrzelonego zbiornika, gal/h: tylko z dziur poniżej poziomu paliwa.</summary>
    public double WyciekZbiornika(int k)
    {
        double poziom = ZbiornikGal[k] / PojemnoscGal[k], suma = 0;
        if (ZbiornikGal[k] > 0.05) foreach (var d in dziury[k]) if (poziom > d.H) suma += d.GalH * Math.Min(1, Math.Sqrt((poziom - d.H) / 0.5));
        return suma;
    }
    bool KadlubCieknie() { for (int k = 2; k < 5; k++) if (WyciekZbiornika(k) > WyciekDoOgnia) return true; return false; }

    /// <summary>Pocisk wszedł w g i leci w kierunku kier jeszcze lot metrów: czy przeszedł przez zbiornik.</summary>
    void TrafienieZbiornikow(W3 g, W3 kier, double lot, RodzajBroni r)
    {
        bool dzialko = Bronie.Skutek(r) == RodzajBroni.Dzialko20;
        for (int k = 0; k < 5; k++)
        {
            var d = DaneZbiornikow[k];
            if (OdcinekPudlo(g, g + kier * lot, d.Mn, d.Mx, out var t)) PrzebijZbiornik(k, g + kier * (lot * t), r);
            else if (dzialko && Odlamki(g + kier * 0.15, d.Mn, d.Mx, Bronie.Obrazenia(r).Zasieg, out var najb)) PrzebijZbiornik(k, najb, RodzajBroni.Odlamek);
        }
    }

    /// <summary>Dziura w zbiorniku k w punkcie p (układ modelu) i ewentualny zapłon.</summary>
    internal void PrzebijZbiornik(int k, W3 p, RodzajBroni r)
    {
        if (ZbiornikGal[k] <= 1) return;   // pusty: nie ma co cieknąć ani się palić (uproszczenie: opary w pustym pominięte)
        TrafienWZbiorniki++;
        var d = DaneZbiornikow[k]; var sila = WZbiornik(r);
        double przed = WyciekZbiornika(k);
        bool duza = !d.Samouszczelniajacy || losInst.NextDouble() < sila.Duza;
        dziury[k].Add((Math.Clamp((p.Y - d.Mn.Y) / (d.Mx.Y - d.Mn.Y), 0, 0.98), duza ? sila.Wyciek : sila.Maly, !duza));
        double wyciek = WyciekZbiornika(k);
        if (duza && wyciek > przed) Melduj($"zbiornik{k}", $"Mechanik: przestrzelony zbiornik, {NazwyZbiornikow[k]}! Dziura za duża, żeby się zasklepiła, ucieka ok. {wyciek:F0} gal/h.", 15);
        else if (!duza) Melduj($"zbiornik_maly{k}", $"Mechanik: trafiony zbiornik, {NazwyZbiornikow[k]}. Dziura się zasklepia.", 30);
        if (wyciek < WyciekDoOgnia) return;
        double szansa = sila.Zaplon * (1 + Math.Min(1, przed / WyciekPodwaja)) * (d.Co2 ? Co2Mnoznik : 1);
        if (losInst.NextDouble() < szansa) ZapalZbiornik(k);
    }

    /// <summary>CO₂ w kadłubie zmniejsza szansę zapłonu paliwa (zbiorniki i przewody w przedziale zbiorników).</summary>
    double Co2Mnoznik => 1 - (1 - Co2Zaplon) * Co2Kadlub;

    public void ZapalZbiornik(int k)
    {
        if (k >= 2) { if (PozarMiejsce < 0) { PozarowZbiornikow++; ZapalKadlub(MiejsceZbiornik); } return; }
        if (PozarSkrzydla[k] > 0) return;
        PozarowZbiornikow++;
        PozarSkrzydla[k] = 0.15; skrzydloPelnyCzas[k] = 0;
        Awarie.Add(PozarSkrz(k));
        Meldunki.Add($"POŻAR ZBIORNIKA W {(k == 0 ? "LEWYM" : "PRAWYM")} SKRZYDLE! Nurkować, ponad 160 kt pęd powietrza zdmuchnie ogień!");
    }

    /// <summary>Co krok: wyciek, zasklepianie, CO₂, ogień w skrzydłach.</summary>
    void KrokZbiornikow(double dt, Samolot s)
    {
        Co2Kadlub = Jedn.Ku(Co2Kadlub, W("FE_CO2") ? 1 : 0, dt / Co2Zalewanie);
        bool cieknie = false;
        for (int k = 0; k < 5; k++)
        {
            var l = dziury[k];
            if (l.Count == 0) continue;
            ZbiornikGal[k] = Math.Max(0, ZbiornikGal[k] - WyciekZbiornika(k) / 3600 * dt);
            for (int i = l.Count - 1; i >= 0; i--)
                if (l[i].Mala) { double g = l[i].GalH * Math.Exp(-dt / CzasZasklepiania); if (g < 0.5) l.RemoveAt(i); else l[i] = (l[i].H, g, true); }
                else cieknie |= ZbiornikGal[k] / PojemnoscGal[k] > l[i].H;
        }
        if (cieknie && Awarie.Add(Awaria.WyciekPaliwa)) wyciekZTrafien = true;
        else if (!cieknie && wyciekZTrafien) { wyciekZTrafien = false; Awarie.Remove(Awaria.WyciekPaliwa); }

        for (int i = 0; i < 2; i++)
        {
            if (PozarSkrzydla[i] <= 0) continue;
            string st = i == 0 ? "lewym" : "prawym";
            bool karmiony = WyciekZbiornika(i) > WyciekDoOgnia;
            double tempo = (karmiony ? 1 / SkrzydloRosnie : -1 / SkrzydloDogasa) - Math.Max(0, s.IasKt - SkrzydloZdmuch) / 1200;
            PozarSkrzydla[i] = Math.Clamp(PozarSkrzydla[i] + tempo * dt, 0, 1);
            if (PozarSkrzydla[i] >= PozarNiszczy) skrzydloPelnyCzas[i] += dt; else skrzydloPelnyCzas[i] = Math.Max(0, skrzydloPelnyCzas[i] - dt);
            if (PozarSkrzydla[i] <= 0)
            {
                skrzydloPelnyCzas[i] = 0; Awarie.Remove(PozarSkrz(i));
                Meldunki.Add($"Ogień w {st} skrzydle zgasł." + (karmiony ? " Paliwo dalej cieknie." : ""));
            }
            else if (skrzydloPelnyCzas[i] > SkrzydloPrzepala && !s.UrwaneCale[i])
            {
                s.Urwij(i, true);
                Meldunki.Add($"Pożar przepalił dźwigar — całe {(i == 0 ? "lewe" : "prawe")} skrzydło odpadło!");
            }
            else Melduj($"pozarskrz{i}", $"Pali się zbiornik w {st} skrzydle ({PozarSkrzydla[i] * 100:F0}%)! " + (tempo < 0 ? "Ogień słabnie, trzymać tak dalej." : "Nurkować, ponad 160 kt ogień zgaśnie. Gaśnicą tam nie sięgniesz."), 15);
        }
    }

    /// <summary>Skrzydło odpadło razem ze zbiornikiem.</summary>
    void ZbiornikPrzepadl(int i) { dziury[i].Clear(); PozarSkrzydla[i] = skrzydloPelnyCzas[i] = 0; Awarie.Remove(PozarSkrz(i)); }

    void ZbiornikiOdNowa()
    {
        for (int k = 0; k < 5; k++) dziury[k].Clear();
        for (int i = 0; i < 2; i++) ZbiornikPrzepadl(i);
        if (wyciekZTrafien) { wyciekZTrafien = false; Awarie.Remove(Awaria.WyciekPaliwa); }
        Co2Kadlub = 0; TrafienWZbiorniki = PozarowZbiornikow = 0;
    }
}
