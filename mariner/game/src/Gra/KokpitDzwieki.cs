// Dźwięki elementów kabiny: klik dźwigienki, zapadka pokrętła, przycisk, osłona, dźwignia kwadrantu, tik koła trymera.
// Dźwięk gra z miejsca elementu (AudioStreamPlayer3D w układzie kabiny), na szynie „Efekty” (suwak w Ustawieniach).
// Wyzwalaczem jest zmiana wartości w stanie kabiny, a nie samo kliknięcie, więc słychać też ruchy innych graczy
// (stan kabiny i tak przychodzi przez sieć) bez żadnego dodatkowego ruchu w sieci. Próbki liczone raz (Synteza.Klikniecie).
using System;
using Godot;
using Mariner.Audio;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class Kokpit
{
    const int IleGraczyKlik = 8;            // naraz grające kliknięcia (pula, bez tworzenia węzłów w trakcie gry)
    const int MaksZmianNaraz = 6;           // więcej zmian w jednej klatce = reset/dołączenie do gry → cisza
    readonly AudioStreamWav[] klikSt = new AudioStreamWav[Synteza.IleKlikow];
    // 2026-12-19: nagrania z biblioteki (pojedyncze uderzenia) dla zapadki, dźwigni i tiku pokrętła; reszta z syntezy
    readonly AudioStream[]?[] klikNagr = new AudioStream[]?[Synteza.IleKlikow];
    AudioStream? wlazNagr;   // ciężka klapa / właz
    readonly AudioStreamPlayer3D[] klikGr = new AudioStreamPlayer3D[IleGraczyKlik];
    Synteza.Klik[] klikRodz = Array.Empty<Synteza.Klik>();
    Node3D?[] klikMiejsce = Array.Empty<Node3D?>();
    float[] klikPoprz = Array.Empty<float>(), klikDroga = Array.Empty<float>();
    double[] klikOstatni = Array.Empty<double>();
    bool klikStart;
    int klikNast;
    readonly Random klikLos = new(5);

    // głośność rodzajów (dB): dźwignie i tiki ciszej, bo grają seriami
    // 2026-12-14: tik pokręteł był ~10 dB pod resztą (RMS −38 dBFS) i ginął w szumie silników → −9
    static readonly float[] KlikDb = { -4, -5, -7, -5, -11, -9 };

    void ZbudujDzwiekiKabiny()
    {
        for (int k = 0; k < Synteza.IleKlikow; k++)
        {
            var s = Synteza.Klikniecie((Synteza.Klik)k);
            klikSt[k] = new AudioStreamWav { Data = Synteza.Pcm16(s), Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = Synteza.Fs, Stereo = false };
        }
        (Synteza.Klik k, string plik, int ile)[] nagr = { (Synteza.Klik.Zapadka, "klik_zapadka", 3), (Synteza.Klik.Dzwignia, "klik_dzwignia", 1), (Synteza.Klik.Tik, "klik_tik", 4),
            (Synteza.Klik.Przelacznik, "klik_przelacznik", 1), (Synteza.Klik.Przycisk, "klik_przycisk", 1), (Synteza.Klik.Oslona, "klik_oslona", 1) };
        foreach (var (k, plik, ile) in nagr)
        {
            var l = new System.Collections.Generic.List<AudioStream>();
            for (int j = 0; j < ile; j++)
            {
                string sc = $"res://assets/audio/biblioteka/{plik}_{j}.ogg";
                if (ResourceLoader.Exists(sc) && GD.Load<AudioStream>(sc) is AudioStream a) l.Add(a);
            }
            if (l.Count > 0) klikNagr[(int)k] = l.ToArray();
        }
        const string pWlaz = "res://assets/audio/biblioteka/wlaz.ogg";
        if (ResourceLoader.Exists(pWlaz)) wlazNagr = GD.Load<AudioStream>(pWlaz);
        Ustawienia.Szyna(Ustawienia.SzynaEfekty);
        for (int i = 0; i < IleGraczyKlik; i++)
        {
            klikGr[i] = new AudioStreamPlayer3D
            {
                Bus = Ustawienia.SzynaEfekty, UnitSize = 1.0f, MaxDb = 0, MaxDistance = 14,
                AttenuationModel = AudioStreamPlayer3D.AttenuationModelEnum.InverseDistance,
            };
            AddChild(klikGr[i]);
        }
        int n = Kabina.Ile;
        klikRodz = new Synteza.Klik[n]; klikMiejsce = new Node3D?[n];
        klikPoprz = new float[n]; klikDroga = new float[n]; klikOstatni = new double[n];
        for (int i = 0; i < n; i++) klikRodz[i] = RodzajKliku(Kabina.Def[i], null);
        foreach (var e in elementy)
        {
            klikRodz[e.Idx] = RodzajKliku(Kabina.Def[e.Idx], e);
            klikMiejsce[e.Idx] = e.Kotwica ?? (e.Czesci.Count > 0 ? e.Czesci[0].N : null);
        }
    }

    /// <summary>Dobór dźwięku z rodzaju elementu i sposobu, w jaki rusza się jego część w modelu.</summary>
    static Synteza.Klik RodzajKliku(DefEl d, ElWiz? e)
    {
        if (d.Rodzaj == RodzajEl.Chwilowy) return Synteza.Klik.Przycisk;
        if (d.Id.Contains("OSL_") || d.Id.EndsWith("_OSL") || d.Id.StartsWith("TECZKA")) return Synteza.Klik.Oslona;
        Ruch? r = e != null && e.Czesci.Count > 0 ? e.Czesci[0].R : null;
        float prom = e?.Promien ?? 0.01f;
        if (d.Rodzaj == RodzajEl.Ciagly)
        {
            if (r != null && !r.Przesuw && Math.Abs(r.Wartosci[^1] - r.Wartosci[0]) <= 100 && prom >= 0.016f) return Synteza.Klik.Dzwignia;   // przepustnice, obroty
            return Synteza.Klik.Tik;   // pokrętła, koła trymerów
        }
        if (d.Id.Contains("ZAKRES") || d.Id.Contains("KANAL")) return Synteza.Klik.Zapadka;   // przełączniki zakresów i kanałów (obrotowe)
        if (r == null) return d.N == 2 ? Synteza.Klik.Przelacznik : Synteza.Klik.Zapadka;
        if (r.Przesuw) return Synteza.Klik.Przycisk;           // wciskane / wyciągane
        if (prom >= 0.02f) return r.Os.Z != 0 ? Synteza.Klik.Zapadka : Synteza.Klik.Dzwignia;   // zawory paliwa / dźwignie mechanika
        return r.Os.Z != 0 ? Synteza.Klik.Zapadka : Synteza.Klik.Przelacznik;   // obrotowe przełączniki / dźwigienki
    }

    /// <summary>Co klatkę po PokazStan: porównanie ze stanem z poprzedniej klatki i dźwięki zmian.</summary>
    void DzwiekiKabiny(StanKabiny k)
    {
        if (klikPoprz.Length != pokazane.Length) return;
        if (!klikStart) { Array.Copy(pokazane, klikPoprz, pokazane.Length); klikStart = true; return; }
        double teraz = Time.GetTicksMsec() / 1000.0;
        int zmian = 0;
        for (int i = 0; i < pokazane.Length; i++)
            if (pokazane[i] != klikPoprz[i] && Kabina.Def[i].Rodzaj != RodzajEl.Ciagly) zmian++;
        bool cisza = zmian > MaksZmianNaraz;
        for (int i = 0; i < pokazane.Length; i++)
        {
            float v = pokazane[i], p = klikPoprz[i];
            if (v == p) continue;
            klikPoprz[i] = v;
            if (cisza) { klikDroga[i] = 0; continue; }
            var d = Kabina.Def[i];
            if (d.Rodzaj == RodzajEl.Ciagly)
            {
                float zakres = Math.Max(1e-6f, d.Max - d.Min);
                float du = Math.Abs(v - p) / zakres;
                if (d.Id == "KURS_AP" && du > 0.5f) du = 1 - du;   // przejście przez 0/360
                if (du > 0.3f) { klikDroga[i] = 0; continue; }       // skok (reset, ustawienie z kodu) — bez dźwięku
                // co ile drogi jeden dźwięk: dźwignia co 1/8 zakresu, koło trymera co 1/60, pokrętło co 1/24
                float krok = klikRodz[i] == Synteza.Klik.Dzwignia ? 1 / 8f : d.Id.StartsWith("TRYM") ? 1 / 60f : 1 / 24f;
                klikDroga[i] += du;
                if (klikDroga[i] < krok) continue;
                klikDroga[i] = Math.Min(klikDroga[i] - krok, krok);
                if (teraz - klikOstatni[i] < (klikRodz[i] == Synteza.Klik.Dzwignia ? 0.1 : 0.035)) continue;
            }
            klikOstatni[i] = teraz;
            Graj(i);
        }
    }

    void Graj(int i)
    {
        var miejsce = klikMiejsce[i];
        if (miejsce == null || !IsInsideTree()) return;
        var g = klikGr[klikNast];
        klikNast = (klikNast + 1) % IleGraczyKlik;
        int r = (int)klikRodz[i];
        var nagr = klikNagr[r];
        bool wlaz = wlazNagr != null && Kabina.Def[i].Id.StartsWith("WLAZ");
        g.Stream = wlaz ? wlazNagr : nagr != null ? nagr[klikLos.Next(nagr.Length)] : klikSt[r];
        g.Position = ToLocal(miejsce.GlobalPosition);
        g.PitchScale = (float)(0.93 + 0.14 * klikLos.NextDouble());   // każde kliknięcie trochę inne
        g.VolumeDb = wlaz ? 0 : KlikDb[r];
        g.Play();
    }
}
