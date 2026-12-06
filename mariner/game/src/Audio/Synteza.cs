// Synteza dźwięków naszej gry (czysty C#, bez Godota i bez plików audio): wszystko liczone raz przy starcie
// jako krótkie zapętlone próbki; w grze zmienia się tylko wysokość (obroty) i głośność (moc, prędkość).
// Dzięki temu dźwięk prawie nic nie kosztuje w klatce i nie ma żadnych cudzych nagrań.
using System;

namespace Mariner.Audio;

public static class Synteza
{
    public const int Fs = 22050;                 // Hz, wystarcza dla silnika, wiatru i wody
    public const double ObrotyWzorca = 2000;     // obr/min silnika, przy których zapisany jest wzorzec
    const double Przekladnia = 0.5625;           // reduktor R-2600 (śmigło 0,5625 obrotów wału)

    /// <summary>Filtr rezonansowy (biquad pasmowy) do kształtowania barwy.</summary>
    struct Rezonator
    {
        double b0, b2, a1, a2, x1, x2, y1, y2;
        public Rezonator(double f, double q)
        {
            double w = 2 * Math.PI * f / Fs, al = Math.Sin(w) / (2 * q), a0 = 1 + al;
            b0 = al / a0; b2 = -al / a0; a1 = -2 * Math.Cos(w) / a0; a2 = (1 - al) / a0;
            x1 = x2 = y1 = y2 = 0;
        }
        public double Krok(double x)
        {
            double y = b0 * x + b2 * x2 - a1 * y1 - a2 * y2;
            x2 = x1; x1 = x; y2 = y1; y1 = y;
            return y;
        }
    }

    struct Dolnoprzepust
    {
        double a, y;
        public Dolnoprzepust(double f) { a = 1 - Math.Exp(-2 * Math.PI * f / Fs); y = 0; }
        public double Krok(double x) { y += a * (x - y); return y; }
    }

    static void Normalizuj(float[] s, double szczyt = 0.9)
    {
        double m = 1e-9;
        foreach (var v in s) m = Math.Max(m, Math.Abs(v));
        double k = szczyt / m;
        for (int i = 0; i < s.Length; i++) s[i] = (float)(s[i] * k);
    }

    /// <summary>Gładka pętla: generuje dłuższy kawałek i przenika koniec w początek.</summary>
    static float[] Petla(float[] dlugi, int n)
    {
        int f = dlugi.Length - n;
        var w = new float[n];
        Array.Copy(dlugi, w, n);
        for (int i = 0; i < f; i++) { double t = (double)i / f; w[i] = (float)(dlugi[n + i] * (1 - t) + dlugi[i] * t); }
        return w;
    }

    /// <summary>
    /// Wydech 14-cylindrowej gwiazdy R-2600 przy 2000 obr/min: 7 zapłonów na obrót, każdy cylinder trochę inny
    /// (to daje charakterystyczne „bulgotanie” gwiazdy), plus rezonans kolektora. Pętla = 48 obrotów wału.
    /// </summary>
    public static float[] Silnik(int ziarno = 1)
    {
        var los = new Random(ziarno);
        double obrS = ObrotyWzorca / 60;
        int n = (int)Math.Round(48 / obrS * Fs);
        var s = new float[n];
        int zaplonow = 48 * 7;
        var ampCyl = new double[14];
        var przesCyl = new double[14];
        for (int c = 0; c < 14; c++) { ampCyl[c] = 0.72 + 0.28 * los.NextDouble(); przesCyl[c] = (los.NextDouble() - 0.5) * 0.0006; }
        var pob = new double[n];
        double okres = (double)n / zaplonow;
        for (int k = 0; k < zaplonow; k++)
        {
            int c = (k * 9) % 14;                   // kolejność zapłonu gwiazdy podwójnej: co drugi cylinder, na przemian rzędy
            double a = ampCyl[c] * (0.85 + 0.3 * los.NextDouble());
            int i0 = (int)(k * okres + przesCyl[c] * Fs);
            int dl = (int)(0.012 * Fs);
            for (int j = 0; j < dl; j++)
            {
                int i = ((i0 + j) % n + n) % n;
                double t = j / (double)Fs;
                pob[i] += a * Math.Exp(-t / 0.0028) * (los.NextDouble() * 2 - 1) + a * 0.6 * Math.Exp(-t / 0.004);
            }
        }
        // dwa przebiegi przez rezonatory, żeby pętla nie miała stanu przejściowego na początku
        var r1 = new Rezonator(110, 1.6); var r2 = new Rezonator(330, 2.5); var r3 = new Rezonator(900, 3); var lp = new Dolnoprzepust(2500);
        for (int przebieg = 0; przebieg < 2; przebieg++)
            for (int i = 0; i < n; i++)
            {
                double x = pob[i];
                double y = 1.0 * r1.Krok(x) + 0.55 * r2.Krok(x) + 0.25 * r3.Krok(x) + 0.08 * x;
                if (przebieg == 1) s[i] = (float)lp.Krok(Math.Tanh(y * 1.5));
            }
        Normalizuj(s);
        return s;
    }

    /// <summary>Śmigło 4-łopatowe przy 2000 obr/min silnika: ton przejścia łopat (75 Hz) z harmonicznymi i szum łopat modulowany przejściem.</summary>
    public static float[] Smiglo(int ziarno = 2)
    {
        var los = new Random(ziarno);
        double f = ObrotyWzorca / 60 * Przekladnia * 4;   // 75 Hz
        int n = (int)Math.Round(48 / (ObrotyWzorca / 60) * Fs);   // ta sama długość co silnik, całkowita liczba przejść łopat
        var s = new float[n];
        var bp = new Rezonator(700, 0.7);
        for (int przebieg = 0; przebieg < 2; przebieg++)
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / Fs, faza = 2 * Math.PI * f * t;
                double ton = 0;
                for (int k = 1; k <= 16; k++) ton += Math.Sin(k * faza + k * 0.7) / Math.Pow(k, 1.25);
                double mod = 0.5 + 0.5 * Math.Pow(0.5 + 0.5 * Math.Cos(faza), 4);
                double szum = bp.Krok(los.NextDouble() * 2 - 1) * mod;
                if (przebieg == 1) s[i] = (float)(0.55 * ton + 1.4 * szum);
            }
        Normalizuj(s);
        return s;
    }

    /// <summary>Opływ powietrza: szum różowawy z powolnymi podmuchami (pętla 4 s).</summary>
    public static float[] Wiatr(int ziarno = 3)
    {
        var los = new Random(ziarno);
        int n = 4 * Fs, nf = n + Fs / 2;
        var d = new float[nf];
        var lp1 = new Dolnoprzepust(450); var lp2 = new Dolnoprzepust(1800); var bp = new Rezonator(1200, 0.8);
        for (int i = 0; i < nf; i++)
        {
            double t = (double)i / Fs;
            double x = los.NextDouble() * 2 - 1;
            double pod = 0.75 + 0.15 * Math.Sin(2 * Math.PI * 0.5 * t) + 0.1 * Math.Sin(2 * Math.PI * 1.25 * t + 1);
            d[i] = (float)(pod * (2.2 * lp1.Krok(x) + 0.9 * lp2.Krok(x) + 0.25 * bp.Krok(x)));
        }
        var s = Petla(d, n);
        Normalizuj(s, 0.8);
        return s;
    }

    /// <summary>Woda pod kadłubem: syk strumienia + nieregularne klaśnięcia fal (pętla 3 s).</summary>
    public static float[] Woda(int ziarno = 4)
    {
        var los = new Random(ziarno);
        int n = 3 * Fs, nf = n + Fs / 2;
        var d = new float[nf];
        var hp = new Rezonator(2500, 0.6); var lpK = new Dolnoprzepust(500);
        double klap = 0;
        for (int i = 0; i < nf; i++)
        {
            double x = los.NextDouble() * 2 - 1;
            if (los.NextDouble() < 9.0 / Fs) klap = 0.6 + 0.8 * los.NextDouble();   // ok. 9 klaśnięć na sekundę
            klap *= Math.Exp(-1.0 / (0.05 * Fs));
            d[i] = (float)(0.6 * hp.Krok(x) + 2.5 * lpK.Krok(x * klap) + 0.15 * x);
        }
        var s = Petla(d, n);
        Normalizuj(s, 0.8);
        return s;
    }

    /// <summary>Pęknięcie konstrukcji: trzask, metaliczne dzwonienie dźwigarów i rozdzieranie blach (1,6 s).</summary>
    public static float[] Trzask(int ziarno = 5)
    {
        var los = new Random(ziarno);
        int n = (int)(1.6 * Fs);
        var s = new float[n];
        var dz = new[] { new Rezonator(310, 30), new Rezonator(733, 40), new Rezonator(1270, 45), new Rezonator(2150, 50) };
        var lp = new Dolnoprzepust(300); var rozdz = new Rezonator(1600, 1.2);
        for (int i = 0; i < n; i++)
        {
            double t = (double)i / Fs;
            double x = los.NextDouble() * 2 - 1;
            double uder = Math.Exp(-t / 0.025) * x;
            double r = 0;
            foreach (ref var z in dz.AsSpan()) r += z.Krok(uder);
            double darcie = (t > 0.05 && t < 0.9 ? Math.Exp(-(t - 0.05) / 0.3) : 0) * rozdz.Krok(x) * (0.5 + 0.5 * Math.Sin(2 * Math.PI * 23 * t + 3 * Math.Sin(t * 41)));
            double dudn = lp.Krok(x) * Math.Exp(-t / 0.4) * 6;
            s[i] = (float)(1.2 * uder + 5 * r + 1.5 * darcie + dudn);
        }
        Normalizuj(s, 0.95);
        return s;
    }

    /// <summary>Plusk: uderzenie w wodę i opadający rozbryzg (1,5 s).</summary>
    public static float[] Plusk(int ziarno = 6)
    {
        var los = new Random(ziarno);
        int n = (int)(1.5 * Fs);
        var s = new float[n];
        var lpU = new Dolnoprzepust(180); var bp = new Rezonator(1800, 0.7);
        for (int i = 0; i < n; i++)
        {
            double t = (double)i / Fs;
            double x = los.NextDouble() * 2 - 1;
            double atak = Math.Min(1, t / 0.008);
            double uder = lpU.Krok(x) * Math.Exp(-t / 0.12) * 8;
            double kropl = bp.Krok(x) * Math.Exp(-t / 0.45) * (0.4 + 0.6 * (los.NextDouble() < 0.02 ? 1 : 0.3));
            s[i] = (float)(atak * (uder + 1.2 * kropl));
        }
        Normalizuj(s, 0.95);
        return s;
    }

    /// <summary>Zapis WAV 16-bit mono (do odsłuchu poza grą).</summary>
    public static byte[] Wav(float[] s, int fs = Fs)
    {
        var ms = new System.IO.MemoryStream();
        var w = new System.IO.BinaryWriter(ms);
        w.Write("RIFF"u8.ToArray()); w.Write(36 + s.Length * 2); w.Write("WAVEfmt "u8.ToArray());
        w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(fs); w.Write(fs * 2); w.Write((short)2); w.Write((short)16);
        w.Write("data"u8.ToArray()); w.Write(s.Length * 2);
        foreach (var v in s) w.Write((short)Math.Clamp(v * 32767, -32768, 32767));
        return ms.ToArray();
    }

    public static byte[] Pcm16(float[] s)
    {
        var b = new byte[s.Length * 2];
        for (int i = 0; i < s.Length; i++)
        {
            short v = (short)Math.Clamp(s[i] * 32767, -32768, 32767);
            b[2 * i] = (byte)(v & 0xff); b[2 * i + 1] = (byte)((v >> 8) & 0xff);
        }
        return b;
    }
}

/// <summary>Jak stan samolotu przekłada się na wysokość i głośność warstw (wspólne dla gry i odsłuchu w testach).</summary>
public static class Miks
{
    public static void Silnik(double obr, double mocHp, out double wys, out double glos)
    {
        wys = Math.Clamp(obr / Synteza.ObrotyWzorca, 0.05, 2.0);
        double obc = Math.Clamp(mocHp / 1900, 0, 1.1);
        glos = obr < 150 ? 0 : Math.Clamp(obr / 2000, 0, 1.4) * (0.3 + 0.7 * obc);
    }

    public static void Smiglo(double obr, double mocHp, out double wys, out double glos)
    {
        wys = Math.Clamp(obr / Synteza.ObrotyWzorca, 0.05, 2.0);
        double koniec = Math.Clamp(obr / 2800, 0, 1.1);
        glos = koniec * koniec * koniec * (0.35 + 0.65 * Math.Clamp(mocHp / 1900, 0, 1.1)) * 0.6;
    }

    public static void Wiatr(double tasKt, out double wys, out double glos)
    {
        double v = Math.Clamp(tasKt / 170, 0, 1.6);
        wys = 0.7 + 0.45 * v;
        glos = v * v * 0.55;
    }

    public static void Woda(bool naWodzie, double iasKt, out double wys, out double glos)
    {
        double v = Math.Clamp(iasKt / 60, 0, 1.5);
        wys = 0.75 + 0.4 * v;
        glos = naWodzie ? 0.12 + 0.6 * v : 0;
    }
}
