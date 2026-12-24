// Bryły i efekty do awarii z katalogu (sekcja F): gaśnice w uchwytach, korba klap i jej przekładnia pod stropem (grodź 20),
// pompy ręczne (paliwo, zęza) z zaworem zęzy, płytka zrzutu paliwa i CO₂ przy tablicy mechanika, skrzynka lamp radia,
// ogień i dym w kadłubie, pożar silnika (płomień i dym w świecie), woda w przedziałach, miejsce przecieku.
// Proste bryły z kodu (jak okręty) — bez zmian w modelach. Pozycje w układzie modelu (x w prawo, h nad stępką, s od nosa),
// miejsca wg AN 01-35ED-1 rozdz. IV; dokładne miejsca w samolocie są założeniem gry (C).
using System;
using System.Collections.Generic;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class Kokpit
{
    static readonly Dictionary<string, (Ruch[] Ruchy, string Kotwica, float R)> WizAw = new()
    {
        ["GASNICA_1"] = (Array.Empty<Ruch>(), "AW_GASNICA_1", 0.10f),
        ["GASNICA_2"] = (Array.Empty<Ruch>(), "AW_GASNICA_2", 0.10f),
        ["GASNICA_3"] = (Array.Empty<Ruch>(), "AW_GASNICA_3", 0.12f),
        ["GASNICA_4"] = (Array.Empty<Ruch>(), "AW_GASNICA_4", 0.10f),
        ["OGIEN"] = (Array.Empty<Ruch>(), "AW_OGIEN", 0.6f),
        ["PRZECIEK"] = (Array.Empty<Ruch>(), "AW_PRZECIEK", 0.25f),
        ["ZEZA_WYBOR"] = (new[] { new Ruch("AW_ZEZA_ZAWOR", new Vector3(0, 0, 1), false, new[] { 0f, 40f, 80f, 120f, 160f, 200f }) }, "", 0.05f),
        ["ZEZA_POMPA"] = (new[] { new Ruch("AW_ZEZA_DZWIGNIA", new Vector3(1, 0, 0), false, new[] { 0f, -50f }) }, "", 0.08f),
        ["POMPA_PAL_RECZNA"] = (new[] { new Ruch("AW_POMPA_DZWIGNIA", new Vector3(1, 0, 0), false, new[] { 0f, -50f }) }, "", 0.08f),
        ["KLAPY_KORBA"] = (Array.Empty<Ruch>(), "AW_KORBA", 0.10f),
        ["KLAPY_KORBA_KREC"] = (Array.Empty<Ruch>(), "AW_PRZEKLADNIA", 0.12f),
        ["FE_ZRZUT_SR"] = (new[] { new Ruch("AW_ZRZUT_SR", new Vector3(1, 0, 0), false, new[] { 0f, -80f }) }, "", 0.012f),
        ["FE_ZRZUT_TYL"] = (new[] { new Ruch("AW_ZRZUT_TYL", new Vector3(1, 0, 0), false, new[] { 0f, -80f }) }, "", 0.012f),
        ["FE_ODLODZ_SKRZ"] = (new[] { new Ruch("AW_ODLODZ", new Vector3(1, 0, 0), false, new[] { 0f, -80f }) }, "", 0.012f),
        ["FE_CO2"] = (new[] { new Ruch("AW_CO2", new Vector3(0, 0, 1), true, new[] { 0f, 0.08f }) }, "", 0.03f),
        ["RADIO_LAMPY"] = (Array.Empty<Ruch>(), "AW_LAMPY", 0.15f),
        ["PODKLADKA_L"] = (Array.Empty<Ruch>(), "AW_PODKLADKA_L", 0.17f),
        ["PODKLADKA_P"] = (Array.Empty<Ruch>(), "AW_PODKLADKA_P", 0.17f),
        ["WLAZ_53"] = (new[] { new Ruch("AW_WLAZ_53", new Vector3(1, 0, 0), false, new[] { 0f, -95f }) }, "AW_WLAZ_53_UCHWYT", 0.12f),
    };

    // uchwyty gaśnic (AN: bombardier, mechanik, przejście przy pokładzie lotniczym 5 lb, kadłub tylny przed wieżyczką grzbietową;
    // rys. SAD s. 85 poz. 29), każda na ścianie: gródź 5, prawa burta, gródź 11, gródź 24. Do 2026-12-22 wisiały w powietrzu, a 3. w drzwiach.
    static readonly Vector3[] PozGasnic = { new(0.60f, 1.35f, 2.76f), new(1.115f, 2.55f, 6.30f), new(0.03f, 1.45f, 5.755f), new(0.36f, 1.85f, 12.12f) };
    static readonly Vector3[] SciankaGasnic = { Vector3.Back, Vector3.Right, Vector3.Forward, Vector3.Forward };   // w którą stronę jest ściana
    static readonly Vector3 PozPrzekladni = new(0.0f, 3.02f, 9.95f), PozKorbyUchwyt = new(-0.70f, 1.75f, 9.94f);

    readonly Node3D?[] gasnice = new Node3D?[4];
    Node3D? korba, ogienWezel, przeciekWezel;
    CpuParticles3D? ogienPlomien, ogienDym, przeciekStrumien;
    OmniLight3D? ogienSwiatlo;
    readonly MeshInstance3D?[] woda = new MeshInstance3D?[5]; readonly float[] wodaPoziom = new float[5];
    Vector3[] silnikiModel = { new(-3.6f, 3.6f, 6.5f), new(3.6f, 3.6f, 6.5f) };
    float czasEf;

    static StandardMaterial3D Mat(Color c, float metal = 0.3f, float szorst = 0.6f, Color? emisja = null) =>
        new() { AlbedoColor = c, Metallic = metal, Roughness = szorst, EmissionEnabled = emisja != null, Emission = emisja ?? Colors.Black };

    MeshInstance3D Bryla(Node parent, Mesh m, Material mat, Vector3 poz, Vector3? obrot = null, string nazwa = "")
    {
        var mi = new MeshInstance3D { Mesh = m, MaterialOverride = mat, Position = poz, RotationDegrees = obrot ?? Vector3.Zero, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        if (nazwa != "") mi.Name = nazwa;
        parent.AddChild(mi);
        return mi;
    }

    Node3D Wezel(string nazwa, Vector3 poz, Node? parent = null)
    {
        var n = new Node3D { Name = nazwa, Position = poz };
        (parent ?? this).AddChild(n);
        wezly[nazwa] = n; t0[nazwa] = n.Transform;
        return n;
    }

    // obrys poszycia na st. 2,435 (wysokość, półszerokość), zmierzony z PBM3D_gra.glb minus 5 mm
    static readonly Vector2[] ObrysGrodziTablicy =
    {
        new(2.50f, 1.077f), new(2.65f, 1.075f), new(2.80f, 1.064f), new(2.90f, 1.047f), new(3.00f, 1.017f), new(3.07f, 0.984f), new(3.15f, 0.943f), new(3.22f, 0.896f), new(3.28f, 0.840f),
        new(3.34f, 0.776f), new(3.38f, 0.710f), new(3.41f, 0.646f), new(3.45f, 0.552f), new(3.48f, 0.473f), new(3.51f, 0.392f), new(3.55f, 0.247f), new(3.57f, 0.160f), new(3.59f, 0.020f),
    };

    /// <summary>Gródź za tablicą pilotów (z dziobu widać było jej tył i szpary do kabiny) i drabinka na skrzydło w uchwytach.</summary>
    void PrzedzialyDrobne(Material zielen, Material stal)
    {
        var sciana = new StandardMaterial3D { AlbedoColor = new Color("687552"), Roughness = 0.75f, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
        const float s = 2.435f;
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        st.SetNormal(Vector3.Forward);
        for (int i = 0; i + 1 < ObrysGrodziTablicy.Length; i++)
        {
            var (a, b) = (ObrysGrodziTablicy[i], ObrysGrodziTablicy[i + 1]);
            Vector3 al = new(-a.Y, a.X, s), ap = new(a.Y, a.X, s), bl = new(-b.Y, b.X, s), bp = new(b.Y, b.X, s);
            foreach (var v in new[] { al, ap, bp, al, bp, bl }) st.AddVertex(v);
        }
        Bryla(this, st.Commit(), sciana, Vector3.Zero, null, "GRODZ_TABLICY");
        Bryla(this, new BoxMesh { Size = new Vector3(2.10f, 0.012f, 0.175f) }, sciana, new Vector3(0, 2.506f, 2.522f));   // zamknięcie do krawędzi podestu
        foreach (float x in new[] { -0.72f, -0.36f, 0f, 0.36f, 0.72f })   // usztywnienia od strony dziobu
        {
            float gora = 2.52f;
            for (float h = 2.52f; h < 3.58f && PolObrysu(h) > Mathf.Abs(x) + 0.03f; h += 0.01f) gora = h;
            Bryla(this, new BoxMesh { Size = new Vector3(0.022f, gora - 2.52f, 0.018f) }, sciana, new Vector3(x, (gora + 2.52f) / 2, s - 0.009f));
        }
        Bryla(this, new BoxMesh { Size = new Vector3(2.06f, 0.022f, 0.016f) }, sciana, new Vector3(0, 2.86f, s - 0.008f));

        // drabinka 85 do otworu 27 w spodzie skrzydła: złożona w uchwytach na grodzi przedniego dźwigara (st. 8,015), lewa strona
        const float xd = -0.62f, z = 7.978f;
        foreach (int zn in new[] { -1, 1 })
        {
            Bryla(this, new CylinderMesh { TopRadius = 0.016f, BottomRadius = 0.016f, Height = 1.86f, RadialSegments = 10 }, stal, new Vector3(xd + 0.17f * zn, 2.00f, z));
            foreach (float h in new[] { 1.45f, 2.55f }) Bryla(this, new BoxMesh { Size = new Vector3(0.06f, 0.03f, 0.05f) }, zielen, new Vector3(xd + 0.17f * zn, h, z + 0.008f));   // uchwyty
        }
        for (int k = 0; k < 7; k++)
            Bryla(this, new CylinderMesh { TopRadius = 0.011f, BottomRadius = 0.011f, Height = 0.34f, RadialSegments = 8 }, stal, new Vector3(xd, 1.17f + 0.27f * k, z), new Vector3(0, 0, 90));
    }

    static float PolObrysu(float h)
    {
        var o = ObrysGrodziTablicy;
        for (int i = 0; i + 1 < o.Length; i++) if (h <= o[i + 1].X) return Mathf.Lerp(o[i].Y, o[i + 1].Y, (h - o[i].X) / (o[i + 1].X - o[i].X));
        return 0;
    }

    /// <summary>Tworzy węzły i bryły elementów awarii (przed mapowaniem elementów w Zbuduj).</summary>
    void ZbudujAwarieWezly()
    {
        var czerwony = Mat(new Color(0.62f, 0.06f, 0.04f), 0.4f, 0.4f);
        var czarny = Mat(new Color(0.06f, 0.06f, 0.06f), 0.6f, 0.5f);
        var stal = Mat(new Color(0.55f, 0.56f, 0.58f), 0.8f, 0.35f);
        var zielen = Mat(new Color(0.30f, 0.34f, 0.24f), 0.2f, 0.7f);   // Interior Green
        var khaki = Mat(new Color(0.48f, 0.42f, 0.28f), 0.0f, 0.9f);

        var obejma = Mat(new Color(0.55f, 0.56f, 0.58f), 0.8f, 0.35f); obejma.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
        // gaśnice CO₂ w uchwytach: czerwona butla z czarną głowicą i lejkiem
        for (int i = 0; i < 4; i++)
        {
            var n = Wezel($"AW_GASNICA_{i + 1}", PozGasnic[i]);
            float h = i == 2 ? 0.50f : 0.40f, r = i == 2 ? 0.075f : 0.06f;
            var butla = new Node3D { Name = "butla" };
            n.AddChild(butla);
            Bryla(butla, new CylinderMesh { TopRadius = r, BottomRadius = r, Height = h, RadialSegments = 16 }, czerwony, Vector3.Zero);
            Bryla(butla, new CylinderMesh { TopRadius = 0.02f, BottomRadius = 0.03f, Height = 0.07f, RadialSegments = 10 }, czarny, new Vector3(0, h / 2 + 0.035f, 0));
            Bryla(butla, new CylinderMesh { TopRadius = 0.045f, BottomRadius = 0.012f, Height = 0.14f, RadialSegments = 10 }, czarny, new Vector3(0.06f, h / 2 + 0.02f, 0), new Vector3(0, 0, -60));
            var sc = SciankaGasnic[i]; bool wBok = Mathf.Abs(sc.X) > 0.5f;
            Bryla(n, new BoxMesh { Size = wBok ? new Vector3(0.012f, h * 0.8f, 0.10f) : new Vector3(0.10f, h * 0.8f, 0.012f) }, zielen, sc * (r + 0.010f));   // płyta na ścianie
            foreach (float y in new[] { -h * 0.2f, h * 0.25f })   // obejmy
                Bryla(n, new CylinderMesh { TopRadius = r + 0.004f, BottomRadius = r + 0.004f, Height = 0.025f, RadialSegments = 16, CapTop = false, CapBottom = false }, obejma, new Vector3(0, y, 0));
            Bryla(n, new BoxMesh { Size = new Vector3(r * 1.6f, 0.02f, r * 1.6f) }, stal, new Vector3(0, -h / 2 - 0.01f, 0));   // półeczka pod butlą
            gasnice[i] = butla;
        }

        // podkładki z checklistami pilotów na burtach przy fotelach (miejsce przypuszczalne — nad pokrywą skrzynki na dane/mapy, za reflektorkiem)
        foreach (var (nazwa, strona) in new[] { ("AW_PODKLADKA_L", -1f), ("AW_PODKLADKA_P", 1f) })
        {
            var pod = Wezel(nazwa, new Vector3(strona * 1.075f, 3.13f, 3.78f));
            var drewno = Mat(new Color(0.34f, 0.24f, 0.15f), 0.0f, 0.85f);
            var papier = Mat(new Color(0.88f, 0.85f, 0.74f), 0.0f, 0.95f);
            Bryla(pod, new BoxMesh { Size = new Vector3(0.012f, 0.32f, 0.23f) }, drewno, Vector3.Zero, new Vector3(0, 0, strona * -4));   // płyta pochylona ku górze od ściany
            Bryla(pod, new BoxMesh { Size = new Vector3(0.004f, 0.27f, 0.20f) }, papier, new Vector3(-strona * 0.0085f, -0.01f, 0));
            Bryla(pod, new BoxMesh { Size = new Vector3(0.016f, 0.03f, 0.12f) }, stal, new Vector3(-strona * 0.011f, 0.14f, 0));          // zacisk
            for (int w = 0; w < 6; w++)   // „maszynopis”: ciemne wiersze
                Bryla(pod, new BoxMesh { Size = new Vector3(0.001f, 0.006f, w % 3 == 2 ? 0.10f : 0.16f) }, czarny, new Vector3(-strona * 0.0105f, 0.085f - 0.038f * w, w % 3 == 2 ? -0.03f : 0));
            pod.AddChild(new Label3D
            {
                Text = "PBM-3D\nCHECK LIST", FontSize = 24, PixelSize = 0.0005f, Modulate = new Color(0.12f, 0.1f, 0.09f), Position = new Vector3(-strona * 0.0115f, 0.115f, 0),
                RotationDegrees = new Vector3(0, -strona * 90f, 0), NoDepthTest = false, DoubleSided = false,
            });
        }

        // przekładnia klap pod stropem (rys. 41) i korba
        var prz = Wezel("AW_PRZEKLADNIA", PozPrzekladni);
        Bryla(prz, new BoxMesh { Size = new Vector3(0.16f, 0.12f, 0.20f) }, zielen, Vector3.Zero);
        Bryla(prz, new CylinderMesh { TopRadius = 0.022f, BottomRadius = 0.022f, Height = 0.06f, RadialSegments = 12 }, stal, new Vector3(0, -0.09f, 0));
        korba = Wezel("AW_KORBA", PozKorbyUchwyt);
        Bryla(korba, new CylinderMesh { TopRadius = 0.012f, BottomRadius = 0.012f, Height = 0.40f, RadialSegments = 8 }, stal, Vector3.Zero);
        Bryla(korba, new BoxMesh { Size = new Vector3(0.20f, 0.02f, 0.02f) }, stal, new Vector3(0.10f, -0.20f, 0));
        Bryla(korba, new CylinderMesh { TopRadius = 0.018f, BottomRadius = 0.018f, Height = 0.09f, RadialSegments = 8 }, czarny, new Vector3(0.20f, -0.16f, 0));

        // awaryjna ręczna pompa paliwa (rys. 29) i pompa zęzowa z zaworem wyboru — w przejściu nad zbiornikami
        foreach (var (nazwa, poz, kolor) in new[] { ("AW_POMPA", new Vector3(0.28f, 1.22f, 8.60f), czerwony), ("AW_ZEZA", new Vector3(-0.28f, 1.22f, 8.60f), zielen) })
        {
            var p = Wezel(nazwa, poz);
            Bryla(p, new CylinderMesh { TopRadius = 0.05f, BottomRadius = 0.05f, Height = 0.30f, RadialSegments = 14 }, kolor, Vector3.Zero);
            Bryla(p, new CylinderMesh { TopRadius = 0.08f, BottomRadius = 0.08f, Height = 0.02f, RadialSegments = 16 }, stal, new Vector3(0, -0.155f, 0));   // stopa na podłodze
            var dz = Wezel(nazwa == "AW_POMPA" ? "AW_POMPA_DZWIGNIA" : "AW_ZEZA_DZWIGNIA", new Vector3(0, 0.15f, 0), p);
            Bryla(dz, new BoxMesh { Size = new Vector3(0.025f, 0.025f, 0.38f) }, stal, new Vector3(0, 0.02f, 0.17f));
            Bryla(dz, new CylinderMesh { TopRadius = 0.02f, BottomRadius = 0.02f, Height = 0.10f, RadialSegments = 8 }, czarny, new Vector3(0, 0.02f, 0.36f), new Vector3(0, 0, 90));
        }
        var zaw = Wezel("AW_ZEZA_ZAWOR", new Vector3(-0.36f, 1.40f, 8.42f));
        Bryla(zaw, new CylinderMesh { TopRadius = 0.06f, BottomRadius = 0.06f, Height = 0.02f, RadialSegments = 16 }, czarny, Vector3.Zero, new Vector3(90, 0, 0));
        Bryla(zaw, new BoxMesh { Size = new Vector3(0.02f, 0.10f, 0.02f) }, stal, new Vector3(0, 0.04f, 0.02f));
        Bryla(zaw, new CylinderMesh { TopRadius = 0.016f, BottomRadius = 0.016f, Height = 0.34f, RadialSegments = 10 }, stal, new Vector3(0, -0.17f, -0.026f));   // rura zaworu do podłogi

        PrzedzialyDrobne(zielen, stal);

        // płytka zrzutu paliwa, odladzaczy i rączka CO₂ pod tablicą przełączników mechanika (tablica patrzy do przodu, −s)
        var plyta = Wezel("AW_PLYTA_FE", new Vector3(0.42f, 2.90f, 6.925f));
        plyta.RotationDegrees = new Vector3(0, 180, 0);
        Bryla(plyta, new BoxMesh { Size = new Vector3(0.16f, 0.16f, 0.012f) }, czarny, Vector3.Zero);
        string[] dzw = { "AW_ZRZUT_SR", "AW_ZRZUT_TYL", "AW_ODLODZ" };
        for (int i = 0; i < 3; i++)
        {
            var d = Wezel(dzw[i], new Vector3(-0.045f + 0.045f * i, 0.04f, 0.01f), plyta);
            Bryla(d, new CylinderMesh { TopRadius = 0.003f, BottomRadius = 0.004f, Height = 0.025f, RadialSegments = 8 }, stal, new Vector3(0, 0.012f, 0));
            if (i < 2) Bryla(plyta, new BoxMesh { Size = new Vector3(0.028f, 0.035f, 0.004f) }, czerwony, new Vector3(-0.045f + 0.045f * i, 0.04f, 0.008f));   // osłonka JETTISON
        }
        var co2 = Wezel("AW_CO2", new Vector3(0.0f, -0.045f, 0.01f), plyta);
        Bryla(co2, new BoxMesh { Size = new Vector3(0.09f, 0.018f, 0.018f) }, czerwony, new Vector3(0, 0, 0.03f));
        Bryla(co2, new CylinderMesh { TopRadius = 0.004f, BottomRadius = 0.004f, Height = 0.03f, RadialSegments = 8 }, stal, new Vector3(0, 0, 0.015f), new Vector3(90, 0, 0));

        // skrzynka lamp zapasowych przy radiu
        var lampy = Wezel("AW_LAMPY", new Vector3(0.80f, 2.37f, 5.65f));
        Bryla(lampy, new BoxMesh { Size = new Vector3(0.28f, 0.18f, 0.22f) }, khaki, Vector3.Zero);
        Bryla(lampy, new BoxMesh { Size = new Vector3(0.10f, 0.02f, 0.02f) }, czarny, new Vector3(0, 0.10f, 0));

        // klapa otworu schodków 53 w pokładzie lotniczym (x 0,18–0,72, s 5,72–6,32, h 2,25): zawias na przedniej krawędzi,
        // otwarta staje pionowo i zasłania otwór od strony radia; zamknięta jest podłogą (Wnetrze.KlapaZamknieta). Założenie gry (C).
        var podl = Mat(new Color(0.52f, 0.43f, 0.37f), 0.05f, 0.85f);   // jak podłoga pokładu
        var klapa = Wezel("AW_WLAZ_53", new Vector3(0.45f, 2.25f, 5.72f));
        Bryla(klapa, new BoxMesh { Size = new Vector3(0.535f, 0.02f, 0.595f) }, podl, new Vector3(0, -0.009f, 0.2975f));
        for (int i = 0; i < 4; i++)   // listwy przeciwpoślizgowe
            Bryla(klapa, new BoxMesh { Size = new Vector3(0.46f, 0.004f, 0.025f) }, Mat(new Color(0.45f, 0.45f, 0.44f), 0.2f, 0.6f), new Vector3(0, 0.002f, 0.08f + 0.12f * i));
        foreach (float xz in new[] { -0.18f, 0.18f })   // zawiasy
            Bryla(klapa, new CylinderMesh { TopRadius = 0.012f, BottomRadius = 0.012f, Height = 0.08f, RadialSegments = 10 }, stal, new Vector3(xz, 0, 0.0f), new Vector3(0, 0, 90));
        var uchwyt = Wezel("AW_WLAZ_53_UCHWYT", new Vector3(0, 0.004f, 0.53f), klapa);
        Bryla(uchwyt, new BoxMesh { Size = new Vector3(0.14f, 0.012f, 0.03f) }, czarny, Vector3.Zero);   // wpuszczony uchwyt

        // ogień i przeciek: kotwice przesuwane w PokazAwarie (daleko, gdy nic się nie dzieje)
        ogienWezel = Wezel("AW_OGIEN", new Vector3(0, -50, 0));
        ogienPlomien = Czasteczki(ogienWezel, true, false, 0.5f);
        ogienDym = Czasteczki(ogienWezel, false, false, 0.5f);
        ogienSwiatlo = new OmniLight3D { LightColor = new Color(1f, 0.55f, 0.2f), OmniRange = 4f, LightEnergy = 0, ShadowEnabled = false };
        ogienWezel.AddChild(ogienSwiatlo);
        przeciekWezel = Wezel("AW_PRZECIEK", new Vector3(0, -50, 0));
        przeciekStrumien = new CpuParticles3D
        {
            Emitting = false, Amount = 60, Lifetime = 0.8f, Direction = Vector3.Up, Spread = 25, InitialVelocityMin = 1.2f, InitialVelocityMax = 2.2f,
            Gravity = new Vector3(0, -9.8f, 0), ScaleAmountMin = 0.6f, ScaleAmountMax = 1.0f,
            Mesh = new SphereMesh { Radius = 0.02f, Height = 0.04f, RadialSegments = 6, Rings = 3 },
        };
        przeciekStrumien.MaterialOverride = Mat(new Color(0.55f, 0.7f, 0.8f, 0.7f), 0, 0.1f);
        przeciekWezel.AddChild(przeciekStrumien);

        // woda w przedziałach: półprzezroczysta tafla na poziomie wody, przycięta do kadłuba (TaflaWody)
        var wodaMat = new StandardMaterial3D { AlbedoColor = new Color(0.12f, 0.28f, 0.32f, 0.55f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.05f, Metallic = 0.2f, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
        for (int k = 0; k < 5; k++)
        {
            woda[k] = Bryla(this, new ArrayMesh(), wodaMat, Vector3.Zero, null, $"AW_WODA_{k}");
            woda[k]!.Visible = false;
        }
    }

    CpuParticles3D Czasteczki(Node3D parent, bool plomien, bool swiat, float rozmiar)
    {
        var c = new CpuParticles3D
        {
            Emitting = false, Amount = plomien ? 40 : 50, Lifetime = plomien ? 0.6f : (swiat ? 4.0f : 2.5f), LocalCoords = !swiat,
            Direction = Vector3.Up, Spread = plomien ? 18 : 30, InitialVelocityMin = plomien ? 0.6f : 0.4f, InitialVelocityMax = plomien ? 1.4f : 0.9f,
            Gravity = new Vector3(0, plomien ? 1.5f : 0.6f, 0), EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere, EmissionSphereRadius = rozmiar * 0.4f,
            ScaleAmountMin = rozmiar * (plomien ? 1.0f : 2.0f), ScaleAmountMax = rozmiar * (plomien ? 1.8f : 4.0f),
            Mesh = new QuadMesh { Size = new Vector2(0.25f, 0.25f) },
        };
        var m = new StandardMaterial3D
        {
            BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles, Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            ShadingMode = plomien ? BaseMaterial3D.ShadingModeEnum.Unshaded : BaseMaterial3D.ShadingModeEnum.PerPixel,
            AlbedoColor = plomien ? new Color(1f, 0.55f, 0.15f, 0.85f) : new Color(0.12f, 0.12f, 0.12f, 0.55f), VertexColorUseAsAlbedo = true,
        };
        var gr = new Gradient(); gr.SetColor(0, new Color(1, 1, 1, 1)); gr.SetColor(1, new Color(1, 1, 1, 0));
        m.AlbedoTexture = new GradientTexture2D { Gradient = gr, Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new Vector2(0.5f, 0.5f), FillTo = new Vector2(1f, 0.5f), Width = 64, Height = 64 };
        if (plomien) { m.EmissionEnabled = true; m.Emission = new Color(1f, 0.45f, 0.1f); m.EmissionEnergyMultiplier = 2.5f; m.BlendMode = BaseMaterial3D.BlendModeEnum.Add; }
        c.MaterialOverride = m;
        var g = new Gradient();
        g.SetColor(0, plomien ? new Color(1f, 0.9f, 0.5f, 1) : new Color(0.25f, 0.25f, 0.25f, 0.7f));
        g.SetColor(1, plomien ? new Color(0.8f, 0.2f, 0.05f, 0) : new Color(0.1f, 0.1f, 0.1f, 0));
        c.ColorRamp = g;
        parent.AddChild(c);
        return c;
    }

    /// <summary>Środki śmigieł w układzie modelu. Płomień i dym pożaru silnika rysuje Gra/EfektyWyciekow.cs.
    /// Do 2026-12-14 był tu drugi, starszy pożar (kule 2–4 m w układzie świata Godota, dodawane z emisją → „kometa”
    /// z białym środkiem i czarna kula o ostrym brzegu) i pomarańczowe światło (zasięg 9 m, moc do 6), które barwiło
    /// biały, niebieskawo oświetlony kadłub pod kabiną na różowo-fioletowo. Nawet słabe światło dawało fiolet — bez światła.</summary>
    public void UstawSilniki(Node3D rodzic, Vector3 lewy, Vector3 prawy) => silnikiModel = new[] { lewy, prawy };

    void PokazAwarie(float[] t, StanKabiny k, double dt)
    {
        czasEf += (float)dt;
        for (int i = 0; i < 4; i++) if (gasnice[i] != null) gasnice[i]!.Visible = !k.Wl(Kabina.I($"GASNICA_{i + 1}"));
        if (korba != null)
        {
            bool wlozona = k.Poz(Kabina.I("KLAPY_KORBA")) > 0;
            float obrot = wlozona && k.Wl(Kabina.I("KLAPY_KORBA_KREC")) ? czasEf * 4f : 0;
            korba.Position = wlozona ? PozPrzekladni + new Vector3(0, -0.30f, 0) : PozKorbyUchwyt;
            korba.Rotation = new Vector3(0, obrot, 0);
            t0["AW_KORBA"] = korba.Transform;
        }
        // ogień w kadłubie
        int m = (int)t[Tel.PozarMiejsce];
        float p = t[Tel.PozarKad];
        if (ogienWezel != null && ogienPlomien != null && ogienDym != null && ogienSwiatlo != null)
        {
            bool jest = m >= 0 && m < Systemy.PozycjePozaru.Length && p > 0;
            if (jest) { var q = Systemy.PozycjePozaru[m]; ogienWezel.Position = new Vector3((float)q[0], (float)q[1], (float)q[2]); }
            else ogienWezel.Position = new Vector3(0, -50, 0);
            ogienPlomien.Emitting = jest; ogienDym.Emitting = jest;
            ogienPlomien.ScaleAmountMax = 0.5f + 1.5f * p; ogienDym.ScaleAmountMax = 1 + 3 * p;
            ogienSwiatlo.LightEnergy = jest ? (1.2f + 1.5f * p) * (0.8f + 0.2f * Mathf.Sin(czasEf * 23) * Mathf.Sin(czasEf * 7)) : 0;
        }
        // przeciek i woda
        int pm = (int)t[Tel.PrzeciekMiejsce];
        if (przeciekWezel != null && przeciekStrumien != null)
        {
            bool jest = pm >= 0 && pm < 5;
            if (jest) { int b = pm * 3; przeciekWezel.Position = new Vector3((float)Systemy.PozycjePrzeciekow[b], (float)Systemy.PozycjePrzeciekow[b + 1], (float)Systemy.PozycjePrzeciekow[b + 2]); }
            else przeciekWezel.Position = new Vector3(0, -50, 0);
            przeciekStrumien.Emitting = jest && t[Tel.NaWodzie] > 0.5f;
        }
        for (int kk = 0; kk < 5; kk++)
        {
            if (woda[kk] == null) continue;
            float v = t[Tel.Woda0 + kk];
            float dl = (float)(Systemy.PrzedzialS[kk + 1] - Systemy.PrzedzialS[kk]);
            float y = 0.25f + v / (dl * 1.6f);
            if (v > 0.02f && Math.Abs(y - wodaPoziom[kk]) > 0.005f) { TaflaWody((ArrayMesh)woda[kk]!.Mesh, kk, y); wodaPoziom[kk] = y; }
            woda[kk]!.Visible = v > 0.02f && ((ArrayMesh)woda[kk]!.Mesh).GetSurfaceCount() > 0;
        }
    }

    /// <summary>Tafla przedziału k na wysokości y w obrysie kadłuba. Prostokąt wystawał pod dziobem i ogonem, gdzie dno jest wyżej niż woda.</summary>
    static void TaflaWody(ArrayMesh m, int k, float y)
    {
        m.ClearSurfaces();
        double s0 = Systemy.PrzedzialS[k] + 0.02, s1 = Systemy.PrzedzialS[k + 1] - 0.02;
        var st = new List<double> { s0 };
        foreach (double s in ObrysKadluba.Stacje) if (s > s0 && s < s1) st.Add(s);
        st.Add(s1);
        var w = new List<Vector3>(); var n = new List<Vector3>();
        void P(float x, double s) { w.Add(new Vector3(x, y, (float)s)); n.Add(Vector3.Up); }
        for (int i = 0; i + 1 < st.Count; i++)
        {
            float a = (float)ObrysKadluba.Polszerokosc(st[i], y), b = (float)ObrysKadluba.Polszerokosc(st[i + 1], y);
            if (a <= 0 && b <= 0) continue;
            P(-a, st[i]); P(a, st[i]); P(b, st[i + 1]);
            P(-a, st[i]); P(b, st[i + 1]); P(-b, st[i + 1]);
        }
        if (w.Count == 0) return;
        var tab = new Godot.Collections.Array(); tab.Resize((int)Mesh.ArrayType.Max);
        tab[(int)Mesh.ArrayType.Vertex] = w.ToArray(); tab[(int)Mesh.ArrayType.Normal] = n.ToArray();
        m.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, tab);
    }
}
