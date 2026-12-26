// Wiatr zmienia się w ciągu dnia, a nawigator ma na kartce rozpiskę godzina po godzinie (prośba użytkownika 2026-12-26:
// „rozpiska wiatru godzinowa na dany dzień na karteczce, z bazy można ją aktualizować przez radio”).
// Zmiana liczy się z ziarna pogody i zegara, więc host i klienci mają to samo bez dodatkowych danych w sieci.
// Kartka to prognoza: im dalej od wydania, tym większy błąd, i nie zna frontu, który przyjdzie po wydaniu.
// Zgadnięte: wielkość zmian (do ok. ±26° i ±32 % w ciągu doby) i błędy prognozy.
using System;

namespace Mariner.Sim;

public static class WiatrDnia
{
    static double Los(int ziarno, int nr)   // 0..1, powtarzalne
    {
        uint h = (uint)ziarno * 2654435761u ^ (uint)nr * 2246822519u;
        h ^= h >> 15; h *= 2246822519u; h ^= h >> 13; h *= 3266489917u; h ^= h >> 16;
        return h / 4294967296.0;
    }

    /// <summary>Odchylenie od wiatru układu pogody o danej godzinie: skręt [°] i mnożnik prędkości. Okresy dzielą dobę, więc o północy nie ma skoku.</summary>
    public static (double Skret, double Mnoznik) Zmiana(int ziarno, double godz)
    {
        double F(int okresow, int nr) => Math.Sin(2 * Math.PI * (godz * okresow / 24 + Los(ziarno, nr)));
        return (18 * F(1, 1) + 8 * F(3, 2), 1 + 0.22 * F(2, 3) + 0.10 * F(5, 4));
    }

    /// <summary>Prawdziwy wiatr przy wodzie w danym układzie pogody.</summary>
    public static (double Z, double Kt) Prawdziwy(RodzajPogody r, int ziarno, double godz)
    {
        var (z, kt) = Pogoda.WiatrUkladu(r); var (sk, mn) = Zmiana(ziarno, godz);
        return (((z + sk) % 360 + 360) % 360, kt * mn);
    }

    /// <summary>Kartka: minuta doby wydania i układ pogody, który baza wtedy znała.</summary>
    public readonly record struct Kartka(int Minuta, RodzajPogody Uklad)
    {
        public bool Jest => Minuta >= 0;
        public int Kod => Jest ? Minuta + 1440 * (int)Uklad : -1;
        public static Kartka ZKodu(int k) => k < 0 ? new(-1, 0) : new(k % 1440, (RodzajPogody)Math.Clamp(k / 1440, 0, 3));
        public string Wydana => $"{Minuta / 60:00}{Minuta % 60:00}";

        /// <summary>Wiatr z kartki o danej godzinie: skąd [°], przy wodzie [kt].</summary>
        public (double Z, double Kt) Wiatr(int ziarno, double godz)
        {
            var (z, kt) = Prawdziwy(Uklad, ziarno, godz);
            double od = Math.Abs(Math.IEEERemainder(godz - Minuta / 60.0, 24));   // h od wydania
            int l = ziarno ^ Minuta * 7919;
            double F(int nr) => Math.Sin(2 * Math.PI * (godz / 6 + Los(l, nr)));
            return (((z + Math.Min(25, 3 + 2.5 * od) * F(11)) % 360 + 360) % 360, kt * (1 + Math.Min(0.3, 0.04 + 0.03 * od) * F(12)));
        }
    }

    /// <summary>Wiatr na wysokości wobec wiatru przy wodzie (jak Wiatr.NaWysokosciKt).</summary>
    public static double Mnoznik(double wysM) => Math.Pow(Math.Clamp(wysM, 1, 3000) / 10.0, 0.11);

    /// <summary>Wiersze kartki na kolejne godziny: „0900  070°  14   21”.</summary>
    public static (string Godz, string Kier, string Woda, string Ft1500, string Ft5000) Wiersz(Kartka k, int ziarno, int godz)
    {
        var (z, kt) = k.Wiatr(ziarno, godz);
        int kier = (int)Math.Round(z / 5) * 5 % 360;
        return ($"{godz % 24:00}00", $"{kier:000}°", $"{kt:F0}", $"{kt * Mnoznik(1500 * Jedn.Ft):F0}", $"{kt * Mnoznik(5000 * Jedn.Ft):F0}");
    }
}
