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
    readonly AudioStreamPlayer3D[] glosy = new AudioStreamPlayer3D[8];
    int nrGlosu;
    AudioStreamWav pyk = null!, pyk2 = null!, huk20 = null!, plusk = null!, wybuch = null!;
    StandardMaterial3D mBlysk = null!, mDym = null!, mOdlamki = null!;
    Gradient grDym = null!, grBlysk = null!;
    int aktywnych;
    double ostatniPyk;

    public override void _Ready()
    {
        pyk = WrogWizual.Dzwiek(Synteza.Uderzenie(false, 31), false);
        pyk2 = WrogWizual.Dzwiek(Synteza.Uderzenie(false, 37), false);
        huk20 = WrogWizual.Dzwiek(Synteza.Uderzenie(true, 33), false);
        plusk = WrogWizual.Dzwiek(Synteza.Plusk(61), false);
        wybuch = WrogWizual.Dzwiek(Synteza.Uderzenie(true, 35), false);
        for (int i = 0; i < glosy.Length; i++)
        {
            glosy[i] = new AudioStreamPlayer3D { Bus = Ustawienia.SzynaEfekty, UnitSize = 6, MaxDistance = 400 };
            AddChild(glosy[i]);
        }
        mBlysk = Czastki.Mat(Colors.White, true, true);
        mDym = Czastki.Mat(Colors.White);
        // odłamki: strzępy blachy (alfa z tekstury), metal, obracające się w locie
        mOdlamki = new StandardMaterial3D { AlbedoColor = new Color(0.55f, 0.58f, 0.6f), AlbedoTexture = Czastki.Blaszka(), Metallic = 0.8f, Roughness = 0.35f,
            Transparency = BaseMaterial3D.TransparencyEnum.AlphaScissor, AlphaScissorThreshold = 0.5f, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
        grDym = Czastki.Grad((0, new Color(0.1f, 0.09f, 0.08f, 0)), (0.06f, new Color(0.12f, 0.11f, 0.1f, 0.85f)), (1, new Color(0.5f, 0.5f, 0.5f, 0)));
        grBlysk = Czastki.Grad((0, new Color(1, 0.97f, 0.85f, 1)), (0.35f, new Color(1, 0.65f, 0.2f, 0.9f)), (1, new Color(0.6f, 0.15f, 0.02f, 0)));
    }

    void Graj(AudioStream st, Vector3 poz, Node3D rodzic, float db, float pitch)
    {
        var g = glosy[nrGlosu++ % glosy.Length];
        if (g.GetParent() != rodzic) { g.GetParent()?.RemoveChild(g); rodzic.AddChild(g); }
        g.Stream = st; g.Position = poz; g.VolumeDb = db; g.PitchScale = pitch;
        g.Play();
    }

    CpuParticles3D? Wyrzut(Vector3 poz, int ile, float zycie, Mesh mesh, Gradient? gr, float vMin, float vMax, Vector3 grawit, float skala)
    {
        if (aktywnych > 30) return null;
        var p = new CpuParticles3D
        {
            Emitting = true, OneShot = true, Amount = ile, Lifetime = zycie, Explosiveness = 0.95f, LocalCoords = false,
            Mesh = mesh, Spread = 180, InitialVelocityMin = vMin, InitialVelocityMax = vMax, Gravity = grawit,
            ScaleAmountMin = 0.5f * skala, ScaleAmountMax = skala, ColorRamp = gr, Position = poz, DampingMin = 1, DampingMax = 3,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        if (gr != null) { Czastki.Obrot(p, 60); p.ScaleAmountCurve = Czastki.Rosnie(0.3f); }
        else
        {   // blaszki: obrót wokół własnej osi, losowo ustawione
            p.ParticleFlagRotateY = true; p.AngleMin = -180; p.AngleMax = 180; p.AngularVelocityMin = -720; p.AngularVelocityMax = 720;
        }
        aktywnych++;
        AddChild(p);
        p.Finished += () => { aktywnych--; p.QueueFree(); };
        return p;
    }

    /// <summary>Pocisk myśliwca w naszym samolocie (świat).</summary>
    public void TrafilNas(W3 gdzie, byte rodzaj, W3 poczatek)
    {
        var sw = SamolotWizual.Wek(gdzie - poczatek);
        var lok = Wiz.ToLocal(sw);
        bool dzialko = rodzaj == (byte)RodzajBroni.Dzialko20;
        double teraz = Time.GetTicksMsec() / 1000.0;
        if (dzialko)
        {
            Graj(huk20, lok, Wiz, 4, 0.9f + 0.2f * GD.Randf());
            Wyrzut(sw, 6, 0.18f, new QuadMesh { Size = new Vector2(2.2f, 2.2f), Material = mBlysk }, grBlysk, 0.5f, 2, Vector3.Zero, 1.2f);
            Wyrzut(sw, 22, 2.4f, new QuadMesh { Size = new Vector2(2.2f, 2.2f), Material = mDym }, grDym, 2f, 7f, new Vector3(0, 0.6f, 0), 1.2f);
            Wyrzut(sw, 14, 2.0f, new QuadMesh { Size = new Vector2(0.09f, 0.07f), Material = mOdlamki, Orientation = PlaneMesh.OrientationEnum.Y }, null, 4, 12, new Vector3(0, -9.8f, 0), 1.3f);
            Wyrzut(sw, 18, 0.35f, new QuadMesh { Size = new Vector2(0.12f, 0.12f), Material = mBlysk }, grBlysk, 6, 18, new Vector3(0, -9.8f, 0), 0.8f);   // iskry
        }
        else if (teraz - ostatniPyk > 0.035)   // seria 7,7 mm: najwyżej ~30 „pyk” na sekundę
        {
            ostatniPyk = teraz;
            Graj(GD.Randf() < 0.5f ? pyk : pyk2, lok, Wiz, -2, 0.85f + 0.35f * GD.Randf());
        }
    }

    /// <summary>Zestrzelony myśliwiec wpadł do wody (świat, poziom wody).</summary>
    public void Wpadl(W3 gdzie, W3 poczatek)
    {
        var sw = SamolotWizual.Wek(gdzie - poczatek);
        Graj(plusk, sw, this, 10, 0.6f);
        Graj(wybuch, sw, this, 8, 0.55f);
        Wyrzut(sw + Vector3.Up * 2, 30, 1.0f, new QuadMesh { Size = new Vector2(9f, 9f), Material = Czastki.Mat(Colors.White, true) }, grBlysk, 3, 12, new Vector3(0, 3, 0), 1.3f);
        // dym z płonącej plamy paliwa: kolumna przez ~25 s
        if (aktywnych > 30) return;
        var d = new CpuParticles3D
        {
            Emitting = true, Amount = 120, Lifetime = 9, Explosiveness = 0f, LocalCoords = false, Position = sw,
            Mesh = new QuadMesh { Size = new Vector2(14f, 14f), Material = mDym }, Direction = Vector3.Up, Spread = 15,
            InitialVelocityMin = 3, InitialVelocityMax = 6, Gravity = new Vector3(0, 0.8f, 0), ScaleAmountMin = 0.8f, ScaleAmountMax = 1.2f, ColorRamp = grDym,
            ScaleAmountCurve = Czastki.Rosnie(0.2f), AngleMin = -180, AngleMax = 180, AngularVelocityMin = -15, AngularVelocityMax = 15,
            EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere, EmissionSphereRadius = 4, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        aktywnych++;
        AddChild(d);
        // pali się ~20 s, potem dym się rozwiewa
        GetTree().CreateTimer(20).Timeout += () => { if (IsInstanceValid(d)) d.Emitting = false; };
        GetTree().CreateTimer(30).Timeout += () => { if (IsInstanceValid(d)) { aktywnych--; d.QueueFree(); } };
    }
}
