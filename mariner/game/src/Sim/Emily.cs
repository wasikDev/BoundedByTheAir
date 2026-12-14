// Kawanishi H8K2 „Emily” — japońska łódź latająca na patrolu (Pacyfik 1944). Liczy host; bez Godota (testy w konsoli).
// Lot uproszczony (punkt masowy: zakręty skoordynowane, przechylenie do 35°, prędkość i wysokość z ograniczeniami),
// zachowanie jak przy prawdziwych spotkaniach patrolowców: podejście z boku, przejścia równoległym kursem 300–500 m od nas
// z ogniem stanowisk burtowych i wieżyczek, odejście, nawrót na drugą burtę; uszkodzona albo po kilku przejściach ucieka.
// Uzbrojenie H8K2: 5 × 20 mm Typ 99 (dziób, grzbiet, ogon, bąble burtowe), 2 × 7,7 mm Typ 92 (burty przodu).
// Trafienia: silniki (dym, pożar, stop), zbiorniki skrzydła (pożar → skrzydło się przepala), kadłub/załoga (słabszy ogień).
using System;
using System.Collections.Generic;

namespace Mariner.Sim;

public enum EtapEmily { Brak, Podejscie, Przejscie, Odejscie, Ucieczka, Spada, Zatonela }

public class Emily
{
    // ---- dane H8K2 ----
    public const double Rozpietosc = 38.0, Dlugosc = 28.13;
    public const double VMax = 465 / 3.6, VPrzelot = 160 * Jedn.Kt, VMin = 110 * Jedn.Kt;   // m/s
    public const double PrzechylenieMax = 35 * Math.PI / 180;

    public enum Rodzaj : byte { Km50 = 0, Dzialko20 = 1, Km77 = 2 }

    /// <summary>Stanowisko strzeleckie Emily: miejsce w układzie ciała (X prawo, Y góra, −Z przód), kierunek środka pola ostrzału, półkąt.</summary>
    public sealed class Stanowisko
    {
        public string Nazwa = "";
        public W3 Miejsce, Os;
        public double PolKat, ElMin = -1.6;
        public Rodzaj Bron;
        public double Az, El;            // kąt lufy w układzie ciała (az 0 = przód, + w lewo)
        public bool Ogien;
        public double Seria, Przerwa;    // s do końca serii / przerwy
        public double BladAz, BladEl;    // błąd celowania strzelca (wolno zmienny)
        public double Ulamek;
        public int Nr;
        public bool Zywy = true;         // strzelec ranny/stanowisko zniszczone
    }

    public readonly Stanowisko[] Stanowiska =
    {
        new() { Nazwa = "dziób", Miejsce = new W3(0, 0.9, -13.4), Os = new W3(0, 0, -1), PolKat = 1.15, Bron = Rodzaj.Dzialko20 },
        new() { Nazwa = "grzbiet", Miejsce = new W3(0, 3.1, -5.5), Os = new W3(0, 1, 0), PolKat = 1.66, ElMin = -0.12, Bron = Rodzaj.Dzialko20 },
        new() { Nazwa = "ogon", Miejsce = new W3(0, 1.6, 14.3), Os = new W3(0, 0, 1), PolKat = 1.05, Bron = Rodzaj.Dzialko20 },
        new() { Nazwa = "bąbel lewy", Miejsce = new W3(-1.45, 0.9, 4.5), Os = new W3(-1, 0, 0), PolKat = 1.05, Bron = Rodzaj.Dzialko20 },
        new() { Nazwa = "bąbel prawy", Miejsce = new W3(1.45, 0.9, 4.5), Os = new W3(1, 0, 0), PolKat = 1.05, Bron = Rodzaj.Dzialko20 },
        new() { Nazwa = "burta lewa przód", Miejsce = new W3(-1.45, 0.6, -6.5), Os = new W3(-1, 0, 0), PolKat = 0.9, Bron = Rodzaj.Km77 },
        new() { Nazwa = "burta prawa przód", Miejsce = new W3(1.45, 0.6, -6.5), Os = new W3(1, 0, 0), PolKat = 0.9, Bron = Rodzaj.Km77 },
    };

    public static double Kadencja(Rodzaj r) => r switch { Rodzaj.Dzialko20 => 520 / 60.0, Rodzaj.Km77 => 600 / 60.0, _ => Km.Kadencja };
    public static double V0(Rodzaj r) => r switch { Rodzaj.Dzialko20 => 600, Rodzaj.Km77 => 745, _ => Km.V0 };
    public static int CoSmuga(Rodzaj r) => r == Rodzaj.Dzialko20 ? 3 : 4;

    // ---- stan ----
    public EtapEmily Etap = EtapEmily.Brak;
    public W3 P, Vw;                      // świat
    public double Kurs, Poch, Prze;       // rad (kurs jak busola)
    public double V = VPrzelot;
    public Kw Q = Kw.I;
    public readonly double[] Silnik = new double[4];     // uszkodzenie 0..1 (1 = stoi); kolejno od lewej skrajnej
    public readonly bool[] SilnikPali = new bool[4];
    public double PozarSkrzydla;          // 0..1; przy 1 skrzydło przepalone → spada
    public int PozarStrona;               // −1 lewe, +1 prawe
    public double Kadlub;                 // trafienia w kadłub (załoga, instalacje)
    public int Trafien, TrafienNas;       // nasze trafienia w nią; jej trafienia w nas (licznik dla omówienia)
    public int Przejscia;
    public int Strona = 1;                // po której naszej burcie idzie przejście: +1 prawa, −1 lewa
    double czasEtapu, czasSpadania, wysZadana;
    readonly Random los;

    public Emily(int ziarno) { los = new Random(ziarno); }

    public bool Jest => Etap != EtapEmily.Brak && Etap != EtapEmily.Zatonela;
    public bool Walczy => Etap is EtapEmily.Podejscie or EtapEmily.Przejscie or EtapEmily.Odejscie;
    public int Dzialajace { get { int n = 0; foreach (var s in Silnik) if (s < 1) n++; return n; } }

    /// <summary>Pojawia się w odległości odl [m] od nas, z kierunku namiar [rad, rzeczywisty], na naszej wysokości.</summary>
    public void Pojaw(W3 nasza, double namiar, double odl)
    {
        P = new W3(nasza.X + Math.Sin(namiar) * odl, Math.Max(150, nasza.Y + (los.NextDouble() - 0.5) * 200), nasza.Z - Math.Cos(namiar) * odl);
        Kurs = namiar + Math.PI; Poch = Prze = 0; V = VPrzelot;
        Etap = EtapEmily.Podejscie; czasEtapu = 0; Przejscia = 0;
        Strona = los.Next(2) == 0 ? -1 : 1;
        Array.Clear(Silnik); Array.Clear(SilnikPali); PozarSkrzydla = 0; Kadlub = 0; Trafien = TrafienNas = 0;
        foreach (var s in Stanowiska) { s.Zywy = true; s.Ogien = false; s.Az = 0; s.El = 0; }
        Q = Kw.ZKatow(Kurs, 0, 0);
    }

    /// <summary>Krok: lot i zachowanie, celowanie stanowisk w nas. Zwraca strzały do wystrzelenia w tym kroku.</summary>
    public void Krok(double dt, W3 nasP, W3 nasV, List<(int St, W3 Wylot, W3 Vpocisku, bool Smuga)> strzaly)
    {
        if (!Jest) return;
        czasEtapu += dt;
        var doNas = nasP - P;
        double odl = doNas.Dl;
        double nasKurs = Math.Atan2(nasV.X, -nasV.Z);
        double nasV0 = Math.Max(30, Math.Sqrt(nasV.X * nasV.X + nasV.Z * nasV.Z));
        var przodNas = new W3(Math.Sin(nasKurs), 0, -Math.Cos(nasKurs));
        var prawoNas = new W3(Math.Cos(nasKurs), 0, Math.Sin(nasKurs));
        double kursZ = Kurs, vZ = VPrzelot;
        wysZadana = nasP.Y;
        bool uszkodzona = Dzialajace <= 2 || PozarSkrzydla > 0 || Kadlub > 60;

        switch (Etap)
        {
            case EtapEmily.Podejscie:
            {   // punkt 450 m od naszej burty, 500 m za nami; leci tam, potem wyrównuje kurs
                var cel = nasP + prawoNas * (450 * Strona) - przodNas * 500;
                var d = cel - P;
                kursZ = Math.Atan2(d.X, -d.Z);
                vZ = Math.Min(VMax, nasV0 + 25);
                if (d.Dl < 350) { Etap = EtapEmily.Przejscie; czasEtapu = 0; }
                if (czasEtapu > 240) { Etap = EtapEmily.Ucieczka; czasEtapu = 0; }
                break;
            }
            case EtapEmily.Przejscie:
            {   // równoległe przejście 300–500 m od burty, trochę szybciej od nas: od tyłu do przodu
                double wzdl = W3.Dot(P - nasP, przodNas), wpop = W3.Dot(P - nasP, prawoNas);
                double cel = 380 * Strona;
                kursZ = nasKurs + Math.Clamp((cel - wpop) * 0.004, -0.5, 0.5);
                vZ = Math.Min(VMax, nasV0 + 14);
                if (wzdl > 700 || czasEtapu > 150)
                {
                    Przejscia++; czasEtapu = 0;
                    Etap = uszkodzona || Przejscia >= 3 ? EtapEmily.Ucieczka : EtapEmily.Odejscie;
                }
                break;
            }
            case EtapEmily.Odejscie:
                // odbija od nas, potem nawraca na drugą burtę
                kursZ = nasKurs + Strona * 1.0;
                vZ = Math.Min(VMax, nasV0 + 20);
                if (czasEtapu > 35) { Strona = -Strona; Etap = uszkodzona ? EtapEmily.Ucieczka : EtapEmily.Podejscie; czasEtapu = 0; }
                break;
            case EtapEmily.Ucieczka:
            {
                kursZ = Math.Atan2(-doNas.X, doNas.Z);   // od nas
                vZ = VMax;
                wysZadana = Math.Max(60, P.Y - 100);     // nisko nad wodą, w dym
                if (odl > 16000) Etap = EtapEmily.Brak;
                break;
            }
            case EtapEmily.Spada:
                czasSpadania += dt;
                break;
        }

        // ---- lot ----
        double vMax = VMax * (0.55 + 0.45 * Dzialajace / 4.0);
        if (Etap == EtapEmily.Spada)
        {
            Prze += (PozarStrona >= 0 ? 1 : -1) * 0.35 * dt;
            Poch = Math.Max(-1.0, Poch - 0.12 * dt);
            V = Math.Min(V + 4 * dt, 95);
            Kurs += 9.81 * Math.Tan(Math.Clamp(Prze, -1.3, 1.3)) / Math.Max(30, V) * dt * 0.5;
        }
        else
        {
            vZ = Math.Clamp(vZ, VMin, vMax);
            V += Math.Clamp(vZ - V, -2.5 * dt, 1.2 * dt);
            double dk = Math.IEEERemainder(kursZ - Kurs, 2 * Math.PI);
            double przeZ = Math.Clamp(dk * 2.0, -PrzechylenieMax, PrzechylenieMax);
            // nierówny ciąg (silniki z jednej strony): odchylenie i trochę przechylenia
            double asym = (Silnik[2] >= 1 ? 1 : 0) + (Silnik[3] >= 1 ? 1 : 0) - (Silnik[0] >= 1 ? 1 : 0) - (Silnik[1] >= 1 ? 1 : 0);
            przeZ += asym * 0.05;
            Prze += Math.Clamp(przeZ - Prze, -0.26 * dt, 0.26 * dt);
            Kurs += 9.81 * Math.Tan(Prze) / V * dt;
            double vy = Math.Clamp((wysZadana - P.Y) * 0.05, -6, 5);
            Poch += Math.Clamp(Math.Asin(Math.Clamp(vy / V, -0.3, 0.3)) - Poch, -0.1 * dt, 0.1 * dt);
            if (PozarSkrzydla > 0)
            {
                PozarSkrzydla += dt / 70;   // skrzydło przepala się w ok. 70 s
                if (PozarSkrzydla >= 1) { Etap = EtapEmily.Spada; czasSpadania = 0; }
            }
        }
        Kurs = (Kurs % (2 * Math.PI) + 2 * Math.PI) % (2 * Math.PI);
        Q = Kw.ZKatow(Kurs, Poch, Prze);
        Vw = Q.Obroc(new W3(0, 0, -V));
        P = P + Vw * dt;
        if (Etap == EtapEmily.Spada && P.Y <= 0) { Etap = EtapEmily.Zatonela; P = new W3(P.X, 0, P.Z); }

        // ---- strzelcy ----
        foreach (var s in Stanowiska) s.Ogien = false;
        if (Etap is EtapEmily.Spada or EtapEmily.Zatonela or EtapEmily.Brak) return;
        double sprawnosc = Math.Clamp(1 - Kadlub / 120, 0.3, 1);
        foreach (var s in Stanowiska)
        {
            // błąd celowania: wolno błądzi (τ 2 s), σ ≈ 9 mrad, gorzej przy przechyle i uszkodzeniach
            double sig = (0.009 + 0.01 * Math.Abs(Prze)) / sprawnosc;
            s.BladAz += (-s.BladAz / 2.0) * dt + sig * Math.Sqrt(dt) * Gauss();
            s.BladEl += (-s.BladEl / 2.0) * dt + sig * Math.Sqrt(dt) * Gauss();
            if (!s.Zywy) continue;
            var wylotSw = P + Q.Obroc(s.Miejsce);
            double v0 = V0(s.Bron);
            // wyprzedzenie: pocisk dostaje prędkość Emily, więc celujemy względną prędkością; opad z czasu lotu
            var r = nasP - wylotSw;
            double t = r.Dl / (v0 * 0.85);
            var celSw = r + (nasV - Vw) * t + new W3(0, 0.5 * 9.81 * t * t, 0);
            var celC = Q.OdwrocObroc(celSw).Norm();
            double kat = Math.Acos(Math.Clamp(W3.Dot(celC, s.Os), -1, 1));
            double el = Math.Asin(Math.Clamp(celC.Y, -1, 1));
            bool wPolu = kat < s.PolKat && el > s.ElMin;
            double az = Math.Atan2(-celC.X, -celC.Z);
            s.Az = az + s.BladAz; s.El = el + s.BladEl;
            double zasieg = s.Bron == Rodzaj.Dzialko20 ? 900 : 650;
            if (!wPolu || r.Dl > zasieg || Etap == EtapEmily.Ucieczka && r.Dl > 600) { s.Seria = 0; continue; }
            // serie 1–2,5 s, przerwy 1–3 s
            if (s.Seria > 0) { s.Seria -= dt; if (s.Seria <= 0) s.Przerwa = 1 + 2 * los.NextDouble(); }
            else if (s.Przerwa > 0) s.Przerwa -= dt;
            else s.Seria = 1 + 1.5 * los.NextDouble();
            if (s.Seria <= 0) { s.Ulamek = 0.9; continue; }
            s.Ogien = true;
            s.Ulamek += dt * Kadencja(s.Bron);
            while (s.Ulamek >= 1)
            {
                s.Ulamek -= 1; s.Nr++;
                var kier = Q.Obroc(Kierunek(s.Az, s.El));
                strzaly.Add((Array.IndexOf(Stanowiska, s), wylotSw + kier * 1.2, Vw + kier * v0, s.Nr % CoSmuga(s.Bron) == 0));
            }
        }
    }

    public static W3 Kierunek(double az, double el) => new(-Math.Sin(az) * Math.Cos(el), Math.Sin(el), -Math.Cos(az) * Math.Cos(el));

    double Gauss()
    {
        double u = 1 - los.NextDouble(), v = los.NextDouble();
        return Math.Sqrt(-2 * Math.Log(u)) * Math.Cos(2 * Math.PI * v);
    }

    // ---------------- trafienia w Emily ----------------
    public static readonly W3[] Silniki = { new(-10.6, 1.9, -3.2), new(-5.3, 1.9, -3.6), new(5.3, 1.9, -3.6), new(10.6, 1.9, -3.2) };

    /// <summary>Odcinek lotu pocisku (świat) przecina bryłę Emily? Zwraca punkt trafienia w układzie ciała.</summary>
    public bool Przecina(W3 a, W3 b, out W3 gdzie)
    {
        gdzie = default;
        if (!Jest || Etap == EtapEmily.Zatonela) return false;
        var la = Q.OdwrocObroc(a - P); var lb = Q.OdwrocObroc(b - P);
        // szybkie odrzucenie: kula 21 m
        if (OdlOdcinka(la, lb, W3.Zero) > 21) return false;
        double dl = (lb - la).Dl;
        int n = Math.Max(2, (int)Math.Ceiling(dl / 0.4));
        for (int i = 0; i <= n; i++)
        {
            var p = la + (lb - la) * ((double)i / n);
            if (Wewnatrz(p)) { gdzie = p; return true; }
        }
        return false;
    }

    static double OdlOdcinka(W3 a, W3 b, W3 p)
    {
        var ab = b - a; double t = Math.Clamp(W3.Dot(p - a, ab) / Math.Max(1e-9, ab.Dl2), 0, 1);
        return (a + ab * t - p).Dl;
    }

    /// <summary>Bryła trafień (układ ciała): kadłub (głęboka łódź), skrzydło górnopłata, gondole, usterzenie, pływaki.</summary>
    public static bool Wewnatrz(W3 p)
    {
        double z = p.Z, x = Math.Abs(p.X), y = p.Y;
        // kadłub: od dziobu −14 do ogona +14, szer. 2,9, wysokość od −2,6 do +2,4, zwęża się ku ogonowi
        if (z > -14 && z < 14)
        {
            double zw = z < -10 ? (z + 14) / 4 : z > 4 ? 1 - (z - 4) / 14 : 1;
            if (x < 1.45 * Math.Max(0.25, zw) && y > -2.6 + Math.Max(0, z - 4) * 0.2 && y < 2.4) return true;
        }
        // skrzydło: rozpiętość 38 m, cięciwa ~5,6 → 2 m na końcu, grubość ~0,8 m przy nasadzie
        if (x < 19 && y > 1.5 && y < 2.6 - x * 0.03)
        {
            double cw = 5.6 - x * 0.19;
            if (z > -4.6 + x * 0.05 && z < -4.6 + x * 0.05 + cw) return true;
        }
        foreach (var s in Silniki) if ((p - s).Dl < 0.85 || Math.Abs(p.X - s.X) < 0.7 && Math.Abs(p.Y - s.Y + 0.1) < 0.7 && p.Z > s.Z && p.Z < s.Z + 2.5) return true;
        // usterzenie: statecznik pionowy i poziomy
        if (z > 10 && z < 14.2 && (x < 0.3 && y > 2 && y < 8.5 || x < 6 && Math.Abs(y - 2.6) < 0.25)) return true;
        return false;
    }

    /// <summary>Skutek trafienia w Emily (host). kaliber: 0 = .50. Zwraca opis do meldunku (albo null).</summary>
    public string? Trafiona(W3 gdzie, Rodzaj kaliber)
    {
        if (!Jest) return null;
        Trafien++;
        double sila = kaliber == Rodzaj.Dzialko20 ? 3 : kaliber == Rodzaj.Km77 ? 0.3 : 1;
        // silnik: najbliższy w promieniu 1,6 m
        for (int i = 0; i < 4; i++)
            if ((gdzie - Silniki[i]).Dl < 1.6)
            {
                Silnik[i] = Math.Min(1, Silnik[i] + 0.09 * sila);
                if (!SilnikPali[i] && los.NextDouble() < 0.06 * sila) { SilnikPali[i] = true; return $"Emily: silnik {i + 1} się pali!"; }
                if (Silnik[i] >= 1 && los.NextDouble() < 0.5) return $"Emily: silnik {i + 1} stanął, dymi.";
                return null;
            }
        double x = Math.Abs(gdzie.X);
        if (gdzie.Y > 1.4 && x > 1.5 && x < 13)
        {   // zbiorniki w skrzydle między gondolami i przy kadłubie (H8K: częściowo osłonięte, gaśnice CO₂)
            if (PozarSkrzydla <= 0 && los.NextDouble() < 0.025 * sila)
            {
                PozarSkrzydla = 0.001; PozarStrona = gdzie.X < 0 ? -1 : 1;
                return "Emily: skrzydło w ogniu!";
            }
            return null;
        }
        if (x < 1.5)
        {
            Kadlub += sila;
            // strzelec stanowiska najbliżej trafienia
            foreach (var s in Stanowiska)
                if (s.Zywy && (gdzie - s.Miejsce).Dl < 2.0 && los.NextDouble() < 0.12 * sila) { s.Zywy = false; return $"Emily: stanowisko {s.Nazwa} umilkło."; }
        }
        return null;
    }

    /// <summary>Silniki płoną też dalej (bez trafień): pożar silnika gaśnie w 30 % (CO₂), inaczej przechodzi na skrzydło.</summary>
    public string? Pozary(double dt)
    {
        if (!Jest || Etap == EtapEmily.Spada) return null;
        for (int i = 0; i < 4; i++)
        {
            if (!SilnikPali[i]) continue;
            Silnik[i] = Math.Min(1, Silnik[i] + dt / 25);
            if (los.NextDouble() < dt / 60) { SilnikPali[i] = false; return $"Emily: pożar silnika {i + 1} ugaszony, silnik stoi."; }
            if (PozarSkrzydla <= 0 && los.NextDouble() < dt / 45) { PozarSkrzydla = 0.001; PozarStrona = i < 2 ? -1 : 1; return "Emily: ogień przeszedł na skrzydło!"; }
        }
        return null;
    }

    /// <summary>Do telemetrii: bity 0–3 silnik dymi (≥ 0,5), 4–7 silnik się pali, 8 skrzydło płonie, 9 spada, 10–16 ogień stanowisk.</summary>
    public int Flagi()
    {
        int f = 0;
        for (int i = 0; i < 4; i++) { if (Silnik[i] >= 0.5) f |= 1 << i; if (SilnikPali[i]) f |= 1 << (4 + i); }
        if (PozarSkrzydla > 0) f |= 1 << 8;
        if (Etap == EtapEmily.Spada) f |= 1 << 9;
        for (int i = 0; i < Stanowiska.Length; i++) if (Stanowiska[i].Ogien) f |= 1 << (10 + i);
        return f;
    }
}
