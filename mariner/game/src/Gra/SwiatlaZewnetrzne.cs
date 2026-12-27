// Światła zewnętrzne (pulpit 18, SWIATLA_1…8) i rozpoznawcze (pulpit 4, ROZP_1…4 ON/OFF/SIGNAL z kluczem KLUCZ_SYG, pulpit 16).
// Od pulpitu PBM-3D (2026-12-27): położenia BRT./DIM i FLASH, reflektory lądowania wysuwane silnikiem; świateł dziobowych, kołowania,
// sygnalizacyjnych i cumowniczych PBM-3D nie ma na pulpicie, więc zniknęły. Tempo wysuwania i błysków oraz jasność DIM są zgadnięte.
// Świecą przy prądzie na szynie (> 18 V). Pobór liczy Systemy.Krok (reflektory 20 A, reszta po 3 A).
// W kloszach modelu świecą: pozycyjne na końcach skrzydeł (MAT_POS_L czerwone, MAT_POS_R zielone), ogonowe (MAT_POS_TAIL),
// reflektory lądowania pod skrzydłem (MAT_LANDING_*) i rozpoznawcze na prawej końcówce (RC5D3_ID_*, od 2026-12-27): czerwone,
// zielone i bursztynowe od spodu, białe na wierzchu (AN 01-35EE-1, PDF s. 85 i 86; kolejność i rozstaw zgadnięte).
// Reszta nie ma kloszy, miejsca to założenie gry (C): kotwiczne na grzbiecie, formacji/sekcji niebieskawe przyćmione
// na grzbiecie i skrzydłach (AN 01-35EE-1 wymienia światła formacyjne bez miejsca).
// 2026-12-19: punkty wzięte z powierzchni modelu (PBM3D_gra.glb: końcówka skrzydła x ±17,98 z 8,70 y 4,77, krawędź natarcia,
// grzbiet i dno kadłuba), światła na skrzydłach przypięte do kości B_WING_* — gną się razem ze skrzydłem (wcześniej wisiały
// w powietrzu przed końcówką). Zgaszone klosze są niewidoczne (były ciemne kulki), zapalone mają miękką poświatę.
using System.Collections.Generic;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class SwiatlaZewnetrzne : Node3D
{
    sealed class Lampa { public MeshInstance3D Klosz = null!, Poswiata = null!; public StandardMaterial3D Mat = null!; public ShaderMaterial MatPosw = null!; public Color Kolor; public Light3D? Swiatlo; public float Energia; public string Kosc = ""; public Vector3 P; }
    readonly Dictionary<string, List<Lampa>> lampy = new();
    float jasnosc;   // żarówki rozgrzewają się i stygną ok. 0,1 s
    readonly float[] wysuniecie = new float[2];   // reflektory lądowania 0 schowany … 1 wysunięty
    const float CzasWysuwania = 5, OkresBlysku = 1.2f;   // [s]
    double zegar;
    bool przypiete;
    static Texture2D? tekPoswiaty;

    public override void _Ready()
    {
        var bialy = new Color(1f, 0.93f, 0.8f); var czerw = new Color(1f, 0.12f, 0.08f); var ziel = new Color(0.2f, 1f, 0.35f);
        var nieb = new Color(0.45f, 0.6f, 1f); var burs = new Color(1f, 0.6f, 0.1f);
        // reflektory lądowania w oprawach pod skrzydłem (szkło ±8,43, spód y 4,38)
        Reflektor("SWIATLA_1", new Vector3(-8.43f, 4.372f, 8.65f), bialy, "B_WING_L_05", podSkrzydlem: true);
        Reflektor("SWIATLA_2", new Vector3(8.43f, 4.372f, 8.65f), bialy, "B_WING_R_05", podSkrzydlem: true);
        // formacji/sekcji: na górze skrzydeł przy końcach i na grzbiecie kadłuba
        Dodaj("SWIATLA_3", new Vector3(-15.5f, 5.0f, 8.2f), nieb, 0.05f, 0.6f, 8, "B_WING_L_11");
        Dodaj("SWIATLA_3", new Vector3(15.5f, 5.0f, 8.2f), nieb, 0.05f, 0.6f, 8, "B_WING_R_11");
        Dodaj("SWIATLA_5", new Vector3(0, 4.15f, 13.5f), nieb, 0.05f, 0.6f, 8);
        Dodaj("SWIATLA_5", new Vector3(0, 4.42f, 17.5f), nieb, 0.05f, 0.6f, 8);
        // pozycyjne: klosze na końcówkach skrzydeł (L czerwone, P zielone; szkło 0,26 × 0,11 × 0,47 m) i na końcu kadłuba (białe)
        Dodaj("SWIATLA_7", new Vector3(-17.73f, 4.895f, 8.205f), czerw, 0.06f, 0.5f, 5, "B_WING_L_12", new Vector3(0.135f, 0.062f, 0.24f));
        Dodaj("SWIATLA_7", new Vector3(17.73f, 4.895f, 8.205f), ziel, 0.06f, 0.5f, 5, "B_WING_R_12", new Vector3(0.135f, 0.062f, 0.24f));
        Dodaj("SWIATLA_8", new Vector3(0, 4.43f, 24.25f), bialy, 0.055f, 0.5f, 5);
        Dodaj("SWIATLA_6", new Vector3(0, 4.13f, 11.0f), bialy, 0.06f, 0.5f, 5);       // kotwiczne na grzbiecie za skrzydłem
        // rozpoznawcze: szkła kloszy z modelu (promień 0,06 m, spód y 4,61…4,62, wierzch 4,93)
        var szklo = new Vector3(0.060f, 0.012f, 0.060f);
        Dodaj("ROZP_1", new Vector3(17.33f, 4.922f, 8.305f), bialy, 0.045f, 0.6f, 6, "B_WING_R_12", szklo, Vector3.Up);
        Color[] rozp = { new(1f, 0.02f, 0.01f), ziel, new(1f, 0.5f, 0.03f) };   // czystsza czerwień i bursztyn: przy pełnej jasności muszą się różnić
        float[] ry = { 4.622f, 4.618f, 4.615f };
        for (int i = 0; i < 3; i++) Dodaj($"ROZP_{i + 2}", new Vector3(17.33f, ry[i], 7.99f + 0.315f * i), rozp[i], 0.045f, 0.6f, 6, "B_WING_R_12", szklo, Vector3.Down);
    }

    static Texture2D TekPoswiaty()
    {
        if (tekPoswiaty != null) return tekPoswiaty;
        var g = new Gradient { Offsets = new[] { 0f, 0.15f, 0.5f, 1f }, Colors = new[] { new Color(1, 1, 1, 1), new Color(1, 1, 1, 0.55f), new Color(1, 1, 1, 0.12f), new Color(1, 1, 1, 0) } };
        return tekPoswiaty = new GradientTexture2D { Gradient = g, Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new Vector2(0.5f, 0.5f), FillTo = new Vector2(0.5f, 0f), Width = 64, Height = 64 };
    }

    // Poświata zwrócona do kamery i przysunięta do niej: środek leży przy blasze, więc bez tego skrzydło ucinało jej pół.
    // normalna != 0: lampa wpuszczona w poszycie, z drugiej strony poświaty nie widać
    const string KodPoswiaty = """
        shader_type spatial;
        render_mode unshaded, blend_add, depth_draw_never, shadows_disabled;
        uniform sampler2D tekstura : source_color;
        uniform vec4 kolor : source_color;
        uniform vec3 normalna = vec3(0.0);
        varying float widac;
        void vertex() {
            vec3 sr = (VIEW_MATRIX * MODEL_MATRIX[3]).xyz;
            float odl = max(length(sr), 0.01);
            widac = 1.0;
            float blizej = 0.08;   // klosz wystający z poszycia; więcej prześwitywałoby przez cienką końcówkę skrzydła
            if (dot(normalna, normalna) > 0.1) {
                vec3 n = normalize(mat3(VIEW_MATRIX) * mat3(MODEL_MATRIX) * normalna);
                widac = smoothstep(-0.02, 0.25, dot(n, -sr / odl));
                blizej = 0.3;
            }
            sr *= 1.0 - min(blizej, 0.5 * odl) / odl;
            MODELVIEW_MATRIX = mat4(vec4(1.0, 0.0, 0.0, 0.0), vec4(0.0, 1.0, 0.0, 0.0), vec4(0.0, 0.0, 1.0, 0.0), vec4(sr, 1.0));
        }
        void fragment() {
            vec4 t = texture(tekstura, UV) * kolor;
            ALBEDO = t.rgb;
            ALPHA = t.a * t.a * widac;   // kwadrat: nocą brzeg gaśnie miękko, bez niego z bliska była kula
        }
        """;
    static Shader? shaderPoswiaty;

    /// <summary>Miękka poświata: z daleka widać światło, z bliska nie zasłania klosza.</summary>
    MeshInstance3D Poswiata(Vector3 p, Color c, float rozmiar, Vector3 normalna, out ShaderMaterial mat)
    {
        mat = new ShaderMaterial { Shader = shaderPoswiaty ??= new Shader { Code = KodPoswiaty }, RenderPriority = 1 };
        mat.SetShaderParameter("tekstura", TekPoswiaty()); mat.SetShaderParameter("kolor", c); mat.SetShaderParameter("normalna", normalna);
        var m = new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(rozmiar, rozmiar) }, MaterialOverride = mat, Position = p, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false };
        AddChild(m);
        return m;
    }

    /// <summary>ksztalt = półosie świecącego klosza w modelu; bez niego kula o promieniu r.</summary>
    void Dodaj(string id, Vector3 p, Color c, float r, float energia, float zasieg, string kosc = "", Vector3? ksztalt = null, Vector3 normalna = default)
    {
        var mat = new StandardMaterial3D { AlbedoColor = c, EmissionEnabled = true, Emission = c, EmissionEnergyMultiplier = 0, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
        var m = new MeshInstance3D { Mesh = new SphereMesh { Radius = r, Height = 2 * r, RadialSegments = 20, Rings = 8 }, MaterialOverride = mat, Position = p, Scale = ksztalt is { } k ? k / r : Vector3.One, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false };
        AddChild(m);
        var pw = Poswiata(p, c, r * 14, normalna, out var mp);
        // bez OmniLight: lampka pozycyjna przy samej powierzchni malowała całą końcówkę skrzydła na czerwono/zielono
        Lista(id).Add(new Lampa { Klosz = m, Poswiata = pw, Mat = mat, MatPosw = mp, Kolor = c, Swiatlo = null, Energia = energia, Kosc = kosc, P = p });
    }

    void Reflektor(string id, Vector3 p, Color c, string kosc = "", float energia = 3f, float zasieg = 450, float kat = 9, float nachylenie = -6, bool podSkrzydlem = false)
    {
        var mat = new StandardMaterial3D { AlbedoColor = c, EmissionEnabled = true, Emission = c, EmissionEnergyMultiplier = 0, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
        var m = new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.11f, BottomRadius = 0.11f, Height = 0.02f }, MaterialOverride = mat, Position = p, RotationDegrees = new Vector3(podSkrzydlem ? 0 : 90, 0, 0), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false };
        AddChild(m);
        var pw = Poswiata(p + (podSkrzydlem ? new Vector3(0, -0.05f, 0) : new Vector3(0, 0, -0.05f)), c, 1.4f, podSkrzydlem ? new Vector3(0, -0.5f, -0.87f) : default, out var mp);
        // świeci do przodu (−Z) i lekko w dół (reflektory lądowania ustawione na wodę przed samolotem)
        var l = new SpotLight3D { Position = p, LightColor = c, SpotRange = zasieg, SpotAngle = kat, LightEnergy = 0, ShadowEnabled = false, Visible = false, RotationDegrees = new Vector3(nachylenie, 0, 0) };
        AddChild(l);
        Lista(id).Add(new Lampa { Klosz = m, Poswiata = pw, Mat = mat, MatPosw = mp, Kolor = c, Swiatlo = l, Energia = energia * 8, Kosc = kosc, P = p });
    }

    /// <summary>Światła na skrzydłach przenosi pod BoneAttachment3D kości skrzydła (odstęp liczony od pozy spoczynkowej).</summary>
    void Przypnij()
    {
        przypiete = true;
        var rodzic = GetParent() as Node3D;
        // szkielet skrzydła, nie pierwszy z brzegu: modele załogi też mają Skeleton3D, bez kości B_WING_*
        Skeleton3D? sk = null;
        for (var w = rodzic; w != null && sk == null; w = w.GetParent() as Node3D)
            foreach (var n in w.FindChildren("*", "Skeleton3D", true, false)) if (n is Skeleton3D s && s.FindBone("B_WING_R_12") >= 0) { sk = s; break; }
        if (sk == null) { GD.PushWarning("Światła zewnętrzne: brak szkieletu skrzydła, światła nie idą za ugięciem"); return; }
        var doSk = sk.GlobalTransform.AffineInverse() * GlobalTransform;   // układ świateł → układ szkieletu (stały)
        var uchwyty = new Dictionary<string, BoneAttachment3D>();
        foreach (var l in lampy.Values)
            foreach (var la in l)
            {
                if (la.Kosc == "") continue;
                int b = sk.FindBone(la.Kosc);
                if (b < 0) continue;
                if (!uchwyty.TryGetValue(la.Kosc, out var u)) { u = new BoneAttachment3D { BoneName = la.Kosc, Name = "Swiatla_" + la.Kosc }; sk.AddChild(u); uchwyty[la.Kosc] = u; }
                var odKosci = sk.GetBoneGlobalRest(b).AffineInverse() * doSk;
                foreach (Node3D? n in new Node3D?[] { la.Klosz, la.Poswiata, la.Swiatlo })
                {
                    if (n == null) continue;
                    var t = odKosci * n.Transform;
                    n.GetParent().RemoveChild(n); u.AddChild(n); n.Transform = t;
                }
            }
    }

    List<Lampa> Lista(string id) { if (!lampy.TryGetValue(id, out var l)) lampy[id] = l = new(); return l; }

    /// <summary>Czy w tym punkcie modelu nie ma już części, na której siedzi lampa.</summary>
    public System.Func<Vector3, bool>? Brak;

    public void Aktualizuj(StanKabiny k, float[]? tel, double dt)
    {
        bool prad = tel != null && tel.Length > Tel.Napiecie && tel[Tel.Napiecie] > 18;
        jasnosc = Mathf.MoveToward(jasnosc, prad ? 1 : 0, (float)dt * 10);
        if (!przypiete) Przypnij();
        bool klucz = k.W[Kabina.I("KLUCZ_SYG")] > 0.5f, zewn = k.Wl(Kabina.I("BEZP_SWIATLA"));
        zegar += dt;
        bool blysk = zegar % OkresBlysku < OkresBlysku / 2;
        foreach (var (id, l) in lampy)
        {
            int e = Kabina.I(id);
            float s;
            if (id.StartsWith("ROZP_")) s = zewn && (k.Poz(e) == 0 || k.Poz(e) == 2 && klucz) ? 1 : 0;
            else
            {
                int nr = id[^1] - '0';
                s = Kabina.Swiatlo(k, nr);
                if (nr <= 2)
                {
                    if (prad && k.Wl(Kabina.I("BEZP_REFL")) && k.Poz(e) != 1) wysuniecie[nr - 1] = Mathf.MoveToward(wysuniecie[nr - 1], k.Poz(e) == 2 ? 1 : 0, (float)dt / CzasWysuwania);
                    if (wysuniecie[nr - 1] < 0.95f) s = 0;
                }
                else if (s < 0) s = blysk ? -s : 0;
            }
            float jl = s * jasnosc;
            foreach (var la in l)
            {
                float j = Brak?.Invoke(la.P) == true ? 0 : jl;
                la.Klosz.Visible = la.Poswiata.Visible = j > 0.01f;
                la.Mat.EmissionEnergyMultiplier = 4 * j;
                la.MatPosw.SetShaderParameter("kolor", new Color(la.Kolor, 0.9f * j));
                if (la.Swiatlo != null) { la.Swiatlo.Visible = j > 0.01f; la.Swiatlo.LightEnergy = la.Energia * j; }
            }
        }
    }
}
