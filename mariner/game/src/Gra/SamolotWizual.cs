// Wygląd samolotu: wczytuje model przygotowany narzędziem tools/models/przygotuj_do_gry.py
// (PBM3D_gra.glb: STATYKA, SZYBY, PIV_SMIGLO_L/R, PIV_STER_WYS_L/R, PIV_STER_KIER_L/R).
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
    // wszystkie nieprzezroczyste siatki z położeniem w układzie modelu (statyka + ruchome części):
    // shader dostaje ich początek, więc maski urwania i ugięcie działają też na lotkach i klapach
    readonly List<(MeshInstance3D Mi, Transform3D Wmodelu)> czesci = new();
    readonly Dictionary<Material, ShaderMaterial> materialy = new();
    double katSmigla0, katSmigla1;
    W3 srodekMasy;
    Shader shader = null!;

    public void Zbuduj(W3 srodekMasyModelu)
    {
        srodekMasy = srodekMasyModelu;
        shader = GD.Load<Shader>("res://shadery/samolot.gdshader");
        var scena = GD.Load<PackedScene>(SciezkaModelu);
        model = scena.Instantiate<Node3D>();
        model.Position = -Wek(srodekMasyModelu);   // środek węzła samolotu = środek masy z fizyki
        AddChild(model);
        smigloL = model.FindChild("PIV_SMIGLO_L") as Node3D;
        smigloR = model.FindChild("PIV_SMIGLO_R") as Node3D;
        wysL = model.FindChild("PIV_STER_WYS_L") as Node3D;
        wysR = model.FindChild("PIV_STER_WYS_R") as Node3D;
        kierL = model.FindChild("PIV_STER_KIER_L") as Node3D;
        kierR = model.FindChild("PIV_STER_KIER_R") as Node3D;
        lotkaL = model.FindChild("PIV_LOTKA_L") as Node3D;   // od M05.15; w starszych modelach lotki są w statyce
        lotkaR = model.FindChild("PIV_LOTKA_R") as Node3D;
        klapaL = model.FindChild("PIV_KLAPA_L") as Node3D;
        klapaR = model.FindChild("PIV_KLAPA_R") as Node3D;
        matZlomu ??= new StandardMaterial3D { AlbedoColor = new Color(0.09f, 0.085f, 0.08f), Roughness = 0.9f, Metallic = 0.3f, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
        zaslepkaL = model.FindChild("BRK_WING_L") as MeshInstance3D;
        zaslepkaR = model.FindChild("BRK_WING_R") as MeshInstance3D;
        foreach (var z in new[] { zaslepkaL, zaslepkaR })
            if (z != null) { z.MaterialOverride = matZlomu; z.Visible = false; }
        var odwr = model.GlobalTransform.AffineInverse();
        foreach (var mi in Siatki(model))
        {
            if (mi == zaslepkaL || mi == zaslepkaR) continue;
            bool szyba = mi.Name.ToString().StartsWith("SZYBY");
            if (szyba) { ZrobSzybe(mi); continue; }
            ZamienMaterialy(mi);
            var t = odwr * mi.GlobalTransform;
            czesci.Add((mi, t));
            mi.SetInstanceShaderParameter("poczatek", t.Origin);
        }
    }

    static IEnumerable<MeshInstance3D> Siatki(Node n)
    {
        if (n is MeshInstance3D m) yield return m;
        foreach (var c in n.GetChildren()) foreach (var x in Siatki(c)) yield return x;
    }

    void ZamienMaterialy(MeshInstance3D mi)
    {
        for (int s = 0; s < mi.Mesh.GetSurfaceCount(); s++)
        {
            var mat = mi.GetActiveMaterial(s);
            if (mat == null) continue;
            if (!materialy.TryGetValue(mat, out var sm))
            {
                sm = new ShaderMaterial { Shader = shader };
                if (mat is BaseMaterial3D b)
                {
                    sm.SetShaderParameter("kolor", b.AlbedoColor);
                    sm.SetShaderParameter("metal", Math.Clamp(b.Metallic, 0.15f, 0.7f));
                    sm.SetShaderParameter("szorstkosc", Math.Clamp(b.Roughness, 0.35f, 0.8f));
                }
                materialy[mat] = sm;
            }
            mi.SetSurfaceOverrideMaterial(s, sm);
        }
    }

    static void ZrobSzybe(MeshInstance3D mi)
    {
        var m = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.55f, 0.65f, 0.7f, 0.22f),
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            Roughness = 0.05f, Metallic = 0.0f, MetallicSpecular = 0.9f,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        };
        mi.MaterialOverride = m;
        mi.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
    }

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
        var wys = new Basis(Vector3.Right, (float)-s.SterWys);   // ster do siebie: krawędź spływu w górę
        if (wysL != null) wysL.Basis = wys;
        if (wysR != null) wysR.Basis = wys;
        var kier = new Basis(Vector3.Up, (float)s.SterKier);     // prawy pedał: krawędź spływu w prawo
        if (kierL != null) kierL.Basis = kier;
        if (kierR != null) kierR.Basis = kier;
        var lotL = new Basis(Vector3.Right, (float)s.Lotki);     // lotki > 0: prawa krawędź spływu w górę, lewa w dół
        var lotR = new Basis(Vector3.Right, (float)-s.Lotki);
        if (lotkaL != null) lotkaL.Basis = lotL;
        if (lotkaR != null) lotkaR.Basis = lotR;
        var klap = new Basis(Vector3.Right, (float)(s.Klapy * 40 * Math.PI / 180));   // klapy w dół, pełne 40°
        if (klapaL != null) klapaL.Basis = klap;
        if (klapaR != null) klapaR.Basis = klap;
        // zaślepka idzie za ugięciem kikuta (kształt belki jak w shaderze, przy stacji złomu)
        const float xn = 1.25f, xk = 17.98f, xz = 9.6f;
        float t = (xz - xn) / (xk - xn), ks = (6 * t * t - 4 * t * t * t + t * t * t * t) / 3;
        if (zaslepkaL != null) { zaslepkaL.Visible = s.UrwaneL; zaslepkaL.Position = new Vector3(0, (float)s.UgiecieL * ks, 0); }
        if (zaslepkaR != null) { zaslepkaR.Visible = s.UrwaneR; zaslepkaR.Position = new Vector3(0, (float)s.UgiecieR * ks, 0); }
        foreach (var (g, _) in czesci)
        {
            g.SetInstanceShaderParameter("ugiecie_l", (float)s.UgiecieL);
            g.SetInstanceShaderParameter("ugiecie_r", (float)s.UgiecieR);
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
        foreach (var (src, _) in czesci)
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
}

/// <summary>To, co potrzebne do narysowania samolotu (wspólne dla hosta i klientów; to samo idzie w migawce sieciowej).</summary>
public struct StanWizualny
{
    public double SterWys, Lotki, SterKier, Klapy, OmegaSmigla0, OmegaSmigla1, UgiecieL, UgiecieR, PogiecieL, PogiecieR;
    public bool UrwaneL, UrwaneR, PlywakL, PlywakR;

    public static StanWizualny Z(Samolot s) => new()
    {
        SterWys = s.SterWys, Lotki = s.Lotki, SterKier = s.SterKier, Klapy = s.KlapyKat,
        OmegaSmigla0 = s.Silniki[0].OmegaSmigla, OmegaSmigla1 = s.Silniki[1].OmegaSmigla,
        UgiecieL = s.Ugiecie[0] + s.Pogiecie[0], UgiecieR = s.Ugiecie[1] + s.Pogiecie[1],
        UrwaneL = s.Urwane[0], UrwaneR = s.Urwane[1],
        PogiecieL = s.Pogiecie[0], PogiecieR = s.Pogiecie[1],
        PlywakL = s.PlywakUrwany[0], PlywakR = s.PlywakUrwany[1],
    };
}
