// Tańsze rysowanie kabiny bez zmiany wyglądu (przegląd wydajności 2026-12-26):
//  - drobne części znikają z daleka (zasięg wg rozmiaru), więc widok z zewnątrz nie rysuje gałek i nitów, których i tak nie widać;
//  - cień dużych brył kabiny rzuca jedna uproszczona siatka (tylko cień) zamiast kilkudziesięciu powierzchni w pełnej szczegółowości.
using System;
using System.Collections.Generic;
using Godot;

namespace Mariner.Gra;

public partial class Kokpit
{
    const float ZasiegNaMetr = 100;      // część o przekątnej 0,35 m widać do 35 m (ok. 8 pikseli przy 1080p); wartość dobrana
    const float DuzaCzesc = 1.5f;        // [m] większe zawsze widoczne: ściany, podłoga, fotele
    const float BladCienia = 0.02f;      // [m] dopuszczalne odchylenie uproszczonej siatki cienia

    const float DrobnicaCienia = 0.03f;  // [m] mniejsze osobne części nie rzucają cienia (teksel mapy cieni ma ok. 1 cm)

    /// <summary>Na końcu budowy kabiny, gdy wszystkie części i ich materiały są gotowe.</summary>
    void OgraniczRysowanie()
    {
        var wlazy = GetNodeOrNull("WLAZY");   // włazy i szybki są w poszyciu: widać je z zewnątrz
        foreach (var mi in new List<MeshInstance3D>(Siatki(this)))
        {
            if (mi.Mesh == null) continue;
            if (mi.VisibilityRangeEnd <= 0 && wlazy?.IsAncestorOf(mi) != true)
            {
                float d = (mi.GlobalBasis * mi.GetAabb().Size).Length();
                if (d < DuzaCzesc) mi.VisibilityRangeEnd = Mathf.Max(ZasiegDetalu, d * ZasiegNaMetr);
            }
            if (mi.CastShadow == GeometryInstance3D.ShadowCastingSetting.On && mi.Mesh.GetSurfaceCount() > 1 && wlazy?.IsAncestorOf(mi) != true) CienZbiorczy(mi);
        }
    }

    /// <summary>Jedna siatka „tylko cień” z nieprzezroczystych powierzchni bryły; sama bryła przestaje rzucać cień.</summary>
    static void CienZbiorczy(MeshInstance3D mi)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        int trojkatow = 0;
        for (int s = 0; s < mi.Mesh.GetSurfaceCount(); s++)
        {
            if (mi.GetActiveMaterial(s) is BaseMaterial3D { Transparency: not BaseMaterial3D.TransparencyEnum.Disabled }) continue;   // szkło i napisy
            var t = mi.Mesh.SurfaceGetArrays(s);
            var w = t[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            var idx = t[(int)Mesh.ArrayType.Index].AsInt32Array();
            if (idx.Length == 0) foreach (var v in w) st.AddVertex(v);
            else foreach (int i in idx) st.AddVertex(w[i]);
            trojkatow += Math.Max(idx.Length, idx.Length == 0 ? w.Length : 0) / 3;
        }
        if (trojkatow == 0) return;
        st.Index();   // same położenia: skleja szwy tekstur i ostre krawędzie, dzięki czemu siatkę da się uprościć
        var tab = st.CommitToArrays();
        var bez = BezDrobnicy(tab[(int)Mesh.ArrayType.Vertex].AsVector3Array(), tab[(int)Mesh.ArrayType.Index].AsInt32Array());
        if (bez.Length > 0) tab[(int)Mesh.ArrayType.Index] = bez;
        var im = new ImporterMesh();
        im.AddSurface(Mesh.PrimitiveType.Triangles, tab);
        im.GenerateLods(60, 0, new Godot.Collections.Array());
        int[]? prosta = null;
        for (int l = 0; l < im.GetSurfaceLodCount(0); l++)
            if (im.GetSurfaceLodSize(0, l) <= BladCienia) prosta = im.GetSurfaceLodIndices(0, l);   // kolejne poziomy są coraz rzadsze
        if (prosta is { Length: > 0 }) tab[(int)Mesh.ArrayType.Index] = prosta;
        var siatka = new ArrayMesh();
        siatka.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, tab);
        siatka.SurfaceSetMaterial(0, matCienia ??= new StandardMaterial3D { CullMode = BaseMaterial3D.CullModeEnum.Disabled });
        mi.AddChild(new MeshInstance3D
        {
            Name = "CIEN", Mesh = siatka, CastShadow = GeometryInstance3D.ShadowCastingSetting.ShadowsOnly, VisibilityRangeEnd = mi.VisibilityRangeEnd,
        });
        mi.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        GD.Print($"Cień {mi.Name}: {mi.Mesh.GetSurfaceCount()} pow. {trojkatow} tr. → 1 pow. {tab[(int)Mesh.ArrayType.Index].AsInt32Array().Length / 3} tr.");
    }
    static StandardMaterial3D? matCienia;

    /// <summary>Trójkąty bez osobnych brył mniejszych niż DrobnicaCienia (nity, śruby): ich cień ginie w rozdzielczości mapy cieni.</summary>
    static int[] BezDrobnicy(Vector3[] w, int[] idx)
    {
        var rodzic = new int[w.Length];
        for (int i = 0; i < rodzic.Length; i++) rodzic[i] = i;
        int Korzen(int i) { while (rodzic[i] != i) i = rodzic[i] = rodzic[rodzic[i]]; return i; }
        for (int i = 0; i < idx.Length; i += 3)
        {
            int a = Korzen(idx[i]);
            rodzic[Korzen(idx[i + 1])] = a; rodzic[Korzen(idx[i + 2])] = a;
        }
        var bryla = new Dictionary<int, Aabb>();
        for (int i = 0; i < w.Length; i++)
        {
            int k = Korzen(i);
            bryla[k] = bryla.TryGetValue(k, out var b) ? b.Expand(w[i]) : new Aabb(w[i], Vector3.Zero);
        }
        var wynik = new List<int>(idx.Length);
        for (int i = 0; i < idx.Length; i += 3)
            if (bryla[Korzen(idx[i])].Size.Length() >= DrobnicaCienia) { wynik.Add(idx[i]); wynik.Add(idx[i + 1]); wynik.Add(idx[i + 2]); }
        return wynik.ToArray();
    }
}
