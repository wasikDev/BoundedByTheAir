// Latarka załogi (2026-12-21, user: „daj lampkę załodze, bo ciężko po ciemku coś włączyć”).
// Wzór z epoki: kątowa latarka wojskowa (typu TL-122, dwie baterie D, żarówka ok. 2 W) z kapturkami filtrów
// w podstawie; nocą w samolocie używano czerwonego filtra, żeby nie psuć adaptacji oka do ciemności.
// Klawisz Tab: wyłączona → czerwona → biała → wyłączona. Widać ją u innych graczy (InfoGracza.Latarka).
// Wszystkie liczby (energia, zasięg, kąt, kolory, miejsce w ręce) to OCENA, nie pomiar.
using System;
using Godot;

namespace Mariner.Gra;

public static class Latarka
{
    public const byte Wylaczona = 0, Czerwona = 1, Biala = 2;

    // OCENA: żarówka ~2 W za soczewką daje wąski snop; czerwony filtr przepuszcza ok. 1/4 światła
    const float EnergiaCzerwona = 0.7f, EnergiaBiala = 1.3f;
    const float Zasieg = 4.5f, Kat = 24f;
    static readonly Color KolorCzerwony = new(1f, 0.10f, 0.06f);
    static readonly Color KolorBialy = new(1f, 0.84f, 0.62f);   // żarówka ~2700 K, lekko żółta
    /// <summary>Latarka w prawej ręce, nieco poniżej i z boku oczu, świeci tam, gdzie patrzysz (układ głowy/kamery, −Z do przodu).</summary>
    public static readonly Vector3 PrzesuniecieWRece = new(0.16f, -0.24f, -0.20f);

    public static byte Nastepny(byte t) => (byte)((t + 1) % 3);

    public static string Opis(byte t) => t switch
    {
        Czerwona => "Latarka: czerwony filtr",
        Biala => "Latarka: białe światło",
        _ => "Latarka wyłączona",
    };

    /// <summary>Tworzy snop światła (wyłączony) jako dziecko węzła; przy awatarze także mały korpus z soczewką.</summary>
    public static SpotLight3D Zrob(Node3D rodzic, bool zKorpusem)
    {
        var s = new SpotLight3D
        {
            Name = "Latarka", Position = PrzesuniecieWRece, SpotRange = Zasieg, SpotAngle = Kat, SpotAngleAttenuation = 1.6f,
            SpotAttenuation = 1.2f, LightEnergy = 0, Visible = false, ShadowEnabled = false, LightSpecular = 0.3f,
        };
        // lekko w dół od linii wzroku (ręka trzyma latarkę niżej niż oczy, snop i tak trafia w punkt patrzenia ~1 m dalej)
        s.Rotation = new Vector3(Mathf.DegToRad(8f), Mathf.DegToRad(6f), 0);
        rodzic.AddChild(s);
        if (zKorpusem)
        {   // korpus oliwkowy 3,5×3,5×14 cm i soczewka, która świeci (widać z daleka, że ktoś ma zapaloną latarkę)
            var korpus = new MeshInstance3D
            {
                Name = "Korpus", Mesh = new BoxMesh { Size = new Vector3(0.035f, 0.035f, 0.14f), Material = new StandardMaterial3D { AlbedoColor = new Color(0.25f, 0.24f, 0.15f), Roughness = 0.7f } },
                Position = new Vector3(0, 0, 0.07f),
            };
            var soczewka = new MeshInstance3D
            {
                Name = "Soczewka", Mesh = new CylinderMesh { TopRadius = 0.016f, BottomRadius = 0.016f, Height = 0.004f },
                Rotation = new Vector3(Mathf.Pi / 2, 0, 0), Position = new Vector3(0, 0, 0.0f),
                MaterialOverride = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = KolorBialy },
            };
            s.AddChild(korpus); s.AddChild(soczewka);
        }
        return s;
    }

    /// <summary>Ustawia tryb. Adaptacja oka (Swiat.Adaptacja, 1 w dzień … 3,5 w nocy) przygasza ją jak lampy kabiny
    /// (Kokpit: energia / √adaptacji), żeby w nocy przy podbitej ekspozycji nie oślepiała.</summary>
    public static void Ustaw(SpotLight3D? s, byte tryb, float adaptacja)
    {
        if (s == null) return;
        bool wl = tryb is Czerwona or Biala;
        s.Visible = wl;
        if (!wl) { if (s.GetNodeOrNull<Node3D>("Soczewka") is Node3D so0) so0.Visible = false; return; }
        var kol = tryb == Czerwona ? KolorCzerwony : KolorBialy;
        s.LightColor = kol;
        s.LightEnergy = (tryb == Czerwona ? EnergiaCzerwona : EnergiaBiala) / Mathf.Sqrt(Math.Max(1f, adaptacja));
        if (s.GetNodeOrNull<MeshInstance3D>("Soczewka") is MeshInstance3D so)
        {
            so.Visible = true;
            if (so.MaterialOverride is StandardMaterial3D m) m.AlbedoColor = kol;
        }
    }
}
