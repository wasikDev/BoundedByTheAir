// Skrzynki z przełącznikami w wieżyczkach: PLYTY_WIEZ.glb (tools/models/wiezyczki_plyty.py; AN 01-35EE-1, rys. 61: po obu stronach
// środkowego słupa, pod km, z lewej wyłącznik pompy, z prawej czarna płyta z przełącznikami i czerwoną lampką, nad nią ciśnieniomierz).
// Dziobowa i ogonowa dostają ten sam zestaw (instrukcja opisuje te same przełączniki, bez rysunku).
// Jadą z lufami, bo razem z nimi jedzie oko strzelca. Wymiary, odległości, pochylenie i skala tarczy zgadnięte.
using System;
using System.Collections.Generic;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class Kokpit
{
    /// <summary>Część wieżyczki jadąca z lufami (SamolotWizual); ustawić przed Zbuduj().</summary>
    public Func<string, (Node3D El, bool Tyl)?>? CzescZLufami;
    /// <summary>Ciśnienie w instalacji wieżyczki 0…1 (Gra.AktualizujBron).</summary>
    public readonly Dictionary<string, float> CisnienieWiezy = new();
    /// <summary>MAIN POWER i prąd z samolotu (Gra).</summary>
    public Func<string, bool>? WiezaWlaczona;

    static readonly Dictionary<string, (Ruch[] Ruchy, string Kotwica, float R)> WizWiez = UtworzWiezyczki();

    static Dictionary<string, (Ruch[] Ruchy, string Kotwica, float R)> UtworzWiezyczki()
    {
        var d = new Dictionary<string, (Ruch[] Ruchy, string Kotwica, float R)>();
        foreach (var w in Kabina.Wieze)
        {
            foreach (var co in new[] { "ZASIL", "CELOWNIK", "BRON", "LAMPA" }) d[$"WZ_{w}_{co}"] = (new[] { Rx($"PIV_WZ_{w}_{co}", 24, -24) }, "", 0.011f);
            d[$"WZ_{w}_POMPA"] = (new[] { Rx($"PIV_WZ_{w}_POMPA", 24, -24) }, "", 0.014f);
            d[$"WZ_{w}_BLOKADA"] = (new[] { Rz($"PIV_WZ_{w}_BLOKADA", 90, 0) }, "", 0.028f);   // odblokowana = pionowo (AN 01-35ED-1, s. 63)
        }
        return d;
    }

    public const string SciezkaPlytWiez = "res://assets/stanowiska/PLYTY_WIEZ.glb";

    // środek zestawu w układzie osi luf (x w prawo, y w górę, z do strzelca), pochylenie ku oczom, skala, odległość skrzynek od środka
    // dziobowa: stary model ma między km pełny pomost, więc skrzynki leżą na nim i są mniejsze (przypuszczalne, do nowego modelu wieżyczki)
    static (Vector3 Srodek, float Pochyl, float Skala, float Rozstaw) MiejscePlyt(string w) => w == "BOW"
        ? (new(0, 0.004f, -0.145f), 60, 0.83f, 0.077f)
        : (new(0, -0.335f, -0.10f), 40, 1, 0.128f);

    const float PsiPelne = 980, PsiSkala = 1500, KatSkali = 270;   // tarcza 0–1500 psi na 270° (skala zgadnięta)

    readonly Dictionary<string, (StandardMaterial3D Szklo, OmniLight3D Swiatlo, OmniLight3D Kopula)> lampkiWiez = new();

    void ZbudujPlytyWiezyczek()
    {
        if (!ResourceLoader.Exists(SciezkaPlytWiez)) { GD.PrintErr("Kokpit: brak " + SciezkaPlytWiez); return; }
        var wzor = GD.Load<PackedScene>(SciezkaPlytWiez);
        var krepa = MaterialONazwie(this, "RADIO_kreda");   // ten sam lakier krepowany co na aparaturze radiowej
        foreach (var w in Kabina.Wieze)
        {
            if (CzescZLufami?.Invoke(w) is not var (el, tyl)) { GD.PrintErr("Kokpit: brak wieżyczki " + w); continue; }
            var (srodek, pochyl, skala, rozstaw) = MiejscePlyt(w);
            var obrot = new Node3D { Name = "PLYTY_WZ_" + w, Rotation = new Vector3(0, tyl ? Mathf.Pi : 0, 0) };
            el.AddChild(obrot);
            var n = wzor.Instantiate<Node3D>();
            n.Position = srodek; n.RotationDegrees = new Vector3(-pochyl, 0, 0); n.Scale = Vector3.One * skala;
            obrot.AddChild(n);
            foreach (var c in Wszystkie(n)) if (c.Name.ToString().Contains("_X_")) c.Name = c.Name.ToString().Replace("_X_", $"_{w}_");
            ((Node3D)n.FindChild("PLYTA_L", true, false)).Position = new Vector3(-rozstaw / skala, 0, 0);
            ((Node3D)n.FindChild("PLYTA_P", true, false)).Position = new Vector3(rozstaw / skala, 0, 0);
            ((Node3D)n.FindChild("ZEGAR", true, false)).Position = new Vector3(rozstaw / skala - (w == "BOW" ? 0.045f : 0), 0, 0);   // dziobowa: karabin zasłaniał tarczę
            if (w == "BOW") ((Node3D)n.FindChild("OSPRZET", true, false)).Visible = false;   // przewody i belka nie mieszczą się na pomoście
            FarbyKokpitu(n);
            StandardMaterial3D? szklo = null;
            foreach (var mi in Siatki(n))
            {
                PoprawMaterial(mi);
                mi.VisibilityRangeEnd = 6;
                for (int s = 0; s < mi.Mesh.GetSurfaceCount(); s++)
                    if (mi.Mesh.SurfaceGetMaterial(s) is StandardMaterial3D { ResourceName: var nm } m)
                    {
                        if (nm == "RADIO_kreda" && krepa != null) mi.SetSurfaceOverrideMaterial(s, krepa);
                        if (nm != "WZ_lampka") continue;
                        szklo = (StandardMaterial3D)m.Duplicate();   // każda wieżyczka świeci swoją
                        szklo.EmissionEnabled = true; szklo.Emission = new Color(1f, 0.10f, 0.04f); szklo.EmissionEnergyMultiplier = 0;
                        mi.SetSurfaceOverrideMaterial(s, szklo);
                    }
            }
            Zbieraj(obrot);
            var lampka = (Node3D)n.FindChild("SZKLO_WZ", true, false);
            var swL = new OmniLight3D { LightColor = new Color(1f, 0.12f, 0.05f), OmniRange = 0.16f, LightEnergy = 0, ShadowEnabled = false, Position = new Vector3(0, 0, 0.032f) };
            lampka.AddChild(swL);
            var swK = new OmniLight3D { LightColor = new Color(1f, 0.84f, 0.64f), OmniRange = 0.7f, LightEnergy = 0, ShadowEnabled = false, Position = srodek + new Vector3(0, 0.12f, 0.20f) };
            obrot.AddChild(swK);
            lampkiWiez[w] = (szklo!, swL, swK);
        }
    }

    static IEnumerable<Node> Wszystkie(Node n)
    {
        foreach (var c in n.GetChildren()) { yield return c; foreach (var x in Wszystkie(c)) yield return x; }
    }

    /// <summary>Pierwszy materiał o tej nazwie w siatkach pod węzłem.</summary>
    static Material? MaterialONazwie(Node n, string nazwa)
    {
        foreach (var mi in Siatki(n))
            for (int s = 0; s < (mi.Mesh?.GetSurfaceCount() ?? 0); s++)
                if (mi.Mesh!.SurfaceGetMaterial(s) is { } m && m.ResourceName == nazwa) return m;
        return null;
    }

    /// <summary>Kąt wskazówki od godz. 12, zgodnie z zegarem (rad): 0 psi = −135°.</summary>
    static float KatPsi(float psi) => Mathf.DegToRad(-KatSkali / 2 + KatSkali * psi / PsiSkala);

    void PokazWiezyczki(StanKabiny k)
    {
        float adapt = 1f / Mathf.Sqrt(Math.Max(1f, Adaptacja));
        foreach (var (w, l) in lampkiWiez)
        {
            bool prad = WiezaWlaczona?.Invoke(w) ?? false;
            l.Szklo.EmissionEnergyMultiplier = prad ? 2.5f * adapt : 0;
            l.Swiatlo.LightEnergy = prad ? 0.12f * adapt : 0;
            l.Kopula.LightEnergy = prad && k.Wl(Kabina.IWiezy(w, "LAMPA")) ? 0.5f * adapt : 0;
            string piv = $"PIV_WZ_{w}_CISN";
            wezly[piv].Rotation = new Vector3(0, 0, -Mathf.DegToRad(Igla(piv, Mathf.RadToDeg(KatPsi(PsiPelne * CisnienieWiezy.GetValueOrDefault(w))))));
        }
    }
}
