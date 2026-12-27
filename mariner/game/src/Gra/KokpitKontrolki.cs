// Kontrolki przy wskaźnikach: mrugające światełko na obrzeżu zegara, którego wskazanie wyszło poza zakres (żółte = uwaga, czerwone = alarm).
// UŁATWIENIE GRY, nie sprzęt z PBM-3D (patrz Sim/Alarmy.cs) — dlatego zgaszonych nie widać i model kabiny zostaje bez zmian.
// Ustawienia > Komfort i napisy: „Kontrolki przy wskaźnikach”. Świecą jak lampki, czyli tylko gdy na szynie jest prąd.
using System;
using System.Collections.Generic;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class Kokpit
{
    sealed class Kontrolka { public Alarm A; public Node3D Wezel = null!; public StandardMaterial3D Oko = null!, Blask = null!; }
    readonly List<Kontrolka> kontrolki = new();

    // alarm → wskazówka zegara (druga = druga oś zegara podwójnego), strona obrzeża (−1 lewa, 1 prawa, 0 środek góry)
    static readonly (Alarm A, string Piv, string Piv2, float Strona)[] MiejscaKontrolek =
    {
        (Alarm.GlowiceL, "PIV_FE_INST_1a_needle_L", "PIV_FE_INST_1a_needle_R", -1), (Alarm.GlowiceP, "PIV_FE_INST_1a_needle_L", "PIV_FE_INST_1a_needle_R", 1),
        (Alarm.OlejCisnL, "PIV_FE_INST_2_needle_1", "", -1), (Alarm.OlejCisnP, "PIV_FE_INST_2_needle_1", "", 1),
        (Alarm.LadowanieL, "PIV_FE_INST_3_needle_1", "", -1), (Alarm.LadowanieP, "PIV_FE_INST_3_needle_1", "", 1),
        (Alarm.OlejTempL, "PIV_FE_INST_5_needle_1", "", 0), (Alarm.OlejTempP, "PIV_FE_INST_18_needle_1", "", 0),
        (Alarm.ObrotyL, "PIV_FE_INST_6_needle_1", "", -1), (Alarm.ObrotyP, "PIV_FE_INST_6_needle_1", "", 1),
        (Alarm.PaliwoCisnL, "PIV_FE_INST_16_needle_1", "", -1), (Alarm.PaliwoCisnP, "PIV_FE_INST_16_needle_1", "", 1),
        (Alarm.PradnicaL, "NEEDLE_EL3D_08", "", 0), (Alarm.PradnicaP, "NEEDLE_EL3D_25", "", 0), (Alarm.Prad, "NEEDLE_EL3D_23", "", 0),
        // tablica pilotów
        (Alarm.LadowanieL, "PIV_NEEDLE_07_a", "", -1), (Alarm.LadowanieP, "PIV_NEEDLE_07_a", "", 1),
        (Alarm.ObrotyL, "PIV_NEEDLE_08_a", "", 0), (Alarm.ObrotyP, "PIV_NEEDLE_08_b", "", 0),
        (Alarm.Predkosc, "PIV_NEEDLE_01", "", 0), (Alarm.Predkosc, "PIV_NEEDLE_12", "", 0), (Alarm.Podcisnienie, "PIV_NEEDLE_10", "", 0),
    };

    // Tablice mechanika (układ GPT, wspólny z mechanik_gpt.py): początek ramy w układzie modelu, c/s = cos/sin obrotu, lampki (u w prawo od operatora, v w górę).
    // Rama F27 i lista jej lampek są przepisane ze skryptu (lampa_oslonieta); zmiana tam = zmiana tutaj. Głębokość płyty N0 = 0,005.
    sealed record PanelLampek(Vector3 O, float C, float S, (float U, float V)[] Lampki)
    {
        public Vector3 DirU => new(-C, 0, -S);
        public Vector3 DirN => new(S, 0, -C);
    }
    const float GlebiaPlyty = 0.005f;
    static readonly PanelLampek PanelTablica27 = new(new Vector3(0.132f, 3.35f, 6.86f), 0.86603f, 0.5f, new[]
    {
        (-.0341f, .2519f), (.0327f, .2519f), (-.0341f, .1817f), (.0327f, .1817f), (-.0473f, .0608f), (.0438f, .0608f),
        (-.0500f, -.0365f), (.0500f, -.0365f), (-.0306f, -.2449f), (.0299f, -.2449f),
    });
    // tablica elektryczna (tools/models/tablica_el3d.py): u = x − 152 mm, v = −y rysunku tablicy, soczewki pod daszkami nad zegarami
    static readonly PanelLampek PanelTablicaEl = new(new Vector3(0.4165f, 3.660f, 6.945226f), 0.98769f, 0.15643f, new[]
    {
        (-.095f, -.0265f), (.095f, -.0265f), (-.080f, -.095f), (0f, -.094f), (.079f, -.095f), (-.053f, -.207f), (.054f, -.207f),
    });

    /// <summary>Lampka tablicy mechanika najbliższa zegarowi (po stronie L/P, gdy da się); null = nie ta tablica.</summary>
    static (Vector3 Pos, Basis B)? LampkaTablicy(string piv, Vector3 srodek, int strona)
    {
        var pn = piv.Contains("EL3D") ? PanelTablicaEl : PanelTablica27;
        var d = srodek - pn.O; float u0 = d.Dot(pn.DirU), v0 = d.Y;
        if (Mathf.Abs(d.Dot(pn.DirN)) > 0.03f) return null;   // pivot nie leży na tej tablicy
        bool bokTylkoP27 = pn == PanelTablica27 && strona != 0;
        float best = float.MaxValue; (float U, float V) wyb = default;
        foreach (var l in pn.Lampki)
        {
            float kara = bokTylkoP27 && Math.Sign(l.U) != strona ? 1000f : 0f;
            float dd = (l.U - u0) * (l.U - u0) + (l.V - v0) * (l.V - v0) + kara;
            if (dd < best) { best = dd; wyb = l; }
        }
        // soczewka lampki w STATION_FE.glb leży dokładnie w (u, v) lampki, o 3,5 mm przed płytą — sprawdzone na siatce modelu
        var pos = pn.O + pn.DirN * (GlebiaPlyty + 0.0035f) + pn.DirU * wyb.U + Vector3.Up * wyb.V;
        return (pos, new Basis(pn.DirU, Vector3.Up, pn.DirN));
    }

    void ZbudujKontrolki()
    {
        var gr = new Gradient(); gr.SetColor(0, new Color(1, 1, 1, 0.45f)); gr.SetColor(1, new Color(1, 1, 1, 0));
        var plama = new GradientTexture2D { Gradient = gr, Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new Vector2(0.5f, 0.5f), FillTo = new Vector2(1f, 0.5f), Width = 32, Height = 32 };
        foreach (var (a, piv, piv2, strona) in MiejscaKontrolek)
        {
            if (!wezly.TryGetValue(piv, out var n)) { GD.PrintErr("Kontrolki: brak " + piv); continue; }
            bool fe = piv.StartsWith("PIV_FE_") || piv.Contains("EL3D");
            var t = t0[piv];
            var srodek = piv2 != "" && t0.TryGetValue(piv2, out var tb) ? (t.Origin + tb.Origin) / 2 : t.Origin;
            // tarcze mechanika patrzą na −Z, pilotów na +Z (WskFE i Wsk): „przód” to kierunek do oczu
            float przod = fe ? -1 : 1, r = fe ? 0.0295f : 0.037f;
            var b = t.Basis.Orthonormalized();
            var kat = strona * Mathf.Pi / 4;
            var tr = new Transform3D(b, srodek + b * new Vector3(Mathf.Sin(kat) * r * przod, Mathf.Cos(kat) * r, 0.006f * przod));
            // tablice mechanika mają własne lampki: światło ma stać na ich soczewce, a nie na obrzeżu zegara
            if (fe)
            {
                string nm = a.ToString();
                int bok = nm.EndsWith("L") ? -1 : nm.EndsWith("P") ? 1 : 0;
                if (LampkaTablicy(piv, srodek, bok) is { } lt) { tr = new Transform3D(lt.B, lt.Pos); przod = 1; }
            }
            var w = new Node3D { Name = $"KONTROLKA_{a}", Visible = false, Transform = tr };
            n.GetParent().AddChild(w);
            StandardMaterial3D M(bool blask) => new()
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, CullMode = BaseMaterial3D.CullModeEnum.Disabled,
                Transparency = blask ? BaseMaterial3D.TransparencyEnum.Alpha : BaseMaterial3D.TransparencyEnum.Disabled,
                BlendMode = blask ? BaseMaterial3D.BlendModeEnum.Add : BaseMaterial3D.BlendModeEnum.Mix, AlbedoTexture = blask ? plama : null,
            };
            var k = new Kontrolka { A = a, Wezel = w, Oko = M(false), Blask = M(true) };
            w.AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.0036f, Height = 0.0072f, RadialSegments = 14, Rings = 7 }, MaterialOverride = k.Oko, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
            w.AddChild(new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(0.030f, 0.030f) }, MaterialOverride = k.Blask, Position = new Vector3(0, 0, 0.004f * przod), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
            kontrolki.Add(k);
        }
    }

    /// <summary>Po PokazPrzyrzady: kontrolki wg stanu alarmów (null = wyłączone w ustawieniach albo na czystym ekranie).</summary>
    public void PokazKontrolki(Alarmy? st, bool prad, double czas)
    {
        float t1 = 1f / Mathf.Sqrt(Math.Max(1f, Adaptacja));   // nocą, przy podbitej ekspozycji, słabiej (jak lampy kabiny)
        foreach (var k in kontrolki)
        {
            var p = st != null && prad ? st[k.A] : PoziomAlarmu.Brak;
            k.Wezel.Visible = p >= PoziomAlarmu.Uwaga;
            if (!k.Wezel.Visible) continue;
            float j = IkonyAlarmow.Miganie(p, st!.Trwa(k.A), czas) * t1;
            var c = p == PoziomAlarmu.Alarm ? new Color(1f, 0.10f, 0.05f) : new Color(1f, 0.58f, 0.08f);   // głębsze niż na ikonach: w świetle dnia bledną
            k.Oko.AlbedoColor = new Color(c.R * j, c.G * j, c.B * j);
            k.Blask.AlbedoColor = new Color(c.R * j, c.G * j, c.B * j);
        }
    }
}
