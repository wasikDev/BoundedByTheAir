// Pogoda i pora dnia (bez Godota): chmury, deszcz, widzialność, wiatr, turbulencja i stan morza z jednego z czterech
// układów typowych dla Wysp Marshalla w styczniu (pasat z NE, przelotne szkwały, czasem zaburzenie z burzami),
// oraz położenie słońca i księżyca z zegara misji (9° N, deklinacja słońca −21°, czas słoneczny).
//
// Pole chmur to jedna kafelkowana siatka szumu (N × N na Okres metrów), liczona deterministycznie z ziarna — host,
// klienci, fizyka i shader chmur korzystają z tych samych liczb (Swiat.cs wysyła ją do GPU jako teksturę). Chmury
// dryfują z wiatrem na ich wysokości, więc wystarczy czas symulacji. W sieci idą tylko rodzaj i ziarno (Tel.Pogoda…).
// Liczby są założeniem gry (C): pokrycie, podstawy, widzialność i wiatr dobrane do opisów pogody pasatowej,
// nie z konkretnego dnia.
using System;

namespace Mariner.Sim;

public enum RodzajPogody { Pogodnie = 0, Zachmurzenie = 1, Szkwaly = 2, Burza = 3 }

public static class Pogoda
{
    public const int N = 256;
    public const double Okres = 32000;                 // m na jeden kafel pola chmur

    public static RodzajPogody Rodzaj { get; private set; } = RodzajPogody.Pogodnie;
    public static int Ziarno { get; private set; } = 1944;
    /// <summary>Wpływ na lot (prądy pionowe, turbulencja w chmurach i deszczu). Wyłączone, dopóki gra nie ustawi pogody (testy).</summary>
    public static bool Aktywna;
    public static int Wersja;                          // rośnie przy każdej zmianie (Swiat przeładowuje teksturę)
    public static readonly float[] Pole = new float[N * N];   // percentyl 0..1 (rozkład równomierny: próg = 1 − pokrycie)

    // ---- parametry układu ----
    public static double Pokrycie, Podstawa, Grubosc, Widzialnosc, WiatrZ, WiatrKt, Turb, Morze, Deszczu;
    /// <summary>Siła podmuchów osobnych na każde skrzydło (Wiatr.AmplitudaPorywow): burza 1, szkwały i chmury pasatowe słabiej (zgadnięte).</summary>
    public static double Podmuchy;
    public static bool Wyladowania;
    public static double DryfX, DryfZ;                  // m/s, przesunięcie pola chmur (wiatr na wysokości podstawy)

    public static readonly string[] Nazwy = { "Pogodnie (pasat, cumulusy)", "Zachmurzenie (5/8, przelotny deszcz)", "Przelotne szkwały", "Burza (zaburzenie tropikalne)" };
    public static readonly string[] NazwyKrotkie = { "pogodnie", "zachmurzenie", "szkwały", "burza" };

    static Pogoda() => Ustaw(RodzajPogody.Pogodnie, 1944, false);

    static (double, double, double, double, double, double, double, double, double, double) Parametry(RodzajPogody r) => r switch
    {
        //                          pokrycie podstawa grubość widz.  z    kt   turb  morze deszcz podmuchy
        RodzajPogody.Zachmurzenie => (0.55, 560, 1500, 28000, 65, 16, 0.9, 1.3, 0.05, 0.35),
        RodzajPogody.Szkwaly      => (0.45, 480, 3200, 18000, 55, 20, 1.2, 1.7, 0.14, 0.5),
        RodzajPogody.Burza        => (0.97, 300, 8500, 6000, 40, 28, 1.4, 2.6, 0.45, 1.0),
        _                         => (0.24, 620, 900, 40000, 70, 12, 0.6, 1.0, 0.0, 0.35),
    };

    /// <summary>Średni wiatr układu przy wodzie (skąd, kt), bez zmian w ciągu dnia (WiatrDnia.cs).</summary>
    public static (double Z, double Kt) WiatrUkladu(RodzajPogody r) { var p = Parametry(r); return (p.Item5, p.Item6); }

    /// <summary>Zegar misji [s] dla zmian wiatru w ciągu dnia; −1 = wiatr stały (testy).</summary>
    public static double Zegar { get; private set; } = -1;
    /// <summary>Przelicza wiatr na godzinę; true, gdy coś się zmieniło (co 10 s wystarczy: wiatr skręca najwyżej kilka stopni na godzinę).</summary>
    public static bool UstawZegar(double s)
    {
        if (Zegar >= 0 && s >= 0 && Math.Abs(s - Zegar) < 10) return false;
        Zegar = s; Zastosuj();
        return true;
    }

    // ---- zmiana pogody w locie: pole chmur zostaje (budowane z układu Baza), płynnie przechodzą parametry Zrodlo → Cel ----
    public static RodzajPogody Baza = RodzajPogody.Pogodnie, Zrodlo = RodzajPogody.Pogodnie, Cel = RodzajPogody.Pogodnie;
    public static double Postep = 1;                   // 0..1; 1 = układ Cel w pełni
    public static double CzasPrzejscia = 300;          // s
    public static bool WTrakcieZmiany => Postep < 1;

    public static void Ustaw(RodzajPogody r, int ziarno, bool aktywna = true)
    {
        Aktywna = aktywna;
        if (r == Baza && r == Cel && Postep >= 1 && ziarno == Ziarno && Wersja > 0) return;
        Baza = Zrodlo = Cel = r; Postep = 1; Ziarno = ziarno;
        Zastosuj();
        // dryf pola chmur stały dla układu bazowego (zmiana w trakcie przesunęłaby chmury skokiem: pozycja = x − dryf·t)
        // (wiatr układu bez zmian dobowych: klient dołączający później musi dostać ten sam dryf)
        var (dz, dkt) = WiatrUkladu(r);
        double ar = dz * Jedn.Deg, v = dkt * Jedn.Kt * 1.25;   // na wysokości podstawy wieje mocniej niż przy wodzie
        DryfX = -Math.Sin(ar) * v; DryfZ = Math.Cos(ar) * v;
        ZbudujPole(ziarno, r == RodzajPogody.Burza ? 0.6 : r == RodzajPogody.Pogodnie ? 0.15 : 0.3);
        Wersja++;
    }

    /// <summary>Host: zacznij płynne przejście do innego układu (domyślnie 5 min). Pole chmur się nie zmienia, rośnie pokrycie,
    /// opada podstawa, słabnie widzialność, rośnie wiatr i morze. Zwraca false, gdy poprzednia zmiana jeszcze trwa albo układ ten sam.</summary>
    public static bool Zmien(RodzajPogody cel, double czas = 300)
    {
        if (WTrakcieZmiany || cel == Cel) return false;
        Zrodlo = Cel; Cel = cel; Postep = 0; CzasPrzejscia = Math.Max(1, czas);
        Zastosuj();
        return true;
    }

    /// <summary>Host: krok czasu zmiany.</summary>
    public static void Krok(double dt)
    {
        if (Postep >= 1) return;
        Postep = Math.Min(1, Postep + dt / CzasPrzejscia);
        Zastosuj();
    }

    /// <summary>Klient: stan zmiany z telemetrii (baza pola, źródło, cel, postęp).</summary>
    public static void Synchronizuj(RodzajPogody baza, RodzajPogody zrodlo, RodzajPogody cel, double postep, int ziarno)
    {
        if (baza != Baza || ziarno != Ziarno || Wersja == 0) { Ustaw(baza, ziarno); }
        if (zrodlo == Zrodlo && cel == Cel && Math.Abs(postep - Postep) < 1e-4) return;
        Zrodlo = zrodlo; Cel = cel; Postep = Math.Clamp(postep, 0, 1);
        Zastosuj();
    }

    /// <summary>Kod układu do telemetrii: baza·100 + źródło·10 + cel.</summary>
    public static int Kod => (int)Baza * 100 + (int)Zrodlo * 10 + (int)Cel;

    static void Zastosuj()
    {
        double t = Postep * Postep * (3 - 2 * Postep);
        var a = Parametry(Zrodlo); var b = Parametry(Cel);
        double L(double x, double y) => x + (y - x) * t;
        Pokrycie = L(a.Item1, b.Item1); Podstawa = L(a.Item2, b.Item2); Grubosc = L(a.Item3, b.Item3); Widzialnosc = L(a.Item4, b.Item4);
        WiatrZ = L(a.Item5, b.Item5); WiatrKt = L(a.Item6, b.Item6); Turb = L(a.Item7, b.Item7); Morze = L(a.Item8, b.Item8); Deszczu = L(a.Item9, b.Item9); Podmuchy = L(a.Item10, b.Item10);
        if (Zegar >= 0)
        {
            var (sk, mn) = WiatrDnia.Zmiana(Ziarno, Zegar / 3600);
            WiatrZ = ((WiatrZ + sk) % 360 + 360) % 360; WiatrKt *= mn;
        }
        Rodzaj = Postep < 0.5 ? Zrodlo : Cel;
        Wyladowania = Rodzaj == RodzajPogody.Burza;
    }

    /// <summary>Szum wartości w oktawach (siatki 4…64 oczek na kafel), potem wyrównanie histogramu do percentyla.
    /// duze = waga najgrubszej oktawy (skupiska chmur i linie szkwałów).</summary>
    static void ZbudujPole(int ziarno, double duze)
    {
        uint s = (uint)ziarno * 2654435761u + 12345u;
        float Los() { s ^= s << 13; s ^= s >> 17; s ^= s << 5; return (s & 0xFFFFFF) / (float)0x1000000; }
        int[] oczka = { 4, 8, 16, 32, 64 };
        double[] wagi = { duze, 0.32, 0.22, 0.10, 0.05 };
        var w = new double[N * N];
        for (int o = 0; o < oczka.Length; o++)
        {
            int m = oczka[o];
            var g = new float[m * m];
            for (int i = 0; i < g.Length; i++) g[i] = Los();
            for (int y = 0; y < N; y++)
            {
                double fy = (double)y * m / N; int y0 = (int)fy; double ty = Gladko(fy - y0);
                for (int x = 0; x < N; x++)
                {
                    double fx = (double)x * m / N; int x0 = (int)fx; double tx = Gladko(fx - x0);
                    int x1 = (x0 + 1) % m, y1 = (y0 + 1) % m;
                    double a = g[y0 * m + x0] + (g[y0 * m + x1] - g[y0 * m + x0]) * tx;
                    double b = g[y1 * m + x0] + (g[y1 * m + x1] - g[y1 * m + x0]) * tx;
                    w[y * N + x] += (a + (b - a) * ty) * wagi[o];
                }
            }
        }
        var idx = new int[N * N];
        for (int i = 0; i < idx.Length; i++) idx[i] = i;
        Array.Sort(w.Clone() as double[], idx);
        for (int r = 0; r < idx.Length; r++) Pole[idx[r]] = (float)((r + 0.5) / idx.Length);
    }

    static double Gladko(double t) => t * t * (3 - 2 * t);

    /// <summary>Wartość pola (percentyl 0..1) w punkcie świata o czasie t — dwuliniowo, środki tekseli jak na GPU.</summary>
    public static double Wartosc(double x, double z, double t)
    {
        double u = ((x - DryfX * t) / Okres) * N - 0.5, v = ((z - DryfZ * t) / Okres) * N - 0.5;
        double fu = Math.Floor(u), fv = Math.Floor(v);
        double tu = u - fu, tv = v - fv;
        int x0 = Mod((long)fu), y0 = Mod((long)fv), x1 = (x0 + 1) & (N - 1), y1 = (y0 + 1) & (N - 1);
        double a = Pole[y0 * N + x0] + (Pole[y0 * N + x1] - Pole[y0 * N + x0]) * tu;
        double b = Pole[y1 * N + x0] + (Pole[y1 * N + x1] - Pole[y1 * N + x0]) * tu;
        return a + (b - a) * tv;
    }

    static int Mod(long i) => (int)(((i % N) + N) % N);

    /// <summary>Gęstość chmury 0..1 w rzucie (x, z): 0 = czyste niebo, rośnie powyżej progu pokrycia.</summary>
    public static double Gestosc(double x, double z, double t)
    {
        if (Pokrycie <= 0) return 0;
        double prog = 1 - Pokrycie;
        return Math.Clamp((Wartosc(x, z, t) - prog) / Math.Max(0.05, Pokrycie * 0.6), 0, 1);
    }

    /// <summary>Wierzchołek chmury nad punktem (gęstsze = wyższe kłęby).</summary>
    public static double Wierzch(double gest) => Podstawa + Grubosc * Math.Sqrt(gest);

    /// <summary>Natężenie deszczu 0..1 pod chmurą (pada od podstawy do wody).</summary>
    public static double Deszcz(double x, double z, double t)
    {
        if (Deszczu <= 0) return 0;
        double prog = 1 - Deszczu;
        return Math.Clamp((Wartosc(x, z, t) - prog) / Math.Max(0.03, Deszczu * 0.5), 0, 1);
    }

    /// <summary>Jak gęsto jesteśmy w chmurze (0 = poza): między podstawą a wierzchołkiem, z miękkimi brzegami ±40 m.</summary>
    public static double WChmurze(W3 p, double t)
    {
        double g = Gestosc(p.X, p.Z, t);
        if (g <= 0.02) return 0;
        double gora = Wierzch(g);
        double brzeg = Math.Min(Math.Clamp((p.Y - Podstawa + 40) / 80, 0, 1), Math.Clamp((gora - p.Y + 40) / 80, 0, 1));
        return Math.Clamp(g * 2.5, 0, 1) * brzeg;
    }

    /// <summary>Widzialność pozioma w punkcie [m]: układ, deszcz, chmura.</summary>
    public static double WidzialnoscW(W3 p, double t)
    {
        double v = Widzialnosc;
        double d = p.Y < Podstawa + 100 ? Deszcz(p.X, p.Z, t) : 0;
        v *= 1 - 0.93 * d;
        double c = WChmurze(p, t);
        if (c > 0) v = Math.Min(v, 60 + (1 - c) * 2000);
        return Math.Max(40, v);
    }

    /// <summary>Lokalny dodatek do wiatru [m/s] i mnożnik turbulencji: noszenie pod cumulusem, opad w deszczu, rzucanie w chmurze.</summary>
    public static void Lokalnie(W3 p, double t, out double wPion, out double mnTurb)
    {
        wPion = 0; mnTurb = 1;
        if (!Aktywna) return;
        double g = Gestosc(p.X, p.Z, t);
        double d = Deszcz(p.X, p.Z, t);
        double c = WChmurze(p, t);
        bool burza = Rodzaj == RodzajPogody.Burza;
        // pod podstawą: wznoszenie pod młodym kłębem, w deszczu prąd zstępujący (w burzy mocny, słabnie tuż nad wodą)
        double nadWoda = Math.Clamp(p.Y / 150, 0, 1);
        if (p.Y < Podstawa) wPion += 1.2 * g * (1 - d) - (burza ? 6.0 : 2.5) * d * nadWoda;
        else if (c > 0) wPion += (burza ? 5.0 : 2.0) * c * (1 - 2 * d);
        mnTurb = Math.Min(4, 1 + 1.5 * c + 1.2 * d + (burza ? 0.8 * (c + d) : 0));   // w Cb do ok. 5,5 m/s RMS: omijać
    }

    // ---------------------------------------------------------------- pora dnia ----------------------------------------
    public const double Szerokosc = 7.1, Deklinacja = -14.5;   // baza w lagunie Majuro 7,1° N, ok. 10 lutego 1944
    public const double FazaKsiezyca = 0.62;                     // 0 nów, 0,5 pełnia, 1 nów (przybywa, wieczorem wysoko)

    public static readonly string[] PoryNazwy = { "Świt (06:00)", "Rano (07:40)", "Południe (12:00)", "Popołudnie (15:30)", "Zmierzch (17:45)", "Noc (21:00)", "Przed świtem (04:30)" };
    public static readonly double[] PoryGodz = { 6.0, 7 + 40 / 60.0, 12.0, 15.5, 17.75, 21.0, 4.5 };

    /// <summary>Wysokość i azymut słońca [°] z zegara (s od północy, czas słoneczny miejscowy).</summary>
    public static void Slonce(double zegar, out double wys, out double az) =>
        Pozycja((zegar / 3600.0 - 12) * 15, Deklinacja, out wys, out az);

    /// <summary>Za ciemno w kadłubie bez lamp: słońce niżej niż 3° nad horyzontem (próg zgadnięty — w środku robi się ciemno
    /// już przed zachodem). Boty zapalają wtedy lampki stanowisk i przyciemnione (DIM) oświetlenie przedziałów.</summary>
    public static bool Ciemno(double zegar) { Slonce(zegar, out double w, out _); return w < 3; }

    /// <summary>Księżyc: przesunięty względem słońca o fazę (przybywający wschodzi po południu), deklinacja ok. +15°.</summary>
    public static void Ksiezyc(double zegar, out double wys, out double az) =>
        Pozycja((zegar / 3600.0 - 12) * 15 - FazaKsiezyca * 360, 15, out wys, out az);

    /// <summary>Oświetlona część tarczy księżyca 0..1.</summary>
    public static double Oswietlenie => 0.5 * (1 - Math.Cos(FazaKsiezyca * 2 * Math.PI));

    static void Pozycja(double katGodzDeg, double dekl, out double wys, out double az)
    {
        double h = katGodzDeg * Jedn.Deg, d = dekl * Jedn.Deg, f = Szerokosc * Jedn.Deg;
        double sinW = Math.Sin(f) * Math.Sin(d) + Math.Cos(f) * Math.Cos(d) * Math.Cos(h);
        double w = Math.Asin(Math.Clamp(sinW, -1, 1));
        double y = -Math.Sin(h) * Math.Cos(d);
        double x = Math.Sin(d) * Math.Cos(f) - Math.Cos(d) * Math.Sin(f) * Math.Cos(h);
        wys = w / Jedn.Deg;
        az = (Math.Atan2(y, x) / Jedn.Deg + 360) % 360;
    }

    /// <summary>Ile światła do obserwacji 0..1: dzień 1, zmierzch, noc z księżycem ok. 0,2–0,3 (bez księżyca 0,08).</summary>
    public static double Jasnosc(double zegar)
    {
        Slonce(zegar, out double ws, out _);
        Ksiezyc(zegar, out double wk, out _);
        double dzien = Math.Clamp((ws + 8) / 14, 0, 1);
        double noc = 0.08 + 0.22 * Oswietlenie * Math.Clamp(wk / 15, 0, 1) * (1 - 0.7 * Pokrycie);
        return Math.Max(dzien * (1 - 0.35 * Math.Max(0, Pokrycie - 0.5)), noc);
    }

    /// <summary>Z jakiej odległości widać okręt na wodzie [m] (obserwacja wzrokowa): widzialność × światło, najwyżej limit.</summary>
    public static double ZasiegObserwacji(W3 p, double t, double zegar, double limit) =>
        Math.Min(limit, WidzialnoscW(p, t) * 0.9) * Math.Clamp(Jasnosc(zegar) * 1.1, 0.05, 1);

    public enum TypPioruna { DoWody, PodChmura, WChmurze }

    /// <summary>Wyładowanie: numer, odległość [m] i kierunek [rad, od północy w prawo] od słuchacza oraz rodzaj (kanał do wody, pełznący pod chmurą, sam rozbłysk w chmurze).</summary>
    public readonly record struct Piorun(int Nr, double Odl, double Az, TypPioruna Typ);

    /// <summary>Wyładowanie w chwili t (deterministycznie, w burzy średnio co 8 s): jasność błysku 0..1. Rozkład odległości i rodzajów zgadnięty:
    /// co czwarte bliżej niż ok. 1,8 km, połowa bliżej niż 4,6 km; 60 % do wody, 25 % pod chmurą, 15 % w chmurze.</summary>
    public static double Blysk(double t, out Piorun p)
    {
        p = new Piorun(-1, 0, 0, TypPioruna.WChmurze);
        if (!Wyladowania) return 0;
        const double okno = 6;
        long k = (long)Math.Floor(t / okno);
        uint h = Mieszaj((uint)(k * 2246822519L) ^ (uint)Ziarno * 3266489917u);
        if ((h & 3) == 0) return 0;                        // co czwarte okno cisza
        double t0 = k * okno + (h >> 8 & 0xFF) / 255.0 * (okno - 1.5);
        double dt = t - t0;
        uint h2 = Mieszaj(h ^ 0x9E3779B9u);
        double los = (h2 >> 16 & 0xFF) / 256.0;
        double odl = 600 + 14000 * Math.Pow((h >> 16 & 0xFFF) / 4095.0, 1.8);
        p = new Piorun((int)(k & 0x7FFFFFFF), odl, (h2 & 0xFFF) / 4096.0 * 2 * Math.PI, los < 0.6 ? TypPioruna.DoWody : los < 0.85 ? TypPioruna.PodChmura : TypPioruna.WChmurze);
        if (dt < 0 || dt > 0.6) return 0;
        // dwa-trzy rozbłyski w ciągu pół sekundy
        double b = Math.Exp(-dt * 14) + 0.7 * Math.Exp(-Math.Pow((dt - 0.18) * 30, 2)) + ((h & 4) != 0 ? 0.5 * Math.Exp(-Math.Pow((dt - 0.33) * 30, 2)) : 0);
        return Math.Clamp(b, 0, 1) * Math.Clamp(9000 / odl, 0.25, 1);
    }

    static uint Mieszaj(uint h) { h ^= h >> 15; h *= 2654435761u; h ^= h >> 13; return h; }
}
