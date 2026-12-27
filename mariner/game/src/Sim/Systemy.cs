// Instalacje samolotu i losowe awarie (bez Godota), liczone u hosta przed krokiem fizyki.
// Łączy stan kabiny (Kabina.cs) z fizyką: dźwignie silników, klapy (silnik elektryczny), trymery, zapłon,
// tryb śmigieł Curtiss Electric, chorągiewkowanie. Dodaje: elektrykę (2 prądnice, akumulator, odbiorniki
// z wyłączników na pulpicie), podciśnienie (żyroskopy), paliwo i olej silników, rozruch przez mechanika,
// autopilot Sperry A-3 (uproszczony) i losowe awarie z objawami na przyrządach i meldunkami mechanika.
// Założenia gry (C): przypisanie wyłączników pulpitu do obwodów, progi i czasy — opis w docs/KOKPIT_GRA.md.
using System;
using System.Collections.Generic;

namespace Mariner.Sim;

public enum Awaria { WyciekOlejuL, WyciekOlejuP, PompaPaliwaL, PompaPaliwaP, PradnicaL, PradnicaP, PompaPodcisnienia, RegulatorL, RegulatorP, SilnikKlap, WyciekPaliwa, IskrownikL, IskrownikP, PompaPrzetlL, PompaPrzetlP, Przetwornica,
    // katalog awarii, sekcja F (SystemyAwarieF.cs); PompaPodcisnienia = pompa lewego silnika
    PompaPodcisnieniaP, PozarSilnikaL, PozarSilnikaP, PozarKadluba, KlapyUszkodzone, PrzeciekKadluba, LampaNadajnika, OdbiornikRadia,
    Radar, OlejAutopilota, SzybaPeknieta, WodaWPaliwie,
    PozarZbiornikaL, PozarZbiornikaP }   // ogień zbiornika w skrzydle (SystemyZbiorniki.cs)

public partial class Systemy
{
    public readonly StanKabiny K = new();
    readonly Random los = ZiarnoWrogow is int z ? new(z) : new();   // testy walki: powtarzalnie

    // ---- stan instalacji (wskazania) ----
    public double Napiecie = 24;                      // V, szyna główna
    public double Akumulator = 1;                     // 0..1
    public readonly bool[] Pradnica = { false, false };
    public double Podcisnienie;                       // inHg
    public readonly double[] CisnPaliwa = new double[2], CisnOleju = new double[2], TempOleju = { 40, 40 }, Olej = { 1, 1 }, Zuzycie = new double[2];
    public readonly bool[] Dziala = { true, true };   // silnik pracuje (zapłon + paliwo + obroty)
    public readonly double[] Rozruch = new double[2];  // s pozostałe kręcenia rozrusznikiem
    public readonly double[] CzasInc = new double[2];  // jak długo silnik skoku pracuje ciągle (bezpiecznik termiczny)
    public double ZyroPrze, ZyroPoch, ZyroKurs;       // co pokazują horyzonty i żyrokompas (rad)
    public double ZyroKursAp, ZyroPrzeAp, ZyroPochAp;
    public double OlejAp;                              // psi, manometr autopilota (tablica 31)
    public bool ApWlaczony;
    public static double ApK1 = 0.8, ApK2 = 2.0;
    double apPoch, apKurs;
    public double Zegar;                               // s od północy
    public readonly bool[] LampkiPaliwa = new bool[8];   // pulpit 3: skrzydła L/P, komory bombowe L/P, piąta (nieczytelna), kadłub FORWARD/CENTER/AFT
    public double PaliwoPoczatek = 1;

    // ---- awarie ----
    public readonly HashSet<Awaria> Awarie = new();
    public bool LosoweAwarie = true;
    public double DoAwarii = 300;                      // s lotu do następnej losowej awarii
    public double CzasLotu;
    public readonly Ponton Ponton = new();                // tratwa ratunkowa (Sim/Ponton.cs)
    public readonly List<string> Meldunki = new();     // nowe meldunki mechanika do rozesłania
    readonly Dictionary<string, double> zgloszone = new();

    public Systemy() { Zegar = 7 * 3600 + 40 * 60; NowyLos(true); }

    void NowyLos(bool pierwszy) => DoAwarii = pierwszy ? 240 + los.NextDouble() * 360 : 420 + los.NextDouble() * 480;

    static int i_(string id) => Kabina.I(id);

    /// <summary>Zimny start: silniki stoją, wszystko wyłączone poza zapłonem OFF.</summary>
    public void ZimnyStart(Samolot s)
    {
        K.Domyslne();
        K.Ustaw(i_("ZAP_L"), 0); K.Ustaw(i_("ZAP_P"), 0);
        for (int i = 0; i < 2; i++) { Dziala[i] = false; s.Silniki[i].UstawObroty(0); s.Silniki[i].Pracuje = false; }
        Akumulator = 1;
        UstawMechanikaPoUstawieniu(false);
        for (int i = 0; i < 2; i++) { TempGlowic[i] = 25; TempOleju[i] = 25; CisnOleju[i] = 0; CisnPaliwa[i] = 0; }
    }

    /// <summary>Stan kabiny po ustawieniu samolotu (na wodzie z pracującymi silnikami albo w powietrzu).</summary>
    public void PoUstawieniu(Samolot s, bool powietrze)
    {
        Array.Clear(SilnikZniszczony); KadlubRozbity = false; OpadanieKontaktu = 0; czasWPowietrzu = 0;   // nowy lot: bez zniszczeń z uderzenia i bez wody w kadłubie
        Array.Clear(Woda); Array.Clear(Przeciek); Array.Clear(zalatane); PrzeciekMiejsce = -1; Awarie.Remove(Awaria.PrzeciekKadluba); ZbiornikiOdNowa();
        for (int i = 0; i < 2; i++) { Dziala[i] = true; Zuzycie[i] = 0; CisnPaliwa[i] = 17; CisnOleju[i] = 60; Olej[i] = 1; TempOleju[i] = powietrze ? 70 : 55; s.Silniki[i].Zatarty = false; s.Silniki[i].Sprawnosc = 1; }
        K.Ustaw(i_("ZAP_L"), 3); K.Ustaw(i_("ZAP_P"), 3); K.Ustaw(i_("ZAP_GL"), 0);
        K.Ustaw(i_("CHOR_L"), 0); K.Ustaw(i_("CHOR_P"), 0);
        K.Ustaw(i_("SMIG_TRYB_L"), 2); K.Ustaw(i_("SMIG_TRYB_P"), 2);
        K.Ustaw(i_("PRZEP_L"), (float)s.Ster.Przepustnica[0]); K.Ustaw(i_("PRZEP_P"), (float)s.Ster.Przepustnica[1]);
        K.Ustaw(i_("OBR_L"), (float)s.Ster.Obroty[0]); K.Ustaw(i_("OBR_P"), (float)s.Ster.Obroty[1]);
        K.Ustaw(i_("TRYM_W"), (float)s.Ster.TrymWys); K.Ustaw(i_("TRYM_K"), (float)s.Ster.TrymKier); K.Ustaw(i_("TRYM_L"), (float)s.Ster.TrymLot);
        K.Ustaw(i_("KLAPY"), 1);
        s.Q.Katy(out double kurs, out double poch, out double prze);
        ZyroKurs = ZyroKursAp = kurs; ZyroPoch = ZyroPochAp = poch; ZyroPrze = ZyroPrzeAp = prze;
        PaliwoPoczatek = Math.Max(1, s.MasaPaliwaKg);
        Akumulator = 1;
        NapelnijZbiorniki(s.MasaPaliwaKg);
        UstawMechanikaPoUstawieniu(true);
        UzbrojenieOdNowa(s);   // SystemyUzbrojenie.cs: pełny ładunek torped i bomb
        PulpitOdNowa();
        LimityOdNowa(s);
        for (int i = 0; i < 2; i++) { TempGlowic[i] = powietrze ? 180 : 140; s.Silniki[i].Oblodzenie = 0; }
    }

    public void Napraw(Samolot s)
    {
        Awarie.Clear();
        for (int i = 0; i < 2; i++)
        {
            Olej[i] = 1; Zuzycie[i] = 0; s.Silniki[i].Zatarty = false; s.Silniki[i].RegulatorUszkodzony = false; s.Silniki[i].Sprawnosc = 1;
        }
        Akumulator = 1;
        AntenaUrwana = false;
        ZbiornikWycieku = -1;
        LimityOdNowa(s);
        NaprawF(s);
        NaprawInstalacje(); SkutkiInstalacji(s);
        zgloszone.Clear();
    }

    public void Wywolaj(Awaria a, Samolot s)
    {
        if (!Awarie.Add(a)) return;
        if (a == Awaria.RegulatorL) s.Silniki[0].RegulatorUszkodzony = true;
        if (a == Awaria.RegulatorP) s.Silniki[1].RegulatorUszkodzony = true;
        if (a == Awaria.SilnikKlap) K.Ustaw(i_("BEZP_KLAPY"), 0);   // wyskakuje wyłącznik silnika klap
        if (a == Awaria.WyciekPaliwa) ZbiornikWycieku = -1;      // zbiornik wybiera SystemyMechanik (najpełniejszy kadłubowy)
        WywolajF(a, s);
    }

    public Awaria? LosowaAwaria(Samolot s)
    {
        var mozliwe = new List<Awaria>();
        foreach (Awaria a in Enum.GetValues(typeof(Awaria)))
        {
            if (Awarie.Contains(a) || TylkoZWarunkow(a)) continue;
            if (a is Awaria.SilnikKlap && s.KlapyKat < 0.05 && K.Poz(i_("KLAPY")) == 1) continue;   // nikt by nie zauważył
            mozliwe.Add(a);
        }
        if (mozliwe.Count == 0) return null;
        var w = mozliwe[los.Next(mozliwe.Count)];
        Wywolaj(w, s);
        return w;
    }

    void Melduj(string klucz, string tekst, double odstep = 60)
    {
        if (zgloszone.TryGetValue(klucz, out var t) && CzasLotu - t < odstep) return;
        zgloszone[klucz] = CzasLotu;
        Meldunki.Add(tekst);
    }

    // Rozruch gwiazdy: najpierw łapią pojedyncze cylindry, silnik kaszle, obroty skaczą i dopiero po kilku sekundach się wyrównują
    // (zimny dłużej). Z telemetrii sprawności idą też strzały z wydechu, dym i dźwięk przerywania. Czasy i siła zgadnięte.
    readonly double[] kaszelT = new double[2], kaszelDl = new double[2], kaszelZm = new double[2], kaszelP = { 1, 1 };
    readonly bool[] kaszelDz = { true, true };
    readonly Random losKaszlu = new(26);
    double Kaszel(int i, double dt, double obr, bool krec)
    {
        if (Dziala[i] && !kaszelDz[i] && krec) { kaszelT[i] = 0; kaszelDl[i] = 2.5 + 4.5 * Math.Clamp((150 - TempGlowic[i]) / 120, 0, 1); kaszelZm[i] = 0; }
        kaszelDz[i] = Dziala[i];
        if (!Dziala[i] || kaszelDl[i] <= 0) return 1;
        if ((kaszelT[i] += dt) > kaszelDl[i]) { kaszelDl[i] = 0; return 1; }
        double u = kaszelT[i] / kaszelDl[i];
        if ((kaszelZm[i] -= dt) <= 0)
        {   // na początku więcej wypadających zapłonów niż pracy, potem coraz rzadsze potknięcia
            kaszelP[i] = losKaszlu.NextDouble() < 0.75 - 0.6 * u ? 0.05 + 0.25 * losKaszlu.NextDouble() : 0.65 + 0.35 * losKaszlu.NextDouble();
            kaszelZm[i] = 0.08 + 0.28 * losKaszlu.NextDouble();
        }
        return obr < 330 ? Math.Max(kaszelP[i], 0.8) : kaszelP[i];   // przy dławieniu łapie więcej cylindrów: rozruch ma być nierówny, nie loteryjny
    }

    /// <summary>Mechanik uruchamia silnik (polecenie pilota).</summary>
    public void UruchomSilnik(int i, Samolot s)
    {
        string st = i == 0 ? "lewy" : "prawy";
        if (Dziala[i]) { Meldunki.Add($"Mechanik: {st} już pracuje."); return; }
        if (s.Silniki[i].Zatarty) { Meldunki.Add($"Mechanik: {st} jest zatarty, nie ruszy."); return; }
        if (K.Wl(i_(i == 0 ? "CHOR_L" : "CHOR_P"))) { Meldunki.Add($"Mechanik: {st} śmigło w chorągiewce — najpierw NORMAL."); return; }
        if (!MechanikAI) { Meldunki.Add("Mechanik przy tablicy — rozrusznik i pompkę obsługuje gracz-mechanik."); return; }
        string przyg = PrzygotujTabliceAI(i);   // zimny samolot: mechanik sam włącza akumulatory, szyny i paliwo
        if (przyg != "") Meldunki.Add($"Mechanik: przygotowuję tablicę — {przyg}.");
        if (Napiecie < 20 && (przyg == "" || Akumulator < 0.3)) { Meldunki.Add("Mechanik: za mało prądu na rozrusznik."); return; }
        Rozruch[i] = 9;
        Meldunki.Add($"Mechanik: rozruch {(i == 0 ? "lewego" : "prawego")}… pompka, rozrusznik.");
    }

    public void Krok(double dt, Samolot s)
    {
        Zegar += dt;
        bool wLocie = !s.NaWodzie || s.IasKt > 50;
        if (wLocie) CzasLotu += dt;
        if (s.KotwicaWybrana) { s.KotwicaWybrana = false; Meldunki.Add("Kotwica wybrana, samolot swobodny."); }
        Atmosfera.Stan(s.Poz.Y, out _, out _, out double tPow);

        // ---------- elektryka ----------
        RozliczPaliwo(s);
        if (MechanikAI)
        {
            K.Slad = RuchyMechanika;
            MechanikKomputer(dt, s);
            K.Slad = null;
        }
        for (int i = 0; i < 2; i++)
        {
            string G = i == 0 ? "L" : "P";
            bool sprawna = !Awarie.Contains(i == 0 ? Awaria.PradnicaL : Awaria.PradnicaP);
            double obrS = s.Silniki[i].ObrotySilnika;
            NapGen[i] = sprawna ? (obrS > 1300 ? 28.5 : obrS * 28.0 / 1300 * 0.9) : 0;
            Pradnica[i] = obrS > 1300 && sprawna && K.Wl(i_($"FE_GEN_{G}"));
        }
        NapGen[2] = ApuObr > 0.8 ? 28.5 : ApuObr * 25;
        bool genApu = ApuPracuje && ApuObr > 0.8 && K.Wl(i_("FE_GEN_POM"));
        bool aku = K.Wl(i_("FE_AKU")) && K.Wl(i_("FE_SZ_BATERIA"));
        int pr = (Pradnica[0] ? 1 : 0) + (Pradnica[1] ? 1 : 0);
        int zrodla = pr + (genApu ? 1 : 0);
        double pobor = 25;   // A: stałe odbiorniki (zapłon? nie — iskrowniki są niezależne; przetwornice, lampki)
        if (K.Wl(i_("BEZP_TABLICA"))) pobor += 6 + (K.Wl(i_("SW_PRZYRZ")) ? 10 : 0) + 6 * (K.Wart(i_("PODSW_DOL")) + K.Wart(i_("PODSW_GORA")));
        for (int k = 0; k < 2; k++)
        {
            string G = k == 0 ? "L" : "P";
            if (K.Wl(i_($"BEZP_PITOT_{G}"))) pobor += 5;       // grzałki rurek Pitota liczone zawsze
            if (K.Wl(i_($"GNIAZDO_{G}"))) pobor += 7.5;        // kombinezony grzewcze pilotów
            if (K.Wl(i_($"REFL_{G}")) && K.Wl(i_("BEZP_TABLICA"))) pobor += K.Wart(i_($"REFL_JASN_{G}"));
        }
        if (InterkomZasilony) pobor += 4;                      // radar: pobór liczy PoborRadaru()
        if (K.Wl(i_("FE_RADIO"))) pobor += K.Wl(i_("ATA_ZAS")) ? 38 : 8;
        for (int k = 0; k < 2; k++) if (K.Wl(i_(k == 0 ? "WYCIER_L" : "WYCIER_P"))) pobor += 4;
        if (K.Wl(i_("IFF_1"))) pobor += 3;
        for (int k = 1; k <= 8; k++) pobor += Math.Abs(Kabina.Swiatlo(K, k)) * (k <= 2 ? 20 : 3);
        if (TablicaBomb) pobor += 8 + (K.Wl(i_("BOM_STABILIZATOR")) ? 8 : 0);
        if (PradDziobu) pobor += K.Wart(i_("BOM_SWIATLO_TABLICY")) + K.Wart(i_("BOM_SWIATLO_PRZYRZADOW")) + (K.Wl(i_("BOM_REFLEKTOREK")) ? 1 : 0) + (K.Wl(i_("BOM_JB_SWIATLO")) ? 2 : 0);
        if (K.Wl(i_("BEZP_PRZYRZ"))) pobor += 10;
        // odbiorniki stanowiska mechanika
        for (int i = 0; i < 2; i++)
        {
            string G = i == 0 ? "L" : "P";
            if (K.Poz(i_($"FE_OSLONY_{G}")) != 1 && PradSkrzydla(i)) pobor += 15;
            if (PompaPrzetlPracuje[i]) pobor += 12;
            if (K.Wl(i_($"FE_POMPKA_{G}"))) pobor += 3;
            if (K.Wl(i_($"FE_ROZR_{G}"))) pobor += 300;
            if (K.Wl(i_($"FE_CEWKA_{G}"))) pobor += 5;
        }
        if (K.Wl(i_("FE_INWERTER"))) pobor += 20;
        pobor += PoborRadia() + PoborRadaru();
        pobor += K.Wart(i_("NAV_SWIATLO_STOL")) + K.Wart(i_("NAV_SWIATLO_PANEL")) + K.Wart(i_("NAV_SWIATLO_KOMPAS")) + 2 * K.Wart(i_("NAV_KOMPAS_ZAS"));
        pobor += 4 * (K.Wart(i_("FE_PODSW_1")) + K.Wart(i_("FE_PODSW_2")));
        pobor += K.Wart(i_("FE_LAMPY_A")) + K.Wart(i_("FE_LAMPY_B")) + K.Wart(i_("FE_LAMPY_C"));   // świetlówki nad tablicami mechanika, ok. 25 W każda (zgadnięte)
        pobor += 2 * (Kabina.JasnoscLampki(K.Poz(i_("RADIO_LAMPA"))) + Kabina.JasnoscLampki(K.Poz(i_("FE_LAMPA"))));   // lampki na ramieniu ok. 50 W
        pobor += PoborMechanikaDod();   // nagrzewnica, wentylatory, oświetlenie przedziałów, kuchenka, gniazdo (SystemyMechanikObwody.cs)
        bool silnikKlap = K.Wl(i_("BEZP_KLAPY")) && K.Poz(i_("KLAPY")) != 1 && Math.Abs(s.Ster.Klapy - s.KlapyKat) > 0.002;
        if (silnikKlap) pobor += 60;
        for (int i = 0; i < 2; i++)
        {
            if (Rozruch[i] > 0) pobor += 300;
        }
        NapAku = Akumulator > 0.02 ? 22.5 + 2.5 * Math.Sqrt(Akumulator) : 0;
        if (zrodla > 0)
        {
            // prądnica silnika ok. 300 A, agregatu ok. 100 A (szacunek C); przeciążone źródła dobiera akumulator
            double ladowanie = aku ? 2 + (1 - Akumulator) * 60 : 0;
            double moc = pr * 300.0 + (genApu ? 100 : 0);
            double dane = Math.Min(moc, pobor + ladowanie);
            double udzial = dane / moc;
            PradGen[0] = Pradnica[0] ? 300 * udzial : 0; PradGen[1] = Pradnica[1] ? 300 * udzial : 0; PradGen[2] = genApu ? 100 * udzial : 0;
            if (pobor + ladowanie <= moc)
            {
                Napiecie = Jedn.Ku(Napiecie, 28.0, 10 * dt);
                if (aku) Akumulator = Math.Min(1, Akumulator + dt / 1800);
                PradAku = ladowanie;
            }
            else
            {
                double brak = pobor - moc;
                Napiecie = Jedn.Ku(Napiecie, aku && Akumulator > 0.02 ? 25.5 : 22, 10 * dt);
                if (aku && brak > 0) Akumulator = Math.Max(0, Akumulator - brak * dt / (34.0 * 3600));
                PradAku = aku ? -Math.Max(0, brak) : 0;
            }
        }
        else if (aku)
        {
            Akumulator = Math.Max(0, Akumulator - pobor * dt / (34.0 * 3600));   // 34 Ah (szacunek C)
            double cel = Akumulator > 0.02 ? 21.5 + 3.0 * Math.Sqrt(Akumulator) - pobor * 0.004 : 0;
            Napiecie = Jedn.Ku(Napiecie, Math.Max(0, cel), 10 * dt);
            PradGen[0] = PradGen[1] = PradGen[2] = 0; PradAku = -pobor;
        }
        else
        {   // akumulatory odłączone i żadna prądnica nie daje prądu: szyna martwa
            Napiecie = Jedn.Ku(Napiecie, 0, 10 * dt);
            PradGen[0] = PradGen[1] = PradGen[2] = 0; PradAku = 0;
        }
        bool prad = Napiecie > 18;
        Atmosfera.Stan(s.Poz.Y, out _, out _, out double tPowK);
        PaliwoMechanika(dt, s, prad);
        Agregat(dt, tPowK - 273.15);
        InstalacjeMechanika(dt, s, prad, tPowK - 273.15);
        RadioKrok(dt, s, prad);
        RadarKrok(dt, s);
        MisjaKrok(dt, s);
        PulpitKrok(dt, s, tPowK - 273.15, wLocie);   // SystemyPulpit.cs: ATA, interkom, IFF, szyby, Pitot, celownik
        KrokObrony(dt, s);   // ObronaOkretu.cs: okręt strzela do nas (przed KrokWroga, wspólna lista pocisków)
        KrokWroga(dt, s);
        KrokInstalacji(dt, s); SkutkiInstalacji(s);
        KrokZbiornikow(dt, s);   // SystemyZbiorniki.cs

        // ---------- dźwignie i zapłon ----------
        var st = s.Ster;
        st.Przepustnica[0] = K.Wart(i_("PRZEP_L")); st.Przepustnica[1] = K.Wart(i_("PRZEP_P"));
        st.Obroty[0] = K.Wart(i_("OBR_L")); st.Obroty[1] = K.Wart(i_("OBR_P"));
        st.TrymWys = K.Wart(i_("TRYM_W")); st.TrymKier = K.Wart(i_("TRYM_K")); st.TrymLot = K.Wart(i_("TRYM_L"));
        bool glowny = K.Poz(i_("ZAP_GL")) == 0;
        for (int i = 0; i < 2; i++)
        {
            var sil = s.Silniki[i];
            string L = i == 0 ? "L" : "P";
            int zap = K.Poz(i_($"ZAP_{L}"));
            bool iskrownikL = !Awarie.Contains(i == 0 ? Awaria.IskrownikL : Awaria.IskrownikP);
            bool iskra = glowny && (zap == 3 || zap == 2 || (zap == 1 && iskrownikL));
            double sprawnoscIskry = !iskra ? 0 : zap == 3 ? (iskrownikL ? 1 : 0.95) : 0.96;

            // mieszanka, sprężarka i powietrze gaźnika z kwadrantu mechanika (rys. 24)
            sil.Mieszanka = K.Poz(i_($"FE_MIES_{L}")); sil.BiegWysoki = K.Wl(i_($"FE_SPR_{L}")); sil.PowietrzeAlternatywne = K.Wl(i_($"FE_POW_{L}"));
            // paliwo: zbiornik wybrany zaworem silnika (rys. 26-5), pompa napędzana przez silnik albo pompa przetłaczająca przy HULL TANK
            int zr = ZrodloSilnika(i);
            bool jestPaliwo = zr >= 0 && PrzewodPaliwaCaly(i) && ZbiornikGal[zr] > 0.05 && (K.Poz(i_($"FE_PAL_SIL_{L}")) != 2 || PompaPrzetlPracuje[i] && !PompaNaSucho[i]);
            // po odcięciu silnik pije paliwo z przewodu (zużycie rzeczywiste, nie mniej niż na jałowym ok. 6 gal/h);
            // ciśnienie trzyma się, dopóki w przewodzie nie zostanie ok. 30%, potem spada do zera (pompa łapie powietrze)
            if (jestPaliwo) ZapasLinii[i] = ZapasLiniiGal;
            else if (Dziala[i]) ZapasLinii[i] = Math.Max(0, ZapasLinii[i] - dt * Math.Max(sil.ZuzycieKgS / KgNaGal, 6.0 / 3600));
            double udzialLinii = Math.Clamp(ZapasLinii[i] / (0.3 * ZapasLiniiGal), 0, 1);
            PaliwoDostepne[i] = ZapasLinii[i] > 0;
            bool pompaSil = !Awarie.Contains(i == 0 ? Awaria.PompaPaliwaL : Awaria.PompaPaliwaP) && sil.ObrotySilnika > 200;
            double pomoc = CisnieniePomocnicze(i, prad);
            double celP = (Math.Max(pompaSil ? 17 : 0, pomoc) + (pompaSil && pomoc > 0 ? 1 : 0)) * (jestPaliwo ? 1 : udzialLinii);
            CisnPaliwa[i] = Jedn.Ku(CisnPaliwa[i], celP, 20 * dt);
            // bez pompy silnikowej i pomocniczej silnik dławi się przy mocy (grawitacja wystarcza tylko na mały gaz)
            double glod = CisnPaliwa[i] >= 12 ? 1 : CisnPaliwa[i] < 3 ? Math.Clamp(1.2 - st.Przepustnica[i] * 2.5, 0, 1) : 0.6 + CisnPaliwa[i] / 30;
            if (!PaliwoDostepne[i]) glod = 0;

            // olej
            if (Awarie.Contains(i == 0 ? Awaria.WyciekOlejuL : Awaria.WyciekOlejuP) && Dziala[i]) Olej[i] = Math.Max(0, Olej[i] - dt / 420);
            double obr = sil.ObrotySilnika;
            double celOl = Dziala[i] ? Math.Min(85, 30 + obr / 2800 * 60) * Math.Clamp(Olej[i] / 0.35, 0, 1) * MnoznikCisnieniaOleju(i) : 0;   // zimny olej / rozrzedzony
            CisnOleju[i] = Jedn.Ku(CisnOleju[i], celOl, 15 * dt);
            double moc = Math.Max(0, sil.MocW / Jedn.Hp);
            // chłodnica oleju: zawór automatyczny trzyma ok. 75°C
            double celT = (tPow - 273.15) + (Dziala[i] ? (35 + moc / 1900 * 55) * (1.25 - 0.55 * Chlodnica[i]) : 0) + (Olej[i] < 0.35 ? (0.35 - Olej[i]) * 300 : 0);
            TempOleju[i] = Jedn.Ku(TempOleju[i], celT, dt * 0.4);
            if (Dziala[i] && CisnOleju[i] < 25 && obr > 600) Zuzycie[i] += dt * (obr / 2800) / 60;   // ok. minuty bez oleju na zatarcie
            if (Zuzycie[i] >= 1 && !sil.Zatarty)
            {
                sil.Zatarty = true; Dziala[i] = false;
                if (los.NextDouble() < 0.35) Wywolaj(i == 0 ? Awaria.PozarSilnikaL : Awaria.PozarSilnikaP, s);   // katalog F1
                Meldunki.Add($"Mechanik: {(i == 0 ? "lewy" : "prawy")} się zatarł! Chorągiewka, zapłon OFF!");
            }

            // pompka rozruchowa (tablica 3/5): paliwo do cylindrów, potrzebne ciśnienie z pompy przetłaczającej (HULL TANK) albo silnikowej
            bool zasRozr = prad && K.Wl(i_(Kabina.IdObwodu(Kabina.ObwRozruszniki)));   // STARTER RELAY
            if (zasRozr && K.Wl(i_($"FE_POMPKA_{L}")) && (pomoc > 5 || CisnPaliwa[i] > 6)) Pompka[i] = Math.Min(1.5, Pompka[i] + dt / 2.5);
            else Pompka[i] = Math.Max(0, Pompka[i] - dt / 30);
            if (PracaNaPompce[i] > 0) PracaNaPompce[i] = Math.Max(0, PracaNaPompce[i] - dt);
            // rozrusznik: przełącznik mechanika (trzymany) albo rozruch na polecenie (mechanik komputerowy)
            bool rozrAi = Rozruch[i] > 0;
            bool krec = zasRozr && (rozrAi || K.Wl(i_($"FE_ROZR_{L}")));
            // cewka BOOSTER: mocniejsza iskra, silnik łapie przy niższych obrotach i mniej dokładnej dawce z pompki (wielkość zgadnięta)
            bool cewka = prad && K.Wl(i_($"FE_CEWKA_{L}"));
            if (rozrAi) Rozruch[i] -= dt;
            // z samych akumulatorów rozrusznik silnika nie obróci (AN 01-35EE-1, s. 14): potrzebny agregat albo prądnica drugiego silnika
            bool zPradnicy = zrodla > 0;
            sil.MomentRozrusznika = krec && prad ? zPradnicy ? 1800 : 500 : 0;
            if (krec && prad && !zPradnicy && !Dziala[i]) Melduj($"rozrAku{i}", "Mechanik: z akumulatorów nie obrócę silnika, najpierw agregat i AUX GEN!", 20);
            if (krec && !Dziala[i] && iskra && obr > (cewka ? 110 : 140) && !sil.Zatarty)
            {
                bool zPompki = Pompka[i] > (cewka ? 0.15 : 0.3) && Pompka[i] < (cewka ? 1.45 : 1.3);
                bool zGaznika = sil.Mieszanka != 2 && CisnPaliwa[i] > 6 && PaliwoDostepne[i];
                if (zPompki || zGaznika)
                {
                    Dziala[i] = true; Rozruch[i] = Math.Min(Rozruch[i], 2.5);   // mechanik kręci jeszcze chwilę, aż silnik wejdzie na obroty (z postoju zaskakuje przy ~140 obr/min)
                    if (sil.Mieszanka == 2) PracaNaPompce[i] = 2 + 4 * Math.Min(1, Pompka[i]);
                    Pompka[i] = 0;
                    Meldunki.Add($"Mechanik: {(i == 0 ? "lewy" : "prawy")} zaskoczył.");
                }
            }
            if (rozrAi && Rozruch[i] <= 0 && !Dziala[i])
                Meldunki.Add($"Mechanik: {(i == 0 ? "lewy" : "prawy")} nie zaskoczył{(!iskra ? " — zapłon wyłączony" : !PaliwoDostepne[i] ? " — brak paliwa (zawór silnika?)" : Pompka[i] >= 1.3 ? " — zalany" : "")}.");
            if (sil.Mieszanka == 2) glod = PracaNaPompce[i] > 0 ? Math.Min(glod, 0.25) : 0;   // IDLE CUT-OFF: tylko na paliwie z pompki
            if (sil.Mieszanka == 2 && Dziala[i] && PracaNaPompce[i] <= 0 && !krec) Dziala[i] = false;   // IDLE CUT-OFF gasi silnik (AN)
            // silnik obracany wiatrem (w locie śmigło kręci go dalej) też gaśnie, gdy przez 2 s nie ma paliwa — wcześniej
            // stał „pracujący” z obrotami trzymanymi przez regulator i bez meldunku
            czasGlodu[i] = Dziala[i] && glod < 0.15 && !krec ? czasGlodu[i] + dt : 0;
            bool dzialalPrzed = Dziala[i];
            if (!iskra || sil.Zatarty || s.MasaPaliwaKg <= 0 || (obr < 250 && !krec) || (glod < 0.15 && obr < 900) || czasGlodu[i] > 2) Dziala[i] = false;
            // ponowne zaskoczenie bez rozrusznika: śmigło obraca silnik wiatrem, wraca paliwo (zawór, pompa) — jak w locie po przełączeniu zbiornika
            if (!dzialalPrzed && !Dziala[i] && iskra && obr > 400 && !sil.Zatarty && !krec && sil.Mieszanka != 2 && PaliwoDostepne[i] && glod >= 0.5 && s.MasaPaliwaKg > 0 && CzasLotu > 1)
            {
                Dziala[i] = true; czasGlodu[i] = 0;
                Meldunki.Add($"Mechanik: {(i == 0 ? "lewy" : "prawy")} zaskoczył z wiatraka.");
            }
            if (dzialalPrzed && !Dziala[i] && !sil.Zatarty && CzasLotu > 1)   // meldunek o zgaśnięciu (katalog awarii E10)
                Meldunki.Add($"Mechanik: {(i == 0 ? "lewy" : "prawy")} zgasł! " + (!iskra ? "Zapłon wyłączony." : !PaliwoDostepne[i] ? "Brak paliwa — zawór silnika / zbiornik." : sil.Mieszanka == 2 ? "Mieszanka na IDLE CUT-OFF." : "Spadło ciśnienie paliwa — zawór na HULL TANK, zbiornik."));
            // nadobroty (katalog E4): powyżej 3100 obr/min silnik się niszczy jak bez oleju, tylko szybciej
            if (Dziala[i] && obr > 3100) Zuzycie[i] += dt * (obr - 3100) / 600 / 60;
            CieploSilnika(i, dt, s, prad, tPow - 273.15);
            LimitySilnika(i, dt, s);   // SystemyLimitySilnika.cs
            st.Zaplon[i] = Dziala[i];
            sil.Sprawnosc = sprawnoscIskry * glod * (1 - 0.3 * Math.Clamp(Zuzycie[i], 0, 1)) * Kaszel(i, dt, obr, krec);

            // śmigło Curtiss Electric: tryb z przełącznika, chorągiewka spod klapki, bezpiecznik termiczny
            int tryb = K.Poz(i_($"SMIG_TRYB_{L}"));
            bool bezp = K.Wl(i_($"SMIG_BEZP_{L}"));
            bool chor = K.Wl(i_($"CHOR_{L}"));
            if (tryb is 0 or 3 || chor && sil.Beta < Silnik.BetaChor - 0.5) CzasInc[i] += dt; else CzasInc[i] = Math.Max(0, CzasInc[i] - dt * 0.5);
            if (CzasInc[i] > 20 && bezp)
            {
                K.Ustaw(i_($"SMIG_BEZP_{L}"), 0); CzasInc[i] = 0;
                Melduj($"bezp{i}", $"Mechanik: wyskoczył bezpiecznik śmigła {(i == 0 ? "lewego" : "prawego")} — za długo na INC/DEC.", 20);
            }
            sil.TrybSmigla = tryb;
            st.Choragiewka[i] = chor;   // Samolot przekazuje to do silnika
            sil.ZasilanieSkoku = prad && bezp && K.Wl(i_($"FE_SMIG_{L}"));
            if (tryb == 2 && sil.RegulatorUszkodzony && obr > 2950)
                Melduj($"reg{i}", $"Mechanik: {(i == 0 ? "lewy" : "prawy")} kręci {obr:F0}! Regulator nie trzyma — stały skok albo chorągiewka!", 45);
            if (Pradnica[i] == false && obr > 1300) Melduj($"prad{i}", $"Mechanik: prądnica {(i == 0 ? "lewego" : "prawego")} nie ładuje.", 600);
            if (Olej[i] < 0.6 && Dziala[i]) Melduj($"olej{i}", $"Mechanik: {(i == 0 ? "lewy" : "prawy")} — spada ciśnienie oleju, {CisnOleju[i]:F0} psi, temperatura {TempOleju[i]:F0}°C.", 50);
            if (CisnPaliwa[i] < 10 && Dziala[i] && Rozruch[i] <= 0) Melduj($"pal{i}", $"Mechanik: {(i == 0 ? "lewy" : "prawy")} — ciśnienie paliwa {CisnPaliwa[i]:F0} psi! {(MechanikAI ? "" : " Zawór silnika na HULL TANK!")}", 40);
        }
        if (pr == 0 && (s.Silniki[0].ObrotySilnika > 1300 || s.Silniki[1].ObrotySilnika > 1300))
            Melduj("brakpradu", $"Mechanik: obie prądnice nie ładują, jedziemy na akumulatorze ({Napiecie:F1} V). Wyłączcie co zbędne!", 240);

        // ---------- klapy: silnik elektryczny, przełącznik UP/OFF/DOWN ----------
        int kl = K.Poz(i_("KLAPY"));
        bool klapyZas = prad && K.Wl(i_("BEZP_KLAPY")) && !Awarie.Contains(Awaria.SilnikKlap);
        if (!klapyZas || kl == 1) st.Klapy = s.KlapyKat;
        else st.Klapy = kl == 2 ? 1 : 0;
        if (Awarie.Contains(Awaria.SilnikKlap) && K.Wl(i_("BEZP_KLAPY")))
        {   // po skasowaniu wyłącznika silnik rusza, ale wyłącznik znów wyskakuje przy ruchu (zwarcie w silniku)
            if (kl != 1 && Math.Abs((kl == 2 ? 1 : 0) - s.KlapyKat) > 0.01 && los.NextDouble() < dt * 0.6) K.Ustaw(i_("BEZP_KLAPY"), 0);
        }

        // ---------- podciśnienie i żyroskopy ----------
        double pompy = 0;
        // pompa na każdym silniku (katalog F9: awaria jednej strony, druga trzyma żyroskopy)
        if (s.Silniki[0].ObrotySilnika > 600 && !Awarie.Contains(Awaria.PompaPodcisnienia)) pompy += 1;
        if (s.Silniki[1].ObrotySilnika > 600 && !Awarie.Contains(Awaria.PompaPodcisnieniaP)) pompy += 1;
        Podcisnienie = Jedn.Ku(Podcisnienie, Math.Min(4.6, pompy * 2.9), 2 * dt);
        s.Q.Katy(out double kurs, out double poch, out double prze);
        double sila = Math.Clamp((Podcisnienie - 1.5) / 2.0, 0, 1);   // poniżej 3,5 inHg żyroskop słabnie
        double szum = (1 - sila) * 0.05;
        ZyroPrze += (prze - ZyroPrze) * Math.Min(1, dt * 3 * sila) + (los.NextDouble() - 0.45) * szum * dt * 4;
        ZyroPoch += (poch - ZyroPoch) * Math.Min(1, dt * 3 * sila) + (los.NextDouble() - 0.55) * szum * dt * 2;
        ZyroKurs += Math.IEEERemainder(kurs - ZyroKurs, 2 * Math.PI) * Math.Min(1, dt * 3 * sila) + (los.NextDouble() - 0.4) * szum * dt * 3;
        bool klK = K.Wl(i_("AP_KLATKA_K")), klH = K.Wl(i_("AP_KLATKA_H"));
        if (!klK) ZyroKursAp = kurs; else ZyroKursAp += Math.IEEERemainder(kurs - ZyroKursAp, 2 * Math.PI) * Math.Min(1, dt * 3 * sila);
        if (!klH) { ZyroPrzeAp = 0; ZyroPochAp = 0; }
        else { ZyroPrzeAp += (prze - ZyroPrzeAp) * Math.Min(1, dt * 3 * sila); ZyroPochAp += (poch - ZyroPochAp) * Math.Min(1, dt * 3 * sila); }
        if (pompy < 1.5 && Podcisnienie < 3.2 && (s.Silniki[0].ObrotySilnika > 600 || s.Silniki[1].ObrotySilnika > 600))
            Melduj("podc", $"Mechanik: podciśnienie {Podcisnienie:F1} inHg — horyzontom i żyrokompasowi nie ufać.", 300);

        // ---------- paliwo ----------
        string[] zb = { "", "", "przedni", "środkowy", "tylny" };
        if (Awarie.Contains(Awaria.WyciekPaliwa) && CzasLotu > 0 && ZbiornikWycieku >= 2 && ZbiornikGal[ZbiornikWycieku] > 1)
            Melduj("wyciek", $"Mechanik: cieknie zbiornik kadłubowy {zb[ZbiornikWycieku]} (ok. 80 gal/h) — zasilać silniki z niego (HULL TANK, {(ZbiornikWycieku == 2 ? "FORWARD" : ZbiornikWycieku == 3 ? "CENTER" : "AFT")}).", 400);
        // Na tablicy PBM-3D jest jeden przełącznik INVERTER i instrukcja nie opisuje zapasowej: ponowny rozruch po 10 s przerwy to założenie gry (C)
        przetwOff = Awarie.Contains(Awaria.Przetwornica) && !K.Wl(i_("FE_INWERTER")) ? przetwOff + dt : 0;
        if (przetwOff > PrzerwaPrzetwornicy) { Awarie.Remove(Awaria.Przetwornica); przetwOff = 0; Meldunki.Add("Mechanik: przetwornica odpoczęła — można włączyć INVERTER."); }
        if (Awarie.Contains(Awaria.Przetwornica) && K.Wl(i_("FE_INWERTER")) && CzasLotu > 0)
            Melduj("przetw", "Mechanik: przetwornica nie daje prądu zmiennego — kompasy i przyrządy elektryczne stoją. INVERTER OFF na 10 s i znowu ON!", 120);
        s.MasaPaliwaKg = SumaPaliwaKg;   // zbiorniki (SystemyMechanik.cs) są źródłem prawdy o paliwie
        s.PoleOporuDodatkowe = 0.15 * (Math.Pow(Oslony[0], 1.5) + Math.Pow(Oslony[1], 1.5)) + 0.03 * (Chlodnica[0] + Chlodnica[1]) + OporWlazow(s);
        // lampki ostrzegawcze paliwa (pulpit 3): ostatnie 10 % zbiornika (próg zgadnięty); zbiorników w komorach bombowych nie ma, więc tylko próba
        bool test = K.Wl(i_("TEST_PALIWA"));
        for (int k = 0; k < 8; k++)
        {
            int zbior = k < 2 ? k : k > 4 ? k - 3 : -1;
            LampkiPaliwa[k] = prad && ObwPaliwomierzy && (test || zbior >= 0 && ZbiornikGal[zbior] < 0.1 * PojemnoscGal[zbior]);     // FUEL LEVEL
        }

        AwarieF(dt, s, prad, tPow - 273.15);

        // ---------- autopilot (uproszczony Sperry A-3) ----------
        bool olejAp = s.Silniki[0].ObrotySilnika > 600 || s.Silniki[1].ObrotySilnika > 600;
        OlejAp = Jedn.Ku(OlejAp, olejAp ? 140 * OlejApZapas : 0, 40 * dt);
        bool chceAp = K.Wl(i_("AP")) && K.Wl(i_("AP_BLOKADA")) && prad;
        bool gotowy = klK && klH && OlejAp > 100 && sila > 0.5;
        if (chceAp && gotowy && !ApWlaczony) { ApWlaczony = true; apPoch = poch; }
        if (!chceAp || !gotowy) ApWlaczony = false;
        if (ApWlaczony)
        {
            apKurs = K.Wart(i_("KURS_AP")) * Jedn.Deg;
            double gZ = Math.Min(1, K.Wart(i_("AP_ZAWOR_1")) / 1.5), gW = Math.Min(1, K.Wart(i_("AP_ZAWOR_2")) / 1.5), gK = Math.Min(1, K.Wart(i_("AP_ZAWOR_3")) / 1.5);
            // Serwo steru wysokości dobiera wychylenie, nie siłę: od 115 kt potrzebuje na nie więcej siły (Samolot.Wychylenie), najwyżej tyle, co
            // jeden pilot, więc nadal da się je przemóc. Lotek i kierunku nie przeliczamy: trzymały dobrze przy każdej prędkości, a mocniejsze
            // lotki w turbulencji tylko bardziej szarpały i wolniej kończyły zakręt. Bez skrzydła po staremu: tu autopilot ma nie dawać rady.
            if (!s.Urwane[0] && !s.Urwane[1]) gW *= Math.Max(1, s.IasKt * s.IasKt / (s.VPelnySterWys * s.VPelnySterWys));
            double bladK = Math.IEEERemainder(apKurs - ZyroKursAp, 2 * Math.PI);
            double r = -s.Q.Obroc(s.Om).Y;   // prędkość zakrętu (w prawo +)
            double celPrze = Math.Clamp(bladK * ApK1 - r * ApK2, -0.30, 0.30);
            st.Przechylenie = Math.Clamp(st.Przechylenie + gZ * ((celPrze - ZyroPrzeAp) * 2.2 + s.Om.Z * 1.4), -1, 1);
            double celPoch = apPoch + Math.Abs(Math.Sin(ZyroPrzeAp)) * 0.12;   // w zakręcie trochę więcej pochylenia (jak przy ręcznym pilotażu)
            st.Pochylenie = Math.Clamp(st.Pochylenie + gW * ((celPoch - ZyroPochAp) * 5.0 - s.Om.X * 2.0), -1, 1);
            // ślizg w prawo (Beta > 0) kasuje prawy pedał; do 2026-12-21 znak był odwrotny i autopilot ślizg powiększał
            st.Kierunek = Math.Clamp(st.Kierunek + gK * (s.Beta * 2.0), -1, 1);
        }

        // ---------- losowe awarie ----------
        if (LosoweAwarie && wLocie && !s.NaWodzie)
        {
            DoAwarii -= dt;
            if (DoAwarii <= 0 && Awarie.Count < 3) { LosowaAwaria(s); NowyLos(false); }
        }
    }

    // ---- wskazania dla przyrządów (wysyłane w telemetrii) ----
    public bool PradDlaPrzyrzadow => Napiecie > 18 && K.Wl(Kabina.I("BEZP_PRZYRZ")) && K.Wl(Kabina.I("FE_INWERTER"))
        && !Awarie.Contains(Awaria.Przetwornica);
    /// <summary>Ile sekund przetwornica musi postać wyłączona, żeby ruszyć po awarii.</summary>
    public const double PrzerwaPrzetwornicy = 10;
    double przetwOff;
}
