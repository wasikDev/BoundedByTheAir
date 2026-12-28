// Wygląd samolotu: wczytuje model przygotowany narzędziem tools/models/przygotuj_do_gry.py
// (PBM3D_gra.glb: STATYKA, SZYBY, ZEWN_L/R, PIV_* ruchome części, opcjonalnie szkielet skrzydła RIG_WING
// z 2×12 kośćmi B_WING_*, części FRG_WING_* i zaślepki BRK_WING_*).
// Podmiana modelu = nowy GLB i JSON w assets/samolot/, kod się nie zmienia.
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class SamolotWizual : Node3D
{
    public const string SciezkaModelu = "res://assets/samolot/PBM3D_gra.glb";
    Node3D model = null!;
    MeshInstance3D? zaslepkaL, zaslepkaR;   // BRK_WING_L/R: zamknięcie przekroju po urwaniu (od M05.17)
    static StandardMaterial3D? matZlomu;
    bool modeleZlomu;   // jest PBM3D_BRK.glb: miejsca urwania z modelu zamiast z kodu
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
        WiezyczkaDziobowa.Podmien(model);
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
        matPlatkow.SetShaderParameter("oslona", 1f);   // płatki na zerwanym panelu osłony znikają razem z nim
        materialy[new StandardMaterial3D()] = matPlatkow;   // w tym słowniku dostaje ugięcie skrzydła jak reszta płatowca
        var xw = new float[Samolot.Wezly];
        for (int j = 0; j < xw.Length && j < xWezla.Length; j++) xw[j] = (float)xWezla[j];
        foreach (var sm in materialy.Values) sm.SetShaderParameter("x_wezla", xw);
        ZbudujBron();
        foreach (var (m, sm) in materialy) if (m.ResourceName == "MAT_Hull" && sm.GetShaderParameter("ma_kolor").AsSingle() > 0.5f) MatKadluba = sm;
        ZbudujKomory();
        modeleZlomu = WezelBrk(Samolot.CzescSkrzydlo, 0, true) != null;
        foreach (var sm in materialy.Values) sm.SetShaderParameter("modele_zlomu", modeleZlomu);
        GD.Print($"Model: części {czesci.Count}, wieżyczki i km: {string.Join(",", bron.Keys)}, szkielet skrzydła: {(szkielet != null ? "tak" : "nie")}, skóra: {skora?.Name}, FRG: {(frgL != null && frgR != null ? "tak" : "nie")}, ZEWN: {(zewnL != null ? "tak" : "nie")}");
    }

    // ---------------- dziury w poszyciu (Gra/Uszkodzenia.cs) ----------------
    /// <summary>Tafle oszklenia płatowca i kabin z przestrzelinami (Szyby.cs); ustawia Gra po zbudowaniu kabin.</summary>
    public Szyby Szyby = null!;

    /// <summary>Pierwsza przeszkoda na odcinku a→b: blacha albo szyba (szklo != null, gdy szyba).</summary>
    public bool PrzebicieLubSzyba(Vector3 a, Vector3 b, bool przezOtwory, out Vector3 p, out Szyby.Traf? szklo)
    {
        bool blacha = Przebicie(a, b, out p);
        szklo = null;
        if (Szyby.Trafienie(a, b, przezOtwory, out var t) && (!blacha || a.DistanceSquaredTo(t.P) < a.DistanceSquaredTo(p))) { szklo = t; p = t.P; return true; }
        return blacha;
    }

    TriangleMesh? siatkaTrafien;
    readonly List<(int Od, int Do)> scianyStale = new();   // zakresy ścian siatkaTrafien, które się nie ruszają względem płatowca
    readonly Vector4[] dziuryShader = new Vector4[Gra.MaxDziur];

    /// <summary>Pierwsze przecięcie odcinka a→b (układ modelu, siatka w spoczynku) z siatką samolotu.</summary>
    public bool Przebicie(Vector3 a, Vector3 b, out Vector3 p) => Przebicie(a, b, out p, out _);

    /// <summary>Jak wyżej; n = prostopadła do blachy zwrócona w stronę a.</summary>
    public bool Przebicie(Vector3 a, Vector3 b, out Vector3 p, out Vector3 n) => Przebicie(a, b, out p, out n, out _);

    /// <summary>Jak wyżej; stala = trafiona blacha nie jest częścią ruchomą (ster, klapa, wieżyczka, właz).</summary>
    public bool Przebicie(Vector3 a, Vector3 b, out Vector3 p, out Vector3 n, out bool stala)
    {
        stala = false; p = default; n = (a - b).Normalized();
        if (siatkaTrafien == null)
        {   // raz, przy pierwszym trafieniu: siatki płatowca i skóra skrzydła w układzie modelu (~kilkaset ms).
            // Bez śmigieł: kręcą się, więc ślady trafienia w łopatę z modelu wisiały w powietrzu przed osłoną
            var sciany = new List<Vector3>();
            foreach (var (mi, t) in czesci)
            {
                string nazwa = mi.Name.ToString();
                if (mi == smigloL || mi == smigloR || smigloL?.IsAncestorOf(mi) == true || smigloR?.IsAncestorOf(mi) == true) continue;
                int od = sciany.Count / 3;
                if (nazwa == "STATYKA")
                {   // bez siatek napisów i drobnych okuć: leżą nad blachą i łapałyby trafienia zamiast niej
                    for (int s = 0; s < mi.Mesh.GetSurfaceCount(); s++)
                    {
                        if (mi.Mesh.SurfaceGetMaterial(s)?.ResourceName is MatNapisy or "DETAL_Lakier" or "DETAL_Okucia" or "DETAL_Porcelana") continue;
                        var tab = mi.Mesh.SurfaceGetArrays(s);
                        var w = tab[(int)Mesh.ArrayType.Vertex].AsVector3Array();
                        foreach (int i in tab[(int)Mesh.ArrayType.Index].AsInt32Array()) sciany.Add(t * w[i]);
                    }
                }
                else foreach (var v in mi.Mesh.GetFaces()) sciany.Add(t * v);
                if (nazwa is "STATYKA" or "WNETRZE" || nazwa.StartsWith("ZEWN_")) scianyStale.Add((od, sciany.Count / 3));
            }
            if (skora?.Mesh != null) { int od = sciany.Count / 3; sciany.AddRange(skora.Mesh.GetFaces()); scianyStale.Add((od, sciany.Count / 3)); }
            siatkaTrafien = new TriangleMesh();
            siatkaTrafien.CreateFromFaces(sciany.ToArray());
        }
        Godot.Collections.Dictionary? r = null;
        var krok = (b - a).Normalized() * 0.03f;
        for (int proba = 0; ; proba++)
        {   // siatka jest całego samolotu: przez urwane części pocisk leci dalej
            r = siatkaTrafien.IntersectSegment(a, b);
            if (r == null || r.Count == 0 || !r.ContainsKey("position")) return false;
            p = r["position"].AsVector3();
            if (!Brak(p)) break;
            a = p + krok;
            if (proba > 30 || (b - a).Dot(krok) <= 0) return false;
        }
        if (r.ContainsKey("normal") && r["normal"].AsVector3() is var nn && nn.LengthSquared() > 0.5f) n = nn.Dot(n) < 0 ? -nn : nn;
        if (r.ContainsKey("face_index") && r["face_index"].AsInt32() is var sc)
            foreach (var (od, doS) in scianyStale) stala |= sc >= od && sc < doS;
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

    readonly Vector4[] oslonyShader = new Vector4[2];
    /// <summary>Tyle wyrw 20 i 25 mm w osłonie silnika zrywa z niej panel (zgadnięte).</summary>
    const int WyrwNaPanel = 2;

    /// <summary>Osmolenie osłony i gondoli po pożarze silnika (0 = lewa, 1 = prawa), 0..1.</summary>
    public void UstawOsmolenie(int i, float o)
    {
        o = Mathf.Snapped(o, 0.01f);
        if (oslonyShader[i].X == o) return;
        oslonyShader[i].X = o;
        foreach (var sm in materialy.Values) sm.SetShaderParameter("oslony", oslonyShader);
    }

    /// <summary>Panel zerwany ostrzałem: liczony z listy dziur, więc host i klienci widzą to samo bez dodatkowych danych w sieci.</summary>
    void PaneleOslon(IReadOnlyList<Vector4> d, IReadOnlyList<Vector4> kier)
    {
        for (int i = 0; i < 2; i++)
        {
            var srodek = Vector2.Zero; int ile = 0;
            for (int k = 0; k < d.Count && ile < WyrwNaPanel; k++)
            {   // pierwsze wyrwy: dalsze trafienia nie przesuwają ubytku
                var r = new Vector2(d[k].X - (i == 0 ? -3.594f : 3.594f), d[k].Y - 4.34f);   // OS_SILNIKA w samolot.gdshader
                if (kier[k].W < 1.5f || r.Length() > 1.15f || d[k].Z < 5.9f || d[k].Z > 7.3f) continue;
                srodek += r.Normalized(); ile++;
            }
            bool zerwany = ile >= WyrwNaPanel;
            oslonyShader[i].Y = zerwany ? Mathf.Atan2(srodek.X, srodek.Y) : 0;
            oslonyShader[i].Z = zerwany ? PolPanelu : 0;
        }
        foreach (var sm in materialy.Values) sm.SetShaderParameter("oslony", oslonyShader);
    }

    readonly Vector4[] dziuryKShader = new Vector4[Gra.MaxDziur], dziuryNShader = new Vector4[Gra.MaxDziur];
    readonly bool[] dziuraStala = new bool[Gra.MaxDziur];   // na blasze nieruchomej: tylko tam rysujemy płatki
    MeshInstance3D? platki; ShaderMaterial? matPlatkow;

    const float PolPanelu = 0.55f;   // połowa szerokości zerwanego panelu osłony (rad)
    readonly float[] klapki = new float[36];

    /// <summary>Klapki chłodzenia za osłoną (osobne blachy w modelu, 18 na silnik): wyrwa obok urywa klapkę, dalsze i mniejsze trafienia ją wyginają.
    /// Liczone z listy dziur, jak panele. Zasięgi zgadnięte.</summary>
    void UszkodzoneKlapki(IReadOnlyList<Vector4> d, IReadOnlyList<Vector4> kier)
    {
        for (int i = 0; i < klapki.Length; i++)
        {
            int st = i / 18; float a = i % 18 * Mathf.Tau / 18, stan = 0;
            var s = new Vector3((st == 0 ? -3.594f : 3.594f) + 0.83f * Mathf.Sin(a), 4.34f + 0.83f * Mathf.Cos(a), 6.93f);
            for (int k = 0; k < IleDziur; k++)
            {
                float o = s.DistanceTo(new Vector3(d[k].X, d[k].Y, d[k].Z));
                if (kier[k].W > 1.5f) stan = Mathf.Max(stan, o < 0.20f ? 2 : o < 0.55f ? Mathf.Min(1, (0.62f - o) / 0.35f) : 0);
                else if (o < 0.16f) stan = Mathf.Max(stan, Mathf.Min(stan + 0.35f, 1));
            }
            // panel zerwany przed klapkami zabiera środkowe, a skrajne wygina
            if (oslonyShader[st].Z > 0 && Mathf.Abs(Mathf.AngleDifference(a, oslonyShader[st].Y)) is var r && r < PolPanelu + 0.35f)
                stan = Mathf.Max(stan, r < PolPanelu * 0.75f ? 2 : 0.95f - (r - PolPanelu * 0.75f));
            klapki[i] = stan;
        }
        foreach (var sm in materialy.Values) sm.SetShaderParameter("klapki", klapki);
    }

    /// <summary>Farba po zewnętrznej stronie odgiętej blachy, na oko z malowania modelu: góra granatowa, boki niebieskie, spód biały.</summary>
    static Color FarbaPoszycia(Vector3 n) => n.Y < -0.35f ? new Color(0.50f, 0.51f, 0.50f)
        : new Color(0.10f, 0.15f, 0.20f).Lerp(new Color(0.035f, 0.05f, 0.075f), Mathf.Clamp(n.Y * 1.6f, 0, 1));

    /// <summary>Odgięta, rozdarta blacha (prawdziwa siatka, więc sterczy także z profilu i od środka): zawinięte płatki wokół wyrw i wylotów
    /// i duże płaty na brzegach zerwanych paneli osłon. Materiał płatowca z platki = 1: ugina się ze skrzydłem i znika z urwaną końcówką.</summary>
    void PlatkiBlachy(IReadOnlyList<Vector4> d, IReadOnlyList<Vector4> kier)
    {
        if (platki == null) { platki = new MeshInstance3D { Name = "PlatkiBlachy", CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, MaterialOverride = matPlatkow }; model.AddChild(platki); }
        var v = new List<Vector3>(); var nor = new List<Vector3>(); var kol = new List<Color>();
        // pas blachy przyczepiony w s, idzie w stronę e i zwija się ku n: kat0 → kat1 (rad), szerokość szer zwęża się w postrzępiony czubek
        void Plat(Random los, Vector3 s, Vector3 e, Vector3 n, float szer, float dl, float kat0, float kat1, float czubek, Color farba)
        {
            const int Rz = 5;
            var bok = e.Cross(n); float R() => (float)los.NextDouble();
            float skret = (R() - 0.5f) * 0.7f;
            var p = s; Vector3 l0 = default, r0 = default, n0 = default;
            for (int i = 0; i <= Rz; i++)
            {
                float t = i / (float)Rz, k = Mathf.Lerp(kat0, kat1, t);
                var kier2 = e * Mathf.Cos(k) + n * Mathf.Sin(k); var nn = n * Mathf.Cos(k) - e * Mathf.Sin(k);
                if (i > 0) p += kier2 * (dl / Rz);
                float w = szer * 0.5f * Mathf.Lerp(1, czubek, t * t);
                var skos = bok * Mathf.Cos(skret * t) + nn * Mathf.Sin(skret * t);
                var l = p - skos * w * (0.7f + 0.5f * R()) + kier2 * (R() - 0.5f) * dl * 0.12f * t; var r = p + skos * w * (0.7f + 0.5f * R()) + kier2 * (R() - 0.5f) * dl * 0.12f * t;
                if (i > 0) { Sciana(l0, r0, r, n0, n0, nn); Sciana(l0, r, l, n0, nn, nn); }
                (l0, r0, n0) = (l, r, nn);
            }
            void Sciana(Vector3 a, Vector3 b, Vector3 c, Vector3 na, Vector3 nb, Vector3 nc)
            {   // przód (kolejność zgodna z zegarem) po malowanej stronie
                if ((b - a).Cross(c - a).Dot(na) > 0) { (b, c) = (c, b); (nb, nc) = (nc, nb); }
                v.Add(a); v.Add(b); v.Add(c); nor.Add(na); nor.Add(nb); nor.Add(nc); kol.Add(farba); kol.Add(farba); kol.Add(farba);
            }
        }
        for (int i = 0; i < IleDziur; i++)
        {
            if (kier[i].W < 0.5f || !dziuraStala[i]) continue;
            var s = new Vector3(d[i].X, d[i].Y, d[i].Z); var k = new Vector3(kier[i].X, kier[i].Y, kier[i].Z); float r = d[i].W;
            var n = new Vector3(dziuryNShader[i].X, dziuryNShader[i].Y, dziuryNShader[i].Z);   // w stronę, z której przyleciał pocisk
            var kt = (k - n * k.Dot(n)).Normalized(); float wydl = dziuryNShader[i].W;
            bool duza = kier[i].W > 1.5f;
            var los = new Random((int)(s.X * 1000) * 31 + (int)(s.Z * 1000));
            float R() => (float)los.NextDouble();
            var u = n.Cross(Mathf.Abs(n.Y) < 0.9f ? Vector3.Up : Vector3.Right).Normalized(); var w = n.Cross(u);
            var farba = FarbaPoszycia(duza ? n : -n); farba.A = 0;
            int ile = duza ? 6 + los.Next(3) : 4;
            float a0 = R() * Mathf.Tau;
            for (int j = 0; j < ile; j++)
            {
                if (R() < 0.15f) continue;   // ten płatek urwało
                // 20 mm wybucha tuż za poszyciem i wypycha blachę na zewnątrz, część płatków zostaje wgięta; wylot zawsze na zewnątrz
                var g = duza ? (R() < 0.8f ? n : -n) : -n;
                float a = a0 + (j + 0.4f * R()) * Mathf.Tau / ile, c0 = (u * Mathf.Cos(a) + w * Mathf.Sin(a)).Dot(kt);
                var e = u * Mathf.Cos(a) + w * Mathf.Sin(a);
                // nasada schowana tuż pod blachą, bo brzeg wyrwy jest nierówny
                var nas = s + e * 0.90f * r / Mathf.Sqrt(1 - (1 - 1 / (wydl * wydl)) * c0 * c0) - g * 0.04f * r;
                Plat(los, nas, e, g, Mathf.Tau * r / ile * (0.9f + 0.5f * R()), r * (0.5f + 0.6f * R()), 0.2f, 1.0f + 1.6f * R(), 0.35f + 0.45f * R(), farba);
            }
        }
        for (int i = 0; i < 2; i++)
        {   // zerwany panel: wyrwane z nitów płaty na tylnym brzegu (opływ odwija je do tyłu) i po bokach
            if (oslonyShader[i].Z <= 0) continue;
            float y = oslonyShader[i].Y; var los = new Random(17 + i + (int)(y * 100)); float R() => (float)los.NextDouble();
            var srodek = new Vector3(i == 0 ? -3.594f : 3.594f, 4.34f, 0);
            Vector3 Er(float a) => new(Mathf.Sin(a), Mathf.Cos(a), 0);
            for (int j = 0; j < 3; j++)
            {
                float a = y + (j - 1) * PolPanelu * 0.62f + (R() - 0.5f) * 0.12f; var n = Er(a); var f = FarbaPoszycia(n); f.A = 1;
                Plat(los, srodek + n * 0.80f + Vector3.Back * 6.93f, Vector3.Back, n, 0.17f + 0.10f * R(), 0.14f + 0.16f * R(), 0.5f + 0.4f * R(), 1.1f + 0.9f * R(), 0.45f, f);
            }
            for (int st = -1; st <= 1; st += 2)
            {
                float a = y + st * (PolPanelu + 0.02f); var n = Er(a); var f = FarbaPoszycia(n); f.A = 1;
                Plat(los, srodek + n * 0.80f + Vector3.Back * (6.55f + 0.2f * R()), new Vector3(n.Y, -n.X, 0) * st, n, 0.26f + 0.12f * R(), 0.16f + 0.12f * R(), 0.6f, 1.6f + 0.8f * R(), 0.5f, f);
            }
        }
        if (v.Count == 0) { platki.Mesh = null; return; }
        var t = new Godot.Collections.Array(); t.Resize((int)Mesh.ArrayType.Max);
        t[(int)Mesh.ArrayType.Vertex] = v.ToArray(); t[(int)Mesh.ArrayType.Normal] = nor.ToArray(); t[(int)Mesh.ArrayType.Color] = kol.ToArray();
        var m = new ArrayMesh(); m.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, t);
        platki.Mesh = m;
    }

    /// <summary>d: środek i promień; kier: kierunek lotu pocisku i rodzaj (0 wlot km, 0,6 poszarpany wlot odłamka granatu, 1 wylot lub odłamek od środka, 2 wyrwa 20 i 25 mm).</summary>
    public void UstawDziury(IReadOnlyList<Vector4> d, IReadOnlyList<Vector4> kier)
    {
        int n = Math.Min(d.Count, dziuryShader.Length);
        WersjaDziur++; IleDziur = n;
        for (int i = 0; i < dziuryShader.Length; i++) { dziuryShader[i] = i < n ? d[i] : Vector4.Zero; dziuryKShader[i] = i < n ? kier[i] : Vector4.Zero; }
        for (int i = 0; i < n; i++)
        {
            Vector3 s = new(d[i].X, d[i].Y, d[i].Z), k = new(kier[i].X, kier[i].Y, kier[i].Z);
            dziuraStala[i] = Przebicie(s - k * 0.08f, s + k * 0.08f, out _, out var nb, out bool stala) && stala;
            // skośne trafienie: otwór najwyżej tyle razy dłuższy (zgadnięte); wyrwę robi wybuch, więc jest prawie okrągła
            float wydl = Mathf.Min(kier[i].W > 1.5f ? 1.35f : kier[i].W > 0.5f ? 1.6f : 1.9f, 1 / Mathf.Max(Mathf.Abs(nb.Dot(k)), 0.2f));
            dziuryNShader[i] = new Vector4(nb.X, nb.Y, nb.Z, wydl);
        }
        PaneleOslon(d, kier);
        UszkodzoneKlapki(d, kier);
        PlatkiBlachy(d, kier);
        foreach (var sm in materialy.Values) { sm.SetShaderParameter("dziury", dziuryShader); sm.SetShaderParameter("dziury_k", dziuryKShader); sm.SetShaderParameter("dziury_n", dziuryNShader); sm.SetShaderParameter("ile_dziur", n); }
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

    /// <summary>Napisy eksploatacyjne z RC5C (tools/models/rc5c_poszycie.py), osobna powierzchnia w STATYKA.</summary>
    const string MatNapisy = "RC5C_Stencil";
    static ShaderMaterial? ukryty;
    static ShaderMaterial Ukryty() => ukryty ??= new ShaderMaterial { Shader = new Shader { Code = "shader_type spatial; render_mode unshaded; void fragment() { discard; }" } };
    static ShaderMaterial? celownik;
    static StandardMaterial3D? malowane;

    void ZamienMaterialy(MeshInstance3D mi)
    {
        for (int s = 0; s < mi.Mesh.GetSurfaceCount(); s++)
        {
            var mat = mi.GetActiveMaterial(s);
            if (mat == null) continue;
            // stare zastępcze skrzynki amunicji przy km burtowych (WNETRZE) — zastąpione wyposażeniem środka od GPT
            if (mat.ResourceName == "MAT_INT_Amunicja")
            {
                mi.SetSurfaceOverrideMaterial(s, Ukryty());
                continue;
            }
            // gładkie km z bryły M05.28 zastępuje model AN-M2 (KM_M2.glb, DolozKm)
            if (mat.ResourceName == "MAT_KM_Stal" && WezelKm(mi.Name.ToString()) != "" && KmM2() != null)
            {
                mi.SetSurfaceOverrideMaterial(s, Ukryty());
                continue;
            }
            // wieżyczki: szyba pancerna przed strzelcem i szybka celownika kolimatorowego są szkłem (w modelu kryte jak blacha)
            if (mi.Name.ToString().StartsWith("WIEZ_") && mat.ResourceName is "MAT_Pancerz" or "MAT_Celownik_szybka")
            {
                // szyba pancerna stoi wewnątrz kopuły: ten sam shader, ale osobny materiał bez wody, szronu i chlustów
                if (szybaPancerna == null) { szybaPancerna = new ShaderMaterial { Shader = MatSzyby.Shader }; szybaPancerna.SetShaderParameter("wewnatrz", 1.0f); }
                celownik ??= new ShaderMaterial { Shader = new Shader { Code = ShaderCelownika } };
                mi.SetSurfaceOverrideMaterial(s, mat.ResourceName == "MAT_Pancerz" ? szybaPancerna : celownik);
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
                // napis na osłonie silnika znika razem z przepaloną blachą i zerwanym panelem, więc też jest „osłoną”
                if (mat.ResourceName is "MAT_Cowl" or MatNapisy) sm.SetShaderParameter("oslona", 1f);
                if (mat.ResourceName == MatNapisy) sm.SetShaderParameter("napisy", 1f);
                if (mat.ResourceName.StartsWith("MAT_R2600")) sm.SetShaderParameter("naped", 1f);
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

    // szyby (szkło, sól, rysy, szron, krople i strugi wody): shadery/szyby.gdshader — jeden materiał na całe oszklenie.
    // Celownik kolimatorowy wieżyczek: prawie przezroczysta szybka i świetlny znak „w nieskończoności” — liczony z kierunku
    // patrzenia w układzie luf, więc stoi na celu, gdy głowa się rusza, i znika poza szybką. Wzór znaku (kropka, okrąg
    // o promieniu 50 mil, cztery kreski) i barwa to OCENA według amerykańskich celowników z epoki, nie rysunek PBM.
    const string ShaderCelownika = @"
shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled;
uniform float jasnosc = 1.0;
uniform float wlaczony = 1.0;
float linia(float odl, float pol, float px) { return 1.0 - smoothstep(pol, pol + px, abs(odl)); }
void fragment() {
    vec3 d = transpose(mat3(VIEW_MATRIX) * mat3(MODEL_MATRIX)) * normalize(VERTEX);
    vec2 a = d.xy / max(abs(d.z), 0.001);
    float r = length(a), px = max(fwidth(r), 0.0004);
    float znak = 1.0 - smoothstep(0.0028, 0.0028 + px, r);
    znak = max(znak, linia(r - 0.050, 0.0011, px));
    float dl = step(0.050, r) * step(r, 0.072);
    znak = max(znak, dl * max(linia(a.x, 0.0010, px), linia(a.y, 0.0010, px)));
    znak *= wlaczony;
    ALBEDO = mix(vec3(0.75, 0.80, 0.78) * 0.25 * pow(jasnosc, 4.0), vec3(1.0, 0.33, 0.05) * 1.3 * jasnosc, znak);
    ALPHA = mix(0.05, 0.95, znak);
}
";

    /// <summary>Jasność znaku celownika: przy oku przyzwyczajonym do ciemności (podbita ekspozycja) lampka przygaszona.</summary>
    /// <summary>Siatka celowników wieżyczek; swieci = przełącznik SIGHT i prąd w wieżyczce, w której siedzi gracz (materiał jest wspólny).</summary>
    public static void UstawCelownik(float adaptacja, bool swieci)
    {
        celownik?.SetShaderParameter("jasnosc", 1f / Mathf.Max(1f, adaptacja));
        celownik?.SetShaderParameter("wlaczony", swieci ? 1f : 0f);
    }

    static ShaderMaterial? szyba, szybaPancerna;
    static double szybaCzas, drogaPod, drogaSpad, zycieKropel;
    static readonly float[] wycSila = new float[2];

    /// <summary>Wspólny materiał oszklenia (krople, szron, odbicia) — też dla szkła włazów (KokpitWlazy.cs).</summary>
    public static ShaderMaterial MatSzyby => szyba ??= new ShaderMaterial { Shader = GD.Load<Shader>("res://shadery/szyby.gdshader") };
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
        szyba.SetShaderParameter("czas", (float)(czas % 3600.0));
        float pod = Mathf.Clamp((iasKt - 25f) / 60f, 0f, 1f);
        double dt = Math.Clamp(czas - szybaCzas, 0, 0.25); szybaCzas = czas;
        // woda w pędzie ucieka po szkle do ~0,6 m/s, na postoju ścieka ~5 cm/s (zgadnięte); wymiana kropel też z prędkością
        drogaPod = (drogaPod + (0.15 + 0.45 * pod) * dt) % 4000; drogaSpad = (drogaSpad + 0.05 * dt) % 4000;
        zycieKropel = (zycieKropel + (0.15 + 0.65 * pod) * dt) % 4000;
        szyba.SetShaderParameter("pod", pod);
        szyba.SetShaderParameter("zycie", (float)zycieKropel);
        szyba.SetShaderParameter("droga_pod", (float)drogaPod);
        szyba.SetShaderParameter("droga_spad", (float)drogaSpad);
        for (int i = 0; i < 2; i++) wycSila[i] = Mathf.MoveToward(wycSila[i], (wyc >> i & 1), (float)dt / ((wyc >> i & 1) != 0 ? 0.3f : 1.5f));
        PodajWycieraczki();
        RuszWycieraczki(wyc, czas);
    }

    /// <summary>Co klatkę: płaty wody z bryzgu dziobu na szybach (GraWoda.cs); wiek, siła, ziarno, strona.</summary>
    public static void UstawChlusty(Vector4[] c) => szyba?.SetShaderParameter("chlust", c);

    // ---------------- wycieraczki z modelu (od RC5A: PIV_WYCIER_L/P) ----------------
    // Oś i zakres z extras węzła w modelu GPT (oś w układzie modelu, zakres 0–112°, 0 = pióro zaparkowane). Pióro wahadłowo
    // przechodzi cały zakres w tym samym rytmie co zbieranie wody w shaderze szyb (sin(3,2·t), prawa z przesunięciem 0,4 rad);
    // po wyłączeniu wraca do parkowania. Shader dostaje tę samą oś, długość pióra i zakres, więc woda znika dokładnie pod piórem.
    static readonly List<(Node3D wezel, Basis spoczynek, Vector3 os, float zakres, int bit, float faza,
        Vector3 srodek, Vector3 osModelu, Vector3 pioro, float dlugosc)> wycieraczki = new();
    static readonly float[] katWyc = new float[2];

    void ZnajdzWycieraczki()
    {
        wycieraczki.Clear();
        string[] nazwy = { "PIV_WYCIER_L", "PIV_WYCIER_P" };
        // wartości przedniej szyby z trzech pól (extras.axis, docs/SZYBA.md), gdyby import nie przeniósł extras do metadanych
        Vector3[] osie = { new(-0.51028f, 0.43868f, -0.73971f), new(-0.51028f, -0.43868f, 0.73971f) };
        for (int i = 0; i < 2; i++)
        {
            if (model.FindChild(nazwy[i]) is not Node3D w) continue;
            var os = osie[i]; float zakres = 112f;
            if (w.HasMeta("extras") && w.GetMeta("extras").AsGodotDictionary() is { } ex)
            {
                if (ex.ContainsKey("axis") && ex["axis"].AsFloat32Array() is { Length: 3 } a) os = new Vector3(a[0], a[1], a[2]);
                if (ex.ContainsKey("range_deg") && ex["range_deg"].AsFloat32Array() is { Length: 2 } r) zakres = r[1] - r[0];
            }
            var doModelu = Transform3D.Identity;
            for (Node? n = w; n is Node3D n3 && n != model; n = n.GetParent()) doModelu = n3.Transform * doModelu;
            var koniec = Vector3.Zero;   // najdalszy punkt pióra od osi
            foreach (var mi in new[] { w as MeshInstance3D }.Concat(w.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>()))
                if (mi?.Mesh is { } siatka)
                    foreach (var v in siatka.GetFaces()) { var p = mi == w ? v : mi.Transform * v; if (p.LengthSquared() > koniec.LengthSquared()) koniec = p; }
            var osM = (doModelu.Basis * os).Normalized();
            var pioro = doModelu.Basis * koniec; pioro -= osM * pioro.Dot(osM);
            wycieraczki.Add((w, w.Basis, os.Normalized(), Mathf.DegToRad(zakres), 1 << i, i == 0 ? 0f : 0.4f, doModelu.Origin, osM, pioro.Normalized(), pioro.Length()));
        }
    }

    /// <summary>Wycieraczki dla shadera szyb: oś, kierunek zaparkowanego pióra i ruchu w układzie modelu, długość, zakres, faza.</summary>
    static void PodajWycieraczki()
    {
        var os = new Vector3[2]; var e1 = new Vector3[2]; var e2 = new Vector3[2]; var par = new Vector4[2];
        foreach (var w in wycieraczki)
        {
            int i = w.bit >> 1;
            os[i] = w.srodek; e1[i] = w.pioro; e2[i] = w.osModelu.Cross(w.pioro);
            par[i] = new Vector4(wycSila[i], w.dlugosc, w.zakres, w.faza);
        }
        szyba!.SetShaderParameter("wyc_os", os); szyba.SetShaderParameter("wyc_e1", e1);
        szyba.SetShaderParameter("wyc_e2", e2); szyba.SetShaderParameter("wyc_par", par);
    }

    static void RuszWycieraczki(int wyc, double czas)
    {
        for (int i = 0; i < wycieraczki.Count; i++)
        {
            var (w, sp, os, zakres, bit, faza, _, _, _, _) = wycieraczki[i];
            if (!GodotObject.IsInstanceValid(w)) continue;
            float cel = (wyc & bit) != 0 ? zakres * 0.5f * (1f + Mathf.Sin((float)(czas % 3600.0) * 3.2f + faza)) : 0f;
            // bez skoków: po włączeniu dogania wahadło, po wyłączeniu wraca do parkowania (~1,8 rad/s przy 60 kl./s)
            katWyc[i] = Mathf.MoveToward(katWyc[i], cel, (wyc & bit) != 0 ? 0.09f : 0.03f);
            w.Basis = new Basis(os, katWyc[i]) * sp;
        }
    }

    /// <summary>Co klatkę (SwiatloKabiny): kolory przedziałów dla wewnętrznej strony poszycia i stan szyb od środka.</summary>
    public void UstawWnetrze(Vector3[] kolory, float[] granice, bool wewnatrz, Vector3 lampy, Vector3 sloncaKier, Vector3 sloncaKol, Vector3 tyl)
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
        szyba.SetShaderParameter("tyl_sw", tyl);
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
            PostacModel.Wolant[i] = wolant[i];   // dłonie pilotów trzymają obręcz
            if (kolumna[i] == null || wolant[i] == null || pedalL[i] == null || pedalP[i] == null) GD.PrintErr("Kokpit: brak sterów " + fot[i]);
        }
    }

    /// <summary>Kolumny i wolanty (sprzężone): drążek −1..1 (+ do siebie), lotki −1..1 (+ w prawo).</summary>
    public void UstawWolanty(float drazek, float lotki)
    {
        float kat = drazek * (drazek < 0 ? 0.145f : 0.16f);   // ok. 9° do siebie, 8° od siebie (dalej kolumna dotyka zegarów); +X: góra do tyłu, czyli do pilota (przód samolotu = −Z)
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
        if (zaslepkaL != null) { zaslepkaL.Visible = s.UrwaneL && !s.CaleL && !modeleZlomu; zaslepkaL.Position = new Vector3(0, W(prL, xz), 0); }
        if (zaslepkaR != null) { zaslepkaR.Visible = s.UrwaneR && !s.CaleR && !modeleZlomu; zaslepkaR.Position = new Vector3(0, W(prR, xz), 0); }
        PokazZlomy(s);
        float uL = s.CaleL ? 2 : s.UrwaneL ? 1 : 0, uR = s.CaleR ? 2 : s.UrwaneR ? 1 : 0;
        // osprzęt za złomem odlatuje razem z kawałkiem
        if (zewnL != null) zewnL.Visible = !s.UrwaneL;
        if (zewnR != null) zewnR.Visible = !s.UrwaneR;
        if (skora != null)
        {
            skora.SetInstanceShaderParameter("urwane_l", uL);
            skora.SetInstanceShaderParameter("urwane_r", uR);
            skora.SetInstanceShaderParameter("braki", (float)s.Braki);
            skora.SetInstanceShaderParameter("pogiecie_l", (float)s.PogiecieL);
            skora.SetInstanceShaderParameter("pogiecie_r", (float)s.PogiecieR);
        }
        foreach (var (g, _) in czesci)
        {
            g.SetInstanceShaderParameter("urwane_l", uL);
            g.SetInstanceShaderParameter("urwane_r", uR);
            g.SetInstanceShaderParameter("braki", (float)s.Braki);
            g.SetInstanceShaderParameter("pogiecie_l", (float)s.PogiecieL);
            g.SetInstanceShaderParameter("pogiecie_r", (float)s.PogiecieR);
            g.SetInstanceShaderParameter("plywak_l", s.PlywakL ? 1f : 0f);
            g.SetInstanceShaderParameter("plywak_r", s.PlywakR ? 1f : 0f);
        }
    }

    /// <summary>
    /// Oderwany kawałek: kopie wszystkich części (te same siatki), shader pokazuje tylko to, co za złomem (rodzaj 0)
    /// albo pływak z zastrzałami (rodzaj 1), a dla rodzajów Samolot.Czesc… całą część; stan = sprzed urwania. Zwraca węzeł w układzie modelu.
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
        else if (rodzaj >= 2)
        {
            foreach (var (c, _) in czesci) if (c.Name == "STATYKA") zrodla.Add(c);
            var ruchome = rodzaj == Samolot.CzescSkrzydlo ? new[] { strona == 0 ? lotkaL : lotkaR, strona == 0 ? klapaL : klapaR, zewn, skora }
                : rodzaj is Samolot.CzescSilnik or Samolot.CzescGondola ? Array.Empty<Node3D?>()
                : new[] { strona == 0 ? kierL : kierR, rodzaj == Samolot.CzescPoziom ? strona == 0 ? wysL : wysR : null };
            foreach (var nn in ruchome) if (nn != null) zrodla.AddRange(Siatki(nn));
            // śmigło: łopaty bez rozmycia (tarcza zostaje na samolocie)
            if ((rodzaj is Samolot.CzescSkrzydlo or Samolot.CzescSilnik or Samolot.CzescGondola) && (stan.Braki & 16 << strona) == 0 && (strona == 0 ? smigloL : smigloR) is MeshInstance3D sm) zrodla.Add(sm);
        }
        else foreach (var (c, _) in czesci) zrodla.Add(c);
        foreach (var src in zrodla)
        {
            var mi = new MeshInstance3D { Mesh = src.Mesh, Transform = src == skora ? Transform3D.Identity : odwr * src.GlobalTransform };
            for (int s = 0; s < src.Mesh.GetSurfaceCount(); s++) mi.SetSurfaceOverrideMaterial(s, src.GetSurfaceOverrideMaterial(s));
            mi.SetInstanceShaderParameter("poczatek", mi.Transform.Origin);
            mi.SetInstanceShaderParameter("tryb", 1f + strona + 2 * rodzaj);
            if (src == skora) mi.SetInstanceShaderParameter("szkielet", 1f);
            if (rodzaj >= 2)
            {
                mi.SetInstanceShaderParameter("urwane_l", stan.UrwaneL ? 1f : 0f); mi.SetInstanceShaderParameter("urwane_r", stan.UrwaneR ? 1f : 0f);
                mi.SetInstanceShaderParameter("braki", (float)stan.Braki);
            }
            mi.SetInstanceShaderParameter("plywak_l", stan.PlywakL ? 1f : 0f);
            mi.SetInstanceShaderParameter("plywak_r", stan.PlywakR ? 1f : 0f);
            n.AddChild(mi);
        }
        if (modeleZlomu ? rodzaj != 1 : rodzaj >= 2 && rodzaj != Samolot.CzescGondola) n.AddChild(Zlom(rodzaj, strona, false));
        // zaślepka po stronie kawałka: przesunięta na zewnątrz, pod najgłębsze zęby złomu
        var zs = strona == 0 ? zaslepkaL : zaslepkaR;
        if (rodzaj == 0 && zs != null && !modeleZlomu)
            n.AddChild(new MeshInstance3D { Mesh = zs.Mesh, MaterialOverride = matZlomu, Position = new Vector3(strona == 0 ? -0.5f : 0.5f, 0, 0) });
        return n;
    }

    public Vector3 PrzesuniecieModelu => model.Position;

    /// <summary>Poszycie, śmigła i uzbrojenie (bez wnętrza) dostają dodatkową warstwę: tylko ją widzi kamera odbicia w wodzie.</summary>
    public void OznaczPoszycie(uint warstwa)
    {
        foreach (var mi in Siatki(model))
            if ((mi.Layers & 1u << (int)(SwiatloKabiny.WarstwaWnetrza - 1)) == 0)
            {
                mi.Layers |= warstwa;
                if (!TylkoPoszycie(mi)) bezLustra.Add(mi);
            }
    }

    readonly List<MeshInstance3D> bezLustra = new();   // szyby, km i inne części bez samolot.gdshader: przy tonięciu znikają z odbicia w całości
    bool TylkoPoszycie(MeshInstance3D mi)
    {
        for (int i = 0; i < mi.GetSurfaceOverrideMaterialCount(); i++) if (mi.GetActiveMaterial(i) is not ShaderMaterial sm || !materialy.ContainsValue(sm)) return false;
        return true;
    }
    bool lustroCzesci;
    /// <summary>Samolot tonie: części, których shader nie obcina na lustrze wody, odbijają się tylko, gdy ich środek jest nad wodą.</summary>
    public void LustroCzesci(uint warstwa, float y, bool tonie)
    {
        if (!tonie && !lustroCzesci) return;
        lustroCzesci = tonie;
        foreach (var mi in bezLustra)
            if (GodotObject.IsInstanceValid(mi)) { if (!tonie || (mi.GlobalTransform * mi.GetAabb().GetCenter()).Y > y) mi.Layers |= warstwa; else mi.Layers &= ~warstwa; }
    }

    float lustroPoprz = float.NaN;
    /// <summary>Wysokość lustra wody w układzie sceny: poszycie poniżej nie trafia do odbicia.</summary>
    public void UstawLustro(float y)
    {
        if (Mathf.IsEqualApprox(y, lustroPoprz)) return;
        lustroPoprz = y;
        foreach (var sm in materialy.Values) sm.SetShaderParameter("lustro_wody", y);
    }
    public Transform3D TransformModelu => model.GlobalTransform;
    public Node3D WezelModelu => model;

    // ---------------- wieżyczki i km burtowe (od M05.28) ----------------
    // węzły WIEZ_<grupa>_AZ / _EL (+ szkło SZYBY_…) z początkiem w osi obrotu; grupa ogonowa ma km skierowane do tyłu
    /// <summary>Lornetka u strzelca: jego km z muszką stoją na linii wzroku, więc na ten czas znikają z jego ekranu (inni je widzą). null = widać wszystkie.</summary>
    public void UkryjKm(string? klucz)
    {
        foreach (var (k, b) in bron) foreach (var n in new[] { b.El, b.ElS }) if (n != null) n.Visible = k != klucz;
    }

    sealed class Bron { public Node3D? Az, AzS, El, ElS, Km; public Vector3 PAz, PEl; public bool Tyl; }
    readonly Dictionary<string, Bron> bron = new();
    readonly Dictionary<bool, (Node3D? N, Node3D? S, Vector3 P0)> wlazy = new();

    public bool MaBron(string g) => bron.ContainsKey(g);
    /// <summary>Ruchoma część z lufami i celownikiem; Tyl = model skierowany lufami do ogona.</summary>
    public (Node3D El, bool Tyl)? CzescZLufami(string g) => bron.TryGetValue(g, out var b) && b.El != null ? (b.El, b.Tyl) : null;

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
            b.Km = DolozKm(b.El, b.Tyl);
            if (g == "DORSAL" && b.Az != null) b.Az.AddChild(SiedziskoGrzbietowe(b.PAz));
        }
        model.AddChild(SiedziskaBurtowe());
        foreach (var lewy in new[] { true, false })
        {
            var n = model.FindChild(lewy ? "WLAZ_H03_L" : "WLAZ_H03_P") as Node3D;
            if (n != null && KmM2() != null)   // rama okienka jedzie z włazem (w modelu stała w kadłubie i wisiała w otwartym włazie)
                n.AddChild(new MeshInstance3D
                {
                    Name = "RAMA_OKIENKA", Position = new Vector3(0, 0.031f, -0.16f), RotationDegrees = new Vector3(0, 0, 90), Scale = new Vector3(1, 0.9f, 1),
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

    /// <summary>Siedzisko strzelca burtowego: biodra siedzącego (x od osi kadłuba, z) i wysokość siedziska nad podłogą.</summary>
    public const float SiedziskoBurtyX = 0.55f, SiedziskoBurtyZ = 13.98f, SiedziskoBurtyH = 0.43f, PodlogaBurty = 1.05f;

    /// <summary>Krzesełka strzelców burtowych, oparciem do dziobu, siedziskiem do tyłu („93 Gunner's seat”, rysunek PBM-3C, SAD s. 85:
    /// po jednym przy każdej burcie, przy przedniej krawędzi włazu; siedzisko z zaokrąglonym przodem, ok. 0,43 m nad podłogą, oparcie do 0,71 m).
    /// Szerokość, rury i kolory zgadnięte; x bliżej osi niż na rysunku, żeby strzelec zmieścił się obok złożonego km.</summary>
    static Node3D SiedziskaBurtowe()
    {
        var oba = new Node3D { Name = "SIEDZISKA_BURTOWE" };
        var zielony = new StandardMaterial3D { AlbedoColor = new Color(0.36f, 0.40f, 0.26f), Roughness = 0.7f };
        var rura = new StandardMaterial3D { AlbedoColor = new Color(0.55f, 0.56f, 0.55f), Metallic = 0.6f, Roughness = 0.45f };
        var khaki = new StandardMaterial3D { AlbedoColor = new Color(0.40f, 0.36f, 0.24f), Roughness = 0.95f };
        foreach (int zn in new[] { -1, 1 })
        {
            var n = new Node3D { Position = new Vector3(SiedziskoBurtyX * zn, PodlogaBurty, SiedziskoBurtyZ) };   // +z = przód krzesełka
            oba.AddChild(n);
            void Rura(Vector3 a, Vector3 b)
            {
                var d = b - a;
                n.AddChild(new MeshInstance3D
                {
                    Mesh = new CylinderMesh { TopRadius = 0.011f, BottomRadius = 0.011f, Height = d.Length(), RadialSegments = 10, Rings = 1, Material = rura },
                    Transform = new Transform3D(new Basis(new Quaternion(Vector3.Up, d.Normalized())), (a + b) / 2),
                });
            }
            void Deska(float szer, float grub, float y, Material m)
            {   // prostokąt z półkolistym przodem
                float r = szer / 2;
                n.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new(szer, grub, 0.20f), Material = m }, Position = new(0, y, -0.04f) });
                n.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = r, BottomRadius = r, Height = grub, RadialSegments = 32, Rings = 1, Material = m }, Position = new(0, y, 0.06f), Scale = new(1, 1, 0.75f) });
            }
            Deska(0.36f, 0.015f, SiedziskoBurtyH - 0.048f, zielony);
            Deska(0.34f, 0.040f, SiedziskoBurtyH - 0.020f, khaki);
            n.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new(0.32f, 0.17f, 0.025f), Material = khaki }, Position = new(0, 0.615f, -0.165f), Rotation = new(-0.12f, 0, 0) });
            n.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new(0.34f, 0.19f, 0.008f), Material = zielony }, Position = new(0, 0.615f, -0.183f), Rotation = new(-0.12f, 0, 0) });
            foreach (int b in new[] { -1, 1 })
            {
                Rura(new(0.17f * b, 0, -0.17f), new(0.16f * b, 0.40f, -0.15f));       // tylna noga
                Rura(new(0.16f * b, 0.40f, -0.15f), new(0.15f * b, 0.70f, -0.195f));  // słupek oparcia
                Rura(new(0.17f * b, 0, 0.13f), new(0.14f * b, 0.38f, 0.11f));         // przednia noga
                Rura(new(0.17f * b, 0.12f, -0.165f), new(0.165f * b, 0.12f, 0.125f)); // poprzeczka boczna
            }
            Rura(new(-0.165f, 0.20f, -0.16f), new(0.165f, 0.20f, -0.16f));
        }
        return oba;
    }

    // model km AN-M2 (tools/models/km_m2.py): węzły w osi elewacji, −z = lufa
    static PackedScene? kmM2;
    static PackedScene? KmM2() => kmM2 ??= ResourceLoader.Exists("res://assets/stanowiska/KM_M2.glb") ? GD.Load<PackedScene>("res://assets/stanowiska/KM_M2.glb") : null;

    static string WezelKm(string wezel) => wezel switch
    {
        "WIEZ_BOW_EL" or "WIEZ_DORSAL_EL" or "WIEZ_TAIL_EL" => "KM_WIEZA",
        "WIEZ_WAIST_L_EL" or "WIEZ_WAIST_P_EL" => "KM_BURTA",
        _ => "",
    };

    static Node3D? DolozKm(Node3D el, bool tyl)
    {
        string w = WezelKm(el.Name.ToString());
        if (w == "" || KmM2() is not { } sc) return null;
        string celownik = el.Name == "WIEZ_BOW_EL" ? "" : w + "_CELOWNIK";   // dziobowa ma własny celownik w modelu
        var n = sc.Instantiate<Node3D>();
        foreach (var c in n.GetChildren()) if (c.Name != w && c.Name != celownik) { n.RemoveChild(c); c.Free(); }
        if (tyl) n.RotateY(Mathf.Pi);   // ogon: km do tyłu
        el.AddChild(n);
        return n;
    }

    /// <summary>Obrót wieżyczki / km: azymut wokół pionu, elewacja w górę (rad), względem położenia w modelu.</summary>
    public void UstawBron(string g, float az, float el, float cofniecie = 0)
    {
        if (!bron.TryGetValue(g, out var b)) return;
        var ra = new Basis(Vector3.Up, az);
        var re = ra * new Basis(Vector3.Right, b.Tyl ? -el : el);
        if (b.Az != null) b.Az.Transform = new Transform3D(ra, b.PAz);
        if (b.AzS != null) b.AzS.Transform = new Transform3D(ra, b.PAz);
        // dziobowa: cofają się same km w kołyskach; cała kula weszłaby w kadłub (luz 4 mm)
        if (g == "BOW" && b.Km != null) { b.Km.Position = new Vector3(0, 0, cofniecie); cofniecie = 0; }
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
    public bool UrwaneL, UrwaneR, PlywakL, PlywakR, CaleL, CaleR;   // Cale: całe skrzydło (Urwane jest wtedy też ustawione)
    public int Braki;                                               // Samolot.Braki: stateczniki, silniki, gondole
    public double[]? Profil;   // linia ugięcia: 13 węzłów lewe, potem 13 prawe (m)

    public static StanWizualny Z(Samolot s) => new()
    {
        SterWys = s.SterWys, Lotki = s.Lotki, SterKier = s.SterKier, Klapy = s.KlapyKat,
        OmegaSmigla0 = s.Silniki[0].OmegaSmigla, OmegaSmigla1 = s.Silniki[1].OmegaSmigla,
        UgiecieL = s.Ugiecie[0] + s.Pogiecie[0], UgiecieR = s.Ugiecie[1] + s.Pogiecie[1],
        UrwaneL = s.Urwane[0], UrwaneR = s.Urwane[1], CaleL = s.UrwaneCale[0], CaleR = s.UrwaneCale[1], Braki = s.Braki,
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
