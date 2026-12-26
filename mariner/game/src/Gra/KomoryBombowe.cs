// Komory bombowe w gondolach (KOMORY_BOMBOWE.glb z tools/models/komory_bombowe.py): wnętrze z zaczepami, ruchome drzwi,
// bomby 500 lb i torpedy Mk 13 na belkach pod skrzydłem. Sam wygląd: stan drzwi i ładunku przychodzi w telemetrii
// (Tel.DrzwiBomb, Tel.DrzwiBombP, Tel.Uzbr). Otwór w poszyciu gondoli wycina samolot.gdshader (w_komorze).
using System;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class SamolotWizual
{
    const string SciezkaKomor = "res://assets/samolot/KOMORY_BOMBOWE.glb";
    const float XKomory = 3.594f;
    public static Mesh? MeshBomby { get; private set; }
    public static Mesh? MeshTorpedy { get; private set; }
    bool saKomory;
    public static float DrzwiPokaz = -1;   // --drzwi_bomb= (zrzuty)
    readonly Node3D?[] komora = new Node3D?[2];
    readonly (Node3D W, Transform3D T0, Vector3 Os, float Kat)[][] drzwiKomor = { Array.Empty<(Node3D, Transform3D, Vector3, float)>(), Array.Empty<(Node3D, Transform3D, Vector3, float)>() };
    readonly MeshInstance3D?[] bombaNaZaczepie = new MeshInstance3D?[4], torpedaNaBelce = new MeshInstance3D?[2];
    /// <summary>Bit bomby w Tel.Uzbr (0 = L zewn., 1 = P zewn., 2 = L wewn., 3 = P wewn.) → zaczep w modelu (dolne; górne na większy ładunek).</summary>
    static readonly string[] zaczepBomby = { "ZACZEP_L_1", "ZACZEP_P_1", "ZACZEP_L_0", "ZACZEP_P_0" };

    readonly Node3D[][] wnetrzeKomory = { Array.Empty<Node3D>(), Array.Empty<Node3D>() };
    readonly bool[] widacKomore = new bool[2];

    void ZbudujKomory()
    {
        if (!ResourceLoader.Exists(SciezkaKomor)) return;
        var zrodlo = GD.Load<PackedScene>(SciezkaKomor).Instantiate<Node3D>();
        ShaderMaterial? poszycie = null;
        foreach (var (m, sm) in materialy) if (m.ResourceName == "MAT_Cowl" && sm.GetShaderParameter("ma_kolor").AsSingle() > 0.5f) poszycie = sm;
        Node3D Wez(string n) => (Node3D)zrodlo.FindChild(n, true, false);
        void Przenies(Node3D w, Node3D cel) { w.Owner = null; w.GetParent().RemoveChild(w); cel.AddChild(w); }
        Mesh bomba = ((MeshInstance3D)Wez("BOMBA_500")).Mesh, torpeda = ((MeshInstance3D)Wez("TORPEDA_MK13")).Mesh;
        for (int i = 0; i < 2; i++)
        {
            string st = i == 0 ? "L" : "P";
            var k = new Node3D { Name = "KOMORY_" + st };
            model.AddChild(k); komora[i] = k;
            Przenies(Wez("KOMORA_" + st), k);
            Przenies(Wez("BELKA_TORP_" + st), k);
            wnetrzeKomory[i] = new[] { k.GetNode<Node3D>("KOMORA_" + st), k.GetNode<Node3D>("BELKA_TORP_" + st) };
            torpedaNaBelce[i] = new MeshInstance3D { Mesh = torpeda, Transform = Wez("ZACZEP_TORP_" + st).Transform };
            k.AddChild(torpedaNaBelce[i]);
            drzwiKomor[i] = new (Node3D, Transform3D, Vector3, float)[2];
            for (int j = 0; j < 2; j++)
            {
                var d = (MeshInstance3D)Wez($"PIV_DRZWI_BOMB_{st}_{(j == 0 ? "WEW" : "ZEW")}");
                var ex = d.GetMeta("extras").AsGodotDictionary();
                var os = ex["axis"].AsFloat32Array(); float kat = Mathf.DegToRad(ex["range_deg"].AsFloat32Array()[1]);
                Przenies(d, k);
                d.SetInstanceShaderParameter("drzwi_komory", 1f);
                d.SetInstanceShaderParameter("poczatek", d.Position);
                if (poszycie != null)
                    for (int s = 0; s < d.Mesh.GetSurfaceCount(); s++)
                        if (d.Mesh.SurfaceGetMaterial(s)?.ResourceName == "MAT_Cowl") d.SetSurfaceOverrideMaterial(s, poszycie);
                drzwiKomor[i][j] = (d, d.Transform, new Vector3(os[0], os[1], os[2]).Normalized(), kat);
            }
        }
        for (int b = 0; b < 4; b++)
        {
            bombaNaZaczepie[b] = new MeshInstance3D { Mesh = bomba, Transform = Wez(zaczepBomby[b]).Transform };
            komora[b % 2]!.AddChild(bombaNaZaczepie[b]);
        }
        zrodlo.Free();
        foreach (var sm in materialy.Values) sm.SetShaderParameter("komory", 1f);
        MeshBomby = bomba; MeshTorpedy = torpeda; saKomory = true;
    }

    public void KomoryAktualizuj(float[]? tel)
    {
        if (!saKomory || tel == null || tel.Length < Tel.Ile) return;
        int uz = (int)tel[Tel.Uzbr];
        for (int i = 0; i < 2; i++)
        {
            komora[i]!.Position = new Vector3(0, UgiecieGondoli(i == 0 ? prL : prR), 0);   // gondola siedzi na uginającym się skrzydle
            float o = DrzwiPokaz >= 0 ? DrzwiPokaz : tel[i == 0 ? Tel.DrzwiBomb : Tel.DrzwiBombP];
            foreach (var (w, t0, os, kat) in drzwiKomor[i]) w.Transform = new Transform3D(new Basis(os, kat * o) * t0.Basis, t0.Origin);
            // przy zamkniętych drzwiach wnętrza komory nie widać: ściany, zaczepy i ładunek bez rysowania i bez cieni
            bool otwarta = widacKomore[i] = o > 0.002f;
            foreach (var w in wnetrzeKomory[i]) w.Visible = otwarta;
            torpedaNaBelce[i]!.Visible = otwarta && (uz & (1 << i)) != 0;
        }
        for (int b = 0; b < 4; b++) bombaNaZaczepie[b]!.Visible = widacKomore[b % 2] && (uz & (4 << b)) != 0;
    }

    float UgiecieGondoli(float[] pr)
    {
        for (int j = 0; j + 1 < xWezla.Length && j + 1 < pr.Length; j++)
            if (XKomory <= xWezla[j + 1])
                return XKomory <= xWezla[j] ? 0 : Mathf.Lerp(pr[j], pr[j + 1], (float)((XKomory - xWezla[j]) / (xWezla[j + 1] - xWezla[j])));
        return 0;
    }
}
