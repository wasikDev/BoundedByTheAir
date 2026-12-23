// Drążek myszą (2026-12-23, prośba użytkownika: „coś jak joystick myszką w War Thunder”): ruch myszy przesuwa wirtualny drążek,
// a po chwili bez ruchu drążek sam wraca na środek (prośba użytkownika z tego samego dnia). To tylko położenie ręki; opór i bezwładność wolantu dokłada Wejscie.CzytajStery,
// tak samo jak przy joysticku. Bez Godota (test: `drazek`).
using System;

namespace Mariner.Sim;

public sealed class DrazekMyszy
{
    public const double PikseliNaPelne = 300;   // tyle pikseli od środka do oporu przy czułości 1,0 (na oko)
    public const double Strefa = 0.03;          // martwa strefa: łatwo trafić w zero (na oko)

    public const double SzybPowrotu = 1.2;      // powrót na środek: część pełnego wychylenia na sekundę (na oko)
    const double Drgniecie = 2;                 // px: mniejsze przesunięcia (drganie czujnika, stołu) nie liczą się jako ruch
    double bezRuchu, sumaX, sumaY;

    /// <summary>Położenie ręki −1…1: X + = w prawo, Y + = do siebie (nos w górę).</summary>
    public double X { get; private set; }
    public double Y { get; private set; }

    public void Rusz(double dxPx, double dyPx, double czulosc, bool odwrocY)
    {
        sumaX += dxPx; sumaY += dyPx;
        if (sumaX * sumaX + sumaY * sumaY >= Drgniecie * Drgniecie) bezRuchu = sumaX = sumaY = 0;
        double k = czulosc / PikseliNaPelne;
        X = Math.Clamp(X + dxPx * k, -1, 1);
        Y = Math.Clamp(Y + (odwrocY ? -dyPx : dyPx) * k, -1, 1);   // mysz do siebie (w dół ekranu) = drążek do siebie
    }

    /// <summary>Upływ czasu: gdy mysz stoi dłużej niż zwloka [s], drążek wraca po prostej na środek. zwloka ≤ 0 = nie wraca;
    /// trzymaj (Alt, rozglądanie) = stoi w miejscu, a zwłoka liczy się od nowa.</summary>
    public void Krok(double dt, double zwloka, bool trzymaj)
    {
        if (trzymaj || zwloka <= 0) { bezRuchu = 0; return; }
        bezRuchu += dt;
        double r = Math.Sqrt(X * X + Y * Y);
        if (bezRuchu < zwloka || r == 0) return;
        double k = Math.Max(0, 1 - SzybPowrotu * dt / r);
        X *= k; Y *= k;
    }

    public void Ustaw(double x, double y) { X = Math.Clamp(x, -1, 1); Y = Math.Clamp(y, -1, 1); }
    public void Srodek() => X = Y = 0;

    public double Przechylenie => Krzywa(X);
    public double Pochylenie => Krzywa(Y);

    /// <summary>Koło środka łagodniej niż przy oporze (drobne poprawki kursu), na końcu zawsze pełne wychylenie.</summary>
    static double Krzywa(double v)
    {
        double a = Math.Abs(v);
        if (a <= Strefa) return 0;
        a = (a - Strefa) / (1 - Strefa);
        return Math.Sign(v) * (0.7 * a + 0.3 * a * a * a);
    }
}
