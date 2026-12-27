// Osprzęt przy fotelach pilotów z kokpitu 1.0 (Sim/KabinaPiloci.cs): ruch części. Bryły: tools/models/boki_3d.py.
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
        {   // Z = od płyty do pilota, X = poziomo
            d["WTYK_TEL_" + s] = (new[] { Pz("PIV_WTYK_TEL_" + s, 0.012f, 0) }, "", 0.010f);
            d["WTYK_MIC_" + s] = (new[] { Pz("PIV_WTYK_MIC_" + s, 0.012f, 0) }, "", 0.010f);
            d["WOLANT_PRZYCISK_" + s] = (new[] { Pz("PIV_WOLANT_PRZYCISK_" + s, 0, -0.0025f) }, "", 0.012f);
        }
        d["NAWIEW_P"] = (new[] { Rz("PIV_NAWIEW_P", 90, 0) }, "", 0.04f);   // jedyny wywietrznik jest na prawej burcie (rys. 9)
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
}
