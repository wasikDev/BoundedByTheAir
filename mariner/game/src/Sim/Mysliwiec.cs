// Japoński myśliwiec Mitsubishi A6M5 „Zero” (Pacyfik 1944) atakujący nasz patrolowiec. Liczy host; bez Godota (testy w konsoli).
// Lot uproszczony (punkt masowy): wektor prędkości obraca się ku celowi z przeciążeniem do ~5 g, prędkość z mocy i nurkowania,
// przechylenie z przyspieszenia poprzecznego. Ataki jak na łodzie latające i bombowce: z góry z boku, od tyłu, od przodu,
// od dołu z tyłu, z przodu-góry (stromo), z boku na naszej wysokości; ogień tylko do przodu (całym samolotem), z wyprzedzeniem;
// po przejściu odejście i nawrót. Para działa razem (szyk, kleszcze z dwóch burt albo ataki rozdzielne), każdy pilot ma
// własne umiejętności, gęsty ogień obrony psuje mu celowanie i może przerwać nalot, a kierunki, z których dostał ogniem,
// wybiera potem rzadziej. Odchodzi po uszkodzeniach, ranie, braku amunicji, po dłuższym ogniu obrony; słabszy pilot czasem po stracie partnera.
// Uzbrojenie A6M5: 2 × 20 mm Typ 99-2 w skrzydłach (125 nab./lufę), 2 × 7,7 mm Typ 97 w kadłubie (700 nab./lufę).
// Wrażliwy: bez osłon zbiorników i pancerza (A6M5 do połowy 1944) — trafienia w zbiorniki skrzydeł łatwo kończą się pożarem.
using System;
using System.Collections.Generic;

namespace Mariner.Sim;

public enum EtapWroga { Brak, Ustawienie, Atak, Odejscie, Ucieczka, Spada, Zniszczony }
public enum RodzajAtaku { ZGoryZBoku, OdTylu, OdPrzodu, ZDoluZTylu, OdPrzoduZGory, ZBokuPoziomo }
/// <summary>Jak para rozgrywa najbliższy nalot: szyk (skrzydłowy 2–4 s za prowadzącym, ten sam kierunek),
/// kleszcze (obaj naraz z przeciwnych burt — rozdziela ogień strzelców), rozdzielne (każdy z innej strony, w swoim czasie).</summary>
public enum TaktykaPary { Szyk, Kleszcze, Rozdzielne }
public enum RodzajBroni : byte { Km50 = 0, Dzialko20 = 1, Km77 = 2, Dzialko25 = 3, Km132 = 4, Odlamek = 5, Granat127 = 6 }   // 3–6: okręt (ObronaOkretu.cs)

public static class Bronie
{
    /// <summary>Sposób działania: 20 i 25 mm wybuchają za poszyciem (odłamki), 7,7 i 13,2 mm oraz odłamek granatu przechodzą na wylot.
    /// Jak mocno — Obrazenia. Wygląd i dźwięk: Gra/EfektyWalki.cs, Gra/Uszkodzenia.cs.</summary>
    public static RodzajBroni Skutek(RodzajBroni r) => r switch { RodzajBroni.Dzialko25 => RodzajBroni.Dzialko20, RodzajBroni.Km132 or RodzajBroni.Odlamek => RodzajBroni.Km77, _ => r };

    /// <summary>Siła trafienia w nasz samolot. Sila: szansa awarii i pożaru; Ubytek: konstrukcja skrzydła i usterzenia; Przeciek: l/s z dziury
    /// w dnie; Zasieg: m odłamków do instalacji (0 = tylko po torze); Instalacja: ile życia traci trafiona rura, linka, wiązka;
    /// Szansa: × szansa trafienia instalacji; Rany: × szanse ran załogi; ZasiegRan: m odłamków do ludzi.</summary>
    public readonly record struct SilaTrafienia(double Sila, double Ubytek, double Przeciek, double Zasieg, double Instalacja, double Szansa, double Rany, double ZasiegRan);

    static readonly SilaTrafienia
        s20 = new(1, 0.09, 2.5, 0.7, 0.55, 1, 1, RanyZalogi.ZasiegOdlamkow),
        s77 = new(0.25, 0.012, 0.6, 0, 0.22, 1, 1, RanyZalogi.ZasiegOdpryskow),
        // okręt (2026-12-26, zgadnięte): 25 mm niesie ok. dwa razy cięższy pocisk niż 20 mm, 13,2 mm ok. cztery razy cięższy niż 7,7 mm;
        // wzięte ostrożniej niż stosunek mas, bo nad okrętem dostajemy kilka–kilkanaście trafień w jednym przelocie
        s25 = new(1.35, 0.13, 4, 0.9, 0.75, 1, 1.15, 3.2),
        s132 = new(0.45, 0.025, 1.2, 0, 0.35, 1.5, 1.5, RanyZalogi.ZasiegOdpryskow);
    public static SilaTrafienia Obrazenia(RodzajBroni r) => r switch { RodzajBroni.Dzialko20 => s20, RodzajBroni.Dzialko25 => s25, RodzajBroni.Km132 => s132, _ => s77 };
    public static double Kadencja(RodzajBroni r) => r switch { RodzajBroni.Dzialko20 => 490 / 60.0, RodzajBroni.Km77 => 900 / 60.0, _ => Km.Kadencja };
    public static double V0(RodzajBroni r) => r switch { RodzajBroni.Dzialko20 => 750, RodzajBroni.Km77 => 745, _ => Km.V0 };
    public static int CoSmuga(RodzajBroni r) => r == RodzajBroni.Dzialko20 ? 3 : 4;
}

public class Mysliwiec
{
    // ---- dane A6M5 ----
    public const double Rozpietosc = 11.0, Dlugosc = 9.12;
    public const double VMax = 300 * Jedn.Kt, VPrzelot = 200 * Jedn.Kt, VMin = 95 * Jedn.Kt, VNe = 360 * Jedn.Kt;   // m/s (nisko)
    public const double NMax = 5.0;

    /// <summary>Lufy (układ ciała: X prawo, Y góra, −Z przód): 20 mm w skrzydłach, 7,7 mm nad silnikiem.</summary>
    public static readonly (W3 Miejsce, RodzajBroni Bron)[] Lufy =
    {
        (new W3(-2.3, -0.1, -0.6), RodzajBroni.Dzialko20), (new W3(2.3, -0.1, -0.6), RodzajBroni.Dzialko20),
        (new W3(-0.25, 0.55, -2.2), RodzajBroni.Km77), (new W3(0.25, 0.55, -2.2), RodzajBroni.Km77),
    };
    public readonly int[] Amunicja = { 125, 125, 700, 700 };
    readonly double[] ulamek = new double[4];
    readonly int[] nr = new int[4];

    // ---- stan ----
    public EtapWroga Etap = EtapWroga.Brak;
    public RodzajAtaku Atak;
    public W3 P, Vw;
    public double V => Vw.Dl;
    public Kw Q = Kw.I;
    public double Prze;                   // przechylenie (do wyglądu)
    public bool Ogien;
    public double Silnik;                 // uszkodzenie 0..1 (1 = stoi)
    public bool Pali;                     // pożar (zbiorniki): po kilku–kilkunastu s wybuch albo korkociąg
    double palenie, czasEtapu, czasSpadania;
    public bool Pilot = true;
    public double RannyPilot;             // 0..1: ranny pilot przerywa walkę i ucieka
    public double[] Skrzydlo = new double[2];   // uszkodzenie konstrukcji skrzydła L/P (1 = odpada)
    public bool Wyciek;                   // przestrzelony zbiornik bez pożaru (smuga paliwa, ucieczka)
    public int Trafien, TrafienNas, Ataki;
    public int Nr;                        // w parze: 0 prowadzący, 1 skrzydłowy
    public Mysliwiec? Partner;
    /// <summary>Umiejętności pilota 0..1 (losowe przy pojawieniu; prowadzący zwykle lepszy). Weteran strzela bliżej, celniej,
    /// dłużej trzyma nalot pod ogniem; nowicjusz otwiera ogień z daleka, rozrzuca i łatwo się płoszy.</summary>
    public double Umiejetnosc = 0.6;
    /// <summary>Ogień obrony wokół myśliwca (smugi blisko, trafienia); zanika w kilka sekund. 1 ≈ gęsta seria tuż obok.</summary>
    public double Presja;
    /// <summary>Ogień obrony zebrany we wszystkich nalotach (Presja × s); powyżej NerwyMin + NerwyU·u pilot rezygnuje z walki.
    /// Bez obrony zostaje 0, więc niebroniony samolot jest atakowany tak samo długo jak dotąd.</summary>
    public double Nerwy;
    // Balans po osłabieniu botów (2026-12-21), wartości zgadnięte i dobrane testem boty_celnosc: przyrost presji z bliskiego
    // pocisku (było 0,06), wpływ presji na rozrzut (było 0,9), próg rezygnacji (nie było).
    // 2026-12-25 („2 Zero za słabe”): naprawiony znak prędkości zbliżania (każdy nalot urywał się 400 m od nas, po ok. 0,5 s ognia),
    // próg rezygnacji 0,5 + 1,0u → 0,8 + 1,4u, spłoszenie w nalocie 0,7 → 0,9 + 1,1u
    const double PresjaPocisku = 0.10, PresjaRozrzut = 2.0, NerwyMin = 0.8, NerwyU = 1.4;
    const double CzasMijania = 1.25;      // s przed zderzeniem, kiedy najpóźniej odbija (zgadnięte)
    const double Odstep = 60;             // m od naszego środka (rozpiętość 36 m + 11 m, zgadnięte)
    public TaktykaPary Taktyka;
    public int Strona = 1;                // +1 prawa, −1 lewa burta (względem naszego kursu)
    /// <summary>Ustawione przy wejściu w nalot (do okrzyku załogi „Zero z godziny …”); kasuje Systemy.</summary>
    public bool NowyNalot;
    public double CzasEtapu => czasEtapu;
    bool gotowy;                          // doleciał do punktu ustawienia, czeka na partnera
    double opoznienie, presjaNalotu;
    int trafienPrzedNalotem;
    bool sprawdzilPartnera;
    /// <summary>Waga wyboru każdego rodzaju ataku; maleje dla kierunków, z których dostał mocny ogień.</summary>
    public readonly double[] WagaAtaku = { 1, 1, 1, 1, 1, 1 };
    readonly Random los;
    double bladAz, bladEl, odejscieKurs;
    double seria;                         // s ognia w tym nalocie (krótkie serie: ~2,5 s na nalot, oszczędzanie 20 mm)
    public const double SeriaMax = 2.0;
    /// <summary>Szum błędu celowania pilota [rad/√s]; przy stałej czasowej 1,5 s daje rozrzut ≈ 0,87·σ.
    /// Do 2026-12-15 było 0,011 (≈9,5 mrad) → 27% pocisków w nas, 14 trafień na nalot — „za celne”.
    /// Teraz ≈20 mrad (ocena wyprzedzenia, ślizg, drgania przy strzale z przelotu) → ok. 10% pocisków.</summary>
    public static double SigmaCelowania = 0.017;

    public Mysliwiec(int ziarno, int nr) { los = new Random(ziarno); Nr = nr; }

    public bool Jest => Etap is not (EtapWroga.Brak or EtapWroga.Zniszczony);
    public bool Walczy => Etap is EtapWroga.Ustawienie or EtapWroga.Atak or EtapWroga.Odejscie;
    public int AmunicjaRazem => Amunicja[0] + Amunicja[1] + Amunicja[2] + Amunicja[3];

    public void Pojaw(W3 nasza, double namiar, double odl, double wysNad)
    {
        P = new W3(nasza.X + Math.Sin(namiar) * odl, nasza.Y + wysNad, nasza.Z - Math.Cos(namiar) * odl);
        var d = (nasza - P).Norm();
        Vw = d * VPrzelot;
        Etap = EtapWroga.Ustawienie; czasEtapu = 0; Ataki = 0;
        Umiejetnosc = Nr == 0 ? 0.45 + 0.55 * los.NextDouble() : 0.15 + 0.7 * los.NextDouble();
        Presja = presjaNalotu = Nerwy = 0; gotowy = false; sprawdzilPartnera = false; NowyNalot = false;
        for (int i = 0; i < WagaAtaku.Length; i++) WagaAtaku[i] = 1;
        Atak = RodzajAtaku.ZGoryZBoku; Strona = 1; Taktyka = TaktykaPary.Rozdzielne;
        planDoZrobienia = true;
        Silnik = 0; Pali = false; palenie = 0; Pilot = true; RannyPilot = 0; Skrzydlo[0] = Skrzydlo[1] = 0; Wyciek = false; Trafien = TrafienNas = 0;
        Amunicja[0] = Amunicja[1] = 125; Amunicja[2] = Amunicja[3] = 700;
        UstawQ(0, 1);
    }

    /// <summary>Punkt, z którego zaczyna się atak danego rodzaju (względem nas, w świecie).</summary>
    W3 PunktUstawienia(W3 nasP, W3 przod, W3 prawo, int strona)
    {
        var p = PunktUstawieniaSurowy(nasP, przod, prawo, strona);
        return new W3(p.X, Math.Max(p.Y, HMin + 60), p.Z);
    }

    /// <summary>Najniżej, gdzie pilot myśliwca świadomie schodzi nad wodą (m).</summary>
    public const double HMin = 50;

    W3 PunktUstawieniaSurowy(W3 nasP, W3 przod, W3 prawo, int strona) => Atak switch
    {
        RodzajAtaku.ZGoryZBoku => nasP + prawo * (1300 * strona) + przod * 500 + new W3(0, 450, 0),
        RodzajAtaku.OdTylu => nasP - przod * 1400 + prawo * (150 * strona) + new W3(0, 150, 0),
        RodzajAtaku.OdPrzodu => nasP + przod * 2600 + prawo * (200 * strona) + new W3(0, 120, 0),
        RodzajAtaku.OdPrzoduZGory => nasP + przod * 2000 + prawo * (150 * strona) + new W3(0, 900, 0),
        RodzajAtaku.ZBokuPoziomo => nasP + prawo * (1500 * strona) + przod * 800 + new W3(0, 20, 0),
        _ => nasP - przod * 1300 + prawo * (100 * strona) + new W3(0, -250, 0),
    };

    bool planDoZrobienia;
    bool PartnerWalczy => Partner is { Walczy: true };

    /// <summary>Losuje rodzaj ataku wg wag (kierunki, z których dostał ogniem, rzadziej); bez „z dołu”/stromego nurkowania nisko.</summary>
    RodzajAtaku LosujAtak(double nasY, RodzajAtaku? inny)
    {
        Span<double> w = stackalloc double[6];
        double suma = 0;
        for (int i = 0; i < 6; i++)
        {
            var a = (RodzajAtaku)i;
            double x = WagaAtaku[i];
            if (a == RodzajAtaku.ZDoluZTylu && nasY < 450 || a == RodzajAtaku.OdPrzoduZGory && nasY < 300) x = 0;
            if (inny == a) x *= 0.15;
            // weteran woli trudniejsze, groźniejsze ataki z przodu; nowicjusz — bezpieczniej z tyłu i z góry z boku
            if (a is RodzajAtaku.OdPrzodu or RodzajAtaku.OdPrzoduZGory) x *= 0.6 + 0.8 * Umiejetnosc;
            w[i] = x; suma += x;
        }
        double r = los.NextDouble() * suma;
        for (int i = 0; i < 6; i++) { r -= w[i]; if (r <= 0 && w[i] > 0) return (RodzajAtaku)i; }
        return RodzajAtaku.OdTylu;
    }

    /// <summary>Plan najbliższego nalotu (przy wejściu w ustawienie). Prowadzący wybiera taktykę pary, skrzydłowy się dostosowuje.</summary>
    void Planuj(double nasY)
    {
        planDoZrobienia = false; gotowy = false; presjaNalotu = 0; trafienPrzedNalotem = Trafien;
        var p = Partner;
        if (Nr == 1 && p != null && p.Etap == EtapWroga.Ustawienie && !p.planDoZrobienia)
        {
            Taktyka = p.Taktyka;
            switch (Taktyka)
            {
                case TaktykaPary.Szyk: Atak = p.Atak; Strona = p.Strona; opoznienie = 2 + 2 * los.NextDouble(); break;
                case TaktykaPary.Kleszcze: Atak = p.Atak; Strona = -p.Strona; break;
                default: Atak = LosujAtak(nasY, p.Atak); Strona = los.Next(2) == 0 ? 1 : -1; break;
            }
            return;
        }
        Atak = LosujAtak(nasY, null);
        Strona = los.Next(2) == 0 ? 1 : -1;
        if (Nr == 0 && PartnerWalczy)
        {   // kleszcze tylko z ataków, które mają sens z dwóch burt
            double u = los.NextDouble();
            bool burtowy = Atak is RodzajAtaku.ZGoryZBoku or RodzajAtaku.ZBokuPoziomo or RodzajAtaku.OdTylu or RodzajAtaku.OdPrzodu;
            Taktyka = u < 0.35 ? TaktykaPary.Szyk : u < 0.7 && burtowy ? TaktykaPary.Kleszcze : TaktykaPary.Rozdzielne;
            if (Partner!.Etap == EtapWroga.Ustawienie) Partner.planDoZrobienia = true;   // skrzydłowy dostosuje się do nowego planu
        }
        else Taktyka = TaktykaPary.Rozdzielne;
    }

    /// <summary>Czy z punktu ustawienia już ruszać (zgranie pary).</summary>
    bool MoznaRuszac()
    {
        if (czasEtapu > 70) return true;
        var p = Partner;
        // kleszcze: gdy partner właśnie ruszył, rusza też (nawet sprzed punktu) — obaj naraz z dwóch burt
        if (Taktyka == TaktykaPary.Kleszcze && p is { Etap: EtapWroga.Atak, Taktyka: TaktykaPary.Kleszcze } && p.CzasEtapu < 1 && czasEtapu > 5) return true;
        if (!gotowy) return false;
        if (p == null || !p.Walczy) return true;
        return Taktyka switch
        {
            TaktykaPary.Szyk when Nr == 1 => p.Etap == EtapWroga.Atak && p.CzasEtapu > opoznienie || p.Etap == EtapWroga.Odejscie || czasEtapu > 40,
            TaktykaPary.Szyk => p.gotowy || p.Etap == EtapWroga.Odejscie || czasEtapu > 35,           // prowadzący czeka chwilę na skrzydłowego
            TaktykaPary.Kleszcze => p.gotowy || p.Etap == EtapWroga.Atak && p.CzasEtapu < 3 || !p.Walczy,   // czeka na partnera (najwyżej 70 s): obejście na przód trwa
            _ => true,
        };
    }

    /// <summary>Pocisk obrony przeleciał w odległości d [m] (≤ 35) albo trafił (d = 0) — rośnie presja.</summary>
    public void Swist(double d) => Presja = Math.Min(2.5, Presja + (d <= 0 ? 0.25 : PresjaPocisku * (1 - d / 35)));

    /// <summary>Krok: zachowanie, lot, celowanie i ogień. Strzały (lufa, wylot, prędkość pocisku, smuga) dopisuje do listy.</summary>
    public void Krok(double dt, W3 nasP, W3 nasV, List<(int Lufa, W3 Wylot, W3 Vpocisku, bool Smuga)> strzaly)
    {
        if (!Jest) return;
        czasEtapu += dt;
        double nasKurs = Math.Atan2(nasV.X, -nasV.Z);
        var przod = new W3(Math.Sin(nasKurs), 0, -Math.Cos(nasKurs));
        var prawo = new W3(Math.Cos(nasKurs), 0, Math.Sin(nasKurs));
        var r = nasP - P;
        double odl = r.Dl;
        int strona = Strona;
        double u = Umiejetnosc;
        Presja -= Presja / 2.5 * dt;
        W3 cel = nasP; double vZ = VMax; double nMax = NMax;
        Ogien = false;
        bool chceStrzelac = false;
        double vPocisku = 0.5 * (Bronie.V0(RodzajBroni.Dzialko20) + Bronie.V0(RodzajBroni.Km77));
        // wyprzedzenie: pocisk leci z prędkością myśliwca + v0, więc liczymy z prędkości względnej
        double tLotu = odl / vPocisku;
        var wyprz = nasP + (nasV - Vw) * tLotu * 0.9 + new W3(0, 0.5 * 9.81 * tLotu * tLotu, 0);

        switch (Etap)
        {
            case EtapWroga.Ustawienie:
            {
                if (planDoZrobienia) { Planuj(nasP.Y); strona = Strona; }
                cel = PunktUstawienia(nasP, przod, prawo, strona);
                vZ = VMax * 0.92;
                if ((cel - P).Dl < 450) gotowy = true;
                if (gotowy) vZ = VPrzelot;                 // czeka na partnera: krąży wolniej przy punkcie
                if (MoznaRuszac()) { Etap = EtapWroga.Atak; czasEtapu = 0; seria = 0; gotowy = false; NowyNalot = true; }
                break;
            }
            case EtapWroga.Atak:
            {
                cel = wyprz;
                vZ = Atak == RodzajAtaku.OdTylu ? Math.Max(VPrzelot, nasV.Dl + 35) : VMax;   // od tyłu nie przelatuje za szybko
                chceStrzelac = true;
                presjaNalotu += Presja * dt;
                double zbl = W3.Dot(Vw - nasV, r.Norm());    // prędkość zbliżania (+ zbliża się)
                // nowicjusz odbija dalej; pod gęstym ogniem słabszy pilot przerywa nalot, zanim podejdzie
                // i nigdy później niż CzasMijania przed zderzeniem: przy 5 g daje to ok. 40 m odstępu od naszego środka
                double odlPrzerw = Math.Max(140 + 110 * (1 - u), CzasMijania * zbl);
                bool splochany = Presja > 0.9 + 1.1 * u && odl > 250 && czasEtapu > 2;
                if (odl < odlPrzerw || odl < 400 && zbl < 0 || czasEtapu > 30 || splochany)
                {   // przerwanie: odbicie w bok i w górę (albo pod nami przy ataku z dołu)
                    KoniecNalotu();
                    odejscieKurs = Math.Atan2(Vw.X, -Vw.Z) + (los.Next(2) == 0 ? 1 : -1) * (0.9 + 0.5 * los.NextDouble());
                }
                break;
            }
            case EtapWroga.Odejscie:
            {
                var k = new W3(Math.Sin(odejscieKurs), 0, -Math.Cos(odejscieKurs));
                cel = P + k * 1000 + new W3(0, Atak == RodzajAtaku.ZDoluZTylu && P.Y > 400 ? -60 : 250, 0);   // nisko: zawsze w górę i w bok
                vZ = VMax;
                if (czasEtapu > 9 + 4 * los.NextDouble())
                {
                    czasEtapu = 0;
                    bool koniec = AmunicjaRazem < 60 || Amunicja[0] + Amunicja[1] == 0 && Ataki >= 3 || Silnik > 0.5 || Wyciek || RannyPilot > 0
                        || Ataki >= 5 + (int)(2.5 * u)
                        || Skrzydlo[0] + Skrzydlo[1] > 0.3 + 0.35 * u                  // poszarpane skrzydło: nie ryzykuje dalej
                        || Trafien > 10 + 18 * u
                        || Nerwy > NerwyMin + NerwyU * u;                              // dość ognia obrony jak na tego pilota
                    if (!sprawdzilPartnera && Partner is { } pa && (pa.Etap is EtapWroga.Spada or EtapWroga.Zniszczony))
                    {   // partner zestrzelony: słabszy pilot zwykle rezygnuje, weteran walczy dalej
                        sprawdzilPartnera = true;
                        if (los.NextDouble() < 0.85 - u) koniec = true;
                    }
                    if (koniec) Etap = EtapWroga.Ucieczka;
                    else { Etap = EtapWroga.Ustawienie; planDoZrobienia = true; }
                }
                break;
            }
            case EtapWroga.Ucieczka:
                cel = P - r.Norm() * 2000 + new W3(0, 300, 0);
                vZ = VMax;
                if (odl > 15000) Etap = EtapWroga.Brak;
                break;
        }

        // poza nalotem omija nas: tor mijający nasz środek bliżej niż Odstep w ciągu 2,5 s odgina w bok od nas
        if (Etap is EtapWroga.Ustawienie or EtapWroga.Odejscie or EtapWroga.Ucieczka)
        {
            var vw = Vw - nasV;
            double tMin = W3.Dot(vw, r) / Math.Max(1, vw.Dl2);
            var mija = vw * tMin - r;                            // gdzie nas minie (względem nas)
            if (tMin > 0 && tMin < 2.5 && mija.Dl < Odstep)
                cel = P + Vw.Norm() * 100 + (mija.Dl > 3 ? mija.Norm() : W3.Gora) * 300;
        }

        // ---- lot ----
        double vmax = VMax * (1 - 0.5 * Silnik);
        if (Etap == EtapWroga.Spada)
        {
            czasSpadania += dt;
            // korkociąg/strome nurkowanie z obrotem
            var d0 = Vw.Norm();
            var dol = new W3(d0.X * 0.6, -1, d0.Z * 0.6).Norm();
            Vw = Obroc(Vw, dol, 0.5 * dt);
            Vw = Vw.Norm() * Math.Min(VNe, V + 6 * dt);
            Prze += 2.2 * dt;
            P = P + Vw * dt;
            UstawQ(Prze, 0);
            if (P.Y <= 0) { Etap = EtapWroga.Zniszczony; P = new W3(P.X, 0, P.Z); }
            return;
        }
        // trzymać się z dala od wody: wysokość potrzebna na wyrwanie z obecnego kąta toru przy nMax
        // (promień R = V²/(g(n−1)), strata h = R(1−cos γ)) + 1 s reakcji + zapas; za mało — przerwać atak i ciągnąć w górę
        double sinG = Vw.Y / Math.Max(1, V);
        double R = V * V / (9.81 * (nMax - 1));
        double hWyrw = sinG < 0 ? R * (1 - Math.Sqrt(1 - sinG * sinG)) + V * -sinG * 1.0 : 0;
        double zapas = P.Y - HMin - 1.4 * hWyrw;
        if (zapas < 0)
        {
            if (Etap == EtapWroga.Atak)
            {
                KoniecNalotu();
                odejscieKurs = Math.Atan2(Vw.X, -Vw.Z) + (los.Next(2) == 0 ? 1 : -1) * (0.6 + 0.4 * los.NextDouble());
            }
            var poz = new W3(Vw.X, 0, Vw.Z).Norm();
            cel = P + poz * 300 + new W3(0, 400, 0);
            chceStrzelac = false;
        }
        else if (P.Y < HMin + 80 || cel.Y < HMin) cel = new W3(cel.X, Math.Max(cel.Y, Math.Max(HMin + 40, P.Y + (P.Y < HMin + 80 ? 150 : 0))), cel.Z);
        var chce = (cel - P).Norm();
        double omega = 9.81 * nMax / Math.Max(60, V);
        var stary = Vw;
        double vNowa = V;
        double sinGam = Vw.Y / Math.Max(1, V);
        vNowa += (Math.Clamp(vZ, VMin, vmax) - V) * 0.08 * dt - 9.81 * sinGam * dt * 0.6;
        vNowa = Math.Clamp(vNowa, VMin * 0.9, VNe);
        Vw = Obroc(Vw, chce, omega * dt).Norm() * vNowa;
        // przechylenie z przyspieszenia poprzecznego (skręt skoordynowany)
        var acc = (Vw - stary) / dt + new W3(0, 9.81, 0);
        var fw = Vw.Norm();
        var bok = W3.Cross(fw, W3.Gora).Norm();   // w prawo
        double ab = W3.Dot(acc, bok), au = W3.Dot(acc, W3.Cross(bok, fw));
        double przeZ = Math.Atan2(ab, Math.Max(0.5, au));
        Prze += Math.Clamp(przeZ - Prze, -3.0 * dt, 3.0 * dt);
        P = P + Vw * dt;
        UstawQ(Prze, 1);

        // ---- ogień: nos na punkt wyprzedzenia (z błędem pilota), zasięg ≤ 600 m ----
        // drgania, ślizg, ocena wyprzedzenia; słabszy pilot rozrzuca bardziej, a ogień obrony psuje celowanie (bardziej nowicjuszowi)
        double sig = (SigmaCelowania * (1.37 - 0.6 * u) + 0.008 * Math.Abs(Prze)) * (1 + PresjaRozrzut * Math.Min(Presja, 1.5) * (1.2 - u));
        bladAz += -bladAz / 1.5 * dt + sig * Math.Sqrt(dt) * Gauss();
        bladEl += -bladEl / 1.5 * dt + sig * Math.Sqrt(dt) * Gauss();
        var doWyprz = (wyprz - P).Norm();
        double kat = Math.Acos(Math.Clamp(W3.Dot(doWyprz, Vw.Norm()), -1, 1));
        double zasieg = 420 + 230 * (1 - u);                     // weteran podchodzi bliżej, nowicjusz otwiera ogień z daleka
        if (chceStrzelac && Pilot && odl < zasieg && odl > 120 && kat < 0.035 && seria < SeriaMax * (0.8 + 0.4 * u))
        {
            Ogien = true;
            seria += dt;
            for (int i = 0; i < Lufy.Length; i++)
            {
                if (Amunicja[i] <= 0) continue;
                var (m, b) = Lufy[i];
                ulamek[i] += dt * Bronie.Kadencja(b);
                while (ulamek[i] >= 1 && Amunicja[i] > 0)
                {
                    ulamek[i] -= 1; Amunicja[i]--; nr[i]++;
                    var kier = Q.Obroc(KierLufy(bladAz, bladEl + 0.004));   // lufy lekko w górę (zbieżność ~250 m)
                    strzaly.Add((i, P + Q.Obroc(m) + kier * 1.0, Vw + kier * Bronie.V0(b), nr[i] % Bronie.CoSmuga(b) == 0));
                }
            }
        }
        else for (int i = 0; i < 4; i++) ulamek[i] = 0.9;

        if (Pali)
        {
            palenie += dt;
            // pożar zbiornika: w pierwszych sekundach może zgasnąć (ślizg, opadnięcie paliwa) — zostaje dym i ucieczka;
            // dłuższy pożar przepala dźwigar/zbiornik → spada (A6M bez osłon zbiorników, CO2 tylko w kadłubowym)
            if (palenie < 5 && los.NextDouble() < dt * 0.06) { Pali = false; palenie = 0; Wyciek = true; Silnik = Math.Max(Silnik, 0.5); if (Walczy) Etap = EtapWroga.Ucieczka; }
            else if (palenie > 7 && los.NextDouble() < dt / 8) { Etap = EtapWroga.Spada; czasSpadania = 0; }
        }
    }

    /// <summary>Koniec nalotu → odejście; kierunek, z którego dostał mocny ogień (smugi, trafienia), wybiera potem rzadziej.</summary>
    void KoniecNalotu()
    {
        Etap = EtapWroga.Odejscie; czasEtapu = 0; Ataki++;
        double kara = 0.18 * presjaNalotu + 0.08 * (Trafien - trafienPrzedNalotem);
        int a = (int)Atak;
        WagaAtaku[a] = Math.Max(0.25, WagaAtaku[a] * Math.Exp(-kara));
        for (int i = 0; i < WagaAtaku.Length; i++) if (i != a) WagaAtaku[i] = Math.Min(1, WagaAtaku[i] + 0.1);
        Nerwy += presjaNalotu;
        presjaNalotu = 0; trafienPrzedNalotem = Trafien;
    }

    static W3 KierLufy(double az, double el) => new(-Math.Sin(az) * Math.Cos(el), Math.Sin(el), -Math.Cos(az) * Math.Cos(el));

    /// <summary>Obraca wektor v w stronę kierunku d najwyżej o kąt maxKat [rad].</summary>
    static W3 Obroc(W3 v, W3 d, double maxKat)
    {
        var a = v.Norm(); d = d.Norm();
        double c = Math.Clamp(W3.Dot(a, d), -1, 1), kat = Math.Acos(c);
        if (kat <= maxKat || kat < 1e-6) return d * v.Dl;
        var os = W3.Cross(a, d);
        if (os.Dl < 1e-6) os = W3.Cross(a, W3.Gora).Dl > 1e-6 ? W3.Cross(a, W3.Gora) : W3.Prawo;
        return Kw.Os(os, maxKat).Obroc(v);
    }

    void UstawQ(double prze, double _)
    {
        var f = Vw.Norm();
        double kurs = Math.Atan2(f.X, -f.Z), poch = Math.Asin(Math.Clamp(f.Y, -1, 1));
        Q = Kw.ZKatow(kurs, poch, prze);
    }

    double Gauss()
    {
        double u = 1 - los.NextDouble(), v = los.NextDouble();
        return Math.Sqrt(-2 * Math.Log(u)) * Math.Cos(2 * Math.PI * v);
    }

    // ---------------- trafienia ----------------
    /// <summary>Odcinek lotu pocisku (świat) przecina bryłę? gdzie = punkt w układzie ciała.</summary>
    public bool Przecina(W3 a, W3 b, out W3 gdzie)
    {
        gdzie = default;
        if (!Jest) return false;
        var la = Q.OdwrocObroc(a - P); var lb = Q.OdwrocObroc(b - P);
        var ab = lb - la; double t = Math.Clamp(W3.Dot(-la, ab) / Math.Max(1e-9, ab.Dl2), 0, 1);
        if ((la + ab * t).Dl > 6.5) return false;
        int n = Math.Max(2, (int)Math.Ceiling(ab.Dl / 0.2));
        for (int i = 0; i <= n; i++)
        {
            var p = la + ab * ((double)i / n);
            if (Wewnatrz(p)) { gdzie = p; return true; }
        }
        return false;
    }

    /// <summary>Bryła A6M5 (układ ciała, środek ≈ krawędź natarcia przy kadłubie): kadłub, skrzydło, usterzenie.</summary>
    public static bool Wewnatrz(W3 p)
    {
        double x = Math.Abs(p.X), y = p.Y, z = p.Z;
        if (z > -3.2 && z < 5.9)
        {   // kadłub: Ø 1,2 przy silniku i kabinie, zwęża się do ogona
            double r = z < -2.6 ? 0.55 : z < 1.5 ? 0.62 : 0.62 - (z - 1.5) * 0.1;
            if (x * x + (y - 0.1) * (y - 0.1) < r * r || z > -0.6 && z < 1.4 && x < 0.35 && y > 0.4 && y < 1.05) return true;
        }
        if (x < 5.5 && Math.Abs(y + 0.25 - x * 0.04) < 0.15)
        {   // skrzydło: cięciwa 2,4 → 1,2 m
            double cw = 2.4 - x * 0.22, le = -0.9 + x * 0.12;
            if (z > le && z < le + cw) return true;
        }
        if (z > 4.8 && z < 6.2 && (x < 1.9 && Math.Abs(y - 0.25) < 0.1 || x < 0.1 && y > 0.2 && y < 1.6)) return true;
        return false;
    }

    /// <summary>Skutek trafienia (host) wg stref: silnik, zbiorniki skrzydłowe, konstrukcja skrzydła, kabina, ogon.
    /// Pas .50 ~1/3 zapalających; zbiornik bez osłon zapala się mniej więcej co 15.–20. trafienie zapalającym,
    /// więc pojedynczy pocisk rzadko kończy walkę — zwykle dopiero seria (kilkanaście–kilkadziesiąt trafień).</summary>
    public string? Trafiony(W3 g)
    {
        if (!Jest || Etap == EtapWroga.Spada) return null;
        Trafien++;
        Swist(0);
        double x = Math.Abs(g.X);
        int s = g.X < 0 ? 0 : 1;
        bool zapalajacy = los.NextDouble() < 0.33;
        string kto = Nr == 0 ? "Zero" : "Drugie Zero";
        void Uciekaj() { if (Walczy) Etap = EtapWroga.Ucieczka; }
        if (g.Z < -1.6 && x < 0.7)
        {   // silnik Sakae: cylindry, olej; zwykle dymi i traci moc, rzadko się zapala
            double przed = Silnik;
            Silnik = Math.Min(1, Silnik + 0.06 + 0.06 * los.NextDouble());
            if (!Pali && zapalajacy && los.NextDouble() < 0.05) { Pali = true; return $"{kto} — ogień w silniku!"; }
            if (przed < 0.5 && Silnik >= 0.5) { Uciekaj(); return $"{kto} dymi — trafiony w silnik, odchodzi!"; }
            if (Silnik >= 1 && przed < 1) { Uciekaj(); return $"{kto}: silnik stanął!"; }
            return null;
        }
        if (x > 0.6 && Math.Abs(g.Y) < 0.5)
        {   // skrzydło: zbiorniki do ~3,2 m od osi, dalej sama konstrukcja; dźwigar wytrzymuje dziesiątki przestrzeleń .50
            Skrzydlo[s] = Math.Min(1, Skrzydlo[s] + (x < 2.5 ? 0.025 : 0.04) * (0.6 + 0.8 * los.NextDouble()));
            if (Skrzydlo[s] >= 1) { Etap = EtapWroga.Spada; czasSpadania = 0; return $"{kto} traci skrzydło!"; }
            if (x < 3.2)
            {
                if (!Pali && zapalajacy && los.NextDouble() < 0.16) { Pali = true; return $"{kto} się pali!"; }
                if (!Wyciek && los.NextDouble() < 0.12) { Wyciek = true; Uciekaj(); return $"{kto} ciągnie paliwo, odchodzi!"; }
            }
            return null;
        }
        if (g.Z > -1.6 && g.Z < 1.4 && x < 0.65)
        {   // kabina (pilot bez opancerzenia w A6M5) i zbiornik kadłubowy przed nim
            if (g.Y > 0.3 && g.Z > -0.4 && los.NextDouble() < 0.07)
            {
                if (los.NextDouble() < 0.5) { Pilot = false; Etap = EtapWroga.Spada; czasSpadania = 0; return $"{kto} — pilot trafiony, spada!"; }
                RannyPilot = 1; Uciekaj(); return $"{kto} — pilot ranny, odchodzi!";
            }
            if (g.Y <= 0.3 && !Pali && zapalajacy && los.NextDouble() < 0.12) { Pali = true; return $"{kto} się pali!"; }
            return null;
        }
        if (g.Z > 4.6)
        {   // usterzenie: po wielu trafieniach traci sterowność
            Skrzydlo[s] = Math.Min(1, Skrzydlo[s] + 0.01);
        }
        return null;
    }

    /// <summary>Do telemetrii: bit 0 dymi (silnik ≥ 0,5), 1 pali się, 2 spada, 3 strzela, 4 ciągnie paliwo.</summary>
    public int Flagi() => (Silnik >= 0.5 ? 1 : 0) | (Wyciek ? 16 : 0) | (Pali ? 2 : 0) | (Etap == EtapWroga.Spada ? 4 : 0) | (Ogien ? 8 : 0);
}
