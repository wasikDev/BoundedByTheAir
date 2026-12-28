// Niuanse przyrządów wspólne dla wszystkich stanowisk:
// - wskazówki nie skaczą do wartości, tylko dochodzą do niej jak prawdziwy ustrój (sprężyna z tłumieniem: mierniki
//   elektryczne lekko przerzucają, wariometr się spóźnia, żyroskopy płyną gładko, zegary bez tłumienia),
//   a od silników, fal i trzepotania drżą (Drgania.Igla);
// - lampki żarowe rozjarzają się i gasną z bezwładnością włókna, przy niskim napięciu świecą słabiej.
using System;
using System.Collections.Generic;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class Kokpit
{
    /// <summary>Wyłącza bezwładność wskazówek i lampek (zrzuty kalibracyjne, testy).</summary>
    public static bool BezBezwladnosci;

    record struct StanIgly(float Kat, float Pred, float Omega, float Zeta, bool Drzy, int Ziarno);
    readonly Dictionary<string, StanIgly> igly = new();
    float dtWsk = 1f / 60f;
    bool igliPierwsze = true;

    static StanIgly Rodzaj(string piv, float kat)
    {
        string p = piv.ToUpperInvariant();
        int ziarno = piv.GetHashCode() & 0x3FF;
        // zegary: wskazówki skaczą razem z mechanizmem (bez tłumienia)
        if (p.Contains("NEEDLE_05") || p.Contains("ZEG3D_09_") || p.Contains("ZEG3D_18_") || p.Contains("CLOCK") || p.EndsWith("NEEDLE_36"))
            return new StanIgly(kat, 0, 0, 0, false, ziarno);
        // wariometr: z natury opóźniony (kapilara), pływa
        if (p.EndsWith("NEEDLE_03") || p.EndsWith("NEEDLE_15")) return new StanIgly(kat, 0, 3.5f, 1.0f, true, ziarno);
        // żyroskopy i kompasy: gładko, bez drżenia
        if (p.EndsWith("NEEDLE_06") || p.Contains("INST_06_COURSE") || p.EndsWith("NEEDLE_21") || p.EndsWith("NEEDLE_32") || p.Contains("COMPASS") || p.Contains("INST_33_CARD"))
            return new StanIgly(kat, 0, 5f, 0.95f, false, ziarno);
        // mierniki magnetoelektryczne (radio, amperomierze): szybkie, z przerzutem
        if (p.Contains("METER") || p.Contains("EL3D")) return new StanIgly(kat, 0, 16f, 0.42f, true, ziarno);
        // wysokościomierze: mechanizm z przekładnią, spokojnie
        if (p.Contains("ALT") || p.Contains("NEEDLE_19_") || p.Contains("NEEDLE_13_")) return new StanIgly(kat, 0, 7f, 0.9f, true, ziarno);
        return new StanIgly(kat, 0, 11f, 0.62f, true, ziarno);   // manometry, termometry, obrotomierze
    }

    /// <summary>Kąt wskazówki po bezwładności (stopnie, ten sam układ co cel).</summary>
    float Igla(string piv, float cel)
    {
        if (BezBezwladnosci || Kalibracja != null) return cel;
        if (!igly.TryGetValue(piv, out var s)) { igly[piv] = Rodzaj(piv, cel); return cel; }
        if (s.Omega <= 0) return cel;
        float d = cel - s.Kat;
        if (Mathf.Abs(d) > 265) { s.Kat += 360 * Mathf.Sign(d); d = cel - s.Kat; }   // przejście przez 0/360 (kompasy, wysokościomierze)
        float h = Mathf.Min(dtWsk, 0.05f);
        int n = h > 0.02f ? 2 : 1;   // przy niskim fps dwa podkroki (stabilność przy omega 16)
        for (int i = 0; i < n; i++)
        {
            float hh = h / n;
            float acc = s.Omega * s.Omega * (cel - s.Kat) - 2 * s.Zeta * s.Omega * s.Pred;
            s.Pred += acc * hh;
            s.Kat += s.Pred * hh;
        }
        igly[piv] = s;
        return s.Drzy ? s.Kat + Drgania.Igla(s.Ziarno) : s.Kat;
    }

    // ------------------------------------------------------------------ lampki żarowe
    readonly Dictionary<MeshInstance3D, (float Poziom, float Energia, Color Albedo)> lampyZar = new();

    /// <summary>Po logice lampek (która ustawia Visible): rozżarzenie i gaśnięcie włókna, jasność od napięcia.</summary>
    void ZarzLampki(float napiecie)
    {
        if (igliPierwsze) { igliPierwsze = false; foreach (var (m, mat) in lampki) lampyZar[m] = (0, mat.EmissionEnergyMultiplier, mat.AlbedoColor); }
        float jas = Mathf.Clamp((napiecie - 16f) / 12f, 0.15f, 1.05f);   // 28 V = pełna, przy akumulatorze 24 V ciemniej
        float h = Mathf.Min(dtWsk, 0.1f);
        foreach (var (m, mat) in lampki)
        {
            if (!lampyZar.TryGetValue(m, out var z)) continue;
            float cel = m.Visible ? jas : 0;
            if (BezBezwladnosci) z.Poziom = cel;
            else z.Poziom += (cel - z.Poziom) * (1 - Mathf.Exp(-h / (cel > z.Poziom ? 0.06f : 0.12f)));
            lampyZar[m] = z;
            m.Visible = z.Poziom > 0.01f;
            if (!m.Visible) continue;
            float p = z.Poziom * z.Poziom;   // włókno: jasność rośnie szybciej niż prąd, przy rozżarzaniu najpierw czerwienieje
            mat.EmissionEnergyMultiplier = z.Energia * p;
            mat.AlbedoColor = z.Albedo.Lerp(new Color(0.06f, 0.03f, 0.02f), 1 - Mathf.Clamp(z.Poziom * 1.5f, 0, 1));
        }
    }
}
