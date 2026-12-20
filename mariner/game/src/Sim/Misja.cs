// Misja patrolowa (pre-alfa): start od bazy, przeszukanie sektora, wykrycie okrętu radarem lub wzrokiem,
// meldunek kontaktu radiem do bazy (4235 kHz, baza odpowiada R), powrót i wodowanie przy bazie.
// Liczy host; stan i pozycja celu idą do klientów w telemetrii, meldunki misji w Meldunkach (do wszystkich).
using System;

namespace Mariner.Sim;

public enum EtapMisji { Odprawa = 0, Patrol = 1, Kontakt = 2, Zameldowano = 3, Powrot = 4, Koniec = 5 }

public class Misja
{
    public EtapMisji Etap = EtapMisji.Odprawa;
    public double CelX, CelZ;            // świat [m]: X wschód, Z południe (północ = −Z)
    public double CelKursDeg, CelKt = 8; // okręt idzie powoli
    public double SektorNamiarDeg, SektorOdlKm;   // środek sektora z rozkazu (od bazy, rzeczywisty)
    public double Czas;                  // s od startu misji
    public double CzasKontaktu = -1, CzasMeldunku = -1, CzasWodowania = -1;
    public double PaliwoStart = -1, PaliwoKoniec = -1;
    public bool WykrytyRadarem, WykrytyWzrokiem;
    public string Rozkaz = "";
    public int Ziarno;
    public double Qnh = 29.92;           // inHg przy bazie (wieża podaje na ATA kanał 1)
    public int KodIff = 1;               // tryb IFF dnia (1–4) z rozkazu
    public readonly DziennikLotu Dziennik = new();   // omówienie po misji (Omowienie.cs)
    int potwierdzeniaPrzyKontakcie;
    public double CzasZmianyPogody;      // s misji, kiedy front zmienia pogodę (12–25 min, z ziarna); <0 = bez zmian
    public static double? ZmianaPogodyPo;   // próby: --zmiana_pogody=s nadpisuje czas
    public bool PogodaZmieniona;
    public static bool WymagajKotwicy;   // gra ustawia true przy starcie (Gra._Ready); testy symulacji bez kotwiczenia zostawiają false
    public bool Wodowano;                       // przyziemienie zaliczone, czeka kotwiczenie przy tenderze
    public double CzasKotwicy = -1, KotwicaOdKiedy = -1;
    public const double PozTenderaX = 450, PozTenderaZ = -650;   // jak Gra/Okrety.PozTendera
    public const double PromienKotwiczenia = 1200;               // m od tendera
    public RodzajPogody NowaPogoda;
    public readonly NadawanieOkretu Nadawanie;   // okręt nadaje Morse'em kaną (nasłuch i namiar DZ, NasluchWroga.cs)
    public int NamiaryOkretu;               // namiary DZ na okręt przekazane nawigatorowi
    public double NajlepszyNamiarBlad = -1;      // ° (najmniejszy błąd namiaru rzeczywistego na okręt)

    public const double ZasiegWzroku = 9000;      // m, okręt widać z ok. 5 Mm w dobrą pogodę
    public const double PromienBazy = 5000;       // m, wodowanie „przy bazie”

    public Misja(int ziarno)
    {
        Ziarno = ziarno;
        var r = new Random(ziarno);
        SektorNamiarDeg = Math.Round(r.NextDouble() * 36) * 10;            // co 10°
        SektorOdlKm = 70 + Math.Round(r.NextDouble() * 4) * 10;            // 70…110 km
        // okręt w sektorze, z rozrzutem ±12 km
        double nam = SektorNamiarDeg * Math.PI / 180, odl = SektorOdlKm * 1000;
        CelX = Math.Sin(nam) * odl + (r.NextDouble() - 0.5) * 24000;
        CelZ = -Math.Cos(nam) * odl + (r.NextDouble() - 0.5) * 24000;
        CelKursDeg = r.NextDouble() * 360;
        Nadawanie = new NadawanieOkretu(ziarno);
        CzasZmianyPogody = ZmianaPogodyPo ?? 720 + r.NextDouble() * 780;
        Qnh = Math.Round(29.72 + r.NextDouble() * 0.40, 2);
        KodIff = 1 + r.Next(4);
        Rozkaz = $"ROZKAZ: patrol w sektorze {SektorNamiarDeg:000}° od bazy, {SektorOdlKm:F0} km (±15 km). "
               + "Meldunek z wywiadu: nieprzyjacielski okręt. Znaleźć (radar SEARCH), zameldować kontakt bazie na 4235 kHz, "
               + "wrócić na radiolatarnię BZ 355 kHz i wodować przy bazie. "
               + "Wywiad radiowy: okręty nieprzyjaciela pracują telegrafią na 380–520 kHz — nasłuch RAX LOW, namiar ramą DZ. "
               + $"IFF dnia: tryb {KodIff}. Ciśnienie przy bazie {Qnh:F2} inHg (wieża na ATA kanał 1).";
    }

    public double OdlCelu(W3 p) => Math.Sqrt((p.X - CelX) * (p.X - CelX) + (p.Z - CelZ) * (p.Z - CelZ));

    /// <summary>Krok misji. Zwraca meldunek dla wszystkich albo null.</summary>
    public string? Krok(double dt, Samolot s, Systemy y)
    {
        bool pierwszy = Czas == 0;
        Czas += dt;
        if (pierwszy) return Rozkaz;
        double kurs = CelKursDeg * Math.PI / 180, v = CelKt * Jedn.Kt;
        CelX += Math.Sin(kurs) * v * dt; CelZ -= Math.Cos(kurs) * v * dt;
        Nadawanie.Krok(dt, s, OdlCelu(s.Poz), Etap == EtapMisji.Koniec);
        double paliwo = 0; foreach (var z in y.ZbiornikGal) paliwo += z;
        if (PaliwoStart < 0) PaliwoStart = paliwo;
        bool naWodzie = s.NaWodzie;
        double odlBazy = Math.Sqrt(s.Poz.X * s.Poz.X + s.Poz.Z * s.Poz.Z);
        double odlCelu = OdlCelu(s.Poz);
        if (Etap != EtapMisji.Koniec) Dziennik.Krok(dt, Czas, s, y, this);
        if (!PogodaZmieniona && CzasZmianyPogody >= 0 && Czas >= CzasZmianyPogody && Etap != EtapMisji.Odprawa && Etap != EtapMisji.Koniec)
        {
            PogodaZmieniona = true;
            NowaPogoda = WybierzNowaPogode(new Random(Ziarno + 77), Pogoda.Cel);
            if (Pogoda.Zmien(NowaPogoda)) return OpisZmianyPogody(NowaPogoda);
        }
        switch (Etap)
        {
            case EtapMisji.Odprawa:
                if (!naWodzie) { Etap = EtapMisji.Patrol; return "Misja: w powietrzu. Kurs na sektor patrolu."; }
                break;
            case EtapMisji.Patrol:
                if (y.CelNaRadarze(s))
                { WykrytyRadarem = true; Dziennik.Wykrycie(s, y, this); return Kontakt("radar: echo okrętu", y); }
                if (odlCelu < Pogoda.ZasiegObserwacji(s.Poz, s.Czas, y.Zegar, ZasiegWzroku) && !naWodzie) { WykrytyWzrokiem = true; Dziennik.Wykrycie(s, y, this); return Kontakt("obserwacja: okręt na wodzie", y); }
                break;
            case EtapMisji.Kontakt:
                if (y.MeldunkiKontaktu > potwierdzeniaPrzyKontakcie) { Etap = EtapMisji.Zameldowano; CzasMeldunku = Czas; return "Misja: baza potwierdziła meldunek. Wracać do bazy."; }
                break;
            case EtapMisji.Zameldowano:
                if (odlBazy < 30000) { Etap = EtapMisji.Powrot; return "Misja: baza w zasięgu 30 km. Przygotować wodowanie."; }
                break;
            case EtapMisji.Powrot:
                if (!Wodowano && naWodzie && odlBazy < PromienBazy && s.V.Dl < 10 * Jedn.Kt)
                {
                    CzasWodowania = Czas; PaliwoKoniec = paliwo;
                    Dziennik.Zamknij(Czas, s, y);
                    if (!WymagajKotwicy) { Etap = EtapMisji.Koniec; return Podsumowanie(); }
                    Wodowano = true;
                    return "Misja: wodowanie zaliczone. Teraz kotwiczenie: podejść do tendera (do 1,2 km), zwolnić poniżej 6 kt i rzucić kotwicę (Insert, piloci). Silniki można wyłączyć.";
                }
                if (Wodowano)
                {
                    double odlTendera = Math.Sqrt((s.Poz.X - PozTenderaX) * (s.Poz.X - PozTenderaX) + (s.Poz.Z - PozTenderaZ) * (s.Poz.Z - PozTenderaZ));
                    bool trzyma = s.KotwicaOp && s.KotwicaNapiecie > 0 && odlTendera < PromienKotwiczenia && s.V.Dl < 3 * Jedn.Kt;
                    if (!trzyma) KotwicaOdKiedy = -1;
                    else
                    {
                        if (KotwicaOdKiedy < 0) KotwicaOdKiedy = Czas;
                        if (Czas - KotwicaOdKiedy >= 15)
                        {
                            Etap = EtapMisji.Koniec; CzasKotwicy = Czas;
                            return Podsumowanie();
                        }
                    }
                }
                break;
        }
        return null;
    }

    /// <summary>Front: pasat psuje się częściej, niż poprawia (styczeń, Marshalle).</summary>
    public static RodzajPogody WybierzNowaPogode(Random r, RodzajPogody teraz) => teraz switch
    {
        RodzajPogody.Pogodnie => r.NextDouble() < 0.65 ? RodzajPogody.Zachmurzenie : RodzajPogody.Szkwaly,
        RodzajPogody.Zachmurzenie => r.NextDouble() < 0.65 ? RodzajPogody.Szkwaly : RodzajPogody.Burza,
        RodzajPogody.Szkwaly => r.NextDouble() < 0.5 ? RodzajPogody.Burza : RodzajPogody.Zachmurzenie,
        _ => RodzajPogody.Szkwaly,   // burza słabnie
    };

    public static string OpisZmianyPogody(RodzajPogody n) => n switch
    {
        RodzajPogody.Zachmurzenie => "Pogoda: od zachodu napływa zachmurzenie, widzialność spada (przelotny deszcz).",
        RodzajPogody.Szkwaly => "Pogoda: przechodzi front szkwałowy — chmury się piętrzą, wiatr i fala rosną, w deszczu słaba widzialność.",
        RodzajPogody.Burza => "Pogoda: zaburzenie tropikalne — zwarta chmura Cb, silne prądy i turbulencja, wyładowania. Omijać chmury!",
        _ => "Pogoda: przejaśnia się, wiatr słabnie.",
    };

    string Kontakt(string jak, Systemy y)
    {
        Etap = EtapMisji.Kontakt; CzasKontaktu = Czas; potwierdzeniaPrzyKontakcie = y.MeldunkiKontaktu;
        return $"Misja: KONTAKT ({jak}). Radiooperator: depesza CONTACT do bazy na 4235 kHz (kanał 2; lista PgUp/PgDn, Enter), czekać na R.";
    }

    public string Podsumowanie()
    {
        static string Mm(double s) => s < 0 ? "—" : $"{(int)(s / 60)} min {(int)(s % 60):00} s";
        return $"Misja wykonana. Czas {Mm(CzasWodowania)}, kontakt po {Mm(CzasKontaktu)} ({(WykrytyRadarem ? "radar" : "wzrok")}), "
             + $"meldunek po {Mm(CzasMeldunku)}, paliwo zużyte {PaliwoStart - PaliwoKoniec:F0} gal."
             + (CzasKotwicy >= 0 ? $" Zakotwiczono przy tenderze po {Mm(CzasKotwicy)}." : "")
             + (NamiaryOkretu > 0 ? $" Namiary radiowe okrętu: {NamiaryOkretu} (najlepszy ±{NajlepszyNamiarBlad:F0}°)." : "")
             + " Omówienie: klawisz O.";
    }

    public static string OpisEtapu(int e) => (EtapMisji)e switch
    {
        EtapMisji.Odprawa => "odprawa (na wodzie przy bazie)",
        EtapMisji.Patrol => "patrol: szukać okrętu w sektorze",
        EtapMisji.Kontakt => "kontakt! zameldować bazie (4235 kHz)",
        EtapMisji.Zameldowano => "meldunek przyjęty: powrót do bazy",
        EtapMisji.Powrot => "podejście: wodować przy bazie i zakotwiczyć przy tenderze",
        EtapMisji.Koniec => "misja wykonana",
        _ => "",
    };
}
