// Trawa wokół bazy: kępki w kaflach 12 m, widoczne do ok. 34 m od kamery. Nie rosną na drogach, placu, plaży i pod budynkami.
// Kolor i plamy piachu liczy shadery/trawa.gdshader z tego samego szumu co grunt. Gęstość i wysokość zgadnięte.
using System;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class TrawaBazy : Node3D
{
    const double Kafel = 12, Krok = 0.36; const float Zasieg = 34;
    public ShaderMaterial Mat = null!;

    public override void _Ready()
    {
        if (!BazaLadowa.Jest || DisplayServer.GetName() == "headless") return;
        Mat.SetShaderParameter("zasieg", Zasieg);
        var kepka = Kepka(); var los = new Random(1944); int n = (int)(Kafel / Krok);
        for (double kz = -66; kz < 102; kz += Kafel)
            for (double kx = -40; kx < 140; kx += Kafel)
            {
                var t = new System.Collections.Generic.List<Transform3D>();
                for (int j = 0; j < n; j++)
                    for (int i = 0; i < n; i++)
                    {
                        double x = kx + (i + los.NextDouble()) * Krok, z = kz + (j + los.NextDouble()) * Krok, r = los.NextDouble(), o = los.NextDouble() * Math.Tau;
                        if (BazaLadowa.Goly(x, z, -0.12 + 0.2 * r)) continue;
                        var s = BazaLadowa.Swiat(new W3(x, 0, z));
                        double d = Atole.OdlBrzegu(s.X, s.Z); if (d < 13 + 4 * r) continue;      // za pasem plaży
                        float sk = (float)(0.50 + 0.60 * r);
                        t.Add(new Transform3D(Basis.Identity.Rotated(Vector3.Up, (float)o).Scaled(new Vector3(sk, sk, sk)), new Vector3((float)(x - kx), (float)Atole.WysokoscBrzegu(d) - 0.01f, (float)(z - kz))));
                    }
                if (t.Count == 0) continue;
                for (int k = t.Count - 1; k > 0; k--) { int m = los.Next(k + 1); (t[k], t[m]) = (t[m], t[k]); }    // losowa kolejność: słabszy preset rysuje równomiernie rzadszą trawę
                var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = kepka, InstanceCount = t.Count, VisibleInstanceCount = t.Count * (Ustawienia.D.Czastki switch { 0 => 40, 1 => 70, _ => 100 }) / 100 };
                for (int k = 0; k < t.Count; k++) { mm.SetInstanceTransform(k, t[k]); mm.SetInstanceCustomData(k, new Color((float)los.NextDouble(), 0, 0)); }
                AddChild(new MultiMeshInstance3D { Multimesh = mm, Position = new Vector3((float)kx, 0, (float)kz), MaterialOverride = Mat,
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, VisibilityRangeEnd = Zasieg + 8 });
            }
    }

    /// <summary>Kępka ok. 25 cm: 9 źdźbeł po 3 trójkąty; alfa koloru = wysokość na źdźble (wiatr).</summary>
    static ArrayMesh Kepka()
    {
        var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles); var los = new Random(7); float L() => (float)los.NextDouble();
        Color dol = new(0.050f, 0.070f, 0.022f), gora = new(0.150f, 0.185f, 0.065f);
        for (int i = 0; i < 9; i++)
        {
            float a = i * 2.39996f + L() * 0.6f, h = 0.15f + 0.17f * L(), wych = 0.05f + 0.16f * L(), sz = 0.008f + 0.006f * L();
            var kier = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); var bok = new Vector3(-kier.Z, 0, kier.X) * sz; var p0 = kier * (0.03f + 0.13f * L());
            Vector3 p1 = p0 + kier * wych * 0.35f + Vector3.Up * h * 0.6f, p2 = p0 + kier * wych + Vector3.Up * h;
            void W(Vector3 p, float u) { var c = dol.Lerp(gora, u); c.A = u; st.SetColor(c); st.SetNormal((kier + Vector3.Up * 0.5f).Normalized()); st.AddVertex(p); }
            W(p0 - bok, 0); W(p0 + bok, 0); W(p1 + bok * 0.8f, 0.6f); W(p0 - bok, 0); W(p1 + bok * 0.8f, 0.6f); W(p1 - bok * 0.8f, 0.6f); W(p1 - bok * 0.8f, 0.6f); W(p1 + bok * 0.8f, 0.6f); W(p2, 1);
        }
        return st.Commit();
    }
}
