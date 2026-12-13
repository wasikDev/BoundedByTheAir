// Stanowisko mechanika pokładowego (flight engineer) — elementy klikalne. Źródło: AN 01-35ED-1, rys. 24 (kwadrant mieszanki,
// powietrza gaźnika i sprężarki), rys. 25 (dźwignie przepustnic i obrotów pod sufitem — te same co u pilotów),
// rys. 26 (zawory paliwa), rys. 27 (tablica przyrządów), rys. 28 (tablica przełączników). Numery w nawiasach = numery z rysunków.
// Model: STATION_FE.glb (GPT MECHANIK v26 po porządkach v10); węzły PIV_FE_* odpowiadają numerom rysunków.
// Elementy oznaczone jako nieaktywne tylko się przełączają (brak działania w grze na razie).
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
            // ---- tablica przełączników (rys. 28) ----
            M($"FE_ROZR_{s}", $"Rozrusznik silnika {n} — START I SPRZĘGNIĘCIE (rys. 28-{(s == "L" ? 1 : 7)})");
            M($"FE_POMPKA_{s}", $"Pompka rozruchowa (primer) silnika {n} (rys. 28-{(s == "L" ? 2 : 6)})");
            M($"FE_ROZRZ_{s}", $"Rozrzedzanie oleju silnika {n} (rys. 28-{(s == "L" ? 3 : 5)})");
            P($"FE_BOOST_{s}", $"Pompa paliwa w zbiorniku skrzydła {(s == "L" ? "lewego" : "prawego")} (rys. 28-4)", 1, "OFF", "NORMAL", "EMERGENCY");
            P($"FE_OSLONY_{s}", $"Klapy osłony silnika {n} (rys. 28-{(s == "L" ? 10 : 27)})", 1, "CLOSE", "OFF (stoją)", "OPEN");
            P($"FE_CHLODN_{s}", $"Klapy chłodnicy oleju silnika {n} (rys. 28-{(s == "L" ? 11 : 26)})", 1, "CLOSE", "AUTO", "OPEN");
            P($"FE_POLE_{s}", $"Wzbudzenie prądnicy {n} (rys. 28-{(s == "L" ? 13 : 30)})", 1, "OFF", "ON");
            P($"FE_GEN_{s}", $"Prądnica {n} do szyny (rys. 28-{(s == "L" ? 14 : 31)})", 1, "OFF", "ON");
            P($"FE_SMIG_{s}", $"Zasilanie śmigła {n} (rys. 28-34)", 1, "OFF", "ON");
            P($"FE_ZBIORNIK_{s}", $"Przełącznik zbiornika skrzydła {(s == "L" ? "lewego" : "prawego")} (rys. 28-36)", 2, "MANUAL (trzymaj)", "OFF", "AUTOMATIC");
            P($"FE_PAL_SIL_{s}", $"Zawór paliwa silnika {n} (rys. 26-5)", 1, "OFF", "SERVICE TANK", "HULL TANK", "BOMB BAY TANK", "DRAIN WING TANK");
            P($"FE_TOL_{s}", $"Termometr oleju silnika {n} — wyłącznik (rys. 27-{(s == "L" ? 4 : 17)})", 1, "OFF", "ON");
        }
        P("FE_GEN_POM", "Prądnica agregatu do szyny (rys. 28-12)", 0, "OFF", "ON");
        P("FE_AKU", "Akumulatory do szyny (rys. 28-29)", 1, "OFF", "ON");
        P("FE_VOLT", "Przełącznik woltomierza (rys. 28-32)", 1, "BATTERY", "MAIN BUS", "L GEN", "R GEN", "AUX GEN");
        string[] szyna = { "silniki osłon", "silniki klap chłodnic oleju", "pompy przetłaczające paliwo", "rozruszniki",
                           "pompki rozruchowe i rozrzedzanie oleju", "pompy paliwa w skrzydłach", "ogrzewanie kabiny", "oświetlenie przedziałów",
                           "wentylatory", "radar (zasilanie)", "nadajniki (zasilanie)", "kuchenka" };
        for (int i = 0; i < 12; i++) P($"FE_SZYNA_{i + 1}", $"Wyłącznik szyny głównej: {szyna[i]} (rys. 28-15)", 1, "OFF", "ON");
        P("FE_RADIO", "Zasilanie radia (rys. 28-16)", 1, "OFF", "ON");
        P("FE_GNIAZDO", "Gniazdo użytkowe (rys. 28-18)", 0, "OFF", "ON");
        P("FE_ODLODZ_SMIG", "Odladzanie śmigieł (rys. 28-18)", 0, "OFF", "ON");
        C("FE_ODLODZ_REO", "Opornik odladzania (rys. 28-19)", 0, 1, 0, WlWyl);
        P("FE_INWERTER_WYB", "Wybór przetwornicy (rys. 28-20)", 0, "MAIN", "SPARE");
        P("FE_APU_ZAP", "Zapłon agregatu prądotwórczego (rys. 28-21)", 0, "OFF", "ON");
        P("FE_INWERTER", "Przetwornica prądu zmiennego (rys. 28-35)", 1, "OFF", "ON");
        P("FE_POKRETLO_37", "Przełącznik oświetlenia (przeznaczenie przypuszczalne)", 0, "1", "2", "3", "4");
        // nazwy z listy wyłączników obwodów w AN 01-35ED-1 (start, noc); przypisanie do miejsc na tablicy przypuszczalne
        string[] obw = { "falownik", "klapy osłon silników", "przekaźnik rozruszników", "akumulator", "klapy skrzydeł",
            "prądnica pomocnicza", "zasilanie przodu kadłuba", "zasilanie śmigieł", "przetłaczanie paliwa", "paliwomierze",
            "przyrządy pilotów", "zasilanie radia", "zrzut flar", "oświetlenie tablic i reflektorki", "oświetlenie tablicy pilotów",
            "oświetlenie kabiny", "reflektory lądowania", "zasilanie skrzydła lewego", "zasilanie skrzydła prawego",
            "zasilanie tyłu kadłuba", "przyrządy nawigatora", "rezerwa", "rezerwa", "rezerwa" };
        for (int i = 1; i <= 14; i++) P($"FE_OBW_G{i}", $"Wyłącznik obwodu: {obw[i - 1]} (rys. 28-22)", 1, "OFF", "ON");
        for (int i = 1; i <= 10; i++) P($"FE_OBW_D{i}", $"Wyłącznik obwodu: {obw[13 + i]} (rys. 28-22)", 1, "OFF", "ON");
        // ---- zawory paliwa (rys. 26) ----
        P("FE_PAL_KADL", "Wybór zbiornika kadłubowego (rys. 26-2)", 1, "OFF", "FORWARD", "CENTER", "AFT");
        P("FE_PAL_KRZYZ", "Zawór krzyżowy paliwa (rys. 26-6)", 0, "OFF", "CROSSOVER", "DEFUEL HULL TANKS");
        P("FE_PAL_SPUST", "Spust osadnika i odstojników skrzydeł (rys. 26-3)", 0, "OFF", "DRAIN");
        P("FE_PAL_APU", "Zawór paliwa agregatu (rys. 26-4)", 0, "OFF", "ON");
        P("FE_PAL_GRZ", "Zawór paliwa nagrzewnicy (rys. 26-1)", 0, "OFF", "ON");
        // ---- tablica przyrządów (rys. 27) ----
        P("FE_TGAZ", "Termometr powietrza gaźnika — wyłącznik (rys. 27-11)", 1, "OFF", "ON");
        M("FE_TEST_PAL", "Test lampek niskiego poziomu paliwa (rys. 27-12)");
        C("FE_PODSW_1", "Podświetlenie tablicy mechanika (rys. 27-13)", 0, 1, 0, WlWyl);
        P("FE_TAPU", "Termometr oleju agregatu — wyłącznik (rys. 27-15)", 1, "OFF", "ON");
        P("FE_TPOW", "Termometr powietrza zewnętrznego — wyłącznik (rys. 27-19)", 1, "OFF", "ON");
        C("FE_PODSW_2", "Podświetlenie tablicy mechanika (rys. 27-24)", 0, 1, 0, WlWyl);
        // ---- agregat prądotwórczy na suficie przedziału oficerskiego (AN rys. 2 poz. 2) ----
        M("FE_APU_LINKA", "Agregat prądotwórczy — linka rozrusznika (pociągnij)");

        for (int i = od; i < Def.Count; i++)
        {
            var d = Def[i];
            d.Stanowisko = d.Id == "FE_APU_LINKA" ? "agregat" : "mechanik";
            d.Nieaktywny = d.Id is "FE_GNIAZDO" or "FE_ODLODZ_SMIG" or "FE_ODLODZ_REO" or "FE_INWERTER_WYB" or "FE_POKRETLO_37" or "FE_PAL_GRZ"
                           || d.Id.StartsWith("FE_OBW_") || d.Id.StartsWith("FE_ROZRZ_") || d.Id is "FE_SZYNA_7" or "FE_SZYNA_8" or "FE_SZYNA_9"
                           or "FE_SZYNA_12";
            if (d.Id.StartsWith("FE_ZBIORNIK_")) { d.Sprezyna = 0; d.SprezynaDo = 1; }
        }
    }
}
