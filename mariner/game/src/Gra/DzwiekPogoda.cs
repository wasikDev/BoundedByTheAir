// Dźwięki pogody (biblioteka nagrań): deszcz bębniący o poszycie w kabinie, ulewa na zewnątrz, grzmot po błyskawicy
// z opóźnieniem dźwięku (343 m/s) i ciszej z daleka. Dane: Gra/SwiatPogoda.cs (deszcz przy kamerze, wyładowania).
using System;
using System.Collections.Generic;
using Godot;

namespace Mariner.Gra;

public partial class Dzwiek
{
    AudioStreamPlayer? deszczKab, deszczZew;
    AudioStream? sGrzmot;
    readonly List<AudioStreamPlayer> grzmoty = new();
    readonly List<(double kiedy, float db, float ton)> kolejkaGrzmotow = new();
    double zegarPogody, glDeszczKab, glDeszczZew;
    int ostatniBlysk = -1;
    bool pogodaGotowa;

    void ZbudujPogode()
    {
        pogodaGotowa = true;
        if (Nagranie("deszcz_kadlub", true) is AudioStream dk) { deszczKab = new AudioStreamPlayer { Stream = dk, Bus = Ustawienia.SzynaEfekty, VolumeDb = -80 }; AddChild(deszczKab); }
        if (Nagranie("deszcz_zewn", true) is AudioStream dz) { deszczZew = new AudioStreamPlayer { Stream = dz, Bus = Ustawienia.SzynaEfekty, VolumeDb = -80 }; AddChild(deszczZew); }
        sGrzmot = Nagranie("grzmot", false);
        for (int i = 0; i < 3 && sGrzmot != null; i++)
        {
            var g = new AudioStreamPlayer { Stream = sGrzmot, Bus = Ustawienia.SzynaEfekty };
            AddChild(g); grzmoty.Add(g);
        }
    }

    static void Petla(AudioStreamPlayer? p, ref double gl, double cel, double dt)
    {
        if (p == null) return;
        gl += (cel - gl) * Math.Min(1, dt * 1.5);
        if (gl < 0.01) { if (p.Playing) p.Stop(); return; }
        if (!p.Playing) p.Play((float)(new Random().NextDouble() * 8));
        p.VolumeDb = (float)(20 * Math.Log10(gl));
    }

    /// <summary>Co klatkę (host i klient).</summary>
    public void AktualizujPogode(Swiat sw, bool wKabinie, double dt)
    {
        if (!pogodaGotowa) ZbudujPogode();
        zegarPogody += dt;
        double d = sw.DeszczTu;
        Petla(deszczKab, ref glDeszczKab, wKabinie ? Math.Sqrt(d) * 0.9 * tlumSluch : 0, dt);
        Petla(deszczZew, ref glDeszczZew, wKabinie ? 0 : Math.Sqrt(d) * 0.8, dt);
        if (sw.BlyskNr != ostatniBlysk && sw.BlyskNr >= 0)
        {
            ostatniBlysk = sw.BlyskNr;
            double odl = sw.BlyskOdl;
            float db = (float)(-20 * Math.Log10(Math.Max(1, odl / 2000))) - (wKabinie ? 5 : 0) - 2;
            kolejkaGrzmotow.Add((zegarPogody + odl / 343.0, db, (float)Math.Clamp(1.05 - odl / 30000, 0.7, 1.05)));
        }
        for (int i = kolejkaGrzmotow.Count - 1; i >= 0; i--)
        {
            if (kolejkaGrzmotow[i].kiedy > zegarPogody) continue;
            var (_, db, ton) = kolejkaGrzmotow[i];
            kolejkaGrzmotow.RemoveAt(i);
            foreach (var g in grzmoty)
                if (!g.Playing) { g.VolumeDb = db; g.PitchScale = ton; g.Play(); break; }
        }
    }
}
