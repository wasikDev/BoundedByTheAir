// Ręczna pompa zęzowa z zaworem wyboru i awaryjna ręczna pompa paliwa: POMPY.glb (tools/models/pompy.py) na grodzi pod tablicą
// mechanika, przy dolnym kanale paliwowym (AN 01-35ED-1 rys. 29 i 32, SAD s. 85 poz. 66). Do 2026-12-24 były to dwa słupki
// na środku przejścia między łóżkami. Dźwignie chodzą, dopóki ktoś trzyma pompę; we wzierniku widać wodę, gdy pompa ją ciągnie.
using System;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class Kokpit
{
    const string SciezkaPomp = "res://assets/stanowiska/POMPY.glb";
    // osie obrotu — te same stałe w tools/models/pompy.py
    public static readonly Vector3 OsPompyZezy = new(0.385f, 1.80f, 6.845f), OsPompyPaliwa = new(0.86f, 1.20f, 6.66f);
    static readonly Vector3 OsZaworu = new(0.44f, 1.595f, 6.848f), DolWziernika = new(0.50f, 1.985f, 6.93f);
    const float SpZezy = -18, WychylZezy = 30, SpPaliwa = 22, WychylPaliwa = 26;   // [°] spoczynek i skok w każdą stronę (C)
    const float TaktyNaS = 1;   // 120 pojedynczych ruchów na minutę (AN II-3i) = 1 pełny takt na sekundę

    Node3D? ramieZezy, ramiePaliwa, wodaWziernika;
    float faza, skokZezy, skokPaliwa;

    void ZbudujPompy()
    {
        var zawor = Wezel("AW_ZEZA_ZAWOR", OsZaworu);
        ramieZezy = Wezel("AW_ZEZA_DZWIGNIA", OsPompyZezy);
        ramiePaliwa = Wezel("AW_POMPA_DZWIGNIA", OsPompyPaliwa);
        wodaWziernika = Wezel("AW_ZEZA_WODA", DolWziernika);
        wodaWziernika.Visible = false;
        if (!ResourceLoader.Exists(SciezkaPomp)) { GD.PrintErr("Kokpit: brak " + SciezkaPomp); return; }
        var n = GD.Load<PackedScene>(SciezkaPomp).Instantiate<Node3D>();
        AddChild(n);
        foreach (var (wezel, cel) in new[] { ("ZEZA_WSKAZNIK", zawor), ("ZEZA_RAMIE", ramieZezy), ("PALIWO_RAMIE", ramiePaliwa), ("ZEZA_WODA", wodaWziernika) })
            if (n.FindChild(wezel, true, false) is Node3D c) { c.Owner = null; c.GetParent().RemoveChild(c); cel.AddChild(c); }
        foreach (var mi in Siatki(n))
            for (int s = 0; s < (mi.Mesh?.GetSurfaceCount() ?? 0); s++)
                if (mi.Mesh!.SurfaceGetMaterial(s) is StandardMaterial3D { ResourceName: "MAT_POMPY_szklo" } m)
                {
                    var szklo = (StandardMaterial3D)m.Duplicate();
                    szklo.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
                    szklo.AlbedoColor = new Color(m.AlbedoColor, 0.22f);
                    mi.SetSurfaceOverrideMaterial(s, szklo);
                }

        // napisy: na tarczy zaworu numery przedziałów (1–5 jak na SAD s. 85), obok tabliczka z nazwami
        string[] poz = { "OFF", "1", "2", "3", "4", "5" };
        var bialy = new Color(0.88f, 0.86f, 0.78f);
        for (int i = 0; i < poz.Length; i++)
        {
            float f = Mathf.DegToRad(60 * i);
            Napis(poz[i], OsZaworu + new Vector3(-Mathf.Sin(f) * 0.076f, Mathf.Cos(f) * 0.076f, -0.0005f), i == 0 ? 0.014f : 0.022f, bialy);
        }
        Napis("BILGE SELECTOR", new Vector3(0.44f, 1.713f, 6.8525f), 0.016f, bialy);
        Napis("1 BOW\n2 FLT DECK\n3 CENTER\n4 WAIST\n5 TAIL", new Vector3(0.514f, 1.832f, 6.8525f), 0.014f, bialy);
        Napis("EMERGENCY FUEL\nHAND PUMP", new Vector3(0.86f, 1.395f, 6.9725f), 0.018f, bialy);
    }

    /// <summary>Napis na płycie zwróconej do dziobu; wys = wysokość pisma w metrach.</summary>
    void Napis(string t, Vector3 p, float wys, Color k) => AddChild(new Label3D
    {
        Text = t, FontSize = 96, OutlineSize = 0, LineSpacing = -22, PixelSize = wys / 96, Modulate = k, Position = p, RotationDegrees = new Vector3(0, 180, 0), DoubleSided = false,
        Shaded = true, TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic, VisibilityRangeEnd = 5,
    });

    void PokazPompy(float[] t, StanKabiny k, float dt)
    {
        if (ramieZezy == null || ramiePaliwa == null || wodaWziernika == null) return;
        bool zeza = k.Wl(Kabina.I("ZEZA_POMPA")), paliwo = k.Wl(Kabina.I("POMPA_PAL_RECZNA"));
        faza = zeza || paliwo ? faza + dt * TaktyNaS * Mathf.Tau : 0;
        // dźwignia płynnie rusza z miejsca spoczynku i do niego wraca
        skokZezy = Mathf.MoveToward(skokZezy, zeza ? 1 : 0, dt * 4);
        skokPaliwa = Mathf.MoveToward(skokPaliwa, paliwo ? 1 : 0, dt * 4);
        ramieZezy.RotationDegrees = new Vector3(0, 0, Mathf.Lerp(SpZezy, WychylZezy * Mathf.Sin(faza), skokZezy));
        ramiePaliwa.RotationDegrees = new Vector3(0, 0, Mathf.Lerp(SpPaliwa, WychylPaliwa * Mathf.Sin(faza), skokPaliwa));
        int p = k.Poz(Kabina.I("ZEZA_WYBOR")) - 1;
        bool leci = zeza && p >= 0 && t[Tel.Woda0 + p] > Systemy.WodaSucho;
        wodaWziernika.Visible = leci;
        if (leci) wodaWziernika.Scale = new Vector3(1, 0.70f + 0.30f * Mathf.Abs(Mathf.Sin(faza)), 1);
    }
}
