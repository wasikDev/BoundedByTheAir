// Lampki na giętkim ramieniu przy stanowiskach radiooperatora i mechanika (prośba użytkownika 2026-12-21: „w środku ciemno,
// radiooperator nie ma żadnej lampki”). Wzorem lampek stołowych z epoki (np. lampka typu C-4A/C-5A na wysięgniku): klosz na
// giętkim ramieniu, wyłącznik z przyciemnianiem na kloszu. Położenie i typ — założenie gry (C), w AN 01-35ED-1 ich nie opisano.
// Zasilanie: obwód U3 „oświetlenie tablicy mechanika i lampki stanowisk” (jak lampki nawigatora).
namespace Mariner.Sim;

public static partial class Kabina
{
    static void DodajLampki()
    {
        P("RADIO_LAMPA", "Lampka stołu radiooperatora (giętkie ramię)", 0, "OFF", "przyciemniona", "pełna");
        Def[^1].Stanowisko = "radio";
        P("FE_LAMPA", "Lampka stanowiska mechanika (giętkie ramię)", 0, "OFF", "przyciemniona", "pełna");
        Def[^1].Stanowisko = "mechanik";
        // skrzynka PANEL LIGHTS nad tablicami mechanika (model GPT RC6A; w AN 01-35ED-1 jej nie ma): gałki od lewej jak tablice;
        // trzecią (C) zasłania garb tablicy zegarów PBM-3D, która ma własne lampki pod daszkami (PANEL LIGHT)
        foreach (var (g, n) in new[] { ("A", "dźwigniami silników (ENGINE CONTROLS)"), ("B", "tablicą elektryczną (ELECTRICAL PANEL)") })
        {
            C($"FE_LAMPY_{g}", $"Świetlówka nad {n} — PANEL LIGHTS {g}", 0, 1, 0, WlWyl);
            Def[^1].Stanowisko = "mechanik";
        }
    }

    /// <summary>Jasność lampki stanowiska 0..1 z położenia przełącznika (OFF / przyciemniona / pełna).</summary>
    public static float JasnoscLampki(int poz) => poz switch { 1 => 0.35f, 2 => 1f, _ => 0f };
}
