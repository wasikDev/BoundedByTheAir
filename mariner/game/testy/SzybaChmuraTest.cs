// Krople na szybach w chmurze (2026-12-26): przelot przez pojedyncze kłęby, 140 kt po prostej, bez wycieraczek i z jedną.
using System;
using Mariner.Sim;

static class SzybaChmuraTest
{
    const double Dt = 1 / 60.0;

    /// <summary>Przelot 10 min po prostej, 200 m nad podstawą chmur: największa woda na szybie, ile s w chmurze i ile s widać krople.</summary>
    static (double maks, double wChmurze, double mokra, double po, double t03) Przelot(Geometria geo, RodzajPogody rodzaj, bool wycieraczka)
    {
        Pogoda.Ustaw(rodzaj, 7);
        var s = new Samolot(geo, 50000); var y = new Systemy { LosoweAwarie = false };
        s.UstawWPowietrzu(new W3(0, Pogoda.Podstawa + 200, 0), 0, 140); y.Gotowy(s, true);
        y.K.Ustaw(Kabina.I("WYCIER_L"), wycieraczka ? 1 : 0);
        double maks = 0, w = 0, m = 0, po = 0, poNaj = 0, t03 = -1;
        for (int i = 0; i < 600 * 60; i++)
        {
            y.Krok(Dt, s); s.Krok(Dt); if (y.Mokro > 0.3 && t03 < 0) t03 = w;
            s.UstawWPowietrzu(new W3(0, Pogoda.Podstawa + 200, -i * Dt * 72), 0, 140);   // tor zadany: próba dotyczy szyby, nie pilotażu
            bool wCh = Pogoda.WChmurze(s.Poz, s.Czas) > 0.3;
            if (wCh) { w += Dt; po = 0; } else if (y.Mokro > 0.1) { po += Dt; poNaj = Math.Max(poNaj, po); }
            if (y.Mokro > 0.1) m += Dt;
            maks = Math.Max(maks, y.Mokro);
        }
        return (maks, w, m, poNaj, t03);
    }

    public static void Uruchom(Geometria geo, Action<string, bool, string> spr)
    {
        bool byla = Pogoda.Aktywna; Pogoda.Aktywna = true;
        try
        {
            var a = Przelot(geo, RodzajPogody.Pogodnie, false);
            spr("kłęby pasatu: krople na szybie", a.wChmurze > 5 && a.maks is > 0.4 and <= 0.75 && a.mokra > 0.6 * a.wChmurze, $"maks. {a.maks:F2}, w chmurze {a.wChmurze:F0} s, mokra {a.mokra:F0} s");
            spr("krople szybko się pojawiają, po wyjściu szyba wysycha", a.t03 is > 0 and < 5 && a.po is > 1 and < 15, $"najdłużej {a.po:F1} s; wyraźne krople po {a.t03:F1} s w chmurze");
            var b = Przelot(geo, RodzajPogody.Pogodnie, true);
            spr("wycieraczka radzi sobie z chmurą", b.maks < 0.2, $"maks. {b.maks:F2}");
            var c = Przelot(geo, RodzajPogody.Burza, false);
            spr("chmura burzowa zalewa szybę", c.maks > 0.9, $"maks. {c.maks:F2}");
        }
        finally { Pogoda.Aktywna = byla; }
    }
}
