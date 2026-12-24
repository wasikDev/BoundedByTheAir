// Atmosfera tropikalna, ocean (fale Gerstnera wspólne dla fizyki i shadera) oraz wiatr z turbulencją.
using System;

namespace Mariner.Sim;

/// <summary>ISA z przesunięciem temperatury (tropik: +13 °C, czyli 28 °C na poziomie morza).</summary>
public static class Atmosfera
{
    public const double P0 = 101325, T0Isa = 288.15, R = 287.053, Gradient = 0.0065;
    public static double DeltaT = 13.0;

    public static void Stan(double wys, out double rho, out double p, out double t)
    {
        double h = Math.Clamp(wys, -100, 11000);
        double tIsa = T0Isa - Gradient * h;
        p = P0 * Math.Pow(tIsa / T0Isa, Jedn.G / (R * Gradient));
        t = tIsa + DeltaT;
        rho = p / (R * t);
    }

    public static double Rho0 => 1.225;

    /// <summary>Prędkość przyrządowa (IAS ≈ EAS) z prędkości rzeczywistej.</summary>
    public static double Ias(double tas, double rho) => tas * Math.Sqrt(rho / Rho0);
}

/// <summary>Fala Gerstnera. Kierunek = kierunek biegu fali w płaszczyźnie XZ świata.</summary>
public struct Fala
{
    public double KierX, KierZ, Dlugosc, Amplituda, Stromosc, Faza;
    public double K => 2 * Math.PI / Dlugosc;
    public double Omega => Math.Sqrt(Jedn.G * K);
}

public static class Ocean
{
    public const double RhoWody = 1025;

    /// <summary>Stan morza 3 (Hs ≈ 0,9 m) przy pasacie z ENE + martwa fala z SE. Te same liczby idą do shadera.</summary>
    public static Fala[] Fale = Zbuduj(1.0);
    public static double Stan = 1.0;

    /// <summary>
    /// Widmo morza z pasatu: 14 fal wiatrowych o długościach 3–95 m i kierunkach rozrzuconych ±40° wokół 250°
    /// (deterministycznie, ziarno stałe — host, klienci i shader mają identyczne morze) + 2 martwe fale z SE.
    /// Amplitudy ~ L^0,75 (strome krótkie fale, łagodne długie), skalowane do Hs ≈ 0,9 m przy skali 1.
    /// </summary>
    public static Fala[] Zbuduj(double skala)
    {
        const int nWiatr = 14;
        var f = new Fala[nWiatr + 2];
        uint ziarno = 1944;
        double Los() { ziarno = ziarno * 1664525u + 1013904223u; return (ziarno >> 8) / (double)(1 << 24); }
        double sumA2 = 0;
        for (int i = 0; i < nWiatr; i++)
        {
            double dl = 95.0 * Math.Pow(3.0 / 95.0, i / (double)(nWiatr - 1)) * (0.92 + 0.16 * Los());
            double kier = 250 + (Los() * 2 - 1) * 40 * (0.5 + 0.5 * i / (double)nWiatr);
            double amp = 0.0105 * Math.Pow(dl, 0.75);
            f[i] = Nowa(kier, dl, amp, Los() * 6.283);
            sumA2 += amp * amp;
        }
        f[nWiatr] = Nowa(318, 160, 0.30, 1.9);
        f[nWiatr + 1] = Nowa(332, 115, 0.16, 4.2);
        sumA2 += 0.30 * 0.30 + 0.16 * 0.16;
        double hs = 4 * Math.Sqrt(sumA2 / 2);           // Hs ≈ 4·σ, σ² = Σ A²/2
        double k = 0.9 / hs * skala;
        for (int i = 0; i < f.Length; i++) f[i].Amplituda *= k;
        return f;
    }

    static Fala Nowa(double kierDeg, double dl, double amp, double faza)
    {
        double a = kierDeg * Jedn.Deg;
        return new Fala { KierX = Math.Sin(a), KierZ = -Math.Cos(a), Dlugosc = dl, Amplituda = amp, Faza = faza, Stromosc = 1.0 };
    }

    public static void UstawStan(double skala) { Stan = skala; Fale = Zbuduj(skala); }

    static void Przesuniecie(double x0, double z0, double t, out double dx, out double dy, out double dz)
    {
        dx = dy = dz = 0;
        var fale = Fale;
        // w lagunie i na rafie fale niższe (Atole.Tlumienie, te same liczby w shaderze oceanu)
        var teren = Atole.Rodzaj(x0, z0);
        for (int i = 0; i < fale.Length; i++)
        {
            ref readonly Fala f = ref fale[i];
            double k = f.K;
            double th = k * (f.KierX * x0 + f.KierZ * z0) - f.Omega * t + f.Faza;
            double c = Math.Cos(th), s = Math.Sin(th);
            double tl = teren == RodzajTerenu.Ocean ? 1.0 : Atole.Tlumienie(teren, f.Dlugosc);
            double qa = f.Stromosc * f.Amplituda * tl; // orbita kołowa fali głębokowodnej: przesunięcie poziome = amplituda
            dx += qa * f.KierX * c;
            dz += qa * f.KierZ * c;
            dy += f.Amplituda * tl * s;
        }
    }

    /// <summary>Średni napór fal odbijających się od kadłuba, N na metr w poprzek fali, wektor w stronę biegu fal: ½·ρ·g·A²·R² dla każdej
    /// fali. Krótkie odbijają się prawie całe, długie przechodzą pod kadłubem (R² maleje od ok. 15 m długości).</summary>
    public static W3 Napor(double x, double z)
    {
        var w = W3.Zero; var teren = Atole.Rodzaj(x, z);
        foreach (var f in Fale)
        {
            double a = f.Amplituda * (teren == RodzajTerenu.Ocean ? 1.0 : Atole.Tlumienie(teren, f.Dlugosc));
            double p = 0.5 * RhoWody * Jedn.G * a * a / (1 + Math.Pow(f.Dlugosc / 15, 4));
            w += new W3(f.KierX * p, 0, f.KierZ * p);
        }
        return w;
    }

    /// <summary>Wysokość powierzchni morza w punkcie świata (x, z) w chwili t (odwrócenie przesunięcia poziomego).</summary>
    public static double Wysokosc(double x, double z, double t)
    {
        double x0 = x, z0 = z, dx, dy, dz;
        for (int it = 0; it < 3; it++)
        {
            Przesuniecie(x0, z0, t, out dx, out _, out dz);
            x0 = x - dx; z0 = z - dz;
        }
        Przesuniecie(x0, z0, t, out _, out dy, out _);
        return dy;
    }
}

/// <summary>Wiatr pasatowy i turbulencja (deterministyczna od czasu, więc host i testy dają to samo).</summary>
public class Wiatr
{
    public double ZKierunku = 70;      // stopnie, skąd wieje
    public double PredkoscKt = 12;
    public double Turbulencja = 0.6;   // m/s RMS przy ziemi

    /// <summary>Średnia prędkość wiatru [kt] na wysokości [m]; PredkoscKt (HUD, depesze, wieża) to wiatr przy wodzie, 10 m.</summary>
    public double NaWysokosciKt(double wys) => PredkoscKt * Math.Pow(Math.Clamp(wys, 1, 3000) / 10.0, 0.11);

    /// <summary>Średni wiatr [m/s] na wysokości, bez porywów i prądów pionowych: wektor ruchu powietrza.</summary>
    public W3 Sredni(double wys)
    {
        double a = ZKierunku * Jedn.Deg, v = NaWysokosciKt(wys) * Jedn.Kt;
        return new W3(-Math.Sin(a) * v, 0, Math.Cos(a) * v);   // wieje Z kierunku, więc powietrze płynie w przeciwną stronę
    }

    /// <summary>Siła turbulencji w miejscu samolotu, m/s RMS (z chmurą i deszczem); do szarpania sterów.</summary>
    public double Natezenie(double wys, double t, W3 poz)
    {
        if (Turbulencja <= 0) return 0;
        Pogoda.Lokalnie(poz, t, out _, out double mnTurb);
        return Turbulencja * mnTurb * Math.Clamp(1.2 - wys / 3000, 0.3, 1.2);
    }

    /// <summary>Krótkie podrzuty (fale powietrza 25–70 m, przy 90–130 kt ok. 1–2,5 Hz), których nie ma w Wektor: tam najszybsza składowa
    /// ma ok. 0,4 Hz, więc samolot tylko powoli falował, a kabina stała nieruchomo. pion = m/s dla całego skrzydła, przechyl = różnica
    /// między końcówką a osią, m/s. Przychodzą łatami; nisko nad wodą (do 15 m) znikają, żeby rozbieg i wodowanie zostały bez zmian.</summary>
    public void Podrzuty(double wys, double t, W3 poz, out double pion, out double przechyl)
    {
        pion = przechyl = 0;
        double s = Math.Min(Natezenie(wys, t, poz), 2.5) * SilaPodrzutow * Jedn.Smooth(15, 80, wys);
        if (s <= 0) return;
        double a = poz.X * 0.113 + poz.Z * 0.071, b = poz.Z * 0.127 - poz.X * 0.083, c = poz.X * 0.193 + poz.Z * 0.157;   // rad, długości 47, 41 i 25 m
        double lata = 0.55 + 0.45 * Math.Sin(poz.X * 0.0061 + poz.Z * 0.0047 + 0.13 * t) + 0.35 * Math.Sin(poz.Z * 0.0103 - poz.X * 0.0071 + 0.21 * t);
        s *= Math.Max(0.1, lata);
        pion = s * (0.6 * Math.Sin(a + 0.5 * t) + 0.55 * Math.Sin(b + 1.9 - 0.7 * t) + 0.4 * Math.Sin(c + 0.6 + 0.9 * t));
        przechyl = s * (0.7 * Math.Sin(b * 0.8 + 2.7 + 0.6 * t) + 0.5 * Math.Sin(a * 1.3 + 4.1 - 0.4 * t));
    }
    public double SilaPodrzutow = 0.65;   // ułamek turbulencji (zgadnięte)

    // ---- podmuchy burzowe: pionowy ruch powietrza osobno w każdym miejscu, więc lewe i prawe skrzydło oraz ogon dostają co innego ----
    public double SilaPorywow = 1.9;      // amplituda pola na 1 m/s turbulencji (zgadnięte, dobrane do liczb w BurzaTest)
    const double PorywOd = 1.2, PorywPelny = 2.0, PorywMaks = 4.6;   // m/s RMS: pasat poniżej progu bez zmian, szkwały trochę, burza w pełni

    /// <summary>Amplituda podmuchów w tym miejscu [m/s] (0 = brak). Tuż nad wodą zanikają, bo powietrze nie płynie przez jej powierzchnię.</summary>
    public double AmplitudaPorywow(double wysNadWoda, double t, W3 poz)
    {
        double n = Natezenie(wysNadWoda, t, poz);
        return n <= PorywOd ? 0 : SilaPorywow * (Pogoda.Aktywna ? Pogoda.Podmuchy : 1) * Math.Min(n, PorywMaks) * Jedn.Smooth(PorywOd, PorywPelny, n) * Jedn.Smooth(15, 100, wysNadWoda);
    }

    /// <summary>Podmuch pionowy w punkcie świata, bez jednostki (zwykle −1…1), do pomnożenia przez amplitudę. Trzy wielkości wirów:
    /// ok. 300 m podnosi i opuszcza cały samolot, 130 m przechyla, 55 m szarpie. Nieregularny szum, nie sinusy: nie da się go wyczuć z góry.</summary>
    public static double Poryw(W3 p)
    {
        double x = p.X + 0.37 * p.Y, z = p.Z - 0.29 * p.Y;
        double lata = 0.55 + 0.75 * Szum(x / 430, z / 430, 11);   // raz ciszej, raz seria uderzeń
        double w = Math.Max(0.15, lata) * (0.8 * Szum(x / 150, z / 150, 1) + 1.0 * Szum(x / 65, z / 65, 2) + 0.35 * Szum(x / 27, z / 27, 3));
        return w / Math.Sqrt(1 + w * w * 1.6);   // miękki sufit ok. ±0,8: bez niego zbieg trzech wirów łamał ciężki samolot przy zwykłej prędkości
    }

    /// <summary>Gładki szum −1…1 na siatce o oczku 1.</summary>
    static double Szum(double x, double z, int ziarno)
    {
        double fx = Math.Floor(x), fz = Math.Floor(z), u = x - fx, v = z - fz;
        long ix = (long)fx, iz = (long)fz;
        u = u * u * (3 - 2 * u); v = v * v * (3 - 2 * v);
        double a = Los(ix, iz, ziarno), b = Los(ix + 1, iz, ziarno), c = Los(ix, iz + 1, ziarno), d = Los(ix + 1, iz + 1, ziarno);
        return a + (b - a) * u + (c - a + (a - b - c + d) * u) * v;
    }

    static double Los(long x, long z, int ziarno)
    {
        uint h = (uint)x * 374761393u + (uint)z * 668265263u + (uint)ziarno * 2246822519u;
        h = (h ^ (h >> 13)) * 1274126177u; h ^= h >> 16;
        return h / 2147483647.5 - 1;
    }

    public W3 Wektor(double wys, double t, W3 poz)
    {
        var w = Sredni(wys);
        // pogoda (Pogoda.cs): noszenie pod cumulusem, prąd zstępujący w deszczu, rzucanie w chmurze
        Pogoda.Lokalnie(poz, t, out double wPion, out double mnTurb);
        w.Y += wPion;
        if (Turbulencja > 0)
        {
            // suma kilku sinusów o niewspółmiernych częstotliwościach: tani, gładki szum
            double s = Turbulencja * mnTurb * Math.Clamp(1.2 - wys / 3000, 0.3, 1.2);
            double px = poz.X * 0.013, pz = poz.Z * 0.013;
            w.X += s * (Math.Sin(0.71 * t + px) * 0.6 + Math.Sin(1.93 * t + 2.1 + pz) * 0.4);
            w.Y += s * 0.7 * (Math.Sin(1.13 * t + 0.4 + pz) * 0.6 + Math.Sin(2.71 * t + 1.7 - px) * 0.4);
            w.Z += s * (Math.Sin(0.89 * t + 3.3 - px) * 0.6 + Math.Sin(2.37 * t + 0.9) * 0.4);
        }
        return w;
    }
}
