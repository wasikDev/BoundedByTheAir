// Stanowiska strzelców burtowych wg PBM-3D (modele GPT z 30.12.2026, tools/models/burty_gpt.py): dwa składane skrzydła włazu na burtę,
// km .50 na łożu Mk I (przesuwanym w parapecie) i elastyczna rynna z taśmą od skrzynki nad włazem. Układ modelu: X w prawo, Y od stępki, Z od nosa.
// Nieruchome części z BURTY.glb (ościeżnica, parapet, stopień, skrzynki, pulpit, flary) wczytuje Kokpit razem z resztą wnętrza.
using System.Collections.Generic;
using Godot;

namespace Mariner.Gra;

public sealed class StanowiskaBurtowe
{
    const string Sciezka = "res://assets/stanowiska/BURTY.glb", SciezkaKm = "res://assets/stanowiska/KM_BURTOWY.glb",
        SciezkaRynny = "res://assets/stanowiska/RYNNA.glb", SciezkaLica = "res://assets/stanowiska/BURTY_LICO.glb";
    /// <summary>Granice ruchu km od prostopadłej do burty (model GPT: lufa i łoże mijają ościeżnicę także w narożnikach).</summary>
    public const float MaxAz = 62 * Mathf.Pi / 180, MaxEl = 45 * Mathf.Pi / 180;
    const float LozeX = 0.92f, LozeY = 2.28f, LozeZ = 14.3305f, OsNadLozem = 0.05f;
    const int MaxOgniw = 128;

    /// <summary>Elewacja km (lewy, prawy): dłonie strzelców idą za uchwytami (PostacModel).</summary>
    public static readonly Node3D?[] Km = new Node3D?[2];

    sealed class Strona
    {
        public bool Lewa; public float S;
        public Node3D Tyl = null!, Przod = null!, Loze = null!, Az = null!, El = null!;
        public Node3D? LicoTyl, LicoPrzod;
        public MultiMesh Ogniwa = null!; public Node3D KoniecKm = null!;
        public Transform3D Podajnik; public bool Ulozona; public float Wlaz = -1;
    }
    readonly Dictionary<bool, Strona> strony = new();

    public static bool Jest => ResourceLoader.Exists(Sciezka) && ResourceLoader.Exists(SciezkaKm) && ResourceLoader.Exists(SciezkaRynny) && ResourceLoader.Exists(SciezkaLica);
    static Node3D Wczytaj(string s) => GD.Load<PackedScene>(s).Instantiate<Node3D>();
    static string Lit(bool lewa) => lewa ? "L" : "P";

    /// <summary>Otwór w burcie (jak w_burcie w samolot.gdshader): blachy kadłuba tu nie ma, jest na skrzydłach włazu.</summary>
    public static bool WOtworze(Vector3 p) => Mathf.Abs(p.X) > 0.8f && p.Z > 13.805f && p.Z < 14.855f && p.Y > 1.88f && p.Y < 2.93f;

    /// <summary>Przed zamianą materiałów płatowca: blacha skrzydeł z farbą kadłuba, żeby dostała ten sam shader i dziury.</summary>
    public static void Lico(Node3D model)
    {
        if (!Jest) { GD.PrintErr("Stanowiska burtowe: brak modeli w assets/stanowiska"); return; }
        Material? farba = null;
        if (model.FindChild("STATYKA", true, false) is MeshInstance3D st)
            for (int s = 0; s < st.Mesh.GetSurfaceCount(); s++)
                if (st.Mesh.SurfaceGetMaterial(s) is BaseMaterial3D { ResourceName: "MAT_Hull", AlbedoTexture: not null } m) farba = m;
        var n = Wczytaj(SciezkaLica);
        foreach (var c in n.FindChildren("LICO_WLAZ_*", "MeshInstance3D", true, false))
        {
            var mi = (MeshInstance3D)c; var t = mi.Transform;
            mi.GetParent().RemoveChild(mi); mi.Owner = null; model.AddChild(mi); mi.Transform = t;
            if (farba != null) mi.Mesh.SurfaceSetMaterial(0, farba);
            mi.SetInstanceShaderParameter("drzwi_komory", 1f);   // otwór wycina się w kadłubie, nie w skrzydle
        }
        n.Free();
    }

    /// <summary>Kokpit: zostaje to, co się nie rusza.</summary>
    public static void BezSkrzydel(Node n)
    {
        foreach (var nazwa in new[] { "WLAZ_L_TYL", "WLAZ_P_TYL" }) if (n.FindChild(nazwa, true, false) is { } k) { k.GetParent().RemoveChild(k); k.Free(); }
    }

    public StanowiskaBurtowe(Node3D model)
    {
        var burty = Wczytaj(Sciezka); var rynna = Wczytaj(SciezkaRynny);
        var ogniwo = Siatka(rynna, "RYNNA_OGNIWO"); var kKm = Siatka(rynna, "RYNNA_KONIEC_KM"); var kSkrz = Siatka(rynna, "RYNNA_KONIEC_SKRZYNKA");
        foreach (bool lewa in new[] { true, false })
        {
            var b = new Strona { Lewa = lewa, S = lewa ? -1 : 1 }; string l = Lit(lewa);
            b.Tyl = (Node3D)burty.FindChild($"WLAZ_{l}_TYL", true, false); b.Przod = b.Tyl.GetNode<Node3D>($"WLAZ_{l}_PRZOD");
            var t = b.Tyl.Transform; b.Tyl.GetParent().RemoveChild(b.Tyl); model.AddChild(b.Tyl); b.Tyl.Transform = t; Wykoncz(b.Tyl, 60);
            b.LicoTyl = model.FindChild($"LICO_WLAZ_{l}_TYL", true, false) as Node3D; b.LicoPrzod = model.FindChild($"LICO_WLAZ_{l}_PRZOD", true, false) as Node3D;

            b.Loze = Wczytaj(SciezkaKm); b.Loze.Name = "KM_BURTOWY_" + l; model.AddChild(b.Loze); Wykoncz(b.Loze, 150);
            b.Loze.Position = new Vector3(b.S * LozeX, LozeY, LozeZ);
            b.Loze.GetNode<Node3D>("LOZE_PODSTAWA").Rotation = new Vector3(0, -b.S * Mathf.Pi / 2, 0);   // przód podstawy do burty
            b.Az = b.Loze.GetNode<Node3D>("KM_AZ"); b.El = b.Az.GetNode<Node3D>("KM_EL");
            Km[lewa ? 0 : 1] = b.El;

            b.Ogniwa = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = ogniwo, InstanceCount = MaxOgniw, VisibleInstanceCount = 0 };
            var pas = new MultiMeshInstance3D { Name = "RYNNA_" + l, Multimesh = b.Ogniwa, CustomAabb = new Aabb(new Vector3(b.S * 0.7f - 0.7f, 1.7f, 13.5f), new Vector3(1.4f, 2, 1.7f)) };
            model.AddChild(pas);
            b.KoniecKm = new MeshInstance3D { Mesh = kKm }; pas.AddChild(b.KoniecKm);
            // okucie skrzynki 350: taśma wychodzi do środka włazu (lewa skrzynka stoi przed włazem, prawa za nim)
            pas.AddChild(new MeshInstance3D { Mesh = kSkrz, Transform = new Transform3D(new Basis(Vector3.Right * b.S, Vector3.Down, Vector3.Forward * b.S), Skrzynka(b)) });
            Wykoncz(pas, 25);
            strony[lewa] = b;
            UstawBron(lewa, 0, 0); UstawWlaz(lewa, 0);
        }
        burty.Free(); rynna.Free();

        static Mesh Siatka(Node n, string w) => ((MeshInstance3D)n.FindChild(w, true, false)).Mesh;
        static void Wykoncz(Node n, float dal)
        {
            if (n is GeometryInstance3D g)
            {
                g.Layers = 1 | SwiatloKabiny.WarstwaWnetrza; g.VisibilityRangeEnd = dal;
                if (n is MeshInstance3D { Mesh: { } m } mi) { if (n.Name.ToString().StartsWith("SZYBA")) SamolotWizual.ZrobSzybe(mi); else WiezyczkaDziobowa.Farby(m); }
                else if (n is MultiMeshInstance3D { Multimesh.Mesh: { } o }) WiezyczkaDziobowa.Farby(o);
            }
            foreach (var c in n.GetChildren()) Wykoncz(c, dal);
        }
    }

    static Vector3 Skrzynka(Strona b) => new(b.S * 0.811f, 3.424f, b.Lewa ? 13.794f : 14.886f);
    public Node3D CzescAz(bool lewa) => strony[lewa].Az;
    public Node3D CzescEl(bool lewa) => strony[lewa].El;

    /// <summary>Oś elewacji km w układzie modelu; łoże się przesuwa, więc nie jest stała.</summary>
    public Vector3 Os(bool lewa) => strony[lewa].Loze.Position + new Vector3(0, OsNadLozem, 0);

    /// <summary>az 0 = lufa do dziobu, + w lewo; el w górę (rad). Łoże jedzie w parapecie do 5 cm: na zewnątrz przy lufie mocno w dół
    /// (mija próg), do środka przy lufie mocno w górę na wprost (mija górną krawędź).</summary>
    public void UstawBron(bool lewa, float az, float el)
    {
        var b = strony[lewa];
        float od = Mathf.Abs(Mathf.RadToDeg(Mathf.Wrap(az + b.S * Mathf.Pi / 2, -Mathf.Pi, Mathf.Pi))), e = Mathf.RadToDeg(el);
        float przesuw = 0.05f * (Mathf.SmoothStep(25, 36, -e) * (1 - Mathf.SmoothStep(62, 75, od)) - Mathf.SmoothStep(28, 42, e) * (1 - Mathf.SmoothStep(25, 40, od)));
        b.Loze.Position = new Vector3(b.S * (LozeX + przesuw), LozeY, LozeZ);
        b.Az.Basis = new Basis(Vector3.Up, az);
        b.El.Basis = new Basis(Vector3.Right, el);
        UlozRynne(b);
    }

    /// <summary>Właz: 0 = zamknięty, 1 = oba skrzydła złożone za otworem. Kolejność kątów z modelu (tył, przód), stopnie:
    /// przednie składa się na tylne, razem się odchylają, na końcu rozchylają; inaczej przednie przecina poszycie.</summary>
    static readonly Vector2[] Fazy = { new(0, 0), new(0, 170), new(90, 170), new(116, 84), new(136, 84) };
    public void UstawWlaz(bool lewa, float t)
    {
        var b = strony[lewa];
        if (t == b.Wlaz) return;
        b.Wlaz = t;
        float u = Mathf.Clamp(t, 0, 1) * 4; int i = Mathf.Min(3, (int)u);
        var k = Fazy[i].Lerp(Fazy[i + 1], u - i);
        b.Tyl.Basis = new Basis(Vector3.Up, b.S * Mathf.DegToRad(k.X));
        b.Przod.Basis = new Basis(Vector3.Up, b.S * Mathf.DegToRad(k.Y));
        if (b.LicoTyl != null) b.LicoTyl.Transform = b.Tyl.Transform;
        if (b.LicoPrzod != null) b.LicoPrzod.Transform = b.Tyl.Transform * b.Przod.Transform;
    }

    /// <summary>Rynna: krzywa od skrzynki w dół obok włazu, łukiem pod km i do podajnika z prawej strony; ogniwa co 24 mm.
    /// Przebieg krzywej z podglądu GPT, zgadnięty.</summary>
    static void UlozRynne(Strona b)
    {
        var k = b.Loze.Transform * b.Az.Transform * b.El.Transform
            * new Transform3D(new Basis(Vector3.Forward, Vector3.Left, Vector3.Up), new Vector3(0.1125f, 0.128f, -0.185f));
        if (b.Ulozona && k.IsEqualApprox(b.Podajnik)) return;
        b.Ulozona = true; b.Podajnik = k; b.KoniecKm.Transform = k;
        float s = b.S; Vector3 q = k.Origin, w = k.Basis.Z, bok = k.Basis.Y;
        using var tor = new Curve3D { BakeInterval = 0.012f };
        tor.AddPoint(Skrzynka(b), Vector3.Zero, Vector3.Forward * s * 0.215f);
        tor.AddPoint(new Vector3(s * 0.78f, 3.18f, LozeZ + s * 0.346f), Vector3.Up * 0.17f, Vector3.Down * 0.30f);
        var dol = new Vector3(Mathf.Lerp(s * 0.86f, q.X, 0.28f), Mathf.Min(2.12f, q.Y - 0.24f), Mathf.Lerp(LozeZ + s * 0.308f, q.Z, 0.23f));
        var kier = (q + w * 0.15f + bok * 0.06f - dol).Slide(Vector3.Up).Normalized();
        if (kier.LengthSquared() < 0.5f) kier = Vector3.Right * s;
        tor.AddPoint(dol, -kier * 0.16f, kier * 0.13f);
        tor.AddPoint(q + w * 0.139f + bok * 0.056f, bok * 0.16f, -bok * 0.07f);
        tor.AddPoint(q, w * 0.072f);
        float dl = tor.GetBakedLength(); int ile = Mathf.Clamp(Mathf.RoundToInt(dl / 0.024f), 1, MaxOgniw);
        b.Ogniwa.VisibleInstanceCount = ile;
        var szer = Vector3.Right * s;
        for (int j = 0; j < ile; j++)
        {
            float u = (j + 0.5f) / ile, h = dl * u;
            var z = (tor.SampleBaked(h + 0.009f) - tor.SampleBaked(h - 0.009f)).Normalized();
            var x = szer.Slide(z).Normalized();
            if (x.LengthSquared() < 0.5f) x = z.Cross(Mathf.Abs(z.Y) < 0.9f ? Vector3.Up : Vector3.Forward).Normalized();
            var cel = k.Basis.X.Slide(z).Normalized();
            if (cel.LengthSquared() > 0.5f)   // przy podajniku ogniwa skręcają się do jego szerokości
            {
                if (cel.Dot(x) < 0) cel = -cel;
                x = x.Lerp(cel, Mathf.SmoothStep(0.72f, 1, u)).Normalized();
            }
            szer = x;
            b.Ogniwa.SetInstanceTransform(j, new Transform3D(new Basis(x, z.Cross(x), z), tor.SampleBaked(h)));
        }
    }
}
