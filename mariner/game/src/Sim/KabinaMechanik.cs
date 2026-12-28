// Stanowisko mechanika pokładowego (flight engineer) — elementy klikalne. Źródło: AN 01-35ED-1, rys. 24 (kwadrant mieszanki,
// powietrza gaźnika i sprężarki), rys. 25 (dźwignie przepustnic i obrotów pod sufitem — te same co u pilotów),
// rys. 26 (zawory paliwa). Numery w nawiasach = numery z rysunków.
// Tablica zegarów: instrukcja PBM-3D AN 01-35EE-1, rys. 16 (oznaczenia „tablica zegarów 1–28”); model TABLICA_ZEG3D.glb. Termometru gaźnika PBM-3D tam nie ma.
// Tablica elektryczna: instrukcja PBM-3D AN 01-35EE-1, rys. 15 (oznaczenia „tablica 1–36”); model TABLICA_EL3D.glb, węzły PIV_EL3D_nn.
// Na PBM-3D nie ma przełączników znanych z PBM-5: wzbudzenia prądnic, klap chłodnic oleju (zawór automatyczny) ani pomp w skrzydłach.
// Funkcje nieczytelnych pól MAIN BUS i bezpieczników są przypisane przez grę (spis: docs/STANOWISKO_MECHANIKA.md).
using System;

namespace Mariner.Sim;

public static partial class Kabina
{
    static void DodajMechanika()
    {
        int od = Def.Count;
        foreach (var (s, n) in new[] { ("L", "lewego"), ("P", "prawego") })
        {
            // ---- kwadrant silnikowy (rys. 24) ----
            P($"FE_MIES_{s}", $"Mieszanka silnika {n} (rys. 24-2)", 0, "AUTO RICH", "AUTO LEAN", "IDLE CUT-OFF");
            P($"FE_POW_{s}", $"Powietrze gaźnika silnika {n} (rys. 24-1)", 0, "DIRECT", "ALTERNATE (ciepłe, przy oblodzeniu)");
            P($"FE_SPR_{s}", $"Bieg sprężarki silnika {n} (rys. 24-3)", 0, "LOW", "HIGH (powyżej 11 500 ft)");
            // ---- tablica elektryczna (rys. 15 PBM-3D) ----
            bool l = s == "L";
            M($"FE_ROZR_{s}", $"STARTER–MESH — rozrusznik silnika {n}, trzymaj (tablica {(l ? 1 : 7)})");
            M($"FE_CEWKA_{s}", $"BOOSTER — cewka rozruchowa silnika {n}: mocniejsza iskra przy rozruchu, trzymaj (tablica {(l ? 2 : 6)})");
            M($"FE_POMPKA_{s}", $"PRIMER — pompka rozruchowa silnika {n} (tablica {(l ? 3 : 5)})");
            P($"FE_ROZRZ_OSL_{s}", $"Osłona OIL DILUTION silnika {n}", 0, "zamknięta", "podniesiona");
            M($"FE_ROZRZ_{s}", $"OIL DILUTION — rozrzedzanie oleju paliwem silnika {n}, trzymać krótko (tablica 4)");
            P($"FE_OSLONY_{s}", $"COWL FLAP — klapy osłony silnika {n} (tablica {(l ? 10 : 26)})", 1, "CLOSE", "OFF (stoją)", "OPEN");
            P($"FE_GEN_{s}", $"{(l ? "LEFT" : "RIGHT")} GEN. — prądnica silnika {n} (tablica {(l ? 13 : 27)})", 1, "OFF", "ON");
            P($"FE_SMIG_{s}", $"PROPELLER POWER — zasilanie śmigła {n} (tablica 32)", 1, "OFF", "ON");
            P($"FE_ZBIORNIK_{s}", $"{(l ? "LEFT" : "RIGHT")} WING TANK — dolewanie do skrzydła {(l ? "lewego" : "prawego")} (tablica {(l ? 18 : 33)})", 2, "MANUAL (trzymaj)", "OFF", "AUTOMATIC (od 175 gal)");
            P($"FE_PAL_SIL_{s}", $"Zawór paliwa silnika {n} (rys. 26-5)", 1, "OFF", "SERVICE TANK", "HULL TANK", "BOMB BAY TANK", "DRAIN WING TANK");
            P($"FE_TOL_{s}", $"Termometr oleju silnika {n} — wyłącznik (tablica zegarów {(s == "L" ? 4 : 21)})", 1, "OFF", "ON");
        }
        P("FE_GEN_POM", "AUX. GEN. — prądnica agregatu (tablica 12)", 0, "OFF", "ON");
        P("FE_AKU", "POWER BATTERY i AUX. BATTERY — oba akumulatory, wspólna klamra (tablica 28)", 1, "OFF", "ON");
        P("FE_VOLT", "VOLTMETER SELECTOR (tablica 14)", 5, "AUX. GEN.", "LEFT GEN.", "OFF", "RIGHT GEN.", "BATTERY", "MAIN BUS");
        for (int i = 0; i < 12; i++) P(SzynaGlowna[i].Id, $"MAIN BUS: {SzynaGlowna[i].Nazwa} (tablica 29, pole {i + 1})", 1, "OFF", "ON");
        P("FE_GNIAZDO", "UTILITY — gniazdo: kombinezony grzewcze i lampy ręczne (tablica 16)", 0, "OFF", "ON");
        C("FE_ODLODZ_REO", "ANTI-ICER — odladzanie śmigieł, wydatek (tablica 19)", 0, 1, 0, WlWyl);
        P("FE_PRZETL_START", "TRANSFER PUMP STARTER — pchnij w stronę skrzydła, do którego pompa ma dolewać (tablica 34)", 1, "LEFT", "puszczony", "RIGHT");
        P("FE_INWERTER", "INVERTER — przetwornica prądu zmiennego (tablica 30)", 1, "OFF", "ON");
        P("FE_OLEJ_APU", "AUX. POWER OIL HEATER — grzałka oleju agregatu (tablica 31)", 0, "OFF", "ON");
        P("FE_APU_ZAP", "AUX. IGNITION — zapłon agregatu prądotwórczego (tablica 21)", 0, "OFF", "ON");
        P("FE_POKRETLO_37", "FLOODLIGHT — oświetlenie przedziałów, tryb (tablica 20)", 0, "FULL (białe)", "DIM (przyciemnione)", "RED (nocne, czerwone)", "OFF");
        C("FE_PODSW_EL", "PANEL LIGHT — lampki pod daszkami tablicy elektrycznej (tablica 35)", 0, 1, 0, WlWyl);
        // Wyłączony albo wybity obwód odcina to, co zasila (Kabina.Obwody, SystemyMechanikObwody.cs)
        for (int n = 0; n < Obwody.Length; n++) P(IdObwodu(n), $"Wyłącznik obwodu {IdObwodu(n)[7..]}: {Obwody[n].Nazwa} (tablica 22)", 1, "OFF / WYBITY", "ON");
        // ---- zawory paliwa (rys. 26) ----
        P("FE_PAL_KADL", "Wybór zbiornika kadłubowego (rys. 26-2)", 1, "OFF", "FORWARD", "CENTER", "AFT");
        P("FE_PAL_KRZYZ", "Zawór krzyżowy paliwa (rys. 26-6)", 0, "OFF", "CROSSOVER", "DEFUEL HULL TANKS");
        P("FE_PAL_SPUST", "Spust osadnika i odstojników skrzydeł (rys. 26-3)", 0, "OFF", "DRAIN");
        P("FE_PAL_APU", "Zawór paliwa agregatu (rys. 26-4)", 0, "OFF", "ON");
        P("FE_PAL_GRZ", "Zawór paliwa nagrzewnicy dziobowej — paliwo ze zbiornika skrzydła P (rys. 26-1)", 0, "OFF", "ON");
        // ---- tablica zegarów (rys. 16 PBM-3D) ----
        P("FE_OLEJ_WYB", "OIL QTY — zbiornik oleju pokazywany na zegarze 8 (tablica zegarów 10)", 0, "LEFT ENGINE", "RIGHT ENGINE");
        P("FE_PAL_ZEG", "FUEL QTY — zbiornik paliwa pokazywany na zegarze (tablica zegarów 24)", 2, "L. WING", "R. WING", "HULL FWD", "HULL CENTER", "HULL AFT", "BOMB BAY L.", "BOMB BAY R.");
        M("FE_TEST_PAL", "Test lampek niskiego poziomu paliwa (tablica zegarów 12)");
        C("FE_PODSW_1", "PANEL LIGHT — lampki górnej połowy tablicy zegarów", 0, 1, 0, WlWyl);
        P("FE_TAPU", "Termometr oleju agregatu — wyłącznik (tablica zegarów 16)", 1, "OFF", "ON");
        P("FE_TPOW", "Termometr powietrza zewnętrznego — wyłącznik (tablica zegarów 14)", 1, "OFF", "ON");
        C("FE_PODSW_2", "PANEL LIGHT — lampki dolnej połowy tablicy zegarów (tablica zegarów 26)", 0, 1, 0, WlWyl);
        // ---- agregat prądotwórczy na suficie przedziału oficerskiego (AN rys. 2 poz. 2) ----
        M("FE_APU_LINKA", "Agregat prądotwórczy — linka rozrusznika (pociągnij)");

        for (int i = od; i < Def.Count; i++)
        {
            var d = Def[i];
            d.Stanowisko = d.Id == "FE_APU_LINKA" ? "agregat" : "mechanik";
            if (d.Id.StartsWith("FE_ZBIORNIK_")) { d.Sprezyna = 0; d.SprezynaDo = 1; }
            if (d.Id == "FE_PRZETL_START") d.SprezynaDo = 1;   // wraca do środka z obu stron
        }
        foreach (var s in new[] { "L", "P" }) Def[I($"FE_ROZRZ_{s}")].Oslona = $"FE_ROZRZ_OSL_{s}";
    }
}
