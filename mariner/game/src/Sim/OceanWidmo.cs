// Widmo krótkich fal (JONSWAP + rozkład kierunkowy) do obrazu oceanu liczonego FFT na GPU (Gra/OceanFft.cs).
// Tylko OBRAZ: fale dłuższe niż Ocean.NajkrotszaFizyczna niesie fizyka (Srodowisko.cs, Gerstner, te same w shaderze),
// tu są wyłącznie fale krótsze (zmarszczki, „kipiel” wiatrowa 6 cm … 3 m), których kadłub 30 m nie czuje.
using System;

namespace Mariner.Sim;

public static class OceanWidmo
{
    public const int N = 128;                       // rozmiar FFT (musi zgadzać się z shadery/ocean_fft/fft.glsl)
    public static readonly double[] Kafel = { 24.0, 4.0 };   // długość kafla kaskad [m]
    /// <summary>Granice pasm kaskad w długości fali [m]: kaskada c ma fale z (Pasmo[c+1], Pasmo[c]].</summary>
    public static readonly double[] Pasmo = { 3.0, 1.0, 0.0 };
    public const int Kaskady = 2;

    /// <summary>Statystyki kaskady: wariancja wysokości i średni kwadrat nachylenia (do chropowatości z odległości).</summary>
    public struct Stat { public double Sigma2, Mss; }

    /// <summary>JONSWAP S(ω) [m²·s] dla wiatru u10 [m/s] i rozbiegu fetch [m].</summary>
    public static double Jonswap(double w, double u10, double fetch)
    {
        const double g = 9.81;
        u10 = Math.Max(u10, 1.0);
        double alfa = 0.076 * Math.Pow(u10 * u10 / (fetch * g), 0.22);
        double wp = 22 * Math.Pow(g * g / (u10 * fetch), 1.0 / 3.0);
        double sig = w <= wp ? 0.07 : 0.09;
        double r = Math.Exp(-(w - wp) * (w - wp) / (2 * sig * sig * wp * wp));
        return alfa * g * g / Math.Pow(w, 5) * Math.Exp(-1.25 * Math.Pow(wp / w, 4)) * Math.Pow(3.3, r);
    }

    static double Omega(double k) => Math.Sqrt(9.81 * k + 7.2e-5 * k * k * k);
    static double DOmegaDk(double k) => (9.81 + 3 * 7.2e-5 * k * k) / (2 * Omega(k));

    /// <summary>
    /// h0(k) dla wszystkich kaskad: na teksel 4 liczby (h0(k).re, h0(k).im, conj(h0(-k)).re, conj(h0(-k)).im),
    /// indeks k = (i − N/2)·2π/L. wiatrZDeg = skąd wieje (fale biegną z wiatrem). Deterministycznie z ziarna.
    /// </summary>
    public static float[][] Zbuduj(double wiatrKt, double wiatrZDeg, int ziarno, out Stat[] stat)
    {
        double u10 = wiatrKt * Jedn.Kt;
        const double fetch = 300e3;   // otwarty Pacyfik, pasat wieje setki kilometrów
        double kier = (wiatrZDeg + 180) * Jedn.Deg;
        double wx = Math.Sin(kier), wz = -Math.Cos(kier);   // ta sama konwencja co Ocean.Nowa
        const double s = 3;   // rozrzut cos^2s(Δθ/2): krótkie fale biegną szeroko wokół kierunku wiatru (Mitsuyasu, ω ≫ ωp)
        // normalizacja ∫D dθ = 1
        double norm = 0; const int nt = 720;
        for (int i = 0; i < nt; i++) norm += Math.Pow(Math.Abs(Math.Cos((i + 0.5) / nt * Math.PI)), 2 * s) * (2 * Math.PI / nt);
        var rnd = new Random(ziarno);
        double Gauss() { double u1 = 1 - rnd.NextDouble(), u2 = rnd.NextDouble(); return Math.Sqrt(-2 * Math.Log(u1)) * Math.Cos(2 * Math.PI * u2); }

        var wynik = new float[Kaskady][];
        stat = new Stat[Kaskady];
        for (int c = 0; c < Kaskady; c++)
        {
            double L = Kafel[c], dk = 2 * Math.PI / L;
            double kOd = 2 * Math.PI / Pasmo[c];                                      // najdłuższa fala pasma
            double kDo = Pasmo[c + 1] > 0 ? 2 * Math.PI / Pasmo[c + 1] : 0.85 * Math.PI * N / L;   // najkrótsza (ostatnia kaskada: do 85 % Nyquista)
            var h0 = new double[N * N * 2];
            for (int j = 0; j < N; j++)
                for (int i = 0; i < N; i++)
                {
                    double kx = (i - N / 2) * dk, kz = (j - N / 2) * dk, k = Math.Sqrt(kx * kx + kz * kz);
                    double g1 = Gauss(), g2 = Gauss();   // losować zawsze, żeby ziarno dawało ten sam wzór niezależnie od wiatru
                    if (k < kOd || k >= kDo) continue;
                    double w = Omega(k);
                    double cosT = (kx * wx + kz * wz) / k;
                    double d = Math.Pow(Math.Sqrt(Math.Max(0, (1 + cosT) / 2)), 2 * s) / norm;   // cos^2s(Δθ/2)
                    double sk = Jonswap(w, u10, fetch) * DOmegaDk(k);   // S(k) jednowymiarowe
                    double s2 = sk * d / k;                              // S(kx, kz)
                    // pole rzeczywiste z h~ = h0(k) e^{iωt} + conj(h0(−k)) e^{−iωt}: E|h0|² = S Δk² / 2 daje wariancję = ∫S
                    double a = Math.Sqrt(s2 * dk * dk / 2) / Math.Sqrt(2);
                    h0[(j * N + i) * 2] = g1 * a;
                    h0[(j * N + i) * 2 + 1] = g2 * a;
                    stat[c].Sigma2 += s2 * dk * dk;
                    stat[c].Mss += s2 * dk * dk * k * k;
                }
            var t = new float[N * N * 4];
            for (int j = 0; j < N; j++)
                for (int i = 0; i < N; i++)
                {
                    int o = (j * N + i) * 4, p = (j * N + i) * 2;
                    int mi = (N - i) % N, mj = (N - j) % N;   // −k (indeks N/2 − (i − N/2))
                    int m = (mj * N + mi) * 2;
                    t[o] = (float)h0[p]; t[o + 1] = (float)h0[p + 1];
                    t[o + 2] = (float)h0[m]; t[o + 3] = (float)-h0[m + 1];
                }
            wynik[c] = t;
        }
        // Kalibracja: sam JONSWAP ma za mało krótkich fal (znane — stąd widmo Elfouhaily'ego); nachylenia morza mierzyli
        // Cox i Munk (1954). Pasma FFT dostają 80 % brakującego do Cox–Munk średniego kwadratu nachylenia, reszta
        // (fale < 6 cm) idzie w chropowatość (Reszta).
        double cel = 0.8 * Math.Max(0, MssCoxMunk(wiatrKt) - MssFizyki()), jest = 0;
        for (int c = 0; c < Kaskady; c++) jest += stat[c].Mss;
        float f = (float)Math.Sqrt(cel / Math.Max(jest, 1e-9));
        for (int c = 0; c < Kaskady; c++)
        {
            for (int i = 0; i < wynik[c].Length; i++) wynik[c][i] *= f;
            stat[c].Sigma2 *= f * f; stat[c].Mss *= f * f;
        }
        return wynik;
    }

    /// <summary>Średni kwadrat nachylenia fal krótszych niż ostatnia kaskada (tylko jako chropowatość).</summary>
    public static double Reszta(double wiatrKt) => 0.2 * Math.Max(0, MssCoxMunk(wiatrKt) - MssFizyki());

    /// <summary>Średni kwadrat nachylenia fal fizyki (Gerstner) — tracony z odległością, przechodzi w chropowatość.</summary>
    public static double MssFizyki()
    {
        double m = 0;
        foreach (var f in Ocean.Fale) m += 0.5 * Math.Pow(f.Amplituda * f.K, 2);
        return m;
    }

    /// <summary>Cox–Munk: całkowity średni kwadrat nachylenia morza przy wietrze u [m/s] (czyste morze).</summary>
    public static double MssCoxMunk(double wiatrKt) => 0.003 + 0.00512 * wiatrKt * Jedn.Kt;

    /// <summary>Udział powierzchni z białymi grzywami (Monahan i O'Muircheartaigh 1980): W = 3,84e−6 · U^3,41.</summary>
    public static double Grzywy(double wiatrKt) => Math.Min(0.25, 3.84e-6 * Math.Pow(wiatrKt * Jedn.Kt, 3.41));
}
