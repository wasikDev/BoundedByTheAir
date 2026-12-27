// Stanowisko radiooperatora: odbiorniki RAX, radionamiernik DZ z ramą, nadajnik GO-9 z anteną stałą lub wleczoną.
// AN 01-35ED-1 rozdz. V par. 6: radio tylko przy prądnicach lub agregacie (akumulator awaryjnie), zasilanie z tablicy
// mechanika (MAIN BUS 10), GO-9 ma przetwornicę w kuchni, antena wleczona przez rurę w dnie kadłuba, bęben pod sufitem.
// Świat radiowy (stacje, częstotliwości) to założenie gry: radiolatarnia i radiostacja bazy w punkcie startu.
// Opis: docs/STANOWISKO_RADIA.md.
using System;

namespace Mariner.Sim;

/// <summary>Stałe świata radiowego i pomocnicze (bez stanu).</summary>
public static class Radio
{
    public static readonly string[] Odbiorniki = { "LOW", "MEDIUM", "HIGH" };
    // [odbiornik][zakres] = (kHz od, kHz do) — RAX-1 wg AN 01-35ED-1 s. 78 (CG-46115, CG-46116, CG-46117), jak skale na modelu
    static readonly (double od, double doo)[][] zakresy =
    {
        new[] { (200.0, 300.0), (300, 500), (500, 900), (900, 1500) },                         // LOW (na stole): 200–1500 kc
        new[] { (1500.0, 2400.0), (2400, 3800), (3800, 6000), (6000, 9000) },                  // MEDIUM: 1,5–9 Mc
        new[] { (7000.0, 10000.0), (10000, 13000), (13000, 17500), (17500, 22500), (22500, 27000) },   // HIGH (góra): 7–27 Mc
    };
    public static int LiczbaZakresow(int odb) => zakresy[odb].Length;
    /// <summary>Szerokość pasma odbiornika [kHz] (założenie gry).</summary>
    public static double PasmoRax(int odb) => new[] { 1.5, 3.0, 4.0 }[odb];
    /// <summary>Położenie strojenia (0..1) dla częstotliwości w danym zakresie.</summary>
    public static double Skala(int odb, int z, double khz) { var (a, b) = zakresy[odb][z]; return (khz - a) / (b - a); }
    public static readonly (double od, double doo)[] ZakresyDz = { (200, 400), (400, 800), (800, 1600) };
    public static readonly string[] Komunikaty =
    {
        "antena wleczona zerwana (zaczepiła o wodę)", "baza nasłuchuje na 4235 kHz (kanał 2)", "za krótka depesza",
        "baza nie odpowiada (za słaby sygnał)", "baza potwierdza odbiór (R) — słychać na 4235 kHz",
        "baza nie zrozumiała depeszy — prosi o powtórzenie (AGN)",
        // od 2026-12-19: osobny przycisk NADAJ (klucz automatyczny) mówi od razu, czego brakuje
        "GO-9 nie ma żarzenia — przełącz FILAMENT (górny przełącznik szafy GO-9) na ON", "lampy GO-9 jeszcze się grzeją — poczekaj ok. 30 s od FILAMENT ON",
        "wysokie napięcie GO-9 wyłączone — przełącz PLATE (sekcja 2 szafy, obok EMISSION) na ON; depesza nie wyjdzie w eter", "kanał GO-9 nie jest 2 — baza nasłuchuje na 4235 kHz, nadaję mimo to",
        "klucz automatyczny przerwany", "klucz automatyczny już nadaje — przerwij (Backspace) albo poczekaj",
        "depesza nadana — baza odebrała sygnał, odpowiedź za kilka sekund na RAX MEDIUM 4235 kHz (CW)",
        // od 2026-12-20: falomierz LM-7
        "LM-7: rezonans z kluczowanym nadajnikiem GO-9 — tarcza pokazuje jego częstotliwość",
        // od 2026-12-21: GO-9 mówi, którego kroku zasilania brakuje
        "GO-9 nie ma zasilania radia — mechanik musi włączyć RADIO POWER", "GO-9 bez prądu — mechanik musi włączyć MAIN BUS 11",
    };
    /// <summary>Falomierz LM-7: częstotliwość tarczy [kHz] w zakresie 1 (400–5000) albo 2 (5000–10000) — założenie gry.</summary>
    public static double LmCzest(int zakres, double v) => zakres == 0 ? 400 + 4600 * v : 5000 + 5000 * v;
    public static readonly double[] Kanaly = { 500, 4235, 6470, 8470 };   // kHz, GO-9 (założenie gry)

    public static string OpisZakresu(int odb, int z) => $"{z + 1}: {zakresy[odb][z].od:F0}–{zakresy[odb][z].doo:F0} kHz";
    public static string OpisKanalu(int k) => k == 0 ? "1: 500 kHz (morska / ratunkowa)" : $"{k + 1}: {Kanaly[k]:F0} kHz" + (k == 1 ? " (baza)" : "");
    public static double Czestotliwosc(int odb, int z, double skala) { var (a, b) = zakresy[odb][z]; return a + (b - a) * skala; }
    public static double CzestDz(int z, double skala) { var (a, b) = ZakresyDz[z]; return a + (b - a) * skala; }

    public class Stacja
    {
        public string Nazwa = "", Znak = "";
        public double Khz, ZasiegKm, X, Z;   // świat: X wschód, Z południe (północ = −Z)
        public bool Ton;                    // MCW (słychać bez BFO) / CW
        public double Okres;                // s, powtarzanie znaku
    }

    public static readonly Stacja[] Stacje =
    {
        new() { Nazwa = "Radiolatarnia bazy", Znak = "BZ", Khz = 355, ZasiegKm = 400, Ton = true, Okres = 12 },
        new() { Nazwa = "Radiostacja bazy", Znak = "VVV NBZ", Khz = 4235, ZasiegKm = 3000, Ton = false, Okres = 30 },
    };

    static readonly string[] morse = { ".-", "-...", "-.-.", "-..", ".", "..-.", "--.", "....", "..", ".---", "-.-", ".-..", "--", "-.", "---", ".--.", "--.-", ".-.", "...", "-", "..-", "...-", ".--", "-..-", "-.--", "--.." };
    public const double Kropka = 0.08;   // s (15 słów/min)

    /// <summary>Długość tekstu w kropkach (z odstępem końcowym).</summary>
    public static int Dlugosc(string tekst)
    {
        int n = 0;
        foreach (var c in tekst)
        {
            if (c == ' ') { n += 4; continue; }
            foreach (var e in Znak(c)) n += (e == '.' ? 1 : 3) + 1;
            n += 2;
        }
        return n;
    }
    static string Znak(char c) => c is >= 'A' and <= 'Z' ? morse[c - 'A'] : "";

    /// <summary>Czy w chwili t (od początku nadawania tekstu) klucz jest wciśnięty.</summary>
    public static bool Kluczuje(string tekst, double t) => Morse.Kluczuje(tekst, t);

    /// <summary>Stacja nadaje znak co Okres sekund (od zegara misji).</summary>
    public static bool NadajeTeraz(Stacja s, double czas, string? tekst = null)
    {
        tekst ??= s.Znak;
        double t = czas % s.Okres;
        return Kluczuje(tekst, t);
    }

    /// <summary>Najbliższa częstotliwością stacja świata gry i odstrojenie [kHz] (wskaźnik strojenia przy stanowisku).</summary>
    public static (int Stacja, double Df) NajblizszaStacja(double fKhz)
    {
        int best = -1; double bd = double.MaxValue;
        for (int i = 0; i < Stacje.Length; i++)
            if (Math.Abs(fKhz - Stacje[i].Khz) < Math.Abs(bd)) { best = i; bd = fKhz - Stacje[i].Khz; }
        return (best, bd);
    }

    /// <summary>Pasek tekstowy 0..1 („[######----]”) dla wskaźników przy stanowiskach.</summary>
    public static string Pasek(double v, int n = 12)
    {
        int k = (int)Math.Round(Math.Clamp(v, 0, 1) * n);
        return "[" + new string('#', k) + new string('-', n - k) + "]";
    }

    /// <summary>Selektywność odbiornika: 1 w paśmie, maleje poza nim (szerokość w kHz).</summary>
    public static double Selekt(double df, double pasmo) => Math.Exp(-(df / pasmo) * (df / pasmo));
}

public partial class Systemy
{
    // --- stan radia (host liczy, klienci dostają przez telemetrię) ---
    public double RadioSzum, RadioSygnal, RadioTonHz = 800;   // co słychać w słuchawkach radiooperatora (0..1)
    public int RadioStacja = -1;                               // która stacja gra w słuchawkach (−1 = żadna)
    public bool RadioMaTon;                                    // słychać ton (MCW lub BFO)
    public double Go9Grzanie, Go9PradAnody, Go9PradAnteny, Go9Wysokie;   // 0..1
    public double AntenaWleczona;                              // 0..1 (250 ft), rzeczywiście wypuszczona
    public bool AntenaUrwana;
    public int PotwierdzeniaBazy;                              // ile razy baza potwierdziła depeszę (misja)
    public double OdpowiedzZa = -1;                            // s do odpowiedzi bazy
    public bool BazaOdpowiada; public double BazaOdpT;
    public int BazaOdpId = -1;                                 // odpowiedź bazy (RadioDepesze.Odpowiedzi), leci w telemetrii
    public readonly float[] OdpParam = new float[RadioDepesze.IleParam];   // prawdziwe dane w odpowiedzi (też w telemetrii)
    public int MeldunkiSos;                                    // potwierdzone SOS (wodowanie awaryjne: baza wysyła Dumbo)
    public int MeldunkiKontaktu;                               // potwierdzone depesze o kontakcie (misja)
    public string OstatniaDepesza = "";                        // co baza odczytała z ostatniego nadawania
    public readonly MorseDekoder Dekoder = new();              // to, co słyszy baza (tylko nadany sygnał)
    string? autoTekst; double autoT, autoKoniec;               // klucz automatyczny (depesza z listy)
    int odpCzeka = -1, odpRodzaj = -1;
    readonly Random losRadia = new(17);
    double kluczCzas, kluczOkno;
    // stacje świata radiowego: stałe (Radio.Stacje) + okręt nieprzyjaciela z misji (pozycja i częstotliwość co krok)
    public const int StacjaOkret = 2;
    readonly Radio.Stacja okret = new() { Nazwa = "Okręt nieprzyjaciela", Znak = "", ZasiegKm = NadawanieOkretu.ZasiegKm, Ton = false };
    Radio.Stacja[]? swiat;
    Radio.Stacja[] Swiat => swiat ??= new[] { Radio.Stacje[0], Radio.Stacje[1], okret };
    readonly double[] dzSlyszalnoT = { -999, -999, -999 }, dzSila = new double[3];   // DZ: kiedy stację było słychać (zegar) i jak mocno (bez ramy)
    bool OkretNadaje => Misja.Nadawanie.NadT >= 0;
    public int RadioKomunikat = -1, RadioKomunikatNr;   // indeks w Radio.Komunikaty, licznik (nowy = zmiana licznika)

    public static double Ant(int kanal, bool wleczona, double dlugosc)
    {
        // nastawa strojenia anteny zależy od kanału i długości anteny (założenie gry)
        double baza = new[] { 0.78, 0.34, 0.52, 0.66 }[kanal];
        return wleczona ? Math.Clamp(baza - 0.25 * dlugosc + 0.08, 0.05, 0.95) : baza;
    }
    public static double Pa(int kanal) => new[] { 0.71, 0.27, 0.48, 0.83 }[kanal];

    /// <summary>RAX: przełącznik MCW–OFF–CW (0 = MCW, 1 = OFF, 2 = CW).</summary>
    public bool RaxWl(string r) => K.Poz(i_($"RAX_{r}_WL")) != 1;

    /// <summary>Nastawa ANT. TRIM z najgłośniejszym odbiorem: zależy od zakresu i strojenia (założenie gry).</summary>
    public static double TrymOpt(int odb, int zakres, double stroj) => 0.15 + 0.7 * (zakres + stroj) / Radio.LiczbaZakresow(odb);

    double PoborRadia()
    {
        if (!K.Wl(i_("FE_RADIO"))) return 0;
        double a = 0;
        foreach (var r in Radio.Odbiorniki) if (RaxWl(r)) a += 3;
        if (K.Wl(i_("DZ_ZAS"))) a += 3;
        if (K.Wl(i_("LM7_ZAS"))) a += 2;
        if (K.Wl(i_("GO9_ZAS")) && K.Wl(i_("FE_SZ_NADAJNIK"))) a += 10 + (K.Wl(i_("GO9_WN")) ? 8 : 0) + (K.Wl(i_("RADIO_KLUCZ")) && K.Wl(i_("GO9_WN")) ? 35 : 0);
        return a;
    }

    void RadioKrok(double dt, Samolot s, bool prad)
    {
        bool zas = prad && K.Wl(i_("FE_RADIO"));
        okret.X = Misja.CelX; okret.Z = Misja.CelZ; okret.Khz = Misja.Nadawanie.Khz;

        // ---- antena wleczona: bęben pod sufitem, linka z ciężarkiem przez rurę w dnie ----
        double cel = AntenaUrwana ? 0 : K.Wart(i_("RADIO_ANTENA_WL"));
        AntenaWleczona = Jedn.Ku(AntenaWleczona, cel, dt / 40);   // ok. 40 s na całe 250 ft
        if (!AntenaUrwana && AntenaWleczona > 0.05 && (s.NaWodzie || s.WysNadWoda < 3 + 76 * AntenaWleczona * 0.6))
        {
            AntenaUrwana = true; AntenaWleczona = 0;
            Komunikat("antena wleczona zerwana (zaczepiła o wodę)");
        }

        // ---- odbiór ----
        RadioSzum = 0; RadioSygnal = 0; RadioStacja = -1; RadioMaTon = false;
        if (zas)
        {
            for (int k = 0; k < 3; k++)
            {
                string r = Radio.Odbiorniki[k];
                if (!RaxWl(r) || K.Poz(i_($"RAX_{r}_TEL")) != 2 || K.Poz(i_($"RAX_{r}_GNIAZDO")) != 1 || OdbiornikZepsuty == k) continue;   // słuchawki: TEL B i wtyczka w gnieździe PHONES
                int zakres = K.Poz(i_($"RAX_{r}_ZAKRES")); double stroj = K.Wart(i_($"RAX_{r}_STROJ"));
                double f = Radio.Czestotliwosc(k, zakres, stroj);
                // ANT. TRIM: obwód antenowy dostrojony = pełny sygnał, rozstrojony = do 1/4
                double trym = 0.25 + 0.75 * Radio.Selekt(K.Wart(i_($"RAX_{r}_TRYM")) - TrymOpt(k, zakres, stroj), 0.12);
                bool avc = K.Poz(i_($"RAX_{r}_ARW")) == 0;
                bool cw = K.Poz(i_($"RAX_{r}_WL")) == 2;    // CW = generator dudnień: słychać telegrafię bez tonu
                double przed = RadioSygnal;
                RadioSzum = Math.Max(RadioSzum, avc ? 0.15 : 0.3);
                Odbierz(s, f, trym, Radio.PasmoRax(k), 1.0, cw, -1, !cw);
                // AVC wyrównuje głośność (słaba stacja głośniej, szum niżej); MAN = głośność wprost z siły sygnału
                if (avc && RadioSygnal > przed && RadioSygnal > 0.01) RadioSygnal = Math.Max(RadioSygnal, Math.Min(0.75, 0.35 + Math.Sqrt(RadioSygnal)));
            }
            int tryb = K.Poz(i_("DZ_TRYB")) + 1;   // 1 = ANT, 2 = LOOP
            if (K.Wl(i_("DZ_ZAS")))
            {
                double f = Radio.CzestDz(K.Poz(i_("DZ_ZAKRES")), K.Wart(i_("DZ_STROJ")));
                double g = K.Wart(i_("DZ_GLOS"));
                bool dzAudio = K.Wl(i_("DZ_AUDIO"));   // AUDIO OFF: DZ nie gra w słuchawkach (szum, stacja), ale namiar ramą liczy się dalej
                double szumPrzed = RadioSzum, sygPrzed = RadioSygnal, tonPrzed = RadioTonHz; int stPrzed = RadioStacja; bool maTonPrzed = RadioMaTon;
                RadioSzum = Math.Max(RadioSzum, 0.2 * g);
                for (int i = 0; i < Swiat.Length; i++)
                {
                    var st = Swiat[i];
                    double kier = tryb == 2 ? WspolczynnikRamy(s, st) : 1;
                    Odbierz(s, f, g, 1.2, kier, K.Wl(i_("DZ_BFO")), i);
                    // do namiaru: siła stacji na DZ bez ramy (czy w ogóle jest co namierzać)
                    dzSila[i] = (i != StacjaOkret || OkretNadaje) ? Sila(s, st, f, 1.2) : 0;
                    if (dzSila[i] > 0.05) dzSlyszalnoT[i] = Zegar;
                }
                if (!dzAudio) { RadioSzum = szumPrzed; RadioSygnal = sygPrzed; RadioTonHz = tonPrzed; RadioStacja = stPrzed; RadioMaTon = maTonPrzed; }
            }
        }

        // ---- nadajnik GO-9 ----
        bool nZas = zas && K.Wl(i_("GO9_ZAS")) && K.Wl(i_("FE_SZ_NADAJNIK"));
        Go9Grzanie = Jedn.Ku(Go9Grzanie, nZas ? 1 : 0, dt / (nZas ? 30 : 10));
        bool wn = nZas && Go9Grzanie > 0.99 && K.Wl(i_("GO9_WN"));
        Go9Wysokie = Jedn.Ku(Go9Wysokie, wn ? 1 : 0, dt * 2);
        int kanal = K.Poz(i_("GO9_KANAL"));
        bool wleczona = K.Poz(i_("GO9_ANTENA")) == 1;
        double dl = wleczona ? AntenaWleczona : 0;
        if (autoTekst != null)
        {   // klucz automatyczny: depesza z listy kluczowana równo, 15 słów/min (klucz rusza się też w kabinie)
            bool a = Morse.Kluczuje(autoTekst, autoT);
            autoT += dt;
            if (autoT > autoKoniec) { autoTekst = null; a = false; }
            if (K.Wl(i_("RADIO_KLUCZ")) != a) K.Ustaw(i_("RADIO_KLUCZ"), a ? 1 : 0);
            if (!wn) { autoTekst = null; Komunikat("klucz automatyczny przerwany"); if (K.Wl(i_("RADIO_KLUCZ"))) K.Ustaw(i_("RADIO_KLUCZ"), 0); }
        }
        bool klucz = wn && K.Wl(i_("RADIO_KLUCZ"));
        if (klucz && kluczOkno <= 0 && kluczCzas == 0) Dekoder.Wyczysc();   // nowa depesza
        Dekoder.Krok(klucz, dt);
        // pokrętła pomocnicze (założenia gry): łańcuch mocy poza położeniem 1 odejmuje po 10 %, nastawa kanału rozstraja stopień mocy,
        // przełącznik TEST = sztuczna antena (nic nie idzie w eter)
        double sprawn = 1;
        foreach (var x in new[] { "S1_DOL_1", "S1_DOL_2", "S3_GORA_1", "S3_GORA_2", "S3_SROD_1", "S3_SROD_2", "S3_ZAKRES" })
            if (K.Poz(i_("GO9_" + x)) != 0) sprawn *= 0.9;
        double rozstroj = kanal >= 1 && kanal <= 3 ? 0.04 * K.Poz(i_($"GO9_S2_DOL_{kanal}")) : 0;
        bool sztucznaAnt = K.Poz(i_("GO9_S3_DOL_SW")) != 0;
        double rezPa = Radio.Selekt(K.Wart(i_("GO9_PA")) - (Pa(kanal) + rozstroj), 0.04);
        double rezAnt = (wleczona && dl < 0.05) ? 0 : Radio.Selekt(K.Wart(i_("GO9_ANT")) - Ant(kanal, wleczona, dl), 0.05);
        bool lampa = !Awarie.Contains(Awaria.LampaNadajnika);
        double pradAn = !lampa ? (wn ? 0.02 : 0) : klucz ? 0.95 - 0.55 * rezPa + 0.15 * (1 - rezAnt) * rezPa : (wn ? 0.08 : 0);
        double pradAnt = klucz && lampa && !sztucznaAnt ? rezPa * rezAnt * (wleczona ? 1.0 : 0.75) * sprawn : 0;
        // falomierz LM-7: tarcza dostrojona do częstotliwości kluczowanego nadajnika (kwarc ON zawęża okno 15 → 6 kHz; korektor przesuwa odczyt ±20 kHz)
        if (zas && K.Wl(i_("LM7_ZAS")) && klucz && lampa)
        {
            double okno = K.Wl(i_("LM7_KWARC")) ? 6 : 15;
            double odczyt = Radio.LmCzest(K.Poz(i_("LM7_ZAKRES")), K.Wart(i_("LM7_STROJ"))) + (K.Wart(i_("LM7_KOREKTA")) - 0.5) * 40;
            bool rez = Math.Abs(odczyt - Radio.Kanaly[kanal]) < okno;
            if (rez && !lm7Rez) Komunikat("LM-7: rezonans z kluczowanym nadajnikiem GO-9 — tarcza pokazuje jego częstotliwość");
            lm7Rez = rez;
        }
        else lm7Rez = false;
        Go9PradAnody = Jedn.Ku(Go9PradAnody, pradAn, dt * 12);
        Go9PradAnteny = Jedn.Ku(Go9PradAnteny, pradAnt, dt * 8);
        if (klucz) { kluczCzas += dt; kluczOkno = 6; }
        RadioKlucz = klucz;
        if (!klucz && kluczOkno > 0)
        {
            kluczOkno -= dt;
            if (kluczOkno <= 0)
            {
                // koniec nadawania: czy baza usłyszała (kanał 2, zasięg zależny od prądu anteny i anteny)
                var b = Radio.Stacje[1];
                double odl = Math.Sqrt((s.Poz.X - b.X) * (s.Poz.X - b.X) + (s.Poz.Z - b.Z) * (s.Poz.Z - b.Z)) / 1000;
                double zasieg = (wleczona ? 3000 : 900) * Go9Szczyt;
                if (kanal == 1 && kluczCzas > 1.0 && odl < zasieg)
                {   // baza odczytuje depeszę z Morse'a i po chwili odpowiada (wariant losowy)
                    Dekoder.Krok(false, 1);   // domknij ostatnią literę
                    OstatniaDepesza = Dekoder.Tekst.Trim();
                    int d = RadioDepesze.Rozpoznaj(OstatniaDepesza);
                    var odp = d >= 0 ? RadioDepesze.Lista[d].Odpowiedzi : RadioDepesze.Nierozpoznana;
                    odpCzeka = odp[losRadia.Next(odp.Length)];
                    odpWiatr = d >= 0 && RadioDepesze.Lista[d].Tresc == "WEATHER REPORT REQUEST";
                    odpRodzaj = d >= 0 ? (int)RadioDepesze.Lista[d].Rodzaj : -1;
                    OdpowiedzZa = 6 + 4 * losRadia.NextDouble();
                    Komunikat("depesza nadana — baza odebrała sygnał, odpowiedź za kilka sekund na RAX MEDIUM 4235 kHz (CW)");
                }
                else Komunikat(kanal != 1 ? "baza nasłuchuje na 4235 kHz (kanał 2)" : kluczCzas <= 1.0 ? "za krótka depesza" : "baza nie odpowiada (za słaby sygnał)");
                kluczCzas = 0; Go9Szczyt = 0;
            }
        }
        if (klucz) Go9Szczyt = Math.Max(Go9Szczyt, Go9PradAnteny);
        if (OdpowiedzZa > 0)
        {
            OdpowiedzZa -= dt;
            if (OdpowiedzZa <= 0)
            {
                BazaOdpowiada = true; BazaOdpT = 0; BazaOdpId = odpCzeka;
                DaneOdpowiedzi(s);
                if (odpRodzaj >= 0)
                {
                    PotwierdzeniaBazy++;
                    if (odpRodzaj == (int)RodzajDepeszy.Kontakt) MeldunkiKontaktu++;
                    if (odpRodzaj == (int)RodzajDepeszy.Ratunek) MeldunkiSos++;
                    if (odpRodzaj == (int)RodzajDepeszy.Wynik) MeldunkiWyniku++;
                    Komunikat("baza potwierdza odbiór (R) — słychać na 4235 kHz");
                }
                else Komunikat("baza nie zrozumiała depeszy — prosi o powtórzenie (AGN)");
            }
        }
        if (BazaOdpowiada)
        {
            BazaOdpT += dt;
            if (BazaOdpT > Morse.Czas(RadioDepesze.TekstOdpowiedzi(BazaOdpId, OdpParam)) + 0.5)
            {
                BazaOdpowiada = false;
                if (odpWiatr)
                {   // prośba o pogodę: baza podyktowała nową rozpiskę wiatru
                    KartkaWiatru = new WiatrDnia.Kartka((int)(Zegar / 60) % 1440, Pogoda.Cel);
                    Meldunki.Add($"Radio → nawigator: nowa rozpiska wiatru z bazy, wydana {KartkaWiatru.Wydana}. Kartka na stole nawigatora poprawiona.");
                }
                odpWiatr = false;
            }
        }
    }
    double Go9Szczyt;
    bool odpWiatr;
    /// <summary>Rozpiska wiatru na dzień (Sim/WiatrDnia.cs); nową przynosi odpowiedź bazy na WEATHER REPORT REQUEST.</summary>
    public WiatrDnia.Kartka KartkaWiatru = new(-1, 0);
    bool lm7Rez;

    /// <summary>
    /// Dane, które baza ma naprawdę: namiar z radionamierników (błąd ±2°) i odległość z sieci namierników (±5 %),
    /// wiatr i stan morza przy bazie, zegar, przylot samolotu (prędkość względem wody, min. 110 kt) i ratunku (Dumbo, 150 kt).
    /// </summary>
    void DaneOdpowiedzi(Samolot s)
    {
        var p = OdpParam;
        double nm = Math.Sqrt(s.Poz.X * s.Poz.X + s.Poz.Z * s.Poz.Z) / 1852;
        p[RadioDepesze.PQte] = (float)(Math.Atan2(s.Poz.X, -s.Poz.Z) / Jedn.Deg + (losRadia.NextDouble() * 2 - 1) * 2);
        p[RadioDepesze.PNm] = (float)(nm * (1 + (losRadia.NextDouble() * 2 - 1) * 0.05));
        p[RadioDepesze.PWDir] = (float)(Math.Round(s.Wiatr.ZKierunku / 10) * 10);
        p[RadioDepesze.PWKt] = (float)s.Wiatr.PredkoscKt;
        p[RadioDepesze.PMorze] = RadioDepesze.StanMorza(0.9 * Ocean.Stan);
        double teraz = Zegar / 60;
        p[RadioDepesze.PCzas] = (float)teraz;
        p[RadioDepesze.PEta] = (float)(teraz + nm / Math.Max(110, s.NaWodzie ? 0 : s.TasKt) * 60);
        p[RadioDepesze.PEtaR] = (float)(teraz + 15 + nm / 150 * 60);
    }

    /// <summary>Depesza z katalogu nadana kluczem automatycznym (przycisk NADAJ: Enter albo klik na kartce).
    /// Gdy GO-9 nie jest gotowy, nic nie nadaje i od razu mówi, czego brakuje. i &lt; 0 = przerwij nadawanie.</summary>
    public void NadajDepesze(int i)
    {
        if (i < 0) { if (autoTekst != null) { autoTekst = null; K.Ustaw(i_("RADIO_KLUCZ"), 0); Komunikat("klucz automatyczny przerwany"); } return; }
        if (i >= RadioDepesze.Lista.Count) return;
        if (autoTekst != null) { Komunikat("klucz automatyczny już nadaje — przerwij (Backspace) albo poczekaj"); return; }
        if (!K.Wl(i_("FE_RADIO"))) { Komunikat("GO-9 nie ma zasilania radia — mechanik musi włączyć RADIO POWER"); return; }
        if (!K.Wl(i_("FE_SZ_NADAJNIK"))) { Komunikat("GO-9 bez prądu — mechanik musi włączyć MAIN BUS 11"); return; }
        if (!K.Wl(i_("GO9_ZAS"))) { Komunikat("GO-9 nie ma żarzenia — przełącz FILAMENT (górny przełącznik szafy GO-9) na ON"); return; }
        if (Go9Grzanie < 0.99) { Komunikat("lampy GO-9 jeszcze się grzeją — poczekaj ok. 30 s od FILAMENT ON"); return; }
        if (!K.Wl(i_("GO9_WN"))) { Komunikat("wysokie napięcie GO-9 wyłączone — przełącz PLATE (sekcja 2 szafy, obok EMISSION) na ON; depesza nie wyjdzie w eter"); return; }
        if (K.Poz(i_("GO9_KANAL")) != 1) Komunikat("kanał GO-9 nie jest 2 — baza nasłuchuje na 4235 kHz, nadaję mimo to");
        autoTekst = RadioDepesze.Lista[i].Pelna; autoNr = i; autoT = 0; autoKoniec = Morse.Czas(autoTekst);
    }
    public bool NadajeAutomat => autoTekst != null;
    int autoNr;
    /// <summary>Do telemetrii: −1 = klucz automatyczny stoi, inaczej numer depeszy + ułamek nadanej części (0..0,99).</summary>
    public double AutoDepesza => autoTekst == null ? -1 : autoNr + Math.Min(0.99, autoT / Math.Max(0.1, autoKoniec));
    public bool RadioKlucz;   // własny klucz (podsłuch tonu w słuchawkach)

    void Komunikat(string t) { RadioKomunikat = Array.IndexOf(Radio.Komunikaty, t); RadioKomunikatNr++; }

    /// <summary>Kąt stacji względem dziobu [°, w prawo dodatnio].</summary>
    public static double NamiarWzgledny(Samolot s, Radio.Stacja st)
    {
        var d = new W3(st.X - s.Poz.X, 0, st.Z - s.Poz.Z);
        var c = s.Q.OdwrocObroc(d);
        return Math.Atan2(W3.Dot(c, W3.Prawo), W3.Dot(c, W3.Przod)) / Jedn.Deg;
    }

    double WspolczynnikRamy(Samolot s, Radio.Stacja st)
    {
        // rama: minimum (cisza), gdy jej oś (płaszczyzna) wskazuje stację; antena kierunkowa (DZ_SENS) daje kardioidę
        double a = (K.Wart(i_("DZ_RAMA")) - NamiarWzgledny(s, st)) * Jedn.Deg;
        double osemka = Math.Abs(Math.Sin(a));
        if (K.Wl(i_("DZ_SENS"))) return 0.5 * (1 + Math.Cos(a));
        return Math.Max(osemka, 0.02);
    }

    /// <summary>Siła stacji w odbiorniku (0..1): odległość względem zasięgu i odstrojenie.</summary>
    static double Sila(Samolot s, Radio.Stacja st, double fKhz, double pasmo)
    {
        double odl = Math.Sqrt((s.Poz.X - st.X) * (s.Poz.X - st.X) + (s.Poz.Z - st.Z) * (s.Poz.Z - st.Z)) / 1000;
        return Math.Clamp(1.2 - odl / st.ZasiegKm, 0, 1) * Radio.Selekt(fKhz - st.Khz, pasmo);
    }

    /// <summary>Wynik zdjęcia namiaru (klawisz B przy radiu): stacja, namiar od dziobu i rzeczywisty, meldunek dla załogi.</summary>
    public readonly record struct WynikNamiaru(bool Ok, int Stacja, double Wzgl, double Rzecz, double Blad, bool Pewny, string Meldunek);

    readonly Random losNamiaru = new(29);

    /// <summary>
    /// Radiooperator odczytuje tarczę ramy DZ (minimum sygnału) i z kursem z kompasu podaje namiar nawigatorowi.
    /// Rama ma dwa minima (180° od siebie), więc linia namiaru idzie w obie strony — rozstrzyga drugi namiar albo radar.
    /// Namierzyć można stację słyszaną na DZ w ostatnich 30 s (okręt między depeszami milczy).
    /// </summary>
    public WynikNamiaru ZdejmijNamiar(Samolot s)
    {
        string godz = $"{(int)(Zegar / 3600) % 24:00}{(int)(Zegar / 60) % 60:00}";
        if (!(Napiecie > 18 && K.Wl(i_("FE_RADIO")) && K.Wl(i_("DZ_ZAS"))))
            return new(false, -1, 0, 0, 0, false, "Radio: radionamiernik DZ wyłączony — namiaru nie ma.");
        if (K.Poz(i_("DZ_TRYB")) != 1)
            return new(false, -1, 0, 0, 0, false, "Radio: DZ na ANT — do namiaru przełącz SELECTOR na LOOP i szukaj minimum ramą.");
        int st = -1; double best = 0;
        for (int i = 0; i < Swiat.Length; i++)
        {
            double sila = Zegar - dzSlyszalnoT[i] < 30 ? Math.Max(dzSila[i], 0.06) : 0;
            if (sila > best) { best = sila; st = i; }
        }
        if (st < 0)
            return new(false, -1, 0, 0, 0, false, "Radio: na częstotliwości DZ nic nie słychać — nie ma czego namierzać.");
        double rama = K.Wart(i_("DZ_RAMA"));
        double kurs = (s.KursDeg + 360) % 360;
        double rzecz = ((rama + kurs + (losNamiaru.NextDouble() * 2 - 1) * 1.5) % 360 + 360) % 360;   // ±1,5° błąd przyrządu
        var stacja = Swiat[st];
        double prawdziwy = ((NamiarWzgledny(s, stacja) + kurs) % 360 + 360) % 360;
        double d = Math.Abs(((rzecz - prawdziwy) % 180 + 180) % 180);
        double blad = Math.Min(d, 180 - d);   // linia obustronna: błąd liczony do bliższego kierunku
        bool pewny = WspolczynnikRamy(s, stacja) < 0.3;   // operator słyszy wyraźne minimum
        string kto = st == StacjaOkret ? "OKRĘT (obca telegrafia)" : st == 0 ? "radiolatarnia BZ" : stacja.Nazwa;
        if (st == StacjaOkret)
        {
            Misja.NamiaryOkretu++;
            if (Misja.NajlepszyNamiarBlad < 0 || blad < Misja.NajlepszyNamiarBlad) Misja.NajlepszyNamiarBlad = blad;
        }
        string m = $"Radio → nawigator: namiar DZ na {kto}, godz. {godz}: rama {rama:000}° od dziobu, kurs {kurs:000}° → "
                 + $"namiar rzecz. {rzecz:000}° / {(rzecz + 180) % 360:000}°{(pewny ? "" : " (minimum niewyraźne)")}. Linia na arkuszu (M).";
        return new(true, st, rama, rzecz, blad, pewny, m);
    }

    void Odbierz(Samolot s, double fKhz, double glos, double pasmo, double kier, bool bfo, int tylko = -1, bool tylkoTon = false)
    {
        // najsilniejsza stacja w paśmie trafia do słuchawek; kluczowanie liczy odtwarzacz z zegara (Radio.Kluczuje)
        for (int i = 0; i < Swiat.Length; i++)
        {
            if (tylko >= 0 && i != tylko) continue;
            var st = Swiat[i];
            if (tylkoTon && !st.Ton) continue;   // bez generatora dudnień nośna CW jest niesłyszalna
            if (i == StacjaOkret && !OkretNadaje) continue;   // okręt milczy między depeszami
            double sila = Sila(s, st, fKhz, pasmo) * kier * glos;
            if (sila <= RadioSygnal) continue;
            RadioStacja = i; RadioSygnal = sila;
            RadioMaTon = st.Ton || bfo;
            RadioTonHz = st.Ton ? 1000 : 500 + 600 * Math.Clamp(Math.Abs(fKhz - st.Khz) / pasmo, 0, 1);
        }
    }
}
