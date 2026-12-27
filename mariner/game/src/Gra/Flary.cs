// Flary spadochronowe zrzucane przyciskami pilotów (pulpit 22, FLARY_1/2 pod osłonami) — do oświetlenia wody przy nocnym
// wodowaniu i do oznaczania miejsca. Zasilanie: szyna i MAIN BUS 7 (tył kadłuba) oraz obwód U9 mechanika. Założenia gry (C): po 4 flary
// na wyrzutnię, 1,5 s swobodnego spadania, potem spadochron ok. 4 m/s, pali się 3 min. Liczone u każdego gracza z tego
// samego stanu kabiny (przejście przełącznika SAFE → ZRZUT), więc nie potrzeba nic w sieci poza przełącznikami.
using System;
using System.Collections.Generic;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class Flary : Node3D
{
    public const int NaWyrzutnie = 4;
    public readonly int[] Zostalo = { NaWyrzutnie, NaWyrzutnie };
    readonly bool[] poprz = new bool[2];
    bool pierwszy = true;

    sealed class Flara { public W3 Poz, V; public double Czas; public Node3D Wezel = null!; public OmniLight3D Swiatlo = null!; public StandardMaterial3D Mat = null!; }
    readonly List<Flara> flary = new();

    /// <summary>Meldunek do pokazania (Gra przekazuje go do HUD).</summary>
    public string? Komunikat;

    public void Uzupelnij() { Zostalo[0] = Zostalo[1] = NaWyrzutnie; foreach (var f in flary) f.Wezel.QueueFree(); flary.Clear(); }

    public void Aktualizuj(StanKabiny k, float[]? tel, W3 pozSam, W3 vSam, W3 poczatek, double dt, double czas)
    {
        bool prad = tel != null && tel.Length > Tel.Napiecie && tel[Tel.Napiecie] > 18 && k.Wl(Kabina.I("FE_SZ_TYL")) && Kabina.ObwodWl(k, Kabina.ObwFlary);
        for (int i = 0; i < 2; i++)
        {
            bool wl = k.W[Kabina.I($"FLARY_{i + 1}")] > 0.5f;
            if (wl && !poprz[i] && !pierwszy)
            {
                if (!k.Wl(Kabina.I("BEZP_FLARY"))) Komunikat = "Flara nie poszła — wyłącznik FLARE RELEASE (pulpit 25) wysunięty albo obwód U9 u mechanika wyłączony.";
                else if (!prad) Komunikat = "Flara nie poszła — brak prądu (u mechanika MAIN BUS 7 i bezpiecznik U9).";
                else if (Zostalo[i] <= 0) Komunikat = $"Wyrzutnia flar {i + 1} pusta.";
                else { Zostalo[i]--; Zrzuc(pozSam, vSam); Komunikat = $"Flara {i + 1} zrzucona (zostało {Zostalo[i]})."; }
            }
            poprz[i] = wl;
        }
        pierwszy = false;
        for (int n = flary.Count - 1; n >= 0; n--)
        {
            var f = flary[n];
            f.Czas += dt;
            if (f.Czas < 1.5) f.V = new W3(f.V.X * (1 - dt * 0.5), f.V.Y - 9.81 * dt, f.V.Z * (1 - dt * 0.5));
            else f.V = new W3(Jedn.Ku(f.V.X, 0, dt * 8), Jedn.Ku(f.V.Y, -4, dt * 15), Jedn.Ku(f.V.Z, 0, dt * 8));
            f.Poz += f.V * dt;
            double woda = Ocean.Wysokosc(f.Poz.X, f.Poz.Z, czas);
            bool zgasla = f.Czas > 180 || f.Poz.Y < woda + 0.5;
            if (zgasla) { f.Wezel.QueueFree(); flary.RemoveAt(n); continue; }
            f.Wezel.Position = SamolotWizual.Wek(f.Poz - poczatek);
            // rozpalanie przez 2 s, migotanie magnezu, przygasanie w ostatnich 15 s
            float jas = (float)(Math.Min(1, f.Czas / 2) * Math.Min(1, (180 - f.Czas) / 15)) * (0.85f + 0.15f * Mathf.Sin((float)czas * 23 + n));
            f.Swiatlo.LightEnergy = 9 * jas;
            f.Mat.EmissionEnergyMultiplier = 6 * jas;
        }
    }

    void Zrzuc(W3 poz, W3 v)
    {
        var mat = new StandardMaterial3D { AlbedoColor = new Color(1f, 0.95f, 0.85f), EmissionEnabled = true, Emission = new Color(1f, 0.93f, 0.8f), EmissionEnergyMultiplier = 0, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
        var w = new Node3D();
        w.AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.35f, Height = 0.7f, RadialSegments = 10, Rings = 5 }, MaterialOverride = mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        var l = new OmniLight3D { LightColor = new Color(1f, 0.93f, 0.8f), OmniRange = 900, OmniAttenuation = 1.6f, LightEnergy = 0, ShadowEnabled = false };
        w.AddChild(l);
        AddChild(w);
        flary.Add(new Flara { Poz = poz + new W3(0, -2.5, 0), V = v, Wezel = w, Swiatlo = l, Mat = mat });
    }
}
