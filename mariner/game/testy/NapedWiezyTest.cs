// Test napędu wieżyczki (Sim/NapedWiezy.cs): rozpęd, dojście bez kołysania, śledzenie celu, dobieg po zaniku prądu, niezależność od klatek.
// dotnet run -c Release -- naped
using System;
using Mariner.Sim;

static class NapedWiezyTest
{
    public static int Bledy;

    static void S(string co, double v, double min, double max, string j = "")
    {
        bool ok = v >= min && v <= max;
        if (!ok) Bledy++;
        Console.WriteLine($"  [{(ok ? "OK" : "!!")}] {co}: {v:F3} {j} (oczekiwane {min}…{max})");
    }

    public static void Uruchom()
    {
        foreach (double fps in new[] { 30.0, 60, 144 })
        {
            double dt = 1 / fps;
            var n = new NapedWiezy(); double t = 0, tPelna = -1, tCel = -1, max = 0;
            for (; t < 4; t += dt)
            {
                n.Krok(dt, true, true, 1.5, 0.4, false);
                if (tPelna < 0 && n.VAz > 0.95) tPelna = t;
                if (tCel < 0 && Math.Abs(n.Az - 1.5) < 0.005) tCel = t;
                max = Math.Max(max, n.Az);
            }
            S($"{fps:F0} kl./s: pełna prędkość po", tPelna, 0.2, 0.4, "s");
            S("  86° z miejsca po", tCel, 1.6, 2.4, "s");
            S("  przestrzelenie", max - 1.5, -0.001, 0.01, "rad");
            S("  na celu", Math.Abs(n.Az - 1.5) + Math.Abs(n.El - 0.4), 0, 0.001, "rad");

            // cel przesuwa się równo 0,3 rad/s: lufa ma być na nim, nie za nim
            n = new NapedWiezy(); double c = 0, blad = 0;
            for (t = 0; t < 4; t += dt) { c += 0.3 * dt; n.Krok(dt, true, true, c, 0, false); if (t > 1.5) blad = Math.Max(blad, Math.Abs(c - n.Az)); }
            S("  śledzenie 17°/s: opóźnienie", blad, 0, 0.004, "rad");
        }
        var d = new NapedWiezy(3.0);
        for (int i = 0; i < 120; i++) d.Krok(1 / 60.0, true, true, -3.0, 0, true);
        S("grzbietowa: przez rufę krótszą drogą", Math.Abs(Math.IEEERemainder(d.Az + 3.0, 2 * Math.PI)), 0, 0.005, "rad");
        d = new NapedWiezy();
        for (int i = 0; i < 60; i++) d.Krok(1 / 60.0, true, true, 3, 0, true);
        double przed = d.Az;
        for (int i = 0; i < 180; i++) d.Krok(1 / 60.0, false, true, 3, 0, true);
        S("zanik prądu: dobieg", d.Az - przed, 0.1, 0.4, "rad"); S("  i stoi", Math.Abs(d.VAz), 0, 0); S("  pompa staje", d.Pompa, 0, 0.05);
        for (int i = 0; i < 300; i++) d.Krok(1 / 60.0, true, false, 0, 0, true);
        S("pusta wieżyczka wraca do złożenia", Math.Abs(d.Az), 0, 0.005, "rad"); S("  i pompa milknie", d.Pompa, 0, 0.3);
        // bot (BotStrzelca): cel przelatuje, a ręce drżą; spust puszcza dopiero przy błędzie < 0,04 rad (Gra/Boty.cs), więc lufa musi nadążać
        d = new NapedWiezy(); var los = new Random(3); double drz = 0, kat = 0; int blisko = 0, ile = 0;
        double Gauss() => Math.Sqrt(-2 * Math.Log(1 - los.NextDouble())) * Math.Cos(2 * Math.PI * los.NextDouble());
        for (int i = 0; i < 60 * 20; i++)
        {
            double tt = i / 60.0, a = 1 / 60.0 / BotStrzelca.TauDrgan;
            drz = drz * (1 - a) + Gauss() * 1.7 * BotStrzelca.SigmaDrgan * Math.Sqrt(2 * a);
            kat = 0.6 * Math.Sin(tt * 0.6);
            d.Krok(1 / 60.0, true, true, kat + drz, 0, false);
            if (tt > 1) { ile++; if (Math.Abs(kat + drz - d.Az) < 0.04) blisko++; }
        }
        S("bot: lufa przy celu (< 0,04 rad)", 100.0 * blisko / ile, 97, 100, "% czasu");
        d = new NapedWiezy(1.2);
        for (int i = 0; i < 60; i++) { d.Krok(1 / 60.0, true, true, 1.309, 0, false); d.Ogranicz(-1.309, 1.309, -0.785, 1.134); }
        S("ogranicznik ogonowej", d.Az, 1.300, 1.309, "rad");
        Przelaczniki();
    }

    /// <summary>Płyty w wieżyczkach (Sim/KabinaWieze.cs): każdy przełącznik odcina swoje, puszczone rękojeści i blokada zatrzymują lufy.</summary>
    static void Przelaczniki()
    {
        var y = new Systemy { LosoweAwarie = false, MechanikAI = false };
        static int B(bool b) => b ? 1 : 0;
        // ruch, spust, celownik, lampka
        int Stan(string g) => B(y.WiezaNapedzana(g)) * 1000 + B(y.SpustWiezy(g)) * 100 + B(y.CelownikWiezy(g)) * 10 + B(y.WiezaWlaczona(g));
        void U(string id, float v) => y.K.Ustaw(Kabina.I(id), v);
        foreach (var g in Kabina.Wieze)
        {
            S($"{g}: domyślnie gotowa", Stan(g), 1111, 1111); S("  bez uwag", y.PrzeszkodaWiezy(g).Length, 0, 0);
            foreach (var (co, stan) in new[] { ("ZASIL", 0), ("POMPA", 111), ("BLOKADA", 111), ("CELOWNIK", 1101), ("BRON", 1011) })
            {
                U($"WZ_{g}_{co}", 0);
                S($"  {co} wyłączone", Stan(g), stan, stan);
                if (co != "CELOWNIK") S("  jest powód na ekranie", y.PrzeszkodaWiezy(g).Length, 5, 80);
                U($"WZ_{g}_{co}", 1);
            }
        }
        U("BOM_JB_WIEZYCZKA", 0);
        S("skrzynka bombardiera gasi dziobową", Stan("BOW"), 0, 0); S("  a grzbietowej nie", Stan("DORSAL"), 1111, 1111);
        U("BOM_JB_WIEZYCZKA", 1);
        foreach (var co in Kabina.PrzygotowanieWiezy) U($"WZ_TAIL_{co}", 0);
        int ruchy = 0;
        while (y.DoPrzygotowaniaWiezy("TAIL") is int i && i >= 0 && ruchy < 20) { y.K.Ustaw(i, 1); ruchy++; }
        S("bot załącza ogonową, ruchów", ruchy, 5, 5); S("  gotowa", Stan("TAIL"), 1111, 1111);

        var n = new NapedWiezy(); double dt = 1 / 60.0;
        for (int i = 0; i < 150; i++) n.Krok(dt, true, true, 3, 0, false);
        S("ciśnienie w biegu", n.Cisnienie * 980, 900, 981, "psi");
        var (az, el) = n.Postoj; double cofniecie = 0, vMin = 0;
        for (int i = 0; i < 180; i++) { n.Krok(dt, true, false, az, el, false); vMin = Math.Min(vMin, n.VAz); cofniecie = Math.Max(cofniecie, n.Az - az); }
        S("puszczone rękojeści: staje", Math.Abs(n.VAz), 0, 0.005, "rad/s"); S("  bez szarpnięcia wstecz", -vMin, 0, 0.12, "rad/s"); S("  pompa milknie", n.Pompa, 0, 0.3);
        S("  ciśnienie jeszcze trzyma", n.Cisnienie * 980, 700, 981, "psi");
        double stoi = n.Az;
        for (int i = 0; i < 60; i++) n.Krok(dt, true, true, -2, 1, false, true);
        S("blokada trzyma lufy", Math.Abs(n.Az - stoi), 0, 0, "rad"); S("  pompa pracuje", n.Pompa, 0.8, 1);
    }
}
