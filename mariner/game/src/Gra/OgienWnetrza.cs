// Pożar w kadłubie (2026-12-26; wcześniej 40 kwadratów z rozmytą kropką wewnątrz mebli: widać było tylko pomarańczową łunę).
// Ognisk jest do czterech w każdym miejscu pożaru: przybywa ich, gdy ogień rośnie, a gaszone znikają po kolei od ostatniego, więc strumień
// trzeba przenosić z jednego na drugie (Cel = to, które teraz trzeba gasić; tam jest element OGIEN). Siła i miejsce idą z telemetrii
// (Tel.PozarKad, PozarMiejsce), dlatego u wszystkich pali się tak samo, a zasady gaszenia i tempo są bez zmian (Sim/SystemyAwarieF.cs).
// Dym, który wychodzi z kadłuba na zewnątrz, rysuje EfektyWyciekow (bez zmian).
// Od 2026-12-26 (user: „przy instalacjach, które rzeczywiście mogą stanąć w ogniu”) ogień stoi na konkretnym sprzęcie, nie na podłodze przedziału.
// Zgadnięte: wielkość ognisk, progi rozprzestrzeniania, gęstość dymu, jasność.
using System;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class OgienWnetrza : Node3D
{
    /// <summary>P = punkt na powierzchni sprzętu, N = jej prostopadła (ściana, przód obudowy albo góra), W = wielkość płomienia.</summary>
    readonly record struct Punkt(Vector3 P, Vector3 N, float W)
    {
        public Vector3 Srodek => P + N * (N.Y > 0.5f ? 0 : 0.09f);   // na ściance ogień stoi tuż przed nią
    }
    static Punkt O(float x, float y, float z, float nx, float ny, float nz, float w) => new(new(x, y, z), new Vector3(nx, ny, nz).Normalized(), w);
    // kolejność jak Systemy.MiejscaPozaru; punkty leżą na sprzęcie, sprawdzone promieniami na modelu
    static readonly Punkt[][] Ogniska =
    {
        new[] { O(0.60f, 2.95f, 6.95f, 0, 0, -1, 0.62f), O(0.24f, 3.10f, 6.90f, 0.5f, 0, -0.87f, 0.55f), O(0.45f, 2.70f, 6.68f, 0, 1, 0, 0.75f), O(0.86f, 3.15f, 6.85f, -0.53f, 0, -0.85f, 0.55f) },
        new[] { O(0.70f, 2.90f, 5.67f, -1, 0, 0, 0.65f), O(0.70f, 2.60f, 5.86f, -1, 0, 0, 0.70f), O(1.02f, 3.23f, 5.60f, 0, 1, 0, 0.42f), O(0.70f, 2.70f, 5.50f, -1, 0, 0, 0.65f) },
        // paliwo: pali się przewód i to, co z niego skapało na podłogę
        new[] { O(-1.22f, 2.30f, 7.50f, 1, 0, 0, 0.65f), O(-0.98f, 1.06f, 7.48f, 0, 1, 0, 1f), O(-1.22f, 1.75f, 7.42f, 1, 0, 0, 0.8f), O(-0.62f, 1.06f, 7.40f, 0, 1, 0, 0.9f) },
        new[] { O(1.17f, 1.58f, 12.60f, -1, 0, 0, 0.8f), O(0.92f, 1.06f, 12.60f, 0, 1, 0, 0.85f), O(1.17f, 2.10f, 12.66f, -1, 0, 0, 0.6f), O(1.17f, 1.50f, 12.36f, -1, 0, 0, 0.55f) },   // dalej z tyłu wiązkę zasłania regał z amunicją
        new[] { O(0.45f, 2.05f, 7.50f, -1, 0, 0, 0.7f), O(0.24f, 1.06f, 7.46f, 0, 1, 0, 1f), O(0.45f, 1.55f, 7.42f, -1, 0, 0, 0.8f), O(-0.06f, 1.06f, 7.44f, 0, 1, 0, 0.9f) },
        new[] { O(-0.60f, 3.325f, 4.45f, 0, 1, 0, 0.42f), O(-0.435f, 3.05f, 4.50f, 1, 0, 0, 0.6f), O(-0.70f, 3.325f, 4.15f, 0, 1, 0, 0.42f), O(-0.435f, 2.75f, 4.40f, 1, 0, 0, 0.7f) },
        // zbiornik kadłubowy: paliwo i ogień wychodzą spod podłogi przedziału za dźwigarem (miejsca zgadnięte)
        new[] { O(0.0f, 1.06f, 8.90f, 0, 1, 0, 1f), O(0.22f, 1.06f, 9.35f, 0, 1, 0, 0.9f), O(-0.20f, 1.06f, 9.60f, 0, 1, 0, 0.9f), O(0.05f, 1.06f, 10.05f, 0, 1, 0, 1f) },
    };
    static readonly float[] Prog = { 0, 0.30f, 0.55f, 0.78f }, Sufit = { 3.92f, 3.92f, 3.0f, 3.9f, 3.0f, 3.9f, 3.0f };

    /// <summary>Ile ognisk pali się przy tej sile pożaru.</summary>
    static int Ile(float p) { int n = 0; while (n < 4 && p > Prog[n]) n++; return n; }
    static float SilaOgniska(int k, float p) => p <= Prog[k] ? 0 : Mathf.Lerp(0.5f, 1f, Mathf.Clamp((p - Prog[k]) / 0.35f, 0, 1));

    /// <summary>Ognisko do gaszenia teraz (układ modelu) albo null.</summary>
    public static Vector3? Cel(int miejsce, float p) => miejsce < 0 || miejsce >= Ogniska.Length || Ile(p) is not (> 0 and var n) ? null : Ogniska[miejsce][n - 1].Srodek + new Vector3(0, 0.16f * Ogniska[miejsce][n - 1].W, 0);

    sealed class Ognisko { public Node3D N = null!; public MeshInstance3D[] Platy = null!; public CpuParticles3D Dym = null!, Iskry = null!; public Decal Slad = null!; public float Sila, Osmalenie; }
    readonly Ognisko?[,] og = new Ognisko?[Ogniska.Length, 4];
    readonly CpuParticles3D?[] czapa = new CpuParticles3D?[Ogniska.Length];
    readonly OmniLight3D swiatlo = new() { LightColor = new Color(1f, 0.52f, 0.20f), OmniRange = 5.5f, LightEnergy = 0, Visible = false, ShadowEnabled = true, OmniShadowMode = OmniLight3D.ShadowMode.DualParaboloid, OmniAttenuation = 1.3f };
    static ShaderMaterial? mat; static ImageTexture? slad, zar;
    float czas;

    public override void _Ready() => AddChild(swiatlo);

    static ShaderMaterial MatPlomien()
    {
        if (mat != null) return mat;
        mat = new ShaderMaterial { Shader = new Shader { Code = Kod } };
        mat.SetShaderParameter("szum", Czastki.Szum());
        return mat;
    }

    Ognisko Zrob(int m, int k)
    {
        var pk = Ogniska[m][k]; float W = pk.W;
        var o = new Ognisko { N = new Node3D { Position = pk.Srodek }, Platy = new MeshInstance3D[5] };
        AddChild(o.N);
        for (int i = 0; i < o.Platy.Length; i++)
        {   // płaty rozstawione po kole, każdy zwrócony do oka: ogień ma głębię, gdy się go obchodzi
            float a = i * 2.4f, r = i == 0 ? 0 : 0.10f + 0.035f * (i % 3), szer = 0.34f + 0.07f * ((i * 3) % 4), wys = (i == 0 ? 0.92f : 0.45f + 0.13f * ((i * 2) % 5));
            var q = new MeshInstance3D { Mesh = new QuadMesh { Size = Vector2.One, Material = MatPlomien() }, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, ExtraCullMargin = 1, Position = new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r) * W };
            q.SetInstanceShaderParameter("wym", new Vector2(szer, wys) * W); q.SetInstanceShaderParameter("ziarno", i * 0.37f + k * 0.21f + m * 0.13f);
            o.N.AddChild(q); o.Platy[i] = q;
        }
        o.Dym = new CpuParticles3D
        {
            Emitting = false, Amount = 46, Lifetime = 3.2f, LocalCoords = true, Position = new Vector3(0, 0.38f * W, 0),
            Mesh = new QuadMesh { Size = new Vector2(0.72f, 0.72f), Material = Czastki.MatDym(0, 0.30f, 0.9f) },
            Direction = Vector3.Up, Spread = 12, InitialVelocityMin = 0.75f, InitialVelocityMax = 1.05f, DampingMin = 0.34f, DampingMax = 0.44f, Gravity = Vector3.Zero,
            EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere, EmissionSphereRadius = 0.12f, ScaleAmountMin = 0.8f, ScaleAmountMax = 1.3f, ScaleAmountCurve = Czastki.Rosnie(0.22f),
            ColorRamp = Czastki.Grad((0, new Color(0.10f, 0.08f, 0.07f, 0)), (0.10f, new Color(0.07f, 0.065f, 0.06f, 0.50f)), (0.6f, new Color(0.11f, 0.11f, 0.11f, 0.40f)), (1, new Color(0.17f, 0.17f, 0.17f, 0))),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        Czastki.Obrot(o.Dym, 30); o.N.AddChild(o.Dym);
        o.Iskry = new CpuParticles3D
        {
            Emitting = false, Amount = 26, Lifetime = 1.3f, LocalCoords = true, Position = new Vector3(0, 0.12f * W, 0),
            Mesh = new QuadMesh { Size = new Vector2(0.016f, 0.016f), Material = Czastki.Mat(Colors.White, true, true) },
            Direction = Vector3.Up, Spread = 32, InitialVelocityMin = 0.5f, InitialVelocityMax = 1.5f, Gravity = new Vector3(0, 0.3f, 0), TangentialAccelMin = -1.2f, TangentialAccelMax = 1.2f,
            EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere, EmissionSphereRadius = 0.14f, ScaleAmountMin = 0.4f, ScaleAmountMax = 1.2f,
            ColorRamp = Czastki.Grad((0, new Color(1, 0.75f, 0.35f, 1)), (0.6f, new Color(1, 0.35f, 0.08f, 0.9f)), (1, new Color(0.5f, 0.08f, 0.02f, 0))), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        o.N.AddChild(o.Iskry);
        o.Slad = new Decal { TextureAlbedo = Slad(), TextureEmission = Zar(), Size = new Vector3(1.15f, 0.7f, 1.15f), AlbedoMix = 0, EmissionEnergy = 0, NormalFade = 0.1f, UpperFade = 0.6f, LowerFade = 0.3f, CullMask = 1 };
        // osmalenie rzutowane na powierzchnię sprzętu: oś Y naklejki = prostopadła
        o.Slad.Basis = new Basis(new Quaternion(Vector3.Up, pk.N)) * new Basis(Vector3.Up, k * 1.7f + m);
        o.Slad.Position = pk.P - pk.Srodek; o.Slad.Size = new Vector3(1.15f * W, pk.N.Y > 0.5f ? 0.7f : 0.4f, 1.15f * W);
        o.N.AddChild(o.Slad);
        return og[m, k] = o;
    }

    /// <summary>Zwęglona podłoga: czarna pośrodku, postrzępiony brzeg.</summary>
    internal static ImageTexture Slad() => slad ??= Obraz((d, s, drobny) => new Color(0.012f + 0.03f * drobny, 0.011f + 0.026f * drobny, 0.010f + 0.022f * drobny, 0.96f * (1 - Mathf.SmoothStep(0.30f, 0.92f, d + 0.45f * s))));
    /// <summary>Żar pod płomieniem: pomarańczowe plamy między czarnymi.</summary>
    static ImageTexture Zar() => zar ??= Obraz((d, s, drobny) => { float a = (1 - Mathf.SmoothStep(0.05f, 0.42f, d + 0.3f * s)) * Mathf.SmoothStep(0.45f, 0.8f, drobny); return new Color(a, a * 0.22f, a * 0.02f, a); });

    static ImageTexture Obraz(Func<float, float, float, Color> f)
    {
        const int n = 128;
        var im = Image.CreateEmpty(n, n, true, Image.Format.Rgba8);
        var a = new FastNoiseLite { Seed = 12, Frequency = 0.035f, FractalOctaves = 3 }; var b = new FastNoiseLite { Seed = 13, Frequency = 0.13f };
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = (x + 0.5f) / n * 2 - 1, v = (y + 0.5f) / n * 2 - 1;
                im.SetPixel(x, y, f(Mathf.Sqrt(u * u + v * v), a.GetNoise2D(x, y), b.GetNoise2D(x, y) * 0.5f + 0.5f));
            }
        im.GenerateMipmaps();
        return ImageTexture.CreateFromImage(im);
    }

    /// <summary>Co klatkę, z telemetrii. ekspozycja: oko przyzwyczajone do ciemnego wnętrza (Kokpit.Ekspozycja), żeby ogień nie był białą plamą.</summary>
    public void Krok(float[] t, float dt, float ekspozycja)
    {
        czas += dt;
        int m = (int)t[Tel.PozarMiejsce]; float p = t[Tel.PozarKad];
        bool pali = m >= 0 && m < Ogniska.Length && p > 0;
        // pełne wszystkie gaśnice i nic się nie pali = naprawiono wszystko albo nowy lot: ślady znikają
        bool czysto = !pali; for (int g = 0; g < 4; g++) czysto &= t[Tel.Gasnica0 + g] >= Systemy.PojemnoscGasnic[g] - 0.01;
        float suma = 0; var srodek = Vector3.Zero;
        for (int a = 0; a < Ogniska.Length; a++)
        {
            float najw = 0;
            for (int k = 0; k < 4; k++)
            {
                float cel = pali && a == m ? SilaOgniska(k, p) : 0;
                var o = og[a, k];
                if (o == null) { if (cel <= 0) continue; o = Zrob(a, k); }
                o.Sila = Mathf.MoveToward(o.Sila, cel, dt * (cel > o.Sila ? 0.6f : 1.6f));
                o.Osmalenie = czysto ? 0 : Mathf.Max(o.Osmalenie, Mathf.Min(1, o.Osmalenie + dt * o.Sila * 0.12f));
                foreach (var q in o.Platy) { q.Visible = o.Sila > 0.02f; q.SetInstanceShaderParameter("sila", o.Sila); q.SetInstanceShaderParameter("jasnosc", 1f / Mathf.Max(0.6f, ekspozycja)); }
                o.Dym.Emitting = o.Sila > 0.05f; o.Iskry.Emitting = o.Sila > 0.15f;
                o.Slad.AlbedoMix = Mathf.Max(o.Osmalenie, Mathf.Min(1, o.Sila * 1.5f) * 0.6f); o.Slad.Visible = o.Slad.AlbedoMix > 0.01f;
                o.Slad.EmissionEnergy = (o.Sila * 3f + (o.Osmalenie > 0.3f && o.Sila < 0.05f && pali ? 0.5f : 0)) * (0.8f + 0.2f * Mathf.Sin(czas * 5 + k)) / Mathf.Max(0.6f, ekspozycja);
                najw = Mathf.Max(najw, o.Sila); suma += o.Sila; srodek += (Ogniska[a][k].P + Ogniska[a][k].N * (Ogniska[a][k].N.Y > 0.5f ? 0 : 0.35f)) * o.Sila;
            }
            // dym zbiera się pod sufitem i zostaje jeszcze chwilę po zgaszeniu
            bool gesto = pali && a == m && p > 0.12f;
            if (gesto && czapa[a] == null) czapa[a] = Czapa(a);
            if (czapa[a] is { } c) c.Emitting = gesto;
        }
        swiatlo.Visible = suma > 0.02f;
        if (!swiatlo.Visible) return;
        float mig = 0.80f + 0.13f * Mathf.Sin(czas * 11.3f) * Mathf.Sin(czas * 4.1f) + 0.10f * Mathf.Sin(czas * 23.7f + Mathf.Sin(czas * 7));
        swiatlo.Position = srodek / suma + new Vector3(0.03f * Mathf.Sin(czas * 9), 0.55f + 0.05f * Mathf.Sin(czas * 13), 0.03f * Mathf.Cos(czas * 8));
        swiatlo.LightEnergy = (0.6f + 0.75f * suma) * mig / Mathf.Max(0.6f, ekspozycja);
    }

    CpuParticles3D Czapa(int m)
    {
        var o = Ogniska[m][0].P;
        var p = new CpuParticles3D
        {
            Emitting = false, Amount = 44, Lifetime = 7, LocalCoords = true, Position = new Vector3(0.1f + o.X * 0.25f, Sufit[m] - 0.36f, o.Z),
            Mesh = new QuadMesh { Size = new Vector2(1.1f, 1.1f), Material = Czastki.MatDym(0, 0.35f, 1.1f) },
            Direction = Vector3.Forward, Spread = 180, InitialVelocityMin = 0.04f, InitialVelocityMax = 0.18f, Gravity = Vector3.Zero, Flatness = 1,
            EmissionShape = CpuParticles3D.EmissionShapeEnum.Box, EmissionBoxExtents = new Vector3(0.42f, 0.10f, 0.75f), ScaleAmountMin = 0.7f, ScaleAmountMax = 1.2f, ScaleAmountCurve = Czastki.Rosnie(0.45f),
            ColorRamp = Czastki.Grad((0, new Color(0.13f, 0.13f, 0.13f, 0)), (0.25f, new Color(0.13f, 0.13f, 0.13f, 0.34f)), (0.7f, new Color(0.16f, 0.16f, 0.16f, 0.28f)), (1, new Color(0.2f, 0.2f, 0.2f, 0))),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        Czastki.Obrot(p, 8); AddChild(p);
        return p;
    }

    // płat zwrócony do kamery wokół pionu kadłuba; kształt i ruch z szumu płynącego w górę
    const string Kod = """
shader_type spatial;
render_mode unshaded, blend_premul_alpha, cull_disabled, depth_draw_never, shadows_disabled;
uniform sampler2D szum : filter_linear_mipmap, repeat_enable;
instance uniform vec2 wym = vec2(0.5, 0.8);
instance uniform float ziarno = 0.0;
instance uniform float sila = 1.0;
instance uniform float jasnosc = 1.0;
void vertex() {
    vec3 y = normalize(MODEL_MATRIX[1].xyz), o = MODEL_MATRIX[3].xyz;
    vec3 x = cross(y, INV_VIEW_MATRIX[3].xyz - o);
    x = length(x) < 1e-3 ? vec3(1.0, 0.0, 0.0) : normalize(x);
    float s = 0.35 + 0.65 * sila;
    vec3 w = o + x * VERTEX.x * wym.x * (0.55 + 0.45 * sila) * 1.7 + y * ((VERTEX.y + 0.5) * wym.y * s * 1.25 - 0.02);
    POSITION = PROJECTION_MATRIX * VIEW_MATRIX * vec4(w, 1.0);
}
void fragment() {
    float v = 1.0 - UV.y, u = UV.x * 2.0 - 1.0;
    float t = TIME * (0.9 + 0.2 * fract(ziarno * 7.0));
    float duzy = texture(szum, vec2(u * 0.16 + ziarno, v * 0.34 - t * 0.62)).r;
    float sredni = texture(szum, vec2(u * 0.42 + ziarno * 2.3, v * 0.75 - t * 1.15)).r;
    float drobny = texture(szum, vec2(u * 1.1 + ziarno * 4.1, v * 1.7 - t * 1.9)).r;
    u += (duzy - 0.5) * 1.5 * smoothstep(0.05, 0.9, v);                         // jęzor wije się coraz mocniej ku górze
    float n = 0.5 * sredni + 0.3 * duzy + 0.2 * drobny;
    float szer = mix(0.72, 0.10, pow(v, 0.75));
    float g = 1.0 - abs(u) / szer;
    g += (n - 0.5) * 3.0 * smoothstep(0.0, 0.45, v) - smoothstep(0.30, 1.0, v) * 1.0;
    float a = smoothstep(0.0, 0.40, g) * smoothstep(0.0, 0.10, v - 0.14 * pow(abs(UV.x * 2.0 - 1.0), 2.0)) * (1.0 - smoothstep(0.82, 1.0, v)) * (1.0 - smoothstep(0.85, 1.0, abs(UV.x * 2.0 - 1.0)));
    float zar = clamp(g * (1.15 - 0.75 * v), 0.0, 1.4);
    vec3 c = mix(vec3(0.42, 0.030, 0.002), vec3(1.0, 0.20, 0.012), smoothstep(0.0, 0.35, zar));
    c = mix(c, vec3(1.35, 0.62, 0.10), smoothstep(0.30, 0.80, zar));
    c = mix(c, vec3(1.7, 1.15, 0.42), smoothstep(0.85, 1.35, zar));
    a *= smoothstep(0.0, 0.12, sila);
    ALBEDO = c * a * jasnosc * 1.3;
    ALPHA = a * 0.8;
}
""";
}
