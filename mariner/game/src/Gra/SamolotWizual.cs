// Wygląd samolotu: wczytuje model przygotowany narzędziem tools/models/przygotuj_do_gry.py
// (PBM3D_gra.glb: STATYKA, SZYBY, ZEWN_L/R, PIV_* ruchome części, opcjonalnie szkielet skrzydła RIG_WING
// z 2×12 kośćmi B_WING_*, części FRG_WING_* i zaślepki BRK_WING_*).
// Podmiana modelu = nowy GLB i JSON w assets/samolot/, kod się nie zmienia.
using System;
using System.Collections.Generic;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class SamolotWizual : Node3D
{
    public const string SciezkaModelu = "res://assets/samolot/PBM3D_gra.glb";
    Node3D model = null!;
    MeshInstance3D? zaslepkaL, zaslepkaR;   // BRK_WING_L/R: zamknięcie przekroju po urwaniu (od M05.17)
    static StandardMaterial3D? matZlomu;
    Node3D? smigloL, smigloR, wysL, wysR, kierL, kierR, lotkaL, lotkaR, klapaL, klapaR;
    // od M05.31: kolumny sterowe i wolanty pilotów (ruch z drążka i lotek)
    readonly Node3D?[] kolumna = new Node3D?[2], wolant = new Node3D?[2];
    readonly Transform3D[] kolumna0 = new Transform3D[2], wolant0 = new Transform3D[2];
    readonly Node3D?[] pedalL = new Node3D?[2], pedalP = new Node3D?[2];   // węzły z KOKPIT_1_0.glb: PodepnijStery
    readonly Vector3[] osWolantu = { Vector3.Forward, Vector3.Forward };
    // wszystkie nieprzezroczyste siatki z położeniem w układzie modelu (statyka + ruchome części):
    // shader dostaje ich początek, więc maski urwania i ugięcie działają też na lotkach i klapach
    readonly List<(MeshInstance3D Mi, Transform3D Wmodelu)> czesci = new();
    readonly Dictionary<Material, ShaderMaterial> materialy = new();
    // szkielet skrzydła (od M05.17): kości gną poszycie według linii ugięcia z fizyki
    Skeleton3D? szkielet;
    MeshInstance3D? skora;
    readonly int[][] kosci = { new int[12], new int[12] };
    readonly Transform3D[][] spoczynek = { new Transform3D[12], new Transform3D[12] };
    MeshInstance3D? frgL, frgR;                 // gotowe poszycie odłamanej części (FRG_WING_L/R)
    MeshInstance3D? zewnL, zewnR;               // osprzęt za stacją złomu (pływak, zastrzały, światła)
    double[] xWezla = Array.Empty<double>();
    Vector3 osWysL = Vector3.Right, osWysR = Vector3.Right, osKierL = Vector3.Up, osKierR = Vector3.Up,
            osLotL = Vector3.Right, osLotR = Vector3.Right, osKlapL = Vector3.Right, osKlapR = Vector3.Right;
    readonly float[] prL = new float[Samolot.Wezly], prR = new float[Samolot.Wezly];
    double katSmigla0, katSmigla1;
    // rozmycie śmigieł: półprzezroczysta tarcza na osi śmigła; łopaty bledną, gdy obrót > ~10 obr/s (oko ich nie rozróżnia)
    MeshInstance3D? tarczaL, tarczaR;
    const string ShaderTarczy = @"shader_type spatial;
render_mode blend_mix, cull_disabled, depth_draw_never, specular_disabled;
uniform float krycie = 0.0;
uniform float r_piasty = 0.12;
uniform float promien = 2.06;
varying vec2 xy;
void vertex() { xy = VERTEX.xy / promien; }
void fragment() {
    float r = length(xy);                                     // 0 = środek, 1 = czubki łopat
    float pas = smoothstep(r_piasty, r_piasty + 0.12, r) * (1.0 - smoothstep(0.94, 1.0, r));
    float czubek = smoothstep(0.80, 0.90, r) * (1.0 - smoothstep(0.93, 1.0, r));   // żółte końcówki łopat (wg modelu RC5A)
    ALBEDO = mix(vec3(0.07, 0.075, 0.08), vec3(0.85, 0.65, 0.12), czubek);
    float gestosc = mix(0.30, 0.12, smoothstep(0.3, 0.9, r));   // cztery łopaty zajmują ok. 1/4 tarczy, przy czubkach mniej
    ALPHA = krycie * pas * mix(gestosc, 0.30, czubek);
    ROUGHNESS = 1.0;
}";
    W3 srodekMasy;
    Shader shader = null!;

    public void Zbuduj(W3 srodekMasyModelu, double[] xWezlaUgiecia, Dictionary<string, GeoWezel>? wezly = null)
    {
        srodekMasy = srodekMasyModelu;
        xWezla = xWezlaUgiecia;
        shader = GD.Load<Shader>("res://shadery/samolot.gdshader");
        var scena = GD.Load<PackedScene>(SciezkaModelu);
        model = scena.Instantiate<Node3D>();
        model.Position = -Wek(srodekMasyModelu);   // środek węzła samolotu = środek masy z fizyki
        AddChild(model);
        smigloL = model.FindChild("PIV_SMIGLO_L") as Node3D;
        smigloR = model.FindChild("PIV_SMIGLO_R") as Node3D;
        DodajTarcze(smigloL, ref tarczaL);
        DodajTarcze(smigloR, ref tarczaR);
        wysL = model.FindChild("PIV_STER_WYS_L") as Node3D;
        wysR = model.FindChild("PIV_STER_WYS_R") as Node3D;
        kierL = model.FindChild("PIV_STER_KIER_L") as Node3D;
        kierR = model.FindChild("PIV_STER_KIER_R") as Node3D;
        lotkaL = model.FindChild("PIV_LOTKA_L") as Node3D;   // od M05.15; w starszych modelach lotki są w statyce
        lotkaR = model.FindChild("PIV_LOTKA_R") as Node3D;
        klapaL = model.FindChild("PIV_KLAPA_L") as Node3D;
        klapaR = model.FindChild("PIV_KLAPA_R") as Node3D;
        ZnajdzWycieraczki();
        // osie zawiasów z modelu (skośne zawiasy lotek/klap, pochylone stateczniki); domyślnie osie gry
        Vector3 Os(string n, Vector3 dom) =>
            wezly != null && wezly.TryGetValue(n, out var w) && w.Os is { Length: 3 } o ? new Vector3((float)o[0], (float)o[1], (float)o[2]).Normalized() : dom;
        osWysL = Os("PIV_STER_WYS_L", Vector3.Right); osWysR = Os("PIV_STER_WYS_R", Vector3.Right);
        osKierL = Os("PIV_STER_KIER_L", Vector3.Up); osKierR = Os("PIV_STER_KIER_R", Vector3.Up);
        osLotL = Os("PIV_LOTKA_L", Vector3.Right); osLotR = Os("PIV_LOTKA_R", Vector3.Right);
        osKlapL = Os("PIV_KLAPA_L", Vector3.Right); osKlapR = Os("PIV_KLAPA_R", Vector3.Right);
        osWolantu[0] = Os("PIV_WOLANT_pilot", Vector3.Forward); osWolantu[1] = Os("PIV_WOLANT_copilot", Vector3.Forward);
        matZlomu ??= new StandardMaterial3D { AlbedoColor = new Color(0.09f, 0.085f, 0.08f), Roughness = 0.9f, Metallic = 0.3f, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
        zaslepkaL = model.FindChild("BRK_WING_L") as MeshInstance3D;
        zaslepkaR = model.FindChild("BRK_WING_R") as MeshInstance3D;
        foreach (var z in new[] { zaslepkaL, zaslepkaR })
            if (z != null) { z.MaterialOverride = matZlomu; z.Visible = false; }
        frgL = model.FindChild("FRG_WING_L") as MeshInstance3D;
        frgR = model.FindChild("FRG_WING_R") as MeshInstance3D;
        zewnL = model.FindChild("ZEWN_L") as MeshInstance3D;
        zewnR = model.FindChild("ZEWN_R") as MeshInstance3D;
        szkielet = model.FindChildren("*", "Skeleton3D", true, false).Count > 0 ? (Skeleton3D)model.FindChildren("*", "Skeleton3D", true, false)[0] : null;
        if (szkielet != null)
        {
            string[] st = { "L", "R" };
            for (int i = 0; i < 2; i++)
                for (int k = 0; k < 12; k++)
                {
                    kosci[i][k] = szkielet.FindBone($"B_WING_{st[i]}_{k + 1:00}");
                    if (kosci[i][k] < 0) { szkielet = null; break; }
                    spoczynek[i][k] = szkielet.GetBoneGlobalRest(kosci[i][k]);
                }
            if (szkielet != null)
                foreach (var c in szkielet.GetChildren()) if (c is MeshInstance3D m) skora = m;
        }
        var odwr = model.GlobalTransform.AffineInverse();
        foreach (var mi in Siatki(model))
        {
            if (mi == zaslepkaL || mi == zaslepkaR) continue;
            if (mi == frgL || mi == frgR) { ZamienMaterialy(mi); mi.Visible = false; continue; }
            bool szyba = mi.Name.ToString().StartsWith("SZYBY");
            if (szyba)
            {
                ZrobSzybe(mi);
                // stara szyba dziobu bombardiera leżała kilka cm za nierozciętym poszyciem; szyby okna są w STATION_BOMBARDIER.glb
                if (mi.Name == "SZYBY")
                {
                    mi.MaterialOverride = null;
                    for (int s = 0; s < mi.Mesh.GetSurfaceCount(); s++)
                        mi.SetSurfaceOverrideMaterial(s, mi.Mesh.SurfaceGetMaterial(s)?.ResourceName == "MAT_GLASS_TURRET" ? Ukryty() : SamolotWizual.szyba);
                }
                continue;
            }
            ZamienMaterialy(mi);
            var t = odwr * mi.GlobalTransform;
            if (mi.Name == "WNETRZE") mi.SetInstanceShaderParameter("dziob_stary", 1f);   // zastępcze bryły dziobu (samolot.gdshader)
            mi.SetInstanceShaderParameter("poczatek", mi == skora ? Vector3.Zero : t.Origin);
            if (mi == skora) { mi.SetInstanceShaderParameter("szkielet", 1f); continue; }   // skóry nie kopiujemy do kawałków
            czesci.Add((mi, t));
        }
        matPlatkow = new ShaderMaterial { Shader = shader };
        matPlatkow.SetShaderParameter("platki", 1f);
        materialy[new StandardMaterial3D()] = matPlatkow;   // w tym słowniku dostaje ugięcie skrzydła jak reszta płatowca
        var xw = new float[Samolot.Wezly];
        for (int j = 0; j < xw.Length && j < xWezla.Length; j++) xw[j] = (float)xWezla[j];
        foreach (var sm in materialy.Values) sm.SetShaderParameter("x_wezla", xw);
        ZbudujBron();
        foreach (var (m, sm) in materialy) if (m.ResourceName == "MAT_Hull" && sm.GetShaderParameter("ma_kolor").AsSingle() > 0.5f) MatKadluba = sm;
        ZbudujKomory();
        GD.Print($"Model: części {czesci.Count}, wieżyczki i km: {string.Join(",", bron.Keys)}, szkielet skrzydła: {(szkielet != null ? "tak" : "nie")}, skóra: {skora?.Name}, FRG: {(frgL != null && frgR != null ? "tak" : "nie")}, ZEWN: {(zewnL != null ? "tak" : "nie")}");
    }

    // ---------------- dziury w poszyciu (Gra/Uszkodzenia.cs) ----------------
    TriangleMesh? siatkaTrafien;
    readonly Vector4[] dziuryShader = new Vector4[Gra.MaxDziur];

    /// <summary>Pierwsze przecięcie odcinka a→b (układ modelu, siatka w spoczynku) z siatką samolotu.</summary>
    public bool Przebicie(Vector3 a, Vector3 b, out Vector3 p) => Przebicie(a, b, out p, out _);

    /// <summary>Jak wyżej; n = prostopadła do blachy zwrócona w stronę a.</summary>
    public bool Przebicie(Vector3 a, Vector3 b, out Vector3 p, out Vector3 n)
    {
        p = default; n = (a - b).Normalized();
        if (siatkaTrafien == null)
        {   // raz, przy pierwszym trafieniu: wszystkie siatki statyki i skóra skrzydła w układzie modelu (~kilkaset ms)
            var sciany = new List<Vector3>();
            foreach (var (mi, t) in czesci)
                foreach (var v in mi.Mesh.GetFaces()) sciany.Add(t * v);
            if (skora?.Mesh != null) sciany.AddRange(skora.Mesh.GetFaces());
            siatkaTrafien = new TriangleMesh();
            siatkaTrafien.CreateFromFaces(sciany.ToArray());
        }
        var r = siatkaTrafien.IntersectSegment(a, b);
        if (r == null || r.Count == 0 || !r.ContainsKey("position")) return false;
        p = r["position"].AsVector3();
        if (r.ContainsKey("normal") && r["normal"].AsVector3() is var nn && nn.LengthSquared() > 0.5f) n = nn.Dot(n) < 0 ? -nn : nn;
        return true;
    }

    public int WersjaDziur, IleDziur;
    readonly Vector4[] olejShader = new Vector4[2];
    /// <summary>Plamy oleju na gondolach (0 = lewa, 1 = prawa): xyz spód osłony silnika, w = 0..1.</summary>
    public void UstawOlej(int i, Vector4 o)
    {
        if (olejShader[i] == o) return;
        olejShader[i] = o;
        foreach (var sm in materialy.Values) sm.SetShaderParameter("olej_plamy", olejShader);
    }

    readonly Vector4[] dziuryKShader = new Vector4[Gra.MaxDziur];
    MeshInstance3D? platki; ShaderMaterial? matPlatkow;

    /// <summary>Odgięte płatki rozdartej blachy (prawdziwa siatka, więc sterczą także z profilu i od środka): po 20 mm i przy wylotach.
    /// Materiał płatowca z platki = 1: ugina się ze skrzydłem i znika z urwaną końcówką.</summary>
    void PlatkiBlachy(IReadOnlyList<Vector4> d, IReadOnlyList<Vector4> kier)
    {
        if (platki == null) { platki = new MeshInstance3D { Name = "PlatkiBlachy", CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, MaterialOverride = matPlatkow }; model.AddChild(platki); }
        var v = new List<Vector3>(); var nor = new List<Vector3>();
        void Trojkat(Vector3 a, Vector3 b, Vector3 c) { var n = (b - a).Cross(c - a).Normalized(); v.Add(a); v.Add(b); v.Add(c); nor.Add(n); nor.Add(n); nor.Add(n); }
        for (int i = 0; i < d.Count; i++)
        {
            if (kier[i].W < 0.5f) continue;
            var s = new Vector3(d[i].X, d[i].Y, d[i].Z); var k = new Vector3(kier[i].X, kier[i].Y, kier[i].Z); float r = d[i].W;
            if (!Przebicie(s - k * 0.08f, s + k * 0.08f, out _, out var n)) continue;   // n w stronę, z której przyleciał pocisk
            bool duza = kier[i].W > 1.5f;
            var los = new Random((int)(s.X * 1000) * 31 + (int)(s.Z * 1000));
            float R() => (float)los.NextDouble();
            var u = n.Cross(Mathf.Abs(n.Y) < 0.9f ? Vector3.Up : Vector3.Right).Normalized(); var w = n.Cross(u);
            int ile = duza ? 7 + los.Next(4) : 4;
            float a0 = R() * Mathf.Tau;
            for (int j = 0; j < ile; j++)
            {
                if (R() < 0.2f) continue;   // ten płatek urwało
                // 20 mm wybucha tuż za poszyciem i wypycha blachę na zewnątrz, część płatków zostaje wgięta; wylot zawsze na zewnątrz
                var g = duza ? (R() < 0.75f ? n : -n) : -n;
                float a = a0 + (j + 0.5f * R()) * Mathf.Tau / ile, sz = Mathf.Tau / ile * (0.25f + 0.2f * R()), dl = r * (0.45f + 0.75f * R()), skret = (R() - 0.5f) * 0.6f;
                Vector3 P(float kat, float prom, float h)
                {
                    var e = u * Mathf.Cos(kat) + w * Mathf.Sin(kat); float c = e.Dot(k);
                    return s + e * prom * Mathf.Min(2.5f, 1 / Mathf.Sqrt(1 - 0.91f * c * c)) + g * h;   // wzdłuż skosu dziura jest dłuższa (samolot.gdshader)
                }
                float zew = 1.02f * r;
                var a1 = P(a - sz, zew, 0); var a2 = P(a + sz, zew, 0);
                var b1 = P(a - sz * 0.75f + skret * 0.3f, zew + dl * 0.05f, dl * 0.55f); var b2 = P(a + sz * 0.7f + skret * 0.3f, zew + dl * 0.05f, dl * 0.5f);
                var cz = P(a + skret, zew + dl * (0.25f + 0.35f * R()), dl * (0.8f + 0.2f * R()));
                Trojkat(a1, a2, b1); Trojkat(b1, a2, b2); Trojkat(b1, b2, cz);
            }
        }
        if (v.Count == 0) { platki.Mesh = null; return; }
        var t = new Godot.Collections.Array(); t.Resize((int)Mesh.ArrayType.Max);
        t[(int)Mesh.ArrayType.Vertex] = v.ToArray(); t[(int)Mesh.ArrayType.Normal] = nor.ToArray();
        var m = new ArrayMesh(); m.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, t);
        platki.Mesh = m;
    }

    /// <summary>d: środek i promień; kier: kierunek lotu pocisku i rodzaj (0 wlot km, 0,6 poszarpany wlot odłamka granatu, 1 wylot lub odłamek od środka, 2 wyrwa 20 i 25 mm).</summary>
    public void UstawDziury(IReadOnlyList<Vector4> d, IReadOnlyList<Vector4> kier)
    {
        int n = Math.Min(d.Count, dziuryShader.Length);
        WersjaDziur++; IleDziur = n;
        for (int i = 0; i < dziuryShader.Length; i++) { dziuryShader[i] = i < n ? d[i] : Vector4.Zero; dziuryKShader[i] = i < n ? kier[i] : Vector4.Zero; }
        PlatkiBlachy(d, kier);
        foreach (var sm in materialy.Values) { sm.SetShaderParameter("dziury", dziuryShader); sm.SetShaderParameter("dziury_k", dziuryKShader); sm.SetShaderParameter("ile_dziur", n); }
    }

    /// <summary>Ugięcie linii skrzydła w danym miejscu rozpiętości (m), interpolacja jak w shaderze.</summary>
    float W(float[] p, float ax)
    {
        if (xWezla.Length < 2 || ax <= xWezla[0]) return 0;
        for (int i = 0; i < xWezla.Length - 1; i++)
            if (ax <= xWezla[i + 1]) { float t = (ax - (float)xWezla[i]) / (float)(xWezla[i + 1] - xWezla[i]); return p[i] + (p[i + 1] - p[i]) * t; }
        int n = xWezla.Length - 1;
        return p[n] + (ax - (float)xWezla[n]) * (p[n] - p[n - 1]) / (float)(xWezla[n] - xWezla[n - 1]);
    }

    /// <summary>Kości: każda obrócona wokół osi cięciwy (Z) o nachylenie linii ugięcia i podniesiona o ugięcie swojej głowy.</summary>
    void UstawKosci()
    {
        if (szkielet == null) return;
        for (int i = 0; i < 2; i++)
        {
            var p = i == 0 ? prL : prR;
            float zn = i == 0 ? -1 : 1;
            for (int k = 0; k < 12; k++)
            {
                var rest = spoczynek[i][k];
                float x0 = Math.Abs(rest.Origin.X);
                float x1 = k < 11 ? Math.Abs(spoczynek[i][k + 1].Origin.X) : x0 + 1.4f;
                float w0 = W(p, x0), w1 = W(p, x1);
                float fi = Mathf.Atan2(w1 - w0, Math.Max(x1 - x0, 0.1f));
                var b = new Basis(Vector3.Back, zn * fi) * rest.Basis;
                szkielet.SetBoneGlobalPose(kosci[i][k], new Transform3D(b, rest.Origin + new Vector3(0, w0, 0)));
            }
        }
    }

    static IEnumerable<MeshInstance3D> Siatki(Node n)
    {
        if (n is MeshInstance3D m) yield return m;
        foreach (var c in n.GetChildren()) foreach (var x in Siatki(c)) yield return x;
    }

    static ShaderMaterial? ukryty;
    static ShaderMaterial Ukryty() => ukryty ??= new ShaderMaterial { Shader = new Shader { Code = "shader_type spatial; render_mode unshaded; void fragment() { discard; }" } };
    static ShaderMaterial? celownik;
    static StandardMaterial3D? malowane;

    static bool WWiezyczceDziobowej(Node n)
    {
        for (Node? x = n; x != null; x = x.GetParent())
            if (x.Name.ToString().StartsWith("WIEZ_BOW")) return true;
        return false;
    }

    void ZamienMaterialy(MeshInstance3D mi)
    {
        for (int s = 0; s < mi.Mesh.GetSurfaceCount(); s++)
        {
            var mat = mi.GetActiveMaterial(s);
            if (mat == null) continue;
            // stare zastępcze skrzynki amunicji przy km burtowych (WNETRZE) — zastąpione wyposażeniem środka od GPT
            // wyjątek: skrzynki w wieżyczce dziobowej (WIEZ_BOW_*) — tam nie ma nic od GPT, więc zostają widoczne
            if (mat.ResourceName == "MAT_INT_Amunicja" && !WWiezyczceDziobowej(mi))
            {
                mi.SetSurfaceOverrideMaterial(s, Ukryty());
                continue;
            }
            // gładkie km z bryły M05.28 zastępuje model AN-M2 (KM_M2.glb, DolozKm); dziób ma inny układ i zostaje na razie po staremu
            if (mat.ResourceName == "MAT_KM_Stal" && WezelKm(mi.Name.ToString()) != "" && KmM2() != null)
            {
                mi.SetSurfaceOverrideMaterial(s, Ukryty());
                continue;
            }
            // wieżyczki: szyba pancerna przed strzelcem i szybka celownika kolimatorowego są szkłem (w modelu kryte jak blacha)
            if (mi.Name.ToString().StartsWith("WIEZ_") && mat.ResourceName is "MAT_Pancerz" or "MAT_Celownik_szybka")
            {
                szyba ??= new ShaderMaterial { Shader = new Shader { Code = ShaderSzyby } };
                celownik ??= new ShaderMaterial { Shader = new Shader { Code = ShaderCelownika } };
                mi.SetSurfaceOverrideMaterial(s, mat.ResourceName == "MAT_Pancerz" ? szyba : celownik);
                continue;
            }
            // pompa, rękojeści i podstawa w wieżyczkach: malowane, a nie polerowana blacha
            if (mat.ResourceName == "MAT_INT_Aluminium" && mi.Name.ToString().StartsWith("WIEZ_"))
            {
                mi.SetSurfaceOverrideMaterial(s, malowane ??= new StandardMaterial3D { AlbedoColor = new Color(0.33f, 0.37f, 0.27f), Metallic = 0.1f, Roughness = 0.7f });
                continue;
            }
            if (!materialy.TryGetValue(mat, out var sm))
            {
                sm = new ShaderMaterial { Shader = shader };
                if (mat.ResourceName == "PBM3C | Blue Gray") sm.SetShaderParameter("ramy_wlazow", 1f);
                if (mat.ResourceName is "PBM3C | Blue Gray.001" or "MAT_Gunmetal" or "MAT_Brushed_alloy") sm.SetShaderParameter("rama_h02", 1f);
                if (mat is BaseMaterial3D b)
                {
                    sm.SetShaderParameter("kolor", b.AlbedoColor);
                    // od RC5A: materiały z mapami PBR biorą współczynniki wprost z modelu (farba ma metaliczność 0);
                    // stare materiały bez map zostają z dawnymi granicami
                    bool mapy = b.AlbedoTexture != null || b.RoughnessTexture != null || b.NormalTexture != null;
                    sm.SetShaderParameter("metal", mapy ? b.Metallic : Math.Clamp(b.Metallic, 0.15f, 0.7f));
                    sm.SetShaderParameter("szorstkosc", mapy ? b.Roughness : Math.Clamp(b.Roughness, 0.35f, 0.8f));
                    if (b.AlbedoTexture != null) { sm.SetShaderParameter("tex_kolor", b.AlbedoTexture); sm.SetShaderParameter("ma_kolor", 1f); }
                    // ORM glTF: Godot daje ten sam obraz jako chropowatość (kanał G) i metaliczność (B), okluzję (R) osobno
                    var orm = b.RoughnessTexture ?? b.MetallicTexture;
                    if (orm != null)
                    {
                        sm.SetShaderParameter("tex_orm", orm); sm.SetShaderParameter("ma_orm", 1f);
                        if (b.AOEnabled && b.AOTexture == orm) sm.SetShaderParameter("ma_ao", 1f);
                    }
                    if (b.NormalEnabled && b.NormalTexture != null)
                    {
                        sm.SetShaderParameter("tex_normal", b.NormalTexture); sm.SetShaderParameter("ma_normal", 1f);
                        sm.SetShaderParameter("sila_normal", b.NormalScale);
                    }
                    if (b.VertexColorUseAsAlbedo) sm.SetShaderParameter("kolor_wierzch", 1f);
                }
                materialy[mat] = sm;
            }
            mi.SetSurfaceOverrideMaterial(s, sm);
        }
    }

    // szyby: przezroczyste na wprost, pod kątem coraz bardziej lustrzane (Fresnel), z lekkimi smugami soli i kurzu,
    // które łapią słońce (szorstkość i krycie z szumu w układzie modelu); grube szkło przy krawędziach lekko zielonkawe.
    // Woda i szron (2026-12-19, Sim/SystemyPulpit: Mokro, Szron, wycieraczki) są NA SZKLE, w układzie modelu: krople ~1–3 mm
    // jako soczewki (zaburzona normalna łapie odbicia nieba i słońca, lekkie krycie), na postoju spływają w dół, w locie
    // pęd powietrza pcha je w górę szyby; wycieraczki zbierają wodę w swoim łuku na przednich szybach pilotów, a krople
    // wracają z deszczem. Szron to matowa warstwa od brzegów. Jeden materiał na całe oszklenie — koszt to kilka hashy na piksel szkła.
    // Celownik kolimatorowy wieżyczek: prawie przezroczysta szybka i świetlny znak „w nieskończoności” — liczony z kierunku
    // patrzenia w układzie luf, więc stoi na celu, gdy głowa się rusza, i znika poza szybką. Wzór znaku (kropka, okrąg
    // o promieniu 50 mil, cztery kreski) i barwa to OCENA według amerykańskich celowników z epoki, nie rysunek PBM.
    const string ShaderCelownika = @"
shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled;
uniform float jasnosc = 1.0;
float linia(float odl, float pol, float px) { return 1.0 - smoothstep(pol, pol + px, abs(odl)); }
void fragment() {
    vec3 d = transpose(mat3(VIEW_MATRIX) * mat3(MODEL_MATRIX)) * normalize(VERTEX);
    vec2 a = d.xy / max(abs(d.z), 0.001);
    float r = length(a), px = max(fwidth(r), 0.0004);
    float znak = 1.0 - smoothstep(0.0028, 0.0028 + px, r);
    znak = max(znak, linia(r - 0.050, 0.0011, px));
    float dl = step(0.050, r) * step(r, 0.072);
    znak = max(znak, dl * max(linia(a.x, 0.0010, px), linia(a.y, 0.0010, px)));
    ALBEDO = mix(vec3(0.75, 0.80, 0.78) * 0.25 * pow(jasnosc, 4.0), vec3(1.0, 0.33, 0.05) * 1.3 * jasnosc, znak);
    ALPHA = mix(0.05, 0.95, znak);
}
";

    /// <summary>Jasność znaku celownika: przy oku przyzwyczajonym do ciemności (podbita ekspozycja) lampka przygaszona.</summary>
    public static void UstawCelownik(float adaptacja) => celownik?.SetShaderParameter("jasnosc", 1f / Mathf.Max(1f, adaptacja));

    const string ShaderSzyby = @"
shader_type spatial;
render_mode blend_mix, cull_disabled, depth_draw_never;
uniform float mokro = 0.0;
uniform float szron = 0.0;
uniform float wl = 0.0;
uniform float wp = 0.0;
uniform float pioro_shader = 1.0;   // 0 = pióra wycieraczek są w modelu (RC5A: PIV_WYCIER_L/P), shader rysuje tylko zbieranie wody
uniform float czas = 0.0;
uniform float pod = 0.0;          // pęd powietrza 0..1 (IAS)
uniform float droga_pod = 0.0;    // całka po czasie z pod i z (1 - pod): przy zmianie prędkości krople płyną dalej, zamiast przeskakiwać
uniform float droga_spad = 0.0;
uniform float dzien = 1.0;        // w nocy woda na szybie nie świeci światłem lamp kabiny, tylko przyciemnia i faluje obraz
uniform float wewnatrz = 0.0;     // kamera w kadłubie (Gra.Zewnatrz == false)
uniform vec3 amb_kabiny = vec3(0.0);   // światło odbite w kokpicie (SwiatloKabiny)
uniform vec3 lampy = vec3(0.0);        // lampy kabiny przy szybach (kolor × energia)
uniform vec3 slonce_kier = vec3(0.0, 1.0, 0.0);
uniform vec3 slonce_kol = vec3(0.0);
varying vec3 lp;
varying vec3 ln;
float h3(vec3 p) { return fract(sin(dot(p, vec3(127.1, 311.7, 74.7))) * 43758.5453); }
float h2(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
float sz3(vec3 p) {
    vec3 i = floor(p); vec3 f = fract(p); f = f * f * (3.0 - 2.0 * f);
    return mix(mix(mix(h3(i), h3(i + vec3(1,0,0)), f.x), mix(h3(i + vec3(0,1,0)), h3(i + vec3(1,1,0)), f.x), f.y),
               mix(mix(h3(i + vec3(0,0,1)), h3(i + vec3(1,0,1)), f.x), mix(h3(i + vec3(0,1,1)), h3(i + vec3(1,1,1)), f.x), f.y), f.z);
}
// czas od ostatniego przejścia pióra wycieraczki nad punktem (pióro: kąt A·sin(ωt) od pionu szyby)
float odPrzejscia(vec2 q, vec2 os) {
    vec2 d = q - os;
    float r = length(d);
    if (r > 0.50 || r < 0.06 || d.y < -0.02) return 99.0;
    const float A = 0.85, W = 3.2;
    float fi = atan(d.x, d.y);
    if (abs(fi) > A + 0.04) return 99.0;
    float s = asin(clamp(fi / A, -1.0, 1.0)) / W;
    float T = 6.2831853 / W;
    return min(mod(czas - s, T), mod(czas - (3.14159265 / W - s), T));
}
float pioro(vec2 q, vec2 os, float kat) {
    vec2 d = q - os;
    vec2 k = vec2(sin(kat), cos(kat));
    float t = clamp(dot(d, k), 0.0, 0.48);
    return (1.0 - smoothstep(0.004, 0.008, length(d - k * t))) * step(0.08, t);
}
void vertex() { lp = VERTEX; ln = NORMAL; }
// miejsca po przesuwnej szybce bocznej (przednia połowa) i po włazach w dachu kabiny: ich szkło jest w WLAZY.glb (tools/models/wlazy.py)
bool w_szybce(vec3 p) {
    if (p.y < 3.3 || p.z < 3.14 || p.z > 3.90) return false;
    float gora = 3.768 - 0.148 * (p.z - 3.36);
    if (p.y > gora + 0.012) return p.z > 3.345 && p.z < 3.877;
    return abs(p.x) > 0.78 && p.z > 3.151 + (p.y - 3.366) * 0.49 && p.z < 3.68;
}
void fragment() {
    if (w_szybce(lp)) discard;
    vec3 an = abs(ln);
    // współrzędne na szkle (m): rzut na płaszczyznę najbliższą szybie; „góra” szyby = +y (boczne i przednie) albo +z (dachowe)
    vec2 q = an.z > max(an.x, an.y) ? lp.xy : an.x > an.y ? vec2(lp.z * sign(ln.x), lp.y) : vec2(lp.x, lp.z);
    // przednie szyby pilotów: współrzędna wzdłuż spadku szyby od dolnej ramy (y 3,36 m, stacja 2,50 m)
    bool przod = lp.z < 3.45 && lp.y > 3.3 && an.z > 0.35;
    vec2 qp = vec2(lp.x, length(vec2(lp.y - 3.36, lp.z - 2.50)));
    if (przod) q = qp;
    float woda = 0.0; vec2 nz = vec2(0.0); float wyc = 0.0; float film = 0.0;
    if (mokro > 0.005) {
        float zwyc = 1.0;
        if (przod) {
            float tl = wl > 0.5 ? odPrzejscia(qp, vec2(-0.52, 0.03)) : 99.0;
            float tp = wp > 0.5 ? odPrzejscia(qp, vec2(0.52, 0.03)) : 99.0;
            zwyc = clamp(min(tl, tp) / 1.6, 0.0, 1.0);   // po przejściu pióra krople wracają w ~1,6 s
            float a = sin(czas * 3.2) * 0.85, b = sin(czas * 3.2 + 0.4) * 0.85;
            wyc = pioro_shader * max(wl * pioro(qp, vec2(-0.52, 0.03), a), wp * pioro(qp, vec2(0.52, 0.03), b));
        }
        // dwie warstwy kropel: drobne (8 mm komórki) i większe (18 mm), część spływa / jest pchana pędem
        for (int w = 0; w < 2; w++) {
            float rozm = w == 0 ? 0.008 : 0.018;
            vec2 g = q / rozm;
            float kol = floor(g.x);
            float ruch = h2(vec2(kol, float(w) * 7.0));
            // w dół na postoju (co 3. kolumna), w górę w locie; zawinięcie co 4096 komórek, żeby nie tracić dokładności
            g.y -= mod(6.0 * (0.4 + ruch) * droga_pod - 0.35 * step(0.7, ruch) * droga_spad, 4096.0);
            vec2 c = floor(g), f = fract(g) - 0.5;
            vec2 o = (vec2(h2(c), h2(c + 7.0)) - 0.5) * 0.5;
            float r = (0.13 + 0.22 * h2(c + 3.0)) * (w == 0 ? 1.0 : 0.85);
            vec2 d = f - o;
            d.y *= mix(1.0, 0.45, pod * step(0.5, ruch));                  // w pędzie powietrza wydłużone smugi
            float jest = step(h2(c + 11.0 + float(w) * 3.0), mokro * (w == 0 ? 0.9 : 0.55) * zwyc);
            float k = (1.0 - smoothstep(r * 0.75, r, length(d))) * jest;
            woda = max(woda, k);
            nz += d / max(r, 0.01) * k * 1.1;                                   // soczewka: normalna rozchylona od środka kropli
        }
        // zalana szyba (bryzg na garbie oporu, ulewa): woda płynie strugami, przez które świat jest zamglony i pofalowany
        float zalew = smoothstep(0.5, 1.0, mokro) * zwyc;
        if (zalew > 0.0) {
            float dr = 0.55 * droga_pod - 0.10 * droga_spad;
            float st = 0.6 * sz3(vec3(q.x * 34.0, (q.y - dr) * 7.0, 3.0)) + 0.4 * sz3(vec3(q.x * 85.0, (q.y - 1.7 * dr) * 15.0, 9.0));
            film = zalew * (0.25 + 0.75 * smoothstep(0.40, 0.72, st));
            nz += vec2(st - 0.5, 0.15) * film * 1.2;
        }
        woda += mokro * 0.05 * zwyc;                                           // cienka warstwa wody
    }
    float fr = pow(1.0 - clamp(abs(dot(NORMAL, VIEW)), 0.0, 1.0), 5.0);
    float smuga = smoothstep(0.45, 0.85, sz3(lp * vec3(6.0, 14.0, 6.0)) * 0.7 + sz3(lp * 40.0) * 0.3);
    float lod = szron * (0.5 + 0.5 * sz3(lp * 90.0)) * smoothstep(0.0, 0.6, szron * 1.4 - 0.2 + 0.4 * sz3(lp * 7.0));
    // sól z rozbryzgów przy starcie (drobne plamki, gęściej u dołu przednich szyb) i rysy: na przednich szybach łuki
    // po piórach wycieraczek, na reszcie krótkie proste rysy po czyszczeniu; widać je głównie pod słońce (blask niżej)
    vec2 gs = floor(q * 260.0);
    float sol = step(przod ? 0.955 - 0.05 * (1.0 - smoothstep(0.0, 0.30, qp.y)) : 0.985, h2(gs)) * (0.4 + 0.6 * h2(gs + 5.0));
    float rysa = 0.0;
    if (przod) {
        for (int k = 0; k < 2; k++) {
            vec2 d = qp - vec2(k == 0 ? -0.52 : 0.52, 0.03);
            float r = length(d) * 150.0;
            float c = floor(r);
            float fi = atan(d.x, d.y);
            float jest = step(0.80, h2(vec2(c, float(k)))) * step(abs(fi - (h2(vec2(c, 9.0)) - 0.5) * 1.2), 0.25 + 0.5 * h2(vec2(c, 3.0)));
            rysa = max(rysa, jest * (1.0 - smoothstep(0.0, 0.10, abs(fract(r) - 0.5))) * step(length(d), 0.50));
        }
    } else {
        vec2 c = floor(q * 30.0);
        float a = h2(c) * 6.2832;
        vec2 f = fract(q * 30.0) - 0.5;
        float l = abs(dot(f, vec2(-sin(a), cos(a))));
        rysa = step(0.88, h2(c + 2.0)) * (1.0 - smoothstep(0.0, 0.025, l)) * step(abs(dot(f, vec2(cos(a), sin(a)))), 0.35);
    }
    if (dot(nz, nz) > 0.0) {
        vec3 t = normalize(cross(ln, an.y > 0.9 ? vec3(1.0, 0.0, 0.0) : vec3(0.0, 1.0, 0.0)));
        vec3 bt = cross(ln, t);
        vec3 nm = normalize(ln + (t * nz.x + bt * nz.y) * 0.9);
        NORMAL = normalize((VIEW_MATRIX * MODEL_MATRIX * vec4(nm, 0.0)).xyz) * (FRONT_FACING ? 1.0 : -1.0);
    }
    // czyste szkło NIE ma koloru (dawniej szare albedo × krycie dawało mleczną taflę w nocy i przy lampach):
    // krycie = odbicie Fresnela (z zewnątrz) + brud, szron, woda; rozpraszają światło tylko brud i szron
    float brud = clamp(0.035 * smuga + 0.10 * sol + 0.10 * rysa, 0.0, 0.3);
    float baza = wewnatrz > 0.5 ? 0.015 + 0.10 * fr : 0.04 + 0.50 * fr;   // od środka odbicie wnętrza jest słabe i ciemne
    float A = clamp(baza + brud + woda * 0.06 + film * mix(0.16, 0.42, dzien) + lod * 0.8 + wyc * 0.9, 0.0, 0.95);
    vec3 dif = vec3(0.55, 0.53, 0.48) * brud + vec3(0.9, 0.93, 0.96) * lod * 0.8 + vec3(0.62, 0.70, 0.74) * film * mix(0.008, 0.42, dzien);
    ALBEDO = mix(min(dif / max(A, 0.001), vec3(1.0)), vec3(0.03), wyc);
    // blask pod słońce: kurz, sól i rysy rozpraszają światło do przodu (patrząc w stronę słońca szyba „zapala się”)
    vec3 ks = normalize((VIEW_MATRIX * vec4(slonce_kier, 0.0)).xyz);
    float blask = pow(max(dot(-VIEW, ks), 0.0), 6.0);
    vec3 em = slonce_kol * (brud * 1.6 + rysa * 0.25) * blask;
    if (wewnatrz > 0.5) em += amb_kabiny * (0.03 + 0.30 * fr) + lampy * (0.01 + 0.08 * fr);   // ciemne odbicie wnętrza i lamp
    EMISSION = em / max(A, 0.001);
    // nie schodzić z szorstkością niżej: soczewki kropel odbijające słońce przy ~0 dają piki ponad zakres HDR (rozlewają się w poświacie)
    ROUGHNESS = max(mix(0.03 + 0.25 * smuga, 0.75, lod) * (1.0 - 0.4 * clamp(woda, 0.0, 1.0)), 0.06);
    METALLIC = 0.0;
    // od środka nieba w szybie nie widać (odbija się ciemne wnętrze) — zostają tylko odblaski kropel
    SPECULAR = wewnatrz > 0.5 ? 0.5 * clamp(woda * 3.0, 0.0, 1.0) : 0.6;
    ALPHA = A;
}";
    static ShaderMaterial? szyba;
    static double szybaCzas, drogaPod, drogaSpad;

    /// <summary>Wspólny materiał oszklenia (krople, szron, odbicia) — też dla szkła włazów (KokpitWlazy.cs).</summary>
    public static ShaderMaterial MatSzyby => szyba ??= new ShaderMaterial { Shader = new Shader { Code = ShaderSzyby } };
    /// <summary>Materiał poszycia kadłuba z mapami — skrzydła włazów dziobu mają tę samą farbę i nity.</summary>
    public static ShaderMaterial? MatKadluba { get; private set; }

    public static void ZrobSzybe(MeshInstance3D mi)
    {
        var m = MatSzyby;
        mi.MaterialOverride = m;
        mi.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
    }

    /// <summary>Co klatkę: woda i szron na szybach (z telemetrii), wycieraczki (bity L/P), prędkość przyrządowa [kt].</summary>
    public static void UstawSzyby(float mokro, float szron, int wyc, float iasKt, double czas)
    {
        if (szyba == null) return;
        szyba.SetShaderParameter("mokro", mokro);
        szyba.SetShaderParameter("szron", szron);
        szyba.SetShaderParameter("wl", (wyc & 1) != 0 ? 1f : 0f);
        szyba.SetShaderParameter("wp", (wyc & 2) != 0 ? 1f : 0f);
        szyba.SetShaderParameter("czas", (float)(czas % 3600.0));
        float pod = Mathf.Clamp((iasKt - 25f) / 60f, 0f, 1f);
        double dt = Math.Clamp(czas - szybaCzas, 0, 0.25); szybaCzas = czas;
        drogaPod = (drogaPod + pod * dt) % 4000; drogaSpad = (drogaSpad + (1 - pod) * dt) % 4000;
        szyba.SetShaderParameter("pod", pod);
        szyba.SetShaderParameter("dzien", Mathf.Clamp(Swiat.DzienTeraz, 0f, 1f));
        szyba.SetShaderParameter("droga_pod", (float)drogaPod);
        szyba.SetShaderParameter("droga_spad", (float)drogaSpad);
        szyba.SetShaderParameter("pioro_shader", wycieraczki.Count > 0 ? 0f : 1f);
        RuszWycieraczki(wyc, czas);
    }

    // ---------------- wycieraczki z modelu (od RC5A: PIV_WYCIER_L/P) ----------------
    // Oś i zakres z extras węzła w modelu GPT (oś w układzie modelu, zakres 0–112°, 0 = pióro zaparkowane). Pióro wahadłowo
    // przechodzi cały zakres w tym samym rytmie co zbieranie wody w shaderze szyb (sin(3,2·t), prawa z przesunięciem 0,4 rad);
    // po wyłączeniu wraca do parkowania. Obszar zbierania wody w shaderze ma własny środek obrotu (dół szyby) — przybliżenie.
    static readonly List<(Node3D wezel, Basis spoczynek, Vector3 os, float zakres, int bit, float faza)> wycieraczki = new();
    static readonly float[] katWyc = new float[2];

    void ZnajdzWycieraczki()
    {
        wycieraczki.Clear();
        string[] nazwy = { "PIV_WYCIER_L", "PIV_WYCIER_P" };
        // wartości z RC5A (extras.axis), gdyby import nie przeniósł extras do metadanych
        Vector3[] osie = { new(-0.37656f, 0.42998f, -0.82056f), new(-0.37656f, -0.42998f, 0.82056f) };
        for (int i = 0; i < 2; i++)
        {
            if (model.FindChild(nazwy[i]) is not Node3D w) continue;
            var os = osie[i]; float zakres = 112f;
            if (w.HasMeta("extras") && w.GetMeta("extras").AsGodotDictionary() is { } ex)
            {
                if (ex.ContainsKey("axis") && ex["axis"].AsFloat32Array() is { Length: 3 } a) os = new Vector3(a[0], a[1], a[2]);
                if (ex.ContainsKey("range_deg") && ex["range_deg"].AsFloat32Array() is { Length: 2 } r) zakres = r[1] - r[0];
            }
            wycieraczki.Add((w, w.Basis, os.Normalized(), Mathf.DegToRad(zakres), 1 << i, i == 0 ? 0f : 0.4f));
        }
    }

    static void RuszWycieraczki(int wyc, double czas)
    {
        for (int i = 0; i < wycieraczki.Count; i++)
        {
            var (w, sp, os, zakres, bit, faza) = wycieraczki[i];
            if (!GodotObject.IsInstanceValid(w)) continue;
            float cel = (wyc & bit) != 0 ? zakres * 0.5f * (1f + Mathf.Sin((float)(czas % 3600.0) * 3.2f + faza)) : 0f;
            // bez skoków: po włączeniu dogania wahadło, po wyłączeniu wraca do parkowania (~1,8 rad/s przy 60 kl./s)
            katWyc[i] = Mathf.MoveToward(katWyc[i], cel, (wyc & bit) != 0 ? 0.09f : 0.03f);
            w.Basis = new Basis(os, katWyc[i]) * sp;
        }
    }

    /// <summary>Co klatkę (SwiatloKabiny): kolory przedziałów dla wewnętrznej strony poszycia i stan szyb od środka.</summary>
    public void UstawWnetrze(Vector3[] kolory, float[] granice, bool wewnatrz, Vector3 lampy, Vector3 sloncaKier, Vector3 sloncaKol)
    {
        foreach (var sm in materialy.Values)
        {
            sm.SetShaderParameter("amb_kol", kolory);
            if (!granicePodane) sm.SetShaderParameter("amb_z", granice);
            sm.SetShaderParameter("amb_jest", 1f);
        }
        granicePodane = true;
        if (szyba == null) return;
        szyba.SetShaderParameter("wewnatrz", wewnatrz ? 1f : 0f);
        szyba.SetShaderParameter("amb_kabiny", kolory[0]);
        szyba.SetShaderParameter("lampy", lampy);
        szyba.SetShaderParameter("slonce_kier", sloncaKier);
        szyba.SetShaderParameter("slonce_kol", sloncaKol);
    }
    bool granicePodane;

    /// <summary>Siatka WNETRZE z modelu (ściany przedziałów) — warstwa sond odbić.</summary>
    public Node? WnetrzeModelu => model.FindChild("WNETRZE", true, false);

    /// <summary>Stery pilotów są w modelu kokpitu (KOKPIT_1_0.glb, od 2026-12-23), nie w modelu samolotu; układ współrzędnych jest wspólny.</summary>
    public void PodepnijStery(Node kokpit)
    {
        string[] fot = { "pilot", "copilot" };
        Node3D? W(string n) => kokpit.FindChild(n, true, false) as Node3D;
        for (int i = 0; i < 2; i++)
        {
            kolumna[i] = W("PIV_KOLUMNA_" + fot[i]); wolant[i] = W("PIV_WOLANT_" + fot[i]);
            pedalL[i] = W($"PIV_PEDAL_{fot[i]}_L"); pedalP[i] = W($"PIV_PEDAL_{fot[i]}_P");
            if (kolumna[i] != null) kolumna0[i] = kolumna[i]!.Transform;
            if (wolant[i] != null) wolant0[i] = wolant[i]!.Transform;
            if (kolumna[i] == null || wolant[i] == null || pedalL[i] == null || pedalP[i] == null) GD.PrintErr("Kokpit: brak sterów " + fot[i]);
        }
    }

    /// <summary>Kolumny i wolanty (sprzężone): drążek −1..1 (+ do siebie), lotki −1..1 (+ w prawo).</summary>
    public void UstawWolanty(float drazek, float lotki)
    {
        float kat = drazek * 0.16f;               // ok. ±9° wychylenia kolumny przy podłodze; +X: góra do tyłu, czyli do pilota (przód samolotu = −Z)
        var rk = new Basis(Vector3.Right, kat);
        for (int i = 0; i < 2; i++)
        {
            if (kolumna[i] is { } k) k.Transform = new Transform3D(kolumna0[i].Basis * rk, kolumna0[i].Origin);
            if (wolant[i] is { } w)
            {
                var piv = kolumna0[i].Origin;
                var o = piv + rk * (wolant0[i].Origin - piv);
                // oś do przodu: dodatni kąt = zgodnie z zegarem dla pilota (w prawo)
                w.Transform = new Transform3D(rk * new Basis(osWolantu[i], lotki * 1.4f) * wolant0[i].Basis, o);
            }
        }
    }

    /// <summary>Pedały obu pilotów (sprzężone): −1..1, + = prawy wciśnięty (do przodu), lewy wraca do pilota.
    /// W modelu stoją oparte o grodź, więc to położenie jest pełnym wciśnięciem, a neutrum jest cofnięte (kąt zgadnięty, ok. ±5 cm).</summary>
    public void UstawPedaly(float noga)
    {
        const float skok = 0.2f;
        for (int i = 0; i < 2; i++)
        {
            if (pedalL[i] is { } l) l.Basis = new Basis(Vector3.Right, skok * (1 + noga));
            if (pedalP[i] is { } p) p.Basis = new Basis(Vector3.Right, skok * (1 - noga));
        }
    }

    static ShaderMaterial Tarcza(float r)
    {
        var m = new ShaderMaterial { Shader = new Shader { Code = ShaderTarczy } };
        m.SetShaderParameter("promien", r);
        return m;
    }

    /// <summary>Tarcza rozmycia: kwadrat o boku 2R wzdłuż osi śmigła (Z modelu), kształt koła robi shader; R z obrysu siatki śmigła.</summary>
    void DodajTarcze(Node3D? piwot, ref MeshInstance3D? tarcza)
    {
        if (piwot is not MeshInstance3D mi || mi.Mesh == null) return;
        var ab = mi.Mesh.GetAabb();
        float r = Mathf.Max(ab.Size.X, ab.Size.Y) / 2f;
        tarcza = new MeshInstance3D
        {
            Name = "TARCZA_SMIGLA", Mesh = new QuadMesh { Size = new Vector2(2 * r, 2 * r) }, MaterialOverride = Tarcza(r),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Position = new Vector3(0, 0, ab.GetCenter().Z), Visible = false,
        };
        piwot.AddChild(tarcza);
    }

    /// <summary>Łopaty: pełne do ~25 rad/s (4 obr/s), całkiem przezroczyste od ~95 rad/s (15 obr/s, ok. 900 obr/min śmigła); tarcza odwrotnie.</summary>
    static void RozmyjSmiglo(Node3D? piwot, MeshInstance3D? tarcza, double omega)
    {
        float t = Mathf.Clamp((float)((Math.Abs(omega) - 25) / 70), 0, 1);
        t = t * t * (3 - 2 * t);
        if (piwot is GeometryInstance3D g) g.Transparency = t * 0.97f;   // piasta i kołpak są w tej samej siatce, więc nie znikają całkiem
        if (tarcza == null) return;
        tarcza.Visible = t > 0.01f;
        (tarcza.MaterialOverride as ShaderMaterial)?.SetShaderParameter("krycie", t);
    }

    public void UkryjWolanty() { foreach (var w in wolant) if (w != null) w.Visible = false; foreach (var k in kolumna) if (k != null) k.Visible = false; }

    public static Vector3 Wek(W3 v) => new((float)v.X, (float)v.Y, (float)v.Z);
    public static Quaternion Kwat(Kw q) => new((float)q.X, (float)q.Y, (float)q.Z, (float)q.W);

    /// <summary>Ustawia ruchome części i ugięcie z bieżącego stanu (host: z symulacji, klient: z migawki).</summary>
    public void Pokaz(StanWizualny s, double dt)
    {
        katSmigla0 = (katSmigla0 + s.OmegaSmigla0 * dt) % (2 * Math.PI);
        katSmigla1 = (katSmigla1 + s.OmegaSmigla1 * dt) % (2 * Math.PI);
        // oba śmigła obracają się w prawo patrząc od tyłu (wektor obrotu do przodu, czyli wokół −Z)
        if (smigloL != null) smigloL.Basis = new Basis(Vector3.Back, (float)-katSmigla0);
        if (smigloR != null) smigloR.Basis = new Basis(Vector3.Back, (float)-katSmigla1);
        RozmyjSmiglo(smigloL, tarczaL, s.OmegaSmigla0); RozmyjSmiglo(smigloR, tarczaR, s.OmegaSmigla1);
        // ster do siebie: krawędź spływu w górę; prawy pedał: w prawo; lotki > 0: prawa w górę, lewa w dół; klapy w dół, pełne 40°
        float wys = (float)-s.SterWys, kier = (float)s.SterKier, lot = (float)s.Lotki, klap = (float)(s.Klapy * 40 * Math.PI / 180);
        if (wysL != null) wysL.Basis = new Basis(osWysL, wys);
        if (wysR != null) wysR.Basis = new Basis(osWysR, wys);
        if (kierL != null) kierL.Basis = new Basis(osKierL, kier);
        if (kierR != null) kierR.Basis = new Basis(osKierR, kier);
        if (lotkaL != null) lotkaL.Basis = new Basis(osLotL, lot);
        if (lotkaR != null) lotkaR.Basis = new Basis(osLotR, -lot);
        if (klapaL != null) klapaL.Basis = new Basis(osKlapL, klap);
        if (klapaR != null) klapaR.Basis = new Basis(osKlapR, klap);
        // linia ugięcia: do shadera (wszystkie części) i do kości szkieletu
        if (s.Profil != null && s.Profil.Length >= 2 * Samolot.Wezly)
            for (int j = 0; j < Samolot.Wezly; j++) { prL[j] = (float)s.Profil[j]; prR[j] = (float)s.Profil[Samolot.Wezly + j]; }
        foreach (var sm in materialy.Values) { sm.SetShaderParameter("profil_l", prL); sm.SetShaderParameter("profil_r", prR); }
        UstawKosci();
        // zaślepka idzie za ugięciem kikuta przy stacji złomu
        const float xz = 9.6f;
        if (zaslepkaL != null) { zaslepkaL.Visible = s.UrwaneL; zaslepkaL.Position = new Vector3(0, W(prL, xz), 0); }
        if (zaslepkaR != null) { zaslepkaR.Visible = s.UrwaneR; zaslepkaR.Position = new Vector3(0, W(prR, xz), 0); }
        // osprzęt za złomem odlatuje razem z kawałkiem
        if (zewnL != null) zewnL.Visible = !s.UrwaneL;
        if (zewnR != null) zewnR.Visible = !s.UrwaneR;
        if (skora != null)
        {
            skora.SetInstanceShaderParameter("urwane_l", s.UrwaneL ? 1f : 0f);
            skora.SetInstanceShaderParameter("urwane_r", s.UrwaneR ? 1f : 0f);
            skora.SetInstanceShaderParameter("pogiecie_l", (float)s.PogiecieL);
            skora.SetInstanceShaderParameter("pogiecie_r", (float)s.PogiecieR);
        }
        foreach (var (g, _) in czesci)
        {
            g.SetInstanceShaderParameter("urwane_l", s.UrwaneL ? 1f : 0f);
            g.SetInstanceShaderParameter("urwane_r", s.UrwaneR ? 1f : 0f);
            g.SetInstanceShaderParameter("pogiecie_l", (float)s.PogiecieL);
            g.SetInstanceShaderParameter("pogiecie_r", (float)s.PogiecieR);
            g.SetInstanceShaderParameter("plywak_l", s.PlywakL ? 1f : 0f);
            g.SetInstanceShaderParameter("plywak_r", s.PlywakR ? 1f : 0f);
        }
    }

    /// <summary>
    /// Oderwany kawałek: kopie wszystkich części (te same siatki), shader pokazuje tylko to, co za złomem (rodzaj 0)
    /// albo pływak z zastrzałami (rodzaj 1). Zwraca węzeł w układzie modelu.
    /// </summary>
    public Node3D? ZrobKawalek(int strona, int rodzaj, StanWizualny stan)
    {
        if (czesci.Count == 0) return null;
        var n = new Node3D();
        var odwr = model.GlobalTransform.AffineInverse();
        // z gotowymi częściami modelu kawałek to tylko: poszycie FRG_, osprzęt ZEWN_ i ruchome powierzchnie;
        // bez nich (starsze modele) kopia całej statyki z maską
        var frg = strona == 0 ? frgL : frgR;
        var zewn = strona == 0 ? zewnL : zewnR;
        var zrodla = new List<MeshInstance3D>();
        if (rodzaj == 0 && frg != null && zewn != null)
        {
            zrodla.Add(frg); zrodla.Add(zewn);
            foreach (var nn in new[] { strona == 0 ? lotkaL : lotkaR, strona == 0 ? klapaL : klapaR })
                if (nn != null) zrodla.AddRange(Siatki(nn));
        }
        else if (rodzaj == 1 && zewn != null) zrodla.Add(zewn);
        else foreach (var (c, _) in czesci) zrodla.Add(c);
        foreach (var src in zrodla)
        {
            var mi = new MeshInstance3D { Mesh = src.Mesh, Transform = odwr * src.GlobalTransform };
            for (int s = 0; s < src.Mesh.GetSurfaceCount(); s++) mi.SetSurfaceOverrideMaterial(s, src.GetSurfaceOverrideMaterial(s));
            mi.SetInstanceShaderParameter("poczatek", mi.Transform.Origin);
            mi.SetInstanceShaderParameter("tryb", 1f + strona + 2 * rodzaj);
            mi.SetInstanceShaderParameter("plywak_l", stan.PlywakL ? 1f : 0f);
            mi.SetInstanceShaderParameter("plywak_r", stan.PlywakR ? 1f : 0f);
            n.AddChild(mi);
        }
        // zaślepka po stronie kawałka: przesunięta na zewnątrz, pod najgłębsze zęby złomu
        var zs = strona == 0 ? zaslepkaL : zaslepkaR;
        if (rodzaj == 0 && zs != null)
            n.AddChild(new MeshInstance3D { Mesh = zs.Mesh, MaterialOverride = matZlomu, Position = new Vector3(strona == 0 ? -0.5f : 0.5f, 0, 0) });
        return n;
    }

    public Vector3 PrzesuniecieModelu => model.Position;
    public Transform3D TransformModelu => model.GlobalTransform;

    // ---------------- wieżyczki i km burtowe (od M05.28) ----------------
    // węzły WIEZ_<grupa>_AZ / _EL (+ szkło SZYBY_…) z początkiem w osi obrotu; grupa ogonowa ma km skierowane do tyłu
    sealed class Bron { public Node3D? Az, AzS, El, ElS; public Vector3 PAz, PEl; public bool Tyl; }
    readonly Dictionary<string, Bron> bron = new();
    readonly Dictionary<bool, (Node3D? N, Node3D? S, Vector3 P0)> wlazy = new();

    public bool MaBron(string g) => bron.ContainsKey(g);

    void ZbudujBron()
    {
        foreach (var g in new[] { "BOW", "DORSAL", "TAIL", "WAIST_L", "WAIST_P" })
        {
            var b = new Bron
            {
                Az = model.FindChild($"WIEZ_{g}_AZ") as Node3D, AzS = model.FindChild($"SZYBY_WIEZ_{g}_AZ") as Node3D,
                El = model.FindChild($"WIEZ_{g}_EL") as Node3D, ElS = model.FindChild($"SZYBY_WIEZ_{g}_EL") as Node3D,
                Tyl = g == "TAIL",
            };
            if (b.El == null) continue;
            b.PEl = b.El.Position;
            b.PAz = b.Az?.Position ?? b.PEl;
            bron[g] = b;
            DolozKm(b.El, b.Tyl);
            if (g == "DORSAL" && b.Az != null) b.Az.AddChild(SiedziskoGrzbietowe(b.PAz));
        }
        foreach (var lewy in new[] { true, false })
        {
            var n = model.FindChild(lewy ? "WLAZ_H03_L" : "WLAZ_H03_P") as Node3D;
            if (n != null && KmM2() != null)   // rama okienka jedzie z włazem (w modelu stała w kadłubie i wisiała w otwartym włazie)
                n.AddChild(new MeshInstance3D
                {
                    Name = "RAMA_OKIENKA", Position = new Vector3(0, 0.031f, 0.0245f), RotationDegrees = new Vector3(0, 0, 90), Scale = new Vector3(1, 0.9f, 1),
                    Mesh = new TorusMesh { InnerRadius = 0.100f, OuterRadius = 0.122f, Rings = 32, RingSegments = 8 },
                    MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.36f, 0.41f, 0.44f), Roughness = 0.6f },
                });
            if (n != null) wlazy[lewy] = (n, model.FindChild(lewy ? "SZYBY_WLAZ_H03_L" : "SZYBY_WLAZ_H03_P") as Node3D, n.Position);
        }
    }

    /// <summary>Oczy strzelca grzbietowego tyle za osią obrotu wieżyczki (SEAT_turret_dorsal w modelu, m).</summary>
    public const float OkoZaOsiaGrzbietowej = 0.05f;

    /// <summary>Siedzisko i podnóżek wieżyczki grzbietowej, podwieszone rurami do jej pierścienia i obracane z nią. W modelu
    /// siedzisko stało w miejscu, a podnóżek wisiał w powietrzu (ukryte w samolot.gdshader, dziob_stary). Wymiary dobrane do
    /// postaci siedzącej (uda 3,89, podeszwy 3,49 m), nie z rysunku.</summary>
    static Node3D SiedziskoGrzbietowe(Vector3 os)
    {
        var n = new Node3D { Name = "SIEDZISKO_GRZBIET" };
        var zielony = new StandardMaterial3D { AlbedoColor = new Color(0.36f, 0.40f, 0.26f), Roughness = 0.7f };
        var rura = new StandardMaterial3D { AlbedoColor = new Color(0.55f, 0.56f, 0.55f), Metallic = 0.6f, Roughness = 0.45f };
        var khaki = new StandardMaterial3D { AlbedoColor = new Color(0.40f, 0.36f, 0.24f), Roughness = 0.95f };
        void Klocek(Vector3 w, Vector3 p, Material m) => n.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = w, Material = m }, Position = p - os });
        void Rura(Vector3 a, Vector3 b)
        {
            var d = b - a;
            n.AddChild(new MeshInstance3D
            {
                Mesh = new CylinderMesh { TopRadius = 0.013f, BottomRadius = 0.013f, Height = d.Length(), RadialSegments = 10, Rings = 1, Material = rura },
                Transform = new Transform3D(new Basis(new Quaternion(Vector3.Up, d.Normalized())), (a + b) / 2 - os),
            });
        }
        float s = os.Z;
        Klocek(new(0.38f, 0.02f, 0.36f), new(0, 3.835f, s + 0.07f), zielony);     // miska
        Klocek(new(0.34f, 0.045f, 0.32f), new(0, 3.867f, s + 0.07f), khaki);       // poduszka
        Klocek(new(0.34f, 0.30f, 0.02f), new(0, 4.02f, s + 0.26f), zielony);      // oparcie
        Klocek(new(0.52f, 0.02f, 0.24f), new(0, 3.475f, s - 0.46f), zielony);     // podnóżek
        foreach (int zn in new[] { -1, 1 })
        {
            Rura(new(0.19f * zn, 3.835f, s + 0.24f), new(0.24f * zn, 4.00f, s + 0.43f));   // miska → pierścień (r 0,50) z tyłu
            Rura(new(0.19f * zn, 3.835f, s - 0.09f), new(0.49f * zn, 4.00f, s - 0.09f));   // miska → pierścień z boku
            Rura(new(0.24f * zn, 3.475f, s - 0.44f), new(0.24f * zn, 4.00f, s - 0.44f));   // podnóżek → pierścień z przodu
            Rura(new(0.24f * zn, 3.485f, s - 0.36f), new(0.19f * zn, 3.835f, s - 0.09f));  // zastrzał podnóżka do miski
        }
        return n;
    }

    // model km AN-M2 (tools/models/km_m2.py): węzły w osi elewacji, −z = lufa
    static PackedScene? kmM2;
    static PackedScene? KmM2() => kmM2 ??= ResourceLoader.Exists("res://assets/stanowiska/KM_M2.glb") ? GD.Load<PackedScene>("res://assets/stanowiska/KM_M2.glb") : null;

    static string WezelKm(string wezel) => wezel switch
    {
        "WIEZ_DORSAL_EL" or "WIEZ_TAIL_EL" => "KM_WIEZA",
        "WIEZ_WAIST_L_EL" or "WIEZ_WAIST_P_EL" => "KM_BURTA",
        _ => "",
    };

    static void DolozKm(Node3D el, bool tyl)
    {
        string w = WezelKm(el.Name.ToString());
        if (w == "" || KmM2() is not { } sc) return;
        var n = sc.Instantiate<Node3D>();
        foreach (var c in n.GetChildren()) if (c.Name != w) { n.RemoveChild(c); c.Free(); }
        if (tyl) n.RotateY(Mathf.Pi);   // ogon: km do tyłu
        el.AddChild(n);
    }

    /// <summary>Obrót wieżyczki / km: azymut wokół pionu, elewacja w górę (rad), względem położenia w modelu.</summary>
    public void UstawBron(string g, float az, float el, float cofniecie = 0)
    {
        if (!bron.TryGetValue(g, out var b)) return;
        var ra = new Basis(Vector3.Up, az);
        var re = ra * new Basis(Vector3.Right, b.Tyl ? -el : el);
        if (b.Az != null) b.Az.Transform = new Transform3D(ra, b.PAz);
        if (b.AzS != null) b.AzS.Transform = new Transform3D(ra, b.PAz);
        var pe = b.PAz + ra * (b.PEl - b.PAz) + re * new Vector3(0, 0, cofniecie);   // odrzut: wzdłuż lufy do tyłu (+Z lokalnie)
        b.El!.Transform = new Transform3D(re, pe);
        if (b.ElS != null) b.ElS.Transform = new Transform3D(re, pe);
    }

    /// <summary>Właz burtowy H03: 0 = zamknięty, 1 = odsunięty do tyłu po wewnętrznej stronie burty.</summary>
    public void UstawWlaz(bool lewy, float t)
    {
        if (!wlazy.TryGetValue(lewy, out var w)) return;
        var p = w.P0 + new Vector3((lewy ? 1 : -1) * 0.07f * Mathf.Min(1, t * 4), 0, 0.70f * t);
        if (w.N != null) w.N.Position = p;
        if (w.S != null) w.S.Position = p;
    }
}

/// <summary>To, co potrzebne do narysowania samolotu (wspólne dla hosta i klientów; to samo idzie w migawce sieciowej).</summary>
public struct StanWizualny
{
    public double SterWys, Lotki, SterKier, Klapy, OmegaSmigla0, OmegaSmigla1, UgiecieL, UgiecieR, PogiecieL, PogiecieR;
    public bool UrwaneL, UrwaneR, PlywakL, PlywakR;
    public double[]? Profil;   // linia ugięcia: 13 węzłów lewe, potem 13 prawe (m)

    public static StanWizualny Z(Samolot s) => new()
    {
        SterWys = s.SterWys, Lotki = s.Lotki, SterKier = s.SterKier, Klapy = s.KlapyKat,
        OmegaSmigla0 = s.Silniki[0].OmegaSmigla, OmegaSmigla1 = s.Silniki[1].OmegaSmigla,
        UgiecieL = s.Ugiecie[0] + s.Pogiecie[0], UgiecieR = s.Ugiecie[1] + s.Pogiecie[1],
        UrwaneL = s.Urwane[0], UrwaneR = s.Urwane[1],
        PogiecieL = s.Pogiecie[0], PogiecieR = s.Pogiecie[1],
        PlywakL = s.PlywakUrwany[0], PlywakR = s.PlywakUrwany[1],
        Profil = ProfilZ(s),
    };

    static double[] ProfilZ(Samolot s)
    {
        var p = new double[2 * Samolot.Wezly];
        Array.Copy(s.Profil[0], 0, p, 0, Samolot.Wezly);
        Array.Copy(s.Profil[1], 0, p, Samolot.Wezly, Samolot.Wezly);
        return p;
    }
}
