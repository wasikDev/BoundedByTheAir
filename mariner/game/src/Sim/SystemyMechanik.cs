// Instalacje obsługiwane ze stanowiska mechanika (bez Godota). Źródło: AN 01-35ED-1 sekcja I ust. 1f i 2b, rys. 9–12 i 24–28.
// Zbiorniki (rys. 9–11): kadłubowe przedni 274, środkowy 553, tylny 572 gal USA (PBM-3D: AN 01-35EE-1); zbiorniki eksploatacyjne w skrzydłach
// razem 504 gal (po 252). Silniki biorą paliwo ze zbiorników skrzydłowych (zawór SERVICE TANK), pompy przetłaczające
// dolewają z kadłuba, gdy w skrzydle spadnie do 175 gal (przełącznik AUTOMATIC, a potem do pełna), albo podają prosto do silnika (HULL TANK).
// Pompa pracująca 5 min na pustym zbiorniku przegrzewa się i pali (AN). Mieszanka AUTO RICH / AUTO LEAN / IDLE CUT-OFF,
// rozruch: IDLE CUT-OFF + pompka rozruchowa, po zaskoczeniu AUTO RICH (AN 2b(1)(a)). Osłony silników regulują
// temperaturę głowic, zawór automatyczny chłodnicy — temperaturę oleju. Agregat prądotwórczy uruchamiany linką.
// Założenia gry (C, brak danych w instrukcji): wydajność pomp przetłaczających 20 gal/min, model temperatury głowic,
// oblodzenie gaźnika przy wilgotnym powietrzu nad oceanem, prąd agregatu do 100 A. Opis: docs/STANOWISKO_MECHANIKA.md.
using System;

namespace Mariner.Sim;

public partial class Systemy
{
    public const double KgNaGal = 6.0 * 0.45359237;   // benzyna lotnicza ~6 lb/gal USA
    public static readonly double[] PojemnoscGal = { 252, 252, 274, 553, 572 };   // skrzydło L, P, kadłub przedni, środkowy, tylny
    public static double PelneZbiornikiKg { get { double g = 0; foreach (var z in PojemnoscGal) g += z; return g * KgNaGal; } }
    public static readonly string[] NazwyZbiornikow = { "skrzydło L", "skrzydło P", "kadłub przedni", "kadłub środkowy", "kadłub tylny" };
    public readonly double[] ZbiornikGal = new double[5];
    public int ZbiornikWycieku = -1;                    // 2..4 = FORWARD / CENTER / AFT (awaria WyciekPaliwa)
    bool zbiornikiGotowe;
    public readonly bool[] Dolewanie = new bool[2];          // pompa przetłaczająca uzupełnia skrzydło (AUTOMATIC)
    public readonly bool[] PompaPrzetlPracuje = new bool[2];
    public readonly bool[] PompaNaSucho = new bool[2];       // czerwone lampki (tablica 15)
    readonly double[] czasNaSucho = new double[2];
    readonly bool[] bylo175 = new bool[2];                   // zbiornik skrzydła już pod progiem automatu
    public readonly bool[] PaliwoDostepne = { true, true };
    // paliwo w przewodzie za zaworem silnika (rys. 26-5): przewód przez skrzydło do gondoli, odstojnik, pompa silnikowa,
    // gaźnik ciśnieniowy — ok. 1 litra. Po zamknięciu zaworu silnik pracuje, dopóki go nie wypije:
    // przy mocy startowej ok. 4 s, przelotowej ok. 10 s, na małym gazie ponad minutę.
    public const double ZapasLiniiGal = 0.25;
    public readonly double[] ZapasLinii = { ZapasLiniiGal, ZapasLiniiGal };
    readonly double[] czasGlodu = new double[2];             // s pracy bez paliwa (silnik obracany wiatrem)

    // silniki: temperatury, osłony, chłodnice, gaźnik
    public readonly double[] TempGlowic = { 40, 40 }, TempGaznika = { 15, 15 }, Oslony = { 0.5, 0.5 }, Chlodnica = { 0.5, 0.5 };
    public readonly double[] Przeplyw = new double[2];      // lb/h
    public readonly double[] Pompka = new double[2];        // paliwo z pompki rozruchowej w cylindrach (0..1,5; >1,3 zalany)
    public readonly double[] PracaNaPompce = new double[2];

    // elektryka (dla amperomierzy i woltomierza)
    public readonly double[] PradGen = new double[3];       // A: L, P, agregat
    public double PradAku;                                   // A: + ładowanie, − rozładowanie
    public readonly double[] NapGen = new double[3];
    public double NapAku;

    // agregat prądotwórczy
    public bool ApuPracuje;
    public double ApuObr, ApuTempOleju = 20, ApuCisnOleju, ApuTempGlowic = 20;
    bool linkaPoprz;

    // mechanik (komputer) obsługuje tablicę, gdy nikt nie stoi przy stanowisku mechanika
    public bool MechanikAI = true;
    /// <summary>Gdy podana (Gra), zbiera elementy ruszone przez mechanika komputerowego; opróżnia ją Gra.</summary>
    public System.Collections.Generic.List<int>? RuchyMechanika;
    double aiTimer;
    readonly int[] aiRozruchFaza = new int[2];

    bool W(string id) => K.Wl(Kabina.I(id));
    int Pz(string id) => K.Poz(Kabina.I(id));
    void U(string id, float v) => K.Ustaw(Kabina.I(id), v);

    public double SumaPaliwaKg { get { double g = 0; foreach (var z in ZbiornikGal) g += z; return g * KgNaGal; } }

    /// <summary>Rozkład paliwa po zbiornikach: najpierw skrzydła, potem kadłub od przodu (szacunek C).</summary>
    public void NapelnijZbiorniki(double kg)
    {
        double gal = kg / KgNaGal;
        for (int i = 0; i < 5; i++) { ZbiornikGal[i] = Math.Min(PojemnoscGal[i], gal); gal -= ZbiornikGal[i]; }
        zbiornikiGotowe = true;
    }

    void UstawMechanikaPoUstawieniu(bool silnikiPracuja)
    {
        foreach (var s in new[] { "L", "P" })
        {
            U($"FE_MIES_{s}", silnikiPracuja ? 0 : 2); U($"FE_POW_{s}", 0); U($"FE_SPR_{s}", 0);
            U($"FE_OSLONY_{s}", 1);
            U($"FE_GEN_{s}", 1); U($"FE_SMIG_{s}", 1); U($"FE_ZBIORNIK_{s}", 2); U($"FE_PAL_SIL_{s}", 1);
        }
        U("FE_AKU", 1); U("FE_INWERTER", 1); U("FE_PAL_KADL", 1); U("FE_PAL_KRZYZ", 0); U("FE_PAL_SPUST", 0);
        for (int i = 0; i < 2; i++)
        {
            Oslony[i] = silnikiPracuja ? 0.6 : 1; Chlodnica[i] = 0.5; Pompka[i] = 0; PracaNaPompce[i] = 0; aiRozruchFaza[i] = 0;
            czasNaSucho[i] = 0; ZapasLinii[i] = ZapasLiniiGal; czasGlodu[i] = 0; Dolewanie[i] = false; bylo175[i] = false;
        }
        ApuPracuje = false; ApuObr = 0; ApuCisnOleju = 0;
        ResetMechanikaObwody();
    }

    /// <summary>Zużycie paliwa od ostatniego kroku (Samolot odejmuje je od masy) — pobranie z właściwych zbiorników.</summary>
    void RozliczPaliwo(Samolot s)
    {
        if (!zbiornikiGotowe) { NapelnijZbiorniki(s.MasaPaliwaKg); return; }
        double zuz = SumaPaliwaKg - s.MasaPaliwaKg;
        if (zuz < -1 || zuz > 200) { NapelnijZbiorniki(s.MasaPaliwaKg); return; }   // nowa masa ustawiona z zewnątrz
        if (zuz <= 0) return;
        double z0 = s.Silniki[0].ZuzycieKgS, z1 = s.Silniki[1].ZuzycieKgS, suma = z0 + z1;
        for (int i = 0; i < 2; i++)
        {
            double cz = suma > 1e-9 ? zuz * (i == 0 ? z0 : z1) / suma : zuz / 2;
            Pobierz(ZrodloSilnika(i), cz / KgNaGal);
        }
    }

    /// <summary>Zbiornik, z którego pije silnik (−1 = brak): SERVICE TANK = własne skrzydło, HULL TANK = wybrany kadłubowy.</summary>
    int ZrodloSilnika(int i)
    {
        int sel = Pz(i == 0 ? "FE_PAL_SIL_L" : "FE_PAL_SIL_P");
        if (sel == 1) return i;
        if (sel == 2) { int k = Pz("FE_PAL_KADL"); return k > 0 ? 1 + k : -1; }
        return -1;
    }

    void Pobierz(int zb, double gal)
    {
        if (zb < 0) return;
        double z = Math.Min(ZbiornikGal[zb], gal);
        ZbiornikGal[zb] -= z;
        gal -= z;
        if (gal > 0)   // reszta (krok, w którym zbiornik się skończył) z największego — bez gubienia masy
        {
            int m = 0; for (int k = 1; k < 5; k++) if (ZbiornikGal[k] > ZbiornikGal[m]) m = k;
            ZbiornikGal[m] = Math.Max(0, ZbiornikGal[m] - gal);
        }
    }

    /// <summary>Paliwo: pompy przetłaczające, spust, ciśnienie z pomp skrzydłowych (wynik: ciśnienie pomocnicze dla silnika i).</summary>
    void PaliwoMechanika(double dt, Samolot s, bool prad)
    {
        bool zasPrzetl = prad && Obw(Kabina.ObwPrzetlaczanie);
        int kadl = Pz("FE_PAL_KADL");
        int zKadl = kadl > 0 ? 1 + kadl : -1;
        bool krzyz = Pz("FE_PAL_KRZYZ") == 1;
        bool[] sprawna = { !Awarie.Contains(Awaria.PompaPrzetlL), !Awarie.Contains(Awaria.PompaPrzetlP) };
        for (int i = 0; i < 2; i++)
        {
            string S = i == 0 ? "L" : "P";
            int sel = Pz($"FE_PAL_SIL_{S}");
            int zb = Pz($"FE_ZBIORNIK_{S}");
            // automat rusza, gdy poziom PRZECHODZI przez 175 gal przy AUTOMATIC i SERVICE TANK. Jeśli spadł niżej przy innym ustawieniu,
            // pompę trzeba pobudzić przełącznikiem TRANSFER PUMP STARTER (AN 01-35EE-1, opis tablicy 34) albo trzymać MANUAL
            bool automat = sel == 1 && zb == 2, nisko = ZbiornikGal[i] < 175;
            if (!automat) Dolewanie[i] = false;
            else if (nisko && !bylo175[i] || zasPrzetl && Pz("FE_PRZETL_START") == (i == 0 ? 0 : 2)) Dolewanie[i] = true;
            bylo175[i] = nisko;
            if (ZbiornikGal[i] >= PojemnoscGal[i] - 2) Dolewanie[i] = false;
            if (automat && nisko && !Dolewanie[i] && !MechanikAI)
                Melduj($"start34{i}", $"Mechanik: skrzydło {(i == 0 ? "lewe" : "prawe")} ma {ZbiornikGal[i]:F0} gal i nikt nie dolewa — TRANSFER PUMP STARTER {(i == 0 ? "w lewo" : "w prawo")}!", 120);
            bool chce = sel == 2 || sel == 1 && (zb == 0 || zb == 2 && Dolewanie[i]);
            bool pompa = sprawna[i] || krzyz && sprawna[1 - i];
            PompaPrzetlPracuje[i] = chce && zasPrzetl && pompa;
            bool sucho = PompaPrzetlPracuje[i] && (zKadl < 0 || ZbiornikGal[zKadl] <= 0.5);
            PompaNaSucho[i] = sucho;
            if (sucho && sprawna[i])
            {
                czasNaSucho[i] += dt;
                if (czasNaSucho[i] > 300) { Wywolaj(i == 0 ? Awaria.PompaPrzetlL : Awaria.PompaPrzetlP, s); Melduj($"przetl{i}", $"Mechanik: spaliła się pompa przetłaczająca {(i == 0 ? "lewa" : "prawa")} — chodziła na pustym zbiorniku.", 600); }
            }
            else czasNaSucho[i] = Math.Max(0, czasNaSucho[i] - dt * 0.2);
            if (PompaPrzetlPracuje[i] && sel == 1 && !sucho)
            {
                double gal = Math.Min(20.0 / 60 * dt, Math.Min(ZbiornikGal[zKadl], PojemnoscGal[i] - ZbiornikGal[i]));
                ZbiornikGal[zKadl] -= gal; ZbiornikGal[i] += gal;
            }
        }
        OproznianieZbiornikow(dt, zasPrzetl, zKadl, sprawna);
        if (Pz("FE_PAL_SPUST") == 1)
            for (int i = 0; i < 2; i++) ZbiornikGal[i] = Math.Max(0, ZbiornikGal[i] - 1.0 / 60 * dt);
        if (ApuPracuje) ZbiornikGal[2] = Math.Max(0, ZbiornikGal[2] - 0.05 / 60 * dt);
        if (Awarie.Contains(Awaria.WyciekPaliwa) && !wyciekZTrafien)   // z dziur po pociskach liczy SystemyZbiorniki.cs
        {
            // przeciek jednego zbiornika kadłubowego, ok. 80 gal/h (katalog awarii E1: było 1190 gal/h przy opisie 20).
            // Mechanik ratuje paliwo, zasilając silniki z cieknącego zbiornika (HULL TANK + wybór FORWARD/CENTER/AFT).
            if (ZbiornikWycieku < 0) { int m = 2; for (int k = 3; k < 5; k++) if (ZbiornikGal[k] > ZbiornikGal[m]) m = k; ZbiornikWycieku = m; }
            ZbiornikGal[ZbiornikWycieku] = Math.Max(0, ZbiornikGal[ZbiornikWycieku] - 80.0 / 3600 * dt);
        }
    }

    /// <summary>Ciśnienie z pompy przetłaczającej przy HULL TANK, psi. Pomp w zbiornikach skrzydeł PBM-3D nie ma (AN 01-35EE-1).</summary>
    double CisnieniePomocnicze(int i, bool prad)
    {
        string S = i == 0 ? "L" : "P";
        int sel = Pz($"FE_PAL_SIL_{S}");
        return sel == 2 && PompaPrzetlPracuje[i] && !PompaNaSucho[i] ? 17.5 : 0;
    }

    /// <summary>Temperatury głowic, osłony, chłodnice, gaźnik i oblodzenie dla silnika i.</summary>
    void CieploSilnika(int i, double dt, Samolot s, bool prad, double tPowC)
    {
        string S = i == 0 ? "L" : "P";
        var sil = s.Silniki[i];
        // osłony silnika (silnik elektryczny, pełny ruch ok. 12 s)
        int os = Pz($"FE_OSLONY_{S}");
        if (prad && PradSkrzydla(i) && Obw(i == 0 ? Kabina.ObwOslonyL : Kabina.ObwOslonyP) && os != 1) Oslony[i] = Math.Clamp(Oslony[i] + (os == 2 ? 1 : -1) * dt / 12, 0, 1);
        // chłodnica oleju: zawór termostatyczny bez obsługi i bez prądu (AN 01-35EE-1), trzyma ok. 75°C
        Chlodnica[i] = Jedn.Ku(Chlodnica[i], Math.Clamp(0.5 + (TempOleju[i] - 75) * 0.06, 0, 1), dt / 10);
        double moc = Math.Max(0, sil.MocW / Jedn.Hp) / Silnik.MocStartowaHp;
        double v = Math.Min(s.IasKt, 200);
        double chlodz = 0.35 + v / 150 * 0.65 + 0.6 * Oslony[i];
        double grzanie = Dziala[i] ? 25 + 270 * Math.Pow(moc, 0.8) * (sil.Mieszanka == 1 ? 1.12 : 1) * (sil.BiegWysoki ? 1.05 : 1) / chlodz : 0;
        TempGlowic[i] = Jedn.Ku(TempGlowic[i], tPowC + grzanie, Math.Abs(tPowC + grzanie - TempGlowic[i]) * dt / 45);
        double granica = Granice.Glowice(sil.Mp);
        if (TempGlowic[i] > granica && Dziala[i])
        {
            Zuzycie[i] += dt * (TempGlowic[i] - granica) / 40 / 60;
            Melduj($"cht{i}", $"Mechanik: głowice {(i == 0 ? "lewego" : "prawego")} {TempGlowic[i]:F0}°C — za gorąco!{(MechanikAI ? " Otwieram osłony." : "")}", 40);
        }
        // detonacja przy przeładowaniu (bieg wysoki nisko nad wodą)
        if (sil.Mp > sil.MpLimitUszk && Dziala[i])
        {
            Zuzycie[i] += dt * (sil.Mp - sil.MpLimitUszk) / 8 / 60;
            Melduj($"mp{i}", $"Mechanik: {(i == 0 ? "lewy" : "prawy")} ma {sil.Mp:F0} cali ładowania — za dużo, stuka!", 30);
        }
        // gaźnik: temperatura powietrza i oblodzenie (wilgotne powietrze nad oceanem — założenie gry)
        double przep = s.Ster.Przepustnica[i];
        TempGaznika[i] = Jedn.Ku(TempGaznika[i], tPowC + (sil.PowietrzeAlternatywne ? 28 : 2) - 6 * (1 - przep), dt * 0.5);
        if (sil.PowietrzeAlternatywne) sil.Oblodzenie = Math.Max(0, sil.Oblodzenie - dt / 25);
        else if (TempGaznika[i] > -8 && TempGaznika[i] < 10 && przep < 0.8 && sil.ObrotySilnika > 600) sil.Oblodzenie = Math.Min(1, sil.Oblodzenie + dt / 240 * (1 - przep * 0.5));
        else if (TempGaznika[i] > 12) sil.Oblodzenie = Math.Max(0, sil.Oblodzenie - dt / 120);
        if (sil.Oblodzenie > 0.25) Melduj($"lod{i}", $"Mechanik: {(i == 0 ? "lewy" : "prawy")} traci ładowanie — chyba lód w gaźniku.{(MechanikAI ? " Daję ciepłe powietrze." : "")}", 120);
        Przeplyw[i] = sil.ZuzycieKgS * 3600 / Jedn.Lb;
    }

    /// <summary>Agregat prądotwórczy: zapłon, zawór paliwa, linka rozrusznika.</summary>
    void Agregat(double dt, double tPowC)
    {
        bool zap = W("FE_APU_ZAP"), pal = W("FE_PAL_APU") && ZbiornikGal[2] > 0.5;
        bool linka = W("FE_APU_LINKA");
        if (linka && !linkaPoprz && !ApuPracuje)
        {
            ApuObr = 0.5;
            if (zap && pal && los.NextDouble() < (ApuTempGlowic > 60 || ApuTempOleju > 40 ? 0.85 : 0.5)) { ApuPracuje = true; Meldunki.Add("Agregat zaskoczył."); }
        }
        linkaPoprz = linka;
        if (ApuPracuje && (!zap || !pal)) ApuPracuje = false;
        ApuObr = Jedn.Ku(ApuObr, ApuPracuje ? 1 : 0, dt * (ApuPracuje ? 0.5 : 0.3));
        ApuCisnOleju = Jedn.Ku(ApuCisnOleju, ApuObr * 45, dt * 15);
        double obc = Math.Clamp(PradGen[2] / 100, 0, 1.2);
        // grzałka oleju (tablica 31): ok. +35°C, ciepły olej = pewniejszy rozruch (wydajność zgadnięta)
        double grz = Napiecie > 18 && W("FE_OLEJ_APU") ? 35 * (1 - ApuObr) : 0;
        ApuTempOleju = Jedn.Ku(ApuTempOleju, tPowC + ApuObr * (45 + 20 * obc) + grz, dt * (grz > 0 ? 0.3 : 0.15));
        ApuTempGlowic = Jedn.Ku(ApuTempGlowic, tPowC + ApuObr * (130 + 60 * obc), dt * 0.6);
    }

    /// <summary>Mechanik komputerowy: utrzymuje temperatury, paliwo i rozruch, gdy nikt nie stoi przy jego tablicy.</summary>
    void MechanikKomputer(double dt, Samolot s)
    {
        for (int i = 0; i < 2; i++)
        {   // rozruch na polecenie (U): pompka 2 s w IDLE CUT-OFF, kręcenie, po zaskoczeniu AUTO RICH (AN 2b(1)(a))
            string S = i == 0 ? "L" : "P";
            if (Rozruch[i] > 0 && aiRozruchFaza[i] == 0)
            {
                aiRozruchFaza[i] = 1;
                U($"FE_MIES_{S}", 2);
                if (Pz($"FE_PAL_SIL_{S}") is 0 or 3 or 4) U($"FE_PAL_SIL_{S}", MoznaZKadluba(i) ? 2 : 1);
                Pompka[i] = Math.Max(Pompka[i], 0.6);
            }
            if (aiRozruchFaza[i] == 1 && Dziala[i]) { U($"FE_MIES_{S}", 0); if (Pz($"FE_PAL_SIL_{S}") == 2 && ZbiornikGal[i] > 0.5) U($"FE_PAL_SIL_{S}", 1); aiRozruchFaza[i] = 0; }
            if (aiRozruchFaza[i] == 1 && Rozruch[i] <= 0) aiRozruchFaza[i] = 0;
        }
        if (apuDoRozruchu && Dziala[0] && Dziala[1] && (Pradnica[0] || Pradnica[1])) { U("FE_GEN_POM", 0); U("FE_APU_ZAP", 0); apuDoRozruchu = false; }
        aiTimer -= dt;
        if (aiTimer > 0) return;
        aiTimer = 0.5;
        // CO₂ do przedziałów zbiorników przed walką (AN: przy zbliżaniu się do strefy walki): myśliwce zauważone albo okręt bliżej niż 10 km (zgadnięte)
        if (!s.NaWodzie && !W("FE_CO2") && (WrogJest && wrogZauwazony || Misja.AtakTrwa && CelOdlM < 10000))
        {
            U("FE_CO2", 1);
            Meldunki.Add("Mechanik: puszczam CO₂ do przedziałów zbiorników.");
        }
        for (int i = 0; i < 2; i++)
        {   // pożar silnika: zawór paliwa OFF niezależnie od tego, czy bot-mechanik siedzi czy poszedł do naprawy (katalog F1)
            if (PozarSilnika[i] <= 0) continue;
            U(i == 0 ? "FE_OSLONY_L" : "FE_OSLONY_P", 0);   // osłony CLOSE: mniej powietrza dla ognia
            if (Pz(i == 0 ? "FE_PAL_SIL_L" : "FE_PAL_SIL_P") == 0) continue;
            U(i == 0 ? "FE_PAL_SIL_L" : "FE_PAL_SIL_P", 0);
            Meldunki.Add($"Mechanik: pożar {(i == 0 ? "lewego" : "prawego")} — odcinam paliwo (zawór OFF), zamykam osłony.");
        }
        for (int i = 0; i < 2; i++)
        {
            string S = i == 0 ? "L" : "P";
            var sil = s.Silniki[i];
            if (Dziala[i] && PozarSilnika[i] <= 0)
            {
                if (TempGlowic[i] > 205 && Oslony[i] < 1) U($"FE_OSLONY_{S}", 2);
                else if (TempGlowic[i] < 175 && Oslony[i] > 0.1 && s.IasKt > 60) U($"FE_OSLONY_{S}", 0);
                else if (s.IasKt <= 60 && Oslony[i] < 0.99) U($"FE_OSLONY_{S}", 2);   // na wodzie i przy rozbiegu: osłony otwarte
                else U($"FE_OSLONY_{S}", 1);
            }
            if (sil.Oblodzenie > 0.15) U($"FE_POW_{S}", 1); else if (sil.Oblodzenie < 0.01 && Pz($"FE_POW_{S}") == 1) U($"FE_POW_{S}", 0);
            if (Pz($"FE_SPR_{S}") == 1 && s.Poz.Y < 11500 * Jedn.Ft) U($"FE_SPR_{S}", 0);
            bool pompaSil = !Awarie.Contains(i == 0 ? Awaria.PompaPaliwaL : Awaria.PompaPaliwaP);
            // awaria pompy silnikowej: HULL TANK, wtedy silnik karmi pompa przetłaczająca (AN 01-35EE-1)
            if (!pompaSil && Dziala[i] && Pz($"FE_PAL_SIL_{S}") == 1 && PozarSilnika[i] <= 0 && MoznaZKadluba(i))
            {
                U($"FE_PAL_SIL_{S}", 2);
                Melduj($"pompaSil{i}", $"Mechanik: pompa paliwa {(i == 0 ? "lewego" : "prawego")} padła — zawór na HULL TANK, karmi go pompa przetłaczająca.", 600);
            }
            // automat dolewania przespał próg 175 gal: pobudzić pompę i puścić przełącznik
            bool wSkrzydle = Pz($"FE_ZBIORNIK_{S}") == 2 && Pz($"FE_PAL_SIL_{S}") == 1 && ZbiornikGal[i] < 175 && !Dolewanie[i] && MoznaZKadluba(i);
            if (wSkrzydle) U("FE_PRZETL_START", i == 0 ? 0 : 2);
            else if (Pz("FE_PRZETL_START") == (i == 0 ? 0 : 2)) U("FE_PRZETL_START", 1);
        }
        // zbiornik kadłubowy: przód → środek → tył; przy awarii pompy zawór krzyżowy
        int kadl = Pz("FE_PAL_KADL");
        if (kadl == 0 || ZbiornikGal[1 + kadl] <= 0.5)
            for (int k = 1; k <= 3; k++) if (ZbiornikGal[1 + k] > 0.5) { if (k != kadl) { U("FE_PAL_KADL", k); Melduj("kadl", $"Mechanik: przełączam na {NazwyZbiornikow[1 + k]}.", 5); } break; }
        if ((Awarie.Contains(Awaria.PompaPrzetlL) || Awarie.Contains(Awaria.PompaPrzetlP)) && Pz("FE_PAL_KRZYZ") == 0) U("FE_PAL_KRZYZ", 1);
    }

    /// <summary>Wskazanie woltomierza mechanika wg przełącznika (tablica 14).</summary>
    public double Woltomierz => Pz("FE_VOLT") switch { 0 => NapGen[2], 1 => NapGen[0], 3 => NapGen[1], 4 => NapAku, 5 => Napiecie, _ => 0 };
}
