// Awarie z katalogu (docs/KATALOG_AWARII.md, sekcja F), liczone u hosta razem z resztą instalacji (bez Godota).
// Źródło procedur: AN 01-35ED-1 (rozdz. I p. 3, rozdz. IV p. 2–4): gaśnice ręczne CO₂ (bombardier, mechanik, przejście 5 lb,
// kadłub tylny), rozcieńczanie oparów CO₂ w przedziałach zbiorników (rys. 40), ręczna korba klap na grodzi 20 (rys. 41),
// awaryjny zrzut paliwa (rys. 42), awaryjna ręczna pompa paliwa (rys. 29), zęza z zaworem wyboru i pompą ręczną,
// 5 przedziałów wodoszczelnych, klapy do 108 kt. Wszystkie tempa i progi (gal/min, L/s, g, czasy) to założenia gry (C).
using System;

namespace Mariner.Sim;

public partial class Systemy
{
    // ---- pożary ----
    public readonly double[] PozarSilnika = new double[2];   // 0..1
    /// <summary>Ślady pożaru na osłonie i gondoli, 0..1: rosną, dopóki się pali, zostają po ugaszeniu do naprawy (F8, nowa misja). Tylko wygląd.</summary>
    public readonly double[] Osmolenie = new double[2];
    readonly double[] pozarPelnyCzas = new double[2];
    // Gaszenie silnika (2026-12-27, user: „wystarczy odciąć paliwo i gaśnie w 2 s”). Zawór OFF zatrzymuje dopływ, ale dopala się paliwo z przewodów
    // i olej, który pompuje obracające się śmigło. AN 01-35ED-1 (IV-4): śmigło w chorągiewkę, paliwo odciąć, osłony zamknąć; iskrowniki dopiero, gdy
    // śmigło stanie. Osobnej procedury pożaru silnika ani gaśnic w gondolach instrukcja nie podaje. Wszystkie liczby niżej są ZGADNIĘTE.
    public const double PozarResztka = 12;         // s: tyle ogień nie słabnie po odcięciu, bo dopala się paliwo z przewodów
    public const double PozarSamGasnie = 300;      // s: 100 % → 0 przy samym zaworze OFF (śmigło wiatrakuje, osłony otwarte, do 120 kt)
    public const double PozarSmigloStoi = 3;       // × szybciej, gdy śmigło stoi (nie pompuje oleju)
    public const double PozarOslony = 1.5;         // × szybciej przy zamkniętych osłonach (mniej powietrza)
    public const double PozarOlej = 0.6;           // × wolniej, gdy z trafionego silnika cieknie olej i śmigło go pompuje
    public const double PozarNiszczy = 0.85;       // od takiego ognia liczy się czas do przepalenia łoża silnika i dźwigara
    readonly double[] pozarResztka = new double[2]; // s dopalania, które zostało po odcięciu
    readonly bool[] pozarOdciety = new bool[2];
    /// <summary>Śmigło (prawie) stoi: chorągiewka, zatarcie albo urwany silnik — pompa oleju nie karmi ognia.</summary>
    public static bool SmigloStoi(Samolot s, int i) => s.SilnikUrwany[i] || s.Silniki[i].ObrotySilnika < 300;
    /// <summary>Czego jeszcze brakuje, żeby ogień szybko zgasł (po odcięciu paliwa); pusty tekst = wszystko zrobione.</summary>
    public string PozarBrakuje(Samolot s, int i)
    {
        bool smiglo = !SmigloStoi(s, i) && !K.Wl(i_(i == 0 ? "CHOR_L" : "CHOR_P")), oslony = Oslony[i] >= 0.2 && Pz(i == 0 ? "FE_OSLONY_L" : "FE_OSLONY_P") != 0;
        return smiglo && oslony ? "śmigło w chorągiewkę (pilot), osłony CLOSE (mechanik)" : smiglo ? "śmigło w chorągiewkę (pilot)" : oslony ? "osłony CLOSE (mechanik)" : "";
    }
    public double PozarKadluba;                               // 0..1
    public int PozarMiejsce = -1;                             // indeks w MiejscaPozaru
    public bool ZrzutTrwa;                                    // do efektów (smuga paliwa)
    double pozarKadPelnyCzas;
    // pali się tylko to, co naprawdę może stanąć w ogniu: sprzęt pod napięciem albo przewód z paliwem (user 2026-12-26: „nie w losowych miejscach”)
    public static readonly string[] MiejscaPozaru = { "tablica elektryczna mechanika", "nadajnik GO-9", "przewód paliwa lewego silnika", "główna wiązka kabli w tylnym kadłubie", "przewód paliwa prawego silnika", "radar", "zbiornik paliwa pod podłogą" };
    // model (x w prawo, h nad stępką, s od nosa) — punkt, który trzeba „gasić” (element OGIEN)
    public static readonly double[][] PozycjePozaru = { new[] { 0.58, 2.95, 6.90 }, new[] { 0.65, 2.85, 5.67 }, new[] { -1.15, 2.20, 7.50 }, new[] { 1.10, 1.60, 12.60 }, new[] { 0.38, 2.00, 7.50 }, new[] { -0.45, 3.10, 4.50 }, new[] { 0.0, 1.05, 8.90 } };
    // gdzie staje bot z gaśnicą: krok od ognia, nie w nim (te same miejsca co wyżej)
    public static readonly W3[] StanowiskaGaszenia = { new(0.58, 2.95, 6.10), new(-0.05, 2.85, 5.70), new(-0.10, 2.20, 7.45), new(0.25, 1.60, 12.90), new(-0.70, 2.00, 7.45), new(0.25, 3.10, 4.70), new(-0.05, 1.05, 7.95) };
    public static readonly string[] NazwyGasnic = { "przedział bombardiera", "stanowisko mechanika", "przejście przy pokładzie lotniczym (5 lb)", "kadłub tylny przy wieżyczce" };
    // uchwyty gaśnic w modelu (x, h, s) — tu bot-mechanik po nie idzie; te same miejsca co w Gra/KokpitAwarie.cs (PozGasnic)
    public static readonly W3[] PozycjeGasnic = { new(0.60, 1.35, 2.76), new(1.055, 2.55, 6.30), new(0.03, 1.45, 5.755), new(0.36, 1.85, 12.12) };
    public static readonly double[] PojemnoscGasnic = { 12, 12, 25, 12 };   // s gaszenia (2 lb CO₂ ≈ 12 s, 5 lb ≈ 25 s)
    public readonly double[] Gasnice = { 12, 12, 25, 12 };
    double czasZwarcia0, czasZwarcia1;

    // ---- woda w kadłubie: 5 przedziałów wodoszczelnych (AN) ----
    public static readonly double[] PrzedzialS = { 0, 2.85, 7.10, 12.03, 16.16, 22.0 };
    public static readonly string[] NazwyPrzedzialow = { "dziobowy", "kabina i pokład lotniczy", "środkowy (zbiorniki)", "tylny", "ogonowy" };
    public readonly double[] Woda = new double[5];            // m³
    public readonly double[] Przeciek = new double[5];        // L/s przy zanurzonym kadłubie
    public int PrzeciekMiejsce = -1;                          // przedział z aktywnym przeciekiem (do uszczelniania)
    double uszczelnianie;                                     // postęp przy PrzeciekMiejsce, 0..1
    readonly double[] zalatane = new double[5];               // L/s, które cieknie jeszcze po uszczelnieniu; więcej = nowa dziura
    public double Uszczelnienie => NajwiekszaDziura() < 0 ? 1 : 0;   // 1 = wszystkie przecieki uszczelnione (omówienie po misji)

    /// <summary>Przedział z największym nieuszczelnionym przeciekiem; −1 = nie ma.</summary>
    int NajwiekszaDziura()
    {
        int b = -1;
        for (int k = 0; k < 5; k++) if (Przeciek[k] > zalatane[k] + 1e-9 && (b < 0 || Przeciek[k] > Przeciek[b])) b = k;
        return b;
    }
    double balastMasa; W3 balastMoment;                        // ile masy i momentu dodaliśmy do Samolotu (woda, lód, zmiana paliwa)
    int inicjacje = -1; double paliwoBaza;
    /// <summary>Ręczna pompa zęzowa, L/s: 120 ruchów/min (AN II-3i) po 2 L (C). Przy 1,3 L/s tona wody schodziła 13 minut.</summary>
    public const double PompaZezyLs = 4;
    public const double WodaSucho = 0.005;                    // m³, poniżej pompa ciągnie powietrze

    /// <summary>Opis pod celownikiem zaworu i pompy zęzowej: ile wody jest w wybranym przedziale i gdzie jeszcze.</summary>
    public static string OpisZezy(int zawor, Func<int, double> woda)
    {
        string t = zawor <= 0 ? "OFF" : $"{zawor} {NazwyPrzedzialow[zawor - 1]}: {(woda(zawor - 1) > WodaSucho ? $"{woda(zawor - 1) * 1000:F0} L wody" : "sucho")}";
        for (int k = 0; k < 5; k++) if (k != zawor - 1 && woda(k) > WodaSucho) t += $"  ·  {k + 1} {NazwyPrzedzialow[k]}: {woda(k) * 1000:F0} L";
        return t;
    }

    /// <summary>Dlaczego ręczna pompa paliwa nie tłoczy; null = tłoczy.</summary>
    string? BrakPompyPaliwa()
    {
        int zk = Pz("FE_PAL_KADL") > 0 ? 1 + Pz("FE_PAL_KADL") : -1;
        if (Pz("FE_PAL_KRZYZ") != 1) return "nie tłoczy — mechanik musi przestawić zawór krzyżowy na CROSSOVER.";
        if (zk < 0) return "nie ma skąd ciągnąć — mechanik musi wybrać zbiornik kadłubowy.";
        if (ZbiornikGal[zk] <= 0.01) return "wybrany zbiornik kadłubowy pusty.";
        int cel = ZbiornikGal[0] <= ZbiornikGal[1] ? 0 : 1;
        return ZbiornikGal[cel] >= PojemnoscGal[cel] - 0.01 ? "zbiorniki w skrzydłach pełne." : null;
    }

    /// <summary>Głębokość wody nad stopami (stacja s, stopy na wysokości h), m; poziom jak rysowany w Gra/KokpitAwarie.cs.</summary>
    public static double GlebokoscWody(double s, double h, Func<int, double> woda)
    {
        int k = 0; while (k < 4 && s > PrzedzialS[k + 1]) k++;
        double v = woda(k);
        return v > 0.02 ? Math.Max(0, 0.25 + v / ((PrzedzialS[k + 1] - PrzedzialS[k]) * 1.6) - h) : 0;
    }
    /// <summary>Brodzenie: do kostek bez zmian, po pas (0,9 m) i głębiej 0,35 prędkości (C).</summary>
    public static double ChodWWodzie(double glebokosc) => 1 - 0.65 * Math.Clamp((glebokosc - 0.15) / 0.75, 0, 1);

    public static double PojemnoscPrzedzialu(int k) => (PrzedzialS[k + 1] - PrzedzialS[k]) * 1.9 * (k == 4 ? 0.8 : 1.4);
    public static readonly double[] PozycjePrzeciekow = { 0.0, 1.0, 1.4, 0.0, 1.0, 4.5, 0.0, 1.1, 9.9, 0.0, 1.1, 14.1, 0.0, 1.2, 18.5 };   // x, h, s po kolei

    // ---- pozostałe ----
    public double KlapyNadPredkosc;
    public int RadarUsterka;                                  // 0 sprawny, 1 nie nadaje (restart), 2 słaby magnetron (zasięg 50 %)
    double radarWylCzas;
    public double RadarJakosc => RadarUsterka == 2 ? 0.5 : 1;
    public int OdbiornikZepsuty = -1;                         // RAX 0..2
    public int LampyZapasowe = 3;
    double lampaGrzanie, wymianaLampy;
    public double OlejApZapas = 1;
    public double LodPlatowca, LodSmigiel, ChmuraCzas, ChmuraLos = 60;
    public int WodaStrona;                                    // silnik z wodą w paliwie
    double wodaSpust, wodaDip, wodaDoDip = 5;
    public double ZrzuconoGal;

    /// <summary>Awarie, które nie losują się same (tylko z warunków).</summary>
    /// <summary>Pożary bez trafienia (samozapłon silnika, zwarcie, opary, zrzut paliwa, nagrzewnica, losowanie z katalogu) są wyłączone (user 2026-12-25: „nie da się ugasić, wyłącz losowe pożary”). Pożary od ostrzału zostają.</summary>
    public static bool LosowePozary = false;
    static bool TylkoZWarunkow(Awaria a) => a is Awaria.KlapyUszkodzone or Awaria.PrzeciekKadluba
        || a is Awaria.PozarZbiornikaL or Awaria.PozarZbiornikaP || !LosowePozary && a is Awaria.PozarSilnikaL or Awaria.PozarSilnikaP or Awaria.PozarKadluba;

    void WywolajF(Awaria a, Samolot s)
    {
        switch (a)
        {
            case Awaria.PozarSilnikaL: PozarSilnika[0] = Math.Max(PozarSilnika[0], 0.15); pozarResztka[0] = PozarResztka; Meldunki.Add("POŻAR LEWEGO SILNIKA! Paliwo odciąć, chorągiewka, osłony zamknąć! (gaśnicą ręczną silnika nie ugasisz)"); break;
            case Awaria.PozarSilnikaP: PozarSilnika[1] = Math.Max(PozarSilnika[1], 0.15); pozarResztka[1] = PozarResztka; Meldunki.Add("POŻAR PRAWEGO SILNIKA! Paliwo odciąć, chorągiewka, osłony zamknąć! (gaśnicą ręczną silnika nie ugasisz)"); break;
            case Awaria.PozarKadluba: if (PozarMiejsce < 0) ZapalKadlub(LosowyZrodlowy()); break;
            case Awaria.PozarZbiornikaL or Awaria.PozarZbiornikaP:   // próba (--awaria=): dziura i ogień naraz
                int kz = a == Awaria.PozarZbiornikaL ? 0 : 1;
                dziury[kz].Add((0.1, WZbiornik(RodzajBroni.Dzialko20).Wyciek, false)); ZapalZbiornik(kz); break;
            case Awaria.KlapyUszkodzone: K.Ustaw(i_("BEZP_KLAPY"), 0); Meldunki.Add($"Klapy uszkodzone przy {s.IasKt:F0} kt — zaklinowane na {s.KlapyKat * 100:F0}%!"); break;
            case Awaria.PrzeciekKadluba: if (PrzeciekMiejsce < 0) Przebij(1, 6); break;
            case Awaria.LampaNadajnika: Meldunki.Add("Radio: nadajnik GO-9 nie daje prądu anteny — spaliła się lampa. Wymienić z zapasu (nadajnik OFF)."); break;
            case Awaria.OdbiornikRadia: OdbiornikZepsuty = los.Next(3); Meldunki.Add($"Radio: odbiornik {Radio.Odbiorniki[OdbiornikZepsuty]} zamilkł — lampa. Drugi odbiornik albo wymiana z zapasu."); break;
            case Awaria.Radar: RadarUsterka = 1; Meldunki.Add("Radar: obraz zgasł, nadajnik nie pracuje. Wyłączyć zasilanie, odczekać minutę, włączyć ponownie."); break;
            case Awaria.OlejAutopilota: OlejApZapas = Math.Min(OlejApZapas, 0.999); break;
            case Awaria.SzybaPeknieta: Meldunki.Add("Pękła szyba w kabinie pilotów — gwiżdże, ciągnie zimnem."); break;
            case Awaria.WodaWPaliwie: WodaStrona = los.Next(2); wodaSpust = 0; break;
        }
    }

    // ---- uderzenie w wodę (zniszczenia bez naprawy w locie) ----
    public readonly bool[] SilnikZniszczony = new bool[2];   // śmigło uderzyło w wodę albo silnik zalany
    public bool KadlubRozbity;                               // dno rozbite: woda wlewa się wszystkimi przedziałami
    public const double GPekniecieDna = 3.2;                 // g dna (Samolot.GDnaKadluba), przy którym pęka dno w jednym przedziale
    public const double GRozbiciaKadluba = 5.0;              // g dna, przy którym pęka całe dno
    public const double OpadaniePekniecia = 3.5;             // m/s opadania przy przyziemieniu, przy którym pęka dno
    public double OpadanieKontaktu;                          // opadanie w chwili przyziemienia po locie (m/s), 0 = brak
    /// <summary>Wstrząs całego samolotu od uderzenia w wodę, rafę albo brzeg: szczyt w g, 0 = nic. Gra (host) zabiera i rani załogę (Rany.cs).</summary>
    public double UderzenieZalogi;
    double szczytDna;
    double czasWPowietrzu; bool bylNaWodzie = true, bylNaMieliznie;

    void NaprawF(Samolot s)
    {
        ZbiornikiOdNowa();
        Array.Clear(skrzydloStracone); Array.Clear(silnikStracony); Array.Clear(gondolaStracona); Array.Clear(ubytekSilnika); Array.Clear(ubytekGondoli); Array.Clear(SilnikZniszczony); KadlubRozbity = false; OslabienieDnaOdNowa();
        Array.Clear(PozarSilnika); Array.Clear(Osmolenie); Array.Clear(pozarPelnyCzas); Array.Clear(pozarResztka); Array.Clear(pozarOdciety); PozarKadluba = 0; PozarMiejsce = -1; pozarKadPelnyCzas = 0;
        for (int i = 0; i < 4; i++) Gasnice[i] = PojemnoscGasnic[i];
        Array.Clear(Woda); Array.Clear(Przeciek); Array.Clear(zalatane); PrzeciekMiejsce = -1; uszczelnianie = 0;
        inicjacje = -1;
        KlapyNadPredkosc = 0; RadarUsterka = 0; RadarPrzestrzelony = false; RozbiteZegary = 0; OdbiornikZepsuty = -1; LampyZapasowe = 3; lampaGrzanie = 0;
        OlejApZapas = 1; LodPlatowca = LodSmigiel = ChmuraCzas = 0; ZrzuconoGal = 0; czasZwarcia0 = czasZwarcia1 = 0;
    }

    /// <summary>Ktoś ma gaśnicę w ręku (zdjętą z uchwytu, niepustą).</summary>
    bool GasnicaWReku() { for (int k = 0; k < 4; k++) if (K.Wl(i_($"GASNICA_{k + 1}")) && Gasnice[k] > 0) return true; return false; }

    static int SilnikPrzewodu(int miejsce) => miejsce switch { 2 => 0, 4 => 1, _ => -1 };
    /// <summary>Czy to urządzenie ma teraz czym się palić: napięcie na nim albo paliwo w przewodzie.</summary>
    public bool ZrodloOgnia(int miejsce)
    {
        if (miejsce == MiejsceZbiornik) return KadlubCieknie();
        int sil = SilnikPrzewodu(miejsce);
        if (sil >= 0) return K.Poz(i_(sil == 0 ? "FE_PAL_SIL_L" : "FE_PAL_SIL_P")) != 0 && ZrodloSilnika(sil) >= 0;
        return Napiecie > 18 && miejsce switch { 1 => Go9Grzanie > 0.05, 5 => K.Wl(i_("RADAR_ZAS")) && K.Wl(i_("FE_SZ_RADAR")), _ => true };
    }
    int LosowyZrodlowy()
    {
        int n = 0, w = 0;
        for (int m = 0; m < MiejscaPozaru.Length; m++) if (ZrodloOgnia(m) && los.Next(++n) == 0) w = m;
        return w;
    }

    public void ZapalKadlub(int miejsce)
    {
        if (PozarMiejsce >= 0) { PozarKadluba = Math.Max(PozarKadluba, 0.3); return; }
        PozarMiejsce = miejsce; PozarKadluba = 0.15; pozarKadPelnyCzas = 0;
        Awarie.Add(Awaria.PozarKadluba);
        Meldunki.Add($"POŻAR W KADŁUBIE — {MiejscaPozaru[miejsce]}! Gaśnica!");
    }

    readonly bool[] skrzydloStracone = new bool[2], silnikStracony = new bool[2], gondolaStracona = new bool[2];
    /// <summary>Odpadł silnik, gondola albo całe skrzydło: znika to, co w nich było (praca silnika, pożar, wycieki, paliwo skrzydła, uzbrojenie).</summary>
    void StrataSkrzydla(Samolot s)
    {
        for (int i = 0; i < 2; i++)
        {
            if (s.SilnikUrwany[i] && !silnikStracony[i])
            {
                silnikStracony[i] = SilnikZniszczony[i] = true;
                s.Silniki[i].Zatarty = true; Dziala[i] = false; Zuzycie[i] = 1; Rozruch[i] = 0;
                Awarie.Remove(i == 0 ? Awaria.WyciekOlejuL : Awaria.WyciekOlejuP);
                Meldunki.Add($"Mechanik: nie ma {(i == 0 ? "lewego" : "prawego")} silnika! Zawór paliwa tej strony OFF.");
            }
            if (s.GondolaUrwana[i] && !gondolaStracona[i])
            {
                gondolaStracona[i] = true; PozarSilnika[i] = 0;
                Awarie.Remove(i == 0 ? Awaria.PozarSilnikaL : Awaria.PozarSilnikaP);
                bool ladunek = BombaJest[i] || BombaJest[i + 2] || Torpedy[i].Stan == 1;
                BombyPrzepadly(i, s); TorpedaPrzepadla(i, s);
                if (ladunek) Meldunki.Add($"Ładunek {(i == 0 ? "lewej" : "prawej")} komory przepadł razem z gondolą.");
            }
            if (!s.UrwaneCale[i] || skrzydloStracone[i]) continue;
            skrzydloStracone[i] = true;
            ZbiornikPrzepadl(i);
            ZbiornikGal[i] = 0; s.MasaPaliwaKg = SumaPaliwaKg;
        }
    }

    void Przebij(int przedzial, double lps)
    {
        Przeciek[przedzial] = Math.Max(Przeciek[przedzial], lps);
        if (PrzeciekMiejsce < 0) { PrzeciekMiejsce = przedzial; uszczelnianie = 0; }
        Awarie.Add(Awaria.PrzeciekKadluba);
        Meldunki.Add($"Woda w kadłubie! Przeciek w przedziale {NazwyPrzedzialow[przedzial]} (ok. {lps:F0} L/s). Uszczelnić, pompa zęzowa (pod tablicą mechanika, za schodkami)!");
    }

    /// <summary>
    /// Silnik ginie, gdy śmigło kręcąc się wejdzie w wodę (końce łopat ≥ 0,3 m pod powierzchnią) albo gdy piasta
    /// (wlot powietrza, gaźnik) znajdzie się pod wodą. Wał staje (Zatarty) i silnika nie da się już uruchomić.
    /// Przy normalnym wodowaniu i kołysaniu końce łopat są ok. 2 m nad wodą.
    /// </summary>
    void UderzenieWSilniki(Samolot s)
    {
        for (int i = 0; i < 2; i++)
        {
            if (s.SilnikUrwany[i]) continue;
            var sil = s.Silniki[i];
            var piasta = s.Poz + s.Q.Obroc(s.PozSmigiel[i]);
            double gl = Ocean.Wysokosc(piasta.X, piasta.Z, s.Czas) - piasta.Y;   // > 0: piasta pod wodą
            // piasta pod wodą przy dużej prędkości: woda wyrywa silnik, a przy zderzeniu całą gondolę (progi zgadnięte: ok. 80 i 120 kt)
            if (gl > 0 && s.V.Dl > 41) { s.UrwijSilnik(i, s.V.Dl > 62); continue; }
            if (SilnikZniszczony[i]) continue;
            string co = gl > 0 ? "zalany wodą" : sil.ObrotySilnika > 200 && gl > -(sil.R - 0.3) ? "śmigło uderzyło w wodę" : "";
            if (co == "") continue;
            SilnikZniszczony[i] = true;
            sil.Zatarty = true; Dziala[i] = false; Zuzycie[i] = 1;
            Meldunki.Add($"{(i == 0 ? "Lewy" : "Prawy")} silnik: {co} — zniszczony, nie ruszy.");
        }
    }

    /// <summary>Dodatkowa masa (woda, lód) z jej momentem względem środka masy modelu — bez kumulowania błędów.</summary>
    void UstawBalast(Samolot s, double masa, W3 moment)
    {
        if (s.Inicjacje != inicjacje) { inicjacje = s.Inicjacje; balastMasa = 0; balastMoment = W3.Zero; paliwoBaza = s.MasaPaliwaKg; }
        double baza = s.Masa - balastMasa;
        var przesBaza = (s.PrzesuniecieMasy * s.Masa - balastMoment) / Math.Max(1, baza);
        s.Masa = baza + masa;
        s.PrzesuniecieMasy = (przesBaza * baza + moment) / s.Masa;
        balastMasa = masa; balastMoment = moment;
    }

    /// <summary>Krok awarii z katalogu: wywoływany w Systemy.Krok po paliwie, przed autopilotem.</summary>
    void AwarieF(double dt, Samolot s, bool prad, double tPowC)
    {
        bool wLocie = !s.NaWodzie;
        // ---------------- pożar silnika ----------------
        for (int i = 0; i < 2; i++)
        {
            string S = i == 0 ? "L" : "P", st = i == 0 ? "lewego" : "prawego";
            if (PozarSilnika[i] <= 0)
            {   // samozapłon: przegrzanie głowic albo zatarcie (Zuzycie dochodzi do 1)
                if (LosowePozary && Dziala[i] && TempGlowic[i] > 290 && los.NextDouble() < dt * 0.004) Wywolaj(i == 0 ? Awaria.PozarSilnikaL : Awaria.PozarSilnikaP, s);
                continue;
            }
            Osmolenie[i] = Math.Min(1, Osmolenie[i] + dt * (0.005 + 0.02 * PozarSilnika[i]));   // zgadnięte: pół minuty małego ognia ok. 0,25, pełne po ok. 1,5 min
            // pożar karmi paliwo pod ciśnieniem (zawór silnika otwarty); po odcięciu dopala się reszta i olej
            int zr = ZrodloSilnika(i);
            bool karmiony = zr >= 0 && ZbiornikGal[zr] > 0.5;
            if (karmiony) { PozarSilnika[i] = Math.Min(1, PozarSilnika[i] + dt / 150); pozarResztka[i] = PozarResztka; pozarOdciety[i] = false; }
            else if (pozarResztka[i] > 0)
            {
                pozarResztka[i] -= dt;
                if (!pozarOdciety[i])
                {
                    pozarOdciety[i] = true;
                    string brak = PozarBrakuje(s, i);
                    Meldunki.Add($"Paliwo {st} silnika odcięte, dopala się reszta i olej." + (brak == "" ? "" : $" Żeby zgasło szybciej: {brak}."));
                }
            }
            else
            {   // pęd powietrza zdmuchuje: ponad 120 kt do 1,75 × (210 kt, nurkowanie)
                bool stoi = SmigloStoi(s, i), olej = Awarie.Contains(i == 0 ? Awaria.WyciekOlejuL : Awaria.WyciekOlejuP);
                double tempo = (stoi ? PozarSmigloStoi : olej ? PozarOlej : 1) * (Oslony[i] < 0.2 ? PozarOslony : 1) * (1 + Math.Clamp((s.IasKt - 120) / 120, 0, 0.75));
                PozarSilnika[i] = Math.Max(0, PozarSilnika[i] - dt / PozarSamGasnie * tempo);
            }
            TempGlowic[i] = Math.Max(TempGlowic[i], 150 + 250 * PozarSilnika[i]);
            if (PozarSilnika[i] > 0.5 && Dziala[i]) Zuzycie[i] += dt / 150;
            if (PozarSilnika[i] >= PozarNiszczy) pozarPelnyCzas[i] += dt; else pozarPelnyCzas[i] = Math.Max(0, pozarPelnyCzas[i] - dt);
            if (pozarPelnyCzas[i] > 35 && !s.SilnikUrwany[i]) { s.UrwijSilnik(i); Meldunki.Add($"Pożar przepalił łoże — {(i == 0 ? "lewy" : "prawy")} silnik odpadł! Gondola dalej się pali."); }
            if (pozarPelnyCzas[i] > 60 && !s.UrwaneCale[i]) { s.Urwij(i, true); Meldunki.Add($"Pożar przepalił dźwigar — całe {(i == 0 ? "lewe" : "prawe")} skrzydło odpadło!"); }   // silnik wisi przy kadłubie, więc przepala się nasada
            if (PozarSilnika[i] <= 0) { Awarie.Remove(i == 0 ? Awaria.PozarSilnikaL : Awaria.PozarSilnikaP); Meldunki.Add($"Pożar {st} silnika ugaszony."); }
            else
            {
                if (PozarMiejsce < 0 && GasnicaWReku()) Melduj("gasnica_silnik", "Gaśnicą ręczną nie ugasisz silnika — gondola jest na skrzydle, poza zasięgiem. Zawór paliwa OFF, śmigło w chorągiewkę, osłony CLOSE; resztę zdmuchnie pęd powietrza.", 20);
                Melduj($"pozar{i}", $"Pali się {(i == 0 ? "lewy" : "prawy")} silnik ({PozarSilnika[i] * 100:F0}%)!{(karmiony ? " Paliwo wciąż idzie — zawór OFF!" : PozarBrakuje(s, i) is { Length: > 0 } co ? $" Dopala się olej: {co}." : " Ogień słabnie.")}", 20);
            }
        }

        // ---------------- pożar w kadłubie ----------------
        // zwarcie prądnicy (AN: przy zwarciu wyłączyć wzbudzenie, inaczej pożar): awaria prądnicy przy polu ON przez 90 s
        czasZwarcia0 = Awarie.Contains(Awaria.PradnicaL) && W("FE_GEN_L") && s.Silniki[0].ObrotySilnika > 1300 ? czasZwarcia0 + dt : 0;
        czasZwarcia1 = Awarie.Contains(Awaria.PradnicaP) && W("FE_GEN_P") && s.Silniki[1].ObrotySilnika > 1300 ? czasZwarcia1 + dt : 0;
        if (czasZwarcia0 > 60 || czasZwarcia1 > 60) Melduj("zwarcie", "Mechanik: czuć spaleniznę od tablicy — zwarcie w prądnicy? Wzbudzenie OFF!", 30);
        if (LosowePozary && (czasZwarcia0 > 90 || czasZwarcia1 > 90) && PozarMiejsce < 0) ZapalKadlub(0);
        // opary paliwa: wyciek ze zbiornika kadłubowego bez CO₂ (rączka rys. 40) — iskra w przedziale zbiorników
        bool co2 = Co2Kadlub > 0.5;
        if (LosowePozary && Awarie.Contains(Awaria.WyciekPaliwa) && !co2 && PozarMiejsce < 0 && los.NextDouble() < dt / 900) ZapalKadlub(los.Next(2) == 0 ? 2 : 4);
        // zrzut paliwa przy nadawaniu (AN: przed zrzutem wyłączyć radio i zasilanie wieżyczki ogonowej)
        bool zrzut = prad && (W("FE_ZRZUT_SR") && ZbiornikGal[3] > 0.5 || W("FE_ZRZUT_TYL") && ZbiornikGal[4] > 0.5);
        ZrzutTrwa = zrzut;
        if (LosowePozary && zrzut && (RadioKlucz || Go9Wysokie > 0.5) && PozarMiejsce < 0 && los.NextDouble() < dt / 40) ZapalKadlub(3);
        if (PozarMiejsce >= 0)
        {
            bool gasi = K.Wl(i_("OGIEN"));
            // odcięte źródło (prąd, zawór paliwa) albo CO₂ przy paliwie: ogień rośnie dwa razy wolniej, ale sam nie gaśnie
            bool zbiornik = PozarMiejsce == MiejsceZbiornik, paliwo = zbiornik || SilnikPrzewodu(PozarMiejsce) >= 0, tlumiony = !ZrodloOgnia(PozarMiejsce) || paliwo && co2;
            int g = -1;
            for (int k = 0; k < 4; k++) if (K.Wl(i_($"GASNICA_{k + 1}")) && Gasnice[k] > 0) { g = k; break; }
            if (gasi && g >= 0)
            {
                Gasnice[g] = Math.Max(0, Gasnice[g] - dt);
                PozarKadluba = Math.Max(0, PozarKadluba - dt / 7);
                if (Gasnice[g] <= 0) Meldunki.Add($"Gaśnica ({NazwyGasnic[g]}) pusta!");
            }
            else if (gasi) Melduj("gasnica_brak", "Bez gaśnicy w ręku nie ugasisz — gaśnice: bombardier, mechanik, przejście, kadłub tylny.", 8);
            else PozarKadluba = Math.Min(1, PozarKadluba + dt / (tlumiony ? 360 : 180));
            if (PozarKadluba >= 0.6) pozarKadPelnyCzas += dt; else pozarKadPelnyCzas = Math.Max(0, pozarKadPelnyCzas - dt * 0.5);
            if (pozarKadPelnyCzas > 30)
            {   // ogień niszczy sprzęt w swoim przedziale
                if (PozarMiejsce == 0 && !Awarie.Contains(Awaria.Przetwornica)) { Wywolaj(Awaria.Przetwornica, s); Meldunki.Add("Ogień przepalił przewody przetwornicy!"); }
                if (PozarMiejsce == 1 && !Awarie.Contains(Awaria.LampaNadajnika)) { Wywolaj(Awaria.LampaNadajnika, s); Wywolaj(Awaria.OdbiornikRadia, s); }
                if (PozarMiejsce == 5 && !Awarie.Contains(Awaria.Radar)) Wywolaj(Awaria.Radar, s);
            }
            if (paliwo && pozarKadPelnyCzas > (tlumiony ? 240 : 90) && !s.UrwaneCale[0] && !s.UrwaneCale[1])
            {
                Meldunki.Add("Opary w przedziale zbiorników wybuchły!");
                s.Urwij(los.Next(2), true);   // zbiorniki są w kadłubie między skrzydłami
                pozarKadPelnyCzas = -1e9;
            }
            if (PozarKadluba <= 0)
            {
                Meldunki.Add($"Pożar ugaszony ({MiejscaPozaru[PozarMiejsce]}).");
                PozarMiejsce = -1; pozarKadPelnyCzas = 0; Awarie.Remove(Awaria.PozarKadluba);
            }
            else Melduj("pozarkad", $"Ogień: {MiejscaPozaru[PozarMiejsce]} ({PozarKadluba * 100:F0}%)." + (tlumiony ? "" : zbiornik ? " CO₂ do zbiorników przydusi ogień (rączka u mechanika)." : paliwo ? " Zawór paliwa tego silnika OFF przydusi ogień." : ""), 25);
        }

        // ---------------- zrzut paliwa (rys. 42) ----------------
        if (prad)
        {
            double r = 40.0 / 60 * dt;   // gal/s na zbiornik: dwie pompy po 40 gal/min (AN 01-35EE-1, s. 2 i 59)
            if (W("FE_ZRZUT_SR")) { double z = Math.Min(r, ZbiornikGal[3]); ZbiornikGal[3] -= z; ZrzuconoGal += z; }
            if (W("FE_ZRZUT_TYL")) { double z = Math.Min(r, ZbiornikGal[4]); ZbiornikGal[4] -= z; ZrzuconoGal += z; }
            if (zrzut) Melduj("zrzut", $"Mechanik: zrzut paliwa trwa — zrzucono {ZrzuconoGal:F0} gal ({ZrzuconoGal * KgNaGal:F0} kg).", 30);
        }

        // ---------------- awaryjna ręczna pompa paliwa (rys. 29): CROSSOVER, z kadłuba do skrzydeł ----------------
        if (K.Wl(i_("POMPA_PAL_RECZNA")) && BrakPompyPaliwa() is { } czemu) Melduj("pompapal", "Ręczna pompa paliwa: " + czemu, 8);
        else if (K.Wl(i_("POMPA_PAL_RECZNA")))
        {
            int zk = Pz("FE_PAL_KADL") > 0 ? 1 + Pz("FE_PAL_KADL") : -1;
            int cel = ZbiornikGal[0] <= ZbiornikGal[1] ? 0 : 1;
            if (zk >= 0)
            {
                double g = Math.Min(8.0 / 60 * dt, Math.Min(ZbiornikGal[zk], PojemnoscGal[cel] - ZbiornikGal[cel]));
                ZbiornikGal[zk] -= g; ZbiornikGal[cel] += g;
            }
        }

        // ---------------- klapy: przekroczenie 108 kt (AN) i ręczna korba (rys. 41) ----------------
        if (s.KlapyKat > 0.05 && s.IasKt > Samolot.VklapKt + 2) KlapyNadPredkosc += dt * (s.IasKt - Samolot.VklapKt - 2) / 8;   // 115 kt: ok. 6 s, 125 kt: ok. 2 s
        else KlapyNadPredkosc = Math.Max(0, KlapyNadPredkosc - dt * 0.2);
        if (s.KlapyKat > 0.05 && s.IasKt > Samolot.VklapKt + 1) Melduj("klapy_v", $"Klapy wysunięte przy {s.IasKt:F0} kt — drgają! Limit 108 kt.", 10);
        if (s.IasKt > s.Vne) Melduj("vne", $"Za szybko! {s.IasKt:F0} kt, dopuszczalne {s.Vne:F0} kt przy tej masie — wyrównać i zdjąć gaz.", 10);
        for (int i = 0; i < 2; i++)
            if (!s.Urwane[i] && s.WytrzymaloscSkrzydla(i) < 0.75)
                Melduj($"skrz_{i}", $"Skrzydło {(i == 0 ? "lewe" : "prawe")} mocno osłabione — nie przeciążać, łagodne zakręty!", 180);
        if (KlapyNadPredkosc > 4 && !Awarie.Contains(Awaria.KlapyUszkodzone)) Wywolaj(Awaria.KlapyUszkodzone, s);
        var ster = s.Ster;
        if (Awarie.Contains(Awaria.KlapyUszkodzone)) ster.Klapy = s.KlapyKat;
        else if (Pz("KLAPY_KORBA") > 0)
        {
            bool silnik = prad && W("BEZP_KLAPY") && Pz("KLAPY") != 1;
            if (K.Wl(i_("KLAPY_KORBA_KREC")))
            {
                if (silnik) Melduj("korba", "Korba nie chodzi — przełącznik klap na pulpicie musi być OFF!", 10);
                else ster.Klapy = Jedn.Ku(s.KlapyKat, Pz("KLAPY_KORBA") == 1 ? 1 : 0, dt / 75);   // ok. 75 s kręcenia na pełny skok
            }
            else if (!silnik) ster.Klapy = s.KlapyKat;
        }
        if (Awarie.Contains(Awaria.KlapyUszkodzone)) s.PoleOporuDodatkowe += 0.5 * s.KlapyKat + 0.1;

        // ---------------- woda w kadłubie ----------------
        // obciążenie samego dna (bez pływaków), uśrednione ok. 0,05 s — pojedynczy grzbiet fali z jednej klatki nie łamie wręgów.
        // Pomiar (test start_kadlub): poprawny rozbieg (trym 4,5°) przy domyślnym morzu ≤1,8 g, przy wysokim (1,8) ≤3,1 g;
        // wodowanie ~400 ft/min ≤2,4 g (wysokie morze ≤3,4); pchanie nosa w falę na rozbiegu 3,3–4,2 g.
        // Do tego przyziemienie po locie (>5 s w powietrzu, nie podskok na rozbiegu) z opadaniem ponad 3,5 m/s (~700 ft/min).
        double g0 = s.GDnaKadluba;
        if (s.NaWodzie && !bylNaWodzie && czasWPowietrzu > 5 && s.IasKt > 30) OpadanieKontaktu = -s.Vy;
        if (s.NaWodzie && !bylNaWodzie && czasWPowietrzu > 1.5) WstrzasZalogi = Math.Max(WstrzasZalogi, WstrzasWody(-s.Vy, Math.Sqrt(s.V.X * s.V.X + s.V.Z * s.V.Z)));
        WstrzasZalogi = Math.Max(WstrzasZalogi, s.WstrzasDv); s.WstrzasDv = 0;
        if (!s.NaWodzie) { czasWPowietrzu += dt; OpadanieKontaktu = 0; } else czasWPowietrzu = 0;
        czasNaWodzie = s.NaWodzie ? czasNaWodzie + dt : 0;
        bylNaWodzie = s.NaWodzie;
        // jedno uderzenie = jeden szczyt: zgłaszany, gdy przeciążenie dna spadnie wyraźnie poniżej niego
        if (s.NaWodzie && g0 > Math.Min(2.6, 0.95 * GPekniecieDna * MnDna)) szczytDna = Math.Max(szczytDna, g0);
        // twarde wodowanie: pęka dno w przedziale, który pierwszy bierze uderzenie (dziób albo pod kabiną). Do 2027-01-02 pękało tylko wtedy,
        // gdy nie było żadnego nieuszczelnionego przecieku, więc dno podziurawione pociskami znosiło każde uderzenie poniżej 5 g
        if (s.NaWodzie && s.IasKt > 30) szczytPekania = Math.Max(szczytPekania, Math.Max(g0 - GPekniecieDna * MnDna, OpadanieKontaktu - OpadaniePekniecia));
        bool koniecSzczytu = szczytDna > 0 && g0 < 0.6 * szczytDna;
        if (szczytPekania > 0 && (koniecSzczytu || szczytDna <= 0 && (!s.NaWodzie || czasNaWodzie > 0.4)))
        {
            int k = s.KatTrymu < 0 ? 1 : 2; double lps = Math.Clamp(6 + 10 * szczytPekania, 6, 40);
            if (!KadlubRozbity) Przebij(k, Przeciek[k] > zalatane[k] + 1e-9 ? Math.Min(80, Przeciek[k] + lps) : lps);   // poszerza dziurę, która już tam jest
            OpadanieKontaktu = szczytPekania = 0;
        }
        if (koniecSzczytu) { UderzenieZalogi = Math.Max(UderzenieZalogi, szczytDna); Nadwyrezenie(s, szczytDna); szczytDna = 0; }
        if (s.NaWodzie && g0 > GRozbiciaKadluba * (1 - 0.3 * OslabienieDna) && !KadlubRozbity)
        {   // uderzenie z dużą prędkością: dno pęka na całej długości, samolot tonie
            KadlubRozbity = true;
            for (int k = 0; k < 5; k++) Przeciek[k] = Math.Max(Przeciek[k], 300);
            if (PrzeciekMiejsce < 0) { PrzeciekMiejsce = 1; uszczelnianie = 0; }
            Awarie.Add(Awaria.PrzeciekKadluba);
            Meldunki.Add($"Uderzenie w wodę {g0:F0} g — kadłub rozbity, woda we wszystkich przedziałach. Toniemy! Opuścić samolot.");
        }
        // rafa i ląd atolu (Atole.cs): koral rozdziera poszycie dna już przy małej prędkości, uderzenie w wysepkę rozbija kadłub
        if (s.NaMieliznie && !bylNaMieliznie)
        {
            double v = s.PredkoscKontaktuDna, kt = v / Jedn.Kt;
            bool lad = s.TerenKontaktu == RodzajTerenu.Lad;
            if (kt > 12) UderzenieZalogi = Math.Max(UderzenieZalogi, Math.Min(12, (lad ? 0.12 : 0.08) * kt + 1.5));   // zgadnięte: 25 kt w brzeg = 4,5 g
            WstrzasZalogi = Math.Max(WstrzasZalogi, WstrzasLadu(v, s.OpadanieNaDno, lad));
            if (kt > 12) Nadwyrezenie(s, Math.Min(8, (lad ? 0.12 : 0.08) * kt + 1.5));
            if (kt > (lad ? 25 : 40) && !KadlubRozbity)
            {
                KadlubRozbity = true;
                for (int k = 0; k < 5; k++) Przeciek[k] = Math.Max(Przeciek[k], 300);
                if (PrzeciekMiejsce < 0) { PrzeciekMiejsce = 1; uszczelnianie = 0; }
                Awarie.Add(Awaria.PrzeciekKadluba);
                Meldunki.Add(lad ? $"Uderzenie w wysepkę przy {kt:F0} kt — kadłub rozbity. Opuścić samolot!"
                                 : $"Wejście na rafę przy {kt:F0} kt — dno rozdarte na całej długości. Toniemy, opuścić samolot!");
            }
            else if (kt > 3 && PrzeciekMiejsce < 0)
            {
                Meldunki.Add(lad ? $"Kadłub wjechał na brzeg wysepki ({kt:F0} kt)." : $"Kadłub otarł o rafę ({kt:F0} kt) — koral rozdarł dno.");
                Przebij(kt > 12 ? 2 : 1, Math.Clamp(4 + 1.5 * kt, 6, 40));
            }
        }
        bylNaMieliznie = s.NaMieliznie;
        UderzenieWSilniki(s);
        StrataSkrzydla(s);
        KrokToniecia(dt, s);
        double zanurz = Math.Clamp(s.ZanurzenieKadluba / 0.9, 0, 1.6);
        bool pompaZezy = K.Wl(i_("ZEZA_POMPA"));
        int zeza = Pz("ZEZA_WYBOR") - 1;
        double masaW = 0; var mom = W3.Zero; var cm = s.SrodekMasyModelu;
        for (int k = 0; k < 5; k++)
        {
            double q = Przeciek[k] / 1000 * (k == PrzeciekMiejsce ? 1 - 0.85 * Math.Clamp(uszczelnianie, 0, 1) : 1);
            if (s.NaWodzie) Woda[k] += q * zanurz * dt;
            else Woda[k] -= Math.Min(Woda[k], q * 1.5 * dt);   // w locie woda wycieka tą samą dziurą
            Woda[k] += WodaPrzezWlazy(s, k) * dt;
            if (pompaZezy && zeza == k) Woda[k] = Math.Max(0, Woda[k] - PompaZezyLs / 1000 * dt);
            // przelewanie przez drzwi grodzi, gdy przedział pełny
            double poj = PojemnoscPrzedzialu(k);
            if (Woda[k] > poj) { double nad = Woda[k] - poj; Woda[k] = poj; if (k < 4) Woda[k + 1] += nad * 0.5; if (k > 0) Woda[k - 1] += nad * 0.5; }
            double m = Woda[k] * 1000;
            masaW += m;
            double sMid = 0.5 * (PrzedzialS[k] + PrzedzialS[k + 1]);
            mom = mom + new W3(0, 0.5 - cm.Y, sMid - cm.Z) * m;
        }
        if (pompaZezy && (zeza < 0 || Woda[zeza] <= WodaSucho))
        {   // pompa nic nie ciągnie: powiedzieć dlaczego (do 2026-12-24 milczała i wyglądała na zepsutą)
            int gdzie = 0;
            for (int k = 1; k < 5; k++) if (Woda[k] > Woda[gdzie]) gdzie = k;
            string rada = Woda[gdzie] > WodaSucho ? $" Najwięcej wody: {NazwyPrzedzialow[gdzie]} — przestawić zawór na {gdzie + 1}." : " Kadłub suchy.";
            Melduj("pompazezy", "Pompa zęzowa: " + (zeza < 0 ? "zawór wyboru na OFF." : $"przedział {NazwyPrzedzialow[zeza]} suchy.") + rada, 8);
        }
        if (K.Wl(i_("PRZECIEK")) && PrzeciekMiejsce >= 0 && uszczelnianie < 1)
        {
            uszczelnianie = Math.Min(1, uszczelnianie + dt / 25);
            if (uszczelnianie >= 1)
            {   // następna dziura: do 2026-12-24 przy kilku przedziałach dało się uszczelnić tylko pierwszą
                int k = PrzeciekMiejsce;
                zalatane[k] = Przeciek[k] *= 0.15;
                PrzeciekMiejsce = NajwiekszaDziura(); uszczelnianie = 0;
                K.Ustaw(i_("PRZECIEK"), 0);   // do następnej trzeba dojść: trzymany przycisk nie łata na odległość
                Meldunki.Add($"Przeciek ({NazwyPrzedzialow[k]}) uszczelniony — cieknie dużo mniej."
                    + (PrzeciekMiejsce >= 0 ? $" Następny: {NazwyPrzedzialow[PrzeciekMiejsce]}." : ""));
            }
        }
        if (masaW > 300) Melduj("woda", $"Woda w kadłubie: {masaW / 1000:F1} t" + (zeza >= 0 && pompaZezy ? $", pompujemy z przedziału {NazwyPrzedzialow[zeza]}." : "."), 60);

        // ---------------- oblodzenie płatowca i śmigieł (powyżej izotermy 0 °C, w chmurach) ----------------
        if (Pogoda.Aktywna)
        {   // prawdziwe chmury z pogody (Pogoda.cs): w chmurze ChmuraCzas trzyma się, po wyjściu gaśnie w 2 s
            bool wChm = Pogoda.WChmurze(s.Poz, s.Czas) > 0.3;
            if (wChm && ChmuraCzas <= 0 && tPowC < 1) Melduj("chmura", "Wlecieliśmy w chmurę poniżej zera — szron i lód!", 60);
            if (wChm) ChmuraCzas = Math.Max(ChmuraCzas, 2);
        }
        else if (tPowC < 1 && wLocie)
        {
            ChmuraLos -= dt;
            if (ChmuraLos <= 0) { ChmuraLos = 60; if (ChmuraCzas <= 0 && los.NextDouble() < 0.2) { ChmuraCzas = 120 + los.NextDouble() * 240; Melduj("chmura", "Wlecieliśmy w chmurę — szron na szybach.", 60); } }
        }
        if (ChmuraCzas > 0) ChmuraCzas -= dt;
        bool lodzi = ChmuraCzas > 0 && tPowC < 1;
        if (lodzi) { LodPlatowca = Math.Min(1, LodPlatowca + dt / 300); LodSmigiel = Math.Min(1, LodSmigiel + dt / 200); }
        if (W("FE_ODLODZ_SKRZ") && prad && PradSkrzydla(0) && PradSkrzydla(1)) LodPlatowca = Math.Max(0, LodPlatowca - dt / 60);
        else if (tPowC > 3) LodPlatowca = Math.Max(0, LodPlatowca - dt / 240);
        double alk = prad ? K.Wart(i_("FE_ODLODZ_REO")) : 0;
        if (alk > 0) LodSmigiel = Math.Max(0, LodSmigiel - dt / 40 * alk);
        else if (tPowC > 3) LodSmigiel = Math.Max(0, LodSmigiel - dt / 120);
        if (LodPlatowca > 0.2) Melduj("lod", $"Lód na krawędziach skrzydeł i usterzenia ({LodPlatowca * 100:F0}%) — odladzacze!", 60);
        if (LodSmigiel > 0.25) Melduj("lods", "Śmigła obladzają się — trzęsie. Odladzanie śmigieł (alkohol)!", 60);
        s.PoleOporuDodatkowe += 1.5 * LodPlatowca;
        masaW += 600 * LodPlatowca;
        // spalone, zrzucone i przepompowane paliwo zmienia masę samolotu (zbiorniki przy środku masy — uproszczenie)
        s.MasaPaliwaKg = SumaPaliwaKg;
        if (s.Inicjacje != inicjacje) UstawBalast(s, 0, W3.Zero);
        masaW += s.MasaPaliwaKg - paliwoBaza;
        UstawBalast(s, masaW, mom);

        // ---------------- woda w paliwie: silnik przerywa, aż mechanik spuści osadnik ----------------
        if (Awarie.Contains(Awaria.WodaWPaliwie))
        {
            if (W("FE_PAL_SPUST")) wodaSpust += dt;
            if (MechanikAI) U("FE_PAL_SPUST", 1);
            if (wodaSpust > 25)
            {
                Awarie.Remove(Awaria.WodaWPaliwie); wodaDip = 0;
                if (MechanikAI) U("FE_PAL_SPUST", 0);
                Meldunki.Add("Mechanik: z osadnika poszła woda, teraz czyste paliwo — spust zamknąć.");
            }
            else
            {
                wodaDoDip -= dt;
                if (wodaDoDip <= 0) { wodaDip = 0.4 + los.NextDouble() * 0.6; wodaDoDip = 3 + los.NextDouble() * 7; }
                if (Dziala[WodaStrona]) Melduj("woda_pal", $"Mechanik: {(WodaStrona == 0 ? "lewy" : "prawy")} krztusi się i przerywa — woda w paliwie? Spust osadnika!", 60);
            }
        }
        if (wodaDip > 0) { wodaDip -= dt; s.Silniki[WodaStrona].Sprawnosc *= 0.3; }
        for (int i = 0; i < 2; i++) s.Silniki[i].Sprawnosc *= 1 - 0.18 * LodSmigiel;

        // ---------------- radio: lampa nadajnika przegrzana źle dostrojonym obwodem, wymiana z zapasu ----------------
        if (RadioKlucz && Go9PradAnody > 0.8) lampaGrzanie += dt; else lampaGrzanie = Math.Max(0, lampaGrzanie - dt / 10);
        if (lampaGrzanie > 25 && !Awarie.Contains(Awaria.LampaNadajnika)) { Wywolaj(Awaria.LampaNadajnika, s); lampaGrzanie = 0; }
        bool nadZepsuty = Awarie.Contains(Awaria.LampaNadajnika), odbZepsuty = OdbiornikZepsuty >= 0;
        if (K.Wl(i_("RADIO_LAMPY")) && (nadZepsuty || odbZepsuty))
        {
            bool nadWyl = !W("GO9_ZAS"), odbWyl = odbZepsuty && !RaxWl(Radio.Odbiorniki[OdbiornikZepsuty]);
            if (LampyZapasowe <= 0) Melduj("lampy0", "Radio: lamp zapasowych już nie ma.", 15);
            else if (nadZepsuty && nadWyl || !nadZepsuty && odbWyl)
            {
                wymianaLampy += dt;
                if (wymianaLampy > 12)
                {
                    wymianaLampy = 0; LampyZapasowe--;
                    if (nadZepsuty && nadWyl) { Awarie.Remove(Awaria.LampaNadajnika); Meldunki.Add($"Radio: lampa nadajnika wymieniona (zapas: {LampyZapasowe})."); }
                    else { Awarie.Remove(Awaria.OdbiornikRadia); OdbiornikZepsuty = -1; Meldunki.Add($"Radio: lampa odbiornika wymieniona (zapas: {LampyZapasowe})."); }
                }
            }
            else Melduj("lampy_zas", "Radio: przed wymianą lampy wyłączyć zasilanie tego urządzenia.", 10);
        }
        else wymianaLampy = 0;

        // ---------------- radar: restart po zaniku (zimny co najmniej minutę) ----------------
        if (RadarUsterka == 1)
        {
            radarWylCzas = W("RADAR_ZAS") ? 0 : radarWylCzas + dt;
            if (radarWylCzas > 60) { RadarUsterka = !RadarPrzestrzelony && los.NextDouble() < 0.6 ? 0 : 2; radarWylCzas = 0; if (RadarUsterka == 2) Meldunki.Add("Radar: po restarcie nadaje, ale słabo — zasięg mniej więcej o połowę mniejszy."); }
        }
        if (RadarUsterka == 0 && Awarie.Contains(Awaria.Radar)) Awarie.Remove(Awaria.Radar);

        // ---------------- olej autopilota ----------------
        if (Awarie.Contains(Awaria.OlejAutopilota)) OlejApZapas = Math.Max(0, OlejApZapas - dt / 180);
        if (OlejApZapas < 0.75 && ApWlaczony) Melduj("olejap", $"Autopilot szarpie — ciśnienie oleju autopilota {OlejAp:F0} psi i spada.", 40);

        // ---------------- pęknięta szyba ----------------
        if (Awarie.Contains(Awaria.SzybaPeknieta)) s.PoleOporuDodatkowe += 0.08;
    }
}
