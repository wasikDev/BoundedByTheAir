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
    ShaderMaterial matOcean = null!, matChmury = null!, matNieba = null!;
    double stanMorzaUst = -1;
    OceanFft? fft;
    // kilwater: punkty śladu kadłuba (świat), od najnowszego
    readonly System.Collections.Generic.List<(double x, double z, double t, float v)> slad = new();
    double sladPoprzT = -1;
    readonly SladWody.Cialo[] ciala = new SladWody.Cialo[3];
    SladWody? sladWody;
    public OdbicieSamolotu? Odbicie;
    int jakoscOceanu = 2;
    bool fftWl = true;   // ustawienia: drobne fale FFT (wył. = szum w shaderze, bez obliczeń na GPU)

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
            // AgX: jasne niebo nie przepala się na biało, a kabina w cieniu zostaje czytelna (ekspozycję ustawia SwiatPogoda)
            TonemapMode = Godot.Environment.ToneMapper.Agx,
            TonemapExposure = 1.0f,
            FogEnabled = true,
            FogLightColor = new Color(0.62f, 0.74f, 0.87f),
            FogDensity = 0.000045f,
            FogAerialPerspective = 0.75f,
            FogSunScatter = 0.12f,
            FogSkyAffect = 0.0f,
            GlowEnabled = true,
            GlowIntensity = 0.35f,
            GlowBloom = 0.02f,
            // SSAO (włączane w Ustawienia.cs przy cieniach średnich/wysokich): miękkie cienie kontaktowe w kabinie, gdzie lampy
            // nie rzucają cieni; promień na skalę wnętrza (0,6 m), lekko przyciemnia też światło bezpośrednie (lampy, słońce)
            SsaoEnabled = false,
            SsaoRadius = 0.6f,
            SsaoIntensity = 1.6f,
            SsaoPower = 1.5f,
            SsaoDetail = 0.6f,
            SsaoLightAffect = 0.25f,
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
        // szum skalarny do piany i plam (z mapy normalnych .z ≈ 1 wszędzie — piana wychodziła jednolita)
        var szumS = new NoiseTexture2D
        {
            Width = 512, Height = 512, Seamless = true, GenerateMipmaps = true, Normalize = true,
            Noise = new FastNoiseLite { NoiseType = FastNoiseLite.NoiseTypeEnum.Perlin, Frequency = 0.03f, FractalOctaves = 4, Seed = 44 },
        };
        matOcean.SetShaderParameter("szum_s", szumS);
        ocean = new MeshInstance3D { Mesh = SiatkaOceanu(jakoscOceanu), MaterialOverride = matOcean, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        ocean.ExtraCullMargin = 50;
        AddChild(ocean);
        fft = new OceanFft();
        if (fft.Dziala)
        {
            matOcean.SetShaderParameter("fft_prz0", fft.Przesuniecie[0]);
            matOcean.SetShaderParameter("fft_nach0", fft.Nachylenie[0]);
            matOcean.SetShaderParameter("fft_nach1", fft.Nachylenie[1]);
            matOcean.SetShaderParameter("fft_kafel", new Vector2((float)OceanWidmo.Kafel[0], (float)OceanWidmo.Kafel[1]));
        }
        matOcean.SetShaderParameter("fft_jest", fft.Dziala);
        UstawFale();
        sladWody = new SladWody();
        matOcean.SetShaderParameter("slad_mapa_jest", false);
        Odbicie = new OdbicieSamolotu { Name = "OdbicieSamolotu", MatOceanu = matOcean };
        AddChild(Odbicie);

        // --- chmury objętościowe (shadery/chmury.gdshader): jeden prostokąt na cały ekran, promień przez warstwę chmur ---
        var szum3 = new NoiseTexture3D
        {
            Width = 64, Height = 64, Depth = 64, Seamless = true, Normalize = true,
            Noise = new FastNoiseLite { NoiseType = FastNoiseLite.NoiseTypeEnum.Perlin, Frequency = 0.0625f, FractalType = FastNoiseLite.FractalTypeEnum.Fbm, FractalOctaves = 3 },
        };
        matChmury = new ShaderMaterial { Shader = GD.Load<Shader>("res://shadery/chmury.gdshader"), RenderPriority = -100 };   // przed szybami i deszczem
        matChmury.SetShaderParameter("szum3", szum3);
        var quad = new QuadMesh { Size = new Vector2(1, 1) };
        quad.CustomAabb = new Aabb(new Vector3(-1e5f, -1e5f, -1e5f), new Vector3(2e5f, 2e5f, 2e5f));
        chmury = new MeshInstance3D { Mesh = quad, MaterialOverride = matChmury, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        AddChild(chmury);
        ZbudujPogode();
    }

    /// <summary>Z kabiny chmury rysują się dopiero za własnym samolotem (30 m: ogon, końce skrzydeł, dziób z każdego stanowiska),
    /// żeby w locie przez chmurę nie wypełniały kadłuba; z zewnątrz od samej kamery. Tak samo gęsta mgła (SwiatPogoda.cs).</summary>
    public void UstawWidokZKabiny(bool kabina)
    {
        widokZKabiny = kabina;
        matChmury.SetShaderParameter("odstep", kabina ? 30f : 0.1f);
    }
    bool widokZKabiny;

    public void BezOceanu() => ocean.Visible = false;

    /// <summary>Mapa atoli dla oceanu (Gra/Wyspy.cs): poziom 0 = dokładna, 1 = zgrubna; okno = (x0, z0, rozmiar) w świecie.</summary>
    public void UstawMapeAtoli(int poziom, Texture2D tex, Vector3 okno)
    {
        matOcean.SetShaderParameter($"atol_mapa{poziom}", tex);
        matOcean.SetShaderParameter($"atol_okno{poziom}", okno);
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
        var tl = new Vector2[16];
        for (int i = 0; i < f.Length && i < 16; i++)
            tl[i] = new Vector2((float)Atole.Tlumienie(RodzajTerenu.Laguna, f[i].Dlugosc), (float)Atole.Tlumienie(RodzajTerenu.Rafa, f[i].Dlugosc));
        matOcean.SetShaderParameter("fale_tl", tl);
        stanMorzaUst = Ocean.Stan;
        if (wiatrOceanu >= 0) UstawMss();   // kalibracja nachyleń FFT zależy od fal fizyki
    }

    double wiatrOceanu = -1, kierOceanu = -1;

    OceanWidmo.Stat[] statOceanu = Array.Empty<OceanWidmo.Stat>();
    System.Threading.Tasks.Task<(float[][] h0, OceanWidmo.Stat[] st)>? widmoLiczy;
    double wiatrLiczony, kierLiczony;

    void UstawMss() => matOcean.SetShaderParameter("mss", new Vector4((float)statOceanu[0].Mss, (float)statOceanu[1].Mss, (float)OceanWidmo.MssFizyki(), (float)OceanWidmo.Reszta(Math.Max(wiatrOceanu, 4))));

    /// <summary>Widmo krótkich fal i piana od wiatru z pogody. Przy zmianie pogody w locie wiatr rośnie minutami, więc nowe widmo liczy się
    /// co 0,4 kt albo 2° i w tle, żeby gra nie przycinała.</summary>
    void UstawWiatrOceanu()
    {
        if (widmoLiczy == null)
        {
            if (Math.Abs(Pogoda.WiatrKt - wiatrOceanu) < 0.4 && Math.Abs(Pogoda.WiatrZ - kierOceanu) < 2) return;
            double w = wiatrLiczony = Pogoda.WiatrKt, z = kierLiczony = Pogoda.WiatrZ;
            widmoLiczy = System.Threading.Tasks.Task.Run(() => { var h = OceanWidmo.Zbuduj(Math.Max(w, 4), z, 1944, out var s); return (h, s); });
        }
        if (wiatrOceanu >= 0 && !widmoLiczy.IsCompleted) return;   // pierwszy raz (start gry) czekamy na wynik
        var (h0, st) = widmoLiczy.Result; widmoLiczy = null;
        wiatrOceanu = wiatrLiczony; kierOceanu = kierLiczony; statOceanu = st;
        double kt = Math.Max(wiatrOceanu, 4);
        if (fft != null && fft.Dziala) fft.UstawWiatr(h0, st);
        UstawMss();
        matOcean.SetShaderParameter("grzywy", (float)OceanWidmo.Grzywy(kt));
        matOcean.SetShaderParameter("smugi", (float)Math.Clamp((kt - 20) / 10, 0, 1));
        double a = (kierOceanu + 180) * Jedn.Deg;
        matOcean.SetShaderParameter("wiatr_kier", new Vector2((float)Math.Sin(a), (float)-Math.Cos(a)));
    }

    /// <summary>Zrzuty (--kilwater=v): ślad udający prosty rozbieg z prędkością v [m/s] za kadłubem (tylko obraz).</summary>
    public double DemoKilwaterV = 0;

    /// <summary>Co klatkę: kadłub i pływaki w wodzie → mapa śladu (SladWody.cs). Zwraca false, gdy karta jej nie liczy (OpenGL).</summary>
    public bool UstawSlad(Func<double, SladWody.Cialo[], int> wWodzie, W3 poz, W3 v, W3 przod, double czas)
    {
        if (sladWody is not { Dziala: true } s) return false;
        if (DemoKilwaterV > 0)
        {   // zrzuty: raz przeliczony rozbieg w miejsce, gdzie stoi samolot, potem ślad zamrożony
            if (!demoGotowe)
            {
                demoGotowe = true;
                GD.Print($"KILWATER pokaz: samolot {poz.X:F0},{poz.Z:F0}, kurs {Math.Atan2(przod.X, -przod.Z) / Jedn.Deg:F0}, ciał {wWodzie(DemoKilwaterV, ciala)}");
                int k = wWodzie(DemoKilwaterV, ciala);
                for (double t = -24; t <= 0.01; t += 0.2)
                {
                    var c = new SladWody.Cialo[k]; var d = przod * (DemoKilwaterV * t);
                    for (int i = 0; i < k; i++) { c[i] = ciala[i]; c[i].Przod += d; c[i].Tyl += d; }
                    s.Licz(c, poz + d, przod * DemoKilwaterV, t);
                }
            }
        }
        else s.Licz(ciala.AsSpan(0, wWodzie(Math.Sqrt(v.X * v.X + v.Z * v.Z), ciala)), poz, v, czas);
        matOcean.SetShaderParameter("slad_mapa_jest", s.Widoczny);
        if (!s.Widoczny) return true;
        matOcean.SetShaderParameter("slad_mapa", s.Mapa);
        matOcean.SetShaderParameter("slad_okno", new Vector3(s.Srodek.X, s.Srodek.Y, SladWody.Bok));
        return true;
    }
    bool demoGotowe;

    /// <summary>Prędkość kadłuba w wodzie [m/s]: pas piany na opływie przy burtach.</summary>
    public void UstawOplyw(double v, bool naWodzie) => matOcean.SetShaderParameter("kadlub_v", naWodzie ? (float)(DemoKilwaterV > 0 ? DemoKilwaterV : v) : 0f);

    /// <summary>Bez mapy śladu (OpenGL): punkt kadłuba przy wodzie (świat), prędkość [m/s], czy kadłub w wodzie — ślad kilwateru i piana opływu.</summary>
    public void UstawKilwater(W3 punkt, double v, bool naWodzie, double czas, W3 wstecz = default)
    {
        if (DemoKilwaterV > 0)
        {
            v = DemoKilwaterV; naWodzie = true;
            slad.Clear();
            for (int i = 31; i >= 1; i--) slad.Add((0, 0, 0, 0));
            for (int i = 1; i < 32; i++) slad[i - 1] = (punkt.X + wstecz.X * v * i * 1.2, punkt.Z + wstecz.Z * v * i * 1.2, czas - i * 1.2, (float)v);
            slad.Insert(0, (punkt.X, punkt.Z, czas, (float)v));
            while (slad.Count > 32) slad.RemoveAt(slad.Count - 1);
            sladPoprzT = czas + 1e9;
        }
        if (DemoKilwaterV <= 0 && czas < sladPoprzT) slad.Clear();   // nowa sesja / cofnięty czas
        bool dodaj = DemoKilwaterV <= 0 && ( slad.Count == 0 || czas - sladPoprzT >= 1.0
            || (naWodzie && Math.Abs(punkt.X - slad[0].x) + Math.Abs(punkt.Z - slad[0].z) > Math.Max(6, v * 1.0)));
        if (dodaj)
        {
            slad.Insert(0, (punkt.X, punkt.Z, czas, naWodzie && v > 0.8 ? (float)v : 0f));
            sladPoprzT = czas;
            while (slad.Count > 32) slad.RemoveAt(slad.Count - 1);
        }
        // pierwszy punkt zawsze przy kadłubie (ślad zaczyna się od łodzi, nie od ostatniej próbki)
        var tab = new Vector4[32];
        int n = slad.Count;
        double minX = punkt.X, maxX = punkt.X, minZ = punkt.Z, maxZ = punkt.Z;
        for (int i = 0; i < n; i++)
        {
            var s = slad[i];
            double x = i == 0 ? punkt.X : s.x, z = i == 0 ? punkt.Z : s.z;
            float vv = i == 0 ? (naWodzie && v > 0.8 ? (float)v : 0f) : s.v;
            tab[i] = new Vector4((float)x, (float)z, (float)(czas - (i == 0 ? czas : s.t)), vv);
            minX = Math.Min(minX, x); maxX = Math.Max(maxX, x); minZ = Math.Min(minZ, z); maxZ = Math.Max(maxZ, z);
        }
        matOcean.SetShaderParameter("slad", tab);
        matOcean.SetShaderParameter("slad_n", n);
        double r = 0.5 * Math.Sqrt((maxX - minX) * (maxX - minX) + (maxZ - minZ) * (maxZ - minZ)) + 80;
        matOcean.SetShaderParameter("slad_obszar", new Vector3((float)((minX + maxX) / 2), (float)((minZ + maxZ) / 2), (float)r));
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

    readonly System.Collections.Generic.List<(double x, double z, double t, float r)> pianaWyb = new();
    const int MaxPianWyb = 8; const double PianaWybTrwa = 90;
    double czasOceanu;

    /// <summary>Plama spienionej wody po wybuchu albo wpadnięciu ładunku: promień końcowy r [m], blednie przez 90 s.</summary>
    public void DodajPianeWybuchu(W3 gdzie, float r)
    {
        if (pianaWyb.Count >= MaxPianWyb) pianaWyb.RemoveAt(0);
        pianaWyb.Add((gdzie.X, gdzie.Z, czasOceanu, r));
    }

    void PianaWybuchow(double czas)
    {
        czasOceanu = czas;
        if (pianaWyb.Count == 0) return;
        pianaWyb.RemoveAll(w => czas < w.t - 1 || czas - w.t > PianaWybTrwa);
        var tab = new Vector4[MaxPianWyb];
        for (int i = 0; i < pianaWyb.Count; i++) { var w = pianaWyb[i]; tab[i] = new Vector4((float)w.x, (float)w.z, w.r, (float)Math.Max(0, czas - w.t)); }
        matOcean.SetShaderParameter("wybuchy", tab);
        matOcean.SetShaderParameter("wybuchy_n", pianaWyb.Count);
    }

    /// <summary>Co klatkę: ocean i chmury podążają za kamerą, czas fal = czas symulacji hosta.</summary>
    public void Aktualizuj(Vector3 kameraLok, W3 poczatek, double czas)
    {
        if (stanMorzaUst != Ocean.Stan) UstawFale();
        UstawWiatrOceanu();
        if (fftWl) fft?.Licz(czas);
        ocean.Position = new Vector3(kameraLok.X, 0, kameraLok.Z);
        var prz = new Vector2((float)poczatek.X, (float)poczatek.Z);
        poczatekY = poczatek.Y; przesKurtyn = prz;
        // czas fal modulo okres wspólny nie jest potrzebny: float ma dość precyzji na kilka godzin lotu
        matOcean.SetShaderParameter("czas", (float)czas);
        PianaWybuchow(czas);
        matOcean.SetShaderParameter("przesuniecie", prz);
        chmury.Position = kameraLok;   // przy kamerze: kolejność przezroczystych i tak ustala RenderPriority
        matChmury.SetShaderParameter("przesuniecie", prz);
        matChmury.SetShaderParameter("czas", (float)czas);
        // obraz: wieże cumulusów do pełnej grubości z pogody (min. 1,4 km nad podstawą, żeby nie wyglądały jak płaskie placki);
        // fizyka i „w chmurze” zostają przy WysWierzchow
        UstawFront(poczatek.Y);
    }

    /// <summary>Ustawienia grafiki: gęstość siatki oceanu (0…2), chmury, zasięg widoczności w metrach.</summary>
    /// <summary>Ustawienia grafiki: siatka oceanu 0…2, chmury 0 (wył.) … 4, drobne fale FFT, zasięg widoczności.</summary>
    public void UstawJakosc(int ocean, int jakoscChmur, bool oceanFft, float zasiegM)
    {
        ocean = Math.Clamp(ocean, 0, 2);
        if (ocean != jakoscOceanu) { jakoscOceanu = ocean; this.ocean.Mesh = SiatkaOceanu(ocean); }
        jakoscChmur = Math.Clamp(jakoscChmur, 0, 4);
        bool chmuryWl = jakoscChmur > 0;
        chmury.Visible = chmuryWl;
        DeszczWidoczny(chmuryWl);
        matChmury.SetShaderParameter("zasieg", Math.Min(40000f, zasiegM * 0.9f));
        // kroki promienia w chmurach: 24/32/44/64 (niskie … bardzo wysokie; 44 = wygląd sprzed ustawień chmur)
        if (chmuryWl) matChmury.SetShaderParameter("kroki", Mariner.Ustawienia.UstawieniaDane.KrokiChmur[jakoscChmur]);
        fftWl = oceanFft;
        Odbicie!.Jakosc = ocean;
        matOcean.SetShaderParameter("fft_jest", fftWl && fft != null && fft.Dziala);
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
