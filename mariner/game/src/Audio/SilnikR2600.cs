// Synteza fizyczna silnika Wright R-2600 Cyclone 14 ze śmigłem (2026-12-19), liczona na żywo próbka po próbce.
// Zamiast zapętlonej próbki strojonej obrotami: kąt wału biegnie z prawdziwymi obrotami, 14 cylindrów zapala w kolejności
// 1-10-5-14-9-4-13-8-3-12-7-2-11-6 co 720°/14, każdy z własną siłą, opóźnieniem i rurą wydechową; wybuch pobudza
// rezonanse kolektora (barwa zależy od obciążenia), przy jałowych zapłony są nierówne (bulgotanie gwiazdy), przy
// niskiej sprawności zdarzają się wypadające zapłony. Do tego zawory (stuk na każdy cykl cylindra), zazębienie
// reduktora 16:9 i sprężarki, śmigło trójłopatowe (ton przejścia łopat 3 × obroty śmigła + szum modulowany łopatami)
// i rozrusznik inercyjny (wycie koła zamachowego, potem sprzęgnięcie). Czysty C# — gra i testy (podgląd) liczą to samo.
using System;

namespace Mariner.Audio;

public sealed class SilnikR2600
{
    public readonly int Fs;
    const int Cyl = 14;
    const double Reduktor = 0.5625;             // śmigło : wał (16:9)
    static readonly int[] Kolejnosc = { 1, 10, 5, 14, 9, 4, 13, 8, 3, 12, 7, 2, 11, 6 };

    // stan wejściowy (ustawiany co klatkę)
    public double Obroty;          // obr/min wału
    public double Obciazenie;      // 0..1 (moc / moc startowa)
    public bool Zaplon = true;     // iskra i paliwo: bez tego wał się kręci, ale nic nie wybucha
    public double Sprawnosc = 1;   // 0..1: poniżej ~0,9 wypadają zapłony
    public double Rozrusznik;      // 0 = nic, 0..1 = rozpędzanie koła zamachowego, >1 = sprzęgnięty (kręci wałem)
    public double Chorogiewka;     // 0..1 łopaty w chorągiewce (mniej szumu śmigła)

    readonly Random los;
    readonly double[] silaCyl = new double[Cyl], opozCyl = new double[Cyl], rezCyl = new double[Cyl];
    double kat;                    // obroty wału w cyklu 0..2
    double katSmigla;

    // aktywne impulsy wydechu
    const int MaxImp = 12;
    readonly double[] impA = new double[MaxImp], impF = new double[MaxImp], impFaza = new double[MaxImp], impT = new double[MaxImp], impTau = new double[MaxImp];
    readonly int[] impCyl = new int[MaxImp];
    int nastImp;
    readonly bool[] odpalony = new bool[Cyl];

    // filtry
    Biquad kolektor1, kolektor2, szczek, szczek2, zawory, gorny;
    double strzal;   // „strzał” w wydechu (dopalanie przy ujmowaniu gazu i na jałowych)
    double pObc;
    double lpWyd, lpSzum, dcX, dcY, hpZaw, lpK1, lpK2;
    double fazaZeb, fazaSpr, fazaRozr, obrRozr;
    double fazaBpf;

    public SilnikR2600(int fs = 44100, int ziarno = 1)
    {
        Fs = fs;
        los = new Random(ziarno * 7919 + 13);
        for (int i = 0; i < Cyl; i++)
        {
            silaCyl[i] = 0.85 + 0.3 * los.NextDouble();        // różnice cylindrów (stała barwa „tego” silnika)
            opozCyl[i] = (los.NextDouble() - 0.5) * 0.004;      // ±0,2 % cyklu
            rezCyl[i] = 0.9 + 0.2 * los.NextDouble();           // długość rury wydechowej
        }
        kolektor1 = Biquad.Pasmo(fs, 115, 1.0);
        kolektor2 = Biquad.Pasmo(fs, 340, 2.2);
        szczek = Biquad.Pasmo(fs, 1300, 0.9);
        szczek2 = Biquad.Pasmo(fs, 650, 0.8);
        zawory = Biquad.Pasmo(fs, 3800, 3.0);
        gorny = Biquad.Pasmo(fs, 1100, 0.8);
    }

    double Szum() => los.NextDouble() * 2 - 1;

    /// <summary>Dolicza n próbek do bufora (mono, ok. −1..1 przy pełnej mocy).</summary>
    public void Generuj(float[] wy, int od, int n, double glosnosc = 1)
    {
        double fWal = Math.Max(0, Obroty) / 60.0;                  // Hz wału
        double dKat = fWal / Fs;
        double obc = Math.Clamp(Obciazenie, 0, 1.1);
        double wzgl = Math.Clamp(Obroty / 2600.0, 0, 1.2);
        // nierównomierność zapłonów: duża na jałowych i przy małej sprawności
        double rozrzut = 0.06 + 0.32 * Math.Clamp((900 - Obroty) / 500, 0, 1) + 0.5 * Math.Clamp(0.95 - Sprawnosc, 0, 1);
        double wypada = Zaplon ? 0.004 + 0.012 * Math.Clamp((800 - Obroty) / 300, 0, 1) + 0.6 * Math.Clamp(0.9 - Sprawnosc, 0, 1) / 0.9 : 1;
        if (Obroty < 100) wypada = 1;
        // siła wybuchu: ciśnienie w cylindrze ~ ciśnienie ładowania; jałowe ciche, start głośny
        double sila = 0.25 + 0.75 * obc;
        double fBpf = fWal * Reduktor * 3;                          // przejścia łopat
        double tip = wzgl * wzgl * wzgl;                            // hałas śmigła ~ (prędkość końca łopaty)^3
        double smG = (0.15 + 0.85 * tip) * (0.55 + 0.45 * obc) * (1 - 0.8 * Chorogiewka) * Math.Clamp(Obroty / 300, 0, 1);

        double spadekObc = n > 0 ? Math.Max(0, pObc - obc) * Fs / n : 0;   // ujmowanie gazu, 1/s
        for (int s = 0; s < n; s++)
        {
            double katPrzed = kat;
            kat += dKat;
            bool nowyCykl = kat >= 2;
            if (nowyCykl) kat -= 2;
            // zapłony: cylinder k (w kolejności) w chwili 2·k/14 + opóźnienie
            for (int k = 0; k < Cyl; k++)
            {
                int c = Kolejnosc[k] - 1;
                double tz = 2.0 * k / Cyl + opozCyl[c];
                if (tz < 0) tz += 2;
                bool przeszedl = nowyCykl ? (katPrzed < tz || kat >= tz) : (katPrzed < tz && kat >= tz);
                if (!przeszedl) continue;
                if (los.NextDouble() < wypada) continue;
                double a = sila * silaCyl[c] * (1 + rozrzut * (los.NextDouble() * 2 - 1));
                int j = nastImp; nastImp = (nastImp + 1) % MaxImp;
                impA[j] = a; impT[j] = 0; impCyl[j] = c;
                impF[j] = 75 * rezCyl[c] * (0.85 + 0.3 * wzgl);     // niskie „tąpnięcie” rury (pół okresu)
                impTau[j] = 0.0035 + 0.003 * (1 - wzgl);           // s: dłuższe przy niskich obrotach
                impFaza[j] = 0;
            }
            // wydech: suma impulsów (tłumiony ton rury + szum spalin)
            double wyd = 0, szumSp = 0;
            for (int j = 0; j < MaxImp; j++)
            {
                if (impA[j] <= 0) continue;
                double t = impT[j];
                double env = Math.Exp(-t / impTau[j]);
                if (env < 0.002) { impA[j] = 0; continue; }
                impFaza[j] += impF[j] / Fs;
                double atak = Math.Min(1, t * 2500);
                wyd += impA[j] * atak * env * Math.Sin(2 * Math.PI * impFaza[j]);
                szumSp += impA[j] * atak * Math.Exp(-t / (impTau[j] * 0.45));
                impT[j] = t + 1.0 / Fs;
            }
            double szum = Szum();
            double gaz = wyd * 0.7 * (1 + 0.8 * wzgl) + szumSp * szum * 1.1 * (1 - 0.5 * Math.Min(1, wzgl));   // wysokie obroty: więcej dołu, mniej sycku
            double niskie = kolektor1.Krok(gaz) * 1.5 + kolektor2.Krok(gaz) * 1.1;
            // trzask wydechu: szum spalin w dwóch pasmach, mocniej pod obciążeniem, przesterowany jak krótkie rury wydechowe
            double bark = (szczek.Krok(szumSp * szum) * 0.5 + szczek2.Krok(szumSp * szum) * 1.3) * (0.7 + 0.9 * obc);
            // strzały w wydechu: przy ujmowaniu gazu i rzadko na jałowych (niedopalona mieszanka)
            if (Zaplon && Obroty > 300 && los.NextDouble() < 0.000004 + spadekObc * 0.0004) strzal = 0.9 + 0.6 * los.NextDouble();
            double pop = strzal * Szum(); strzal *= 1 - 300.0 / Fs;
            bark += pop * 0.8;
            lpWyd += 0.12 * (gaz - lpWyd);
            double wydech = Math.Tanh((niskie + bark + lpWyd * 0.8) * 1.6) / 1.2;

            // zawory: krótkie stuki co 1/14 cyklu przesunięte o pół odstępu (zamknięcie wydechowego), słychać na jałowych
            double zaw = 0;
            double fazaZaw = kat * Cyl / 2 + 0.5;
            double ulZaw = fazaZaw - Math.Floor(fazaZaw);
            if (Obroty > 60 && ulZaw < 0.04) zaw = Szum() * (1 - ulZaw / 0.04);
            hpZaw = zawory.Krok(zaw);
            double mech = hpZaw * (0.10 + 0.05 * wzgl);

            // reduktor (zazębienie ~ 34 zęby × wał) i sprężarka (wirnik 7,06 × wał, 18 łopatek) — ciche tony
            fazaZeb += fWal * 34 / Fs; fazaSpr += fWal * 7.06 * 18 / Fs;
            fazaZeb -= Math.Floor(fazaZeb); fazaSpr -= Math.Floor(fazaSpr);
            double tony = Math.Sin(2 * Math.PI * fazaZeb) * 0.002 * wzgl + Math.Sin(2 * Math.PI * fazaSpr) * 0.0012 * wzgl * wzgl * (0.4 + obc);

            // śmigło: ton przejścia łopat z harmonicznymi + szum modulowany łopatami
            fazaBpf += fBpf / Fs; fazaBpf -= Math.Floor(fazaBpf);
            double p = 2 * Math.PI * fazaBpf;
            double tonSm = Math.Sin(p) + 0.6 * Math.Sin(2 * p + 0.3) + 0.38 * Math.Sin(3 * p + 0.9) + 0.22 * Math.Sin(4 * p + 1.4) + 0.12 * Math.Sin(5 * p + 2.0);
            double modul = 0.55 + 0.45 * Math.Pow(0.5 + 0.5 * Math.Cos(p), 3);
            lpSzum += (0.05 + 0.06 * wzgl) * (Szum() - lpSzum);
            double smiglo = smG * (tonSm * 0.05 + gorny.Krok(Szum()) * modul * 0.3 + lpSzum * modul * 0.7);

            // rozrusznik inercyjny: wycie koła zamachowego (do ~12 000 obr/min), po sprzęgnięciu zwalnia i kręci wałem
            double rozr = 0;
            if (Rozrusznik > 0)
            {
                double celR = Rozrusznik <= 1 ? 9000 + 3500 * Rozrusznik : 12500 * Math.Max(0.3, 2 - Rozrusznik);
                obrRozr += (celR - obrRozr) * 0.6 / Fs;
                fazaRozr += obrRozr / 60 * 2 / Fs; fazaRozr -= Math.Floor(fazaRozr);
                double pr = 2 * Math.PI * fazaRozr;
                rozr = (Math.Sin(pr) * 0.8 + Math.Sin(2 * pr) * 0.15) * 0.012 * Math.Min(1, obrRozr / 3000)
                     + (Rozrusznik > 1 ? Szum() * 0.02 * (Math.Sin(2 * Math.PI * kat * Cyl / 2) > 0.7 ? 1 : 0.3) : 0);   // zgrzyt sprzęgła
            }
            else obrRozr *= 1 - 1.5 / Fs;

            double x = wydech * 0.75 + mech + tony + smiglo + rozr;
            // usunięcie składowej stałej
            double y = x - dcX + 0.995 * dcY; dcX = x; dcY = y;
            // całość przez łagodny dolnoprzepust ~3 kHz (góra pasma tylko w trzaskach, nie w ciągłym szumie)
            double aK = 1 - Math.Exp(-2 * Math.PI * 3000.0 / Fs);
            lpK1 += aK * (y - lpK1); lpK2 += aK * (lpK1 - lpK2); y = lpK2;
            wy[od + s] += (float)(Math.Tanh(y * 0.9) * glosnosc);
        }
        pObc = obc;
    }

    struct Biquad
    {
        double b0, b1, b2, a1, a2, x1, x2, y1, y2;
        public static Biquad Pasmo(int fs, double f, double q)
        {
            double w = 2 * Math.PI * f / fs, al = Math.Sin(w) / (2 * q), a0 = 1 + al;
            return new Biquad { b0 = al / a0, b1 = 0, b2 = -al / a0, a1 = -2 * Math.Cos(w) / a0, a2 = (1 - al) / a0 };
        }
        public double Krok(double x)
        {
            double y = b0 * x + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2;
            x2 = x1; x1 = x; y2 = y1; y1 = y;
            return y;
        }
    }
}
