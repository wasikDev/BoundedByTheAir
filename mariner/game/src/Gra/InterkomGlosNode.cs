// Rozmowa głosowa przez interkom (2026-12-24). Mikrofon → szyna „Mikrofon” (wyciszona) z AudioEffectCapture → mono 8 kHz µ-law
// (Sim/InterkomGlos.cs) → paczki 20 ms przez Siec.WyslijGlos → host rozsyła → u odbiorcy AudioStreamGenerator na szynie „Interkom”
// (pasmo 300–3000 Hz, lekkie nasycenie, dalej do szyny Radio). Mówisz, trzymając klawisz (interkom_ptt), przycisk na wolancie
// z wtyczką mikrofonu, rączkę PULL (piloci) albo RL-24 (radio). Mikrofon otwiera się dopiero przy pierwszym naciśnięciu.
// Windows: system musi pozwalać aplikacjom klasycznym na mikrofon (Ustawienia → Prywatność → Mikrofon); urządzenie = domyślne systemu.
using System;
using System.Collections.Generic;
using Godot;
using Mariner.Sim;
using Mariner.Ustawienia;

namespace Mariner.Gra;

public partial class InterkomGlosNode : Node
{
    public const string SzynaMikrofon = "Mikrofon", SzynaInterkom = "Interkom";
    const int Prebufor = 3 * InterkomGlos.PaczkaProbek;          // 60 ms zanim zacznie grać (wyrównanie jittera)
    const int MaksKolejka = 25 * InterkomGlos.PaczkaProbek;      // 500 ms: dalej gubimy najstarsze, żeby opóźnienie nie rosło
    

    const double CisZaPo = 0.35;                                 // s bez paczek = rozmówca skończył

    Siec siec = null!;
    AudioEffectCapture? zapis;
    AudioStreamPlayer? mik;
    InterkomGlos.Decymator? decymator;
    readonly List<float> wyj = new();
    readonly List<float> bufor = new();
    public bool Nadaje { get; private set; }
    public string Stan { get; private set; } = "";      // do napisu przy mnie: czemu nie nadaję
    bool brakMikrofonu;

    sealed class Mowca
    {
        public AudioStreamPlayer P = null!;
        public AudioStreamGeneratorPlayback? Pb;
        public readonly List<float> Kolejka = new();
        public bool Gra;
        public double Ostatnia;
        public double Frac;
        public float Prev;
    }
    readonly Dictionary<long, Mowca> mowcy = new();
    double czas;

    public void Zbuduj(Siec s)
    {
        siec = s;
        siec.GlosOdebrany += Odebrano;
        Ustawienia.Szyna(SzynaInterkom);
        int b = AudioServer.GetBusIndex(SzynaInterkom);
        AudioServer.SetBusSend(b, Ustawienia.SzynaRadio);
        AudioServer.AddBusEffect(b, new AudioEffectHighPassFilter { CutoffHz = 300, Db = AudioEffectFilter.FilterDB.Filter24Db });
        AudioServer.AddBusEffect(b, new AudioEffectLowPassFilter { CutoffHz = 3000, Db = AudioEffectFilter.FilterDB.Filter24Db });
        AudioServer.AddBusEffect(b, new AudioEffectDistortion { Mode = AudioEffectDistortion.ModeEnum.Overdrive, Drive = 0.2f, PreGain = 1, PostGain = -3, KeepHfHz = 16000 });
    }

    void OtworzMikrofon()
    {
        if (mik != null || brakMikrofonu) return;
        if (AudioServer.GetInputDeviceList().Length == 0) { brakMikrofonu = true; return; }
        int b = Ustawienia.Szyna(SzynaMikrofon);
        zapis = new AudioEffectCapture { BufferLength = 0.3f };
        AudioServer.AddBusEffect(b, zapis);
        AudioServer.SetBusMute(b, true);   // jak w przykładzie nagrywania Godota: przechwyt działa, a nic nie wraca do głośników
        mik = new AudioStreamPlayer { Stream = new AudioStreamMicrophone(), Bus = SzynaMikrofon };
        AddChild(mik);
        mik.Play();
        decymator = new InterkomGlos.Decymator(AudioServer.GetMixRate());
    }

    /// <summary>Co klatkę. ptt = żądanie nadawania (klawisz lub przycisk w kabinie); brak = powód odmowy (pusty, jeśli można);
    /// slyszalnosc = głośność w moich słuchawkach (0 = nic nie słychać).</summary>
    public void Aktualizuj(double dt, bool ptt, string brak, float slyszalnosc, UstawieniaDane u)
    {
        czas += dt;
        Stan = "";
        bool chce = ptt && u.Interkom;
        if (chce && brak != "") { Stan = "INTERKOM: " + brak; chce = false; }
        if (chce) OtworzMikrofon();
        if (chce && brakMikrofonu) { Stan = "INTERKOM: brak mikrofonu (urządzenie wejściowe systemu)"; chce = false; }
        if (chce && zapis != null) { Nadawaj(u.CzuloscMikrofonu / 100f); Stan = "NADAJESZ przez interkom"; }
        else if (zapis != null)
        {
            if (Nadaje) { bufor.Clear(); decymator?.Zeruj(); }
            int ile = zapis.GetFramesAvailable();
            if (ile > 0) zapis.ClearBuffer();   // nie zbieraj opóźnienia, gdy nie nadajesz
        }
        Nadaje = chce;
        Graj(dt, u.Interkom ? slyszalnosc * u.GlosInterkomu / 100f : 0);
    }

    void Nadawaj(float wzmocnienie)
    {
        int ile = zapis!.GetFramesAvailable();
        if (ile <= 0) return;
        var ramki = zapis.GetBuffer(ile);
        wyj.Clear();
        foreach (var r in ramki) decymator!.Dodaj((r.X + r.Y) * 0.5f * wzmocnienie, wyj);
        bufor.AddRange(wyj);
        while (bufor.Count >= InterkomGlos.PaczkaProbek)
        {
            var p = new byte[InterkomGlos.PaczkaProbek];
            for (int i = 0; i < p.Length; i++) p[i] = InterkomGlos.KodujMu(MathF.Tanh(bufor[i]));   // miękkie obcięcie zamiast trzasku
            bufor.RemoveRange(0, p.Length);
            siec.WyslijGlos(p);
        }
    }

    // ---------------- odbiór ----------------
    void Odebrano(long nadawca, byte[] paczka)
    {
        if (!mowcy.TryGetValue(nadawca, out var m))
        {
            m = new Mowca();
            m.P = new AudioStreamPlayer { Bus = SzynaInterkom, Stream = new AudioStreamGenerator { MixRate = AudioServer.GetMixRate(), BufferLength = 0.25f } };
            AddChild(m.P);
            m.P.Play();
            m.Pb = m.P.GetStreamPlayback() as AudioStreamGeneratorPlayback;
            mowcy[nadawca] = m;
        }
        m.Ostatnia = czas;
        foreach (var b in paczka) m.Kolejka.Add(InterkomGlos.DekodujMu(b));
        if (m.Kolejka.Count > MaksKolejka) m.Kolejka.RemoveRange(0, m.Kolejka.Count - MaksKolejka);
    }

    void Graj(double dt, float glosnosc)
    {
        double krok = InterkomGlos.Czestotliwosc / (double)AudioServer.GetMixRate();   // próbek 8 kHz na ramkę wyjścia
        foreach (var m in mowcy.Values)
        {
            bool cisza = czas - m.Ostatnia > CisZaPo;
            if (m.Pb == null) continue;
            if (!m.Gra) { if (m.Kolejka.Count >= Prebufor) m.Gra = true; else continue; }
            m.P.VolumeDb = glosnosc <= 0.01f ? -80 : Mathf.LinearToDb(Mathf.Clamp(glosnosc, 0.02f, 2f));
            int wolne = m.Pb.GetFramesAvailable();
            int cap = (int)(AudioServer.GetMixRate() * 0.25);
            if (cap - wolne > AudioServer.GetMixRate() * 0.1) continue;   // w generatorze jest już > 100 ms
            int zuzyte = 0;
            while (wolne > 0 && m.Kolejka.Count - zuzyte >= 2)
            {
                // interpolacja liniowa 8 kHz → częstotliwość miksera
                float a = m.Kolejka[zuzyte], bb = m.Kolejka[zuzyte + 1];
                float v = (float)(a + (bb - a) * m.Frac);
                m.Pb.PushFrame(new Vector2(v, v));
                wolne--;
                m.Frac += krok;
                while (m.Frac >= 1) { m.Frac -= 1; zuzyte++; if (m.Kolejka.Count - zuzyte < 2) break; }
            }
            if (zuzyte > 0) m.Kolejka.RemoveRange(0, Math.Min(zuzyte, m.Kolejka.Count));
            if (m.Kolejka.Count < 2) { m.Gra = false; if (cisza) m.Kolejka.Clear(); }   // koniec nadawania albo niedobór: znów prebufor
        }
    }

    /// <summary>Imiona tych, których teraz słychać (do napisu „INTERKOM: Marek mówi”).</summary>
    public string Mowia()
    {
        string s = "";
        foreach (var (id, m) in mowcy)
        {
            if (czas - m.Ostatnia > CisZaPo) continue;
            string n = siec.Gracze.TryGetValue(id, out var g) ? g.Nazwa : "ktoś";
            s += (s == "" ? "" : ", ") + n;
        }
        return s;
    }

    public override void _ExitTree()
    {
        if (siec != null) siec.GlosOdebrany -= Odebrano;
    }
}
