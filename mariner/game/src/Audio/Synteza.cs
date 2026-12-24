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

    /// <summary>Mocne uderzenie dna o falę słyszane w kadłubie: tępy huk (72 → 48 Hz z harmonicznymi, żeby było go słychać i na małych
    /// głośnikach), dudnienie blach dna i spóźniony grzechot wyposażenia. 0,9 s.</summary>
    public static float[] HukDna(int ziarno = 51)
    {
        var los = new Random(ziarno); int n = (int)(0.9 * Fs); var s = new float[n];
        var blacha = new[] { new Rezonator(145, 5), new Rezonator(233, 7), new Rezonator(390, 8) };
        var graty = new[] { new Rezonator(1250, 14), new Rezonator(2100, 18) };
        var lp = new Dolnoprzepust(180); double faza = 0;
        for (int i = 0; i < n; i++)
        {
            double t = (double)i / Fs, x = los.NextDouble() * 2 - 1;
            faza += 2 * Math.PI * (48 + 24 * Math.Exp(-t / 0.07)) / Fs;
            double huk = Math.Tanh(2.2 * Math.Sin(faza)) * Math.Exp(-t / 0.16) * Math.Min(1, t / 0.004);
            double b = 0, g = 0, pob = x * Math.Exp(-t / 0.02), stuk = t is > 0.05 and < 0.5 && los.NextDouble() < 0.0012 ? 6 * x : 0;
            foreach (ref var z in blacha.AsSpan()) b += z.Krok(pob);
            foreach (ref var z in graty.AsSpan()) g += z.Krok(stuk);
            s[i] = (float)(huk + 3.5 * b + 2.5 * lp.Krok(x) * Math.Exp(-t / 0.14) + 0.8 * g);
        }
        Normalizuj(s, 0.95);
        return s;
    }

    /// <summary>Płat wody uderza w szyby kabiny: szeroki szum z szybkim początkiem i dzwonieniem kropel na końcu. 0,8 s.</summary>
    public static float[] ChlustSzyba(int ziarno = 53)
    {
        var los = new Random(ziarno); int n = (int)(0.8 * Fs); var s = new float[n];
        var pas = new Rezonator(1500, 0.6); var krople = new Rezonator(3200, 2.5); var dol = new Dolnoprzepust(250);
        for (int i = 0; i < n; i++)
        {
            double t = (double)i / Fs, x = los.NextDouble() * 2 - 1, ob = Math.Min(1, t / 0.012);
            double kr = los.NextDouble() < 0.02 * Math.Exp(-t / 0.35) ? 5 * x : 0;
            s[i] = (float)(ob * (pas.Krok(x) * Math.Exp(-t / 0.10) + 1.4 * dol.Krok(x) * Math.Exp(-t / 0.06)) + 0.5 * krople.Krok(kr) * Math.Min(1, (0.8 - t) / 0.1));
        }
        Normalizuj(s, 0.9);
        return s;
    }

    /// <summary>Trafienie w nasze poszycie, słyszane w kadłubie. 7,7 mm: ostre „pyk” w blachę z krótkim metalicznym dzwonieniem
    /// (0,25 s); 20 mm: huk wybuchu w kadłubie, trzask rozrywanej blachy i grzechot odłamków (0,9 s).</summary>
    public static float[] Uderzenie(bool ciezkie, int ziarno = 31)
    {
        var los = new Random(ziarno);
        int n = (int)((ciezkie ? 0.9 : 0.25) * Fs);
        var s = new float[n];
        var dz = ciezkie
            ? new[] { new Rezonator(420, 12), new Rezonator(980, 18), new Rezonator(1730, 20) }
            : new[] { new Rezonator(1850, 35), new Rezonator(3120, 40), new Rezonator(4650, 45) };
        var lp = new Dolnoprzepust(ciezkie ? 140 : 600);
        var bpGrzech = new Rezonator(2600, 1.5);
        for (int i = 0; i < n; i++)
        {
            double t = (double)i / Fs;
            double x = los.NextDouble() * 2 - 1;
            double klik = Math.Exp(-t / (ciezkie ? 0.006 : 0.0015)) * x;
            double r = 0;
            foreach (ref var z in dz.AsSpan()) r += z.Krok(klik);
            double y;
            if (ciezkie)
            {
                double boom = lp.Krok(x) * Math.Exp(-t / 0.18) * 14;
                double grzech = t > 0.03 ? bpGrzech.Krok(x) * Math.Exp(-(t - 0.03) / 0.25) * (los.NextDouble() < 0.06 ? 3 : 0.4) : 0;
                y = 1.5 * klik + 3 * r + boom + grzech;
            }
            else y = 0.8 * klik + 6 * r + lp.Krok(x) * Math.Exp(-t / 0.02) * 3;
            s[i] = (float)y;
        }
        Normalizuj(s, 0.95);
        return s;
    }

    /// <summary>Ogień (pętla 3 s): głuchy szum płomienia z trzaskami.</summary>
    public static float[] Ogien(int ziarno = 41)
    {
        var los = new Random(ziarno);
        int n = 3 * Fs, d = n + Fs / 2;
        var s = new float[d];
        var lp = new Dolnoprzepust(160); var lp2 = new Dolnoprzepust(700); var bp = new Rezonator(2200, 2);
        double trz = 0;
        for (int i = 0; i < d; i++)
        {
            double t = (double)i / Fs;
            double x = los.NextDouble() * 2 - 1;
            if (los.NextDouble() < 0.0009) trz = 1;
            trz *= 0.996;
            double fal = 0.7 + 0.3 * Math.Sin(2 * Math.PI * 1.7 * t + Math.Sin(t * 5.3));
            s[i] = (float)(lp.Krok(x) * 6 * fal + lp2.Krok(x) * 1.2 + bp.Krok(x) * trz * 4);
        }
        var w = Petla(s, n);
        Normalizuj(w, 0.8);
        return w;
    }

    /// <summary>Syk wycieku pod ciśnieniem / pędu paliwa (pętla 2 s): szum w paśmie 3–6 kHz, lekko falujący.</summary>
    public static float[] Syk(int ziarno = 43)
    {
        var los = new Random(ziarno);
        int n = 2 * Fs, d = n + Fs / 2;
        var s = new float[d];
        var a = new Rezonator(3600, 1.2); var b = new Rezonator(5400, 1.5);
        for (int i = 0; i < d; i++)
        {
            double t = (double)i / Fs;
            double x = los.NextDouble() * 2 - 1;
            double fal = 0.8 + 0.2 * Math.Sin(2 * Math.PI * 3.1 * t) * Math.Sin(2 * Math.PI * 0.7 * t);
            s[i] = (float)((a.Krok(x) + 0.7 * b.Krok(x)) * fal);
        }
        var w = Petla(s, n);
        Normalizuj(w, 0.7);
        return w;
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

    /// <summary>
    /// Jeden strzał km .50 z bliska (0,2 s): ostry trzask gazów wylotowych, dudnienie w kadłubie i metaliczny szczęk zamka.
    /// Seria = ten sam strzał co 75 ms (800/min) z lekko zmienianą wysokością. Ziarno 2 = odległy (z zewnątrz, bez zamka).
    /// </summary>
    public static float[] Strzal(int ziarno = 21, bool odlegly = false)
    {
        var los = new Random(ziarno);
        int n = (int)((odlegly ? 0.35 : 0.2) * Fs);
        var s = new float[n];
        var lp = new Dolnoprzepust(odlegly ? 400 : 1500); var dud = new Rezonator(95, 3); var dud2 = new Rezonator(160, 4);
        for (int i = 0; i < n; i++)
        {
            double t = (double)i / Fs;
            double x = los.NextDouble() * 2 - 1;
            double trzask = x * Math.Exp(-t / (odlegly ? 0.03 : 0.006));
            double ciala = (dud.Krok(x) * 14 + dud2.Krok(x) * 8) * Math.Exp(-t / 0.06);
            s[i] = (float)(lp.Krok(trzask) * (odlegly ? 3 : 1.5) + (odlegly ? 0.6 : 1) * ciala);
        }
        if (!odlegly) Uderzenie(s, los, 0.035, 0.5, 0.002, 0.02, (2900, 18, 1), (4700, 22, 0.6));   // zamek
        Normalizuj(s, 0.95);
        return s;
    }

    /// <summary>Rodzaje krótkich dźwięków elementów kabiny (klik, zapadka, przycisk…).</summary>
    public enum Klik { Przelacznik, Zapadka, Przycisk, Oslona, Dzwignia, Tik }
    public const int IleKlikow = 6;

    /// <summary>Jedno uderzenie mechanizmu: krótki impuls szumu przez rezonatory (metal, bakelit), dodany do s od chwili t0.</summary>
    static void Uderzenie(float[] s, Random los, double t0, double amp, double tauImp, double tauCial, params (double F, double Q, double A)[] rez)
    {
        var r = Array.ConvertAll(rez, x => new Rezonator(x.F, x.Q));
        int i0 = (int)(t0 * Fs);
        for (int i = i0; i < s.Length; i++)
        {
            double t = (double)(i - i0) / Fs;
            double imp = (los.NextDouble() * 2 - 1) * Math.Exp(-t / tauImp);
            double y = 0.35 * imp;
            for (int k = 0; k < r.Length; k++) y += rez[k].A * r[k].Krok(imp) * Math.Exp(-t / tauCial);
            s[i] += (float)(amp * y);
        }
    }

    /// <summary>
    /// Dźwięki elementów kabiny (60–130 ms): dźwigienka przełącznika (krótki sprężysty trzask), zapadka pokrętła
    /// (podwójne kliknięcie, niższe), przycisk (miękki klik), osłona/klapka (głuche stuknięcie), dźwignia kwadrantu
    /// (tarcie i stuk), tik zapadki koła trymera albo pokrętła ciągłego (bardzo krótki).
    /// </summary>
    public static float[] Klikniecie(Klik k, int ziarno = 11)
    {
        var los = new Random(ziarno + 31 * (int)k);
        float[] s;
        switch (k)
        {
            case Klik.Przelacznik:
                s = new float[(int)(0.07 * Fs)];
                Uderzenie(s, los, 0.000, 0.25, 0.0008, 0.004, (3100, 6, 1.0), (5200, 8, 0.7));
                Uderzenie(s, los, 0.006, 1.00, 0.0006, 0.006, (2600, 7, 1.0), (4700, 9, 0.8), (1150, 10, 0.5));
                break;
            case Klik.Zapadka:
                s = new float[(int)(0.08 * Fs)];
                Uderzenie(s, los, 0.000, 0.35, 0.0010, 0.006, (1900, 6, 1.0), (3600, 6, 0.6));
                Uderzenie(s, los, 0.005, 1.00, 0.0012, 0.012, (1650, 8, 1.0), (3300, 7, 0.6), (720, 9, 0.6));
                break;
            case Klik.Przycisk:
                s = new float[(int)(0.06 * Fs)];
                Uderzenie(s, los, 0.000, 1.00, 0.0015, 0.005, (1400, 4, 1.0), (2900, 5, 0.5), (600, 4, 0.4));
                break;
            case Klik.Oslona:
                s = new float[(int)(0.10 * Fs)];
                Uderzenie(s, los, 0.000, 1.00, 0.0025, 0.014, (520, 4, 1.2), (1300, 6, 0.6), (2400, 7, 0.4));
                break;
            case Klik.Dzwignia:
            {
                s = new float[(int)(0.13 * Fs)];
                var bp = new Rezonator(700, 1.5); var bp2 = new Rezonator(1700, 2);
                for (int i = 0; i < s.Length; i++)
                {
                    double t = (double)i / Fs;
                    double obw = Math.Sin(Math.PI * Math.Min(1, t / 0.11)) * (t < 0.11 ? 1 : 0);
                    double x = los.NextDouble() * 2 - 1;
                    s[i] = (float)(0.5 * obw * (bp.Krok(x) + 0.5 * bp2.Krok(x)));
                }
                Uderzenie(s, los, 0.09, 0.8, 0.0015, 0.010, (480, 5, 1.0), (1250, 6, 0.5));
                break;
            }
            default:   // Tik
                s = new float[(int)(0.03 * Fs)];
                Uderzenie(s, los, 0.000, 1.00, 0.0005, 0.0025, (3300, 7, 1.0), (5600, 8, 0.6));
                break;
        }
        // łagodne wygaszenie końcówki, żeby nie trzaskało przy ucięciu
        int f = Math.Min(s.Length / 4, (int)(0.01 * Fs));
        for (int i = 0; i < f; i++) s[s.Length - 1 - i] *= (float)i / f;
        Normalizuj(s, 0.9);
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
