// Wieżyczka grzbietowa (Martin 250CH-1) z modelu GPT z 30.12.2026: assets/stanowiska/WIEZ_DORSAL.glb (tools/models/wiezyczka_grzbietowa.py).
// Kopuła, szkło i kołyski zastępują siatki WIEZ_DORSAL_* z PBM3D_gra.glb, więc obrót, dziury, pęknięcia i krople działają jak dotąd.
// Kosz z fotelem i rękojeści dokłada Kokpit (KokpitWieze.cs). Tu są jeszcze ruchome przesłony szczelin i giętkie rynny taśm (według kodu GPT).
using Godot;

namespace Mariner.Gra;

public sealed class WiezyczkaGrzbietowa
{
    public const string Sciezka = "res://assets/stanowiska/WIEZ_DORSAL.glb";
    static PackedScene? wzor;

    public static bool Jest => ResourceLoader.Exists(Sciezka);

    /// <summary>Podane węzły modelu, wyjęte z pliku i gotowe do zawieszenia.</summary>
    static Node3D[] Wez(params string[] nazwy)
    {
        var n = (wzor ??= GD.Load<PackedScene>(Sciezka)).Instantiate<Node3D>();
        var w = new Node3D[nazwy.Length];
        for (int i = 0; i < w.Length; i++)
        {
            w[i] = (Node3D)n.FindChild(nazwy[i], true, false);
            w[i].GetParent().RemoveChild(w[i]);
            BezWlasciciela(w[i]);
        }
        n.Free();
        return w;
    }
    static void BezWlasciciela(Node n) { n.Owner = null; foreach (var c in n.GetChildren()) BezWlasciciela(c); }

    /// <summary>Przed zamianą materiałów płatowca: nowe siatki w starych węzłach i nieruchomy kołnierz na dachu.</summary>
    public static void Podmien(Node3D model)
    {
        if (!Jest) { GD.PrintErr("Wieżyczka grzbietowa: brak " + Sciezka); return; }
        var nazwy = new[] { "WIEZ_DORSAL_AZ", "SZYBY_WIEZ_DORSAL_AZ", "WIEZ_DORSAL_EL", "GNIAZDO_GRZBIET" };
        var nowe = Wez(nazwy);
        for (int i = 0; i < 3; i++)
        {
            var nowa = (MeshInstance3D)nowe[i];
            WiezyczkaDziobowa.Farby(nowa.Mesh);
            if (model.FindChild(nazwy[i], true, false) is MeshInstance3D stara) stara.Mesh = nowa.Mesh;
            else GD.PrintErr("Wieżyczka grzbietowa: brak " + nazwy[i]);
            nowa.Free();
        }
        var gniazdo = (MeshInstance3D)nowe[3];
        WiezyczkaDziobowa.Farby(gniazdo.Mesh);
        model.AddChild(gniazdo);
        if (model.FindChild(nazwy[0], true, false) is Node3D az) gniazdo.Position = az.Position;
    }

    /// <summary>Części jadące z lufami, bez płyt i zaworu: wspornik przyrządów i rękojeści.</summary>
    public static Node3D[] CzesciLuf() => Wez("GRZBIET_MOST", "PIV_WZ_DORSAL_REKOJESCI");
    /// <summary>Części obracane tylko w azymucie: kosz z ramionami i skrzynkami oraz fotel.</summary>
    public static (Node3D Kosz, Node3D Fotel) Kosz() => Wez("GRZBIET_KOSZ", "GRZBIET_SIEDZISKO") is var w ? (w[0], w[1]) : default;

    // ---------------- strzelec ----------------
    /// <summary>Podniesienie luf (Gra.AktualizujBron): za nim idą dłonie strzelca.</summary>
    public static float El;
    /// <summary>Biodra strzelca za osią obrotu [m]: plecy dotykają oparcia, a dłonie mieszczą się na rękojeściach (dawniej 0,05). Zgadnięte.</summary>
    public const float BiodraZaOsia = 0.11f;
    /// <summary>Odchylenie tułowia do tyłu [rad], zgadnięte.</summary>
    public const float Pochyl = -0.12f;
    const float OsNadBiodrami = 4.60f - 3.971f;   // oś luf nad biodrami siedzącego (SEAT_turret_dorsal + 0,78 − 0,67)

    /// <summary>Nadgarstek na rękojeści, względem bioder; środek chwytu w modelu (±0,155; −0,332; 0,049) od osi luf, nadgarstek 5 cm za nim.</summary>
    public static Vector3 Dlon(float zn) =>
        new Basis(Vector3.Right, El) * new Vector3(zn * 0.155f, -0.31f, 0.10f) + new Vector3(0, OsNadBiodrami, -BiodraZaOsia);

    // ---------------- przesłony i rynny ----------------
    const int NaPas = 24, NaRynne = 20;
    readonly MultiMesh przeslony, rynny;
    float poprz = float.NaN;

    /// <summary>az: węzeł kopuły; osLuf: oś podnoszenia w jego układzie.</summary>
    public WiezyczkaGrzbietowa(Node3D az, Vector3 osLuf)
    {
        przeslony = Segmenty("PRZESLONY_GRZBIET", new Color(0.12f, 0.18f, 0.23f), 0, 4 * NaPas);   // farba grzbietu kadłuba
        rynny = Segmenty("RYNNY_GRZBIET", new Color(0.31f, 0.34f, 0.30f), 0.54f, 2 * NaRynne);
        Ustaw(0);

        MultiMesh Segmenty(string nazwa, Color barwa, float metal, int ile)
        {
            var mm = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, InstanceCount = ile,
                Mesh = new BoxMesh { Size = Vector3.One, Material = new StandardMaterial3D { AlbedoColor = barwa, Metallic = metal, Roughness = 0.61f } },
            };
            az.AddChild(new MultiMeshInstance3D { Name = nazwa, Multimesh = mm, Position = osLuf, CustomAabb = new Aabb(new Vector3(-0.6f, -0.6f, -0.6f), Vector3.One * 1.2f) });
            return mm;
        }
    }

    /// <summary>Podniesienie luf [rad]: przesłony zakrywają szczeliny nad i pod lufami, rynny łączą kosz z podajnikami km.</summary>
    public void Ustaw(float el)
    {
        if (Mathf.Abs(el - poprz) < 1e-4f) return;
        poprz = el;
        int i = 0, j = 0;
        float luz = Mathf.DegToRad(6.7f);
        var lufy = new Basis(Vector3.Right, el);
        foreach (float s in new[] { -1f, 1f })
        {
            foreach (var (od, dok) in new[] { (Mathf.DegToRad(-27), el - luz), (el + luz, Mathf.Pi / 2) })
            {
                float krok = Mathf.Max(0, dok - od) / NaPas;
                for (int k = 0; k < NaPas; k++)
                {
                    var r = new Basis(Vector3.Right, od + (k + 0.5f) * krok);
                    przeslony.SetInstanceTransform(i++, new Transform3D(r * Basis.FromScale(new Vector3(0.144f, 0.479f * krok + 0.0004f, 0.0032f)), new Vector3(0.22f * s, 0, 0) - r.Z * 0.479f));
                }
            }
            var a = new Vector3(0.326f * s, -0.355f, -0.211f);
            var d = lufy * new Vector3(0.328f * s, -0.240f, -0.100f);
            var b = a + new Vector3(0.028f * s, 0.087f, 0);
            var c = d - lufy.Y * 0.065f + new Vector3(0.021f * s, 0, 0);
            var p = a;
            for (int k = 1; k <= NaRynne; k++)
            {
                var q = a.BezierInterpolate(b, c, d, k / (float)NaRynne);
                var y = (q - p).Normalized();
                var z = Vector3.Right.Cross(y).Normalized();
                rynny.SetInstanceTransform(j++, new Transform3D(new Basis(y.Cross(z), y, z) * Basis.FromScale(new Vector3(k % 2 != 0 ? 0.038f : 0.043f, p.DistanceTo(q) + 0.002f, 0.154f)), (p + q) / 2));
                p = q;
            }
        }
    }
}
