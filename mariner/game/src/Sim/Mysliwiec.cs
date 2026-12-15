// Japoński myśliwiec Mitsubishi A6M5 „Zero” (Pacyfik 1944) atakujący nasz patrolowiec. Liczy host; bez Godota (testy w konsoli).
// Lot uproszczony (punkt masowy): wektor prędkości obraca się ku celowi z przeciążeniem do ~5 g, prędkość z mocy i nurkowania,
// przechylenie z przyspieszenia poprzecznego. Ataki jak na łodzie latające i bombowce: z góry z boku, od tyłu, od przodu,
// od dołu z tyłu; ogień tylko do przodu (całym samolotem), z wyprzedzeniem; po przejściu odejście i nawrót.
// Uzbrojenie A6M5: 2 × 20 mm Typ 99-2 w skrzydłach (125 nab./lufę), 2 × 7,7 mm Typ 97 w kadłubie (700 nab./lufę).
// Wrażliwy: bez osłon zbiorników i pancerza (A6M5 do połowy 1944) — trafienia w zbiorniki skrzydeł łatwo kończą się pożarem.
using System;
using System.Collections.Generic;

namespace Mariner.Sim;

public enum EtapWroga { Brak, Ustawienie, Atak, Odejscie, Ucieczka, Spada, Zniszczony }
public enum RodzajAtaku { ZGoryZBoku, OdTylu, OdPrzodu, ZDoluZTylu }
public enum RodzajBroni : byte { Km50 = 0, Dzialko20 = 1, Km77 = 2 }

public static class Bronie
{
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
        Atak = (RodzajAtaku)los.Next(4);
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
        _ => nasP - przod * 1300 + prawo * (100 * strona) + new W3(0, -250, 0),
    };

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
        int strona = Nr == 0 ? 1 : -1;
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
                cel = PunktUstawienia(nasP, przod, prawo, strona);
                vZ = VMax * 0.92;
                if ((cel - P).Dl < 450 || czasEtapu > 70) { Etap = EtapWroga.Atak; czasEtapu = 0; seria = 0; }
                break;
            }
            case EtapWroga.Atak:
            {
                cel = wyprz;
                vZ = Atak == RodzajAtaku.OdTylu ? Math.Max(VPrzelot, nasV.Dl + 35) : VMax;   // od tyłu nie przelatuje za szybko
                chceStrzelac = true;
                double zbl = -W3.Dot(Vw - nasV, r.Norm());   // prędkość zbliżania (+ zbliża się)
                if (odl < 140 || odl < 400 && zbl < 0 || czasEtapu > 30)
                {   // przerwanie: odbicie w bok i w górę (albo pod nami przy ataku z dołu)
                    Etap = EtapWroga.Odejscie; czasEtapu = 0; Ataki++;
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
                    bool koniec = AmunicjaRazem < 60 || Amunicja[0] + Amunicja[1] == 0 && Ataki >= 3 || Silnik > 0.5 || Wyciek || RannyPilot > 0 || Ataki >= 6;
                    if (koniec) Etap = EtapWroga.Ucieczka;
                    else { Etap = EtapWroga.Ustawienie; Atak = (RodzajAtaku)los.Next(4); if (Atak == RodzajAtaku.ZDoluZTylu && nasP.Y < 450) Atak = RodzajAtaku.OdTylu; }
                }
                break;
            }
            case EtapWroga.Ucieczka:
                cel = P - r.Norm() * 2000 + new W3(0, 300, 0);
                vZ = VMax;
                if (odl > 15000) Etap = EtapWroga.Brak;
                break;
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
                Etap = EtapWroga.Odejscie; czasEtapu = 0; Ataki++;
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
        double sig = SigmaCelowania + 0.008 * Math.Abs(Prze);   // drgania, ślizg, ocena wyprzedzenia
        bladAz += -bladAz / 1.5 * dt + sig * Math.Sqrt(dt) * Gauss();
        bladEl += -bladEl / 1.5 * dt + sig * Math.Sqrt(dt) * Gauss();
        var doWyprz = (wyprz - P).Norm();
        double kat = Math.Acos(Math.Clamp(W3.Dot(doWyprz, Vw.Norm()), -1, 1));
        if (chceStrzelac && Pilot && odl < 600 && odl > 120 && kat < 0.035 && seria < SeriaMax)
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
