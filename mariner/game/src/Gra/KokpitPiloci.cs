// Osprzęt przy fotelach pilotów z kokpitu 1.0 (Sim/KabinaPiloci.cs): ruch części i światło PANEL LIGHTS.
using System.Collections.Generic;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class Kokpit
{
    static readonly Dictionary<string, (Ruch[] Ruchy, string Kotwica, float R)> WizPil = UtworzPilotow();

    static Dictionary<string, (Ruch[], string, float)> UtworzPilotow()
    {
        var d = new Dictionary<string, (Ruch[], string, float)>();
        foreach (var s in new[] { "L", "P" })
        {   // osie z tools/models/kokpit_1_0_ruchome.py: Z = od płyty do pilota, X = poziomo
            d["NAWIEW_" + s] = (new[] { Rz("PIV_NAWIEW_" + s, 90, 0) }, "", 0.03f);
            d["TABL_JASNOSC_" + s] = (new[] { Rz("PIV_TABL_JASNOSC_" + s, 135, -135) }, "", 0.016f);
            d["TABL_BIALE_" + s] = (new[] { Rx("PIV_TABL_BIALE_" + s, 50, 0) }, "", 0.010f);
            d["TABL_CZERW_" + s] = (new[] { Rx("PIV_TABL_CZERW_" + s, 50, 0) }, "", 0.010f);
            d["ICS_RADIO_" + s] = (new[] { Rz("PIV_ICS_RADIO_" + s, 135, -135) }, "", 0.014f);
            d["WTYK_TEL_" + s] = (new[] { Pz("PIV_WTYK_TEL_" + s, 0.012f, 0) }, "", 0.010f);
            d["WTYK_MIC_" + s] = (new[] { Pz("PIV_WTYK_MIC_" + s, 0.012f, 0) }, "", 0.010f);
            d["WOLANT_PRZYCISK_" + s] = (new[] { Pz("PIV_WOLANT_PRZYCISK_" + s, 0, -0.0025f) }, "", 0.012f);
        }
        return d;
    }

    /// <summary>Klamki prowadnicy bocznej szybki (kokpit 1.0) leżą poza jej własnym uchwytem: klik w nie też przesuwa szybkę.</summary>
    void DodajKlamki(ElWiz e, string id)
    {
        if (id != "SZYBKA_L" && id != "SZYBKA_P") return;
        float zn = id[^1] == 'L' ? -1 : 1;
        foreach (var p in new[] { new Vector3(0.958f * zn, 3.337f, 3.28f), new Vector3(1.04f * zn, 3.365f, 3.775f) })
        {
            var n = new Node3D { Name = $"KOTW_{id}_KLAMKA_{e.Kotwice.Count + 1}", Position = p };
            AddChild(n); e.Kotwice.Add(n);
        }
    }

    static readonly Color BialeTablicy = new(1f, 0.85f, 0.7f), CzerwoneTablicy = new(1f, 0.16f, 0.08f);

    void ZbudujSwiatlaTablicy()
    {
        for (int i = 0; i < 2; i++)
            AddChild(swiatloTablicy[i] = new OmniLight3D { Position = new Vector3(i == 0 ? -0.45f : 0.45f, 3.36f, 2.94f), OmniRange = 0.65f, LightEnergy = 0, ShadowEnabled = false });
    }

    /// <summary>pr = prąd oświetlenia tablicy pilotów (0/1).</summary>
    void ZarzSwiatlaTablicy(StanKabiny k, float pr)
    {
        for (int i = 0; i < 2; i++)
        {
            if (swiatloTablicy[i] is not { } l) continue;
            string s = i == 0 ? "L" : "P";
            bool biale = k.Wl(Kabina.I("TABL_BIALE_" + s)), czerwone = k.Wl(Kabina.I("TABL_CZERW_" + s));
            l.LightColor = biale ? BialeTablicy : CzerwoneTablicy;   // oba naraz: białe przykrywa czerwone
            l.LightEnergy = biale || czerwone ? pr * k.W[Kabina.I("TABL_JASNOSC_" + s)] * (biale ? 0.4f : 0.22f) : 0;
        }
    }
}
