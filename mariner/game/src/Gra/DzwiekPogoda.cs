// Dźwięki pogody (biblioteka nagrań): deszcz bębniący o poszycie w kabinie, ulewa na zewnątrz, wichura przy silnym wietrze,
// grzmot po błyskawicy z opóźnieniem dźwięku (343 m/s): trzask z bliska, łoskot ze średniej odległości, dudnienie z daleka.
// 2026-12-24 (user: „burza zbyt cicha”): grzmoty mają RMS ok. −11 dB (silniki w kabinie w przelocie ok. −17, policzone z głośności w kodzie) i słabną łagodniej niż 1/r,
// bo inaczej wszystko dalej niż 3 km ginęło pod silnikami. Głośności dobrane z pomiaru plików, nie z odsłuchu w grze.
// Dane: Gra/SwiatPogoda.cs (deszcz przy kamerze, wyładowania).
using System;
using System.Collections.Generic;
using Godot;

namespace Mariner.Gra;

public partial class Dzwiek
{
    AudioStreamPlayer? deszczKab, deszczZew;
    AudioStreamPlayer? wichura;
    readonly AudioStream?[][] sGrzmoty = new AudioStream?[3][];   // [blisko, średnio, daleko][wariant]
    const double BliskoM = 1800, SrednioM = 6500;
    readonly List<AudioStreamPlayer> grzmoty = new();
    readonly List<(double kiedy, float db, float ton, AudioStream? s)> kolejkaGrzmotow = new();
    double zegarPogody, glDeszczKab, glDeszczZew, glWichura;
    int ostatniBlysk = -1;
    bool pogodaGotowa;

    void ZbudujPogode()
    {
        pogodaGotowa = true;
        if (Nagranie("deszcz_kadlub", true) is AudioStream dk) { deszczKab = new AudioStreamPlayer { Stream = dk, Bus = Ustawienia.SzynaEfekty, VolumeDb = -80 }; AddChild(deszczKab); }
        if (Nagranie("deszcz_zewn", true) is AudioStream dz) { deszczZew = new AudioStreamPlayer { Stream = dz, Bus = Ustawienia.SzynaEfekty, VolumeDb = -80 }; AddChild(deszczZew); }
        // szyna Samolot: w kabinie przechodzi przez filtr ścian kadłuba
        if (Nagranie("burza_wichura", true) is AudioStream wi) { wichura = new AudioStreamPlayer { Stream = wi, Bus = Ustawienia.SzynaSamolot, VolumeDb = -80 }; AddChild(wichura); }
        string[] odl = { "blisko", "srednio", "daleko" };
        for (int i = 0; i < odl.Length; i++) sGrzmoty[i] = new[] { Nagranie($"grzmot_{odl[i]}_0", false), Nagranie($"grzmot_{odl[i]}_1", false) };
        for (int i = 0; i < 5; i++)
        {
            var g = new AudioStreamPlayer { Bus = Ustawienia.SzynaEfekty };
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
        Petla(deszczKab, ref glDeszczKab, wKabinie ? Math.Sqrt(d) * 1.0 * tlumSluch : 0, dt);
        Petla(deszczZew, ref glDeszczZew, wKabinie ? 0 : Math.Sqrt(d) * 1.2, dt);
        // wichura od 16 kt (pasat 12–14 kt milczy), pełna przy 28 kt burzy; powolne porywy z trzech niewspółmiernych fal
        double w = Math.Clamp((Mariner.Sim.Pogoda.WiatrKt - 16) / 12, 0, 1), z = zegarPogody;
        double poryw = 0.75 + 0.25 * (0.5 * Math.Sin(z * 0.61) + 0.3 * Math.Sin(z * 1.37 + 1) + 0.2 * Math.Sin(z * 2.9 + 2));
        Petla(wichura, ref glWichura, w * poryw * (wKabinie ? 0.55 * tlumSluch : 0.8), dt);
        if (sw.BlyskNr != ostatniBlysk && sw.BlyskNr >= 0)
        {
            ostatniBlysk = sw.BlyskNr;
            double odl = sw.BlyskOdl;
            int strefa = odl < BliskoM ? 0 : odl < SrednioM ? 1 : 2;
            float db = (float)(4 - 8 * Math.Log10(Math.Max(1, odl / 1200))) - (wKabinie ? 2 : 0);
            float ton = (float)(0.92 + 0.14 * losKrok.NextDouble());
            kolejkaGrzmotow.Add((zegarPogody + odl / 343.0, db, ton, sGrzmoty[strefa][losKrok.Next(2)]));
        }
        for (int i = kolejkaGrzmotow.Count - 1; i >= 0; i--)
        {
            if (kolejkaGrzmotow[i].kiedy > zegarPogody) continue;
            var (_, db, ton, st) = kolejkaGrzmotow[i];
            kolejkaGrzmotow.RemoveAt(i);
            foreach (var g in grzmoty)
                if (!g.Playing && st != null) { g.Stream = st; g.VolumeDb = db; g.PitchScale = ton; g.Play(); break; }
        }
    }
}
