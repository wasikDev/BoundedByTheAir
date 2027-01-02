// Rany załogi (od 2026-12-15): pocisk, który przebił poszycie (Systemy.NoweTrafienia: wlot, kierunek, broń), może trafić
// członka załogi stojącego albo siedzącego na torze. Ciało = odcinek (biodra–barki) o promieniu ~0,2 m.
// 7,7 mm: przelot 4 m za poszyciem i odpryski blachy wokół wlotu; 20 mm: wybuch 0,15 m za poszyciem, odłamki do 2,6 m.
// Od 2026-12-22 trafienie rani jedną z 7 części ciała, a krew, ból i omdlenia prowadzi Sim/ZdrowieZalogi.cs.
// Stopnie ogólne: 0 zdrowy, 1 ranny, 2 ciężko ranny, 3 zabity. Skutki w grze (Gra/Rany.cs): wolniejszy chód, drżące ręce
// (celowanie, klikanie), słabsze stery u rannego pilota; zabity nie rusza się, nie klika, nie steruje, nie strzela.
// Liczby są założeniem gry (C) — do kalibracji po testach.
using System;

namespace Mariner.Sim;

public static class RanyZalogi
{
    public const int Zdrowy = 0, Ranny = 1, Ciezko = 2, Zabity = 3;
    public static readonly string[] Stopnie = { "zdrowy", "ranny", "ciężko ranny", "zabity" };
    public const double PromienCiala = 0.20;
    // Zasięgi i szanse od 2026-12-24 (user: „bardzo rzadko załoga dostaje obrażenia”), zgadnięte i dobrane testem rany_pomiar.
    // Wcześniej 20 mm raniło do 0,9 m, 7,7 mm tylko bezpośrednio na 2,5 m toru: w przelocie nad okrętem gracz był ranny w ok. 2 % przypadków.
    // 2026-12-25 (user: „załoga wciąż za rzadko jest ranna”): zasięgi 2,0 → 2,6 i 1,3 → 1,7 m, szanse 0,75 → 0,85 i 0,45 → 0,60; przybywa prawie tylko lekkich ran.
    public const double Przelot = 4.0;             // m toru pocisku za poszyciem
    public const double ZasiegOdlamkow = 2.6;      // m od wybuchu 20 mm (25 mm: Bronie.Obrazenia)
    public const double ZasiegOdpryskow = 1.7;     // m od toru tuż za wlotem 7,7/13,2 mm i odłamka granatu
    public static double SzansaOdlamka = 0.85, SzansaOdprysku = 0.60;   // tuż przy ciele; maleją do 0 na granicy zasięgu

    /// <summary>Oś ciała w układzie modelu: stojący (stopy) albo siedzący (oczy na stanowisku).</summary>
    public static (W3 Dol, W3 Gora) Cialo(W3 stopy) => (stopy + new W3(0, 0.25, 0), stopy + new W3(0, 1.50, 0));
    public static (W3 Dol, W3 Gora) CialoSiedzacy(W3 oczy) => (oczy - new W3(0, 0.85, 0), oczy - new W3(0, 0.05, 0));

    /// <summary>Oś ciała poza fotelem według postawy (PostawaZalogi.Stan): leżący — na podłodze, wzdłuż kierunku
    /// patrzenia; lecący i wiszący — wokół środka ciała. Do 2026-12-21 pociski liczyły leżącego jak stojącego.</summary>
    public static (W3 Dol, W3 Gora) Cialo(W3 stopy, W3 srodek, PostawaZalogi.Stan postawa, double yaw)
    {
        if (postawa == PostawaZalogi.Stan.Stoi) return Cialo(stopy);
        if ((int)postawa == PozaSamolotem.KodPlywa) return (stopy - new W3(0, 0.6, 0), stopy + new W3(0, 0.15, 0));   // stopy = woda przy głowie
        if ((int)postawa is PozaSamolotem.KodStoi or PozaSamolotem.KodLowi or PozaSamolotem.KodRyba) return Cialo(stopy);
        if ((int)postawa is >= 4 and < 10)
        {   // stoi na burcie, suficie albo grodzi
            var n = PostawaZalogi.Osie[(int)postawa - 4];
            return (srodek + n * 0.05, srodek - n * 1.2);
        }
        if (postawa != PostawaZalogi.Stan.Upadl) return (srodek - new W3(0, 0.6, 0), srodek + new W3(0, 0.6, 0));
        var k = new W3(-Math.Sin(yaw), 0, -Math.Cos(yaw)) * 0.62;
        var c = stopy + new W3(0, 0.16, 0);
        return (c - k, c + k);
    }

    /// <summary>Skutek pocisku: rana o stopniu 1–3 (0 = nic) i trafiona część ciała (miejsce na osi ciała i strona).
    /// Od 2026-12-22 pocisk nie zabija losowo: zabija krytyczna rana głowy, klatki albo brzucha ponad miarę (ZdrowieZalogi.Zran) i wykrwawienie.
    /// pancerz: płyta na torze zatrzymuje pocisk, płyta między wybuchem albo wlotem a człowiekiem zatrzymuje odłamki i odpryski.
    /// siedzi: oś ciała siedzącego kończy się na biodrach, nogi są przed nią (najniższa ćwiartka = uda).</summary>
    public static (int Stopien, CzescCiala Czesc) Skutek(W3 wlot, W3 kier, RodzajBroni r, W3 dol, W3 gora, Random los, bool siedzi = false, Pancerz? pancerz = null)
    {
        double m = Systemy.MnoznikRan, duzy = r is RodzajBroni.Km132 or RodzajBroni.Odlamek ? 1.8 : 1;   // więcej odprysków niż 7,7 mm (zgadnięte)
        var o = Bronie.Obrazenia(r);
        var bron = r; r = Bronie.Skutek(r);
        if (r == RodzajBroni.Dzialko20)
        {   // odłamki: najbliższa część ciała
            var w = wlot + kier * 0.15;
            var (d, t, bok) = pancerz == null ? Najblizej(w, dol, gora) : NajblizejOdsloniete(w, dol, gora, pancerz);
            var c = Czesc(t, bok, siedzi, los);
            if (d < 0.35) return (los.NextDouble() < 0.4 ? 4 : 3, c);
            if (d < o.ZasiegRan && los.NextDouble() < SzansaOdlamka * o.Rany * (o.ZasiegRan - d) / (o.ZasiegRan - 0.35))
                return (los.NextDouble() < (d < 0.9 ? 0.3 : 0.12) ? 2 : 1, c);
            return (0, c);
        }
        // 7,7 mm i podobne: najbliższe podejście toru (próbki co 5 cm) do osi ciała
        double best = 1e9, bt = 0, bb = 0, bo = 1e9, ot = 0, ob = 0, lot = pancerz?.Dokad(wlot, kier, Przelot, bron) ?? Przelot;
        var skad = wlot;
        for (int i = 0; i * 0.05 <= lot; i++)
        {
            var (d, t, bok) = Najblizej(wlot + kier * (0.05 * i), dol, gora);
            if (d < best) { best = d; bt = t; bb = bok; }
            if (i * 0.05 <= ZasiegOdpryskow && d < bo) { bo = d; ot = t; ob = bok; skad = wlot + kier * (0.05 * i); }
        }
        if (best <= PromienCiala)
        {
            double u = los.NextDouble();
            return (u < 0.12 * m * o.Rany ? 3 : u < 0.50 * m * o.Rany ? 2 : 1, Czesc(bt, bb, siedzi, los));
        }
        // odpryski blachy i nitów wokół wlotu: tylko lekkie rany
        if (pancerz?.Zaslania(skad, dol + (gora - dol) * ot) == true) return (0, CzescCiala.Klatka);
        var co = Czesc(ot, ob, siedzi, los);
        double blisko = (ZasiegOdpryskow - bo) / (ZasiegOdpryskow - PromienCiala);
        return (blisko > 0 && los.NextDouble() < SzansaOdprysku * duzy * blisko ? 1 : 0, co);
    }

    // Odłamki szkła (od 2026-12-26, wybór usera na karcie „Pękanie i rany od szkła”): zasięg i szanse zgadnięte
    public const double ZasiegSzkla = 1.5;         // m od miejsca trafienia w szybę
    public static double SzansaSzkla = 0.35, SzansaSzklaDzialko = 0.80;   // tuż przy szybie; maleją do 0 na granicy zasięgu

    /// <summary>Szyba rozbita w miejscu p: szkło leci w stożku za pociskiem, rani lekko, głównie twarz i ręce. Tylko dla kogoś, kogo nie
    /// zranił sam pocisk. Odległość liczona do twarzy (górny koniec osi ciała).</summary>
    public static (int Stopien, CzescCiala Czesc) SkutekSzkla(W3 p, W3 kier, RodzajBroni r, W3 dol, W3 gora, Random los)
    {
        var d = gora - p; double odl = d.Dl;
        if (odl >= ZasiegSzkla || odl > 0.25 && W3.Dot(d, kier) < 0.3 * odl) return (0, CzescCiala.Glowa);   // stożek ok. ±70°
        double szansa = (Bronie.Skutek(r) == RodzajBroni.Dzialko20 ? SzansaSzklaDzialko : SzansaSzkla) * (1 - odl / ZasiegSzkla);
        if (los.NextDouble() >= szansa) return (0, CzescCiala.Glowa);
        double u = los.NextDouble();
        return (1, u < 0.5 ? CzescCiala.Glowa : u < 0.7 ? CzescCiala.RekaL : u < 0.9 ? CzescCiala.RekaP : CzescCiala.Klatka);
    }

    /// <summary>Część ciała z położenia na osi (0 = dół, 1 = barki/oczy) i strony (znak: − lewa, + prawa).</summary>
    static CzescCiala Czesc(double t, double bok, bool siedzi, Random los)
    {
        bool lewa = Math.Abs(bok) < 0.02 ? los.NextDouble() < 0.5 : bok < 0;
        if (t > 0.88) return CzescCiala.Glowa;
        double nogi = siedzi ? 0.25 : 0.50, brzuch = siedzi ? 0.48 : 0.66;
        if (t < nogi) return lewa ? CzescCiala.NogaL : CzescCiala.NogaP;
        if (Math.Abs(bok) > 0.11 || los.NextDouble() < 0.25) return lewa ? CzescCiala.RekaL : CzescCiala.RekaP;
        return t < brzuch ? CzescCiala.Brzuch : CzescCiala.Klatka;
    }

    /// <summary>Uderzenie o kadłub: która część ciała (głowa najgroźniejsza, kończyny najczęściej).</summary>
    public static CzescCiala CzescUderzenia(Random los)
    {
        double u = los.NextDouble();
        return u < 0.22 ? CzescCiala.Glowa : u < 0.42 ? CzescCiala.Klatka : (CzescCiala)(3 + los.Next(4));
    }

    /// <summary>Uderzenie ciałem o wnętrze kadłuba (Sim/PostawaZalogi, od 2026-12-21): v = prędkość uderzenia, m/s.
    /// Założenie gry (C): do 3 m/s (upadek z ~0,5 m) nic; ranny z prawdopodobieństwem rosnącym do 1 przy 7 m/s,
    /// ciężko od 6,5 m/s (pewnie przy 12,5), śmierć od 13 m/s (pewnie przy 21). Do 2026-12-24 ranny od 4,5, ciężko od 8 m/s.</summary>
    public static int Uderzenie(double v, Random los)
    {
        if (v < PostawaZalogi.ProgUrazu) return 0;
        double u = los.NextDouble();
        if (v > 13 && u < Math.Clamp((v - 13) / 8, 0, 1)) return Zabity;
        if (v > 6.5 && u < Math.Clamp((v - 6.5) / 6, 0, 1)) return Ciezko;
        return u < Math.Clamp((v - PostawaZalogi.ProgUrazu) / 4, 0, 1) ? Ranny : 0;
    }

    /// <summary>Uderzenie całego samolotu (g = szczyt przeciążenia dna, Systemy.UderzenieZalogi) jako prędkość do Uderzenie: stojącego
    /// rzuca o podłogę od ok. 2,6 g, siedzący w pasach obija się dopiero, gdy pęka dno (3,2 g). Zgadnięte (C).</summary>
    public static double PredkoscWstrzasu(double g, bool wPasach) => g < (wPasach ? Systemy.GPekniecieDna : 2.6) ? 0
        : Math.Min(16, wPasach ? 3.5 + 1.0 * (g - Systemy.GPekniecieDna) : 3.8 + 1.8 * (g - 2.6));

    /// <summary>Wstrząs na miejscu o stacji z (m od nosa), m/s do Uderzenie (od 2027-01-02). g = szczyt przeciążenia dna, dv = prędkość stracona
    /// przez samolot (Systemy.WstrzasZalogi). Dziób bierze uderzenie pierwszy i się zgniata, ogon ma najlepiej. Bez górnej granicy:
    /// do tego dnia siedzący w pasach nie mógł zginąć na lądzie, choćby samolot wszedł w niego przy 300 km/h. Zgadnięte (C).</summary>
    public static double WstrzasNaMiejscu(double g, double dv, bool wPasach, double z) =>
        Math.Max(PredkoscWstrzasu(g, wPasach), dv * (wPasach ? 1 : 1.4)) * (1.2 - 0.45 * Math.Clamp(z / 24, 0, 1));

    /// <summary>Jak Najblizej, ale gdy najbliższe miejsce zasłania płyta, bierze najbliższe odsłonięte (biodra, środek, barki); całe ciało za płytą = daleko.</summary>
    static (double D, double T, double Bok) NajblizejOdsloniete(W3 p, W3 a, W3 b, Pancerz pancerz)
    {
        var n = Najblizej(p, a, b);
        if (!pancerz.Zaslania(p, a + (b - a) * n.T)) return n;
        (double D, double T, double Bok) best = (1e9, n.T, n.Bok);
        for (int i = 0; i <= 2; i++)
        {
            var c = a + (b - a) * (0.5 * i); var d = p - c;
            if (d.Dl < best.D && !pancerz.Zaslania(p, c)) best = (d.Dl, 0.5 * i, d.X);
        }
        return best;
    }

    /// <summary>Odległość punktu od osi ciała, miejsce na osi 0..1 i przesunięcie w prawo (oś X modelu).</summary>
    static (double D, double T, double Bok) Najblizej(W3 p, W3 a, W3 b)
    {
        var ab = b - a;
        double t = Math.Clamp(W3.Dot(p - a, ab) / Math.Max(1e-9, W3.Dot(ab, ab)), 0, 1);
        var d = p - (a + ab * t);
        return (d.Dl, t, d.X);
    }
}
