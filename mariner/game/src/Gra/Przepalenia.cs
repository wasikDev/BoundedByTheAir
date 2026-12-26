// Przepalone urządzenia (2026-12-26): przetwornica, prądnice, nadajnik GO-9, odbiornik RAX i radar po awarii iskrzą i przez chwilę dymią
// przy swoich przełącznikach; bezpiecznik, który wybiło, strzela iskrą i puszcza smużkę dymu. Które urządzenia i który bezpiecznik: Tel.Przepal, Tel.Wybity.
// Zgadnięte: jak długo dymi (urządzenie 50 s, bezpiecznik 5 s), wielkość osmalenia.
using System.Collections.Generic;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class Przepalenia : Node3D
{
    static readonly (Awaria A, string El)[] Urzadzenia =
    {
        (Awaria.Przetwornica, "FE_INWERTER"), (Awaria.PradnicaL, "FE_POLE_L"), (Awaria.PradnicaP, "FE_POLE_P"), (Awaria.LampaNadajnika, "GO9_PA"), (Awaria.OdbiornikRadia, "RAX"), (Awaria.Radar, "RADAR_JASN"),
    };
    /// <summary>Host: maska urządzeń z awarią (bity jak Urzadzenia), wyżej numer zepsutego odbiornika (2 bity) i rozbite zegary mechanika (16 bitów; razem 24, tyle mieści float bez straty).</summary>
    public static float Maska(Systemy y)
    {
        int m = 0;
        for (int i = 0; i < Urzadzenia.Length; i++) if (y.Awarie.Contains(Urzadzenia[i].A)) m |= 1 << i;
        return m + 64 * Mathf.Max(0, y.OdbiornikZepsuty) + 256 * y.RozbiteZegary;
    }

    sealed class Zrodlo { public CpuParticles3D Dym = null!; public Decal Slad = null!; public float Zostalo, DoIskry; }
    readonly Dictionary<int, Zrodlo> zrodla = new();
    readonly Smugi iskry = new(new Color(1f, 0.86f, 0.55f), new Color(1f, 0.3f, 0.05f, 0.6f), 0.0011f, 0.03f, 1.2f, true);
    readonly OmniLight3D blysk = new() { LightColor = new Color(0.75f, 0.85f, 1f), OmniRange = 1.8f, LightEnergy = 0, ShadowEnabled = false };
    readonly RandomNumberGenerator los = new();
    Kokpit kokpit = null!; float blyskT; int maska = -1, wybity = -1;
    public System.Action? Trzask;    // dźwięk zwarcia

    public Przepalenia(Kokpit k) { kokpit = k; Name = "Przepalenia"; }
    public Przepalenia() { }
    public override void _Ready() { AddChild(iskry); AddChild(blysk); }

    void Zapal(int element, float jakDlugo, int iskier)
    {
        if (kokpit.PozycjaElementu(element) is not { } p) return;
        if (!zrodla.TryGetValue(element, out var z)) { zrodla[element] = z = new Zrodlo { Dym = OdcinekWizual.Dym(true) }; z.Dym.Position = p; AddChild(z.Dym);
            z.Dym.ScaleAmountMin *= 1.7f; z.Dym.ScaleAmountMax *= 2.1f; z.Dym.Amount = 48;
            z.Dym.ColorRamp = Czastki.Grad((0, new Color(0.24f, 0.24f, 0.25f, 0)), (0.08f, new Color(0.22f, 0.22f, 0.23f, 0.8f)), (0.5f, new Color(0.34f, 0.34f, 0.35f, 0.55f)), (1, new Color(0.45f, 0.45f, 0.47f, 0)));
            // osmalona płyta wokół przełącznika; zostaje, dopóki urządzenie jest zepsute (po bezpieczniku mniejsza)
            var y = new Vector3(-p.X, 0.15f, 0).Normalized(); var x = y.Cross(Vector3.Up).Normalized(); float r = jakDlugo > 20 ? 0.17f : 0.07f;
            z.Slad = new Decal { TextureAlbedo = OgienWnetrza.Slad(), Size = new Vector3(r, 0.12f, r), Transform = new Transform3D(new Basis(x, y, x.Cross(y)), p), UpperFade = 0.1f, LowerFade = 0.1f, AlbedoMix = 0.85f, CullMask = 1 };
            AddChild(z.Slad); }
        z.Slad.Visible = true; z.Zostalo = jakDlugo; z.DoIskry = 0.5f;
        Iskra(p, iskier); Trzask?.Invoke();
    }

    void Iskra(Vector3 p, int ile)
    {
        var doOsi = new Vector3(-p.X, 0.15f, 0).Normalized();
        iskry.Rzuc(p + doOsi * 0.03f, doOsi * 1.2f + new Vector3(0, 0.5f, 0), 1.3f, 0.55f, ile);
        blysk.Position = p + doOsi * 0.12f; blyskT = 0.09f;
    }

    static int Element(int i, int rax) => Kabina.I(Urzadzenia[i].El is "RAX" ? $"RAX_{Radio.Odbiorniki[Mathf.Clamp(rax, 0, 2)]}_STROJ" : Urzadzenia[i].El);

    public void Krok(float[] t, float dt, Vector3 kamera, Vector3 dol)
    {
        int nowa = (int)t[Tel.Przepal] & 255, w = (int)t[Tel.Wybity];
        if (nowa != maska)
        {
            for (int i = 0; i < Urzadzenia.Length; i++)
            {
                bool jest = (nowa >> i & 1) != 0, byla = maska >= 0 && (maska >> i & 1) != 0;
                if (jest && !byla) Zapal(Element(i, nowa / 64), 50, 40);
                if (!jest && byla && zrodla.TryGetValue(Element(i, maska / 64), out var z)) { z.Zostalo = 0; z.Slad.Visible = false; }
            }
            maska = nowa;
        }
        if (w != wybity) { if (wybity >= 0 && w > 0) Zapal(Kabina.I(Kabina.IdObwodu(w % 32 - 1)), 5, 24); wybity = w; }
        foreach (var (el, z) in zrodla)
        {
            z.Zostalo -= dt; z.Dym.Emitting = z.Zostalo > 0;
            if (z.Zostalo > 5 && (z.DoIskry -= dt) < 0) { z.DoIskry = los.RandfRange(0.8f, 6f); if (kokpit.PozycjaElementu(el) is { } p) Iskra(p, 14); }
        }
        blyskT -= dt; blysk.LightEnergy = blyskT > 0 ? los.RandfRange(1f, 2.2f) / OdcinekWizual.Ekspozycja : 0;
        iskry.Krok(dt, kamera, dol);
    }
}
