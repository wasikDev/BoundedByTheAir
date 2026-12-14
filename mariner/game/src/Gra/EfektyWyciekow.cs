// Efekty zewnętrzne uszkodzeń (2026-12-14): smugi oleju i paliwa z gondol, pożar silnika (płomień + dym),
// dym z kadłuba przy pożarze wewnątrz, mgiełka paliwa z cieknącego zbiornika kadłubowego i zrzut paliwa.
// Wszystko z telemetrii migawki (Tel.Efekty, PozarL/P/Kad, życie instalacji) — klienci widzą to samo co host.
// Lekkie: CpuParticles3D w układzie świata (smuga zostaje za samolotem), emitery stoją, dopóki nie ma powodu.
// Wzór: efekty B-17 (archiwum, commit 3c577b9, nodes/fx/ — on_leak / on_fire_zone).
using Godot;
using Mariner.Audio;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class EfektyWyciekow : Node3D
{
    sealed class Emiter
    {
        public CpuParticles3D P = null!;
        public bool Wl;
        public Vector3 Poz, Pudlo;   // bazowe położenie i pół-wymiary pola emisji
    }

    readonly Geometria geo;
    public SamolotWizual? Wiz;
    readonly AudioStreamPlayer3D[] ogienDzw = new AudioStreamPlayer3D[2], sykDzw = new AudioStreamPlayer3D[2];
    AudioStreamPlayer3D ogienKadDzw = null!, sykKadDzw = null!;
    readonly float[] olejPlama = new float[2];
    readonly Vector3[] olejMiejsce = new Vector3[2];
    int wersjaDziur = -1;
    readonly System.Collections.Generic.List<Emiter> wszystkie = new();
    Vector3 poprzGlob; bool maPoprz;

    /// <summary>Cząstki w układzie świata rodzą się tam, gdzie emiter jest w chwili klatki — przy 70 m/s to 1–9 m przerwy
    /// (zależnie od fps) i smuga wychodzi „koralikami”. Pole emisji wydłuża się więc do tyłu o drogę z ostatniej klatki.</summary>
    public override void _Process(double delta)
    {
        var g = GlobalPosition;
        float droga = maPoprz ? (g - poprzGlob).Length() : 0;
        if (droga > 40) droga = 0;   // przesunięcie początku układu albo teleport
        poprzGlob = g; maPoprz = true;
        foreach (var e in wszystkie)
        {
            if (!e.Wl) continue;
            float pol = droga * 0.5f;
            e.P.EmissionBoxExtents = new Vector3(e.Pudlo.X, e.Pudlo.Y, e.Pudlo.Z + pol);
            e.P.Position = e.Poz + new Vector3(0, 0, pol);   // +Z modelu = do tyłu
        }
    }
    readonly Emiter[] olej = new Emiter[2], paliwo = new Emiter[2], ogien = new Emiter[2], dymSil = new Emiter[2];
    Emiter paliwoKad = null!, zrzut = null!;
    readonly Emiter[] dymKad = new Emiter[4];
    // miejsca pożaru w kadłubie (SystemyAwarieF.MiejscaPozaru): dym wychodzi szczelinami włazów/okien nad nimi (s, m od nosa)
    static readonly float[] StacjePozaru = { 6.4f, 5.0f, 9.0f, 15.0f };

    public EfektyWyciekow(Geometria g) { geo = g; }
    public EfektyWyciekow() { geo = new Geometria(); }

    // rozmiar = średnica na końcu życia (kłąb rośnie od ułamka `start`); obrót losowy, kręci się powoli
    Emiter Dodaj(Vector3 poz, int ile, float zycie, float rozmiar, StandardMaterial3D m, Gradient gr, Vector3 grawitacja,
        float vMin, float vMax, float start, Vector3? pudlo = null, Curve? krzywa = null)
    {
        var p = new CpuParticles3D
        {
            Emitting = false, Amount = ile, Lifetime = zycie, LocalCoords = false, Position = poz,
            Mesh = new QuadMesh { Size = new Vector2(rozmiar, rozmiar), Material = m },
            Direction = new Vector3(0, -0.1f, 1), Spread = 12, InitialVelocityMin = vMin, InitialVelocityMax = vMax,
            Gravity = grawitacja, ScaleAmountMin = 0.75f, ScaleAmountMax = 1.25f, ScaleAmountCurve = krzywa ?? Czastki.Rosnie(start), ColorRamp = gr,
            DampingMin = 0.5f, DampingMax = 1.5f, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        Czastki.Obrot(p, 25);
        var bb = pudlo ?? new Vector3(0.05f, 0.05f, 0.05f);
        p.EmissionShape = CpuParticles3D.EmissionShapeEnum.Box; p.EmissionBoxExtents = bb;
        AddChild(p);
        var e = new Emiter { P = p, Poz = poz, Pudlo = bb };
        wszystkie.Add(e);
        return e;
    }

    public override void _Ready()
    {
        var mMix = Czastki.Mat(Colors.White);
        var mOgien = Czastki.Mat(Colors.White, true);
        var C = (float r, float g, float b, float a) => new Color(r, g, b, a);
        // olej: brunatna, rzadka mgiełka (rozpylony w strumieniu), szybko rzednie
        var grOlej = Czastki.Grad((0, C(0.12f, 0.09f, 0.06f, 0)), (0.08f, C(0.12f, 0.09f, 0.06f, 0.55f)), (1, C(0.3f, 0.27f, 0.24f, 0)));
        // paliwo: prawie przezroczysta biała para
        var grMgla = Czastki.Grad((0, C(0.95f, 0.96f, 1f, 0)), (0.1f, C(0.95f, 0.96f, 1f, 0.32f)), (1, C(1, 1, 1, 0)));
        // dym pożaru: gęsty czarny przy silniku, szarzeje i rzednie
        var grDym = Czastki.Grad((0, C(0.06f, 0.05f, 0.05f, 0)), (0.05f, C(0.07f, 0.06f, 0.06f, 0.9f)), (0.45f, C(0.18f, 0.18f, 0.18f, 0.55f)), (1, C(0.45f, 0.46f, 0.48f, 0)));
        var grDymJasny = Czastki.Grad((0, C(0.3f, 0.3f, 0.3f, 0)), (0.1f, C(0.3f, 0.3f, 0.3f, 0.5f)), (1, C(0.6f, 0.6f, 0.62f, 0)));
        // płomień (dodawany): biało-żółty rdzeń → pomarańcz → ciemna czerwień
        var grOgien = Czastki.Grad((0, C(1, 0.95f, 0.75f, 1)), (0.3f, C(1, 0.6f, 0.15f, 0.9f)), (0.7f, C(0.7f, 0.18f, 0.03f, 0.5f)), (1, C(0.2f, 0.05f, 0, 0)));
        for (int i = 0; i < 2; i++)
        {
            var sm = geo.Smigla.TryGetValue(i == 0 ? "L" : "R", out var s) ? s.Srodek : new[] { i == 0 ? -3.59 : 3.59, 4.34, 5.73 };
            float x = (float)sm[0], y = (float)sm[1];
            float z = (float)sm[2];
            // gęsto (≥ 60 cząstek/s), żeby przy 70 m/s kłęby na siebie zachodziły zamiast stać w rzędzie
            olej[i] = Dodaj(new Vector3(x, y - 0.55f, z + 2.2f), 220, 2.4f, 2.2f, mMix, grOlej, new Vector3(0, -1.5f, 0), 0.5f, 2, 0.2f, new Vector3(0.2f, 0.05f, 0.25f));
            paliwo[i] = Dodaj(new Vector3(x, y - 0.5f, z + 3.0f), 240, 1.8f, 3.2f, mMix, grMgla, new Vector3(0, -0.3f, 0), 1, 3, 0.15f, new Vector3(0.15f, 0.05f, 0.15f));
            ogien[i] = Dodaj(new Vector3(x, y - 0.1f, z + 2.4f), 150, 0.55f, 2.0f, mOgien, grOgien, new Vector3(0, 1, 0), 1, 4, 0.4f, new Vector3(0.4f, 0.3f, 0.5f), Czastki.Plomien());
            dymSil[i] = Dodaj(new Vector3(x, y, z + 3.4f), 560, 8f, 7f, mMix, grDym, new Vector3(0, 0.8f, 0), 1, 3, 0.18f, new Vector3(0.25f, 0.25f, 0.3f));
        }
        var sOgien = WrogWizual.Dzwiek(Synteza.Ogien(), true);
        var sSyk = WrogWizual.Dzwiek(Synteza.Syk(), true);
        AudioStreamPlayer3D Glos(AudioStream st, Vector3 poz, float db, float zasieg)
        {
            var a = new AudioStreamPlayer3D { Stream = st, Bus = Ustawienia.SzynaEfekty, Position = poz, VolumeDb = db, UnitSize = 3, MaxDistance = zasieg };
            AddChild(a);
            return a;
        }
        for (int i = 0; i < 2; i++)
        {
            var sm = geo.Smigla.TryGetValue(i == 0 ? "L" : "R", out var g) ? g.Srodek : new[] { i == 0 ? -3.59 : 3.59, 4.34, 5.73 };
            var gond = new Vector3((float)sm[0], (float)sm[1], (float)sm[2]);
            olejMiejsce[i] = gond + new Vector3(0, -0.55f, 1.6f);
            ogienDzw[i] = Glos(sOgien, gond + new Vector3(0, 0, 2.5f), 2, 120);
            sykDzw[i] = Glos(sSyk, gond + new Vector3(0, -0.5f, 2.5f), -6, 40);
        }
        ogienKadDzw = Glos(sOgien, new Vector3(0, 2.6f, 6f), 0, 60);
        sykKadDzw = Glos(sSyk, new Vector3(0, 0.8f, 10.5f), -4, 50);
        // zbiorniki kadłubowe nad redanem (s ~8–11): wyciek przez poszycie dna; zrzut paliwa — rury zrzutowe w spodzie kadłuba (przypuszczalnie)
        paliwoKad = Dodaj(new Vector3(0, 0.55f, 10.0f), 200, 2.0f, 3.0f, mMix, grMgla, new Vector3(0, -0.5f, 0), 0.5f, 2, 0.15f, new Vector3(0.5f, 0.05f, 0.5f));
        zrzut = Dodaj(new Vector3(0, 0.45f, 11.5f), 400, 3.0f, 5.5f, mMix, grMgla, new Vector3(0, -0.8f, 0), 3, 7, 0.12f, new Vector3(0.12f, 0.05f, 0.12f));
        for (int k = 0; k < 4; k++)
            dymKad[k] = Dodaj(new Vector3(0, 3.3f, StacjePozaru[k]), 260, 6f, 4.5f, mMix, grDymJasny, new Vector3(0, 1.0f, 0), 0.3f, 1.5f, 0.2f, new Vector3(1.0f, 0.3f, 0.35f));
    }

    static void Gra(AudioStreamPlayer3D a, bool wl)
    {
        if (wl && !a.Playing) a.Play();
        else if (!wl && a.Playing) a.Stop();
    }

    static void Ustaw(Emiter e, bool wl)
    {
        if (e.Wl == wl) return;
        e.Wl = wl; e.P.Emitting = wl;
    }

    /// <summary>Co klatkę z telemetrii (host i klienci).</summary>
    public void Aktualizuj(float[]? t)
    {
        if (t == null || t.Length < Tel.Ile) return;
        int maska = (int)t[Tel.Efekty];
        for (int i = 0; i < 2; i++)
        {
            float zycieOl = t[Tel.Inst0 + Tel.InstIle * (5 + i)], zyciePal = t[Tel.Inst0 + Tel.InstIle * (3 + i)];   // OLEJ_L/P, PALIWO_L/P
            float pozar = t[i == 0 ? Tel.PozarL : Tel.PozarP];
            Ustaw(olej[i], (maska & (i == 0 ? Tel.EfOlejL : Tel.EfOlejP)) != 0 || zycieOl < 0.7f);
            Ustaw(paliwo[i], zyciePal < 0.7f && pozar <= 0);
            Ustaw(ogien[i], pozar > 0.05f);
            Ustaw(dymSil[i], pozar > 0);
            if (pozar > 0) ogien[i].P.ScaleAmountMax = 0.8f + 0.9f * Mathf.Clamp(pozar, 0, 1);
        }
        Ustaw(paliwoKad, (maska & Tel.EfPaliwoKad) != 0);
        // dźwięki: ogień silnika/kadłuba, syk paliwa (przewód, zbiornik, zrzut)
        for (int i = 0; i < 2; i++)
        {
            Gra(ogienDzw[i], t[i == 0 ? Tel.PozarL : Tel.PozarP] > 0.05f);
            Gra(sykDzw[i], paliwo[i].Wl);
        }
        Gra(ogienKadDzw, t[Tel.PozarKad] > 0.1f);
        if (t[Tel.PozarKad] > 0.1f) { int m = Mathf.Clamp((int)t[Tel.PozarMiejsce], 0, 3); ogienKadDzw.Position = new Vector3(0, 2.6f, StacjePozaru[m]); }
        Gra(sykKadDzw, (maska & (Tel.EfPaliwoKad | Tel.EfZrzut)) != 0);
        // plamy oleju: rosną, kiedy cieknie (pełne po ~3 min), znikają po naprawie wszystkiego / nowej misji (razem z dziurami)
        if (Wiz != null)
        {
            if (Wiz.WersjaDziur != wersjaDziur) { if (Wiz.IleDziur == 0) olejPlama[0] = olejPlama[1] = 0; wersjaDziur = Wiz.WersjaDziur; }
            for (int i = 0; i < 2; i++)
            {
                if (olej[i].Wl) olejPlama[i] = Mathf.Min(1, olejPlama[i] + (float)GetProcessDeltaTime() / 180f);
                float w = Mathf.Snapped(olejPlama[i], 0.02f);
                Wiz.UstawOlej(i, new Vector4(olejMiejsce[i].X, olejMiejsce[i].Y, olejMiejsce[i].Z, w));
            }
        }
        Ustaw(zrzut, (maska & Tel.EfZrzut) != 0);
        int miejsce = (int)t[Tel.PozarMiejsce];
        for (int k = 0; k < 4; k++) Ustaw(dymKad[k], t[Tel.PozarKad] > 0.1f && miejsce == k);
    }
}
