// Atole Marshalla w obrazie: wysepki (plaża, ziemia, bryła koron z daleka, palmy z bliska), baza na lądzie na Darrit
// (pochylnia po Japończykach, baraki, maszty radiostacji) i mapy rafy/laguny dla shadera oceanu (kolor płycizn, przyboje,
// niższe fale w lagunie). Dane: Sim/Atole.cs. Siatki i mapy liczone w tle (Task), na GPU wgrywane w wątku głównym.
//
// Koszt: siatka atolu tylko w promieniu ~70 km od kamery (Majuro ok. 60 tys. trójkątów); palmy w kaflach 1 km do 2,5 km
// od kamery (MultiMesh, ok. 40 trójkątów na palmę); mapy oceanu 2 × 1024² RGBA8 (16 m/px w oknie 16 km, 128 m/px w 131 km).
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class Wyspy : Node3D
{
    Swiat swiat = null!;
    ShaderMaterial mat = null!;
    StandardMaterial3D matPalm = null!;
    ArrayMesh palma = null!;

    // kolory (założenia: piasek koralowy, ściółka pod palmami, korony palm kokosowych z daleka)
    static readonly Color Piasek = new(0.80f, 0.76f, 0.63f, 0), Ziemia = new(0.33f, 0.32f, 0.20f, 0);
    static readonly Color KoronaGora = new(0.15f, 0.25f, 0.09f, 1), KoronaBok = new(0.12f, 0.19f, 0.08f, 1);
    const float WysKoron = 19f;             // m: wierzch bryły koron z daleka (palmy 15–24 m)
    const float PlazaSzer = 8f, PlazaDol = -1.2f;
    const double ZasiegAtolu = 70000;       // m od brzegu atolu: buduj siatkę
    const double ZasiegPalm = 2600, KafelPalm = 1000;

    sealed class SiatkaAtolu { public MeshInstance3D? Mi; public Task<Godot.Collections.Array?>? Zad; public Atol A = null!; }
    readonly Dictionary<int, SiatkaAtolu> atole = new();
    readonly Dictionary<long, (MultiMeshInstance3D? Mi, Task<Transform3D[]>? Zad, double X, double Z)> palmy = new();
    Node3D baza = null!;
    W3 pozBazy;

    public override void _Ready()
    {
        swiat = GetParent().GetNode<Swiat>("Swiat");
        mat = new ShaderMaterial { Shader = GD.Load<Shader>("res://shadery/wyspy.gdshader") };
        mat.SetShaderParameter("szum_s", new NoiseTexture2D
        {
            Width = 256, Height = 256, Seamless = true, GenerateMipmaps = true, Normalize = true,
            Noise = new FastNoiseLite { NoiseType = FastNoiseLite.NoiseTypeEnum.Perlin, Frequency = 0.04f, FractalOctaves = 4, Seed = 7 },
        });
        matPalm = new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true, Roughness = 0.9f, CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            // odwrócone zanikanie (min > max): palmy znikają z rozproszeniem 2,1–2,5 km, dalej jest bryła koron
            DistanceFadeMode = BaseMaterial3D.DistanceFadeModeEnum.PixelDither, DistanceFadeMinDistance = 2500, DistanceFadeMaxDistance = 2100,
        };
        palma = SiatkaPalmy();
        baza = BazaNaLadzie();
        AddChild(baza);
    }

    /// <summary>Co klatkę: kamera w świecie, pływający początek.</summary>
    public void Aktualizuj(W3 kam, W3 poczatek)
    {
        if (!Atole.Wczytane) return;
        mat.SetShaderParameter("przesuniecie", new Vector2((float)poczatek.X, (float)poczatek.Z));
        // --- siatki atoli ---
        for (int i = 0; i < Atole.Lista.Length; i++)
        {
            var a = Atole.Lista[i];
            double d = Math.Sqrt((a.X - kam.X) * (a.X - kam.X) + (a.Z - kam.Z) * (a.Z - kam.Z)) - a.Promien;
            atole.TryGetValue(i, out var s);
            if (d < ZasiegAtolu && s == null)
            {
                int nr = i;
                atole[i] = s = new SiatkaAtolu { A = a, Zad = Task.Run(() => BudujAtol(nr)) };
            }
            else if (s != null && d > ZasiegAtolu * 1.3 && s.Zad == null)
            {
                s.Mi?.QueueFree(); atole.Remove(i); continue;
            }
            if (s == null) continue;
            if (s.Zad is { IsCompleted: true })
            {
                var arr = s.Zad.Result; s.Zad = null;
                if (arr != null)
                {
                    var m = new ArrayMesh(); m.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arr);
                    s.Mi = new MeshInstance3D { Mesh = m, MaterialOverride = mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
                    AddChild(s.Mi);
                }
            }
            if (s.Mi != null) s.Mi.Position = SamolotWizual.Wek(new W3(a.X, 0, a.Z) - poczatek);
        }
        // --- palmy w kaflach przy kamerze (tylko nisko: z wysokości > 2,5 km i tak ich nie widać) ---
        int ki0 = (int)Math.Floor((kam.X - ZasiegPalm) / KafelPalm), ki1 = (int)Math.Floor((kam.X + ZasiegPalm) / KafelPalm);
        int kj0 = (int)Math.Floor((kam.Z - ZasiegPalm) / KafelPalm), kj1 = (int)Math.Floor((kam.Z + ZasiegPalm) / KafelPalm);
        bool nisko = kam.Y < 2500;
        if (nisko)
            for (int i = ki0; i <= ki1; i++)
                for (int j = kj0; j <= kj1; j++)
                {
                    long kl = ((long)i << 32) ^ (uint)j;
                    if (palmy.ContainsKey(kl)) continue;
                    double x0 = i * KafelPalm, z0 = j * KafelPalm;
                    if (Atole.PoligonyW(x0, z0, x0 + KafelPalm, z0 + KafelPalm).Count == 0) { palmy[kl] = (null, null, x0, z0); continue; }
                    palmy[kl] = (null, Task.Run(() => Palmy(x0, z0)), x0, z0);
                }
        var usun = new List<long>();
        foreach (var (kl, p) in palmy)
        {
            int i = (int)(kl >> 32), j = (int)(uint)kl;
            bool daleko = !nisko || i < ki0 - 1 || i > ki1 + 1 || j < kj0 - 1 || j > kj1 + 1;
            if (daleko && p.Zad == null) { p.Mi?.QueueFree(); usun.Add(kl); continue; }
            var mi = p.Mi;
            if (p.Zad is { IsCompleted: true })
            {
                var t = p.Zad.Result;
                if (t.Length > 0)
                {
                    var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = palma, InstanceCount = t.Length };
                    for (int k = 0; k < t.Length; k++) mm.SetInstanceTransform(k, t[k]);
                    mi = new MultiMeshInstance3D { Multimesh = mm, MaterialOverride = matPalm, CastShadow = GeometryInstance3D.ShadowCastingSetting.On };
                    AddChild(mi);
                }
                palmy[kl] = (mi, null, p.X, p.Z);
            }
            if (mi != null) mi.Position = SamolotWizual.Wek(new W3(p.X, 0, p.Z) - poczatek);
        }
        foreach (var kl in usun) palmy.Remove(kl);
        baza.Position = SamolotWizual.Wek(pozBazy - poczatek);
        MapyOceanu(kam);
    }

    // ---------------- siatka atolu ----------------
    /// <summary>Wysepki atolu jako jedna siatka (wierzchołki względem środka atolu): wierzch 2,5 m, plaża do −1,2 m 8 m na zewnątrz,
    /// bryła koron (ściana + wierzch na 19 m). Wątek w tle.</summary>
    static Godot.Collections.Array? BudujAtol(int nr)
    {
        var a = Atole.Lista[nr];
        var v = new List<Vector3>(); var n = new List<Vector3>(); var c = new List<Color>(); var idx = new List<int>();
        float ax = (float)a.X, az = (float)a.Z, h = (float)Atole.WysLadu;
        foreach (var p in Atole.Poligony)
        {
            if (p.Atol != nr || p.Rodzaj != RodzajTerenu.Lad) continue;
            var r = p.Pierscienie[0];
            int m = r.Length / 2;
            if (m < 3) continue;
            var pts = new Vector2[m];
            double pole = 0;
            for (int k = 0; k < m; k++)
            {
                pts[k] = new Vector2(r[2 * k] - ax, r[2 * k + 1] - az);
                int k2 = (k + 1) % m;
                pole += (double)r[2 * k] * r[2 * k2 + 1] - (double)r[2 * k2] * r[2 * k + 1];
            }
            float zn = pole > 0 ? 1 : -1;   // normalna na zewnątrz: (dz, −dx)·zn
            var nz = new Vector2[m];
            for (int k = 0; k < m; k++)
            {
                var e1 = pts[(k + 1) % m] - pts[k]; var e0 = pts[k] - pts[(k + m - 1) % m];
                var n1 = new Vector2(e1.Y, -e1.X).Normalized() * zn; var n0 = new Vector2(e0.Y, -e0.X).Normalized() * zn;
                var s = (n0 + n1); nz[k] = s.LengthSquared() > 1e-6f ? s.Normalized() : n1;
            }
            // wierzch (ziemia) i wierzch koron: ta sama triangulacja
            var tri = Geometry2D.TriangulatePolygon(pts);
            int b0 = v.Count;
            for (int k = 0; k < m; k++) { v.Add(new Vector3(pts[k].X, h, pts[k].Y)); n.Add(Vector3.Up); c.Add(Ziemia); }
            int b1 = v.Count;
            for (int k = 0; k < m; k++) { v.Add(new Vector3(pts[k].X, WysKoron, pts[k].Y)); n.Add(Vector3.Up); c.Add(KoronaGora); }
            foreach (var t in tri) idx.Add(b0 + t);
            foreach (var t in tri) idx.Add(b1 + t);
            // plaża i ściana koron: pasy wzdłuż obrysu
            int b2 = v.Count;
            for (int k = 0; k < m; k++)
            {
                var nn = nz[k];
                var nPl = new Vector3(nn.X * 0.45f, 0.89f, nn.Y * 0.45f);
                v.Add(new Vector3(pts[k].X, h, pts[k].Y)); n.Add(nPl); c.Add(Piasek);
                v.Add(new Vector3(pts[k].X + nn.X * PlazaSzer, PlazaDol, pts[k].Y + nn.Y * PlazaSzer)); n.Add(nPl); c.Add(Piasek);
                v.Add(new Vector3(pts[k].X, h, pts[k].Y)); n.Add(new Vector3(nn.X, 0, nn.Y)); c.Add(KoronaBok);
                v.Add(new Vector3(pts[k].X, WysKoron, pts[k].Y)); n.Add(new Vector3(nn.X, 0, nn.Y)); c.Add(KoronaBok);
            }
            for (int k = 0; k < m; k++)
            {
                int q0 = b2 + 4 * k, q1 = b2 + 4 * ((k + 1) % m);
                idx.Add(q0); idx.Add(q0 + 1); idx.Add(q1 + 1); idx.Add(q0); idx.Add(q1 + 1); idx.Add(q1);
                idx.Add(q0 + 2); idx.Add(q0 + 3); idx.Add(q1 + 3); idx.Add(q0 + 2); idx.Add(q1 + 3); idx.Add(q1 + 2);
            }
        }
        if (idx.Count == 0) return null;
        var arr = new Godot.Collections.Array();
        arr.Resize((int)Mesh.ArrayType.Max);
        arr[(int)Mesh.ArrayType.Vertex] = v.ToArray();
        arr[(int)Mesh.ArrayType.Normal] = n.ToArray();
        arr[(int)Mesh.ArrayType.Color] = c.ToArray();
        arr[(int)Mesh.ArrayType.Index] = idx.ToArray();
        return arr;
    }

    // ---------------- palmy ----------------
    /// <summary>Palmy w kaflu 1 km: siatka co 11 m z rozrzutem, tylko w głębi lądu (8 m od brzegu). Wątek w tle.</summary>
    static Transform3D[] Palmy(double x0, double z0)
    {
        const double Krok = 11;
        var los = new Random(HashCode.Combine((int)(x0 / 1000), (int)(z0 / 1000), 1944));
        var t = new List<Transform3D>();
        int n = (int)(KafelPalm / Krok);
        for (int i = 0; i < n; i++)
            for (int j = 0; j < n; j++)
            {
                double x = x0 + (i + 0.15 + 0.7 * los.NextDouble()) * Krok, z = z0 + (j + 0.15 + 0.7 * los.NextDouble()) * Krok;
                double r1 = los.NextDouble(), r2 = los.NextDouble(), r3 = los.NextDouble(), r4 = los.NextDouble();
                if (r1 > 0.8) continue;
                if (Atole.Rodzaj(x, z) != RodzajTerenu.Lad) continue;
                bool brzeg = Atole.Rodzaj(x + 8, z) != RodzajTerenu.Lad || Atole.Rodzaj(x - 8, z) != RodzajTerenu.Lad
                          || Atole.Rodzaj(x, z + 8) != RodzajTerenu.Lad || Atole.Rodzaj(x, z - 8) != RodzajTerenu.Lad;
                if (brzeg && r1 > 0.25) continue;   // przy plaży rzadziej (i pochylone nad wodę)
                float sk = (float)(0.75 + 0.45 * r2);
                var b = Basis.Identity.Rotated(Vector3.Up, (float)(r3 * Math.Tau))
                        .Rotated(new Vector3((float)Math.Cos(r4 * 6.28), 0, (float)Math.Sin(r4 * 6.28)), (float)((brzeg ? 0.22 : 0.08) * r2))
                        .Scaled(new Vector3(sk, sk, sk));
                t.Add(new Transform3D(b, new Vector3((float)(x - x0), (float)Atole.WysLadu, (float)(z - z0))));
            }
        return t.ToArray();
    }

    /// <summary>Palma kokosowa ok. 18 m: wygięty pień (5 boków, 4 odcinki), 9 opadających liści po 3 odcinki.</summary>
    static ArrayMesh SiatkaPalmy()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        var pien = new Color(0.42f, 0.37f, 0.30f); var lisc = new Color(0.20f, 0.32f, 0.11f); var liscK = new Color(0.30f, 0.36f, 0.14f);
        const int boki = 5, odc = 4;
        Vector3 Os(float u) => new(0.9f * u * u, 17f * u, 0);   // lekki łuk pnia
        for (int s = 0; s < odc; s++)
        {
            float u0 = s / (float)odc, u1 = (s + 1) / (float)odc;
            float r0 = Mathf.Lerp(0.24f, 0.14f, u0), r1 = Mathf.Lerp(0.24f, 0.14f, u1);
            for (int k = 0; k < boki; k++)
            {
                float a0 = k * Mathf.Tau / boki, a1 = (k + 1) * Mathf.Tau / boki;
                Vector3 P(float u, float r, float a) => Os(u) + new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r);
                var q = new[] { P(u0, r0, a0), P(u0, r0, a1), P(u1, r1, a1), P(u1, r1, a0) };
                var nn = new Vector3(Mathf.Cos((a0 + a1) / 2), 0, Mathf.Sin((a0 + a1) / 2));
                foreach (var ii in new[] { 0, 1, 2, 0, 2, 3 }) { st.SetColor(pien); st.SetNormal(nn); st.AddVertex(q[ii]); }
            }
        }
        var szczyt = Os(1);
        for (int l = 0; l < 9; l++)
        {
            float a = l * Mathf.Tau / 9 + (l % 2) * 0.2f;
            var kier = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); var bok = new Vector3(-kier.Z, 0, kier.X);
            Vector3 L(float u) => szczyt + kier * (4.6f * u) + Vector3.Up * (0.9f * u - 2.6f * u * u) ;
            float[] sz = { 0.15f, 0.75f, 0.6f, 0.05f };
            for (int s = 0; s < 3; s++)
            {
                float u0 = s / 3f, u1 = (s + 1) / 3f;
                var p0 = L(u0); var p1 = L(u1);
                var q = new[] { p0 - bok * sz[s], p0 + bok * sz[s], p1 + bok * sz[s + 1], p1 - bok * sz[s + 1] };
                var nn = (p1 - p0).Cross(bok).Normalized(); if (nn.Y < 0) nn = -nn;
                foreach (var ii in new[] { 0, 1, 2, 0, 2, 3 }) { st.SetColor(s == 2 ? liscK : lisc); st.SetNormal(nn); st.AddVertex(q[ii]); }
            }
        }
        return st.Commit();
    }

    // ---------------- baza na lądzie (Darrit) ----------------
    /// <summary>
    /// Brzeg laguny na Darrit (północny kraniec pasa Darrit–Uliga–Dalap, wschód Majuro): stara japońska pochylnia
    /// dla wodnosamolotów, baraki Quonset, maszty radiostacji i radiolatarni BZ. Rozmieszczenie zgadnięte (założenie gry).
    /// </summary>
    Node3D BazaNaLadzie()
    {
        var w = new Node3D { Name = "BazaDarrit" };
        // brzeg: od laguny na wschód wzdłuż z = −2300 m (ok. 7,12° N) do pierwszego lądu
        double xb = 0;
        if (Atole.Wczytane) while (xb < 6000 && Atole.Rodzaj(xb, -2300) != RodzajTerenu.Lad) xb += 2;
        pozBazy = new W3(xb, 0, -2300);
        PozBazyLadowej = pozBazy;
        var beton = new StandardMaterial3D { AlbedoColor = new Color(0.62f, 0.61f, 0.57f), Roughness = 0.9f };
        var blacha = new StandardMaterial3D { AlbedoColor = new Color(0.45f, 0.47f, 0.43f), Roughness = 0.6f, Metallic = 0.3f };
        var ciemny = new StandardMaterial3D { AlbedoColor = new Color(0.18f, 0.18f, 0.17f), Roughness = 0.8f };
        void Dodaj(Mesh m, Vector3 p, Material mt, Vector3 rot = default)
            => w.AddChild(new MeshInstance3D { Mesh = m, Position = p, RotationDegrees = rot, MaterialOverride = mt, VisibilityRangeEnd = 20000 });
        // pochylnia 14 × 46 m od 2,5 m na lądzie do −1,8 m w lagunie (nachylenie ok. 6°)
        Dodaj(new BoxMesh { Size = new Vector3(46, 0.4f, 14) }, new Vector3(-12, 0.35f, 0), beton, new Vector3(0, 0, 5.4f));
        // plac postojowy z betonu
        Dodaj(new BoxMesh { Size = new Vector3(60, 0.3f, 50) }, new Vector3(38, 2.6f, 0), beton);
        // baraki Quonset (półwalce 6 × 15 m)
        for (int i = 0; i < 4; i++)
            Dodaj(new CylinderMesh { TopRadius = 3, BottomRadius = 3, Height = 15, RadialSegments = 12 }, new Vector3(80 + (i % 2) * 18, 2.5f, -40 + i * 22), blacha, new Vector3(0, 0, 90));
        // hangar z blachy
        Dodaj(new BoxMesh { Size = new Vector3(34, 11, 30) }, new Vector3(52, 8, 48), blacha);
        // maszty radiostacji i radiolatarni BZ (45 m), wieża ciśnień
        Dodaj(new CylinderMesh { TopRadius = 0.15f, BottomRadius = 0.4f, Height = 45, RadialSegments = 6 }, new Vector3(120, 25, -20), ciemny);
        Dodaj(new CylinderMesh { TopRadius = 0.15f, BottomRadius = 0.4f, Height = 45, RadialSegments = 6 }, new Vector3(120, 25, 60), ciemny);
        Dodaj(new CylinderMesh { TopRadius = 3, BottomRadius = 3, Height = 5, RadialSegments = 10 }, new Vector3(100, 17, 30), blacha);
        Dodaj(new CylinderMesh { TopRadius = 0.3f, BottomRadius = 0.3f, Height = 12, RadialSegments = 4 }, new Vector3(100, 8.5f, 30), ciemny);
        return w;
    }

    /// <summary>Punkt pochylni bazy na Darrit (świat) — mapa, rozkaz.</summary>
    public static W3 PozBazyLadowej { get; private set; }

    // ---------------- mapy dla shadera oceanu ----------------
    // R: rafa (płycizna), G: laguna, B: przybój (krawędź rafy od oceanu), A: ląd. Dwa poziomy: dokładny i zgrubny.
    const int MapaPx = 1024;
    static readonly double[] MapaRozm = { 16384, 131072 };
    static readonly double[] MapaPrzesun = { 4000, 30000 };   // przesunięcie kamery od środka okna, po którym liczymy od nowa
    readonly (double X, double Z)[] mapaSrodek = { (double.NaN, 0), (double.NaN, 0) };
    readonly Task<Image>?[] mapaZad = new Task<Image>?[2];
    readonly (double X, double Z)[] mapaZadSrodek = new (double, double)[2];
    readonly ImageTexture?[] mapaTex = new ImageTexture?[2];

    void MapyOceanu(W3 kam)
    {
        for (int poz = 0; poz < 2; poz++)
        {
            if (mapaZad[poz] is { IsCompleted: true } zad)
            {
                var img = zad.Result; mapaZad[poz] = null;
                if (mapaTex[poz] == null) mapaTex[poz] = ImageTexture.CreateFromImage(img);
                else mapaTex[poz]!.Update(img);
                mapaSrodek[poz] = mapaZadSrodek[poz];
                double rz = MapaRozm[poz];
                swiat.UstawMapeAtoli(poz, mapaTex[poz]!, new Vector3((float)(mapaSrodek[poz].X - rz / 2), (float)(mapaSrodek[poz].Z - rz / 2), (float)rz));
            }
            if (mapaZad[poz] != null) continue;
            var (sx, sz) = mapaSrodek[poz];
            if (!double.IsNaN(sx) && Math.Abs(kam.X - sx) < MapaPrzesun[poz] && Math.Abs(kam.Z - sz) < MapaPrzesun[poz]) continue;
            // środek okna na siatce co 1 km (ta sama mapa przy powrocie w to samo miejsce)
            double cx = Math.Round(kam.X / 1000) * 1000, cz = Math.Round(kam.Z / 1000) * 1000;
            mapaZadSrodek[poz] = (cx, cz);
            int p = poz;
            mapaZad[poz] = Task.Run(() => Mapa(cx, cz, MapaRozm[p], p == 0 ? 2 : 1));
        }
    }

    static Image Mapa(double cx, double cz, double rozm, int promPrzyboju)
    {
        int w = MapaPx;
        double krok = rozm / w;
        var r = Atole.Rasteryzuj(cx - rozm / 2, cz - rozm / 2, krok, w, w);
        var b = new byte[w * w * 4];
        // przybój: piksele oceanu i rafy, które mają w promieniu i ocean, i rafę/ląd
        var ocean = new byte[w * w]; var twarde = new byte[w * w];
        for (int i = 0; i < r.Length; i++) { ocean[i] = (byte)(r[i] == 0 ? 1 : 0); twarde[i] = (byte)(r[i] >= 2 ? 1 : 0); }
        var oD = Rozszerz(ocean, w, promPrzyboju); var tD = Rozszerz(twarde, w, promPrzyboju);
        for (int i = 0; i < r.Length; i++)
        {
            byte t = r[i];
            b[4 * i] = (byte)(t == (byte)RodzajTerenu.Rafa ? 255 : 0);
            b[4 * i + 1] = (byte)(t == (byte)RodzajTerenu.Laguna ? 255 : 0);
            b[4 * i + 2] = (byte)((t == 0 || t == 2) && oD[i] != 0 && tD[i] != 0 ? 255 : 0);
            b[4 * i + 3] = (byte)(t == (byte)RodzajTerenu.Lad ? 255 : 0);
        }
        var img = Image.CreateFromData(w, w, false, Image.Format.Rgba8, b);
        img.GenerateMipmaps();
        return img;
    }

    /// <summary>Dylatacja maski kwadratem (2r+1)² (rozdzielna: wiersze, potem kolumny).</summary>
    static byte[] Rozszerz(byte[] m, int w, int r)
    {
        var a = new byte[m.Length]; var o = new byte[m.Length];
        for (int j = 0; j < w; j++)
            for (int i = 0; i < w; i++)
            {
                byte v = 0;
                for (int k = Math.Max(0, i - r); k <= Math.Min(w - 1, i + r) && v == 0; k++) v = m[j * w + k];
                a[j * w + i] = v;
            }
        for (int j = 0; j < w; j++)
            for (int i = 0; i < w; i++)
            {
                byte v = 0;
                for (int k = Math.Max(0, j - r); k <= Math.Min(w - 1, j + r) && v == 0; k++) v = a[k * w + i];
                o[j * w + i] = v;
            }
        return o;
    }
}
