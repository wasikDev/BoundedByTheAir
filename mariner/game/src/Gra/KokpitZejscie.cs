// Zejście 53 z pokładu lotniczego: ZEJSCIE.glb (tools/models/zejscie.py) — schodki z lewego przejścia, ścianka i drzwi tuż przed
// stanowiskiem mechanika (AN 01-35ED-1 I-1a, SAD s. 85). Od 2026-12-26 zamiast klapy w podłodze. Drzwi otwierają się nad schodki
// i kładą na ściance za stołem nawigatora; zamknięte zatrzymują idącego (Wnetrze.DrzwiZamkniete). Wymiary i okucia: ocena (C).
using Godot;

namespace Mariner.Gra;

public partial class Kokpit
{
    const string SciezkaZejscia = "res://assets/stanowiska/ZEJSCIE.glb";
    static readonly Vector3 ZawiasDrzwi = new(-0.250f, 2.262f, 6.126f);   // ta sama stała w tools/models/zejscie.py

    void ZbudujZejscie()
    {
        var drzwi = Wezel("AW_WLAZ_53", ZawiasDrzwi);
        Wezel("AW_WLAZ_53_UCHWYT", new Vector3(0, 0.84f, 0.46f), drzwi);   // klamka
        if (!ResourceLoader.Exists(SciezkaZejscia)) { GD.PrintErr("Kokpit: brak " + SciezkaZejscia); return; }
        var n = GD.Load<PackedScene>(SciezkaZejscia).Instantiate<Node3D>();
        AddChild(n);
        // łata po dawnej klapie: ta sama tekstura i ten sam rzut z góry co pokład (u = 0,4 x + 0,5, v = 0,2 s), więc słoje się schodzą
        var deski = new StandardMaterial3D
        {
            AlbedoTexture = GD.Load<Texture2D>("res://assets/samolot/PBM3D_gra_PBM_RC1_Deck.jpg"), Metallic = 0.08f, Roughness = 0.56f,
            Uv1Triplanar = true, Uv1Scale = new Vector3(0.4f, 0.4f, 0.2f), Uv1Offset = new Vector3(0.5f, 0, 0),
        };
        foreach (var mi in Siatki(n))
            for (int s = 0; s < (mi.Mesh?.GetSurfaceCount() ?? 0); s++)
                if (mi.Mesh!.SurfaceGetMaterial(s)?.ResourceName == "ZE_deska") mi.SetSurfaceOverrideMaterial(s, deski);
        if (n.FindChild("ZEJSCIE_DRZWI", true, false) is Node3D c) { c.Owner = null; c.GetParent().RemoveChild(c); drzwi.AddChild(c); }
    }
}
