// Napęd wieżyczki Martin 250 (AN 01-35EE-1, s. 67 i 72): silnik elektryczny kręci pompą, a prędkość obrotu zależy od skrętu
// rękojeści; puszczony czuwak zatrzymuje pompę. W grze skręt rękojeści = jak daleko wzrok strzelca wyprzedza lufy.
// Bez Godota (test `naped`). Wszystkie liczby niżej zgadnięte, instrukcja podaje tylko zasadę działania.
using System;

namespace Mariner.Sim;

public class NapedWiezy
{
    public const double VMax = 1.0;         // rad/s: pełny skręt rękojeści (57°/s)
    public const double Rozped = 3.5;       // rad/s²: do pełnej prędkości w ok. 0,3 s, hamuje tak samo
    public const double BezPradu = 2.0;     // rad/s²: po zaniku napięcia wieża dobiega i staje
    public const double Wzmocnienie = 9;    // 1/s: prędkość na radian odchyłki; małe odchyłki = wolny, dokładny ruch
    const double TauCelu = 0.08;            // s: wygładzenie prędkości wzroku (mysz i sieć skaczą)
    const double KrokMaks = 1 / 120.0;
    const double PompaStart = 0.35, PompaStop = 0.9;   // s: stała czasowa rozruchu i wybiegu silnika pompy

    public double Az, El;                   // rad
    public double VAz, VEl;                 // rad/s
    /// <summary>Obroty pompy 0…1.</summary>
    public double Pompa;
    /// <summary>Ciśnienie w instalacji 0…1 (1 = 980 psi). Po zatrzymaniu pompy spada powoli.</summary>
    public double Cisnienie;
    /// <summary>Napięcie km bierze ciśnienie z instalacji; false = za małe, gałka nic nie robi.</summary>
    public bool Napnij()
    {
        if (Cisnienie < Km.CisnienieNapinania) return false;
        Cisnienie -= Km.UbytekCisnienia;
        return true;
    }
    const double CisnWzrost = 0.5, CisnUciek = 25;   // s
    double celAz, celEl, ffAz, ffEl;
    bool maCel;

    public NapedWiezy(double az = 0, double el = 0) { Az = az; El = el; }

    /// <summary>Szybkość ruchu 0…1 (dźwięk).</summary>
    public double Ruch => Math.Min(1, Math.Sqrt(VAz * VAz + VEl * VEl) / VMax);

    static double Kat(double a) => Math.IEEERemainder(a, 2 * Math.PI);

    /// <summary>zasilana = pompa ma prąd; obsadzona = strzelec trzyma czuwak; dookola = azymut bez ograniczników; cel w granicach kątów;
    /// zablokowana = blokada lądowania trzyma lufy w miejscu, pompa pracuje jałowo.</summary>
    public void Krok(double dt, bool zasilana, bool obsadzona, double cAz, double cEl, bool dookola, bool zablokowana = false)
    {
        if (dt <= 0) return;
        if (zablokowana) { cAz = celAz = Az; cEl = celEl = El; VAz = VEl = ffAz = ffEl = 0; }
        double dAz = maCel ? dookola ? Kat(cAz - celAz) : cAz - celAz : 0, dEl = maCel ? cEl - celEl : 0;
        double w = 1 - Math.Exp(-dt / TauCelu);
        ffAz += (Math.Clamp(dAz / dt, -VMax, VMax) - ffAz) * w;
        ffEl += (Math.Clamp(dEl / dt, -VMax, VMax) - ffEl) * w;
        celAz = cAz; celEl = cEl; maCel = zasilana;
        if (!zasilana) ffAz = ffEl = 0;
        bool kreci = zasilana && (obsadzona || Ruch > 0.01 || Math.Abs(dookola ? Kat(cAz - Az) : cAz - Az) + Math.Abs(cEl - El) > 0.01);
        Pompa += ((kreci ? 1 : 0) - Pompa) * (1 - Math.Exp(-dt / (kreci ? PompaStart : PompaStop)));
        Cisnienie = Pompa > Cisnienie ? Cisnienie + (Pompa - Cisnienie) * (1 - Math.Exp(-dt / CisnWzrost)) : Math.Max(Pompa, Cisnienie * Math.Exp(-dt / CisnUciek));
        int n = Math.Max(1, (int)Math.Ceiling(dt / KrokMaks));
        double h = dt / n;
        for (int i = 0; i < n; i++)
        {
            // cel przesuwa się w trakcie klatki, żeby wynik nie zależał od liczby klatek
            double reszta = 1 - (i + 1.0) / n;
            double eAz = cAz - dAz * reszta - Az; if (dookola) eAz = Kat(eAz);
            Os(ref Az, ref VAz, eAz, ffAz, h, zasilana);
            Os(ref El, ref VEl, cEl - dEl * reszta - El, ffEl, h, zasilana);
        }
        if (dookola) Az = Kat(Az);
    }

    /// <summary>Gdzie lufy staną, jeśli strzelec teraz puści rękojeści.</summary>
    public (double Az, double El) Postoj => (Az + VAz * Math.Abs(VAz) / (2 * Rozped), El + VEl * Math.Abs(VEl) / (2 * Rozped));

    static void Os(ref double x, ref double v, double e, double ff, double h, bool prad)
    {
        double cel = 0;
        if (prad)
        {   // tyle, żeby zdążyć wyhamować przed celem, plus prędkość samego celu
            double do_celu = Math.Min(Wzmocnienie * Math.Abs(e), Math.Sqrt(2 * 0.8 * Rozped * Math.Abs(e)));
            cel = Math.Clamp(Math.Sign(e) * do_celu + ff, -VMax, VMax);
        }
        double a = (prad ? Rozped : BezPradu) * h;
        v += Math.Clamp(cel - v, -a, a);
        x += v * h;
    }

    // Dziobowa: przy pełnym opuszczeniu (−33°) lufy AN-M2 wchodzą w poszycie nosa. Zmierzone na siatkach gry (KM_M2.glb i PBM3D_gra.glb, co 0,25°):
    // styk na wprost przy −30,5…−32°, przy azymucie 60° −26,8°, 70° −17,5°, 79° −5,3°. Krzywka zostawia ok. 1° zapasu. Instrukcja takiej krzywki nie opisuje.
    static readonly (double Az, double El)[] Krzywka =
        { (0, -29.5), (54, -29.5), (56, -28.7), (60, -25.7), (64, -22.4), (68, -18.7), (72, -14.2), (76, -8.7), (79, -4.2) };

    /// <summary>Najniższe podniesienie luf wieżyczki dziobowej przy tym azymucie (rad): tor luf idzie nad krawędzią nosa.</summary>
    public static double DolDziobowej(double az)
    {
        double a = Math.Abs(az) / Jedn.Deg;
        for (int i = 1; i < Krzywka.Length; i++)
            if (a <= Krzywka[i].Az)
            {
                var (a0, e0) = Krzywka[i - 1]; var (a1, e1) = Krzywka[i];
                return (e0 + (e1 - e0) * (a - a0) / (a1 - a0)) * Jedn.Deg;
            }
        return Krzywka[^1].El * Jedn.Deg;
    }

    /// <summary>Ogranicznik kąta: lufa dalej nie pójdzie i staje.</summary>
    public void Ogranicz(double azMin, double azMax, double elMin, double elMax)
    {
        if (Az < azMin) { Az = azMin; VAz = Math.Max(0, VAz); } else if (Az > azMax) { Az = azMax; VAz = Math.Min(0, VAz); }
        if (El < elMin) { El = elMin; VEl = Math.Max(0, VEl); } else if (El > elMax) { El = elMax; VEl = Math.Min(0, VEl); }
    }
}
