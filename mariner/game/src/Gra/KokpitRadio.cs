// Stanowisko radiooperatora w grze: STATION_RADIO.glb (tools/models/radio_v2.py: aparatura od nowa wg zdjęć RAX-1, DZ-2, LM-13
// i rysunków AN 53 i 66; fotel, stół, półki i bęben z GPT RADIOOPERATOR v11) i konstrukcja przedziału (KONSTRUKCJA_PRZEDZIAL.glb). Panele patrzą w stronę radiooperatora (−X), pivoty mają obrót zerowy (osie modelu):
// pokrętła obracają się wokół X (+θ = w prawo dla patrzącego), dźwigienki wokół Z (w spoczynku do góry pod ok. 36°; +72° = w dół),
// wskazówki mierników w spoczynku pionowo. Kąty przełączników dobrane do napisów na płytach (radio_v2.py).
using System;
using System.Collections.Generic;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class Kokpit
{
    static Ruch Dz2(string w) => Rz(w, 72, 0);             // 0 = w dół, 1 = do góry
    static Ruch Dz3(string w) => Rz(w, 72, 36, 0);         // 0 = w dół, 1 = środek, 2 = do góry
    static Ruch Pokr(string w) => Rx(w, 0, 270);            // pokrętło ciągłe
    static Ruch Skok(string w, int n, float krok = 40) { var k = new float[n]; for (int i = 0; i < n; i++) k[i] = krok * i; return Rx(w, k); }

    static readonly Dictionary<string, (Ruch[] Ruchy, string Kotwica, float R)> WizRadio = UtworzRadio();

    static Dictionary<string, (Ruch[] Ruchy, string Kotwica, float R)> UtworzRadio()
    {
        var d = new Dictionary<string, (Ruch[] Ruchy, string Kotwica, float R)>();
        void A(string id, Ruch r, float rad = 0.012f) => d[id] = (new[] { r }, "", rad);
        foreach (var r in Sim.Radio.Odbiorniki)
        {
            string p = $"PIV_RAX_{r}_";
            A($"RAX_{r}_WL", Rx(p + "MODE0", 22, 0, -30), 0.012f);     // gałka ze strzałką: MCW OFF CW
            A($"RAX_{r}_ARW", Rx(p + "MODE1", 18, -18), 0.012f);       // AVC MAN
            A($"RAX_{r}_TEL", Dz3(p + "RACK_OUTPUT"), 0.01f);    // tabliczka TEL A OFF TEL B
            // dźwignia BAND CHANGE: położenia jak napisy zakresów na płycie (4 albo 5)
            A($"RAX_{r}_ZAKRES", Sim.Radio.LiczbaZakresow(Array.IndexOf(Sim.Radio.Odbiorniki, r)) == 4
                ? Rx(p + "BAND", 0, 74, 128, 233) : Rx(p + "BAND", 0, 46, 92, 138, 222), 0.014f);
            d[$"RAX_{r}_STROJ"] = (new[] { Rx(p + "TUNING", 0, 1600), Rx(p + "DIAL", 0, -320) }, "", 0.02f);   // przekładnia 5:1, skala w okienku
            A($"RAX_{r}_TRYM", Pokr(p + "GAIN"));                 // tabliczka ANT. TRIM
            A($"RAX_{r}_GNIAZDO", Rx(p + "PHONES", 0, 0), 0.012f);
        }
        A("DZ_TRYB", Skok("PIV_DZ_SELECTOR", 2, 64), 0.018f);
        A("DZ_ZAKRES", Skok("PIV_DZ_RANGE", 3, 55), 0.018f);
        d["DZ_STROJ"] = (new[] { Rx("PIV_DZ_TUNE", 0, 1500), Rx("PIV_DZ_DIAL", 0, -300) }, "", 0.016f);
        A("DZ_GLOS", Pokr("PIV_DZ_VOLUME"), 0.015f);
        A("DZ_BFO", Dz2("PIV_DZ_SWITCH_0"), 0.01f);
        A("DZ_AUDIO", Dz2("PIV_DZ_SWITCH_1"), 0.01f);
        A("DZ_ZAS", Dz2("PIV_DZ_SWITCH_2"), 0.01f);
        A("DZ_SENS", Rx("PIV_DZ_UNILATERAL", 0, 60), 0.018f);
        // napęd ramy: wał z kołem i tarczą pod sufitem (NAPED_RAMY_DZ.glb, tools/models/naped_ramy_dz.py); oś X pivota = pion
        A("DZ_RAMA", Rx("PIV_DZ_LOOP_DRIVE", 0, 359.9f), 0.07f);
        const string g = "PIV_GO9_SECTION_";
        A("GO9_ZAS", Dz2(g + "1_TOP_SWITCH"), 0.01f);
        A("GO9_KANAL", Skok(g + "1_SELECTOR", 4), 0.016f);
        A("GO9_PA", Rx(g + "1_LOWKNOB", 0, 300), 0.022f);
        A("GO9_ANT", Rx(g + "1_TUNING", 0, 300), 0.025f);
        A("GO9_EMISJA", Dz2(g + "2_UPPER_SW_0"), 0.01f);
        A("GO9_WN", Dz2(g + "2_UPPER_SW_1"), 0.01f);
        A("GO9_ANTENA", Skok(g + "3_SELECTOR", 2, 72), 0.018f);
        A("RADIO_KLUCZ", Rz("PIV_RADIO_KEY_26003A", 0, 4), 0.03f);
        A("RADIO_ANTENA_WL", Rx("PIV_RADIO_TRAILING_REEL", 0, -3600), 0.08f);
        var pom = new (string Id, string W)[]
        {
            ("S1_DOL_1", "1_LOWKNOB2"), ("S1_DOL_2", "1_TOPKNOB"), ("S1_DOL_3", "1_BOTTOM_KNOB"),
            ("S2_DOL_1", "2_LOW_KNOB_0"), ("S2_DOL_2", "2_LOW_KNOB_1"), ("S2_DOL_3", "2_LOW_KNOB_2"),
            ("S3_GORA_1", "3_TOPKNOB_0"), ("S3_GORA_2", "3_TOPKNOB_1"), ("S3_SROD_1", "3_MIDKNOB_0"), ("S3_SROD_2", "3_MIDKNOB_1"),
            ("S3_ZAKRES", "3_BAND"), ("S3_DOL_1", "3_LOWKNOB"), ("S3_DOL_2", "3_BOTTOM_KNOB"),
        };
        foreach (var (id, w) in pom) A("GO9_" + id, Skok(g + w, 3, id == "S3_ZAKRES" ? 50 : 40), 0.02f);
        A("GO9_S3_DOL_SW", Rz(g + "3_BOTTOM_SW", 72, 36, 0), 0.01f);
        A("LM7_ZAS", Dz2("PIV_AUX_SWITCH0"), 0.01f);           // tabliczka POWER w skrzynce LM-7
        // tarcza jednostek (100 działek na obrót) i bęben setek: odczyt = kHz − 400 w zakresie LOW, jak w tabelce FREQ. CHECK na GO-9
        d["LM7_STROJ"] = (new[] { Rx("PIV_AUX_KNOB0", 0, -46 * 360), Rz("PIV_LM7_HUNDREDS", 0, -46 * 7.2f) }, "", 0.022f);
        A("LM7_KWARC", Dz2("PIV_LM7_CRYSTAL"), 0.01f);
        A("LM7_ZAKRES", Skok("PIV_LM7_BAND", 2, 52), 0.012f);
        A("LM7_KOREKTA", Rx("PIV_LM7_CORRECTOR", 0, 180), 0.012f);
        A("RL24_PTT", Px("PIV_RL24_PTT", 0, 0.004f), 0.02f);
        return d;
    }

    // mierniki GO-9: 0..1 → −50°..+50°
    void Miernik(string piv, float v) => ObrocX(piv, Igla(piv, -50 + 100 * Mathf.Clamp(v, 0, 1)));

    void ObrocX(string piv, float stopnie)
    {
        if (!wezly.TryGetValue(piv, out var n)) return;
        var t = t0[piv];
        n.Transform = new Transform3D(t.Basis * new Basis(X, Mathf.DegToRad(stopnie)), t.Origin);
    }

    bool fotelRadiaUstawiony, swiatlaRadiaSzukane;
    readonly List<StandardMaterial3D> skaleRadia = new(), tarczeGo9 = new();
    float zarSkal, zarGo9;

    /// <summary>Podświetlenie skal odbiorników (żarówki za szybkami skal) i tarcz mierników GO-9: osobne kopie materiałów.</summary>
    void SzukajSwiatelRadia()
    {
        swiatlaRadiaSzukane = true;
        foreach (var mi in Siatki(this))
        {
            string nm = mi.Name.ToString();
            bool skala = nm.StartsWith("STATION_RADIO_STATIC_RADIO_DIAL");
            bool miernik = nm.StartsWith("STATION_RADIO_GO9_") && nm.Contains("METER") && nm.EndsWith("RADIO_white");
            if (!skala && !miernik || mi.Mesh == null) continue;
            for (int s = 0; s < mi.Mesh.GetSurfaceCount(); s++)
            {
                if ((mi.GetSurfaceOverrideMaterial(s) ?? mi.Mesh.SurfaceGetMaterial(s)) is not StandardMaterial3D m) continue;
                var kop = (StandardMaterial3D)m.Duplicate();
                kop.EmissionEnabled = true;
                kop.Emission = skala ? new Color(1f, 0.62f, 0.28f) : new Color(1f, 0.92f, 0.8f);
                kop.EmissionEnergyMultiplier = 0;
                if (kop.AlbedoTexture != null)
                {   // Multiply: świecą cyfry i podziałka, nie całe tło (domyślne Add zalewało skalę)
                    kop.EmissionTexture = kop.AlbedoTexture;
                    kop.EmissionOperator = BaseMaterial3D.EmissionOperatorEnum.Multiply;
                }
                mi.SetSurfaceOverrideMaterial(s, kop);
                (skala ? skaleRadia : tarczeGo9).Add(kop);
            }
        }
    }

    void PokazRadio(float[] t, StanKabiny k)
    {
        if (!swiatlaRadiaSzukane) SzukajSwiatelRadia();
        if (t.Length >= Tel.Ile)
        {   // żarówki skal: z włącznikami odbiorników i napięciem, z bezwładnością włókna
            bool fe = t[Tel.Napiecie] > 18 && k.Wl(Kabina.I("FE_RADIO"));
            bool odb = fe && (k.Wl(Kabina.I("DZ_ZAS")) || Array.Exists(Sim.Radio.Odbiorniki, r => k.Poz(Kabina.I($"RAX_{r}_WL")) != 1));
            bool go9 = fe && k.Wl(Kabina.I("GO9_ZAS")) && k.Wl(Kabina.I("FE_SZ_NADAJNIK"));
            float jas = Mathf.Clamp((t[Tel.Napiecie] - 16f) / 12f, 0, 1.05f);
            float h = Mathf.Min(dtWsk, 0.1f);
            zarSkal += ((odb ? jas : 0) - zarSkal) * (1 - Mathf.Exp(-h / 0.1f));
            zarGo9 += ((go9 ? jas : 0) - zarGo9) * (1 - Mathf.Exp(-h / 0.1f));
            foreach (var m in skaleRadia) m.EmissionEnergyMultiplier = 0.9f * zarSkal * zarSkal;
            foreach (var m in tarczeGo9) m.EmissionEnergyMultiplier = 0.12f * zarGo9 * zarGo9;
        }
        if (!fotelRadiaUstawiony && wezly.TryGetValue("PIV_RADIO_CHAIR_SLIDE", out var fot))
        {   // radionamiernik DZ wisi na wysokości oczu od x 0,36: fotel na prowadnicy do tyłu (siedzisko gry x 0,10)
            fot.Position = t0["PIV_RADIO_CHAIR_SLIDE"].Origin + new Vector3(-0.32f, 0, 0);
            fotelRadiaUstawiony = true;
        }
        if (t.Length < Tel.Ile) return;
        const string g = "PIV_GO9_SECTION_";
        float wn = t[Tel.Go9Wysokie];
        int pm = k.Poz(Kabina.I("GO9_S1_DOL_3"));                      // przełącznik miernika sekcji 1: antena / anoda / siatka
        Miernik(g + "1_TOPMETER", pm == 0 ? t[Tel.Go9Antena] : pm == 1 ? t[Tel.Go9Anoda] : t[Tel.Go9Anoda] * 0.4f * wn);
        Miernik(g + "1_MIDMETER", t[Tel.Go9Anoda] * 0.4f * wn);       // prąd siatki (orientacyjnie)
        Miernik(g + "2_METER_0", t[Tel.Go9Anoda]);                   // prąd anody stopnia mocy
        Miernik(g + "2_METER_1", wn * 0.85f);                         // wysokie napięcie
        Miernik(g + "3_TOPMETER", t[Tel.Go9Grzanie] * 0.8f);          // żarzenie
        Miernik(g + "3_METER_0", t[Tel.Go9Anoda] * 0.6f);             // modulator
        Miernik(g + "3_METER_1", Mathf.Max(0, t[Tel.AntenaWl]));       // licznik anteny wleczonej
    }
}
