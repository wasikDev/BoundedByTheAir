// Podgląd syntezy fizycznej silnika (SilnikR2600): scenariusz rozruch → jałowe → przelot → start → jałowe → wyłączenie
// lewego → prawy z niską sprawnością. Dwa pliki WAV stereo: na zewnątrz (L/P rozstawione) i w kabinie (stłumione).
// Użycie: dotnet run -c Release -- silnik_podglad <katalog>
using System;
using System.IO;
using Mariner.Audio;

static class SilnikPodglad
{
    const int Fs = 44100;

    public static void Uruchom()
    {
        var a = Environment.GetCommandLineArgs();
        string kat = a.Length > 3 ? a[3] : ".";
        Directory.CreateDirectory(kat);
        double czas = 80; int n = (int)(czas * Fs), blok = Fs / 100;
        var l = new float[n]; var r = new float[n];
        var sL = new SilnikR2600(Fs, 1); var sR = new SilnikR2600(Fs, 2);
        double obrL = 0, obrR = 0;
        for (int i = 0; i < n; i += blok)
        {
            double t = (double)i / Fs, dt = (double)blok / Fs;
            // --- lewy: rozruch ---
            double celL, obcL = 0.04, sprL = 1; bool zapL = true;
            sL.Rozrusznik = t < 1 ? 0 : t < 7 ? (t - 1) / 6 : t < 10.5 ? 1.5 : 0;
            if (t < 7) { celL = 0; zapL = false; }
            else if (t < 9.5) { celL = 150; sprL = 0.35 + 0.2 * (t - 7); }           // kręci, pojedyncze zapłony
            else if (t < 12) { celL = 1000; sprL = 0.85; }                            // zaskoczył, wyskok obrotów
            else celL = Profil(t, out obcL);
            if (t >= 66) { zapL = false; celL = 0; }                                  // lewy: odcięcie mieszanki
            double tauL = t < 9.5 ? 0.8 : t >= 66 ? 1.6 : 0.9;
            obrL += (celL - obrL) * Math.Min(1, dt / tauL);
            sL.Obroty = obrL; sL.Obciazenie = obcL; sL.Zaplon = zapL; sL.Sprawnosc = sprL;
            // --- prawy: dołącza na jałowych od 14 s ---
            double obcR = 0; double celR = Profil(t, out obcR);
            if (t < 14) celR = 0;
            if (t < 14) obcR = 0;
            sR.Zaplon = t >= 14; sR.Sprawnosc = t >= 70 ? 0.62 : 1;
            if (t >= 70) { celR = 1800; obcR = 0.5; }
            obrR += (celR - obrR) * Math.Min(1, dt / (t < 16 ? 0.5 : 0.9));
            sR.Obroty = obrR; sR.Obciazenie = obcR;
            int m = Math.Min(blok, n - i);
            var bl = new float[m]; var br = new float[m];
            sL.Generuj(bl, 0, m); sR.Generuj(br, 0, m);
            for (int k = 0; k < m; k++) { l[i + k] = 0.75f * bl[k] + 0.3f * br[k]; r[i + k] = 0.3f * bl[k] + 0.75f * br[k]; }
        }
        Zapisz(Path.Combine(kat, "silnik_na_zewnatrz.wav"), l, r, 0.9);
        // kabina: kadłub tłumi górę (dwa bieguny ~700 Hz), dudnienie poszycia ~55 Hz, oba silniki prawie po równo
        double a1 = 1 - Math.Exp(-2 * Math.PI * 700.0 / Fs), y1 = 0, y2 = 0, z1 = 0, z2 = 0;
        var kl = new float[n]; var kr = new float[n];
        for (int i = 0; i < n; i++)
        {
            double m = 0.5 * (l[i] + r[i]);
            y1 += a1 * (m - y1); y2 += a1 * (y1 - y2);
            z1 += a1 * (l[i] - z1); z2 += a1 * (z1 - z2);
            kl[i] = (float)(0.7 * y2 + 0.3 * z2); kr[i] = (float)(0.7 * y2 + 0.3 * z2);
        }
        Zapisz(Path.Combine(kat, "silnik_w_kabinie.wav"), kl, kr, 0.8);
        Console.WriteLine($"  zapisano {kat}/silnik_na_zewnatrz.wav i silnik_w_kabinie.wav ({czas:F0} s)");
    }

    /// <summary>Obroty i obciążenie po rozruchu: jałowe, przelot 2100, start 2600, powrót na jałowe.</summary>
    static double Profil(double t, out double obc)
    {
        if (t < 26) { obc = 0.04; return 650; }
        if (t < 34) { double u = (t - 26) / 8; obc = 0.04 + 0.56 * u; return 650 + 1450 * u; }
        if (t < 42) { obc = 0.6; return 2100; }
        if (t < 46) { double u = (t - 42) / 4; obc = 0.6 + 0.4 * u; return 2100 + 500 * u; }
        if (t < 54) { obc = 1.0; return 2600; }
        if (t < 58) { double u = (t - 54) / 4; obc = 1 - 0.96 * u; return 2600 - 1950 * u; }
        obc = 0.04; return 650;
    }

    static void Zapisz(string plik, float[] l, float[] r, double szczyt)
    {
        double m = 1e-9;
        for (int i = 0; i < l.Length; i++) m = Math.Max(m, Math.Max(Math.Abs(l[i]), Math.Abs(r[i])));
        double k = szczyt / m;
        using var f = new BinaryWriter(File.Create(plik));
        int dane = l.Length * 4;
        f.Write("RIFF"u8.ToArray()); f.Write(36 + dane); f.Write("WAVEfmt "u8.ToArray()); f.Write(16); f.Write((short)1); f.Write((short)2);
        f.Write(Fs); f.Write(Fs * 4); f.Write((short)4); f.Write((short)16); f.Write("data"u8.ToArray()); f.Write(dane);
        for (int i = 0; i < l.Length; i++) { f.Write((short)(l[i] * k * 32767)); f.Write((short)(r[i] * k * 32767)); }
    }
}
