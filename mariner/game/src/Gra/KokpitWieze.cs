// Płyty z przełącznikami w wieżyczkach, budowane w kodzie. Układ wg AN 01-35EE-1, rys. 61 (wieżyczka grzbietowa): po obu stronach
// środkowego słupa, pod km, z lewej skrzynka z wyłącznikiem pompy, z prawej czarna płyta z rzędem przełączników i czerwoną lampką,
// nad nią okrągły ciśnieniomierz. Dziobowa i ogonowa dostają ten sam zestaw (instrukcja opisuje te same przełączniki, bez rysunku).
// Jadą z lufami, bo razem z nimi jedzie oko strzelca. Wymiary, odległości, pochylenie i skala tarczy zgadnięte.
using System;
using System.Collections.Generic;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class Kokpit
{
    /// <summary>Część wieżyczki jadąca z lufami (SamolotWizual); ustawić przed Zbuduj().</summary>
    public Func<string, (Node3D El, bool Tyl)?>? CzescZLufami;
    /// <summary>Ciśnienie w instalacji wieżyczki 0…1 (Gra.AktualizujBron).</summary>
    public readonly Dictionary<string, float> CisnienieWiezy = new();
    /// <summary>MAIN POWER i prąd z samolotu (Gra).</summary>
    public Func<string, bool>? WiezaWlaczona;

    static readonly Dictionary<string, (Ruch[] Ruchy, string Kotwica, float R)> WizWiez = UtworzWiezyczki();

    static Dictionary<string, (Ruch[] Ruchy, string Kotwica, float R)> UtworzWiezyczki()
    {
        var d = new Dictionary<string, (Ruch[] Ruchy, string Kotwica, float R)>();
        foreach (var w in Kabina.Wieze)
        {
            foreach (var co in new[] { "ZASIL", "CELOWNIK", "BRON", "LAMPA" }) d[$"WZ_{w}_{co}"] = (new[] { Rx($"PIV_WZ_{w}_{co}", 24, -24) }, "", 0.011f);
            d[$"WZ_{w}_POMPA"] = (new[] { Rx($"PIV_WZ_{w}_POMPA", 24, -24) }, "", 0.017f);
            d[$"WZ_{w}_BLOKADA"] = (new[] { Rz($"PIV_WZ_{w}_BLOKADA", 90, 0) }, "", 0.028f);   // odblokowana = pionowo (AN 01-35ED-1, s. 63)
        }
        return d;
    }

    // środki płyt w układzie osi luf (x w prawo, y w górę, z do strzelca) i pochylenie ku oczom
    // dziobowa: stary model ma między km pełny pomost, więc skrzynki leżą na nim i są mniejsze (przypuszczalne, do nowego modelu wieżyczki)
    // skala 1,35 = skrzynka ok. 17 × 12 cm: napisy da się przeczytać z miejsca strzelca
    static (Vector3 Lewa, Vector3 Prawa, float Pochyl, float Skala) MiejscePlyt(string w) => w == "BOW"
        ? (new(-0.077f, 0.004f, -0.145f), new(0.077f, 0.004f, -0.145f), 60, 1.12f)
        : (new(-0.128f, -0.335f, -0.10f), new(0.128f, -0.335f, -0.10f), 40, 1.35f);

    const float PsiPelne = 980, PsiSkala = 1500, KatSkali = 270;   // tarcza 0–1500 psi na 270° (skala zgadnięta)

    readonly Dictionary<string, (StandardMaterial3D Szklo, OmniLight3D Swiatlo, OmniLight3D Kopula)> lampkiWiez = new();

    void ZbudujPlytyWiezyczek()
    {
        foreach (var w in Kabina.Wieze)
        {
            if (CzescZLufami?.Invoke(w) is not var (el, tyl)) { GD.PrintErr("Kokpit: brak wieżyczki " + w); continue; }
            var n = new Node3D { Name = "PLYTY_WZ_" + w, Rotation = new Vector3(0, tyl ? Mathf.Pi : 0, 0) };
            el.AddChild(n);
            PlytyWiezy(n, w);
            Zbieraj(n);
            foreach (var mi in Siatki(n)) { mi.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off; mi.VisibilityRangeEnd = 8; }
        }
    }

    static StandardMaterial3D Farba(float r, float g, float b, float szorst = 0.7f, float metal = 0) => new() { AlbedoColor = new Color(r, g, b), Roughness = szorst, Metallic = metal };

    void PlytyWiezy(Node3D n, string w)
    {
        StandardMaterial3D zielony = Farba(0.30f, 0.34f, 0.24f), czarny = Farba(0.025f, 0.025f, 0.027f, 0.55f), stal = Farba(0.62f, 0.62f, 0.60f, 0.35f, 0.8f),
            czerwony = Farba(0.55f, 0.05f, 0.03f, 0.5f), guma = Farba(0.05f, 0.05f, 0.05f, 0.9f), tarcza = Farba(0.03f, 0.03f, 0.03f, 0.6f), bialy = Farba(0.85f, 0.84f, 0.78f, 0.8f);
        static MeshInstance3D Siatka(Node3D r, Mesh m, Vector3 p, Vector3 obr = default) { var mi = new MeshInstance3D { Mesh = m, Position = p, RotationDegrees = obr }; r.AddChild(mi); return mi; }
        static void Klocek(Node3D r, Vector3 rozm, Vector3 p, Material m) => Siatka(r, new BoxMesh { Size = rozm, Material = m }, p);
        // walec wzdłuż osi Z płyty
        static MeshInstance3D Walec(Node3D r, float pr, float dl, Vector3 p, Material m, float pr2 = -1, int boki = 20) =>
            Siatka(r, new CylinderMesh { BottomRadius = pr, TopRadius = pr2 < 0 ? pr : pr2, Height = dl, RadialSegments = boki, Rings = 1, Material = m }, p, new Vector3(90, 0, 0));
        static void Napis(Node3D r, string t, Vector3 p, float wys) => r.AddChild(new Label3D
        { Text = t, FontSize = 48, PixelSize = wys / 32f, OutlineSize = 0, Modulate = new Color(0.86f, 0.85f, 0.79f), Shaded = true, DoubleSided = false, Position = p, VisibilityRangeEnd = 3 });
        void Wkrety(Node3D r, float x, float y, float z) { foreach (int sx in new[] { -1, 1 }) foreach (int sy in new[] { -1, 1 }) Walec(r, 0.0035f, 0.002f, new(sx * x, sy * y, z), stal, boki: 10); }
        // przewód w oplocie: łamana w układzie n
        void Przewod(float pr, params Vector3[] pkt)
        {
            for (int i = 0; i + 1 < pkt.Length; i++)
            {
                var d = pkt[i + 1] - pkt[i];
                n.AddChild(new MeshInstance3D
                {
                    Mesh = new CapsuleMesh { Radius = pr, Height = d.Length() + 2 * pr, RadialSegments = 12, Rings = 4, Material = guma },
                    Transform = new Transform3D(new Basis(new Quaternion(Vector3.Up, d.Normalized())), (pkt[i] + pkt[i + 1]) / 2),
                });
            }
        }
        void Przelacznik(Node3D r, string co, Vector3 p, float wielk = 1, Material? koniec = null)
        {
            Walec(r, 0.0065f * wielk, 0.004f, p + new Vector3(0, 0, 0.002f), stal, boki: 6);   // nakrętka
            var piv = new Node3D { Name = $"PIV_WZ_{w}_{co}", Position = p + new Vector3(0, 0, 0.003f) };
            r.AddChild(piv);
            Walec(piv, 0.0022f * wielk, 0.020f * wielk, new(0, 0, 0.010f * wielk), koniec ?? stal, 0.0034f * wielk, 12);
            Siatka(piv, new SphereMesh { Radius = 0.0036f * wielk, Height = 0.0072f * wielk, RadialSegments = 12, Rings = 6, Material = koniec ?? stal }, new(0, 0, 0.020f * wielk));
        }

        var (lewa, prawa, pochyl, skala) = MiejscePlyt(w);
        Node3D Plyta(Vector3 p, string nazwa) { var r = new Node3D { Name = nazwa, Position = p, RotationDegrees = new Vector3(-pochyl, 0, 0), Scale = Vector3.One * skala }; n.AddChild(r); return r; }

        // lewa skrzynka: wyłącznik pompy i dźwignia blokady
        var L = Plyta(lewa, "SKRZYNKA_WZ_L_" + w);
        Klocek(L, new(0.125f, 0.092f, 0.045f), new(0, 0, -0.0225f), zielony);
        Klocek(L, new(0.044f, 0.066f, 0.002f), new(-0.034f, 0, 0.001f), czarny);
        Wkrety(L, 0.056f, 0.040f, 0.001f);
        Napis(L, "PUMP", new(-0.034f, 0.026f, 0.0025f), 0.0052f); Napis(L, "ON", new(-0.034f, 0.018f, 0.0025f), 0.0052f); Napis(L, "OFF", new(-0.034f, -0.021f, 0.0025f), 0.0052f);
        Przelacznik(L, "POMPA", new(-0.034f, -0.001f, 0.002f), 1.5f);
        Klocek(L, new(0.056f, 0.066f, 0.002f), new(0.025f, 0, 0.001f), czarny);
        Napis(L, "LDG LOCK", new(0.025f, 0.027f, 0.0025f), 0.0052f);
        Napis(L, "FREE", new(0.025f, 0.0185f, 0.0025f), 0.0046f); Napis(L, "LOCK", new(0.043f, -0.027f, 0.0025f), 0.0046f);
        Walec(L, 0.009f, 0.008f, new(0.025f, -0.005f, 0.005f), stal);
        var bl = new Node3D { Name = $"PIV_WZ_{w}_BLOKADA", Position = new(0.025f, -0.005f, 0.010f) };
        L.AddChild(bl);
        Klocek(bl, new(0.009f, 0.034f, 0.007f), new(0, 0, 0.003f), czerwony);
        Walec(bl, 0.006f, 0.010f, new(0, 0, 0.004f), stal);

        // prawa płyta: MAIN, GUN, SIGHT, DOME i czerwona lampka
        var P = Plyta(prawa, "SKRZYNKA_WZ_P_" + w);
        Klocek(P, new(0.125f, 0.092f, 0.045f), new(0, 0, -0.0225f), zielony);
        Klocek(P, new(0.117f, 0.084f, 0.002f), new(0, 0, 0.001f), czarny);
        Wkrety(P, 0.054f, 0.037f, 0.002f);
        float rzad = 0.006f;
        foreach (var (co, op, x) in new[] { ("LAMPA", "DOME", -0.042f), ("CELOWNIK", "SIGHT", -0.016f), ("BRON", "GUN", 0.010f), ("ZASIL", "MAIN", 0.040f) })
        {
            Napis(P, op, new(x, rzad + 0.022f, 0.0025f), 0.0050f); Napis(P, "ON", new(x, rzad + 0.015f, 0.0025f), 0.0044f); Napis(P, "OFF", new(x, rzad - 0.016f, 0.0025f), 0.0044f);
            Przelacznik(P, co, new(x, rzad, 0.002f), co == "ZASIL" ? 1.25f : 1, co == "BRON" ? czerwony : null);
        }
        var lamp = new Vector3(-0.036f, -0.027f, 0.002f);
        Walec(P, 0.0085f, 0.006f, lamp + new Vector3(0, 0, 0.003f), stal);
        var szklo = new StandardMaterial3D { AlbedoColor = new Color(0.45f, 0.02f, 0.01f), Roughness = 0.15f, EmissionEnabled = true, Emission = new Color(1f, 0.10f, 0.04f), EmissionEnergyMultiplier = 0 };
        Siatka(P, new SphereMesh { Radius = 0.0065f, Height = 0.013f, RadialSegments = 16, Rings = 8, Material = szklo }, lamp + new Vector3(0, 0, 0.006f));
        Napis(P, "POWER ON", new(-0.006f, -0.027f, 0.0025f), 0.0050f);
        foreach (float x in new[] { 0.026f, 0.044f }) { Walec(P, 0.005f, 0.006f, new(x, -0.024f, 0.004f), guma); Napis(P, "RESET", new(x, -0.034f, 0.0025f), 0.0038f); }

        // ciśnieniomierz nad prawą płytą, przy zewnętrznej krawędzi
        var C = new Node3D { Name = "ZEGAR_WZ_" + w, Position = new(0.034f, 0.076f, -0.012f) };
        P.AddChild(C);
        Walec(C, 0.028f, 0.030f, new(0, 0, -0.015f), czarny, boki: 32);
        Klocek(C, new(0.012f, 0.05f, 0.006f), new(0, -0.030f, -0.012f), zielony);   // wspornik do skrzynki
        Walec(C, 0.0245f, 0.001f, new(0, 0, 0.0005f), tarcza, boki: 32);
        Siatka(C, new TorusMesh { InnerRadius = 0.0245f, OuterRadius = 0.0285f, Rings = 32, RingSegments = 8, Material = czarny }, new(0, 0, 0.001f), new(90, 0, 0));
        for (int i = 0; i <= 15; i++)
        {   // co 100 psi, liczby w setkach co 500; zielona kreska = zakres roboczy 960–1000
            bool duza = i % 5 == 0;
            float a = KatPsi(i * 100), dl = duza ? 0.006f : 0.0035f;
            var kier = new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0);
            var kr = Siatka(C, new BoxMesh { Size = new(duza ? 0.0012f : 0.0007f, dl, 0.0004f), Material = bialy }, kier * (0.0232f - dl / 2) + new Vector3(0, 0, 0.0012f));
            kr.Rotation = new Vector3(0, 0, -a);
            if (duza) Napis(C, $"{i}", kier * 0.0135f + new Vector3(0, 0, 0.0014f), 0.0058f);
        }
        {
            float a = KatPsi(PsiPelne);
            var kr = Siatka(C, new BoxMesh { Size = new(0.0036f, 0.0022f, 0.0004f), Material = Farba(0.10f, 0.50f, 0.14f) }, new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0) * 0.0222f + new Vector3(0, 0, 0.0016f));
            kr.Rotation = new Vector3(0, 0, -a);
        }
        Napis(C, "PSI x100", new(0, -0.0165f, 0.0014f), 0.0032f);
        var ig = new Node3D { Name = $"PIV_WZ_{w}_CISN", Position = new(0, 0, 0.0025f) };
        C.AddChild(ig);
        Klocek(ig, new(0.0014f, 0.025f, 0.0005f), new(0, 0.0065f, 0), bialy);
        Walec(ig, 0.0026f, 0.0015f, new(0, 0, 0.0005f), czarny, boki: 12);

        // przewody ze skrzynek ku górze, wzdłuż km (rys. 61), i wspornik łączący skrzynki
        if (w != "BOW") foreach (var (srodek, zn) in new[] { (lewa, -1), (prawa, 1) })
        {
            var gora = srodek + new Vector3(-zn * 0.020f, 0.022f, -0.055f);
            Przewod(0.006f, gora, gora + new Vector3(-zn * 0.012f, 0.05f, -0.02f), gora + new Vector3(-zn * 0.012f, 0.11f, -0.03f));
        }
        if (w != "BOW") Klocek(n, new(0.24f, 0.016f, 0.008f), (lewa + prawa) / 2 + new Vector3(0, -0.02f, -0.045f), zielony);

        var swL = new OmniLight3D { LightColor = new Color(1f, 0.12f, 0.05f), OmniRange = 0.16f, LightEnergy = 0, ShadowEnabled = false, Position = lamp + new Vector3(0, 0, 0.025f) };
        P.AddChild(swL);
        var swK = new OmniLight3D { LightColor = new Color(1f, 0.84f, 0.64f), OmniRange = 0.7f, LightEnergy = 0, ShadowEnabled = false, Position = (lewa + prawa) / 2 + new Vector3(0, 0.12f, 0.20f) };
        n.AddChild(swK);
        lampkiWiez[w] = (szklo, swL, swK);
    }

    /// <summary>Kąt wskazówki od godz. 12, zgodnie z zegarem (rad): 0 psi = −135°.</summary>
    static float KatPsi(float psi) => Mathf.DegToRad(-KatSkali / 2 + KatSkali * psi / PsiSkala);

    void PokazWiezyczki(StanKabiny k)
    {
        float adapt = 1f / Mathf.Sqrt(Math.Max(1f, Adaptacja));
        foreach (var (w, l) in lampkiWiez)
        {
            bool prad = WiezaWlaczona?.Invoke(w) ?? false;
            l.Szklo.EmissionEnergyMultiplier = prad ? 2.5f * adapt : 0;
            l.Swiatlo.LightEnergy = prad ? 0.12f * adapt : 0;
            l.Kopula.LightEnergy = prad && k.Wl(Kabina.IWiezy(w, "LAMPA")) ? 0.5f * adapt : 0;
            string piv = $"PIV_WZ_{w}_CISN";
            wezly[piv].Rotation = new Vector3(0, 0, -Mathf.DegToRad(Igla(piv, Mathf.RadToDeg(KatPsi(PsiPelne * CisnienieWiezy.GetValueOrDefault(w))))));
        }
    }
}
