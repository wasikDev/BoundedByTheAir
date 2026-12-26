// Widoczne płyty pancerne (Sim/Pancerz.cs), których nie ma w modelu samolotu: sześć za pokładem lotniczym, za włazami burtowymi, przy przewodach
// paliwa i osłony ciała strzelców w wieżyczkach (obracają się z nimi). Płyty za fotelami pilotów i przed twarzą strzelców są w modelach.
// Proste blachy ze śrubami w miejscach, w których zatrzymują pociski; kształt i śruby zgadnięte.
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class PancerzWizual : Node3D
{
    readonly Pancerz p = new();
    readonly MeshInstance3D[] oslony = new MeshInstance3D[Pancerz.Wiezyczki.Length];

    public override void _Ready()
    {
        Name = "PancerzWizual";
        var farba = new StandardMaterial3D { AlbedoColor = new Color("5a6547"), Metallic = 0.25f, Roughness = 0.62f };
        var stal = new StandardMaterial3D { AlbedoColor = new Color(0.30f, 0.31f, 0.30f), Metallic = 0.7f, Roughness = 0.45f };
        for (int i = 2; i < Pancerz.Stale; i++) AddChild(Blacha(p.Plyty[i], farba, stal));
        for (int i = 0; i < oslony.Length; i++) AddChild(oslony[i] = Blacha(p.Plyty[Pancerz.Stale + 2 * i], farba, stal));
    }

    static Vector3 W(W3 v) => new((float)v.X, (float)v.Y, (float)v.Z);
    static Transform3D Polozenie(in Plyta b) => new(new Basis(W(b.U), W(b.V), W(b.Normalna)), W(b.Srodek));

    static MeshInstance3D Blacha(in Plyta b, Material farba, Material stal)
    {
        float w = (float)b.Pu * 2, h = (float)b.Pv * 2, g = (float)b.Mm / 1000;
        var mi = new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(w - 0.001f, h - 0.001f, g) }, MaterialOverride = farba, Transform = Polozenie(b) };   // 1 mm szpary między sąsiednimi
        var sruba = new CylinderMesh { TopRadius = 0.009f, BottomRadius = 0.011f, Height = g + 0.012f, RadialSegments = 6, Rings = 1 };
        foreach (int x in new[] { -1, 1 })
            foreach (int y in new[] { -1, 1 })
                mi.AddChild(new MeshInstance3D { Mesh = sruba, MaterialOverride = stal, Position = new Vector3(x * (w / 2 - 0.035f), y * (h / 2 - 0.035f), 0), RotationDegrees = new Vector3(90, 0, 0) });
        return mi;
    }

    /// <summary>Co klatkę: osłony strzelców za wieżyczkami (kąty jak w Strzelanie.Kierunek).</summary>
    public void Krok(Strzelanie strz)
    {
        Obroc(p, strz);
        for (int i = 0; i < oslony.Length; i++) oslony[i].Transform = Polozenie(p.Plyty[Pancerz.Stale + 2 * i]);
    }

    /// <summary>Płyty wieżyczek tam, gdzie teraz celują; wieżyczka ogonowa liczy azymut od tyłu.</summary>
    public static void Obroc(Pancerz p, Strzelanie strz)
    {
        for (int i = 0; i < Pancerz.Wiezyczki.Length; i++)
            if (strz.St.TryGetValue(Pancerz.Wiezyczki[i], out var k)) p.Obroc(i, k.Az + (k.Klucz == "TAIL" ? System.Math.PI : 0), k.El);
    }
}
