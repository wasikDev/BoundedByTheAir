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
    }

    readonly Geometria geo;
    public SamolotWizual? Wiz;
    readonly AudioStreamPlayer3D[] ogienDzw = new AudioStreamPlayer3D[2], sykDzw = new AudioStreamPlayer3D[2];
    AudioStreamPlayer3D ogienKadDzw = null!, sykKadDzw = null!;
    readonly float[] olejPlama = new float[2];
    readonly Vector3[] olejMiejsce = new Vector3[2];
    int wersjaDziur = -1;
    readonly Emiter[] olej = new Emiter[2], paliwo = new Emiter[2], ogien = new Emiter[2], dymSil = new Emiter[2];
    Emiter paliwoKad = null!, zrzut = null!;
    readonly Emiter[] dymKad = new Emiter[4];
    // miejsca pożaru w kadłubie (SystemyAwarieF.MiejscaPozaru): dym wychodzi szczelinami włazów/okien nad nimi (s, m od nosa)
    static readonly float[] StacjePozaru = { 6.4f, 5.0f, 9.0f, 15.0f };

    public EfektyWyciekow(Geometria g) { geo = g; }
    public EfektyWyciekow() { geo = new Geometria(); }

    static StandardMaterial3D Mat(Color c, bool dodaj = false) => new()
    {
        AlbedoColor = c, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles, VertexColorUseAsAlbedo = true,
        BlendMode = dodaj ? BaseMaterial3D.BlendModeEnum.Add : BaseMaterial3D.BlendModeEnum.Mix,
    };

    static Gradient Grad(Color a, Color b) { var g = new Gradient(); g.SetColor(0, a); g.SetColor(1, b); return g; }

    Emiter Dodaj(Vector3 poz, int ile, float zycie, float rozmiar, StandardMaterial3D m, Gradient gr, Vector3 grawitacja,
        float vMin, float vMax, float skalaMax, Vector3? pudlo = null)
    {
        var p = new CpuParticles3D
        {
            Emitting = false, Amount = ile, Lifetime = zycie, LocalCoords = false, Position = poz,
            Mesh = new QuadMesh { Size = new Vector2(rozmiar, rozmiar), Material = m },
            Direction = new Vector3(0, -0.1f, 1), Spread = 10, InitialVelocityMin = vMin, InitialVelocityMax = vMax,
            Gravity = grawitacja, ScaleAmountMin = 0.6f, ScaleAmountMax = skalaMax, ColorRamp = gr,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        if (pudlo is Vector3 b) { p.EmissionShape = CpuParticles3D.EmissionShapeEnum.Box; p.EmissionBoxExtents = b; }
        AddChild(p);
        return new Emiter { P = p };
    }

    public override void _Ready()
    {
        var mOlej = Mat(new Color(0.08f, 0.06f, 0.04f, 0.7f));
        var mMgla = Mat(new Color(0.85f, 0.88f, 0.9f, 0.35f));
        var mDym = Mat(new Color(0.15f, 0.15f, 0.15f, 0.7f));
        var mOgien = Mat(new Color(1f, 0.55f, 0.15f, 0.9f), true);
        var grOlej = Grad(new Color(0.10f, 0.08f, 0.05f, 0.8f), new Color(0.25f, 0.22f, 0.2f, 0));
        var grMgla = Grad(new Color(0.9f, 0.92f, 0.95f, 0.45f), new Color(1, 1, 1, 0));
        var grDym = Grad(new Color(0.12f, 0.12f, 0.12f, 0.8f), new Color(0.45f, 0.45f, 0.45f, 0));
        var grDymJasny = Grad(new Color(0.35f, 0.35f, 0.35f, 0.55f), new Color(0.6f, 0.6f, 0.6f, 0));
        var grOgien = Grad(new Color(1, 0.85f, 0.4f, 1), new Color(0.8f, 0.2f, 0.05f, 0));
        for (int i = 0; i < 2; i++)
        {
            var sm = geo.Smigla.TryGetValue(i == 0 ? "L" : "R", out var s) ? s.Srodek : new[] { i == 0 ? -3.59 : 3.59, 4.34, 5.73 };
            float x = (float)sm[0], y = (float)sm[1];
            float z = (float)sm[2];
            // spód gondoli za osłoną silnika (olej spływa po gondoli i zrywa się z krawędzi), wydech/pożar z boku gondoli
            olej[i] = Dodaj(new Vector3(x, y - 0.55f, z + 2.2f), 70, 2.2f, 0.35f, mOlej, grOlej, new Vector3(0, -2.5f, 0), 0.5f, 2, 2.5f, new Vector3(0.25f, 0.05f, 0.3f));
            paliwo[i] = Dodaj(new Vector3(x, y - 0.5f, z + 3.0f), 60, 1.6f, 0.8f, mMgla, grMgla, new Vector3(0, -0.5f, 0), 1, 3, 4f, new Vector3(0.2f, 0.05f, 0.2f));
            ogien[i] = Dodaj(new Vector3(x, y - 0.1f, z + 2.4f), 70, 0.45f, 0.9f, mOgien, grOgien, Vector3.Zero, 1, 4, 2.2f, new Vector3(0.45f, 0.35f, 0.6f));
            dymSil[i] = Dodaj(new Vector3(x, y, z + 3.2f), 160, 7f, 1.6f, mDym, grDym, new Vector3(0, 1.0f, 0), 1, 3, 4f, new Vector3(0.3f, 0.3f, 0.3f));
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
        paliwoKad = Dodaj(new Vector3(0, 0.55f, 10.0f), 50, 1.8f, 0.7f, mMgla, grMgla, new Vector3(0, -0.8f, 0), 0.5f, 2, 3.5f, new Vector3(0.6f, 0.05f, 0.6f));
        zrzut = Dodaj(new Vector3(0, 0.45f, 11.5f), 150, 2.5f, 1.2f, mMgla, grMgla, new Vector3(0, -1.0f, 0), 3, 7, 5f, new Vector3(0.15f, 0.05f, 0.15f));
        for (int k = 0; k < 4; k++)
            dymKad[k] = Dodaj(new Vector3(0, 3.3f, StacjePozaru[k]), 90, 5f, 1.2f, mDym, grDymJasny, new Vector3(0, 1.2f, 0), 0.3f, 1.5f, 3.5f, new Vector3(1.1f, 0.4f, 0.4f));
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
            if (pozar > 0) ogien[i].P.ScaleAmountMax = 1.2f + 2.5f * Mathf.Clamp(pozar, 0, 1);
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
