// Prowadzenie załogi przez misję (tryb nauki): gdzie teraz jest sektor i okręt względem dziobu, i jedno zdanie „co robię teraz”
// dla radaru, radia, bombardiera i pilotów. Bez Godota; każdy gracz liczy u siebie z telemetrii (Hud.PokazMisje).
// Położenie okrętu pokazuje tylko wtedy, gdy załoga i tak je zna: echo jest na ekranie radaru albo okręt widać z okien.
// Zgadnięte: okno zrzutu torpedy 900–1500 m, celność ±2°, odległość celowania bombardiera 8 km.
using System;

namespace Mariner.Sim;

public static class Prowadzenie
{
    public struct Sytuacja
    {
        public EtapMisji Etap; public bool Atak;
        public double SektorOdlM, SektorKat;             // środek sektora: odległość i kąt od dziobu (+ = w prawo)
        public double ZasiegEchaM;                       // z tej wysokości
        public bool Echo, WidacOkret;                    // echo na ekranie radaru; okręt w zasięgu wzroku
        public double CelOdlM, CelKat, CelKurs, CelKt;   // okręt: kąt od dziobu, kurs rzeczywisty, prędkość
        public double KursDeg, WysM, Kt;
        public bool CelownikMaCel; public double CelownikT;
        public int Bomby, Torpedy;                       // Torpedy: bit 0 = L, 1 = P na zaczepach
    }

    public const double PromienSektoraM = 15000, OknoOd = 900, OknoDo = 1500, MaxFt = 800, MaxKt = 200, TolCelowania = 2;

    static double Kat180(double a) => ((a % 360) + 540) % 360 - 180;
    static double Mm(double m) => m / 1852;

    public static string Kierunek(double kat)
    {
        kat = Kat180(kat);
        double a = Math.Abs(kat);
        return a < 3 ? "prosto przed dziobem" : a > 175 ? "prosto za ogonem" : $"{a:F0}° w {(kat > 0 ? "prawo" : "lewo")}";
    }

    /// <summary>Środek sektora względem samolotu z tego, co jest w telemetrii: baza (odległość, kąt od dziobu), kurs, rozkaz.</summary>
    public static (double OdlM, double Kat) Sektor(double bazaOdlM, double bazaKat, double kursDeg, double sektorNam, double sektorKm)
    {
        double b = (kursDeg + bazaKat) * Jedn.Deg, n = sektorNam * Jedn.Deg;
        double dx = Math.Sin(b) * bazaOdlM + Math.Sin(n) * sektorKm * 1000, dn = Math.Cos(b) * bazaOdlM + Math.Cos(n) * sektorKm * 1000;
        return (Math.Sqrt(dx * dx + dn * dn), Kat180(Math.Atan2(dx, dn) / Jedn.Deg - kursDeg));
    }

    public static string GdzieSektor(in Sytuacja s) => s.SektorOdlM < PromienSektoraM ? "jesteście w sektorze"
        : $"teraz {Kierunek(s.SektorKat)}, {Mm(s.SektorOdlM):F0} Mm";

    static bool Znany(in Sytuacja s) => s.Echo || s.WidacOkret;
    static string Okret(in Sytuacja s) => Znany(s) ? $"okręt {Kierunek(s.CelKat)}, {Mm(s.CelOdlM):F1} Mm" : "okrętu nie widać, pytaj radarzystę";

    /// <summary>Kąt od dziobu, na który trzeba skręcić, żeby torpeda spotkała okręt (z wyprzedzeniem na jego ruch).</summary>
    public static double KatTorpedy(in Sytuacja s)
    {
        double namiar = s.KursDeg + s.CelKat;
        return Kat180(s.CelKat + Systemy.WyprzedzenieTorpedy(s.CelKurs, s.CelKt, namiar, s.CelOdlM, s.Kt * Jedn.Kt, s.WysM));
    }

    public static bool OknoTorpedy(in Sytuacja s) => s.CelOdlM is >= OknoOd and <= OknoDo && s.WysM / Jedn.Ft <= MaxFt && s.Kt <= MaxKt
        && Math.Abs(KatTorpedy(s)) <= TolCelowania;

    static (string, int) Torpeda(in Sytuacja s, StanKabiny k)
    {
        if (!Znany(s) || s.CelOdlM > 4000) return ($"TORPEDA: {Okret(s)}. Podejdź z boku okrętu, zejdź na {MaxFt:F0} ft lub niżej, do {MaxKt:F0} kt", -1);
        string stan = $"TORPEDA: {s.CelOdlM:F0} m, {s.WysM / Jedn.Ft:F0} ft, {s.Kt:F0} kt";
        int nr = (s.Torpedy & 1) != 0 ? 1 : 2, osl = Kabina.I($"TORP_OSL_{nr}"), zrzut = Kabina.I($"TORP_{nr}");
        string strona = nr == 1 ? "L" : "P";
        if (!k.Wl(osl)) return ($"{stan} · podnieś osłonę zrzutu {strona} (pulpit 14)", osl);
        if (OknoTorpedy(s)) return ($"{stan} · ZRZUCAJ {strona}!", zrzut);
        string zle = s.WysM / Jedn.Ft > MaxFt ? $"zejdź na {MaxFt:F0} ft" : s.Kt > MaxKt ? $"zwolnij do {MaxKt:F0} kt"
            : s.CelOdlM < OknoOd ? "za blisko, odejdź i zawróć" : (Math.Abs(KatTorpedy(s)) <= TolCelowania ? "kurs dobry, trzymaj" : $"skręć {Math.Abs(KatTorpedy(s)):F0}° w {(KatTorpedy(s) > 0 ? "prawo" : "lewo")}") + (s.CelOdlM > OknoDo ? $", zrzut od {OknoDo:F0} m" : "");
        return ($"{stan} · {zle}", -1);
    }

    /// <summary>Co robić, gdy lista stanowiska (ListaRozruchu) jest zrobiona; null = ogólny tekst z Hud. Element = co podświetlić (−1 = nic).</summary>
    public static (string Tekst, int Element)? Zadanie(string stanowisko, in Sytuacja s, StanKabiny k)
    {
        bool patrol = s.Etap == EtapMisji.Patrol, kontakt = s.Etap == EtapMisji.Kontakt;
        if (!patrol && !kontakt && !s.Atak) return null;
        switch (stanowisko)
        {
            case "radar" when patrol:
                double doBrzegu = s.SektorOdlM - PromienSektoraM;
                if (doBrzegu > s.ZasiegEchaM)
                    return ($"radar gotowy. Sektor {Kierunek(s.SektorKat)}, {Mm(s.SektorOdlM):F0} Mm; echo okrętu pokaże się najdalej z {Mm(s.ZasiegEchaM):F0} Mm", -1);
                return ("SZUKAJ: okręt to jasna kropka, która przy każdym obrocie wraca w to samo miejsce."
                    + (s.ZasiegEchaM < 50000 ? $" Zasięg teraz {Mm(s.ZasiegEchaM):F0} Mm, wyżej widać dalej" : " Nic? Poproś nawigatora o nowy kurs po sektorze"), -1);
            case "radar":
                return (s.Echo ? "masz echo okrętu: B = przekaż namiar i odległość załodze" + (s.Atak ? "; powtarzaj co minutę, przy zbliżaniu mniejszy zakres" : "")
                    : "echo zniknęło: zakres 50 Mm, a pilot niech wejdzie wyżej albo zawróci", -1);
            case "radio" when patrol:
                return ("rama w minimum: B = namiar okrętu dla nawigatora. Powtórz za ok. 5 min, dwie linie przetną się na okręcie", -1);
            case "radio" when kontakt:
                return ("zamelduj okręt: PgUp / PgDn wybierz depeszę CONTACT (nr 1–7), Enter = NADAJ, potem czekaj na odpowiedź bazy", -1);
            case "bombardier" when patrol:
                return ("wypatruj okrętu. Ty masz bomby (tablica z lewej, B = celownik), torpedy zrzucają piloci", -1);
            case "bombardier":
                if (s.Bomby == 0) return (s.Torpedy != 0 ? "bomby zużyte. Zostały torpedy, zrzucają je piloci (pulpit 13 i 14)" : "nie ma już bomb ani torped", -1);
                if (s.CelownikMaCel)
                    return ("cel zaznaczony, bomby pójdą same" + (s.CelownikT > 0 ? $" za {s.CelownikT:F0} s" : "") + ". Pilot leci wg P.D.I.; PPM = skasuj cel", -1);
                if (s.WidacOkret && s.CelOdlM < 8000) return ($"{Okret(s)}: B = celownik, mysz na okręt, LPM = zaznacz cel", -1);
                return ($"tablica gotowa, {Okret(s)}. Z bliska: B, mysz na okręt, LPM", -1);
            case "pilot" when s.Atak && s.Bomby == 0 && s.Torpedy != 0:
            case "copilot" when s.Atak && s.Torpedy != 0:
                return Torpeda(s, k);
            case "pilot" when s.Atak:
                if (s.CelownikMaCel) return ("bombardier ma cel: wskazówka P.D.I. na środek, skrzydła poziomo, stała wysokość", -1);
                return ($"{Okret(s)}. Leć prosto na niego, ok. 1000 ft, 140 kt, bombardier zaznaczy cel", -1);
        }
        return null;
    }
}
