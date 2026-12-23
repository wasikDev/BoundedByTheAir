using System;
using Mariner.Sim;

/// <summary>Drążek myszą: kierunki, zatrzymanie w miejscu, opory i środek.</summary>
static class DrazekTest
{
    public static void Uruchom(Action<string, bool> S)
    {
        var d = new DrazekMyszy();
        d.Rusz(100, 0, 1, false);
        S("mysz w prawo = przechylenie w prawo, bez pochylenia", d.Przechylenie > 0 && d.Pochylenie == 0);
        double p = d.Przechylenie;
        d.Rusz(0, 0, 1, false);
        S("mysz stoi = drążek zostaje", d.Przechylenie == p);
        d.Srodek(); d.Rusz(0, 100, 1, false);
        S("mysz do siebie = nos w górę", d.Pochylenie > 0);
        d.Srodek(); d.Rusz(0, 100, 1, true);
        S("odwrócona oś: mysz do siebie = nos w dół", d.Pochylenie < 0);
        d.Srodek(); d.Rusz(5000, -5000, 1, false);
        S("pełne wychylenie dokładnie ±1", Math.Abs(d.Przechylenie - 1) < 1e-9 && Math.Abs(d.Pochylenie + 1) < 1e-9);
        d.Rusz(-100, 0, 1, false);
        S("za oporem nic się nie zbiera: ruch z powrotem działa od razu", d.Przechylenie < 0.8);
        d.Srodek(); d.Rusz(8, 8, 1, false);
        S("martwa strefa przy środku", d.Przechylenie == 0 && d.Pochylenie == 0);
        d.Srodek(); d.Rusz(150, 0, 2, false);
        S("czułość 2,0 = dwa razy krótszy ruch do oporu", Math.Abs(d.Przechylenie - 1) < 1e-9);
        void Czas(double s, double zwloka, bool alt = false) { for (int i = 0; i < s * 60; i++) d.Krok(1 / 60.0, zwloka, alt); }
        d.Ustaw(0.8, -0.4); d.Rusz(5, 0, 1, false); double x0 = d.X;
        Czas(0.5, 0.6);
        S("krótki postój myszy: drążek jeszcze stoi", d.X == x0);
        Czas(0.4, 0.6);
        S("potem wraca, w obu osiach razem", d.X < x0 && d.X > 0 && Math.Abs(d.Y / d.X + 0.4 / x0) < 1e-6);
        d.Rusz(5, 0, 1, false); double x1 = d.X; Czas(0.5, 0.6);
        S("ruch myszy przerywa powrót", d.X == x1);
        Czas(2, 0.6);
        S("na końcu dokładnie środek, bez przelotu", d.X == 0 && d.Y == 0);
        d.Ustaw(0.8, 0); Czas(5, 0.6, true);
        S("Alt trzyma wychylenie", d.X == 0.8);
        Czas(5, 0);
        S("0 s w ustawieniach = nie wraca", d.X == 0.8);
        d.Rusz(5, 0, 1, false); for (int i = 0; i < 180; i++) { d.Rusz(i % 2 == 0 ? 1 : -1, 0, 1, false); d.Krok(1 / 60.0, 0.6, false); }
        S("drganie czujnika o 1 px nie blokuje powrotu", Math.Abs(d.X) < 0.05);
        double poprz = -2; bool rosnie = true;
        for (int i = -40; i <= 40; i++) { d.Ustaw(i / 40.0, 0); rosnie &= d.Przechylenie >= poprz; poprz = d.Przechylenie; }
        S("krzywa bez skoków w dół", rosnie);
    }
}
