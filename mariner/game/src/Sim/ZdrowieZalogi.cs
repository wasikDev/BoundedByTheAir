// Zdrowie członka załogi (od 2026-12-22, rozbudowa Sim/RanyZalogi.cs): rany siedmiu części ciała, krwawienie, ból, omdlenia i pierwsza pomoc.
// Liczy host, klienci dostają stan spakowany w 13 bajtach (Pakuj) razem z pozami. Zasady (wszystkie liczby to założenia gry, C):
//   - rana części ciała: 0 brak, 1 lekka, 2 ciężka, 3 krytyczna; nieopatrzona rana od pocisku krwawi, stłuczenie (uderzenie) tylko boli, lekkie przechodzi po 2 min;
//   - krew 1 → 0: poniżej 0,60 omdlenie, poniżej 0,30 śmierć. Jedna ciężka rana nogi: omdlenie po ok. 3 min, śmierć po ok. 5;
//   - ból narasta skokiem przy ranie i słabnie do poziomu wynikającego z ran; mocny skok (albo cios w głowę) = krótkie omdlenie 6–16 s;
//   - długie duże przeciążenie zamracza: zdrowy wytrzymuje ok. 4,5 g, wykrwawiony ok. 3 g; po spadku g budzi się po kilku sekundach;
//   - każdy ma jeden opatrunek osobisty (J; działa jak mały z apteczki); resztę daje apteczka (Sim/Apteczka.cs, od 2026-12-26): opatrunki tamują,
//     morfina znosi ból (za dużo usypia i zabija), opaska uciskowa odcina krew od kończyny, sulfa zapobiega zakażeniu, maść leczy oparzenia;
//   - ciepło (od 2026-12-26, ZimnoZalogi.cs): przemoczony na wietrze stygnie, trzęsie się, słabnie, poniżej 31 °C mdleje, poniżej 27 °C umiera;
//   - opatrzony odzyskuje siły (płyny, odpoczynek) do krwi 0,80, a nieprzytomny budzi się powyżej 0,62.
using System;

namespace Mariner.Sim;

public enum CzescCiala { Glowa, Klatka, Brzuch, RekaL, RekaP, NogaL, NogaP }

public partial class ZdrowieZalogi
{
    public const int Czesci = 7, Bajtow = 13;
    /// <summary>Nazwa rany w zdaniu „ranny w …”.</summary>
    public static readonly string[] Gdzie = { "w głowę", "w klatkę piersiową", "w brzuch", "w lewą rękę", "w prawą rękę", "w lewą nogę", "w prawą nogę" };
    public static readonly string[] Nazwy = { "głowa", "klatka", "brzuch", "lewa ręka", "prawa ręka", "lewa noga", "prawa noga" };
    public const double KrewOmdlenia = 0.60, KrewPrzebudzenia = 0.62, KrewSmierci = 0.30, KrewPoPomocy = 0.80;
    public const double CzasOpatrunku = 4, CzasOpatrunkuSam = 8;
    static readonly double[] Tempo = { 0, 0.0007, 0.0022, 0.0050 };          // ubytek krwi na sekundę wg stopnia rany
    static readonly double[] MnKrwi = { 1.1, 1.2, 1.2, 0.8, 0.8, 1.0, 1.0 };
    static readonly double[] BolRany = { 0, 0.18, 0.42, 0.70 };
    // apteczka (C)
    public const double Przesiakanie = 0.3;                                  // mały opatrunek na krytycznej ranie: tyle krwi dalej ucieka
    public const double CzasZakazenia = 600, CzasOpaski = 900, CzasTabletek = 120;   // s
    public const double MorfinaCzas = 900, MorfinaWchlanianie = 20;          // s: zanik jednej dawki, czas do pełnego działania
    public const double MorfinaSen = 1.6, MorfinaSenGlowa = 0.8, MorfinaSmierc = 2.4;   // dawki w organizmie
    const double BolZakazenia = 0.55;

    public readonly byte[] Rana = new byte[Czesci];
    public readonly bool[] Krwawi = new bool[Czesci], Opatrzona = new bool[Czesci];
    public double Krew = 1, Bol;
    public double Zamroczenie;            // 0..1: od przeciążenia (1 = traci przytomność)
    public bool Zabity, Nieprzytomny;
    public readonly bool[] Opaska = new bool[Czesci];      // opaska uciskowa (tylko ręce i nogi)
    public readonly bool[] Przesiaka = new bool[Czesci];   // za mały opatrunek: krwawi dalej, wolniej
    public readonly bool[] Odkazona = new bool[Czesci];    // sulfanilamid albo jodyna w ranie
    public readonly bool[] Oparzona = new bool[Czesci];    // oparzenie bez maści
    public double Morfina;                                 // działające dawki
    public bool Zakazony, Pakiet = true;                   // rana się jątrzy; opatrunek osobisty jeszcze jest
    readonly double[] zakazenie = new double[Czesci], opaskaCzas = new double[Czesci]; double morfinaWchlania, tabletki = -1;   // tylko u hosta
    readonly double[] stluczenie = new double[Czesci];   // s od lekkiego stłuczenia (rana 1 bez krwi i opatrunku)
    public const double CzasStluczenia = 120;            // s (C): lekkie stłuczenie samo przechodzi
    public double Oddech = 1;             // 0..1 zapas powietrza pod wodą
    public bool Utopiony; double utopienie;   // zginął od wody; s bez powietrza (tylko u hosta)
    public const double CzasOddechu = 40, CzasOddechuNieprzytomny = 20, CzasUtoniecia = 45;   // s (C)
    double omdlenie;                      // s do przebudzenia (przy krwi powyżej progu)

    public bool Sprawny => !Zabity && !Nieprzytomny;
    public bool Zdrowy => Stopien == 0 && Krew > 0.999 && Bol < 0.001 && Zamroczenie < 0.001 && !Nieprzytomny && Cieplo > 36.5 && Mokry < 0.02 && !Koc && Oddech > 0.99;
    public bool Krwawiacy { get { if (!Zabity) foreach (var k in Krwawi) if (k) return true; return false; } }

    /// <summary>Stopień ogólny jak w RanyZalogi: 0 zdrowy, 1 ranny, 2 ciężko ranny, 3 zabity.</summary>
    public int Stopien
    {
        get
        {
            if (Zabity) return RanyZalogi.Zabity;
            int m = 0, suma = 0;
            foreach (var r in Rana) { m = Math.Max(m, r); suma += r; }
            return m == 0 && Krew > 0.85 ? 0 : m >= 2 || suma >= 4 || Krew < 0.7 ? RanyZalogi.Ciezko : RanyZalogi.Ranny;
        }
    }

    public static bool Konczyna(int i) => i >= (int)CzescCiala.RekaL;
    public int IleOpasek { get { int n = 0; foreach (var o in Opaska) if (o) n++; return n; } }
    double ProgSnu => R(CzescCiala.Glowa) >= 2 ? MorfinaSenGlowa : MorfinaSen;
    /// <summary>Śpi po morfinie: ani amoniak, ani opatrunek go nie obudzi.</summary>
    public bool SpiPoMorfinie => Nieprzytomny && Morfina >= ProgSnu - 0.1;

    int R(CzescCiala c) => Rana[(int)c];
    /// <summary>Rana odczuwana w kończynie: z opaską uciskową drętwieje jak ciężko ranna.</summary>
    int Rk(CzescCiala c) => Opaska[(int)c] ? Math.Max(2, (int)Rana[(int)c]) : Rana[(int)c];
    double UbytekRany(int i) => !Krwawi[i] || Opaska[i] ? 0 : Tempo[Rana[i]] * MnKrwi[i] * (Przesiaka[i] ? Przesiakanie : 1);
    double Slabosc => Math.Clamp((0.85 - Krew) / 0.35, 0, 1);

    // ---------------- skutki ----------------
    /// <summary>Mnożnik siły na sterach (dwie ręce, krew, ból). Nieprzytomny i zabity: 0.</summary>
    public double SilaRak => !Sprawny ? 0 : Math.Max(0.25, (Ramie(Rk(CzescCiala.RekaL)) + Ramie(Rk(CzescCiala.RekaP))) * (1 - 0.35 * Slabosc) * (1 - 0.25 * Bol) * (1 - 0.5 * Zimno));
    static double Ramie(int r) => r switch { 0 => 0.5, 1 => 0.40, 2 => 0.20, _ => 0.05 };
    /// <summary>Mnożnik chodu: noga boli, krew ubywa; z krytyczną raną nogi czołga się.</summary>
    public double Chod => !Sprawny ? 0 : Math.Max(0.2, Noga(Rk(CzescCiala.NogaL)) * Noga(Rk(CzescCiala.NogaP)) * (1 - 0.4 * Slabosc) * (1 - 0.45 * Zimno) * (R(CzescCiala.Brzuch) >= 2 || R(CzescCiala.Klatka) >= 2 ? 0.7 : 1));
    static double Noga(int r) => r switch { 0 => 1, 1 => 0.75, 2 => 0.45, _ => 0.28 };
    /// <summary>Drżenie rąk, rad.</summary>
    public double Drzenie => Zabity ? 0 : 0.010 * Bol + 0.006 * Slabosc + 0.004 * Math.Max(R(CzescCiala.RekaL), R(CzescCiala.RekaP));
    /// <summary>−1 lewa, +1 prawa, 0 nie utyka; do wyglądu chodu.</summary>
    public int Utyka => Math.Sign(R(CzescCiala.NogaP) - R(CzescCiala.NogaL));

    // ---------------- zdarzenia ----------------
    /// <summary>Nowa rana; pocisk = krwawi. Zwraca true, gdy zabity.</summary>
    public bool Zran(CzescCiala c, int stopien, bool pocisk, Random los)
    {
        if (Zabity || stopien <= 0) return Zabity;
        int i = (int)c;
        bool zycie = c is CzescCiala.Glowa or CzescCiala.Klatka or CzescCiala.Brzuch;
        // lekkie obicia i odpryski się nie sumują do śmierci: stłuczenie nie pogłębia rany, a zabić może dopiero cios co najmniej ciężki
        int suma = !pocisk && stopien == 1 ? Math.Max((int)Rana[i], 1) : Rana[i] + stopien;
        stluczenie[i] = 0;
        if (zycie && suma > 3 && stopien > 1) { Zabij(); return true; }
        Rana[i] = (byte)Math.Min(3, suma);
        if (pocisk) { Krwawi[i] = true; Opatrzona[i] = Przesiaka[i] = Odkazona[i] = false; zakazenie[i] = 0; }
        double skok = BolRany[Math.Min(3, stopien)];
        Bol = Math.Min(1, Bol + skok);
        // omdlenie z bólu i wstrząsu: cios w głowę najłatwiej
        double p = c == CzescCiala.Glowa ? 0.35 * stopien : Math.Max(0, Bol - 0.35) * 0.9;
        if (los.NextDouble() < p) Zemdlej(6 + 10 * los.NextDouble());
        return false;
    }

    public void Zabij() { Zabity = true; Nieprzytomny = false; Zamroczenie = 0; }

    public void Zemdlej(double s) { if (Zabity) return; Nieprzytomny = true; omdlenie = Math.Max(omdlenie, s); }

    /// <summary>Głowa pod wodą: wstrzymany oddech, potem utrata przytomności i śmierć. Nad wodą łapie powietrze w kilka sekund.</summary>
    public void KrokOddechu(double dt, bool podWoda)
    {
        if (Zabity) return;
        if (!podWoda) { Oddech = Math.Min(1, Oddech + dt / 6); utopienie = Math.Max(0, utopienie - dt); return; }
        Oddech = Math.Max(0, Oddech - dt / (Nieprzytomny ? CzasOddechuNieprzytomny : CzasOddechu));
        if (Oddech > 0) return;
        Zemdlej(15);
        if ((utopienie += dt) > CzasUtoniecia) { Zabij(); Utopiony = true; }
    }

    /// <summary>Oparzenie (ogień w kadłubie): boli i nie krwawi; samo nie przechodzi. Stopień 1 albo 2.</summary>
    public void Oparz(CzescCiala c, int stopien)
    {
        if (Zabity) return;
        int i = (int)c;
        Rana[i] = (byte)Math.Max((int)Rana[i], Math.Clamp(stopien, 1, 2));
        Oparzona[i] = true; stluczenie[i] = 0;
        Bol = Math.Min(1, Bol + BolRany[Math.Clamp(stopien, 1, 2)]);
    }

    /// <summary>Rana do opatrzenia: najmocniej krwawiąca; −1 = nic nie krwawi. maly: bez ran, na których mały opatrunek już leży.</summary>
    public int DoOpatrzenia(bool maly = false)
    {
        int best = -1; double bw = 0;
        if (Zabity) return -1;
        for (int i = 0; i < Czesci; i++)
            if (Krwawi[i] && !(maly && Przesiaka[i]) && Tempo[Rana[i]] * MnKrwi[i] * (Opaska[i] ? 0.01 : Przesiaka[i] ? Przesiakanie : 1) is double w && w > bw) { bw = w; best = i; }
        return best;
    }

    /// <summary>Opatruje najgorszą krwawiącą ranę pełnym opatrunkiem (bot); zwraca jej numer albo −1.</summary>
    public int Opatrz()
    {
        int i = DoOpatrzenia();
        if (i >= 0) Zatamuj(i);
        return i;
    }

    void Zatamuj(int i)
    {
        Krwawi[i] = Przesiaka[i] = Opaska[i] = false; Opatrzona[i] = true;
        opaskaCzas[i] = 0; Bol *= 0.8;
    }

    /// <summary>Opatrunek osobisty (J bez apteczki): jak mały z apteczki, na najgorszą ranę. Zwraca opis albo null.</summary>
    public string? OpatrunekOsobisty() => DoOpatrzenia(true) is >= 0 and var i ? Uzyj(SrodekMed.OpatrunekMaly, i) : null;

    /// <summary>Czy ten środek coś tu da; czesc bez znaczenia dla morfiny, tabletek i amoniaku. Morfina zawsze: za dużą dawkę też można podać.</summary>
    public bool Pasuje(SrodekMed s, int czesc)
    {
        if (Zabity) return false;
        if (Apteczka.Srodki[(int)s].Miejscowy && czesc is < 0 or >= Czesci) return false;
        return s switch
        {
            SrodekMed.Plaster => Krwawi[czesc] && Rana[czesc] == 1,
            SrodekMed.OpatrunekMaly => Krwawi[czesc] && !Przesiaka[czesc],
            SrodekMed.OpatrunekDuzy => Krwawi[czesc],
            SrodekMed.Opaska => Konczyna(czesc) && (Krwawi[czesc] || Opaska[czesc]),
            SrodekMed.Sulfanilamid => Rana[czesc] > 0 && (Krwawi[czesc] || Opatrzona[czesc]) && !Odkazona[czesc],
            SrodekMed.Masc => Oparzona[czesc],
            SrodekMed.Sulfadiazyna => !Nieprzytomny && tabletki < 0 && Stopien > 0,
            SrodekMed.Amoniak => Nieprzytomny,
            _ => true,
        };
    }

    /// <summary>Część ciała, której ten środek najbardziej pomoże; −1 = żadna.</summary>
    public int Najlepsza(SrodekMed s)
    {
        int best = -1; double bw = -1;
        for (int i = 0; i < Czesci; i++)
            if (Pasuje(s, i) && !(s == SrodekMed.Opaska && Opaska[i]) && UbytekRany(i) * 100 + Rana[i] is double w && w > bw) { bw = w; best = i; }
        return best;
    }

    /// <summary>Używa środka; zwraca opis do meldunku albo null, gdy nie ma na co (nic się nie zużywa).</summary>
    public string? Uzyj(SrodekMed s, int czesc)
    {
        if (!Pasuje(s, czesc)) return null;
        string gdzie = Apteczka.Srodki[(int)s].Miejscowy ? Nazwy[czesc] : "";
        switch (s)
        {
            case SrodekMed.Plaster: Zatamuj(czesc); Odkazona[czesc] = true; return $"plaster, {gdzie}";
            case SrodekMed.OpatrunekMaly:
                if (Rana[czesc] < 3) { Zatamuj(czesc); return $"mały opatrunek, {gdzie}"; }
                Przesiaka[czesc] = Opatrzona[czesc] = true;
                return $"mały opatrunek, {gdzie} — przesiąka, trzeba dużego";
            case SrodekMed.OpatrunekDuzy: Zatamuj(czesc); return $"duży opatrunek, {gdzie}";
            case SrodekMed.Opaska:
                Opaska[czesc] = !Opaska[czesc]; opaskaCzas[czesc] = 0;
                return Opaska[czesc] ? $"opaska uciskowa, {gdzie}" : $"opaska uciskowa zdjęta, {gdzie}";
            case SrodekMed.Morfina: morfinaWchlania += 1; return "morfina";
            case SrodekMed.Sulfanilamid: Odkazona[czesc] = true; zakazenie[czesc] = 0; return $"sulfanilamid, {gdzie}";
            case SrodekMed.Sulfadiazyna: tabletki = 0; return "sulfadiazyna";
            case SrodekMed.Masc: Oparzona[czesc] = false; if (!Krwawi[czesc]) Opatrzona[czesc] = Odkazona[czesc] = true; Bol *= 0.7; return $"maść na oparzenia, {gdzie}";
            default:
                if (Krew < KrewPrzebudzenia) return "amoniak — nie pomaga, stracił za dużo krwi";
                if (Cieplo < CieploPrzebudzenia) return "amoniak — nie pomaga, jest wyziębiony";
                if (Oddech < 0.5 || SpiPoMorfinie || Zamroczenie >= 0.3) return "amoniak — nie pomaga";
                omdlenie = 0; Nieprzytomny = false; return "amoniak";
        }
    }

    /// <summary>Morfina, tabletki, zakażenie i opaski uciskowe.</summary>
    void KrokLekow(double dt)
    {
        double w = Math.Min(morfinaWchlania, dt / MorfinaWchlanianie);
        morfinaWchlania -= w;
        Morfina = Math.Max(0, Morfina + w - dt / MorfinaCzas);
        if (Morfina >= MorfinaSmierc) { Zabij(); return; }
        if (Morfina >= ProgSnu) Zemdlej(5);
        if (tabletki >= 0 && (tabletki += dt) >= CzasTabletek)
        {
            tabletki = -1;
            for (int i = 0; i < Czesci; i++) if (Rana[i] > 0 && (Krwawi[i] || Opatrzona[i])) { Odkazona[i] = true; zakazenie[i] = 0; }
        }
        Zakazony = false;
        for (int i = 0; i < Czesci; i++)
        {
            if (Rana[i] >= 2 && (Krwawi[i] || Opatrzona[i]) && !Odkazona[i]) Zakazony |= (zakazenie[i] += dt) > CzasZakazenia;
            if (!Opaska[i]) continue;
            double przed = opaskaCzas[i]; opaskaCzas[i] += dt;
            if (przed <= CzasOpaski && opaskaCzas[i] > CzasOpaski) Rana[i] = (byte)Math.Min(3, Rana[i] + 1);   // za długo bez krwi
        }
    }

    /// <summary>Upływ czasu; g = odczuwane przeciążenie „w głowę” (1 = lot poziomy).</summary>
    public void Krok(double dt, double g)
    {
        if (Zabity) return;
        KrokLekow(dt);
        if (Zabity) return;
        double ubytek = 0, bolCel = Zakazony ? BolZakazenia : 0;
        for (int i = 0; i < Czesci; i++)
        {
            if (Krwawi[i]) ubytek += UbytekRany(i);
            else if (Rana[i] == 1 && !Opatrzona[i] && !Oparzona[i] && (stluczenie[i] += dt) > CzasStluczenia) { Rana[i] = 0; stluczenie[i] = 0; }
            bolCel = Math.Max(bolCel, BolRany[Rana[i]] * (Oparzona[i] ? 1 : Opatrzona[i] ? 0.55 : 0.8));
            if (Opaska[i]) bolCel = Math.Max(bolCel, 0.4);
        }
        bolCel *= 1 - 0.85 * Math.Min(1, Morfina);
        if (ubytek > 0) Krew -= ubytek * dt;
        else if (Krew < KrewPoPomocy && !Zakazony) Krew = Math.Min(KrewPoPomocy, Krew + 0.0035 * dt);
        if (Krew <= KrewSmierci) { Zabij(); return; }
        Bol += (bolCel - Bol) * Math.Min(1, dt / (Bol > bolCel ? Morfina > 0.3 ? 6 : 12 : 30));
        if (bolCel == 0 && Bol < 0.002) Bol = 0;
        // przeciążenie: ponad wytrzymałość zamroczenie narasta w kilka sekund
        double prog = 4.5 - 1.5 * Slabosc, nad = g - (prog - 1);
        Zamroczenie = Math.Clamp(Zamroczenie + (nad > 0 ? 0.12 * nad : -0.35) * dt, 0, 1);
        if (Zamroczenie >= 1) Zemdlej(5);
        if (Cieplo <= CieploSmierci) { Zabij(); return; }
        if (Krew < KrewOmdlenia || Cieplo < CieploOmdlenia) Nieprzytomny = true;
        if (!Nieprzytomny) return;
        omdlenie = Math.Max(0, omdlenie - dt);
        if (omdlenie <= 0 && Zamroczenie < 0.3 && Krew >= KrewPrzebudzenia && Cieplo >= CieploPrzebudzenia && Oddech > 0.5) Nieprzytomny = false;
    }

    public void Ulecz()
    {
        Array.Clear(Rana); Array.Clear(Krwawi); Array.Clear(Opatrzona); Array.Clear(stluczenie);
        Array.Clear(Opaska); Array.Clear(Przesiaka); Array.Clear(Odkazona); Array.Clear(Oparzona); Array.Clear(zakazenie); Array.Clear(opaskaCzas);
        Morfina = morfinaWchlania = 0; tabletki = -1; Zakazony = false; Pakiet = true;
        Cieplo = 37; Mokry = 0; Koc = false;
        Krew = 1; Bol = Zamroczenie = omdlenie = 0; Zabity = Nieprzytomny = false;
        Oddech = 1; Utopiony = false; utopienie = 0;
    }

    // ---------------- sieć ----------------
    /// <summary>13 bajtów: rany 2 b × 7 + zabity + nieprzytomny, krwawi, opatrzona, krew, ból i zamroczenie po 4 b, morfina (co 0,2) i opaski uciskowe po 4 b,
    /// przesiąka + opatrunek osobisty, odkażona + zakażony, oparzona + tabletki, ciepło 25–38 °C, przemoczenie 7 b + koc, oddech 7 b + utopiony. Czasy (wchłanianie, zakażenie, opaska) zna tylko host.</summary>
    public void Pakuj(Span<byte> b)
    {
        int m = 0, k = 0, o = 0;
        for (int i = 0; i < Czesci; i++) { m |= Rana[i] << (2 * i); if (Krwawi[i]) k |= 1 << i; if (Opatrzona[i]) o |= 1 << i; }
        b[0] = (byte)m; b[1] = (byte)(m >> 8 | (Zabity ? 64 : 0) | (Nieprzytomny ? 128 : 0));
        b[2] = (byte)k; b[3] = (byte)o;
        b[4] = (byte)Math.Round(Math.Clamp(Krew, 0, 1) * 255);
        b[5] = (byte)((int)Math.Round(Math.Clamp(Bol, 0, 1) * 15) | (int)Math.Round(Math.Clamp(Zamroczenie, 0, 1) * 15) << 4);
        int op = 0, p = Pakiet ? 128 : 0, od = Zakazony ? 128 : 0, sp = tabletki >= 0 ? 128 : 0;
        for (int i = 0; i < Czesci; i++) { if (Opaska[i]) op |= 1 << i; if (Przesiaka[i]) p |= 1 << i; if (Odkazona[i]) od |= 1 << i; if (Oparzona[i]) sp |= 1 << i; }
        b[6] = (byte)((int)Math.Round(Math.Clamp((Morfina + morfinaWchlania) * 5, 0, 15)) | op >> 3 << 4);
        b[7] = (byte)p; b[8] = (byte)od; b[9] = (byte)sp;
        b[10] = (byte)Math.Round(Math.Clamp((Cieplo - 25) / 13, 0, 1) * 255); b[11] = (byte)((int)Math.Round(Math.Clamp(Mokry, 0, 1) * 127) | (Koc ? 128 : 0));
        b[12] = (byte)((int)Math.Round(Math.Clamp(Oddech, 0, 1) * 127) | (Utopiony ? 128 : 0));
    }

    public void Rozpakuj(ReadOnlySpan<byte> b)
    {
        int m = b[0] | b[1] << 8;
        for (int i = 0; i < Czesci; i++) { Rana[i] = (byte)(m >> (2 * i) & 3); Krwawi[i] = (b[2] >> i & 1) != 0; Opatrzona[i] = (b[3] >> i & 1) != 0; }
        Zabity = (b[1] & 64) != 0; Nieprzytomny = (b[1] & 128) != 0;
        Krew = b[4] / 255.0; Bol = (b[5] & 15) / 15.0; Zamroczenie = (b[5] >> 4) / 15.0;
        Morfina = (b[6] & 15) / 5.0; Pakiet = (b[7] & 128) != 0; Zakazony = (b[8] & 128) != 0; tabletki = (b[9] & 128) != 0 ? Math.Max(tabletki, 0) : -1;
        Cieplo = 25 + b[10] * 13 / 255.0; Mokry = (b[11] & 127) / 127.0; Koc = (b[11] & 128) != 0;
        Oddech = (b[12] & 127) / 127.0; Utopiony = (b[12] & 128) != 0;
        for (int i = 0; i < Czesci; i++) { Opaska[i] = Konczyna(i) && (b[6] >> (4 + i - 3) & 1) != 0; Przesiaka[i] = (b[7] >> i & 1) != 0; Odkazona[i] = (b[8] >> i & 1) != 0; Oparzona[i] = (b[9] >> i & 1) != 0; }
    }

    public byte[] Bajty() { var b = new byte[Bajtow]; Pakuj(b); return b; }
}
