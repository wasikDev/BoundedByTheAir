// Elementy do awarii z katalogu (sekcja F): gaśnice, ogień do gaszenia, korba klap, pompy ręczne (paliwo, zęza), przeciek,
// zrzut paliwa i rozcieńczanie oparów CO₂ u mechanika, odladzacze skrzydeł, skrzynka lamp zapasowych radia.
// Miejsca wg AN 01-35ED-1 rozdz. IV (gaśnice, korba na grodzi 20, rys. 29, 40, 42); bryły tych elementów tworzy gra (Gra/KokpitAwarie.cs).
namespace Mariner.Sim;

public static partial class Kabina
{
    static void DodajAwarie()
    {
        int od = Def.Count;
        for (int i = 0; i < 4; i++)
            P($"GASNICA_{i + 1}", $"Gaśnica CO₂ — {Systemy.NazwyGasnic[i]}", 0, "w uchwycie", "ZDJĘTA (w ręku)");
        M("OGIEN", "Ogień — gaś (trzymaj, z gaśnicą zdjętą z uchwytu)");
        M("PRZECIEK", "Przeciek w dnie — uszczelniaj (trzymaj ok. 25 s)");
        P("ZEZA_WYBOR", "Zawór pompy zęzowej (przedział)", 0, "OFF", "1 dziobowy", "2 kabina", "3 środkowy", "4 tylny", "5 ogonowy");
        M("ZEZA_POMPA", "Ręczna pompa zęzowa — trzymaj, żeby pompować");
        M("POMPA_PAL_RECZNA", "Awaryjna ręczna pompa paliwa (rys. 29) — trzymaj; działa przy zaworze krzyżowym CROSSOVER");
        P("KLAPY_KORBA", "Ręczna korba klap (grodź 20, rys. 41)", 0, "w uchwycie", "w przekładni — OPUSZCZANIE", "w przekładni — PODNOSZENIE");
        M("KLAPY_KORBA_KREC", "Korba klap — kręć (trzymaj; przełącznik klap na pulpicie OFF)");
        P("FE_ZRZUT_OSL_SR", "Osłona FUEL JETTISON — zbiornik środkowy", 0, "zamknięta", "podniesiona");
        P("FE_ZRZUT_SR", "FUEL JETTISON CENTER — zrzut paliwa, zbiornik kadłubowy środkowy (tablica 36)", 0, "OFF", "ON");
        P("FE_ZRZUT_OSL_TYL", "Osłona FUEL JETTISON — zbiornik tylny", 0, "zamknięta", "podniesiona");
        P("FE_ZRZUT_TYL", "FUEL JETTISON AFTER HULL — zrzut paliwa, zbiornik kadłubowy tylny (tablica 36)", 0, "OFF", "ON");
        Def[I("FE_ZRZUT_SR")].Oslona = "FE_ZRZUT_OSL_SR"; Def[I("FE_ZRZUT_TYL")].Oslona = "FE_ZRZUT_OSL_TYL";
        P("FE_CO2", "Rozcieńczanie oparów CO₂ w przedziałach zbiorników — rączka (rys. 40)", 0, "wsunięta", "POCIĄGNIĘTA (CO₂ w przedziałach)");
        P("FE_ODLODZ_SKRZ", "DE-ICER — odladzacze skrzydeł i usterzenia (tablica 17)", 0, "OFF", "ON");
        P("WLAZ_53", "Drzwi na schodki do kuchni (lewa burta, za stołem nawigatora)", 0, "ZAMKNIĘTE", "OTWARTE");
        M("RADIO_LAMPY", "Skrzynka lamp zapasowych — wymień lampę (trzymaj; urządzenie wyłączone)");
        // kuchnia (Sim/Kuchnia.cs, Gra/KuchniaGra.cs); naczynia i racje: jedno kliknięcie idzie do hosta jako polecenie, stan pokazuje telemetria
        string[] palnik = { "OFF", "LOW — trzyma ciepło", "MEDIUM — gotuje", "HIGH — gotuje szybko" };
        P("KU_PALNIK_1", "Palnik z imbrykiem (kuchenka, MAIN BUS 4)", 0, palnik);
        P("KU_PALNIK_2", "Palnik z garnkiem (kuchenka, MAIN BUS 4)", 0, palnik);
        M("KU_IMBRYK", "Imbryk z kawą (kuchnia)");
        M("KU_GARNEK", "Garnek z gulaszem (kuchnia)");
        M("KU_RACJE", "Racje — czekolada (kuchnia, półka)");
        for (int i = od; i < Def.Count; i++)
        {
            var d = Def[i];
            d.Stanowisko = d.Id.StartsWith("FE_") ? "mechanik" : d.Id.StartsWith("RADIO_") ? "radio" : "wyposażenie";
        }
    }
}
