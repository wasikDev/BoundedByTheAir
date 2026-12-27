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

    /// <summary>Suwak interkomu (pulpit 15, tabele 1ST PILOT / 2ND PILOT): mikrofon i słuchawka 1 na interkomie; w położeniu 1 pierwszy pilot,
    /// a w 2 drugi pilot jest przełączony na radiostację ATA.</summary>
    public static bool NaInterkomie(StanKabiny k, string strona) => k.Poz(I("ICS_SUWAK")) != (strona == "L" ? 0 : 1);

    /// <summary>Radiostacja ATA w słuchawkach pilotów: położenia 1–3.</summary>
    public static bool NaAta(StanKabiny k) => k.Poz(I("ICS_SUWAK")) < 3;

    /// <summary>Przycisk na wolancie z wtyczką mikrofonu w gnieździe nadaje przez interkom.</summary>
    public static bool MowiInterkomem(StanKabiny k, string strona) => k.Wl(I("WOLANT_PRZYCISK_" + strona)) && k.Wl(I("WTYK_MIC_" + strona)) && NaInterkomie(k, strona);

    /// <summary>Głośność słuchawek pilota: pokrętło na pulpicie × skrzynka na burcie × wtyczka.</summary>
    public static float GlosnoscPilota(StanKabiny k, string strona) => k.W[I(strona == "L" ? "ICS_1" : "ICS_2")] * k.W[I("STACJA_" + strona)] * 2 * Sluchawki(k, strona);

    public const float SwiatloDim = 0.25f;   // jasność położeń DIM (zgadnięta)

    /// <summary>Światło zewnętrzne nr 1–8 (pulpit 18) za swoimi wyłącznikami: 0 zgaszone, SwiatloDim albo 1; ujemne = błyska z tą jasnością.
    /// Sekcji (3) i szyku (5) mają własną jasność, a przełącznik 4 świeci nimi stale, gasi je albo błyska (podział zgadnięty).
    /// Reflektory lądowania: 1 = przełącznik na DOWN (wysunięcie liczy Gra/SwiatlaZewnetrzne.cs).</summary>
    public static float Swiatlo(StanKabiny k, int nr)
    {
        int i = I("SWIATLA_" + nr), p = k.Poz(i);
        if (nr <= 2) return p == 2 && k.Wl(i) && k.Wl(I("BEZP_REFL")) ? 1 : 0;
        if (!k.Wl(I("BEZP_SWIATLA"))) return 0;
        if (nr == 6) return p == 1 ? 1 : 0;
        float j = nr == 4 || p == 1 ? 0 : p == 0 ? 1 : SwiatloDim;
        return nr is 3 or 5 ? k.Poz(I("SWIATLA_4")) switch { 0 => j, 2 => -j, _ => 0 } : j;
    }

    /// <summary>Słuchawki pilota (strona L/P) w gnieździe: 1 albo 0.</summary>
    public static float Sluchawki(StanKabiny k, string strona) => k.Wl(I("WTYK_TEL_" + strona)) ? 1 : 0;
}
