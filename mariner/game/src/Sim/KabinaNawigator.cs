// Stanowisko nawigatora — elementy klikalne. Model: STATION_NAV.glb (GPT NAWIGATOR v10 po porządkach v10):
// stół przy lewej burcie (rys. 51), tablica z wysokościomierzem, prędkościomierzem, zegarem i wskaźnikiem kompasu
// zdalnego (z nastawą deklinacji i aretażem), kompas nawigatora D-12 na stole, trzy lampki na wysięgnikach,
// szuflada na mapy i drzwiczki szafki 17.
using System;

namespace Mariner.Sim;

public static partial class Kabina
{
    static void DodajNawigatora()
    {
        int od = Def.Count;
        C("NAV_SWIATLO_STOL", "Oświetlenie stołu nawigatora (TABLE)", 0, 1, 0, Proc);
        C("NAV_SWIATLO_PANEL", "Oświetlenie tablicy nawigatora (PANEL)", 0, 1, 0, Proc);
        C("NAV_SWIATLO_KOMPAS", "Podświetlenie kompasu (COMPASS)", 0, 1, 0, Proc);
        P("NAV_KOMPAS_ZAS", "Kompas zdalny — wzmacniacz", 1, "OFF", "ON");
        P("NAV_KOMPAS_ARETAZ", "Kompas zdalny — aretaż (zablokowanie wskazania)", 0, "wolny", "zablokowany");
        C("NAV_DEKLINACJA", "Kompas zdalny — nastawa deklinacji", -30, 30, 0, v => v >= 0 ? $"{v:F0}° E" : $"{-v:F0}° W");
        C("NAV_D12_PIERSCIEN", "Kompas D-12 — pierścień kursowy", 0, 359.9f, 0, v => $"kurs zadany {v:000}°");
        P("NAV_SZUFLADA", "Szuflada na mapy", 0, "zamknięta", "otwarta");
        P("NAV_DRZWICZKI", "Drzwiczki szafki (rys. 2 poz. 17)", 0, "zamknięte", "otwarte");
        for (int i = od; i < Def.Count; i++) Def[i].Stanowisko = "nawigator";
    }
}
