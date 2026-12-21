// Postawa stojącego członka załogi przy przeciążeniach (od 2026-12-21, etap 1 z 4: odczuwana grawitacja, chód, zataczanie, upadek).
// Odczuwana grawitacja w punkcie kadłuba r (układ ciała = osie modelu: X prawo, Y w górę, Z do tyłu; r od środka masy):
//   G = −(f + ε×r + ω×(ω×r)),  f = siła właściwa w środku masy (Samolot.SilaWlasciwa), ω, ε = prędkość i przyspieszenie kątowe.
// Lot poziomy: G = (0, −9,81, 0). Wszystkie progi niżej to założenia gry (C) — do kalibracji w testach:
//   - stojący na nogach traci równowagę, gdy G odchyla się od pionu podłogi o ~15° (zatacza się), upada przy ~31°;
//   - poniżej ~0,35 g w podłogę nogi nie trzymają (upadek; swobodny lot po wnętrzu to etap 2);
//   - powyżej 2 g przykuca (oczy niżej), przy 3,5 g na kolanach, chód coraz wolniejszy;
//   - przewrócony ślizga się po podłodze, gdy boczne g przekracza tarcie (μ 0,4), wstaje po 1,2 s spokoju (ciężko ranny 3 s).
// Siedzący w fotelu ma zapięty pas — tej klasy nie używa.
using System;

namespace Mariner.Sim;

public class PostawaZalogi
{
    public enum Stan { Stoi, Upadl }

    public const double ProgZataczania = 0.27;   // tg kąta odchylenia G od pionu (~15°)
    public const double ProgUpadku = 0.60;       // ~31°
    public const double MinPion = 0.35;          // g w podłogę, poniżej — upadek
    public const double Tarcie = 0.4;            // leżący na metalowej podłodze
    public const double DryfMax = 1.5;           // m/s, zataczanie przy progu upadku
    public const double Wstawanie = 1.2, WstawanieCiezko = 3.0;   // s spokoju potrzebne, żeby wstać
    public const double ObnizenieLezacy = 1.25;  // m: oczy 1,62 → ~0,37 nad podłogą (siedzi/leży na podłodze)
    public const double ObnizenieMaxG = 0.45;    // m: na kolanach przy 3,5 g
    const double TauG = 0.10;                    // s, filtr odczuwanego g (pojedyncze klatki uderzeń wody)

    public Stan S = Stan.Stoi;
    public W3 G = new(0, -Jedn.G, 0);   // odczuwana grawitacja (filtrowana), m/s², układ ciała
    public double Pion = 1;             // g w podłogę (dodatnie = przyciska do podłogi)
    public double Bok;                  // tg odchylenia G od pionu podłogi (|poziome| / pion)
    public double KierBokX, KierBokS;   // jednostkowy kierunek poziomej składowej G (x, s), w którą stronę ciągnie
    public double MnoznikChodu = 1;
    public double ObnizenieOczu;        // m, płynnie
    public double VX, VS;               // m/s, dryf/ślizg po podłodze (x, s)
    public double Spokoj;               // s spokoju do wstania
    public int Upadki;                  // licznik (komunikat w grze, testy)
    bool pierwszy = true;

    public static W3 Odczuwana(W3 f, W3 om, W3 eps, W3 r) => -(f + W3.Cross(eps, r) + W3.Cross(om, W3.Cross(om, r)));

    /// <summary>Jeden krok: gSurowe = Odczuwana(...) w miejscu gracza (bez filtra). Zwraca przesunięcie (dx, ds) w metrach,
    /// które gra ma dodać do ruchu gracza (zataczanie, ślizg); ciezkoRanny wydłuża wstawanie.</summary>
    public (double dx, double ds) Krok(double dt, W3 gSurowe, bool ciezkoRanny = false)
    {
        if (pierwszy) { G = gSurowe; pierwszy = false; }
        else G += (gSurowe - G) * Math.Min(1, dt / TauG);
        Pion = -G.Y / Jedn.G;
        double bx = G.X / Jedn.G, bs = G.Z / Jedn.G, poz = Math.Sqrt(bx * bx + bs * bs);
        Bok = poz / Math.Max(Pion, 0.05);
        if (poz > 1e-6) { KierBokX = bx / poz; KierBokS = bs / poz; } else KierBokX = KierBokS = 0;

        double oczyCel;
        if (S == Stan.Stoi)
        {
            if (Pion < MinPion || Bok > ProgUpadku) { S = Stan.Upadl; Upadki++; Spokoj = 0; }
        }
        if (S == Stan.Stoi)
        {
            // zataczanie: G ciągnie w bok, nogi nie nadążają — dryf w stronę G rośnie od 15° do progu upadku
            double z = Math.Clamp((Bok - ProgZataczania) / (ProgUpadku - ProgZataczania), 0, 1);
            double vc = DryfMax * z * z;
            double k = Math.Min(1, dt / 0.25);
            VX += (KierBokX * vc - VX) * k; VS += (KierBokS * vc - VS) * k;
            // chód: lżej niż 0,7 g — niepewnie, ciężej niż 1,5 g — coraz wolniej; zataczanie też spowalnia
            double mn = Pion < 0.7 ? 0.3 + 0.7 * (Pion - MinPion) / (0.7 - MinPion)
                      : Pion > 1.5 ? Math.Max(0.25, 1 - 0.75 * (Pion - 1.5) / 2.0) : 1;
            MnoznikChodu = Math.Clamp(mn, 0, 1) * (1 - 0.6 * Math.Clamp((Bok - 0.15) / (ProgUpadku - 0.15), 0, 1));
            oczyCel = ObnizenieMaxG * Math.Clamp((Pion - 2.0) / 1.5, 0, 1);
        }
        else
        {
            MnoznikChodu = 0;
            // ślizg po podłodze: boczne g ponad tarcie przyspiesza, tarcie hamuje
            double pionN = Math.Max(Pion, 0);
            double aBok = Jedn.G * poz, aTarcia = Jedn.G * Tarcie * pionN;
            VX += KierBokX * aBok * dt; VS += KierBokS * aBok * dt;
            double v = Math.Sqrt(VX * VX + VS * VS);
            if (v > 1e-9)
            {
                double nv = Math.Max(0, v - aTarcia * dt);
                nv = Math.Min(nv, 4.0);
                VX *= nv / v; VS *= nv / v;
            }
            bool spokojnie = Pion > 0.6 && Pion < 2.5 && Bok < 0.3 && v < 0.3;
            Spokoj = spokojnie ? Spokoj + dt : 0;
            if (Spokoj > (ciezkoRanny ? WstawanieCiezko : Wstawanie)) { S = Stan.Stoi; Spokoj = 0; VX = VS = 0; }
            oczyCel = ObnizenieLezacy;
        }
        // oczy: upadek szybko (0,25 s), wstawanie i przykucanie wolniej
        double tau = oczyCel > ObnizenieOczu ? 0.12 : 0.4;
        ObnizenieOczu += (oczyCel - ObnizenieOczu) * Math.Min(1, dt / tau);
        return (VX * dt, VS * dt);
    }

    /// <summary>Gra po ruchu z kolizjami: ściana zatrzymała przesunięcie — zgaś tę składową prędkości.</summary>
    public void Zatrzymane(bool x, bool s) { if (x) VX = 0; if (s) VS = 0; }

    public void Reset() { S = Stan.Stoi; VX = VS = 0; Spokoj = 0; ObnizenieOczu = 0; MnoznikChodu = 1; pierwszy = true; }
}
