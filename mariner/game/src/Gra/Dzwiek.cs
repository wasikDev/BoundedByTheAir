// Dźwięk samolotu: zapętlone próbki z syntezy (src/Audio/Synteza.cs), sterowane telemetrią,
// więc host i klienci słyszą to samo bez dodatkowego ruchu w sieci. Węzeł leży w układzie modelu,
// silniki grają z miejsca śmigieł. W kabinie szyna "Samolot" przechodzi przez filtr dolnoprzepustowy (ściany kadłuba).
using System;
using Godot;
using Mariner.Audio;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class Dzwiek : Node3D
{
    const string Szyna = Ustawienia.SzynaSamolot;
    readonly AudioStreamPlayer3D[] silnik = new AudioStreamPlayer3D[2], smiglo = new AudioStreamPlayer3D[2];
    AudioStreamPlayer wiatr = null!, woda = null!;
    AudioStreamWav trzask = null!, plusk = null!;
    AudioEffectLowPassFilter filtr = null!;
    readonly double[] gl = new double[6];
    bool poprzNaWodzie; double wPowietrzuS;

    public void Zbuduj(Geometria geo)
    {
        int bus = Ustawienia.Szyna(Szyna);   // głośność szyn ustawia menu Ustawienia (Samolot, Efekty, Radio)
        if (AudioServer.GetBusEffectCount(bus) > 0 && AudioServer.GetBusEffect(bus, 0) is AudioEffectLowPassFilter f) filtr = f;
        else
        {
            filtr = new AudioEffectLowPassFilter { CutoffHz = 20000 };
            AudioServer.AddBusEffect(bus, filtr, 0);
        }

        Ustawienia.Szyna(Ustawienia.SzynaEfekty); Ustawienia.Szyna(Ustawienia.SzynaRadio);
        var sSil = Strumien(Synteza.Silnik(), true);
        var sSil2 = Strumien(Synteza.Silnik(7), true);   // drugi silnik trochę inny, żeby nie dudniły identycznie
        var sSm = Strumien(Synteza.Smiglo(), true);
        string[] strony = { "L", "R" };
        for (int i = 0; i < 2; i++)
        {
            var poz = geo.Smigla.TryGetValue(strony[i], out var sm) ? new Vector3((float)sm.Srodek[0], (float)sm.Srodek[1], (float)sm.Srodek[2] + 1.5f) : new Vector3(i == 0 ? -4.4f : 4.4f, 5.5f, 4f);
            silnik[i] = Gracz3D(i == 0 ? sSil : sSil2, poz);
            smiglo[i] = Gracz3D(sSm, poz - new Vector3(0, 0, 1.5f));
        }
        wiatr = new AudioStreamPlayer { Stream = Strumien(Synteza.Wiatr(), true), Bus = Szyna, VolumeDb = -80, Autoplay = true };
        woda = new AudioStreamPlayer { Stream = Strumien(Synteza.Woda(), true), Bus = Szyna, VolumeDb = -80, Autoplay = true };
        AddChild(wiatr); AddChild(woda);
        trzask = Strumien(Synteza.Trzask(), false);
        plusk = Strumien(Synteza.Plusk(), false);
        ZbudujBiblioteke(geo);
        if (biblioteka)
        {
            // 2026-12-19 (prośba użytkownika): synteza samolotu całkiem wyłączona, grają tylko nagrania
            foreach (var p in silnik) { p.Autoplay = false; p.Stop(); }
            foreach (var p in smiglo) { p.Autoplay = false; p.Stop(); }
            wiatr.Autoplay = false; wiatr.Stop(); woda.Autoplay = false; woda.Stop();
            if (Nagranie("trzask_konstrukcji", false) is AudioStream t) trzaskNagr = t;
            if (Nagranie("meldunek", false) is AudioStream m) meldunekNagr = m;
            if (Nagranie("woda_uderzenie", false) is AudioStream u) pluskNagr = u;
        }
    }

    AudioStream? trzaskNagr, meldunekNagr, pluskNagr;

    static AudioStreamWav Strumien(float[] s, bool petla) => new()
    {
        Data = Synteza.Pcm16(s), Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = Synteza.Fs, Stereo = false,
        LoopMode = petla ? AudioStreamWav.LoopModeEnum.Forward : AudioStreamWav.LoopModeEnum.Disabled, LoopBegin = 0, LoopEnd = petla ? s.Length : 0,
    };

    AudioStreamPlayer3D Gracz3D(AudioStream st, Vector3 poz)
    {
        var p = new AudioStreamPlayer3D
        {
            Stream = st, Position = poz, Bus = Szyna, UnitSize = 25, MaxDb = 6, VolumeDb = -80, Autoplay = true,
            AttenuationModel = AudioStreamPlayer3D.AttenuationModelEnum.InverseDistance, MaxDistance = 6000,
        };
        AddChild(p);
        return p;
    }

    static float Db(double a) => a <= 1e-4 ? -80 : (float)(20 * Math.Log10(a));

    void Ustaw(int k, AudioStreamPlayer3D p, double wys, double glos, double dt)
    {
        gl[k] += (glos - gl[k]) * Math.Min(1, dt * 8);
        p.PitchScale = (float)wys;
        p.VolumeDb = Db(gl[k]);
    }

    void Ustaw(int k, AudioStreamPlayer p, double wys, double glos, double dt)
    {
        gl[k] += (glos - gl[k]) * Math.Min(1, dt * 6);
        p.PitchScale = (float)wys;
        p.VolumeDb = Db(gl[k]);
    }

    bool sluchawki;          // gracz przy stanowisku radia (ustawia Radio)
    double tlumSluch = 1;
    /// <summary>0..1: głowa przy otwartej szybce albo włazie — głośniejsze silniki, szum wiatru i jaśniejsze brzmienie (Gra/KokpitWlazy.cs).</summary>
    public float Przewiew;

    /// <summary>Co klatkę, z telemetrii (host i klient).</summary>
    public void Aktualizuj(float[]? tel, bool wKabinie, double dt)
    {
        if (tel == null || tel.Length < Tel.Ile) return;
        // 2026-12-14 pomiar (testy: glosnosci): w kabinie przy starcie silniki+śmigła dochodziły do ~0 dBFS RMS (przesterowanie
        // przy szczytach), a kliknięcia przełączników ginęły ~18 dB pod nimi. W kabinie silniki −4 dB; w słuchawkach radia
        // (przy stanowisku radia) jeszcze −8 dB, jak tłumienie słuchawek, żeby było słychać Morse’a.
        double kab = wKabinie ? 0.63 + 0.25 * Przewiew : 1.0;
        tlumSluch += ((sluchawki ? 0.4 : 1.0) - tlumSluch) * Math.Min(1, dt * 3);
        kab *= tlumSluch;
        for (int i = 0; i < 2; i++)
        {
            // z biblioteką nagrań synteza milczy, wszystko grają nagrania (DzwiekBiblioteka.cs)
            Miks.Silnik(tel[Tel.Obr0 + i], tel[Tel.Moc0 + i], out double w, out double g);
            Ustaw(i, silnik[i], w, biblioteka ? 0 : g * kab, dt);
            Miks.Smiglo(tel[Tel.Obr0 + i], tel[Tel.Moc0 + i], out w, out g);
            Ustaw(2 + i, smiglo[i], w, biblioteka ? 0 : g * kab, dt);
        }
        Miks.Wiatr(tel[Tel.Tas], out double ww, out double gw);
        Ustaw(4, wiatr, ww, biblioteka ? 0 : gw * (wKabinie ? 0.6 * tlumSluch : 1.0), dt);
        bool naWodzie = tel[Tel.NaWodzie] > 0.5f;
        Miks.Woda(naWodzie, tel[Tel.PoWodzie], out double wo, out double go);
        Ustaw(5, woda, wo, biblioteka ? 0 : go, dt);
        if (naWodzie && !poprzNaWodzie && wPowietrzuS > 1.5 && tel[Tel.PoWodzie] > 30)   // krótkie skoki po falach: UderzenieFali
        {
            Plusk(GlobalPosition, Math.Clamp(-tel[Tel.Vy] / 3f, 0.3f, 1.2f));
            UderzenieDna(Math.Clamp(-tel[Tel.Vy] / 3f, 0.3f, 1.2f));
            if (-tel[Tel.Vy] >= 2.7f) Efekt("woda_uderzenie_mocne", 0.6);   // twarde uderzenie: dodatkowy łoskot kadłuba
        }
        // lina kotwicy pod naciągiem (bit 2 telemetrii kotwicy) i wiosła załogi w pontonie (bit 4 „awaryjnych”)
        linaCd -= dt; wioslaCd -= dt;
        if (((int)tel[Tel.Kotwica] & 2) != 0 && linaCd <= 0) { Efekt("lina_napieta", 0.5); linaCd = 7; }
        if (((int)tel[Tel.Awaryjne] & 4) != 0 && naWodzie && wioslaCd <= 0) { Efekt("wiosla", 0.35); wioslaCd = 5.5; }
        wPowietrzuS = naWodzie ? 0 : wPowietrzuS + dt;
        AktualizujBiblioteke(tel, wKabinie, kab, dt);
        poprzNaWodzie = naWodzie;
        float cel = wKabinie ? 2200 + 7000 * Przewiew : 20000;
        filtr.CutoffHz += (cel - filtr.CutoffHz) * (float)Math.Min(1, dt * 10);
    }

    /// <summary>Trzask pęknięcia konstrukcji (słychać w całym samolocie).</summary>
    public void Trzask(float sila)
    {
        var st = sila < 0.2f ? meldunekNagr ?? trzask : trzaskNagr ?? trzask;   // słaby = nowy meldunek (przekaźnik), mocny = pęknięcie
        var p = new AudioStreamPlayer { Stream = st, Bus = Ustawienia.SzynaEfekty, VolumeDb = Db(sila < 0.2f && meldunekNagr != null ? 0.5 : sila) };
        AddChild(p);
        p.Play();
        p.Finished += p.QueueFree;
    }

    /// <summary>Plusk w danym miejscu świata (kawałek wpadający do wody, przyziemienie).</summary>
    public void Plusk(Vector3 gdzie, float sila)
    {
        var p = new AudioStreamPlayer3D { Stream = pluskNagr ?? plusk, Bus = Ustawienia.SzynaEfekty, UnitSize = 30, VolumeDb = Db(sila), MaxDistance = 4000 };
        GetTree().CurrentScene.AddChild(p);
        p.GlobalPosition = gdzie;
        p.Play();
        p.Finished += p.QueueFree;
    }
}
