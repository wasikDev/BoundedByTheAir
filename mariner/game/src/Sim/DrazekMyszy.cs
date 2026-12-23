// Drążek myszą (2026-12-23, prośba użytkownika: „coś jak joystick myszką w War Thunder”): ruch myszy przesuwa wirtualny drążek,
// który zostaje tam, gdzie go zostawiono. To tylko położenie ręki; opór i bezwładność wolantu dokłada Wejscie.CzytajStery,
// tak samo jak przy joysticku. Bez Godota (test: `drazek`).
using System;

namespace Mariner.Sim;

public sealed class DrazekMyszy
{
    public const double PikseliNaPelne = 300;   // tyle pikseli od środka do oporu przy czułości 1,0 (na oko)
    public const double Strefa = 0.03;          // martwa strefa: łatwo trafić w zero (na oko)

    /// <summary>Położenie ręki −1…1: X + = w prawo, Y + = do siebie (nos w górę).</summary>
    public double X { get; private set; }
    public double Y { get; private set; }

    public void Rusz(double dxPx, double dyPx, double czulosc, bool odwrocY)
    {
        double k = czulosc / PikseliNaPelne;
        X = Math.Clamp(X + dxPx * k, -1, 1);
        Y = Math.Clamp(Y + (odwrocY ? -dyPx : dyPx) * k, -1, 1);   // mysz do siebie (w dół ekranu) = drążek do siebie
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
