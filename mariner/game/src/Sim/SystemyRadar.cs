// Radar poszukiwawczy (założenie gry, typ AN/APS-15): rozgrzewanie, nadajnik, pobór prądu, odległość i namiar na bazę
// (statki bazy w punkcie startu; w trybie BEACON radiolatarnia radarowa bazy). Obraz rysuje Gra/KokpitRadar.cs z telemetrii.
using System;

namespace Mariner.Sim;

public partial class Systemy
{
    public double RadarGrzanie;        // 0..1 (ok. 60 s)
    public bool RadarNadaje;
    public double BazaOdlM, BazaNamiarDeg;   // względem dziobu, w prawo dodatnio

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
        RadarNadaje = zas && RadarGrzanie > 0.99 && K.Wl(i_("RADAR_NAD"));
        var b = Radio.Stacje[0];
        BazaOdlM = Math.Sqrt((s.Poz.X - b.X) * (s.Poz.X - b.X) + (s.Poz.Z - b.Z) * (s.Poz.Z - b.Z));
        BazaNamiarDeg = NamiarWzgledny(s, b);
    }
}
