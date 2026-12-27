// Przesuwne szybki boczne pilotów, włazy w dachu kabiny i włazy dziobu (assets/samolot/WLAZY.glb, tools/models/wlazy.py): ruch,
// miejsca kliknięcia i to, jak mocno słychać świat przez otwory. Stan: Sim/Wlazy.cs. Klapy burtowe H03 rusza Gra.AktualizujBron.
using System;
using System.Collections.Generic;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class Kokpit
{
    const string SciezkaWlazow = "res://assets/samolot/WLAZY.glb";
    // zawiasy i przesuw szybek wypisuje wlazy.py; prawa strona, lewa = odbicie w x
    static readonly Vector3 OdsunSzybki = new(-0.0248f, -0.012f, 0.0047f), PrzesuwSzybki = new(0.0646f, -0.042f, 0.4047f),
        Os62 = new(0.2164f, -0.153f, 0.9642f), OsDziob = new(0.0225f, 0.9997f, 0f);
    const float Kat62 = 105, KatDziob = 115;

    static readonly Dictionary<string, (Ruch[] Ruchy, string Kotwica, float R)> WizWlaz = new();
    readonly List<(int Idx, Node3D N, Vector3 P0, float Zn, int Rodzaj)> wlazy = new();   // rodzaj: 0 szybka, 1 dach, 2 dziób
    readonly float[] otwarcie = new float[Wlazy.Def.Length];
    int[] iWl = Array.Empty<int>();

    /// <summary>Przed Zbieraj: siatki, materiały wspólne z kadłubem i oszkleniem, kotwice uchwytów.</summary>
    void WczytajWlazy()
    {
        iWl = Array.ConvertAll(Wlazy.Def, w => Kabina.I(w.Id));
        if (!ResourceLoader.Exists(SciezkaWlazow)) { GD.PrintErr("Kokpit: brak " + SciezkaWlazow); return; }
        var n = GD.Load<PackedScene>(SciezkaWlazow).Instantiate<Node3D>();
        n.Name = "WLAZY";
        AddChild(n);
        foreach (var (st, zn) in new[] { ("L", -1f), ("P", 1f) })
        {
            Czesc("SZYBKA_" + st, "PIV_SZYBKA_" + st, 0, new Vector3(0.887f * zn, 3.515f, 3.264f), 0.07f);
            Czesc("WLAZ_62_" + st, "PIV_WLAZ_62_" + st, 1, new Vector3(0.073f * zn, 4.181f, 3.61f), 0.09f);
            Czesc("WLAZ_DZIOB_" + st, "PIV_WLAZ_DZIOB_" + st, 2, new Vector3(0.94f * zn, 1.92f, 1.945f), 0.20f);
            var burta = new Node3D { Name = "WL_UCHWYT_WLAZ_BURTA_" + st, Position = new Vector3(1.12f * zn, 2.18f, 13.95f) };   // gałka H03 (ze zrzutu usera 25.12: z ok. 13,9, h ok. 2,18); do 25.12 kotwica stała 0,2 m obok gałki i klik nie trafiał
            n.AddChild(burta);
            WizWlaz["WLAZ_BURTA_" + st] = (Array.Empty<Ruch>(), burta.Name, 0.22f);

            void Czesc(string id, string wezel, int rodzaj, Vector3 uchwyt, float r)
            {
                if (n.FindChild(wezel, true, false) is not Node3D w) { GD.PrintErr("Kokpit: brak węzła " + wezel); return; }
                var u = new Node3D { Name = "WL_UCHWYT_" + id, Position = uchwyt - w.Position };
                w.AddChild(u);
                WizWlaz[id] = (Array.Empty<Ruch>(), u.Name, r);
                wlazy.Add((Kabina.I(id), w, w.Position, zn, rodzaj));
            }
        }
    }

    /// <summary>Po PoprawMaterial: farba kadłuba i szkło z SamolotWizual; skrzydła włazów dziobu rzucają cień (otwór w poszyciu jest zawsze).</summary>
    void MaterialyWlazow()
    {
        if (GetNodeOrNull("WLAZY") is not { } n) return;
        foreach (var mi in Siatki(n))
        {
            for (int s = 0; s < mi.Mesh.GetSurfaceCount(); s++)
                switch (mi.Mesh.SurfaceGetMaterial(s))
                {
                    case { ResourceName: "MAT_Hull" }: if (SamolotWizual.MatKadluba is { } mk) mi.SetSurfaceOverrideMaterial(s, mk); break;
                    case { ResourceName: "WL_szklo" }: mi.SetSurfaceOverrideMaterial(s, SamolotWizual.MatSzyby); break;
                    case BaseMaterial3D b:
                        b.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
                        // okucia z RC5D.3 mają barwy w wierzchołkach; import nie zawsze to włącza i płytki wychodziły białe
                        if (b.ResourceName.StartsWith("DETAL_")) b.VertexColorUseAsAlbedo = true;
                        break;
                }
            if (mi.Name.ToString().Contains("DZIOB")) mi.CastShadow = GeometryInstance3D.ShadowCastingSetting.On;
        }
    }

    /// <summary>Płynny ruch do stanu z kabiny (szybka ok. 0,6 s, włazy ok. 1 s — ocena).</summary>
    public void RuszWlazy(StanKabiny k, float dt)
    {
        for (int i = 0; i < iWl.Length; i++) otwarcie[i] = Mathf.MoveToward(otwarcie[i], k.Poz(iWl[i]), dt * (i < 2 ? 1.7f : 1f));
        foreach (var (idx, n, p0, zn, rodzaj) in wlazy)
        {
            float t = otwarcie[Array.IndexOf(iWl, idx)], u = Mathf.SmoothStep(0, 1, t);
            Vector3 S(Vector3 v) => new(v.X * zn, v.Y, v.Z);
            if (rodzaj == 0)
            {   // najpierw odsuwa się od ramy do środka, potem jedzie do tyłu
                float a = Mathf.Min(1, u * 8);
                n.Position = p0 + S(OdsunSzybki) * a + S(PrzesuwSzybki - OdsunSzybki) * u;
            }
            else if (rodzaj == 1) n.Basis = new Basis(S(new Vector3(Os62.X, Os62.Y, Os62.Z)).Normalized(), Mathf.DegToRad(-zn * Kat62 * u));
            else n.Basis = new Basis(S(OsDziob).Normalized(), Mathf.DegToRad(zn * KatDziob * u));
        }
    }

    /// <summary>Otwarta pokrywa odchyla się na zewnątrz razem z klamką: wtedy łapie się ją od środka, przy framudze. Null = zwykły uchwyt.</summary>
    Vector3? UchwytOtwartego(int idx)
    {
        int i = Array.IndexOf(iWl, idx);
        if (i < 2 || otwarcie[i] < 0.5f) return null;
        float zn = Wlazy.Def[i].Poz.X < 0 ? -1 : 1;
        return i < 4 ? new Vector3(0.10f * zn, 4.08f, 3.61f) : i < 6 ? new Vector3(0.88f * zn, 1.92f, 2.02f) : new Vector3(1.08f * zn, 2.18f, 13.95f);
    }

    /// <summary>0..1: jak mocno słychać zewnątrz w punkcie (układ modelu): najbliższy otwarty otwór, zanika na ok. 2,5 m (ocena).</summary>
    public float Przewiew(Vector3 glowa)
    {
        float m = 0;
        for (int i = 0; i < iWl.Length; i++)
        {
            var p = Wlazy.Def[i].Poz;
            float r = glowa.DistanceTo(new Vector3((float)p.X, (float)p.Y, (float)p.Z));
            m = Mathf.Max(m, otwarcie[i] * (i < 2 ? 0.7f : 1f) * Mathf.Clamp(1.2f - r / 2.5f, 0, 1));
        }
        return m;
    }
}
