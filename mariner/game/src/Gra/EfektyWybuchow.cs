// Wybuchy bomb i torped (2026-12-22), wcześniej jeden słup z okrągłych chmurek.
// W wodzie, w kolejności: biała kopuła rozbryzgu (< 1 s), słup z ostrymi strugami, które wyrzucają gazy, promieniste strugi
// po bokach, opadająca woda i mgła niesiona wiatrem, fala mgły u podstawy, spieniona plama na morzu (ocean.gdshader).
//   Źródło kolejności: „Summary of War Damage to U.S. Submarines” (NavShips 58), p. 15-7: kopuła do 50 stóp i więcej w pierwszej
//   sekundzie lub dwóch, potem pióropusze gazu, z płytkich ładunków bardzo wysokie.
// Torpeda w burcie: kula ognia do wysokości masztów, zaraz po niej gejzer wody (raport o uszkodzeniu USS Canberra, nr 54, p. 15).
// Bomba w okręcie: błysk, kula ognia, odłamki, czarny dym. Pożar trzyma się kadłuba, płynie i tonie razem z nim.
// Komory amunicyjne okrętu (WybMagazyn): dwa wybuchy, wysoka kula ognia, słup wody, grzyb czarnego dymu; wzór ogólny, bez zdjęcia Maikaze.
// Zgadnięte: wysokości słupów (bomba 500 lb 45 m, torpeda 55 m), czasy, liczba strug, barwy, jasność błysku, czas pożaru.
using System;
using System.Collections.Generic;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class EfektyWalki
{
    public Okrety? Okrety;
    /// <summary>Spieniona plama na oceanie (świat, promień m).</summary>
    public Action<W3, float>? Piana;

    const float WysBomba = 45, WysTorpeda = 55, WysPlusk = 11;   // wysokość słupa [m]
    const float Opor = 4;                                          // hamowanie wody w powietrzu [m/s²]
    const double PredkoscDzwieku = 343;
    const int MaxEmiterow = 90;

    static ShaderMaterial? mStruga;
    static readonly Color Woda = new(0.86f, 0.9f, 0.93f);
    readonly AudioStreamPlayer3D?[] glosyWyb = new AudioStreamPlayer3D?[6];
    int nrGlosuWyb;

    sealed class Pozar { public Node3D Okret = null!; public Vector3 Lok; public Slad Dym = null!, Ogien = null!; public OmniLight3D Swiatlo = null!; public double T; }
    readonly List<Pozar> pozary = new();
    const double PozarTrwa = 180;

    /// <summary>Zrzut i wybuchy uzbrojenia (Sim/SystemyUzbrojenie.cs, rodzaj Systemy.Wyb…). dzwiek = false: kolejna bomba tej samej salwy.</summary>
    public void Wybuch(W3 gdzie, int rodzaj, W3 poczatek, W3 pozSam, bool dzwiek = true)
    {
        var sw = SamolotWizual.Wek(gdzie - poczatek);
        if (dzwiek) DzwiekWybuchu(sw, rodzaj, (gdzie - pozSam).Dl);
        switch (rodzaj)
        {
            case Systemy.WybPlusk:   // torpeda albo bomba wchodzi w wodę bez wybuchu
                SlupWody(sw, WysPlusk, 0.35f);
                Piana?.Invoke(gdzie, 6);
                break;
            case Systemy.WybBombaWoda:
                Blysk(sw + Vector3.Up * 2, 2, 120);
                SlupWody(sw, WysBomba, 1);
                Piana?.Invoke(gdzie, 24);
                break;
            case Systemy.WybBombaCel:
                var poklad = sw + Vector3.Up * 6;
                Blysk(poklad + Vector3.Up * 3, 10, 400);
                OgienWybuchu(poklad, 5, 9, 4, 14);
                DymWybuchu(poklad);
                Odlamki(poklad, 36);
                Zapal(rodzaj, sw);
                break;
            case Systemy.WybMagazyn:
                Magazyn(sw, (gdzie - pozSam).Dl);
                Piana?.Invoke(gdzie, 40);
                Zapal(rodzaj, sw);
                break;
            default:   // torpeda w burcie okrętu albo tendra
                Blysk(sw + Vector3.Up * 4, 8, 400);
                OgienWybuchu(sw + Vector3.Up * 4, 4, 9, 12, 26);
                Odlamki(sw + Vector3.Up * 4, 18);
                Pozniej(0.2, () => SlupWody(sw, WysTorpeda, 1.15f));
                Piana?.Invoke(gdzie, 28);
                Zapal(rodzaj, sw);
                break;
        }
    }

    void Magazyn(Vector3 sw, double odl)
    {
        var lok = (Czastki.Kotwica ?? this).ToLocal(sw);
        void Raz(float skala)
        {
            var tu = (Czastki.Kotwica ?? this).ToGlobal(lok) + Vector3.Up * 7;
            Blysk(tu + Vector3.Up * 12, 16 * skala, 1500);
            OgienWybuchu(tu, 9 * skala, 32 * skala, 4, 40 * skala);
            Odlamki(tu, (int)(50 * skala));
            // słup dymu od pokładu w górę i gęsta głowa na nim: duże, zachodzące na siebie kłęby
            var gr = Czastki.Grad((0, new Color(0.12f, 0.08f, 0.05f, 0)), (0.03f, new Color(0.07f, 0.055f, 0.045f, 0.8f)), (0.5f, new Color(0.08f, 0.08f, 0.08f, 0.5f)), (1, new Color(0.18f, 0.18f, 0.18f, 0)));
            void Dym(int ile, float kw, float v0, float v1, float rozrzut, float r)
            {
                var d = Emiter(tu, ile, 24, new Vector2(kw, kw) * skala, mDym, gr, v0 * skala, v1 * skala, rozrzut, 0.45f, new Vector3(0, 0.5f, 0) + WiatrNiesie() * 0.03f, 0.95f, 0.45f, 2);
                if (d == null) return;
                d.EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere; d.EmissionSphereRadius = r; Czastki.Obrot(d, 14);
                d.DampingMin = d.DampingMax = 9; d.VisibilityAabb = new Aabb(new Vector3(-250, -30, -250), new Vector3(500, 500, 500));
            }
            Dym(110, 38, 2, 42, 6, 6); Dym(60, 62, 40, 52, 11, 12);
        }
        Raz(0.7f);
        Pozniej(0.9, () => { Raz(1.15f); SlupWody((Czastki.Kotwica ?? this).ToGlobal(lok), 60, 1.2f); });
        if (odl < 2500) Pozniej(Math.Max(0.05, odl / PredkoscDzwieku), () => Drgania.Trafienie(1.2f * (float)(1 - odl / 2500)));
    }

    /// <summary>Po czasie gry (pauza go zatrzymuje); miejsce trzeba przeliczać z kotwicy, bo początek układu mógł się przesunąć.</summary>
    void Pozniej(double s, Action co) => GetTree().CreateTimer(s, false).Timeout += () => { if (IsInstanceValid(this) && IsInsideTree()) co(); };

    void DzwiekWybuchu(Vector3 sw, int rodzaj, double odl)
    {
        var k = Czastki.Kotwica ?? this;
        var lok = k.ToLocal(sw);
        // dźwięk dochodzi po czasie: błysk i słup widać od razu, huk z 1 km słychać po 3 s
        Pozniej(Math.Max(0.02, odl / PredkoscDzwieku), () =>
        {
            void G(AudioStream st, float db, float pitch, float zasieg, float jedn)
            {
                int i = nrGlosuWyb++ % glosyWyb.Length;
                var g = glosyWyb[i];
                if (g == null || !IsInstanceValid(g)) { glosyWyb[i] = g = new AudioStreamPlayer3D { Bus = Ustawienia.SzynaEfekty }; k.AddChild(g); }
                g.Stream = st; g.Position = lok; g.VolumeDb = db; g.PitchScale = pitch; g.MaxDistance = zasieg; g.UnitSize = jedn;
                g.Play();
            }
            bool blisko = odl < 900;
            if (rodzaj == Systemy.WybMagazyn && Losowy(ref magazyn, "magazyn") is AudioStream mg) { G(mg, blisko ? 12 : 16, 1, 14000, blisko ? 80 : 260); return; }
            if (rodzaj == Systemy.WybPlusk) { G(woda1N ?? pluskN ?? plusk, 6, 0.9f, 1500, 20); return; }
            // w wodzie: nagranie z głuchym hukiem i opadającym słupem wody (2026-12-20)
            if (torpedaN != null && rodzaj != Systemy.WybBombaCel) { G(torpedaN, blisko ? 14 : 18, 0.95f + 0.1f * GD.Randf(), 9000, blisko ? 60 : 200); return; }
            if (blisko) G(wybuchN ?? wybuch, 14, 0.8f + 0.15f * GD.Randf(), 6000, 60);
            else G(dalekiN ?? wybuchN ?? wybuch, 16, 0.9f, 9000, 200);
            if (pluskN != null && rodzaj != Systemy.WybBombaCel) G(pluskN, 10, 0.8f, 4000, 60);
        });
    }

    CpuParticles3D? Emiter(Vector3 sw, int ile, float zycie, Vector2 rozm, Material mat, Gradient gr, float vMin, float vMax, float rozrzut, float opor,
        Vector3? grawit = null, float wybuch = 0.96f, float rosnie = 0.3f, float warstwa = 0)
    {
        if (aktywnych > MaxEmiterow) return null;
        var p = new CpuParticles3D
        {
            Emitting = true, OneShot = true, Amount = ile, Lifetime = zycie, Explosiveness = wybuch, Mesh = new QuadMesh { Size = rozm, Material = mat },
            Direction = Vector3.Up, Spread = rozrzut, InitialVelocityMin = vMin, InitialVelocityMax = vMax, Gravity = grawit ?? new Vector3(0, -9.8f, 0),
            DampingMin = opor * 0.8f, DampingMax = opor * 1.2f, ScaleAmountMin = 0.65f, ScaleAmountMax = 1.1f, ColorRamp = gr,
            ScaleAmountCurve = Czastki.Rosnie(rosnie), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, SortingOffset = warstwa,
            DrawOrder = CpuParticles3D.DrawOrderEnum.ViewDepth, VisibilityAabb = new Aabb(new Vector3(-120, -30, -120), new Vector3(240, 180, 240)),
        };
        aktywnych++;
        Czastki.WKotwicy(p, sw);
        p.Finished += () => { aktywnych--; p.QueueFree(); };
        return p;
    }

    static Gradient Zanik(Color c, float a, float wejscie, float trzyma) =>
        Czastki.Grad((0, new Color(c, 0)), (wejscie, new Color(c, a)), (trzyma, new Color(c, a * 0.7f)), (1, new Color(c, 0)));

    /// <summary>Wiatr przy wodzie [m/s], kierunek niesienia mgły.</summary>
    static Vector3 WiatrNiesie()
    {
        double k = Pogoda.WiatrZ * Math.PI / 180, v = Pogoda.WiatrKt * 0.514;
        return new Vector3((float)(-Math.Sin(k) * v), 0, (float)(Math.Cos(k) * v));
    }

    /// <summary>Słup wody wysokości h [m]; gest = gęstość (1 = bomba 500 lb, 0,35 = plusk).</summary>
    void SlupWody(Vector3 sw, float h, float gest)
    {
        float m = h / 45f, v = Mathf.Sqrt(2 * (9.8f + Opor) * h), wGore = v / (9.8f + Opor);
        float zycie = 2.15f * wGore;
        int N(int n) => Math.Max(6, (int)(n * gest));
        mStruga ??= MatStruga();
        var wiatr = WiatrNiesie();
        bool duzy = h > 20;
        // kopuła rozbryzgu
        Emiter(sw, N(40), 0.5f * zycie, new Vector2(6, 6) * m, mDym, Zanik(Woda, 0.6f, 0.04f, 0.4f), 0.25f * v, 0.55f * v, 75, 12, rosnie: 0.4f, warstwa: 1);
        // rdzeń: prędkości od zera do pełnej, więc słup jest ciągły od wody do wierzchołka
        var rdzen = Emiter(sw, N(170), zycie, new Vector2(10, 10) * m, mDym, Zanik(Woda, 0.8f, 0.03f, 0.55f), 0.1f * v, 0.92f * v, 8, Opor, rosnie: 0.5f, warstwa: 2);
        if (rdzen != null) { rdzen.EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere; rdzen.EmissionSphereRadius = 3.5f * m; }
        // strugi: wydłużone wzdłuż ruchu, wierzchołek słupa jest postrzępiony
        Strugi(sw, N(90), zycie, new Vector2(3.4f, 15) * m, 0.4f * v, 1.05f * v, 13, 3);
        Strugi(sw, N(56), 0.75f * zycie, new Vector2(2.2f, 10) * m, 0.35f * v, 0.72f * v, 42, 4);
        if (!duzy) return;
        // ciemniejsze gazy wybuchu w środku słupa, tylko przez pierwszą sekundę
        Emiter(sw + Vector3.Up * 2, 14, 1.6f, new Vector2(7, 7) * m, mDym, Zanik(new Color(0.32f, 0.32f, 0.32f), 0.35f, 0.05f, 0.4f), 0.2f * v, 0.6f * v, 14, 8, warstwa: 5);
        var lok = (Czastki.Kotwica ?? this).ToLocal(sw);
        // opadająca woda i mgła niesiona wiatrem
        Pozniej(0.7f * wGore, () =>
        {
            var tu = (Czastki.Kotwica ?? this).ToGlobal(lok);
            var mgla = Emiter(tu + Vector3.Up * 0.42f * h, 34, 7, new Vector2(15, 15) * m, mDym, Zanik(Woda, 0.2f, 0.2f, 0.5f), 0, 2, 180, 0.3f, new Vector3(wiatr.X * 0.22f, -1.5f, wiatr.Z * 0.22f), 0.6f, 0.5f, 0);
            if (mgla != null) { mgla.EmissionShape = CpuParticles3D.EmissionShapeEnum.Box; mgla.EmissionBoxExtents = new Vector3(5 * m, 0.38f * h, 5 * m); }
        });
        // słup wali się z powrotem: fala mgły rozchodzi się po wodzie
        Pozniej(1.35f * wGore, () =>
        {
            var tu = (Czastki.Kotwica ?? this).ToGlobal(lok);
            var fala = Emiter(tu + Vector3.Up * 1.5f, 48, 5.5f, new Vector2(9, 9) * m, mDym, Zanik(Woda, 0.32f, 0.12f, 0.45f), 5, 11, 180, 1.6f, new Vector3(wiatr.X * 0.12f, 0.15f, wiatr.Z * 0.12f), 0.75f, 0.4f, 1);
            if (fala != null) { fala.Direction = Vector3.Right; fala.Flatness = 0.93f; fala.EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere; fala.EmissionSphereRadius = 4 * m; }
        });
    }

    void Strugi(Vector3 sw, int ile, float zycie, Vector2 rozm, float vMin, float vMax, float rozrzut, float warstwa)
    {
        var p = Emiter(sw, ile, zycie, rozm, mStruga!, Zanik(Woda, 0.85f, 0.03f, 0.55f), vMin, vMax, rozrzut, Opor, rosnie: 0.45f, warstwa: warstwa);
        if (p == null) return;
        p.ParticleFlagAlignY = true;
        p.AnimOffsetMin = 0; p.AnimOffsetMax = 1;
    }

    /// <summary>Kula ognia: pęcznieje szybko, gaśnie w czarny dym (mKula, grOgienWody).</summary>
    void OgienWybuchu(Vector3 sw, float r, float kwadrat, float vMin, float vMax)
    {
        var p = Emiter(sw, 70, 2.6f, new Vector2(kwadrat, kwadrat), mKula, grOgienWody, vMin, vMax, 45, 9, new Vector3(0, 3, 0), 0.97f, 0.45f, 6);
        if (p == null) return;
        p.EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere; p.EmissionSphereRadius = r;
        Czastki.Obrot(p, 40);
    }

    void DymWybuchu(Vector3 sw)
    {
        var p = Emiter(sw, 60, 7, new Vector2(20, 20), mDym, Czastki.Grad((0, new Color(0.1f, 0.09f, 0.08f, 0)), (0.05f, new Color(0.07f, 0.065f, 0.06f, 0.7f)), (0.5f, new Color(0.1f, 0.1f, 0.1f, 0.4f)), (1, new Color(0.18f, 0.18f, 0.18f, 0))),
            5, 26, 60, 7, new Vector3(0, 0.6f, 0) + WiatrNiesie() * 0.15f, 0.95f, 0.5f, 2);
        if (p != null) Czastki.Obrot(p, 25);
    }

    /// <summary>Kawałki pokładu i burt po torze balistycznym.</summary>
    void Odlamki(Vector3 sw, int ile)
    {
        var p = Emiter(sw, ile, 5, new Vector2(1.1f, 0.8f), mOdlamki, Czastki.Grad((0, new Color(0.25f, 0.24f, 0.23f)), (1, new Color(0.25f, 0.24f, 0.23f))), 14, 38, 55, 1.5f, warstwa: 7);
        if (p == null) return;
        ((QuadMesh)p.Mesh).Orientation = PlaneMesh.OrientationEnum.Y;
        p.ScaleAmountCurve = null; p.ScaleAmountMin = 0.25f;
        p.ParticleFlagRotateY = true; p.AngleMin = -180; p.AngleMax = 180; p.AngularVelocityMin = -500; p.AngularVelocityMax = 500;
    }

    /// <summary>Błysk wybuchu: światło na wodzie i okręcie, zanika w ok. 0,3 s (w nocy oświetla okolicę).</summary>
    void Blysk(Vector3 sw, float energia, float zasieg)
    {
        var k = Czastki.Kotwica ?? this;
        var l = new OmniLight3D { LightColor = new Color(1, 0.72f, 0.4f), LightEnergy = energia, OmniRange = zasieg, OmniAttenuation = 1.2f, ShadowEnabled = false };
        k.AddChild(l);
        l.Position = k.ToLocal(sw);
        var t = l.CreateTween();
        t.TweenProperty(l, "light_energy", 0.0, 0.35).SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Quad);
        t.TweenCallback(Callable.From(l.QueueFree));
    }

    /// <summary>Pożar na trafionym okręcie: płomienie i czarny dym wychodzą z miejsca trafienia i płyną razem z kadłubem.</summary>
    void Zapal(int rodzaj, Vector3 sw)
    {
        var okret = rodzaj == Systemy.WybTorpedaTender ? Okrety?.Tender : Okrety?.Cel;
        if (okret == null) return;
        var lok = okret.ToLocal(sw);
        lok = new Vector3(lok.X * 0.5f, 6, lok.Z);
        foreach (var s in pozary) if (s.Okret == okret && s.Lok.DistanceTo(lok) < 12) { s.T = 0; return; }   // kolejne trafienie w to samo miejsce
        if (pozary.Count >= 3) return;
        var w = WiatrNiesie();
        CpuParticles3D P(int ile, float zycie, float kw, Material mat, Gradient gr, float v0, float v1, Vector3 g, float rosnie) => new()
        {
            Emitting = true, Amount = ile, Lifetime = zycie, Explosiveness = 0, Mesh = new QuadMesh { Size = new Vector2(kw, kw), Material = mat }, Spread = 12,
            InitialVelocityMin = v0, InitialVelocityMax = v1, Gravity = g, ScaleAmountMin = 0.7f, ScaleAmountMax = 1.3f, ColorRamp = gr, ScaleAmountCurve = Czastki.Rosnie(rosnie),
            AnimOffsetMax = 1, AngleMin = -180, AngleMax = 180, AngularVelocityMin = -12, AngularVelocityMax = 12, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            DrawOrder = CpuParticles3D.DrawOrderEnum.ViewDepth,
        };
        var dym = new Slad(P(230, 15, 24, mDym, Czastki.Grad((0, new Color(0.08f, 0.07f, 0.06f, 0)), (0.05f, new Color(0.045f, 0.04f, 0.037f, 0.6f)), (0.5f, new Color(0.09f, 0.09f, 0.09f, 0.35f)), (1, new Color(0.16f, 0.16f, 0.17f, 0))), 4, 8, new Vector3(w.X * 0.09f, 0.35f, w.Z * 0.09f), 0.42f));
        var ogien = new Slad(P(46, 1.3f, 5.5f, mKula, grOgienWody, 3, 7, new Vector3(w.X * 0.2f, 2, w.Z * 0.2f), 0.6f));
        dym.P.CustomAabb = ogien.P.CustomAabb = default;
        var l = new OmniLight3D { LightColor = new Color(1, 0.55f, 0.22f), OmniRange = 70, OmniAttenuation = 1.3f, ShadowEnabled = false, LightEnergy = 0, Position = lok + Vector3.Up * 5 };
        okret.AddChild(l);
        pozary.Add(new Pozar { Okret = okret, Lok = lok, Dym = dym, Ogien = ogien, Swiatlo = l });
    }

    public override void _Process(double dt)
    {
        for (int i = pozary.Count - 1; i >= 0; i--)
        {
            var p = pozary[i];
            p.T += dt;
            bool nadWoda = p.Okret.Visible && p.Okret.ToGlobal(p.Lok).Y - SamolotWizual.Wek(W3.Zero).Y > 0.5f;
            bool pali = nadWoda && p.T < PozarTrwa;
            p.Dym.P.Emitting = p.Ogien.P.Emitting = pali;
            if (pali)
            {
                p.Dym.Krok(p.Okret, p.Lok, new Vector3(3, 1, 6), Vector3.Up);
                p.Ogien.Krok(p.Okret, p.Lok, new Vector3(2.5f, 0.5f, 5), Vector3.Up);
                p.Dym.P.Direction = p.Ogien.P.Direction = Vector3.Up;
                p.Swiatlo.LightEnergy = 2.5f + 1.2f * Mathf.Sin((float)p.T * 13) * Mathf.Sin((float)p.T * 7.3f);
                continue;
            }
            p.Swiatlo.LightEnergy = 0;
            if (p.T < PozarTrwa) p.T = PozarTrwa;       // zatonął: od teraz dym tylko się rozwiewa
            if (p.T < PozarTrwa + 20) continue;
            p.Dym.P.QueueFree(); p.Ogien.P.QueueFree(); p.Swiatlo.QueueFree();
            pozary.RemoveAt(i);
        }
    }

    /// <summary>Struga wody: wstęga wzdłuż ruchu cząstki (oś Y, ParticleFlagAlignY), zwężona na obu końcach, rozrywana szumem
    /// na krople, gdy opada. Oświetlona słońcem jak walec, więc w nocy jest ciemna.</summary>
    static ShaderMaterial MatStruga()
    {
        var m = new ShaderMaterial { Shader = new Shader { Code = KodStrugi } };
        m.SetShaderParameter("szum", Czastki.Szum());
        return m;
    }

    const string KodStrugi = """
shader_type spatial;
render_mode cull_disabled, depth_draw_never, shadows_disabled, specular_disabled, diffuse_lambert_wrap;
uniform sampler2D szum : filter_linear_mipmap, repeat_enable;
varying vec3 bok;
varying vec3 przod;
varying float ziarno;
varying float wiek;
void vertex() {
    vec3 y = MODEL_MATRIX[1].xyz;
    float sx = length(MODEL_MATRIX[0].xyz);
    vec3 o = MODEL_MATRIX[3].xyz;
    przod = normalize(INV_VIEW_MATRIX[3].xyz - o);
    vec3 yn = normalize(y);
    vec3 x = cross(yn, przod);
    x = length(x) < 1e-3 ? INV_VIEW_MATRIX[0].xyz : normalize(x);
    bok = x;
    ziarno = INSTANCE_CUSTOM.z;
    wiek = INSTANCE_CUSTOM.y;
    MODELVIEW_MATRIX = VIEW_MATRIX;
    VERTEX = o + x * VERTEX.x * sx + y * VERTEX.y;
    NORMAL = przod;
}
void fragment() {
    float u = UV.x * 2.0 - 1.0, v = UV.y * 2.0 - 1.0;
    float n = texture(szum, vec2(UV.x * 0.35, UV.y * 0.9) + ziarno * vec2(3.17, 5.71)).r;
    float d = texture(szum, vec2(UV.x * 1.3, UV.y * 2.6) + ziarno * vec2(7.31, 1.93)).r;
    float szer = (1.0 - v * v) * (0.55 + 0.9 * (n - 0.3));
    float a = 1.0 - smoothstep(szer * 0.3, max(szer, 0.02), abs(u));
    a *= mix(1.0, smoothstep(0.35, 0.65, d), clamp(0.35 + wiek, 0.0, 1.0));
    a *= 1.0 - smoothstep(0.75, 1.0, max(abs(u), abs(v)));
    vec3 nw = normalize(bok * u * 0.9 + przod * sqrt(max(0.05, 1.0 - u * u)) + vec3(0.0, 0.35, 0.0));
    NORMAL = normalize((VIEW_MATRIX * vec4(nw, 0.0)).xyz);
    ALBEDO = COLOR.rgb * (0.85 + 0.3 * n);
    ROUGHNESS = 1.0;
    ALPHA = clamp(a * COLOR.a * smoothstep(0.1, 1.5, -VERTEX.z), 0.0, 1.0);
}
""";
}
