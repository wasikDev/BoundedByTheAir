// Głos oficera w baraku odpraw: nagrania ElevenLabs (assets/audio/glosy/oficer, cięcie tools/audio/tnij_glosy.py) puszczane po kolei
// z miejsca, w którym stoi. Które kawałki tworzą zdanie, mówi Sim/Odprawa.cs. Mówi po angielsku, jak radio; napis zostaje polski.
// Bez filtra słuchawek i bez pogłosu. Każdy gracz słucha swojej odprawy, więc nic nie idzie przez sieć.
using System.Collections.Generic;
using System.Linq;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public sealed class GlosOficera
{
    const double Przerwa = 0.55, PrzerwaKawalka = 0.02;      // po zdaniu i między kawałkami [s] (zgadnięte)
    AudioStreamPlayer3D? gracz;
    ZdanieOdprawy? zdanie; int nr; double czeka;
    readonly Dictionary<string, AudioStream?> nagrania = new();

    AudioStream? Nagranie(string n)
    {
        if (nagrania.TryGetValue(n, out var s)) return s;
        string p = $"res://assets/audio/glosy/oficer/{n}.ogg";
        return nagrania[n] = ResourceLoader.Exists(p) ? GD.Load<AudioStream>(p) : null;
    }

    /// <summary>Czy całe zdanie ma nagrania; bez choćby jednego kawałka zostaje sam napis.</summary>
    public bool Nagrane(ZdanieOdprawy z) => z.Glos.Length > 0 && z.Glos.All(n => Nagranie(n) != null);

    /// <summary>Czy nagranie tego zdania jeszcze trwa (albo dopiero się zacznie).</summary>
    public bool Mowi(ZdanieOdprawy z) => Nagrane(z) && (!ReferenceEquals(z, zdanie) || nr < z.Glos.Length || czeka > 0 || gracz is { Playing: true });

    public void Cisza() { zdanie = null; gracz?.Stop(); }

    /// <summary>Co klatkę: nowe zdanie zaczyna mówić od początku, null ucisza oficera.</summary>
    public void Krok(ZdanieOdprawy? z, Node3D baza, double dt)
    {
        if (!ReferenceEquals(z, zdanie)) { Cisza(); zdanie = z; nr = 0; czeka = 0; }
        if (z == null || !Nagrane(z)) return;
        if (gracz == null)
        {
            gracz = new AudioStreamPlayer3D
            {
                Bus = Ustawienia.SzynaEfekty, UnitSize = 5, MaxDistance = 40, VolumeDb = 4,
                Position = new Vector3((float)BazaLadowa.Oficer.X, (float)BazaLadowa.Oficer.Y + 1.6f, (float)BazaLadowa.Oficer.Z),
            };
            baza.AddChild(gracz);
        }
        if (gracz.Playing || (czeka -= dt) > 0 || nr >= z.Glos.Length) return;
        gracz.Stream = Nagranie(z.Glos[nr++]); gracz.Play();
        czeka = nr == z.Glos.Length ? Przerwa : PrzerwaKawalka;
    }
}
