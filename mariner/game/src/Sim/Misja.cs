// Misja patrolowa (pre-alfa): start od bazy, przeszukanie sektora, wykrycie okrętu radarem lub wzrokiem,
// meldunek kontaktu radiem do bazy (4235 kHz, baza odpowiada R), powrót i wodowanie przy bazie.
// Liczy host; stan i pozycja celu idą do klientów w telemetrii, meldunki misji w Meldunkach (do wszystkich).
using System;

namespace Mariner.Sim;

public enum EtapMisji { Odprawa = 0, Patrol = 1, Kontakt = 2, Zameldowano = 3, Powrot = 4, Koniec = 5 }

/// <summary>Rozkaz ataku na okręt po przyjętym meldunku i jego wynik.</summary>
public enum StanAtaku { Brak = 0, Trwa = 1, Zatopiony = 2, Uszkodzony = 3, Chybiony = 4, Zaniechany = 5 }

public class Misja
{
    // ---- atak na okręt (SystemyAtak.cs, SystemyBombardier.cs) ----
    public StanAtaku Atak = StanAtaku.Brak;
    public bool WynikZameldowany;
    public bool AtakTrwa => Atak == StanAtaku.Trwa;
    public bool WynikDoZameldowania => Atak is StanAtaku.Zatopiony or StanAtaku.Uszkodzony or StanAtaku.Chybiony && !WynikZameldowany;
    public const double OdejscieOdCelu = 20000;  // m (zgadnięte): o tyle dalej niż najbliżej celu = atak zakończony
    double najblizejCelu; int wynikiPrzed; bool komoryPuste;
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
    int fazaFrontu;                      // 0 = nic nie idzie, 1 = wiatr już rośnie, 2 = chmury na horyzoncie, 3 = front nad nami
    int nrFrontu;
    const double FrontWidoczny = 24000, FrontNad = 1500;   // m do linii frontu: „ciemne chmury na horyzoncie” i „jesteśmy w nim” (zgadnięte)
    public static bool WymagajKotwicy;   // gra ustawia true przy starcie (Gra._Ready); testy symulacji bez kotwiczenia zostawiają false
    // ---- wodowanie awaryjne na morzu (poza bazą): SOS, ponton, ratunek Dumbo, groźba zatonięcia ----
    public bool Awaryjne;                       // samolot wylądował na morzu daleko od bazy
    public double CzasAwaryjnego = -1, CzasRatunku = -1, Zagrozenie;   // s misji; s zalewania kadłuba (zatonięcie po 240 s)
    public bool Zatonal, ZalogaWPontonie;
    public string Wynik = "";                   // URATOWANI / ZATONĘLI / NIEODNALEZIENI
    int sosPrzyAwarii;
    public const double CzasDoZatoniecia = 240, OdnalezienieBezSos = 3600, ProgWodyT = 7.0;
    double maxOdlBazy;                          // najdalej od bazy w tym locie (powrót bez kontaktu albo bez meldunku)
    public const double OdlotOdBazy = 15000;    // m (zgadnięte): dopiero po takim oddaleniu wodowanie przy bazie kończy lot
    public bool Wodowano;                       // przyziemienie zaliczone, czeka kotwiczenie przy tenderze
    public double CzasKotwicy = -1, KotwicaOdKiedy = -1;
    public const double PozTenderaX = 450, PozTenderaZ = -650;   // jak Gra/Okrety.PozTendera
    public const double PromienKotwiczenia = 1200;               // m od tendera
    public RodzajPogody NowaPogoda;
    public readonly NadawanieOkretu Nadawanie;   // okręt nadaje Morse'em kaną (nasłuch i namiar DZ, NasluchWroga.cs)
    public int NamiaryOkretu;               // namiary DZ na okręt przekazane nawigatorowi
    public double NajlepszyNamiarBlad = -1;      // ° (najmniejszy błąd namiaru rzeczywistego na okręt)

    public const double ZasiegWzroku = 9000;      // m, okręt widać z ok. 5 Mm w dobrą pogodę
    public const double RatunekPrzyBazieS = 420;   // s (zgadnięte): łodzie ratownicze z bazy przy rozbiciu < 5 km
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
        NaWolnaWode();
        Nadawanie = new NadawanieOkretu(ziarno);
        CzasZmianyPogody = ZmianaPogodyPo ?? 720 + r.NextDouble() * 780;
        Qnh = Math.Round(29.72 + r.NextDouble() * 0.40, 2);
        KodIff = 1 + r.Next(4);
        Rozkaz = $"ROZKAZ: patrol w sektorze {SektorNamiarDeg:000}° od bazy, {SektorOdlKm:F0} km (±15 km). "
               + "Znaleźć nieprzyjacielski okręt, zameldować bazie na 4235 kHz, po potwierdzeniu zaatakować, zameldować wynik i wrócić. "
               + "Okręt nadaje telegrafią na 380–520 kHz (radio: nasłuch i namiar). "
               + $"IFF dnia: tryb {KodIff}. Ciśnienie przy bazie {Qnh:F2} inHg." + OpisRejonu(nam, odl) + " Rozkaz pod kropką przez cały lot.";
    }

    /// <summary>Rozkaz: najbliższy atol przy środku sektora (do 60 km) i jego przynależność w lutym 1944.</summary>
    static string OpisRejonu(double namRad, double odlM)
    {
        if (!Atole.Wczytane) return "";
        double x = Math.Sin(namRad) * odlM, z = -Math.Cos(namRad) * odlM;
        Atol? a = null; double d = double.MaxValue;   // najbliższy poza atolem bazy (Majuro)
        foreach (var at in Atole.Lista)
        {
            if (at.X * at.X + at.Z * at.Z < at.Promien * at.Promien * 2.5) continue;
            double dd = Math.Sqrt((at.X - x) * (at.X - x) + (at.Z - z) * (at.Z - z));
            if (dd < d) { d = dd; a = at; }
        }
        if (a == null || d > 60000 + a.Promien) return " Rejon sektora: otwarte morze.";
        string st = a.Stan switch
        {
            StanAtolu.Japonia => " — garnizon nieprzyjaciela (ominięty), artyleria plot.: nie schodzić nisko nad atol",
            StanAtolu.Usa => " — w naszych rękach",
            _ => " — bez garnizonu",
        };
        double nam = (Math.Atan2(a.X - x, -(a.Z - z)) / Jedn.Deg + 360) % 360;
        return d < a.Promien ? $" Rejon sektora: atol {a.Nazwa}{st}." : $" Rejon sektora: atol {a.Nazwa} {d / 1852:F0} Mm na {nam:000}° od środka sektora{st}.";
    }

    public double OdlCelu(W3 p) => Math.Sqrt((p.X - CelX) * (p.X - CelX) + (p.Z - CelZ) * (p.Z - CelZ));

    /// <summary>Krok misji. Zwraca meldunek dla wszystkich albo null.</summary>
    public string? Krok(double dt, Samolot s, Systemy y)
    {
        bool pierwszy = Czas == 0;
        Czas += dt;
        if (pierwszy) return Rozkaz;
        // przed dziobem rafa albo ląd (do 800 m): okręt skręca w prawo ok. 1°/s, aż ma wolną wodę
        {
            double kr = CelKursDeg * Math.PI / 180;
            if (Atole.Wczytane && Atole.Przeszkoda(CelX, CelZ, CelX + Math.Sin(kr) * 800, CelZ - Math.Cos(kr) * 800)) CelKursDeg = (CelKursDeg + dt) % 360;
        }
        double kurs = CelKursDeg * Math.PI / 180, v = CelKt * Jedn.Kt;
        CelX += Math.Sin(kurs) * v * dt; CelZ -= Math.Cos(kurs) * v * dt;
        Nadawanie.Krok(dt, s, OdlCelu(s.Poz), Etap == EtapMisji.Koniec || y.CelTonie > 0);
        double paliwo = 0; foreach (var z in y.ZbiornikGal) paliwo += z;
        if (PaliwoStart < 0) PaliwoStart = paliwo;
        bool naWodzie = s.NaWodzie;
        double odlBazy = Math.Sqrt(s.Poz.X * s.Poz.X + s.Poz.Z * s.Poz.Z);
        double odlCelu = OdlCelu(s.Poz);
        if (!naWodzie) maxOdlBazy = Math.Max(maxOdlBazy, odlBazy);
        if (Etap != EtapMisji.Koniec) Dziennik.Krok(dt, Czas, s, y, this);
        if (Etap != EtapMisji.Koniec && KrokFrontu(s) is string wf) return wf;
        if (Etap != EtapMisji.Koniec && KrokAtaku(odlCelu, y) is string wa) return wa;
        if (Awaryjne && Etap != EtapMisji.Koniec) return KrokAwaryjny(dt, s, y, paliwo);
        if (!Awaryjne && Etap is EtapMisji.Patrol or EtapMisji.Kontakt or EtapMisji.Zameldowano or EtapMisji.Powrot
            && !Wodowano && naWodzie && odlBazy >= PromienBazy && s.V.Dl < 10 * Jedn.Kt && Czas > 60)
        {
            Awaryjne = true; CzasAwaryjnego = Czas; PaliwoKoniec = paliwo; CzasWodowania = Czas; sosPrzyAwarii = y.MeldunkiSos;
            Dziennik.Zamknij(Czas, s, y);
            return $"Misja: WODOWANIE AWARYJNE na morzu, {odlBazy / 1852:F0} Mm od bazy. Radio: SOS DITCHING na 4235 kHz (baza wyśle Dumbo). Piloci: ponton 5 (End), a gdy kadłub nabiera wody — opuścić samolot (0 lub num. 0). Mechanik: pompa zęzowa, uszczelnianie.";
        }
        // rozbicie przy bazie (dno rozbite, < 5 km): baza widzi wodę i dymy, motorówki i łódź ratownicza są na miejscu bez SOS-u
        if (!Awaryjne && Etap is EtapMisji.Patrol or EtapMisji.Kontakt or EtapMisji.Zameldowano or EtapMisji.Powrot
            && !Wodowano && naWodzie && odlBazy < PromienBazy && y.KadlubRozbity && s.V.Dl < 10 * Jedn.Kt && Czas > 60)
        {
            Awaryjne = true; CzasAwaryjnego = Czas; PaliwoKoniec = paliwo; CzasWodowania = Czas; sosPrzyAwarii = y.MeldunkiSos;
            CzasRatunku = Czas + RatunekPrzyBazieS;
            Dziennik.Zamknij(Czas, s, y);
            return $"Misja: ROZBICIE przy bazie, {odlBazy / 1852:F1} Mm. Baza widzi was z brzegu, łodzie ratownicze wypłynęły — będą za {RatunekPrzyBazieS / 60:F0} min. Ponton 5 (End), a gdy kadłub nabiera wody — opuścić samolot (0 lub num. 0).";
        }
        // powrót bez kontaktu albo bez meldunku: wodowanie przy bazie też kończy lot (raport: zadanie wykonane częściowo);
        // do 2026-12-22 misja wisiała wtedy bez końca w etapie patrolu lub kontaktu
        if ((Etap is EtapMisji.Patrol or EtapMisji.Kontakt) && naWodzie && odlBazy < PromienBazy && maxOdlBazy > OdlotOdBazy && s.V.Dl < 10 * Jedn.Kt)
        {
            Etap = EtapMisji.Powrot;
            return CzasKontaktu < 0 ? "Misja: powrót do bazy bez kontaktu z okrętem." : "Misja: powrót do bazy, kontakt niezameldowany.";
        }
        switch (Etap)
        {
            case EtapMisji.Odprawa:
                if (!naWodzie && s.WysNadWoda > 10)   // odbicie od fali na rozbiegu to jeszcze nie start
                    { Etap = EtapMisji.Patrol; return "Misja: w powietrzu. Kurs na sektor patrolu."; }
                break;
            case EtapMisji.Patrol:
                if (y.CelNaRadarze(s))
                { WykrytyRadarem = true; Dziennik.Wykrycie(s, y, this); return Kontakt("radar: echo okrętu", y); }
                if (odlCelu < Pogoda.ZasiegObserwacji(s.Poz, s.Czas, y.Zegar, ZasiegWzroku) && !naWodzie) { WykrytyWzrokiem = true; Dziennik.Wykrycie(s, y, this); return Kontakt("obserwacja: okręt na wodzie", y); }
                break;
            case EtapMisji.Kontakt:
                if (y.MeldunkiKontaktu > potwierdzeniaPrzyKontakcie) { Etap = EtapMisji.Zameldowano; CzasMeldunku = Czas; return "Misja: baza potwierdziła meldunek. " + RozkazAtaku(odlCelu, y); }
                break;
            case EtapMisji.Zameldowano:
                if (odlBazy < 30000 && !AtakTrwa) { Etap = EtapMisji.Powrot; return "Misja: baza w zasięgu 30 km. Przygotować wodowanie."; }
                break;
            case EtapMisji.Powrot:
                if (!Wodowano && naWodzie && odlBazy < PromienBazy && s.V.Dl < 10 * Jedn.Kt)
                {
                    CzasWodowania = Czas; PaliwoKoniec = paliwo;
                    Dziennik.Zamknij(Czas, s, y);
                    if (!WymagajKotwicy) { Etap = EtapMisji.Koniec; return Podsumowanie(); }
                    Wodowano = true;
                    return "Misja: wodowanie zaliczone. Teraz kotwiczenie: podejść do tendera (do 1,2 km), zwolnić poniżej 6 kt i rzucić kotwicę (4 lub Insert, piloci). Silniki można wyłączyć.";
                }
                if (Wodowano)
                {
                    double odlTendera = Math.Sqrt((s.Poz.X - PozTenderaX) * (s.Poz.X - PozTenderaX) + (s.Poz.Z - PozTenderaZ) * (s.Poz.Z - PozTenderaZ));
                    // bez warunku napiętej liny: przy słabym wietrze i zgaszonych silnikach samolot stał na luźnej linie i misja nie kończyła się nigdy
                    bool trzyma = s.KotwicaOp && odlTendera < PromienKotwiczenia && s.V.Dl < 3 * Jedn.Kt;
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

    /// <summary>Próby i zrzuty (--rozkaz_ataku): meldunek o okręcie jest już potwierdzony, rozkaz przychodzi od razu.</summary>
    public void ProbaRozkazu() { Etap = EtapMisji.Kontakt; potwierdzeniaPrzyKontakcie = -1; }

    /// <summary>Atole (Atole.cs): okręt nie może stać na rafie ani na lądzie — odsuwa się po spirali na wolną wodę.</summary>
    void NaWolnaWode()
    {
        for (int k = 0; k < 200 && Atole.Rodzaj(CelX, CelZ) >= RodzajTerenu.Rafa; k++)
        { double a = k * 0.7; CelX += Math.Cos(a) * 150 * (1 + k / 10.0); CelZ += Math.Sin(a) * 150 * (1 + k / 10.0); }
    }

    public const double OdlProbyOkretu = 7000;   // m: tuż poza zasięgiem dział 127 mm, ok. 1,5 min lotu
    /// <summary>Polecenie testowe (menu pauzy, piloci/host): okręt przed dziobem, burtą do nas, cały i z obsadą dział od nowa;
    /// rozkaz ataku już wydany, pełny ładunek bomb i torped. Samolot musi lecieć. Zwraca meldunek.</summary>
    public string OkretWPoblizu(Samolot s, Systemy y)
    {
        s.Q.Katy(out double kurs, out _, out _);
        CelX = s.Poz.X + Math.Sin(kurs) * OdlProbyOkretu; CelZ = s.Poz.Z - Math.Cos(kurs) * OdlProbyOkretu;
        CelKursDeg = (kurs / Jedn.Deg + 90 + 360) % 360;
        NaWolnaWode();
        y.UzbrojenieOdNowa(s);
        double odl = OdlCelu(s.Poz);
        Etap = EtapMisji.Zameldowano; if (CzasKontaktu < 0) CzasKontaktu = Czas; if (CzasMeldunku < 0) CzasMeldunku = Czas;
        WynikZameldowany = komoryPuste = false;
        double nam = (Math.Atan2(CelX - s.Poz.X, -(CelZ - s.Poz.Z)) / Jedn.Deg + 360) % 360;
        return $"Test: okręt nieprzyjaciela {odl / 1852:F1} Mm na {nam:000}°, bomby i torpedy uzupełnione. " + RozkazAtaku(odl, y);
    }

    string RozkazAtaku(double odlCelu, Systemy y)
    {
        Atak = StanAtaku.Trwa; najblizejCelu = odlCelu; wynikiPrzed = y.MeldunkiWyniku;
        if (KrokAtaku(odlCelu, y) is string juz) return juz.Replace("Misja: ", "");   // okręt tonie albo komory puste już przed rozkazem
        return "ROZKAZ ATAKU: zniszczyć okręt bombami lub torpedami. Piloci: klucz bomb; bombardier: BOMBY (tablica z MASTER ON, B i cel na okręcie). TORPEDY zrzucają piloci: pulpit 13 i 14. "
             + $"Rezygnacja: odlecieć {OdejscieOdCelu / 1852:F0} Mm od okrętu.";
    }

    /// <summary>Wynik ataku: okręt tonie, brak uzbrojenia albo samolot odleciał. Późniejsze zatopienie poprawia wynik.</summary>
    string? KrokAtaku(double odlCelu, Systemy y)
    {
        if (Atak == StanAtaku.Brak) return null;
        if (Atak != StanAtaku.Trwa)
        {
            if (Atak != StanAtaku.Zatopiony && y.CelTonie > 0) { WynikZameldowany = false; wynikiPrzed = y.MeldunkiWyniku; Atak = StanAtaku.Zatopiony; return OpisWyniku(y); }
            if (WynikDoZameldowania && y.MeldunkiWyniku > wynikiPrzed) { WynikZameldowany = true; return "Misja: baza przyjęła meldunek o wyniku ataku."; }
            return null;
        }
        najblizejCelu = Math.Min(najblizejCelu, odlCelu);
        bool odlecial = odlCelu > najblizejCelu + OdejscieOdCelu || Awaryjne;
        if (y.CelTonie > 0) Atak = StanAtaku.Zatopiony;
        else if (y.KoniecUzbrojenia || odlecial)
            Atak = y.CelUszkodzenie > 0 ? StanAtaku.Uszkodzony : y.ZrzuconeBomby + y.ZrzuconeTorpedy > 0 ? StanAtaku.Chybiony : StanAtaku.Zaniechany;
        else
        {
            if (y.Bomby > 0 || y.BombyLeca || komoryPuste) return null;
            komoryPuste = true;
            return $"Misja: bomby zużyte, okręt jeszcze pływa. Zostały torpedy ({2 - y.ZrzuconeTorpedy}): atak z boku, ≤ 800 ft, ≤ 200 kt, albo powrót (odlecieć {OdejscieOdCelu / 1852:F0} Mm od okrętu).";
        }
        wynikiPrzed = y.MeldunkiWyniku;
        return OpisWyniku(y);
    }

    string OpisWyniku(Systemy y)
    {
        if (Atak == StanAtaku.Zaniechany) return "Misja: atak zaniechany, okręt płynie dalej. Wracać do bazy.";
        string depesza = Atak switch { StanAtaku.Zatopiony => "ENEMY SHIP SUNK", StanAtaku.Uszkodzony => "ENEMY SHIP DAMAGED", _ => "ATTACK MADE NO HITS" };
        return $"Misja: WYNIK ATAKU: {OpisAtaku((int)Atak)}. Bomby: zrzucone {y.ZrzuconeBomby}, trafione {y.TrafieniaBomb}, tuż przy burcie {y.BliskieBomby}; "
             + $"torpedy: zrzucone {y.ZrzuconeTorpedy}, trafione {y.TrafieniaTorped}. Radio: depesza {depesza}. Wracać do bazy.";
    }

    public static string OpisAtaku(int a) => (StanAtaku)a switch
    {
        StanAtaku.Trwa => "atak trwa", StanAtaku.Zatopiony => "okręt zatopiony", StanAtaku.Uszkodzony => "okręt uszkodzony",
        StanAtaku.Chybiony => "bez trafień", StanAtaku.Zaniechany => "atak zaniechany", _ => "bez rozkazu ataku",
    };

    string? KrokAwaryjny(double dt, Samolot s, Systemy y, double paliwo)
    {
        string? m = null;
        double woda = DziennikLotu.SumaWody(y);
        bool zagrozony = !Zatonal && (woda > ProgWodyT || y.KadlubRozbity);
        double przed = Zagrozenie;
        Zagrozenie = zagrozony ? Zagrozenie + dt : Math.Max(0, Zagrozenie - dt);
        if (przed == 0 && Zagrozenie > 0) m = $"Misja: kadłub nabiera wody — zatonie za {CzasDoZatoniecia / 60:F0} min! Pompa zęzowa, uszczelnić przeciek albo opuścić samolot (0 lub num. 0, ponton 5 (End)).";
        else if (przed < CzasDoZatoniecia - 60 && Zagrozenie >= CzasDoZatoniecia - 60) m = "Misja: kadłub zalany — zatonie za minutę!";
        double odlBazy = Math.Sqrt(s.Poz.X * s.Poz.X + s.Poz.Z * s.Poz.Z);
        if (CzasRatunku < 0 && y.MeldunkiSos > sosPrzyAwarii)
        {
            CzasRatunku = Czas + (15 + odlBazy / 1852 / 150 * 60) * 60;   // jak ETAR w depeszy: start 15 min + lot Dumbo 150 kt
            m ??= $"Misja: baza potwierdziła SOS — Dumbo przyleci za {(CzasRatunku - Czas) / 60:F0} min. Utrzymać się na wodzie.";
        }
        ZalogaWPontonie = (y.Ponton.ZalogaNaPontonie > 0 || y.Ponton.Ludzie > 0) && y.Ponton.Stan is StanPontonu.Przy or StanPontonu.Dryfuje;
        if (!Zatonal && Zagrozenie >= CzasDoZatoniecia)
        {
            Zatonal = true;
            if (!ZalogaWPontonie) return Zakoncz("ZATONĘLI", "Misja: samolot zatonął z załogą na pokładzie. Misja nieudana.");
            m = "Misja: samolot zatonął — załoga w pontonie. Czekać na Dumbo.";
        }
        bool ratunek = CzasRatunku >= 0 && Czas >= CzasRatunku;
        bool odnalezienie = CzasRatunku < 0 && Czas - CzasAwaryjnego >= OdnalezienieBezSos;
        if (ratunek || odnalezienie)
        {
            if (Zatonal && !ZalogaWPontonie) return Zakoncz("ZATONĘLI", "Misja: samolot zatonął, nikt nie zdążył do pontonu.");
            if (ratunek) return Zakoncz("URATOWANI", "Misja: Dumbo nad wami — załoga uratowana" + (Zatonal ? " z pontonu." : ", samolot na wodzie."));
            return Zakoncz("NIEODNALEZIENI", "Misja: bez SOS nikt was nie szukał — po godzinie patrol przeleciał obok. Nieudane.");
        }
        return m;
    }

    string Zakoncz(string wynik, string komunikat) { Wynik = wynik; Etap = EtapMisji.Koniec; return komunikat + " " + Podsumowanie(); }

    /// <summary>Pogoda misji: najpierw wiatr, potem ciemne chmury na horyzoncie, na końcu front nad samolotem. Po burzy kolejna zmiana ją rozgania.</summary>
    string? KrokFrontu(Samolot s)
    {
        if (!PogodaZmieniona && CzasZmianyPogody >= 0 && Czas >= CzasZmianyPogody && Etap != EtapMisji.Odprawa)
        {
            PogodaZmieniona = true;
            NowaPogoda = WybierzNowaPogode(new Random(Ziarno + 77 + nrFrontu), Pogoda.Cel);
            if (!Pogoda.Zmien(NowaPogoda, x: s.Poz.X, z: s.Poz.Z)) return null;
            nrFrontu++; fazaFrontu = 1;
            return Pogoda.Poprawa ? null : $"Pogoda: wiatr tężeje i skręca na {Pogoda.FrontSkad:000}°, morze rośnie.";
        }
        if (fazaFrontu == 0) return null;
        if (fazaFrontu == 1 && Pogoda.FrontOdl < FrontWidoczny)
        {
            fazaFrontu = 2;
            if (!Pogoda.Poprawa && Pogoda.FrontOdl > FrontNad)
                return $"Pogoda: {(NowaPogoda == RodzajPogody.Zachmurzenie ? "" : "ciemne ")}chmury na horyzoncie, namiar {Pogoda.FrontSkad:000}°, około {Pogoda.FrontOdl / 1852:F0} Mm. Idą w naszą stronę.";
        }
        if (fazaFrontu < 3 && Pogoda.FrontOdl < FrontNad) { fazaFrontu = 3; return OpisZmianyPogody(Pogoda.Poprawa ? RodzajPogody.Pogodnie : NowaPogoda); }
        if (fazaFrontu == 3 && !Pogoda.WTrakcieZmiany)
        {
            fazaFrontu = 0;
            // burza przechodzi: po 8–14 min (zgadnięte) od nawietrznej zaczyna się przejaśniać
            if (Pogoda.Cel == RodzajPogody.Burza) { PogodaZmieniona = false; CzasZmianyPogody = Czas + 480 + new Random(Ziarno + 78).NextDouble() * 360; }
        }
        return null;
    }

    /// <summary>Front: pasat psuje się częściej, niż poprawia (styczeń, Marshalle).</summary>
    public static RodzajPogody WybierzNowaPogode(Random r, RodzajPogody teraz) => teraz switch
    {
        RodzajPogody.Pogodnie => r.NextDouble() switch { < 0.3 => RodzajPogody.Zachmurzenie, < 0.65 => RodzajPogody.Szkwaly, _ => RodzajPogody.Burza },
        RodzajPogody.Zachmurzenie => r.NextDouble() < 0.65 ? RodzajPogody.Szkwaly : RodzajPogody.Burza,
        RodzajPogody.Szkwaly => r.NextDouble() < 0.5 ? RodzajPogody.Burza : RodzajPogody.Zachmurzenie,
        _ => RodzajPogody.Zachmurzenie,   // burza przechodzi
    };

    public static string OpisZmianyPogody(RodzajPogody n) => n switch
    {
        RodzajPogody.Zachmurzenie => "Pogoda: napływa zachmurzenie, widzialność spada (przelotny deszcz).",
        RodzajPogody.Szkwaly => "Pogoda: wchodzimy w linię szkwałów, w deszczu słaba widzialność.",
        RodzajPogody.Burza => "Pogoda: wchodzimy w burzę, silne prądy, turbulencja i wyładowania. Zwolnić i omijać chmury!",
        _ => "Pogoda: przejaśnia się, wiatr słabnie.",
    };

    string Kontakt(string jak, Systemy y)
    {
        Etap = EtapMisji.Kontakt; CzasKontaktu = Czas; potwierdzeniaPrzyKontakcie = y.MeldunkiKontaktu;
        return $"Misja: KONTAKT ({jak}). Radiooperator: depesza CONTACT do bazy na 4235 kHz (kanał 2; lista PgUp/PgDn, Enter), czekać na R. Okręt ma działa przeciwlotnicze: do rozkazu trzymać się dalej niż 4 Mm od niego.";
    }

    public string Podsumowanie()
    {
        static string Mm(double s) => s < 0 ? "—" : $"{(int)(s / 60)} min {(int)(s % 60):00} s";
        if (Awaryjne) return $"Wodowanie awaryjne po {Mm(CzasAwaryjnego)} lotu: {Wynik}" + (Wynik == "URATOWANI" ? $" po {Mm(Czas - CzasAwaryjnego)} na wodzie." : ".") + " Omówienie: klawisz O.";
        return (CzasMeldunku >= 0 ? "Misja wykonana." : "Koniec lotu, zadanie wykonane częściowo.") + $" Czas {Mm(CzasWodowania)}, "
             + (CzasKontaktu < 0 ? "okrętu nie znaleziono," : $"kontakt po {Mm(CzasKontaktu)} ({(WykrytyRadarem ? "radar" : "wzrok")}), "
                + (CzasMeldunku < 0 ? "niezameldowany," : $"meldunek po {Mm(CzasMeldunku)},")) + $" paliwo zużyte {PaliwoStart - PaliwoKoniec:F0} gal."
             + (Atak >= StanAtaku.Zatopiony ? $" Atak: {OpisAtaku((int)Atak)}." : "")
             + (CzasKotwicy >= 0 ? $" Zakotwiczono przy tenderze po {Mm(CzasKotwicy)}." : "")
             + (NamiaryOkretu > 0 ? $" Namiary radiowe okrętu: {NamiaryOkretu} (najlepszy ±{NajlepszyNamiarBlad:F0}°)." : "")
             + " Omówienie: klawisz O.";
    }

    public static string OpisEtapu(int e) => (EtapMisji)e switch
    {
        EtapMisji.Odprawa => "odprawa (na wodzie przy bazie)",
        EtapMisji.Patrol => "patrol: szukać okrętu w sektorze",
        EtapMisji.Kontakt => "kontakt! zameldować bazie (4235 kHz)",
        EtapMisji.Zameldowano => "meldunek przyjęty",
        EtapMisji.Powrot => "podejście: wodować przy bazie i zakotwiczyć przy tenderze",
        EtapMisji.Koniec => "koniec lotu, omówienie: O",
        _ => "",
    };
}
