// Start misji z zimnego samolotu („cold & dark”, prośba użytkownika 2026-12-13): wszystko wyłączone, załoga przeklikuje
// rozruch wg AN 01-35ED-1 sekcja II ust. 2 (przegląd przed rozruchem, agregat) i ust. 4 (rozruch silników).
// Wyłączniki automatyczne (pulpit 12 i 25, tablica obwodów mechanika) zostają wciśnięte — w samolocie się ich nie wyciąga,
// wyłącza się przełączniki. Mechanik komputerowy (nikt przy tablicy) na polecenie rozruchu (U) sam przygotowuje swoją tablicę.
using System;

namespace Mariner.Sim;

public partial class Systemy
{
    /// <summary>Zimny i ciemny samolot na wodzie: akumulatory odłączone, szyna martwa, paliwo zamknięte, radio, radar i kompas wyłączone.</summary>
    public void ZimnyCiemny(Samolot s)
    {
        ZimnyStart(s);
        zimne.Clear(); zapisujZimne = true;
        // pilot: zapłon OFF (ZimnyStart), podświetlenie zgaszone, klapy OFF, przepustnice na IDLE
        Z("PRZEP_L", 0.05f); Z("PRZEP_P", 0.05f); Z("KLAPY", 1);
        // mechanik: AN „przed włączeniem akumulatora upewnić się, że pozostałe wyłączniki szyny głównej są OFF”
        foreach (var S in new[] { "L", "P" })
        {
            Z($"FE_MIES_{S}", 2); Z($"FE_BOOST_{S}", 0); Z($"FE_PAL_SIL_{S}", 0); Z($"FE_ZBIORNIK_{S}", 1);
            Z($"FE_GEN_{S}", 0); Z($"FE_POLE_{S}", 0); Z($"FE_SMIG_{S}", 0); Z($"FE_TOL_{S}", 0);
            Z($"FE_OSLONY_{S}", 1); Z($"FE_CHLODN_{S}", 1); Z($"FE_SPR_{S}", 0); Z($"FE_POW_{S}", 0);
        }
        Z("FE_AKU", 0); Z("FE_GEN_POM", 0); Z("FE_INWERTER", 0); Z("FE_INWERTER_WYB", 0); Z("FE_RADIO", 0);
        for (int i = 1; i <= 12; i++) Z($"FE_SZYNA_{i}", 0);
        Z("FE_PAL_KADL", 0); Z("FE_PAL_KRZYZ", 0); Z("FE_PAL_APU", 0); Z("FE_APU_ZAP", 0);
        Z("FE_TGAZ", 0); Z("FE_TAPU", 0); Z("FE_TPOW", 0); Z("FE_VOLT", 0);
        // radio: wszystkie odbiorniki, radionamiernik i nadajnik wyłączone
        foreach (var r in Radio.Odbiorniki) Z($"RAX_{r}_WL", 1);
        Z("DZ_ZAS", 0); Z("GO9_ZAS", 0); Z("GO9_WN", 0); Z("LM7_ZAS", 0); Z("RADIO_ANTENA_WL", 0);
        // radar i nawigator
        Z("RADAR_ZAS", 0); Z("RADAR_NAD", 0); Z("RADAR_ANT", 0);
        Z("NAV_KOMPAS_ZAS", 0);
        zapisujZimne = false;
        // stan instalacji: nic się nie kręci i nie grzeje
        Napiecie = 0; NapAku = 0; Podcisnienie = 0; OlejAp = 0; ApWlaczony = false;
        RadarGrzanie = 0; Go9Grzanie = 0; Go9PradAnody = 0; Go9PradAnteny = 0;
        for (int i = 0; i < 3; i++) { PradGen[i] = 0; NapGen[i] = 0; }
        PradAku = 0;
        for (int i = 0; i < 2; i++) { Pradnica[i] = false; Rozruch[i] = 0; TempGlowic[i] = 27; TempOleju[i] = 27; Oslony[i] = 1; }
        ApuTempOleju = 27; ApuTempGlowic = 27;
        // żyroskopy stoją: wskazania leżą przechylone, dopóki podciśnienie ich nie rozkręci
        ZyroPrze = 0.35; ZyroPoch = -0.15; ZyroPrzeAp = ZyroPochAp = 0;
    }

    // elementy, które ZimnyCiemny przestawił — Gotowy() przywraca im położenie domyślne (reszta kabiny zostaje, jak ją ustawiła załoga)
    readonly System.Collections.Generic.HashSet<int> zimne = new();
    bool zapisujZimne;
    void Z(string id, float v) { if (zapisujZimne) zimne.Add(Kabina.I(id)); K.Ustaw(Kabina.I(id), v); }

    /// <summary>Szybki start (testy, F2/F3, --start=gotowy/powietrze): silniki pracują, instalacje włączone jak przed zimnym startem.</summary>
    public void Gotowy(Samolot s, bool powietrze)
    {
        foreach (int i in zimne) K.Ustaw(i, Kabina.Def[i].Domyslna);
        zimne.Clear();
        foreach (var id in new[] { "FE_AKU", "FE_INWERTER", "FE_RADIO", "NAV_KOMPAS_ZAS", "RADAR_ANT" }) K.Ustaw(Kabina.I(id), Kabina.Def[Kabina.I(id)].Domyslna);
        for (int i = 1; i <= 12; i++) K.Ustaw(Kabina.I($"FE_SZYNA_{i}"), Kabina.Def[Kabina.I($"FE_SZYNA_{i}")].Domyslna);
        PoUstawieniu(s, powietrze);
        Napiecie = 28;
    }

    bool apuDoRozruchu;   // agregat włączył mechanik komputerowy: wyłączy go, gdy oba silniki pracują

    /// <summary>Czy silnik da się uruchomić na HULL TANK (pompa przetłaczająca sprawna, w kadłubie jest paliwo).</summary>
    bool MoznaZKadluba(int i) => Pz("FE_PAL_KADL") is > 0 and var k && ZbiornikGal[1 + k] > 5 && W("FE_SZYNA_3")
        && !Awarie.Contains(i == 0 ? Awaria.PompaPrzetlL : Awaria.PompaPrzetlP);

    /// <summary>Mechanik komputerowy przygotowuje swoją tablicę do rozruchu (zimny samolot). Zwraca opis tego, co przełączył, albo "".</summary>
    string PrzygotujTabliceAI(int i)
    {
        string S = i == 0 ? "L" : "P";
        var zrobione = new System.Collections.Generic.List<string>();
        if (!W("FE_AKU")) { U("FE_AKU", 1); zrobione.Add("akumulatory ON"); }
        if (NapGen[0] < 25 && NapGen[1] < 25 && !(ApuPracuje && W("FE_GEN_POM")) && ZbiornikGal[2] > 0.5)
        {   // z akumulatorów rozrusznik nie obróci silnika: agregat (linkę ciągnie ktoś z załogi, bez losowania)
            U("FE_APU_ZAP", 1); U("FE_PAL_APU", 1); U("FE_GEN_POM", 1);
            ApuPracuje = true; ApuObr = 1; apuDoRozruchu = true;
            zrobione.Add("agregat");
        }
        bool szyny = false;
        foreach (int n in new[] { 1, 2, 3, 4, 5, 6 }) if (!W($"FE_SZYNA_{n}")) { U($"FE_SZYNA_{n}", 1); szyny = true; }
        if (!W("FE_SZYNA_8")) { U("FE_SZYNA_8", 1); szyny = true; }   // oświetlenie przedziałów (bez niego w środku ciemno)
        if (szyny) zrobione.Add("szyny 1–6 i 8");
        if (!W("FE_RADIO")) { U("FE_RADIO", 1); zrobione.Add("RADIO POWER"); }   // od pulpitu PBM-3D piloci nie mają własnego wyłącznika radia (ATA, ARA, IFF)
        if (Pogoda.Ciemno(Zegar) && Pz("FE_POKRETLO_37") != 1)
        {   // po zmroku: przedziały przyciemnione (DIM; RED dawał całe wnętrze na czerwono), podświetlenie tablicy i lampka mechanika (jasności zgadnięte)
            U("FE_POKRETLO_37", 1);
            if (K.Wart(Kabina.I("FE_PODSW_1")) < 0.3f) U("FE_PODSW_1", 0.5f);
            foreach (var g in new[] { "A", "B", "C" }) if (K.Wart(Kabina.I($"FE_LAMPY_{g}")) < 0.3f) U($"FE_LAMPY_{g}", 0.5f);
            if (Pz("FE_LAMPA") == 0) U("FE_LAMPA", 1);
            zrobione.Add("światło nocne");
        }
        if (!W("FE_INWERTER")) { U("FE_INWERTER", 1); zrobione.Add("przetwornica"); }
        if (Pz("FE_PAL_KADL") == 0) U("FE_PAL_KADL", 1);
        if (Pz($"FE_ZBIORNIK_{S}") == 1) U($"FE_ZBIORNIK_{S}", 2);
        if (Pz($"FE_PAL_SIL_{S}") is 0 or 3 or 4) { U($"FE_PAL_SIL_{S}", MoznaZKadluba(i) ? 2 : 1); zrobione.Add(MoznaZKadluba(i) ? "paliwo HULL TANK" : "paliwo SERVICE TANK"); }
        if (Pz($"FE_BOOST_{S}") == 0) U($"FE_BOOST_{S}", 1);
        if (!W($"FE_SMIG_{S}")) U($"FE_SMIG_{S}", 1);
        if (!W($"FE_POLE_{S}")) U($"FE_POLE_{S}", 1);
        if (!W($"FE_GEN_{S}")) U($"FE_GEN_{S}", 1);
        return zrobione.Count == 0 ? "" : string.Join(", ", zrobione);
    }
}
