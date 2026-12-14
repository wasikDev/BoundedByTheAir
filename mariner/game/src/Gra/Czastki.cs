// Wspólny wygląd cząstek (2026-12-14, po uwadze „tragicznie wyglądają”): zamiast pełnych kwadratów miękkie kłęby z szumem
// (tekstura liczona raz w kodzie), losowy obrót, wtapianie w wodę i kadłub (proximity fade), rozszerzanie się z czasem.
using Godot;

namespace Mariner.Gra;

public static class Czastki
{
    static ImageTexture? klab, iskra, blaszka;

    /// <summary>Miękki kłąb (dym, para, mgiełka, płomień): okrągły spadek krycia i postrzępiony brzeg z szumu.</summary>
    public static ImageTexture Klab()
    {
        if (klab != null) return klab;
        const int n = 128;
        var img = Image.CreateEmpty(n, n, false, Image.Format.Rgba8);
        var sz = new FastNoiseLite { NoiseType = FastNoiseLite.NoiseTypeEnum.Simplex, Frequency = 0.045f, FractalOctaves = 4, Seed = 7 };
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n * 2 - 1, dy = (y + 0.5f) / n * 2 - 1;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float s = sz.GetNoise2D(x, y) * 0.5f + 0.5f;                     // 0..1
                float brzeg = 1 - Mathf.SmoothStep(0.25f + 0.35f * s, 1.0f, r);  // postrzępiony obrys
                float a = Mathf.Clamp(brzeg * (0.55f + 0.6f * s), 0, 1);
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
        p.AngleMin = -180; p.AngleMax = 180;
        p.AngularVelocityMin = -kreci; p.AngularVelocityMax = kreci;
    }
}
