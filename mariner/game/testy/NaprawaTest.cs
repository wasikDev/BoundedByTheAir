// Naprawa krok po kroku (Sim/NaprawaReczna.cs): „ręka” przechodzi każdą naprawę, błędy obniżają jakość, odcinki do naprawy są w zasięgu przejścia.
using System;
using Mariner.Sim;

static class NaprawaTest
{
    public static int Bledy;
    static void S(string co, double v, double min, double max, string j = "")
    {
        bool ok = v >= min - 1e-9 && v <= max + 1e-9;
        if (!ok) Bledy++;
        Console.WriteLine($"  [{(ok ? "OK" : "!!")}] {co}: {v:F2} {j} (oczekiwane {min}…{max})");
    }

    const double Dt = 1 / 60.0;

    sealed class Reka
    {
        public readonly NaprawaReczna N; public double T, X, Y; public int Iskry, Zgrzyty;
        public Reka(CoNaprawiam co, bool przerwana, int ziarno) { N = new NaprawaReczna(co, przerwana, ziarno); }
        public void K(double x, double y, bool lpm)
        {
            var z = N.Krok(x, y, lpm, Dt); X = x; Y = y; T += Dt;
            if (z == ZdarzenieNaprawy.Iskra) Iskry++; if (z == ZdarzenieNaprawy.Zgrzyt) Zgrzyty++;
        }
        public void Prowadz(double x, double y, bool lpm, double v = 0.5)
        {   // ruch z prędkością v m/s
            while (Math.Sqrt((x - X) * (x - X) + (y - Y) * (y - Y)) is var d && d > v * Dt) K(X + (x - X) / d * v * Dt, Y + (y - Y) / d * v * Dt, lpm);
            K(x, y, lpm);
        }
        public void Zakrec(double cx, double r, Func<bool> dosc)
        {
            Prowadz(cx + r, 0, false); double a = 0;
            for (int i = 0; i < 3000 && !dosc(); i++) { a -= 0.18; K(cx + r * Math.Cos(a), r * Math.Sin(a), true); }
            K(X, Y, false);
        }
    }

    static Reka Przewody(bool przerwana, int ziarno, bool zle)
    {
        var r = new Reka(CoNaprawiam.Przewody, przerwana, ziarno); var n = r.N;
        for (int i = 0; i < n.Zyl; i++)
            for (int k = 0; k < 2; k++)
            {
                if (n.Cala[i]) continue;
                double x = k == 0 ? -0.057 : 0.057, y = k == 0 ? n.YLewy(i) : n.YPrawy(i);
                r.Prowadz(x, y, false);
                for (int j = 0; j < 40 && n.Obrane[i, k] < 1; j++) r.Prowadz(x + (j % 2 == 0 ? 0.015 : -0.015), y, true);
            }
        S("  etap po zdjęciu izolacji", n.Etap, 1, 1);
        for (int i = 0; i < n.Zyl; i++)
        {
            if (n.Polaczona[i]) continue;
            void Lacz(int cel) { r.Prowadz(-NaprawaReczna.KoniecZyly, n.YLewy(i), false); r.Prowadz(NaprawaReczna.KoniecZyly, n.YPrawy(cel), true); r.K(r.X, r.Y, false); }
            if (zle) for (int j = 0; j < n.Zyl; j++) if (j != i && !n.Polaczona[j]) { Lacz(j); break; }
            Lacz(i);
        }
        S("  etap po połączeniu żył", n.Etap, 2, 2);
        for (int j = 0; j < 200 && !n.Gotowa; j++) r.Prowadz(-NaprawaReczna.PolowaTasmy + 2 * NaprawaReczna.PolowaTasmy * n.Tasma, j % 2 == 0 ? 0.06 : -0.06, true, 1);
        return r;
    }

    static Reka Linka(bool przerwana, bool zaMocno)
    {
        var r = new Reka(CoNaprawiam.Linka, przerwana, 1); var n = r.N;
        for (int k = 0; k < 2; k++)
        {
            if (n.Zaczepiona[k]) continue;
            r.Prowadz(n.KX[k], n.KY[k], false); r.K(r.X, r.Y, true);
            for (int i = 0; i < 600 && !n.Zaczepiona[k]; i++) { double cx = (k == 0 ? -1 : 1) * NaprawaReczna.Oko, dx = cx - n.KX[k], dy = -n.KY[k], d = Math.Sqrt(dx * dx + dy * dy), f = Math.Min(d, 0.03) / d; r.K(n.KX[k] + dx * f, n.KY[k] + dy * f, true); }
            r.K(r.X, r.Y, false);
        }
        S("  etap po zaczepieniu końców", n.Etap, 1, 1);
        if (zaMocno)
        {
            r.Zakrec(0, 0.04, () => n.Napiecie > 1.3);
            double a = 0; for (int i = 0; i < 400 && n.Napiecie > 0.95; i++) { a += 0.18; r.K(0.04 * Math.Cos(a), 0.04 * Math.Sin(a), true); }   // popuszcza
        }
        else r.Zakrec(0, 0.04, () => n.Napiecie > 0.92);
        for (int i = 0; i < 40; i++) r.K(r.X, r.Y, false);
        S("  etap po napięciu", n.Etap, 2, 2);
        for (int k = 0; k < 2; k++) { double x = (k == 0 ? -1 : 1) * NaprawaReczna.ZaciskLinki; r.Prowadz(x, 0, false); for (int i = 0; i < 300 && n.Skret[k] < 0.95; i++) r.K(x, 0, true); r.K(x, 0, false); }
        return r;
    }

    static Reka Rura(bool cisnienie)
    {
        var r = new Reka(CoNaprawiam.Rura, true, 1); var n = r.N; n.PodCisnieniem = cisnienie;
        r.Prowadz(-0.05, 0, false);
        for (int i = 0; i < 400 && n.Etap == 0; i++) r.Prowadz(i % 2 == 0 ? 0.05 : -0.05, 0, true);
        r.K(r.X, r.Y, false);
        r.Prowadz(NaprawaReczna.LataX, NaprawaReczna.LataY, false); r.Prowadz(0, 0, true); r.K(0, 0, false);
        S("  etap po nałożeniu łaty", n.Etap, 2, 2);
        for (int k = 0; k < 2; k++) { int kk = k; r.Zakrec((k == 0 ? -1 : 1) * NaprawaReczna.OpaskaRury, 0.025, () => n.Skret[kk] > 0.95); }
        return r;
    }

    public static void Uruchom()
    {
        Console.WriteLine("Naprawa krok po kroku");
        void W(string co, Reka r, double jOd, double jDo) { S(co + ": gotowe", r.N.Gotowa ? 1 : 0, 1, 1); S(co + ": jakość", r.N.Jakosc, jOd, jDo); S(co + ": czas wprawnej ręki", r.T, 4, 45, "s"); }
        W("wiązka przerwana", Przewody(true, 3, false), 0.95, 0.95);
        W("wiązka uszkodzona", Przewody(false, 4, false), 0.95, 0.95);
        W("wiązka, złe numery", Przewody(true, 3, true), 0.75, 0.90);
        W("linka przerwana", Linka(true, false), 0.95, 0.95);
        W("linka nadpruta", Linka(false, false), 0.95, 0.95);
        W("linka przeciągnięta", Linka(true, true), 0.90, 0.90);
        W("rura, zawór OFF", Rura(false), 0.95, 0.95);
        W("rura pod ciśnieniem", Rura(true), 0.85, 0.85);
        int dobre = 0;
        for (int z = 0; z < 200; z++) { var n = new NaprawaReczna(CoNaprawiam.Przewody, z % 2 == 0, z); bool ok = true; for (int i = 0; i < n.Zyl; i++) ok &= n.Cala[i] == (n.Prawy[i] == i); if (ok) dobre++; }
        S("pęknięte żyły są pomieszane, całe idą na wprost", dobre, 200, 200);
        // każde uszkodzenie w kadłubie ma odcinek w zasięgu rąk z przejścia (gra: 1,6 m)
        var y = new Systemy { LosoweAwarie = false }; double maks = 0;
        foreach (var ins in y.Instalacje)
        {
            if (ins.CzasNaprawy <= 0) continue;
            foreach (var (mn, mx) in ins.Pudla) { ins.Miejsce = (mn + mx) * 0.5; if (Math.Abs(ins.Miejsce.X) > 3.6) continue; if (ins.MiejscePracy() is not W3 m) { S(ins.Id + " bez odcinka", 0, 1, 1); continue; } maks = Math.Max(maks, Math.Abs(m.X)); }
        }
        S("najdalszy odcinek od osi przejścia", maks, 0.2, 1.05, "m");
    }
}
