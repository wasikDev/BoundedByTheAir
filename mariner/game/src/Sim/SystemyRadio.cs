// Stanowisko radiooperatora: odbiorniki RAX, radionamiernik DZ z ramą, nadajnik GO-9 z anteną stałą lub wleczoną.
// AN 01-35ED-1 rozdz. V par. 6: radio tylko przy prądnicach lub agregacie (akumulator awaryjnie), zasilanie z tablicy
// mechanika (rys. 28-16), GO-9 ma przetwornicę w kuchni, antena wleczona przez rurę w dnie kadłuba, bęben pod sufitem.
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
    };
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
    public int MeldunkiKontaktu;                               // potwierdzone depesze o kontakcie (misja)
    public string OstatniaDepesza = "";                        // co baza odczytała z ostatniego nadawania
    public readonly MorseDekoder Dekoder = new();              // to, co słyszy baza (tylko nadany sygnał)
    string? autoTekst; double autoT, autoKoniec;               // klucz automatyczny (depesza z listy)
    int odpCzeka = -1, odpRodzaj = -1;
    readonly Random losRadia = new(17);
    double kluczCzas, kluczOkno;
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
        if (K.Wl(i_("GO9_ZAS")) && K.Wl(i_("FE_SZYNA_11"))) a += 10 + (K.Wl(i_("GO9_WN")) ? 8 : 0) + (K.Wl(i_("RADIO_KLUCZ")) && K.Wl(i_("GO9_WN")) ? 35 : 0);
        return a;
    }

    void RadioKrok(double dt, Samolot s, bool prad)
    {
        bool zas = prad && K.Wl(i_("FE_RADIO"));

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
                if (!RaxWl(r) || K.Poz(i_($"RAX_{r}_TEL")) != 2 || OdbiornikZepsuty == k) continue;   // słuchawki tylko na TEL B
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
                RadioSzum = Math.Max(RadioSzum, 0.2 * g);
                for (int i = 0; i < Radio.Stacje.Length; i++)
                {
                    var st = Radio.Stacje[i];
                    double kier = tryb == 2 ? WspolczynnikRamy(s, st) : 1;
                    Odbierz(s, f, g, 1.2, kier, K.Wl(i_("DZ_BFO")), i);
                }
            }
        }

        // ---- nadajnik GO-9 ----
        bool nZas = zas && K.Wl(i_("GO9_ZAS")) && K.Wl(i_("FE_SZYNA_11"));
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
        }
        bool klucz = wn && K.Wl(i_("RADIO_KLUCZ"));
        if (klucz && kluczOkno <= 0 && kluczCzas == 0) Dekoder.Wyczysc();   // nowa depesza
        Dekoder.Krok(klucz, dt);
        double rezPa = Radio.Selekt(K.Wart(i_("GO9_PA")) - Pa(kanal), 0.04);
        double rezAnt = (wleczona && dl < 0.05) ? 0 : Radio.Selekt(K.Wart(i_("GO9_ANT")) - Ant(kanal, wleczona, dl), 0.05);
        bool lampa = !Awarie.Contains(Awaria.LampaNadajnika);
        double pradAn = !lampa ? (wn ? 0.02 : 0) : klucz ? 0.95 - 0.55 * rezPa + 0.15 * (1 - rezAnt) * rezPa : (wn ? 0.08 : 0);
        double pradAnt = klucz && lampa ? rezPa * rezAnt * (wleczona ? 1.0 : 0.75) : 0;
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
                    odpRodzaj = d >= 0 ? (int)RadioDepesze.Lista[d].Rodzaj : -1;
                    OdpowiedzZa = 6 + 4 * losRadia.NextDouble();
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
                    Komunikat("baza potwierdza odbiór (R) — słychać na 4235 kHz");
                }
                else Komunikat("baza nie zrozumiała depeszy — prosi o powtórzenie (AGN)");
            }
        }
        if (BazaOdpowiada)
        {
            BazaOdpT += dt;
            if (BazaOdpT > Morse.Czas(RadioDepesze.TekstOdpowiedzi(BazaOdpId, OdpParam)) + 0.5) BazaOdpowiada = false;
        }
    }
    double Go9Szczyt;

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

    /// <summary>Depesza z katalogu nadana kluczem automatycznym (radiooperator wybrał ją z listy).</summary>
    public void NadajDepesze(int i)
    {
        if (i < 0 || i >= RadioDepesze.Lista.Count) return;
        autoTekst = RadioDepesze.Lista[i].Pelna; autoT = 0; autoKoniec = Morse.Czas(autoTekst);
    }
    public bool NadajeAutomat => autoTekst != null;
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

    void Odbierz(Samolot s, double fKhz, double glos, double pasmo, double kier, bool bfo, int tylko = -1, bool tylkoTon = false)
    {
        // najsilniejsza stacja w paśmie trafia do słuchawek; kluczowanie liczy odtwarzacz z zegara (Radio.Kluczuje)
        for (int i = 0; i < Radio.Stacje.Length; i++)
        {
            if (tylko >= 0 && i != tylko) continue;
            var st = Radio.Stacje[i];
            if (tylkoTon && !st.Ton) continue;   // bez generatora dudnień nośna CW jest niesłyszalna
            double odl = Math.Sqrt((s.Poz.X - st.X) * (s.Poz.X - st.X) + (s.Poz.Z - st.Z) * (s.Poz.Z - st.Z)) / 1000;
            double sila = Math.Clamp(1.2 - odl / st.ZasiegKm, 0, 1) * Radio.Selekt(fKhz - st.Khz, pasmo) * kier * glos;
            if (sila <= RadioSygnal) continue;
            RadioStacja = i; RadioSygnal = sila;
            RadioMaTon = st.Ton || bfo;
            RadioTonHz = st.Ton ? 1000 : 500 + 600 * Math.Clamp(Math.Abs(fKhz - st.Khz) / pasmo, 0, 1);
        }
    }
}
