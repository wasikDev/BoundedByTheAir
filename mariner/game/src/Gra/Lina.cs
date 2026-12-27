// Lina na wodzie (kotwiczna, tratwy): rura z punktów świata, siatka składana co klatkę.
using System.Collections.Generic;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class Lina : MeshInstance3D
{
    readonly ImmediateMesh siatka = new(); readonly StandardMaterial3D mat; readonly float r;
    const int Boki = 6;

    public Lina(float srednica, Color kolor)
    {
        r = srednica / 2; Mesh = siatka; mat = new StandardMaterial3D { AlbedoColor = kolor, Roughness = 0.95f };
        VisibilityRangeEnd = 400;
    }

    public void Ustaw(List<Vector3> p)
    {
        siatka.ClearSurfaces(); Visible = p.Count > 1; if (!Visible) return;
        siatka.SurfaceBegin(Mesh.PrimitiveType.Triangles, mat);
        var kr = new Vector3[p.Count, Boki];
        for (int i = 0; i < p.Count; i++)
        {
            var t = (p[Mathf.Min(i + 1, p.Count - 1)] - p[Mathf.Max(i - 1, 0)]).Normalized();
            var a = t.Cross(Mathf.Abs(t.Y) > 0.9f ? Vector3.Right : Vector3.Up).Normalized(); var b = t.Cross(a);
            for (int k = 0; k < Boki; k++) { float f = Mathf.Tau * k / Boki; kr[i, k] = a * Mathf.Cos(f) + b * Mathf.Sin(f); }
        }
        void W(int i, int k) { siatka.SurfaceSetNormal(kr[i, k]); siatka.SurfaceAddVertex(p[i] + kr[i, k] * r); }
        for (int i = 0; i + 1 < p.Count; i++)
            for (int k = 0; k < Boki; k++)
            {
                int m = (k + 1) % Boki;
                W(i, k); W(i + 1, k); W(i, m); W(i, m); W(i + 1, k); W(i + 1, m);
            }
        siatka.SurfaceEnd();
    }
}
