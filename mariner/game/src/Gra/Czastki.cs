// Wspólny wygląd cząstek (2026-12-14, po uwadze „tragicznie wyglądają”): zamiast pełnych kwadratów miękkie kłęby z szumem
// (tekstura liczona raz w kodzie), losowy obrót, wtapianie w wodę i kadłub (proximity fade), rozszerzanie się z czasem.
using Godot;

namespace Mariner.Gra;

public static class Czastki
{
    static ImageTexture? klab, iskra, blaszka, jezyk;
    static Shader? jezykShader, jezykShaderDodaj;

    /// <summary>Miękki kłąb (dym, para, mgiełka, płomień): okrągły spadek krycia i postrzępiony brzeg z szumu.</summary>
    public static ImageTexture Klab()
    {
        if (klab != null) return klab;
        const int n = 128;
        var img = Image.CreateEmpty(n, n, false, Image.Format.Rgba8);
        var sz = new FastNoiseLite { NoiseType = FastNoiseLite.NoiseTypeEnum.Simplex, Frequency = 0.07f, FractalOctaves = 3, Seed = 7 };
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n * 2 - 1, dy = (y + 0.5f) / n * 2 - 1;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float s = sz.GetNoise2D(x, y) * 0.5f + 0.5f;                     // 0..1
                float brzeg = 1 - Mathf.SmoothStep(0.2f + 0.2f * s, 1.0f, r);   // lekko postrzępiony obrys
                float a = Mathf.Clamp(brzeg * (0.75f + 0.35f * s), 0, 1);
                float jas = 0.8f + 0.2f * s;                                       // lekka faktura w kłębie
                img.SetPixel(x, y, new Color(jas, jas, jas, a * a));
            }
        img.GenerateMipmaps();
        return klab = ImageTexture.CreateFromImage(img);
    }

    /// <summary>Świecący punkt (iskra, błysk): gaussowski, bez brzegu.</summary>
    public static ImageTexture Iskra()
    {
        if (iskra != null) return iskra;
        const int n = 64;
        var img = Image.CreateEmpty(n, n, false, Image.Format.Rgba8);
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n * 2 - 1, dy = (y + 0.5f) / n * 2 - 1;
                float r2 = dx * dx + dy * dy;
                float a = Mathf.Exp(-r2 * 9) + 0.25f * Mathf.Exp(-r2 * 2.5f);
                img.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp(a, 0, 1)));
            }
        img.GenerateMipmaps();
        return iskra = ImageTexture.CreateFromImage(img);
    }

    /// <summary>Strzęp blachy: nieregularny wielokąt (krycie z alfy), do odłamków poszycia.</summary>
    public static ImageTexture Blaszka()
    {
        if (blaszka != null) return blaszka;
        const int n = 32;
        var img = Image.CreateEmpty(n, n, false, Image.Format.Rgba8);
        var sz = new FastNoiseLite { Frequency = 0.15f, Seed = 3 };
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n * 2 - 1, dy = (y + 0.5f) / n * 2 - 1;
                float kat = Mathf.Atan2(dy, dx);
                float rMax = 0.55f + 0.4f * (sz.GetNoise1D(kat * 6) * 0.5f + 0.5f);
                bool w = Mathf.Sqrt(dx * dx + dy * dy) < rMax;
                img.SetPixel(x, y, new Color(1, 1, 1, w ? 1 : 0));
            }
        return blaszka = ImageTexture.CreateFromImage(img);
    }

    /// <summary>Język ognia: wydłużony (oś V = kierunek ruchu), szeroka jasna nasada u góry tekstury, zwężający się,
    /// postrzępiony koniec u dołu; pionowe smugi szumu = migotanie.</summary>
    public static ImageTexture Jezyk()
    {
        if (jezyk != null) return jezyk;
        const int w = 64, h = 192;
        var img = Image.CreateEmpty(w, h, false, Image.Format.Rgba8);
        var sz = new FastNoiseLite { NoiseType = FastNoiseLite.NoiseTypeEnum.Simplex, Frequency = 0.09f, FractalOctaves = 3, Seed = 21 };
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w * 2 - 1, v = (y + 0.5f) / h;              // v: 0 nasada → 1 koniec
                float n = sz.GetNoise2D(x * 2.5f, y * 0.5f) * 0.5f + 0.5f;
                float szer = Mathf.Lerp(0.85f, 0.12f, Mathf.Pow(v, 0.8f)) * (0.75f + 0.5f * n);
                float bok = 1 - Mathf.SmoothStep(szer * 0.45f, szer, Mathf.Abs(u));
                float wzdl = Mathf.SmoothStep(0f, 0.12f, v) * (1 - Mathf.SmoothStep(0.55f + 0.3f * n, 1f, v));
                float a = Mathf.Clamp(bok * wzdl * (0.7f + 0.5f * n), 0, 1);
                float jas = Mathf.Lerp(1f, 0.65f, v) * (0.85f + 0.15f * n) + 0.25f * (1 - Mathf.Abs(u) / Mathf.Max(szer, 0.05f)) * (1 - v);
                img.SetPixel(x, y, new Color(Mathf.Min(jas, 1), Mathf.Min(jas, 1), Mathf.Min(jas, 1), a));
            }
        img.GenerateMipmaps();
        return jezyk = ImageTexture.CreateFromImage(img);
    }

    /// <summary>Materiał języków ognia: billboard obracany tylko wokół osi Y cząstki (ParticleFlagAlignY = kierunek ruchu),
    /// więc płomień jest wydłużony wzdłuż strugi i zawsze zwrócony do kamery. Wbudowany billboard Y trzyma pion świata,
    /// stąd własny shader. dodaj = mieszanie dodawane (płomień wydechu: świeci w nocy, w dzień prawie niewidoczny).</summary>
    public static ShaderMaterial MatJezyk(bool dodaj = false)
    {
        Shader sh;
        if (dodaj) sh = jezykShaderDodaj ??= new Shader { Code = KodJezyka.Replace("shadows_disabled;", "shadows_disabled, blend_add;") };
        else sh = jezykShader ??= new Shader { Code = KodJezyka };
        var m = new ShaderMaterial { Shader = sh };
        m.SetShaderParameter("tex", Jezyk());
        return m;
    }

    const string KodJezyka = """
shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled;
uniform sampler2D tex : source_color, filter_linear_mipmap, repeat_disable;
void vertex() {
    vec3 y = MODEL_MATRIX[1].xyz;
    float sx = length(MODEL_MATRIX[0].xyz);
    vec3 o = MODEL_MATRIX[3].xyz;
    vec3 doKam = normalize(INV_VIEW_MATRIX[3].xyz - o);
    vec3 yn = normalize(y);
    vec3 x = cross(yn, doKam);
    x = length(x) < 1e-3 ? vec3(1.0, 0.0, 0.0) : normalize(x);
    vec3 w = o + x * VERTEX.x * sx - y * VERTEX.y;   // -Y: nasada (góra tekstury) z przodu, koniec z tyłu wzdłuż ruchu
    POSITION = PROJECTION_MATRIX * VIEW_MATRIX * vec4(w, 1.0);
}
void fragment() {
    vec4 t = texture(tex, UV);
    ALBEDO = COLOR.rgb * t.rgb;
    ALPHA = COLOR.a * t.a;
}
""";

    /// <summary>Materiał billboardu cząstek: kolor z rampy (vertex color), miękkie wtapianie w geometrię.</summary>
    public static StandardMaterial3D Mat(Color c, bool dodaj = false, bool punkt = false) => new()
    {
        AlbedoColor = c, AlbedoTexture = punkt ? Iskra() : Klab(),
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles, VertexColorUseAsAlbedo = true,
        BlendMode = dodaj ? BaseMaterial3D.BlendModeEnum.Add : BaseMaterial3D.BlendModeEnum.Mix,
        ProximityFadeEnabled = true, ProximityFadeDistance = punkt ? 0.1f : 1.2f,
        TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmaps, CullMode = BaseMaterial3D.CullModeEnum.Disabled,
    };

    static ImageTexture? szum;
    static Shader? dymShader;

    /// <summary>Szum bezszwowy (skala szarości) do kłębów dymu, płomieni i błysków.</summary>
    public static ImageTexture Szum()
    {
        if (szum != null) return szum;
        var sz = new FastNoiseLite { NoiseType = FastNoiseLite.NoiseTypeEnum.SimplexSmooth, Frequency = 0.012f, FractalOctaves = 4, Seed = 11 };
        var img = sz.GetSeamlessImage(256, 256);
        img.GenerateMipmaps();
        return szum = ImageTexture.CreateFromImage(img);
    }

    /// <summary>Dym i para (2026-12-22): kłąb oświetlony słońcem i niebem jak kula (jasna strona od słońca, w nocy ciemny),
    /// kształt z dużego, wolnego szumu innego dla każdej cząstki. Dawny Mat() był nieoświetlony i drobnoziarnisty: dym wyglądał
    /// jak korek, na tle wody beżowy, a w nocy świecił. zar &gt; 0: kula ognia świeci kolorem rampy.</summary>
    /// wtop, oczy: na jakiej drodze (m) kłąb wtapia się w ściany i znika przed okiem; we wnętrzu dużo mniej niż na zewnątrz.
    public static ShaderMaterial MatDym(float zar = 0, float wtop = 1.2f, float oczy = 1.5f)
    {
        var m = new ShaderMaterial { Shader = dymShader ??= new Shader { Code = KodDymu } };
        m.SetShaderParameter("szum", Szum());
        m.SetShaderParameter("zar", zar);
        m.SetShaderParameter("wtop", wtop); m.SetShaderParameter("oczy", oczy);
        return m;
    }

    const string KodDymu = """
shader_type spatial;
render_mode cull_disabled, depth_draw_never, shadows_disabled, specular_disabled, diffuse_lambert_wrap;
uniform sampler2D szum : filter_linear_mipmap, repeat_enable;
uniform sampler2D glebia : hint_depth_texture, filter_nearest, repeat_disable;
uniform float zar = 0.0;
uniform float wtop = 1.2;
uniform float oczy = 1.5;
varying vec2 cs;
varying float ziarno;
void vertex() {
    float k = INSTANCE_CUSTOM.x;
    cs = vec2(cos(k), sin(k));
    ziarno = INSTANCE_CUSTOM.z;
    float sk = length(MODEL_MATRIX[0].xyz);
    vec2 r = vec2(VERTEX.x * cs.x - VERTEX.y * cs.y, VERTEX.x * cs.y + VERTEX.y * cs.x) * sk;
    vec3 w = MODEL_MATRIX[3].xyz + INV_VIEW_MATRIX[0].xyz * r.x + INV_VIEW_MATRIX[1].xyz * r.y;
    MODELVIEW_MATRIX = VIEW_MATRIX;
    VERTEX = w;
    NORMAL = INV_VIEW_MATRIX[2].xyz;
}
void fragment() {
    vec2 p = vec2(UV.x * 2.0 - 1.0, 1.0 - UV.y * 2.0);
    float r2 = dot(p, p);
    vec2 pr = vec2(p.x * cs.x - p.y * cs.y, p.x * cs.y + p.y * cs.x);      // z powrotem do osi ekranu (kłąb jest obrócony)
    float n = texture(szum, UV * 0.6 + ziarno * vec2(3.17, 5.71)).r;
    float d = 1.0 - smoothstep(0.25, 1.05, sqrt(r2) + (0.5 - n) * 0.5);
    d *= 1.0 - smoothstep(0.7, 1.0, r2);                                     // nigdy nie dochodzi do brzegu kwadratu
    NORMAL = normalize(vec3(pr + (n - 0.5) * 0.6, 0.35 + sqrt(max(0.0, 1.0 - r2))));
    float z = texture(glebia, SCREEN_UV).r;
    vec4 v = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, z, 1.0);
    float blisko = clamp((VERTEX.z - v.z / v.w) / wtop, 0.0, 1.0);
    ALBEDO = COLOR.rgb * (0.8 + 0.4 * n);
    EMISSION = COLOR.rgb * zar * (0.4 + 1.2 * n);
    ROUGHNESS = 1.0;
    ALPHA = clamp(d * COLOR.a * blisko * smoothstep(0.1, oczy, -VERTEX.z), 0.0, 1.0);
}
""";

    /// <summary>Krzywa rozmiaru w czasie życia: od a do 1 (kłąb rośnie, gdy się rozwiewa).</summary>
    public static Curve Rosnie(float a = 0.25f)
    {
        var c = new Curve();
        c.AddPoint(new Vector2(0, a)); c.AddPoint(new Vector2(0.3f, 0.45f + 0.4f * a)); c.AddPoint(new Vector2(1, 1));
        return c;
    }

    /// <summary>Płomień: szybko pęcznieje, potem się kurczy.</summary>
    public static Curve Plomien()
    {
        var c = new Curve();
        c.AddPoint(new Vector2(0, 0.4f)); c.AddPoint(new Vector2(0.25f, 1)); c.AddPoint(new Vector2(1, 0.3f));
        return c;
    }

    public static Gradient Grad(params (float T, Color C)[] p)
    {
        var g = new Gradient();
        g.Offsets = System.Array.ConvertAll(p, x => x.T);
        g.Colors = System.Array.ConvertAll(p, x => x.C);
        return g;
    }

    /// <summary>Losowy obrót i powolne kręcenie (billboard Particles bierze kąt z cząstki).</summary>
    public static void Obrot(CpuParticles3D p, float kreci = 30)
    {
        p.AnimOffsetMin = 0; p.AnimOffsetMax = 1;   // ziarno kształtu cząstki (INSTANCE_CUSTOM.z) dla MatDym
        p.AngleMin = -180; p.AngleMax = 180;
        p.AngularVelocityMin = -kreci; p.AngularVelocityMax = kreci;
    }

    /// <summary>Węzeł nieruchomy względem świata (Gra przesuwa go o −początek układu). Cząstki „w powietrzu” żyją w jego
    /// układzie (LocalCoords = true), więc przesunięcie pływającego początku przesuwa je razem ze światem. Wcześniej
    /// cząstki w układzie globalnym Godota zostawały w starym miejscu i po przesunięciu początku (co 1,5 km lotu)
    /// pojawiały się „losowo w powietrzu” do 1,5 km od samolotu.</summary>
    public static Node3D? Kotwica;
    /// <summary>Węzeł płynący z powietrzem (dziecko kotwicy, Gra przesuwa go o wiatr·dt): dym i mgiełki zostawione w powietrzu
    /// znosi ten sam wiatr, który znosi samolot, więc smuga biegnie prosto za ogonem, a nie wzdłuż śladu na wodzie.</summary>
    public static Node3D? Powietrze;

    /// <summary>Jednorazowy wyrzut w powietrzu (świat) w miejscu global: dziecko kotwicy.</summary>
    public static void WKotwicy(CpuParticles3D p, Vector3 global)
    {
        p.LocalCoords = true;
        if (Kotwica == null) { p.Position = global; return; }
        Kotwica.AddChild(p);
        p.Position = Kotwica.ToLocal(global);
    }
}

/// <summary>Smuga w powietrzu ze źródła na samolocie: emiter stoi w kotwicy świata, punkty emisji co klatkę rozkładane
/// na odcinku drogi źródła od poprzedniej klatki (bez „koralików”) i w polu wokół punktu źródła.</summary>
public sealed class Slad
{
    public readonly CpuParticles3D P;
    readonly Vector3[] pkt = new Vector3[12];
    Vector3 poprz; bool maPoprz;
    readonly System.Random los = new(11);
    readonly Node3D k;

    /// <summary>zWiatrem: smuga płynie z powietrzem (dym za samolotem); inaczej stoi w miejscu świata (źródła na wodzie, które
    /// wiatr mają już w swojej prędkości i grawitacji cząstek).</summary>
    public Slad(CpuParticles3D p, bool zWiatrem = false)
    {
        P = p;
        p.LocalCoords = true;
        p.Position = Vector3.Zero;
        p.EmissionShape = CpuParticles3D.EmissionShapeEnum.Points;
        p.EmissionPoints = new Vector3[1];
        k = (zWiatrem ? Czastki.Powietrze : Czastki.Kotwica) ?? throw new System.InvalidOperationException("brak kotwicy cząstek");
        k.AddChild(p);
    }

    float R() => (float)(los.NextDouble() * 2 - 1);

    /// <summary>zrodlo: węzeł, w którego układzie podano punkt lok, pole pudlo (pół-wymiary) i kierunek wyrzutu kierLok.</summary>
    public void Krok(Node3D zrodlo, Vector3 lok, Vector3 pudlo, Vector3 kierLok)
    {
        var b = k.GlobalBasis.Inverse() * zrodlo.GlobalBasis;
        var a = k.ToLocal(zrodlo.ToGlobal(lok));
        if (!maPoprz || (a - poprz).Length() > 60) poprz = a;
        for (int i = 0; i < pkt.Length; i++)
            pkt[i] = poprz.Lerp(a, (i + (float)los.NextDouble()) / pkt.Length) + b * new Vector3(R() * pudlo.X, R() * pudlo.Y, R() * pudlo.Z);
        P.EmissionPoints = pkt;
        P.Direction = (b * kierLok).Normalized();
        poprz = a; maPoprz = true;
    }

    public void Przerwij() => maPoprz = false;
}
