// Pogoda i pora dnia w obrazie (dane: Sim/Pogoda.cs, zegar misji z telemetrii): słońce albo księżyc jako jedno światło
// kierunkowe, kolory nieba (shadery/niebo.gdshader), mgła z widzialności (deszcz, wnętrze chmury), cienie chmur na wodzie
// i na samolocie, krople deszczu wokół kamery, błyskawice w burzy. Wszystko liczone u każdego gracza z tych samych
// danych (rodzaj pogody, ziarno, zegar, czas symulacji), więc w sieci nic dodatkowego nie płynie.
// Wydajność: niebo (mapa odbić) przeliczane tylko przy wyraźnej zmianie, reszta to kilka uniformów na klatkę.
using System;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class Swiat
{
    /// <summary>Gęstość mgły z ustawień grafiki (zasięg widoczności); pogoda może tylko zagęścić.</summary>
    public float MglaUstawien = 0.000045f;
    /// <summary>0 noc … 1 pełny dzień (wysokość słońca) — m.in. jasność smug pocisków (Strzelanie).</summary>
    public static float DzienTeraz = 1;
    public float WysWierzchow = 1500;
    /// <summary>Deszcz przy kamerze 0..1 i to, czy kamera jest w chmurze (dźwięk, szyby).</summary>
    public float DeszczTu, ChmuraTu;
    /// <summary>Jasność błysku 0..1 w tej klatce; numer i odległość ostatniego wyładowania (grzmot w Dzwiek).</summary>
    public float BlyskTeraz;
    public int BlyskNr = -1;
    public double BlyskOdl;

    ImageTexture? poleTex;
    int wersjaPola = -1;
    CpuParticles3D deszcz = null!;
    ShaderMaterial matDeszczu = null!;
    float cienSlonca = 1, swiatloWyg = -1;
    double poczatekY;
    Vector2 przesKurtyn;
    double niebo_wys = -999, niebo_zachm = -1, niebo_t = -99;
    Color kolHoryzont = new(0.62f, 0.74f, 0.87f);

    void ZbudujPogode()
    {
        matDeszczu = new ShaderMaterial { Shader = GD.Load<Shader>("res://shadery/deszcz.gdshader") };
        deszcz = new CpuParticles3D
        {
            Amount = 900, Lifetime = 0.8, Emitting = false, LocalCoords = true, Explosiveness = 0, Randomness = 0.1f,
            EmissionShape = CpuParticles3D.EmissionShapeEnum.Box, EmissionBoxExtents = new Vector3(18, 12, 18),
            Gravity = Vector3.Zero, InitialVelocityMin = 1, InitialVelocityMax = 1, Spread = 2,
            ParticleFlagAlignY = true,
            Mesh = new BoxMesh { Size = new Vector3(0.012f, 1f, 0.012f), Material = matDeszczu },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        deszcz.VisibilityAabb = new Aabb(new Vector3(-80, -80, -80), new Vector3(160, 160, 160));
        AddChild(deszcz);
    }

    void PrzeladujPole()
    {
        wersjaPola = Pogoda.Wersja;
        var bajty = new byte[Pogoda.Pole.Length * 4];
        Buffer.BlockCopy(Pogoda.Pole, 0, bajty, 0, bajty.Length);
        var img = Image.CreateFromData(Pogoda.N, Pogoda.N, false, Image.Format.Rf, bajty);
        if (poleTex == null) poleTex = ImageTexture.CreateFromImage(img); else poleTex.Update(img);
        float prog = (float)(1 - Pogoda.Pokrycie), skala = (float)(Pogoda.Pokrycie * 0.6), progD = Pogoda.Deszczu > 0 ? (float)(1 - Pogoda.Deszczu) : 2f;
        var dryf = new Vector2((float)Pogoda.DryfX, (float)Pogoda.DryfZ);
        foreach (var m in new[] { matChmury, matChmuryGora })
        {
            m.SetShaderParameter("pole", poleTex);
            m.SetShaderParameter("okres", (float)Pogoda.Okres);
            m.SetShaderParameter("dryf", dryf);
            m.SetShaderParameter("prog", prog);
            m.SetShaderParameter("skala", skala);
            m.SetShaderParameter("prog_deszczu", progD);
        }
        matOcean.SetShaderParameter("pole_chmur", poleTex);
        matOcean.SetShaderParameter("chmury_okres", (float)Pogoda.Okres);
        matOcean.SetShaderParameter("chmury_dryf", dryf);
        matOcean.SetShaderParameter("chmury_prog", prog);
        matOcean.SetShaderParameter("chmury_skala", skala);
        // wierzchołki: tam, gdzie kłęby średnio się kończą (w burzy wysoko, ale nie wyżej niż 6 km)
        WysWierzchow = (float)Math.Min(Pogoda.Podstawa + 6000, Pogoda.Podstawa + 0.6 * Pogoda.Grubosc);
        niebo_t = -99;   // wymuś przeliczenie nieba
    }

    static Color Lerp3(double e, (double e, Color c)[] k)
    {
        if (e <= k[0].e) return k[0].c;
        for (int i = 1; i < k.Length; i++)
            if (e <= k[i].e) return k[i - 1].c.Lerp(k[i].c, (float)((e - k[i - 1].e) / (k[i].e - k[i - 1].e)));
        return k[^1].c;
    }

    static readonly (double, Color)[] KZenit =
    {
        (-18, new Color(0.002f, 0.004f, 0.012f)), (-10, new Color(0.010f, 0.020f, 0.060f)), (-4, new Color(0.04f, 0.08f, 0.20f)),
        (0, new Color(0.08f, 0.18f, 0.42f)), (6, new Color(0.10f, 0.26f, 0.60f)), (20, new Color(0.10f, 0.30f, 0.68f)),
    };
    static readonly (double, Color)[] KHoryzont =
    {
        (-18, new Color(0.006f, 0.010f, 0.022f)), (-10, new Color(0.04f, 0.05f, 0.10f)), (-4, new Color(0.30f, 0.22f, 0.25f)),
        (0, new Color(0.75f, 0.50f, 0.38f)), (6, new Color(0.75f, 0.68f, 0.62f)), (20, new Color(0.62f, 0.75f, 0.88f)),
    };

    static Vector3 Kierunek(double wysDeg, double azDeg)
    {
        double w = wysDeg * Jedn.Deg, a = azDeg * Jedn.Deg;
        return new Vector3((float)(Math.Sin(a) * Math.Cos(w)), (float)Math.Sin(w), (float)(-Math.Cos(a) * Math.Cos(w)));
    }

    /// <summary>Co klatkę po Aktualizuj: zegar misji [s od północy], pozycja kamery w świecie, prędkość samolotu, czas symulacji.</summary>
    public void AktualizujPogode(double zegar, W3 kamSw, W3 vSam, Vector3 kameraLok, double czas, double dt)
    {
        if (Pogoda.Wersja != wersjaPola) PrzeladujPole();
        Pogoda.Slonce(zegar, out double ws, out double azs);
        Pogoda.Ksiezyc(zegar, out double wk, out double azk);
        float zachm = (float)Math.Clamp(Pogoda.Pokrycie * Pogoda.Pokrycie * 0.95, 0, 0.92);   // burza 0,89: niebo zasnute
        double ksF = Pogoda.Oswietlenie * Math.Clamp(wk / 20, 0, 1);

        // --- niebo: tylko przy zmianie (mapa odbić kosztuje) ---
        if (Math.Abs(ws - niebo_wys) > 0.3 || Math.Abs(zachm - niebo_zachm) > 0.02 || czas - niebo_t > 20 || czas < niebo_t)
        {
            niebo_wys = ws; niebo_zachm = zachm; niebo_t = czas;
            var zen = Lerp3(ws, KZenit); var hor = Lerp3(ws, KHoryzont);
            zen += new Color(0.010f, 0.020f, 0.050f) * (float)ksF; hor += new Color(0.020f, 0.030f, 0.060f) * (float)ksF;
            matNieba.SetShaderParameter("zenit", zen);
            matNieba.SetShaderParameter("horyzont", hor);
            matNieba.SetShaderParameter("dol", hor * 0.15f);
            matNieba.SetShaderParameter("luna_sila", (float)(0.8 * Math.Exp(-Math.Pow((ws - 1) / 5, 2))));
            matNieba.SetShaderParameter("slonce_kier", Kierunek(ws, azs));
            matNieba.SetShaderParameter("slonce_sila", (float)Math.Clamp((ws + 1) / 3, 0, 1) * (1 - zachm));
            matNieba.SetShaderParameter("slonce_kol", new Color(1f, 0.97f, 0.92f).Lerp(new Color(1f, 0.55f, 0.28f), (float)Math.Clamp(1 - ws / 12, 0, 1)));
            matNieba.SetShaderParameter("ksiezyc_kier", Kierunek(wk, azk));
            matNieba.SetShaderParameter("ksiezyc_sila", (float)Math.Clamp((wk + 1) / 3, 0, 1) * (float)Math.Clamp(1 - (ws + 6) / 10, 0.25, 1));
            matNieba.SetShaderParameter("faza", (float)Pogoda.FazaKsiezyca);
            matNieba.SetShaderParameter("gwiazdy", (float)Math.Clamp(-(ws + 6) / 8, 0, 1) * Math.Clamp(1 - zachm * 1.3f, 0, 1));
            matNieba.SetShaderParameter("zachm", zachm);
            float lum = hor.R * 0.3f + hor.G * 0.55f + hor.B * 0.15f;
            kolHoryzont = hor.Lerp(new Color(lum, lum, lum * 1.05f) * (0.85f - 0.3f * zachm * zachm), zachm);
        }

        // --- światło: słońce, a w nocy księżyc (jedno światło kierunkowe, cienie zostają) ---
        float dzien = (float)Math.Clamp((ws + 1) / 7, 0, 1);
        DzienTeraz = dzien;
        bool ksiezycowe = ws < -3;
        double wl = ksiezycowe ? wk : ws, al = ksiezycowe ? azk : azs;
        if (wl < 2) wl = 2;   // pod horyzontem: światło z płaska, nie od dołu
        UstawSlonce(wl, al);
        // cień chmury: punkt na podstawie chmur wzdłuż promienia do słońca; w chmurze półmrok
        var kier = Kierunek(wl, al);
        double cien = 0;
        if (kamSw.Y < Pogoda.Podstawa && kier.Y > 0.05)
        {
            double s = (Pogoda.Podstawa - kamSw.Y) / kier.Y;
            cien = Pogoda.Gestosc(kamSw.X + kier.X * s, kamSw.Z + kier.Z * s, czas);
        }
        else if (kamSw.Y < WysWierzchow) cien = Pogoda.Gestosc(kamSw.X, kamSw.Z, czas) * 0.6;
        ChmuraTu = (float)Pogoda.WChmurze(kamSw, czas);
        cien = Math.Max(Math.Clamp(cien * 1.8, 0, 1), ChmuraTu * 0.8);
        cienSlonca += ((float)(1 - 0.75 * cien) - cienSlonca) * (float)Math.Min(1, dt * 1.5);
        float zachmSw = 1 - 0.65f * zachm * zachm;   // pod pełną pokrywą słońce prawie nie przebija
        float energia = ksiezycowe
            ? (float)(0.09 * ksF + 0.01) * zachmSw
            : 1.6f * (float)Math.Clamp((ws + 1) / 7, 0, 1) * cienSlonca * zachmSw;
        var kol = ksiezycowe ? new Color(0.55f, 0.65f, 0.95f) : new Color(1f, 0.97f, 0.92f).Lerp(new Color(1f, 0.5f, 0.25f), (float)Math.Clamp(1 - ws / 20, 0, 1));
        Slonce.LightColor = kol;

        // --- błyskawice: rozbłysk otoczenia, grzmot w Dzwiek z opóźnieniem ---
        BlyskTeraz = (float)Pogoda.Blysk(czas, out double odl, out int nr);
        if (BlyskTeraz > 0 && nr != BlyskNr) { BlyskNr = nr; BlyskOdl = odl; }
        Slonce.LightEnergy = energia + BlyskTeraz * 0.8f;

        // --- otoczenie: mgła, ekspozycja ---
        var env = Otoczenie.Environment;
        double widz = Pogoda.WidzialnoscW(kamSw, czas);
        env.FogDensity = Math.Max(MglaUstawien, (float)(3.0 / widz));
        var mgla = kolHoryzont;
        if (ChmuraTu > 0) mgla = mgla.Lerp(new Color(0.75f, 0.77f, 0.8f) * (0.15f + 0.85f * dzien), ChmuraTu);
        // pod pełną pokrywą mgła ma kolor szarego światła, nie nieba w kierunku patrzenia (z góry morze wychodziło beżowe, z odbiciem słońca)
        env.FogAerialPerspective = 0.75f * (1 - zachm);
        env.FogLightColor = mgla.Lerp(new Color(0.85f, 0.88f, 1f), BlyskTeraz);
        env.TonemapExposure = Mathf.Lerp(2.0f, 1.05f, Mathf.Clamp((float)(ws + 10) / 14, 0, 1)) * (1 - 0.12f * zachm);
        env.AmbientLightEnergy = 1f + BlyskTeraz * 3f;
        env.BackgroundEnergyMultiplier = 1f + BlyskTeraz * 4f;

        // --- chmury: kolory wg światła ---
        // jasność chmur łagodniejsza niż światła (niebo oświetla je jeszcze ~6° po zachodzie); o zachodzie spody świecą łuną
        float dzienC = (float)Math.Clamp((ws + 6) / 12, 0.04, 1);
        var luna = new Color(1f, 0.55f, 0.32f) * (float)(0.55 * Math.Exp(-Math.Pow((ws - 1) / 5, 2))) * (1 - zachm);
        var kolSl = (ksiezycowe ? new Color(0.20f, 0.22f, 0.28f) * (float)(0.3 + ksF) : new Color(1f, 0.98f, 0.94f).Lerp(new Color(1f, 0.7f, 0.5f), (float)Math.Clamp(1 - ws / 15, 0, 1)) * dzienC)
                    * (1 - 0.35f * zachm) + luna + new Color(1, 1, 1) * BlyskTeraz * 0.6f;
        var kolCien = (kolHoryzont * 0.78f).Lerp(new Color(0.40f, 0.42f, 0.46f).Lerp(new Color(0.17f, 0.18f, 0.21f), zachm) * dzienC, Math.Min(1, zachm * 1.3f)) + luna * 0.8f + new Color(1, 1, 1) * BlyskTeraz * 0.4f;
        foreach (var m in new[] { matChmury, matChmuryGora })
        {
            m.SetShaderParameter("kolor_slonca", kolSl);
            m.SetShaderParameter("kolor_cienia", kolCien);
            m.SetShaderParameter("kolor_mgly", kolHoryzont);
            m.SetShaderParameter("zachm", zachm);
        }
        // cienie chmur na wodzie: przesunięcie wzdłuż promienia słońca do podstawy (słońce nisko = długie cienie)
        matOcean.SetShaderParameter("cien_przes", new Vector2(kier.X, kier.Z) / Math.Max(kier.Y, 0.15f) * (float)Pogoda.Podstawa);
        matOcean.SetShaderParameter("zachm", zachm);
        matOcean.SetShaderParameter("wzburzenie", (float)Math.Clamp((Pogoda.WiatrKt - 12) / 16, 0, 1));
        AktualizujKurtyny(kameraLok, czas, mgla);
        matOcean.SetShaderParameter("cien_sila", ksiezycowe ? 0.3f * (float)ksF : Mathf.Clamp((float)ws / 5, 0, 1));

        // --- deszcz wokół kamery: krople spadają ~9 m/s z wiatrem; względem kamery dochodzi prędkość samolotu ---
        DeszczTu = kamSw.Y < Pogoda.Podstawa + 50 ? (float)Pogoda.Deszcz(kamSw.X, kamSw.Z, czas) : 0;
        bool pada = DeszczTu > 0.02 && deszcz.Visible;
        if (pada)
        {
            var wiatr = new Vector3((float)Pogoda.DryfX * 0.8f, -9f, (float)Pogoda.DryfZ * 0.8f);
            var wzgl = wiatr - new Vector3((float)vSam.X, (float)vSam.Y, (float)vSam.Z);
            float v = Math.Max(wzgl.Length(), 1f);
            double zycie = Math.Clamp(36 / v, 0.3, 1.6);
            if (Math.Abs(deszcz.Lifetime - zycie) > 0.15) deszcz.Lifetime = zycie;
            deszcz.Direction = wzgl / v;
            deszcz.InitialVelocityMin = deszcz.InitialVelocityMax = v;
            // układ kropli jedzie z kamerą (LocalCoords), więc prędkość kropli = względem kamery; pojawiają się „pod prąd”,
            // żeby przelatywały przez okolice kamery
            deszcz.Position = kameraLok - wzgl / v * (float)(v * zycie * 0.5);
            int ile = Math.Max(60, (int)(900 * DeszczTu));
            if (Math.Abs(ile - deszcz.Amount) > 150) deszcz.Amount = ile;   // zmiana liczby restartuje układ — rzadko
            var bm = (BoxMesh)deszcz.Mesh;
            float dl = Math.Clamp(v * 0.022f, 0.25f, 1.8f);
            if (Math.Abs(bm.Size.Y - dl) > 0.1f) bm.Size = new Vector3(0.012f, dl, 0.012f);
            matDeszczu.SetShaderParameter("kolor", mgla * 1.15f + new Color(0.05f, 0.05f, 0.05f) * dzien);
            matDeszczu.SetShaderParameter("alfa", 0.12f + 0.16f * DeszczTu);
        }
        if (deszcz.Emitting != pada) deszcz.Emitting = pada;
    }

    // ---- kurtyny deszczu widoczne z daleka: dwa pierścienie wokół kamery (3,5 i 9 km), shader bierze deszcz z pola w miejscu,
    // gdzie pierścień przecina świat — pod chmurą deszczową widać szarą, prążkowaną ścianę opadu od podstawy do wody ----
    readonly MeshInstance3D[] kurtyny = new MeshInstance3D[2];
    ShaderMaterial? matKurtyn;

    void AktualizujKurtyny(Vector3 kameraLok, double czas, Color mgla)
    {
        if (matKurtyn == null)
        {
            matKurtyn = new ShaderMaterial { Shader = GD.Load<Shader>("res://shadery/kurtyny.gdshader") };
            float[] r = { 3500, 9000 };
            for (int i = 0; i < 2; i++)
            {
                kurtyny[i] = new MeshInstance3D
                {
                    Mesh = new CylinderMesh { TopRadius = r[i], BottomRadius = r[i], Height = 1, RadialSegments = 96, Rings = 1, CapTop = false, CapBottom = false },
                    MaterialOverride = matKurtyn, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                };
                kurtyny[i].ExtraCullMargin = 2000;
                AddChild(kurtyny[i]);
            }
        }
        bool sa = Pogoda.Deszczu > 0 && chmury.Visible;
        for (int i = 0; i < 2; i++)
        {
            kurtyny[i].Visible = sa;
            if (!sa) continue;
            float h = (float)Pogoda.Podstawa + 60;
            kurtyny[i].Scale = new Vector3(1, h, 1);
            kurtyny[i].Position = new Vector3(kameraLok.X, h * 0.5f - (float)poczatekY, kameraLok.Z);
        }
        if (!sa) return;
        matKurtyn.SetShaderParameter("pole", poleTex);
        matKurtyn.SetShaderParameter("okres", (float)Pogoda.Okres);
        matKurtyn.SetShaderParameter("dryf", new Vector2((float)Pogoda.DryfX, (float)Pogoda.DryfZ));
        matKurtyn.SetShaderParameter("prog_deszczu", (float)(1 - Pogoda.Deszczu));
        matKurtyn.SetShaderParameter("przesuniecie", przesKurtyn);
        matKurtyn.SetShaderParameter("czas", (float)czas);
        matKurtyn.SetShaderParameter("kolor", mgla * 0.75f);
        matKurtyn.SetShaderParameter("podstawa", (float)Pogoda.Podstawa);
        matKurtyn.SetShaderParameter("wys0", -(float)poczatekY);
    }

    /// <summary>Krople deszczu (Ustawienia: wyłączone chmury = też bez kropli).</summary>
    public void DeszczWidoczny(bool wl) => deszcz.Visible = wl;
}
