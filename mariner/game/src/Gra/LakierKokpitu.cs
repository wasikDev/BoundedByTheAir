using Godot;
using System.Collections.Generic;

// Panel v2.0 (2026-12-15, z koncepcji GPT v15): materiały rodzin KP_* z modelu dostają shader lakier_kokpitu
// z atlasem zużycia (R krawędzie, G okluzja; drugie UV). Pozostałe materiały (tarcze, tabliczki, szkło, LIB) bez zmian.
public static class LakierKokpitu
{
    const string SciezkaShadera = "res://shadery/lakier_kokpitu.gdshader";

    // rodzina → (próg przetarć, brud, ziarno, kolor gołego metalu); kolor/metal/szorstkość bierzemy z materiału modelu
    static readonly Dictionary<string, (float Prog, float Brud, float Ziarno, Color Goly)> Rodziny = new()
    {
        ["KP_LakierCzarny"] = (0.60f, 0.45f, 0.05f, new Color(0.56f, 0.57f, 0.58f)),
        ["KP_Oprawa"] = (0.80f, 0.35f, 0.03f, new Color(0.50f, 0.51f, 0.52f)),
        ["KP_LakierZielony"] = (0.50f, 0.50f, 0.05f, new Color(0.58f, 0.59f, 0.60f)),
        ["KP_Bakelit"] = (0.70f, 0.30f, 0.03f, new Color(0.10f, 0.08f, 0.06f)),   // bakelit się wyciera do jaśniejszego brązu, nie do metalu
        ["KP_Aluminium"] = (0.70f, 0.40f, 0.04f, new Color(0.80f, 0.81f, 0.82f)),
    };

    public static void Zastosuj(Node korzen, string sciezkaMaski)
    {
        var maska = ResourceLoader.Exists(sciezkaMaski) ? GD.Load<Texture2D>(sciezkaMaski) : null;
        var shader = GD.Load<Shader>(SciezkaShadera);
        var gotowe = new Dictionary<Material, ShaderMaterial>();
        foreach (var mi in Siatki(korzen))
        {
            var mesh = mi.Mesh; if (mesh == null) continue;
            for (int s = 0; s < mesh.GetSurfaceCount(); s++)
            {
                if (mesh.SurfaceGetMaterial(s) is not StandardMaterial3D m) continue;
                if (!Rodziny.TryGetValue(m.ResourceName, out var r)) continue;
                if (!gotowe.TryGetValue(m, out var sm))
                {
                    sm = new ShaderMaterial { Shader = shader, ResourceName = m.ResourceName };
                    sm.SetShaderParameter("kolor", m.AlbedoColor);
                    sm.SetShaderParameter("metal", m.Metallic);
                    sm.SetShaderParameter("szorstkosc", m.Roughness);
                    sm.SetShaderParameter("maska", maska);
                    sm.SetShaderParameter("z_maska", maska != null);
                    sm.SetShaderParameter("prog_przetarc", r.Prog);
                    sm.SetShaderParameter("brud", r.Brud);
                    sm.SetShaderParameter("ziarno", r.Ziarno);
                    sm.SetShaderParameter("goly_metal", r.Goly);
                    gotowe[m] = sm;
                }
                mi.SetSurfaceOverrideMaterial(s, sm);
            }
        }
    }

    static IEnumerable<MeshInstance3D> Siatki(Node n)
    {
        if (n is MeshInstance3D m) yield return m;
        foreach (var c in n.GetChildren()) foreach (var x in Siatki(c)) yield return x;
    }
}
