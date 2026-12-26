// Chód gracza (Sim/ChodGracza.cs): rozpęd, hamowanie, omijanie narożników mebli i zwężających się burt, kołysanie.
using System;
using Mariner.Sim;

static class ChodTest
{
    const double Dt = 1.0 / 60;

    /// <summary>Manewry i turbulencja wobec idącego (Sim/BujanieChodu.cs): na spokojnie nic, w burzy lekko, stojącego nie rusza.</summary>
    public static void Bujanie(Geometria geo)
    {
        double Ustalony(W3 g, double ks) { var b = new BujanieChodu(); for (int i = 0; i < 300; i++) b.Krok(Dt, g, 0, ks, 1.8); return b.Mnoznik; }
        W3 Pochyl(double st) => new(0, -Jedn.G * Math.Cos(st * Jedn.Deg), Jedn.G * Math.Sin(st * Jedn.Deg));   // + = nos w górę, ciągnie do ogona
        Program.Sprawdz("chód w locie poziomym", Ustalony(Pochyl(0), -1), 1, 1);
        Program.Sprawdz("przelot z nosem 3° w górę: bez zmian", Ustalony(Pochyl(3), 1), 1, 1);
        Program.Sprawdz("nos 10° w górę, idzie do dziobu", Ustalony(Pochyl(10), -1), 0.80, 0.88);
        Program.Sprawdz("nos 10° w górę, idzie do ogona", Ustalony(Pochyl(10), 1), 1.03, 1.10);
        Program.Sprawdz("zakręt 1,4 g", Ustalony(new W3(0, -1.4 * Jedn.G, 0), -1), 0.75, 0.88);
        {   // przechył kamery w tę samą stronę co przesunięcie oczu
            var k = BujanieChodu.Kat(new W3(0.05, 0, 0.03)); var g = W3.Cross(k, new W3(0, 1.6, 0));
            Program.Sprawdz("przechył zgodny z wychyleniem", (g - new W3(0.05, 0, 0.03)).Dl, 0, 1e-9, "m");
        }
        var loty = new[] { ("pogodnie", 0.6), ("burza pod chmurą", 1.9), ("chmura burzowa", 4.6) };
        var wyniki = new (double mn, double mnMin, double niep, double znos, double zboczenie, double oczy2, double oczy, double stoiMax)[loty.Length];
        System.Threading.Tasks.Parallel.For(0, loty.Length, nr =>
        {
            double turb = loty[nr].Item2;
            var s = new Samolot(geo, 50000); s.Wiatr.Turbulencja = turb; s.Wiatr.PredkoscKt = 12; s.UstawWPowietrzu(new W3(0, 600, 0), 0, 130);
            var idzie = new BujanieChodu(); var stoi = new BujanieChodu();
            double faza = 0, mn = 0, mnMin = 2, znos = 0, oczy = 0, oczy2 = 0, niep = 0, stoiMax = 0, px = 0, zboczenie = 0; int n = 0;
            for (int i = 0; i < 120 * 65; i++)
            {
                s.Q.Katy(out _, out double poch, out double prze);
                s.Ster.Pochylenie = Math.Clamp(0.12 * (Math.Clamp(3 + 0.04 * (600 - s.Poz.Y) - 0.5 * s.Vy, -4, 9) - poch / Jedn.Deg) - 2.0 * s.Om.X, -1, 1);
                s.Ster.Przechylenie = Math.Clamp(-1.5 * prze + 0.8 * s.Om.Z, -1, 1); s.Ster.Kierunek = Math.Clamp(3 * s.Beta, -1, 1);
                for (int k = 0; k < 2; k++) s.Ster.Przepustnica[k] = Math.Clamp(0.55 + 0.03 * (130 - s.IasKt), 0.2, 1);
                s.Krok(1.0 / 120);
                if (i % 2 != 0 || i < 300) continue;
                var g = PostawaZalogi.Odczuwana(PostawaZalogi.Sila(s.SilaWlasciwa, s.Q), s.Om, s.Eps, new W3(0, 2.05, 14.4) - s.SrodekMasyModelu);
                idzie.Krok(Dt, g, 0, 1, 1.8); stoi.Krok(Dt, g, 0, 0, 0); faza += 1.8 * Dt * Math.PI / ChodGracza.KrokM;
                if (i < 600) continue;
                n++; var o = idzie.Oczy(faza, Math.PI); double d = Math.Sqrt(o.X * o.X + o.Z * o.Z);
                mn += idzie.Mnoznik; mnMin = Math.Min(mnMin, idzie.Mnoznik); znos = Math.Max(znos, Math.Sqrt(idzie.VX * idzie.VX + idzie.VS * idzie.VS));
                oczy = Math.Max(oczy, d); oczy2 += d * d; niep += idzie.Niepokoj;
                px = px * (1 - Dt / 3) + idzie.VX * Dt; zboczenie = Math.Max(zboczenie, Math.Abs(px));
                var p = stoi.Oczy(faza, 0); stoiMax = Math.Max(stoiMax, Math.Abs(p.X) + Math.Abs(p.Z) + Math.Abs(stoi.VX) + Math.Abs(stoi.VS));
            }
            wyniki[nr] = (mn / n, mnMin, niep / n, znos, zboczenie, Math.Sqrt(oczy2 / n), oczy, stoiMax);
        });
        for (int nr = 0; nr < loty.Length; nr++)
        {
            var (nazwa, turb) = loty[nr]; var (mn, mnMin, niep, znos, zboczenie, oczy2, oczy, stoiMax) = wyniki[nr];
            Console.WriteLine($"  {nazwa}: niepokój {niep:F2}, chód śr. ×{mn:F2} (min. {mnMin:F2}), znos do {znos:F2} m/s, zboczenie w ciągu 3 s do {zboczenie * 100:F0} cm, oczy {oczy2 * 100:F1} cm śr. / {oczy * 100:F1} cm maks.");
            Program.Sprawdz($"{nazwa}: stojącego nie buja", stoiMax, 0, 0);
            if (turb < 1) { Program.Sprawdz("pogodnie: chód prawie bez zmian", mn, 0.95, 1.03); Program.Sprawdz("pogodnie: znos", znos, 0, 0.05, "m/s"); }
            if (turb > 4) { Program.Sprawdz("chmura burzowa: chód wolniejszy", mn, 0.65, 0.9); Program.Sprawdz("chmura burzowa: oczy, maks.", oczy, 0.03, 0.10, "m"); Program.Sprawdz("chmura burzowa: zboczenie z drogi", zboczenie, 0.03, 0.30, "m"); }
        }
    }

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
            double nach = wn.Nachylenie(-0.5, 6.4, wn.Podloga(-0.5, 6.4, 1.6) ?? 0);
            Program.Sprawdz("schodki 53: prędkość w pionie", nach * ChodGracza.Predkosc * Math.Min(1, ChodGracza.PionSchodki / (ChodGracza.Predkosc * nach)), 0.6, 0.71, "m/s");
        }
    }
}
