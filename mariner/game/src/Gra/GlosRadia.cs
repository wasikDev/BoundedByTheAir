// Głosy w słuchawkach pilotów (nadajnik-odbiornik ATA, pulpit 2): wieża, drugi Mariner na kanale patrolu, tender.
// Nagrania ElevenLabs (2026-12-20, tools/audio/tnij_glosy.py → assets/audio/glosy/<glos>/<kawałek>.ogg): każda kwestia
// i cyfry 0–9 osobno; liczby z gry (wiatr, ciśnienie, stan morza) składane cyfra po cyfrze, jak w prawdziwej frazeologii.
// Tekst na ekranie zostaje polski (Sim/SystemyPulpit.cs), tu tylko rozpoznajemy, którą kwestię odtworzyć.
// Szyna „Sluchawki” (→ Radio, więc działa suwak „Słuchawki radia”): pasmo 300–3000 Hz, lekkie nasycenie;
// interkom (meldunki załogi) tą samą szyną, z cichszym szumem.
// Pod głosem radia szum nośnej, na końcu krótki „pssst” zwolnionego przycisku nadawania.
using System;
using System.Collections.Generic;
using Godot;
using Mariner.Audio;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class Dzwiek
{
    public const string SzynaSluchawki = "Sluchawki";
    const string KatalogGlosow = "res://assets/audio/glosy/";
    AudioStreamPlayer? glosGracz, szumGracz, ogonGracz;
    readonly Queue<(AudioStream st, float db, float szum)> glosKolejka = new();
    readonly Dictionary<string, AudioStream?> glosy = new();
    bool glosPrzerwa;

    void ZbudujGlosy()
    {
        int b = AudioServer.GetBusIndex(SzynaSluchawki);
        if (b < 0)
        {
            AudioServer.AddBus();
            b = AudioServer.BusCount - 1;
            AudioServer.SetBusName(b, SzynaSluchawki);
            AudioServer.SetBusSend(b, Ustawienia.SzynaRadio);
            AudioServer.AddBusEffect(b, new AudioEffectHighPassFilter { CutoffHz = 300, Db = AudioEffectFilter.FilterDB.Filter24Db });
            AudioServer.AddBusEffect(b, new AudioEffectLowPassFilter { CutoffHz = 3000, Db = AudioEffectFilter.FilterDB.Filter24Db });
            AudioServer.AddBusEffect(b, new AudioEffectDistortion { Mode = AudioEffectDistortion.ModeEnum.Overdrive, Drive = 0.25f, PreGain = 2, PostGain = -4, KeepHfHz = 16000 });
        }
        glosGracz = new AudioStreamPlayer { Bus = SzynaSluchawki };
        glosGracz.Finished += NastepnyKawalek;
        var rng = new Random(11);
        var szum = new float[Synteza.Fs];
        double p = 0;
        for (int i = 0; i < szum.Length; i++) { p = 0.6 * p + 0.4 * (rng.NextDouble() * 2 - 1); szum[i] = (float)(0.10 * p); }
        szumGracz = new AudioStreamPlayer { Stream = Strumien(szum, true), Bus = SzynaSluchawki, VolumeDb = -80 };
        int n = Synteza.Fs / 10;
        var ogon = new float[n];
        for (int i = 0; i < n; i++) ogon[i] = (float)((rng.NextDouble() * 2 - 1) * 0.5 * (1 - (double)i / n));
        ogonGracz = new AudioStreamPlayer { Stream = Strumien(ogon, false), Bus = SzynaSluchawki };
        AddChild(glosGracz); AddChild(szumGracz); AddChild(ogonGracz);
    }

    AudioStream? Glos(string glos, string kawalek)
    {
        string k = glos + "/" + kawalek;
        if (glosy.TryGetValue(k, out var s)) return s;
        string p = KatalogGlosow + k + ".ogg";
        s = ResourceLoader.Exists(p) ? GD.Load<AudioStream>(p) : null;
        glosy[k] = s;
        return s;
    }

    /// <summary>Odtwarza w słuchawkach pilota kwestię z meldunku (tekst bez przedrostka „ATA ”); glosnosc = pokrętło ATA 0–1.</summary>
    public void GlosRadia(string tekst, float glosnosc) => Odtworz(GlosyRadia.Kwestie(tekst), Db(Math.Clamp(glosnosc * 1.6, 0.05, 1.6)), -22);

    /// <summary>Meldunek załogi przez interkom (słychać na każdym stanowisku); bez głosu, jeśli meldunek nie ma nagrania.</summary>
    public void GlosInterkom(string tekst) => Odtworz(GlosyRadia.Interkom(tekst), 0, -32);

    void Odtworz(List<(string glos, string kawalek)> lista, float db, float szumDb)
    {
        if (glosGracz == null) ZbudujGlosy();
        if (lista.Count == 0) return;
        if (glosKolejka.Count > 24) return;   // lawina meldunków: nie zalegamy z głosem minutami
        foreach (var (g, k) in lista)
            if (Glos(g, k) is AudioStream s) glosKolejka.Enqueue((s, db, szumDb));
        glosKolejka.Enqueue((null!, db, szumDb));     // znacznik końca nadania (puszczony przycisk)
        if (!glosGracz!.Playing && !glosPrzerwa) NastepnyKawalek();
    }

    void NastepnyKawalek()
    {
        if (glosGracz == null || szumGracz == null || ogonGracz == null) return;
        if (glosKolejka.Count == 0) { szumGracz.Stop(); return; }
        var (st, db, szum) = glosKolejka.Dequeue();
        if (st == null)
        {   // koniec nadania: „pssst” i chwila ciszy przed następnym
            szumGracz.Stop();
            ogonGracz.VolumeDb = db + szum + 12; ogonGracz.Play();
            glosPrzerwa = true;
            GetTree().CreateTimer(0.6).Timeout += () => { glosPrzerwa = false; NastepnyKawalek(); };
            return;
        }
        if (!szumGracz.Playing) { szumGracz.VolumeDb = db + szum; szumGracz.Play(); }
        glosGracz.Stream = st; glosGracz.VolumeDb = db; glosGracz.Play();
    }
}
