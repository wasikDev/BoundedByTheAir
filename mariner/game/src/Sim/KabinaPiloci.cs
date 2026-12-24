// Osprzęt przy fotelach pilotów z kokpitu 1.0: płytka CABIN AIR / PANEL LIGHTS przed fotelem, skrzynka INTERPHONE na burcie
// i przycisk na wolancie (2026-12-23). Bryły są w modelu od PR 235, ale były scalone ze ścianami, więc gra ich nie widziała;
// osie PIV_* dodaje tools/models/kokpit_1_0_ruchome.py. Opisy z tabliczek modelu; podział ról pokręteł, przełączników
// i wtyczek jest przypuszczalny (AN 01-35ED-1 nie pokazuje tych płytek), lista w docs/KOKPIT_GRA.md.
namespace Mariner.Sim;

public static partial class Kabina
{
    static void DodajPilotow()
    {
        foreach (var (s, n) in new[] { ("L", "pilota"), ("P", "drugiego pilota") })
        {
            P($"NAWIEW_{s}", $"CABIN AIR — nawiew {n}", 1, "zamknięty", "otwarty");
            C($"TABL_JASNOSC_{s}", $"PANEL LIGHTS — jasność tablicy {n}", 0, 1, 0, WlWyl);
            P($"TABL_BIALE_{s}", $"PANEL LIGHTS — światło białe {n}", 1, "OFF", "ON");
            P($"TABL_CZERW_{s}", $"PANEL LIGHTS — światło czerwone {n}", 0, "OFF", "ON");
            C($"ICS_RADIO_{s}", $"INTERPHONE — głośność radia ARA w słuchawkach {n}", 0, 1, 1, Proc);
            P($"WTYK_TEL_{s}", $"INTERPHONE — wtyczka słuchawek {n}", 1, "wyjęta (nic nie słychać)", "w gnieździe");
            P($"WTYK_MIC_{s}", $"INTERPHONE — wtyczka mikrofonu {n}", 1, "wyjęta (nikt nie słyszy)", "w gnieździe");
            M($"WOLANT_PRZYCISK_{s}", $"Przycisk na wolancie {n} — nadawanie przez interkom (trzymaj)");
        }
    }

    /// <summary>Słuchawki pilota (strona L/P) w gnieździe: 1 albo 0.</summary>
    public static float Sluchawki(StanKabiny k, string strona) => k.Wl(I("WTYK_TEL_" + strona)) ? 1 : 0;
}
