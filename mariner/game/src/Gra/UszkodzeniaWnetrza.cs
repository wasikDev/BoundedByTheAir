// Uszkodzone instalacje widoczne na ścianach kadłuba (2026-12-26, user: „przepalenia, przerwania … wizualnie popraw”). Do tego dnia przerwany
// kabel, linka i przewód paliwa były tylko tekstem i dźwiękiem. Każda uszkodzona instalacja (Tel.Inst0) dostaje na ścianie,
// w najbliższym dostępnym miejscu trasy (Instalacja.Odcinek), odcinek w obejmach: porwane żyły z iskrami i dymem, zerwaną linkę stalową
// z rozczapierzonymi drutami, dziurawy przewód z tryskającym paliwem. Po naprawie zostaje taśma, zaciski albo łata.
// Ten sam odcinek jest polem naprawy krok po kroku (NaprawaReczna, GraNaprawa.cs): x w prawo, y w górę, z od ściany.
// Zgadnięte: wygląd obejm, napinacza i łaty, grubości (żyły powiększone ok. 1,5×, żeby dało się je złapać), natężenie iskier i wycieku.
using System;
using System.Collections.Generic;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class UszkodzeniaWnetrza : Node3D
{
    readonly OdcinekWizual?[] odcinki;
    readonly Instalacja[] instalacje;
    public UszkodzeniaWnetrza(Instalacja[] i) { instalacje = i; odcinki = new OdcinekWizual?[i.Length]; Name = "UszkodzeniaWnetrza"; }
    public UszkodzeniaWnetrza() : this(Array.Empty<Instalacja>()) { }

    public OdcinekWizual? Odcinek(int nr) => nr >= 0 && nr < odcinki.Length ? odcinki[nr] : null;

    /// <summary>Co klatkę, u każdego: stan instalacji z telemetrii (host ma go wprost). kamera i dol w układzie modelu.</summary>
    public void Krok(float dt, Vector3 kamera, Vector3 dol, bool prad, Func<int, bool> paliwoPlynie, int otwarta, NaprawaReczna? naprawa)
    {
        for (int i = 0; i < instalacje.Length; i++)
        {
            var ins = instalacje[i]; var o = odcinki[i];
            bool zla = ins.Stan != StanInstalacji.Sprawna;
            if (o == null && !zla) continue;
            if (zla && ins.Odcinek() is var (p, n) && (o == null || (o.Punkt - p).Dl > 0.01))
            {
                o?.QueueFree();
                odcinki[i] = o = new OdcinekWizual(ins, p, n, i);
                AddChild(o);
            }
            if (o == null) continue;
            if (ins.Zycie > 0.99) { o.QueueFree(); odcinki[i] = null; continue; }   // F8, nowy lot: jak nowe
            o.Krok(dt, kamera, dol, prad, ins.Rodzaj == CoNaprawiam.Rura && paliwoPlynie(i), i == otwarta ? naprawa : null);
        }
    }
}

public partial class OdcinekWizual : Node3D
{
    public readonly W3 Punkt;
    readonly Instalacja ins; readonly NaprawaReczna zwykla; readonly int nr;
    readonly MeshInstance3D siatka = new() { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
    readonly Dictionary<StandardMaterial3D, SurfaceTool> st = new();
    readonly List<Label3D> numery = new();
    readonly StandardMaterial3D brudna = Mat(new Color(0.2f, 0.19f, 0.17f), 0.3f, 0.6f);
    readonly Smugi iskry = new(new Color(1.0f, 0.86f, 0.55f), new Color(1.0f, 0.30f, 0.05f, 0.6f), 0.0011f, 0.030f, 1.2f, true);
    readonly Smugi krople = new(new Color(0.78f, 0.86f, 0.74f, 0.50f), new Color(0.78f, 0.86f, 0.74f, 0.25f), 0.0009f, 0.018f, 0.6f, false);
    readonly OmniLight3D blysk = new() { LightColor = new Color(0.75f, 0.85f, 1f), OmniRange = 2.2f, LightEnergy = 0, ShadowEnabled = false, Position = new Vector3(0, 0, 0.12f) };
    readonly MeshInstance3D luna;
    readonly CpuParticles3D dym;
    Decal? mokro;
    readonly Random los;
    float doIskry = 0.6f, blyskT, prosto, czasZly, kapie;
    string podpis = "";

    // ---- materiały ----
    static StandardMaterial3D Mat(Color c, float metal, float szorst) => new() { AlbedoColor = c, Metallic = metal, Roughness = szorst };
    static readonly StandardMaterial3D[] Izolacja = { Mat(new Color(0.11f, 0.10f, 0.09f), 0, 0.75f), Mat(new Color(0.32f, 0.22f, 0.12f), 0, 0.8f), Mat(new Color(0.27f, 0.28f, 0.19f), 0, 0.8f) };   // lakierowany oplot
    static readonly StandardMaterial3D Zwegl = Mat(new Color(0.018f, 0.016f, 0.015f), 0, 1), Miedz = Mat(new Color(0.85f, 0.42f, 0.22f), 0.85f, 0.35f), Stal = Mat(new Color(0.56f, 0.57f, 0.58f), 0.85f, 0.38f),
        Alu = Mat(new Color(0.66f, 0.68f, 0.69f), 0.8f, 0.42f), Mosiadz = Mat(new Color(0.72f, 0.56f, 0.26f), 0.85f, 0.35f), Guma = Mat(new Color(0.055f, 0.05f, 0.05f), 0, 0.85f), Tasma = Mat(new Color(0.10f, 0.095f, 0.09f), 0, 0.95f),
        Papier = Mat(new Color(0.86f, 0.82f, 0.70f), 0, 0.9f), Plotno = Mat(new Color(0.36f, 0.33f, 0.20f), 0, 1), Zielen = Mat(new Color(0.33f, 0.37f, 0.25f), 0.1f, 0.7f), Dziura = Mat(new Color(0.01f, 0.01f, 0.01f), 0, 1);
    static ImageTexture? sadza, plama;
    static Shader? shLuna;

    public OdcinekWizual(Instalacja ins, W3 punkt, W3 n, int nr)
    {
        this.ins = ins; Punkt = punkt; this.nr = nr; los = new Random(nr * 31 + 7);
        zwykla = new NaprawaReczna(ins.Rodzaj, ins.Stan == StanInstalacji.Przerwana, nr + 1);
        var N = SamolotWizual.Wek(n);
        Transform = new Transform3D(new Basis(Vector3.Up.Cross(N), Vector3.Up, N), SamolotWizual.Wek(punkt));
        AddChild(siatka); AddChild(iskry); AddChild(krople); AddChild(blysk);
        luna = new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(0.34f, 0.34f), Material = Czastki.Mat(new Color(0.8f, 0.88f, 1f), true, true) }, Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        AddChild(luna);
        // osmalona farba i odprysk wokół przestrzeliny
        var d = new Decal { TextureAlbedo = Sadza(), Size = new Vector3(0.62f, 0.16f, 0.46f), NormalFade = 0.4f, UpperFade = 0.1f, LowerFade = 0.1f, Position = new Vector3(0, 0.03f, 0), Rotation = new Vector3(Mathf.Pi / 2, 0, 0), CullMask = 1 };
        AddChild(d);
        dym = Dym(ins.Rodzaj == CoNaprawiam.Przewody);
        AddChild(dym);
        if (ins.Rodzaj == CoNaprawiam.Rura)
        {
            mokro = new Decal { TextureAlbedo = Plama(), Size = new Vector3(0.7f, 0.16f, 1.1f), NormalFade = 0.4f, UpperFade = 0.1f, LowerFade = 0.1f, Position = new Vector3(0, -0.52f, 0), Rotation = new Vector3(Mathf.Pi / 2, 0, 0), AlbedoMix = 0, CullMask = 1 };
            AddChild(mokro);
        }
    }
    public OdcinekWizual() : this(new Instalacja(), W3.Zero, new W3(1, 0, 0), 0) { }

    /// <summary>Smużka dymu z przepalonej izolacji (paliwo: biaława mgiełka).</summary>
    public static CpuParticles3D Dym(bool ciemny)
    {
        var p = new CpuParticles3D
        {
            Emitting = false, Amount = 26, Lifetime = 2.6f, LocalCoords = true, Position = new Vector3(0, 0.01f, 0.06f),
            Mesh = new QuadMesh { Size = new Vector2(0.26f, 0.26f), Material = Czastki.MatDym(0, 0.10f, 0.45f) },
            Direction = Vector3.Up, Spread = 14, InitialVelocityMin = 0.10f, InitialVelocityMax = 0.24f, Gravity = new Vector3(0, 0.10f, 0),
            EmissionShape = CpuParticles3D.EmissionShapeEnum.Box, EmissionBoxExtents = new Vector3(0.05f, 0.03f, 0.01f),
            ScaleAmountMin = 0.7f, ScaleAmountMax = 1.3f, ScaleAmountCurve = Czastki.Rosnie(0.12f), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            ColorRamp = ciemny ? Czastki.Grad((0, new Color(0.5f, 0.5f, 0.5f, 0)), (0.1f, new Color(0.42f, 0.42f, 0.43f, 0.55f)), (1, new Color(0.5f, 0.5f, 0.52f, 0)))
                               : Czastki.Grad((0, new Color(0.9f, 0.92f, 0.9f, 0)), (0.1f, new Color(0.9f, 0.92f, 0.9f, 0.22f)), (1, new Color(0.9f, 0.92f, 0.9f, 0))),
        };
        Czastki.Obrot(p, 25);
        return p;
    }

    /// <summary>Osmalenie: sadza ciągnąca się w górę, odprysk farby i czarna przestrzelina pośrodku.</summary>
    static ImageTexture Sadza()
    {
        if (sadza != null) return sadza;
        const int w = 384, h = 288;
        var im = Image.CreateEmpty(w, h, true, Image.Format.Rgba8);
        var sz = new FastNoiseLite { Seed = 4, Frequency = 0.03f, FractalOctaves = 3 }; var brzeg = new FastNoiseLite { Seed = 8, Frequency = 0.06f };
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w * 2 - 1, v = (y + 0.5f) / h * 2 - 1, s = sz.GetNoise2D(x * 0.5f, y * 0.5f);          // v −1 góra
                float dy = v - 0.15f, d = Mathf.Sqrt(u * u * 1.5f + (dy < 0 ? dy * dy * 0.75f : dy * dy * 2.8f)) + 0.35f * s;
                float a = 0.93f * (1 - Mathf.SmoothStep(0.10f, 0.85f, d));
                var k = new Color(0.022f, 0.019f, 0.016f, a);
                float ux = u - 0.10f, vy = v - 0.35f, kat = Mathf.Atan2(vy, ux * 1.33f);
                float zab = 0.10f * brzeg.GetNoise2D(Mathf.Cos(kat) * 14, Mathf.Sin(kat) * 14) + 0.035f * brzeg.GetNoise2D(Mathf.Cos(kat) * 55 + 200, Mathf.Sin(kat) * 38);   // poszarpany brzeg
                float od = Mathf.Sqrt(ux * ux * 1.78f + vy * vy) + zab;
                k = k.Lerp(new Color(0.40f, 0.41f, 0.41f, 0.9f), 1 - Mathf.SmoothStep(0.165f, 0.185f, od));     // goły metal
                k = k.Lerp(new Color(0.004f, 0.004f, 0.004f, 1), 1 - Mathf.SmoothStep(0.105f, 0.125f, od));
                im.SetPixel(x, y, k);
            }
        im.GenerateMipmaps();
        return sadza = ImageTexture.CreateFromImage(im);
    }

    /// <summary>Mokry zaciek spływający w dół.</summary>
    static ImageTexture Plama()
    {
        if (plama != null) return plama;
        const int w = 96, h = 160;
        var im = Image.CreateEmpty(w, h, true, Image.Format.Rgba8);
        var sz = new FastNoiseLite { Seed = 9, Frequency = 0.05f };
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w * 2 - 1, v = (y + 0.5f) / h;
                float dl = 0.62f + 0.55f * sz.GetNoise1D(x * 1.6f), szer = 0.55f + 0.35f * sz.GetNoise1D(y * 0.5f + 300);
                float a = (1 - Mathf.SmoothStep(szer * 0.7f, szer, Mathf.Abs(u))) * (1 - Mathf.SmoothStep(dl - 0.06f, dl, v));
                im.SetPixel(x, y, new Color(0.10f, 0.11f, 0.07f, 0.62f * a));
            }
        im.GenerateMipmaps();
        return plama = ImageTexture.CreateFromImage(im);
    }

    public void Iskra(Vector3 gdzie, int ile = 26)
    {
        iskry.Rzuc(gdzie, new Vector3(0, 0.6f, 1.5f), 1.6f, 0.6f, ile);
        blyskT = 0.07f + 0.06f * (float)los.NextDouble(); luna.Position = gdzie + new Vector3(0, 0, 0.01f); blysk.Position = gdzie + new Vector3(0, 0, 0.1f);
    }

    /// <summary>W zrzutach: następna iskra od razu.</summary>
    public static bool IskryCiagle;
    /// <summary>Kokpit.Ekspozycja (Gra ustawia co klatkę): w nocy oko jest czulsze, błysk iskry nie może zalać ściany bielą.</summary>
    public static float Ekspozycja = 1;

    public void Krok(float dt, Vector3 kamera, Vector3 dol, bool prad, bool plynie, NaprawaReczna? naprawa)
    {
        bool zla = ins.Stan != StanInstalacji.Sprawna, przewody = ins.Rodzaj == CoNaprawiam.Przewody;
        czasZly = zla ? czasZly + dt : 0;
        prosto = Mathf.MoveToward(prosto, naprawa != null ? 1 : 0, dt * 3);
        if (zla && przewody && prad && naprawa == null && (doIskry -= dt) < 0)
        {   // zwarcie: krótkie serie, potem cisza
            bool seria = los.NextDouble() < 0.55;
            doIskry = IskryCiagle ? 0.05f : seria ? 0.06f + 0.12f * (float)los.NextDouble() : (ins.Stan == StanInstalacji.Przerwana ? 1.4f : 3.5f) * (0.4f + (float)los.NextDouble());
            Iskra(new Vector3(0.05f * (float)(los.NextDouble() * 2 - 1), 0.05f * (float)(los.NextDouble() * 2 - 1), 0.05f));
        }
        blyskT -= dt;
        blysk.LightEnergy = blyskT > 0 ? (0.35f + 0.5f * (float)los.NextDouble()) / Ekspozycja : 0; luna.Visible = blyskT > 0;
        dym.Emitting = zla && (przewody ? naprawa == null : ins.Rodzaj == CoNaprawiam.Rura && plynie);
        if (ins.Rodzaj == CoNaprawiam.Rura)
        {
            float moc = !zla || !plynie || naprawa is { Lata: true } ? 0 : ins.Stan == StanInstalacji.Przerwana ? 300 : 120;
            for (kapie += moc * dt; kapie >= 1; kapie--)
                krople.Rzuc(new Vector3(0.012f * (float)(los.NextDouble() * 2 - 1), 0.004f, 0.052f), moc > 200 ? new Vector3(0.25f, 0.5f, 1.3f) : new Vector3(0.15f, 0.9f, 0.8f), 0.28f, 0.55f, 1);
            mokro!.AlbedoMix = Mathf.MoveToward(mokro.AlbedoMix, zla ? 1 : 0.45f, dt * (zla ? 0.4f : 0.02f));
            // przewód brudny od sadzy i paliwa, po wytarciu czysty
            float cz = !zla ? 1 : naprawa != null ? (float)(naprawa.Etap > 0 ? 1 : naprawa.Wytarte) : 0;
            brudna.AlbedoColor = new Color(0.2f, 0.19f, 0.17f).Lerp(Alu.AlbedoColor, cz); brudna.Metallic = 0.3f + 0.5f * cz;
        }
        var kl = Transform.AffineInverse() * kamera; var dl = Basis.Transposed() * dol;
        iskry.Krok(dt, kl, dl); krople.Krok(dt, kl, dl);
        string p = naprawa != null ? "" : $"{ins.Stan} {prosto:F2}";
        if (p != "" && p == podpis) return;
        podpis = p;
        Rysuj(naprawa ?? zwykla, !zla);
    }

    // ================================================================ siatka
    SurfaceTool St(StandardMaterial3D m)
    {
        if (st.TryGetValue(m, out var s)) return s;
        s = new SurfaceTool(); s.Begin(Mesh.PrimitiveType.Triangles);
        return st[m] = s;
    }

    static Vector3[] Gladka(Vector3[] p, int naOdcinek = 6)
    {
        var w = new List<Vector3>();
        for (int i = 0; i + 1 < p.Length; i++)
            for (int k = 0; k < naOdcinek; k++)
                w.Add(p[i].CubicInterpolate(p[i + 1], p[Math.Max(0, i - 1)], p[Math.Min(p.Length - 1, i + 2)], (float)k / naOdcinek));
        w.Add(p[^1]);
        return w.ToArray();
    }

    void Rura(StandardMaterial3D m, Vector3[] p, float r, int n = 8, Func<int, float>? promien = null)
    {
        var s = St(m); Vector3 u = Vector3.Zero; Vector3[]? pop = null, popN = null;
        for (int i = 0; i < p.Length; i++)
        {
            var t = (p[Math.Min(i + 1, p.Length - 1)] - p[Math.Max(i - 1, 0)]).Normalized();
            if (i == 0) u = t.Cross(Mathf.Abs(t.Y) < 0.9f ? Vector3.Up : Vector3.Right);
            u = (u - t * u.Dot(t)).Normalized(); var v = t.Cross(u);
            var pier = new Vector3[n]; var N = new Vector3[n]; float rr = promien?.Invoke(i) ?? r;
            for (int k = 0; k < n; k++) { float a = Mathf.Tau * k / n; N[k] = u * Mathf.Cos(a) + v * Mathf.Sin(a); pier[k] = p[i] + N[k] * rr; }
            void Denko(bool tyl) { for (int k = 1; k + 1 < n; k++) { s.SetNormal(tyl ? -t : t); s.AddVertex(pier[0]); s.AddVertex(pier[tyl ? k : k + 1]); s.AddVertex(pier[tyl ? k + 1 : k]); } }
            if (i == 0) Denko(true); else if (i == p.Length - 1) Denko(false);
            if (pop != null)
                for (int k = 0; k < n; k++)
                {
                    int l = (k + 1) % n;
                    void W(Vector3 q, Vector3 no) { s.SetNormal(no); s.AddVertex(q); }
                    W(pop[k], popN![k]); W(pier[l], N[l]); W(pop[l], popN[l]); W(pop[k], popN[k]); W(pier[k], N[k]); W(pier[l], N[l]);
                }
            pop = pier; popN = N;
        }
    }
    void Rura(StandardMaterial3D m, Vector3 a, Vector3 b, float r, int n = 12) => Rura(m, new[] { a, b }, r, n);

    void Klocek(StandardMaterial3D m, Vector3 c, Vector3 w, float obrotZ = 0)
    {
        var s = St(m); var b = new Basis(Vector3.Back, obrotZ);
        for (int o = 0; o < 3; o++)
            for (int z = -1; z <= 1; z += 2)
            {
                var n = Vector3.Zero; n[o] = z; var u = Vector3.Zero; u[(o + 1) % 3] = 1; var v = n.Cross(u);
                Vector3 P(float i, float j) => c + b * ((n + u * i + v * j) * w * 0.5f);
                s.SetNormal(b * n);
                foreach (var q in new[] { P(-1, -1), P(1, 1), P(1, -1), P(-1, -1), P(-1, 1), P(1, 1) }) s.AddVertex(q);
            }
    }

    static float L(int ziarno) { uint h = (uint)ziarno * 2654435761u; h ^= h >> 15; h *= 2246822519u; h ^= h >> 13; return (h & 0xffff) / 65535f; }   // stały „los” 0..1

    /// <summary>Rozczapierzone druciki na końcu p, w kierunku k.</summary>
    void Druty(StandardMaterial3D m, Vector3 p, Vector3 k, int ile, float dl, float r, float rozrzut, int z)
    {
        for (int i = 0; i < ile; i++)
        {
            var o = new Vector3(L(z + i * 3) - 0.5f, L(z + i * 3 + 1) - 0.5f, L(z + i * 3 + 2) - 0.5f) * 2 * rozrzut;
            float d = dl * (0.5f + 0.7f * L(z * 7 + i));
            Rura(m, Gladka(new[] { p - k * 0.004f, p + (k + o * 0.35f) * d * 0.5f, p + (k * 0.8f + o * 1.1f) * d }, 3), r, 4);
        }
    }

    void Rysuj(NaprawaReczna n, bool gotowe)
    {
        st.Clear();
        foreach (var l in numery) l.Visible = false;
        if (ins.Rodzaj == CoNaprawiam.Przewody) RysujPrzewody(n, gotowe); else if (ins.Rodzaj == CoNaprawiam.Linka) RysujLinke(n, gotowe); else RysujRure(n, gotowe);
        if (prosto > 0.5f && !gotowe) Sakwa(n);
        var am = new ArrayMesh();
        foreach (var (m, s) in st) { s.SetMaterial(m); s.Commit(am); }
        siatka.Mesh = am;
    }

    void Obejma(float x, float wys, float z, StandardMaterial3D? m = null)
    {
        Klocek(m ?? Zielen, new Vector3(x, 0, 0.004f), new Vector3(0.030f, wys + 0.050f, 0.008f));
        Klocek(Alu, new Vector3(x, 0, z / 2 + 0.006f), new Vector3(0.016f, wys + 0.012f, z + 0.012f));
        foreach (int k in new[] { -1, 1 }) Rura(Stal, new Vector3(x, k * (wys / 2 + 0.016f), 0.008f), new Vector3(x, k * (wys / 2 + 0.016f), 0.012f), 0.005f, 6);
    }

    void Numer(int nr, Vector3 p)
    {
        int i = numery.FindIndex(l => !l.Visible);
        if (i < 0) { var l = new Label3D { FontSize = 48, PixelSize = 0.011f / 48, OutlineSize = 0, Modulate = new Color(0.08f, 0.07f, 0.06f), Font = IkonyAlarmow.Maszyna(true), Shaded = true, DoubleSided = false }; AddChild(l); numery.Add(l); i = numery.Count - 1; }
        numery[i].Text = nr.ToString(); numery[i].Position = p + new Vector3(0, 0, 0.0062f); numery[i].Visible = true;
    }

    const float ZK = 0.050f, RZ = 0.0036f;   // odległość żył od ściany, promień żyły

    void RysujPrzewody(NaprawaReczna n, bool gotowe)
    {
        Obejma(-0.27f, 0.055f, 0.045f); Obejma(0.27f, 0.055f, 0.045f);
        const float kon = (float)NaprawaReczna.KoniecZyly;
        for (int i = 0; i < n.Zyl; i++)
        {
            float yl = (float)n.YLewy(i), yp = (float)n.YPrawy(i); var iz = Izolacja[i % 3];
            Vector3 a0 = new(-0.30f, yl * 0.38f, 0.035f), a1 = new(-0.18f, yl * 0.55f, 0.045f), b1 = new(0.18f, yp * 0.55f, 0.045f), b0 = new(0.30f, yp * 0.38f, 0.035f);
            Vector3 la = new(-kon, yl, ZK), pa = new(kon, yp, ZK);
            if (gotowe || n.Polaczona[i])
            {
                Rura(iz, Gladka(new[] { a0, a1, la - new Vector3(0.03f, 0, 0), la, pa, pa + new Vector3(0.03f, 0, 0), b1, b0 }), RZ);
                if (!n.Cala[i]) Rura(Stal, la.Lerp(pa, 0.32f), la.Lerp(pa, 0.68f), 0.0052f, 10);   // tulejka zaciskowa
            }
            else
            {
                for (int k = 0; k < 2; k++)
                {
                    int z = nr * 100 + i * 10 + k; bool lewa = k == 0;
                    var cel = lewa ? la : pa; float zn = lewa ? 1 : -1;
                    // nieruszane końce sterczą na wszystkie strony; do naprawy załogant je prostuje
                    var krzywo = new Vector3(-zn * 0.03f * L(z), 0.06f * (L(z + 1) - 0.62f), 0.045f * L(z + 2)) * (1 - prosto);
                    if (n.Chwyt == i && n.ChwytStrona == k) cel = new Vector3((float)n.X, (float)n.Y, ZK + 0.012f); else cel += krzywo;
                    var dalej = lewa ? a1 : b1;
                    var kier = n.Chwyt == i && n.ChwytStrona == k ? (cel - dalej).Normalized() : new Vector3(zn, 0, 0).Lerp(krzywo.Normalized(), (1 - prosto) * 0.6f).Normalized();
                    var p = Gladka(new[] { lewa ? a0 : b0, dalej, cel - kier * 0.045f, cel - kier * 0.014f });
                    Rura(iz, p, RZ);
                    float ob = (float)n.Obrane[i, k];
                    if (ob < 1) { Rura(Zwegl, new[] { cel - kier * 0.034f, cel - kier * 0.022f, cel - kier * 0.012f, cel - kier * (0.004f + 0.010f * ob) }, RZ, 8, q => RZ * (q == 0 ? 1.02f : q == 1 ? 1.35f : q == 2 ? 1.1f : 0.6f)); Druty(Miedz, cel - kier * 0.005f, kier, 6, 0.020f, 0.0006f, 0.8f, z); }
                    else { Rura(Miedz, cel - kier * 0.015f, cel, 0.0021f, 8); }
                }
            }
            if (n.Cala[i] && !gotowe) continue;
            foreach (int zn in new[] { -1, 1 })
            {   // opaski z numerami na każdym końcu
                var sr = new Vector3(zn * (kon + 0.052f), zn < 0 ? yl : yp, ZK - 0.0005f);
                if (!gotowe && prosto < 0.6f) continue;
                Rura(Papier, sr - new Vector3(0.009f, 0, 0), sr + new Vector3(0.009f, 0, 0), 0.0056f, 10);
                Numer(NaprawaReczna.Numer(i), sr);
            }
        }
        float t = gotowe ? 1 : (float)n.Tasma;
        if (t > 0)
        {   // taśma: zwoje na całej wiązce, spłaszczone w pionie jak wiązka
            const float pol = (float)NaprawaReczna.PolowaTasmy; int zw = Math.Max(1, (int)(t * 16));
            for (int i = 0; i < zw; i++)
            {
                float x = -pol + 2 * pol * i / 16f; float h = 0.070f + 0.005f * L(i + nr * 17), sk = 0.004f * (L(i * 5) - 0.5f);
                Walek(Tasma, new Vector3(x, 0, ZK), 2 * pol / 16f * 1.25f, h, 0.0135f + 0.0015f * (i % 2), sk);
            }
        }
    }

    /// <summary>Spłaszczony zwój wzdłuż x (elipsa w płaszczyźnie y–z).</summary>
    void Walek(StandardMaterial3D m, Vector3 c, float dl, float ry, float rz, float skos)
    {
        var s = St(m); const int n = 18;
        for (int k = 0; k < n; k++)
        {
            Vector3 P(int q, float x) { float a = Mathf.Tau * q / n; return c + new Vector3(x + skos * Mathf.Sin(a), Mathf.Cos(a) * ry, Mathf.Sin(a) * rz); }
            Vector3 No(int q) { float a = Mathf.Tau * q / n; return new Vector3(0, Mathf.Cos(a) / ry, Mathf.Sin(a) / rz).Normalized(); }
            foreach (var (q, x) in new[] { (k, 0f), (k + 1, dl), (k + 1, 0f), (k, 0f), (k, dl), (k + 1, dl) }) { s.SetNormal(No(q)); s.AddVertex(P(q, x)); }
            foreach (float x in new[] { 0f, dl })
            {
                bool pr = x > 0; s.SetNormal(new Vector3(pr ? 1 : -1, 0, 0));
                foreach (var v in new[] { c + new Vector3(x, 0, 0), P(pr ? k + 1 : k, x), P(pr ? k : k + 1, x) }) s.AddVertex(v);
            }
        }
    }

    void RysujLinke(NaprawaReczna n, bool gotowe)
    {
        const float oko = (float)NaprawaReczna.Oko, zac = (float)NaprawaReczna.ZaciskLinki, r = 0.0031f;
        Obejma(-0.27f, 0.020f, ZK - 0.010f); Obejma(0.27f, 0.020f, ZK - 0.010f);
        float nap = gotowe ? 1 : (float)n.Napiecie, kat = nap * Mathf.Tau * 5;
        // napinacz (ściągacz rzymski) w uchwycie na ścianie
        Klocek(Zielen, new Vector3(0, 0, 0.005f), new Vector3(0.050f, 0.080f, 0.010f)); Klocek(Alu, new Vector3(0, 0, ZK / 2), new Vector3(0.012f, 0.014f, ZK));
        Rura(Mosiadz, new[] { new Vector3(-0.036f, 0, ZK), new Vector3(-0.030f, 0, ZK), new Vector3(0.030f, 0, ZK), new Vector3(0.036f, 0, ZK) }, 0.0085f, 12, i => i is 0 or 3 ? 0.0055f : 0.0085f);
        var kolek = new Vector3(0, Mathf.Cos(kat), Mathf.Sin(kat)) * 0.024f;
        Rura(Stal, new Vector3(0.012f, 0, ZK) - kolek, new Vector3(0.012f, 0, ZK) + kolek, 0.0024f, 8);   // pręt do kręcenia
        foreach (int zn in new[] { -1, 1 })
        {
            Rura(Stal, new Vector3(zn * 0.036f, 0, ZK), new Vector3(zn * (oko - 0.009f), 0, ZK), 0.0032f, 8);
            var ucho = new Vector3[13]; for (int i = 0; i < 13; i++) { float a = Mathf.Tau * i / 12; ucho[i] = new Vector3(zn * oko + 0.009f * Mathf.Cos(a), 0.009f * Mathf.Sin(a), ZK); }
            Rura(Stal, ucho, 0.0022f, 6);
        }
        bool nadpruta = !gotowe && prosto < 0.5f && !n.Przerwana;
        for (int k = 0; k < 2; k++)
        {
            float zn = k == 0 ? -1 : 1; var ob = new Vector3(zn * 0.30f, 0, ZK);
            if (gotowe || n.Zaczepiona[k] || nadpruta)
            {
                float zwis = -0.030f * Mathf.Max(0, 1 - nap); if (nadpruta || !n.Przerwana && n.Etap == 0) zwis = -0.006f;
                var petla = new[] { ob, new Vector3(zn * 0.20f, zwis, ZK), new Vector3(zn * zac, zwis * 0.6f + 0.003f, ZK), new Vector3(zn * (oko + 0.012f), 0.005f, ZK), new Vector3(zn * (oko - 0.002f), 0, ZK + 0.005f), new Vector3(zn * (oko + 0.012f), -0.006f, ZK), new Vector3(zn * zac, zwis * 0.6f - 0.004f, ZK), new Vector3(zn * (zac + 0.035f), zwis * 0.8f - 0.007f, ZK) };
                Rura(Stal, Gladka(petla), r, 8);
                if (nadpruta && k == 1) { for (int i = 0; i < 4; i++) Druty(Stal, new Vector3(0.17f + 0.012f * i, -0.003f, ZK), new Vector3(i % 2 == 0 ? 0.6f : -0.6f, 0.5f - 0.3f * i, 0.6f).Normalized(), 4, 0.034f, 0.0006f, 0.7f, nr * 50 + i); }
                else Druty(Stal, petla[^1], new Vector3(zn, -0.2f, 0), 5, 0.010f, 0.0006f, 0.4f, nr * 40 + k);
                if (gotowe || n.Etap >= 2) Zacisk(new Vector3(zn * zac, -0.0005f, ZK), gotowe ? 1 : (float)n.Skret[k]);
            }
            else
            {   // luźny koniec: zwisa i drży, druty rozplecione
                var kon = new Vector3((float)n.KX[k], (float)n.KY[k], ZK + 0.01f);
                if (prosto < 1) kon += new Vector3(zn * 0.03f, -0.10f, 0.03f) * (1 - prosto);
                var ku = (new Vector3(zn * oko, 0, ZK) - kon); ku = ku.LengthSquared() < 1e-6f ? new Vector3(-zn, 0, 0) : new Vector3(-zn, -0.6f * (1 - prosto), 0.2f).Normalized();
                Rura(Stal, Gladka(new[] { ob, new Vector3(zn * 0.22f, kon.Y * 0.35f, ZK + 0.006f), kon - ku * 0.03f, kon }), r, 8);
                Druty(Stal, kon, ku, 12, n.Etap == 0 && prosto > 0.5f ? 0.018f : 0.040f, 0.0006f, 0.9f, nr * 60 + k);
            }
        }
    }

    /// <summary>Zacisk linki: jarzmo, siodełko i dwie nakrętki, które schodzą przy dokręcaniu.</summary>
    void Zacisk(Vector3 c, float skret)
    {
        float luz = 0.010f * Mathf.Clamp(1 - skret, 0, 1);
        Klocek(Stal, c + new Vector3(0, 0, -0.007f), new Vector3(0.016f, 0.026f, 0.006f)); Klocek(Alu, c + new Vector3(0, 0, 0.006f + luz), new Vector3(0.018f, 0.030f, 0.005f));
        foreach (int k in new[] { -1, 1 })
        {
            Rura(Stal, c + new Vector3(0, k * 0.010f, -0.006f), c + new Vector3(0, k * 0.010f, 0.022f), 0.0022f, 8);
            Rura(Mosiadz, c + new Vector3(0, k * 0.010f, 0.009f + luz), c + new Vector3(0, k * 0.010f, 0.014f + luz), 0.0052f, 6);
        }
    }

    void RysujRure(NaprawaReczna n, bool gotowe)
    {
        const float r = 0.0125f;
        Obejma(-0.27f, 0.030f, ZK - 0.010f); Obejma(0.27f, 0.030f, ZK - 0.010f);
        Rura(Alu, new Vector3(-0.30f, 0, ZK), new Vector3(-0.13f, 0, ZK), r, 16); Rura(Alu, new Vector3(0.13f, 0, ZK), new Vector3(0.30f, 0, ZK), r, 16);
        foreach (int zn in new[] { -1, 1 }) { Rura(Mosiadz, new Vector3(zn * 0.205f, 0, ZK), new Vector3(zn * 0.225f, 0, ZK), 0.018f, 6); Rura(Mosiadz, new Vector3(zn * 0.227f, 0, ZK), new Vector3(zn * 0.240f, 0, ZK), 0.016f, 6); }   // złączka
        bool lata = gotowe || n.Lata;
        if (n.Przerwana && !lata)
        {   // rozerwany: dwa końce rozsunięte, poszarpane brzegi
            for (int k = 0; k < 2; k++)
            {
                float zn = k == 0 ? -1 : 1, os = -0.006f * zn; var e = new Vector3(zn * 0.013f, os, ZK + 0.004f);
                Rura(brudna, Gladka(new[] { new Vector3(zn * 0.13f, 0, ZK), new Vector3(zn * 0.08f, 0, ZK), new Vector3(zn * 0.04f, os * 0.6f, ZK + 0.002f), e }, 3), r, 16);
                Rura(Dziura, e, e - new Vector3(zn * 0.0006f, 0, 0), r * 0.80f, 14);
                for (int i = 0; i < 9; i++)
                {   // zadziory
                    float a = Mathf.Tau * i / 9, w = 1.15f + 0.5f * L(nr * 9 + i + k * 20); var rad = new Vector3(0, Mathf.Cos(a), Mathf.Sin(a));
                    Rura(brudna, new[] { e + rad * r * 0.95f, e + rad * r * w - new Vector3(zn * (0.004f + 0.007f * L(i + k * 9)), 0, 0) }, 0.0028f, 4, q => q == 0 ? 0.0032f : 0.0006f);
                }
            }
        }
        else
        {
            Rura(brudna, new Vector3(-0.13f, 0, ZK), new Vector3(0.13f, 0, ZK), r, 16);
            if (!lata)
            {   // przestrzelina z wywiniętym brzegiem
                Rura(Dziura, new Vector3(0, 0.002f, ZK + r - 0.003f), new Vector3(0, 0.002f, ZK + r + 0.0006f), 0.0062f, 10);
                for (int i = 0; i < 8; i++) { float a = Mathf.Tau * i / 8; var rad = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0); var p = new Vector3(0, 0.002f, ZK + r - 0.001f) + rad * 0.0062f; Rura(Alu, new[] { p, p + rad * 0.004f * (0.6f + L(i + nr)) + new Vector3(0, 0, 0.004f + 0.004f * L(i * 3)) }, 0.002f, 4, q => q == 0 ? 0.0024f : 0.0005f); }
            }
        }
        if (lata) Rura(Guma, new[] { new Vector3(-0.060f, 0, ZK), new Vector3(-0.057f, 0, ZK), new Vector3(0.057f, 0, ZK), new Vector3(0.060f, 0, ZK) }, 0.017f, 18, i => i is 0 or 3 ? 0.015f : 0.0172f);
        else if (prosto > 0.5f && n.Etap == 1)
        {   // łata leży na sakwie albo jest w ręku
            var c = n.Chwyt == 0 ? new Vector3((float)n.X, (float)n.Y, ZK + 0.035f) : new Vector3((float)NaprawaReczna.LataX, (float)NaprawaReczna.LataY, 0.042f);
            Rura(Guma, c - new Vector3(0.058f, 0, 0), c + new Vector3(0.058f, 0, 0), 0.0165f, 18);
        }
        for (int k = 0; k < 2; k++)
        {
            float zn = k == 0 ? -1 : 1; bool na = gotowe || n.Etap >= 2; if (!na && prosto < 0.5f) continue;
            float x = na ? zn * (float)NaprawaReczna.OpaskaRury : zn * 0.155f, sk = gotowe ? 1 : (float)n.Skret[k], ro = (na ? 0.0185f : 0.0140f) + 0.0015f * Mathf.Clamp(1 - sk, 0, 1);
            Rura(Stal, new Vector3(x - 0.0065f, 0, ZK), new Vector3(x + 0.0065f, 0, ZK), ro, 20);
            // śruba z nacięciem z przodu, obraca się przy kręceniu
            var g = new Vector3(x, 0, ZK + ro);
            Klocek(Alu, g + new Vector3(0, 0, 0.002f), new Vector3(0.016f, 0.016f, 0.006f)); Rura(Mosiadz, g + new Vector3(0, 0, 0.004f), g + new Vector3(0, 0, 0.010f), 0.0062f, 14);
            Klocek(Dziura, g + new Vector3(0, 0, 0.0098f), new Vector3(0.0110f, 0.0018f, 0.0010f), -sk * Mathf.Tau * 2.5f);
        }
    }

    /// <summary>Płócienna sakwa z narzędziami pod odcinkiem, tylko w czasie naprawy.</summary>
    void Sakwa(NaprawaReczna n)
    {
        var c = new Vector3((float)NaprawaReczna.LataX, (float)NaprawaReczna.LataY - 0.012f, 0.012f);
        Klocek(Plotno, c, new Vector3(0.150f, 0.066f, 0.018f)); Klocek(Plotno, c + new Vector3(0, -0.020f, 0.010f), new Vector3(0.150f, 0.026f, 0.012f));
        for (int i = 0; i < 3; i++) Rura(Stal, c + new Vector3(-0.055f + 0.018f * i, 0.005f, 0.014f), c + new Vector3(-0.055f + 0.018f * i, 0.048f + 0.006f * i, 0.014f), 0.0028f, 6);
        if (ins.Rodzaj == CoNaprawiam.Przewody && n.Etap < 2) Rura(Tasma, c + new Vector3(0.035f, 0.030f, 0.004f), c + new Vector3(0.035f, 0.030f, 0.020f), 0.022f, 20);
    }
}
