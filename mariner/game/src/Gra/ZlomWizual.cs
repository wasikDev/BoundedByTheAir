// Miejsca urwania części (user 2026-12-26: całe skrzydło, stateczniki, usterzenie poziome, silnik i gondola).
// Shader samolot.gdshader chowa urwaną część poszarpaną linią, a tu powstaje to, co widać w środku: ciemne zamknięcie przekroju
// policzone z siatki modelu, połamane dźwigary, podłużnice i przewody. Miejsca urwania z modelu BRK_* od GPT (assets/samolot/PBM3D_BRK.glb);
// gdy pliku nie ma, prosty złom rysuje kod. Położenia dźwigarów, długości i liczby są zgadnięte.
using System;
using System.Collections.Generic;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class SamolotWizual
{
    /// <summary>Miejsca urwania: płaszczyzna x (od osi) po stronie samolotu i kawałka oraz okno siatki, z którego liczymy przekrój.</summary>
    static readonly (float XKikut, float XKawalek, float ZOd, float ZDo, float YOd, float YDo, float Dlugosc)[] ciecia =
    {
        (1.43f, 1.95f, 5, 14, 3.0f, 5.5f, 0.75f),      // całe skrzydło
        (3.67f, 3.86f, 20.2f, 23, 4.6f, 5.4f, 0.28f),  // statecznik pionowy (koniec poziomego)
        (0.93f, 1.08f, 20.2f, 23, 4.0f, 5.0f, 0.35f),  // usterzenie poziome
    };
    static StandardMaterial3D? matDuralu, matStali, matGumy, matPodkladu;
    readonly Dictionary<(int Rodzaj, int Strona, bool Kikut), Node3D> zlomy = new();
    int pokazaneBraki = -1;
    int[] ostatnieSkrzydla = new int[2]; int ostatnieBraki;

    /// <summary>Czy tego punktu modelu już nie ma (urwana część).</summary>
    public bool Brak(Vector3 p) => (ostatnieBraki | ostatnieSkrzydla[0] | ostatnieSkrzydla[1]) != 0
        && Samolot.Brak(new W3(p.X, p.Y, p.Z), ostatnieSkrzydla[0], ostatnieSkrzydla[1], ostatnieBraki);

    /// <summary>Pokazuje złom w miejscach, z których coś odpadło; siatki powstają przy pierwszym urwaniu.</summary>
    void PokazZlomy(StanWizualny s)
    {
        ostatnieSkrzydla[0] = s.CaleL ? 2 : s.UrwaneL ? 1 : 0; ostatnieSkrzydla[1] = s.CaleR ? 2 : s.UrwaneR ? 1 : 0; ostatnieBraki = s.Braki;
        for (int i = 0; i < 2; i++)
        {
            var pr = i == 0 ? prL : prR;
            foreach (int r in new[] { Samolot.CzescSilnik, Samolot.CzescGondola })
                if (zlomy.TryGetValue((r, i, true), out var g)) g.Position = new Vector3(0, UgiecieGondoli(pr), 0);
            if (zlomy.TryGetValue((0, i, true), out var p)) p.Position = new Vector3(0, W(pr, 9.6f), 0);
        }
        int braki = s.Braki | (s.CaleL ? 256 : 0) | (s.CaleR ? 512 : 0) | (s.UrwaneL ? 1024 : 0) | (s.UrwaneR ? 2048 : 0);
        if (braki == pokazaneBraki) return;
        pokazaneBraki = braki;
        for (int i = 0; i < 2; i++)
        {
            bool cale = (braki & 256 << i) != 0, poz = (braki & 4 << i) != 0, pion = (braki & 1 << i) != 0, sil = (braki & 16 << i) != 0, gon = (braki & 64 << i) != 0;
            foreach (var (r, jest) in new[] { (Samolot.CzescSkrzydlo, cale), (Samolot.CzescPoziom, poz), (Samolot.CzescStatecznik, pion && !poz),
                (0, !cale && (i == 0 ? s.UrwaneL : s.UrwaneR) && modeleZlomu), (Samolot.CzescSilnik, sil && !gon && !cale), (Samolot.CzescGondola, gon && !cale) })
            {
                if (jest && !zlomy.ContainsKey((r, i, true))) { var n = zlomy[(r, i, true)] = Zlom(r, i, true); model.AddChild(n); }
                if (zlomy.TryGetValue((r, i, true), out var w)) w.Visible = jest;
            }
            if ((i == 0 ? smigloL : smigloR) is { } sm) sm.Visible = !sil && !cale;
            if (komora[i] is { } k) k.Visible = !gon && !cale;
        }
    }

    /// <summary>Modele miejsc urwania od GPT (węzły BRK_… w układzie samolotu); czego w pliku nie ma, rysuje kod.</summary>
    static readonly string[] nazwyBrk = { "SKRZYDLO", "", "NASADA", "PIONOWY", "POZIOMY", "SILNIK", "GONDOLA" };
    static Node3D? brk;
    static MeshInstance3D? WezelBrk(int rodzaj, int strona, bool kikut)
    {
        const string plik = "res://assets/samolot/PBM3D_BRK.glb";
        if (brk == null && ResourceLoader.Exists(plik)) brk = GD.Load<PackedScene>(plik).Instantiate<Node3D>();
        return brk?.FindChild($"BRK_{nazwyBrk[rodzaj]}_{(strona == 0 ? "L" : "R")}_{(kikut ? "KIKUT" : "ZLOM")}") as MeshInstance3D;
    }

    /// <summary>Listwa domykająca spód nasady: model BRK_ omija tam owiewkę kadłuba i zostawia do 9 cm szpary nad poszyciem skrzydła.</summary>
    MeshInstance3D ListwaNasady(int strona)
    {
        float zn = strona == 0 ? -1 : 1, x = 1.34f * zn;
        var obr = Przekroj(x, 5, 14, 3.0f, 5.5f);
        var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles);
        for (int j = 0; j + 1 < obr.Count; j++)
        {
            if (obr[j].Z < 7.4f || obr[j + 1].Z > 11.4f) continue;
            Vector3 a = new(x, obr[j].Dol, obr[j].Z), b = new(x, obr[j + 1].Dol, obr[j + 1].Z), g = new(0.03f * zn, 0.11f, 0);
            st.SetNormal(new Vector3(zn, 0, 0));
            foreach (var p in new[] { a, a + g, b + g, a, b + g, b }) st.AddVertex(p);
        }
        matPodkladu ??= new StandardMaterial3D { AlbedoColor = new Color(0.30f, 0.31f, 0.15f), Roughness = 0.7f, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
        return new MeshInstance3D { Name = "ListwaNasady", Mesh = st.Commit(), MaterialOverride = matPodkladu };
    }

    /// <summary>Złom w układzie modelu; kikut = strona, która została na samolocie, inaczej strona odlatującego kawałka.</summary>
    Node3D Zlom(int rodzaj, int strona, bool kikut)
    {
        matZlomu ??= new StandardMaterial3D();
        matDuralu ??= new StandardMaterial3D { AlbedoColor = new Color(0.40f, 0.41f, 0.38f), Roughness = 0.55f, Metallic = 0.6f, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
        matStali ??= new StandardMaterial3D { AlbedoColor = new Color(0.16f, 0.15f, 0.14f), Roughness = 0.65f, Metallic = 0.7f, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
        matGumy ??= new StandardMaterial3D { AlbedoColor = new Color(0.03f, 0.03f, 0.032f), Roughness = 0.75f };
        var n = new Node3D { Name = $"ZLOM_{rodzaj}_{strona}_{(kikut ? "K" : "Z")}" };
        if (WezelBrk(rodzaj, strona, kikut) is { } gotowy)
        {
            n.AddChild(new MeshInstance3D { Mesh = gotowy.Mesh, Transform = gotowy.Transform });
            if (rodzaj == Samolot.CzescSkrzydlo && kikut) n.AddChild(ListwaNasady(strona));
            return n;
        }
        float zn = strona == 0 ? -1 : 1;
        var los = new Random(rodzaj * 10 + strona * 2 + (kikut ? 1 : 0));
        float R(float a, float b) => a + (b - a) * (float)los.NextDouble();
        void Siatka(Mesh m, Material mat, Transform3D t) => n.AddChild(new MeshInstance3D { Mesh = m, MaterialOverride = mat, Transform = t });
        // belka od a do b: szerokość w poprzek (wzdłuż cięciwy) i wysokość
        void Belka(Vector3 a, Vector3 b, float szer, float wys, Material mat)
        {
            var d = b - a; if (d.LengthSquared() < 1e-6f) return;
            var ex = d.Normalized(); var ez = ex.Cross(Mathf.Abs(ex.Y) < 0.9f ? Vector3.Up : Vector3.Back).Normalized(); var ey = ez.Cross(ex);
            Siatka(new BoxMesh { Size = new Vector3(d.Length(), wys, szer) }, mat, new Transform3D(new Basis(ex, ey, ez), (a + b) / 2));
        }
        void Rura(Vector3 a, Vector3 b, float r, Material mat)
        {
            var d = b - a; if (d.LengthSquared() < 1e-6f) return;
            Siatka(new CylinderMesh { TopRadius = r, BottomRadius = r, Height = d.Length(), RadialSegments = 8, Rings = 1 }, mat, new Transform3D(new Basis(new Quaternion(Vector3.Up, d.Normalized())), (a + b) / 2));
        }
        // zwisający przewód albo linka: kilka odcinków opadających łukiem
        void Zwis(Vector3 a, Vector3 kier, float dl, float r, Material mat)
        {
            var p = a; var k = kier.Normalized();
            for (int j = 0; j < 4; j++) { var q = p + k * dl / 4; Rura(p, q, r, mat); p = q; k = (k + new Vector3(R(-0.2f, 0.2f), -0.75f, R(0, 0.4f))).Normalized(); }
        }

        if (rodzaj is Samolot.CzescSilnik or Samolot.CzescGondola)
        {
            var os = new Vector3(3.594f * zn, 4.34f, 0);
            if (rodzaj == Samolot.CzescGondola && kikut)
            {   // spód skrzydła w miejscu gondoli: urwane okucia, wręgi i przewody
                foreach (float z in new[] { 7.7f, 9.0f, 10.4f })
                    foreach (int b in new[] { -1, 1 })
                    {
                        var g = os + new Vector3(0.55f * b, -0.15f, z);
                        Belka(g, g + new Vector3(R(-0.12f, 0.12f), -R(0.22f, 0.5f), R(-0.05f, 0.2f)), 0.10f, 0.05f, matStali);
                        Belka(g, g + new Vector3(-0.35f * b, -R(0.12f, 0.3f), 0.05f), 0.16f, 0.02f, matDuralu);
                    }
                for (int j = 0; j < 5; j++) Zwis(os + new Vector3(R(-0.5f, 0.5f), -0.2f, R(7.5f, 9.5f)), Vector3.Down, R(0.4f, 0.9f), R(0.012f, 0.028f), matGumy);
                return n;
            }
            // przegroda ogniowa: krążek z żebrami, urwane rury łoża i węże; silnik ma ją od tyłu, gondola od przodu
            float zp = kikut ? 7.16f : 6.98f, w = kikut ? -1 : 1;
            Siatka(new CylinderMesh { TopRadius = 0.79f, BottomRadius = 0.79f, Height = 0.02f, RadialSegments = 40, Rings = 1 }, matZlomu, new Transform3D(new Basis(Vector3.Right, Mathf.Pi / 2), os + Vector3.Back * zp));
            for (int j = 0; j < 4; j++)
            {
                float a = Mathf.Pi * j / 4; var e = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * 0.72f;
                Belka(os - e + Vector3.Back * (zp + 0.02f * w), os + e + Vector3.Back * (zp + 0.02f * w), 0.03f, 0.05f, matDuralu);
            }
            for (int j = 0; j < 6; j++)
            {
                float a = Mathf.Tau * (j + 0.5f) / 6; var p = os + new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * 0.55f + Vector3.Back * zp;
                Rura(p, p + new Vector3(R(-0.1f, 0.1f), R(-0.1f, 0.1f), w * R(0.15f, 0.42f)), 0.026f, matStali);
            }
            for (int j = 0; j < 6; j++) Zwis(os + new Vector3(R(-0.4f, 0.4f), R(-0.4f, 0.3f), zp), new Vector3(R(-0.3f, 0.3f), -0.2f, w), R(0.35f, 0.7f), R(0.012f, 0.03f), matGumy);
            if (!kikut) Siatka(new CylinderMesh { TopRadius = 0.30f, BottomRadius = 0.36f, Height = 0.35f, RadialSegments = 20, Rings = 1 }, matStali, new Transform3D(new Basis(Vector3.Right, Mathf.Pi / 2), os + Vector3.Back * 7.12f));
            return n;
        }

        var c = ciecia[rodzaj - Samolot.CzescSkrzydlo];
        float x = zn * (kikut ? c.XKikut : c.XKawalek), kx = kikut ? zn : -zn;   // kx: w którą stronę wystaje złom
        var obr = Przekroj(x, c.ZOd, c.ZDo, c.YOd, c.YDo);
        if (obr.Count < 3) return n;
        var v = new List<Vector3>(); var nor = new List<Vector3>();
        for (int j = 0; j + 1 < obr.Count; j++)
        {
            Vector3 A(int m, bool g) => new(x, g ? obr[m].Gora : obr[m].Dol, obr[m].Z);
            v.AddRange(new[] { A(j, false), A(j, true), A(j + 1, true), A(j, false), A(j + 1, true), A(j + 1, false) });
            for (int m = 0; m < 6; m++) nor.Add(new Vector3(kx, 0, 0));
        }
        var t = new Godot.Collections.Array(); t.Resize((int)Mesh.ArrayType.Max);
        t[(int)Mesh.ArrayType.Vertex] = v.ToArray(); t[(int)Mesh.ArrayType.Normal] = nor.ToArray();
        var sm = new ArrayMesh(); sm.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, t);
        Siatka(sm, matZlomu, Transform3D.Identity);
        float z0 = obr[0].Z, z1 = obr[^1].Z, ciec = z1 - z0;
        (float D, float G) Wys(float z)
        {
            int j = Math.Clamp((int)((z - z0) / ciec * (obr.Count - 1)), 0, obr.Count - 1);
            return (obr[j].Dol, obr[j].Gora);
        }
        float skala = c.Dlugosc, grub = Mathf.Clamp(ciec / 5f, 0.35f, 1);
        foreach (float u in new[] { 0.17f, 0.60f })
        {   // dźwigar: dwa pasy i środnik, każdy złamany gdzie indziej i podgięty
            float z = z0 + u * ciec; var (d, g) = Wys(z); float h = g - d, dg = h * 0.06f;
            float lg = skala * R(0.6f, 1.0f), ld = skala * R(0.5f, 0.9f), ls = skala * R(0.25f, 0.5f);
            Belka(new(x, g - dg, z), new(x + kx * lg, g - dg + R(0.0f, 0.25f) * lg, z + R(-0.1f, 0.1f) * lg), 0.13f * grub, 0.045f * grub, matDuralu);
            Belka(new(x, d + dg, z), new(x + kx * ld, d + dg + R(-0.15f, 0.15f) * ld, z + R(-0.1f, 0.1f) * ld), 0.13f * grub, 0.045f * grub, matDuralu);
            Belka(new(x, (g + d) / 2, z), new(x + kx * ls, (g + d) / 2, z + 0.02f), 0.02f * grub, h * 0.82f, matDuralu);
        }
        for (int j = 1; j < 14; j++)
        {   // podłużnice i zwinięte płaty blachy wzdłuż obu poszyć
            float z = z0 + ciec * j / 14f; var (d, g) = Wys(z); if (g - d < 0.05f) continue;
            foreach (bool gora in new[] { true, false })
            {
                float y = gora ? g - 0.03f * grub : d + 0.03f * grub, s = gora ? 1 : -1, l = skala * R(0.12f, 0.45f);
                Belka(new(x, y, z), new(x + kx * l, y + s * R(-0.15f, 0.35f) * l, z + R(-0.1f, 0.1f) * l), 0.035f * grub, 0.03f * grub, matDuralu);
                if (los.NextDouble() < 0.5)
                {
                    var p = new Vector3(x + kx * 0.02f, y, z + 0.1f * grub); var q = p + new Vector3(kx * l * 0.6f, s * 0.12f * l, 0);
                    Belka(p, q, ciec / 16, 0.006f, matDuralu); Belka(q, q + new Vector3(kx * l * 0.25f, s * l * R(0.3f, 0.7f), 0), ciec / 17, 0.006f, matDuralu);
                }
            }
        }
        for (int j = 0; j < 6; j++)
        {
            float z = z0 + ciec * R(0.1f, 0.6f); var (d, g) = Wys(z);
            Zwis(new(x, Mathf.Lerp(d, g, R(0.3f, 0.8f)), z), new(kx, 0, 0.2f), skala * R(0.7f, 1.3f), (rodzaj == Samolot.CzescSkrzydlo ? R(0.010f, 0.026f) : 0.006f), j % 2 == 0 ? matGumy : matStali);
        }
        return n;
    }

    /// <summary>Przekrój siatki płatowca płaszczyzną x: dół i góra w kolumnach co 1/48 cięciwy (skrzydło i stateczniki są w przekroju wypukłe).</summary>
    List<(float Z, float Dol, float Gora)> Przekroj(float x, float zOd, float zDo, float yOd, float yDo)
    {
        var odc = new List<(Vector2 A, Vector2 B)>();   // (z, y)
        void Tnij(Mesh m, Transform3D t)
        {
            var f = m.GetFaces();
            Span<Vector2> q = stackalloc Vector2[3];
            for (int i = 0; i + 2 < f.Length; i += 3)
            {
                Vector3 a = t * f[i], b = t * f[i + 1], c = t * f[i + 2];
                if (MathF.Min(a.X, MathF.Min(b.X, c.X)) > x || MathF.Max(a.X, MathF.Max(b.X, c.X)) < x) continue;
                if (a.Z < zOd || a.Z > zDo || a.Y < yOd || a.Y > yDo) continue;
                int n = 0;
                void P(Vector3 p, Vector3 r, Span<Vector2> w) { if (p.X < x == r.X < x || n > 1) return; float u = (x - p.X) / (r.X - p.X); w[n++] = new(p.Z + u * (r.Z - p.Z), p.Y + u * (r.Y - p.Y)); }
                P(a, b, q); P(b, c, q); P(c, a, q);
                if (n == 2) odc.Add((q[0], q[1]));
            }
        }
        if (zOd < 16) { if (skora?.Mesh != null) Tnij(skora.Mesh, Transform3D.Identity); }
        else foreach (var (mi, t) in czesci) if (mi.Name == "STATYKA") Tnij(mi.Mesh, t);
        var w = new List<(float, float, float)>();
        if (odc.Count == 0) return w;
        float z0 = float.MaxValue, z1 = float.MinValue;
        foreach (var (a, b) in odc) { z0 = MathF.Min(z0, MathF.Min(a.X, b.X)); z1 = MathF.Max(z1, MathF.Max(a.X, b.X)); }
        const int N = 48;
        for (int j = 0; j <= N; j++)
        {
            float z = Mathf.Lerp(z0 + 0.002f, z1 - 0.002f, j / (float)N), d = float.MaxValue, g = float.MinValue;
            foreach (var (a, b) in odc)
            {
                if (a.X < z == b.X < z) continue;
                float y = a.Y + (z - a.X) / (b.X - a.X) * (b.Y - a.Y); d = MathF.Min(d, y); g = MathF.Max(g, y);
            }
            if (d <= g) w.Add((z, d, g));
        }
        return w;
    }
}
