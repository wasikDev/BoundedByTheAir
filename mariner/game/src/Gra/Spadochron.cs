// Czasza spadochronu (od 2026-12-24): płaska 24 stopy, 24 kliny i 24 linki, cztery taśmy do uprzęży. Siatka liczona w kodzie.
// Początek układu = stopy skoczka, y w górę. Napełnianie: czasza od wąskiego worka do pełnej średnicy (Ustaw).
// Kształt napełnionej czaszy (średnica 5,1 m = 0,7 płaskiej, wysokość 2,1 m), długość linek i barwy są zgadnięte.
using System;
using Godot;

namespace Mariner.Gra;

public partial class Spadochron : Node3D
{
    const int Klinow = 24, NaKlin = 6, Pierscieni = 12;
    const float R = 2.55f, H = 2.1f, Dol = 6.3f, Barki = 1.45f, KoniecTasm = 2.05f;   // m
    static ArrayMesh? mCzasza, mLinki, mTasmy;
    static StandardMaterial3D? tkanina, tasma;
    readonly StandardMaterial3D linka = new() { AlbedoColor = new Color(0.80f, 0.78f, 0.70f), Roughness = 0.9f, Grow = true };
    readonly MeshInstance3D czasza, linki, tasmy;
    float opadT = -1; Vector3 opadKier;

    public Spadochron()
    {
        mCzasza ??= Czasza(); mLinki ??= Linki(); mTasmy ??= Tasmy();
        // nylon przepuszcza światło: spod spodu czasza świeci, a nie czernieje
        tkanina ??= new StandardMaterial3D { AlbedoColor = new Color(0.90f, 0.89f, 0.84f), VertexColorUseAsAlbedo = true, Roughness = 0.75f, CullMode = BaseMaterial3D.CullModeEnum.Disabled, BacklightEnabled = true, Backlight = new Color(0.55f, 0.54f, 0.48f) };
        tasma ??= new StandardMaterial3D { AlbedoColor = new Color(0.36f, 0.35f, 0.25f), Roughness = 0.95f, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
        MeshInstance3D M(ArrayMesh m, Material mat) { var x = new MeshInstance3D { Mesh = m, MaterialOverride = mat, ExtraCullMargin = 3 }; AddChild(x); return x; }
        czasza = M(mCzasza, tkanina); linki = M(mLinki, linka); tasmy = M(mTasmy, tasma);
        czasza.Position = new Vector3(0, Dol, 0);
    }

    /// <summary>nap 0…1: napełnienie; t: czas do drobnego oddychania czaszy; odl: m od kamery (daleko linki grubsze, żeby nie rozpadały się na kropki).</summary>
    public void Ustaw(float nap, double t, float odl)
    {
        linka.GrowAmount = Mathf.Clamp((odl - 5) * 0.0005f, 0, 0.025f);
        float s = Mathf.Lerp(0.10f, 1, Mathf.Pow(nap, 1.3f)) * (1 + 0.012f * nap * Mathf.Sin((float)t * 2.9f));
        czasza.Scale = new Vector3(s, Mathf.Lerp(1.7f, 1, nap), s);
        linki.Scale = new Vector3(s, 1, s);
    }

    /// <summary>Skoczek wylądował: czasza kładzie się z wiatrem i gaśnie. Zwraca false, gdy można ją usunąć.</summary>
    public bool Opadnij(float dt, Vector3 wiatr)
    {
        if (opadT < 0) { opadT = 0; opadKier = wiatr.Length() > 0.5f ? wiatr.Normalized() : Vector3.Right; tasmy.Visible = false; }
        opadT += dt;
        float u = Mathf.SmoothStep(0, 1, Mathf.Clamp(opadT / 4.5f, 0, 1));   // przewraca się wokół skoczka i spłaszcza
        Basis = new Basis(Vector3.Up.Cross(opadKier).Normalized(), u * 1.55f);
        czasza.Scale = new Vector3(Mathf.Lerp(1, 0.12f, u) , 1, Mathf.Lerp(1, 0.9f, u));
        linki.Visible = opadT < 2.5f;
        if (opadT > 25) Position += Vector3.Down * dt * 0.15f;   // namoknięta tonie
        return opadT < 32;
    }

    static ArrayMesh Siatka(System.Collections.Generic.List<Vector3> v, System.Collections.Generic.List<int> idx, System.Collections.Generic.List<Color>? kol = null)
    {
        var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles);
        for (int i = 0; i < v.Count; i++) { if (kol != null) st.SetColor(kol[i]); st.AddVertex(v[i]); }
        foreach (int i in idx) st.AddIndex(i);
        st.GenerateNormals(); return st.Commit();
    }

    static ArrayMesh Czasza()
    {
        var v = new System.Collections.Generic.List<Vector3>(); var idx = new System.Collections.Generic.List<int>(); var kol = new System.Collections.Generic.List<Color>();
        int n = Klinow * NaKlin;
        for (int p = 0; p <= Pierscieni; p++)
        {
            float w = Mathf.Lerp(0.07f, 1, p / (float)Pierscieni), kat = w * 1.72f;   // 0 = wierzchołek (otwór), brzeg zawija się lekko do środka
            for (int i = 0; i < n; i++)
            {
                float a = Mathf.Tau * i / n, miedzy = Mathf.Abs(Mathf.Sin(a * Klinow / 2));   // 0 na szwie, 1 w środku klina
                float r = R * Mathf.Sin(Mathf.Min(kat, 1.72f)) * (1 - 0.06f * w * (1 - miedzy));
                float y = H * Mathf.Cos(kat) + (p == Pierscieni ? 0.10f * miedzy : 0) + 0.03f * w * miedzy;   // brzeg podciągnięty między linkami
                v.Add(new Vector3(r * Mathf.Cos(a), y, r * Mathf.Sin(a)));
                float c = (miedzy < 0.05f ? 0.72f : 1) * (0.95f + 0.05f * Mathf.Sin(i / NaKlin * 2.4f)); kol.Add(new Color(c, c, c));
            }
        }
        for (int p = 0; p < Pierscieni; p++) for (int i = 0; i < n; i++)
        {
            int a = p * n + i, b = p * n + (i + 1) % n, c = a + n, d = b + n;
            idx.AddRange(new[] { a, b, c, b, d, c });
        }
        return Siatka(v, idx, kol);
    }

    static void Pret(System.Collections.Generic.List<Vector3> v, System.Collections.Generic.List<int> idx, Vector3 a, Vector3 b, float szer, float grub, bool plaskie = false)
    {
        var os = (b - a).Normalized(); var x = os.Cross(Mathf.Abs(os.Y) > 0.99f ? Vector3.Right : Vector3.Up).Normalized(); var z = os.Cross(x);
        int o = v.Count;
        if (plaskie)
        {   // osobne wierzchołki każdej ściany: taśma ma kanty, nie wygląda jak rurka
            Vector3 P(Vector3 k, int i) => k + x * ((i is 1 or 2 ? 1 : -1) * szer / 2) + z * ((i > 1 ? 1 : -1) * grub / 2);
            for (int i = 0; i < 4; i++)
            {
                int j = (i + 1) % 4, q = v.Count; v.AddRange(new[] { P(a, i), P(a, j), P(b, i), P(b, j) });
                idx.AddRange(new[] { q, q + 1, q + 2, q + 1, q + 3, q + 2 });
            }
            return;
        }
        foreach (var k in new[] { a, b }) foreach (var (sx, sz) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) }) v.Add(k + x * (sx * szer / 2) + z * (sz * grub / 2));
        for (int i = 0; i < 4; i++) { int j = (i + 1) % 4; idx.AddRange(new[] { o + i, o + j, o + 4 + i, o + j, o + 4 + j, o + 4 + i }); }
    }

    static Vector3 Tasma(int k) => new((k & 1) == 0 ? -0.30f : 0.30f, KoniecTasm, k < 2 ? -0.10f : 0.12f);

    static ArrayMesh Linki()
    {
        var v = new System.Collections.Generic.List<Vector3>(); var idx = new System.Collections.Generic.List<int>();
        float rb = R * Mathf.Sin(1.72f) * 0.94f, yb = Dol + H * Mathf.Cos(1.72f);
        for (int i = 0; i < Klinow; i++)
        {
            float a = Mathf.Tau * i / Klinow; var g = new Vector3(rb * Mathf.Cos(a), yb, rb * Mathf.Sin(a));
            Pret(v, idx, Tasma((g.X < 0 ? 0 : 1) + (g.Z < 0 ? 0 : 2)), g, 0.007f, 0.007f);
        }
        return Siatka(v, idx);
    }

    static ArrayMesh Tasmy()
    {
        var v = new System.Collections.Generic.List<Vector3>(); var idx = new System.Collections.Generic.List<int>();
        for (int k = 0; k < 4; k++) { var t = Tasma(k); Pret(v, idx, new Vector3(t.X * 0.63f, Barki, t.Z * 0.6f), t, 0.030f, 0.004f, true); }
        return Siatka(v, idx);
    }
}
