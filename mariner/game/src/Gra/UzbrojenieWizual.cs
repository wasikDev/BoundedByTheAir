// Wizualna strona uzbrojenia (2026-12-19; logika u hosta w Sim/SystemyUzbrojenie.cs, stan w telemetrii Tel.Uzbr…):
// torpedy Mk 13 na zaczepach pod skrzydłami, spadające torpedy i bomby (liczone u każdego gracza z chwili zniknięcia
// bitu ładunku), ślad pęcherzyków biegnącej torpedy, wybuchy (licznik Tel.WybNr → EfektyWalki.Wybuch), dźwięki:
// stuk zaczepu, silnik drzwi komór bombowych.
using System;
using System.Collections.Generic;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class UzbrojenieWizual : Node3D
{
    public Node3D Model = null!;           // Gra.wnetrze (układ modelu)
    public EfektyWalki Walka = null!;
    readonly MeshInstance3D[] naZaczepie = new MeshInstance3D[2];
    static readonly Vector3[] zaczep = { new(-6.1f, 3.9f, 8.6f), new(6.1f, 3.9f, 8.6f) };
    sealed class Spada { public W3 Poz, V; public Node3D W = null!; public bool Torpeda; }
    readonly List<Spada> spada = new();
    readonly Slad?[] slad = new Slad?[2];
    readonly Node3D[] punktSladu = new Node3D[2];
    int poprzUzbr = -1, poprzWyb = -1;
    AudioStreamPlayer3D stuk = null!, drzwi = null!;
    float poprzDrzwi;
    Mesh mTorpeda = null!, mBomba = null!;

    public override void _Ready()
    {
        var mat = new StandardMaterial3D { AlbedoColor = new Color(0.32f, 0.34f, 0.33f), Metallic = 0.6f, Roughness = 0.5f };
        mTorpeda = new CapsuleMesh { Radius = 0.285f, Height = 4.09f, RadialSegments = 12, Rings = 4, Material = mat };
        mBomba = new CapsuleMesh { Radius = 0.18f, Height = 1.45f, RadialSegments = 10, Rings = 3, Material = new StandardMaterial3D { AlbedoColor = new Color(0.3f, 0.33f, 0.24f), Roughness = 0.6f } };
        for (int i = 0; i < 2; i++)
        {
            naZaczepie[i] = new MeshInstance3D { Mesh = mTorpeda, Position = zaczep[i], RotationDegrees = new Vector3(90, 0, 0) };
            Model.AddChild(naZaczepie[i]);
            punktSladu[i] = new Node3D();
            AddChild(punktSladu[i]);
        }
        static AudioStream? N(string n) { var p = $"res://assets/audio/biblioteka/{n}.ogg"; return ResourceLoader.Exists(p) ? GD.Load<AudioStream>(p) : null; }
        stuk = new AudioStreamPlayer3D { Stream = N("wlaz"), Bus = Ustawienia.SzynaSamolot, VolumeDb = 2, UnitSize = 8, PitchScale = 0.8f };
        drzwi = new AudioStreamPlayer3D { Stream = N("klapy"), Bus = Ustawienia.SzynaSamolot, VolumeDb = -4, UnitSize = 6, PitchScale = 1.25f };
        Model.AddChild(stuk); Model.AddChild(drzwi);
        drzwi.Position = new Vector3(0, 3.5f, 9.3f);
    }

    public void Aktualizuj(float[]? tel, W3 pozSam, Kw qSam, W3 srodekM, W3 vSam, W3 poczatek, double dt, double czas)
    {
        if (tel == null || tel.Length < Tel.Ile) return;
        int uz = (int)tel[Tel.Uzbr];
        for (int i = 0; i < 2; i++) naZaczepie[i].Visible = !SamolotWizual.SaKomory && (uz & (1 << i)) != 0;
        if (poprzUzbr >= 0)
        {
            int zniklo = poprzUzbr & ~uz;
            for (int b = 0; b < 6; b++)
            {
                if ((zniklo & (1 << b)) == 0) continue;
                bool torp = b < 2;
                var m = torp ? new W3(zaczep[b].X, zaczep[b].Y, zaczep[b].Z) : new W3((b % 2 == 0 ? -1 : 1) * 3.59, 3.2, 9.0 + ((b - 2) / 2) * 0.9);
                var w = new MeshInstance3D { Mesh = torp ? mTorpeda : mBomba };
                AddChild(w);
                spada.Add(new Spada { Poz = pozSam + qSam.Obroc(m - srodekM), V = vSam, W = w, Torpeda = torp });
                stuk.Position = new Vector3((float)m.X, (float)m.Y, (float)m.Z);
                stuk.Play();
            }
        }
        poprzUzbr = uz;
        for (int n = spada.Count - 1; n >= 0; n--)
        {
            var s = spada[n];
            double v = s.V.Dl;
            s.V += (new W3(0, -9.81, 0) + (v > 1 ? s.V * (-(9.81 / (85.0 * 85.0)) * v) : W3.Zero)) * dt;
            s.Poz += s.V * dt;
            if (s.Poz.Y < Ocean.Wysokosc(s.Poz.X, s.Poz.Z, czas) || s.Poz.Y < -5) { s.W.QueueFree(); spada.RemoveAt(n); continue; }
            s.W.Position = SamolotWizual.Wek(s.Poz - poczatek);
            // oś bryły wzdłuż prędkości (kapsuła ma oś Y)
            var kier = SamolotWizual.Wek(s.V).Normalized();
            if (kier.LengthSquared() > 0.5f)
            {
                var y = kier; var x = y.Cross(Vector3.Up); if (x.LengthSquared() < 1e-4f) x = Vector3.Right; x = x.Normalized();
                s.W.Basis = new Basis(x, y, x.Cross(y));
            }
        }
        // ślad biegnącej torpedy: pęcherzyki na powierzchni, zostają ok. 40 s
        for (int i = 0; i < 2; i++)
        {
            int st = (int)tel[Tel.Torp0 + 3 * i];
            if (st == 3)
            {
                var p = new W3(tel[Tel.Torp0 + 3 * i + 1], 0, tel[Tel.Torp0 + 3 * i + 2]);
                p = new W3(p.X, Ocean.Wysokosc(p.X, p.Z, czas) + 0.15, p.Z);
                slad[i] ??= NowySlad();
                punktSladu[i].Position = SamolotWizual.Wek(p - poczatek);
                slad[i]!.P.Emitting = true;
                slad[i]!.Krok(punktSladu[i], Vector3.Zero, new Vector3(0.4f, 0.02f, 0.4f), Vector3.Up);
            }
            else if (slad[i] != null) { slad[i]!.P.Emitting = false; slad[i]!.Przerwij(); }
        }
        // wybuchy z hosta
        int wyb = (int)tel[Tel.WybNr];
        if (poprzWyb >= 0 && wyb != poprzWyb)
        {
            var p = new W3(tel[Tel.WybX], 0, tel[Tel.WybZ]);
            Walka.Wybuch(new W3(p.X, Ocean.Wysokosc(p.X, p.Z, czas), p.Z), (int)tel[Tel.WybRodzaj], poczatek, pozSam);
        }
        poprzWyb = wyb;
        // silnik drzwi komór bombowych
        float d = tel[Tel.DrzwiBomb];
        bool rusza = Math.Abs(d - poprzDrzwi) > 1e-4f;
        if (rusza && !drzwi.Playing && drzwi.Stream != null) drzwi.Play();
        if (!rusza && drzwi.Playing) drzwi.Stop();
        poprzDrzwi = d;
    }

    Slad NowySlad()
    {
        var p = new CpuParticles3D
        {
            Emitting = true, Amount = 400, Lifetime = 40, Explosiveness = 0,
            Mesh = new QuadMesh { Size = new Vector2(2.2f, 2.2f), Material = Czastki.Mat(Colors.White), Orientation = PlaneMesh.OrientationEnum.Y },
            InitialVelocityMin = 0, InitialVelocityMax = 0.2f, Gravity = Vector3.Zero, ScaleAmountMin = 0.7f, ScaleAmountMax = 1.3f,
            ColorRamp = Czastki.Grad((0, new Color(1, 1, 1, 0)), (0.05f, new Color(0.95f, 0.97f, 1, 0.55f)), (1, new Color(0.9f, 0.95f, 1, 0))),
            ScaleAmountCurve = Czastki.Rosnie(0.5f), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        return new Slad(p);
    }
}
