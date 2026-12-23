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
    Gradient grSmuga = null!, grDym = null!, grBlysk = null!, grOgienWody = null!;
    int aktywnych;
    double ostatniPyk;

    public override void _Ready()
    {
        Model.AddChild(wnetrze);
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
        // odłamki bomb (EfektyWybuchow.cs): strzępy blachy (alfa z tekstury), metal, obracające się w locie
        mOdlamki = new StandardMaterial3D { AlbedoColor = new Color(0.55f, 0.58f, 0.6f), AlbedoTexture = Czastki.Blaszka(), Metallic = 0.8f, Roughness = 0.35f,
            Transparency = BaseMaterial3D.TransparencyEnum.AlphaScissor, AlphaScissorThreshold = 0.5f, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
        // kłąb po trafieniu: kilkanaście cząstek startuje w jednym punkcie, więc pojedyncza musi być rzadka (≤ 0,2) —
        // przy 0,45 nakładały się w nieprzezroczystą czarną kulę
        grDym = Czastki.Grad((0, new Color(0.5f, 0.48f, 0.45f, 0)), (0.12f, new Color(0.42f, 0.4f, 0.38f, 0.2f)), (0.5f, new Color(0.5f, 0.5f, 0.5f, 0.12f)), (1, new Color(0.6f, 0.6f, 0.6f, 0)));
        grSmuga = Czastki.Grad((0, new Color(0.16f, 0.15f, 0.14f, 0.55f)), (0.15f, new Color(0.24f, 0.23f, 0.22f, 0.42f)), (0.5f, new Color(0.4f, 0.4f, 0.4f, 0.18f)), (1, new Color(0.55f, 0.55f, 0.55f, 0)));   // rozciągnięta wzdłuż lotu, więc może być gęstsza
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

    /// <summary>Iskry i odpryski na zewnątrz (świat) i wewnątrz kadłuba (układ modelu).</summary>
    public Odpryski Swiat = null!;
    readonly Odpryski wnetrze = new() { Name = "OdpryskiWnetrze" };

    public void Krok(double dt) => wnetrze.Krok(dt, Mathf.Lerp(0.25f, 0.8f, Mathf.Clamp(Mariner.Gra.Swiat.DzienTeraz, 0, 1)), Vector3.Zero);

    /// <summary>Pocisk myśliwca w naszym samolocie (świat): v pocisku, vNas samolotu. Snop iskier i blaszek odbija się od poszycia zgodnie
    /// z kątem trafienia i leci dalej z prędkością samolotu, aż wyhamuje go powietrze; do środka kadłuba wpada drugi snop wzdłuż toru
    /// pocisku. Siły, liczby i rozmiary zgadnięte.</summary>
    public void TrafilNas(W3 gdzie, W3 v, W3 vNas, byte rodzaj, W3 poczatek)
    {
        var sw = SamolotWizual.Wek(gdzie - poczatek);
        var lok = Wiz.ToLocal(sw);
        var m = Model.ToLocal(sw);   // punkt na poszyciu, układ modelu (+Z do tyłu)
        var b = Model.GlobalBasis.Orthonormalized();
        var k = b.Inverse() * SamolotWizual.Wek((v - vNas).Norm());   // kierunek względem nas, układ modelu
        if (!Wiz.Przebicie(m - k * 0.3f, m + k * 0.3f, out _, out var n)) n = -k;
        var odbicie = k - 2 * k.Dot(n) * n;
        var os = b * (n * 0.7f + odbicie * 0.8f).Normalized();
        var vn = SamolotWizual.Wek(vNas);
        var p = Czastki.Kotwica!.ToLocal(sw);
        bool dzialko = rodzaj == (byte)RodzajBroni.Dzialko20;
        bool kadlub = Mathf.Abs(m.X) < 1.35f && m.Y < 4.3f && m.Z < 22;
        double teraz = Time.GetTicksMsec() / 1000.0;
        var kam = GetViewport().GetCamera3D();
        float odl = kam != null ? kam.GlobalPosition.DistanceTo(sw) : 10;
        Drgania.Trafienie((dzialko ? 1f : 0.16f) / (1 + odl * odl / (dzialko ? 40f : 9f)) + (dzialko ? 0.12f : 0));
        if (dzialko)
        {
            Graj(huk20N ?? huk20, lok, Wiz, 9, (huk20N != null ? 0.7f : 0.9f) + 0.2f * GD.Randf());
            Wyrzut(m + n * 0.1f, true, 5, 0.1f, new QuadMesh { Size = new Vector2(1.1f, 1.1f), Material = mBlysk }, grBlysk, 0, 1, Vector3.Zero, 1f);
            Swiat.Snop(Odpryski.Iskra, 45, p, os, 0.95f, 10, 90, vn, 4, 0.15f, 0.65f, 0.015f, 0.035f);
            Swiat.Snop(Odpryski.Blaszka, 22, p, os, 0.8f, 3, 26, vn, 2.0f, 0.8f, 2.2f, 0.03f, 0.13f);
            // dym wybuchu: wyrwany z samolotu z jego prędkością, po ułamku sekundy stoi w powietrzu, więc rozciąga się w smugę
            Smuga(sw, vn, 16, 1.6f, 1.7f);
            if (kadlub)
            {
                wnetrze.Snop(Odpryski.Iskra, 26, m + k * 0.05f, k, 0.8f, 5, 40, Vector3.Zero, 3, 0.12f, 0.5f, 0.006f, 0.014f);
                wnetrze.Snop(Odpryski.Blaszka, 18, m + k * 0.05f, k, 0.8f, 2, 12, Vector3.Zero, 1.5f, 0.5f, 1.3f, 0.01f, 0.04f);
                Wyrzut(m + k * 0.25f, true, 9, 2.2f, new QuadMesh { Size = new Vector2(1.1f, 1.1f), Material = mDym }, grDym, 1, 4, new Vector3(0, 0.1f, 0), 1f, 0.95f, k, 45, 3);
            }
        }
        else
        {
            Swiat.Snop(Odpryski.Iskra, 13, p, os, 0.6f, 8, 60, vn, 5, 0.1f, 0.4f, 0.01f, 0.022f);
            Swiat.Snop(Odpryski.Blaszka, 5, p, os, 0.7f, 2, 14, vn, 2.5f, 0.5f, 1.3f, 0.015f, 0.05f);
            Smuga(sw, vn, 5, 0.7f, 0.45f);
            if (kadlub)
            {
                wnetrze.Snop(Odpryski.Iskra, 7, m + k * 0.03f, k, 0.45f, 4, 25, Vector3.Zero, 4, 0.08f, 0.3f, 0.004f, 0.009f);
                wnetrze.Snop(Odpryski.Blaszka, 6, m + k * 0.03f, k, 0.5f, 1, 7, Vector3.Zero, 1.5f, 0.4f, 1.0f, 0.004f, 0.014f);   // płatki farby i izolacji
                Wyrzut(m + k * 0.1f, true, 4, 1.0f, new QuadMesh { Size = new Vector2(0.3f, 0.3f), Material = mDym }, grDym, 0.5f, 2, Vector3.Zero, 1f, 0.95f, k, 25, 3);
                if (Wiz.Przebicie(m + k * 0.04f, m + k * 2.5f, out var wy)) wnetrze.Snop(Odpryski.Iskra, 5, wy - k * 0.02f, -k, 0.9f, 3, 14, Vector3.Zero, 4, 0.08f, 0.25f, 0.004f, 0.009f);
            }
            if (teraz - ostatniPyk > 0.035)   // seria 7,7 mm: najwyżej ~30 „pyk” na sekundę
            {
                ostatniPyk = teraz;
                Graj(pykN ?? (GD.Randf() < 0.5f ? pyk : pyk2), lok, Wiz, 3, (pykN != null ? 1.15f : 0.85f) + 0.35f * GD.Randf());
            }
        }
    }

    void Smuga(Vector3 sw, Vector3 vn, int ile, float zycie, float rozmiar)
    {
        float s = vn.Length();
        Wyrzut(sw, false, ile, zycie, new QuadMesh { Size = new Vector2(rozmiar, rozmiar), Material = mDym }, grSmuga, s * 0.1f + 1, s * 0.7f + 3, new Vector3(0, 0.4f, 0), 1f, 0.95f,
            s > 1 ? vn / s : Vector3.Up, s > 1 ? 16 : 180, 160);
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
