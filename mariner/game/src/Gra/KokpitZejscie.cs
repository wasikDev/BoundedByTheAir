// Zejście 53 z pokładu lotniczego do kuchni: ZEJSCIE.glb (tools/models/zejscie.py) — rama otworu, drabinka z poręczami i klapa.
// Drabinka wznosi się do dziobu (profil LADDER_53 w geometrii). Klapa ma zawias od strony osi kadłuba i po otwarciu leży płasko
// na pokładzie: nie zasłania radia ani wyjścia. Zamknięta jest podłogą (Wnetrze.KlapaZamknieta). Układ i klapa: założenie gry (C).
using Godot;

namespace Mariner.Gra;

public partial class Kokpit
{
    const string SciezkaZejscia = "res://assets/stanowiska/ZEJSCIE.glb";
    static readonly Vector3 ZawiasKlapy = new(0.180f, 2.262f, 6.02f);   // ta sama stała w tools/models/zejscie.py

    void ZbudujZejscie()
    {
        var klapa = Wezel("AW_WLAZ_53", ZawiasKlapy);
        // uchwyt w szczelinie na wylot: widać go i z wierzchu, i gdy klapa leży spodem do góry
        var uchwyt = Wezel("AW_WLAZ_53_UCHWYT", new Vector3(0.437f, -0.017f, 0), klapa);
        Bryla(uchwyt, new BoxMesh { Size = new Vector3(0.012f, 0.012f, 0.116f) }, Mat(new Color(0.06f, 0.06f, 0.06f), 0.6f, 0.5f), Vector3.Zero);
        if (!ResourceLoader.Exists(SciezkaZejscia)) { GD.PrintErr("Kokpit: brak " + SciezkaZejscia); return; }
        var n = GD.Load<PackedScene>(SciezkaZejscia).Instantiate<Node3D>();
        AddChild(n);
        // deski klapy: ta sama tekstura i ten sam rzut z góry co pokład (u = 0,4 x + 0,5, v = 0,2 s), więc słoje się schodzą
        var deski = new StandardMaterial3D
        {
            AlbedoTexture = GD.Load<Texture2D>("res://assets/samolot/PBM3D_gra_PBM_RC1_Deck.jpg"), Metallic = 0.08f, Roughness = 0.56f,
            Uv1Triplanar = true, Uv1Scale = new Vector3(0.4f, 0.4f, 0.2f), Uv1Offset = new Vector3(0.5f + 0.4f * ZawiasKlapy.X, 0, 0.2f * ZawiasKlapy.Z),
        };
        foreach (var mi in Siatki(n))
            for (int s = 0; s < (mi.Mesh?.GetSurfaceCount() ?? 0); s++)
                if (mi.Mesh!.SurfaceGetMaterial(s)?.ResourceName == "ZE_deska") mi.SetSurfaceOverrideMaterial(s, deski);
        if (n.FindChild("ZEJSCIE_KLAPA", true, false) is Node3D c) { c.Owner = null; c.GetParent().RemoveChild(c); klapa.AddChild(c); }
    }
}
