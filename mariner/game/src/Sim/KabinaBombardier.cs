// Stanowisko bombardiera w dziobie — elementy klikalne. Źródło: AN 01-35ED-1, rys. 45 (skrzynka rozdzielcza nad drzwiami wręgi 5),
// rys. 46 (tablica bomb, interwałomierz, dźwignia zamków), rys. 47 (tablica przyrządów) i rozdz. V par. 1c–1g (kolejność zrzutu).
// Model: STATION_BOMBARDIER.glb (tools/models/dziob_bombardiera.py), węzły PIV_BOM_*. Działanie: SystemyBombardier.cs.
using System;

namespace Mariner.Sim;

public static partial class Kabina
{
    /// <summary>Duża tarcza interwałomierza: odstęp bomb w stopach przy kolejnych kreskach co 30° (podziałka z modelu, zgadnięta).</summary>
    public static readonly float[] OdstepyBomb = { 20, 40, 60, 80, 100, 150, 200, 250, 300, 400, 500 };
    public const int MaxLiczbaBomb = 50;

    /// <summary>Odstęp bomb [ft] z położenia dużej tarczy 0..10.</summary>
    public static float OdstepBomb(float v)
    {
        int i = Math.Clamp((int)v, 0, OdstepyBomb.Length - 2);
        return OdstepyBomb[i] + (OdstepyBomb[i + 1] - OdstepyBomb[i]) * Math.Clamp(v - i, 0, 1);
    }

    static void DodajBombardiera()
    {
        int od = Def.Count;
        // ---- tablica bomb (rys. 46) ----
        P("BOM_WSKAZNIKI", "Lampki tablicy bomb (rys. 46-2)", 0, "ON", "DIM (przyciemnione)", "TEST (świecą wszystkie)");
        string[] szyny = { "lewa komora, zewnętrzna", "lewa komora, wewnętrzna", "prawa komora, wewnętrzna", "prawa komora, zewnętrzna" };
        for (int i = 0; i < 4; i++) P($"BOM_SZYNA_{i + 1}", $"Wybór szyny bomb: {szyny[i]} (rys. 46-21)", 0, "OFF", "ON");
        P("BOM_GLOWNY", "MASTER — wyłącznik główny tablicy bomb (rys. 46-5)", 0, "OFF", "ON");
        P("BOM_RECZNY_OSL", "Osłona wyłącznika zrzutu ręcznego", 0, "zamknięta", "podniesiona");
        P("BOM_RECZNY", "Zrzut RĘCZNY — kluczem zrzutu (rys. 46-6)", 0, "OFF", "ON");
        P("BOM_AUTOMAT_OSL", "Osłona wyłącznika zrzutu automatycznego", 0, "zamknięta", "podniesiona");
        P("BOM_AUTOMAT", "Zrzut AUTOMATYCZNY — z celownika (rys. 46-7)", 0, "OFF", "ON");
        foreach (var (s, n) in new[] { ("L", "lewej"), ("P", "prawej") })
        {
            P($"BOM_DRZWI_{s}", $"Drzwi {n} komory bombowej (rys. 46-8)", 1, "CLOSE (trzymaj)", "stoją", "OPEN");
            Def[^1].Sprezyna = 0; Def[^1].SprezynaDo = 1;
        }
        P("BOM_STABILIZATOR", "Stabilizator celownika — zasilanie (rys. 46-17)", 0, "OFF", "ON");
        C("BOM_SWIATLO_TABLICY", "Podświetlenie tablicy bomb (rys. 46-18)", 0, 1, 0, WlWyl);
        M("BOM_SALWA", "ZRZUT AWARYJNY — przycisk w rurce, wszystkie bomby naraz, UZBROJONE (rys. 46-10)");
        P("BOM_ZAPALNIKI", "Zapalniki bomb (rys. 46-15)", 0, "SAFE", "NOSE & TAIL (uzbrojone)");
        P("BOM_GNIAZDO", "Gniazdo użytkowe bombardiera (rys. 46-14)", 0, "OFF", "ON");
        M("BOM_KLUCZ", "Klucz zrzutu na przewodzie (firing key, rys. 46-11): 1. naciśnięcie otwiera drzwi, następne zrzuca");
        // ---- dźwignia zamków i interwałomierz ----
        P("BOM_ZAMKI", "Zamki szyn bombowych (rys. 46-23)", 0, "LOCK (zablokowane)", "UNLOCK (dźwignia w górę)");
        P("BOM_SELECT_TRAIN", "Interwałomierz (rys. 46-24)", 0, "TRAIN (seria)", "SELECT (po jednej)");
        C("BOM_LICZBA", "Interwałomierz — liczba bomb w serii", 0, MaxLiczbaBomb, 2, v => $"{MathF.Round(v):F0}");
        C("BOM_ODSTEP", "Interwałomierz — odstęp bomb w serii", 0, 10, 0, v => $"{OdstepBomb(v):F0} ft");
        // ---- tablica przyrządów (rys. 47) ----
        C("BOM_CISNIENIE", "Wysokościomierz bombardiera — nastawa ciśnienia (rys. 47-3)", 28.5f, 31.0f, 29.92f, v => $"{v:F2} inHg");
        C("BOM_SWIATLO_PRZYRZADOW", "Podświetlenie tablicy przyrządów (rys. 47-6)", 0, 1, 0, WlWyl);
        P("BOM_REFLEKTOREK", "Reflektorek bombardiera (rys. 47-5)", 0, "OFF", "ON");
        P("BOM_TERMOMETR", "Termometr powietrza — wyłącznik (rys. 47-4)", 1, "OFF", "ON");
        // ---- skrzynka nad drzwiami (rys. 45) i interkom ----
        P("BOM_JB_SWIATLO", "Lampa przedziału bombardiera (rys. 45)", 0, "OFF", "ON");
        P("BOM_JB_WIEZYCZKA", "Zasilanie wieżyczki dziobowej (rys. 45)", 1, "OFF", "ON");
        P("BOM_JB_GNIAZDO", "Gniazdo użytkowe nad drzwiami (rys. 45)", 0, "OFF", "ON");
        C("BOM_GLOSNOSC", "Interkom bombardiera — głośność", 0, 1, 0.6f, Proc);
        M("BOM_IC_PRZYCISK", "Interkom bombardiera — przycisk wywołania (brzęczyk u załogi)");   // guzik pod pokrętłem głośności (rys. 45)
        for (int i = od; i < Def.Count; i++)
        {
            Def[i].Stanowisko = "bombardier";
            Def[i].Nieaktywny = Def[i].Id is "BOM_GNIAZDO" or "BOM_JB_GNIAZDO" or "BOM_JB_WIEZYCZKA";
        }
        Def[I("BOM_RECZNY")].Oslona = "BOM_RECZNY_OSL"; Def[I("BOM_AUTOMAT")].Oslona = "BOM_AUTOMAT_OSL";
    }
}
