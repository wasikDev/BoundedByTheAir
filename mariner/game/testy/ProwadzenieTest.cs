// Prowadzenie załogi (Sim/Prowadzenie.cs, listy gracza w ListaRozruchu.cs): czy podpowiedzi, wykonane co do joty, dają skutek.
// dotnet run -c Release -- prowadzenie
using System;
using Mariner.Sim;

static class ProwadzenieTest
{
    const double Dt = 1.0 / 120;
    public static int Bledy;
    static int I(string id) => Kabina.I(id);
    static void S(string co, bool ok) { if (!ok) Bledy++; Console.WriteLine($"  [{(ok ? "OK" : "!!")}] {co}"); }

    static (Samolot, Systemy) Lot(Geometria geo, double wysM, double kurs, double kt)
    {
        var s = new Samolot(geo, 50000); s.Wiatr.Turbulencja = 0; s.Wiatr.PredkoscKt = 0;
        var y = new Systemy { LosoweAwarie = false, Misja = new Misja(11) };
        s.UstawWPowietrzu(new W3(0, wysM, 0), kurs * Jedn.Deg, kt); y.PoUstawieniu(s, true);
        return (s, y);
    }
    static void Krok(Samolot s, Systemy y, double sek)
    {
        for (int i = 0; i < sek * 120; i++)
        {
            s.Q.Katy(out _, out double poch, out double prze);
            s.Ster.Pochylenie = Math.Clamp(0.15 * (0 - poch / Jedn.Deg) - 2.0 * s.Om.X, -1, 1);
            s.Ster.Przechylenie = Math.Clamp(-1.5 * prze + 0.8 * s.Om.Z, -1, 1);
            y.WrogCzas = -1; y.Krok(Dt, s); s.Krok(Dt); y.Meldunki.Clear();
        }
    }
    static Prowadzenie.Sytuacja Syt(Samolot s, Systemy y) => new()
    {
        Etap = y.Misja.Etap, Atak = y.Misja.AtakTrwa, Echo = y.CelNaRadarze(s), WidacOkret = y.CelOdlM < Misja.ZasiegWzroku, ZasiegEchaM = y.ZasiegEchaCelu(s),
        CelOdlM = y.CelOdlM, CelKat = y.CelNamiarDeg, CelKurs = y.Misja.CelKursDeg, CelKt = y.Misja.CelKt, KursDeg = s.KursDeg, WysM = s.Poz.Y, Kt = s.IasKt,
        CelownikMaCel = y.CelownikMaCel, CelownikT = y.CelownikT, Bomby = y.Bomby, Torpedy = (y.Torpedy[0].Stan == 1 ? 1 : 0) | (y.Torpedy[1].Stan == 1 ? 2 : 0),
    };

    public static void Uruchom(Geometria geo)
    {
        // --- sektor względem dziobu ---
        var (s, y) = Lot(geo, 450, 130, 140);
        s.Poz = new W3(23000, 450, 41000); Krok(s, y, 0.1);
        double sn = y.Misja.SektorNamiarDeg * Jedn.Deg, sx = Math.Sin(sn) * y.Misja.SektorOdlKm * 1000, sz = -Math.Cos(sn) * y.Misja.SektorOdlKm * 1000;
        var (odl, kat) = Prowadzenie.Sektor(y.BazaOdlM, y.BazaNamiarDeg, s.KursDeg, y.Misja.SektorNamiarDeg, y.Misja.SektorOdlKm);
        double odl2 = Math.Sqrt((sx - s.Poz.X) * (sx - s.Poz.X) + (sz - s.Poz.Z) * (sz - s.Poz.Z)), kat2 = Systemy.NamiarWzgledny(s, new Radio.Stacja { X = sx, Z = sz });
        S($"sektor: {Prowadzenie.Kierunek(kat)}, {odl / 1000:F1} km (z pozycji: {kat2:F0}°, {odl2 / 1000:F1} km)", Math.Abs(odl - odl2) < 200 && Math.Abs(((kat - kat2) % 360 + 540) % 360 - 180) < 1);

        // --- radio: gracz robi tylko to, co mówi wiersz TY, i zdejmuje namiar ---
        foreach (int ziarno in new[] { 11, 12, 13, 14 })
        {   // samolot stoi w powietrzu, krok 1/20 s: liczy się tylko radio
            (s, y) = Lot(geo, 450, 40, 140); y.Misja = new Misja(ziarno); y.Misja.Etap = EtapMisji.Patrol;
            foreach (var id in new[] { "FE_RADIO", "FE_SZYNA_11" }) y.K.Ustaw(I(id), 1);
            int krokow = 0; bool gotowe = false, nadawal = false; string ost = "";
            for (double t = 0; t < 900 && !gotowe; t += 0.25)
            {
                for (int i = 0; i < 5; i++) { y.WrogCzas = -1; y.Krok(0.05, s); y.Meldunki.Clear(); }
                nadawal |= y.Misja.Nadawanie.NadT >= 0;
                var w = Wsk(y);
                if (ListaRozruchu.WLocie("radio", EtapMisji.Patrol, y.K, w) is not { } p) { gotowe = true; break; }
                if (p.Pelna != ost) { ost = p.Pelna; if (ziarno == 11 && (krokow < 40 || !p.Teraz)) Console.WriteLine($"    {t,5:F1} s  {ost}"); }
                if (p.Element < 0) continue;
                krokow++;
                float v = y.K.Wart(p.Element);
                string idE = Kabina.Def[p.Element].Id;
                // kręcenie wg kierunku z podpowiedzi, reszta: pełna lista stanów
                if (idE == "RAX_LOW_STROJ") y.K.Ustaw(p.Element, v + (p.Brak.Contains("wyżej") ? 1 : p.Brak.Contains("niżej") ? -1 : 0) * 0.004f);
                else if (idE == "DZ_STROJ") y.K.Ustaw(p.Element, v + (p.Brak.Contains("wyżej") ? 1 : -1) * 0.003f);
                else if (idE == "DZ_RAMA") y.K.Ustaw(p.Element, ((v + (p.Brak.Contains("prawo") ? 5 : -5)) % 360 + 360) % 360);
                else { var r = Ruch(y, w); if (r >= 0) y.K.Ustaw(p.Element, r); else y.K.Ustaw(p.Element, (v + 1) % Math.Max(2, Kabina.Def[p.Element].N)); }
            }
            var wn = y.ZdejmijNamiar(s);
            S($"radio, misja {ziarno} ({y.Misja.Nadawanie.Khz:F0} kHz): lista zrobiona, namiar na okręt, błąd {wn.Blad:F1}°", gotowe && nadawal && wn.Ok && wn.Stacja == Systemy.StacjaOkret && wn.Blad < 8);
        }

        // --- radar: skręcony sektor i ciemny ekran są wykrywane ---
        (s, y) = Lot(geo, 450, 0, 140); var wr = Wsk(y); wr.RadarGrzanie = 1;
        foreach (var id in new[] { "FE_SZYNA_10", "BEZP12_3", "RADAR_ZAS", "RADAR_ANT", "RADAR_NAD" }) y.K.Ustaw(I(id), 1);
        y.K.Ustaw(I("RADAR_ZAKRES"), 2);
        S("radar ustawiony: lista pusta", ListaRozruchu.WLocie("radar", EtapMisji.Patrol, y.K, wr) == null);
        y.K.Ustaw(I("RADAR_JASN"), 0); S("ciemny ekran wskazany", ListaRozruchu.WLocie("radar", EtapMisji.Patrol, y.K, wr)?.Element == I("RADAR_JASN"));
        y.K.Ustaw(I("RADAR_JASN"), 0.6f); y.K.Ustaw(I("RADAR_POKR_10"), 0.8f); S("zawężony sektor wskazany", ListaRozruchu.WLocie("radar", EtapMisji.Patrol, y.K, wr)?.Element == I("RADAR_POKR_10"));

        // --- torpeda: zrzut dokładnie wtedy, gdy wiersz TY mówi „ZRZUCAJ”, okręt płynie ---
        int traf = 0, prob = 0;
        foreach (double kursOkretu in new[] { 90.0, 270, 60, 130, 235 })
            foreach (double kt in new[] { 8.0, 4 })
            {
                (s, y) = Lot(geo, 130, 0, 150); y.Misja.Etap = EtapMisji.Zameldowano; y.Misja.Atak = StanAtaku.Trwa;
                y.Misja.CelKursDeg = kursOkretu; y.Misja.CelKt = kt;
                double n = 0;   // samolot leci na północ; okręt tak, żeby kurs z podpowiedzi był właśnie na północ przy ok. 1300 m
                for (int i = 0; i < 6; i++) n = -Systemy.WyprzedzenieTorpedy(kursOkretu, kt, n, 1300, 150 * Jedn.Kt, 130);
                y.Misja.CelX = Math.Sin(n * Jedn.Deg) * 1300; y.Misja.CelZ = -Math.Cos(n * Jedn.Deg) * 1300 - 150;
                y.K.Ustaw(I("KLUCZ_TORP"), 1); y.K.Ustaw(I("PRZELICZNIK"), 1);
                bool rzut = false; double odlZ = 0;
                for (int i = 0; i < 200 && !rzut; i++)
                {
                    Krok(s, y, 0.1);
                    var z = Prowadzenie.Zadanie("copilot", Syt(s, y), y.K)!.Value;
                    rzut = z.Tekst.Contains("ZRZUCAJ");
                    if (rzut || z.Tekst.Contains("osłonę")) y.K.Ustaw(z.Element, 1);
                    odlZ = y.CelOdlM;
                }
                Krok(s, y, 0.1); if (rzut) for (int i = 0; i < 150 && y.Torpedy[0].Stan is 2 or 3; i++) Krok(s, y, 1);
                prob++; if (y.TrafieniaTorped > 0) traf++;
                Console.WriteLine($"    okręt kurs {kursOkretu:000}, {kt:F0} kt: zrzut z {odlZ:F0} m, {(y.TrafieniaTorped > 0 ? "trafiona" : y.Torpedy[0].Wadliwa ? "poszła na dno" : "pudło")}");
            }
        S($"torpedy zrzucone wg podpowiedzi trafiają: {traf}/{prob}", traf >= prob * 0.8);

        // --- bombardier: wie, że torpedy nie są jego ---
        var sb = new Prowadzenie.Sytuacja { Etap = EtapMisji.Patrol, Bomby = 4, Torpedy = 3 };
        S("bombardier: torpedy zrzucają piloci", Prowadzenie.Zadanie("bombardier", sb, y.K)!.Value.Tekst.Contains("torpedy zrzucają piloci"));
    }

    static ListaRozruchu.Wsk Wsk(Systemy y) => new()
    {
        Napiecie = Math.Max(y.Napiecie, 24), Go9Grzanie = y.Go9Grzanie, RadarGrzanie = y.RadarGrzanie, DzialaL = true, DzialaP = true, PradPrzyrz = true,
        OkretKhz = y.Misja.Nadawanie.Khz, OkretKat = y.CelNamiarDeg, OkretNadaje = y.Misja.Nadawanie.NadT >= 0, Bomby = y.Bomby,
    };
    /// <summary>Wartość z listy bota (te same kroki); −1 = lista bota nic tu nie ma, gracz przełącza po kolei.</summary>
    static float Ruch(Systemy y, ListaRozruchu.Wsk w)
    {
        var r = ListaRozruchu.RuchWLocie("radio", EtapMisji.Patrol, y.K, w);
        return r.Element >= 0 ? r.Wartosc : -1;
    }
}
