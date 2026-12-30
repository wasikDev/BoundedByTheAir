// Skrzynki z przełącznikami w wieżyczkach: PLYTY_WIEZ.glb (tools/models/wiezyczki_plyty.py; AN 01-35EE-1, rys. 61: po obu stronach
// środkowego słupa, pod km, z lewej wyłącznik pompy, z prawej czarna płyta z przełącznikami i czerwoną lampką, nad nią ciśnieniomierz).
// Tu też zawór napinania km (gałka FIRE / SAFE) i okna komór obu km, w których widać zamek, niewypał i utkwioną łuskę (Sim/Km.cs).
// Ogonowa dostaje ten sam zestaw (instrukcja opisuje te same przełączniki, bez rysunku). Dziobowa ma własną płytę, zegar, blokadę i rękojeści
// (WiezyczkaDziobowa.cs, AN 01-35ED-1 rys. 58), a stąd tylko okna komór i zawór.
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
            d[$"WZ_{w}_POMPA"] = (new[] { w == "BOW" ? Pz("PIV_WZ_BOW_POMPA", 0, 0.012f) : Rx($"PIV_WZ_{w}_POMPA", 24, -24) }, "", 0.014f);   // dziobowa: cięgno
            d[$"WZ_{w}_ZAWOR"] = (new[] { Rz($"PIV_WZ_{w}_ZAWOR", 50, -50) }, "", 0.018f);
            d[$"WZ_{w}_NAPNIJ"] = (new[] { Pz($"PIV_WZ_{w}_NAPNIJ", 0, -0.011f) }, "", 0.014f);
            foreach (var km in new[] { "L", "P" }) d[$"WZ_{w}_LUSKA_{km}"] = (Array.Empty<Ruch>(), $"PIV_WZ_{w}_LUSKA_{km}", 0.03f);
            d[$"WZ_{w}_BLOKADA"] = (new[] { Rz($"PIV_WZ_{w}_BLOKADA", 90, 0) }, "", 0.028f);   // odblokowana = pionowo (AN 01-35ED-1, s. 63)
        }
        return d;
    }

    public const string SciezkaPlytWiez = "res://assets/stanowiska/PLYTY_WIEZ.glb";

    // środek zestawu w układzie osi luf (x w prawo, y w górę, z do strzelca), pochylenie ku oczom, skala, odległość skrzynek od środka
    static readonly Vector3 SrodekPlyt = new(0, -0.335f, -0.10f), SrodekPlytyDziobowej = new(0.012f, -0.107f, -0.247f);
    const float PochylPlyt = 40, RozstawPlyt = 0.128f;

    // zawór napinania „nad lewym kolanem” (s. 67): środek, pochylenie, skala; okna komór: odległość płyty od osi, wysokość, położenie wzdłuż km
    // (dziobowa ma te miejsca w modelu: węzły MIEJSCE_*)
    static readonly Vector3 MiejsceZaworu = new(-0.215f, -0.42f, 0.05f), MiejsceZaworuGrzbiet = new(-0.255f, -0.307f, -0.017f), MiejsceKomory = new(0.094f, -0.018f, 0.045f);
    const float PochylZaworu = 50;

    const float SkokZamka = 0.085f;   // m, tyle widać w oknie (prawdziwy jest dłuższy)
    /// <summary>Km wieżyczek (Gra.AktualizujBron): położenie zamków i zacięcia.</summary>
    public readonly Dictionary<string, Km> KmyWiez = new();
    readonly Dictionary<string, Vector3> spoczynekKomory = new();
    readonly Dictionary<string, float> zamki = new();

    /// <summary>Prędkość wieżyczki / największa (azymut, elewacja), −1…1: tak wychylone są rękojeści (Gra.AktualizujBron).</summary>
    public readonly Dictionary<string, Vector2> SkretRekojesci = new();
    /// <summary>Grzbietowa (Gra.AktualizujBron): ktoś siedzi w fotelu, naciśnięty spust.</summary>
    public (bool Zajeta, bool Spust) Grzbietowa;
    Node3D? fotelGrzbiet; float zlozenieFotela = 1, naciskGrzbiet;
    const float SkretMaks = 8;   // stopni przy pełnej prędkości (zgadnięte)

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
            var obrot = new Node3D { Name = "PLYTY_WZ_" + w, Rotation = new Vector3(0, tyl ? Mathf.Pi : 0, 0) };
            el.AddChild(obrot);
            var n = wzor.Instantiate<Node3D>();
            var dziob = w == "BOW" ? WiezyczkaDziobowa.Wnetrze() : null;
            var srodek = dziob != null ? SrodekPlytyDziobowej : SrodekPlyt;
            n.Position = srodek; n.RotationDegrees = new Vector3(-PochylPlyt, 0, 0);
            obrot.AddChild(n);
            foreach (var c in Wszystkie(n)) if (c.Name.ToString().Contains("_X_")) c.Name = c.Name.ToString().Replace("_X_", $"_{w}_");
            Transform3D Miejsce(string nazwa, Vector3 poz, Vector3 obrotSt) => dziob?.FindChild("MIEJSCE_" + nazwa, true, false) is Node3D m ? m.Transform
                : new Transform3D(Basis.FromEuler(obrotSt * (Mathf.Pi / 180)), poz);
            void Przenies(string nazwa, Transform3D t)
            {
                var c = (Node3D)n.FindChild(nazwa, true, false);
                c.Reparent(obrot, false);
                c.Transform = t;
            }
            Przenies("ZAWOR_KM", Miejsce("ZAWOR", w == "DORSAL" ? MiejsceZaworuGrzbiet : MiejsceZaworu, new(-PochylZaworu, 0, 0)));
            Przenies("KOMORA_L", Miejsce("KOMORA_L", MiejsceKomory with { X = -MiejsceKomory.X }, new(0, 90, 0))); Przenies("KOMORA_P", Miejsce("KOMORA_P", MiejsceKomory, new(0, -90, 0)));
            if (dziob != null)
            {
                obrot.RemoveChild(n); n.Free();   // skrzynki z grzbietowej
                n = dziob; obrot.AddChild(n);
            }
            else
            {
                ((Node3D)n.FindChild("PLYTA_L", true, false)).Position = new Vector3(-RozstawPlyt, 0, 0);
                foreach (var c in new[] { "PLYTA_P", "ZEGAR" }) ((Node3D)n.FindChild(c, true, false)).Position = new Vector3(RozstawPlyt, 0, 0);
            }
            if (w == "DORSAL" && WiezyczkaGrzbietowa.Jest)
            {
                foreach (var c in WiezyczkaGrzbietowa.CzesciLuf()) obrot.AddChild(c);
                KoszGrzbietowej(el.GetParent().GetNode<Node3D>("WIEZ_DORSAL_AZ"));
            }
            FarbyKokpitu(obrot);
            StandardMaterial3D? szklo = null;
            foreach (var mi in Siatki(obrot))
            {
                PoprawMaterial(mi);
                mi.VisibilityRangeEnd = mi.Name.ToString() is var nz && (nz.StartsWith("WIEZ_BOW_SIEDZISKO") || nz.StartsWith("GRZBIET_")) ? 40 : 6;   // fotel widać przez szkło z zewnątrz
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
            foreach (var km in new[] { "L", "P" })
                foreach (var co in new[] { "ZAMEK", "LUSKA", "NIEW" }) { string p = $"PIV_WZ_{w}_{co}_{km}"; spoczynekKomory[p] = wezly[p].Position; wezly[p].Visible = co == "ZAMEK"; }
            var lampka = (Node3D)n.FindChild(dziob != null ? "SZKLO_WZ_BOW" : "SZKLO_WZ", true, false);
            var swL = new OmniLight3D { LightColor = new Color(1f, 0.12f, 0.05f), OmniRange = 0.16f, LightEnergy = 0, ShadowEnabled = false, Position = new Vector3(0, 0, 0.032f) };
            lampka.AddChild(swL);
            var swK = new OmniLight3D { LightColor = new Color(1f, 0.84f, 0.64f), OmniRange = 0.7f, LightEnergy = 0, ShadowEnabled = false, Position = srodek + new Vector3(0, 0.12f, 0.20f) };
            obrot.AddChild(swK);
            lampkiWiez[w] = (szklo!, swL, swK);
        }
    }

    /// <summary>Kosz grzbietowej z ramionami, skrzynkami i składanym fotelem: obraca się z kopułą, nie podnosi z lufami.</summary>
    void KoszGrzbietowej(Node3D az)
    {
        (var kosz, fotelGrzbiet) = WiezyczkaGrzbietowa.Kosz();
        foreach (var c in new[] { kosz, fotelGrzbiet })
        {
            az.AddChild(c); FarbyKokpitu(c);
            foreach (var mi in Siatki(c)) { PoprawMaterial(mi); mi.VisibilityRangeEnd = 40; }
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

    readonly Dictionary<string, Vector2> skretWidoczny = new();
    void PokazWiezyczki(StanKabiny k)
    {
        float adapt = 1f / Mathf.Sqrt(Math.Max(1f, Adaptacja));
        foreach (var (w, l) in lampkiWiez)
        {
            bool prad = WiezaWlaczona?.Invoke(w) ?? false;
            l.Szklo.EmissionEnergyMultiplier = prad ? 2.5f * adapt : 0;
            l.Swiatlo.LightEnergy = prad ? 0.12f * adapt : 0;
            l.Kopula.LightEnergy = prad && k.Wl(Kabina.IWiezy(w, "LAMPA")) ? 0.5f * adapt : 0;
            if (KmyWiez.TryGetValue(w, out var kmy)) for (int i = 0; i < 2; i++) PokazKomore(w, kmy, i);
            if (wezly.TryGetValue($"PIV_WZ_{w}_REKOJESCI", out var rek) && SkretRekojesci.TryGetValue(w, out var sk))
            {   // wychylają się jak przy skręcaniu: w lewo i w górę (dodatni azymut i elewacja)
                var skr = skretWidoczny[w] = skretWidoczny.GetValueOrDefault(w).Lerp(sk.Clamp(-Vector2.One, Vector2.One) * Mathf.DegToRad(SkretMaks), 1 - Mathf.Exp(-14 * (float)GetProcessDeltaTime()));
                rek.Rotation = new Vector3(skr.Y, skr.X, 0);
            }
            if (w == "DORSAL" && fotelGrzbiet != null)
            {   // pusty fotel opada wokół lewej szyny (AN 01-35EE-1, s. 72: strzelec podnosi go za sobą); spusty wchodzą o 3 mm (zgadnięte)
                float dt = (float)GetProcessDeltaTime();
                zlozenieFotela = Mathf.MoveToward(zlozenieFotela, Grzbietowa.Zajeta ? 0 : 1, dt * 1.25f);
                fotelGrzbiet.Rotation = new Vector3(0, 0, -Mathf.DegToRad(72) * Mathf.SmoothStep(0, 1, zlozenieFotela));
                naciskGrzbiet = Mathf.MoveToward(naciskGrzbiet, Grzbietowa.Spust ? 1 : 0, dt * 13);
                foreach (var str in new[] { "L", "P" }) if (wezly.TryGetValue("GRZBIET_SPUST_" + str, out var sp)) sp.Position = sp.Position with { Z = 0.010f + 0.003f * naciskGrzbiet };
            }
            string piv = $"PIV_WZ_{w}_CISN";
            wezly[piv].Basis = t0[piv].Basis * new Basis(Vector3.Back, -Mathf.DegToRad(Igla(piv, Mathf.RadToDeg(KatPsi(PsiPelne * CisnienieWiezy.GetValueOrDefault(w))))));
        }
    }

    /// <summary>Okno komory jednego km (0 = prawy, 1 = lewy): zamek, niewypał, łuska i jej wyjmowanie.</summary>
    void PokazKomore(string w, Km km, int lufa)
    {
        string str = lufa == 0 ? "P" : "L", zam = $"PIV_WZ_{w}_ZAMEK_{str}", lus = $"PIV_WZ_{w}_LUSKA_{str}", nie = $"PIV_WZ_{w}_NIEW_{str}";
        var z = km.Zaciecia[lufa];
        float cel = z == Zaciecie.Brak ? 0 : 0.62f;   // zamek oparty o nabój albo łuskę
        if (km.Stan is StanKm.ZamekZTylu or StanKm.WyjmowanieLuski) cel = 1;
        else if (km.Stan == StanKm.Przeladowanie && (km.NaSafe || km.Czynnosc > Km.CzasNapinania * 0.45)) cel = 1;
        float t = zamki[zam] = Mathf.MoveToward(zamki.GetValueOrDefault(zam), cel, (float)GetProcessDeltaTime() / (cel > zamki.GetValueOrDefault(zam) ? 0.30f : 0.06f));   // siłownik ciągnie, sprężyna zatrzaskuje
        float tyl = lufa == 0 ? 1 : -1;               // tył km w osi X okna
        wezly[zam].Position = spoczynekKomory[zam] + new Vector3(tyl * SkokZamka * t, 0, 0);
        wezly[nie].Visible = z == Zaciecie.Niewypal && t < 0.9f;
        var l = wezly[lus];
        l.Visible = z == Zaciecie.Luska;
        if (!l.Visible) return;
        float p = km.Stan == StanKm.WyjmowanieLuski && km.LufaReki == lufa ? 1 - (float)(km.Czynnosc / Km.CzasLuski) : 0;
        float szarp = Mathf.Min(1, p / 0.55f), wyj = Mathf.Max(0, (p - 0.55f) / 0.45f);   // najpierw kiwa się w komorze, potem wychodzi i spada
        l.Position = spoczynekKomory[lus] + new Vector3(0, -0.30f * wyj * wyj, 0.012f * szarp + 0.07f * wyj);
        l.Rotation = new Vector3(3 * wyj, 0.18f * szarp * Mathf.Sin(p * 38) * (1 - wyj), 0);
    }
}
