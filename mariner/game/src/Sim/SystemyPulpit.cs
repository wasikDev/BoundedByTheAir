// Ostatnie „martwe” elementy pulpitu pilotów (2026-12-19): nadajnik ATA, interkom, IFF, wycieraczki i szron na szybach,
// grzanie rurki Pitota, gniazda użytkowe (kombinezony grzewcze pilotów),
// celownik bombowy bombardiera i wskaźnik P.D.I. pilotów. Liczy host; klienci dostają stan w telemetrii (Tel.Qnh…).
//
// Założenia gry (C), opis w docs/KOKPIT_GRA.md:
// - ATA (pulpit 2): nadajnik-odbiornik głosowy pilotów, zasięg „na wzrok” (radiohoryzont, antena wieży 100 ft).
//   Głos przez Discord, więc w grze mówi tylko druga strona: kanał 1 = wieża bazy (zgoda na start, wodowanie, ciśnienie
//   QNH do wysokościomierzy), 2 = częstotliwość patrolu (ostrzeżenia), 3 = tender (boja), 4 = kanał awaryjny.
//   Słyszą tylko piloci w fotelach, przy RADIO POWER i obwodzie L8 mechanika, TRANS. POWER ON, emisji VOICE i suwaku interkomu w położeniu 1–3.
// - Interkom (pulpit 15, RL-24 radia): RADIOMAN RECALL wzywa radiooperatora (brzęczyk u niego, lampka na pulpicie), RL-24 i guzik bombardiera
//   = brzęczyk u całej załogi; RL-24 trzymane = napis „mówi przez interkom” u innych. Zasilanie: obwód L8. Głośność brzęczyka:
//   pilot ICS_1 × STACJA_L, drugi pilot ICS_2 × STACJA_P; bez wtyczki słuchawek (WTYK_TEL_*) cisza. Przycisk na wolancie
//   (WOLANT_PRZYCISK_*) = nadawanie, jeśli wtyczka mikrofonu (WTYK_MIC_*) jest w gnieździe, a suwak 1–4 (ICS_SUWAK, tabele na pulpicie)
//   nie przełączył tego pilota na radiostację ATA. RECEIVER B (ODB_B) = odbiornik radiooperatora w słuchawkach pilotów, położenia 1–3.
// - IFF: przełącznik 1 zasilanie, 2 nadawanie (odpowiedzi), tryb 1–4 = kod dnia z rozkazu, 3 DESTRUCT niszczy urządzenie.
//   Wracając do bazy (od 25 Mm) baza sprawdza IFF: bez poprawnej odpowiedzi — alarm, tender gotowy do ognia.
// - Szyby: woda z rozbryzgu przy rozbiegu i z chmur (wycieraczki zbierają), szron w chmurze poniżej 0 °C (zdejmuje go tylko
//   nawiew nagrzewnicy mechanika). Każda rurka Pitota w chmurze poniżej 0 °C zamarza bez swojego grzania (BEZP_PITOT_L/P) — prędkościomierz kłamie.
// - Celownik bombowy i P.D.I. zasila bombardier (MASTER ON na tablicy bomb, obwód U10): w PBM-3D miejsca po ich przełącznikach na pulpicie są zaślepione; bombardier (B przy swoim
//   stanowisku) celuje na wodę i zaznacza cel (LPM; blisko okrętu — śledzi okręt). Celownik liczy punkt upadku bomby tym
//   samym modelem, co lot bomb, pokazuje pilotom poprawkę kursu na P.D.I., sam otwiera drzwi komór na ok. 8 s przed
//   zrzutem i daje impuls zrzutu, gdy punkt upadku dojdzie do celu. Tablica bomb musi być gotowa do zrzutu automatycznego
//   (SystemyBombardier.cs); bomby uzbrojone z kluczem w gnieździe (pulpit 32) i zapalnikami NOSE & TAIL.
using System;

namespace Mariner.Sim;

public partial class Systemy
{
    public double Qnh => Misja.Qnh;
    public double Pitot, PitotP;         // 0..1 zatkanie lodem rurki lewej (prędkościomierz pilota) i prawej (drugiego pilota; podział zgadnięty)
    public double Zalewanie;             // 0..1: ile wody z zewnątrz (deszcz, chmura, bryzgi) leci teraz na szyby i przez dziury w nich
    public double Mokro, Szron;          // 0..1 woda i szron na przedniej szybie
    readonly UderzeniaDna dno = new();
    public bool[] Wycieraczka = new bool[2];
    public int IcsNr, IcsOd;             // licznik wywołań interkomem i kto wołał (0 piloci, 1 radio, 2 bombardier)
    public int IcsMowi;                  // bity: 1 piloci (przycisk na wolancie), 2 radio (RL-24)
    public int IffStan;                  // 0 wył., 1 czuwa, 2 odpowiada (dobry kod), 3 zły kod, 4 zniszczony
    bool iffZniszczony, iffSprawdzony, iffAlarm;
    double iffCzeka;                     // s w zasięgu radaru bazy w drodze powrotnej
    public bool CelownikZasilony, PdiZasilony, CelownikMaCel;
    public double Pdi;                   // −1 (w lewo) … +1 (w prawo)
    public double CelownikT = -1;        // s do zrzutu
    public W3 CelownikCel, CelownikUpadek;
    public W3 CelownikBlad;              // o ile bot-bombardier celuje obok okrętu (świat, m); u gracza zero
    public double CelownikBok;           // m: cel na prawo (+) albo na lewo od toru bomb
    bool celownikOkret, celownikDrzwi;
    double celownikPoprzAlong = double.MaxValue, celownikLiczT;
    bool poprzIcsPrz, poprzRl24, poprzIff3, poprzIcsBom, pulpitInit;
    double ataCzas;                      // s do następnego komunikatu ATA
    int ataEtap = -1, ataTender;
    readonly Random losPulpit = new(19);

    /// <summary>Interkom: prąd i obwód L8 mechanika (na pulpicie PBM-3D nie ma dla niego wyłącznika).</summary>
    public bool InterkomZasilony => Napiecie > 18 && Kabina.ObwodWl(K, Kabina.ObwInterkom);
    /// <summary>Radio pilotów (ATA) i IFF: RADIO POWER i obwód L8 u mechanika.</summary>
    public bool RadioPilotow => InterkomZasilony && K.Wl(i_("FE_RADIO"));

    // ---------- polecenie z celownika (Gra → host) ----------
    /// <summary>Kod argumentu: przesunięcie celu względem samolotu (X, Z w m, ±16 km); −1 = skasuj cel.</summary>
    public static int KodujCel(double dx, double dz)
    {
        int x = (int)Math.Clamp(Math.Round(dx), -16383, 16383) + 16384, z = (int)Math.Clamp(Math.Round(dz), -16383, 16383) + 16384;
        return (x << 15) | z;
    }

    public string UstawCelownik(int arg, Samolot s)
    {
        CelownikBlad = W3.Zero;
        if (arg < 0) { CelownikMaCel = false; CelownikT = -1; return "Bombardier: cel skasowany."; }
        if (!CelownikZasilony) return "Bombardier: celownik bez zasilania — MASTER ON na tablicy bomb, prąd i obwód U10 u mechanika.";
        double dx = (arg >> 15) - 16384, dz = (arg & 0x7FFF) - 16384;
        var c = new W3(s.Poz.X + dx, 0, s.Poz.Z + dz);
        celownikOkret = OdlOkretu(c, Misja.CelX, Misja.CelZ, Misja.CelKursDeg, ObronaOkretu.Dlugosc, ObronaOkretu.Szerokosc) < 120 && CelTonie < 1;
        CelownikCel = celownikOkret ? new W3(Misja.CelX, 0, Misja.CelZ) : c;
        CelownikMaCel = true; celownikPoprzAlong = double.MaxValue; celownikDrzwi = false;
        celownikLiczT = 0;   // punkt upadku od razu na nowo: stary, z poprzedniego podejścia, dawał fałszywe „minięcie celu”
        double odl = Math.Sqrt(dx * dx + dz * dz);
        return $"Bombardier: cel zaznaczony{(celownikOkret ? " — OKRĘT, celownik go śledzi" : "")}, {odl / 0.9144:F0} jardów. Piloci: kurs wg P.D.I."
            + (BrakDoZrzutu(true) is { Length: > 0 } brak ? $" Do zrzutu brak: {brak}." : "") + (K.Wl(i_("BOM_STABILIZATOR")) ? "" : " Stabilizator OFF — celownik myli się w przechyle.");
    }

    void PulpitKrok(double dt, Samolot s, double tPowC, bool wLocie)
    {
        bool prad = Napiecie > 18;
        if (!pulpitInit) { poprzIcsPrz = K.Wl(i_("ICS_PRZYCISK")); poprzRl24 = K.Wl(i_("RL24_PTT")); poprzIff3 = K.Wl(i_("IFF_3")); pulpitInit = true; }

        // ---------- interkom ----------
        bool ics = InterkomZasilony;
        bool icsPrz = K.Wl(i_("ICS_PRZYCISK")), rl24 = K.Wl(i_("RL24_PTT"));
        if (ics && icsPrz && !poprzIcsPrz) { IcsNr++; IcsOd = 0; }
        if (ics && rl24 && !poprzRl24) { IcsNr++; IcsOd = 1; }
        bool icsBom = K.Wl(i_("BOM_IC_PRZYCISK"));
        if (ics && icsBom && !poprzIcsBom) { IcsNr++; IcsOd = 2; }   // przycisk interkomu bombardiera (zasilanie jak reszta: obwód L8)
        poprzIcsPrz = icsPrz; poprzRl24 = rl24; poprzIcsBom = icsBom;
        IcsMowi = ics ? (Kabina.MowiInterkomem(K, "L") || Kabina.MowiInterkomem(K, "P") ? 1 : 0) | (rl24 ? 2 : 0) : 0;

        // ---------- szyby: woda, szron, wycieraczki ----------
        bool chmura = ChmuraCzas > 0;
        // bryzg dziobowy zalewa szybę na garbie oporu (najmocniej 20–42 kt); na redanie dochodzą już tylko bryzgi po uderzeniach o falę
        dno.Krok(dt, s.SilaWlasciwa.Y, s.NaWodzie, s.PoWodzieKt);
        double poWodzie = s.PoWodzieKt;   // nie IAS: na kotwicy w wietrze 28 kt szyba sama zalewała się wodą
        if (s.NaWodzie && poWodzie > 12)
            Mokro = Math.Min(1, Mokro + dt * 0.45 * Jedn.Smooth(12, 24, poWodzie) * (1 - 0.95 * Jedn.Smooth(40, 58, poWodzie)) * (0.7 + 0.3 * Ocean.Stan));
        if (dno.Nowe > 0) Mokro = Math.Min(1, Mokro + 0.35 * dno.Nowe);
        // chmura: kropelki osiadają na szybie tym szybciej, im gęstsza chmura i większa prędkość (przy 140 kt gęsta moczy w ok. 4 s,
        // wartości zgadnięte); sama mgła daje krople i cienkie strugi (do 0,7), dopiero chmura deszczowa zalewa szybę jak ulewa
        double wChm = Pogoda.Aktywna ? Pogoda.WChmurze(s.Poz, s.Czas) : chmura ? 1 : 0;
        if (wChm > 0.02 && tPowC > 0 && wLocie)
        {
            double cel = wChm * (0.7 + (Pogoda.Aktywna ? 0.3 * Pogoda.Deszcz(s.Poz.X, s.Poz.Z, s.Czas) : 0));
            if (Mokro < cel) Mokro = Math.Min(cel, Mokro + dt * 0.2 * wChm * s.IasKt / 140);
        }
        // deszcz z pogody (Pogoda.cs): pod chmurą deszczową; ulewa zalewa szybę szybciej, niż zbiera jedna wycieraczka (0,25/s)
        double deszcz = Pogoda.Aktywna && s.Poz.Y < Pogoda.Podstawa + 50 ? Pogoda.Deszcz(s.Poz.X, s.Poz.Z, s.Czas) : 0;
        if (deszcz > 0.02) Mokro = Math.Min(1, Mokro + dt * 0.35 * deszcz);
        Zalewanie = Math.Clamp(Math.Max(deszcz, chmura && tPowC > 0 ? 0.35 : 0) + (s.NaWodzie && poWodzie > 12 ? 0.8 * Jedn.Smooth(12, 24, poWodzie) * (1 - 0.95 * Jedn.Smooth(40, 58, poWodzie)) : 0), 0, 1);
        for (int i = 0; i < 2; i++) Wycieraczka[i] = prad && K.Wl(i_(i == 0 ? "WYCIER_L" : "WYCIER_P"));
        int ileWyc = (Wycieraczka[0] ? 1 : 0) + (Wycieraczka[1] ? 1 : 0);
        Mokro = Math.Max(0, Mokro - dt * (ileWyc * 0.25 + (wLocie && !chmura && deszcz < 0.02 ? 0.0018 * Math.Max(0, s.IasKt - 45) : 0) + 0.005));
        if (chmura && tPowC < 1 && wLocie) Szron = Math.Min(1, Szron + dt / 70);
        if (NagrzewnicaPracuje && Wentylacja) Szron = Math.Max(0, Szron - dt / 60 * (0.2 + 0.8 * K.W[i_("NAWIEW_P")]));   // otwarty wywietrznik kieruje ciepłe powietrze na szyby (C)
        else if (tPowC > 2) Szron = Math.Max(0, Szron - dt / 150);
        if (Szron > 0.5) Melduj("szron_szyba", "Pilot: szyby zaszronione, nic nie widać — mechanik: nagrzewnica i wentylacja, a wywietrznik na prawej burcie otwarty.", 120);

        // ---------- rurka Pitota ----------
        bool lodPitot = chmura && tPowC < 1 && wLocie;
        double Zatkanie(double z, bool grz) => lodPitot && !grz ? Math.Min(1, z + dt / 90) : grz ? Math.Max(0, z - dt / 20) : tPowC > 2 ? Math.Max(0, z - dt / 120) : z;
        Pitot = Zatkanie(Pitot, prad && K.Wl(i_("BEZP_PITOT_L")));
        PitotP = Zatkanie(PitotP, prad && K.Wl(i_("BEZP_PITOT_P")));
        if (Math.Max(Pitot, PitotP) > 0.5) Melduj("pitot", $"{(Pitot > 0.5 ? "Pilot" : "Drugi pilot")}: prędkościomierz pokazuje bzdury — rurka Pitota zamarzła? (grzanie: wyłączniki PITOT HEATER, pulpit 25)", 180);

        // ---------- gniazda użytkowe: kombinezony grzewcze pilotów ----------
        if (TempKabiny < 5 && CzasLotu > 0 && !(prad && (K.Wl(i_("GNIAZDO_L")) || K.Wl(i_("GNIAZDO_P")))))
            Melduj("zimno_piloci", $"Piloci: {TempKabiny:F0}°C, ręce grabieją — kombinezony grzewcze do gniazd (pulpit 10).", 300);

        // ---------- IFF ----------
        bool iff3 = K.Wl(i_("IFF_3"));
        if (iff3 && !poprzIff3 && !iffZniszczony && prad) { iffZniszczony = true; Meldunki.Add("IFF: zapalnik DESTRUCT — huk pod pulpitem, urządzenie zniszczone (tak jak przed wodowaniem awaryjnym)."); }
        poprzIff3 = iff3;
        bool iffZas = RadioPilotow && K.Wl(i_("IFF_1"));
        IffStan = iffZniszczony ? 4 : !iffZas ? 0 : !K.Wl(i_("IFF_2")) ? 1 : K.Poz(i_("IFF_TRYB")) + 1 == Misja.KodIff ? 2 : 3;
        double odlBazy = Math.Sqrt(s.Poz.X * s.Poz.X + s.Poz.Z * s.Poz.Z);
        bool wraca = Misja.Etap >= EtapMisji.Zameldowano && !Misja.AtakTrwa && wLocie;   // nie przy kontakcie: bliski sektor leży w zasięgu radaru bazy, a samolot dopiero leci na okręt
        // minuta na włączenie IFF: przy bliskim sektorze samolot po ataku od razu jest w zasięgu radaru bazy
        iffCzeka = wraca && odlBazy < 25 * 1852 ? iffCzeka + dt : 0;
        if (iffCzeka > 0 && (IffStan == 2 || iffCzeka > 60) && !iffSprawdzony)
        {
            iffSprawdzony = true;
            if (IffStan == 2) Meldunki.Add("Baza: radar bazy widzi waszą odpowiedź IFF — rozpoznani jako swoi.");
            else { iffAlarm = true; Meldunki.Add("Baza: NIEZIDENTYFIKOWANY samolot od strony patrolu! Tender w gotowości przeciwlotniczej. (IFF: zasilanie, nadawanie, tryb = kod dnia z rozkazu)"); }
        }
        if (iffAlarm && IffStan == 2) { iffAlarm = false; Meldunki.Add("Baza: jest odpowiedź IFF — odwołuję alarm, witajcie w domu."); }
        if (odlBazy > 40 * 1852) iffSprawdzony = false;

        // ---------- ATA ----------
        AtaKrok(dt, s, wLocie, odlBazy);

        // ---------- celownik bombowy i P.D.I. ----------
        CelownikZasilony = PdiZasilony = prad && TablicaBomb && Kabina.ObwodWl(K, Kabina.ObwCelownik);
        CelownikKrok(dt, s);
    }

    // ---------------- ATA: głos z drugiej strony (do słuchawek pilotów) ----------------
    /// <summary>Tekst zaczyna się od „ATA” — Gra pokazuje go tylko pilotom w fotelach.</summary>
    void Ata(string tekst) => Meldunki.Add("ATA " + tekst);

    void AtaKrok(double dt, Samolot s, bool wLocie, double odlBazy)
    {
        bool slychac = RadioPilotow && K.Wl(i_("ATA_ZAS")) && K.Poz(i_("ATA_EMISJA")) == 2 && Kabina.NaAta(K);
        int kanal = K.Poz(i_("ATA_KANAL")) + 1;
        // radiohoryzont: 1,23·(√h_samolotu + √h_anteny) Mm, wieża 100 ft, tender 60 ft
        double h = Math.Max(10, s.Poz.Y / Jedn.Ft);
        double zasiegWiezy = 1852 * 1.23 * (Math.Sqrt(h) + 10), zasiegTendra = 1852 * 1.23 * (Math.Sqrt(h) + 7.7);
        ataCzas -= dt;
        int etap = (int)Misja.Etap;
        if (!slychac) { ataEtap = Math.Min(ataEtap, etap - 1); return; }
        string wiatr = $"{(Math.Round(s.Wiatr.ZKierunku / 10) * 10 + 360) % 360:000} {s.Wiatr.PredkoscKt:F0} kt";
        string qnh = $"{Qnh:F2}";
        switch (kanal)
        {
            case 1 when odlBazy < zasiegWiezy:
                if (etap == ataEtap && ataCzas > 0) break;
                if (Misja.Etap == EtapMisji.Odprawa && s.NaWodzie && (Dziala[0] || Dziala[1]))
                    Ata($"1 · wieża: Mariner, wiatr {wiatr}, ciśnienie {qnh}, zgoda na start, kurs na sektor wg rozkazu.");
                else if (Misja.Etap == EtapMisji.Patrol && wLocie && ataEtap < etap)
                    Ata($"1 · wieża: Mariner w powietrzu, ciśnienie {qnh}. Powodzenia, przejdźcie na częstotliwość patrolu (kanał 2).");
                else if (Misja.Etap >= EtapMisji.Zameldowano && Misja.Etap < EtapMisji.Koniec)
                    Ata(iffAlarm ? "1 · wieża: niezidentyfikowany samolot, podaj się! Włącz IFF, kod dnia z rozkazu."
                                 : $"1 · wieża: Mariner, wiatr {wiatr}, morze {RadioDepesze.StanMorza(0.9 * Ocean.Stan)}, ciśnienie {qnh}, zgoda na wodowanie w strefie bazy.");
                else break;
                ataEtap = etap; ataCzas = 240;
                break;
            case 2:
                if (ataCzas > 0) break;
                ataCzas = 300 + losPulpit.NextDouble() * 300;
                string[] patrol =
                {
                    "2 · patrol: tu Mariner z sektora sąsiedniego, nic na wodzie, pogoda się psuje na zachodzie.",
                    "2 · patrol: uwaga, obserwatorzy meldują myśliwce nieprzyjaciela nad atolem, lecieć nisko i czujnie.",
                    $"2 · patrol: baza podaje ciśnienie {qnh}, wiatr przy powierzchni {wiatr}.",
                    "2 · patrol: Mariner z sektora północnego wraca, kontakt radarowy okazał się rafą.",
                };
                Ata(patrol[losPulpit.Next(patrol.Length)]);
                break;
            case 3 when odlBazy < Math.Min(zasiegTendra, 30000):
                if (ataTender == etap || !(Misja.Etap is EtapMisji.Odprawa or EtapMisji.Powrot or EtapMisji.Koniec)) break;
                ataTender = etap;
                Ata(Misja.Etap == EtapMisji.Odprawa ? "3 · tender: łódź z boją przy waszej lewej burcie, cumowanie po powrocie przy boi 7."
                                                    : $"3 · tender: widzimy was, boja 7 wolna, łódź motorowa czeka. Wiatr {wiatr}.");
                break;
            case 4:
                if (ataCzas > 0) break;
                ataCzas = 600;
                if (Misja.Etap >= EtapMisji.Kontakt && CelUszkodzenie < 1) Ata("4 · awaryjny: cisza, tylko trzaski. (Kanał na wypadek wodowania awaryjnego i SOS głosem.)");
                break;
        }
    }

    // ---------------- celownik bombowy ----------------
    void CelownikKrok(double dt, Samolot s)
    {
        Pdi = 0; CelownikT = -1;
        if (!CelownikMaCel) return;
        if (Bomby <= 0) { CelownikMaCel = false; Meldunki.Add("Bombardier: komory puste — celownik wyłączam."); return; }
        if (!CelownikZasilony) return;   // cel zostaje zapamiętany, ale bez zasilania celownik nic nie liczy
        if (celownikOkret && CelTonie < 1) CelownikCel = new W3(Misja.CelX, 0, Misja.CelZ) + CelownikBlad;
        celownikLiczT -= dt;
        if (celownikLiczT <= 0) { celownikLiczT = 0.2; CelownikUpadek = PunktUpadku(s); }
        double vx = s.V.X, vz = s.V.Z, vg = Math.Max(1, Math.Sqrt(vx * vx + vz * vz));
        double ux = vx / vg, uz = vz / vg;
        // punkt upadku przesuwa się z samolotem między przeliczeniami
        double ix = CelownikUpadek.X + vx * (0.2 - celownikLiczT), iz = CelownikUpadek.Z + vz * (0.2 - celownikLiczT);
        double dx = CelownikCel.X - ix, dz = CelownikCel.Z - iz;
        double along = dx * ux + dz * uz, cross = dx * -uz + dz * ux;   // cross > 0: cel na prawo od toru
        if (!(TablicaBomb && K.Wl(i_("BOM_STABILIZATOR"))))
        {   // bez stabilizatora pion celownika pochyla się z samolotem
            s.Q.Katy(out _, out double poch, out double prze);
            double h = Math.Max(0, s.Poz.Y);
            along += h * Math.Tan(Math.Clamp(poch, -0.6, 0.6)); cross += h * Math.Tan(Math.Clamp(prze, -0.6, 0.6));
        }
        double dalej = PolSerii(s);
        along -= dalej; CelownikBok = cross;
        Pdi = Math.Clamp(Math.Atan2(cross, Math.Max(along, 60)) / 0.3, -1, 1);
        CelownikT = along / vg;
        if (s.NaWodzie) { celownikPoprzAlong = along; return; }
        // drzwi komór: celownik otwiera je sam ok. 8 s przed zrzutem (silnik ok. 3 s)
        string brakA = BrakDoZrzutu(true);
        if (CelownikT > 0 && CelownikT < 20 && brakA != "") Melduj("cel_brak", $"Bombardier: {CelownikT:F0} s do zrzutu, a brak: {brakA}!", 6);
        if (CelownikT > 0 && CelownikT < 8 && !celownikDrzwi && along < 4000 && brakA == "") { celownikDrzwi = true; drzwiDoZamkniecia = Math.Max(drzwiDoZamkniecia, CelownikT + 4); }
        if (celownikDrzwi && CelownikT > 0) drzwiDoZamkniecia = Math.Max(drzwiDoZamkniecia, CelownikT + 4);
        if (along <= 0 && celownikPoprzAlong > 0 && celownikPoprzAlong < 2000)
        {
            if (Math.Abs(cross) > 400) Meldunki.Add($"Bombardier: minęliśmy cel {Math.Abs(cross):F0} m {(cross > 0 ? "na prawo" : "na lewo")} — za daleko, nie zrzucam. Nowe podejście.");
            else if (brakA != "") Meldunki.Add($"Bombardier: bomby nie poszły — brak: {brakA}. Nowe podejście.");
            else if (DrzwiBomb < 0.85) Meldunki.Add("Bombardier: drzwi komór niedomknięte do zrzutu — zrzut wstrzymany!");
            else if (ImpulsZrzutu(s) is int ile and > 0)
                Meldunki.Add($"Bombardier: BOMBY POSZŁY! ({ile} × 500 lb, {OpisUzbrojenia(seriaUzbr)}) Pozostało {Bomby - ile}.");
            CelownikMaCel = false; CelownikT = -1; Pdi = 0;
        }
        celownikPoprzAlong = along;
    }

    /// <summary>Punkt upadku bomby zrzuconej teraz — ten sam model co lot bomb (SystemyUzbrojenie.cs).</summary>
    W3 PunktUpadku(Samolot s)
    {
        var p = s.Poz; var v = s.V + new W3(0, -1, 0);
        const double h = 0.05;
        for (int k = 0; k < 2400 && p.Y > 0; k++)
        {
            double vv = v.Dl;
            var opor = vv > 1 ? v * (-(9.81 / (85.0 * 85.0)) * vv) : W3.Zero;
            v += (new W3(0, -9.81, 0) + opor) * h;
            p += v * h;
        }
        return p;
    }

    void PulpitOdNowa()
    {
        Pitot = PitotP = Mokro = Szron = 0; iffZniszczony = iffSprawdzony = iffAlarm = false;
        CelownikMaCel = false; CelownikBlad = W3.Zero; CelownikT = -1; Pdi = 0; ataEtap = -1; ataTender = -1; ataCzas = 0; pulpitInit = false;
    }
}
