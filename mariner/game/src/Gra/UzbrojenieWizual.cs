// Wizualna strona uzbrojenia (2026-12-19; logika u hosta w Sim/SystemyUzbrojenie.cs, stan w telemetrii Tel.Uzbr…):
// (ładunek na zaczepach i drzwi komór rysuje Gra/KomoryBombowe.cs) spadające torpedy i bomby (liczone u każdego gracza z chwili zniknięcia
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
    /// <summary>Czy tej części samolotu (układ modelu) już nie ma: ładunek odlatuje zamknięty w gondoli, a nie osobno.</summary>
    public Func<Vector3, bool> Brak = _ => false;
    bool KomoraUrwana(int strona) => Brak(SamolotWizual.Wek(Systemy.PunktBomby(strona)));
    sealed class Spada { public W3 Poz, V; public Node3D W = null!; public bool Torpeda; public int Strona; public double T; }
    readonly List<Spada> spada = new();
    readonly Slad?[] slad = new Slad?[2];
    readonly Node3D[] punktSladu = new Node3D[2];
    int poprzUzbr = -1, poprzWyb = -1;
    AudioStreamPlayer3D stuk = null!, drzwi = null!;
    float poprzDrzwi;

    public override void _Ready()
    {
        for (int i = 0; i < 2; i++)
        {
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
        if (poprzUzbr >= 0)
        {
            int zniklo = poprzUzbr & ~uz;
            for (int b = 0; b < 6; b++)
            {
                if ((zniklo & (1 << b)) == 0) continue;
                if (KomoraUrwana(b % 2)) continue;
                bool torp = b < 2;
                var m = torp ? Systemy.PunktTorpedy(b) : Systemy.PunktBomby(b - 2);
                var w = new MeshInstance3D { Mesh = torp ? SamolotWizual.MeshTorpedy : SamolotWizual.MeshBomby, Quaternion = SamolotWizual.Kwat(qSam) };
                AddChild(w);
                spada.Add(new Spada { Poz = pozSam + qSam.Obroc(m - srodekM), V = vSam, W = w, Torpeda = torp, Strona = b % 2 });
                stuk.Position = new Vector3((float)m.X, (float)m.Y, (float)m.Z);
                stuk.Play();
            }
        }
        poprzUzbr = uz;
        for (int n = spada.Count - 1; n >= 0; n--)
        {
            var s = spada[n];
            // u gracza w sieci wiadomość o urwanej gondoli bywa chwilę późniejsza niż o zniknięciu ładunku
            if ((s.T += dt) < 0.4 && KomoraUrwana(s.Strona)) { s.W.QueueFree(); spada.RemoveAt(n); continue; }
            double v = s.V.Dl;
            s.V += (new W3(0, -9.81, 0) + (v > 1 ? s.V * (-(9.81 / (85.0 * 85.0)) * v) : W3.Zero)) * dt;
            s.Poz += s.V * dt;
            if (s.Poz.Y < Ocean.Wysokosc(s.Poz.X, s.Poz.Z, czas) || s.Poz.Y < -5) { s.W.QueueFree(); spada.RemoveAt(n); continue; }
            s.W.Position = SamolotWizual.Wek(s.Poz - poczatek);
            // schodzi z zaczepu w położeniu samolotu, potem statecznik ustawia ją nosem (−Z) wzdłuż lotu
            var kier = SamolotWizual.Wek(s.V).Normalized();
            if (kier.LengthSquared() > 0.5f)
            {
                var cel = Basis.LookingAt(kier, Math.Abs(kier.Y) > 0.98f ? Vector3.Right : Vector3.Up).GetRotationQuaternion();
                s.W.Quaternion = s.W.Quaternion.Slerp(cel, (float)(1 - Math.Exp(-dt / 0.8)));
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
            // salwa: telemetria niesie tylko ostatnie miejsce, więc pozostałe bomby padają obok (rozrzut zgadnięty), dźwięk jeden
            int ile = Math.Clamp(wyb - poprzWyb, 1, 4);
            for (int n = 0; n < ile; n++)
            {
                double kat = n * 2.4 + wyb, r = n == 0 ? 0 : 9 + 5 * n;
                var g = new W3(p.X + r * Math.Sin(kat), 0, p.Z + r * Math.Cos(kat));
                g.Y = Ocean.Wysokosc(g.X, g.Z, czas);
                Walka.Wybuch(g, (int)tel[Tel.WybRodzaj], poczatek, pozSam, n == 0);
            }
        }
        poprzWyb = wyb;
        // silnik drzwi komór bombowych
        float d = tel[Tel.DrzwiBomb] + tel[Tel.DrzwiBombP];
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
