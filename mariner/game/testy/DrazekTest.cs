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
        double poprz = -2; bool rosnie = true;
        for (int i = -40; i <= 40; i++) { d.Ustaw(i / 40.0, 0); rosnie &= d.Przechylenie >= poprz; poprz = d.Przechylenie; }
        S("krzywa bez skoków w dół", rosnie);
    }
}
