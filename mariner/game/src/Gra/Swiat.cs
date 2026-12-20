// Scena Pacyfiku: niebo tropiku (Wyspy Marshalla, styczeń 1944), słońce i księżyc z zegara misji, mgła/zamglenie,
// ocean na siatce pierścieniowej wokół kamery i chmury z pola pogody (pogoda i pora dnia: SwiatPogoda.cs).
// Wszystko wiąże się z "pływającym początkiem" (origin), żeby na dużych odległościach nie tracić precyzji.
using System;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class Swiat : Node3D
{
    public DirectionalLight3D Slonce = null!;
    public WorldEnvironment Otoczenie = null!;
    MeshInstance3D ocean = null!, chmury = null!;
    ShaderMaterial matOcean = null!, matChmury = null!, matChmuryGora = null!, matNieba = null!;
    MeshInstance3D chmuryGora = null!;
    double stanMorzaUst = -1;
    int jakoscOceanu = 2;

    public override void _Ready()
    {
        // --- niebo i otoczenie ---
        // niebo tropiku: głęboki błękit w zenicie, jasne, zamglone pasmo nad horyzontem (wilgotne powietrze pasatu)
        // niebo z własnego shadera (shadery/niebo.gdshader): kolory, łuna, księżyc i gwiazdy ustawia SwiatPogoda.cs wg zegara
        var niebo = new ShaderMaterial { Shader = GD.Load<Shader>("res://shadery/niebo.gdshader") };
        matNieba = niebo;
        var env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky,
            Sky = new Sky { SkyMaterial = niebo, ProcessMode = Sky.ProcessModeEnum.Incremental, RadianceSize = Sky.RadianceSizeEnum.Size128 },
            AmbientLightSource = Godot.Environment.AmbientSource.Sky,
            ReflectedLightSource = Godot.Environment.ReflectionSource.Sky,
            TonemapMode = Godot.Environment.ToneMapper.Filmic,
            TonemapExposure = 1.05f,
            TonemapWhite = 6f,
            FogEnabled = true,
            FogLightColor = new Color(0.62f, 0.74f, 0.87f),
            FogDensity = 0.000045f,
            FogAerialPerspective = 0.75f,
            FogSkyAffect = 0.0f,
            GlowEnabled = true,
            GlowIntensity = 0.35f,
            GlowBloom = 0.02f,
            SsaoEnabled = false,
            SsrEnabled = false,
        };
        Otoczenie = new WorldEnvironment { Environment = env };
        AddChild(Otoczenie);

        // słońce: 7° N, styczeń, ok. 10:00 czasu słonecznego -> wysokość ~50°, azymut ~130° (ESE)
        Slonce = new DirectionalLight3D
        {
            LightEnergy = 1.6f,
            LightColor = new Color(1.0f, 0.97f, 0.92f),
            ShadowEnabled = true,
            DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel2Splits,
            DirectionalShadowMaxDistance = 220f,
            ShadowBlur = 1.0f,
            ShadowBias = 0.04f,
            ShadowNormalBias = 1.5f,
        };
        AddChild(Slonce);
        UstawSlonce(50, 130);   // potem co klatkę z zegara misji (SwiatPogoda.cs)

        // --- ocean ---
        var szumN = new NoiseTexture2D
        {
            Width = 512, Height = 512, Seamless = true, AsNormalMap = true, BumpStrength = 6f, GenerateMipmaps = true,
            Noise = new FastNoiseLite { NoiseType = FastNoiseLite.NoiseTypeEnum.Perlin, Frequency = 0.02f, FractalOctaves = 4 },
        };
        matOcean = new ShaderMaterial { Shader = GD.Load<Shader>("res://shadery/ocean.gdshader") };
        matOcean.SetShaderParameter("szum", szumN);
        ocean = new MeshInstance3D { Mesh = SiatkaOceanu(jakoscOceanu), MaterialOverride = matOcean, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        ocean.ExtraCullMargin = 50;
        AddChild(ocean);
        UstawFale();

        // --- chmury (podstawa ~600 m, typowa dla pasatowych cumulusów) ---
        var szumC = new NoiseTexture2D
        {
            Width = 512, Height = 512, Seamless = true, GenerateMipmaps = true,
            Noise = new FastNoiseLite { NoiseType = FastNoiseLite.NoiseTypeEnum.SimplexSmooth, Frequency = 0.008f, FractalType = FastNoiseLite.FractalTypeEnum.Fbm, FractalOctaves = 4 }, Normalize = true,
        };
        matChmury = new ShaderMaterial { Shader = GD.Load<Shader>("res://shadery/chmury.gdshader") };
        matChmury.SetShaderParameter("szum", szumC);
        chmury = new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = new Vector2(80000, 80000) },
            MaterialOverride = matChmury,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(chmury);
        // wierzchołki chmur (widok z góry) — ten sam shader z flagą „gora”
        matChmuryGora = (ShaderMaterial)matChmury.Duplicate();
        matChmuryGora.SetShaderParameter("gora", true);
        chmuryGora = new MeshInstance3D { Mesh = chmury.Mesh, MaterialOverride = matChmuryGora, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        AddChild(chmuryGora);
        ZbudujPogode();
    }

    public void UstawSlonce(double wysDeg, double azDeg)
    {
        // kierunek światła: od słońca do ziemi
        double w = wysDeg * Jedn.Deg, a = azDeg * Jedn.Deg;
        var doSlonca = new Vector3((float)(Math.Sin(a) * Math.Cos(w)), (float)Math.Sin(w), (float)(-Math.Cos(a) * Math.Cos(w)));
        Slonce.LookAtFromPosition(Vector3.Zero, -doSlonca, Mathf.Abs(doSlonca.Y) > 0.99f ? Vector3.Forward : Vector3.Up);
    }

    void UstawFale()
    {
        var f = Ocean.Fale;
        var a = new Vector4[16]; var b = new Vector4[16];
        for (int i = 0; i < f.Length && i < 16; i++)
        {
            a[i] = new Vector4((float)f[i].KierX, (float)f[i].KierZ, (float)f[i].K, (float)f[i].Amplituda);
            b[i] = new Vector4((float)f[i].Omega, (float)f[i].Faza, (float)(f[i].Stromosc * f[i].Amplituda), 0);
        }
        matOcean.SetShaderParameter("fale_a", a);
        matOcean.SetShaderParameter("fale_b", b);
        matOcean.SetShaderParameter("liczba_fal", Math.Min(16, f.Length));
        stanMorzaUst = Ocean.Stan;
    }

    /// <summary>Maska kadłuba dla oceanu: półszerokość wnętrza z geometrii (siatka s × h) jako tekstura.</summary>
    public void UstawMaskeKadluba(Mariner.Sim.GeoPolszer g)
    {
        if (g.S.Length < 2 || g.H.Length < 2) return;
        int ns = g.S.Length, nh = g.H.Length;
        var img = Image.CreateEmpty(ns, nh, false, Image.Format.Rgf);
        for (int i = 0; i < ns; i++)
            for (int j = 0; j < nh; j++)
            {
                // G: maksimum z oczek obok (±1 w s, to samo i wyższe h) — od środka zakrywa wodę przy załamaniu dna
                double m = 0;
                for (int di = -1; di <= 1; di++)
                    for (int dj = 0; dj <= 1; dj++)
                    {
                        int a = Math.Clamp(i + di, 0, ns - 1), b = Math.Clamp(j + dj, 0, nh - 1);
                        m = Math.Max(m, g.W[a][b]);
                    }
                img.SetPixel(i, j, new Color((float)g.W[i][j], (float)m, 0));
            }
        matOcean.SetShaderParameter("kadlub_w", ImageTexture.CreateFromImage(img));
        matOcean.SetShaderParameter("kadlub_zakres", new Vector4((float)g.S[0], (float)g.S[^1], (float)g.H[0], (float)g.H[^1]));
        matOcean.SetShaderParameter("kadlub_rozm", new Vector2(g.S.Length, g.H.Length));
        matOcean.SetShaderParameter("kadlub_jest", true);
        foreach (var n in new[] { "kadlub_w", "kadlub_zakres", "kadlub_rozm", "kadlub_jest" }) matDeszczu.SetShaderParameter(n, matOcean.GetShaderParameter(n));
    }

    /// <summary>Co klatkę: odwrotność transformacji modelu samolotu (świat → model), żeby ocean wyciął wnętrze kadłuba.</summary>
    public void UstawKadlub(Transform3D odwr, bool odSrodka)
    {
        matOcean.SetShaderParameter("kadlub_odwr", new Projection(odwr));
        matOcean.SetShaderParameter("kadlub_od_srodka", odSrodka);
        matDeszczu.SetShaderParameter("kadlub_odwr", new Projection(odwr));
    }

    /// <summary>Co klatkę: ocean i chmury podążają za kamerą, czas fal = czas symulacji hosta.</summary>
    public void Aktualizuj(Vector3 kameraLok, W3 poczatek, double czas)
    {
        if (stanMorzaUst != Ocean.Stan) UstawFale();
        ocean.Position = new Vector3(kameraLok.X, 0, kameraLok.Z);
        var prz = new Vector2((float)poczatek.X, (float)poczatek.Z);
        poczatekY = poczatek.Y; przesKurtyn = prz;
        // czas fal modulo okres wspólny nie jest potrzebny: float ma dość precyzji na kilka godzin lotu
        matOcean.SetShaderParameter("czas", (float)czas);
        matOcean.SetShaderParameter("przesuniecie", prz);
        chmury.Position = new Vector3(kameraLok.X, (float)(Pogoda.Podstawa - poczatek.Y), kameraLok.Z);
        chmuryGora.Position = new Vector3(kameraLok.X, (float)(WysWierzchow - poczatek.Y), kameraLok.Z);
        foreach (var m in new[] { matChmury, matChmuryGora })
        {
            m.SetShaderParameter("przesuniecie", prz);
            m.SetShaderParameter("czas", (float)czas);
        }
    }

    /// <summary>Ustawienia grafiki: gęstość siatki oceanu (0…2), chmury, zasięg widoczności w metrach.</summary>
    public void UstawJakosc(int ocean, bool chmuryWl, float zasiegM)
    {
        ocean = Math.Clamp(ocean, 0, 2);
        if (ocean != jakoscOceanu) { jakoscOceanu = ocean; this.ocean.Mesh = SiatkaOceanu(ocean); }
        chmury.Visible = chmuryGora.Visible = chmuryWl;
        DeszczWidoczny(chmuryWl);
        foreach (var m in new[] { matChmury, matChmuryGora }) m.SetShaderParameter("zasieg", Math.Min(38000f, zasiegM * 0.9f));
    }

    /// <summary>Siatka pierścieniowa: gęsto przy kamerze (pierwszy pierścień 2 m), rzadko na horyzoncie (do 60 km).
    /// Jakość 2 = 256 × 150 (ok. 38 tys. wierzchołków), 1 = 192 × ok. 115, 0 = 128 × ok. 85 (rzadsze pierścienie).</summary>
    static ArrayMesh SiatkaOceanu(int jakosc = 2)
    {
        int seg = jakosc switch { 0 => 128, 1 => 192, _ => 256 };
        double q = jakosc switch { 0 => 1.09, 1 => 1.065, _ => 1.045 };
        int pier = jakosc >= 2 ? 150 : (int)Math.Ceiling(Math.Log(1 + 33000 * (q - 1) / 2) / Math.Log(q));
        var r = new float[pier + 2];
        r[0] = 0;
        for (int i = 1; i <= pier; i++) r[i] = (float)(2.0 * (Math.Pow(q, i) - 1) / (q - 1));
        r[pier + 1] = 60000f;
        int nr = r.Length;
        var v = new Vector3[1 + (nr - 1) * seg];
        v[0] = Vector3.Zero;
        for (int i = 1; i < nr; i++)
            for (int j = 0; j < seg; j++)
            {
                double a = 2 * Math.PI * j / seg;
                v[1 + (i - 1) * seg + j] = new Vector3((float)(Math.Cos(a) * r[i]), 0, (float)(Math.Sin(a) * r[i]));
            }
        var idx = new System.Collections.Generic.List<int>(seg * 6 * nr);
        for (int j = 0; j < seg; j++) { idx.Add(0); idx.Add(1 + j); idx.Add(1 + (j + 1) % seg); }
        for (int i = 1; i < nr - 1; i++)
            for (int j = 0; j < seg; j++)
            {
                int a0 = 1 + (i - 1) * seg + j, a1 = 1 + (i - 1) * seg + (j + 1) % seg;
                int b0 = a0 + seg, b1 = a1 + seg;
                idx.Add(a0); idx.Add(b0); idx.Add(a1);
                idx.Add(a1); idx.Add(b0); idx.Add(b1);
            }
        var n = new Vector3[v.Length];
        Array.Fill(n, Vector3.Up);
        var arr = new Godot.Collections.Array();
        arr.Resize((int)Mesh.ArrayType.Max);
        arr[(int)Mesh.ArrayType.Vertex] = v;
        arr[(int)Mesh.ArrayType.Normal] = n;
        arr[(int)Mesh.ArrayType.Index] = idx.ToArray();
        var m = new ArrayMesh();
        m.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arr);
        m.CustomAabb = new Aabb(new Vector3(-60000, -10, -60000), new Vector3(120000, 20, 120000));
        return m;
    }
}
