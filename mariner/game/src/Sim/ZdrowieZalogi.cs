// Zdrowie członka załogi (od 2026-12-22, rozbudowa Sim/RanyZalogi.cs): rany siedmiu części ciała, krwawienie, ból, omdlenia i pierwsza pomoc.
// Liczy host, klienci dostają stan spakowany w 6 bajtach (Pakuj) razem z pozami. Zasady (wszystkie liczby to założenia gry, C):
//   - rana części ciała: 0 brak, 1 lekka, 2 ciężka, 3 krytyczna; nieopatrzona rana od pocisku krwawi, stłuczenie (uderzenie) tylko boli, lekkie przechodzi po 2 min;
//   - krew 1 → 0: poniżej 0,60 omdlenie, poniżej 0,30 śmierć. Jedna ciężka rana nogi: omdlenie po ok. 3 min, śmierć po ok. 5;
//   - ból narasta skokiem przy ranie i słabnie do poziomu wynikającego z ran; mocny skok (albo cios w głowę) = krótkie omdlenie 6–16 s;
//   - długie duże przeciążenie zamracza: zdrowy wytrzymuje ok. 4,5 g, wykrwawiony ok. 3 g; po spadku g budzi się po kilku sekundach;
//   - opatrunek (kolega 4 s, sam sobie 8 s, trzymając J) tamuje najgorszą krwawiącą ranę i podaje morfinę: ból o połowę mniejszy;
//   - opatrzony odzyskuje siły (płyny, odpoczynek) do krwi 0,80, a nieprzytomny budzi się powyżej 0,62.
using System;

namespace Mariner.Sim;

public enum CzescCiala { Glowa, Klatka, Brzuch, RekaL, RekaP, NogaL, NogaP }

public class ZdrowieZalogi
{
    public const int Czesci = 7, Bajtow = 6;
    /// <summary>Nazwa rany w zdaniu „ranny w …”.</summary>
    public static readonly string[] Gdzie = { "w głowę", "w klatkę piersiową", "w brzuch", "w lewą rękę", "w prawą rękę", "w lewą nogę", "w prawą nogę" };
    public static readonly string[] Nazwy = { "głowa", "klatka", "brzuch", "lewa ręka", "prawa ręka", "lewa noga", "prawa noga" };
    public const double KrewOmdlenia = 0.60, KrewPrzebudzenia = 0.62, KrewSmierci = 0.30, KrewPoPomocy = 0.80;
    public const double CzasOpatrunku = 4, CzasOpatrunkuSam = 8;
    static readonly double[] Tempo = { 0, 0.0007, 0.0022, 0.0050 };          // ubytek krwi na sekundę wg stopnia rany
    static readonly double[] MnKrwi = { 1.1, 1.2, 1.2, 0.8, 0.8, 1.0, 1.0 };
    static readonly double[] BolRany = { 0, 0.18, 0.42, 0.70 };

    public readonly byte[] Rana = new byte[Czesci];
    public readonly bool[] Krwawi = new bool[Czesci], Opatrzona = new bool[Czesci];
    public double Krew = 1, Bol;
    public double Zamroczenie;            // 0..1: od przeciążenia (1 = traci przytomność)
    public bool Zabity, Nieprzytomny;
    readonly double[] stluczenie = new double[Czesci];   // s od lekkiego stłuczenia (rana 1 bez krwi i opatrunku)
    public const double CzasStluczenia = 120;            // s (C): lekkie stłuczenie samo przechodzi
    double omdlenie;                      // s do przebudzenia (przy krwi powyżej progu)

    public bool Sprawny => !Zabity && !Nieprzytomny;
    public bool Zdrowy => Stopien == 0 && Krew > 0.999 && Bol < 0.001 && Zamroczenie < 0.001 && !Nieprzytomny;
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

    int R(CzescCiala c) => Rana[(int)c];
    double Slabosc => Math.Clamp((0.85 - Krew) / 0.35, 0, 1);

    // ---------------- skutki ----------------
    /// <summary>Mnożnik siły na sterach (dwie ręce, krew, ból). Nieprzytomny i zabity: 0.</summary>
    public double SilaRak => !Sprawny ? 0 : Math.Max(0.25, (Ramie(R(CzescCiala.RekaL)) + Ramie(R(CzescCiala.RekaP))) * (1 - 0.35 * Slabosc) * (1 - 0.25 * Bol));
    static double Ramie(int r) => r switch { 0 => 0.5, 1 => 0.40, 2 => 0.20, _ => 0.05 };
    /// <summary>Mnożnik chodu: noga boli, krew ubywa; z krytyczną raną nogi czołga się.</summary>
    public double Chod => !Sprawny ? 0 : Math.Max(0.2, Noga(R(CzescCiala.NogaL)) * Noga(R(CzescCiala.NogaP)) * (1 - 0.4 * Slabosc) * (R(CzescCiala.Brzuch) >= 2 || R(CzescCiala.Klatka) >= 2 ? 0.7 : 1));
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
        if (pocisk) { Krwawi[i] = true; Opatrzona[i] = false; }
        double skok = BolRany[Math.Min(3, stopien)];
        Bol = Math.Min(1, Bol + skok);
        // omdlenie z bólu i wstrząsu: cios w głowę najłatwiej
        double p = c == CzescCiala.Glowa ? 0.35 * stopien : Math.Max(0, Bol - 0.35) * 0.9;
        if (los.NextDouble() < p) Zemdlej(6 + 10 * los.NextDouble());
        return false;
    }

    public void Zabij() { Zabity = true; Nieprzytomny = false; Zamroczenie = 0; }

    public void Zemdlej(double s) { if (Zabity) return; Nieprzytomny = true; omdlenie = Math.Max(omdlenie, s); }

    /// <summary>Rana do opatrzenia: najmocniej krwawiąca; −1 = nic nie krwawi.</summary>
    public int DoOpatrzenia()
    {
        int best = -1; double bw = 0;
        if (Zabity) return -1;
        for (int i = 0; i < Czesci; i++) if (Krwawi[i] && Tempo[Rana[i]] * MnKrwi[i] is double w && w > bw) { bw = w; best = i; }
        return best;
    }

    /// <summary>Opatruje najgorszą krwawiącą ranę; zwraca jej numer albo −1.</summary>
    public int Opatrz()
    {
        int i = DoOpatrzenia();
        if (i < 0) return -1;
        Krwawi[i] = false; Opatrzona[i] = true;
        Bol *= 0.5;
        return i;
    }

    /// <summary>Upływ czasu; g = odczuwane przeciążenie „w głowę” (1 = lot poziomy).</summary>
    public void Krok(double dt, double g)
    {
        if (Zabity) return;
        double ubytek = 0, bolCel = 0;
        for (int i = 0; i < Czesci; i++)
        {
            if (Krwawi[i]) ubytek += Tempo[Rana[i]] * MnKrwi[i];
            else if (Rana[i] == 1 && !Opatrzona[i] && (stluczenie[i] += dt) > CzasStluczenia) { Rana[i] = 0; stluczenie[i] = 0; }
            bolCel = Math.Max(bolCel, BolRany[Rana[i]] * (Opatrzona[i] ? 0.35 : 0.8));
        }
        if (ubytek > 0) Krew -= ubytek * dt;
        else if (Krew < KrewPoPomocy) Krew = Math.Min(KrewPoPomocy, Krew + 0.0035 * dt);
        if (Krew <= KrewSmierci) { Zabij(); return; }
        Bol += (bolCel - Bol) * Math.Min(1, dt / (Bol > bolCel ? 12 : 30));
        if (bolCel == 0 && Bol < 0.002) Bol = 0;
        // przeciążenie: ponad wytrzymałość zamroczenie narasta w kilka sekund
        double prog = 4.5 - 1.5 * Slabosc, nad = g - (prog - 1);
        Zamroczenie = Math.Clamp(Zamroczenie + (nad > 0 ? 0.12 * nad : -0.35) * dt, 0, 1);
        if (Zamroczenie >= 1) Zemdlej(5);
        if (Krew < KrewOmdlenia) Nieprzytomny = true;
        if (!Nieprzytomny) return;
        omdlenie = Math.Max(0, omdlenie - dt);
        if (omdlenie <= 0 && Zamroczenie < 0.3 && Krew >= KrewPrzebudzenia) Nieprzytomny = false;
    }

    public void Ulecz()
    {
        Array.Clear(Rana); Array.Clear(Krwawi); Array.Clear(Opatrzona); Array.Clear(stluczenie);
        Krew = 1; Bol = Zamroczenie = omdlenie = 0; Zabity = Nieprzytomny = false;
    }

    // ---------------- sieć ----------------
    /// <summary>6 bajtów: rany 2 b × 7 + zabity + nieprzytomny, krwawi, opatrzona, krew, ból i zamroczenie po 4 b.</summary>
    public void Pakuj(Span<byte> b)
    {
        int m = 0, k = 0, o = 0;
        for (int i = 0; i < Czesci; i++) { m |= Rana[i] << (2 * i); if (Krwawi[i]) k |= 1 << i; if (Opatrzona[i]) o |= 1 << i; }
        b[0] = (byte)m; b[1] = (byte)(m >> 8 | (Zabity ? 64 : 0) | (Nieprzytomny ? 128 : 0));
        b[2] = (byte)k; b[3] = (byte)o;
        b[4] = (byte)Math.Round(Math.Clamp(Krew, 0, 1) * 255);
        b[5] = (byte)((int)Math.Round(Math.Clamp(Bol, 0, 1) * 15) | (int)Math.Round(Math.Clamp(Zamroczenie, 0, 1) * 15) << 4);
    }

    public void Rozpakuj(ReadOnlySpan<byte> b)
    {
        int m = b[0] | b[1] << 8;
        for (int i = 0; i < Czesci; i++) { Rana[i] = (byte)(m >> (2 * i) & 3); Krwawi[i] = (b[2] >> i & 1) != 0; Opatrzona[i] = (b[3] >> i & 1) != 0; }
        Zabity = (b[1] & 64) != 0; Nieprzytomny = (b[1] & 128) != 0;
        Krew = b[4] / 255.0; Bol = (b[5] & 15) / 15.0; Zamroczenie = (b[5] >> 4) / 15.0;
    }

    public byte[] Bajty() { var b = new byte[Bajtow]; Pakuj(b); return b; }
}
