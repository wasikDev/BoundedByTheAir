// Dźwięk napędu wieżyczek: pompa (buczy, gdy strzelec trzyma czuwak) i obrót (wycie rosnące z prędkością), z Sim/NapedWiezy.cs.
// Własną słychać z bliska, cudze cicho przez kadłub, z zewnątrz wcale. Głośności policzone z plików (pętle mają −20 dBFS RMS), zgadnięte.
using System;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public sealed class DzwiekWiezy
{
    const float Jednostka = 0.8f, Zasieg = 14;   // m: w odległości głowy strzelca pełna głośność, przez kilka metrów kadłuba cicho
    const double GlosPompy = 0.35, GlosObrotu = 1.1;
    readonly AudioStreamPlayer3D? pompa, obrot;

    public DzwiekWiezy(Node3D wnetrze, Vector3 os, int nr)
    {
        pompa = Gracz(wnetrze, "wieza_pompa", os, nr);
        obrot = Gracz(wnetrze, "wieza_obrot", os, nr);
    }

    static AudioStreamPlayer3D? Gracz(Node3D rodzic, string nazwa, Vector3 os, int nr)
    {
        if (Dzwiek.Petla(nazwa) is not { } s) return null;
        var p = new AudioStreamPlayer3D
        {
            Stream = s, Position = os, Bus = Ustawienia.SzynaEfekty, UnitSize = Jednostka, MaxDb = 3, VolumeDb = -80, MaxDistance = Zasieg,
            AttenuationModel = AudioStreamPlayer3D.AttenuationModelEnum.InverseDistance,
        };
        rodzic.AddChild(p);
        p.Play(nr * 1.7f);   // każda od innego miejsca, żeby trzy naraz nie grały równo
        return p;
    }

    public void Krok(NapedWiezy n, bool slychac)
    {
        double ruch = n.Ruch;
        // pod obciążeniem pompa lekko zwalnia
        Ustaw(pompa, slychac ? GlosPompy * n.Pompa * n.Pompa : 0, 0.55 + 0.45 * n.Pompa - 0.05 * ruch);
        Ustaw(obrot, slychac ? GlosObrotu * Math.Pow(ruch, 0.7) : 0, 0.65 + 0.45 * ruch);
    }

    static void Ustaw(AudioStreamPlayer3D? p, double glos, double wys)
    {
        if (p == null) return;
        p.VolumeDb = glos < 0.0005 ? -80 : (float)(20 * Math.Log10(glos));
        p.PitchScale = (float)wys;
    }
}
