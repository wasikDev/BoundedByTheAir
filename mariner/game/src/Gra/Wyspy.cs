// Atole Marshalla w obrazie: wysepki (plaża, zarośla, bryła lasu z daleka, palmy i krzewy z bliska), baza na lądzie na Darrit
// (pochylnia po Japończykach, baraki, maszty radiostacji) i mapy odległości dla shadera oceanu (głębokość i kolor płycizn,
// przybój, niższe fale w lagunie). Dane: Sim/Atole.cs. Siatki i mapy liczone w tle (Task), na GPU wgrywane w wątku głównym.
//
// Teren = siatka wysokości z odległości od brzegu (ten sam przekrój plaży co w fizyce: Atole.WysokoscBrzegu), kafle 1/4/16 km
// o oczku 8/16/40 m zależnie od odległości, tylko oczka przy lądzie, do ~70 km od kamery. Palmy i krzewy w kaflach 1 km do 2,5 km
// (MultiMesh); mapy oceanu 2 × 1024² RGBA8 (16 m/px w oknie 16 km, 128 m/px w 131 km).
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
    StandardMaterial3D matPalm = null!, matKrzew = null!;
    ArrayMesh palma = null!, palmaDaleka = null!;

    const float WysLasu = 17f;                // m: wierzch bryły lasu z daleka (palmy 13–21 m); przy brzegu niżej
    const double PasPlazy = 11;               // m od linii wody: goły piasek, dalej krzewy i las (zgadnięte, na zdjęciach 5–20 m)
    const double ZasiegTerenu = 70000;        // m: dalej wysepek nie rysujemy
    const float PalmyBlisko = 380;           // m: dalej palmy uproszczone (40 zamiast 220 trójkątów)
    const float KrzewyBlisko = 260;          // m: dalej krzew to zwykła kopuła (24 zamiast 324 trójkątów)
    const double ZasiegPalm = 2600, KafelPalm = 1000;
    // poziomy szczegółów: bok kafla, oczko, rysuj do odległości [m]
    static readonly (double Bok, double Krok, double Do)[] Lod = { (1000, 8, 2800), (4000, 16, 9000), (16000, 40, 1e9) };

    sealed class Kafel { public MeshInstance3D? Mi; public Task<Godot.Collections.Array?>? Zad; public double X, Z; public bool Gotowy; }
    readonly Dictionary<(int, int, int), Kafel> teren = new();
    HashSet<(int, int, int)> pokazane = new(), nastepne = new();
    readonly Dictionary<long, (Node3D? Mi, Task<Rosliny>? Zad, double X, double Z)> palmy = new();
    sealed record Rosliny(Transform3D[] Palmy, Color[] KolPalm, Transform3D[] Krzewy, Color[] KolKrzewow, int[][] Czesc, int[][] CzescKrz);
    const int Czesci = 4;                    // podział kafla 1 km na grupy palm 250 m
    ArrayMesh krzew = null!, krzewDaleki = null!;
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
            VertexColorUseAsAlbedo = true, Roughness = 0.9f, MetallicSpecular = 0.2f, CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            BacklightEnabled = true, Backlight = new Color(0.04f, 0.06f, 0.015f),   // liście pod słońce prześwitują
            // odwrócone zanikanie (min > max): palmy znikają z rozproszeniem 2,1–2,5 km, dalej jest bryła koron
            DistanceFadeMode = BaseMaterial3D.DistanceFadeModeEnum.PixelDither, DistanceFadeMinDistance = 2500, DistanceFadeMaxDistance = 2100,
        };
        matKrzew = (StandardMaterial3D)matPalm.Duplicate();
        matKrzew.CullMode = BaseMaterial3D.CullModeEnum.Back;   // kępki liści widziane od tyłu miałyby odwróconą normalną i czarne plamy
        palma = SiatkaPalmy(true); palmaDaleka = SiatkaPalmy(false);
        krzew = SiatkaKrzewu(true); krzewDaleki = SiatkaKrzewu(false);
        baza = BazaNaLadzie();
        AddChild(baza);
    }

    /// <summary>Co klatkę: kamera w świecie, pływający początek.</summary>
    public void Aktualizuj(W3 kam, W3 poczatek)
    {
        if (!Atole.Wczytane) return;
        mat.SetShaderParameter("przesuniecie", new Vector2((float)poczatek.X, (float)poczatek.Z));
        Teren(kam, poczatek);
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
                    palmy[kl] = (null, Task.Run(() => Posadz(x0, z0)), x0, z0);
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
                if (t.Palmy.Length + t.Krzewy.Length > 0)
                {
                    mi = new Node3D(); AddChild(mi);
                    // ćwiartki po 250 m: bliska siatka palmy tylko w kilku najbliższych
                    for (int c = 0; c < Czesci * Czesci; c++)
                    {
                        var wyb = t.Czesc[c];
                        Zbiorcza(mi, palma, t.Palmy, t.KolPalm, wyb, 0, PalmyBlisko, true);
                        Zbiorcza(mi, palmaDaleka, t.Palmy, t.KolPalm, wyb, PalmyBlisko, 0, false);
                        Zbiorcza(mi, krzew, t.Krzewy, t.KolKrzewow, t.CzescKrz[c], 0, KrzewyBlisko, false);
                        Zbiorcza(mi, krzewDaleki, t.Krzewy, t.KolKrzewow, t.CzescKrz[c], KrzewyBlisko, 0, false);   // cienie słońca i tak sięgają najwyżej kilkuset metrów
                    }
                }
                palmy[kl] = (mi, null, p.X, p.Z);
            }
            if (mi != null) mi.Position = SamolotWizual.Wek(new W3(p.X, 0, p.Z) - poczatek);
        }
        foreach (var kl in usun) palmy.Remove(kl);
        baza.Position = SamolotWizual.Wek(pozBazy - poczatek);
        MapyOceanu(kam);
    }

    /// <summary>Rośliny jednego rodzaju (wyb = numery egzemplarzy, null = wszystkie), widoczne od–do [m] od środka grupy (0 = bez granicy).</summary>
    void Zbiorcza(Node3D rodzic, Mesh siatka, Transform3D[] t, Color[] kol, int[]? wyb, float od, float doo, bool cien)
    {
        int n = wyb?.Length ?? t.Length;
        if (n == 0) return;
        var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = siatka, InstanceCount = n };
        for (int k = 0; k < n; k++) { int w = wyb == null ? k : wyb[k]; mm.SetInstanceTransform(k, t[w]); mm.SetInstanceColor(k, kol[w]); }
        rodzic.AddChild(new MultiMeshInstance3D
        {
            Multimesh = mm, MaterialOverride = siatka == krzew || siatka == krzewDaleki ? matKrzew : matPalm, VisibilityRangeBegin = od, VisibilityRangeEnd = doo,
            CastShadow = cien ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off,
        });
    }

    // ---------------- teren wysepek ----------------
    /// <summary>Wybór kafli wg odległości; nowy zestaw pokazywany w całości, gdy wszystkie jego siatki są gotowe (bez dziur i nakładania).</summary>
    void Teren(W3 kam, W3 poczatek)
    {
        bool gotowe = true;
        foreach (var kl in nastepne)
        {
            var k = teren[kl];
            if (k.Zad is { IsCompleted: true })
            {
                var arr = k.Zad.Result; k.Zad = null; k.Gotowy = true;
                if (arr != null)
                {
                    var m = new ArrayMesh(); m.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arr);
                    k.Mi = new MeshInstance3D { Mesh = m, MaterialOverride = mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false };
                    AddChild(k.Mi);
                }
            }
            gotowe &= k.Gotowy;
        }
        if (gotowe)
        {
            if (!ReferenceEquals(pokazane, nastepne))
            {
                foreach (var kl in nastepne) if (teren[kl].Mi is { } mi) mi.Visible = true;
                foreach (var kl in pokazane) if (!nastepne.Contains(kl)) { teren[kl].Mi?.QueueFree(); teren.Remove(kl); }
                pokazane = nastepne;
            }
            var nowe = new HashSet<(int, int, int)>();
            double bok = Lod[^1].Bok;
            int i0 = (int)Math.Floor((kam.X - ZasiegTerenu) / bok), i1 = (int)Math.Floor((kam.X + ZasiegTerenu) / bok);
            int j0 = (int)Math.Floor((kam.Z - ZasiegTerenu) / bok), j1 = (int)Math.Floor((kam.Z + ZasiegTerenu) / bok);
            for (int i = i0; i <= i1; i++) for (int j = j0; j <= j1; j++) Wybierz(Lod.Length - 1, i, j, kam, nowe);
            if (!nowe.SetEquals(pokazane))
            {
                foreach (var kl in nowe)
                    if (!teren.ContainsKey(kl))
                    {
                        var (l, i, j) = kl;
                        double b = Lod[l].Bok, kr = Lod[l].Krok;
                        teren[kl] = new Kafel { X = i * b, Z = j * b, Zad = Task.Run(() => SiatkaTerenu(i * b, j * b, b, kr, l == 0)) };
                    }
                nastepne = nowe;
            }
        }
        foreach (var kl in pokazane) if (teren[kl] is { Mi: { } mi } k) mi.Position = SamolotWizual.Wek(new W3(k.X, 0, k.Z) - poczatek);
    }

    void Wybierz(int l, int i, int j, W3 kam, HashSet<(int, int, int)> wyn)
    {
        double b = Lod[l].Bok, x = i * b, z = j * b;
        if (!JestLad(l, i, j)) return;
        double dx = Math.Max(Math.Max(x - kam.X, kam.X - x - b), 0), dz = Math.Max(Math.Max(z - kam.Z, kam.Z - z - b), 0);
        double d = Math.Sqrt(dx * dx + dz * dz + kam.Y * kam.Y);
        // histereza: kafel już podzielony zostaje podzielony o 10 % dalej
        double prog = l > 0 ? Lod[l - 1].Do * (teren.ContainsKey((l, i, j)) ? 1 : 1.1) : 0;
        if (l == 0 || d > prog) { wyn.Add((l, i, j)); return; }
        int n = (int)(b / Lod[l - 1].Bok);
        for (int a = 0; a < n; a++) for (int c = 0; c < n; c++) Wybierz(l - 1, i * n + a, j * n + c, kam, wyn);
    }

    readonly Dictionary<(int, int, int), bool> jestLad = new();
    bool JestLad(int l, int i, int j)
    {
        if (jestLad.TryGetValue((l, i, j), out var t)) return t;
        double b = Lod[l].Bok;
        foreach (var n in Atole.PoligonyW(i * b - 16, j * b - 16, (i + 1) * b + 16, (j + 1) * b + 16)) if (Atole.Poligony[n].Rodzaj == RodzajTerenu.Lad) { t = true; break; }
        return jestLad[(l, i, j)] = t;
    }

    /// <summary>Gładki szum 0…1 o oczku „skala” [m] w układzie świata (gęstość lasu, nierówne korony).</summary>
    static double Szum(double x, double z, double skala)
    {
        x /= skala; z /= skala;
        double fx = Math.Floor(x), fz = Math.Floor(z), u = x - fx, v = z - fz;
        u = u * u * (3 - 2 * u); v = v * v * (3 - 2 * v);
        static double H(double i, double j)
        {
            uint h = unchecked((uint)(int)i * 374761393u + (uint)(int)j * 668265263u);
            h = unchecked((h ^ (h >> 13)) * 1274126177u); h ^= h >> 16;
            return h / 4294967296.0;
        }
        return (H(fx, fz) * (1 - u) + H(fx + 1, fz) * u) * (1 - v) + (H(fx, fz + 1) * (1 - u) + H(fx + 1, fz + 1) * u) * v;
    }

    /// <summary>Gęstość lasu 0…1: przeważnie zwarty, miejscami polany (zgadnięte: ok. 1/8 powierzchni).</summary>
    static double Gestosc(double x, double z)
    {
        double s = 0.65 * Szum(x, z, 95) + 0.35 * Szum(x + 500, z - 300, 31);
        return Math.Clamp((s - 0.27) / 0.12, 0, 1);
    }

    /// <summary>Kafel terenu: powierzchnia gruntu (plaża wg Atole.WysokoscBrzegu, do −1,2 m) i nad nią bryła lasu widziana z daleka.
    /// UV = (odległość od brzegu, gęstość lasu), UV2.x = 1 dla bryły lasu. Wątek w tle.</summary>
    static Godot.Collections.Array? SiatkaTerenu(double x0, double z0, double bok, double krok, bool drobny)
    {
        int m = (int)Math.Round(bok / krok), w = m + 3;   // margines 1 oczka na nachylenia
        const double Zas = 60;
        var d = Atole.Odleglosc(x0 - krok, z0 - krok, krok, w, w, Math.Max(Zas, krok * 1.5), false);
        var hg = new float[w * w]; var hl = new float[w * w]; var ge = new float[w * w];
        for (int j = 0; j < w; j++)
            for (int i = 0; i < w; i++)
            {
                int o = j * w + i;
                double x = x0 + (i - 1) * krok, z = z0 + (j - 1) * krok, od = d[o];
                if (od < -Zas + 1) { hg[o] = -1.5f; hl[o] = -1.5f; continue; }
                double g = Gestosc(x, z), h = Atole.WysokoscBrzegu(od);
                hg[o] = (float)h; ge[o] = (float)g;
                // las: od pasa krzewów przy plaży rośnie do pełnej wysokości ok. 35 m w głąb; wierzch nierówny
                double t = Math.Clamp((od - PasPlazy + 3) / 30, 0, 1);
                double wys = (WysLasu * Math.Sqrt(t) + (Szum(x, z, 17) - 0.5) * 9 * t + (Szum(x, z, 60) - 0.5) * 5 * t) * (0.12 + 0.88 * g);
                hl[o] = od > PasPlazy - 4 ? (float)(h + Math.Max(wys, 0)) : (float)h - 0.5f;
            }
        var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var uv2 = new List<Vector2>(); var idx = new List<int>();
        var nr = new int[w * w];
        for (int war = 0; war < 2; war++)
        {
            var hh = war == 0 ? hg : hl;
            double prog = war == 0 ? -12 : PasPlazy - 4;
            Array.Fill(nr, -1);
            int Wierzch(int i, int j)
            {
                int o = j * w + i;
                if (nr[o] >= 0) return nr[o];
                nr[o] = v.Count;
                v.Add(new Vector3((float)((i - 1) * krok), hh[o], (float)((j - 1) * krok)));
                n.Add(new Vector3(hh[o - 1] - hh[o + 1], (float)(2 * krok), hh[o - w] - hh[o + w]).Normalized());
                uv.Add(new Vector2(d[o], ge[o])); uv2.Add(new Vector2(war, 0));
                return nr[o];
            }
            for (int j = 1; j <= m; j++)
                for (int i = 1; i <= m; i++)
                {
                    int o = j * w + i;
                    if (d[o] < prog && d[o + 1] < prog && d[o + w] < prog && d[o + w + 1] < prog) continue;
                    int a = Wierzch(i, j), b = Wierzch(i + 1, j), c = Wierzch(i + 1, j + 1), e = Wierzch(i, j + 1);
                    if (Math.Abs(d[o] - d[o + w + 1]) < Math.Abs(d[o + 1] - d[o + w])) { idx.Add(a); idx.Add(b); idx.Add(c); idx.Add(a); idx.Add(c); idx.Add(e); }
                    else { idx.Add(a); idx.Add(b); idx.Add(e); idx.Add(b); idx.Add(c); idx.Add(e); }
                }
        }
        if (idx.Count == 0) return null;
        var arr = new Godot.Collections.Array();
        arr.Resize((int)Mesh.ArrayType.Max);
        arr[(int)Mesh.ArrayType.Vertex] = v.ToArray();
        arr[(int)Mesh.ArrayType.Normal] = n.ToArray();
        arr[(int)Mesh.ArrayType.TexUV] = uv.ToArray();
        arr[(int)Mesh.ArrayType.TexUV2] = uv2.ToArray();
        arr[(int)Mesh.ArrayType.Index] = idx.ToArray();
        return arr;
    }

    // ---------------- palmy i krzewy ----------------
    /// <summary>Rośliny w kaflu 1 km: palmy co ok. 8 m tam, gdzie las gęsty, przy plaży rzadsze i pochylone; krzewy (Scaevola, Tournefortia)
    /// zwartym pasem za plażą i rzadko w głębi. Wątek w tle.</summary>
    static Rosliny Posadz(double x0, double z0)
    {
        const double Krok = 8, KrokKrz = 4.5;
        var los = new Random(unchecked((int)(x0 / 1000) * 7919 + (int)(z0 / 1000) * 104729 + 1944));
        const double KS = 5; const int W = (int)(KafelPalm / KS) + 1;
        var od = Atole.Odleglosc(x0, z0, KS, W, W, 60, false);
        double Odl(double x, double z)
        {
            double u = Math.Clamp((x - x0) / KS, 0, W - 1.001), v = Math.Clamp((z - z0) / KS, 0, W - 1.001);
            int i = (int)u, j = (int)v; u -= i; v -= j; int o = j * W + i;
            return (od[o] * (1 - u) + od[o + 1] * u) * (1 - v) + (od[o + W] * (1 - u) + od[o + W + 1] * u) * v;
        }
        var tp = new List<Transform3D>(); var kp = new List<Color>(); var tk = new List<Transform3D>(); var kk = new List<Color>();
        for (double gz = 0; gz < KafelPalm; gz += Krok)
            for (double gx = 0; gx < KafelPalm; gx += Krok)
            {
                double x = x0 + gx + los.NextDouble() * Krok, z = z0 + gz + los.NextDouble() * Krok;
                double r1 = los.NextDouble(), r2 = los.NextDouble(), r3 = los.NextDouble(), r4 = los.NextDouble();
                double d = Odl(x, z);
                if (d < PasPlazy - 2) continue;
                bool brzeg = d < PasPlazy + 9;
                if (r1 > (brzeg ? 0.45 : 0.08 + 0.92 * Gestosc(x, z))) continue;
                float sk = (float)(0.72 + 0.46 * r2);
                var b = Basis.Identity.Rotated(Vector3.Up, (float)(r3 * Math.Tau))
                        .Rotated(new Vector3((float)Math.Cos(r4 * 6.28), 0, (float)Math.Sin(r4 * 6.28)), (float)((brzeg ? 0.30 : 0.09) * r2))
                        .Scaled(new Vector3(sk, sk, sk));
                tp.Add(new Transform3D(b, new Vector3((float)(x - x0), (float)Atole.WysokoscBrzegu(d) - 0.15f, (float)(z - z0))));
                float j = (float)(0.75 + 0.5 * r4);
                kp.Add(new Color(j * (float)(0.9 + 0.35 * r3), j, j * 0.9f));
            }
        for (double gz = 0; gz < KafelPalm; gz += KrokKrz)
            for (double gx = 0; gx < KafelPalm; gx += KrokKrz)
            {
                double x = x0 + gx + los.NextDouble() * KrokKrz, z = z0 + gz + los.NextDouble() * KrokKrz;
                double r1 = los.NextDouble(), r2 = los.NextDouble(), r3 = los.NextDouble();
                double d = Odl(x, z) + (Szum(x, z, 13) - 0.5) * 8;   // brzeg pasa krzewów nierówny
                if (d < PasPlazy) continue;
                bool pas = d < PasPlazy + 13;
                if (r1 > (pas ? 0.85 : 0.30 * Gestosc(x, z))) continue;
                float sz = (float)((pas ? 2.0 : 2.4) + 2.2 * r2), wy = (float)((pas ? 1.0 + (d - PasPlazy) * 0.13 : 2.4) + 1.3 * r3);
                tk.Add(new Transform3D(Basis.Identity.Scaled(new Vector3(sz, wy, sz)).Rotated(Vector3.Up, (float)(r3 * 40)),
                    new Vector3((float)(x - x0), (float)Atole.WysokoscBrzegu(Odl(x, z)) - 0.2f, (float)(z - z0))));
                float j = (float)(0.65 + 0.6 * r2);
                kk.Add(new Color(j * (float)(0.85 + 0.4 * r3), j, j * 0.85f));
            }
        return new Rosliny(tp.ToArray(), kp.ToArray(), tk.ToArray(), kk.ToArray(), Podziel(tp), Podziel(tk));

        static int[][] Podziel(List<Transform3D> t)
        {
            var cz = new List<int>[Czesci * Czesci];
            for (int c = 0; c < cz.Length; c++) cz[c] = new List<int>();
            for (int k = 0; k < t.Count; k++)
            {
                static int Nr(float v) => Math.Clamp((int)(v / (KafelPalm / Czesci)), 0, Czesci - 1);
                cz[Nr(t[k].Origin.Z) * Czesci + Nr(t[k].Origin.X)].Add(k);
            }
            return Array.ConvertAll(cz, c => c.ToArray());
        }
    }

    /// <summary>Krzew o promieniu i wysokości ok. 1. Daleki: nierówna kopuła (24 trójkąty). Bliski: mniejsza, ciemna kopuła w środku
    /// i 150 sterczących kępek liści; normalne jak na kopule, więc całość ma miękkie światło bez graniastych ścian.</summary>
    static ArrayMesh SiatkaKrzewu(bool bliski)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        const int B = 8;
        float sk = bliski ? 0.80f : 1f, jas = bliski ? 0.70f : 1f;
        Vector3 P(int pier, int k)
        {
            k %= B;
            if (pier == 2) return new Vector3(0.05f, 1, -0.04f) * sk;
            float a = k * Mathf.Tau / B + pier * 0.4f, r = (pier == 0 ? 1f : 0.72f) * (0.82f + 0.36f * Mathf.PosMod(k * 0.618f + pier * 0.37f, 1));
            return new Vector3(Mathf.Cos(a) * r, pier == 0 ? 0 : 0.62f + 0.2f * Mathf.PosMod(k * 0.382f, 1), Mathf.Sin(a) * r) * sk;
        }
        Color C(Vector3 p) => new Color(0.045f, 0.08f, 0.025f).Lerp(new Color(0.10f, 0.155f, 0.05f), Mathf.Clamp(p.Y, 0, 1));
        Vector3 N(Vector3 p) => new Vector3(p.X, 0.35f + p.Y * 0.8f, p.Z).Normalized();
        void T(Vector3 a, Vector3 b, Vector3 c) => Trojkat(st, C((a + b + c) / 3) * jas, a, b, c, N(a), N(b), N(c));
        for (int k = 0; k < B; k++)
        {
            T(P(0, k), P(1, k), P(0, k + 1)); T(P(0, k + 1), P(1, k), P(1, k + 1));
            T(P(1, k), P(2, 0), P(1, k + 1));
        }
        if (!bliski) return st.Commit();
        var los = new Random(1944);
        float L() => (float)los.NextDouble();
        const int Kep = 150;
        for (int i = 0; i < Kep; i++)
        {
            // równomiernie po półkuli (złoty kąt), z trzema garbami, żeby obrys nie był kołem
            float y = (i + 0.5f) / Kep, a = i * 2.39996f, r = Mathf.Sqrt(1 - y * y);
            float garb = 0.80f + 0.16f * Mathf.Sin(a * 3 + 1) + 0.14f * Mathf.Sin(a * 5 + y * 6);
            var kier = new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
            var srod = kier * garb * (0.86f + 0.2f * L()); srod.Y = Mathf.Max(srod.Y, 0.03f);
            var n = N(kier);
            var osL = (kier + new Vector3(L() - 0.5f, 0.35f + 0.5f * L(), L() - 0.5f) * 1.1f).Normalized();   // liść wznosi się na zewnątrz
            var bok = osL.Cross(new Vector3(L() - 0.5f, L() - 0.5f, L() - 0.5f)).Normalized();
            float dl = 0.17f + 0.13f * L(), sz = 0.07f + 0.05f * L();
            var kol = C(srod) * (0.80f + 0.35f * L());
            Vector3 p0 = srod - osL * dl * 0.5f, p1 = srod + bok * sz, p2 = srod + osL * dl * 0.6f, p3 = srod - bok * sz;
            Trojkat(st, kol, p0, p1, p2, n, n, n); Trojkat(st, kol, p0, p2, p3, n, n, n);
        }
        return st.Commit();
    }

    /// <summary>Trójkąt z jedną normalną na wierzchołek, zawsze przodem w stronę normalnych (tył odwraca normalną i ciemnieje).</summary>
    static void Trojkat(SurfaceTool st, Color c, Vector3 a, Vector3 b, Vector3 d, Vector3 na, Vector3 nb, Vector3 nd)
    {
        if ((b - a).Cross(d - a).Dot(na + nb + nd) > 0) { (b, d) = (d, b); (nb, nd) = (nd, nb); }
        st.SetColor(c); st.SetNormal(na); st.AddVertex(a); st.SetColor(c); st.SetNormal(nb); st.AddVertex(b); st.SetColor(c); st.SetNormal(nd); st.AddVertex(d);
    }

    /// <summary>Palma kokosowa ok. 18 m: wygięty pień i opadające, złożone w daszek liście. Bliska: 13 liści po 4 odcinki (ok. 220 trójkątów),
    /// daleka: 7 liści po 2 odcinki (ok. 40 trójkątów).</summary>
    static ArrayMesh SiatkaPalmy(bool bliska)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        var pien = new Color(0.17f, 0.15f, 0.12f); var lisc = new Color(0.06f, 0.11f, 0.03f); var liscK = new Color(0.11f, 0.155f, 0.05f);   // liniowe
        int boki = bliska ? 5 : 3, odc = bliska ? 4 : 2;
        Vector3 Os(float u) => new(1.4f * u * u, 17f * u, 0);   // lekki łuk pnia
        for (int s = 0; s < odc; s++)
        {
            float u0 = s / (float)odc, u1 = (s + 1) / (float)odc;
            float r0 = Mathf.Lerp(0.24f, 0.13f, u0), r1 = Mathf.Lerp(0.24f, 0.13f, u1);
            for (int k = 0; k < boki; k++)
            {
                float a0 = k * Mathf.Tau / boki, a1 = (k + 1) * Mathf.Tau / boki;
                Vector3 N(float a) => new(Mathf.Cos(a), 0, Mathf.Sin(a));
                Vector3 p0 = Os(u0) + N(a0) * r0, p1 = Os(u0) + N(a1) * r0, p2 = Os(u1) + N(a1) * r1, p3 = Os(u1) + N(a0) * r1;
                Trojkat(st, pien, p0, p1, p2, N(a0), N(a1), N(a1)); Trojkat(st, pien, p0, p2, p3, N(a0), N(a1), N(a0));
            }
        }
        var szczyt = Os(1);
        int lisci = bliska ? 13 : 7, odcL = bliska ? 4 : 2;
        for (int l = 0; l < lisci; l++)
        {
            float a = l * 2.39996f, pion = Mathf.PosMod(l * 0.618f, 1);     // złoty kąt; część liści wzniesiona, część zwisa
            var kier = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); var bok = new Vector3(-kier.Z, 0, kier.X);
            float wzn = Mathf.Lerp(0.3f, 2.8f, pion), opad = Mathf.Lerp(3.6f, 3.2f, pion), dl = Mathf.Lerp(4.0f, 4.7f, pion);
            Vector3 L(float u) => szczyt + kier * (dl * (u - 0.12f * u * u)) + Vector3.Up * (wzn * u - opad * u * u);
            float Sz(float u) => (bliska ? 0.62f : 0.85f) * Mathf.Sin(Mathf.Pi * Mathf.Clamp(0.06f + 0.94f * Mathf.Pow(u, 0.7f), 0, 1));
            var kol = lisc.Lerp(liscK, Mathf.PosMod(l * 0.37f, 1));
            for (int s = 0; s < odcL; s++)
            {
                float u0 = s / (float)odcL, u1 = (s + 1) / (float)odcL;
                Vector3 p0 = L(u0), p1 = L(u1), os = (p1 - p0).Normalized(), gora = bok.Cross(os); if (gora.Y < 0) gora = -gora;
                if (!bliska)
                {
                    if (s == 0) Trojkat(st, kol, p0, p1 - bok * 0.6f, p1 + bok * 0.6f, gora, gora, gora); else Trojkat(st, kol, p0 - bok * 0.6f, p0 + bok * 0.6f, p1, gora, gora, gora);
                    continue;
                }
                for (int st2 = -1; st2 <= 1; st2 += 2)
                {   // połówka liścia opada od żebra
                    var b = bok * st2; var nn = (gora + b * 0.55f).Normalized();
                    Vector3 q0 = p0 + b * Sz(u0) - Vector3.Up * (0.55f * Sz(u0)), q1 = p1 + b * Sz(u1) - Vector3.Up * (0.55f * Sz(u1));
                    Trojkat(st, kol, p0, p1, q1, nn, nn, nn); Trojkat(st, kol, p0, q1, q0, nn, nn, nn);
                }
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
        xb += 14;   // plaża podnosi się łagodnie: pochylnia wchodzi na pełną wysokość gruntu 25 m od wody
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
    // R: odległość od krawędzi twardego terenu (rafa + ląd), B: od brzegu lądu — ze znakiem (+ w środku), 0…255 = ±ZasiegMapy;
    // G: laguna (0 ocean … 1 laguna, rozmyta w przejściach). Odległości interpolują się gładko, więc brzeg nie jest schodkowany
    // przy 16 m/px. Dwa poziomy: dokładny i zgrubny.
    const int MapaPx = 1024;
    static readonly double[] MapaRozm = { 16384, 131072 };
    static readonly double[] ZasiegMapy = { 256, 2048 };      // m (te same liczby w shaderze oceanu)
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
            mapaZad[poz] = Task.Run(() => Mapa(cx, cz, MapaRozm[p], ZasiegMapy[p], p == 0 ? 6 : 1));
        }
    }

    static Image Mapa(double cx, double cz, double rozm, double zasieg, int prom)
    {
        int w = MapaPx;
        double krok = rozm / w, x0 = cx - rozm / 2, z0 = cz - rozm / 2;
        var r = Atole.Rasteryzuj(x0, z0, krok, w, w);
        var dT = Atole.Odleglosc(x0 + krok / 2, z0 + krok / 2, krok, w, w, zasieg, true);
        var dL = Atole.Odleglosc(x0 + krok / 2, z0 + krok / 2, krok, w, w, zasieg, false);
        // laguna: udział laguny w wodzie w sąsiedztwie (rafa i ląd się nie liczą, więc przy brzegu nie blednie)
        var lag = new float[w * w]; var woda = new float[w * w];
        for (int i = 0; i < r.Length; i++) { lag[i] = r[i] == (byte)RodzajTerenu.Laguna ? 1 : 0; woda[i] = r[i] <= (byte)RodzajTerenu.Laguna ? 1 : 0; }
        Rozmyj(lag, w, prom); Rozmyj(woda, w, prom);
        var b = new byte[w * w * 4];
        byte Kod(float d) => (byte)Math.Clamp(Math.Round((d / zasieg * 0.5 + 0.5) * 255), 0, 255);
        for (int i = 0; i < r.Length; i++)
        {
            b[4 * i] = Kod(dT[i]);
            b[4 * i + 1] = (byte)(woda[i] > 1e-4f ? Math.Clamp(lag[i] / woda[i], 0, 1) * 255 : 128);
            b[4 * i + 2] = Kod(dL[i]);
            b[4 * i + 3] = 255;
        }
        var img = Image.CreateFromData(w, w, false, Image.Format.Rgba8, b);
        img.GenerateMipmaps();
        return img;
    }

    /// <summary>Średnia w kwadracie (2r+1)², sumą kroczącą (wiersze, potem kolumny).</summary>
    static void Rozmyj(float[] m, int w, int r)
    {
        var a = new float[w];
        for (int os = 0; os < 2; os++)
            for (int j = 0; j < w; j++)
            {
                int p = os == 0 ? j * w : j, k = os == 0 ? 1 : w;
                double s = 0;
                for (int i = 0; i < w; i++) a[i] = m[p + i * k];
                for (int i = -r; i < w; i++)
                {
                    if (i + r < w) s += a[i + r];
                    if (i - r - 1 >= 0) s -= a[i - r - 1];
                    if (i >= 0) m[p + i * k] = (float)(s / (2 * r + 1));
                }
            }
    }

    /// <summary>Siatki, rośliny i mapy w tle policzone (zrzuty czekają na komplet).</summary>
    public bool Gotowe
    {
        get
        {
            foreach (var k in teren.Values) if (k.Zad != null) return false;
            foreach (var p in palmy.Values) if (p.Zad != null) return false;
            return mapaZad[0] == null && mapaZad[1] == null;
        }
    }
}
