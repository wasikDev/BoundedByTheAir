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
        "INST_Tarcza", "INT_Tabliczka", "KP_legend", "KP_plate", "NADRUKI_PILOTOW", "PU_napisy", "NADRUKI_STANOWISK", "FEG_",
        "NAV2_NAPISY", "NAV2_TARCZE", "RADIO_NAPISY", "RADIO_TARCZE", "RADAR_panele", "BOM_panele", "LOOP_DIAL",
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
        if (tarcze != null && farbaTarcz != null) tarcze.EmissionTexture = tarcze.AlbedoTexture;
    }

    // ------------------------------------------------------------------ farba fluorescencyjna tarcz pod lampami UV
    /// <summary>Jasność farby cyfr i wskazówek pod pełnym światłem UV (ocena na zrzutach). Świeci farba, nie tło tarczy ani blacha.</summary>
    const float JasnoscFarby = 1.9f;
    static readonly Color FarbaUv = new(0.62f, 1f, 0.5f);   // blada zieleń (ocena)
    ImageTexture? farbaTarcz;

    /// <summary>Po OswietlNapisy: uv = natężenie lamp fluorescencyjnych 0…1. W dzień wygrywa zwykłe doświetlenie.</summary>
    void OswietlFarbeUv(float uv)
    {
        float e = uv * JasnoscFarby / Mathf.Sqrt(Math.Max(1f, Adaptacja)) * (1 - Mathf.SmoothStep(0.15f, 0.8f, Swiat.DzienTeraz));
        foreach (var w in wskazowki)
        {
            w.EmissionEnabled = e > 0.01f;
            w.Emission = FarbaUv; w.EmissionEnergyMultiplier = e;
        }
        if (tarcze == null || e <= 0.01f) return;
        farbaTarcz ??= MaskaFarby(tarcze.AlbedoTexture);
        tarcze.EmissionEnabled = true; tarcze.EmissionTexture = farbaTarcz;
        tarcze.EmissionOperator = BaseMaterial3D.EmissionOperatorEnum.Multiply;
        tarcze.Emission = FarbaUv; tarcze.EmissionEnergyMultiplier = e;
    }

    /// <summary>Z atlasu tarcz zostają tylko jasne cyfry i kreski (farba fluorescencyjna); tło, niebo i ziemia horyzontu są czarne.</summary>
    static ImageTexture MaskaFarby(Texture2D tarcze)
    {
        var obraz = tarcze.GetImage();
        if (obraz.IsCompressed()) obraz.Decompress();
        obraz.ClearMipmaps(); obraz.Convert(Image.Format.Rgb8);
        var d = obraz.GetData(); var m = new byte[d.Length / 3];
        for (int i = 0, k = 0; i < m.Length; i++, k += 3)
        {
            int naj = Math.Max(d[k], Math.Max(d[k + 1], d[k + 2])), min = Math.Min(d[k], Math.Min(d[k + 1], d[k + 2]));
            m[i] = (byte)Math.Clamp((min - 90) * 255 / 110 - (naj - min), 0, 255);   // jasne i mało nasycone; próg dobrany do atlasu
        }
        var maska = Image.CreateFromData(obraz.GetWidth(), obraz.GetHeight(), false, Image.Format.L8, m);
        maska.GenerateMipmaps();
        return ImageTexture.CreateFromImage(maska);
    }
}
