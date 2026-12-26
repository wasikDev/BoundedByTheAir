// Rachunki i podpowiedzi nawigatora (arkusz pod M, Gra/MapaNawigatora.cs). Bez Godota; świat: X wschód, Z południe (północ = −Z), metry.
// Zasada: nic tu nie zna prawdziwej pozycji samolotu. Wiatr wychodzi z dryfometru, pozycja z tego, co podadzą radar i radio.
// Zgadnięte: progi Teraz() (wiatr ważny 20 min, pozycja 25 min, poprawka kursu od 5°), najmniejszy kąt przecięcia linii 20°.
using System;

namespace Mariner.Sim;

public static class Nawigowanie
{
    public enum Cel { Sektor, Okret, Baza, Trasa }
    public enum Przycisk { Brak, ZmierzWiatr, PodajKurs, PrzyjmijPozycje, PoprosRadar, PoprosRadio, SzukajWSektorze, CelOkret }

    public const double WiatrWaznyMin = 20, PozycjaWaznaMin = 25, PoprawkaDeg = 5, MinKatPrzeciecia = 20;

    static double Kat360(double a) => (a % 360 + 360) % 360;
    /// <summary>Różnica kursów −180…180 (+ = a na prawo od b).</summary>
    public static double Roznica(double a, double b) => Math.IEEERemainder(a - b, 360);

    /// <summary>Wiatr z trójkąta prędkości: kurs i prędkość rzeczywista, znos (+ = w prawo) i prędkość nad wodą. Zwraca kierunek, skąd wieje, i węzły.</summary>
    public static (double Z, double Kt) Wiatr(double kursDeg, double tasKt, double znosDeg, double gsKt)
    {
        double k = kursDeg * Jedn.Deg, tor = (kursDeg + znosDeg) * Jedn.Deg;
        double wx = gsKt * Math.Sin(tor) - tasKt * Math.Sin(k), wn = gsKt * Math.Cos(tor) - tasKt * Math.Cos(k);   // dokąd wieje
        double kt = Math.Sqrt(wx * wx + wn * wn);
        return (kt < 0.5 ? 0 : Kat360(Math.Atan2(-wx, -wn) / Jedn.Deg), kt);
    }

    /// <summary>Kurs z poprawką na wiatr, odległość [Mm] i czas [min] na odcinku (dx, dz).</summary>
    public static (double Kurs, double Mm, double Min) DoPunktu(double dx, double dz, double tasKt, double wiatrZ, double wiatrKt)
    {
        double droga = Math.Atan2(dx, -dz) / Jedn.Deg, mm = Math.Sqrt(dx * dx + dz * dz) / 1852, tas = Math.Max(110, tasKt);
        double kurs = BotyZalogi.KursZWiatrem(droga, tas, wiatrZ, wiatrKt);
        double gs = tas * Math.Cos((kurs - droga) * Jedn.Deg) - wiatrKt * Math.Cos((wiatrZ - droga) * Jedn.Deg);
        return (kurs, mm, mm / Math.Max(40, gs) * 60);
    }

    /// <summary>Przecięcie dwóch obustronnych linii namiaru (punkt i kierunek rzeczywisty); null, gdy linie są prawie równoległe.</summary>
    public static (double X, double Z)? Przeciecie(double x1, double z1, double nam1, double x2, double z2, double nam2)
    {
        double s = Math.Sin((nam1 - nam2) * Jedn.Deg);
        if (Math.Abs(s) < Math.Sin(MinKatPrzeciecia * Jedn.Deg)) return null;
        double ux = Math.Sin(nam1 * Jedn.Deg), uz = -Math.Cos(nam1 * Jedn.Deg), vx = Math.Sin(nam2 * Jedn.Deg), vz = -Math.Cos(nam2 * Jedn.Deg);
        double t = ((x2 - x1) * vz - (z2 - z1) * vx) / (ux * vz - uz * vx);
        return (x1 + ux * t, z1 + uz * t);
    }

    /// <summary>Punkt linii namiaru najbliższy pozycji zliczonej (jedna linia nie daje pozycji, ale tyle poprawia).</summary>
    public static (double X, double Z) Rzut(double x, double z, double lx, double lz, double nam)
    {
        double ux = Math.Sin(nam * Jedn.Deg), uz = -Math.Cos(nam * Jedn.Deg), t = (x - lx) * ux + (z - lz) * uz;
        return (lx + ux * t, lz + uz * t);
    }

    // kurs dla pilotów jako jedna liczba polecenia sieciowego (Siec.PolKurs): kurs, Mm, cel, minuty
    public static int Pakuj(double kurs, double mm, double min, Cel cel) =>
        (int)Kat360(Math.Round(kurs)) + 1000 * (int)Math.Clamp(Math.Round(mm), 0, 999) + 1000000 * (int)cel + 10000000 * (int)Math.Clamp(Math.Round(min), 0, 199);
    public static (int Kurs, int Mm, int Min, Cel Cel) Rozpakuj(int a) => (a % 1000 % 360, a / 1000 % 1000, a / 10000000, (Cel)(a / 1000000 % 10));

    public static string Dokad(Cel c) => c switch { Cel.Sektor => "do sektora patrolu", Cel.Okret => "na okręt", Cel.Baza => "do bazy (tender)", _ => "do punktu trasy" };
    public static string Meldunek(int a)
    {
        var (k, mm, min, c) = Rozpakuj(a);
        return $"Nawigator: kurs {k:000}°, {Dokad(c)}, {mm} Mm (ok. {Math.Max(1, min)} min).";
    }

    /// <summary>Co wiadomo na arkuszu (bez prawdziwej pozycji).</summary>
    public struct Stan
    {
        public EtapMisji Etap; public bool NaWodzie, Atak;
        public Cel Cel; public bool CelZnany, OkretZnany, WSektorze, TrasaZostala;
        public double Kurs, Mm, Min;              // policzone do celu
        public double KursPodany;                 // ostatnio podany pilotom, −1 = żaden
        public bool PodanyDoCelu;                 // podany dla tego samego celu (i punktu trasy)
        public bool Dryfometr;                    // widać wodę i samolot leci równo
        public double WiatrWiek, PozycjaWiek;     // min, −1 = brak
        public bool KartkaZla;                    // pomiar wiatru nie zgadza się z kartką
        public string Kandydat;                   // pozycja do przyjęcia („radar 1432”), "" = brak
    }

    /// <summary>Jedno zdanie „co teraz” i przycisk arkusza, którym się to robi.</summary>
    public static (string Tekst, Przycisk P) Teraz(in Stan s)
    {
        if (s.Etap == EtapMisji.Koniec) return ("Koniec lotu. Zielona linia to prawdziwy ślad samolotu, porównaj ze swoim.", Przycisk.Brak);
        string kurs = $"{Kat360(Math.Round(s.Kurs)):000}°";
        if (s.Etap == EtapMisji.Odprawa)
            return !s.CelZnany || s.KursPodany >= 0 && s.PodanyDoCelu && Math.Abs(Roznica(s.Kurs, s.KursPodany)) <= PoprawkaDeg
                ? ("Kurs podany. Po starcie, gdy samolot leci równo, zmierz wiatr.", Przycisk.Brak)
                : ($"Podaj pilotom kurs {kurs} {Dokad(s.Cel)}.", Przycisk.PodajKurs);
        if (s.NaWodzie) return ("Samolot na wodzie. Pozycję ustal po starcie.", Przycisk.Brak);
        if (s.Kandydat != "") return ($"Jest nowa pozycja ({s.Kandydat}). Przyjmij ją, jeśli wygląda sensownie.", Przycisk.PrzyjmijPozycje);
        if (s.Dryfometr && (s.WiatrWiek < 0 || s.WiatrWiek > WiatrWaznyMin))
            return (s.WiatrWiek < 0 ? "Zmierz wiatr i sprawdź, czy kartka mówi prawdę." : "Wiatr mierzony dawno. Zmierz go jeszcze raz.", Przycisk.ZmierzWiatr);
        bool okret = s.Etap == EtapMisji.Kontakt || s.Atak;
        if (okret && !s.OkretZnany) return ("Nie masz pozycji okrętu. Poproś radar o namiar i odległość.", Przycisk.PoprosRadar);
        if ((okret || s.Etap == EtapMisji.Patrol) && s.OkretZnany && s.Cel != Cel.Okret) return ("Znasz pozycję okrętu. Wybierz cel OKRĘT.", Przycisk.CelOkret);
        if (s.Etap == EtapMisji.Patrol && s.WSektorze && s.Cel != Cel.Okret && !(s.Cel == Cel.Trasa && s.TrasaZostala))
            return ("Jesteście w sektorze. Wykreśl trasę szukania.", Przycisk.SzukajWSektorze);
        if (!s.CelZnany) return ("Wybierz cel albo wykreśl trasę na arkuszu.", Przycisk.Brak);
        if (s.KursPodany < 0 || !s.PodanyDoCelu) return ($"Podaj pilotom kurs {kurs} {Dokad(s.Cel)}.", Przycisk.PodajKurs);
        // blisko celu kurs zmienia się z każdą chwilą: bez gonienia poprawek
        double r = Roznica(s.Kurs, s.KursPodany);
        if (s.Mm > 3 && Math.Abs(r) > PoprawkaDeg) return ($"Poprawka: podaj {kurs}, to {Math.Abs(r):F0}° w {(r > 0 ? "prawo" : "lewo")} od poprzedniego.", Przycisk.PodajKurs);
        if (s.PozycjaWiek < 0 || s.PozycjaWiek > PozycjaWaznaMin) return ("Pozycja dawno niesprawdzona. Poproś radar o atol lub bazę, a radio o namiar BZ.", Przycisk.PoprosRadar);
        if (s.KartkaZla) return ("Wiatr nie zgadza się z kartką. Poproś radio o nową z bazy.", Przycisk.PoprosRadio);
        if (s.WiatrWiek < 0) return ("Kurs dobry. Wiatr zmierzysz, gdy widać wodę i samolot leci równo (poniżej ok. 11 000 ft).", Przycisk.Brak);
        return ($"Kurs dobry: {Dokad(s.Cel)} {s.Mm:F0} Mm, ok. {Math.Max(1, s.Min):F0} min.", Przycisk.Brak);
    }
}
