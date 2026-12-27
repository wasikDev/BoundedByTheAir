// Odbiorniki ARA pilotów (kwadrant sufitowy, 190–550 kHz) — słuchawki pilota i drugiego pilota (2026-12-19).
// Zasilanie: szyna + RADIO POWER mechanika (FE_RADIO), lampy grzeją się ok. 10 s. Słychać radiolatarnię bazy BZ (355 kHz, MCW, ton
// ok. 1020 Hz) i telegrafię okrętu nieprzyjaciela (380–520 kHz, jeśli nadaje). Pasmo odbiornika ±3 kHz (założenie C).
// Tryby ARA_n_B: CW = generator dudnień (gwizd ~800 Hz na nośnej), MCW i VOICE = ton modulacji.
// Filtr pasma (pulpit 23): VOICE tłumi radiolatarnię (pasmo zasięgu 1020 Hz), RANGE tłumi resztę, BOTH przepuszcza wszystko.
// Siła sygnału maleje z odległością od bazy (zasięg BZ 400 km). Głośność gałką ARA_n_A, oba odbiorniki się sumują.
using System;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class Dzwiek
{
    AudioStreamPlayer? araGracz;
    AudioStreamGeneratorPlayback? araWyj;
    double araGrzanie, araGlosn, araFaza, araFazaBfo, araSzumF, araObw, araZegar;
    readonly Random araLos = new(23);
    const int FsAra = 22050;

    /// <summary>Co klatkę: fotel = "L" (pilot), "P" (drugi pilot) albo null, gdy gracz nie siedzi w fotelu pilota.</summary>
    public void Ara(float[]? tel, string? fotel, double dt, StanKabiny k)
    {
        if (araGracz == null)
        {
            araGracz = new AudioStreamPlayer { Stream = new AudioStreamGenerator { MixRate = FsAra, BufferLength = 0.15f }, Bus = Ustawienia.SzynaRadio, VolumeDb = -8 };
            AddChild(araGracz);
            araGracz.Play();
            araWyj = (AudioStreamGeneratorPlayback)araGracz.GetStreamPlayback();
        }
        if (araWyj == null || tel == null || tel.Length < Tel.Ile) return;
        bool zas = tel[Tel.Napiecie] > 18 && k.Wl(Kabina.I("FE_RADIO"));
        araGrzanie = Math.Clamp(araGrzanie + (zas ? dt / 10 : -dt / 4), 0, 1);
        double zt = tel[Tel.Zegar];
        if (Math.Abs(araZegar - zt) > 0.4) araZegar = zt;

        // co słychać w każdym odbiorniku: (siła BZ, siła okrętu, CW?, głośność)
        var bz = Mariner.Sim.Radio.Stacje[0];
        double odlKm = tel[Tel.BazaOdl] / 1000;
        double silaBz = Math.Clamp(1.2 - odlKm / bz.ZasiegKm, 0, 1);
        double wrogKhz = tel[Tel.WrogKhz];
        double sBz = 0, sWr = 0, gl = 0; bool cw = false;
        for (int i = 1; i <= 2; i++)
        {
            double a = k.Wart(Kabina.I($"ARA{i}_A"));
            if (a < 0.02) continue;
            double khz = 190 + 360 * k.Wart(Kabina.I($"ARA{i}_STROJ"));
            double dBz = Math.Abs(khz - bz.Khz), dWr = Math.Abs(khz - wrogKhz);
            double pBz = dBz < 3 ? 1 - dBz / 3 : 0, pWr = wrogKhz > 0 && dWr < 3 ? 1 - dWr / 3 : 0;
            sBz = Math.Max(sBz, pBz * a); sWr = Math.Max(sWr, pWr * a * 0.6);
            gl = Math.Max(gl, a);
            if (k.Poz(Kabina.I($"ARA{i}_B")) == 0 && (pBz > 0 || pWr > 0)) cw = true;
        }
        int filtr = k.Poz(Kabina.I("FILTR"));   // 0 VOICE, 1 BOTH, 2 RANGE
        if (filtr == 0) sBz *= 0.15;
        if (filtr == 2) sWr *= 0.2;
        sBz *= silaBz;
        double czul = araGrzanie * araGrzanie * (3 - 2 * araGrzanie);
        double cel = fotel == null ? 0 : Math.Min(1, 2 * k.W[Kabina.I("STACJA_" + fotel)]) * Kabina.Sluchawki(k, fotel);   // gałka skrzynki interkomu na burcie

        int n = araWyj.GetFramesAvailable();
        if (n <= 0) return;
        double wrogT = tel[Tel.WrogNadT];
        int wrogNr = (int)tel[Tel.WrogNr];
        string wrogTxt = wrogNr == wrogNrPoprz ? wrogTekst : Mariner.Sim.Wabun.Depesza(wrogNr);
        double t0 = araZegar;
        for (int s = 0; s < n; s++)
        {
            araGlosn += (cel - araGlosn) * 0.0005;
            double t = t0 + (double)s / FsAra;
            bool bzNad = sBz > 0.001 && Mariner.Sim.Radio.NadajeTeraz(bz, t);
            bool wrNad = sWr > 0.001 && wrogT >= 0 && Mariner.Sim.NadawanieOkretu.Kluczuje(wrogTxt, wrogT + (t - t0));
            araObw += ((bzNad || wrNad ? 1.0 : 0.0) - araObw) * 0.012;
            araSzumF += (araLos.NextDouble() * 2 - 1 - araSzumF) * 0.3;
            double v = araSzumF * 0.12 * gl * (1 - 0.5 * Math.Min(1, sBz + sWr));
            araFaza += 2 * Math.PI * 1020 / FsAra; if (araFaza > 2 * Math.PI) araFaza -= 2 * Math.PI;
            araFazaBfo += 2 * Math.PI * 800 / FsAra; if (araFazaBfo > 2 * Math.PI) araFazaBfo -= 2 * Math.PI;
            double sila = bzNad ? sBz : wrNad ? sWr : 0;
            // MCW: ton modulacji; CW (BFO): gwizd dudnień; telegrafia okrętu bez BFO to tylko szelest nośnej
            if (sila > 0)
                v += araObw * sila * (cw ? 0.45 * Math.Sin(araFazaBfo) : bzNad ? 0.45 * Math.Sin(araFaza) : 0.25 * araSzumF);
            araWyj.PushFrame(Vector2.One * (float)(Math.Tanh(v * czul * 1.4) / 1.4 * araGlosn));
        }
        araZegar = t0 + (double)n / FsAra;
    }
}
