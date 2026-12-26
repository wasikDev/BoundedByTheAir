// Laguna przy bazie na Darrit: niszczyciele na kotwicy i PBM-y na bojach (assets/flota, budowa: tools/models/flota). Tylko wygląd:
// stoją dziobem do wiatru, kołyszą się na fali, nie biorą udziału w misji. Dziecko BazaWizual, więc położenia są w układzie bazy.
using System;
using System.Collections.Generic;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class FlotaWizual : Node3D
{
    const string Kat = "res://assets/flota/";
    const float ZanurzPbm = 1.25f;                                          // m, stępka pod wodą przy 50 000 lb (test „spoczynek”)
    const double DlDd = 114.8, SzerDd = 12.1;
    // miejsca zgadnięte: głęboka laguna na zachód od mola, z dala od startu (ponad 1 km) i od tendera; (x, z) to boja albo kotwica = dziób
    static readonly (float X, float Z, float Odchyl)[] MiejscaPbm = { (-114, 146, 0), (-235, 95, 4), (-275, 215, -3), (-150, 300, 2), (-390, 135, -5) };
    static readonly (float X, float Z, float Odchyl, bool M21)[] MiejscaDd = { (-560, -10, 3, false), (-760, 330, -2, true), (-430, 560, 1, false), (-1150, 120, -4, false) };

    readonly List<(Node3D W, W3 Poz, float Odchyl, float Faza)> pbm = new(), dd = new();
    readonly List<Node3D> boje = new();
    float kursWiatru = float.NaN;

    /// <summary>Samolot naszej załogi na najbliższej boi: widać go, dopóki gracz jest na lądzie (potem jest już w tym prawdziwym).</summary>
    public bool Nasz = true;

    public override void _Ready()
    {
        if (!BazaLadowa.Jest || !ResourceLoader.Exists(Kat + "PBM_BOJA.glb") || !ResourceLoader.Exists(Kat + "NISZCZYCIEL.glb")) return;
        var samolot = Siatka("PBM_BOJA.glb", "PBM", MaterialPbm); var farba = BazaWizual.Material("farba");
        foreach (var (x, z, o) in MiejscaPbm)
        {
            pbm.Add((Postaw(samolot, 7000), new W3(x, 0, z), o, x * 0.7f));
            boje.Add(Postaw(Siatka("NISZCZYCIEL.glb", "BOJA", _ => farba), 1500));
        }
        foreach (var (x, z, o, m21) in MiejscaDd) dd.Add((Postaw(Siatka("NISZCZYCIEL.glb", m21 ? "DD_M21" : "DD_M22", _ => farba), 20000), new W3(x, 0, z), o, x * 0.3f));
    }

    static readonly Dictionary<string, Mesh> siatki = new();

    static Mesh Siatka(string plik, string wezel, Func<string, Material> mat)
    {
        if (siatki.TryGetValue(wezel, out var s)) return s;
        var w = GD.Load<PackedScene>(Kat + plik).Instantiate<Node3D>();
        s = (Mesh)((MeshInstance3D)w.FindChild(wezel, true, false)).Mesh.Duplicate();
        for (int i = 0; i < s.GetSurfaceCount(); i++) s.SurfaceSetMaterial(i, mat(s.SurfaceGetMaterial(i)?.ResourceName ?? ""));
        w.Free(); return siatki[wezel] = s;
    }

    Node3D Postaw(Mesh m, float zasieg) { var mi = new MeshInstance3D { Mesh = m, VisibilityRangeEnd = zasieg }; AddChild(mi); return mi; }

    /// <summary>Te same tekstury co samolot gracza (już w pamięci); drobiazgi mają barwę w wierzchołkach.</summary>
    static Material MaterialPbm(string n)
    {
        n = n.Replace("M_", "");
        if (n == "szklo") return new StandardMaterial3D { AlbedoColor = new Color(0.04f, 0.055f, 0.06f), Roughness = 0.1f, MetallicSpecular = 0.8f };
        if (n == "farba") return new StandardMaterial3D { VertexColorUseAsAlbedo = true, Roughness = 0.6f };
        string t = "res://assets/samolot/PBM3D_gra_PBM_RC5C_" + n;
        return new OrmMaterial3D { AlbedoTexture = GD.Load<Texture2D>(t + "_BaseColor.jpg"), OrmTexture = GD.Load<Texture2D>(t + "_ORM.jpg"), NormalEnabled = true, VertexColorUseAsAlbedo = true, NormalTexture = GD.Load<Texture2D>(t + "_Normal.jpg"),
            TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic };
    }

    /// <summary>Co klatkę, gdy kamera jest w zasięgu wzroku od bazy.</summary>
    public void Aktualizuj(double czasFal, double czas, float dt)
    {
        if (pbm.Count == 0) return;
        float cel = (float)Pogoda.WiatrZ;
        // zmiana wiatru obraca je powoli wokół boi (0,5°/s)
        kursWiatru = float.IsNaN(kursWiatru) ? cel : kursWiatru + Mathf.Clamp(Mathf.Wrap(cel - kursWiatru, -180, 180), -0.5f * dt, 0.5f * dt);
        for (int i = 0; i < pbm.Count; i++)
        {
            var (w, p, odch, faza) = pbm[i];
            w.Visible = i > 0 || Nasz;
            Ustaw(w, p, odch + 3 * Mathf.Sin((float)czas * 0.05f + faza), 20, 5, 0.8f, -ZanurzPbm, czasFal);
            var b = p + BazaLadowa.Poczatek; boje[i].Position = new Vector3((float)p.X, (float)Ocean.Wysokosc(b.X, b.Z, czasFal), (float)p.Z);
        }
        foreach (var (w, p, odch, faza) in dd)
        {
            Ustaw(w, p, odch + 1.5f * Mathf.Sin((float)czas * 0.02f + faza), 90, 10, 0.35f, 0, czasFal);
            w.RotateObjectLocal(Vector3.Back, 0.008f * Mathf.Sin((float)czas * 0.55f + faza));
        }
    }

    /// <summary>Położenie z fali pod dziobem, rufą i burtami; ulega = jaka część nachylenia fali przechodzi na kadłub.</summary>
    void Ustaw(Node3D w, W3 p, float odchyl, double dl, double pol, float ulega, float dol, double czasFal)
    {
        double k = (kursWiatru + odchyl) * Jedn.Deg, dx = Math.Sin(k), dz = -Math.Cos(k); var s = p + BazaLadowa.Poczatek;
        double H(double tyl, double bok) => Ocean.Wysokosc(s.X - dx * tyl - dz * bok, s.Z - dz * tyl + dx * bok, czasFal);
        double h0 = H(dl * 0.1, 0), h1 = H(dl, 0), h2 = H(dl * 0.5, pol), h3 = H(dl * 0.5, -pol);
        float poch = (float)Math.Atan((h0 - h1) / (dl * 0.9)) * ulega, prze = (float)Math.Atan((h2 - h3) / (2 * pol)) * ulega * 0.5f;
        var b = new Basis(Vector3.Up, (float)-k) * new Basis(Vector3.Right, poch) * new Basis(Vector3.Back, prze);
        w.Transform = new Transform3D(b, new Vector3((float)p.X, dol + (float)(h0 + h1) / 2 * ulega + (float)dl * 0.5f * Mathf.Sin(poch), (float)p.Z));
    }

    /// <summary>Czy punkt świata leży w kadłubie któregoś niszczyciela (iskry zamiast rozbryzgu).</summary>
    public bool Trafiony(W3 q)
    {
        if (dd.Count == 0 || q.Y > 14 || q.Y < -2.5) return false;
        foreach (var (_, p, odch, _) in dd)
        {
            var s = p + BazaLadowa.Poczatek; double x = q.X - s.X, z = q.Z - s.Z; if (x * x + z * z > DlDd * DlDd) continue;
            double k = (kursWiatru + odch) * Jedn.Deg, tyl = -x * Math.Sin(k) + z * Math.Cos(k), bok = x * Math.Cos(k) + z * Math.Sin(k);
            if (tyl > 0 && tyl < DlDd && Math.Abs(bok) < SzerDd / 2 * Math.Min(1, 0.1 + tyl / 30) && q.Y < (tyl is > 22 and < 95 ? 14 : 6)) return true;
        }
        return false;
    }
}
