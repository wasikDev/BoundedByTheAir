// Start misji z zimnego samolotu (SystemyZimny.cs, ListaRozruchu.cs): dotnet run -c Release -- zimny
using System;
using Mariner.Sim;

static class ZimnyTest
{
    const double Dt = 1.0 / 120;
    public static int Bledy;

    static void S(string co, double v, double min, double max, string j = "")
    {
        bool ok = v >= min && v <= max;
        if (!ok) Bledy++;
        Console.WriteLine($"  [{(ok ? "OK" : "!!")}] {co}: {v:F2} {j} (oczekiwane {min}…{max})");
    }

    static (Samolot s, Systemy y) Zimny(Geometria geo)
    {
        var s = new Samolot(geo, 50000);
        s.Wiatr.Turbulencja = 0; s.Wiatr.PredkoscKt = 0;
        var y = new Systemy { LosoweAwarie = false };
        s.UstawNaWodzie(new W3(0, 0, 0), 70 * Jedn.Deg);
        y.PoUstawieniu(s, false);
        y.ZimnyCiemny(s);
        return (s, y);
    }

    static void Krok(Samolot s, Systemy y, double sek)
    {
        for (int i = 0; i < sek * 120; i++) { y.Krok(Dt, s); s.Krok(Dt); }
    }

    static ListaRozruchu.Wsk Wsk(Systemy y) => new()
    {
        Napiecie = y.Napiecie, Go9Grzanie = y.Go9Grzanie, RadarGrzanie = y.RadarGrzanie, ApuCisnOleju = y.ApuCisnOleju,
        DzialaL = y.Dziala[0], DzialaP = y.Dziala[1], PradPrzyrz = y.PradDlaPrzyrzadow, Noc = Pogoda.Ciemno(y.Zegar),
    };

    static int NrKroku(string st, Systemy y)
    {
        var k = ListaRozruchu.NastepnyKrok(st, y.K, Wsk(y));
        if (k == null) return 0;
        int a = k.IndexOf(' ') + 1, b = k.IndexOf('/');
        return int.Parse(k[a..b]);
    }

    public static void Uruchom(Geometria geo)
    {
        int I(string id) => Kabina.I(id);
        void U(Systemy y, string id, float v) => y.K.Ustaw(I(id), v);

        // 1. zimny i ciemny: nic nie działa, choć minie minuta
        var (s, y) = Zimny(geo);
        y.MechanikAI = false;
        Krok(s, y, 60);
        S("szyna martwa (akumulatory OFF)", y.Napiecie, 0, 1, "V");
        S("silniki stoją", (y.Dziala[0] ? 1 : 0) + (y.Dziala[1] ? 1 : 0), 0, 0);
        S("obroty L", s.Silniki[0].ObrotySilnika, 0, 5);
        S("podciśnienie", y.Podcisnienie, 0, 0.1, "inHg");
        S("przyrządy elektryczne bez prądu", y.PradDlaPrzyrzadow ? 1 : 0, 0, 0);
        S("radar się nie grzeje", y.RadarGrzanie, 0, 0.01);
        S("GO-9 się nie grzeje", y.Go9Grzanie, 0, 0.01);
        S("akumulator nie traci ładunku", y.Akumulator, 0.999, 1);
        foreach (var st in new[] { "pilot", "engineer", "radio", "radar", "navigator" })
            S($"lista {st}: zaczyna od kroku 1 (u pilota 3: gałka, bezpieczniki i śmigła już w porządku)", NrKroku(st, y), 1, st == "pilot" ? 3 : 1);

        // 2. gracz-mechanik przeklikuje rozruch wg listy (agregat, szyny, paliwo), piloci zapłon; wszystkie listy się kończą
        U(y, "FE_AKU", 1); Krok(s, y, 1);
        Krok(s, y, 2); S("akumulator na szynie", y.Napiecie, 22, 26, "V");
        U(y, "FE_PAL_APU", 1); U(y, "FE_APU_ZAP", 1);
        for (int k = 0; k < 10 && !y.ApuPracuje; k++) { U(y, "FE_APU_LINKA", 1); Krok(s, y, 0.5); U(y, "FE_APU_LINKA", 0); Krok(s, y, 0.5); }
        Krok(s, y, 15);
        U(y, "FE_GEN_POM", 1); Krok(s, y, 2);
        S("agregat trzyma szynę", y.Napiecie, 25, 29, "V");
        foreach (int n in new[] { 1, 2, 3, 4, 5, 6, 8, 10, 11 }) U(y, $"FE_SZYNA_{n}", 1);
        U(y, "FE_RADIO", 1); U(y, "FE_INWERTER", 1);
        U(y, "FE_PAL_KADL", 1);
        foreach (var G in new[] { "L", "P" })
        {
            U(y, $"FE_ZBIORNIK_{G}", 2); U(y, $"FE_PAL_SIL_{G}", 2); U(y, $"FE_BOOST_{G}", 1);
            U(y, $"FE_SMIG_{G}", 1); U(y, $"FE_POLE_{G}", 1); U(y, $"FE_GEN_{G}", 1); U(y, $"FE_TOL_{G}", 1);
        }
        U(y, "FE_TGAZ", 1);
        Krok(s, y, 2);
        S("przyrządy z przetwornicy", y.PradDlaPrzyrzadow ? 1 : 0, 1, 1);
        S("ciśnienie paliwa z pompy przetłaczającej (HULL TANK)", y.CisnPaliwa[0], 14, 19, "psi");
        S("mechanik czeka na pilotów (krok 9; krok 3 = światło nocne, w dzień pominięty)", NrKroku("engineer", y), 9, 9);
        // pilot
        U(y, "PRZEP_L", 0.08f); U(y, "PRZEP_P", 0.08f); U(y, "ZAP_L", 3); U(y, "ZAP_P", 3);
        S("pilot czeka na mechanika (krok 5)", NrKroku("pilot", y), 5, 5);
        // rozruch obu silników przez gracza-mechanika
        foreach (var (G, i) in new[] { ("L", 0), ("P", 1) })
        {
            U(y, $"FE_POMPKA_{G}", 1); Krok(s, y, 2); U(y, $"FE_POMPKA_{G}", 0);
            U(y, $"FE_ROZR_{G}", 1);
            for (int k = 0; k < 120 * 15 && !y.Dziala[i]; k++) Krok(s, y, Dt);
            Krok(s, y, 2);   // rozrusznik trzymany jeszcze chwilę, aż silnik wejdzie na obroty
            Console.WriteLine($"    ({G}: obr {s.Silniki[i].ObrotySilnika:F0}, pompka {y.Pompka[i]:F2}, ciśn. {y.CisnPaliwa[i]:F1}, U {y.Napiecie:F1}, mies {y.K.Poz(I($"FE_MIES_{G}"))})");
            U(y, $"FE_ROZR_{G}", 0);
            U(y, $"FE_MIES_{G}", 0); U(y, $"FE_PAL_SIL_{G}", 1); Krok(s, y, 5);
            S($"silnik {G} pracuje po rozruchu z zimnego", y.Dziala[i] ? 1 : 0, 1, 1);
        }
        U(y, "FE_GEN_POM", 0); U(y, "FE_APU_ZAP", 0);
        Krok(s, y, 20);
        S("szyna po wyłączeniu agregatu (jałowe, prądnice < 1300 obr)", y.Napiecie, 22, 29, "V");
        S("podciśnienie z pomp silnikowych", y.Podcisnienie, 3.5, 5, "inHg");
        S("lista mechanika skończona", NrKroku("engineer", y), 0, 0);
        S("lista pilota skończona", NrKroku("pilot", y), 0, 0);
        // radio i radar
        U(y, "RAX_MEDIUM_WL", 2); U(y, "RAX_LOW_WL", 0); U(y, "GO9_ZAS", 1); U(y, "RADAR_ZAS", 1); U(y, "RADAR_ANT", 1); U(y, "NAV_KOMPAS_ZAS", 1);
        Krok(s, y, 1);
        var p = ListaRozruchu.Rozruch("radio", y.K, Wsk(y));
        S("tryb nauki: radio wskazuje brakujący zakres RAX M", p is { } pp && pp.Brak.Contains("zakres 3") && pp.Element == I("RAX_MEDIUM_ZAKRES") ? 1 : 0, 1, 1);
        // strojenie jak gracz: zakres 3, skala z podpowiedzi ±2 kHz, ANT. TRIM wg wskaźnika
        U(y, "RAX_MEDIUM_ZAKRES", 2); U(y, "RAX_MEDIUM_STROJ", (float)Radio.Skala(1, 2, 4235 + 2));
        U(y, "RAX_MEDIUM_TRYM", (float)Systemy.TrymOpt(1, 2, y.K.Wart(I("RAX_MEDIUM_STROJ"))));
        U(y, "RAX_LOW_ZAKRES", 1); U(y, "RAX_LOW_STROJ", (float)Radio.Skala(0, 1, 355));
        U(y, "GO9_KANAL", 1);
        U(y, "RAX_LOW_TEL", 1);   // słuchawki tylko z RAX M
        Krok(s, y, 64);
        S("RAX M dostrojony wg listy: w słuchawkach baza", y.RadioStacja, 1, 1);
        S("RAX M dostrojony wg listy: sygnał bazy", y.RadioSygnal, 0.3, 1);
        U(y, "RAX_LOW_TEL", 2);
        U(y, "RADAR_NAD", 1); Krok(s, y, 1);
        S("lista radia skończona", NrKroku("radio", y), 0, 0);
        S("lista radaru skończona", NrKroku("radar", y), 0, 0);
        S("lista nawigatora skończona", NrKroku("navigator", y), 0, 0);

        // tryb nauki w locie: radar na patrolu prowadzi przez SEARCH i strojenie, elementy list istnieją
        int brakujace = 0;
        foreach (var id in ListaRozruchu.Elementy()) if (!Kabina.Jest(id)) { brakujace++; Console.WriteLine("  brak elementu " + id); }
        S("listy: wszystkie elementy istnieją w kabinie", brakujace, 0, 0);
        U(y, "RADAR_TRYB", 1); U(y, "RADAR_STROJ", 0.6f);
        var r = ListaRozruchu.WLocie("radar", EtapMisji.Patrol, y.K, Wsk(y));
        S("patrol: radar wskazuje tryb SEARCH", r is { } rr && rr.Element == I("RADAR_TRYB") ? 1 : 0, 1, 1);
        U(y, "RADAR_TRYB", 0);
        r = ListaRozruchu.WLocie("radar", EtapMisji.Patrol, y.K, Wsk(y));
        S("patrol: radar wskazuje strojenie", r is { } r2 && r2.Element == I("RADAR_STROJ") ? 1 : 0, 1, 1);
        U(y, "RADAR_STROJ", 0.31f);
        S("patrol: radar gotowy", ListaRozruchu.WLocie("radar", EtapMisji.Patrol, y.K, Wsk(y)) == null ? 1 : 0, 1, 1);
        r = ListaRozruchu.WLocie("radio", EtapMisji.Kontakt, y.K, Wsk(y));
        S("kontakt: radio wskazuje wysokie napięcie GO-9", r is { } r3 && r3.Element == I("GO9_WN") ? 1 : 0, 1, 1);
        S("wskaźnik strojenia: najbliżej baza, 2 kHz za wysoko", Radio.NajblizszaStacja(4237).Df, 1.99, 2.01, "kHz");

        // 3. solo: mechanik komputerowy na U sam przygotowuje swoją tablicę; pilot daje tylko zapłon
        (s, y) = Zimny(geo);
        U(y, "ZAP_L", 3); U(y, "ZAP_P", 3);
        y.UruchomSilnik(0, s); y.UruchomSilnik(1, s);
        Krok(s, y, 15);
        S("mechanik komputerowy: oba silniki z zimnego", (y.Dziala[0] ? 1 : 0) + (y.Dziala[1] ? 1 : 0), 2, 2);
        Krok(s, y, 10);
        S("mechanik komputerowy: szyna", y.Napiecie, 22, 29, "V");
        S("mechanik komputerowy: szyna 8 (oświetlenie przedziałów)", y.K.Wl(I("FE_SZYNA_8")) ? 1 : 0, 1, 1);
        S("mechanik komputerowy w dzień: pokrętło 37 zostaje FULL", y.K.Poz(I("FE_POKRETLO_37")), 0, 0);

        // 3b. noc (21:00): mechanik komputerowy daje przyciemnione przedziały, podświetlenie tablicy i lampkę; listy chcą lampek
        (s, y) = Zimny(geo);
        y.Zegar = 21 * 3600;
        S("21:00 = ciemno w kadłubie", Pogoda.Ciemno(y.Zegar) ? 1 : 0, 1, 1);
        S("12:00 = jasno", Pogoda.Ciemno(12 * 3600) ? 1 : 0, 0, 0);
        S("noc: lista radia zaczyna od kroku 1", NrKroku("radio", y), 1, 1);
        U(y, "ZAP_L", 3); U(y, "ZAP_P", 3);
        y.UruchomSilnik(0, s);
        Krok(s, y, 2);
        S("noc, mechanik komputerowy: pokrętło 37 DIM", y.K.Poz(I("FE_POKRETLO_37")), 1, 1);
        S("noc, mechanik komputerowy: lampka mechanika", y.K.Poz(I("FE_LAMPA")), 1, 2);
        S("noc, mechanik komputerowy: podświetlenie tablicy", y.K.Wart(I("FE_PODSW_1")), 0.3, 1);
        foreach (var g in new[] { "A", "B", "C" }) S($"noc, mechanik komputerowy: świetlówka {g}", y.K.Wart(I($"FE_LAMPY_{g}")), 0.3, 1);
        var rn = ListaRozruchu.Rozruch("radio", y.K, Wsk(y));
        U(y, "FE_RADIO", 1); U(y, "FE_SZYNA_11", 1); Krok(s, y, 1);
        rn = ListaRozruchu.Rozruch("radio", y.K, Wsk(y));
        S("noc: radio najpierw lampka stołu", rn is { } q && q.Element == I("RADIO_LAMPA") ? 1 : 0, 1, 1);

        // 4. szybki start (F2/F3, --start=gotowy): wszystko z powrotem włączone, silniki pracują
        (s, y) = Zimny(geo);
        s.UstawNaWodzie(new W3(0, 0, 0), 70 * Jedn.Deg); y.Gotowy(s, false);
        Krok(s, y, 70);
        S("gotowy: oba silniki", (y.Dziala[0] ? 1 : 0) + (y.Dziala[1] ? 1 : 0), 2, 2);
        S("gotowy: szyna", y.Napiecie, 22, 29, "V");
        S("gotowy: przyrządy", y.PradDlaPrzyrzadow ? 1 : 0, 1, 1);
    }
}
