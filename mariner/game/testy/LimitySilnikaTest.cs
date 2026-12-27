// Ograniczenia czasowe silników (Sim/SystemyLimitySilnika.cs): dotnet run -c Release -- limity
using System;
using System.Linq;
using Mariner.Sim;

static class LimitySilnikaTest
{
    const double Dt = 1.0 / 60;

    public static void Uruchom(Geometria geo, Action<string, bool, string> spr)
    {
        static int I(string id) => Kabina.I(id);
        (Samolot s, Systemy y) Lot(double ft)
        {
            var s = new Samolot(geo, 50000); s.Wiatr.Turbulencja = 0; s.Wiatr.PredkoscKt = 0;
            var y = new Systemy { LosoweAwarie = false };
            s.UstawWPowietrzu(new W3(0, ft * Jedn.Ft, 0), 0, 140); y.PoUstawieniu(s, true);
            y.MechanikAI = false;
            return (s, y);
        }
        // same systemy i silniki, samolot stoi w miejscu trasy: liczą się tylko silniki
        void Krok(Samolot s, Systemy y, double sek, Action? co = null)
        {
            for (int i = 0; i < sek / Dt; i++)
            {
                co?.Invoke(); y.Krok(Dt, s);
                double t = 288 - 0.0065 * s.Poz.Y, p = 101325 * Math.Pow(t / 288, 5.256);
                for (int k = 0; k < 2; k++) s.Silniki[k].Krok(Dt, s.Ster.Przepustnica[k], s.Ster.Obroty[k], p / 287 / t, p, t, 72);
            }
        }
        bool Mowil(Systemy y, string co) => y.Meldunki.Any(m => m.Contains(co));

        // moc startowa
        var (s, y) = Lot(1000);
        void Chlodno() { y.TempGlowic[0] = y.TempGlowic[1] = 200; }
        y.K.Ustaw(I("PRZEP_L"), 1); y.K.Ustaw(I("OBR_L"), 1); y.K.Ustaw(I("OBR_P"), 0.75f);
        void Ciagla() { Chlodno(); y.K.Ustaw(I("PRZEP_P"), (float)s.Silniki[1].GazDla(Silnik.MpCiagla)); }
        Krok(s, y, 230, Ciagla);
        spr("4 min mocy startowej: jeszcze bez ostrzeżenia i zużycia", !Mowil(y, "mocy startowej") && y.Zuzycie[0] == 0, $"{s.Silniki[0].Mp:F1} inHg, zużycie {y.Zuzycie[0]:F3}");
        Krok(s, y, 30, Ciagla); spr("mechanik uprzedza minutę przed limitem", Mowil(y, "za minutę") && y.Zuzycie[0] == 0, $"{y.CzasMocyStartowej[0]:F0} s");
        Krok(s, y, 160, Ciagla); spr("7 min mocy startowej: silnik zużyty w ok. 40 %, ale działa", y.Zuzycie[0] is > 0.35 and < 0.45 && y.Dziala[0], $"{y.Zuzycie[0]:F2}");
        spr("moc ciągła 38,5 inHg / 2400 bez limitu", y.Zuzycie[1] == 0 && y.CzasMocyStartowej[1] + y.CzasMocyBojowej[1] == 0, $"{s.Silniki[1].Mp:F1} inHg");
        spr("meldunek o zużyciu 25 %", Mowil(y, "zużyty w 25"), "");
        spr("moc spada już po dwóch minutach ponad limit", s.Silniki[0].Sprawnosc is > 0.8 and < 0.92, $"{s.Silniki[0].Sprawnosc:F2}");
        double z = y.Zuzycie[0]; y.K.Ustaw(I("PRZEP_L"), 0.6f); Krok(s, y, 120, Chlodno);
        spr("po zdjęciu gazu zużycie stoi, licznik się cofa", Math.Abs(y.Zuzycie[0] - z) < 0.002 && y.CzasMocyStartowej[0] < 310, $"{y.Zuzycie[0]:F2}, {y.CzasMocyStartowej[0]:F0} s");
        y.K.Ustaw(I("PRZEP_L"), 1); Krok(s, y, 330, Chlodno); spr("kto nie zdejmie gazu, zaciera silnik", !y.Dziala[0], $"{y.Zuzycie[0]:F2}");
        y.Napraw(s); spr("naprawa zeruje liczniki", y.CzasMocyStartowej[0] == 0 && y.Zuzycie[0] == 0, "");

        // moc bojowa: 40,5 inHg i 2600 obr/min
        (s, y) = Lot(1000); y.K.Ustaw(I("OBR_L"), 0.875f);
        void Bojowa() { Chlodno(); y.K.Ustaw(I("PRZEP_L"), (float)s.Silniki[0].GazDla(Silnik.MpWojenna)); }
        Krok(s, y, 290, Bojowa); spr("moc bojowa: ostrzeżenie przed upływem 5 min, bez zużycia", Mowil(y, "na mocy bojowej, za minutę") && y.Zuzycie[0] == 0 && y.CzasMocyStartowej[0] == 0, $"{s.Silniki[0].Mp:F1} inHg, {y.CzasMocyBojowej[0]:F0} s");
        Krok(s, y, 70, Bojowa); spr("po 6 min mocy bojowej silnik się zużywa", y.Zuzycie[0] is > 0.05 and < 0.15 && Mowil(y, "za długo na mocy bojowej"), $"{y.Zuzycie[0]:F2}");

        // zimny olej
        (s, y) = Lot(1000); y.K.Ustaw(I("PRZEP_L"), 1); y.K.Ustaw(I("PRZEP_P"), 1);
        Krok(s, y, 20, () => { Chlodno(); y.TempOleju[0] = 15; y.TempOleju[1] = 45; });
        spr("pełny gaz na oleju 15 °C zużywa silnik i jest meldunek", y.Zuzycie[0] is > 0.02 and < 0.08 && Mowil(y, "za wcześnie na gaz"), $"{y.Zuzycie[0]:F3} w 20 s");
        spr("olej 45 °C: bez zużycia", y.Zuzycie[1] == 0, $"{y.Zuzycie[1]:F3}");
        (s, y) = Lot(1000); y.K.Ustaw(I("PRZEP_L"), 0.02f); y.K.Ustaw(I("OBR_L"), 0);
        Krok(s, y, 10); double p0 = y.Zuzycie[0]; Krok(s, y, 30, () => y.TempOleju[0] = 15);
        spr("wolne obroty na zimnym oleju nie szkodzą", y.Zuzycie[0] - p0 < 1e-6, $"{s.Silniki[0].ObrotySilnika:F0} obr/min");

        // gorące głowice: godzina
        (s, y) = Lot(1000); y.CzasGoracych[0] = Systemy.LimitGoracych - 30;
        void Gorace() { y.TempGlowic[0] = y.TempGlowic[1] = 230; }
        Krok(s, y, 25, Gorace); spr("230 °C przed upływem godziny: bez zużycia", y.Zuzycie[0] == 0, "");
        Krok(s, y, 65, Gorace); spr("po godzinie zużywa silnik i jest meldunek", y.Zuzycie[0] is > 0.07 and < 0.12 && y.Zuzycie[1] == 0 && Mowil(y, "ponad godzinę"), $"{y.Zuzycie[0]:F3}");

        // sprężarka
        (s, y) = Lot(14000); Krok(s, y, 2);
        void Bieg(int b) { y.K.Ustaw(I("FE_SPR_L"), b); Krok(s, y, 1); }
        Bieg(1); spr("pierwsza zmiana biegu nie szkodzi", y.Zuzycie[0] < 0.01, $"{y.Zuzycie[0]:F3}");
        Krok(s, y, 60, Chlodno); double z1 = y.Zuzycie[0]; Bieg(0); spr("druga po minucie szkodzi", y.Zuzycie[0] - z1 is > 0.07 and < 0.09 && Mowil(y, "nie ostygły"), $"{y.Zuzycie[0] - z1:F3}");
        Krok(s, y, 310, Chlodno); z1 = y.Zuzycie[0]; Bieg(1); spr("po 5 min znowu wolno", y.Zuzycie[0] - z1 < 0.01, $"{y.Zuzycie[0] - z1:F3}");
        s.UstawWPowietrzu(new W3(0, 9000 * Jedn.Ft, 0), 0, 140); z1 = y.Zuzycie[0]; Bieg(0); spr("zejście na LOW poniżej 11 500 ft nie szkodzi", y.Zuzycie[0] - z1 < 0.01, $"{y.Zuzycie[0] - z1:F3}");

        // bot na jednym silniku: 12 min lotu z 1500 ft, po limicie schodzi z mocy startowej i nie spada do wody
        var geoS = new Samolot(geo, 46000); geoS.Wiatr.Turbulencja = 0; geoS.Wiatr.PredkoscKt = 0; s = geoS;
        y = new Systemy { LosoweAwarie = false, MechanikAI = true };
        s.UstawWPowietrzu(new W3(0, 1500 * Jedn.Ft, 0), 0, 130); y.Gotowy(s, true); y.WrogCzas = -1;
        var b = new BotyZalogi(5) { BezPilota = true }; foreach (var st in new[] { "copilot", "engineer" }) b.Aktywne.Add(st);
        double maxStart = 0, maxBoj = 0, minWys = 1e9;
        for (int i = 0; i < 12 * 60 * 60; i++)
        {
            if (i == 600) y.K.Ustaw(I("ZAP_P"), 0);
            b.Krok(Dt, s, y); y.Krok(Dt, s); s.Krok(Dt);
            y.WrogCzas = -1; maxStart = Math.Max(maxStart, y.CzasMocyStartowej[0]); maxBoj = Math.Max(maxBoj, y.CzasMocyBojowej[0]); minWys = Math.Min(minWys, s.WysNadWoda);
        }
        spr("bot na jednym silniku pilnuje limitu i utrzymuje lot", y.Dziala[0] && y.Zuzycie[0] < 0.1 && !s.NaWodzie, $"moc startowa najdłużej {maxStart:F0} s, bojowa {maxBoj:F0} s, zużycie {y.Zuzycie[0]:F2}, najniżej {minWys:F0} m, na końcu {s.WysNadWoda:F0} m, {s.IasKt:F0} kt, {s.Silniki[0].Mp:F0} inHg");
    }
}
