// Słuchawki radiooperatora: szum, ton stacji kluczowany alfabetem Morse'a (Radio.Kluczuje z zegara misji),
// podsłuch własnego klucza. Generowane na bieżąco (AudioStreamGenerator), słychać tylko przy stanowisku radia.
using System;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class Dzwiek
{
    AudioStreamPlayer? radioGracz;
    AudioStreamGeneratorPlayback? radioWyj;
    double faza, zegarRadia, glosnoscRadia, szumF;
    readonly Random los = new(5);
    const int FsRadio = 22050;

    void ZbudujRadio()
    {
        var gen = new AudioStreamGenerator { MixRate = FsRadio, BufferLength = 0.15f };
        radioGracz = new AudioStreamPlayer { Stream = gen, Bus = Ustawienia.SzynaRadio, VolumeDb = -6 };
        AddChild(radioGracz);
        radioGracz.Play();
        radioWyj = (AudioStreamGeneratorPlayback)radioGracz.GetStreamPlayback();
    }

    /// <summary>Co klatkę: tel z migawki, przyRadiu = gracz siedzi/stoi przy stanowisku radia.</summary>
    public void Radio(float[]? tel, bool przyRadiu, double dt)
    {
        if (radioGracz == null) ZbudujRadio();
        if (radioWyj == null || tel == null || tel.Length < Tel.Ile) return;
        // zegar misji z telemetrii, wygładzony między migawkami (Morse potrzebuje równego czasu)
        double zt = tel[Tel.Zegar];
        if (Math.Abs(zegarRadia - zt) > 0.4) zegarRadia = zt;   // zegarRadia = czas następnej próbki
        double cel = przyRadiu ? 1 : 0;
        int n = radioWyj.GetFramesAvailable();
        if (n <= 0) return;
        float szum = tel[Tel.RadioSzum], syg = tel[Tel.RadioSygnal], tonHz = tel[Tel.RadioTon];
        int stacja = (int)tel[Tel.RadioStacja];
        bool klucz = tel[Tel.RadioKlucz] > 0.5f;
        double odpT = tel[Tel.RadioOdpT];
        double t0 = zegarRadia;
        for (int i = 0; i < n; i++)
        {
            glosnoscRadia += (cel - glosnoscRadia) * 0.0005;
            double t = t0 + (double)i / FsRadio;   // czas tej próbki
            bool nadaje = false;
            if (stacja >= 0 && stacja < Mariner.Sim.Radio.Stacje.Length)
            {
                var st = Mariner.Sim.Radio.Stacje[stacja];
                nadaje = stacja == 1 && odpT >= 0 ? Mariner.Sim.Radio.Kluczuje("R R R", odpT + (t - t0)) : Mariner.Sim.Radio.NadajeTeraz(st, t);
            }
            double v = 0;
            // szum: biały przez prosty filtr (trzaski atmosferyczne)
            double b = los.NextDouble() * 2 - 1;
            szumF += (b - szumF) * 0.35;
            v += szumF * szum * 0.5;
            if (los.NextDouble() < 0.00002 * szum) v += (los.NextDouble() - 0.5) * 1.5 * szum;
            double hz = klucz ? 700 : tonHz;
            faza += 2 * Math.PI * Math.Max(hz, 1) / FsRadio;
            if (faza > 2 * Math.PI) faza -= 2 * Math.PI;
            if (klucz) v += 0.35 * Math.Sin(faza);
            else if (nadaje && tonHz > 0) v += syg * 0.6 * Math.Sin(faza);
            else if (nadaje) v += syg * 0.3 * szumF;   // stacja CW bez generatora dudnień: tylko szelest nośnej
            float o = (float)(Math.Clamp(v, -1, 1) * glosnoscRadia);
            radioWyj.PushFrame(new Vector2(o, o));
        }
        zegarRadia = t0 + (double)n / FsRadio;
    }
}
