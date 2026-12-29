// Temperatura ciała w grze (od 2026-12-26; liczby i progi w Sim/ZimnoZalogi.cs). Host podaje każdemu graczowi otoczenie: temperaturę kabiny,
// a przy wybitej szybie albo otwartym włazie zimniejsze powietrze, wiatr i wodę (deszcz, chmura, bryzgi). Kto pływał, jest przemoczony.
// Ratunek: odejść od dziury, wyschnąć, nagrzewnica albo gniazdo kombinezonów, koc z koi (R; niosąc koc można okryć zmarzniętego).
// Zgadnięte: osłabienie wiatru za szybą, tempo moczenia, miejsce i skutek koca (złożone koce leżą na łóżkach w modelu).
using System.Collections.Generic;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class Gra
{
    static readonly float[] KocZ = { 8.69f };   // złożone koce na obu łóżkach (LOZKA.glb: KOC_L, KOC_P)
    const float ZasiegKoca = 0.8f;
    const int KocWez = 0, KocOdloz = -1;                 // argument PolKoc; inne = numer gracza, którego okrywam
    const double WiatrZaSzyba = 0.3;                     // część prędkości lotu, która dociera do człowieka przy dużej dziurze
    const double CzasMoczenia = 25;                      // s do przemoczenia przy pełnym przewiewie i ulewie
    const double OkryjPonizej = 35;
    readonly HashSet<long> zmarzl = new();

    double TempZewn() { Atmosfera.Stan(sim.Poz.Y, out _, out _, out double t); return t - 273.15; }
    static Vector3 GlowaGracza(InfoGracza g) => g.Fotel >= 0 && g.Fotel < Fotele.Count ? Fotele[g.Fotel] : g.Poz + new Vector3(0, 1.55f, 0);

    /// <summary>Host: ciepło jednego gracza.</summary>
    void CieploHost(InfoGracza g, double dt)
    {
        var z = g.Zdr;
        double zewn = TempZewn(), ias = sim.IasKt * Jedn.Kt;
        bool swiat = g.Fotel < 0 && PozaSamolotem.KodSwiata(g.Postawa), naZewn = swiat || g.Fotel < 0 && g.Postawa >= PozaSamolotem.KodStoi;
        if (naZewn) z.KrokCiepla(dt, zewn, 5, swiat ? 0 : sys.Zalewanie / 60, false, g.Postawa == PozaSamolotem.KodPlywa);
        else
        {
            var gl = GlowaGracza(g);
            double p = Mathf.Max(kokpit.Przewiew(gl), wiz.Szyby.Przewiew(gl));
            bool grzany = g.Fotel >= 0 && sys.Napiecie > 18 && sys.K.Wl(Kabina.I(g.Fotel == 0 ? "GNIAZDO_L" : g.Fotel == 1 ? "GNIAZDO_P" : "FE_GNIAZDO"));
            double otwarte = System.Math.Min(1, 1.3 * p);
            z.KrokCiepla(dt, sys.TempKabiny + (zewn - sys.TempKabiny) * otwarte, p * WiatrZaSzyba * ias, p * sys.Zalewanie / CzasMoczenia, grzany, false);
        }
        if (z.Cieplo > 36) zmarzl.Remove(g.Id);
        else if (z.Cieplo < 35 && !z.Zabity && zmarzl.Add(g.Id)) siec.WyslijMeldunek($"{g.Nazwa} — {(z.Mokry > 0.4 ? "przemoczony, " : "")}trzęsie się z zimna.");
    }

    static bool PrzyKocach(Vector3 p, float zas)
    {
        foreach (float z in KocZ) if (Mathf.Abs(p.Z - z) < zas && p.Y is > 0.6f and < 2.0f) return true;
        return false;
    }

    InfoGracza? Zmarzniety() => Najblizszy(z => z.Cieplo < OkryjPonizej && !z.Koc && !z.Zabity);

    /// <summary>Każdy u siebie, po ApteczkaLokalna: R przy łóżkach bierze i odkłada koc, z kocem przy zmarzniętym okrywa go.</summary>
    void KocLokalny()
    {
        if (hud.AmunicjaOpis != "" || MojFotel() >= 0 || Zewnatrz || !Sprawny() || postawa.S != PostawaZalogi.Stan.Stoi) return;
        bool koc = MojeZdrowie().Koc, obokKoi = PrzyKocach(ja.Poz, ZasiegKoca); var kto = koc ? Zmarzniety() : null;
        if (kto == null && !obokKoi) return;
        hud.AmunicjaOpis = kto != null ? $"R — okryj kocem: {kto.Nazwa}" : koc ? "R — odłóż koc" : "R — okryj się kocem";
        if (!hud.Pisze && !hud.MenuWidoczne && Input.IsActionJustPressed("km_obsluga")) siec.WyslijPolecenie(Siec.PolKoc, kto != null ? (int)kto.Id : koc ? KocOdloz : KocWez);
    }

    /// <summary>Host.</summary>
    void PolecenieKoca(long kto, int arg)
    {
        if (!siec.Gracze.TryGetValue(kto, out var g) || !g.Sprawny || g.Fotel >= 0) return;
        if (arg is KocWez or KocOdloz)
        {
            if (!PrzyKocach(g.Poz, ZasiegKoca + 0.5f) || g.Zdr.Koc == (arg == KocWez)) return;
            if (arg == KocWez) g.Zdr.WezKoc(); else g.Zdr.Koc = false;
        }
        else
        {
            if (!g.Zdr.Koc || !siec.Gracze.TryGetValue(arg, out var b) || b.Zdr.Koc || b.Zdr.Zabity || !Dosiega(g, b)) return;
            g.Zdr.Koc = false; b.Zdr.WezKoc();
            siec.WyslijMeldunek($"{g.Nazwa} okrywa kocem: {b.Nazwa}.");
        }
        siec.WyslijListe();
    }

    string KomunikatZimna(ZdrowieZalogi z)
    {
        if (z.Cieplo >= 36) return z.Mokry > 0.6 ? "Jesteś przemoczony." : "";
        string rada = z.Koc ? "" : " Odejdź od dziury, weź koc z koi.";
        return $"{(z.Mokry > 0.4 ? "PRZEMOCZONY, " : "")}{(z.Cieplo >= 35 ? "ZIMNO CI" : z.Cieplo >= 32.5 ? "TRZĘSIESZ SIĘ Z ZIMNA" : "WYZIĘBIONY, ZARAZ ZEMDLEJESZ")}: {z.Cieplo:F1}°C.{rada}";
    }

    // ---------------- wygląd ----------------
    static ArrayMesh? siatkaKoca; static StandardMaterial3D? welna;

    /// <summary>Koc zarzucony na ramiona: otwarty z przodu, z fałdami, które rosną ku dołowi. Układ węzła Biodra (przód = −Z).</summary>
    static ArrayMesh SiatkaKoca()
    {
        if (siatkaKoca != null) return siatkaKoca;
        (float Y, float Rx, float Rz)[] p = { (0.53f, 0.105f, 0.100f), (0.505f, 0.18f, 0.135f), (0.455f, 0.265f, 0.165f), (0.34f, 0.295f, 0.19f), (0.16f, 0.295f, 0.205f), (-0.05f, 0.30f, 0.22f), (-0.30f, 0.32f, 0.235f) };
        const int n = 48; const float pol = 2.35f;      // rad od środka pleców w każdą stronę
        var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles); st.SetSmoothGroup(0);
        for (int j = 0; j < p.Length; j++)
            for (int i = 0; i <= n; i++)
            {
                float a = Mathf.Lerp(-pol, pol, i / (float)n), v = j / (float)(p.Length - 1);
                float f = 1 + 0.055f * v * Mathf.Sin(a * 8 + 1.3f * Mathf.Sin(a * 3));
                st.SetUV(new Vector2(i / (float)n * 3, v * 2));
                st.AddVertex(new Vector3(Mathf.Sin(a) * p[j].Rx * f, p[j].Y + 0.012f * Mathf.Sin(a * 5) * v, Mathf.Cos(a) * p[j].Rz * f + 0.01f));
            }
        for (int j = 0; j < p.Length - 1; j++)
            for (int i = 0; i < n; i++)
            {
                int q = j * (n + 1) + i;
                foreach (int k in new[] { q, q + 1, q + n + 1, q + 1, q + n + 2, q + n + 1 }) st.AddIndex(k);
            }
        st.GenerateNormals(); st.GenerateTangents();
        return siatkaKoca = st.Commit();
    }

    void KocWidok()
    {
        foreach (var (id, a) in awatary) KocAwatara(a, siec.Gracze.TryGetValue(id, out var g) && g.Zdr.Koc);
        if (mojAwatar != null) KocAwatara(mojAwatar, MojeZdrowie().Koc);
    }

    static void KocAwatara(Node3D a, bool ma)
    {
        if (a.GetNodeOrNull<Node3D>("Biodra") is not { } bi) return;
        var k = bi.GetNodeOrNull<MeshInstance3D>("Koc");
        if (ma && k == null)
        {
            welna ??= new StandardMaterial3D
            {
                AlbedoColor = new Color(0.27f, 0.30f, 0.21f), Roughness = 1, CullMode = BaseMaterial3D.CullModeEnum.Disabled, NormalEnabled = true, NormalScale = 0.5f,
                NormalTexture = new NoiseTexture2D { Width = 256, Height = 256, Seamless = true, AsNormalMap = true, BumpStrength = 3, Noise = new FastNoiseLite { Frequency = 0.12f, Seed = 5 } },
            };
            k = new MeshInstance3D { Name = "Koc", Mesh = SiatkaKoca(), MaterialOverride = welna };
            bi.AddChild(k);
        }
        if (k != null) k.Visible = ma;
    }
}
