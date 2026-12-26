// Efekty walki (2026-12-14): trafienia wroga w nasz samolot, dla każdego rodzaju pocisku inne (OpisTrafienia, 2026-12-24): dźwięk
// przypięty do samolotu w miejscu trafienia, błysk, pył, strzępy poszycia, dym, szarpnięcie kamery; dźwięk naszych trafień we wroga;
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
    readonly AudioStreamPlayer3D[] glosy = new AudioStreamPlayer3D[16];
    int nrGlosu;
    AudioStreamWav pyk = null!, pyk2 = null!, huk20 = null!, plusk = null!, wybuch = null!;
    AudioStream? huk20N, wybuchN, pluskN, dalekiN, woda1N, torpedaN;
    StandardMaterial3D mBlysk = null!, mOdlamki = null!;
    ShaderMaterial mDym = null!, mKula = null!;
    Gradient grBlysk = null!, grOgienWody = null!;
    int aktywnych;
    double ostatniPyk;

    public override void _Ready()
    {
        Model.AddChild(wnetrze);
        foreach (var o in new[] { op77, op132, op20, op25 })
        {
            o.Pula = new BlyskLufy[o.Swiatlo > 0 ? 9 : 5];
            for (int i = 0; i < o.Pula.Length; i++) o.Pula[i] = new BlyskLufy(Model, 0, o.Blysk / 1.3f, o.CzasBlysku, 0.003f);
        }
        pyk = WrogWizual.Dzwiek(Synteza.Uderzenie(false, 31), false);
        pyk2 = WrogWizual.Dzwiek(Synteza.Uderzenie(false, 37), false);
        huk20 = WrogWizual.Dzwiek(Synteza.Uderzenie(true, 33), false);
        plusk = WrogWizual.Dzwiek(Synteza.Plusk(61), false);
        wybuch = WrogWizual.Dzwiek(Synteza.Uderzenie(true, 35), false);
        // 2026-12-19: nagrania z biblioteki zamiast syntezy (jeśli są)
        static AudioStream? N(string n) { var p = $"res://assets/audio/biblioteka/{n}.ogg"; return ResourceLoader.Exists(p) ? GD.Load<AudioStream>(p) : null; }
        if (N("trafienie") is AudioStream tr) huk20N = tr;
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
        grOgienWody = Czastki.Grad((0, new Color(1, 0.6f, 0.2f, 0)), (0.04f, new Color(1, 0.42f, 0.09f, 0.85f)), (0.3f, new Color(0.75f, 0.2f, 0.03f, 0.7f)), (0.55f, new Color(0.12f, 0.04f, 0.02f, 0.55f)), (0.75f, new Color(0.04f, 0.035f, 0.03f, 0.4f)), (1, new Color(0.05f, 0.05f, 0.05f, 0)));
        grBlysk = Czastki.Grad((0, new Color(1, 0.97f, 0.85f, 1)), (0.35f, new Color(1, 0.65f, 0.2f, 0.9f)), (1, new Color(0.6f, 0.15f, 0.02f, 0)));
    }

    void Graj(AudioStream st, Vector3 poz, Node3D rodzic, float db, float pitch, float zasieg = 400, float jedn = 6, float maxDb = 8)
    {
        var g = glosy[nrGlosu++ % glosy.Length];
        g.MaxDistance = zasieg; g.UnitSize = jedn;
        if (g.GetParent() != rodzic) { g.GetParent()?.RemoveChild(g); rodzic.AddChild(g); }
        g.Stream = st; g.Position = poz; g.VolumeDb = db; g.MaxDb = Math.Max(8, maxDb); g.PitchScale = pitch;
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

    /// <summary>Odpryski, pył i dym na zewnątrz (świat) i wewnątrz kadłuba (układ modelu).</summary>
    public Odpryski Swiat = null!;
    readonly Odpryski wnetrze = new() { Name = "OdpryskiWnetrze" };

    public void Krok(double dt)
    {
        foreach (var o in new[] { op77, op132, op20, op25 }) foreach (var bl in o.Pula) bl.Krok(dt);
        wnetrze.Krok(dt, Mathf.Lerp(0.25f, 0.8f, Mathf.Clamp(Mariner.Gra.Swiat.DzienTeraz, 0, 1)), Vector3.Zero);
    }

    /// <summary>Odbiór trafienia w nasz samolot, osobny dla każdego rodzaju pocisku. Tylko obraz, dźwięk i szarpnięcie kamery; szkody liczy
    /// Sim (Bronie.Skutek). Poszycie to dural: nie iskrzy, tylko pyli farbą i rwie się w strzępy; błysk, ogień i ciemny dym daje dopiero
    /// ładunek wybuchowy 20 i 25 mm. Wstrzas = siła tuż obok, Zasieg = m, na których spada do połowy, WstrzasStaly czuć w całym samolocie.
    /// Rozmiary w m, prędkości w m/s, W… = wewnątrz kadłuba. Wszystkie liczby zgadnięte, stopniowane wg masy i ładunku pocisku.</summary>
    sealed record OpisTrafienia(string Dzwiek, float Db, float Wstrzas, float Zasieg, float WstrzasStaly)
    {
        public float Blysk, CzasBlysku = 0.03f, Swiatlo;
        public int Okruchy, Blaszki, WBlaszki;
        public float VBlaszek, RozmBlaszek, WRozmBlaszek;
        public int Pyl, Dym, WPyl, WDym;
        public float RozmPylu, RozmDymu, WRozm;
        public BlyskLufy[] Pula = Array.Empty<BlyskLufy>(); public int Nr;
    }

    readonly OpisTrafienia
        op77 = new("km77", 5, 0.2f, 3.5f, 0) { Blysk = 0.22f, Okruchy = 1, Blaszki = 6, VBlaszek = 13, RozmBlaszek = 0.05f, Pyl = 12, RozmPylu = 0.13f, WBlaszki = 6, WRozmBlaszek = 0.016f, WPyl = 4, WRozm = 0.07f },
        // 13,2 mm: bez wybuchu, ale cięższy pocisk: szerszy kłąb pyłu, większe strzępy, łupnięcie wyraźnie mocniejsze niż 7,7 mm
        op132 = new("km132", 9, 0.5f, 5f, 0.05f) { Blysk = 0.45f, Okruchy = 3, Blaszki = 13, VBlaszek = 19, RozmBlaszek = 0.1f, Pyl = 18, RozmPylu = 0.24f, WBlaszki = 12, WRozmBlaszek = 0.03f, WPyl = 7, WRozm = 0.13f },
        op20 = new("dzialko20", 12, 1f, 7.5f, 0.25f) { Blysk = 1.7f, CzasBlysku = 0.05f, Swiatlo = 2.5f, Okruchy = 9, Blaszki = 28, VBlaszek = 28, RozmBlaszek = 0.17f, Pyl = 16, RozmPylu = 0.4f, Dym = 12, RozmDymu = 0.5f, WBlaszki = 20, WRozmBlaszek = 0.05f, WPyl = 5, WDym = 9, WRozm = 0.24f },
        // 25 mm: większy błysk rozświetlający poszycie, ciężkie strzępy, duży ciemny kłąb, szarpie całym samolotem
        op25 = new("dzialko25", 14, 1.4f, 10f, 0.45f) { Blysk = 2.8f, CzasBlysku = 0.07f, Swiatlo = 5f, Okruchy = 14, Blaszki = 46, VBlaszek = 36, RozmBlaszek = 0.28f, Pyl = 22, RozmPylu = 0.6f, Dym = 20, RozmDymu = 0.8f, WBlaszki = 34, WRozmBlaszek = 0.08f, WPyl = 7, WDym = 16, WRozm = 0.34f },
        // odłamek 127 mm: poszarpany i wolniejszy, bez błysku, odłupuje farbę i strzępy szeroko
        opOdl = new("odlamek", 6, 0.15f, 3.5f, 0) { Blaszki = 10, VBlaszek = 10, RozmBlaszek = 0.08f, Pyl = 12, RozmPylu = 0.17f, WBlaszki = 9, WRozmBlaszek = 0.024f, WPyl = 4, WRozm = 0.09f };
    OpisTrafienia Opis(RodzajBroni r) => r switch { RodzajBroni.Dzialko20 => op20, RodzajBroni.Dzialko25 => op25, RodzajBroni.Km132 => op132, RodzajBroni.Odlamek => opOdl, _ => op77 };

    // osobne nagrania na rodzaj pocisku (tools/audio/trafienia_elevenlabs.py); bez plików zostaje dawna synteza
    readonly System.Collections.Generic.Dictionary<string, AudioStream[]> trafDzwieki = new();
    AudioStream TrafDzwiek(string n, AudioStream zapas)
    {
        if (!trafDzwieki.TryGetValue(n, out var l))
        {
            var pliki = new System.Collections.Generic.List<AudioStream>();
            for (int i = 0; i < 3; i++) { var p = $"res://assets/audio/trafienia/{n}_{i}.ogg"; if (ResourceLoader.Exists(p)) pliki.Add(GD.Load<AudioStream>(p)); }
            trafDzwieki[n] = l = pliki.ToArray();
        }
        return l.Length > 0 ? l[GD.Randi() % l.Length] : zapas;
    }

    /// <summary>Pocisk wroga w naszym samolocie (świat): v pocisku, vNas samolotu. Pył, dym i strzępy odbijają się od poszycia
    /// zgodnie z kątem trafienia i lecą dalej z prędkością samolotu, aż wyhamuje je powietrze; do środka kadłuba wpada druga porcja wzdłuż
    /// toru pocisku. Siły, liczby i rozmiary: OpisTrafienia.</summary>
    public void TrafilNas(W3 gdzie, W3 v, W3 vNas, byte rodzaj, W3 poczatek)
    {
        var sw = SamolotWizual.Wek(gdzie - poczatek);
        Uderzenie(sw, Model.GlobalBasis.Orthonormalized().Inverse() * SamolotWizual.Wek((v - vNas).Norm()), SamolotWizual.Wek(vNas), (RodzajBroni)rodzaj);
    }

    /// <summary>Odłamek granatu 127 mm przebił poszycie w m, lecąc w kierunku k (układ modelu). Host wie to od razu, klient z listy dziur.</summary>
    public void OdlamekTrafil(Vector3 m, Vector3 k, W3 vNas) => Uderzenie(Model.ToGlobal(m), k, SamolotWizual.Wek(vNas), RodzajBroni.Odlamek);

    double ostatniaSzyba;
    /// <summary>sw = miejsce (świat sceny), k = kierunek lotu względem nas (układ modelu), vn = prędkość samolotu.</summary>
    void Uderzenie(Vector3 sw, Vector3 k, Vector3 vn, RodzajBroni rodzaj)
    {
        var o = Opis(rodzaj);
        var lok = Wiz.ToLocal(sw);
        var m = Model.ToLocal(sw);   // punkt na poszyciu, układ modelu (+Z do tyłu)
        bool szyba = Wiz.PrzebicieLubSzyba(m - k * 0.3f, m + k * 0.3f, false, out _, out var szklo) && szklo != null;
        Vector3 n;
        if (szyba) n = szklo!.Value.N; else if (!Wiz.Przebicie(m - k * 0.3f, m + k * 0.3f, out _, out n)) n = -k;
        var odbicie = k - 2 * k.Dot(n) * n;
        var obrot = Model.GlobalBasis.Orthonormalized();
        var os = obrot * (n * 0.8f + odbicie * 0.6f).Normalized();
        var p = Czastki.Kotwica!.ToLocal(sw);
        bool wybucha = rodzaj is RodzajBroni.Dzialko20 or RodzajBroni.Dzialko25;
        bool kadlub = Mathf.Abs(m.X) < 1.35f && m.Y < 4.3f && m.Z < 22;
        double teraz = Time.GetTicksMsec() / 1000.0;
        var kam = GetViewport().GetCamera3D();
        float odl = kam != null ? kam.GlobalPosition.DistanceTo(sw) : 10;
        Drgania.Trafienie(o.Wstrzas / (1 + odl * odl / (o.Zasieg * o.Zasieg)) + o.WstrzasStaly, k);
        void Rozblysk(Vector3 gdzie) => o.Pula[o.Nr++ % o.Pula.Length].Strzal(gdzie, n);
        if (o.Blysk > 0)
        {
            Rozblysk(m + n * o.Blysk * 0.12f);
            if (wybucha) { Rozblysk(m + n * o.Blysk * 0.3f); if (kadlub) Rozblysk(m + k * 0.35f); }   // wybucha tuż za poszyciem: widać z obu stron
        }
        if (o.Swiatlo > 0) Blysk(sw + obrot * n * 0.5f, o.Swiatlo, 7 + 2 * o.Swiatlo);
        // na zewnątrz: pył farby i duralu odbity od blachy, dym ładunku, strzępy poszycia; wszystko zaraz zrywa opływ
        Swiat.Kleby(o.Pyl, p, os, 0.7f, wybucha ? 20 : 8, vn, 4.5f, wybucha ? 0.75f : 0.45f, o.RozmPylu, 0.6f, 0.42f);
        Swiat.Kleby(o.Dym, p, os, 0.9f, 20, vn, 4f, 1.3f, o.RozmDymu, 0.13f, 0.7f);
        if (!szyba) Swiat.Snop(Odpryski.Blaszka, o.Blaszki, p, os, wybucha ? 0.8f : 0.7f, 2, o.VBlaszek, vn, wybucha ? 1.8f : 2.5f, wybucha ? 0.8f : 0.5f, wybucha ? 2.2f : 1.3f, o.RozmBlaszek * 0.2f, o.RozmBlaszek);
        Swiat.Snop(Odpryski.Okruch, o.Okruchy, p, os, 1f, 15, 70, vn, 6, 0.05f, 0.16f, 0.012f, 0.03f);
        if (szyba)
        {   // szkło: większość odłamków leci za pociskiem do środka, reszta odpryskuje na zewnątrz i zrywa ją opływ
            var w = m + k * 0.03f;
            Swiat.Snop(Odpryski.Szklo, wybucha ? 26 : 9, p, os, 0.8f, 2, wybucha ? 16 : 8, vn, 2.2f, 0.5f, 1.4f, 0.006f, wybucha ? 0.06f : 0.025f);
            wnetrze.Snop(Odpryski.Szklo, wybucha ? 60 : 22, w, k, 0.55f, 1, wybucha ? 13 : 8, Vector3.Zero, 1.5f, 0.4f, 1.2f, 0.003f, wybucha ? 0.045f : 0.018f);
            wnetrze.Kleby(wybucha ? 6 : 3, w, k, 0.6f, 3, Vector3.Zero, 4f, 0.7f, wybucha ? 0.15f : 0.05f, 0.9f, 0.25f);
            wnetrze.Kleby(o.WDym, w, k, 0.8f, 6, Vector3.Zero, 3f, 2.6f, o.WRozm * 1.4f, 0.12f, 0.5f);
        }
        else if (kadlub)
        {   // w kadłubie: strzępy, płatki farby i izolacji lecą dalej za pociskiem, pył i dym zostają w przedziale
            var w = m + k * 0.05f;
            wnetrze.Snop(Odpryski.Blaszka, o.WBlaszki, w, k, wybucha ? 0.8f : 0.5f, 1, wybucha ? 15 : 8, Vector3.Zero, 1.5f, 0.4f, wybucha ? 1.3f : 1f, o.WRozmBlaszek * 0.25f, o.WRozmBlaszek);
            wnetrze.Snop(Odpryski.Okruch, o.Okruchy, w, k, 0.8f, 6, 30, Vector3.Zero, 4, 0.05f, 0.15f, 0.004f, 0.01f);
            wnetrze.Kleby(o.WPyl, w, k, 0.5f, wybucha ? 7 : 4, Vector3.Zero, 4f, wybucha ? 1.6f : 1f, o.WRozm, 0.45f, 0.42f);
            wnetrze.Kleby(o.WDym, w, k, 0.8f, 6, Vector3.Zero, 3f, 2.6f, o.WRozm * 1.4f, 0.12f, 0.5f);
        }
        if (szyba && teraz - ostatniaSzyba > 0.08) { ostatniaSzyba = teraz; Graj(TrafDzwiek(wybucha ? "szyba_duza" : "szyba", pyk), lok, Wiz, wybucha ? 10 : 7, 0.94f + 0.12f * GD.Randf(), 60, 5, 10); if (!wybucha) return; }
        if (!wybucha)
        {   // seria km: najwyżej ~30 uderzeń na sekundę
            if (teraz - ostatniPyk <= 0.035) return;
            ostatniPyk = teraz;
        }
        Graj(TrafDzwiek(o.Dzwiek, wybucha ? huk20 : GD.Randf() < 0.5f ? pyk : pyk2), lok, Wiz, o.Db, 0.93f + 0.14f * GD.Randf(), 400, wybucha ? 9 : 6, o.Db);
    }

    // nasze trafienia we wroga: osobne głosy, żeby długa seria nie ucinała trafień w nas
    readonly AudioStreamPlayer3D[] glosyWrog = new AudioStreamPlayer3D[4];
    int nrGlosuWrog; double ostatniWrog;
    /// <summary>Nasz .50 trafił Zero (suchy trzask duralu) albo okręt (dzwoniąca stal, rykoszet); słychać po czasie lotu dźwięku, z daleka cicho.
    /// Głośność i zasięg zgadnięte.</summary>
    public void TrafilismyWroga(W3 gdzie, W3 poczatek, bool okret)
    {
        double teraz = Time.GetTicksMsec() / 1000.0;
        if (teraz - ostatniWrog < 0.07 || GetViewport().GetCamera3D() is not Camera3D kam) return;
        var sw = SamolotWizual.Wek(gdzie - poczatek);
        float odl = kam.GlobalPosition.DistanceTo(sw), zasieg = okret ? 900 : 500;
        if (odl > zasieg) return;
        ostatniWrog = teraz;
        var kotw = Czastki.Kotwica!; var lok = kotw.ToLocal(sw);
        Pozniej(Math.Max(0.02, odl / PredkoscDzwieku), () =>
        {
            int i = nrGlosuWrog++ % glosyWrog.Length;
            var g = glosyWrog[i];
            if (g == null || !IsInstanceValid(g)) { glosyWrog[i] = g = new AudioStreamPlayer3D { Bus = Ustawienia.SzynaEfekty, MaxDb = 3 }; kotw.AddChild(g); }
            g.Stream = TrafDzwiek(okret ? "nasz_okret" : "nasz_zero", pyk); g.Position = lok; g.UnitSize = okret ? 70 : 50; g.MaxDistance = zasieg * 1.2f; g.VolumeDb = 3; g.PitchScale = 0.92f + 0.16f * GD.Randf();
            g.Play();
        });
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
