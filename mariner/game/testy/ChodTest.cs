// Chód gracza (Sim/ChodGracza.cs): rozpęd, hamowanie, omijanie narożników mebli i zwężających się burt, kołysanie.
using System;
using Mariner.Sim;

static class ChodTest
{
    const double Dt = 1.0 / 60;

    public static void Uruchom(Geometria geo)
    {
        var wn = new Wnetrze(geo.Wnetrze);
        if (!wn.Jest) { Console.WriteLine("  model bez wnętrza — pomijam"); return; }
        {
            var c = new ChodGracza(); double t = 0, droga = 0;
            while (c.VS < 0.9 * ChodGracza.Predkosc) { c.Rozped(Dt, 0, ChodGracza.Predkosc); t += Dt; }
            Program.Sprawdz("rozpęd do 90 % prędkości", t, 0.1, 0.3, "s");
            t = 0;
            while (c.VS > 0) { droga += c.Rozped(Dt, 0, 0).ds; t += Dt; }
            Program.Sprawdz("po puszczeniu klawisza jeszcze jedzie", droga, 0.02, 0.15, "m");
            Program.Sprawdz("i staje po", t, 0.05, 0.35, "s");
        }
        {   // kroki: stopa co 0,7 m, oczy najniżej przy stopie
            var c = new ChodGracza(); int stopy = 0; double min = 1, max = -1;
            for (int i = 0; i < 600; i++) { if (c.Kroki(Dt, ChodGracza.Predkosc * Dt)) stopy++; if (i > 60) { var k = c.Kolysanie().Gora; min = Math.Min(min, k); max = Math.Max(max, k); } }
            Program.Sprawdz("kroków na 18 m", stopy, 25, 26);
            Program.Sprawdz("kołysanie w pionie, od dołu do góry", max - min, 0.015, 0.03, "m");
        }
        {   // domyślne pole widzenia 66°: stary plik z nieruszanym 58 je dostaje, własny wybór zostaje
            int P(string t) => Mariner.Ustawienia.UstawieniaDane.Wczytaj(t).PoleWidzenia;
            Program.Sprawdz("pole widzenia: stary plik z 58", P("wersja=2\npole_widzenia=58"), 66, 66, "°");
            Program.Sprawdz("pole widzenia: stary plik z 62", P("wersja=2\npole_widzenia=62"), 62, 62, "°");
            Program.Sprawdz("pole widzenia: nowy plik z 58", P("wersja=3\npole_widzenia=58"), 58, 58, "°");
        }
        // z każdego wolnego miejsca (siatka 10 cm) 0,5 s prosto wzdłuż i w poprzek kadłuba
        int prob = 0, stareStoi = 0, noweStoi = 0, gorzej = 0, wMeblu = 0, wBurcie = 0, szybko = 0, wbok = 0;
        foreach (double poziom in new[] { 0.9, 0.75, 1.05, 2.25, 2.55 })
            for (double s = 1.0; s < 22.5; s += 0.1)
                for (double x = -1.2; x <= 1.2; x += 0.1)
                {
                    if (wn.Podloga(x, s, poziom) is not double h || Math.Abs(h - poziom) > 0.02 && s < 16.2) continue;
                    if (wn.Kolizja(x, s, h) || Math.Abs(x) > wn.PolSzer(s, h + Wnetrze.Biodro) - Wnetrze.Promien) continue;
                    foreach (var (kx, ks) in new[] { (0.0, 1.0), (0.0, -1.0), (1.0, 0.0), (-1.0, 0.0) })
                    {
                        var st = (x, h, s); var no = st; var c = new ChodGracza(); double v = ChodGracza.Predkosc * Dt;
                        for (int i = 0; i < 30; i++)
                        {
                            st = wn.Ruch(st.x, st.h, st.s, kx * v, ks * v);
                            var p = no; no = c.Krok(wn, no.x, no.h, no.s, kx * v, ks * v);
                            // cofnięcie od burty (Ruch) może dać skok, ale nie z omijania
                            var r = wn.Ruch(p.x, p.h, p.s, kx * v, ks * v);
                            if (no != r && Math.Sqrt(Math.Pow(no.x - p.x, 2) + Math.Pow(no.s - p.s, 2)) > v * 1.05) szybko++;
                        }
                        double ds = (st.x - x) * kx + (st.s - s) * ks, dn = (no.x - x) * kx + (no.s - s) * ks;
                        prob++;
                        if (ds < 0.45) stareStoi++;
                        if (dn < 0.45) noweStoi++;
                        bool Burta((double x, double h, double s) q) => Math.Abs(q.x) > wn.PolSzer(q.s, q.h + Wnetrze.Biodro) - Wnetrze.Promien + 0.06;
                        if (dn < ds - 0.02) { gorzej++; if (gorzej < 6) Console.WriteLine($"    gorzej: ({x:F1} {h:F2} {s:F1}) kier {kx} {ks}: {ds:F2} → {dn:F2}, koniec x {no.x:F2} s {no.s:F2}"); }
                        if (wn.Kolizja(no.x, no.s, no.h) && !wn.Kolizja(st.x, st.s, st.h)) { wMeblu++; if (wMeblu < 6) Console.WriteLine($"    mebel: ({x:F1} {h:F2} {s:F1}) kier {kx} {ks}: koniec x {no.x:F2} s {no.s:F2} h {no.h:F2}"); }
                        if (Burta(no) && !Burta(st)) { wBurcie++; if (wBurcie < 6) Console.WriteLine($"    burta: ({x:F1} {h:F2} {s:F1}) kier {kx} {ks}: koniec x {no.x:F2} s {no.s:F2} h {no.h:F2}"); }
                        if (dn < 0.05 && Math.Abs(kx != 0 ? no.s - s : no.x - x) > 0.1) wbok++;
                    }
                }
        Console.WriteLine($"    {prob} prób po 0,9 m: zatrzymanych na połowie drogi dawniej {stareStoi}, teraz {noweStoi}");
        Program.Sprawdz("omijanie: krótsza droga niż dawniej", gorzej, 0, 0);
        Program.Sprawdz("omijanie: koniec w meblu", wMeblu, 0, 0);
        Program.Sprawdz("omijanie: koniec w burcie", wBurcie, 0, 0);
        Program.Sprawdz("omijanie: krok dłuższy niż prędkość", szybko, 0, 0);
        Program.Sprawdz("zatrzymanych mniej niż dawniej, stosunek", (double)noweStoi / stareStoi, 0, 0.97);
        Program.Sprawdz("idąc prosto w ścianę nie zjeżdża w bok, udział prób", (double)wbok / prob, 0, 0.02);
        {   // schodki 53: w pionie ≤ 0,7 m/s jak dotąd
            double nach = wn.Nachylenie(0.45, 6.0, wn.Podloga(0.45, 6.0, 1.6) ?? 0);
            Program.Sprawdz("schodki 53: prędkość w pionie", nach * ChodGracza.Predkosc * Math.Min(1, ChodGracza.PionSchodki / (ChodGracza.Predkosc * nach)), 0.6, 0.71, "m/s");
        }
    }
}
