// Nawigator (Sim/Nawigowanie.cs, Sim/WiatrDnia.cs, radar i 2. pilot-bot): dotnet run -c Release -- nawigator
using System;
using Mariner.Sim;

static class NawigatorTest
{
    const double Dt = 1.0 / 120;

    public static void Uruchom(Geometria geo, Action<string, bool> spr)
    {
        // --- wiatr z dryfometru: trójkąt prędkości w obie strony ---
        double maxZ = 0, maxKt = 0;
        for (int kurs = 0; kurs < 360; kurs += 30)
        {
            double wz = 70, wkt = 20, vx = 140 * Math.Sin(kurs * Jedn.Deg) - wkt * Math.Sin(wz * Jedn.Deg), vn = 140 * Math.Cos(kurs * Jedn.Deg) - wkt * Math.Cos(wz * Jedn.Deg);
            double znos = Math.Round(Nawigowanie.Roznica(Math.Atan2(vx, vn) / Jedn.Deg, kurs) * 2) / 2, gs = Math.Round(Math.Sqrt(vx * vx + vn * vn));
            var (z, kt) = Nawigowanie.Wiatr(kurs, 140, znos, gs);
            maxZ = Math.Max(maxZ, Math.Abs(Nawigowanie.Roznica(z, wz))); maxKt = Math.Max(maxKt, Math.Abs(kt - wkt));
        }
        spr($"nawigator: wiatr z dryfometru, błąd do {maxZ:F1}° i {maxKt:F1} kt", maxZ < 4 && maxKt < 1.5);

        // --- lot policzonym kursem trafia w cel, a czas się zgadza ---
        var (k, mm, min) = Nawigowanie.DoPunktu(50000, -60000, 140, 70, 20);
        double x = 0, n = 0, t = min * 60;
        x = (140 * Math.Sin(k * Jedn.Deg) - 20 * Math.Sin(70 * Jedn.Deg)) * Jedn.Kt * t; n = (140 * Math.Cos(k * Jedn.Deg) - 20 * Math.Cos(70 * Jedn.Deg)) * Jedn.Kt * t;
        spr($"nawigator: kurs {k:F0}° z wiatrem, po {min:F0} min {Math.Sqrt((x - 50000) * (x - 50000) + (n - 60000) * (n - 60000)):F0} m od celu", Math.Abs(x - 50000) < 200 && Math.Abs(n - 60000) < 200);

        // --- namiary ---
        var p = Nawigowanie.Przeciecie(0, 0, 45, 40000, 0, 315);
        spr("nawigator: dwa namiary przecinają się w punkcie", p is var (px, pz) && Math.Abs(px - 20000) < 1 && Math.Abs(pz + 20000) < 1);
        spr("nawigator: namiary prawie równoległe nie dają punktu", Nawigowanie.Przeciecie(0, 0, 45, 5000, 0, 55) == null);
        var (rx, rz) = Nawigowanie.Rzut(10000, -500, 0, 0, 90);
        spr("nawigator: rzut na linię namiaru", Math.Abs(rx - 10000) < 1 && Math.Abs(rz) < 1);
        int kod = Nawigowanie.Pakuj(359.7, 43.4, 18, Nawigowanie.Cel.Baza);
        spr("nawigator: kurs w poleceniu sieciowym i meldunek", Nawigowanie.Rozpakuj(kod) == (0, 43, 18, Nawigowanie.Cel.Baza) && Nawigowanie.Meldunek(kod) == "Nawigator: kurs 000°, do bazy (tender), 43 Mm (ok. 18 min)."
            && Komunikaty.Rozpoznaj(Nawigowanie.Meldunek(kod)).Etykieta == "NAWIGATOR");

        // --- wiatr w ciągu dnia ---
        double skokZ = 0, skokKt = 0, minKt = 99, maksKt = 0, bliskoZ = 0, dalekoZ = 0; int ile = 0;
        for (int ziarno = 1; ziarno <= 40; ziarno++)
            for (double g = 0; g < 24; g += 0.5, ile++)
            {
                var (z0, kt0) = WiatrDnia.Prawdziwy(RodzajPogody.Pogodnie, ziarno, g); var (z1, kt1) = WiatrDnia.Prawdziwy(RodzajPogody.Pogodnie, ziarno, g + 0.5);
                skokZ = Math.Max(skokZ, Math.Abs(Nawigowanie.Roznica(z0, z1))); skokKt = Math.Max(skokKt, Math.Abs(kt0 - kt1)); minKt = Math.Min(minKt, kt0); maksKt = Math.Max(maksKt, kt0);
                bliskoZ += Math.Abs(Nawigowanie.Roznica(new WiatrDnia.Kartka((int)(g * 60), RodzajPogody.Pogodnie).Wiatr(ziarno, g).Z, z0));
                dalekoZ += Math.Abs(Nawigowanie.Roznica(new WiatrDnia.Kartka((int)((g + 24 - 8) % 24 * 60), RodzajPogody.Pogodnie).Wiatr(ziarno, g).Z, z0));
            }
        spr($"wiatr dnia: {minKt:F0}…{maksKt:F0} kt, w pół godziny najwyżej {skokZ:F0}° i {skokKt:F1} kt (też przez północ)", skokZ < 8 && skokKt < 2 && minKt > 6 && maksKt < 18);
        spr($"kartka: świeża myli się śr. o {bliskoZ / ile:F1}°, sprzed 8 h o {dalekoZ / ile:F1}°", bliskoZ / ile < 4 && dalekoZ > bliskoZ * 3);
        spr("kartka: kod sieciowy w obie strony, bez zaokrągleń we float", WiatrDnia.Kartka.ZKodu((int)(float)new WiatrDnia.Kartka(1439, RodzajPogody.Burza).Kod) == new WiatrDnia.Kartka(1439, RodzajPogody.Burza) && !WiatrDnia.Kartka.ZKodu(-1).Jest);
        double staly = Pogoda.WiatrZ; Pogoda.UstawZegar(9 * 3600); var pr = WiatrDnia.Prawdziwy(Pogoda.Cel, Pogoda.Ziarno, 9);
        spr("wiatr dnia: gra wieje tak, jak liczy rozpiska", Math.Abs(Pogoda.WiatrZ - pr.Z) < 0.01 && Math.Abs(Pogoda.WiatrKt - pr.Kt) < 0.01);
        Pogoda.UstawZegar(-1); spr("wiatr dnia: bez zegara wiatr stały", Pogoda.WiatrZ == staly);

        // --- radar podaje pozycję z radiolatarni bazy ---
        var s = new Samolot(geo, 50000); s.Wiatr.Turbulencja = 0; s.Wiatr.PredkoscKt = 0;
        var y = new Systemy { LosoweAwarie = false, Misja = new Misja(11) };
        s.UstawWPowietrzu(new W3(60000, 450, -40000), 250 * Jedn.Deg, 140); y.PoUstawieniu(s, true); y.Krok(Dt, s);
        y.RadarNadaje = true; y.K.Ustaw(Kabina.I("RADAR_TRYB"), 1); y.K.Ustaw(Kabina.I("RADAR_STROJ"), 0.62f); y.K.Ustaw(Kabina.I("RADAR_ZAKRES"), 3);
        var r = y.ZglosKontakt(s);
        double bx = -Math.Sin(r.Rzecz * Jedn.Deg) * r.OdlMm * 1852, bz = Math.Cos(r.Rzecz * Jedn.Deg) * r.OdlMm * 1852, blad = Math.Sqrt((bx - 60000) * (bx - 60000) + (bz + 40000) * (bz + 40000));
        spr($"radar BEACON: pozycja z bazy {blad / 1000:F1} km od prawdziwej", r.Ok && r.Punkt == 0 && blad < 5500);
        y.K.Ustaw(Kabina.I("RADAR_STROJ"), 0.1f);
        spr("radar źle dostrojony: nie ma czego podać", !y.ZglosKontakt(s).Ok);

        // --- kurs od człowieka: 2. pilot-bot skręca i trzyma ---
        s = new Samolot(geo, 50000); s.Wiatr.Turbulencja = 0; s.Wiatr.PredkoscKt = 0;
        y = new Systemy { LosoweAwarie = false, Misja = new Misja(11) }; y.Misja.Etap = EtapMisji.Patrol;
        s.UstawWPowietrzu(new W3(0, 450, 0), 40 * Jedn.Deg, 140); y.PoUstawieniu(s, true);
        var b = new BotyZalogi(3) { BezPilota = true }; b.Aktywne.Add("copilot");
        void Lec(double sek) { for (int i = 0; i < sek * 120; i++) { s.Ster.Pochylenie = s.Ster.Przechylenie = s.Ster.Kierunek = 0; y.WrogCzas = -1; b.Krok(Dt, s, y); y.Krok(Dt, s); s.Krok(Dt); } }
        Lec(3);
        spr("kurs dla pilotów: na początku żaden", b.KursDlaPilotow(s, y) < 0);
        b.KursOdNawigatora(Nawigowanie.Pakuj(110, 40, 17, Nawigowanie.Cel.Sektor), s, y);
        spr("kurs od nawigatora: meldunek i potwierdzenie bota", y.Meldunki.Exists(m => m.StartsWith("Nawigator: kurs 110°")) && y.Meldunki.Exists(m => m.StartsWith("Drugi pilot: biorę kurs 110°")) && b.KursDlaPilotow(s, y) == 110);
        Lec(75);
        spr($"2. pilot-bot trzyma podany kurs 110° (jest {(s.KursDeg + 360) % 360:F0}°)", Math.Abs(Nawigowanie.Roznica(s.KursDeg, 110)) < 4);

        // --- podpowiedzi „TERAZ” ---
        var st = new Nawigowanie.Stan { Etap = EtapMisji.Odprawa, NaWodzie = true, CelZnany = true, Kurs = 72, Mm = 45, Min = 19, KursPodany = -1, WiatrWiek = -1, PozycjaWiek = 0, Kandydat = "" };
        Nawigowanie.Przycisk P() => Nawigowanie.Teraz(st).P;
        spr("TERAZ na odprawie: podaj kurs", P() == Nawigowanie.Przycisk.PodajKurs);
        st.KursPodany = 72; st.PodanyDoCelu = true; bool spokoj = P() == Nawigowanie.Przycisk.Brak;
        st.Etap = EtapMisji.Patrol; st.NaWodzie = false; st.Dryfometr = true;
        spr("TERAZ po starcie: zmierz wiatr", spokoj && P() == Nawigowanie.Przycisk.ZmierzWiatr);
        st.WiatrWiek = 1; spokoj = P() == Nawigowanie.Przycisk.Brak; st.Kurs = 80;
        spr("TERAZ: poprawka kursu od 5°", spokoj && P() == Nawigowanie.Przycisk.PodajKurs);
        st.Kurs = 72; st.KartkaZla = true; bool radio = P() == Nawigowanie.Przycisk.PoprosRadio; st.KartkaZla = false; st.PozycjaWiek = 30;
        spr("TERAZ: zła kartka → radio, stara pozycja → radar", radio && P() == Nawigowanie.Przycisk.PoprosRadar);
        st.Kandydat = "radar 0915"; bool przyjmij = P() == Nawigowanie.Przycisk.PrzyjmijPozycje; st.Kandydat = ""; st.WSektorze = true;
        spr("TERAZ: nowa pozycja, potem szukanie w sektorze", przyjmij && P() == Nawigowanie.Przycisk.SzukajWSektorze);
        st.Etap = EtapMisji.Kontakt; bool pros = P() == Nawigowanie.Przycisk.PoprosRadar; st.OkretZnany = true; st.Cel = Nawigowanie.Cel.Sektor;
        spr("TERAZ przy kontakcie: radar, potem cel OKRĘT", pros && P() == Nawigowanie.Przycisk.CelOkret);
    }
}
