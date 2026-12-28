// Żółte i czerwone strefy namalowane na tarczach zegarów mechanika (prośba usera 2026-12-23): od razu widać, które wskazanie jest złe.
// Granice: Sim/Alarmy.cs (Granice), te same co dla kontrolek i zawieszek. Skale tablicy zegarów: SkaleZeg w KokpitMechanik.cs.
using System;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class Kokpit
{
    static readonly Color FarbaZolta = new(0.86f, 0.60f, 0.05f), FarbaCzerwona = new(0.72f, 0.07f, 0.04f);

    /// <summary>Zegar: wskazówka wyznaczająca środek, skala (wartości i kąty jak we WskFE), promień wewnętrzny i zewnętrzny paska w m, strefy.</summary>
    sealed record Tarcza(string Piv, double V0, double V1, float K0, float K1, float R0, float R1, params (double Od, double Do, bool Czerwona)[] Strefy);

    static readonly Tarcza[] TarczeStref =
    {
        Glowice("GORA", "L"), Glowice("GORA", "R"), Glowice("LEWY", "L"), Glowice("LEWY", "R"), Glowice("PRAWY", "L"), Glowice("PRAWY", "R"),
        Zeg("22_L", 0.0184f, 0.0202f, (0, Granice.OlejCisnAlarm, true), (Granice.OlejCisnAlarm, Granice.OlejCisnUwaga, false), (Granice.OlejCisnGesty, 200, false)),
        Zeg("03_L", 0.0179f, 0.0197f, (Granice.LadowanieUwaga, Granice.LadowanieAlarm, false), (Granice.LadowanieAlarm, 75, true)),
        // obrotomierze: strefa pod krótką wskazówką tysięcy, bo długa robi pełny obrót co 1000
        Zeg("02_2", 0.0088f, 0.0106f, (Granice.ObrotyUwaga, Granice.ObrotyAlarm, false), (Granice.ObrotyAlarm, 3500, true)),
        Zeg("17_2", 0.0085f, 0.0102f, (Granice.ObrotyUwaga, Granice.ObrotyAlarm, false), (Granice.ObrotyAlarm, 3500, true)),
        Zeg("19_L", 0.0184f, 0.0202f, (0, Granice.PaliwoCisnAlarm, true), (Granice.PaliwoCisnAlarm, Granice.PaliwoCisnUwaga, false)),
        OlejTemp("05_1"), OlejTemp("20_1"),
        Zeg("27_1", 0.0138f, 0.0152f, (0, Granice.ApuOlejMin, true)),
        new("NEEDLE_EL3D_23", 0, 30, -45, 45, 0.0122f, 0.0142f, (0, Granice.NapiecieAlarm, true), (Granice.NapiecieAlarm, Granice.NapiecieUwaga, false)),
    };

    static Tarcza Zeg(string igla, float r0, float r1, params (double, double, bool)[] strefy)
    { var (v0, v1, k0, k1) = SkaleZeg[KluczSkali(igla)]; return new("NEEDLE_ZEG3D_" + igla, v0, v1, k0, k1, r0, r1, strefy); }
    static Tarcza Glowice(string nr, string s) => Zeg($"01_{nr}_{s}", 0.0115f, 0.0127f, (Granice.GlowiceUwaga, Granice.GlowiceAlarm, false), (Granice.GlowiceAlarm, 350, true));
    static Tarcza OlejTemp(string igla) => Zeg(igla, 0.0123f, 0.0138f, (0, Granice.OlejTempZimny, false), (Granice.OlejTempUwaga, Granice.OlejTempAlarm, false), (Granice.OlejTempAlarm, 120, true));

    void ZbudujStrefy()
    {
        StandardMaterial3D Farba(Color c) => new() { AlbedoColor = c, Roughness = 0.8f, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
        StandardMaterial3D zolta = Farba(FarbaZolta), czerwona = Farba(FarbaCzerwona);
        foreach (var z in TarczeStref)
        {
            if (!wezly.TryGetValue(z.Piv, out var n)) { GD.PrintErr("Strefy: brak " + z.Piv); continue; }
            var t = t0[z.Piv];
            foreach (var (od, dok, czer) in z.Strefy)
                n.GetParent().AddChild(new MeshInstance3D
                {
                    Name = $"STREFA_{z.Piv}_{od:0}", CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, MaterialOverride = czer ? czerwona : zolta,
                    Mesh = Pasek(Skala((float)od, (float)z.V0, (float)z.V1, z.K0, z.K1), Skala((float)dok, (float)z.V0, (float)z.V1, z.K0, z.K1), z.R0, z.R1),
                    Transform = new Transform3D(t.Basis.Orthonormalized(), t.Origin),
                });
        }
    }

    /// <summary>Wycinek pierścienia między kątami (stopnie od godz. 12, zgodnie z zegarem dla patrzącego); tarcze mechanika patrzą na −Z.</summary>
    static ArrayMesh Pasek(float k0, float k1, float r0, float r1)
    {
        const float z = 0.0003f;   // tuż za wskazówką
        if (k0 > k1) (k0, k1) = (k1, k0);   // stały kierunek nawijania, inaczej pasek jest oświetlony od tyłu
        int ile = Math.Max(2, (int)(Mathf.Abs(k1 - k0) / 4) + 1);
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.TriangleStrip);
        st.SetNormal(new Vector3(0, 0, -1));
        for (int i = 0; i <= ile; i++)
        {
            float a = Mathf.DegToRad(Mathf.Lerp(k0, k1, i / (float)ile));
            var d = new Vector3(-Mathf.Sin(a), Mathf.Cos(a), 0);
            st.AddVertex(d * r0 + new Vector3(0, 0, z)); st.AddVertex(d * r1 + new Vector3(0, 0, z));
        }
        return st.Commit();
    }
}
