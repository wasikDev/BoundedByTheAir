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
    Node3D? smigloL, smigloR, wysL, wysR, kierL, kierR;
    readonly List<GeometryInstance3D> statyka = new();
    readonly Dictionary<Material, ShaderMaterial> materialy = new();
    double katSmigla0, katSmigla1;
    W3 srodekMasy;
    Mesh? siatkaStatyki;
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
        foreach (var mi in Siatki(model))
        {
            bool szyba = mi.Name.ToString().StartsWith("SZYBY");
            if (szyba) { ZrobSzybe(mi); continue; }
            ZamienMaterialy(mi);
            if (mi.Name.ToString().StartsWith("STATYKA")) { statyka.Add(mi); siatkaStatyki = mi.Mesh; }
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
        foreach (var g in statyka)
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

    /// <summary>Oderwany kawałek: ta sama siatka, shader pokazuje tylko część za złomem (rodzaj 0) albo pływak (rodzaj 1).</summary>
    public MeshInstance3D? ZrobKawalek(int strona, int rodzaj, StanWizualny stan)
    {
        if (siatkaStatyki == null || statyka.Count == 0) return null;
        var src = (MeshInstance3D)statyka[0];
        var mi = new MeshInstance3D { Mesh = siatkaStatyki };
        for (int s = 0; s < siatkaStatyki.GetSurfaceCount(); s++) mi.SetSurfaceOverrideMaterial(s, src.GetSurfaceOverrideMaterial(s));
        mi.SetInstanceShaderParameter("tryb", 1f + strona + 2 * rodzaj);
        mi.SetInstanceShaderParameter("plywak_l", stan.PlywakL ? 1f : 0f);
        mi.SetInstanceShaderParameter("plywak_r", stan.PlywakR ? 1f : 0f);
        return mi;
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
