// Stanowisko radarzysty — elementy klikalne. Model: STATION_RADAR.glb (GPT RADARZYSTA v04, zastępca do czasu researchu):
// konsola z wskaźnikiem PPI (duży ekran), małym wskaźnikiem A, 12 pokrętłami (PIV_CONTROL_00…11) i 6 przełącznikami
// (PIV_SWITCH_00…05). Model nie ma napisów przy gałkach, więc przypisanie funkcji jest założeniem gry
// (wzorowane na radarze poszukiwawczym typu AN/APS-15 PBM-3D: tryb SEARCH i BEACON, zakresy w milach morskich).
using System;

namespace Mariner.Sim;

public static partial class Kabina
{
    public static readonly float[] ZakresyRadaru = { 4, 20, 50, 100 };   // Mm

    static void DodajRadar()
    {
        int od = Def.Count;
        P("RADAR_ZAS", "Radar — zasilanie (żarzenie)", 0, "OFF", "ON");
        P("RADAR_NAD", "Radar — nadajnik", 0, "STANDBY", "OPERATE");
        P("RADAR_ANT", "Radar — obrót anteny", 1, "STOP", "ROTATE");
        P("RADAR_SW_3", "Radar — znaczniki odległości (przypuszczalnie)", 0, "OFF", "ON");
        P("RADAR_TRYB", "Radar — tryb", 0, "SEARCH", "BEACON");
        P("RADAR_SW_5", "Radar — automatyczne strojenie AFC (przypuszczalnie)", 0, "OFF", "ON");
        P("RADAR_ZAKRES", "Radar — zakres", 1, "4 Mm", "20 Mm", "50 Mm", "100 Mm");
        C("RADAR_WZM", "Radar — wzmocnienie", 0, 1, 0.5f, Proc);
        C("RADAR_JASN", "Radar — jasność obrazu", 0, 1, 0.6f, Proc);
        C("RADAR_OSTR", "Radar — ostrość", 0, 1, 0.5f, Proc);
        C("RADAR_STROJ", "Radar — strojenie odbiornika", 0, 1, 0.3f, v => "skala " + (v * 100).ToString("F0"));
        C("RADAR_POCH", "Radar — pochylenie anteny", -10, 10, 0, v => $"{v:+0;-0;0}°");
        string[] pokr = { "tłumienie bliskich ech STC", "wzmocnienie beacona", "jasność znaczników", "środek podstawy czasu", "sektor", "podświetlenie skal" };
        for (int i = 6; i <= 11; i++) C($"RADAR_POKR_{i}", $"Radar — {pokr[i - 6]} (przypuszczalnie)", 0, 1, 0.5f, Proc);
        for (int i = od; i < Def.Count; i++)
        {
            var d = Def[i];
            d.Stanowisko = "radar";
            // działają: znaczniki odległości (SW_3) i ich jasność (POKR_8), ostrość, STC (POKR_6), wzmocnienie beacona (POKR_7),
            // podświetlenie skal (POKR_11); reszta to tylko obraz (KokpitRadar.cs)
            d.Nieaktywny = d.Id is "RADAR_SW_5" or "RADAR_POKR_9" or "RADAR_POKR_10";
        }
    }
}
