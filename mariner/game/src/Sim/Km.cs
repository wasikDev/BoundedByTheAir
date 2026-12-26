// Karabin maszynowy Browning M2 .50 (AN-M2 lotniczy) na stanowiskach strzeleckich: kadencja, amunicja w skrzynce,
// nagrzewanie lufy i zacięcia, wymiana skrzynki; pocisk z oporem powietrza i grawitacją. Bez Godota (testy w konsoli).
// Stan km liczy komputer strzelca (jego spust, jego skrzynka); pozostali dostają tylko zdarzenia „ognia” (Siec.Ogien)
// i rysują te same serie u siebie. Trafienia w Zero zgłasza hostowi komputer strzelca (od 2026-12-22, Siec.WyslijTrafienie), skutki liczy host.
using System;

namespace Mariner.Sim;

public enum StanKm { Gotowy, Zaciety, Przeladowanie, WymianaSkrzynki, Pusty }

public class Km
{
    // AN-M2 .50 lotniczy: 750–850 strz./min (TM 9-225); pocisk M2/M8 45,9 g, v0 ≈ 2 840 ft/s (866 m/s) z lufy 36″
    public const double Kadencja = 800 / 60.0;     // strz./s
    public const double V0 = 866;                   // m/s
    public const int CoSmuga = 5;                   // taśma: co piąty smugowy (M1/M17 — typowe ładowanie lotnicze)
    // Stanowisko burtowe (AN 01-35ED-1, PDF s. 78): 350 szt. w skrzynce nad włazem + 50 w prowadnicy = 400 na początku lotu.
    // Zapasowe skrzynki (3 po 300 szt. na stanowisko) to założenie gry, instrukcja o nich nie mówi.
    public const int PelnyBurtowy = 350 + 50;
    public const int Skrzynka = 300, Zapas = 3;
    public const double CzasWymiany = 7.0, CzasPrzeladowania = 1.6;   // s: nowa taśma; szarpnięcie rączki zamka

    // wieżyczki Martin 250 (dziób, grzbiet, ogon): dwa km na wspólnym spuście, skrzynki w wieżyczce (przypuszczalnie 2 × 400 szt.),
    // zapas 3 skrzynki po 300 szt.: pusta wieżyczka bierze wszystkie (25 s), z jednej doniesionej dostaje 300 szt. (8 s)
    public int Lufy = 1, Poj = PelnyBurtowy;
    public double Wymiana = CzasWymiany;
    public int Amunicja = PelnyBurtowy, Skrzynki = Zapas;
    public double Cieplo;                           // 0 = zimna lufa; ~1 po ok. 150 strzałach ciągiem (ryzyko zacięcia rośnie)
    public StanKm Stan = StanKm.Gotowy;
    public double Czynnosc;                          // ile zostało z trwającej czynności (s)
    public int Wystrzelone;                          // licznik (do omówienia i testów)
    // każda lufa ma własny zegar: AN/M2 nie strzelają równo (750–850/min, zależnie od egzemplarza, smaru, napięcia taśmy),
    // więc w wieżyczce para km „pływa” w fazie zamiast dawać jedną serię 1600/min
    readonly double[] faza = { 0.999, 0.45 };
    readonly double[] tempoLufy = { 1, 1 };
    /// <summary>Lufy kolejnych strzałów z ostatniego Krok (0/1).</summary>
    public readonly System.Collections.Generic.List<int> LufyStrzalow = new();
    int nrNaboju;
    readonly Random los;

    public Km(int ziarno = 1) { los = new Random(ziarno); }

    /// <summary>Podwójny km wieżyczki.</summary>
    public static Km Wiezyczka(int ziarno) => new(ziarno) { Lufy = 2, Poj = 800, Amunicja = 800, Wymiana = 25.0 / 3 };

    /// <summary>Donoszenie (Gra/Amunicja.cs): przy km mieszczą się 3 zapasowe skrzynki.</summary>
    public bool PrzyjmieSkrzynke => Skrzynki < Zapas;
    /// <summary>Ile skrzynek weźmie wymiana: km burtowy zmienia jedną, wieżyczka dosypuje do pełna z tego, co jest.</summary>
    int IleSkrzynek => Lufy == 1 ? 1 : Math.Clamp((int)Math.Ceiling((Poj - Amunicja) / (double)Skrzynka), 1, Math.Max(1, Skrzynki));
    /// <summary>Nowy lot: pełny km i zapas, zimna lufa.</summary>
    public void Uzupelnij() { Amunicja = Poj; Skrzynki = Zapas; Stan = StanKm.Gotowy; Czynnosc = 0; Cieplo = 0; }

    /// <summary>Krok czasu: spust wciśnięty albo nie. Zwraca liczbę strzałów w tym kroku (0 przy zacięciu/pustej skrzynce).</summary>
    public int Krok(double dt, bool spust)
    {
        // lufa stygnie wykładniczo (τ ≈ 40 s w strumieniu powietrza przy włazie)
        Cieplo *= Math.Exp(-dt / 40.0);
        if (Stan is StanKm.Przeladowanie or StanKm.WymianaSkrzynki)
        {
            Czynnosc -= dt;
            if (Czynnosc <= 0)
            {
                if (Stan == StanKm.WymianaSkrzynki) { int ile = IleSkrzynek; Amunicja = Math.Min(Poj, (Lufy == 1 ? 0 : Amunicja) + ile * Skrzynka); Skrzynki = Math.Max(0, Skrzynki - ile); }
                Stan = Amunicja > 0 ? StanKm.Gotowy : StanKm.Pusty;
                Czynnosc = 0;
            }
            faza[0] = 0.999;
            return 0;
        }
        LufyStrzalow.Clear();
        if (!spust || Stan != StanKm.Gotowy)
        {   // pierwszy strzał od razu po naciśnięciu; druga lufa wchodzi z opóźnieniem ~1/2 okresu (różnie za każdym razem)
            faza[0] = 0.999; faza[1] = 0.35 + 0.3 * los.NextDouble();
            tempoLufy[0] = 0.97 + 0.04 * los.NextDouble(); tempoLufy[1] = 0.99 + 0.05 * los.NextDouble();
            return 0;
        }
        int n = 0;
        while (Amunicja > 0)
        {
            // następny strzał: lufa, której zegar pierwszy dojdzie do 1
            int b = -1; double tMin = double.MaxValue;
            for (int i = 0; i < Lufy; i++)
            {
                double t = (1 - faza[i]) / (Kadencja * tempoLufy[i]);
                if (t < tMin) { tMin = t; b = i; }
            }
            if (tMin > dt) { for (int i = 0; i < Lufy; i++) faza[i] += dt * Kadencja * tempoLufy[i]; break; }
            for (int i = 0; i < Lufy; i++) faza[i] += tMin * Kadencja * tempoLufy[i];
            dt -= tMin;
            faza[b] = 0;
            tempoLufy[b] = Math.Clamp(tempoLufy[b] + 0.01 * (los.NextDouble() - 0.5), 0.94, 1.06);   // ±2–3 % z cyklu na cykl
            LufyStrzalow.Add(b);
            n++; Amunicja--; Wystrzelone++; nrNaboju++;
            Cieplo += 1 / (150.0 * Lufy);
            // zacięcie: rzadkie na zimno, częste przy długich seriach (gorąca komora, samozapłon i wyrwane łuski)
            double p = 0.0004 + 0.02 * Math.Max(0, Cieplo - 0.8) * Math.Max(0, Cieplo - 0.8) * 25;
            if (los.NextDouble() < p) { Stan = StanKm.Zaciety; break; }
        }
        if (Amunicja == 0) Stan = StanKm.Pusty;
        return n;
    }

    /// <summary>Czy dany wystrzelony nabój (licząc od 1) jest smugowy.</summary>
    public bool Smugowy(int ktory) => ktory % CoSmuga == 0;
    public int NrNaboju => nrNaboju;

    /// <summary>Klawisz R: przy zacięciu szarpnięcie rączki zamka, przy pustej (albo na żądanie) — nowa skrzynka z zapasu.</summary>
    public bool Obsluga()
    {
        if (Stan == StanKm.Zaciety) { Stan = StanKm.Przeladowanie; Czynnosc = CzasPrzeladowania; return true; }
        if (Stan is StanKm.Gotowy or StanKm.Pusty && Skrzynki > 0 && (Lufy == 1 ? Amunicja < Skrzynka : Poj - Amunicja >= Skrzynka / 2))
        {   // wieżyczka dokłada taśmę do reszty (przy prawie pełnej szkoda skrzynki), km burtowy zmienia całą skrzynkę (resztę traci)
            Stan = StanKm.WymianaSkrzynki; Czynnosc = Wymiana * IleSkrzynek;
            if (Lufy == 1) Amunicja = 0;
            return true;
        }
        return false;
    }

    /// <summary>Stan dla innych graczy (opis w HUD): amunicja + 1000·skrzynki + 10000·stan.</summary>
    public int Pakuj() => Amunicja + 1000 * Skrzynki + 10000 * (int)Stan;
    public void Rozpakuj(int v) { Amunicja = v % 1000; Skrzynki = v / 1000 % 10; Stan = (StanKm)(v / 10000); }

    public string Opis() => Stan switch
    {
        StanKm.Zaciety => "ZACIĘCIE — R: rączka zamka",
        StanKm.Przeladowanie => $"przeładowanie… {Czynnosc:F1} s",
        StanKm.WymianaSkrzynki => $"nowa skrzynka… {Czynnosc:F0} s",
        StanKm.Pusty => Skrzynki > 0 ? "PUSTO — R: nowa skrzynka" : "PUSTO — brak zapasu, trzeba donieść skrzynkę ze stojaka",
        _ => $"{Amunicja} szt. · zapas {Skrzynki} skrz.{(Cieplo > 0.8 ? " · LUFA GORĄCA" : Cieplo > 0.5 ? " · lufa ciepła" : "")}",
    };
}

/// <summary>Pocisk .50 w locie (układ świata, m, m/s).</summary>
public struct Pocisk
{
    public W3 P, V;
    public double T;
    public bool Smuga;
    public bool Odbity;    // rykoszet od wody: tylko obraz, już w nic nie trafia
    public int Bron;       // indeks km (do rozstrzygania trafień i statystyk); 100+ = myśliwce, 200+ = okręt
    public byte Rodzaj;    // 0 = .50 M2, 1 = 20 mm Typ 99, 2 = 7,7 mm, 3 = 25 mm, 4 = 13,2 mm (RodzajBroni)

    // M2 ball: m 45,9 g, Ø 12,7 mm, Cd ≈ 0,30 (naddźwiękowo) → k = ½ρ·Cd·A/m
    public const double Masa = 0.0459, Cd = 0.30, Pole = 1.267e-4;
    // k/ρ dla rodzajów: .50 (45,9 g), 20 mm Typ 99 mod. 1 (128 g, Cd 0,35, Ø 20), 7,7 mm (11,8 g, Ø 7,7)
    static readonly double[] KPrzezRho = { 0.5 * Cd * Pole / Masa, 0.5 * 0.35 * 3.14e-4 / 0.128, 0.5 * 0.30 * 4.66e-5 / 0.0118,
        // okręt: 25 mm typ 96 (250 g, Cd 0,35), 13,2 mm typ 93 (52 g, Cd 0,30)
        0.5 * 0.35 * 4.91e-4 / 0.25, 0.5 * 0.30 * 1.37e-4 / 0.052,
        0, 0.5 * 0.25 * 1.267e-2 / 23 };   // odłamek nie lata jako pocisk; granat 127 mm (23 kg, Cd 0,25 zgadnięte)
    public static double OporPrzezRho(RodzajBroni r) => KPrzezRho[(int)r];
    public const double CzasZycia = 4.0, SmugaPali = 2.6;   // s; smuga M17 gaśnie ok. 1 800 m

    /// <summary>Krok lotu: opór (gęstość z wysokości) i ciążenie.</summary>
    public void Krok(double dt)
    {
        double rho = 1.225 * Math.Exp(-Math.Max(0, P.Y) / 8500);
        double v = V.Dl;
        double k = rho * KPrzezRho[Rodzaj];
        V = V - V * (k * v * dt) + new W3(0, -9.81 * dt, 0);
        P = P + V * dt;
        T += dt;
    }
}
