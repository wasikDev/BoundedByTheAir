// Czytelność napisów i tarcz we wszystkich stanowiskach (uwaga usera 2026-12-23: „popraw czytelność paneli i napisów przy przyrządach”).
//  - filtr anizotropowy: panele oglądane z ukosa nie rozmywają liter,
//  - doświetlenie w dzień: jasna farba liter dostaje trochę własnego światła (barwa z tekstury × Doswietlenie × pora dnia), bo oko
//    przyzwyczajone do półmroku kabiny czyta białe litery w cieniu, a ekspozycja gry nie. To ułatwienie gry, nie fizyka.
//    W nocy wygasa do zera: nic nie świeci bez prądu, zostają lampy i farba pod UV.
using System;
using System.Collections.Generic;
using Godot;

namespace Mariner.Gra;

public partial class Kokpit
{
    /// <summary>Siła doświetlenia w pełnym słońcu (ocena na zrzutach, nie pomiar). Czarne tło zostaje czarne, bo mnoży je tekstura.</summary>
    const float Doswietlenie = 0.22f;

    // części nazw materiałów z literami i tarczami; atlasy nawigatora i środka (meble, mapy) dostają tylko filtr
    static readonly string[] MaterialyNapisow =
    {
        "INST_Tarcza", "INT_Tabliczka", "KP_legend", "KP_plate", "NADRUKI_PILOTOW", "NADRUKI_STANOWISK", "FE_DialAtlas", "FE_SwitchDialAtlas",
        "FE_SwitchLabels", "FE_EngineLabels", "FE_Fuel_Labels", "RADIO_NAPISY", "RADIO_TARCZE", "RADAR_panele", "BOM_panele", "LOOP_DIAL",
    };
    static readonly string[] MaterialyZUkosa = { "NAV_ATLAS", "RADIO_ATLAS", "RADIO_DIAL" };

    readonly List<StandardMaterial3D> napisy = new();

    /// <summary>Raz po wczytaniu modeli i podmianach materiałów.</summary>
    void ZbierzNapisy()
    {
        var byly = new HashSet<ulong>();
        foreach (var mi in Siatki(this))
            for (int s = 0; s < (mi.Mesh?.GetSurfaceCount() ?? 0); s++)
            {
                if ((mi.GetSurfaceOverrideMaterial(s) ?? mi.Mesh!.SurfaceGetMaterial(s)) is not StandardMaterial3D { AlbedoTexture: not null } m || !byly.Add(m.GetInstanceId())) continue;
                bool Jest(string[] lista) => Array.Exists(lista, m.ResourceName.Contains);
                bool napis = Jest(MaterialyNapisow);
                if (!napis && !Jest(MaterialyZUkosa)) continue;
                m.TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic;
                if (!napis || m.EmissionEnabled) continue;
                m.EmissionTexture = m.AlbedoTexture;
                m.EmissionOperator = BaseMaterial3D.EmissionOperatorEnum.Multiply;
                napisy.Add(m);
            }
    }

    /// <summary>Co klatkę, przed światłem UV tarcz pilotów (UV nadpisuje tarcze, gdy jest silniejsze).</summary>
    void OswietlNapisy()
    {
        float e = Doswietlenie * Mathf.SmoothStep(0.15f, 0.8f, Swiat.DzienTeraz);
        foreach (var m in napisy)
        {
            m.EmissionEnabled = e > 0.001f;
            m.Emission = Colors.White;
            m.EmissionEnergyMultiplier = e;
        }
    }
}
