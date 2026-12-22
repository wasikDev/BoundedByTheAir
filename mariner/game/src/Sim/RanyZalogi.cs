// Rany załogi (od 2026-12-15): pocisk, który przebił poszycie (Systemy.NoweTrafienia: wlot, kierunek, broń), może trafić
// członka załogi stojącego albo siedzącego na torze. Ciało = odcinek (biodra–barki) o promieniu ~0,2 m.
// 7,7 mm: przelot 2,5 m za poszyciem; 20 mm: wybuch 0,15 m za poszyciem, odłamki do ~0,9 m.
// Stopnie: 0 zdrowy, 1 ranny, 2 ciężko ranny, 3 zabity. Skutki w grze (Gra/Rany.cs): wolniejszy chód, drżące ręce
// (celowanie, klikanie), słabsze stery u rannego pilota; zabity nie rusza się, nie klika, nie steruje, nie strzela.
// Liczby są założeniem gry (C) — do kalibracji po testach.
using System;

namespace Mariner.Sim;

public static class RanyZalogi
{
    public const int Zdrowy = 0, Ranny = 1, Ciezko = 2, Zabity = 3;
    public static readonly string[] Stopnie = { "zdrowy", "ranny", "ciężko ranny", "zabity" };
    public const double PromienCiala = 0.20;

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

    /// <summary>O ile stopni (0–3) rośnie rana; 3 = zabity od razu.</summary>
    public static int Skutek(W3 wlot, W3 kier, RodzajBroni r, W3 dol, W3 gora, Random los)
    {
        double m = Systemy.MnoznikObrazen;
        if (r == RodzajBroni.Dzialko20)
        {
            double d = OdlPunktu(wlot + kier * 0.15, dol, gora);
            if (d < 0.35) return los.NextDouble() < 0.5 ? Zabity : Ciezko;
            if (d < 0.9 && los.NextDouble() < 0.35 * m) return los.NextDouble() < 0.25 ? Ciezko : Ranny;
            return 0;
        }
        // 7,7 mm: najbliższe podejście toru (próbki co 5 cm) do osi ciała
        double best = 1e9;
        for (int i = 0; i <= 50; i++) best = Math.Min(best, OdlPunktu(wlot + kier * (0.05 * i), dol, gora));
        if (best > PromienCiala) return 0;
        double u = los.NextDouble();
        return u < 0.10 * m ? Zabity : u < 0.35 * m ? Ciezko : Ranny;
    }

    /// <summary>Uderzenie ciałem o wnętrze kadłuba (Sim/PostawaZalogi, od 2026-12-21): v = prędkość uderzenia, m/s.
    /// Założenie gry (C): do 4,5 m/s (upadek z ~1 m) nic; ranny z prawdopodobieństwem rosnącym do 1 przy 9,5 m/s,
    /// ciężko od 8 m/s (pewnie przy 14), śmierć od 13 m/s (pewnie przy 21).</summary>
    public static int Uderzenie(double v, Random los)
    {
        if (v < 4.5) return 0;
        double u = los.NextDouble();
        if (v > 13 && u < Math.Clamp((v - 13) / 8, 0, 1)) return Zabity;
        if (v > 8 && u < Math.Clamp((v - 8) / 6, 0, 1)) return Ciezko;
        return u < Math.Clamp((v - 4.5) / 5, 0, 1) ? Ranny : 0;
    }

    public static int Dodaj(int stary, int skutek) => skutek >= Zabity ? Zabity : Math.Min(Zabity, stary + skutek);

    static double OdlPunktu(W3 p, W3 a, W3 b)
    {
        var ab = b - a;
        double t = Math.Clamp(W3.Dot(p - a, ab) / Math.Max(1e-9, W3.Dot(ab, ab)), 0, 1);
        return (p - (a + ab * t)).Dl;
    }
}
