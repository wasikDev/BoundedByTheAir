// Dwie tratwy ratunkowe związane burtami (Sim/Ponton.cs): bryła z kodu. Układ: środek pierwszej w zerze, przód w −Z, woda na y = 0.
// Instrukcja PBM-3D podaje tylko liczbę i miejsce tratew (trzy, w przedziale agregatu). ZGADNIĘTE: wymiary 3,60 × 1,75 m, rura Ø 38 cm,
// żółta gumowana tkanina z niebieską podłogą, dwie ławki, lina burtowa.
using System;
using System.Collections.Generic;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public static class TratwaWizual
{
    public static Node3D Zrob()
    {
        var w = new Node3D { Name = "Tratwy" };
        var guma = new StandardMaterial3D { AlbedoColor = new Color(0.80f, 0.53f, 0.07f), Roughness = 0.62f };
        var szum = new FastNoiseLite { Frequency = 0.03f, FractalOctaves = 3 };
        guma.NormalEnabled = true; guma.NormalScale = 0.35f; guma.Uv1Triplanar = true; guma.Uv1Scale = Vector3.One * 1.4f;
        guma.NormalTexture = new NoiseTexture2D { Noise = szum, AsNormalMap = true, Seamless = true, BumpStrength = 5, Width = 256, Height = 256 };
        var ciemna = (StandardMaterial3D)guma.Duplicate(); ciemna.AlbedoColor = new Color(0.62f, 0.40f, 0.06f);
        var dno = (StandardMaterial3D)guma.Duplicate(); dno.AlbedoColor = new Color(0.07f, 0.12f, 0.20f);
        var sznur = new StandardMaterial3D { AlbedoColor = new Color(0.62f, 0.56f, 0.42f), Roughness = 1 };
        var stal = new StandardMaterial3D { AlbedoColor = new Color(0.30f, 0.33f, 0.30f), Roughness = 0.5f, Metallic = 0.4f };
        for (int i = 0; i < 2; i++)
        {
            var t = new Node3D { Position = new Vector3((float)(i * Ponton.OdstepTratw), 0, 0) }; w.AddChild(t);
            float r = (float)Ponton.Rura / 2, bx = (float)Ponton.Szerokosc / 2 - r, bz = (float)Ponton.Dlugosc / 2 - r;
            var obrys = Obrys(bx, bz, 64);
            void Dodaj(Mesh m, Material mt, Vector3 p = default, Vector3 obr = default) => t.AddChild(new MeshInstance3D { Mesh = m, MaterialOverride = mt, Position = p, RotationDegrees = obr });
            Dodaj(Rura(obrys, r, 12), guma);
            Dodaj(Podloga(obrys), dno);
            // szwy i łaty: ciemniejsze pasy na rurze
            foreach (float z in new[] { -0.95f, 0.0f, 0.95f }) foreach (float zn in new[] { -1f, 1f })
                Dodaj(new CylinderMesh { TopRadius = r + 0.004f, BottomRadius = r + 0.004f, Height = 0.09f, RadialSegments = 14, Rings = 1 }, ciemna, new Vector3(zn * bx, 0.13f, z), new Vector3(90, 0, 0));
            foreach (float z in new[] { -0.62f, 0.62f })   // dmuchane ławki
                Dodaj(new CapsuleMesh { Radius = 0.11f, Height = bx * 2 }, ciemna, new Vector3(0, 0.16f, z), new Vector3(0, 0, 90));
            Dodaj(LinaBurtowa(bx, bz, r), sznur);
            Dodaj(new CapsuleMesh { Radius = 0.055f, Height = 0.42f }, stal, new Vector3(0.20f, 0.12f, -bz + 0.32f), new Vector3(0, 0, 90));   // butla CO₂
            var wioslo = new StandardMaterial3D { AlbedoColor = new Color(0.42f, 0.28f, 0.15f), Roughness = 0.8f };
            Dodaj(new CylinderMesh { TopRadius = 0.016f, BottomRadius = 0.016f, Height = 1.15f, RadialSegments = 8 }, wioslo, new Vector3(-0.12f, 0.10f, 0.05f), new Vector3(90, 4, 0));
            Dodaj(new BoxMesh { Size = new Vector3(0.14f, 0.015f, 0.38f) }, wioslo, new Vector3(-0.16f, 0.10f, 0.78f), new Vector3(0, 4, 0));
        }
        foreach (float z in new[] { -0.8f, 0.8f })   // wiązania między tratwami
            w.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.36f, 0.03f, 0.05f) }, MaterialOverride = sznur, Position = new Vector3((float)Ponton.OdstepTratw / 2, 0.31f, z) });
        return w;
    }

    /// <summary>Oś rury: wydłużony owal, dziób i rufa lekko uniesione.</summary>
    static Vector3[] Obrys(float bx, float bz, int n)
    {
        var p = new Vector3[n];
        for (int i = 0; i < n; i++)
        {
            float a = Mathf.Tau * i / n, c = Mathf.Cos(a), s = Mathf.Sin(a);
            float x = bx * Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), 0.62f), z = bz * Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), 0.75f), k = Mathf.Abs(z) / bz;
            p[i] = new Vector3(x, 0.13f + 0.09f * k * k * k, z);
        }
        return p;
    }

    static ArrayMesh Rura(Vector3[] os, float r, int boki)
    {
        var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles); int n = os.Length;
        for (int i = 0; i < n; i++)
        {
            var t = (os[(i + 1) % n] - os[(i + n - 1) % n]).Normalized(); var a = t.Cross(Vector3.Up).Normalized(); var b = a.Cross(t);
            for (int k = 0; k < boki; k++) { float f = Mathf.Tau * k / boki; var d = a * Mathf.Cos(f) + b * Mathf.Sin(f); st.SetNormal(d); st.AddVertex(os[i] + d * r); }
        }
        for (int i = 0; i < n; i++) for (int k = 0; k < boki; k++)
        {
            int a = i * boki + k, b = i * boki + (k + 1) % boki, c = (i + 1) % n * boki + k, d = (i + 1) % n * boki + (k + 1) % boki;
            foreach (int x in new[] { a, c, b, b, c, d }) st.AddIndex(x);
        }
        return st.Commit();
    }

    static ArrayMesh Podloga(Vector3[] os)
    {
        var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles); int n = os.Length;
        for (int i = 0; i < n; i++)
        {
            Vector3 A(Vector3 v) => new(v.X, 0.05f, v.Z);
            foreach (var v in new[] { new Vector3(0, 0.04f, 0), A(os[i]), A(os[(i + 1) % n]) }) { st.SetNormal(Vector3.Up); st.AddVertex(v); }
        }
        var m = st.Commit(); return m;
    }

    /// <summary>Lina chwytna na zewnątrz burty, zwisa między przelotkami.</summary>
    static ArrayMesh LinaBurtowa(float bx, float bz, float r)
    {
        const int n = 96, luki = 10; var o = Obrys(bx, bz, n); var p = new Vector3[n];
        for (int i = 0; i < n; i++)
        {
            var nz = new Vector3(o[i].X / (bx * bx), 0, o[i].Z / (bz * bz)).Normalized(); float zwis = Mathf.Abs(Mathf.Sin(Mathf.Pi * luki * i / n));
            float kat = Mathf.Lerp(0.55f, -0.1f, zwis);
            p[i] = o[i] + nz * (r + 0.012f) * Mathf.Cos(kat) + Vector3.Up * (r + 0.012f) * Mathf.Sin(kat);
        }
        return Rura(p, 0.009f, 6);
    }
}
