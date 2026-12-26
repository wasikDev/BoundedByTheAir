// Pogoda i pora dnia w obrazie (dane: Sim/Pogoda.cs, zegar misji z telemetrii): słońce albo księżyc jako jedno światło
// kierunkowe, kolory nieba (shadery/niebo.gdshader), mgła z widzialności (deszcz, wnętrze chmury), cienie chmur na wodzie
// i na samolocie, kreski deszczu wokół kamery, błyskawice w burzy. Wszystko liczone u każdego gracza z tych samych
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
    const float MglaKabiny = 0.001f;
    /// <summary>0 noc … 1 pełny dzień (wysokość słońca) — m.in. jasność smug pocisków (Strzelanie).</summary>
    public static float DzienTeraz = 1;
    public float WysWierzchow = 1500;
    /// <summary>Ekspozycja w dzień (AgX); w nocy rośnie do 2,2, żeby księżycowa noc była czytelna.</summary>
    public float Ekspozycja = 1.0f;
    float adaptacja = 1;
    /// <summary>Adaptacja oka (1 w dzień, do 3,5 w nocy) — lampy kabinowe ją uwzględniają (KokpitMechanik).</summary>
    public float Adaptacja => adaptacja;
    /// <summary>Adaptacja oka we wnętrzu kadłuba (2026-12-21, user: „powinno być tak ciemno w środku w południe?”).
    /// Ekspozycja była ustawiona na zewnątrz, więc wnętrze, do którego światło wpada tylko oknami, wychodziło prawie czarne.
    /// Oko w kabinie otwiera się o 1–2 działki: cel zależy od przedziału (Gra: SwiatloKabiny.AdaptacjaPrzedzialu),
    /// dochodzi do niego w ok. 1,5 s. W nocy (adaptacja już wysoka) wygasa, żeby nie rozświetlać lamp.</summary>
    public float CelAdaptacjiWnetrza = 1;
    float adaptacjaWnetrza = 1;
    public float AdaptacjaWnetrza => adaptacjaWnetrza;
    /// <summary>Światło nieba z góry (sklepienie, z zachmurzeniem) — wnętrze kadłuba (SwiatloKabiny).</summary>
    public Color SwiatloNieba => kolSklepienie;
    /// <summary>Deszcz przy kamerze 0..1 i to, czy kamera jest w chmurze (dźwięk, szyby).</summary>
    public float DeszczTu, ChmuraTu;
    /// <summary>Jasność błysku 0..1 w tej klatce; numer i odległość ostatniego wyładowania (grzmot w Dzwiek).</summary>
    public float BlyskTeraz;
    /// <summary>Światło błysku wpadające do wnętrza (SwiatloKabiny), po adaptacji oka.</summary>
    public float BlyskKabiny;
    public int BlyskNr = -1;
    public double BlyskOdl;

    ImageTexture? poleTex;
    int wersjaPola = -1;
    MeshInstance3D deszcz = null!;
    W3 dryfDeszczu;
    ShaderMaterial matDeszczu = null!;
    float cienSlonca = 1, swiatloWyg = -1;
    double poczatekY;
    Vector2 przesKurtyn;
    double niebo_wys = -999, niebo_zachm = -1, niebo_t = -99, niebo_h = -1e4;
    Color kolHoryzont = new(0.62f, 0.74f, 0.87f);
    // z atmosfery (RozpraszanieNieba.cs): światło nieba z góry, słońce po przejściu przez atmosferę przy kamerze i przy chmurach
    Color kolSklepienie = new(0.3f, 0.45f, 0.7f), slonceTu = new(1, 0.95f, 0.88f), slonceChmury = new(1, 0.95f, 0.88f);

    void ZbudujPogode()
    {
        matDeszczu = new ShaderMaterial { Shader = GD.Load<Shader>("res://shadery/deszcz.gdshader") };
        deszcz = new MeshInstance3D { Mesh = SiatkaDeszczu(), MaterialOverride = matDeszczu, Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        deszcz.CustomAabb = new Aabb(new Vector3(-50, -50, -50), new Vector3(100, 100, 100));
        AddChild(deszcz);
        ZbudujPiorun();
    }

    /// <summary>Kreski deszczu: miejsce w pudełku w VERTEX, rogi w UV, rozmiar pudełka i los w UV2 (deszcz.gdshader).</summary>
    static ArrayMesh SiatkaDeszczu()
    {
        int[] ile = { 1100, 2200, 2700 };   // bliskie, średnie, dalekie (zgadnięte: gęsto, ale bez „zasłony”)
        var los = new Random(1944);
        var v = new System.Collections.Generic.List<Vector3>(); var uv = new System.Collections.Generic.List<Vector2>();
        var uv2 = new System.Collections.Generic.List<Vector2>(); var idx = new System.Collections.Generic.List<int>();
        for (int w = 0; w < 3; w++)
            for (int i = 0; i < ile[w]; i++)
            {
                var c = new Vector3(los.NextSingle(), los.NextSingle(), los.NextSingle()); float r = los.NextSingle();
                int b = v.Count;
                for (int k = 0; k < 4; k++) { v.Add(c); uv.Add(new Vector2(k % 2 * 2 - 1, k / 2 * 2 - 1)); uv2.Add(new Vector2(w, r)); }
                idx.AddRange(new[] { b, b + 1, b + 2, b + 1, b + 3, b + 2 });
            }
        var a = new Godot.Collections.Array(); a.Resize((int)Mesh.ArrayType.Max);
        a[(int)Mesh.ArrayType.Vertex] = v.ToArray(); a[(int)Mesh.ArrayType.TexUV] = uv.ToArray();
        a[(int)Mesh.ArrayType.TexUV2] = uv2.ToArray(); a[(int)Mesh.ArrayType.Index] = idx.ToArray();
        var m = new ArrayMesh(); m.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, a);
        return m;
    }

    void PrzeladujPole()
    {
        wersjaPola = Pogoda.Wersja;
        var bajty = new byte[Pogoda.Pole.Length * 4];
        Buffer.BlockCopy(Pogoda.Pole, 0, bajty, 0, bajty.Length);
        var img = Image.CreateFromData(Pogoda.N, Pogoda.N, false, Image.Format.Rf, bajty);
        if (poleTex == null) poleTex = ImageTexture.CreateFromImage(img); else poleTex.Update(img);
        var dryf = new Vector2((float)Pogoda.DryfX, (float)Pogoda.DryfZ);
        foreach (var m in new[] { matChmury })
        {
            m.SetShaderParameter("pole", poleTex);
            m.SetShaderParameter("okres", (float)Pogoda.Okres);
            m.SetShaderParameter("dryf", dryf);
        }
        matOcean.SetShaderParameter("pole_chmur", poleTex);
        matOcean.SetShaderParameter("chmury_okres", (float)Pogoda.Okres);
        matOcean.SetShaderParameter("chmury_dryf", dryf);
        niebo_t = -99;   // wymuś przeliczenie nieba
    }

    static float Zachm(double pokrycie) => (float)Math.Clamp(pokrycie * pokrycie * 0.95, 0, 0.92);   // burza 0,89: niebo zasnute

    /// <summary>Zachmurzenie dla światła w miejscu kamery. Przed ciemniejszym frontem rośnie wcześniej niż same chmury nad głową: kowadło burzy
    /// wysuwa się przed nią i zasłania słońce (od 16 km przed czołem, najwyżej 75 % pełnej pokrywy; oba zgadnięte).</summary>
    static float ZachmSwiatla(double x, double z)
    {
        float tu = Zachm(Pogoda.Pokrycie);
        if (!Pogoda.WTrakcieZmiany) return tu;
        float a = Zachm(Pogoda.Strona(0).Pokr), b = Zachm(Pogoda.Strona(1).Pokr);
        double zaCzolem = x * Pogoda.FrontX + z * Pogoda.FrontZ - Pogoda.Linia + Pogoda.SzerFrontu / 2;   // m, ujemne = przed czołem
        return b <= a ? tu : Math.Max(tu, Mathf.Lerp(a, b, 0.75f * Mathf.SmoothStep(-16000f, 0f, (float)zaCzolem)));
    }

    /// <summary>Co klatkę: układy po obu stronach frontu dla chmur, cieni na wodzie i kurtyn deszczu. Do 2026-12-26 próg pokrycia szedł
    /// do shaderów tylko przy nowym polu, więc przy zmianie pogody w locie na niebie nic się nie zmieniało.</summary>
    void UstawFront(double pocY)
    {
        var a = Pogoda.Strona(0); var b = Pogoda.Strona(1);
        Vector2 V(double x, double y) => new((float)x, (float)y);
        var front = Pogoda.WTrakcieZmiany ? new Vector4((float)Pogoda.FrontX, (float)Pogoda.FrontZ, (float)Pogoda.Linia, (float)(1 / Pogoda.SzerFrontu)) : new Vector4(1, 0, -1e9f, 1e-4f);
        // światło pod pokrywą jak w AktualizujPogode (słońce, niebo, morze zależnie od zachmurzenia), tu jako stosunek do miejsca kamery;
        // najwyżej 4×, żeby pogodna strona widziana spod burzy nie była przepalona
        float zt = zachmTu, za = Zachm(a.Pokr), zb = Zachm(b.Pokr);
        static float Pokrywa(float z) => 1 - 0.75f * z * z * z;
        static float Szar(float z) => 1 - z + z * (0.85f - 0.3f * z * z);
        static float Sl(float z) => (1 - 0.5f * z) * Pokrywa(z);
        static float Nb(float z) => (1 - 0.45f * z * z) * Pokrywa(z) * Szar(z);
        static float Dl(float z) => (1 - 0.5f * z) * Pokrywa(z) * Szar(z);
        float S(Func<float, float> f, float z) => Math.Min(4, f(z) / f(zt));
        jasDolu = new Vector2(S(Dl, za), S(Dl, zb));
        // tylko gdy front jest ciemniejszy niż niebo nad nami; najwyżej do 0,35 jasności dymki (zgadnięte)
        float cienMgly = Pogoda.WTrakcieZmiany ? Mathf.Clamp(jasDolu.Y, 0.35f, 1) : 1;
        foreach (var m in new[] { matChmury, matOcean, matKurtyn })
        {
            if (m == null) continue;
            m.SetShaderParameter("front", front); m.SetShaderParameter("cien_mgly", cienMgly);
            m.SetShaderParameter("prog_ab", V(1 - a.Pokr, 1 - b.Pokr));
            m.SetShaderParameter("skala_ab", V(a.Pokr * 0.6, b.Pokr * 0.6));
            m.SetShaderParameter("prog_deszczu_ab", V(1 - a.Deszcz, 1 - b.Deszcz));
        }
        matChmury.SetShaderParameter("podstawa_ab", V(a.Podst - pocY, b.Podst - pocY));
        matChmury.SetShaderParameter("wierzch_ab", V(a.Podst + Math.Clamp(a.Grub, 1400, 7000) - pocY, b.Podst + Math.Clamp(b.Grub, 1400, 7000) - pocY));
        matChmury.SetShaderParameter("zachm_ab", new Vector2(za, zb));
        matChmury.SetShaderParameter("jas_slonca", new Vector2(S(Sl, za), S(Sl, zb)));
        matChmury.SetShaderParameter("jas_nieba", new Vector2(S(Nb, za), S(Nb, zb)));
        matChmury.SetShaderParameter("jas_dolu", jasDolu);
        // wierzchołki: tam, gdzie kłęby średnio się kończą (w burzy wysoko, ale nie wyżej niż 6 km)
        WysWierzchow = (float)Math.Min(Pogoda.Podstawa + 6000, Pogoda.Podstawa + 0.6 * Pogoda.Grubosc);
    }
    Vector2 jasDolu = Vector2.One;
    float zachmTu;   // z ZachmSwiatla, wspólne dla nieba, światła i chmur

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

    // noc: dno nieba (poświata, światło gwiazd) — atmosfera z rozpraszania daje przy słońcu < −10° prawie czerń
    static readonly (double, Color)[] KNocZenit =
    {
        (-18, new Color(0.002f, 0.004f, 0.012f)), (-10, new Color(0.006f, 0.012f, 0.035f)), (-3, new Color(0.004f, 0.008f, 0.02f)), (0, new Color(0, 0, 0)),
    };
    static readonly (double, Color)[] KNocHoryzont =
    {
        (-18, new Color(0.006f, 0.010f, 0.022f)), (-10, new Color(0.02f, 0.025f, 0.05f)), (-3, new Color(0.01f, 0.012f, 0.025f)), (0, new Color(0, 0, 0)),
    };

    static Color C(Vector3 v) => new(v.X, v.Y, v.Z);

    // --- panorama nieba do odbić w oceanie ---
    // Materiał wody nie może próbkować nieba z shadera nieba, a mapa odbić Godota przy chropowatej wodzie pod kątem
    // ściera odbicie do kilku % i miesza w nie ciemne „pod horyzontem” (o zmierzchu i w nocy woda wychodziła czarna).
    // Liczymy więc górną półkulę tymi samymi wzorami co niebo.gdshader (RozpraszanieNieba + dno nocy + szarość pokrywy)
    // w 32×12 kierunkach (wiersz v = √(sin wysokości) — gęściej przy horyzoncie), tylko gdy zmienia się niebo (≤ co 20 s).
    const int PanW = 32, PanH = 12;
    Image? panImg;
    ImageTexture? panTex;

    Vector3 panSk; Color panNz, panNh; float panZachm; bool panTeraz;

    void OdswiezPanorame(Vector3 sk, double h, Color nz, Color nh, float zachm, W3 kam, double czas, Color kolChm, Color mgla, float gestMgly)
    {
        panImg ??= Image.CreateEmpty(PanW, PanH, true, Image.Format.Rgbah);
        var s = sk.Normalized();
        for (int y = 0; y < PanH; y++)
        {
            float v = (y + 0.5f) / PanH, dy = v * v, c = Mathf.Sqrt(1 - dy * dy);
            var noc = nh.Lerp(nz, Mathf.Pow(dy, 0.45f));
            for (int x = 0; x < PanW; x++)
            {
                float a = (x + 0.5f) / PanW * Mathf.Tau;
                var k = RozpraszanieNieba.Niebo(new Vector3(Mathf.Sin(a) * c, dy, -Mathf.Cos(a) * c), s, h) + new Vector3(noc.R, noc.G, noc.B);
                float lum = k.X * 0.3f + k.Y * 0.55f + k.Z * 0.15f;
                k = k.Lerp(new Vector3(lum * 0.92f, lum * 0.95f, lum) * (0.85f - 0.3f * zachm * zachm), zachm);
                // chmury widziane z wody pod kamerą: pole pogody na drodze promienia przez warstwę (nisko nad horyzontem
                // promień przecina wiele chmur, więc pokrycie rośnie ku horyzontowi)
                float pokr = 0, jas = 1;
                if (Pogoda.Pokrycie > 0)
                {
                    double l0 = Pogoda.Podstawa / dy, dl = Math.Max(Pogoda.Grubosc, 300) / dy;
                    int m = Math.Clamp((int)(dl / 2500), 1, 5);
                    double prz = 1;
                    for (int i = 0; i < m; i++)
                    {
                        double l = Math.Min(l0 + dl * (i + 0.5) / m, 120000) * c;
                        prz *= 1 - Pogoda.Gestosc(kam.X + Math.Sin(a) * l, kam.Z - Math.Cos(a) * l, czas);
                    }
                    pokr = (float)(1 - prz);
                    double ls = Math.Min(l0 + dl * 0.5, 38000) * c;
                    jas = Mathf.Lerp(jasDolu.X, jasDolu.Y, (float)Pogoda.Udzial(kam.X + Math.Sin(a) * ls, kam.Z - Math.Cos(a) * ls));   // za frontem ciemniej
                }
                // dalekie chmury giną w mgiełce koloru horyzontu (jak w chmury.gdshader)
                float zm = 1 - Mathf.Exp(-(float)Math.Min(Pogoda.Podstawa / dy, 1e6) * gestMgly);
                var kc = (new Vector3(kolChm.R, kolChm.G, kolChm.B) * jas).Lerp(new Vector3(mgla.R, mgla.G, mgla.B), zm);
                k = k.Lerp(kc, pokr);
                panImg.SetPixel(x, y, new Color(k.X, k.Y, k.Z));
            }
        }
        panImg.GenerateMipmaps();
        if (panTex == null)
        {
            panTex = ImageTexture.CreateFromImage(panImg);
            matOcean.SetShaderParameter("niebo_pan", panTex);
            matOcean.SetShaderParameter("niebo_pan_jest", true);
        }
        else panTex.Update(panImg);
    }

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
        float zachm = zachmTu = ZachmSwiatla(kamSw.X, kamSw.Z);
        double ksF = Pogoda.Oswietlenie * Math.Clamp(wk / 20, 0, 1);

        // --- niebo: tylko przy zmianie (mapa odbić kosztuje; atmosfera na CPU ~13 promieni) ---
        double hKam = Math.Clamp(kamSw.Y, 2, 9000);
        if (Math.Abs(ws - niebo_wys) > 0.3 || Math.Abs(zachm - niebo_zachm) > 0.02 || Math.Abs(hKam - niebo_h) > 150 || czas - niebo_t > 20 || czas < niebo_t)
        {
            niebo_wys = ws; niebo_zachm = zachm; niebo_t = czas; niebo_h = hKam;
            var sk = Kierunek(ws, azs);
            var nz = Lerp3(ws, KNocZenit) + new Color(0.010f, 0.020f, 0.050f) * (float)ksF;
            var nh = Lerp3(ws, KNocHoryzont) + new Color(0.020f, 0.030f, 0.060f) * (float)ksF;
            var trKam = RozpraszanieNieba.Slonce(sk, hKam);
            float mx = Math.Max(trKam.X, Math.Max(trKam.Y, trKam.Z));
            slonceTu = mx > 1e-4f ? C(trKam / mx) : new Color(1f, 0.5f, 0.25f);
            slonceChmury = C(RozpraszanieNieba.Slonce(sk, Pogoda.Podstawa + 400));
            // nisko nad horyzontem pojedyncze rozpraszanie daje czysty pomarańcz; wielokrotne rozpraszanie w chmurze i światło
            // nieba go łagodzą — 35 % w stronę szarości (C: dobrane do zdjęć zachodów, nie z modelu)
            float lsc = slonceChmury.R * 0.3f + slonceChmury.G * 0.55f + slonceChmury.B * 0.15f;
            slonceChmury = slonceChmury.Lerp(new Color(lsc, lsc, lsc), 0.5f * Mathf.Clamp(1 - (float)ws / 15, 0, 1));
            matNieba.SetShaderParameter("slonce_kier", sk);
            matNieba.SetShaderParameter("wys", (float)hKam);
            matNieba.SetShaderParameter("sila", (float)RozpraszanieNieba.Sila);
            matNieba.SetShaderParameter("mie", (float)RozpraszanieNieba.Mie);
            matNieba.SetShaderParameter("noc_zenit", nz);
            matNieba.SetShaderParameter("noc_horyzont", nh);
            matNieba.SetShaderParameter("slonce_sila", (float)Math.Clamp((ws + 1) / 3, 0, 1) * (1 - zachm));
            matNieba.SetShaderParameter("slonce_kol", slonceTu);
            matNieba.SetShaderParameter("ksiezyc_kier", Kierunek(wk, azk));
            matNieba.SetShaderParameter("ksiezyc_sila", (float)Math.Clamp((wk + 1) / 3, 0, 1) * (float)Math.Clamp(1 - (ws + 6) / 10, 0.25, 1));
            matNieba.SetShaderParameter("faza", (float)Pogoda.FazaKsiezyca);
            matNieba.SetShaderParameter("gwiazdy", (float)Math.Clamp(-(ws + 6) / 8, 0, 1) * Math.Clamp(1 - zachm * 1.3f, 0, 1));
            matNieba.SetShaderParameter("zachm", zachm);
            panSk = sk; panNz = nz; panNh = nh; panZachm = zachm; panTeraz = true;
            // pełna pokrywa: pod burzą światła jest kilka razy mniej (zachmurzenie 5/8 prawie bez zmian)
            float ciemno = 1 - 0.75f * zachm * zachm * zachm;
            var hor = (C(RozpraszanieNieba.Horyzont(sk, hKam, out _)) + nh) * ciemno;
            matNieba.SetShaderParameter("dol", hor * 0.12f);
            float lum = hor.R * 0.3f + hor.G * 0.55f + hor.B * 0.15f;
            kolHoryzont = hor.Lerp(new Color(lum, lum, lum * 1.05f) * (0.85f - 0.3f * zachm * zachm), zachm);
            matNieba.SetShaderParameter("mgla", kolHoryzont);
            var skl = C(RozpraszanieNieba.Sklepienie(sk, Pogoda.Podstawa + 400)) + nz;
            float ls = skl.R * 0.3f + skl.G * 0.55f + skl.B * 0.15f;
            // adaptacja oka: o zmierzchu i w nocy ekspozycja rośnie (część spadku jasności nieba, nie całość)
            adaptacja = Mathf.Clamp(Mathf.Pow(0.27f / Math.Max(ls, 1e-5f), 0.55f), 1f, 3.5f);
            skl *= ciemno; ls *= ciemno;
            kolSklepienie = skl.Lerp(new Color(ls, ls, ls * 1.05f) * (0.85f - 0.3f * zachm * zachm), zachm);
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
            : 1.9f * Math.Max(slonceChmury.R * 0.3f + slonceChmury.G * 0.55f + slonceChmury.B * 0.15f, 0.08f * (float)Math.Clamp((ws + 1) / 3, 0, 1)) * cienSlonca * zachmSw;
        // kolor słońca z przejścia przez atmosferę (w południe lekko ciepły, o zachodzie pomarańczowo-czerwony)
        Color kol = ksiezycowe ? new Color(0.55f, 0.65f, 0.95f) : slonceTu;
        Slonce.LightColor = kol;

        // --- błyskawice: rozbłysk otoczenia, grzmot w Dzwiek z opóźnieniem ---
        BlyskTeraz = (float)Pogoda.Blysk(czas, out var piorun);
        if (PiorunProba is Pogoda.Piorun pp) (piorun, BlyskTeraz) = (pp, (float)Math.Clamp(9000 / pp.Odl, 0.25, 1));
        if (BlyskTeraz > 0 && piorun.Nr != BlyskNr) { BlyskNr = piorun.Nr; BlyskOdl = piorun.Odl; NowyPiorun(piorun, kamSw); }
        // rozjaśnienie całej sceny; do 2026-12-24 było trzy razy mocniejsze i bieliło cały obraz (w nocy jak w dzień), więc pioruna nie było
        // na czym zobaczyć. Teraz chmurę wokół kanału rozświetla blysk_kol (Pioruny.cs). Dodatki stałe dzielone przez adaptację oka.
        float blyskSc = BlyskTeraz * 0.3f, blyskD = blyskSc / adaptacja;
        Slonce.LightEnergy = energia + BlyskTeraz * 0.8f / (adaptacja * adaptacja);   // w nocy słabo: inaczej morze robiło się niebieskie jak w dzień
        BlyskKabiny = BlyskTeraz * 0.6f / (adaptacja * adaptacja);
        matOcean.SetShaderParameter("kier_slonca", kier);
        matOcean.SetShaderParameter("kolor_slonca", Slonce.LightColor * Slonce.LightEnergy);

        // --- otoczenie: mgła, ekspozycja ---
        var env = Otoczenie.Environment;
        double widz = Pogoda.WidzialnoscW(kamSw, czas);
        // mgła sceny liczy się od oka, więc w chmurze (0,05 1/m) wypełniałaby też kabinę. Z kabiny dostaje najwyżej MglaKabiny
        // (2 % na 20 m), a resztę dokłada shader chmur, dopiero za własnym samolotem
        float gestMgly = Math.Max(MglaUstawien, (float)(3.0 / widz));
        env.FogDensity = widokZKabiny && chmury.Visible ? Math.Min(gestMgly, Math.Max(MglaKabiny, MglaUstawien)) : gestMgly;
        matChmury.SetShaderParameter("mgla_za_kabina", gestMgly - env.FogDensity);
        var mgla = kolHoryzont;
        // w chmurze: biel tylko w jasnym cumulusie; w burzowej chmurze ciemnoszaro (AgX i adaptacja nie mogą jej rozjaśnić do bieli)
        if (ChmuraTu > 0) mgla = mgla.Lerp(new Color(0.75f, 0.77f, 0.8f) * (0.15f + 0.85f * dzien) * (1 - 0.85f * zachm * zachm * zachm) / adaptacja, ChmuraTu);
        // pod pełną pokrywą mgła ma kolor szarego światła, nie nieba w kierunku patrzenia (z góry morze wychodziło beżowe, z odbiciem słońca)
        env.FogAerialPerspective = 0.75f * (1 - zachm);
        // błyskawica rozjaśnia całą mgłę naraz i tyle samo co niebo (BackgroundEnergyMultiplier niżej): scenę, chmury w oddali i kurtyny deszczu.
        // Do 2026-12-24 biała robiła się tylko mgła sceny, więc przy każdym błysku morze świeciło jasnym pasem pod czarnymi chmurami.
        // Stały dodatek jest dla nocy, gdy sama mgła jest prawie czarna (wielkość zgadnięta)
        mgla = mgla * (1 + 4 * blyskSc) + new Color(0.85f, 0.88f, 1f) * (0.10f + 0.25f * (1 - dzien)) * blyskD;
        mgla.A = 1;
        env.FogLightColor = mgla;
        {   // wnętrze: cel z przedziału, słabnie, gdy noc już podbiła adaptację (3,5 = pełna noc → bez dodatku)
            float cel = 1 + (CelAdaptacjiWnetrza - 1) * Mathf.Clamp((3.5f - adaptacja) / 2.5f, 0, 1);
            adaptacjaWnetrza += (cel - adaptacjaWnetrza) * (float)(1 - Math.Exp(-dt / 1.5));
        }
        env.TonemapExposure = Ekspozycja * adaptacja * adaptacjaWnetrza * (1 - 0.12f * zachm);
        env.AmbientLightEnergy = 1f + blyskSc * 3f;
        env.BackgroundEnergyMultiplier = 1f + blyskSc * 4f;
        matOcean.SetShaderParameter("niebo_energia", env.BackgroundEnergyMultiplier);
        matOcean.SetShaderParameter("gwiazdy", (float)Math.Clamp(-(ws + 6) / 8, 0, 1) * Math.Clamp(1 - zachm * 1.3f, 0, 1));

        // --- chmury: światło z atmosfery (słońce po przejściu do wysokości chmur, sklepienie nieba, odbicie od morza) ---
        // skala: niebo w shaderze = Sila · rozpraszanie; chmura (albedo ~0,9, wielokrotne rozpraszanie) ≈ Sila/4π · słońce
        var luna = new Color(1f, 0.55f, 0.32f) * (float)(0.25 * Math.Exp(-Math.Pow((ws - 1) / 5, 2))) * (1 - zachm);
        var blysk = new Color(1, 1, 1) * blyskD;
        var kolSl = (ksiezycowe ? new Color(0.20f, 0.22f, 0.28f) * (float)(0.05 + 0.25 * ksF) : slonceChmury * (float)(RozpraszanieNieba.Sila / (4 * Math.PI)))
                    * (1 - 0.5f * zachm) * (1 - 0.75f * zachm * zachm * zachm) + blysk * 1.2f;
        // w cieniu kowadła przed frontem światło jest rozproszone i chłodne; ciepłe słońce dawało brunatne chmury zamiast stalowych (odcień zgadnięty)
        float lk = kolSl.R * 0.3f + kolSl.G * 0.55f + kolSl.B * 0.15f;
        kolSl = kolSl.Lerp(new Color(lk * 0.90f, lk * 0.98f, lk * 1.14f), Mathf.Clamp(2 * (zachm - Zachm(Pogoda.Pokrycie)), 0, 1));
        var kolNieba = kolSklepienie * 1.6f * (1 - 0.45f * zachm * zachm) + luna + blysk * 0.8f;
        var kolDolu = (kolHoryzont * 0.4f + kolSl * 0.05f) * (1 - 0.5f * zachm) + luna * 0.5f + blysk * 0.4f;
        matChmury.SetShaderParameter("kier_slonca", ksiezycowe ? Kierunek(Math.Max(wk, 2), azk) : Kierunek(Math.Max(ws, 0.5), azs));
        matChmury.SetShaderParameter("kolor_slonca", kolSl);
        matChmury.SetShaderParameter("kolor_nieba", kolNieba);
        matChmury.SetShaderParameter("kolor_dolu", kolDolu);
        matChmury.SetShaderParameter("kolor_mgly", mgla);
        matChmury.SetShaderParameter("gestosc_mgly", gestMgly);
        AktualizujPiorun(kameraLok, kamSw, gestMgly);
        if (panTeraz)
        {   // spód chmury w odbiciu: światło od morza i nieba + trochę rozproszonego słońca (proporcje zgadnięte, jak chmury.gdshader u podstawy)
            panTeraz = false;
            var kolChm = kolDolu * 0.85f + kolNieba * 0.15f + kolSl * 0.1f;
            OdswiezPanorame(panSk, hKam, panNz, panNh, panZachm, kamSw, czas, kolChm, mgla, gestMgly);
        }
        // cienie chmur na wodzie: przesunięcie wzdłuż promienia słońca do podstawy (słońce nisko = długie cienie)
        matOcean.SetShaderParameter("cien_przes", new Vector2(kier.X, kier.Z) / Math.Max(kier.Y, 0.15f) * (float)Pogoda.Podstawa);
        matOcean.SetShaderParameter("zachm", zachm);
        matOcean.SetShaderParameter("wzburzenie", (float)Math.Clamp((Pogoda.WiatrKt - 12) / 16, 0, 1));
        AktualizujKurtyny(kameraLok, czas, mgla, gestMgly);
        matOcean.SetShaderParameter("cien_sila", ksiezycowe ? 0.3f * (float)ksF : Mathf.Clamp((float)ws / 5, 0, 1));

        // --- deszcz wokół kamery: krople spadają ~9 m/s z wiatrem; względem kamery dochodzi prędkość samolotu ---
        DeszczTu = kamSw.Y < Pogoda.Podstawa + 50 ? (float)Pogoda.Deszcz(kamSw.X, kamSw.Z, czas) : 0;
        bool pada = DeszczTu > 0.02 && deszczWl;
        // wiatr bieżący, nie dryf pola chmur: dryf po froncie zostaje z układu startowego (Pogoda.Ustaw)
        double kierW = Pogoda.WiatrZ * Jedn.Deg, vW = Pogoda.WiatrKt * Jedn.Kt;
        var wiatr = new W3(-Math.Sin(kierW) * vW, -9, Math.Cos(kierW) * vW);
        if (pada)
        {
            dryfDeszczu += wiatr * dt;
            static float Zawin(double x) => (float)(x - 90 * Math.Floor(x / 90));   // 90 m = wspólna wielokrotność pudełek
            var p = dryfDeszczu - kamSw;
            deszcz.Position = kameraLok;
            matDeszczu.SetShaderParameter("przes", new Vector3(Zawin(p.X), Zawin(p.Y), Zawin(p.Z)));
            matDeszczu.SetShaderParameter("pred", new Vector3((float)(wiatr.X - vSam.X), (float)(wiatr.Y - vSam.Y), (float)(wiatr.Z - vSam.Z)));
            matDeszczu.SetShaderParameter("ilosc", 0.15f + 0.85f * DeszczTu);
            matDeszczu.SetShaderParameter("kolor", (mgla * 1.25f + new Color(0.06f, 0.06f, 0.06f) * dzien).Lerp(new Color(0.85f, 0.88f, 1f), 0.4f * BlyskTeraz));
            matDeszczu.SetShaderParameter("alfa", 0.45f + 0.25f * DeszczTu);
        }
        deszcz.Visible = pada;

        // --- świat widziany przez wodę na szybach (szyby.gdshader) ---
        var sz = SamolotWizual.MatSzyby;
        if (panTex != null) { sz.SetShaderParameter("niebo_pan", panTex); sz.SetShaderParameter("niebo_pan_jest", true); }
        sz.SetShaderParameter("niebo_energia", env.BackgroundEnergyMultiplier * (1 - 0.75f * zachm * zachm * zachm));
        sz.SetShaderParameter("kol_mgly", mgla);
        sz.SetShaderParameter("gest_mgly", gestMgly);
        sz.SetShaderParameter("w_chmurze", Mathf.Clamp(ChmuraTu, 0, 1));
        sz.SetShaderParameter("wys", (float)Math.Max(kamSw.Y, 2));
        sz.SetShaderParameter("deszcz", DeszczTu);
    }

    // ---- kurtyny deszczu widoczne z daleka: trzy pierścienie wokół kamery (3,5, 9 i 18 km; najdalszy tylko, gdy idzie front), shader bierze deszcz z pola w miejscu,
    // gdzie pierścień przecina świat — pod chmurą deszczową widać szarą, prążkowaną ścianę opadu od podstawy do wody ----
    readonly MeshInstance3D[] kurtyny = new MeshInstance3D[3];
    ShaderMaterial? matKurtyn;

    void AktualizujKurtyny(Vector3 kameraLok, double czas, Color mgla, float gestMgly)
    {
        if (matKurtyn == null)
        {
            matKurtyn = new ShaderMaterial { Shader = GD.Load<Shader>("res://shadery/kurtyny.gdshader") };
            float[] r = { 3500, 9000, 18000 };
            for (int i = 0; i < 3; i++)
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
        var a = Pogoda.Strona(0); var b = Pogoda.Strona(1);
        bool sa = Math.Max(Pogoda.WTrakcieZmiany ? a.Deszcz : 0, b.Deszcz) > 0 && chmury.Visible;
        for (int i = 0; i < 3; i++)
        {
            kurtyny[i].Visible = sa && (i < 2 || Pogoda.WTrakcieZmiany);
            if (!kurtyny[i].Visible) continue;
            float h = (float)Math.Max(a.Podst, b.Podst) + 60;
            kurtyny[i].Scale = new Vector3(1, h, 1);
            kurtyny[i].Position = new Vector3(kameraLok.X, h * 0.5f - (float)poczatekY, kameraLok.Z);
        }
        if (!sa) return;
        matKurtyn.SetShaderParameter("pole", poleTex);
        matKurtyn.SetShaderParameter("okres", (float)Pogoda.Okres);
        matKurtyn.SetShaderParameter("dryf", new Vector2((float)Pogoda.DryfX, (float)Pogoda.DryfZ));
        matKurtyn.SetShaderParameter("przesuniecie", przesKurtyn);
        matKurtyn.SetShaderParameter("czas", (float)czas);
        matKurtyn.SetShaderParameter("kolor", mgla * 0.75f);
        matKurtyn.SetShaderParameter("kolor_mgly", mgla); matKurtyn.SetShaderParameter("gestosc_mgly", gestMgly);
        matKurtyn.SetShaderParameter("podstawa_ab", new Vector2((float)a.Podst, (float)b.Podst));
        matKurtyn.SetShaderParameter("jas_dolu", jasDolu);
        matKurtyn.SetShaderParameter("wys0", -(float)poczatekY);
    }

    /// <summary>Krople deszczu (Ustawienia: wyłączone chmury = też bez kropli).</summary>
    public void DeszczWidoczny(bool wl) { deszczWl = wl; if (!wl) deszcz.Visible = false; }
    bool deszczWl = true;
}
