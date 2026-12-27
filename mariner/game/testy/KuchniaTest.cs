// Kuchnia (Sim/Kuchnia.cs, Prowiant.cs): dotnet run -c Release -- kuchnia (sekundy)
using System;
using Mariner.Sim;

static class KuchniaTest
{
    public static int Bledy;
    static void T(string co, bool ok, string ile = "") { if (!ok) Bledy++; Console.WriteLine($"  [{(ok ? "OK" : "!!")}] {co}{(ile == "" ? "" : ": " + ile)}"); }

    public static void Uruchom(Geometria geo)
    {
        const double Dt = 0.1;
        int mel = 0;
        double Az(Kuchnia k, int i, StanGarnka s, int poz, double max, bool prad = true)
        {
            int[] p = { i == 0 ? poz : 0, i == 1 ? poz : 0 }; double t = 0;
            for (; t < max && k.Naczynia[i].Stan != s; t += Dt) k.Krok(Dt, prad, p, 15, 1, _ => mel++);
            return t;
        }
        var ku = new Kuchnia();
        ku.Naczynia[0].Nastaw(15);
        double hi = Az(ku, 0, StanGarnka.Gotowe, 3, 1200);
        T("kawa na HIGH w 2–5 min", hi is > 120 and < 300, $"{hi:F0} s"); T("jeden meldunek o kawie", mel == 1, $"{mel}");
        double spal = Az(ku, 0, StanGarnka.Przypalone, 3, 2000);
        T("zapomniana na HIGH przypala się po 3–8 min", spal is > 180 and < 480, $"{spal:F0} s");
        T("z przypalonego nic się nie naleje", !ku.Nalej(0));

        ku = new Kuchnia(); ku.Naczynia[1].Nastaw(15);
        double med = Az(ku, 1, StanGarnka.Gotowe, 2, 2000); T("gulasz na MEDIUM w 3–8 min", med is > 180 and < 480, $"{med:F0} s");
        double low = Az(ku, 1, StanGarnka.Przypalone, 1, 7200); double temp = ku.Naczynia[1].Temp;
        T("LOW trzyma ciepło 2 h i nie przypala", low >= 7199 && temp is > Kuchnia.Goraca and < 97, $"{temp:F0}°C");
        for (int i = 0; i < 6000; i++) ku.Krok(Dt, false, new[] { 3, 3 }, 15, 1, _ => mel++);
        T("bez prądu stygnie", ku.Naczynia[1].Temp < temp - 15 && ku.Zar[1] < 0.01, $"{ku.Naczynia[1].Temp:F0}°C po 10 min");
        int n = 0; while (ku.Nalej(1)) n++;
        T("porcji tyle, ile w garnku, potem pusty", n == ku.Naczynia[1].Pelny && ku.Naczynia[1].Stan == StanGarnka.Pusty, $"{n}");
        ku.Naczynia[0].Nastaw(15); for (int i = 0; i < 10; i++) ku.Krok(Dt, true, new[] { 3, 0 }, 15, 2.6, _ => mel++); T("sekunda przy 2,6 g wylewa imbryk", ku.Naczynia[0].Stan == StanGarnka.Pusty);
        ku.Naczynia[0].Nastaw(15); for (int i = 0; i < 10; i++) ku.Krok(Dt, true, new[] { 3, 0 }, 15, 1.8, _ => mel++); T("1,8 g jeszcze nie", ku.Naczynia[0].Stan == StanGarnka.Grzeje);
        foreach (StanGarnka s in Enum.GetValues<StanGarnka>()) { var g = new Garnek("x", 8, 90, 60) { Stan = s, Porcje = 8 }; T($"stan {s} przechodzi przez telemetrię", Kuchnia.Rozpakuj(Kuchnia.Spakuj(g)) == (s, 8)); }

        // w samolocie: prąd z szyny 12, pobór i meldunek, po którym odzywa się załoga
        var sam = new Samolot(geo, 50000); sam.Wiatr.Turbulencja = 0; var y = new Systemy { LosoweAwarie = false };
        sam.UstawWPowietrzu(new W3(0, 900, 0), 0, 140); y.PoUstawieniu(sam, true);
        y.K.Ustaw(Kabina.I("KU_PALNIK_1"), 3);
        y.Kuchnia.Naczynia[0].Nastaw(15); double kawa = y.KawaCzas; double tt = 0; bool glos = false;
        for (; tt < 600 && y.Kuchnia.Naczynia[0].Stan == StanGarnka.Grzeje; tt += 1.0 / 30) { sam.Nz = 1; y.Krok(1.0 / 30, sam); foreach (var m in y.Meldunki) glos |= GlosyRadia.Interkom(m).Count > 0 && m.StartsWith("Kuchnia:"); y.Meldunki.Clear(); }
        T("w locie kawa dochodzi, meldunek ma głos", y.Kuchnia.Naczynia[0].Stan == StanGarnka.Gotowe && glos && y.KawaCzas > kawa, $"{tt:F0} s");
        y.K.Ustaw(Kabina.I("FE_SZ_KUCHNIA"), 0); for (int i = 0; i < 3000; i++) y.Krok(1.0 / 30, sam);
        T("szyna 12 wyłączona: palnik gaśnie", y.Kuchnia.Zar[0] < 0.25, $"{y.Kuchnia.Zar[0]:F2}");

        // skutki
        var e = new EmocjeZalogi(1); var kto = e.Kto("nav"); kto.Strach = 0.5; double duch = kto.Morale;
        T("bot dziękuje, mniej się boi", e.Poczestuj("nav", Prowiant.Kawa, true) != null && kto.Strach < 0.45 && kto.Morale > duch, $"strach {kto.Strach:F2}, duch {duch:F2} → {kto.Morale:F2}");
        T("drugiej kawy od razu nie chce", e.Poczestuj("nav", Prowiant.Kawa, true) == null); T("ale gulasz tak", e.Poczestuj("nav", Prowiant.Gulasz, true) != null);
        double Cieplo(bool kawaDostal) { var z = new ZdrowieZalogi(); if (kawaDostal) z.Zjedz(Prowiant.Kawa, true, 0); for (int i = 0; i < 1800; i++) z.KrokCiepla(0.1, -5, 0, 0, false, false); return z.Cieplo; }
        T("kawa spowalnia wychłodzenie", Cieplo(true) > Cieplo(false) + 0.1, $"po 3 min przy −5°C {Cieplo(false):F1} → {Cieplo(true):F1}°C");
    }
}
