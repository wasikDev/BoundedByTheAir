// Stanowisko radarzysty — elementy klikalne. Model: STATION_RADAR.glb (Claude, AN/APS-15, tools/models/radar_aps15.py):
// wskaźnik z ekranem PPI 5" i ekranem A, skrzynka sterowania C-60/AP; 12 pokręteł (PIV_CONTROL_00…11) i 6 przełączników
// (PIV_SWITCH_00…05) z napisami na płytach. AN/APS-15 wg RADTWOA (1945): zakresy 5/20/50/100 mil, znaczniki 1/5/10/20,
// pochylenie anteny ±20°, sektor, „open center”, beacon. Rozmieszczenie gałek na płytach to założenie (brak zdjęcia płyty).
using System;

namespace Mariner.Sim;

public static partial class Kabina
{
    public static readonly float[] ZakresyRadaru = { 5, 20, 50, 100 };   // Mm

    static void DodajRadar()
    {
        int od = Def.Count;
        P("RADAR_ZAS", "Radar — zasilanie (żarzenie)", 0, "OFF", "ON");
        P("RADAR_NAD", "Radar — nadajnik", 0, "STANDBY", "OPERATE");
        P("RADAR_ANT", "Radar — obrót anteny", 1, "STOP", "ROTATE");
        P("RADAR_SW_3", "Radar — znaczniki odległości (przypuszczalnie)", 0, "OFF", "ON");
        P("RADAR_TRYB", "Radar — tryb", 0, "SEARCH", "BEACON");
        P("RADAR_SW_5", "Radar — automatyczne strojenie AFC (przypuszczalnie)", 0, "OFF", "ON");
        P("RADAR_ZAKRES", "Radar — zakres", 1, "5 Mm", "20 Mm", "50 Mm", "100 Mm");
        C("RADAR_WZM", "Radar — wzmocnienie", 0, 1, 0.5f, Proc);
        C("RADAR_JASN", "Radar — jasność obrazu", 0, 1, 0.6f, Proc);
        C("RADAR_OSTR", "Radar — ostrość", 0, 1, 0.5f, Proc);
        C("RADAR_STROJ", "Radar — strojenie odbiornika", 0, 1, 0.3f, v => "skala " + (v * 100).ToString("F0"));
        C("RADAR_POCH", "Radar — pochylenie anteny", -20, 20, 0, v => $"{v:+0;-0;0}°");
        string[] pokr = { "tłumienie bliskich ech STC", "wzmocnienie beacona", "jasność znaczników", "przesunięcie środka (open center)", "sektor", "podświetlenie skal" };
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
