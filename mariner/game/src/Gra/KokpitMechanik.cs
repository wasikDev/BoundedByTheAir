// Stanowisko mechanika w grze: model STATION_FE.glb (GPT RC6A przez tools/models/mechanik_gpt.py, który rysuje też tarcze),
// tablica elektryczna TABLICA_EL3D.glb (GPT RC6B przez tools/models/tablica_el3d.py, węzły PIV_EL3D_nn = rys. 15 AN 01-35EE-1)
// i agregat prądotwórczy (STATION_APU.glb). Ten sam układ współrzędnych
// co model samolotu. Węzły PIV_FE_* nazwane numerami z rysunków AN 01-35ED-1 (rys. 24–28).
// Wskazówki: tarcze patrzą w stronę mechanika (−Z lokalnie), obrót +θ wokół lokalnego Z = zgodnie z zegarem dla patrzącego.
// Kąty spoczynkowe wskazówek zmierzone z geometrii GLB (koniec wskazówki), skale dobrane do atlasów tarcz modelu.
using System;
using System.Collections.Generic;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class Kokpit
{
    public static readonly string[] SciezkiStanowisk =
    {
        "res://assets/stanowiska/STATION_FE.glb", "res://assets/stanowiska/TABLICA_EL3D.glb", "res://assets/stanowiska/STATION_APU.glb",
        "res://assets/stanowiska/STATION_RADIO.glb", "res://assets/stanowiska/KONSTRUKCJA_PRZEDZIAL.glb",
        "res://assets/stanowiska/STATION_NAV.glb", "res://assets/stanowiska/STATION_RADAR.glb", "res://assets/stanowiska/NADRUKI_STANOWISK.glb",
        "res://assets/stanowiska/NAPED_RAMY_DZ.glb", "res://assets/stanowiska/SRODEK_TYL_WYPOSAZENIE.glb",
        "res://assets/stanowiska/SZKIELET_TYL.glb",   // wręgi i podłużnice od środka: tools/models/szkielet_tylu.py
        SciezkaKuchni,   // KokpitKuchnia.cs
        "res://assets/stanowiska/STATION_BOMBARDIER.glb",   // dziób: tools/models/dziob_bombardiera.py
    };

    List<Node3D> WczytajStanowiska()
    {
        var lista = new List<Node3D>();
        foreach (var sc in SciezkiStanowisk)
        {
            if (!ResourceLoader.Exists(sc)) { GD.PrintErr("Kokpit: brak " + sc); continue; }
            var n = GD.Load<PackedScene>(sc).Instantiate<Node3D>();
            // radar, radio, mechanik i nawigator mają napisy na płytach, więc dawne nadruki obok nich znikają (linka agregatu wisi osobno)
            if (sc.EndsWith("NADRUKI_STANOWISK.glb"))
                foreach (var wzor in new[] { "NADRUK_RADAR_*", "NADRUK_GO9_*", "NADRUK_RL24_*", "NADRUK_RADIO_KLUCZ*", "NADRUK_FE_*", "NADRUK_NAV_*" })
                    foreach (var c in n.FindChildren(wzor, "", true, false))
                        if (!c.Name.ToString().StartsWith("NADRUK_FE_APU_LINKA")) c.QueueFree();
            if (sc.EndsWith("SRODEK_TYL_WYPOSAZENIE.glb")) UjednolicWnetrze(n);
            if (sc.EndsWith("SZKIELET_TYL.glb")) CienSzkieletu(n);
            if (sc == SciezkaKuchni || sc.EndsWith("STATION_FE.glb") || sc.EndsWith("TABLICA_EL3D.glb") || sc.EndsWith("STATION_RADIO.glb") || sc.EndsWith("KONSTRUKCJA_PRZEDZIAL.glb")) FarbyKokpitu(n);
            foreach (var szyby in Siatki(n))
                if (szyby.Name.ToString().StartsWith("SZYBY")) SamolotWizual.ZrobSzybe(szyby);   // to samo szkło co reszta oszklenia
            AddChild(n);
            lista.Add(n);
        }
        return lista;
    }

    /// <summary>Części z farbami KP_* bez tekstur dostają materiały z KOKPIT_1_0.glb: te same mapy, jeden komplet w pamięci.</summary>
    void FarbyKokpitu(Node n)
    {
        var farby = new Dictionary<string, Material>();
        foreach (var wezel in new[] { "KOKPIT_BAZA", "KOKPIT_DETAL" })
            if (FindChild(wezel, true, false) is MeshInstance3D { Mesh: { } mesh })
                for (int s = 0; s < mesh.GetSurfaceCount(); s++)
                    if (mesh.SurfaceGetMaterial(s) is { } m && m.ResourceName.StartsWith("KP_")) farby[m.ResourceName] = m;
        foreach (var mi in Siatki(n))
            for (int s = 0; s < (mi.Mesh?.GetSurfaceCount() ?? 0); s++)
                if (mi.Mesh!.SurfaceGetMaterial(s) is { } m && farby.TryGetValue(m.ResourceName, out var f)) mi.SetSurfaceOverrideMaterial(s, f);
                else if (mi.Mesh.SurfaceGetMaterial(s) is StandardMaterial3D z && z.ResourceName.StartsWith("KP_") && farby.GetValueOrDefault("KP_rail") is StandardMaterial3D wz)
                {   // rodzina, której kokpit nie używa (np. skóra fotela): własny kolor, te same mapy co KP_rail
                    var k = (StandardMaterial3D)wz.Duplicate();
                    k.ResourceName = z.ResourceName; k.AlbedoColor = z.AlbedoColor; k.Metallic = z.Metallic; k.Roughness = z.Roughness;
                    farby[z.ResourceName] = k; mi.SetSurfaceOverrideMaterial(s, k);
                }
    }

    /// <summary>Wręgi, podłużnice i nity z cieniem słońca liczonym bliżej osi kadłuba (szkielet.gdshader).</summary>
    static void CienSzkieletu(Node n)
    {
        var shader = GD.Load<Shader>("res://shadery/szkielet.gdshader");
        foreach (var mi in Siatki(n))
            for (int s = 0; s < (mi.Mesh?.GetSurfaceCount() ?? 0); s++)
                if (mi.Mesh!.SurfaceGetMaterial(s) is StandardMaterial3D { ResourceName: "MAT_SZK_wrega" or "MAT_SZK_podluznica" or "MAT_SZK_nit" } m)
                {
                    var k = new ShaderMaterial { Shader = shader };
                    k.SetShaderParameter("kolor", m.AlbedoColor);
                    k.SetShaderParameter("metal", m.Metallic);
                    k.SetShaderParameter("szorstkosc", m.Roughness);
                    mi.SetSurfaceOverrideMaterial(s, k);
                }
    }

    // średni kolor tekstur wykładziny środka i tyłu (pomiar) — dzielony do wspólnego Interior Green #687552
    static readonly Dictionary<string, Color> KolorTekstury = new()
    {
        ["MID_V06_liner_paint"] = new(119 / 255f, 133 / 255f, 101 / 255f), ["MAT_SRODEK_TYL_ATLAS_0"] = new(119 / 255f, 132 / 255f, 100 / 255f),
        ["MID08_CEILING_INNER_ONLY"] = new(144 / 255f, 155 / 255f, 122 / 255f), ["MID11_PAINT_EDGE"] = new(110 / 255f, 121 / 255f, 90 / 255f),
    };

    /// <summary>Środek i tył kadłuba: wykładzina, sufit, gródź tunelu i rama włazów w jednym Interior Green z poszyciem (2026-12-22).
    /// Części bez tekstur mają w pliku liczby sRGB wpisane jako liniowe (guma i ciemne okucia wychodziły szare, profile grodzi
    /// i nity prawie białe), więc te same liczby bierzemy jako sRGB. Osprzęt MID17/MID18 ma kolory liniowe i zostaje.</summary>
    static void UjednolicWnetrze(Node n)
    {
        var cel = new Color(104 / 255f, 117 / 255f, 82 / 255f);
        var gotowe = new Dictionary<Material, StandardMaterial3D>();
        foreach (var mi in Siatki(n))
            for (int s = 0; s < (mi.Mesh?.GetSurfaceCount() ?? 0); s++)
            {
                if (mi.Mesh!.SurfaceGetMaterial(s) is not StandardMaterial3D m) continue;
                if (!gotowe.TryGetValue(m, out var k))
                {
                    if (KolorTekstury.TryGetValue(m.ResourceName, out var sr))
                    {
                        k = (StandardMaterial3D)m.Duplicate();
                        k.AlbedoColor = new Color(cel.R / sr.R, cel.G / sr.G, cel.B / sr.B);
                    }
                    else if (m.AlbedoTexture == null && !m.ResourceName.StartsWith("MID17") && !m.ResourceName.StartsWith("MID18"))
                    {
                        k = (StandardMaterial3D)m.Duplicate();
                        k.AlbedoColor = m.AlbedoColor.SrgbToLinear();   // Godot trzyma sRGB: wartość z pliku wraca jako sRGB
                    }
                    else continue;
                    gotowe[m] = k;
                }
                mi.SetSurfaceOverrideMaterial(s, k);
            }
    }

    // przełączniki termometrów: pionowe ON w górę, OFF w dół; poziome (11, 15, 19) OFF w lewo, ON w prawo, zgodnie z napisami na płytkach
    static Ruch T2(string w) => Rx(w, -70, 0);
    static Ruch Zaw(string w, int n) { var k = new float[n]; for (int i = 0; i < n; i++) k[i] = 60 * i; return Rz(w, k); }

    static readonly Dictionary<string, (Ruch[] Ruchy, string Kotwica, float R)> WizMech = Utworz();

    static Dictionary<string, (Ruch[] Ruchy, string Kotwica, float R)> Utworz()
    {
        var d = new Dictionary<string, (Ruch[] Ruchy, string Kotwica, float R)>();
        void A(string id, Ruch r, float rad = 0.009f) => d[id] = (new[] { r }, "", rad);
        foreach (var (s, m) in new[] { ("L", "L"), ("P", "R") })
        {
            // kwadrant (rys. 24): w modelu mieszanka u góry (IDLE CUT-OFF), powietrze i sprężarka u dołu (DIRECT, LOW).
            // Węzły PIV_FE_ENGINE_*_L/R w modelu GPT mają lewą/prawą stronę odwróconą względem napisów LEFT/RIGHT ENGINE na płycie
            // (węzeł _L stoi pod napisem RIGHT ENGINE), więc dźwignię silnika L bierzemy z węzła _R i odwrotnie.
            string mq = m == "L" ? "R" : "L";
            A($"FE_MIES_{s}", Rx($"PIV_FE_ENGINE_MIX_{mq}", -76, -38, 0), 0.03f);
            A($"FE_POW_{s}", Rx($"PIV_FE_ENGINE_AIR_{mq}", 0, 76), 0.03f);
            A($"FE_SPR_{s}", Rx($"PIV_FE_ENGINE_BLOWER_{mq}", 0, 76), 0.03f);
            A($"FE_PAL_SIL_{s}", Zaw($"PIV_FE_FUEL_ENGINE_{m}", 5), 0.025f);
        }
        // ---- tablica elektryczna PBM-3D (rys. 15), model TABLICA_EL3D.glb: lokalne X w lewo patrzącego, więc + podnosi dźwignię.
        // Zwykłe dźwigienki spoczywają w modelu 27° w dół; Gora = te, które GPT zostawił 27° w górę (1, 3, 5, 7, 30).
        const string E = "PIV_EL3D_";
        static Ruch Dol(string w, params float[] k) => Rx(E + w, k);
        static Ruch D2(string w) => Dol(w, 0, 54);
        static Ruch D3(string w) => Dol(w, 0, 27, 54);
        static Ruch Osl(string w) => Rx(E + w + "_COVER", 0, 100);
        foreach (var (s, strona) in new[] { ("L", 0), ("P", 1) })
        {
            string N(string l, string p) => strona == 0 ? l : p;
            A($"FE_ROZR_{s}", Dol(N("01", "07"), -27, 0)); A($"FE_CEWKA_{s}", Dol(N("02", "06"), 27, 54)); A($"FE_POMPKA_{s}", Dol(N("03", "05"), -27, -54));
            A($"FE_ROZRZ_{s}", D2("04" + s)); A($"FE_ROZRZ_OSL_{s}", Osl("04" + s), 0.012f);
            A($"FE_OSLONY_{s}", D3(N("10", "26"))); A($"FE_GEN_{s}", D2(N("13", "27"))); A($"FE_ZBIORNIK_{s}", D3(N("18", "33")));
        }
        A("FE_SMIG_L", D2("32A")); A("FE_SMIG_P", Dol("32B", -56, 0));
        A("FE_GEN_POM", D2("12")); A("FE_AKU", Dol("28", 0, 38), 0.014f); A("FE_INWERTER", Dol("30", -54, 0)); A("FE_OLEJ_APU", D2("31"));
        A("FE_GNIAZDO", D2("16S")); A("FE_ODLODZ_SKRZ", D2("17")); A("FE_PRZETL_START", Ry(E + "34", -25, 0, 25));
        for (int i = 0; i < 12; i++) A(Kabina.SzynaGlowna[i].Id, Dol($"29_{i + 1:00}", 0, 56));
        for (int i = 0; i < 22; i++)
        {
            string nr = i < 11 ? $"22_U{i + 1:00}" : $"22_L{i - 10:00}";
            A(Kabina.IdObwodu(i), nr is "22_L04" or "22_L05" ? Rz(E + nr, -48, 0) : Dol(nr, 0, 70), 0.007f);
        }
        // gałki: kąt względem położenia zapisanego w modelu (wskaźnik gałki 14 stoi na −60°, 19 na −6,9°, 20 na −43,5°, 35 na −22,3°)
        A("FE_VOLT", Rz(E + "14", -60, 0, 60, 120, 180, 240), 0.014f);
        A("FE_ODLODZ_REO", Rz(E + "19", -128, 142), 0.014f); A("FE_PODSW_EL", Rz(E + "35", -113, 157), 0.014f);
        A("FE_POKRETLO_37", Rz(E + "20", 133.5f, 73.5f, 13.5f, -46.5f), 0.014f); A("FE_APU_ZAP", Rz(E + "21", 0, 71), 0.016f);
        A("FE_ZRZUT_SR", D2("36A")); A("FE_ZRZUT_OSL_SR", Osl("36A"), 0.012f); A("FE_ZRZUT_TYL", D2("36B")); A("FE_ZRZUT_OSL_TYL", Osl("36B"), 0.012f);
        A("FE_PAL_KADL", Zaw("PIV_FE_FUEL_HULL", 4), 0.02f);
        A("FE_PAL_KRZYZ", Zaw("PIV_FE_FUEL_CROSSOVER", 3), 0.02f);
        A("FE_PAL_SPUST", Zaw("PIV_FE_FUEL_DRAIN", 2), 0.02f);
        A("FE_PAL_APU", Rz("PIV_FE_FUEL_AUX", 0, 90), 0.02f);
        A("FE_PAL_GRZ", Rz("PIV_FE_FUEL_HEATER", 0, 90), 0.02f);
        // 27-11, 15 i 19: poziome tabliczki OFF – ON, dźwigienka chodzi na boki
        A("FE_TOL_L", T2("PIV_FE_INST_4_switch")); A("FE_TGAZ", Ry("PIV_FE_INST_11_switch", -50, 50));
        A("FE_TEST_PAL", Pz("PIV_FE_INST_12_test", 0, 0.003f), 0.008f);
        A("FE_PODSW_1", Rz("PIV_FE_INST_13_knob", 0, 270), 0.012f);
        A("FE_TAPU", Ry("PIV_FE_INST_15_switch", -50, 50)); A("FE_TOL_P", T2("PIV_FE_INST_17_switch")); A("FE_TPOW", Ry("PIV_FE_INST_19_switch", -50, 50));
        A("FE_PODSW_2", Rz("PIV_FE_INST_24_knob", 0, 270), 0.012f);
        A("FE_APU_LINKA", Py("PIV_APU_STARTER_PULL", 0, -0.12f), 0.04f);
        return d;
    }

    // dźwignie mechanika pod sufitem połączone z dźwigniami pilotów (AN rys. 25) — ten sam element kabiny, drugie miejsce chwytu
    static readonly Dictionary<string, Ruch[]> WizDod = new()
    {
        ["PRZEP_L"] = new[] { Rx("PIV_FE_OH_THROTTLE_L", 0, 45) },
        ["PRZEP_P"] = new[] { Rx("PIV_FE_OH_THROTTLE_R", 0, 45) },
        ["OBR_L"] = new[] { Rx("PIV_FE_OH_PROP_L", 0, 35) },
        ["OBR_P"] = new[] { Rx("PIV_FE_OH_PROP_R", 0, 35) },
    };

    // kąt spoczynkowy wskazówek (zgodnie z zegarem od godz. 12, dla patrzącego)
    static readonly Dictionary<string, float> SpoczynekFE = new();
    static void Sp(float k, params string[] n) { foreach (var x in n) SpoczynekFE[x] = k; }
    static Kokpit()
    {
        foreach (var c in new[] { "1a", "1b", "1c", "10" }) { Sp(-132, $"PIV_FE_INST_{c}_needle_L"); Sp(132, $"PIV_FE_INST_{c}_needle_R"); }
        foreach (var c in new[] { 2, 3, 6, 8, 16, 20 }) { Sp(130, $"PIV_FE_INST_{c}_needle_1"); Sp(-125, $"PIV_FE_INST_{c}_needle_2"); }
        Sp(0, "PIV_FE_INST_5_needle_1", "PIV_FE_INST_7_needle_1", "PIV_FE_INST_14_needle_1", "PIV_FE_INST_18_needle_1", "PIV_FE_INST_25_needle_1");   // wskazówki tablicy elektrycznej stoją w modelu na 0
        Sp(-35, "PIV_FE_INST_21_needle_1"); Sp(78, "PIV_FE_INST_21_needle_2");
        Sp(135, "PIV_FE_INST_22_needle_level"); Sp(130, "PIV_FE_INST_23_needle_1", "PIV_FE_INST_26_needle_1");
    }

    StandardMaterial3D? lampyPaliwa, lampkiDaszkow, lampkiZegarow;
    readonly MeshInstance3D?[] lampyPrzetl = new MeshInstance3D?[2];
    MeshInstance3D? lampkaZasil;
    OmniLight3D? podswMech, podswEl;
    float synchroFE;

    void ZbudujMechanika()
    {
        // lampki z materiałów modelu: niski poziom paliwa (rys. 27-12) i mleczne soczewki pod daszkami tablicy elektrycznej
        foreach (var mi in Siatki(this))
        {
            var mesh = mi.Mesh; if (mesh == null) continue;
            for (int s = 0; s < mesh.GetSurfaceCount(); s++)
            {
                if (mesh.SurfaceGetMaterial(s) is not StandardMaterial3D m) continue;
                if (m.ResourceName == "FE_kosc" && mi.Name == "FE_SZKLA_ZEGARY") { lampkiZegarow = (StandardMaterial3D)m.Duplicate(); lampkiZegarow.Emission = new Color(1f, 0.80f, 0.55f); Podmien(mi, s, lampkiZegarow); }
                if (m.ResourceName == "FE_kosc" && mi.Name == "EL3D_SZKLA") { lampkiDaszkow = (StandardMaterial3D)m.Duplicate(); lampkiDaszkow.Emission = new Color(1f, 0.80f, 0.55f); Podmien(mi, s, lampkiDaszkow); }
                else if (m.ResourceName == "MAT_INST_Czerwony" && mi.Name.ToString().Contains("STATION_FE") && lampyPaliwa == null) { lampyPaliwa = (StandardMaterial3D)m.Duplicate(); Podmien(mi, s, lampyPaliwa); }
            }
        }
        ZbudujSwietlowki();   // KokpitLampki.cs
        // POWER ON (tablica 11) i FUEL TRANSFER (15): świeci soczewka z modelu, nakładka o włos większa
        lampyPrzetl[0] = LampkaEl("LAMP_EL3D_15L"); lampyPrzetl[1] = LampkaEl("LAMP_EL3D_15P"); lampkaZasil = LampkaEl("LAMP_EL3D_11");
        podswEl = new OmniLight3D { Position = new Vector3(0.444f, 3.36f, 6.77f), LightColor = new Color(1f, 0.82f, 0.6f), OmniRange = 0.62f, LightEnergy = 0, LightSpecular = 0.08f, ShadowEnabled = false, Visible = false };
        AddChild(podswEl);
        podswMech = new OmniLight3D { Position = new Vector3(0.45f, 3.45f, 6.55f), LightColor = new Color(1f, 0.85f, 0.7f), OmniRange = 0.9f, LightEnergy = 0, LightSpecular = 0.12f, ShadowEnabled = false };
        AddChild(podswMech);
    }

    static void Podmien(MeshInstance3D mi, int s, Material m) => mi.SetSurfaceOverrideMaterial(s, m);

    MeshInstance3D? LampkaEl(string wezel)
    {
        if (wezly.GetValueOrDefault(wezel) is not MeshInstance3D { Mesh: { } siatka } n) { GD.PrintErr("Kokpit: brak " + wezel); return null; }
        var kolor = new Color(1f, 0.1f, 0.05f);
        var mat = new StandardMaterial3D { AlbedoColor = kolor, EmissionEnabled = true, Emission = kolor, EmissionEnergyMultiplier = 1.2f, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
        var m = new MeshInstance3D { Mesh = siatka, MaterialOverride = mat, Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Transform = t0[wezel] * new Transform3D(Basis.FromScale(Vector3.One * 1.05f), Vector3.Zero) };
        AddChild(m);
        n.MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.30f, 0.035f, 0.03f), Roughness = 0.25f };   // zgaszona: ciemne czerwone szkło, żeby różniła się od świecącej
        lampki.Add((m, mat));   // rozżarzanie włókna (KokpitEfekty.cs)
        return m;
    }

    static void Swiec(StandardMaterial3D? m, bool wl)
    {
        if (m == null) return;
        m.EmissionEnabled = wl;
        if (wl) { m.Emission = new Color(1f, 0.15f, 0.08f); m.EmissionEnergyMultiplier = 2.5f; }
    }

    void WskFE(string piv, float cw)
    {
        if (Kalibracja is float kk) cw = kk;
        if (rozbiteFe != 0 && Rozbity(piv) || !wezly.TryGetValue(piv, out var n)) return;   // rozbity zegar: wskazówka stoi
        var t = t0[piv];
        cw = Igla(piv, cw);
        n.Transform = new Transform3D(t.Basis * new Basis(Z, Mathf.DegToRad(cw - SpoczynekFE.GetValueOrDefault(piv))), t.Origin);
    }

    // ---- zegary rozbite pociskiem (Systemy.RozbiteZegary, w górnych bitach Tel.Przepal) ----
    int rozbiteFe; readonly Dictionary<int, Node3D> pekniecia = new(); static ImageTexture? pekniecieTex;

    bool Rozbity(string piv)
    {
        for (int i = 0; i < Systemy.ZegaryFe.Length; i++) if ((rozbiteFe >> i & 1) != 0 && piv.StartsWith(Systemy.ZegaryFe[i].Piv)) return true;
        return false;
    }

    void RozbiteZegary(int maska)
    {
        if (maska == rozbiteFe) return;
        rozbiteFe = maska;
        for (int i = 0; i < Systemy.ZegaryFe.Length; i++)
        {
            bool jest = (maska >> i & 1) != 0;
            if (jest && !pekniecia.ContainsKey(i))
            {   // środek tarczy = średnia osi wskazówek
                var c = Vector3.Zero; int ile = 0; var b = Basis.Identity;
                foreach (var (k, tr) in t0) if (k.StartsWith(Systemy.ZegaryFe[i].Piv) && wezly[k] is { } n) { c += ToLocal(n.GlobalPosition); b = (GlobalBasis.Inverse() * ((Node3D)n.GetParent()).GlobalBasis * tr.Basis).Orthonormalized(); ile++; }
                if (ile == 0) continue;
                float d = Systemy.ZegaryFe[i].Piv is "PIV_FE_INST_5_" or "PIV_FE_INST_7_" or "PIV_FE_INST_18_" or "PIV_FE_INST_25_" ? 0.031f : 0.045f;   // średnica szkła: małe i duże zegary
                var q = new MeshInstance3D
                {
                    Name = $"PEKNIETY_ZEGAR_{i}", Mesh = new QuadMesh { Size = new Vector2(d, d) }, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                    MaterialOverride = new StandardMaterial3D { AlbedoTexture = pekniecieTex ??= Pekniecie(), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.3f, CullMode = BaseMaterial3D.CullModeEnum.Disabled },
                    Transform = new Transform3D(b * new Basis(Z, i * 1.7f), c / ile - b.Z * 0.012f),   // przed szkłem, każdy zegar pęknięty inaczej
                };
                AddChild(q); pekniecia[i] = q;
            }
            if (pekniecia.TryGetValue(i, out var p)) p.Visible = jest;
        }
    }

    /// <summary>Przestrzelina z gwiazdą pęknięć (alfa); jedna tekstura na wszystkie zegary.</summary>
    static ImageTexture Pekniecie()
    {
        const int N = 192; var img = Image.CreateEmpty(N, N, true, Image.Format.Rgba8); var los = new Random(7);
        var c = new Vector2(N * 0.42f, N * 0.56f);
        void Kropka(Vector2 p, float r, Color k)
        {
            for (int y = (int)(p.Y - r - 1); y <= p.Y + r + 1; y++)
                for (int x = (int)(p.X - r - 1); x <= p.X + r + 1; x++)
                {
                    if (x < 0 || y < 0 || x >= N || y >= N || new Vector2(x - N / 2f, y - N / 2f).Length() > N * 0.48f) continue;
                    float a = Mathf.Clamp(r + 0.5f - new Vector2(x, y).DistanceTo(p), 0, 1) * k.A;
                    if (a > img.GetPixel(x, y).A) img.SetPixel(x, y, new Color(k.R, k.G, k.B, a));
                }
        }
        var szklo = new Color(0.86f, 0.90f, 0.88f, 0.85f);
        for (int i = 0; i < 13; i++)
        {
            float kat = i * Mathf.Tau / 13 + (float)los.NextDouble() * 0.35f; var p = c;
            for (int k = 0; k < N; k++) { kat += ((float)los.NextDouble() - 0.5f) * 0.12f; p += Vector2.FromAngle(kat); Kropka(p, 0.9f, szklo); }
        }
        foreach (float r in new[] { 24f, 44f })
            for (float a = 0; a < Mathf.Tau; a += 0.02f) if (Mathf.Sin(a * 5 + r) > -0.35f) Kropka(c + Vector2.FromAngle(a) * (r + 3 * Mathf.Sin(a * 13)), 0.7f, szklo);
        for (int i = 0; i < 9; i++) Kropka(c + new Vector2((float)los.NextDouble() - 0.5f, (float)los.NextDouble() - 0.5f) * 11, 7 + 5 * (float)los.NextDouble(), new Color(0.03f, 0.03f, 0.03f, 1));
        img.GenerateMipmaps();
        return ImageTexture.CreateFromImage(img);
    }

    static float Skala(float v, float v0, float v1, float k0, float k1) => k0 + (k1 - k0) * Mathf.Clamp((v - v0) / (v1 - v0), 0, 1);

    void PokazMechanika(float[] t, StanKabiny k)
    {
        if (t.Length < Tel.Ile) return;
        RozbiteZegary((int)t[Tel.Przepal] >> 8);
        bool prad = t[Tel.Napiecie] > 18;
        bool Wl(string id) => k.Wl(Kabina.I(id));
        string[] LR = { "L", "R" };
        for (int i = 0; i < 2; i++)
        {
            float cht = t[Tel.Cht0 + i];
            // trzy podwójne wskaźniki głowic (rys. 27-1): cylinder najgorętszy na ziemi, przy kołowaniu i w locie (termopary — bez zasilania)
            // „_needle_L” w modelu leży po PRAWEJ stronie tarczy (patrząc z fotela), więc lewy silnik = „_needle_R”
            float[] dod = { 6, 0, -8 };
            string[] nr = { "1a", "1b", "1c" };
            for (int c = 0; c < 3; c++)
                WskFE($"PIV_FE_INST_{nr[c]}_needle_{LR[1 - i]}", i == 1 ? Skala(cht + dod[c], 0, 350, -132, -48) : Skala(cht + dod[c], 0, 350, 132, 48));
            string n = i == 0 ? "1" : "2";
            WskFE($"PIV_FE_INST_2_needle_{n}", Skala(t[Tel.CisnOl0 + i], 0, 150, -135, 135) * (prad ? 1 : 0) + (prad ? 0 : -135));
            WskFE($"PIV_FE_INST_3_needle_{n}", Skala(t[Tel.Mp0 + i], 10, 75, -135, 135));
            WskFE($"PIV_FE_INST_6_needle_{n}", Skala(t[Tel.Obr0 + i], 0, 3500, -135, 135));
            float bmep = i == 0 && t[Tel.Obr0 + i] > 100   /* momentomierz ma tylko lewy silnik (AN 01-35EE-1, s. 1) */ ? Mathf.Max(0, t[Tel.Moc0 + i]) * 792000f / (2603f * t[Tel.Obr0 + i]) : 0;
            WskFE($"PIV_FE_INST_8_needle_{n}", Skala(bmep, 0, 300, -135, 135));
            WskFE($"PIV_FE_INST_16_needle_{n}", prad ? Skala(t[Tel.CisnPal0 + i], 0, 25, -135, 135) : -135);
            WskFE($"PIV_FE_INST_20_needle_{n}", prad ? Skala(t[Tel.Ff0 + i], 100, 1000, -135, 135) : -135);
            bool tg = prad && Wl("FE_TGAZ");
            WskFE($"PIV_FE_INST_10_needle_{LR[1 - i]}", i == 1 ? Skala(tg ? t[Tel.Gaz0 + i] : -50, -50, 50, -132, -48) : Skala(tg ? t[Tel.Gaz0 + i] : -50, -50, 50, 132, 48));
        }
        WskFE("PIV_FE_INST_5_needle_1", prad && Wl("FE_TOL_L") ? Skala(t[Tel.TempOl0], 0, 120, -60, 60) : -60);
        WskFE("PIV_FE_INST_18_needle_1", prad && Wl("FE_TOL_P") ? Skala(t[Tel.TempOl1], 0, 120, -60, 60) : -60);
        WskFE("PIV_FE_INST_7_needle_1", prad && Wl("FE_TPOW") ? Skala(t[Tel.TempPow], -50, 50, -60, 60) : -60);
        WskFE("PIV_FE_INST_14_needle_1", prad && Wl("FE_TAPU") ? Skala(t[Tel.ApuTempOl], 0, 120, -60, 60) : -60);
        WskFE("PIV_FE_INST_25_needle_1", prad ? Skala(t[Tel.ApuCht], 0, 300, -60, 60) : -60);
        WskFE("PIV_FE_INST_26_needle_1", prad ? Skala(t[Tel.ApuCisnOl], 0, 100, -135, 135) : -135);
        // manometr odladzaczy (rys. 27-23): pompa podciśnienia silnika tłoczy powietrze do gum odladzaczy, ok. 8 psi pulsująco
        bool odl = Wl("FE_ODLODZ_SKRZ") && prad && (t[Tel.Obr0] > 600 || t[Tel.Obr1] > 600);
        WskFE("PIV_FE_INST_23_needle_1", odl ? Skala(8 + 2.5f * Mathf.Sin(t[Tel.Zegar] * 1.6f), 0, 20, -135, 135) : -135);
        // poziom paliwa (rys. 27-22): zbiornik kadłubowy wybrany zaworem (rys. 26-2), 0 przy OFF
        int kadl = k.Poz(Kabina.I("FE_PAL_KADL"));
        float poziom = kadl > 0 && prad && Kabina.ObwodWl(k, Kabina.ObwPaliwomierze) ? t[Tel.Zb0 + 1 + kadl] / (float)Systemy.PojemnoscGal[1 + kadl] : 0;
        WskFE("PIV_FE_INST_22_needle_level", Skala(poziom, 0, 1, -70, 70));
        // zegar
        double z = t[Tel.Zegar];
        WskFE("PIV_FE_INST_21_needle_1", (float)(z / 60 % 60 * 6)); WskFE("PIV_FE_INST_21_needle_2", (float)(z / 3600 % 12 * 30));
        // amperomierze i woltomierz (tablica 8, 9, 23–25); skale = tarcze z tools/models/tablica_el3d.py
        WskFE("NEEDLE_EL3D_09", Skala(t[Tel.PradGen0 + 2], 0, 150, -45, 45));
        WskFE("NEEDLE_EL3D_08", Skala(t[Tel.PradGen0], 0, 300, -45, 45));
        WskFE("NEEDLE_EL3D_25", Skala(t[Tel.PradGen0 + 1], 0, 300, -45, 45));
        WskFE("NEEDLE_EL3D_24", Skala(t[Tel.PradAku], -150, 150, -45, 45));
        WskFE("NEEDLE_EL3D_23", Skala(t[Tel.Woltomierz], 0, 30, -45, 45));
        // pochyłomierz (rys. 27-9)
        if (wezly.ContainsKey("PIV_FE_INST_9_ball"))
        {
            float kulka = Mathf.Clamp(-t[Tel.Beta] / 0.15f + (t[Tel.NaWodzie] > 0.5f ? t[Tel.Prze] / 0.2f : 0), -1, 1);
            Przesun("PIV_FE_INST_9_ball", new Vector3(kulka * 0.03f, 0.004f * kulka * kulka, 0));
        }
        int lm = (int)t[Tel.LampkiMech];
        if (lampkaZasil != null) lampkaZasil.Visible = (lm & 1) != 0;
        Swiec(lampyPaliwa, (lm & 8) != 0);
        for (int i = 0; i < 2; i++) if (lampyPrzetl[i] != null) lampyPrzetl[i]!.Visible = (lm & (2 << i)) != 0;
        float jZeg = prad && Kabina.ObwodWl(k, Kabina.ObwOswTablic) ? Mathf.Max(k.W[Kabina.I("FE_PODSW_1")], k.W[Kabina.I("FE_PODSW_2")]) : 0;
        if (podswMech != null) podswMech.LightEnergy = 0.5f * jZeg;
        if (lampkiZegarow != null) { lampkiZegarow.EmissionEnabled = jZeg > 0.01f; lampkiZegarow.EmissionEnergyMultiplier = 0.8f * jZeg; }
        float jEl = prad && Kabina.ObwodWl(k, Kabina.ObwOswTablic) ? k.W[Kabina.I("FE_PODSW_EL")] : 0;
        if (podswEl != null) { podswEl.LightEnergy = 0.12f * jEl / Mathf.Sqrt(Math.Max(1f, Adaptacja)); podswEl.Visible = jEl > 0.01f; }
        if (lampkiDaszkow != null) { lampkiDaszkow.EmissionEnabled = jEl > 0.01f; lampkiDaszkow.EmissionEnergyMultiplier = 0.8f * jEl; }
        ZarzLampyPrzedzialow(k, prad);
    }
}
