// Radar poszukiwawczy (założenie gry, typ AN/APS-15): rozgrzewanie, nadajnik, pobór prądu, odległość i namiar na bazę
// (statki bazy w punkcie startu; w trybie BEACON radiolatarnia radarowa bazy). Obraz rysuje Gra/KokpitRadar.cs z telemetrii.
using System;

namespace Mariner.Sim;

public partial class Systemy
{
    public double RadarGrzanie;        // 0..1 (ok. 60 s)
    public bool RadarNadaje;
    public double BazaOdlM, BazaNamiarDeg;   // względem dziobu, w prawo dodatnio

    public bool RadarBeacon => K.Wl(i_("RADAR_TRYB"));
    public Misja Misja = new(Environment.TickCount);
    public double CelOdlM, CelNamiarDeg;

    /// <summary>Zasięg wykrycia okrętu [m]: horyzont radarowy (antena na wysokości lotu, nadbudówka ~15 m), najwyżej ok. 30 Mm.</summary>
    public static double ZasiegEcha(double wysM) => Math.Min(55000, 4120 * (Math.Sqrt(Math.Max(wysM, 2)) + Math.Sqrt(15)));
    public double ZasiegEchaCelu(Samolot s) => ZasiegEcha(s.Poz.Y);

    /// <summary>Czy echo okrętu z misji jest na ekranie (SEARCH, strojenie, zakres, horyzont) — jak w Gra/KokpitRadar.cs.</summary>
    public bool CelNaRadarze(Samolot s)
    {
        if (CelTonie >= 1) return false;   // zatopiony okręt nie daje echa
        return EchoCelu(K, RadarNadaje, Misja.OdlCelu(s.Poz), NamiarWzgledny(s, new Radio.Stacja { X = Misja.CelX, Z = Misja.CelZ }), ZasiegEcha(s.Poz.Y) * RadarJakosc);
    }

    /// <summary>Ten sam warunek z samych liczb (klient ma je w telemetrii, Hud.PokazMisje).</summary>
    public static bool EchoCelu(StanKabiny K, bool nadaje, double odl, double namWzgl, double zasieg)
    {
        if (!nadaje || K.Wl(i_("RADAR_TRYB"))) return false;
        double zakres = Kabina.ZakresyRadaru[K.Poz(i_("RADAR_ZAKRES"))] * 1852;
        bool afc = K.Wl(i_("RADAR_SW_5"));
        if (Math.Abs(K.Wart(i_("RADAR_STROJ")) - 0.30) >= Kabina.TolerancjaStrojeniaRadaru(afc)) return false;
        // SEKTOR: echo widać tylko w wahadle przed dziobem; OTWARTY ŚRODEK: dziura w obrazie wokół własnego samolotu
        double pol = Kabina.PolSektoraRadaru(K.Wart(i_("RADAR_POKR_10"))) / Jedn.Deg;
        if (pol < 179 && Math.Abs(namWzgl) > pol) return false;
        if (odl / zakres < 0.15 * K.Wart(i_("RADAR_POKR_9"))) return false;
        return odl < zasieg && odl < zakres;
    }

    void MisjaKrok(double dt, Samolot s)
    {
        var m = Misja.Krok(dt, s, this);
        if (m != null) Meldunki.Add(m);
        var pm = Ponton.Krok(dt, s); if (pm != null) Meldunki.Add(pm);
        UzbrojenieKrok(dt, s);   // SystemyUzbrojenie.cs: torpedy, bomby, okręt, tarcie kwadrantu
        CelOdlM = Misja.OdlCelu(s.Poz);
        CelNamiarDeg = NamiarWzgledny(s, new Radio.Stacja { X = Misja.CelX, Z = Misja.CelZ });
    }

    bool RadarZasilony() => Napiecie > 18 && K.Wl(i_("RADAR_ZAS")) && K.Wl(i_("FE_SZYNA_10")) && K.Wl(i_("BEZP12_3"));

    double PoborRadaru()
    {
        if (!K.Wl(i_("RADAR_ZAS"))) return 0;
        return 15 + (K.Wl(i_("RADAR_NAD")) ? 30 : 0) + (K.Wl(i_("RADAR_ANT")) ? 5 : 0);
    }

    void RadarKrok(double dt, Samolot s)
    {
        bool zas = RadarZasilony();
        RadarGrzanie = Jedn.Ku(RadarGrzanie, zas ? 1 : 0, dt / (zas ? 60 : 15));
        RadarNadaje = zas && RadarGrzanie > 0.99 && K.Wl(i_("RADAR_NAD")) && RadarUsterka != 1;
        var b = Radio.Stacje[0];
        BazaOdlM = Math.Sqrt((s.Poz.X - b.X) * (s.Poz.X - b.X) + (s.Poz.Z - b.Z) * (s.Poz.Z - b.Z));
        BazaNamiarDeg = NamiarWzgledny(s, b);
    }

    /// <summary>Kontakt radarowy przekazany załodze (klawisz B przy radarze): namiar od dziobu i rzeczywisty, odległość.</summary>
    public readonly record struct WynikKontaktu(bool Ok, double Wzgl, double Rzecz, double OdlMm, string Meldunek);

    readonly Random losKontaktu = new(31);
    public int KontaktyPrzekazane;

    /// <summary>
    /// Operator radaru odczytuje echo okrętu z ekranu (namiar ±2°, odległość ±1,5 % zakresu) i melduje nawigatorowi i radiu.
    /// Nawigator dostaje punkt na arkuszu (od pozycji zliczonej), radio — dane do meldunku o kontakcie.
    /// </summary>
    public WynikKontaktu ZglosKontakt(Samolot s)
    {
        string godz = $"{(int)(Zegar / 3600) % 24:00}{(int)(Zegar / 60) % 60:00}";
        if (!RadarNadaje)
            return new(false, 0, 0, 0, "Radar: nie nadaje (POWER, lampy, OPERATE) — nie ma czego przekazać.");
        if (RadarBeacon)
            return new(false, 0, 0, 0, "Radar: tryb BEACON pokazuje tylko radiolatarnię bazy — echo okrętu widać w SEARCH.");
        if (!CelNaRadarze(s))
            return new(false, 0, 0, 0, "Radar: brak echa okrętu na ekranie (SEARCH, strojenie ok. 30 %, zakres) — nic do przekazania.");
        double zakresMm = Kabina.ZakresyRadaru[K.Poz(i_("RADAR_ZAKRES"))];
        double wzgl = ((CelNamiarDeg + (losKontaktu.NextDouble() * 2 - 1) * 2) % 360 + 360) % 360;
        double odl = Math.Max(0.1, CelOdlM / 1852 + (losKontaktu.NextDouble() * 2 - 1) * 0.015 * zakresMm);
        double kurs = (s.KursDeg + 360) % 360;
        double rzecz = (wzgl + kurs) % 360;
        KontaktyPrzekazane++;
        string m = $"Radar → nawigator, radio: echo okrętu, godz. {godz}: {wzgl:000}° od dziobu, {odl:F1} Mm; kurs {kurs:000}° → "
                 + $"namiar rzecz. {rzecz:000}°. Punkt na arkuszu (M); radio: meldunek o kontakcie.";
        return new(true, wzgl, rzecz, odl, m);
    }
}
