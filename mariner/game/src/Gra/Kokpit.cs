// Kabina pilotów w grze: wczytuje kokpit 1.0 (tablica, pulpit, kwadrant, trymery, ściany, fotele, stery;
// tools/models/kokpit_1_0.py, docs/STANDARD_WNETRZA.md), porusza przełącznikami, dźwigniami i wskazówkami według stanu kabiny i telemetrii,
// zapala lampki i światła, a celownik na środku ekranu wskazuje element pod wzrokiem (klikanie: Gra.cs).
// Układ współrzędnych modeli kabiny = układ modelu samolotu (X w prawo, Y od stępki, Z od nosa do tyłu).
// Skale tarcz są rysowane z tych samych wzorów, co kąty wskazówek niżej (tools/models/kokpit_1_0_tarcze.py) — zmieniać razem.
using System;
using System.Collections.Generic;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class Kokpit : Node3D
{
    public const string SciezkaKokpitu = "res://assets/kokpit/KOKPIT_1_0.glb";
    const float ZasiegDetalu = 14;   // [m] nity, kable i śruby kokpitu (KOKPIT_DETAL) rysowane tylko z bliska, jak detale stanowisk

    /// <summary>Osprzęt pulpitu, dźwignia drzwi komór i uchwyt zrzutu (tools/models/pulpit_osprzet.py, docs/PULPIT.md).</summary>
    public const string SciezkaPulpitu = "res://assets/kokpit/PULPIT.glb";

    /// <summary>Nowe części tablicy PBM-3D: tabliczki, lampy fluorescencyjne, blokada wyrzutników (tools/models/tablica_3d.py, docs/TABLICA.md).</summary>
    public const string SciezkaTablicy = "res://assets/kokpit/TABLICA.glb";
    /// <summary>Wolanty, pedały, burty, sufit i trymery PBM-3D (tools/models/boki_3d.py, docs/BOKI.md).</summary>
    public const string SciezkaBokow = "res://assets/kokpit/BOKI.glb";
    /// <summary>Wolanty pilotów z przyciskami interkomu, model GPT (tools/models/wolanty_gpt.py).</summary>
    public const string SciezkaWolantow = "res://assets/kokpit/WOLANTY.glb";

    /// <summary>Tabliczki z opisem przy przełącznikach pilotów (tools/models/nadruki_pilotow.py, docs/NADRUKI_PILOTOW.md).</summary>
    public const string SciezkaNadrukow = "res://assets/kokpit/NADRUKI_PILOTOW.glb";

    // ruch części: obrót wokół osi lokalnej (stopnie) albo przesuw wzdłuż osi lokalnej (m)
    record Ruch(string Wezel, Vector3 Os, bool Przesuw, float[] Wartosci, bool Dzwignia = false, float[]? WBok = null);   // Wartosci: dla stanów — kąt/przesuw każdego stanu; dla ciągłych — [przy Min, przy Max]; WBok — drugi kąt (oś Y) dźwigienki czterokierunkowej

    class ElWiz
    {
        public int Idx;
        public readonly List<(Node3D N, Transform3D T0, Ruch R)> Czesci = new();
        public Node3D? Kotwica;
        public readonly List<Node3D> Kotwice = new();   // dodatkowe miejsca chwytu (np. przepustnice mechanika pod sufitem)
        public readonly List<BrylaKlik> Bryly = new();   // siatki, w które można kliknąć (KokpitTrafienie.cs)
        public float Promien = 0.012f;
        public Vector3? Chwyt;   // dźwigienka: punkt celowania w połowie jej długości (układ kokpitu), nie na płycie
    }

    readonly List<ElWiz> elementy = new();
    readonly Dictionary<string, Node3D> wezly = new();
    readonly Dictionary<string, Transform3D> t0 = new();
    public bool Wczytany { get; private set; }

    static readonly Vector3 Z = new(0, 0, 1), X = new(1, 0, 0);
    static Ruch Rz(string w, params float[] k) => new(w, Z, false, k);
    static Ruch Rx(string w, params float[] k) => new(w, X, false, k);
    /// <summary>Dźwigienka pulpitu: w modelu stoi prosto (wzdłuż normalnej płyty), <paramref name="wGore"/> = wychylenia dla stanów
    /// w stopniach w górę od normalnej.</summary>
    static Ruch Dzw(string w, params float[] wGore) => new(w, X, false, Array.ConvertAll(wGore, a => -a), true);
    /// <summary>Dźwigienka leżąca w poziomie: wychylenia w stopniach w prawo od normalnej.</summary>
    static Ruch DzwBok(string w, params float[] wPrawo) => new(w, new Vector3(0, 1, 0), false, wPrawo, true);
    /// <summary>Przełącznik śmigła: w lewo DEC, w dół MANUAL, w górę AUTOMATIC, w prawo INC (kolejność stanów w Kabina.cs).</summary>
    static Ruch DzwKrzyz(string w) => new(w, X, false, new float[] { 0, 22, -22, 0 }, true, new float[] { -22, 0, 0, 22 });
    const float ChwytDzw = 0.012f;                             // [m] od osi: kursor na czubku dźwigienki trafia w nią przy każdym wychyleniu
    /// <summary>Klapka ochronna pulpitu: zawias u góry, otwiera się na 150°, bo przy 105° zasłaniała przełącznik oczom pilota.</summary>
    static Ruch Oslona(string w) => new(w, X, false, new float[] { 0, -150 });
    static Ruch Pz(string w, params float[] d) => new(w, Z, true, d);
    static Ruch Py(string w, params float[] d) => new(w, new Vector3(0, 1, 0), true, d);

    // ------------------------------------------------------------------ odwzorowanie elementów na węzły modelu
    static readonly Dictionary<string, (Ruch[] Ruchy, string Kotwica, float R)> Wiz = new()
    {
        // kąty = kreski na nadruku (tools/models/pulpit_osprzet.py); zmieniać razem
        ["ZAP_L"] = (new[] { Rz("PIV_PED_01_control_1", 0, -42, -82, -122) }, "", 0.012f),
        ["ZAP_P"] = (new[] { Rz("PIV_PED_01_control_2", 0, 42, 82, 122) }, "", 0.012f),
        ["ZAP_GL"] = (new[] { Pz("PIV_PED_01_pull", 0, 0.008f) }, "", 0.012f),
        ["ATA_KANAL"] = (new[] { Rz("PIV_PED_02_control_1", 60, 20, -20, -60) }, "", 0.012f),
        ["ATA_EMISJA"] = (new[] { Rz("PIV_PED_02_control_3", 45, 0, -45) }, "", 0.012f),
        ["ATA_ZAS"] = (new[] { Dzw("PIV_PED_02_power", -25, 25) }, "", 0.009f),
        ["FILTR"] = (new[] { Rz("PIV_PED_23_control", 45, 0, -45) }, "", 0.012f),
        ["TEST_PALIWA"] = (new[] { DzwBok("PIV_PED_24_control", 25, -25) }, "", 0.010f),
        ["ROZP_1"] = (new[] { Dzw("PIV_PED_04_control_1", 25, 0, -25) }, "", 0.009f),
        ["ROZP_2"] = (new[] { Dzw("PIV_PED_04_control_2", 25, 0, -25) }, "", 0.009f),
        ["ROZP_3"] = (new[] { Dzw("PIV_PED_04_control_3", 25, 0, -25) }, "", 0.009f),
        ["ROZP_4"] = (new[] { Dzw("PIV_PED_04_control_4", 25, 0, -25) }, "", 0.009f),
        ["WYCIER_L"] = (new[] { Dzw("PIV_PED_05_control_1", -25, 25) }, "", 0.009f),
        ["WYCIER_P"] = (new[] { Dzw("PIV_PED_05_control_2", -25, 25) }, "", 0.009f),
        ["KLUCZ_SYG"] = (new[] { Pz("PIV_PED_16_control", 0, -0.003f) }, "", 0.009f),
        ["SW_PRZYRZ"] = (new[] { Dzw("PIV_PED_06_control", -25, 25) }, "", 0.010f),
        ["SMIG_TRYB_L"] = (new[] { DzwKrzyz("PIV_PED_07_control") }, "", 0.011f),
        ["SMIG_BEZP_L"] = (new[] { Pz("PIV_PED_08_control", 0.006f, 0) }, "", 0.010f),
        ["CHOR_OSL_L"] = (new[] { Oslona("PIV_PED_17_guard_1") }, "", 0.010f),
        ["CHOR_L"] = (new[] { Pz("PIV_PED_17_control", 0, -0.003f) }, "", 0.008f),
        ["AP_BLOKADA"] = (new[] { Pz("PIV_PED_20_control", 0, 0.018f) }, "", 0.014f),
        ["PRZELICZNIK"] = (new[] { Rz("PIV_PED_19_control", 135, -135) }, "", 0.012f),
        ["PRZELICZNIK_WL"] = (new[] { DzwBok("PIV_PED_19_switch", -25, 25) }, "", 0.009f),
        ["FLARY_OSL_1"] = (new[] { Oslona("PIV_PED_22_guard_1") }, "", 0.009f),
        ["FLARY_1"] = (new[] { Dzw("PIV_PED_22_control_1", -40, 25) }, "", 0.007f),
        ["FLARY_OSL_2"] = (new[] { Oslona("PIV_PED_22_guard_2") }, "", 0.009f),
        ["FLARY_2"] = (new[] { Dzw("PIV_PED_22_control_2", -40, 25) }, "", 0.007f),
        ["BEZP_FLARY"] = (new[] { Pz("PIV_PED_25_control_1", 0.004f, 0) }, "", 0.009f),
        ["BEZP_PITOT_L"] = (new[] { Pz("PIV_PED_25_control_2", 0.004f, 0) }, "", 0.009f),
        ["BEZP_PITOT_P"] = (new[] { Pz("PIV_PED_25_control_3", 0.004f, 0) }, "", 0.009f),
        ["BEZP_TORPDIR"] = (new[] { Pz("PIV_PED_25_control_4", 0.004f, 0) }, "", 0.009f),
        ["BEZP_KLAPY"] = (new[] { Pz("PIV_PED_25_control_5", 0.004f, 0) }, "", 0.009f),
        ["CHOR_OSL_P"] = (new[] { Oslona("PIV_PED_21_guard_1") }, "", 0.010f),
        ["CHOR_P"] = (new[] { Pz("PIV_PED_21_control", 0, -0.003f) }, "", 0.008f),
        ["KLAPY"] = (new[] { Dzw("PIV_PED_26_control", 25, 0, -25) }, "", 0.012f),
        ["SMIG_TRYB_P"] = (new[] { DzwKrzyz("PIV_PED_27_control") }, "", 0.011f),
        ["SMIG_BEZP_P"] = (new[] { Pz("PIV_PED_28_control", 0.006f, 0) }, "", 0.010f),
        ["PODSW_DOL"] = (new[] { Rz("PIV_PED_09_control", 135, -135) }, "", 0.012f),
        ["PODSW_GORA"] = (new[] { Rz("PIV_PED_30_control", 135, -135) }, "", 0.012f),
        ["REFL_JASN_L"] = (new[] { Rz("PIV_PED_11_control", 135, -135) }, "", 0.012f),
        ["REFL_JASN_P"] = (new[] { Rz("PIV_PED_31_control", 135, -135) }, "", 0.012f),
        ["GNIAZDO_L"] = (new[] { Dzw("PIV_PED_10_switch_1", -25, 25) }, "", 0.009f),
        ["GNIAZDO_P"] = (new[] { Dzw("PIV_PED_10_switch_2", -25, 25) }, "", 0.009f),
        ["BEZP_REFL"] = (new[] { Dzw("PIV_PED_12_control_1", -25, 25) }, "", 0.009f),
        ["BEZP_SWIATLA"] = (new[] { Dzw("PIV_PED_12_control_2", -25, 25) }, "", 0.009f),
        ["BEZP_TABLICA"] = (new[] { Dzw("PIV_PED_12_control_3", -25, 25) }, "", 0.009f),
        ["BEZP_PRZYRZ"] = (new[] { Dzw("PIV_PED_12_control_4", -25, 25) }, "", 0.009f),
        ["BEZP_TORP"] = (new[] { Dzw("PIV_PED_12_control_5", -25, 25) }, "", 0.009f),
        ["AP"] = (new[] { Dzw("PIV_PED_29_control", -25, 25) }, "", 0.010f),
        ["KAMERA"] = (new[] { Dzw("PIV_PED_33_control", -25, 25) }, "", 0.009f),
        ["KLUCZ_TORP"] = (Array.Empty<Ruch>(), "PED_13", 0.014f),
        ["KLUCZ_BOMB"] = (Array.Empty<Ruch>(), "PED_32", 0.014f),
        ["TORP_OSL_1"] = (new[] { Oslona("PIV_PED_14_guard_1") }, "", 0.009f),
        ["TORP_1"] = (new[] { Dzw("PIV_PED_14_control_1", -40, 25) }, "", 0.007f),
        ["TORP_OSL_2"] = (new[] { Oslona("PIV_PED_14_guard_2") }, "", 0.009f),
        ["TORP_2"] = (new[] { Dzw("PIV_PED_14_control_2", -40, 25) }, "", 0.007f),
        ["ICS_1"] = (new[] { Rz("PIV_PED_15_control_1", 135, -135) }, "", 0.012f),
        ["ICS_2"] = (new[] { Rz("PIV_PED_15_control_2", 135, -135) }, "", 0.012f),
        ["ICS_SUWAK"] = (new[] { Py("PIV_PED_15_slide", 0, -0.0235f, -0.047f, -0.0705f) }, "", 0.014f),
        ["ODB_B"] = (new[] { DzwBok("PIV_PED_15_receiver", 25, -25) }, "", 0.009f),
        ["ICS_PRZYCISK"] = (new[] { Pz("PIV_PED_15_button", 0, -0.003f) }, "", 0.008f),
        ["TRYM_W"] = (new[] { Rz("PIV_TRIM_elev", -180, 180), Rz("PIV_SKALA_TRIM_elev", -90, 90) }, "", 0.05f),
        ["TRYM_L"] = (new[] { Rz("PIV_TRIM_ail", -180, 180) }, "", 0.04f),
        ["TRYM_K"] = (new[] { Rz("PIV_TRIM_rud", -180, 180), Rz("PIV_SKALA_TRIM_rud", -90, 90) }, "", 0.05f),
        ["PRZEP_L"] = (new[] { Rz("PIV_QUAD_throttle_L", 0, 50) }, "", 0.02f),
        ["PRZEP_P"] = (new[] { Rz("PIV_QUAD_throttle_R", 0, 50) }, "", 0.02f),
        ["OBR_L"] = (new[] { Rz("PIV_QUAD_prop_L", 0, 40) }, "", 0.016f),
        ["OBR_P"] = (new[] { Rz("PIV_QUAD_prop_R", 0, 40) }, "", 0.016f),
        ["TARCIE"] = (new[] { Rz("PIV_QUAD_friction", 0, 270) }, "", 0.016f),
        ["TARCIE_ZW"] = (new[] { Rz("PIV_QUAD_friction_release", 0, 45) }, "", 0.014f),
        ["ARA1_STROJ"] = (new[] { Rz("PIV_QUAD_ARA_1_selector", -90, 90) }, "", 0.014f),
        ["ARA1_A"] = (new[] { Rz("PIV_QUAD_ARA_1_aux_1", -90, 90) }, "", 0.010f),
        ["ARA1_B"] = (new[] { Rz("PIV_QUAD_ARA_1_aux_2", -45, 0, 45) }, "", 0.010f),
        ["ARA2_STROJ"] = (new[] { Rz("PIV_QUAD_ARA_2_selector", -90, 90) }, "", 0.014f),
        ["ARA2_A"] = (new[] { Rz("PIV_QUAD_ARA_2_aux_1", -90, 90) }, "", 0.010f),
        ["ARA2_B"] = (new[] { Rz("PIV_QUAD_ARA_2_aux_2", -45, 0, 45) }, "", 0.010f),
        ["ZEGAR"] = (new[] { Rz("PIV_INST_05_set", 0, -720) }, "", 0.008f),
        ["KURS_AP"] = (new[] { Rz("PIV_INST_06_course", 0, -359.9f) }, "", 0.010f),
        ["BARO_L"] = (new[] { Rz("PIV_INST_19_baro_knob", 0, -720) }, "", 0.009f),
        ["BARO_P"] = (new[] { Rz("PIV_INST_13_baro_knob", 0, -720) }, "", 0.009f),
        ["RA_PROG"] = (new[] { Rz("PIV_INST_20_knob", 135, -135) }, "", 0.016f),
        ["RA_ZAKRES"] = (new[] { Rz("PIV_INST_04_dial", 0, 180) }, "INST_04", 0.012f),
        ["AP_KLATKA_K"] = (new[] { Rz("PIV_INST_26_knob", 0, -90) }, "", 0.010f),
        ["AP_KLATKA_H"] = (new[] { Rz("PIV_INST_29_knob", 0, -90) }, "", 0.010f),
        ["AP_ZAWOR_1"] = (new[] { Rz("PIV_INST_27_knob_1", 0, -270) }, "", 0.010f),
        ["AP_ZAWOR_2"] = (new[] { Rz("PIV_INST_27_knob_2", 0, -270) }, "", 0.010f),
        ["AP_ZAWOR_3"] = (new[] { Rz("PIV_INST_27_knob_3", 0, -270) }, "", 0.010f),
        ["DRZWI_BOMB"] = (new[] { Rz("PIV_INST_22_dzwignia", 38, -38) }, "", 0.02f),
        ["RYGIEL_BOMB"] = (new[] { Dzw("PIV_TAB_18_1", -40, 40) }, "", 0.012f),
        ["RYGIEL_TORP"] = (new[] { Dzw("PIV_TAB_18_2", -40, 40) }, "", 0.012f),
        ["ZRZUT_AWAR"] = (new[] { Pz("PIV_INST_24_uchwyt", 0, 0.03f) }, "", 0.02f),
        ["REFL_L"] = (new[] { Rx("PIV_SPOT_L_switch", 20, -20) }, "", 0.010f),
        ["REFL_L_AZ"] = (new[] { Rz("PIV_SPOT_L_yaw", -60, 60) }, "SPOT_L_yaw_moving", 0.02f),
        ["REFL_L_EL"] = (new[] { new Ruch("PIV_SPOT_L_pitch", new Vector3(-1, 0, 0), false, new[] { -20f, 70f }) }, "SPOT_L_lens", 0.03f),
        ["STACJA_L"] = (new[] { Rz("PIV_ICS_GLOSN_L", 135, -135) }, "", 0.014f),
        ["TECZKA_L"] = (new[] { new Ruch("PIV_DATA_CASE_L_lid", new Vector3(-1, 0, 0), false, new[] { 0f, 100f }) }, "", 0.05f),
        ["REFL_P"] = (new[] { Rx("PIV_SPOT_R_switch", 20, -20) }, "", 0.010f),
        ["REFL_P_AZ"] = (new[] { Rz("PIV_SPOT_R_yaw", -60, 60) }, "SPOT_R_yaw_moving", 0.02f),
        ["REFL_P_EL"] = (new[] { new Ruch("PIV_SPOT_R_pitch", new Vector3(-1, 0, 0), false, new[] { -20f, 70f }) }, "SPOT_R_lens", 0.03f),
        ["STACJA_P"] = (new[] { Rz("PIV_ICS_GLOSN_P", 135, -135) }, "", 0.014f),
        ["TECZKA_P"] = (new[] { new Ruch("PIV_MAP_CASE_R_lid", new Vector3(-1, 0, 0), false, new[] { 0f, 100f }) }, "", 0.05f),
        ["IFF_OSL_1"] = (new[] { Rx("PIV_IFF_guard_1", 0, -100) }, "", 0.008f),
        ["IFF_1"] = (new[] { Rx("PIV_IFF_sw_1", 20, -20) }, "", 0.007f),
        ["IFF_OSL_2"] = (new[] { Rx("PIV_IFF_guard_2", 0, -100) }, "", 0.008f),
        ["IFF_2"] = (new[] { Rx("PIV_IFF_sw_2", 20, -20) }, "", 0.007f),
        ["IFF_OSL_3"] = (new[] { Rx("PIV_IFF_guard_3", 0, -100) }, "", 0.008f),
        ["IFF_3"] = (new[] { Rx("PIV_IFF_sw_3", 20, -20) }, "", 0.007f),
        ["IFF_TRYB"] = (new[] { Rz("PIV_IFF_mode", 0, 40, 80, 120) }, "", 0.012f),
    };

    // lampki: kulki świecące przy soczewkach z modelu
    readonly List<(MeshInstance3D M, StandardMaterial3D Mat)> lampki = new();
    MeshInstance3D? lRaCz, lRaBu, lRaZi;
    readonly MeshInstance3D?[] lPaliwo = new MeshInstance3D?[8];   // kolejność jak Systemy.LampkiPaliwa
    readonly MeshInstance3D?[] lSwiatla = new MeshInstance3D?[5];   // lampki podświetlenia: 3 nad płytą środkową, 2 przy zapłonie
    MeshInstance3D? lRecall;
    readonly MeshInstance3D?[] bezpSmigla = new MeshInstance3D?[2];
    SpotLight3D? uvL, uvP, reflL, reflP;
    OmniLight3D? podswDol, podswGora;
    /// <summary>Adaptacja oka z Swiat (1 dzień … 3,5 noc): lampy kabinowe świecą słabiej, gdy ekspozycja jest podbita.</summary>
    public float Adaptacja = 1;
    const float JasnoscFluor = 0.7f;   // lampy fluorescencyjne po włączeniu INSTRUMENT LIGHTS (część dawnej skali pokręteł, zgadnięta)
    /// <summary>Całe podbicie ekspozycji obrazu (noc × wnętrze kadłuba) — do znaków świecących, które mają wyglądać zawsze tak samo.</summary>
    public float Ekspozycja = 1;
    const float PoswiataUv = 0.22f;    // widzialny fiolet na blasze: lampa ma filtr, więc blachy prawie nie rozjaśnia (zgadnięta)
    /// <summary>Kolor × energia lamp kokpitu (UV, podświetlenie, reflektorki) — słabe odbicie w szybach od środka.</summary>
    public Vector3 SwiatloLamp;
    StandardMaterial3D? tarcze, swietlowki;
    readonly List<StandardMaterial3D> wskazowki = new();

    public void Zbuduj()
    {
        foreach (var sciezka in new[] { SciezkaKokpitu, SciezkaPulpitu, SciezkaTablicy, SciezkaBokow, SciezkaWolantow, SciezkaNadrukow })
        {
            if (!ResourceLoader.Exists(sciezka)) { GD.PrintErr("Kokpit: brak " + sciezka); continue; }
            var n = GD.Load<PackedScene>(sciezka).Instantiate<Node3D>();
            AddChild(n);
        }
        var stanowiska = WczytajStanowiska();
        WczytajWlazy();   // KokpitWlazy.cs
        ZbudujLampyRamion();   // KokpitLampki.cs — przed Zbieraj, żeby klosze były kotwicami kliku
        // guzik wywołania na skrzynce interkomu bombardiera jest w modelu w bryle zbiorczej (bez własnego węzła): kotwica 8,1 cm pod pokrętłem (w układzie spoczynkowym pivota) głośności
        // (tools/models/dziob_bombardiera.py: pokrętło T(0, 0.014), guzik T(0, −0.067); układ pivota: X = normalna płyty, Y = w górę)
        if (FindChild("PIV_BOM_GLOSNOSC", true, false) is Node3D glosn) glosn.GetParent().AddChild(new Node3D { Name = "KOTW_BOM_IC_PRZYCISK", Transform = new Transform3D(glosn.Basis, glosn.Position + glosn.Basis * new Vector3(0.006f, -0.081f, 0)) });   // brat pokrętła, nie dziecko: pokrętło się obraca
        ZbudujPlytyWiezyczek();   // KokpitWieze.cs: jadą z lufami, więc wiszą poza węzłem kokpitu
        Zbieraj(this);
        ZbudujAwarieWezly();
        foreach (var mi in Siatki(this)) PoprawMaterial(mi);
        ZbierzNapisy();   // KokpitNapisy.cs: ostrość z ukosa i doświetlenie liter
        MaterialyWlazow();
        // duże bryły kabiny (fotele, ściany, podłoga) i wolanty rzucają cień; drobny osprzęt nie
        foreach (var nazwa in new[] { "KOKPIT_BAZA", "PIV_WOLANT_pilot", "PIV_WOLANT_copilot", "STATION_FE_BAZA" })
            if (wezly.GetValueOrDefault(nazwa) is MeshInstance3D b) b.CastShadow = GeometryInstance3D.ShadowCastingSetting.On;
        FarbaWlazow();
        if (wezly.GetValueOrDefault("KOKPIT_DETAL") is MeshInstance3D det) det.VisibilityRangeEnd = ZasiegDetalu;
        foreach (var st in stanowiska) foreach (var mi in Siatki(st)) mi.VisibilityRangeEnd = 14;   // detale stanowisk tylko z bliska (wydajność)

        for (int i = 0; i < Kabina.Ile; i++)
        {
            var d = Kabina.Def[i];
            var e = new ElWiz { Idx = i };
            if (Wiz.TryGetValue(d.Id, out var w) || WizMech.TryGetValue(d.Id, out w) || WizRadio.TryGetValue(d.Id, out w) || WizWiez.TryGetValue(d.Id, out w) || WizNav.TryGetValue(d.Id, out w) || WizRadar.TryGetValue(d.Id, out w) || WizAw.TryGetValue(d.Id, out w) || WizKuchnia.TryGetValue(d.Id, out w) || WizWlaz.TryGetValue(d.Id, out w) || WizPil.TryGetValue(d.Id, out w) || WizLampki.TryGetValue(d.Id, out w) || WizBom.TryGetValue(d.Id, out w))
            {
                foreach (var r in w.Ruchy) Dodaj(e, r);
                e.Promien = w.R;
                if (w.Kotwica != "") e.Kotwica = wezly.GetValueOrDefault(w.Kotwica);
            }
            else if (d.Id.StartsWith("SWIATLA_")) { Dodaj(e, d.N == 3 ? Dzw("PIV_PED_18_control_" + d.Id[8..], 25, 0, -25) : Dzw("PIV_PED_18_control_" + d.Id[8..], -25, 25)); e.Promien = 0.009f; }
            e.Kotwica ??= e.Czesci.Count > 0 ? e.Czesci[0].N : null;
            if (d.Oslona == "" && e.Czesci.Count == 1 && e.Czesci[0] is var (dzw, td, rd) && rd.Dzwignia)
                e.Chwyt = ToLocal(dzw.GetParentNode3D().GlobalTransform * (td * new Vector3(0, 0, ChwytDzw)));
            if (WizDod.TryGetValue(d.Id, out var dod))
                foreach (var r in dod) { int przed = e.Czesci.Count; Dodaj(e, r); if (e.Czesci.Count > przed) e.Kotwice.Add(e.Czesci[^1].N); }
            DodajKlamki(e, d.Id);
            if (e.Kotwica != null && e.Promien > 0) elementy.Add(e);
            else if (e.Czesci.Count > 0) elementy.Add(e);
        }
        ZbudujKuchnie();
        ZbudujLampki();
        ZbudujMechanika();
        ZbudujKontrolki(); ZbudujStrefy();
        ZbudujNawigatora();
        ZbudujRadar();
        ZbudujBombardiera();
        ZbudujDzwiekiKabiny();
        ZbudujTrafienia();
        OgraniczRysowanie();   // KokpitOszczednosc.cs
        Wczytany = wezly.Count > 0;
        foreach (var a in OS.GetCmdlineUserArgs())
            if (a.StartsWith("--wiz-json=")) ZapiszWiz(a[11..]);
        var brak = new List<string>();
        foreach (var d in Kabina.Def) if (!elementy.Exists(x => x.Idx == Kabina.I(d.Id) && x.Promien > 0 && x.Kotwica != null)) brak.Add(d.Id);
        if (brak.Count > 0) GD.Print("Kokpit: bez miejsca w modelu: " + string.Join(", ", brak));
        GD.Print($"Kokpit: węzłów {wezly.Count}, elementów klikalnych {elementy.FindAll(x => x.Promien > 0 && x.Kotwica != null).Count} z {Kabina.Ile}");
    }

    /// <summary>Narzędzie do nadruków: lista klikalnych elementów z kotwicą w układzie modelu (x, h, s) → JSON.</summary>
    void ZapiszWiz(string plik)
    {
        static string F(float v) => v.ToString("0.0000", System.Globalization.CultureInfo.InvariantCulture);
        var inv = GlobalTransform.AffineInverse();
        var sb = new System.Text.StringBuilder("[\n");
        bool pierwszy = true;
        foreach (var e in elementy)
        {
            if (e.Kotwica == null) continue;
            var d = Kabina.Def[e.Idx];
            var p = inv * e.Kotwica.GlobalPosition;
            string st = WizMech.ContainsKey(d.Id) ? "mechanik" : WizRadio.ContainsKey(d.Id) ? "radio" : WizNav.ContainsKey(d.Id) ? "nawigator" : WizRadar.ContainsKey(d.Id) ? "radar" : WizBom.ContainsKey(d.Id) ? "bombardier" : WizAw.ContainsKey(d.Id) ? "awarie" : WizLampki.ContainsKey(d.Id) ? (d.Stanowisko == "radio" ? "radio" : "mechanik") : "kokpit";
            sb.Append(pierwszy ? "" : ",\n").Append($"{{\"id\":\"{d.Id}\",\"st\":\"{st}\",\"wezel\":\"{e.Kotwica.Name}\",\"nazwa\":\"{d.Nazwa.Replace("\"", "'")}\",\"nieakt\":{(d.Nieaktywny ? "true" : "false")},\"stany\":[{string.Join(",", Array.ConvertAll(d.Stany, x => "\"" + x.Replace("\"", "'") + "\""))}],\"p\":[{F(p.X)},{F(p.Y)},{F(p.Z)}]}}");
            pierwszy = false;
        }
        System.IO.File.WriteAllText(plik, sb.Append("\n]\n").ToString());
        GD.Print("Kokpit: zapisano " + plik);
    }

    void Dodaj(ElWiz e, Ruch r)
    {
        if (!wezly.TryGetValue(r.Wezel, out var n)) { GD.PrintErr("Kokpit: brak węzła " + r.Wezel); return; }
        e.Czesci.Add((n, t0[r.Wezel], r));
    }

    void Zbieraj(Node n)
    {
        foreach (var c in n.GetChildren())
        {
            if (c is Node3D n3)
            {
                var nm = n3.Name.ToString();
                if (!wezly.ContainsKey(nm)) { wezly[nm] = n3; t0[nm] = n3.Transform; }
            }
            Zbieraj(c);
        }
    }

    static IEnumerable<MeshInstance3D> Siatki(Node n)
    {
        foreach (var c in n.GetChildren())
        {
            if (c is MeshInstance3D mi) yield return mi;
            foreach (var x in Siatki(c)) yield return x;
        }
    }

    void PoprawMaterial(MeshInstance3D mi)
    {
        mi.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;   // detale kabiny: bez cieni (wydajność)
        var mesh = mi.Mesh;
        if (mesh == null) return;
        for (int s = 0; s < mesh.GetSurfaceCount(); s++)
        {
            if (mesh.SurfaceGetMaterial(s) is not StandardMaterial3D m) continue;
            string nm = m.ResourceName;
            // pulpit, tablica i burty: cienie i kolor lakieru są w wierzchołkach (tools/models/wykonczenie.py), a import nie zawsze to włącza
            if ((nm.StartsWith("PU_") || nm.StartsWith("BO_") || nm == "WL_ziel") && mesh is ArrayMesh am && (am.SurfaceGetFormat(s) & Mesh.ArrayFormat.FormatColor) != 0) m.VertexColorUseAsAlbedo = true;
            if (nm.Contains("Szklo") || nm is "AP_szklo" or "RADIO_szklo" || nm.Contains("Lens") && m.Transparency != BaseMaterial3D.TransparencyEnum.Disabled)
            {   // szybki przyrządów: prawie przezroczyste, z odbiciem (bez tego tarcze były zamglone)
                m.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
                // ciemne szkło: jasny kolor (dawniej 0,7–0,85) kładł na tarcze szarą mgłę i zjadał kontrast cyfr
                m.AlbedoColor = new Color(0.05f, 0.06f, 0.06f, 0.06f);
                m.Roughness = 0.08f; m.MetallicSpecular = nm.EndsWith("_szklo") ? 0.3f : 0.8f;   // stanowiska: lampa tuż nad tablicą zalewała odblaskiem amperomierz
            }
            bool pilotow = mi.Name.ToString().StartsWith("NEEDLE_");   // te same nazwy materiałów mają stanowiska; lampy UV świecą tylko na tablicę pilotów
            if (nm.Contains("INST_Tarcza") && (pilotow || tarcze == null)) tarcze = m;
            if (nm.Contains("INST_Wskazowka") && pilotow && !wskazowki.Contains(m)) wskazowki.Add(m);
            if (nm == "PU_szklo_ml" && mi.Name.ToString().StartsWith("TABLICA")) swietlowki = m;
        }
    }

    /// <summary>Ramy szybek i włazów (WLAZY.glb) dostają tę samą farbę Interior Green z mapami, co ramy kokpitu (KP_rail).</summary>
    void FarbaWlazow()
    {
        StandardMaterial3D? farba = null;
        if (wezly.GetValueOrDefault("KOKPIT_DETAL") is MeshInstance3D { Mesh: { } mesh })
            for (int s = 0; s < mesh.GetSurfaceCount(); s++)
                if (mesh.SurfaceGetMaterial(s) is StandardMaterial3D { ResourceName: "KP_rail" } m) farba = m;
        if (farba == null) { GD.PrintErr("Kokpit: brak farby KP_rail"); return; }
        var tri = (StandardMaterial3D)farba.Duplicate();   // włazy nie mają UV: rzut z trzech stron w tej samej skali (0,56 m na powtórzenie)
        tri.Uv1Triplanar = true; tri.Uv1Scale = Vector3.One / 0.56f; tri.VertexColorUseAsAlbedo = false;
        // burty i sufit (BOKI.glb) mają w kolorze wierzchołków cienie i przetarcia, podzielone przez zapas z tools/models/wykonczenie.py
        var cieniowana = (StandardMaterial3D)tri.Duplicate(); cieniowana.VertexColorUseAsAlbedo = true;
        var lin = tri.AlbedoColor.SrgbToLinear(); const float Zapas = 2.38f; cieniowana.AlbedoColor = new Color(lin.R * Zapas, lin.G * Zapas, lin.B * Zapas).LinearToSrgb();
        foreach (var mi in Siatki(this))
            for (int s = 0; mi.Mesh != null && s < mi.Mesh.GetSurfaceCount(); s++)
                if (mi.Mesh.SurfaceGetMaterial(s) is StandardMaterial3D { ResourceName: "WL_ziel" } m) mi.SetSurfaceOverrideMaterial(s, m.VertexColorUseAsAlbedo ? cieniowana : tri);
    }

    // ------------------------------------------------------------------ lampki i światła
    MeshInstance3D? Lampka(string wezel, Color kolor, float r = 0.0055f, Vector3? przes = null)
    {
        if (!wezly.TryGetValue(wezel, out var n)) return null;
        var mat = new StandardMaterial3D { AlbedoColor = kolor * 0.3f, EmissionEnabled = true, Emission = kolor, EmissionEnergyMultiplier = 3f, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
        var m = new MeshInstance3D { Mesh = new SphereMesh { Radius = r, Height = r * 1.2f, RadialSegments = 12, Rings = 6 }, MaterialOverride = mat, Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        AddChild(m);
        if (n is MeshInstance3D { Mesh: { } socz } && (wezel.StartsWith("PED_") || wezel.StartsWith("PIV_PED_")))
        {   // lampka pulpitu: świeci cała soczewka, o włos większa od tej z modelu
            m.Mesh = socz;
            m.GlobalTransform = n.GlobalTransform * new Transform3D(Basis.FromScale(Vector3.One * 1.04f), Vector3.Zero);
        }
        else m.GlobalPosition = n.GlobalPosition + (przes ?? Vector3.Zero);
        lampki.Add((m, mat));
        return m;
    }

    void ZbudujLampki()
    {
        var czer = new Color(1f, 0.12f, 0.06f); var burs = new Color(1f, 0.55f, 0.08f); var ziel = new Color(0.25f, 1f, 0.3f);
        lRaCz = Lampka("INST_11_lamp3", czer, 0.0045f); lRaBu = Lampka("INST_11_lamp2", burs, 0.0045f); lRaZi = Lampka("INST_11_lamp1", ziel, 0.0045f);
        for (int k = 0; k < lPaliwo.Length; k++) lPaliwo[k] = Lampka($"PED_03_lens_{k + 1}", czer, 0.0065f);
        var zar = new Color(1f, 0.8f, 0.55f);
        for (int k = 0; k < 5; k++) lSwiatla[k] = Lampka(k < 3 ? $"PED_18_light_{k + 1}_lens" : $"PED_01_light_{k - 2}_lens", zar, 0.005f);
        lRecall = Lampka("PIV_PED_15_button", czer, 0.005f);
        // wyskoczony bezpiecznik termiczny śmigła: biało-czerwony pasek nad przyciskiem
        string[] bz = { "PED_08", "PED_28" };
        for (int k = 0; k < 2; k++)
        {
            if (!wezly.TryGetValue(bz[k], out var n)) continue;
            var mat = new StandardMaterial3D { AlbedoColor = new Color(0.85f, 0.1f, 0.08f), Roughness = 0.6f };
            var m = new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.0055f, BottomRadius = 0.0055f, Height = 0.006f, RadialSegments = 12 }, MaterialOverride = mat, Visible = false };
            AddChild(m);
            var nrm = (n.GlobalTransform.Basis * Vector3.Back).Normalized();
            m.GlobalTransform = new Transform3D(new Basis(new Quaternion(Vector3.Up, nrm)), n.GlobalPosition + nrm * 0.005f);
            bezpSmigla[k] = m;
        }
        // lampy fluorescencyjne przy burtach (tablica 19 i 35; świecą fioletem na tarcze), podświetlenie tablicy, reflektorki ścian bocznych
        uvL = Reflektor("TABL_SWIETLOWKA_L", new Color(0.55f, 0.3f, 1f), 1.2f, 50);
        uvP = Reflektor("TABL_SWIETLOWKA_P", new Color(0.55f, 0.3f, 1f), 1.2f, 50);
        reflL = Reflektor("SPOT_L", new Color(1f, 0.9f, 0.75f), 1.6f, 22, true);
        reflP = Reflektor("SPOT_R", new Color(1f, 0.9f, 0.75f), 1.6f, 22, true);
        podswDol = new OmniLight3D { Position = new Vector3(0, 3.16f, 3.06f), LightColor = new Color(1f, 0.85f, 0.7f), OmniRange = 0.6f, LightEnergy = 0, ShadowEnabled = false };
        podswGora = new OmniLight3D { Position = new Vector3(0, 3.55f, 2.90f), LightColor = new Color(1f, 0.85f, 0.7f), OmniRange = 0.8f, LightEnergy = 0, ShadowEnabled = false };
        AddChild(podswDol); AddChild(podswGora);
    }

    SpotLight3D? Reflektor(string wezel, Color kol, float zasieg, float kat, bool doRodzica = false)
    {
        if (!wezly.TryGetValue(wezel, out var n)) return null;
        var s = new SpotLight3D { LightColor = kol, SpotRange = zasieg, SpotAngle = kat, LightEnergy = 0, ShadowEnabled = false };
        if (doRodzica && n.GetParent() is Node3D)
        {   // reflektor ściany: obraca się razem z lampą (azymut, pochylenie); świeci w dół i do środka kabiny
            var piv = wezly.GetValueOrDefault(wezel == "SPOT_L" ? "PIV_SPOT_L_pitch" : "PIV_SPOT_R_pitch");
            (piv ?? n).AddChild(s);
            s.GlobalPosition = n.GlobalPosition;
            var cel = new Vector3(0, 2.9f, n.GlobalPosition.Z);
            s.LookAt(ToGlobal(cel), Vector3.Up);
        }
        else
        {   // lampa UV: celuje w środek tablicy
            AddChild(s);
            s.GlobalPosition = n.GlobalPosition;
            s.LookAt(ToGlobal(new Vector3(Mathf.Sign(n.Position.X + n.GlobalPosition.X) * 0.3f, 3.3f, 2.71f)), Vector3.Up);
        }
        return s;
    }

    // ------------------------------------------------------------------ ruch elementów według stanu kabiny
    public void PokazStan(StanKabiny k)
    {
        OdswiezPokazane(k);
        foreach (var e in elementy)
        {
            var d = Kabina.Def[e.Idx];
            float v = pokazane[e.Idx];
            foreach (var (n, t, r) in e.Czesci)
            {
                float a;
                if (d.Rodzaj == RodzajEl.Ciagly)
                {
                    float u = (v - d.Min) / Math.Max(1e-6f, d.Max - d.Min);
                    a = r.Wartosci[0] + (r.Wartosci[^1] - r.Wartosci[0]) * u;
                }
                else a = r.Wartosci[Math.Clamp((int)Math.Round(v), 0, r.Wartosci.Length - 1)];
                n.Transform = r.Przesuw ? new Transform3D(t.Basis, t.Origin + t.Basis * (r.Os * a))
                                        : new Transform3D(t.Basis * new Basis(r.Os, Mathf.DegToRad(a)), t.Origin);
                if (r.WBok is { } bok) n.Transform = new Transform3D(t.Basis * new Basis(new Vector3(0, 1, 0), Mathf.DegToRad(bok[Math.Clamp((int)Math.Round(v), 0, bok.Length - 1)])) * new Basis(r.Os, Mathf.DegToRad(a)), t.Origin);
            }
        }
        for (int i = 0; i < 2; i++)
            if (bezpSmigla[i] != null) bezpSmigla[i]!.Visible = !k.Wl(Kabina.I(i == 0 ? "SMIG_BEZP_L" : "SMIG_BEZP_P"));
        // klucze odpalania: widać je tylko w gnieździe
        if (wezly.TryGetValue("PIV_PED_13_klucz", out var kt)) kt.Visible = k.Wl(Kabina.I("KLUCZ_TORP"));
        if (wezly.TryGetValue("PIV_PED_32_klucz", out var kb)) kb.Visible = k.Wl(Kabina.I("KLUCZ_BOMB"));
        DzwiekiKabiny(k);
    }

    // ------------------------------------------------------------------ przyrządy
    // kąt wskazówki: stopnie zgodnie z ruchem wskazówek zegara od godz. 12 (patrząc na tarczę)
    public static float? Kalibracja;   // zrzuty: wszystkie wskazówki na ten kąt (sprawdzenie kierunku zera)

    // położenie spoczynkowe wskazówek w modelu (kąt jak wyżej; zmierzone z geometrii GLB: koniec wskazówki)
    static readonly Dictionary<string, float> Spoczynek = new()
    {
        ["PIV_NEEDLE_01"] = -130, ["PIV_NEEDLE_12"] = -130, ["PIV_NEEDLE_03"] = -90, ["PIV_NEEDLE_15"] = -90, ["PIV_NEEDLE_04"] = -130,
        ["PIV_NEEDLE_07_a"] = -130, ["PIV_NEEDLE_07_b"] = -130, ["PIV_NEEDLE_08_a"] = -130, ["PIV_NEEDLE_08_b"] = -130,
        ["PIV_NEEDLE_09"] = -130, ["PIV_NEEDLE_10"] = -130, ["PIV_NEEDLE_31"] = -130, ["PIV_NEEDLE_36"] = -130,
    };

    void Wsk(string piv, float cw)
    {
        if (Kalibracja is float kk && piv.Contains("NEEDLE")) cw = kk;
        if (!wezly.TryGetValue(piv, out var n)) return;
        var t = t0[piv];
        cw = Igla(piv, cw);
        n.Transform = new Transform3D(t.Basis * new Basis(Z, Mathf.DegToRad(-(cw - Spoczynek.GetValueOrDefault(piv)))), t.Origin);
    }

    void Przesun(string piv, Vector3 d)
    {
        if (!wezly.TryGetValue(piv, out var n)) return;
        var t = t0[piv];
        n.Transform = new Transform3D(t.Basis, t.Origin + t.Basis * d);
    }

    void Horyzont(string piv, float przech, float poch)
    {
        if (!wezly.TryGetValue(piv, out var n)) return;
        var t = t0[piv];
        float dy = Mathf.Clamp(-poch / 0.35f, -1, 1) * 0.010f;   // ±20° pochylenia = pełny przesuw ±10 mm
        n.Transform = new Transform3D(t.Basis * new Basis(Z, przech), t.Origin + t.Basis * new Vector3(0, dy, 0));
    }

    static float Interp(float v, float[] x, float[] y)
    {
        if (v <= x[0]) return y[0];
        for (int i = 0; i < x.Length - 1; i++)
            if (v <= x[i + 1]) return y[i] + (y[i + 1] - y[i]) * (v - x[i]) / (x[i + 1] - x[i]);
        return y[^1];
    }

    // tarcze GPT: łuk skali ±130° od godz. 12 (zera skal zgodne z położeniem spoczynkowym wskazówek)
    static float KatIas(float kt) => -130 + (Mathf.Clamp(kt, 40, 300) - 40) - (kt < 40 ? (40 - Mathf.Max(kt, 0)) * 0.3f : 0);
    static float KatVsi(float ftmin)
    {
        float v = Mathf.Clamp(Mathf.Abs(ftmin) / 100f, 0, 20);
        float a = v <= 10 ? 9 * v : 90 + 4.5f * (v - 10);
        return ftmin >= 0 ? -90 + a : -90 - a;
    }
    static readonly float[] MpX = { 10, 75 }, MpY = { -130, 130 };
    float sync, ozdobaKompasu;

    /// <summary>Wskazówki i lampki z telemetrii (host i klienci).</summary>
    public void PokazPrzyrzady(float[] t, StanKabiny k, double dt)
    {
        if (t.Length < Tel.Ile) return;
        dtWsk = (float)dt;
        bool prad = t[Tel.Napiecie] > 18, przyrz = t[Tel.PradPrzyrz] > 0.5f;
        float iasP = t[Tel.Ias] * (1 - Mathf.Clamp(t[Tel.PitotP] * 1.3f - 0.2f, 0, 1));
        float ias = t[Tel.Ias] * (1 - Mathf.Clamp(t[Tel.Pitot] * 1.3f - 0.2f, 0, 1)), vsi = t[Tel.Vy] / (float)Jedn.Ft * 60;
        Wsk("PIV_NEEDLE_01", KatIas(ias)); Wsk("PIV_NEEDLE_12", KatIas(iasP));
        Wsk("PIV_NEEDLE_03", KatVsi(vsi)); Wsk("PIV_NEEDLE_15", KatVsi(vsi));
        Horyzont("PIV_HORIZON_02", t[Tel.ZyroPrze], t[Tel.ZyroPoch]);
        Horyzont("PIV_HORIZON_28", t[Tel.ZyroPrzeAp], t[Tel.ZyroPochAp]);
        // wysokościomierz radiowy (0–400 / 0–4000 ft), próg i lampki
        float ra = t[Tel.NadWoda] / (float)Jedn.Ft;
        bool zakres = k.Wl(Kabina.I("RA_ZAKRES"));
        Wsk("PIV_NEEDLE_04", przyrz ? -130 + Mathf.Clamp(ra / (zakres ? 4000f : 400f), 0, 1) * 260 : -130);
        float prog = k.W[Kabina.I("RA_PROG")];
        if (lRaCz != null) lRaCz.Visible = przyrz && ra < prog - 10;
        if (lRaBu != null) lRaBu.Visible = przyrz && Mathf.Abs(ra - prog) <= 10;
        if (lRaZi != null) lRaZi.Visible = przyrz && ra > prog + 10;
        // zegar
        double z = t[Tel.Zegar];
        Wsk("PIV_NEEDLE_05_a", (float)(z / 3600 % 12 * 30)); Wsk("PIV_NEEDLE_05_b", (float)(z / 60 % 60 * 6)); Wsk("PIV_NEEDLE_05_c", (float)(z % 60 * 6));
        // żyrokompas: karta obraca się przeciwnie do kursu, indeks kursu autopilota na obwodzie
        float zk = Mathf.RadToDeg(t[Tel.ZyroKurs]);
        Wsk("PIV_NEEDLE_06", -zk);
        Wsk("PIV_INST_06_course", k.W[Kabina.I("KURS_AP")] - zk);
        // silniki
        Wsk("PIV_NEEDLE_07_a", Interp(t[Tel.Mp0], MpX, MpY)); Wsk("PIV_NEEDLE_07_b", Interp(t[Tel.Mp1], MpX, MpY));
        Wsk("PIV_NEEDLE_08_a", -130 + Mathf.Clamp(t[Tel.Obr0] / 100f, 0, 35) * (260f / 35f));
        Wsk("PIV_NEEDLE_08_b", -130 + Mathf.Clamp(t[Tel.Obr1] / 100f, 0, 35) * (260f / 35f));
        sync = (sync + (t[Tel.Obr0] - t[Tel.Obr1]) * (float)dt * 6) % 360f;
        Wsk("PIV_NEEDLE_36", sync);   // synchroskop: stoi przy równych obrotach, w prawo = lewy szybszy
        Wsk("PIV_NEEDLE_09", przyrz ? -130 + t[Tel.KlapyKat] * 260 : -130);
        Wsk("PIV_NEEDLE_10", -130 + Mathf.Clamp(t[Tel.Podcisnienie] / 10f, 0, 1) * 260);
        // wysokościomierze (z nastawą ciśnienia)
        for (int s = 0; s < 2; s++)
        {
            float baro = k.W[Kabina.I(s == 0 ? "BARO_L" : "BARO_P")];
            float h = t[Tel.Wys] / (float)Jedn.Ft + (baro - t[Tel.Qnh]) * 1000;   // QNH dnia z misji (wieża podaje na ATA)
            string n = s == 0 ? "19" : "13";
            Wsk($"PIV_NEEDLE_{n}_a", h % 1000 * 0.36f); Wsk($"PIV_NEEDLE_{n}_b", h % 10000 * 0.036f); Wsk($"PIV_NEEDLE_{n}_c", h % 100000 * 0.0036f);
        }
        // zakrętomierze (elektryczne) i kulki
        float skret = przyrz ? Mathf.Clamp(Mathf.RadToDeg(t[Tel.Odchylanie]) / 3f * 22f, -45, 45) : 0;   // zakręt standardowy 3°/s = wychylenie o szerokość wskazówki
        Wsk("PIV_NEEDLE_23", skret); Wsk("PIV_NEEDLE_16", skret);
        float kulka = Mathf.Clamp(-t[Tel.Beta] / 0.15f, -1, 1);
        Przesun("PIV_INST_23_ball", new Vector3(kulka * 0.014f, 0.006f * kulka * kulka, 0));
        Przesun("PIV_INST_16_ball", new Vector3(kulka * 0.014f, 0.006f * kulka * kulka, 0));
        // kompasy zdalne (elektryczne) i magnetyczny
        float kurs = Mathf.RadToDeg(t[Tel.Kurs]);
        if (przyrz) { Wsk("PIV_NEEDLE_21", -kurs); Wsk("PIV_NEEDLE_32", -kurs); }
        ozdobaKompasu += ((-kurs + Mathf.Sin((float)z * 0.7f) * 1.5f) - ozdobaKompasu) * Mathf.Min(1, (float)dt * 1.5f);
        Wsk("PIV_INST_33_card", ozdobaKompasu);
        Wsk("PIV_NEEDLE_30", przyrz ? Mathf.Clamp(t[Tel.TempPow], -50, 50) * 2.6f : -130);
        Wsk("PIV_NEEDLE_31", -130 + Mathf.Clamp(t[Tel.OlejAp] / 200f, 0, 1) * 260);
        // lampki pulpitu
        int lp = (int)t[Tel.LampkiPaliwa];
        for (int i = 0; i < lPaliwo.Length; i++) if (lPaliwo[i] != null) lPaliwo[i]!.Visible = (lp & (1 << i)) != 0;
        if (lRecall != null) lRecall.Visible = prad && Kabina.ObwodWl(k, Kabina.ObwInterkom) && k.Wl(Kabina.I("ICS_PRZYCISK"));
        // światła kabiny (z prądu)
        float pr = prad && Kabina.ObwodWl(k, Kabina.ObwOswTablic) && k.Wl(Kabina.I("BEZP_TABLICA")) ? 1 : 0;   // obwód U3 i PANEL LIGHTS (pulpit 12): oświetlenie tablicy pilotów i lampy fluorescencyjne
        float fluor = k.Wl(Kabina.I("SW_PRZYRZ")) ? JasnoscFluor : 0;
        float uv = pr * fluor;
        if (uvL != null) uvL.LightEnergy = uv * PoswiataUv;
        if (uvP != null) uvP.LightEnergy = uv * PoswiataUv;
        if (swietlowki != null)
        {   // szczelina lampy fluorescencyjnej: ciemne szkło ze słabą fioletową poświatą
            swietlowki.EmissionEnabled = uv > 0.01f; swietlowki.Emission = new Color(0.45f, 0.3f, 1f); swietlowki.EmissionEnergyMultiplier = uv * 1.2f;
        }
        OswietlNapisy();
        OswietlFarbeUv(uv);
        if (podswDol != null) podswDol.LightEnergy = pr * k.W[Kabina.I("PODSW_DOL")] * 0.6f;
        if (podswGora != null) podswGora.LightEnergy = pr * k.W[Kabina.I("PODSW_GORA")] * 0.6f;
        if (reflL != null) reflL.LightEnergy = pr * (k.Wl(Kabina.I("REFL_L")) ? 1.5f * k.W[Kabina.I("REFL_JASN_L")] : 0);
        if (reflP != null) reflP.LightEnergy = pr * (k.Wl(Kabina.I("REFL_P")) ? 1.5f * k.W[Kabina.I("REFL_JASN_P")] : 0);
        for (int i = 0; i < 5; i++) if (lSwiatla[i] != null) lSwiatla[i]!.Visible = pr * k.W[Kabina.I(i < 3 ? "PODSW_DOL" : "PODSW_GORA")] > 0.02f;
        {   // lampy kokpitu przy podbitej nocnej ekspozycji nie przepalają kabiny (oko i tak przywyka do jasnych lamp)
            float t1 = 1f / Mathf.Sqrt(Math.Max(1f, Adaptacja));
            var sw = Vector3.Zero;
            foreach (var l in new Light3D?[] { uvL, uvP, podswDol, podswGora, reflL, reflP })
                if (l != null) { l.LightEnergy *= t1; sw += new Vector3(l.LightColor.R, l.LightColor.G, l.LightColor.B) * l.LightEnergy; }
            SwiatloLamp = sw;
        }
        PokazMechanika(t, k);
        PokazRadio(t, k);
        PokazNawigatora(t, k);
        PokazLampyRamion(t, k);
        PokazRadar(t, k, dt);
        PokazAwarie(t, k, dt);
        PokazBombardiera(t, k);
        PokazWiezyczki(k);
        ZarzLampki(t[Tel.Napiecie]);
    }

    // ------------------------------------------------------------------ celowanie
    /// <summary>Element pod promieniem (układ modelu); −1 gdy nic w zasięgu ręki.</summary>
    public const float ZasiegReki = 1.45f;   // [m] od oczu: ręka plus pochylenie tułowia (przy 1,25 dół pulpitu i nadajnika GO-9 był poza zasięgiem)

    public int Celuj(Vector3 poczatek, Vector3 kierunek, float zasieg = ZasiegReki)
    {
        int best = -1, drzwi = Kabina.Jest("WLAZ_53") ? Kabina.I("WLAZ_53") : -1, ogien = Kabina.Jest("OGIEN") ? Kabina.I("OGIEN") : -1;
        float bq = 1e9f, zasRek = zasieg, q0 = 0;
        bool bezBryly = false;
        foreach (var e in elementy)
        {
            if (e.Kotwica == null || e.Promien <= 0) continue;
            // drzwi nad schodkami: otwarte skrzydło odsuwa się od pokładu, a z podłogi przejścia jest wysoko — większy zasięg
            // ogień w kadłubie pali się nisko (0,25–0,4 m nad podłogą): z oczu stojącego to 1,3–1,5 m — poza zasięgiem ręki 1,25 m,
            // przez co gaszenie nigdy nie łapało celu (zgłoszenie 2026-12-15). Strumień CO₂ z lejka sięga ok. 1 m dalej niż ręka.
            bool wlaz = Array.IndexOf(iWl, e.Idx) >= 2;   // włazy: krok do framugi wlicza się w zasięg ręki
            var otw = wlaz ? UchwytOtwartego(e.Idx) : null;
            zasieg = e.Idx == drzwi ? 1.9f : e.Idx == ogien ? 2.6f : wlaz ? 1.7f : zasRek;
            // zapas dookoła przełącznika liczony od środka widocznej części, nie od osi w płycie: inaczej łapało pod dźwigienką, a nad nią nie
            var widac = otw == null && PoprawionyZapas ? SrodekBryly(e, poczatek, kierunek) : null;
            for (int k = -1; k < e.Kotwice.Count; k++)
            {
                var p = k < 0 && widac is { } wb ? wb : k < 0 && otw is { } uo ? uo : k < 0 && e.Chwyt is Vector3 chw ? chw : ToLocal((k < 0 ? e.Kotwica : e.Kotwice[k]).GlobalPosition);
                var d = p - poczatek;
                float t = d.Dot(kierunek);
                if (t < 0.05f || t > zasieg) continue;
                float odl = (d - kierunek * t).Length();
                float r = (otw != null ? (Array.IndexOf(iWl, e.Idx) < 4 ? 0.09f : 0.20f) : e.Promien) + t * 0.004f;   // włazy dachu leżą 0,14–0,20 m od siebie: nie mogą się zasłaniać   // dalsze elementy trochę łatwiej trafić
                if (odl > r) continue;
                float q = t + odl * 8;   // bliżej osi promienia ważniejsze niż odległość
                if (q < bq) { bq = q; best = e.Idx; q0 = t; bezBryly = e.Bryly.Count == 0; }
            }
        }
        // bryła wygrywa z punktem osi; element bez własnej siatki wygrywa tylko wtedy, gdy leży wyraźnie bliżej niż trafiona bryła
        if (TrafionyBryla(poczatek, kierunek, zasRek) is var (el, tb) && (best < 0 || !bezBryly || q0 > tb - 0.03f)) return el;
        return best;
    }

    public Vector3? PozycjaElementu(int idx)
    {
        foreach (var e in elementy) if (e.Idx == idx && e.Kotwica != null) return ToLocal(e.Kotwica.GlobalPosition);
        return null;
    }

    // ------------------------------------------------------------------ tryb nauki: podświetlenie następnego elementu
    MeshInstance3D? znacznikNauki;
    ShaderMaterial? matNauki;
    const string ShaderNauki = @"shader_type spatial;
render_mode unshaded, depth_test_disabled, cull_disabled, blend_add, fog_disabled;
uniform float puls = 1.0;
uniform float jasnosc = 1.0;
void vertex() {
    // billboard: kwadrat zawsze przodem do kamery
    MODELVIEW_MATRIX = VIEW_MATRIX * mat4(INV_VIEW_MATRIX[0], INV_VIEW_MATRIX[1], INV_VIEW_MATRIX[2], MODEL_MATRIX[3]);
    MODELVIEW_MATRIX = MODELVIEW_MATRIX * mat4(vec4(length(MODEL_MATRIX[0].xyz), 0, 0, 0), vec4(0, length(MODEL_MATRIX[1].xyz), 0, 0), vec4(0, 0, length(MODEL_MATRIX[2].xyz), 0), vec4(0, 0, 0, 1));
}
void fragment() {
    float r = length(UV - 0.5) * 2.0;
    float pierscien = smoothstep(0.52, 0.64, r) * (1.0 - smoothstep(0.88, 1.0, r));
    float srodek = (1.0 - smoothstep(0.0, 0.6, r)) * 0.12;
    ALBEDO = vec3(1.0, 0.82, 0.35);
    ALPHA = (pierscien * (0.45 + 0.55 * puls) + srodek * puls);
    ALBEDO *= ALPHA * 1.8 * jasnosc;
}";

    /// <summary>Tryb nauki: pulsujący pierścień na elemencie, który teraz trzeba przestawić (−1 = schowaj).</summary>
    public void Podswietl(int idx, double czas)
    {
        if (znacznikNauki == null)
        {
            matNauki = new ShaderMaterial { Shader = new Shader { Code = ShaderNauki } };
            znacznikNauki = new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(1, 1) }, MaterialOverride = matNauki, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false };
            AddChild(znacznikNauki);
        }
        ElWiz? e = null;
        if (idx >= 0) foreach (var x in elementy) if (x.Idx == idx && x.Kotwica != null) { e = x; break; }
        znacznikNauki.Visible = e != null;
        if (e == null) return;
        znacznikNauki.GlobalPosition = e.Kotwica!.GlobalPosition;
        float r = Mathf.Max(0.05f, e.Promien * 4f);
        znacznikNauki.Scale = Vector3.One * r;
        matNauki!.SetShaderParameter("jasnosc", 1f / Math.Max(1f, Ekspozycja));   // przy oku przyzwyczajonym do ciemności pierścień był biały i oślepiał
        matNauki!.SetShaderParameter("puls", 0.5f + 0.5f * Mathf.Sin((float)czas * 5f));
    }
}
