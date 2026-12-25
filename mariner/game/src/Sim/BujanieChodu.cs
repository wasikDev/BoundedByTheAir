// Bujanie idącego członka załogi (2026-12-25, prośba usera: „niech manewry samolotu oraz turbulencja wpływają na prędkość
// chodzenia i lekko bujają załogantem”). Łagodny efekt poniżej progów zataczania i upadku z PostawaZalogi: nikogo nie przewraca.
//   - prędkość: pod górę wolniej, w dół odrobinę szybciej (przy wznoszeniu, nurkowaniu, przechyle), w zakręcie nogi cięższe,
//     przy ubywającym ciężarze krok niepewny, w turbulencji ostrożniej;
//   - znos: szarpnięcie samolotu spycha idącego z drogi o kilka–kilkanaście cm, kolizje liczy ten sam krok co chód;
//   - ciało: sprężysty tułów wychyla się nad stopami w stronę, w którą rzuca (oczy i przechył głowy), a w turbulencji
//     idzie się szerzej, kołysząc na boki w rytm kroków.
// Bez Godota (test `chod`). Wszystkie liczby (C) dobrane na oko.
using System;

namespace Mariner.Sim;

public class BujanieChodu
{
    public const double MinMnoznik = 0.55, MaxMnoznik = 1.10;
    public const double PodGore = 1.4;           // ubytek prędkości na 1 g ciągnące pod prąd ponad Trym: 10° pod górę = −16 %
    public const double Trym = 0.06;             // g (~3,5°): zwykłe pochylenie w przelocie nie zmienia chodu ani postawy
    public const double Ciezar = 0.5;            // na 1 g ponad 1,05 g (powyżej 1,5 g dalej liczy PostawaZalogi)
    public const double Lekkosc = 0.6;           // na 1 g poniżej 0,95 g
    public const double Ostroznosc = 0.25;       // ubytek w najsilniejszej turbulencji
    public const double NiepokojOd = 0.025, NiepokojDo = 0.22;   // g, skuteczne wahania przeciążenia: pogodnie do 0,02, chmura burzowa 0,15–0,3
    public const double ZnosMax = 0.30;          // m/s
    const double ZnosUdzial = 0.6;               // część prędkości, jaką nadaje szarpnięcie; resztę wyrównują nogi
    const double WychylNaG = 0.35, WychylMax = 0.06;   // m oczu na 1 g w bok, granica
    const double WysOczu = 1.6;                  // m nad stopami: 6 cm wychylenia = 2° przechyłu
    const double KrokBok = 0.022;                // m, dodatkowe kołysanie w rytm kroków w najsilniejszej turbulencji
    const double Czest = 4.0, Tlum = 0.45;       // rad/s: tułów nad stopami, ok. 0,6 Hz
    const double TauG = 0.10, TauWolne = 1.2, TauNiepokoju = 1.5, TauZnosu = 0.6, TauIdzie = 0.2;

    /// <summary>0…1, jak bardzo rzuca samolotem przez ostatnie 1–2 s.</summary>
    public double Niepokoj;
    public double Mnoznik = 1;
    /// <summary>Znos po podłodze, m/s (x, s).</summary>
    public double VX, VS;
    /// <summary>0…1, ile z tego dotyczy tej osoby: stojący w miejscu nie buja się i nie jest znoszony.</summary>
    public double Idzie;
    W3 g, gWolne, vRzut, wych, vWych;
    double kwadrat;
    bool pierwszy = true;

    public void Reset() { Niepokoj = VX = VS = Idzie = kwadrat = 0; Mnoznik = 1; vRzut = wych = vWych = W3.Zero; pierwszy = true; }

    /// <summary>gSurowe = PostawaZalogi.Odczuwana(...) w miejscu gracza; (kx, ks) = dokąd idzie (dowolna długość, 0 = stoi);
    /// v = jego własna prędkość chodu, m/s; trzyma = idzie, trzymając się uchwytu (bez znosu i wychyleń).</summary>
    public void Krok(double dt, W3 gSurowe, double kx, double ks, double v, bool trzyma = false)
    {
        if (dt <= 0) return;
        if (dt > 0.25) { Reset(); return; }   // zacięcie albo wczytywanie: bez szarpnięcia
        if (pierwszy) { g = gWolne = gSurowe; pierwszy = false; }
        double Wygladz(double tau) => 1 - Math.Exp(-dt / tau);
        g += (gSurowe - g) * Wygladz(TauG);
        gWolne += (gSurowe - gWolne) * Wygladz(TauWolne);
        var rzut = g - gWolne;
        kwadrat += (W3.Dot(rzut, rzut) / (Jedn.G * Jedn.G) - kwadrat) * Wygladz(TauNiepokoju);
        Niepokoj = Jedn.Smooth(NiepokojOd, NiepokojDo, Math.Sqrt(kwadrat));

        double pion = -g.Y / Jedn.G, dl = Math.Sqrt(kx * kx + ks * ks);
        double wzdluz = dl > 1e-6 ? (g.X * kx + g.Z * ks) / (dl * Jedn.G) : 0;
        wzdluz = Math.Sign(wzdluz) * Math.Max(0, Math.Abs(wzdluz) - Trym);   // + = ciągnie tam, dokąd idzie
        Mnoznik = Math.Clamp((1 + PodGore * Math.Clamp(wzdluz, -0.4, 0.07))
            * (1 - Ciezar * Math.Clamp(pion - 1.05, 0, 0.45) - Lekkosc * Math.Clamp(0.95 - pion, 0, 0.3))
            * (1 - Ostroznosc * Niepokoj), MinMnoznik, MaxMnoznik);

        double cel = trzyma ? 0 : Math.Clamp(v / (0.5 * ChodGracza.Predkosc), 0, 1);
        Idzie += (cel - Idzie) * Wygladz(TauIdzie);
        vRzut = (vRzut + new W3(rzut.X, 0, rzut.Z) * dt) * Math.Exp(-dt / TauZnosu);
        double vz = vRzut.Dl, ile = vz > 1e-9 ? Idzie * ZnosMax * Math.Tanh(ZnosUdzial * vz / ZnosMax) / vz : 0;
        VX = vRzut.X * ile; VS = vRzut.Z * ile;

        double stale = Math.Sqrt(gWolne.X * gWolne.X + gWolne.Z * gWolne.Z) / Jedn.G, cz = stale > Trym ? 1 - Trym / stale : 0;
        var celW = new W3(Miekko(rzut.X + gWolne.X * cz), 0, Miekko(rzut.Z + gWolne.Z * cz));
        int n = Math.Max(1, (int)Math.Ceiling(dt / 0.02)); double h = dt / n;
        for (int i = 0; i < n; i++) { vWych += ((celW - wych) * (Czest * Czest) - vWych * (2 * Tlum * Czest)) * h; wych += vWych * h; }

        static double Miekko(double a) => WychylMax * Math.Tanh(a / Jedn.G * WychylNaG / WychylMax);
    }

    /// <summary>Przesunięcie oczu (układ samolotu, m): wychylenie tułowia i szerszy krok; faza = ChodGracza.Faza, yaw = kierunek patrzenia.</summary>
    public W3 Oczy(double faza, double yaw)
    {
        double bok = KrokBok * Niepokoj * Math.Sin(faza);
        return new W3(wych.X + bok * Math.Cos(yaw), 0, wych.Z - bok * Math.Sin(yaw)) * Idzie;
    }

    /// <summary>Obrót głowy (rad, układ samolotu) pasujący do przesunięcia oczu: ciało przechyla się od stóp.</summary>
    public static W3 Kat(W3 oczy) => new(oczy.Z / WysOczu, 0, -oczy.X / WysOczu);
}
