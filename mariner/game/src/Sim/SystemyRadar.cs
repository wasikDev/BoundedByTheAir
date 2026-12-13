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
    public double ZasiegEchaCelu(Samolot s) => Math.Min(55000, 4120 * (Math.Sqrt(Math.Max(s.Poz.Y, 2)) + Math.Sqrt(15)));

    /// <summary>Czy echo okrętu z misji jest na ekranie (SEARCH, strojenie, zakres, horyzont) — jak w Gra/KokpitRadar.cs.</summary>
    public bool CelNaRadarze(Samolot s)
    {
        if (!RadarNadaje || RadarBeacon) return false;
        double odl = Misja.OdlCelu(s.Poz);
        double zakres = Kabina.ZakresyRadaru[K.Poz(i_("RADAR_ZAKRES"))] * 1852;
        return odl < ZasiegEchaCelu(s) * RadarJakosc && odl < zakres && Math.Abs(K.Wart(i_("RADAR_STROJ")) - 0.30) < 0.15;
    }

    void MisjaKrok(double dt, Samolot s)
    {
        var m = Misja.Krok(dt, s, this);
        if (m != null) Meldunki.Add(m);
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
}
