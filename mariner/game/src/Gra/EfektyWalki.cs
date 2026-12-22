// Efekty walki (2026-12-14): trafienia myśliwców w nasz samolot — metaliczne „pyk” 7,7 mm i huk 20 mm słyszane w kadłubie
// (dźwięk przypięty do samolotu, w miejscu trafienia), przy 20 mm błysk, kłąb dymu i odłamki poszycia;
// zestrzelony Zero: plusk, kula ognia i dym z plamy paliwa na wodzie. Pule węzłów, nic nie powstaje co klatkę.
using System;
using Godot;
using Mariner.Audio;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class EfektyWalki : Node3D
{
    public SamolotWizual Wiz = null!;
    public Node3D Model = null!;   // węzeł w układzie modelu (Gra.wnetrze)
    readonly AudioStreamPlayer3D[] glosy = new AudioStreamPlayer3D[8];
    int nrGlosu;
    AudioStreamWav pyk = null!, pyk2 = null!, huk20 = null!, plusk = null!, wybuch = null!;
    AudioStream? pykN, huk20N, wybuchN, pluskN, dalekiN, woda1N, torpedaN;
    StandardMaterial3D mBlysk = null!, mOdlamki = null!;
    ShaderMaterial mDym = null!, mKula = null!;
    Gradient grDym = null!, grBlysk = null!, grOgienWody = null!;
    int aktywnych;
    double ostatniPyk;

    public override void _Ready()
    {
        pyk = WrogWizual.Dzwiek(Synteza.Uderzenie(false, 31), false);
        pyk2 = WrogWizual.Dzwiek(Synteza.Uderzenie(false, 37), false);
        huk20 = WrogWizual.Dzwiek(Synteza.Uderzenie(true, 33), false);
        plusk = WrogWizual.Dzwiek(Synteza.Plusk(61), false);
        wybuch = WrogWizual.Dzwiek(Synteza.Uderzenie(true, 35), false);
        // 2026-12-19: nagrania z biblioteki zamiast syntezy (jeśli są)
        static AudioStream? N(string n) { var p = $"res://assets/audio/biblioteka/{n}.ogg"; return ResourceLoader.Exists(p) ? GD.Load<AudioStream>(p) : null; }
        if (N("trafienie") is AudioStream tr) { pykN = tr; huk20N = tr; }
        wybuchN = N("zero_wybuch"); torpedaN = N("torpeda_wybuch"); pluskN = N("zero_plusk"); dalekiN = N("wybuch_odlegly"); woda1N = N("woda_uderzenie");
        for (int i = 0; i < glosy.Length; i++)
        {
            glosy[i] = new AudioStreamPlayer3D { Bus = Ustawienia.SzynaEfekty, UnitSize = 6, MaxDb = 8, MaxDistance = 400 };
            AddChild(glosy[i]);
        }
        mBlysk = Czastki.Mat(Colors.White, true, true);
        mDym = Czastki.MatDym();
        mKula = Czastki.MatDym(1.7f);   // kula ognia: świeci kolorem rampy, gasnąc robi się dymem
        // odłamki: strzępy blachy (alfa z tekstury), metal, obracające się w locie
        mOdlamki = new StandardMaterial3D { AlbedoColor = new Color(0.55f, 0.58f, 0.6f), AlbedoTexture = Czastki.Blaszka(), Metallic = 0.8f, Roughness = 0.35f,
            Transparency = BaseMaterial3D.TransparencyEnum.AlphaScissor, AlphaScissorThreshold = 0.5f, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
        // kłąb po trafieniu: kilkanaście cząstek startuje w jednym punkcie, więc pojedyncza musi być rzadka (≤ 0,2) —
        // przy 0,45 nakładały się w nieprzezroczystą czarną kulę
        grDym = Czastki.Grad((0, new Color(0.5f, 0.48f, 0.45f, 0)), (0.12f, new Color(0.42f, 0.4f, 0.38f, 0.2f)), (0.5f, new Color(0.5f, 0.5f, 0.5f, 0.12f)), (1, new Color(0.6f, 0.6f, 0.6f, 0)));
        grOgienWody = Czastki.Grad((0, new Color(1, 0.6f, 0.2f, 0)), (0.04f, new Color(1, 0.42f, 0.09f, 0.85f)), (0.3f, new Color(0.75f, 0.2f, 0.03f, 0.7f)), (0.55f, new Color(0.12f, 0.04f, 0.02f, 0.55f)), (0.75f, new Color(0.04f, 0.035f, 0.03f, 0.4f)), (1, new Color(0.05f, 0.05f, 0.05f, 0)));
        grBlysk = Czastki.Grad((0, new Color(1, 0.97f, 0.85f, 1)), (0.35f, new Color(1, 0.65f, 0.2f, 0.9f)), (1, new Color(0.6f, 0.15f, 0.02f, 0)));
    }

    void Graj(AudioStream st, Vector3 poz, Node3D rodzic, float db, float pitch, float zasieg = 400, float jedn = 6)
    {
        var g = glosy[nrGlosu++ % glosy.Length];
        g.MaxDistance = zasieg; g.UnitSize = jedn;
        if (g.GetParent() != rodzic) { g.GetParent()?.RemoveChild(g); rodzic.AddChild(g); }
        g.Stream = st; g.Position = poz; g.VolumeDb = db; g.PitchScale = pitch;
        g.Play();
    }

    /// <summary>Jednorazowy wyrzut. naPoszyciu = cząstki lecą z samolotem (układ modelu, poz lokalna), inaczej zostają
    /// w powietrzu (kotwica świata, poz globalna).</summary>
    CpuParticles3D? Wyrzut(Vector3 poz, bool naPoszyciu, int ile, float zycie, Mesh mesh, Gradient? gr, float vMin, float vMax, Vector3 grawit,
        float skala, float wybuch = 0.95f, Vector3? kier = null, float rozrzut = 180, float tlumienie = 2)
    {
        if (aktywnych > 40) return null;
        var p = new CpuParticles3D
        {
            Emitting = true, OneShot = true, Amount = ile, Lifetime = zycie, Explosiveness = wybuch,
            Mesh = mesh, Spread = rozrzut, Direction = kier ?? Vector3.Up, InitialVelocityMin = vMin, InitialVelocityMax = vMax, Gravity = grawit,
            ScaleAmountMin = 0.6f * skala, ScaleAmountMax = skala, ColorRamp = gr, DampingMin = tlumienie * 0.5f, DampingMax = tlumienie,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        if (gr != null) { Czastki.Obrot(p, 60); p.ScaleAmountCurve = Czastki.Rosnie(0.3f); }
        else
        {   // blaszki: obrót wokół własnej osi, losowo ustawione
            p.ParticleFlagRotateY = true; p.AngleMin = -180; p.AngleMax = 180; p.AngularVelocityMin = -720; p.AngularVelocityMax = 720;
        }
        aktywnych++;
        if (naPoszyciu) { p.LocalCoords = true; p.Position = poz; Model.AddChild(p); }
        else Czastki.WKotwicy(p, poz);
        p.Finished += () => { aktywnych--; p.QueueFree(); };
        return p;
    }

    /// <summary>Pocisk myśliwca w naszym samolocie (świat). Efekt siedzi na poszyciu w miejscu trafienia: krótki błysk,
    /// iskry i blaszki zostają w powietrzu za samolotem, dym po 20 mm ciągnie się strugą od dziury przez ~0,7 s.</summary>
    public void TrafilNas(W3 gdzie, byte rodzaj, W3 poczatek)
    {
        var sw = SamolotWizual.Wek(gdzie - poczatek);
        var lok = Wiz.ToLocal(sw);
        var m = Model.ToLocal(sw);   // punkt na poszyciu, układ modelu (+Z do tyłu)
        bool dzialko = rodzaj == (byte)RodzajBroni.Dzialko20;
        double teraz = Time.GetTicksMsec() / 1000.0;
        var iskra = new QuadMesh { Size = new Vector2(0.07f, 0.07f), Material = mBlysk };
        if (dzialko)
        {
            Graj(huk20N ?? huk20, lok, Wiz, 9, (huk20N != null ? 0.7f : 0.9f) + 0.2f * GD.Randf());
            Wyrzut(m, true, 5, 0.08f, new QuadMesh { Size = new Vector2(0.9f, 0.9f), Material = mBlysk }, grBlysk, 0, 1, Vector3.Zero, 1f);
            Wyrzut(sw, false, 24, 0.35f, iskra, grBlysk, 8, 22, new Vector3(0, -9.8f, 0), 1f, 1f, null, 180, 3);
            // kłąb dymu zostaje w powietrzu w miejscu wybuchu (samolot od niego odlatuje, więc „ciągnie się” do tyłu).
            // Wcześniej strumień w układzie modelu: pierwsze klatki rysowały się jako czarna, nieprzezroczysta kula przy dziurze.
            Wyrzut(sw, false, 10, 1.1f, new QuadMesh { Size = new Vector2(1.4f, 1.4f), Material = mDym }, grDym, 2, 6, new Vector3(0, 0.5f, 0), 1f, 0.9f, null, 180, 2);
            Wyrzut(sw, false, 10, 1.8f, new QuadMesh { Size = new Vector2(0.07f, 0.05f), Material = mOdlamki, Orientation = PlaneMesh.OrientationEnum.Y }, null, 3, 9, new Vector3(0, -9.8f, 0), 1f);
        }
        else
        {
            Wyrzut(sw, false, 8, 0.22f, iskra, grBlysk, 5, 14, new Vector3(0, -9.8f, 0), 0.8f, 1f, null, 180, 3);
            // 2026-12-15: mały obłoczek pyłu/farby i kilka płatków blachy — przebicie widać też z daleka, nie tylko iskrę
            Wyrzut(sw, false, 3, 0.6f, new QuadMesh { Size = new Vector2(0.35f, 0.35f), Material = mDym }, grDym, 1, 3, new Vector3(0, 0.3f, 0), 1f, 0.5f, null, 180, 2);
            Wyrzut(sw, false, 4, 1.0f, new QuadMesh { Size = new Vector2(0.03f, 0.02f), Material = mOdlamki, Orientation = PlaneMesh.OrientationEnum.Y }, null, 2, 6, new Vector3(0, -9.8f, 0), 1f);
            if (teraz - ostatniPyk > 0.035)   // seria 7,7 mm: najwyżej ~30 „pyk” na sekundę
            {
                ostatniPyk = teraz;
                Graj(pykN ?? (GD.Randf() < 0.5f ? pyk : pyk2), lok, Wiz, 3, (pykN != null ? 1.15f : 0.85f) + 0.35f * GD.Randf());
            }
        }
    }

    /// <summary>Kula ognia paliwa: kłęby startują z objętości (r m), nie z punktu, więc zlewają się w jedną bryłę, która gaśnie w czarny dym.</summary>
    void KulaOgnia(Vector3 gdzie, float r, float kwadrat)
    {
        var p = Wyrzut(gdzie, false, 70, 2.4f, new QuadMesh { Size = new Vector2(kwadrat, kwadrat), Material = mKula }, grOgienWody, 2, 7, new Vector3(0, 5, 0), 1.2f, 0.9f, Vector3.Up, 100, 2);
        if (p == null) return;
        p.EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere; p.EmissionSphereRadius = r;
        p.ScaleAmountCurve = Czastki.Rosnie(0.55f);
    }

    /// <summary>Zestrzelony myśliwiec wpadł do wody (świat, poziom wody).</summary>
    public void Wpadl(W3 gdzie, W3 poczatek)
    {
        var sw = SamolotWizual.Wek(gdzie - poczatek);
        Graj(pluskN ?? plusk, sw, this, 10, pluskN != null ? 1f : 0.6f);
        Graj(wybuchN ?? wybuch, sw, this, 8, wybuchN != null ? 1f : 0.55f);
        KulaOgnia(sw + Vector3.Up * 3, 4, 9);
        // słup wody po uderzeniu kadłuba (wysokość ok. 15 m, zgadnięta)
        var piana = Czastki.Grad((0, new Color(0.9f, 0.93f, 0.96f, 0)), (0.06f, new Color(0.9f, 0.93f, 0.96f, 0.6f)), (0.6f, new Color(0.85f, 0.89f, 0.92f, 0.3f)), (1, new Color(0.85f, 0.88f, 0.9f, 0)));
        Wyrzut(sw, false, 50, 3f, new QuadMesh { Size = new Vector2(6f, 6f), Material = mDym }, piana, 7, 18, new Vector3(0, -9.8f, 0), 1.1f, 0.95f, Vector3.Up, 28, 0.5f);
        // dym z płonącej plamy paliwa: kolumna przez ~25 s
        if (aktywnych > 30) return;
        var d = new CpuParticles3D
        {
            Emitting = true, Amount = 140, Lifetime = 10, Explosiveness = 0f,
            Mesh = new QuadMesh { Size = new Vector2(16f, 16f), Material = mDym }, Direction = Vector3.Up, Spread = 15,
            InitialVelocityMin = 3, InitialVelocityMax = 6, Gravity = new Vector3(0, 0.8f, 0), ScaleAmountMin = 0.8f, ScaleAmountMax = 1.2f, ColorRamp = Czastki.Grad((0, new Color(0.1f, 0.09f, 0.08f, 0)), (0.08f, new Color(0.04f, 0.037f, 0.035f, 0.6f)), (1, new Color(0.15f, 0.15f, 0.155f, 0))),
            ScaleAmountCurve = Czastki.Rosnie(0.35f), AnimOffsetMax = 1, AngleMin = -180, AngleMax = 180, AngularVelocityMin = -15, AngularVelocityMax = 15,
            EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere, EmissionSphereRadius = 4, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        aktywnych++;
        Czastki.WKotwicy(d, sw);
        // pali się ~20 s, potem dym się rozwiewa
        GetTree().CreateTimer(20).Timeout += () => { if (IsInstanceValid(d)) d.Emitting = false; };
        GetTree().CreateTimer(30).Timeout += () => { if (IsInstanceValid(d)) { aktywnych--; d.QueueFree(); } };
    }
}
