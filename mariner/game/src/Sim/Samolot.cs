// Model lotu i pływania PBM-3D: bryła sztywna 6 stopni swobody, aerodynamika pasowa (12 pasów na skrzydło),
// usterzenie w strumieniu śmigieł, hydrostatyka i hydrodynamika kadłuba z przekrojów modelu, pływaki,
// obciążenia skrzydeł z ugięciem, pogięciem i złamaniem (decyzje użytkownika z 2026-12-05).
// Liczby: AN 01-35ED-1 (PBM-5) tam, gdzie brak danych PBM-3D; szczegóły w docs/LOT_TESTOWY.md.
using System;
using System.Collections.Generic;

namespace Mariner.Sim;

public class Sterowanie
{
    // Wolanty i pedały: siła na sterze w „pilotach” (1 = jeden pilot z całej siły, dwóch razem do ±2);
    // jakie wychylenie z tego wyjdzie, zależy od prędkości (Samolot.Wychylenie).
    public double Pochylenie;      // −1..1, + = drążek do siebie (nos w górę)
    public double Przechylenie;    // −1..1, + = w prawo
    public double Kierunek;        // −1..1, + = prawy pedał
    public double[] Przepustnica = { 0.08, 0.08 };
    public double[] Obroty = { 1.0, 1.0 };     // dźwignie regulatorów
    public double Klapy;           // nastawa 0..1 (1 = 40°)
    public double TrymWys;         // −1..1, + = nos w górę
    public double TrymKier;        // −1..1
    public double TrymLot = Samolot.TrymLotPrzelot;   // −1..1, + = w prawo
    public bool[] Choragiewka = { false, false };
    public bool[] Zaplon = { true, true };

    public void Kopiuj(Sterowanie z)
    {
        Pochylenie = z.Pochylenie; Przechylenie = z.Przechylenie; Kierunek = z.Kierunek;
        Klapy = z.Klapy; TrymWys = z.TrymWys; TrymKier = z.TrymKier; TrymLot = z.TrymLot;
        for (int i = 0; i < 2; i++)
        {
            Przepustnica[i] = z.Przepustnica[i]; Obroty[i] = z.Obroty[i];
            Choragiewka[i] = z.Choragiewka[i]; Zaplon[i] = z.Zaplon[i];
        }
    }
}

public class Pas
{
    public int Strona;          // −1 lewe, +1 prawe
    public int Nr;
    public W3 Poz;              // względem środka masy (układ ciała)
    public W3 Normalna, Rozpietosc;
    public double S, Cieciwa;
    public double Zwichrzenie;  // rad (wash-out)
    public bool Klapa, Lotka;
    public bool Aktywny = true;
    public int Silnik = -1;     // indeks silnika, w którego strumieniu leży pas
    public double Dziury;       // 0..1 poszarpanie od trafień (Samolot.Postrzel): mniej siły nośnej, więcej oporu, słabsze skrzydło
    public double Alfa, Cl;     // ostatnie wartości (do HUD i testów)
    public W3 Sila;
}

public partial class Samolot
{
    // ---------------- dane ----------------
    public const double MasaPustaLb = 33175;
    public const double WrefLb = 50000;               // masa odniesienia ugięcia skrzydła
    public const double VklapKt = 108;
    /// <summary>Prędkość dopuszczalna [kt IAS] zależnie od masy (AN 01-35ED-1 § 17): 210 do 52 000 lb, 205 przy 54 000, 195 przy 56 000;
    /// powyżej 56 000 lb ta sama pochyłość (przyjęte).</summary>
    public static double VneKt(double masaLb) =>
        masaLb <= 52000 ? 210 : masaLb <= 54000 ? 210 - (masaLb - 52000) / 400 : Math.Max(180, 205 - (masaLb - 54000) / 200);
    public double Vne => VneKt(Masa / Jedn.Lb);
    /// <summary>Położenie trymera lotek na starcie: równoważy w przelocie (ok. 135 kt) moment reakcji śmigieł, który przechyla w lewo (dobrane próbą).</summary>
    public const double TrymLotPrzelot = 0.103;
    public const double ZakresTrymLotek = 0.15;       // ułamek pełnych lotek przy trymerze do oporu (zgadnięte)
    // Siły na sterach (bez wspomagania) rosną z kwadratem prędkości: do tej prędkości jeden pilot wychyla ster do oporu,
    // wyżej tylko część (Vs/V)². Wartości zgadnięte; instrukcja mówi tylko, że siły bywają za duże dla jednego pilota.
    public double VPelnySterWys = 115, VPelneLotki = 125, VPelnySterKier = 125;
    public double SkutecznoscLotek = 0.27;            // przyrost kąta natarcia na radian lotki; pb/2V ok. 0,07–0,08 przy pełnych lotkach
    public const double UgiecieNorm = 0.45, UgiecieLimit = 1.2, UgiecieZlom = 1.8;   // m na końcówce, decyzje 2026-12-05
    public const double ProgPogiecia = 1.0;           // × limitu: od limitu do 1,5× trwałe pogięcie
    public const double Ia = 5.0;                     // nachylenie krzywej siły nośnej skrzydła 3D [1/rad]
    public double KatZaklinowania = 3.5 * Jedn.Deg;
    public double KatWglebieniaDeg = 3.0;             // opadanie wody za redanem przy ślizgu (kalibracja rozbiegu)
    public double WspSlizgu = 0.55;                   // siła nośna ślizgu dna na jednostkę powierzchni (Savitsky: CL ≈ 1,0·τ przy λ≈1)
    // tłumienie pochylania kadłuba na wodzie [m·s] × siła hydrodynamiczna: rozkład nośności po zwilżonej długości
    // i masa wody towarzyszącej (nie liczone stacjami). Bez niego kadłub galopował przy każdym trymie, a instrukcja
    // (rys. 37) opisuje galopowanie tylko przy nosie za nisko lub za wysoko. Kalibracja: pasmo spokojne ok. 4–5°.
    public double TlumieniePochWoda = 12.0;
    public double Zwichrzenie = -2.0 * Jedn.Deg;
    public double Alfa0 = -1.5 * Jedn.Deg;
    public double ClMax = 1.55;
    /// <summary>Największa ujemna siła nośna skrzydła względem ClMax: profil wypukły na odwróconym opływie daje ok. 2/3
    /// (profile NACA 230xx: ok. −1,0 wobec +1,5). Klapy jej nie zwiększają. Usterzenie ma profil symetryczny (1,0).</summary>
    public const double ClMinSkrzydla = 0.67;
    public double Cd0Profil = 0.0085;
    public const double PoleOporuCale = 3.0;
    public double PoleOporuKadluba = PoleOporuCale;            // m² (kadłub, pływaki, gondole, zastrzały, wieżyczki)
    public double PoleOporuDodatkowe;                          // m²: otwarte osłony silników i klapy chłodnic oleju (Systemy)
    public double EpsMocy = 0.48, EpsMocyMax = 0.07;  // zejście strumienia śmigieł na usterzeniu [rad]
    public double KatUsterzenia = -1.0 * Jedn.Deg;    // zaklinowanie statecznika poziomego
    public double MaxSterWys = 25 * Jedn.Deg, MaxLotki = 20 * Jedn.Deg, MaxSterKier = 25 * Jedn.Deg;
    // linki sterów (Systemy.Instalacje): 1 = cała, 0,6 = poszarpana (luz), 0 = przerwana; trymery mają osobne linki
    public double SprawnoscSterWys = 1, SprawnoscLotek = 1, SprawnoscSterKier = 1;

    public readonly Geometria Geo;
    public readonly Silnik[] Silniki = { new(), new() };
    public readonly List<Pas> Pasy = new();
    public readonly List<Pas> Usterzenie = new();
    public readonly W3[] PozSmigiel = new W3[2];
    public readonly Sterowanie Ster = new();
    public readonly Wiatr Wiatr = new();

    // środek masy w układzie modelu (X prawo, Y od stępki w górę, Z od nosa do tyłu)
    public W3 SrodekMasyModelu;
    public double Sc, Mac, SpanS, SkalaPola = 1;
    public const double PoleSkrzydlaPbm = 130.8;   // pole skrzydła, średnia cięciwa aerodynamiczna, rozpiętość
    public double MasaPaliwaKg;

    // ---------------- stan ----------------
    public W3 Poz;        // świat (środek masy), m
    public Kw Q = Kw.I;
    public W3 V;          // świat, m/s
    public W3 Om;         // ciało, rad/s
    public double Masa;
    public int Inicjacje;      // licznik Inicjuj(): Systemy wie, że masa ustawiona od nowa (balast wody, paliwo)
    public W3 Inercja;    // główne momenty bezwładności (X pochylenie, Y odchylenie, Z przechylenie)
    public W3 PrzesuniecieMasy; // przesunięcie środka masy po utracie części (ciało)
    public double Czas;

    public double KlapyKat;        // 0..1 rzeczywiste położenie
    public double SterWys, Lotki, SterKier; // rad (położenia powierzchni)

    // obciążenia i uszkodzenia
    public readonly double[] Ugiecie = new double[2];       // m, końcówka (0 = lewe, 1 = prawe)
    public readonly double[] UgiecieV = new double[2];
    public readonly double[] Pogiecie = new double[2];      // trwałe, m
    public readonly bool[] Urwane = new bool[2];
    public readonly double[] SilaNosnaStrony = new double[2];
    public double XZlomu = 9.6;                              // m od osi (między pasami 5 i 6)
    public event Action<int>? SkrzydloUrwane;
    // Części odpadające w całości (user 2026-12-26: „całe skrzydło, nie tylko pół, dodaj też stateczniki i poziome skrzydła ogona”).
    // Skrzydło bez silnika i gondoli nie istnieje: przy kadłubie pęka tuż za poszyciem burty, silnik odlatuje razem z nim.
    public const double XZlomuNasady = 1.45;                 // m od osi
    public readonly bool[] UrwaneCale = new bool[2];         // całe skrzydło; Urwane jest wtedy też ustawione
    public readonly bool[] StatecznikUrwany = new bool[2];   // pionowy ze sterem kierunku
    public readonly bool[] PoziomUrwany = new bool[2];       // połowa usterzenia poziomego ze sterem wysokości; zabiera swój statecznik pionowy
    /// <summary>Odpadła część: strona (0 L, 1 P) i rodzaj (Czesc…). Zewnętrzne pół skrzydła i pływak mają własne zdarzenia.</summary>
    public event Action<int, int>? CzescOderwana;
    /// <summary>Czego brakowało tuż przed ostatnim urwaniem: Braki, 256/512 połówka skrzydła L/P, 1024/2048 pływak L/P (odlatujący kawałek ma być bez tych części).</summary>
    public int BrakiPrzed { get; private set; }
    void ZapiszPrzed() => BrakiPrzed = Braki | (Urwane[0] ? 256 : 0) | (Urwane[1] ? 512 : 0) | (PlywakUrwany[0] ? 1024 : 0) | (PlywakUrwany[1] ? 2048 : 0);
    public const int CzescSkrzydlo = 2, CzescStatecznik = 3, CzescPoziom = 4, CzescSilnik = 5, CzescGondola = 6;
    public readonly bool[] SilnikUrwany = new bool[2];       // silnik z osłonami i śmigłem, pęka na przegrodzie ogniowej (z 7,05)
    public readonly bool[] GondolaUrwana = new bool[2];      // cała gondola razem z silnikiem (SilnikUrwany jest wtedy też ustawione)
    // największe siły na usterzeniu, które całe wytrzymuje [N] (zgadnięte: ok. 1,5× najwyższych z prób przy 210 kt, test zlom_lot_ogon; do 240 kt całe usterzenie zostaje na miejscu)
    public const double LimitPoziom = 60e3, LimitPion = 62e3;
    public double MaxSilaPoziom, MaxSilaPion;                // N, do testów
    /// <summary>Maska braków (shader i sieć): 1/2 statecznik pionowy L/P, 4/8 usterzenie poziome, 16/32 silnik, 64/128 gondola.</summary>
    public int Braki => OgonMaska | (SilnikUrwany[0] ? 16 : 0) | (SilnikUrwany[1] ? 32 : 0) | (GondolaUrwana[0] ? 64 : 0) | (GondolaUrwana[1] ? 128 : 0);
    public int OgonMaska => (StatecznikUrwany[0] ? 1 : 0) | (StatecznikUrwany[1] ? 2 : 0) | (PoziomUrwany[0] ? 4 : 0) | (PoziomUrwany[1] ? 8 : 0);
    /// <summary>Gdzie kończy się to, co zostało ze skrzydła, m od osi.</summary>
    double XKonca(int i) => UrwaneCale[i] ? XZlomuNasady : Urwane[i] ? XZlomu : SpanS / 2;
    /// <summary>Czy punkt modelu leży w części, której już nie ma. skrzydlo: 0 całe, 1 bez połówki, 2 bez całego.</summary>
    public static bool Brak(W3 p, int skrzydloL, int skrzydloP, int braki)
    {
        double x = Math.Abs(p.X); bool lewa = p.X < 0; int sk = lewa ? skrzydloL : skrzydloP;
        if (p.Z < 13.7)
        {
            if (sk == 2 && x > XZlomuNasady + 0.3 && (p.Z < 12.5 || x > 2.6) || sk == 1 && x > 9.9) return true;
            if (Math.Abs(x - 3.594) > 0.85 || p.Y < 3 || p.Y > 5.4) return false;
            // gondola pod skrzydłem i przed nim; samo skrzydło (nad linią cięciwy, za noskiem) zostaje
            return p.Z < 7.05 && (braki & (lewa ? 16 : 32)) != 0 || (p.Z < 7.2 || p.Y < 4.1) && (braki & (lewa ? 64 : 128)) != 0;
        }
        if (p.Z < 20.2 || p.Y < 3.9) return false;
        bool pion = (x - 3.955) * 0.977 + (p.Y - 6.111) * 0.2132 > -0.2;
        return (braki & (lewa ? 4 : 8)) != 0 && x > 1.0 || pion && (braki & (lewa ? 1 : 2)) != 0;
    }
    public bool Brak(W3 p) => Brak(p, UrwaneCale[0] ? 2 : Urwane[0] ? 1 : 0, UrwaneCale[1] ? 2 : Urwane[1] ? 1 : 0, Braki);
    // Skrzydło po urwaniu ma mniejszą rozpiętość: ta sama siła nośna kosztuje dużo więcej oporu indukowanego,
    // a siła nośna słabiej rośnie z kątem natarcia. Liczone w PrzeliczSkrzydlo; całe skrzydło ma wartości wyjściowe.
    public const double WydluzenieCale = 9.9;                // rozpiętość² / pole
    public const double PoleOporuZlomu = 0.6;                // m² na każdy poszarpany koniec: otwarty przekrój ok. 0,5 × 3,5 m, zwisające poszycie (zgadnięte)
    // sprawność rozpiętości (Oswald): ucięty kikut z gondolą blisko końca ma gorszy rozkład siły nośnej niż całe skrzydło.
    // 0,65 dobrane tak, żeby przy 50 000 lb bez obu połówek pełna moc ledwo wystarczała (decyzja użytkownika 2026-12-26), nie z pomiaru.
    public const double SprawnoscCale = 0.8, SprawnoscKikut = 0.65;
    double sprawnosc = SprawnoscCale;
    public double Wydluzenie { get; private set; } = WydluzenieCale;
    public double RozpietoscCzynna { get; private set; }     // m, od końca do końca tego, co zostało
    double spadekIa = 1;                                     // nachylenie krzywej siły nośnej względem całego skrzydła
    /// <summary>Ile razy większy kąt natarcia daje tę samą siłę nośną na m² co przy całym skrzydle; tyle samo rośnie kąt przeciągnięcia.</summary>
    public double WzrostAlfy => 1 / spadekIa;
    // linia ugięcia wzdłuż rozpiętości: 13 węzłów (krawędzie 12 pasów) na stronę, m; węzeł 0 = nasada, 12 = końcówka.
    // Kształt liczony z momentu gnącego od siły nośnej pasów minus odciążenie masą (skrzydło, silnik, pływak),
    // przy sztywności ∝ cięciwa³; wielkość = ugięcie końcówki z oscylatora. To samo idzie do kości szkieletu w grze.
    public const int Wezly = 13;
    public readonly double[] XWezla = new double[Wezly];          // m od osi
    public readonly double[][] Profil = { new double[Wezly], new double[Wezly] };
    readonly double[][] ksztalt = { new double[Wezly], new double[Wezly] };
    readonly double[] cWezla = new double[Wezly];
    readonly double[] xPasa = new double[12], mPasa = new double[12];
    double xSilnika = 3.6;
    // pływaki: zastrzały pękają, gdy woda uderzy w pływak zbyt mocno (wodowanie na skrzydle, przechył przy dużej prędkości)
    public readonly bool[] PlywakUrwany = new bool[2];
    public readonly double[] SilaPlywaka = new double[2];   // N, bieżąca siła wody na pływak (wypór + hydrodynamika)
    public double MaxSilaPlywaka;                            // N, do testów
    public const double PlywakLimitN = 100_000;              // ok. 3× najwyższej siły z normalnej eksploatacji (szacunek, brak danych PBM)
    public event Action<int>? PlywakOderwany;
    public string Komunikat = "";
    public double KomunikatCzas;

    // wielkości do HUD i testów
    public double Nz, IasKt, TasKt, Alfa, Beta, Wysokosc, WysNadWoda, Vy;
    public double Zanurzenie, ZanurzenieKadluba, SilaWyporu, SilaHydro, KatTrymu;
    public double OporGarbu, OporTarcia, OporNormalny, SilaRufy;   // rozkład oporu wody (N, dodatni = hamuje) i siła wody za redanem — do testów
    public bool NaWodzie;
    /// <summary>Prędkość pozioma po wodzie, kt (IAS na kotwicy pokazuje sam wiatr).</summary>
    public double PoWodzieKt => Math.Sqrt(V.X * V.X + V.Z * V.Z) / Jedn.Kt;
    public double PrzeswitDna = 99;         // m, najmniejszy odstęp stępki od wody (ujemny = zanurzona)
    // ---- kotwica (dziób, lina 48 m, głębokość 12 m; trzyma do 18 kN, potem ciągnie się po dnie) ----
    public bool KotwicaOp;                  // opuszczona (w wodzie)
    public double KotwicaX, KotwicaZ;       // świat [m], na dnie
    public double KotwicaNapiecie;          // N w linie
    public const double KotwicaLina = 48, KotwicaGlebokosc = 12, KotwicaTrzyma = 18000, KotwicaSztywnosc = 4000, KotwicaTlumienie = 6000;   // lina z łańcuchem zwisa, więc naciąga się miękko (do 2026-12-24: 15 000 i 25 000)
    /// <summary>Kotwica rzucona przed lotem: obsługa dziobu wybiera ją sama, gdy pilot da gaz (Systemy meldują KotwicaWybrana).</summary>
    public const double KotwicaCiagWybrania = 5000;   // N ciągu jednego silnika (gaz ponad wolne obroty)
    public bool KotwicaPostojowa, KotwicaWybrana;
    public double MaxUderzenieG;
    /// <summary>Obciążenie dna kadłuba od wody w g (bez pływaków, bez wyporu), uśrednione ok. 0,05 s jak odpowiedź konstrukcji:
    /// pojedynczy ostry szczyt z jednej klatki (grzbiet fali) nie łamie wręgów. Z tego liczy się pękanie dna (Systemy).</summary>
    public double GDnaKadluba;
    public const double StalaDnaS = 0.05;
    public double WyporKadluba = 1;   // 1 = szczelny; rozbity kadłub (Systemy.KadlubRozbity) traci wypór, gdy zalewa go woda
    public double PrzeciazenieMax;
    // ---- dno i ląd atoli (Atole.cs): rafa ok. 0,4 m pod wodą, wysepki 2,5 m n.p.m. ----
    public bool NaMieliznie;                 // kadłub, pływak albo końcówka opiera się o rafę lub ląd
    public RodzajTerenu TerenKontaktu;       // Rafa / Lad przy kontakcie
    public double SilaDna;                   // N, nacisk dna/lądu (bez tarcia)
    public double PredkoscKontaktuDna;       // m/s, prędkość pozioma przy pierwszym oparciu (do szkód, Systemy)
    /// <summary>Siła właściwa w środku masy (wszystkie siły bez ciężaru / masa), układ ciała, m/s² — to „czuje” załoga
    /// (lot poziomy: (0, +9,81, 0)). Razem z Om i Eps daje odczuwaną grawitację w każdym punkcie kadłuba (Sim/PostawaZalogi.cs).</summary>
    public W3 SilaWlasciwa;
    public W3 Eps;        // przyspieszenie kątowe, ciało, rad/s²
    public double ClSkrzydla;
    public W3 DbgSkrzydlo, DbgUsterzenie;

    // stacje kadłuba do hydrodynamiki (przygotowane z geometrii)
    struct Stacja { public double Z, Kil, Gora, Nachylenie; public double[] Pol; public double[] Pole; public double Dz; public bool Plywak; public double XPlywaka; }
    readonly List<Stacja> stacje = new();
    double zRedanu = -1;   // położenie redanu (z modelu: skok stępki), za nim wgłębienie wody przy ślizgu
    double krokPoziomu = 0.2;
    readonly W3[] punktyKontaktu;

    public Samolot(Geometria geo, double masaLb = 50000)
    {
        Geo = geo;
        Inicjuj(masaLb);
        punktyKontaktu = new W3[4];
        PrzygotujAero();
        PrzeliczSkrzydlo();
        PrzygotujHydro();
        var c = SrodekMasyModelu;
        punktyKontaktu[0] = new W3(-geo.Skrzydlo.Rozpietosc / 2, geo.Skrzydlo.Pasy[^1].C4[1], geo.Skrzydlo.Pasy[^1].C4[2]) - c;
        punktyKontaktu[1] = new W3(geo.Skrzydlo.Rozpietosc / 2, geo.Skrzydlo.Pasy[^1].C4[1], geo.Skrzydlo.Pasy[^1].C4[2]) - c;
        punktyKontaktu[2] = new W3(0, geo.UsterzeniePoziome.Srodek[1], geo.UsterzeniePoziome.Srodek[2] + 1.2) - c;
        punktyKontaktu[3] = new W3(0, 2.5, 0.2) - c;
    }

    public double MasaStartLb = 50000;

    public void Inicjuj(double masaLb)
    {
        MasaStartLb = masaLb;
        Masa = masaLb * Jedn.Lb;
        Inicjacje++;
        MasaPaliwaKg = Math.Clamp((masaLb - MasaPustaLb - 4500) * Jedn.Lb, 0, Systemy.PelneZbiornikiKg);   // co się nie mieści w zbiornikach, jest ładunkiem
        double k = Masa / (50000 * Jedn.Lb);
        // Przechylanie nie zależy od załadunku: robią je skrzydła, silniki i pływaki, a paliwo i ładunek leżą przy osi kadłuba.
        // Suma mas z Urwij() i LiniaUgiecia: ok. 6,0e5 kg·m². (Skalowane masą dawało przy 44 klb ujemną wartość po stracie obu skrzydeł.)
        Inercja = new W3(6.2e5 * k, 1.15e6 + 6.2e5 * (k - 1), 6.0e5);
    }

    void PrzygotujAero()
    {
        // średnia cięciwa aerodynamiczna i jej krawędź natarcia -> środek masy na 28% MAC (instrukcja: nie przed 28%)
        double s = 0, sc2 = 0, sLe = 0;
        foreach (var p in Geo.Skrzydlo.Pasy)
        {
            double a = p.Szerokosc * p.Cieciwa;
            s += a; sc2 += a * p.Cieciwa; sLe += a * (p.C4[2] - 0.25 * p.Cieciwa);
        }
        // część skrzydła w kadłubie (do pola odniesienia)
        var nasada = Geo.Skrzydlo.Pasy.Find(p => p.Nr == 0)!;
        double sKad = 2 * Geo.Skrzydlo.XNasady * nasada.Cieciwa;
        // Pole odniesienia z danych PBM (1408 ft² = 130,8 m²); obrys modelu tymczasowego daje więcej,
        // więc siły pasów skaluje się do prawdziwego pola (rozkład wzdłuż rozpiętości zostaje z modelu).
        SkalaPola = PoleSkrzydlaPbm / (s + sKad);
        Sc = PoleSkrzydlaPbm;
        Mac = sc2 / s;
        double le = sLe / s;
        SpanS = Geo.Skrzydlo.Rozpietosc;
        SrodekMasyModelu = new W3(0, 3.0, le + 0.28 * Mac);
        var cm = SrodekMasyModelu;

        foreach (var g in Geo.Skrzydlo.Pasy)
        {
            int st = g.Strona == "L" ? -1 : 1;
            double gam = g.WzniosDeg * Jedn.Deg;
            var pas = new Pas
            {
                Strona = st, Nr = g.Nr,
                Poz = Geometria.V(g.C4) - cm,
                Normalna = new W3(-st * Math.Sin(gam), Math.Cos(gam), 0),
                Rozpietosc = new W3(st * Math.Cos(gam), Math.Sin(gam), 0),
                S = (g.Szerokosc * g.Cieciwa + (g.Nr == 0 ? sKad / 2 : 0)) * SkalaPola,
                Cieciwa = g.Cieciwa,
                Zwichrzenie = Zwichrzenie * g.Nr / 11.0,
                Klapa = g.Nr <= 6,
                Lotka = g.Nr >= 7,
            };
            Pasy.Add(pas);
        }
        // węzły linii ugięcia i rozkład masy skrzydła (szacunek: 2000 kg konstrukcji na stronę ∝ cięciwie)
        {
            var pr = Geo.Skrzydlo.Pasy.FindAll(p => p.Strona == "R");
            pr.Sort((a, b) => a.Nr.CompareTo(b.Nr));
            double szer = pr[0].Szerokosc, sumC = 0;
            foreach (var p in pr) sumC += p.Cieciwa;
            for (int j = 0; j < Wezly; j++)
            {
                XWezla[j] = Geo.Skrzydlo.XNasady + szer * j;
                cWezla[j] = pr[Math.Min(j, pr.Count - 1)].Cieciwa * (j < pr.Count ? 1 : 0.9);
            }
            for (int k = 0; k < pr.Count && k < 12; k++) { xPasa[k] = Math.Abs(pr[k].X); mPasa[k] = 2000 * pr[k].Cieciwa / sumC; }
            for (int i = 0; i < 2; i++)
                for (int j = 0; j < Wezly; j++)
                {
                    double t = (XWezla[j] - XWezla[0]) / (XWezla[^1] - XWezla[0]);
                    ksztalt[i][j] = (6 * t * t - 4 * t * t * t + t * t * t * t) / 3;   // start: belka pod obciążeniem ciągłym
                }
        }
        for (int i = 0; i < 2; i++)
        {
            var sm = Geo.Smigla[i == 0 ? "L" : "R"];
            PozSmigiel[i] = Geometria.V(sm.Srodek) - cm;
            Silniki[i].Srednica = sm.Srednica;
            xSilnika = Math.Abs(sm.Srodek[0]);
        }
        foreach (var p in Pasy)
            for (int i = 0; i < 2; i++)
                if (Math.Abs(p.Poz.X - PozSmigiel[i].X) < Silniki[i].R * 0.9) p.Silnik = i;

        // usterzenie poziome: 2 pasy na stronę
        var up = Geo.UsterzeniePoziome;
        double polRozp = up.Rozpietosc / 2, xw = 0.65, cH = up.Cieciwa * 0.88;
        for (int st = -1; st <= 1; st += 2)
            for (int j = 0; j < 2; j++)
            {
                double x0 = xw + (polRozp - xw) * j / 2, x1 = xw + (polRozp - xw) * (j + 1) / 2;
                var poz = new W3(st * (x0 + x1) / 2, up.Srodek[1], up.Srodek[2] - up.Cieciwa * 0.25) - cm;
                var pas = new Pas { Strona = st, Nr = 100 + j, Poz = poz, Normalna = W3.Gora, Rozpietosc = new W3(st, 0, 0), S = (x1 - x0) * cH, Cieciwa = cH };
                for (int i = 0; i < 2; i++) if (Math.Abs(poz.X - PozSmigiel[i].X) < Silniki[i].R) pas.Silnik = i;
                Usterzenie.Add(pas);
            }
        // dwa stateczniki pionowe na końcach statecznika poziomego (w strumieniu śmigieł)
        var uv = Geo.UsterzeniePionowe;
        for (int st = -1; st <= 1; st += 2)
        {
            var poz = new W3(st * uv.XStatecznikow, uv.Srodek[1], uv.Srodek[2] - uv.Cieciwa * 0.25) - cm;
            var pas = new Pas { Strona = st, Nr = 200, Poz = poz, Normalna = W3.Prawo, Rozpietosc = W3.Gora, S = uv.Wysokosc * uv.Cieciwa * 0.82, Cieciwa = uv.Cieciwa };
            for (int i = 0; i < 2; i++) if (Math.Abs(poz.X - PozSmigiel[i].X) < Silniki[i].R) pas.Silnik = i;
            Usterzenie.Add(pas);
        }
    }

    void PrzygotujHydro()
    {
        var k = Geo.Kadlub;
        krokPoziomu = k.Poziomy.Length > 1 ? k.Poziomy[1] - k.Poziomy[0] : 0.2;
        foreach (var s in k.Stacje)
        {
            var st = new Stacja { Z = s.Z, Kil = s.Kil, Gora = s.Gora, Pol = s.Polszerokosc, Dz = k.KrokZ };
            st.Pole = PoleNarastajaco(st.Pol);
            stacje.Add(st);
        }
        // redan: pierwszy skok stępki w górę (> 0,2 m) w tylnej połowie kadłuba
        for (int i = 1; i < stacje.Count && zRedanu < 0; i++)
            if (stacje[i].Z > 6 && stacje[i].Kil - stacje[i - 1].Kil > 0.2) zRedanu = 0.5 * (stacje[i].Z + stacje[i - 1].Z);
        // nachylenie linii stępki dk/dz (dziób: stępka wznosi się ku przodowi, rufa za redanem: ku tyłowi)
        for (int i = 0; i < stacje.Count; i++)
        {
            var a = stacje[Math.Max(0, i - 1)]; var b = stacje[Math.Min(stacje.Count - 1, i + 1)];
            var st = stacje[i];
            st.Nachylenie = Math.Clamp((b.Kil - a.Kil) / Math.Max(0.1, b.Z - a.Z), -1.5, 1.5);
            // na redanie skok stępki nie jest powierzchnią ślizgu
            if (Math.Abs(st.Nachylenie) > 0.5 && st.Z > 9) st.Nachylenie = 0.12;
            stacje[i] = st;
        }
        foreach (var kv in Geo.Plywaki)
        {
            var o = kv.Value;
            double pol = (o.Max[0] - o.Min[0]) / 2, x = (o.Max[0] + o.Min[0]) / 2, h = o.Max[1] - o.Min[1];
            int n = 4; double dz = (o.Max[2] - o.Min[2]) / n;
            for (int i = 0; i < n; i++)
            {
                // pływak: przekrój V u dołu, dalej prostokąt; dziób i rufa węższe
                double zw = (i == 0 || i == n - 1) ? 0.7 : 1.0;
                int lv = (int)Math.Ceiling(h / krokPoziomu) + 1;
                var w = new double[lv];
                for (int j = 0; j < lv; j++) w[j] = pol * zw * Math.Min(1, (j * krokPoziomu + 0.05) / 0.25);
                var st = new Stacja { Z = o.Min[2] + dz * (i + 0.5), Kil = o.Min[1], Gora = o.Max[1], Pol = w, Dz = dz, Plywak = true, XPlywaka = x };
                st.Pole = PoleNarastajaco(w);
                stacje.Add(st);
            }
        }
    }

    double[] PoleNarastajaco(double[] pol)
    {
        var a = new double[pol.Length];
        for (int i = 1; i < pol.Length; i++) a[i] = a[i - 1] + (pol[i - 1] + pol[i]) * krokPoziomu; // 2 × średnia półszerokość × krok
        return a;
    }

    static double Interp(double[] t, double h, double krok, out double szer)
    {
        double f = h / krok; int i = (int)f;
        if (i >= t.Length - 1) { szer = 0; return t[^1]; }
        double u = f - i;
        szer = 0;
        return t[i] + (t[i + 1] - t[i]) * u;
    }

    // ---------------- ustawienia startowe ----------------
    public void UstawNaWodzie(W3 poz, double kurs)
    {
        Poz = poz; Poz.Y = 1.9; V = W3.Zero; Om = W3.Zero; KotwicaOp = false;
        Q = Kw.ZKatow(kurs, 3 * Jedn.Deg, 0);
        foreach (var s in Silniki) { s.UstawObroty(700); s.Beta = Silnik.BetaMin; s.Pracuje = true; }
        Ster.Przepustnica[0] = Ster.Przepustnica[1] = 0.05;
        Ster.Klapy = 0; KlapyKat = 0; Ster.TrymWys = 0; Ster.TrymLot = TrymLotPrzelot;
        Napraw();
    }

    public void UstawWPowietrzu(W3 poz, double kurs, double iasKt)
    {
        KotwicaOp = false;
        Poz = poz;
        Atmosfera.Stan(poz.Y, out double rho, out _, out _);
        double tas = iasKt * Jedn.Kt / Math.Sqrt(rho / Atmosfera.Rho0);
        // pochylenie dające 1 g przy zadanej prędkości (bez skoku obciążenia na starcie)
        double q = 0.5 * Atmosfera.Rho0 * Math.Pow(iasKt * Jedn.Kt, 2);
        double cl = Masa * Jedn.G / (q * Sc);
        double alfa = Math.Clamp(cl / Ia - Alfa0 - KatZaklinowania, -0.1, 0.25);
        Q = Kw.ZKatow(kurs, alfa, 0);
        V = Kw.ZKatow(kurs, 0, 0).Obroc(W3.Przod) * tas;
        Ster.TrymLot = TrymLotPrzelot;
        Ster.TrymWys = Math.Clamp(0.22 * (140 - iasKt) / 40 + 0.22, -1, 1);
        // bez dryfu względem wiatru
        V = V + Wiatr.Wektor(poz.Y, Czas, poz);
        Om = W3.Zero;
        foreach (var s in Silniki) { s.UstawObroty(2300); s.Beta = 35; s.Mp = 34; s.Pracuje = true; }
        Ster.Przepustnica[0] = Ster.Przepustnica[1] = 0.62;
        Ster.Obroty[0] = Ster.Obroty[1] = (2300 - Silnik.ObrotyMin) / (Silnik.ObrotyMax - Silnik.ObrotyMin);
        Ster.Klapy = 0; KlapyKat = 0;
        Napraw();
        Ugiecie[0] = Ugiecie[1] = UgiecieNorm * Masa / (WrefLb * Jedn.Lb);
    }

    public void Napraw()
    {
        for (int i = 0; i < 2; i++) { Ugiecie[i] = UgiecieV[i] = Pogiecie[i] = 0; Urwane[i] = UrwaneCale[i] = PlywakUrwany[i] = StatecznikUrwany[i] = PoziomUrwany[i] = SilnikUrwany[i] = GondolaUrwana[i] = false; }
        WyporKadluba = WyporSkrzydel = 1; Tonie = false;
        MaxSilaPlywaka = 0; PoleOporuKadluba = PoleOporuCale;
        foreach (var p in Pasy) { p.Aktywny = true; p.Dziury = 0; }
        foreach (var p in Usterzenie) { p.Aktywny = true; p.Dziury = 0; }
        MaxSilaPoziom = MaxSilaPion = 0;
        OslabienieOdNowa();
        PrzeliczSkrzydlo();
        PrzesuniecieMasy = W3.Zero;
        drLicz = 0; Array.Clear(drPol); Array.Clear(drPred);
        MaxUderzenieG = 0; PrzeciazenieMax = 0; GDnaKadluba = 0; NaMieliznie = false; SilaDna = 0; PredkoscKontaktuDna = 0;
        Inicjuj(MasaStartLb);
    }

    // ---------------- krok symulacji ----------------
    public const int Podkroki = 2;
    /// <summary>Granice stabilności rachunku (m/s, rad/s), daleko poza lotem (Vne 108 m/s). Wrak bez obu skrzydeł po uderzeniu
    /// w wodę rozpędzał obrót do nieskończoności i fizyka kończyła na NaN.</summary>
    const double VMaxRachunku = 250, OmMaxRachunku = 6;

    public void Krok(double dt)
    {
        double h = dt / Podkroki;
        for (int i = 0; i < Podkroki; i++) Podkrok(h);
        if (KomunikatCzas > 0) KomunikatCzas -= dt;
    }

    /// <summary>Wychylenie −1..1 ze siły pilotów (w „pilotach”) przy bieżącej prędkości; vPelne = do tej prędkości jeden wychyla do oporu.</summary>
    public double Wychylenie(double sila, double vPelne)
    {
        double v = Math.Max(IasKt, 1);
        return Math.Clamp(sila * Math.Min(1, vPelne * vPelne / (v * v)), -1, 1);
    }
    /// <summary>Położenie kolumny, wolantu i pedałów −1..1: to, co naprawdę wychylili piloci (z bezwładnością i szarpaniem niżej).</summary>
    public double WolantPoch => drPol[0];
    public double WolantPrze => drPol[1];
    public double PedalyKier => drPol[2];

    // Kolumna, wolant i pedały z linkami i powierzchniami sterowymi to masa na sprężynie z powietrza: ruszają z oporem, lekko
    // przelatują za cel, a porywy szarpią nimi (najbardziej lotkami) i piloci czują to w rękach. To obraz i dźwięk: sam ster idzie
    // za siłą pilotów bez tej zwłoki (z nią pilot rozbujywał samolot i twardo wodował), a z szarpnięcia dostaje tylko DrNaSter.
    // Wartości na oko (C): brak danych o siłach na sterach PBM. Kolejność: wysokość, lotki, kierunek.
    public double SzarpanieSterow = 1;                         // mnożnik porywów na sterach (0 = brak, do testów)
    const double DrCzest = 9, DrTlum = 0.55;                   // rad/s, ułamek tłumienia krytycznego
    static readonly double[] DrPoryw = { 0.035, 0.07, 0.03 };  // wychylenie na 1 m/s RMS turbulencji przy 120 kt
    static readonly double[] DrPorywMax = { 0.12, 0.25, 0.10 };
    const double DrNaSter = 0.1;                               // resztę przejmują ręce i linki; od 0,2 fale przy wodowaniu wychodziły inaczej
    readonly double[] drPol = new double[3], drPred = new double[3], drCel = new double[3];
    double drTurb; int drLicz;

    void KrokWolantow(double dt)
    {
        double q = Math.Clamp(IasKt * IasKt / (120.0 * 120.0), 0, 1.5), turb;
        if (drLicz++ % 12 == 0) drTurb = Wiatr.Natezenie(Poz.Y, Czas, Poz);   // co 0,05 s wystarczy
        turb = SzarpanieSterow * drTurb * q;
        for (int i = 0; i < 3; i++)
        {
            double sila = i == 0 ? Ster.Pochylenie : i == 1 ? Ster.Przechylenie : Ster.Kierunek;
            double cel = Wychylenie(sila, i == 0 ? VPelnySterWys : i == 1 ? VPelneLotki : VPelnySterKier);
            // szarpnięcia przychodzą seriami: szybki szum razy wolna obwiednia
            double f = i * 2.7, szum = (Math.Sin(4.3 * Czas + f) * 0.6 + Math.Sin(7.9 * Czas + 1.3 + f) * 0.5) * (0.55 + 0.45 * Math.Sin(0.83 * Czas + 2 * f) + 0.35 * Math.Sin(1.9 * Czas + f));
            szum *= Math.Min(DrPorywMax[i], DrPoryw[i] * turb);
            drCel[i] = Math.Clamp(cel + DrNaSter * szum, -1, 1);
            cel += szum;
            drPred[i] += (DrCzest * DrCzest * (cel - drPol[i]) - 2 * DrTlum * DrCzest * drPred[i]) * dt;
            drPol[i] += drPred[i] * dt;
            if (Math.Abs(drPol[i]) > 1) { drPol[i] = Math.Sign(drPol[i]); drPred[i] = 0; }   // opór
        }
    }

    // Odstępstwo od fizyki (dla gry): część podmuchu wspólna dla całego samolotu jest osłabiona, różnica między skrzydłami i ogonem zostaje cała.
    // Bez tego przy przechyłach, które widać, stojąca załoga przewracała się co 4 s (test postawa), a ciężki samolot dochodził do granicy przeciążeń.
    public double PorywWspolny = 0.5, PorywBok = 0.35;   // zgadnięte, dobrane testami burza i postawa
    double porywSrodek;

    /// <summary>Podmuch burzowy na pasie (układ ciała): w pionie z pola podmuchów w miejscu pasa, w bok na stateczniku pionowym.</summary>
    W3 PorywNaPasie(Pas pas, double amp)
    {
        var p = Poz + Q.Obroc(pas.Poz);
        double w = amp * (Wiatr.Poryw(p) - porywSrodek);
        if (pas.Nr < 200) return Q.OdwrocObroc(new W3(0, w, 0));
        return new W3(PorywBok * amp * Wiatr.Poryw(p + new W3(5000, 0, 9000)), 0, 0);   // boczny słabszy (zgadnięte): zarzuca ogonem
    }

    void Podkrok(double dt)
    {
        Czas += dt;
        KrokWolantow(dt);
        // powierzchnie sterowe z ograniczoną prędkością siłowników/linek
        // pilot ciągnie od położenia trymera (tam siła na wolancie jest zerowa), więc trymer zdejmuje z niego obciążenie
        SterWys = Jedn.Ku(SterWys, (drCel[0] * SprawnoscSterWys + Ster.TrymWys * 0.35) * MaxSterWys, 1.2 * dt);
        Lotki = Jedn.Ku(Lotki, (drCel[1] * SprawnoscLotek + Ster.TrymLot * ZakresTrymLotek) * MaxLotki, 1.4 * dt);
        SterKier = Jedn.Ku(SterKier, (drCel[2] * SprawnoscSterKier + Ster.TrymKier * 0.3) * MaxSterKier, 1.2 * dt);
        KlapyKat = Jedn.Ku(KlapyKat, Ster.Klapy, dt / 12.0);  // klapy: ok. 12 s pełny skok

        Atmosfera.Stan(Poz.Y, out double rho, out double p, out double t);
        var wiatrSw = Wiatr.Wektor(Math.Max(Poz.Y, 1), Czas, Poz);
        var vPowSw = V - wiatrSw;
        var vb = Q.OdwrocObroc(vPowSw);           // prędkość względem powietrza w układzie ciała
        double vt = vb.Dl;
        TasKt = vt / Jedn.Kt;
        IasKt = Atmosfera.Ias(vt, rho) / Jedn.Kt;
        Alfa = Math.Atan2(-vb.Y, -vb.Z);
        Beta = vt > 1 ? Math.Asin(Math.Clamp(vb.X / vt, -1, 1)) : 0;
        Wysokosc = Poz.Y;

        var F = W3.Zero;   // ciało
        var M = W3.Zero;   // ciało, względem środka masy

        // silniki
        double vOs = -vb.Z;
        var vStrumienia = new double[2];
        for (int i = 0; i < 2; i++)
        {
            var s = Silniki[i];
            if (SilnikUrwany[i]) { s.Odpadl(); continue; }
            s.Pracuje = Ster.Zaplon[i] && MasaPaliwaKg > 0;
            s.Choragiewka = Ster.Choragiewka[i];
            s.Krok(dt, Ster.Przepustnica[i], Ster.Obroty[i], rho, p, t, vOs);
            var f = new W3(0, 0, -s.CiagN);
            F += f; M += W3.Cross(PozSmigiel[i], f);
            M += new W3(0, 0, s.MomentSmigla);  // reakcja: oba śmigła w prawo (z tyłu), więc przechyla w lewo
            vStrumienia[i] = Math.Max(0, s.PredkoscStrumienia(vOs) - vOs);
            MasaPaliwaKg = Math.Max(0, MasaPaliwaKg - s.ZuzycieKgS * dt);
        }

        // wpływ wody na skrzydło (efekt przypowierzchniowy)
        double wysNadWoda = Poz.Y - Ocean.Wysokosc(Poz.X, Poz.Z, Czas);
        WysNadWoda = wysNadWoda;

        // skrzydło
        double sumaL = 0;
        SilaNosnaStrony[0] = SilaNosnaStrony[1] = 0;
        double klapy = KlapyKat;
        Wiatr.Podrzuty(wysNadWoda, Czas, Poz, out double pdPion, out double pdPrzechyl);
        double ampPorywu = Wiatr.AmplitudaPorywow(wysNadWoda, Czas, Poz);   // burza: podmuch liczony osobno na każdym pasie skrzydła i usterzenia
        porywSrodek = ampPorywu > 0 ? (1 - PorywWspolny) * Wiatr.Poryw(Poz) : 0;
        foreach (var pas in Pasy)
        {
            if (!pas.Aktywny) continue;
            var vbPas = vb;
            vbPas.Y -= pdPion + pdPrzechyl * pas.Poz.X / (0.5 * SpanS);
            if (ampPorywu > 0) vbPas -= PorywNaPasie(pas, ampPorywu);
            double dAlfa = pas.Zwichrzenie + KatZaklinowania;
            double dCl = 0, dClMax = 0, dCd = 0, cm = -0.01;
            if (pas.Klapa && klapy > 0) { dCl = 0.85 * klapy * spadekIa; dClMax = 0.6 * klapy; dCd = 0.045 * klapy * klapy; cm -= 0.10 * klapy; }
            if (pas.Lotka) dAlfa += -pas.Strona * Lotki * SkutecznoscLotek;
            double vs = pas.Silnik >= 0 ? vStrumienia[pas.Silnik] * 0.9 : 0;
            double hp = Math.Max(0.5, wysNadWoda + pas.Poz.Y);
            double fiGe = Math.Pow(16 * hp / RozpietoscCzynna, 2); fiGe /= 1 + fiGe;
            var f = SilaPasa(pas, vbPas, rho, vs, dAlfa, dCl, dClMax, dCd, cm, fiGe, out var mPas, aspect: Wydluzenie, ia: Ia * spadekIa, clMax: ClMax, ujemne: ClMinSkrzydla, e: sprawnosc);
            F += f; M += W3.Cross(pas.Poz, f) + mPas;
            pas.Sila = f;
            double l = W3.Dot(f, pas.Normalna);
            SilaNosnaStrony[pas.Strona < 0 ? 0 : 1] += l;
            sumaL += l;
        }
        for (int i = 0; i < 2; i++)
        {   // opór złomu działa na końcu kikuta, więc przy jednym urwanym skrzydle odchyla nos w jego stronę
            if (!Urwane[i]) continue;
            var rz = pozZlomu[i];
            var vz = vb + W3.Cross(Om, rz);
            var fz = vz * (-0.5 * rho * vz.Dl * PoleOporuZlomu * (UrwaneCale[i] ? 1.4 : 1));   // przy kadłubie szersza cięciwa
            F += fz; M += W3.Cross(rz, fz);
        }
        for (int i = 0; i < 2; i++)
        {   // po urwanym silniku zostaje płaska przegroda ogniowa ustawiona prosto pod wiatr
            if (!SilnikUrwany[i] || GondolaUrwana[i]) continue;
            var rp = PozSmigiel[i]; rp.Z += 1.3;
            var vp = vb + W3.Cross(Om, rp);
            var fp = vp * (-0.5 * rho * vp.Dl * OporPrzegrody);
            F += fp; M += W3.Cross(rp, fp);
        }
        DbgSkrzydlo = M;
        double qInf = 0.5 * rho * vt * vt;
        ClSkrzydla = qInf > 1 ? sumaL / (qInf * Sc) : 0;

        // usterzenie: odchylenie strumienia za skrzydłem
        // (zależy od siły nośnej na kwadrat rozpiętości: za krótkim skrzydłem powietrze schodzi w dół mocniej)
        double eps = 2 * ClSkrzydla / (Math.PI * WydluzenieCale) * Math.Pow(SpanS / RozpietoscCzynna, 2);
        // strumień śmigieł przyspieszony nad skrzydłem i klapami schodzi za płatem w dół i spycha ogon: po dodaniu gazu nos idzie w górę
        // (instrukcja, sekcja II: po oderwaniu trymer ok. 5° w dół; pełna moc przy odejściu z trymerem 0 grozi przeciągnięciem).
        // Tuż nad wodą zejście strumienia jest mniejsze. Wielkość dobrana do tych 5° trymera, nie z pomiaru.
        double vsSr = 0.5 * (vStrumienia[0] + vStrumienia[1]);
        double hSl = Math.Pow(8 * Math.Max(0.5, wysNadWoda) / SpanS, 2);
        eps += Math.Min(EpsMocyMax, EpsMocy * vsSr / (vt + vsSr + 1) * (0.4 + 1.2 * KlapyKat)) * hSl / (1 + hSl);
        // instrukcja, sekcja II § 8b: przy kołowaniu poza redanem wypuszczone klapy całkowicie zasłaniają stery kierunku;
        // przy klapach 20° tylko osłabiają, na redanie nie przeszkadzają (kształt zaniku z klapami i prędkością przyjęty)
        double cienKlap = NaWodzie ? 1 - Jedn.Smooth(0.1, 1.0, KlapyKat) * (1 - Jedn.Smooth(25, 45, IasKt)) : 1;
        foreach (var pas in Usterzenie)
        {
            if (!pas.Aktywny) { pas.Sila = W3.Zero; continue; }   // urwana część usterzenia
            double vs = pas.Silnik >= 0 ? vStrumienia[pas.Silnik] * 0.75 : 0;
            W3 f, mP;
            var vbPas = ampPorywu > 0 ? vb - PorywNaPasie(pas, ampPorywu) : vb;
            if (pas.Nr < 200)
                f = SilaPasa(pas, vbPas, rho, vs, KatUsterzenia - eps - SterWys * 0.52, 0, 0, 0, 0, 1, out mP, aspect: 3.4, ia: 3.9, clMax: 1.0);
            else
                f = SilaPasa(pas, vbPas, rho, vs * cienKlap, -SterKier * 0.55 * cienKlap, 0, 0, 0, 0, 1, out mP, aspect: 2.4, ia: 3.0, clMax: 1.1);
            F += f; M += W3.Cross(pas.Poz, f) + mP;
            pas.Sila = f;
        }

        ObciazenieOgona();
        DbgUsterzenie = M - DbgSkrzydlo;
        // kadłub, pływaki, gondole: opór szkodliwy + siły boczne + niestateczne momenty Munka
        if (vt > 0.5)
        {
            var kier = vb / vt;
            var fo = -kier * (qInf * (PoleOporuKadluba + PoleOporuDodatkowe));
            var pozO = new W3(0, 2.4 - SrodekMasyModelu.Y, 0);
            F += fo; M += W3.Cross(pozO, fo);
            double sBok = Geo.Kadlub.Dlugosc * 3.2;
            F += new W3(-qInf * sBok * 0.25 * Math.Sin(Beta), 0, 0);
            M += new W3(qInf * Sc * Mac * 0.08 * Math.Clamp(Alfa, -0.4, 0.4), qInf * Sc * SpanS * 0.012 * Math.Clamp(Beta, -0.4, 0.4), 0);
        }

        // woda
        HydroSily(dt, ref F, ref M);
        TonieSily(ref F, ref M);
        KotwicaSily(dt, ref F, ref M);

        // grawitacja (ze zmianą środka masy po utracie części)
        // Siły liczone są względem środka masy całego samolotu; po jego przesunięciu moment bierze się od nich, nie od ciężaru:
        // sam ciężar nie obraca swobodnie spadającej bryły (w ustalonym locie i na wodzie wychodzi to samo, bo F = −ciężar).
        M += W3.Cross(F, PrzesuniecieMasy);
        var g = Q.OdwrocObroc(new W3(0, -Masa * Jedn.G, 0));
        F += g;

        // przeciążenie (bez grawitacji) w osi pionowej samolotu
        var fBezG = F - g;
        Nz = fBezG.Y / (Masa * Jedn.G);
        SilaWlasciwa = fBezG / Masa;
        PrzeciazenieMax = Math.Max(PrzeciazenieMax, Nz);
        KrokWstrzasu(dt);

        Struktura(dt);

        // całkowanie (półjawny Euler)
        var a = Q.Obroc(F) / Masa;
        V += a * dt;
        if (V.Dl > VMaxRachunku) V = V.Norm() * VMaxRachunku;
        if (NaDnie()) V = Om = W3.Zero;
        Poz += V * dt;
        Vy = V.Y;
        var I = Inercja;
        var Iw = new W3(I.X * Om.X, I.Y * Om.Y, I.Z * Om.Z);
        var dOm = M - W3.Cross(Om, Iw);
        Eps = new W3(dOm.X / I.X, dOm.Y / I.Y, dOm.Z / I.Z);
        Om += Eps * dt;
        if (Om.Dl > OmMaxRachunku) Om = Om.Norm() * OmMaxRachunku;
        var qo = new Kw(0, Om.X, Om.Y, Om.Z);
        var dq = Q * qo;
        Q = new Kw(Q.W + 0.5 * dq.W * dt, Q.X + 0.5 * dq.X * dt, Q.Y + 0.5 * dq.Y * dt, Q.Z + 0.5 * dq.Z * dt).Norm();
        Q.Katy(out _, out double poch, out _);
        KatTrymu = poch;
    }

    /// <summary>Siła na pasie nośnym (skrzydło lub usterzenie), układ ciała.</summary>
    W3 SilaPasa(Pas pas, W3 vb, double rho, double vStr, double dAlfa, double dCl, double dClMax, double dCd, double cm, double fiGe,
                out W3 moment, double aspect, double ia, double clMax, double ujemne = 1, double e = SprawnoscCale)
    {
        moment = W3.Zero;
        var vl = vb + W3.Cross(Om, pas.Poz);
        vl.Z -= vStr;  // strumień śmigła: powietrze płynie szybciej do tyłu
        double vf = -vl.Z;
        double vn = W3.Dot(vl, pas.Normalna);
        double v2 = vf * vf + vn * vn;
        if (v2 < 0.25) { pas.Alfa = 0; pas.Cl = 0; return W3.Zero; }
        double alfa = Math.Atan2(-vn, vf) + dAlfa;
        pas.Alfa = alfa;
        double cl = Cl(alfa, ia, clMax + dClMax, dCl, clMax * ujemne);
        double s = Jedn.Smooth(clMax / ia + 0.10, clMax / ia + 0.35, Math.Abs(alfa));
        double cd = Cd0Profil + dCd + cl * cl / (Math.PI * e * aspect) * fiGe + s * 1.6 * Math.Pow(Math.Sin(alfa), 2);
        pas.Cl = cl;
        if (pas.Dziury > 0) { cl *= 1 - 0.5 * pas.Dziury; cd += 0.05 * pas.Dziury; }
        double q = 0.5 * rho * v2 * pas.S;
        double inv = 1 / Math.Sqrt(v2);
        double uf = -vf * inv, un = -vn * inv;           // kierunek opływu (powietrze względem pasa) w (przód, normalna)
        var przod = W3.Przod;
        var dirD = przod * uf + pas.Normalna * un;
        var dirL = przod * un + pas.Normalna * (-uf);
        var f = q * (cl * dirL + cd * dirD);
        if (cm != 0) moment = W3.Cross(przod, pas.Normalna).Norm() * (q * pas.Cieciwa * cm);
        return f;
    }

    static double Cl(double alfa, double ia, double clMax, double dCl, double clMin)
    {
        double lin = ia * alfa + dCl;
        if (lin < 0) clMax = clMin;
        double plaska = 1.05 * Math.Sin(2 * alfa);
        // łagodne przejście w przeciągnięcie (instrukcja: łagodne, bez opadania skrzydła)
        double x = Math.Abs(lin) / clMax;
        double ogr = x < 0.7 ? lin : Math.Sign(lin) * clMax * (0.7 + 0.3 * Math.Tanh((x - 0.7) / 0.3));
        double s = Jedn.Smooth(clMax / ia + 0.06, clMax / ia + 0.30, Math.Abs(alfa));
        return (1 - s) * ogr + s * plaska * 0.85;
    }

    // ---------------- kotwica ----------------
    W3 DziobKotwicy => DziobKotwicyModel - SrodekMasyModelu;
    /// <summary>Oczko kotwiczne na dziobie, ok. 1,3 m nad stępką (układ modelu).</summary>
    public W3 DziobKotwicyModel { get { double z = 0; foreach (var st in stacje) z = Math.Min(z, st.Z); return new W3(0, 1.3, z); } }

    /// <summary>Opuść kotwicę (tylko na wodzie, przy małej prędkości) albo ją podnieś. Zwraca komunikat dla załogi.</summary>
    public string KotwicaPrzelacz()
    {
        if (KotwicaOp) { KotwicaOp = false; KotwicaNapiecie = 0; return "Kotwica podniesiona (wybrana)."; }
        if (!NaWodzie) return "Kotwicę można rzucić tylko na wodzie.";
        if (V.Dl > 6 * Jedn.Kt) return "Za duża prędkość do rzucenia kotwicy (poniżej 6 kt).";
        var dz = Poz + Q.Obroc(DziobKotwicy);
        KotwicaOp = true; KotwicaPostojowa = false; KotwicaX = dz.X; KotwicaZ = dz.Z; KotwicaNapiecie = 0;
        return $"Kotwica rzucona (lina {KotwicaLina:F0} m, głębokość {KotwicaGlebokosc:F0} m). Silniki na wolne obroty lub wyłączone.";
    }

    /// <summary>Początek na wodzie: samolot stoi na kotwicy, inaczej podczas rozruchu wiatr zniósłby go o kilkaset metrów.</summary>
    public void ZakotwiczPrzedLotem()
    {
        var dz = Poz + Q.Obroc(DziobKotwicy); var w = Wiatr.Sredni(10); double v = w.Dl;
        var pod = v > 0.5 ? w * (-1 / v) : Q.Obroc(W3.Przod);
        double wys = Math.Sqrt(KotwicaLina * KotwicaLina - (KotwicaGlebokosc + 1.5) * (KotwicaGlebokosc + 1.5));
        KotwicaOp = KotwicaPostojowa = true; KotwicaX = dz.X + pod.X * wys; KotwicaZ = dz.Z + pod.Z * wys; KotwicaNapiecie = 0;
    }

    void KotwicaSily(double dt, ref W3 F, ref W3 M)
    {
        KotwicaNapiecie = 0;
        if (!KotwicaOp) { KotwicaPostojowa = false; return; }
        if (KotwicaPostojowa && Math.Max(Silniki[0].Pracuje ? Silniki[0].CiagN : 0, Silniki[1].Pracuje ? Silniki[1].CiagN : 0) > KotwicaCiagWybrania)
        { KotwicaOp = KotwicaPostojowa = false; KotwicaWybrana = true; return; }
        if (!NaWodzie && Poz.Y > 6) { KotwicaOp = false; return; }       // oderwanie od wody: lina zostaje (kotwica zgubiona/zwinięta)
        var rb = DziobKotwicy;
        var dz = Poz + Q.Obroc(rb);
        var doKotwicy = new W3(KotwicaX - dz.X, -KotwicaGlebokosc - dz.Y, KotwicaZ - dz.Z);
        double d = doKotwicy.Dl;
        double luz = d - KotwicaLina;
        if (luz <= 0) return;
        var n = doKotwicy * (1 / d);
        var vDz = V + Q.Obroc(W3.Cross(Om, rb));
        double vOdKotw = -(vDz.X * n.X + vDz.Y * n.Y + vDz.Z * n.Z);      // >0: oddalamy się
        double T = Math.Clamp(KotwicaSztywnosc * luz + KotwicaTlumienie * Math.Max(vOdKotw, -0.5 * Math.Abs(vOdKotw)), 0, 3 * KotwicaTrzyma);
        if (T > KotwicaTrzyma)   // kotwica ciągnie się po dnie: przesuwa się w stronę samolotu
        {
            T = KotwicaTrzyma;
            double krok = 0.6 * dt;
            KotwicaX -= n.X * krok; KotwicaZ -= n.Z * krok;
        }
        KotwicaNapiecie = T;
        var fb = Q.OdwrocObroc(n * T);
        F += fb; M += W3.Cross(rb, fb);
    }

    // ---------------- woda ----------------
    void HydroSily(double dt, ref W3 F, ref W3 M)
    {
        double rhoW = Ocean.RhoWody;
        var gora = Q.Obroc(W3.Gora);
        double cosNach = Math.Max(0.2, gora.Y);
        double wypor = 0, hydro = 0, zanMax = 0, zanKad = 0;
        double sumZ = 0, sumW = 0;
        double oTar = 0, oNorm = 0, oGarb = 0, fRufa = 0, hydroKad = 0;
        NaWodzie = false; PrzeswitDna = 99;
        var cm = SrodekMasyModelu;
        SilaPlywaka[0] = SilaPlywaka[1] = 0;
        // Wgłębienie wody za redanem: przy ślizgu strumień odrywa się od krawędzi redanu i opada,
        // więc rufa kadłuba biegnie nad obniżoną wodą (po to jest redan). Pełne od ok. Cv 3 (po garbie).
        double uPrzod = -Q.OdwrocObroc(V).Z;
        double cvR = Math.Abs(uPrzod) / Math.Sqrt(Jedn.G * Geo.Kadlub.SzerokoscMax);
        double spadekZaRedanem = Math.Tan(KatWglebieniaDeg * Jedn.Deg) * Jedn.Smooth(1.5, 3.0, cvR);
        double jazda = Math.Min(1, cvR * cvR);   // 0 na postoju, 1 od ok. 9 kt (rozbieg skalibrowany bez zmian)
        bool bylNaMieliznie = NaMieliznie;
        NaMieliznie = false; SilaDna = 0;
        foreach (var st in stacje)
        {
            double x = st.Plywak ? st.XPlywaka : 0;
            int sp = x < 0 ? 0 : 1;
            if (st.Plywak && (PlywakUrwany[sp] || (Urwane[sp] && Math.Abs(x) > XZlomu))) continue;
            var rb = new W3(x, st.Kil, st.Z) - cm;
            var pw = Poz + Q.Obroc(rb);
            if (!st.Plywak) hydroKad += KontaktDna(pw, rb, st.Dz * 2.0, ref F, ref M);
            else KontaktDna(pw, rb, st.Dz * 0.8, ref F, ref M);
            double eta = Ocean.Wysokosc(pw.X, pw.Z, Czas);
            if (!st.Plywak) PrzeswitDna = Math.Min(PrzeswitDna, pw.Y - eta);
            double d = (eta - pw.Y) * cosNach;   // zanurzenie mierzone wzdłuż osi pionowej kadłuba
            if (!st.Plywak && zRedanu > 0 && st.Z > zRedanu) d -= (st.Z - zRedanu) * spadekZaRedanem;
            if (d <= 0) continue;
            double hMax = st.Gora - st.Kil;
            double dd = Math.Min(d, hMax);
            NaWodzie = true;
            zanMax = Math.Max(zanMax, d);
            if (!st.Plywak) zanKad = Math.Max(zanKad, d);
            double pole = Interp(st.Pole, dd, krokPoziomu, out _);
            double c = Interp(st.Pol, dd, krokPoziomu, out _);   // półszerokość zwilżona (interpolowana: bez skoków co 0,2 m)
            // wypór (świat, w górę), przyłożony w połowie zanurzenia
            double fb = rhoW * Jedn.G * pole * st.Dz * (st.Plywak ? 1 : WyporKadluba);
            var rbC = rb + new W3(0, dd * 0.5, 0);
            var fbB = Q.OdwrocObroc(new W3(0, fb, 0));
            F += fbB; M += W3.Cross(rbC, fbB);
            wypor += fb;
            sumZ += st.Z * fb; sumW += fb;

            // hydrodynamika: prędkość punktu dna względem wody
            var vp = Q.OdwrocObroc(V) + W3.Cross(Om, rb);
            double u = -vp.Z;                                   // do przodu
            // normalna dna (na zewnątrz, w wodę) z nachyleniem stępki: dziób "nabiega" na wodę jak ślizg
            double kp = st.Nachylenie;
            double nl = Math.Sqrt(1 + kp * kp);
            double vn = (-vp.Y + kp * vp.Z) / nl;               // prędkość wnikania dna w wodę
            double fn = 0;
            if (vn > 0)
            {
                // ślizg (strumień wody pod kadłubem) + uderzenie (opór poprzeczny), dno V: cos(kilowatości) ~ 0,85
                fn = rhoW * 2 * c * st.Dz * (WspSlizgu * Math.Abs(u) * vn + 0.5 * 1.2 * vn * vn) * 0.85;
            }
            // tłumienie falowe dotyczy kołysania, nie jazdy: przy powolnym ruchu wzdłuż kadłuba pochylone dno nie hamuje liniowo
            double vt = (-vp.Y + kp * vp.Z * jazda) / nl;
            fn += rhoW * 2 * c * st.Dz * 2.0 * Math.Sqrt(Jedn.G * Math.Max(c, 0.1)) * vt * (vt < 0 ? 0.3 : 1.0) * 0.5; // tłumienie falowe (2,0: mniej galopowania na redanie)
            fn = Math.Max(fn, -0.3 * fb);
            var fnB = new W3(0, 1, -kp) * (fn / nl);
            hydro += fn; if (!st.Plywak && st.Z > zRedanu) fRufa += fn + fb;
            if (!st.Plywak) hydroKad += fn;
            // tarcie i rozbryzg (opór wzdłużny)
            double zw = 2 * Math.Sqrt(c * c + dd * dd) * st.Dz;
            double ff = 0.5 * rhoW * u * Math.Abs(u) * (0.0032 + 0.0018) * zw;
            // opór boczny (kadłub jak płetwa, chroni przed ślizgiem w bok, daje stateczność kierunkową na wodzie)
            double fs = -0.5 * rhoW * 1.0 * vp.X * Math.Abs(vp.X) * dd * st.Dz - rhoW * dd * st.Dz * 1.5 * vp.X;
            oTar += ff; oNorm += fnB.Z;
            var fH = fnB + new W3(fs, 0, ff);
            F += fH; M += W3.Cross(rb, fH);
            if (st.Plywak) SilaPlywaka[sp] += (fH + fbB).Dl;
        }

        if (hydro > 0) M += new W3(-TlumieniePochWoda * hydro * Om.X, 0, 0);
        // garb oporu (opór falowy wypornościowy, maksimum przy liczbie Froude'a szerokości ok. 2,2)
        if (wypor > 0)
        {
            var vbw = Q.OdwrocObroc(V);
            double u = -vbw.Z;
            double cv = Math.Abs(u) / Math.Sqrt(Jedn.G * Geo.Kadlub.SzerokoscMax);
            double k = 0.17 * Math.Exp(-Math.Pow((cv - 2.3) / 1.1, 2)) + 0.02 * Math.Min(cv, 1.0);
            // Fala dziobowa powstaje dopiero od ok. 9 kt (Cv 1). Bez tego wzór dawał ok. 460 N stałego „tarcia” przy v = 0
            // i wiatr nie mógł ruszyć samolotu z miejsca.
            if (cv < 1) k *= cv * cv;
            double fw = -Math.Sign(u) * k * wypor;
            var pozW = new W3(0, 0.3 - cm.Y, sumZ / sumW - cm.Z);
            var fwB = new W3(0, 0, -fw); oGarb = -fw;
            F += fwB; M += W3.Cross(pozW, fwB);
        }

        if (wypor > 0) FalaNiesie(wypor, new W3(0, 0.3 - cm.Y, sumZ / sumW - cm.Z), ref F, ref M);

        // kontakt końcówek skrzydeł i ogona z wodą: duży opór (zahaczenie)
        for (int ip = 0; ip < punktyKontaktu.Length; ip++)
        {
            var r = punktyKontaktu[ip];
            if (ip < 2 && Urwane[ip]) r.X = (ip == 0 ? -1 : 1) * XKonca(ip);   // urwane skrzydło kończy się na złomie, nie na dawnej końcówce
            var pw = Poz + Q.Obroc(r);
            KontaktDna(pw, r, 0.5, ref F, ref M);
            double d = Ocean.Wysokosc(pw.X, pw.Z, Czas) - pw.Y;
            if (d <= 0) continue;
            var vp = Q.OdwrocObroc(V) + W3.Cross(Om, r);
            var fk = -vp * (rhoW * 0.8 * Math.Min(d, 1.0) * vp.Dl) + Q.OdwrocObroc(new W3(0, rhoW * Jedn.G * Math.Min(d, 1) * 1.5, 0));
            F += fk; M += W3.Cross(r, fk);
        }

        for (int i = 0; i < 2; i++)
        {
            MaxSilaPlywaka = Math.Max(MaxSilaPlywaka, SilaPlywaka[i]);
            if (SilaPlywaka[i] > PlywakLimitN && !PlywakUrwany[i]) UrwijPlywak(i);
        }
        if (NaMieliznie && !bylNaMieliznie)
        {
            PredkoscKontaktuDna = Math.Sqrt(V.X * V.X + V.Z * V.Z); OpadanieNaDno = Math.Max(0, -V.Y);
            Zglos(TerenKontaktu == RodzajTerenu.Lad ? "Kadłub uderzył w ląd!" : "Kadłub na rafie!");
        }
        Zanurzenie = zanMax; ZanurzenieKadluba = zanKad; SilaWyporu = wypor; SilaHydro = hydro;
        SilaRufy = fRufa; OporGarbu = oGarb; OporTarcia = oTar; OporNormalny = oNorm;
        GDnaKadluba += (Math.Max(0, hydroKad) / (Masa * Jedn.G) - GDnaKadluba) * (1 - Math.Exp(-dt / StalaDnaS));
        if (NaWodzie) MaxUderzenieG = Math.Max(MaxUderzenieG, GDnaKadluba);
    }

    /// <summary>
    /// Fala pod wolno płynącym kadłubem: zjeżdżanie ze zbocza (wypór działa prostopadle do pochylonej wody, więc kadłub chodzi
    /// w przód i w tył oraz na boki razem z falą) i stały napór fal, które się od kadłuba odbijają. Od 12 do 30 kt zanika:
    /// w ślizgu siłę wody na dno liczą stacje, a rozbieg i wodowanie są na tym skalibrowane.
    /// </summary>
    void FalaNiesie(double wypor, W3 r, ref W3 F, ref W3 M)
    {
        double wolno = 1 - Jedn.Smooth(12 * Jedn.Kt, 30 * Jedn.Kt, Math.Sqrt(V.X * V.X + V.Z * V.Z));
        if (wolno <= 0) return;
        // nachylenie wody uśrednione na długości i szerokości kadłuba (krótsze fale nim nie ruszą)
        const double dl = 7, sz = 3;
        double H(double x, double z) { var p = Poz + Q.Obroc(new W3(x, 0, z)); return Ocean.Wysokosc(p.X, p.Z, Czas); }
        double nz = (H(0, dl) - H(0, -dl)) / (2 * dl), nx = (H(sz, 0) - H(-sz, 0)) / (2 * sz);
        var f = new W3(-nx, 0, -nz) * (wypor * wolno);
        var napor = Q.OdwrocObroc(Ocean.Napor(Poz.X, Poz.Z)); napor.Y = 0;
        // na metr kadłuba ustawionego w poprzek fali: dziobem do fali przeszkadza szerokość, burtą cała długość
        double wPoprzek = Math.Abs(napor.Z) * Geo.Kadlub.SzerokoscMax + Math.Abs(napor.X) * 14;
        double nd = napor.Dl;
        if (nd > 1e-6) f += napor * (wPoprzek / nd * wolno);
        F += f; M += W3.Cross(r, f);
    }

    /// <summary>
    /// Twarde dno (rafa) albo ląd wysepki pod punktem kadłuba: sprężyna z tłumieniem (koral i piasek nie ustępują)
    /// i tarcie ślizgowe μ 0,5. Szerokość = długość pasa kadłuba [m] — sztywność na metr ok. 4·10⁵ N/m.
    /// Zwraca nacisk [N] (dodawany do obciążenia dna, z którego Systemy liczą pękanie i rozbicie kadłuba).
    /// </summary>
    double KontaktDna(W3 pw, W3 rb, double szer, ref W3 F, ref W3 M)
    {
        double? dno = Atole.WysokoscDna(pw.X, pw.Z);
        if (dno == null || pw.Y >= dno.Value) return 0;
        double pen = Math.Min(dno.Value - pw.Y, 1.5);
        var vp = V + Q.Obroc(W3.Cross(Om, rb));     // prędkość punktu w świecie
        double kSpr = 4.0e5 * szer, cTl = 6.0e4 * szer;
        double fn = Math.Max(0, kSpr * pen - cTl * vp.Y);
        double vh = Math.Sqrt(vp.X * vp.X + vp.Z * vp.Z);
        var fsw = new W3(0, fn, 0);
        if (vh > 0.01)
        {
            double ft = 0.5 * fn * Math.Min(1, vh / 0.3);   // przy postoju bez drgań tarcia
            fsw += new W3(-vp.X / vh * ft, 0, -vp.Z / vh * ft);
        }
        var fb = Q.OdwrocObroc(fsw);
        F += fb; M += W3.Cross(rb, fb);
        NaMieliznie = true; SilaDna += fn;
        TerenKontaktu = Atole.Rodzaj(pw.X, pw.Z);
        return fn;
    }

    // ---------------- trafienia ----------------
    /// <summary>Trafienie w skrzydło lub usterzenie: g w układzie modelu, ubytek 0..1 w trafionym pasie (połowa w sąsiednich).
    /// Skrzydło i usterzenie tracą siłę i wytrzymałość; najwyzej = ile najwyżej może podziurawić ten rodzaj pocisku (1 = zniszczyć odcinek).</summary>
    public void Postrzel(W3 g, double ubytek, double najwyzej = 1)
    {
        int st = g.X < 0 ? -1 : 1;
        bool ogon = g.Z > 21, pion = ogon && g.Y > 5.0;
        Pas? naj = null; double best = 1e9;
        foreach (var p in ogon ? Usterzenie : Pasy)
        {
            if (p.Strona != st || !p.Aktywny || ogon && pion != (p.Nr >= 200)) continue;
            double d = Math.Abs(p.Poz.X - g.X);
            if (d < best) { best = d; naj = p; }
        }
        if (naj == null) return;
        naj.Dziury = Math.Max(naj.Dziury, Math.Min(najwyzej, naj.Dziury + ubytek));
        if (!ogon)
            foreach (var p in Pasy)
                if (p.Strona == st && p.Aktywny && Math.Abs(p.Nr - naj.Nr) == 1) p.Dziury = Math.Max(p.Dziury, Math.Min(najwyzej, p.Dziury + 0.5 * ubytek));
    }

    /// <summary>Ile zostało z wytrzymałości skrzydła (1 = całe, najmniej 0,35): decyduje najsłabszy odcinek;
    /// za miejscem złomu moment gnący jest mniejszy, więc dziury liczą się tam w połowie.</summary>
    public double WytrzymaloscSkrzydla(int strona)
    {
        double w = 1;
        foreach (var p in Pasy)
            if ((p.Strona < 0 ? 0 : 1) == strona && p.Aktywny) w = Math.Min(w, 1 - 0.8 * p.Dziury * (Math.Abs(p.Poz.X) > XZlomu ? 0.5 : 1));
        return Math.Max(0.35, w * (1 - OslabienieSkrzydel));
    }

    // ---------------- obciążenia skrzydeł ----------------
    void Struktura(double dt)
    {
        double ref1 = 0.5 * WrefLb * Jedn.Lb * Jedn.G;
        double omega = 2 * Math.PI * 2.5, zeta = 0.06;
        for (int i = 0; i < 2; i++)
        {
            if (Urwane[i])
            {   // kikut: krótszy, więc ta sama siła gnie go słabiej; pęka przy kadłubie dopiero mocno postrzelany albo bardzo przeciążony
                Ugiecie[i] = UgiecieV[i] = 0;
                if (!UrwaneCale[i] && UgiecieNorm * Math.Abs(SilaNosnaStrony[i]) / ref1 * RamieKikuta > UgiecieZlom * WytrzymaloscSkrzydla(i)) Urwij(i, true);
                continue;
            }
            double stat = UgiecieNorm * SilaNosnaStrony[i] / ref1;
            double acc = omega * omega * (stat - Ugiecie[i]) - 2 * zeta * omega * UgiecieV[i];
            UgiecieV[i] += acc * dt;
            Ugiecie[i] += UgiecieV[i] * dt;
            double u = Ugiecie[i];
            double lim = u >= 0 ? UgiecieLimit : -UgiecieLimit * 0.5;   // −1,5 g wobec +3,0 g
            double r = u / (lim * WytrzymaloscSkrzydla(i));
            if (r > 1.0)
            {
                double nowe = Math.Abs(u) * (1 - 1 / r) * 0.3;
                if (nowe > Math.Abs(Pogiecie[i])) { Pogiecie[i] = Math.Sign(u) * nowe; Zglos($"Przeciążenie! Skrzydło {(i == 0 ? "lewe" : "prawe")} pogięte"); }
            }
            if (r > UgiecieZlom / UgiecieLimit) Urwij(i, SlabePrzyKadlubie(i));
        }
        if (IasKt > Vne * 1.25 && !Urwane[0] && !Urwane[1]) Urwij(Czas % 2 < 1 ? 0 : 1);   // flatter przy dużym przekroczeniu Vne
        LiniaUgiecia(dt);
    }

    const double RamieKikuta = 0.65;   // ramię siły nośnej kikuta względem całego skrzydła (środek ok. 5 m zamiast 7,6 m od osi)

    /// <summary>Model ma dwa miejsca złomu: 9,6 m od osi i przy kadłubie. Skrzydło pęka w tym, które jest bliżej najsłabszego
    /// (najbardziej postrzelanego) odcinka; nieuszkodzone przeciążone pęka jak dotąd na 9,6 m.</summary>
    bool SlabePrzyKadlubie(int i)
    {
        double w = 1 - 1e-6, x = XZlomu;
        foreach (var p in Pasy)
        {
            if ((p.Strona < 0 ? 0 : 1) != i || !p.Aktywny) continue;
            double ax = Math.Abs(p.Poz.X), wp = 1 - 0.8 * p.Dziury * (ax > XZlomu ? 0.5 : 1);
            if (wp < w) { w = wp; x = ax; }
        }
        return x < 0.5 * (XZlomu + XZlomuNasady);
    }

    /// <summary>Usterzenie odpada, gdy siła przekroczy to, co zostało z jego wytrzymałości, albo gdy ostrzał podziurawi odcinek do końca.</summary>
    void ObciazenieOgona()
    {
        for (int i = 0; i < 2; i++)
        {
            double poz = 0, pion = 0, dPoz = 0, dPion = 0;
            foreach (var p in Usterzenie)
            {
                if ((p.Strona < 0 ? 0 : 1) != i || !p.Aktywny) continue;
                double f = W3.Dot(p.Sila, p.Normalna);
                if (p.Nr >= 200) { pion += f; dPion = Math.Max(dPion, p.Dziury); } else { poz += f; dPoz = Math.Max(dPoz, p.Dziury); }
            }
            MaxSilaPoziom = Math.Max(MaxSilaPoziom, Math.Abs(poz)); MaxSilaPion = Math.Max(MaxSilaPion, Math.Abs(pion));
            if (!PoziomUrwany[i] && (dPoz >= 1 || Math.Abs(poz) > LimitPoziom * (1 - 0.8 * dPoz) * (1 - OslabienieOgona))) UrwijPoziom(i);
            else if (!StatecznikUrwany[i] && (dPion >= 1 || Math.Abs(pion) > LimitPion * (1 - 0.8 * dPion) * (1 - OslabienieOgona))) UrwijStatecznik(i);
        }
    }

    readonly double[] lPasa = new double[12], mGn = new double[Wezly], wTmp = new double[Wezly];

    void LiniaUgiecia(double dt)
    {
        double ng = Nz * Jedn.G;
        double xPl = Geo.Plywaki.TryGetValue("R", out var pl) ? (pl.Min[0] + pl.Max[0]) / 2 : 12.3;
        for (int i = 0; i < 2; i++)
        {
            int zn = i == 0 ? -1 : 1;
            Array.Clear(lPasa);
            foreach (var p in Pasy)
                if (p.Strona == zn && p.Aktywny && p.Nr < 12) lPasa[p.Nr] = W3.Dot(p.Sila, p.Normalna);
            // moment gnący w węzłach (dodatni = końcówka w górę)
            for (int j = 0; j < Wezly; j++)
            {
                double x0 = XWezla[j], m = 0;
                for (int k = 0; k < 12; k++)
                    if (xPasa[k] > x0) m += (lPasa[k] - ng * mPasa[k]) * (xPasa[k] - x0);
                if (xSilnika > x0) m -= ng * MasaGondoli(i) * (xSilnika - x0);   // silnik z gondolą
                if (xPl > x0 && !PlywakUrwany[i] && !Urwane[i]) m -= ng * 380 * (xPl - x0);  // pływak
                mGn[j] = m;
            }
            // podwójne całkowanie krzywizny M/EI (EI ∝ c³), utwierdzenie w nasadzie
            double th = 0; wTmp[0] = 0;
            for (int j = 0; j < Wezly - 1; j++)
            {
                double dx = XWezla[j + 1] - XWezla[j];
                double k0 = mGn[j] / Math.Pow(cWezla[j], 3), k1 = mGn[j + 1] / Math.Pow(cWezla[j + 1], 3);
                double th1 = th + 0.5 * (k0 + k1) * dx;
                wTmp[j + 1] = wTmp[j] + 0.5 * (th + th1) * dx;
                th = th1;
            }
            double wk = wTmp[^1], wMax = 0;
            for (int j = 0; j < Wezly; j++) wMax = Math.Max(wMax, Math.Abs(wTmp[j]));
            // przy małym obciążeniu (siła nośna ≈ odciążenie) kształt jest nieokreślony: zostaje poprzedni
            if (wMax > 0 && Math.Abs(wk) > 0.5 * wMax)
            {
                double a = Math.Min(1, dt / 0.15);
                for (int j = 0; j < Wezly; j++) ksztalt[i][j] += (Math.Clamp(wTmp[j] / wk, -0.5, 1.5) - ksztalt[i][j]) * a;
            }
            double u = Ugiecie[i] + Pogiecie[i];
            for (int j = 0; j < Wezly; j++) Profil[i][j] = u * ksztalt[i][j];
        }
    }

    /// <summary>Skrzydło pęka na 9,6 m (odpada zewnętrzna połowa) albo, cale = true, przy kadłubie: odpada wszystko z silnikiem.</summary>
    public void Urwij(int strona, bool cale = false)
    {
        if (cale ? UrwaneCale[strona] : Urwane[strona]) return;
        ZapiszPrzed();
        int zn = strona == 0 ? -1 : 1;
        double xOd = cale ? XZlomuNasady : XZlomu, xDo = XKonca(strona);
        // masa oderwanej części z tego samego rozkładu, z którego liczone jest gięcie skrzydła (LiniaUgiecia);
        // pływak tylko wtedy, gdy jeszcze wisi (UrwijPlywak albo wcześniejszy złom odjął go już raz)
        double masaCz = 0, mx = 0, mx2 = 0, mz = 0, mz2 = 0;
        void Dodaj(double m, double x) { masaCz += m; mx += m * x; mx2 += m * x * x; }
        for (int k = 0; k < xPasa.Length; k++) if (xPasa[k] > xOd && xPasa[k] < xDo) Dodaj(mPasa[k], xPasa[k]);
        if (!PlywakUrwany[strona] && !Urwane[strona]) { Dodaj(MasaPlywaka, XPlywaka); PoleOporuKadluba -= OporPlywaka; }
        if (cale)
        {
            double zS = PozSmigiel[strona].Z + 1.2, mG = MasaGondoli(strona);
            Dodaj(mG, xSilnika); mz = mG * zS; mz2 = mG * zS * zS;
            if (!GondolaUrwana[strona]) PoleOporuKadluba -= OporGondoli;
            SilnikUrwany[strona] = GondolaUrwana[strona] = true;
        }
        Urwane[strona] = true; UrwaneCale[strona] |= cale;
        foreach (var p in Pasy)
            if (p.Strona == zn && Math.Abs(p.Poz.X) > xOd) p.Aktywny = false;
        if (cale) { SilaNosnaStrony[strona] = 0; Pogiecie[strona] = 0; Array.Clear(Profil[strona]); }
        PrzeliczSkrzydlo();
        // środek masy przesuwa się na stronę zdrowego skrzydła
        OdejmijMase(masaCz, zn * mx, masaCz * 1 + mz2, mx2, mz);
        Zglos(cale ? $"Całe {(strona == 0 ? "lewe" : "prawe")} skrzydło urwane razem z silnikiem!" : $"Skrzydło {(strona == 0 ? "lewe" : "prawe")} urwane!");
        if (cale) CzescOderwana?.Invoke(strona, CzescSkrzydlo); else SkrzydloUrwane?.Invoke(strona);
    }

    // silnik z osłonami i śmigłem oraz sama gondola: kg (razem 1900 jak dotąd w LiniaUgiecia, podział zgadnięty); m² (zgadnięte)
    const double MasaSilnika = 1450, MasaSamejGondoli = 450, OporGondoli = 0.35, OporPrzegrody = 0.9;
    double MasaGondoli(int i) => GondolaUrwana[i] ? 0 : SilnikUrwany[i] ? MasaSamejGondoli : MasaSilnika + MasaSamejGondoli;

    /// <summary>Silnik odrywa się na przegrodzie ogniowej, a z gondola = true odchodzi od skrzydła cała gondola.</summary>
    public void UrwijSilnik(int strona, bool gondola = false)
    {
        if (gondola ? GondolaUrwana[strona] : SilnikUrwany[strona]) return;
        ZapiszPrzed();
        double m0 = MasaGondoli(strona);
        SilnikUrwany[strona] = true; GondolaUrwana[strona] |= gondola;
        double m = m0 - MasaGondoli(strona), x = xSilnika, z = PozSmigiel[strona].Z + (gondola ? 1.2 : 0.8);
        if (gondola) PoleOporuKadluba -= OporGondoli;
        OdejmijMase(m, (strona == 0 ? -1 : 1) * m * x, m * z * z, m * x * x, m * z);
        Zglos($"{(strona == 0 ? "Lewy" : "Prawy")} silnik urwany{(gondola ? " razem z gondolą" : "")}!");
        CzescOderwana?.Invoke(strona, gondola ? CzescGondola : CzescSilnik);
    }

    const double MasaStatecznika = 110, MasaPoziomu = 190; // kg na stronę ze sterem (zgadnięte)

    public void UrwijStatecznik(int strona)
    {
        if (StatecznikUrwany[strona]) return;
        ZapiszPrzed();
        StatecznikUrwany[strona] = true;
        OdpadlOgon(strona, true, MasaStatecznika);
        Zglos($"Statecznik {(strona == 0 ? "lewy" : "prawy")} urwany!");
        CzescOderwana?.Invoke(strona, CzescStatecznik);
    }

    public void UrwijPoziom(int strona)
    {
        if (PoziomUrwany[strona]) return;
        ZapiszPrzed();
        PoziomUrwany[strona] = true;
        OdpadlOgon(strona, false, MasaPoziomu);
        if (!StatecznikUrwany[strona]) { StatecznikUrwany[strona] = true; OdpadlOgon(strona, true, MasaStatecznika); }   // stoi na końcu poziomego, więc odlatuje z nim
        Zglos($"Usterzenie poziome {(strona == 0 ? "lewe" : "prawe")} urwane!");
        CzescOderwana?.Invoke(strona, CzescPoziom);
    }

    void OdpadlOgon(int strona, bool pion, double m)
    {
        int zn = strona == 0 ? -1 : 1; double x = pion ? Geo.UsterzeniePionowe.XStatecznikow : 2.2, z = 0;
        foreach (var p in Usterzenie)
            if (p.Strona == zn && p.Nr >= 200 == pion) { p.Aktywny = false; p.Sila = W3.Zero; z = p.Poz.Z; }
        OdejmijMase(m, zn * m * x, m * z * z, m * x * x, m * z);
    }

    readonly W3[] pozZlomu = new W3[2];

    /// <summary>Rozpiętość, wydłużenie i nachylenie krzywej siły nośnej tego, co zostało ze skrzydeł.</summary>
    void PrzeliczSkrzydlo()
    {
        double pole = 0, bylo = 0; var naj = new double[2];
        foreach (var p in Pasy)
        {
            bylo += p.S; if (p.Aktywny) pole += p.S;
            // koniec kikuta: ostatni pas przed złomem, przesunięty na sam złom
            int i = p.Strona < 0 ? 0 : 1; double x = Math.Abs(p.Poz.X);
            if (p.Nr == 0 || x <= XKonca(i) && x > naj[i]) { pozZlomu[i] = p.Poz; naj[i] = x; }
        }
        for (int i = 0; i < 2; i++) pozZlomu[i].X = (i == 0 ? -1 : 1) * XKonca(i);
        RozpietoscCzynna = XKonca(0) + XKonca(1);
        if (pole <= 0) return;   // bez obu skrzydeł nie ma czego przeliczać
        double b = RozpietoscCzynna / SpanS;
        Wydluzenie = WydluzenieCale * b * b * bylo / pole;
        sprawnosc = SprawnoscCale - (SprawnoscCale - SprawnoscKikut) * ((Urwane[0] ? 0.5 : 0) + (Urwane[1] ? 0.5 : 0));
        // Helmbold: a ~ A / (2 + √(4 + A²)), bez poprawek na ściśliwość i skos
        static double H(double a) => a / (2 + Math.Sqrt(4 + a * a));
        spadekIa = H(Wydluzenie) / H(WydluzenieCale);
    }

    const double MasaPlywaka = 380, XPlywaka = 12.3, OporPlywaka = 0.12;   // pływak z zastrzałami: kg, m od osi, m² (szacunek)

    /// <summary>Część odpadła: masa, jej moment statyczny w poprzek (kg·m) i udział w bezwładności (pochylanie, przechylanie i odchylanie).</summary>
    void OdejmijMase(double m, double mx, double iX, double iZ, double mz = 0)
    {
        double m0 = Masa;
        Masa -= m;
        PrzesuniecieMasy = (PrzesuniecieMasy * m0 - new W3(mx, 0, mz)) / Masa;
        Inercja = new W3(Inercja.X - iX, Inercja.Y - iZ - (mz != 0 ? iX : 0), Math.Max(5e4, Inercja.Z - iZ));   // 5e4: sam kadłub
    }

    public void UrwijPlywak(int strona)
    {
        if (PlywakUrwany[strona] || Urwane[strona]) return;
        PlywakUrwany[strona] = true;
        int zn = strona == 0 ? -1 : 1;
        OdejmijMase(MasaPlywaka, zn * MasaPlywaka * XPlywaka, MasaPlywaka * 4, MasaPlywaka * XPlywaka * XPlywaka);
        PoleOporuKadluba -= OporPlywaka;
        Zglos($"Pływak {(strona == 0 ? "lewy" : "prawy")} oderwany!");
        PlywakOderwany?.Invoke(strona);
    }

    void Zglos(string s) { Komunikat = s; KomunikatCzas = 5; }

    public double KursDeg { get { Q.Katy(out double k, out _, out _); return k / Jedn.Deg; } }
}
