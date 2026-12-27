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
        public bool Stoi;            // w układzie samolotu (LocalCoords, płomienie lecą z samolotem)
        public Slad? S;              // w powietrzu: emiter w kotwicy świata
    }

    readonly Geometria geo;
    public SamolotWizual? Wiz;
    readonly AudioStreamPlayer3D[] ogienDzw = new AudioStreamPlayer3D[2], sykDzw = new AudioStreamPlayer3D[2];
    AudioStreamPlayer3D ogienKadDzw = null!, sykKadDzw = null!;
    AudioStreamPlayer3D? iskryDzw, zwarcieDzw;
    int iskryInst = -1;
    static AudioStream Petla(AudioStreamOggVorbis o) { o.Loop = true; return o; }
    readonly float[] olejPlama = new float[2];
    readonly Vector3[] olejMiejsce = new Vector3[2];
    int wersjaDziur = -1;
    readonly System.Collections.Generic.List<Emiter> wszystkie = new();

    /// <summary>Cząstki w układzie świata rodzą się tam, gdzie emiter jest w chwili klatki — przy 70 m/s to 1–9 m przerwy
    /// (zależnie od fps) i smuga wychodzi „koralikami”. Pole emisji wydłuża się więc do tyłu o drogę z ostatniej klatki.</summary>
    public override void _Process(double delta)
    {
        foreach (var e in wszystkie)
        {
            if (e.S == null) continue;
            if (e.Wl) e.S.Krok(this, e.Poz, e.Pudlo, new Vector3(0, -0.1f, 1));   // +Z modelu = do tyłu
            else e.S.Przerwij();
        }
    }
    readonly Emiter[] olej = new Emiter[2], paliwo = new Emiter[2], dymSil = new Emiter[2], zar = new Emiter[2];
    readonly StrugaOgnia[] ogien = new StrugaOgnia[2];
    // zbiornik w skrzydle między kadłubem a gondolą (Systemy.DaneZbiornikow)
    readonly Emiter[] paliwoSk = new Emiter[2], dymSk = new Emiter[2];
    readonly StrugaOgnia[] ogienSk = new StrugaOgnia[2];
    readonly AudioStreamPlayer3D[] ogienSkDzw = new AudioStreamPlayer3D[2], sykSkDzw = new AudioStreamPlayer3D[2];
    Emiter paliwoKad = null!, zrzut = null!;
    readonly Emiter[] dymKad = new Emiter[StacjePozaru.Length];
    // miejsca pożaru w kadłubie (SystemyAwarieF.MiejscaPozaru): dym wychodzi szczelinami włazów/okien nad nimi (s, m od nosa)
    static readonly float[] StacjePozaru = { 6.4f, 5.0f, 9.0f, 15.0f, 9.0f, 5.0f, 9.0f };

    public EfektyWyciekow(Geometria g) { geo = g; }
    public EfektyWyciekow() { geo = new Geometria(); }

    // rozmiar = średnica na końcu życia (kłąb rośnie od ułamka `start`); obrót losowy, kręci się powoli
    Emiter Dodaj(Vector3 poz, int ile, float zycie, float rozmiar, Material m, Gradient gr, Vector3 grawitacja,
        float vMin, float vMax, float start, Vector3? pudlo = null, Curve? krzywa = null, bool wPowietrzu = true)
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
        var e = new Emiter { P = p, Poz = poz, Pudlo = bb, Stoi = !wPowietrzu };
        if (wPowietrzu) e.S = new Slad(p, true);
        else { p.LocalCoords = true; p.EmissionShape = CpuParticles3D.EmissionShapeEnum.Box; p.EmissionBoxExtents = bb; AddChild(p); }
        wszystkie.Add(e);
        return e;
    }

    /// <summary>Dym palącego się oleju i paliwa: tuż za płomieniem już czarny, potem rzednie; rozjaśnia go tylko słońce.</summary>
    public static Gradient RampaDymu() => Czastki.Grad((0, new Color(0.12f, 0.1f, 0.09f, 0)), (0.02f, new Color(0.08f, 0.07f, 0.065f, 0.35f)),
        (0.08f, new Color(0.035f, 0.032f, 0.03f, 0.6f)), (0.5f, new Color(0.06f, 0.06f, 0.062f, 0.4f)), (1, new Color(0.16f, 0.165f, 0.17f, 0)));

    public override void _Ready()
    {
        var mMix = Czastki.MatDym();   // oświetlony słońcem kłąb (2026-12-22)
        var C = (float r, float g, float b, float a) => new Color(r, g, b, a);
        // olej: brunatna, rzadka mgiełka (rozpylony w strumieniu), szybko rzednie
        // olej z przestrzelonego przewodu: większość ścieka po gondoli (plama w shaderze), w strudze tylko rzadka
        // szaroniebieska mgiełka (olej na gorących rurach wydechu) — nie brunatne kłęby
        var grOlej = Czastki.Grad((0, C(0.45f, 0.48f, 0.55f, 0)), (0.1f, C(0.42f, 0.45f, 0.52f, 0.22f)), (1, C(0.6f, 0.62f, 0.66f, 0)));
        // paliwo: prawie przezroczysta biała para
        var grMgla = Czastki.Grad((0, C(0.95f, 0.96f, 1f, 0)), (0.1f, C(0.95f, 0.96f, 1f, 0.32f)), (1, C(1, 1, 1, 0)));
        // dym pożaru: gęsty czarny przy silniku, szarzeje i rzednie
        // dym pożaru silnika: z płomienia wychodzi szary, w ciągu ~1 s ciemnieje (sadza z oleju i paliwa), potem szarzeje i rzednie;
        // krycie pojedynczej cząstki ≤ 0,5, żeby zachodzące kłęby nie dawały ostrej czarnej „kuli”
        var grDym = RampaDymu();
        var grDymJasny = Czastki.Grad((0, C(0.3f, 0.3f, 0.3f, 0)), (0.1f, C(0.3f, 0.3f, 0.3f, 0.5f)), (1, C(0.6f, 0.6f, 0.62f, 0)));
        var grZar = Czastki.Grad((0, C(1, 0.8f, 0.4f, 0)), (0.2f, C(1, 0.6f, 0.2f, 0.25f)), (1, C(0.6f, 0.15f, 0.02f, 0)));
        for (int i = 0; i < 2; i++)
        {
            var sm = geo.Smigla.TryGetValue(i == 0 ? "L" : "R", out var s) ? s.Srodek : new[] { i == 0 ? -3.59 : 3.59, 4.34, 5.73 };
            float x = (float)sm[0], y = (float)sm[1];
            float z = (float)sm[2];
            // gęsto (≥ 60 cząstek/s), żeby przy 70 m/s kłęby na siebie zachodziły zamiast stać w rzędzie
            olej[i] = Dodaj(new Vector3(x, 3.6f, 9.5f), 500, 2.0f, 3.0f, mMix, grOlej, new Vector3(0, -0.4f, 0), 0.5f, 2, 0.25f, new Vector3(0.25f, 0.1f, 0.3f));
            paliwo[i] = Dodaj(new Vector3(x, 3.5f, 9.5f), 240, 1.8f, 3.2f, mMix, grMgla, new Vector3(0, -0.3f, 0), 1, 3, 0.15f, new Vector3(0.15f, 0.05f, 0.15f));
            // gondola R-2600 (model): osłona silnika z 5,95–7,6, h 3,45–5,2; gondola pod skrzydłem do z ~13,5, spód h ~3,1.
            // Pożar: języki z klap osłony (z ~7,6) wokół boków i spodu gondoli, ciągnięte strugą do tyłu na 3–6 m — w układzie
            // samolotu (lecą z nim), dużo małych cząstek; dym w układzie świata zaczyna się za płomieniem (z ~11)
            // płaty ognia z klap osłony po OBWODZIE gondoli (pierścień r ~0,95 m wokół osi x, h 4,33); struga niesie je 5–10 m
            ogien[i] = new StrugaOgnia(6, 1.0f, 1.7f, 9f) { Position = new Vector3(x, 4.25f, 7.4f) };
            AddChild(ogien[i]);
            zar[i] = Dodaj(new Vector3(x, 4.2f, 11.0f), 40, 0.5f, 2.2f, Czastki.Mat(Colors.White, true, true), grZar, Vector3.Zero, 6, 10, 0.6f, new Vector3(0.4f, 0.4f, 1.2f), null, false);   // lekka poświata nad płomieniem (dodawana, słaba)
            dymSil[i] = Dodaj(new Vector3(x, 4.2f, 11.0f), 700, 8f, 7f, mMix, grDym, new Vector3(0, 0.8f, 0), 1, 3, 0.3f, new Vector3(0.35f, 0.35f, 0.4f));
        }
        for (int i = 0; i < 2; i++)
        {
            float x = i == 0 ? -2.1f : 2.1f;   // spód skrzydła przy krawędzi spływu; wielkości zgadnięte
            paliwoSk[i] = Dodaj(new Vector3(x, 4.45f, 10.2f), 300, 1.8f, 2.6f, mMix, grMgla, new Vector3(0, -0.4f, 0), 1, 3, 0.12f, new Vector3(0.35f, 0.04f, 0.15f));
            ogienSk[i] = new StrugaOgnia(4, 0.4f, 1.3f, 7f) { Position = new Vector3(x, 4.6f, 8.9f) };
            AddChild(ogienSk[i]);
            dymSk[i] = Dodaj(new Vector3(x, 4.7f, 10.6f), 600, 7f, 6f, mMix, grDym, new Vector3(0, 0.8f, 0), 1, 3, 0.25f, new Vector3(0.4f, 0.25f, 0.4f));
        }
        var sOgien = WrogWizual.Dzwiek(Synteza.Ogien(), true);
        var sSyk = WrogWizual.Dzwiek(Synteza.Syk(), true);
        const string pSyk = "res://assets/audio/biblioteka/paliwo_wyciek.ogg";
        AudioStream? sykNagr = ResourceLoader.Exists(pSyk) && GD.Load<AudioStream>(pSyk) is AudioStreamOggVorbis os ? Petla(os) : null;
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
            olejMiejsce[i] = new Vector3(gond.X, 3.6f, 7.4f);   // spód osłony silnika — zaciek po gondoli do tyłu
            ogienDzw[i] = Glos(sOgien, gond + new Vector3(0, 0, 2.5f), 2, 120);
            var zbSk = new Vector3(i == 0 ? -2.1f : 2.1f, 4.6f, 9.5f);
            ogienSkDzw[i] = Glos(sOgien, zbSk, 2, 120); sykSkDzw[i] = Glos(sykNagr ?? sSyk, zbSk, -6, 40);
            sykDzw[i] = Glos(sykNagr ?? sSyk, gond + new Vector3(0, -0.5f, 2.5f), -6, 40);
        }
        ogienKadDzw = Glos(sOgien, new Vector3(0, 2.6f, 6f), 0, 60);
        // wyciek paliwa w kadłubie: nagranie z biblioteki (2026-12-19), bez niego syk z syntezy
        var pWyciek = "res://assets/audio/biblioteka/paliwo_wyciek.ogg";
        sykKadDzw = ResourceLoader.Exists(pWyciek) && GD.Load<AudioStream>(pWyciek) is AudioStreamOggVorbis ow
            ? Glos(Petla(ow), new Vector3(0, 0.8f, 10.5f), 2, 50) : Glos(sSyk, new Vector3(0, 0.8f, 10.5f), -4, 50);
        // iskry z przebitej wiązki / kabla (instalacje 7–12): pętla w miejscu trafienia + trzask zwarcia na początku
        var pIskry = "res://assets/audio/biblioteka/iskry.ogg"; var pZwarcie = "res://assets/audio/biblioteka/zwarcie.ogg";
        if (ResourceLoader.Exists(pIskry) && GD.Load<AudioStream>(pIskry) is AudioStreamOggVorbis oi) iskryDzw = Glos(Petla(oi), Vector3.Zero, -2, 25);
        if (ResourceLoader.Exists(pZwarcie)) zwarcieDzw = Glos(GD.Load<AudioStream>(pZwarcie), Vector3.Zero, 0, 30);
        ZbudujNagrania();   // ogień, gaśnica, przeciek, pompa zęzowa z nagrań (EfektyWyciekowDzwieki.cs)
        // zbiorniki kadłubowe nad redanem (s ~8–11): wyciek przez poszycie dna; zrzut paliwa — rury zrzutowe w spodzie kadłuba (przypuszczalnie)
        paliwoKad = Dodaj(new Vector3(0, 0.55f, 10.0f), 200, 2.0f, 3.0f, mMix, grMgla, new Vector3(0, -0.5f, 0), 0.5f, 2, 0.15f, new Vector3(0.5f, 0.05f, 0.5f));
        zrzut = Dodaj(new Vector3(0, 0.45f, 11.5f), 400, 3.0f, 5.5f, mMix, grMgla, new Vector3(0, -0.8f, 0), 3, 7, 0.12f, new Vector3(0.12f, 0.05f, 0.12f));
        for (int k = 0; k < dymKad.Length; k++)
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
            // dogasający ogień maleje do małego płomyka zamiast zniknąć przy 5 % (2026-12-27; wielkości zgadnięte)
            ogien[i].Ustaw(pozar <= 0.01f ? 0 : pozar < 0.15f ? Mathf.Lerp(0.2f, 0.62f, pozar / 0.15f) : 0.55f + 0.45f * Mathf.Clamp(pozar, 0, 1));
            Ustaw(zar[i], pozar > 0.03f);
            Ustaw(dymSil[i], pozar > 0);
        }
        Ustaw(paliwoKad, (maska & Tel.EfPaliwoKad) != 0);
        // dźwięki: ogień silnika/kadłuba, syk paliwa (przewód, zbiornik, zrzut)
        for (int i = 0; i < 2; i++)
        {
            Gra(ogienDzw[i], t[i == 0 ? Tel.PozarL : Tel.PozarP] > 0.01f);
            Gra(sykDzw[i], paliwo[i].Wl);
            float pz = t[i == 0 ? Tel.PozarSkL : Tel.PozarSkP];
            ogienSk[i].Ustaw(pz <= 0.01f ? 0 : 0.3f + 0.7f * pz);
            Ustaw(dymSk[i], pz > 0);
            Ustaw(paliwoSk[i], pz <= 0 && (maska & (i == 0 ? Tel.EfPaliwoSkL : Tel.EfPaliwoSkP)) != 0);
            Gra(ogienSkDzw[i], pz > 0.01f); Gra(sykSkDzw[i], paliwoSk[i].Wl);
        }
        Gra(ogienKadDzw, t[Tel.PozarKad] > 0.1f);
        if (t[Tel.PozarKad] > 0.1f) { int m = Mathf.Clamp((int)t[Tel.PozarMiejsce], 0, StacjePozaru.Length - 1); ogienKadDzw.Position = new Vector3(0, 2.6f, StacjePozaru[m]); }
        Gra(sykKadDzw, (maska & (Tel.EfPaliwoKad | Tel.EfZrzut)) != 0);
        if (iskryDzw != null)
        {
            int inst = -1;
            for (int k = 7; k <= 12 && k < Tel.InstLiczba; k++) if (t[Tel.Inst0 + Tel.InstIle * k] < 0.7f) { inst = k; break; }   // WIAZKA_L/P/KAD, KABEL_BOW/DORSAL/TAIL
            if (inst >= 0)
            {
                int b = Tel.Inst0 + Tel.InstIle * inst;
                var gdzie = new Vector3(t[b + 1], t[b + 2], t[b + 3]);
                iskryDzw.Position = gdzie;
                if (inst != iskryInst && zwarcieDzw != null) { zwarcieDzw.Position = gdzie; zwarcieDzw.Play(); }
            }
            Gra(iskryDzw, inst >= 0);
            iskryInst = inst;
        }
        // plamy oleju: rosną, kiedy cieknie (pełne po ~3 min), znikają po naprawie wszystkiego / nowej misji (razem z dziurami)
        if (Wiz != null)
        {
            if (Wiz.WersjaDziur != wersjaDziur) { if (Wiz.IleDziur == 0) olejPlama[0] = olejPlama[1] = 0; wersjaDziur = Wiz.WersjaDziur; }
            for (int i = 0; i < 2; i++)
            {
                if (olej[i].Wl) olejPlama[i] = Mathf.Min(1, olejPlama[i] + (float)GetProcessDeltaTime() / 180f);
                float w = Mathf.Snapped(olejPlama[i], 0.02f);
                Wiz.UstawOsmolenie(i, t[i == 0 ? Tel.OsmolL : Tel.OsmolP]);
                Wiz.UstawOlej(i, new Vector4(olejMiejsce[i].X, olejMiejsce[i].Y, olejMiejsce[i].Z, w));
            }
        }
        Ustaw(zrzut, (maska & Tel.EfZrzut) != 0);
        int miejsce = (int)t[Tel.PozarMiejsce];
        for (int k = 0; k < dymKad.Length; k++) Ustaw(dymKad[k], t[Tel.PozarKad] > 0.1f && miejsce == k);
    }
}
