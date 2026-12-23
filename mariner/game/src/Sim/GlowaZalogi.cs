// Ruch głowy (kamery z oczu) od tego, co czuje ciało w tym miejscu kadłuba: głowa siedzi na sprężystej szyi, więc przeciążenie
// ją dociska, rozpędzanie wciska w fotel, uderzenie o falę nią rzuca, a obrót samolotu wyprzedza ją o ułamek sekundy.
// Tylko obraz: nie zmienia lotu, sieci ani celowania. Wartości na oko (C). Bez Godota (test: czucie).
using System;

namespace Mariner.Sim;

public class GlowaZalogi
{
    /// <summary>Przesunięcie głowy w układzie samolotu, m (X prawo, Y góra, −Z przód).</summary>
    public W3 Poz;
    /// <summary>Obrót głowy w układzie samolotu, rad (X + = w górę, Y + = w lewo, Z + = przechył w lewo).</summary>
    public W3 Kat;
    W3 vPoz, vKat, eps;
    double czas;

    public const double Czest = 11, Tlum = 0.42;     // szyja: ok. 1,7 Hz, z wyraźnym odbiciem
    const double MNaMs2 = 0.008, RadNaMs2 = 0.005;   // małe szarpnięcia widać (0,1 g = 8 mm), duże szyja hamuje (Miekko): 1 g = 5,4 cm
    const double MaxPoz = 0.07, MaxKat = 0.07;       // m, rad (4 stopnie)
    const double Opoznienie = 0.10;                  // s, o tyle głowa spóźnia się za obrotem samolotu
    const double DoPionu = 0.08;                     // część przechyłu, którą pilot odruchowo prostuje w stronę horyzontu

    public void Reset() { Poz = vPoz = Kat = vKat = eps = W3.Zero; }

    static double Miekko(double x, double m) => m * Math.Tanh(x / m);
    static double Ogr(double x, double m) => Math.Clamp(x, -m, m);

    /// <summary>f, om, ep: siła właściwa, prędkość i przyspieszenie kątowe samolotu (telemetria); r: oczy względem środka masy;
    /// q: położenie samolotu; ciag, skret: siłowanie się pilota (−1..1, do siebie, w prawo); wPowietrzu: prostowanie do horyzontu.</summary>
    public void Krok(double dt, W3 f, W3 om, W3 ep, W3 r, Kw q, double ciag = 0, double skret = 0, bool wPowietrzu = true)
    {
        if (dt <= 0) return;
        if (dt > 0.25) { Reset(); return; }           // zacięcie albo wczytywanie: bez szarpnięcia
        czas += dt;
        eps += (ep - eps) * (1 - Math.Exp(-dt / 0.05));   // pojedyncza próbka uderzenia fali to nie ruch głowy
        var a = -PostawaZalogi.Odczuwana(f, om, eps, r);
        double ax = Ogr(a.X, 15), ay = Ogr(a.Y - Jedn.G, 25), az = Ogr(a.Z, 15);
        var gora = q.OdwrocObroc(new W3(0, 1, 0));
        var celP = new W3(
            Miekko(-ax * MNaMs2, 0.06) + 0.015 * skret,
            Miekko(-ay * MNaMs2, 0.06) + 0.0015 * Math.Sin(1.7 * czas),    // oddech
            Miekko(-az * MNaMs2, 0.06) + 0.03 * ciag);
        var celK = new W3(
            Miekko(-ay * RadNaMs2, 0.035) - om.X * Opoznienie + 0.0010 * Math.Sin(0.61 * czas),   // nikt nie trzyma głowy w imadle
            -om.Y * Opoznienie + 0.0014 * Math.Sin(0.43 * czas + 1),
            Miekko(ax * RadNaMs2, 0.035) - om.Z * Opoznienie - 0.015 * skret - (wPowietrzu ? DoPionu * Math.Asin(Ogr(gora.X, 0.8)) : 0));
        int n = Math.Max(1, (int)Math.Ceiling(dt / 0.01)); double h = dt / n;
        for (int i = 0; i < n; i++)
        {
            vPoz += ((celP - Poz) * (Czest * Czest) - vPoz * (2 * Tlum * Czest)) * h; Poz += vPoz * h;
            vKat += ((celK - Kat) * (Czest * Czest) - vKat * (2 * Tlum * Czest)) * h; Kat += vKat * h;
        }
        Poz = new W3(Ogr(Poz.X, MaxPoz), Math.Clamp(Poz.Y, -MaxPoz, 0.05), Ogr(Poz.Z, MaxPoz));
        Kat = new W3(Ogr(Kat.X, MaxKat), Ogr(Kat.Y, MaxKat), Ogr(Kat.Z, MaxKat));
    }
}
