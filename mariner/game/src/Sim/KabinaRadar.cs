// Stanowisko radarzysty — elementy klikalne. Model: STATION_RADAR.glb (Claude, AN/APS-15, tools/models/radar_aps15.py):
// wskaźnik z ekranem PPI 5" i ekranem A, skrzynka sterowania C-60/AP; 12 pokręteł (PIV_CONTROL_00…11) i 6 przełączników
// (PIV_SWITCH_00…05) z napisami na płytach. AN/APS-15 wg RADTWOA (1945): zakresy 5/20/50/100 mil, znaczniki 1/5/10/20,
// pochylenie anteny ±20°, sektor, „open center”, beacon. Rozmieszczenie gałek na płytach to założenie (brak zdjęcia płyty).
using System;

namespace Mariner.Sim;

public static partial class Kabina
{
    public static readonly float[] ZakresyRadaru = { 5, 20, 50, 100 };   // Mm

    /// <summary>AFC (RADAR_SW_5) trzyma odbiornik na częstotliwości nadajnika: okno strojenia szersze (założenie gry).</summary>
    public static float SzerokoscStrojeniaRadaru(bool afc) => afc ? 0.20f : 0.12f;
    public static float TolerancjaStrojeniaRadaru(bool afc) => afc ? 0.24f : 0.15f;
    /// <summary>Pokrętło SEKTOR (RADAR_POKR_10): 0 = pełny obrót, do 1 = wahadło ±27° przed dziobem. Zwraca połowę sektora [rad].</summary>
    public static float PolSektoraRadaru(float v) => v < 0.05f ? MathF.PI : MathF.PI * (1 - 0.85f * v);

    static void DodajRadar()
    {
        int od = Def.Count;
        P("RADAR_ZAS", "Radar — zasilanie (żarzenie)", 0, "OFF", "ON");
        P("RADAR_NAD", "Radar — nadajnik", 0, "STANDBY", "OPERATE");
        P("RADAR_ANT", "Radar — obrót anteny", 1, "STOP", "ROTATE");
        P("RADAR_SW_3", "Radar — znaczniki odległości (przypuszczalnie)", 0, "OFF", "ON");
        P("RADAR_TRYB", "Radar — tryb", 0, "SEARCH", "BEACON");
        P("RADAR_SW_5", "Radar — automatyczne strojenie AFC (przypuszczalnie: ON = szersze okno strojenia)", 0, "OFF", "ON");
        P("RADAR_ZAKRES", "Radar — zakres", 1, "5 Mm", "20 Mm", "50 Mm", "100 Mm");
        C("RADAR_WZM", "Radar — wzmocnienie", 0, 1, 0.5f, Proc);
        C("RADAR_JASN", "Radar — jasność obrazu", 0, 1, 0.6f, Proc);
        C("RADAR_OSTR", "Radar — ostrość", 0, 1, 0.5f, Proc);
        C("RADAR_STROJ", "Radar — strojenie odbiornika", 0, 1, 0.3f, v => "skala " + (v * 100).ToString("F0"));
        C("RADAR_POCH", "Radar — pochylenie anteny", -20, 20, 0, v => $"{v:+0;-0;0}°");
        string[] pokr = { "tłumienie bliskich ech STC", "wzmocnienie beacona", "jasność znaczników", "przesunięcie środka (open center)", "sektor", "podświetlenie skal" };
        for (int i = 6; i <= 11; i++)
            C($"RADAR_POKR_{i}", $"Radar — {pokr[i - 6]} (przypuszczalnie)", 0, 1, i is 9 or 10 ? 0f : 0.5f,
              i == 9 ? (Func<float, string>)(v => v < 0.03f ? "wył." : $"dziura {v * 15:F0} % promienia")
              : i == 10 ? (Func<float, string>)(v => v < 0.05f ? "pełny obrót 360°" : $"sektor ±{MathF.Round(PolSektoraRadaru(v) * 57.2958f)}° przed dziobem")
              : Proc);
        for (int i = od; i < Def.Count; i++)
        {
            var d = Def[i];
            d.Stanowisko = "radar";
            // 2026-12-20 działają wszystkie: znaczniki (SW_3, POKR_8), ostrość, STC (POKR_6), beacon (POKR_7), AFC (SW_5), otwarty środek
            // (POKR_9), sektor (POKR_10), podświetlenie skal (POKR_11)
            d.Nieaktywny = false;
        }
    }
}
