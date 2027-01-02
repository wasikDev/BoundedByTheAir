// Boty na wolnych stanowiskach (prośba użytkownika 2026-12-21: „żeby dało się latać w 2–3 osoby”).
// Liczy host. Gra (Gra/Boty.cs) co klatkę podaje, które stanowiska są wolne (nikt nie siedzi ani nie stoi przy pulpicie);
// bot ustępuje od razu, gdy człowiek siada, i wraca po chwili, gdy wstanie.
// Bot przełącza to samo, co gracz (stan kabiny idzie do wszystkich), w tempie człowieka: jeden ruch co 0,8–2 s.
// Kolejność i cele ruchów biorą się z list wiersza TY (ListaRozruchu.cs), więc bot i tryb nauki mówią to samo.
//   mechanik  — rozruch z zimnego, rozruch silników po „BOTH” pilotów, dalej mechanik komputerowy (SystemyMechanik.cs); do napraw instalacji idzie pieszo (ChodBota.cs)
//   radio     — rozruch, nasłuch bazy, GO-9; po kontakcie meldunek CONTACT kluczem automatycznym; DZ na BZ i antena przy powrocie; SOS po wodowaniu awaryjnym
//   radar     — rozruch, SEARCH w patrolu (meldunki echa), BEACON w drodze powrotnej (namiar bazy)
//   nawigator — kompas; kursy dla pilotów (sektor → przeszukanie „rosnącym kwadratem” → okręt → baza) z poprawką na wiatr i błędem zliczenia
//   2. pilot  — przygotowanie pulpitu, wysokościomierze na QNH, wywołania prędkości i wysokości; w locie bez pilota prowadzi samolot (BotPilot.cs)
//   bombardier — tablica bomb, celownik i naprowadzanie pilota (BotBombardier.cs); torpedy zrzuca 2. pilot-bot, gdy sam prowadzi atak
//   wszyscy   — strach, morale i charakter: tempo, celność, naprawy i rozmowy (EmocjeZalogi.cs, od 2026-12-26)
//   strzelcy  — BotStrzelca niżej (celowanie z wyprzedzeniem, krótkie serie, zacięcia)
// Wartości oznaczone (zgadnięte) nie mają źródła — dobrane tak, żeby bot był sprawny, ale słabszy od uważnego gracza.
using System;
using System.Collections.Generic;

namespace Mariner.Sim;

public partial class BotyZalogi
{
    /// <summary>Stanowiska, które bot może obsadzić (klucze SEAT_ z modelu, jak Gra.KluczeFoteli). Fotel pilota zostaje pusty; w locie prowadzi wtedy 2. pilot.</summary>
    public static readonly string[] Stanowiska =
        { "copilot", "engineer", "radio", "radar", "navigator", "waist_L", "waist_P", "turret_bow", "turret_dorsal", "turret_tail", "bombardier" };
    public static bool Strzelec(string st) => st.StartsWith("waist") || st.StartsWith("turret");

    // (zgadnięte) tempo człowieka przy pulpicie
    public const double RuchMin = 0.8, RuchMax = 2.0;
    public const double CzasNaprawyMnoznik = 1.5;   // (zgadnięte) bot naprawia 1,5× wolniej niż gracz; do 2026-12-22 było 2×, ale bez dojścia

    /// <summary>Stanowiska obsadzone teraz przez boty (Gra ustawia co klatkę).</summary>
    public readonly HashSet<string> Aktywne = new();
    /// <summary>Żaden człowiek nie trzyma sterów (Gra ustawia co krok, przed Krok).</summary>
    public bool BezPilota;
    public readonly BotPilot Pilot = new();
    /// <summary>Strach i morale każdego bota (EmocjeZalogi.cs).</summary>
    public readonly EmocjeZalogi Emocje;
    /// <summary>Numery graczy w samolocie (Gra ustawia); ich strach daje tylko objawy.</summary>
    public Func<IEnumerable<long>>? Gracze;
    /// <summary>Bot stanowiska ruszył elementem kabiny (Gra pokazuje jego dłoń).</summary>
    public Action<string, int>? Ruchy;
    readonly List<int> slad = new();
    readonly Dictionary<string, double> zaIle = new();
    readonly Random los;

    public BotyZalogi(int ziarno = 4242) { los = new Random(ziarno); Emocje = new EmocjeZalogi(ziarno ^ 0x5a5a); losB = new Random(ziarno ^ 0xb0b); umBom = 0.3 + 0.35 * losB.NextDouble(); }

    public bool Ma(string st) => Aktywne.Contains(st);

    // ---------------- rozkazy z kartki pod Tab (Sim/BotyRozkazy.cs, odpowiedzi w BotyOdpowiedzi.cs) ----------------
    public bool WstrzymanyOgien, WstrzymaneWiezyczki, WstrzymaneBurty, CiszaRadio, MechanikPrzyPulpicie, RadarCicho, NawigatorCicho, PilotCicho;

    /// <summary>Czy strzelec-bot danego stanowiska ma wstrzymany ogień.</summary>
    public bool OgienWstrzymany(string st) => WstrzymanyOgien || (st.StartsWith("turret") ? WstrzymaneWiezyczki : WstrzymaneBurty);

    /// <summary>Wykonuje rozkaz gracza; odpowiedź botów idzie meldunkiem do wszystkich.</summary>
    public void Rozkaz(int nr, Systemy y, Samolot? s = null)
    {
        void Mel(string t) => y.Meldunki.Add(t);
        void Gdy(string st, string tekst) { if (Ma(st)) Mel(tekst); }   // bez bota: prośba do człowieka niżej
        void Prowadz(TrybPilota t, string co) { if (s != null) Pilot.UstawTryb(t, s); ProwadzOdpowiedz(y, co); }
        bool strz = false; foreach (var st in Aktywne) strz |= Strzelec(st);
        if (nr < 0 || nr >= BotyRozkazy.Wszystkie.Length) return;
        if (!JestKtoOdpowie(nr, y, strz)) { if (nr >= BotyRozkazy.NawKursBaza) return; }   // stare rozkazy ustawiają też zachowanie na potem
        switch (nr)
        {
            case BotyRozkazy.OgienSwobodny: WstrzymanyOgien = WstrzymaneWiezyczki = WstrzymaneBurty = false; if (strz) Mel("Strzelcy: ognia swobodnie."); break;
            case BotyRozkazy.WstrzymajOgien: WstrzymanyOgien = true; if (strz) Mel("Strzelcy: wstrzymuję ogień."); break;
            case BotyRozkazy.TylkoWiezyczki: WstrzymanyOgien = false; WstrzymaneWiezyczki = false; WstrzymaneBurty = true; if (strz) Mel("Strzelcy: strzelają tylko wieżyczki, burtowi wstrzymują."); break;
            case BotyRozkazy.TylkoBurtowi: WstrzymanyOgien = false; WstrzymaneWiezyczki = true; WstrzymaneBurty = false; if (strz) Mel("Strzelcy: strzelają tylko burtowi, wieżyczki wstrzymują."); break;
            case BotyRozkazy.CiszaRadiowa: CiszaRadio = true; Gdy("radio", "Radio: cisza radiowa, nie nadaję (SOS tylko po wodowaniu)."); break;
            case BotyRozkazy.RadioNormalnie: CiszaRadio = false; Gdy("radio", "Radio: wracam do normalnej łączności."); break;
            case BotyRozkazy.MechanikNaprawia: MechanikPrzyPulpicie = false; Gdy("engineer", "Mechanik: będę naprawiał, co się popsuje."); break;
            case BotyRozkazy.MechanikPrzyPulpicie: MechanikPrzyPulpicie = true; Gdy("engineer", "Mechanik: zostaję przy pulpicie."); break;
            case BotyRozkazy.RadarCisza: RadarCicho = true; Gdy("radar", "Radar: obserwuję, nie melduję."); break;
            case BotyRozkazy.RadarMelduje: RadarCicho = false; Gdy("radar", "Radar: melduję echa."); break;
            case BotyRozkazy.NawigatorCisza: NawigatorCicho = true; Gdy("navigator", "Nawigator: liczę po cichu, kursy na żądanie."); break;
            case BotyRozkazy.NawigatorMelduje: NawigatorCicho = false; Gdy("navigator", "Nawigator: podaję kursy i poprawki."); break;
            case BotyRozkazy.PilotCisza: PilotCicho = true; Gdy("copilot", "Drugi pilot: bez wywołań."); break;
            case BotyRozkazy.PilotWywoluje: PilotCicho = false; Gdy("copilot", "Drugi pilot: wywołuję prędkości i wysokości."); break;
            case BotyRozkazy.PilotKurs: Prowadz(TrybPilota.Kurs, "trzymam kurs i wysokość"); break;
            case BotyRozkazy.PilotNawigator: Prowadz(TrybPilota.Nawigator, Ma("navigator") ? "lecę kursami nawigatora" : Czlowiek?.Invoke("navigator") != null ? "czekam na kurs od nawigatora" : "nawigatora nie ma, więc trzymam kurs, dopóki nie wróci"); break;
            case BotyRozkazy.PilotKrazy: Prowadz(TrybPilota.Krazenie, "krążę w miejscu"); break;
            case BotyRozkazy.PilotAtakuj:
                if (y.Misja.AtakTrwa) { mimoDziur = s != null && SlabeSkrzydlo(s); Prowadz(TrybPilota.Atak, "podchodzę do okrętu"); } else Gdy("copilot", "Drugi pilot: nie ma rozkazu ataku na okręt.");
                break;
            case BotyRozkazy.BombyZrzucaj: BombyWstrzymane = false; Gdy("bombardier", "Bombardier: rozumiem, zrzucam, jak będzie cel."); break;
            case BotyRozkazy.BombyWstrzymaj: BombyWstrzymane = true; Gdy("bombardier", "Bombardier: wstrzymuję zrzut."); break;
            case BotyRozkazy.RaportBombardiera: Raport(y, BotyRozkazy.RBombardier, s); break;
            case BotyRozkazy.Odwolaj:
                if (s != null && Pilot.Tryb != TrybPilota.Kurs) Pilot.UstawTryb(TrybPilota.Kurs, s);
                NawDoBazy = false; radarTryb = 0; najpierw = 0; radioZlecenie = -1;
                WstrzymanyOgien = WstrzymaneWiezyczki = WstrzymaneBurty = CiszaRadio = MechanikPrzyPulpicie = RadarCicho = NawigatorCicho = PilotCicho = BombyWstrzymane = Emocje.Cisza = false;
                Mel("Załoga: rozkazy odwołane, działamy normalnie."); break;
            case BotyRozkazy.RaportZalogi: Raport(y, -1, s); break;
            case BotyRozkazy.RaportStrzelcow: Raport(y, BotyRozkazy.RStrzelcy); break;
            case BotyRozkazy.RaportRadia: Raport(y, BotyRozkazy.RRadio); break;
            case BotyRozkazy.RaportMechanika: Raport(y, BotyRozkazy.RMechanik); break;
            case BotyRozkazy.RaportNawigatora: Raport(y, BotyRozkazy.RNawigator); break;
            case BotyRozkazy.RaportRadaru: Raport(y, BotyRozkazy.RRadar); break;
            case BotyRozkazy.RaportPilota: Raport(y, BotyRozkazy.RPilot); break;
            case BotyRozkazy.ZalogaNastroj: Mel(Emocje.Opis(Aktywne)); break;
            case BotyRozkazy.ZalogaUspokoj: Mel(Emocje.Uspokoj(Aktywne)); break;
            case BotyRozkazy.ZalogaTylkoMeldunki: Emocje.Cisza = true; if (Aktywne.Count > 0) Mel("Załoga: tylko meldunki, bez gadania."); break;
            default: if (s != null) Odpowiedz(nr, s, y); break;
        }
    }

    void ProwadzOdpowiedz(Systemy y, string co)
    {
        if (Ma("copilot")) y.Meldunki.Add("Drugi pilot: " + co + (Pilot.Steruje ? "." : ", gdy zostawisz mi stery."));
    }

    /// <summary>Raport botów: rola −1 = wszyscy.</summary>
    void Raport(Systemy y, int rola, Samolot? s = null)
    {
        bool Chce(int r) => rola < 0 || rola == r;
        int n = 0;
        void Mel(string t) { y.Meldunki.Add(t); n++; }
        if (Chce(BotyRozkazy.RMechanik) && Ma("engineer")) Mel($"Mechanik: silnik L {(y.Dziala[0] ? "pracuje" : "stoi")}, P {(y.Dziala[1] ? "pracuje" : "stoi")}" + (naprawa >= 0 ? ", idę naprawiać." : MechanikPrzyPulpicie ? ", przy pulpicie." : "."));
        if (Chce(BotyRozkazy.RRadio) && Ma("radio")) Mel(CiszaRadio ? "Radio: cisza radiowa." : "Radio: nasłuch, łączność normalna.");
        int ns = 0; foreach (var st in Aktywne) if (Strzelec(st)) ns++;
        if (Chce(BotyRozkazy.RStrzelcy) && ns > 0) Mel($"Strzelcy: {ns} na stanowiskach, " + (WstrzymanyOgien ? "ogień wstrzymany." : WstrzymaneWiezyczki ? "strzelają tylko burtowi." : WstrzymaneBurty ? "strzelają tylko wieżyczki." : "ognia swobodnie."));
        if (Chce(BotyRozkazy.RNawigator) && Ma("navigator")) Mel(NawigatorCicho ? "Nawigator: liczę po cichu." : "Nawigator: prowadzę zliczenie, kurs na bieżąco.");
        if (Chce(BotyRozkazy.RRadar) && Ma("radar")) Mel(RadarCicho ? "Radar: obserwuję, nie melduję." : "Radar: obserwuję ekran, melduję echa.");
        if (Chce(BotyRozkazy.RPilot) && Ma("copilot")) Mel(Pilot.Raport(PilotCicho));
        if (Chce(BotyRozkazy.RBombardier) && Ma("bombardier")) Mel(RaportBombardiera(s, y));
        if (n == 0 && rola < 0) y.Meldunki.Add(Aktywne.Count == 0 ? "Raport: nie ma botów — wszystkie stanowiska obsadzone przez ludzi (albo boty wyłączone w ustawieniach hosta)." : "Raport: nikt nie odpowiada.");
    }

    /// <summary>Wskazania dla list wiersza TY prosto z systemów (host ma je bez telemetrii).</summary>
    public static ListaRozruchu.Wsk Wskazania(Systemy y) => new()
    {
        Napiecie = y.Napiecie, Go9Grzanie = y.Go9Grzanie, RadarGrzanie = y.RadarGrzanie, ApuCisnOleju = y.ApuCisnOleju,
        DzialaL = y.Dziala[0], DzialaP = y.Dziala[1], PradPrzyrz = y.PradDlaPrzyrzadow,
        AntenaWl = y.AntenaUrwana ? -1 : y.AntenaWleczona, BazaOdlM = y.BazaOdlM, Atak = y.Misja.AtakTrwa, KodIff = y.Misja.KodIff, Noc = Pogoda.Ciemno(y.Zegar),
    };

    // Strzelcy burtowi (2026-12-26, user: „niepotrzebnie są wychyleni cały czas z burt”): bez wroga km złożone, włazy zamknięte.
    public const double AlarmZasieg = 6000;   // m — jak meldunek obserwatora „Strzelcy na stanowiska!” (Sim/SystemyOstrzal.cs)
    public const double AlarmPo = 30;         // (zgadnięte) s gotowości po odejściu ostatniego wroga
    double alarmBurt;
    /// <summary>Strzelcy burtowi mają stać przy otwartych włazach: wrogi samolot w pobliżu albo walka z okrętem.</summary>
    public bool BurtowiGotowi => alarmBurt > 0;

    void AlarmBurtowych(double dt, Samolot s, Systemy y)
    {
        alarmBurt = Math.Max(0, alarmBurt - dt);
        foreach (var w in y.CeleStrzelcow)
            if (w.Jest && w.Etap != EtapWroga.Spada && (w.P - s.Poz).Dl < AlarmZasieg) alarmBurt = AlarmPo;
    }

    // ------------------------------------------------------------------------------------------------
    public void Krok(double dt, Samolot s, Systemy y)
    {
        if (misja != y.Misja) NowaMisja(y);
        Emocje.Krok(dt, s, y, Aktywne, Gracze?.Invoke());
        AlarmBurtowych(dt, s, y);
        Pilot.Dlon ??= i => Ruchy?.Invoke("copilot", i);
        Pilot.Podejscie = Podejscie(s, y);
        Pilot.Krok(dt, s, y, BezPilota && Ma("copilot"), () => Pilot.Tryb == TrybPilota.Baza ? KursDoBazy(s, y) : KursNawigatora(s, y));
        var w = Wskazania(y);
        foreach (var st in Stanowiska)
        {
            if (!Aktywne.Contains(st) || Strzelec(st)) { zaIle.Remove(st); continue; }
            double t = zaIle.GetValueOrDefault(st, 0.5 + los.NextDouble()) - dt;
            var em = Emocje.Kto(st);
            if (t > 0 || em.Zastygl > 0) { zaIle[st] = t; continue; }
            y.K.Slad = Ruchy == null ? null : slad;
            bool ruszyl = st switch
            {
                "engineer" => !(Chod?.PozaFotelem ?? false) && Mechanik(s, y, w),   // przy naprawie pulpit jest pusty
                "radio" => RadioOp(s, y, w),
                "radar" => Radar(s, y, w),
                "navigator" => Nawigator(s, y, w),
                "copilot" => DrugiPilot(s, y, w),
                "bombardier" => Bombardier(s, y, w),
                _ => false,
            };
            y.K.Slad = null;
            foreach (int i in slad) Ruchy?.Invoke(st, i);
            slad.Clear();
            // po ruchu przerwa jak u człowieka; gdy nic do zrobienia — sprawdza znów za chwilę
            zaIle[st] = ruszyl ? (RuchMin + los.NextDouble() * (RuchMax - RuchMin)) * em.Zwloka : 0.5;
        }
        if (Aktywne.Contains("navigator") && !NawigatorCicho) NawigatorMeldunki(dt, s, y);
        if (Aktywne.Contains("radar") && !RadarCicho) RadarMeldunki(dt, s, y);
        if (Aktywne.Contains("copilot") && !PilotCicho) DrugiPilotWywolania(s, y);
        if (Aktywne.Contains("bombardier")) BombardierCelowanie(dt, s, y); else BombardierOddaje(y);
        if (Aktywne.Contains("engineer")) Naprawy(dt, s, y); else { naprawa = -1; PuscGasnice(y); Chod?.Reset(y.K); }
    }

    bool Ustaw(Systemy y, ListaRozruchu.Ruch r) => r.Element >= 0 && y.K.Ustaw(r.Element, r.Wartosc);

    // ---------------- mechanik ----------------
    double rozruchCzekaj;
    bool Mechanik(Samolot s, Systemy y, ListaRozruchu.Wsk w)
    {
        rozruchCzekaj -= 1;
        // pożar silnika: najpierw odciąć paliwo (zawór OFF) i nie wracać do rozruchu tego silnika, dopóki się pali
        for (int p = 0; p < 2; p++)
        {
            if (y.PozarSilnika[p] <= 0) continue;
            int zaw = Kabina.I(p == 0 ? "FE_PAL_SIL_L" : "FE_PAL_SIL_P");
            if (y.K.Poz(zaw) != 0) { y.K.Ustaw(zaw, 0); y.Meldunki.Add($"Mechanik: pożar {(p == 0 ? "lewego" : "prawego")} — odcinam paliwo."); return true; }
            int osl = Kabina.I(p == 0 ? "FE_OSLONY_L" : "FE_OSLONY_P");   // potem osłony CLOSE: mniej powietrza dla ognia
            if (y.K.Poz(osl) != 0) { y.K.Ustaw(osl, 0); return true; }
        }
        var r = ListaRozruchu.RuchRozruchu("engineer", y.K, w);
        for (int p = 0; p < 2; p++)   // lista rozruchu chce zawór SERVICE TANK i rozrusznik — nie przy ogniu
            if (y.PozarSilnika[p] > 0 && (r.Akcja == (p == 0 ? "rozruch_L" : "rozruch_P") || r.Element == Kabina.I(p == 0 ? "FE_PAL_SIL_L" : "FE_PAL_SIL_P"))) return false;
        if (r.Element == Kabina.I("FE_INWERTER") && y.Awarie.Contains(Awaria.Przetwornica)) return Obejscia(y);   // przetwornica odpoczywa
        for (int p = 0; p < 2; p++)   // padła pompa silnikowa: zostaje HULL TANK (SystemyMechanik.cs), lista chciałaby SERVICE TANK
            if (y.Awarie.Contains(p == 0 ? Awaria.PompaPaliwaL : Awaria.PompaPaliwaP) && r.Element == Kabina.I(p == 0 ? "FE_PAL_SIL_L" : "FE_PAL_SIL_P")) return Obejscia(y);
        for (int p = 0; p < 2; p++)   // zatarty silnik nie ruszy: bez prób i meldunku co kilka sekund
            if (s.Silniki[p].Zatarty && r.Akcja == (p == 0 ? "rozruch_L" : "rozruch_P")) return false;
        if (Ustaw(y, r)) return true;
        if (r.Gotowe && Obejscia(y)) return true;   // rozruch skończony: obejścia awarii z katalogu (2026-12-25)
        switch (r.Akcja)
        {
            case "linka":   // linka agregatu: pociągnięcie = włącz i puść (zbocze liczy SystemyMechanik.Agregat)
                int il = Kabina.I("FE_APU_LINKA");
                y.K.Ustaw(il, y.K.W[il] > 0.5f ? 0 : 1);
                return true;
            case "rozruch_L" or "rozruch_P":
                int i = r.Akcja == "rozruch_L" ? 0 : 1;
                if (y.Rozruch[i] > 0 || rozruchCzekaj > 0) return false;
                y.UruchomSilnik(i, s);   // pompka, rozrusznik, AUTO RICH po zaskoczeniu (mechanik komputerowy)
                rozruchCzekaj = 12;       // (zgadnięte) ~12 s do następnej próby, jeśli nie zaskoczy
                return true;
        }
        return false;
    }

    /// <summary>Awarie z katalogu, które mechanik załatwia przełącznikiem na pulpicie (user 2026-12-25: „stoi przy awariach, ale ich nie naprawia”).
    /// Pompy paliwa i przetłaczające obsługuje mechanik komputerowy (SystemyMechanik.cs); tu przetwornica i iskrowniki.</summary>
    bool Obejscia(Systemy y)
    {
        if (y.Awarie.Contains(Awaria.Przetwornica) && y.K.Poz(Kabina.I("FE_INWERTER")) == 1)
        {   // po PrzerwaPrzetwornicy s awaria mija, wtedy lista rozruchu sama włącza INVERTER z powrotem
            y.K.Ustaw(Kabina.I("FE_INWERTER"), 0);
            y.Meldunki.Add("Mechanik: przetwornica padła — wyłączam ją na chwilę i spróbuję jeszcze raz.");
            return true;
        }
        for (int p = 0; p < 2; p++)
        {
            if (!y.Awarie.Contains(p == 0 ? Awaria.IskrownikL : Awaria.IskrownikP)) continue;
            int zap = Kabina.I(p == 0 ? "ZAP_L" : "ZAP_P");
            if (y.K.Poz(zap) == 2) continue;
            y.K.Ustaw(zap, 2);   // (zgadnięte) jak w omówieniu misji: pozycja 2 = sprawny iskrownik
            y.Meldunki.Add($"Mechanik: iskrownik {(p == 0 ? "lewego" : "prawego")} silnika nie daje iskry — zapłon na drugi.");
            return true;
        }
        return false;
    }

    // naprawy instalacji po ostrzale: najpierw przerwane, potem uszkodzone; awatar bota stoi przy miejscu pracy
    int naprawa = -1; double naprawaT;
    public int Naprawa => naprawa;
    public W3? MiejsceNaprawy => naprawa >= 0 ? y_?.Instalacje[naprawa].MiejscePracy() : null;
    Systemy? y_;
    /// <summary>Chód mechanika (Gra ustawia, gdy model ma wnętrze); null = dawny sposób, naprawa bez dojścia.</summary>
    public ChodBota? Chod;
    public W3 FotelMechanika;    // siedzenie, układ modelu

    /// <summary>Bot idzie, gdy samolotem nie rzuca; inaczej staje i trzyma się.</summary>
    bool MozeIsc(Samolot s)
    {
        var g = PostawaZalogi.Odczuwana(PostawaZalogi.Sila(s.SilaWlasciwa, s.Q), s.Om, s.Eps, Chod!.Poz + new W3(0, 1, 0) - s.SrodekMasyModelu);
        double pion = -g.Y / Jedn.G;
        return pion > 0.6 && pion < 2 && Math.Sqrt(g.X * g.X + g.Z * g.Z) < 0.3 * Jedn.G * pion;
    }
    // pożar we wnętrzu: bot-mechanik zdejmuje najbliższą niepustą gaśnicę, idzie do ognia i gasi, aż zgaśnie albo gaśnica się opróżni
    int gasnicaBota = -1; bool botGasi;
    /// <summary>Mechanik stracił przytomność, ucieka z samolotu albo ustąpił miejsca: gaśnica wraca do uchwytu i nie leje sama.</summary>
    void PuscGasnice(Systemy y)
    {
        if (botGasi) y.K.Ustaw(Kabina.I("OGIEN"), 0);
        if (gasnicaBota >= 0) y.K.Ustaw(Kabina.I($"GASNICA_{gasnicaBota + 1}"), 0);
        botGasi = false; gasnicaBota = -1;
    }
    bool GasPozar(double dt, Samolot s, Systemy y)
    {
        // OGIEN zwalnia tylko wtedy, gdy sam go trzymał: do 2026-12-26 idący z gaśnicą bot co krok wyłączał go też graczowi, który już gasił
        void Pusc() { if (botGasi) y.K.Ustaw(Kabina.I("OGIEN"), 0); botGasi = false; }
        void Odloz() { if (gasnicaBota >= 0) y.K.Ustaw(Kabina.I($"GASNICA_{gasnicaBota + 1}"), 0); Pusc(); gasnicaBota = -1; }
        if (Chod == null || y.PozarMiejsce < 0) { if (gasnicaBota >= 0) Odloz(); return false; }
        W3 ogien = new(Systemy.PozycjePozaru[y.PozarMiejsce][0], Systemy.PozycjePozaru[y.PozarMiejsce][1], Systemy.PozycjePozaru[y.PozarMiejsce][2]);
        if (gasnicaBota >= 0 && y.Gasnice[gasnicaBota] <= 0) Odloz();   // pusta: weź następną
        if (gasnicaBota < 0)
        {
            int k = -1;
            for (int i = 0; i < 4; i++)
                if (y.Gasnice[i] > 0 && (k < 0 || (Systemy.PozycjeGasnic[i] - ogien).Dl < (Systemy.PozycjeGasnic[k] - ogien).Dl)) k = i;
            if (k < 0) return false;   // wszystkie puste
            Chod.Wstan(FotelMechanika);
            if (!Chod.PozaFotelem) return false;
            if (Chod.Stanie(Systemy.PozycjeGasnic[k]) is not W3 uchwyt || !Chod.Idz(dt, uchwyt, y.K, MozeIsc(s))) return true;
            gasnicaBota = k;
            y.K.Ustaw(Kabina.I($"GASNICA_{k + 1}"), 1);
            y.Meldunki.Add($"Mechanik: biorę gaśnicę ({Systemy.NazwyGasnic[k]}), idę gasić pożar.");
        }
        if (Chod.Stanie(Systemy.StanowiskaGaszenia[y.PozarMiejsce]) is not W3 miejsce || !Chod.Idz(dt, miejsce, y.K, MozeIsc(s))) { Pusc(); return true; }
        if (Math.Abs(ogien.X - Chod.Poz.X) + Math.Abs(ogien.Z - Chod.Poz.Z) > 0.1) Chod.Obroc(Math.Atan2(-(ogien.X - Chod.Poz.X), -(ogien.Z - Chod.Poz.Z)), dt);
        y.K.Ustaw(Kabina.I("OGIEN"), 1); botGasi = true;
        return true;
    }

    void Naprawy(double dt, Samolot s, Systemy y)
    {
        y_ = y;
        if (Emocje.Kto("engineer").Zastygl > 0) return;   // stoi jak wryty, najwyżej 8 s
        if (GasPozar(dt, s, y)) { naprawa = -1; return; }
        if (naprawa >= 0)
        {
            var ins = y.Instalacje[naprawa];
            if (ins.Stan == StanInstalacji.Sprawna || ins.MiejscePracy() is not W3 m) { naprawa = -1; return; }
            if (Chod != null && Chod.Stanie(m) is W3 stanie)
            {
                Chod.Wstan(FotelMechanika);
                if (Chod.PozaFotelem && !Chod.Idz(dt, stanie, y.K, MozeIsc(s)))
                {
                    if (Chod.CzekaNaDrzwi > 3 && Chod.CzekaNaDrzwi - dt <= 3) y.Meldunki.Add("Mechanik: stoisz w drzwiach na schodkach — zejdź, to otworzę i pójdę naprawiać.");
                    return;
                }
                if (Math.Abs(m.X - Chod.Poz.X) + Math.Abs(m.Z - Chod.Poz.Z) > 0.1) Chod.Obroc(Math.Atan2(-(m.X - Chod.Poz.X), -(m.Z - Chod.Poz.Z)), dt);
            }
            if (naprawaT == 0) y.Meldunki.Add($"Mechanik: jestem na miejscu — naprawiam {ins.Nazwa}, jeszcze ok. {ins.CzasNaprawy * CzasNaprawyMnoznik:F0} s.");   // bez tego stał przy usterce i wyglądał na bezczynnego
            naprawaT += dt / Emocje.Kto("engineer").Naprawa;
            if (naprawaT >= ins.CzasNaprawy * CzasNaprawyMnoznik) { y.NaprawInstalacje(naprawa, m, s); naprawa = -1; }
            return;
        }
        int best = -1;
        for (int i = 0; i < y.Instalacje.Length && !MechanikPrzyPulpicie; i++)
        {
            var ins = y.Instalacje[i];
            if (ins.Stan == StanInstalacji.Sprawna || ins.CzasNaprawy <= 0 || ins.MiejscePracy() == null) continue;
            if (best < 0 || Pilnosc(ins) > Pilnosc(y.Instalacje[best])) best = i;
        }
        if (best < 0)
        {   // nic do naprawy: wraca na stanowisko
            if (Chod is { PozaFotelem: true } && (Chod.Stanie(FotelMechanika) is not W3 dom || Chod.Idz(dt, dom, y.K, MozeIsc(s)))) Chod.Reset(y.K);
            return;
        }
        naprawa = best; naprawaT = 0;
        var b = y.Instalacje[best];
        y.Meldunki.Add($"Mechanik: idę naprawić — {b.Nazwa} ({(b.Stan == StanInstalacji.Przerwana ? "przerwana" : "uszkodzona")}), ok. {b.CzasNaprawy * CzasNaprawyMnoznik:F0} s na miejscu.");
    }

    // ---------------- radio ----------------
    Misja? misja;
    double ostatniKontakt = -999, ostatniSos = -999, ostatniWynik = -999;
    int sosNaStart = -1;
    void NowaMisja(Systemy y)
    {
        alarmBurt = 0;
        misja = y.Misja;
        ostatniKontakt = ostatniSos = ostatniWynik = -999; sosNaStart = -1;
        kursCzlowieka = -1;
        NawDoBazy = false; radarTryb = 0; najpierw = 0; radioZlecenie = -1;
        if (Pilot.Tryb == TrybPilota.Baza) Pilot.Tryb = TrybPilota.Kurs;
        nawEtap = (EtapMisji)(-1); nawKurs = -999; nawCzas = -999; nawPunkt = 0; nawSektorOsiagniety = false;
        nawBlad = (los.NextDouble() * 2 - 1) * 3;   // (zgadnięte) błąd zliczenia nawigatora ±3°
        radarCzas = -999; wywolania.Clear();
        BombardierOdNowa(); if (Pilot.Tryb == TrybPilota.Atak) Pilot.Tryb = TrybPilota.Kurs;
    }

    bool RadioOp(Samolot s, Systemy y, ListaRozruchu.Wsk w)
    {
        var m = y.Misja;
        if (m.Awaryjne && m.Etap != EtapMisji.Koniec)
        {   // wodowanie awaryjne: SOS do skutku (baza wysyła Dumbo)
            if (sosNaStart < 0) sosNaStart = y.MeldunkiSos;
            if (y.MeldunkiSos > sosNaStart) return false;
            var rn = ListaRozruchu.RuchNadajnika(y.K, w);
            if (Ustaw(y, rn)) return true;
            if (rn.Czeka != "" || y.NadajeAutomat || y.OdpowiedzZa > 0 || m.Czas - ostatniSos < 60) return false;
            int sos = Depesza(RodzajDepeszy.Ratunek);
            if (sos < 0) return false;
            y.NadajDepesze(sos); ostatniSos = m.Czas;
            y.Meldunki.Add("Radio: nadaję SOS do bazy na 4235 kHz.");
            return true;
        }
        var r = ListaRozruchu.RuchRozruchu("radio", y.K, w);
        if (Ustaw(y, r)) return true;
        if (radioZlecenie >= 0) return RadioZlecenie(y, w, r.Czeka);
        if (r.Czeka != "") return false;
        if (m.WynikDoZameldowania && m.Etap is EtapMisji.Zameldowano or EtapMisji.Powrot && !s.NaWodzie)
        {   // wynik ataku na okręt, ponawiany jak meldunek o kontakcie
            var rn = ListaRozruchu.RuchNadajnika(y.K, w);
            if (Ustaw(y, rn)) return true;
            if (CiszaRadio || rn.Czeka != "" || y.NadajeAutomat || y.OdpowiedzZa > 0 || m.Czas - ostatniWynik < 50) return false;
            y.NadajDepesze(Depesza(RodzajDepeszy.Wynik) + (int)(m.Atak - StanAtaku.Zatopiony)); ostatniWynik = m.Czas;   // kolejność depesz jak StanAtaku
            y.Meldunki.Add("Radio: nadaję do bazy wynik ataku.");
            return true;
        }
        var rl = ListaRozruchu.RuchWLocie("radio", m.Etap, y.K, w);
        if (Ustaw(y, rl)) return true;
        if (m.Etap == EtapMisji.Kontakt && rl.Gotowe && !CiszaRadio && !y.NadajeAutomat && y.OdpowiedzZa <= 0 && m.Czas - ostatniKontakt > 50)
        {   // meldunek o kontakcie; jeśli baza nie potwierdzi (zasięg, zakłócenia), ponawia po ok. 50 s (zgadnięte)
            int d = Depesza(RodzajDepeszy.Kontakt);
            if (d < 0) return false;
            y.NadajDepesze(d); ostatniKontakt = m.Czas;
            y.Meldunki.Add("Radio: nadaję do bazy meldunek o kontakcie.");
            return true;
        }
        return false;
    }

    static int Depesza(RodzajDepeszy r)
    {
        for (int i = 0; i < RadioDepesze.Lista.Count; i++) if (RadioDepesze.Lista[i].Rodzaj == r) return i;
        return -1;
    }

    // ---------------- radar ----------------
    double radarCzas = -999;
    bool Radar(Samolot s, Systemy y, ListaRozruchu.Wsk w)
    {
        var r = ListaRozruchu.RuchRozruchu("radar", y.K, w);
        if (Ustaw(y, r)) return true;
        if (r.Czeka != "") return false;
        if (radarTryb != 0 && y.Misja.Etap != radarTrybEtap) radarTryb = 0;
        return Ustaw(y, ListaRozruchu.RuchWLocie("radar", radarTryb switch { 1 => EtapMisji.Powrot, 2 => EtapMisji.Patrol, _ => y.Misja.Etap }, y.K, w));
    }

    void RadarMeldunki(double dt, Samolot s, Systemy y)
    {
        var m = y.Misja;
        if (m.Czas - radarCzas < (m.AtakTrwa ? 30 : 60)) return;   // (zgadnięte) meldunek co minutę
        if (m.Etap is EtapMisji.Kontakt or EtapMisji.Zameldowano && !y.RadarBeacon && y.CelNaRadarze(s))
        {
            double nam = y.CelNamiarDeg + (los.NextDouble() * 2 - 1) * 3, odl = y.CelOdlM / 1852 * (1 + (los.NextDouble() * 2 - 1) * 0.05);
            y.Meldunki.Add($"Radar: echo okrętu {Strona(nam)}, {odl:F0} Mm.");
            radarCzas = m.Czas;
        }
        else if ((radarTryb == 1 || m.Etap is EtapMisji.Zameldowano or EtapMisji.Powrot) && y.RadarBeacon && y.RadarNadaje
                 && y.BazaOdlM < Kabina.ZakresyRadaru[y.K.Poz(Kabina.I("RADAR_ZAKRES"))] * 1852 && y.BazaOdlM > 3000)
        {
            double nam = y.BazaNamiarDeg + (los.NextDouble() * 2 - 1) * 2;
            y.Meldunki.Add($"Radar: radiolatarnia bazy {Strona(nam)}, {y.BazaOdlM / 1852:F0} Mm.");
            radarCzas = m.Czas + 30;   // baza rzadziej (co 1,5 min)
        }
    }

    static string Strona(double nam) => Math.Abs(nam) > 175 ? "prosto za ogonem" : Math.Abs(nam) < 3 ? "prosto przed dziobem" : $"{Math.Abs(nam):F0}° w {(nam > 0 ? "prawo" : "lewo")}";

    // ---------------- nawigator ----------------
    EtapMisji nawEtap; bool nawAtak; double nawKurs, nawCzas, nawBlad; int nawPunkt; bool nawSektorOsiagniety;
    bool Nawigator(Samolot s, Systemy y, ListaRozruchu.Wsk w) => Ustaw(y, ListaRozruchu.RuchRozruchu("navigator", y.K, w));

    /// <summary>Punkt, do którego nawigator prowadzi teraz samolot (świat, m) i opis; null = nic do podania.</summary>
    public (double X, double Z, string Opis)? CelNawigatora(Samolot s, Systemy y)
    {
        var m = y.Misja;
        if (m.Awaryjne) return null;
        if (NawDoBazy && m.Etap != EtapMisji.Koniec) return (Misja.PozTenderaX, Misja.PozTenderaZ, "do bazy (tender)");
        switch (m.Etap)
        {
            case EtapMisji.Odprawa:
            case EtapMisji.Patrol:
            {
                double nam = m.SektorNamiarDeg * Jedn.Deg, odl = m.SektorOdlKm * 1000;
                double sx = Math.Sin(nam) * odl, sz = -Math.Cos(nam) * odl;
                if (!nawSektorOsiagniety)
                {
                    if (Math.Sqrt((s.Poz.X - sx) * (s.Poz.X - sx) + (s.Poz.Z - sz) * (s.Poz.Z - sz)) < 4000 && m.Etap == EtapMisji.Patrol) nawSektorOsiagniety = true;
                    else return (sx, sz, "do sektora patrolu");
                }
                // przeszukanie „rosnącym kwadratem” wokół środka sektora: odcinki 10, 10, 20, 20, 30… km (zgadnięte; widać radarem ~25–55 km)
                var (px, pz) = PunktKwadratu(nawPunkt, sx, sz, m.SektorNamiarDeg);
                if (Math.Sqrt((s.Poz.X - px) * (s.Poz.X - px) + (s.Poz.Z - pz) * (s.Poz.Z - pz)) < 2500) { nawPunkt++; (px, pz) = PunktKwadratu(nawPunkt, sx, sz, m.SektorNamiarDeg); }
                return (px, pz, $"przeszukanie sektora, odcinek {nawPunkt + 1}");
            }
            case EtapMisji.Kontakt:
                return (m.CelX, m.CelZ, "do okrętu (radio melduje kontakt)");
            case EtapMisji.Zameldowano when m.AtakTrwa:
                if (m.OdlCelu(s.Poz) < 6000) return null;   // blisko okrętu prowadzi bombardier (P.D.I.)
                return (m.CelX, m.CelZ, "na okręt (atak)");
            case EtapMisji.Zameldowano:
            case EtapMisji.Powrot:
                return (Misja.PozTenderaX, Misja.PozTenderaZ, "do bazy (tender)");
        }
        return null;
    }

    public static (double X, double Z) PunktKwadratu(int n, double sx, double sz, double kierDeg)
    {
        double x = 0, z = 0, k = kierDeg;
        for (int i = 0; i <= n; i++)
        {
            double dl = 10000 * (i / 2 + 1);
            x += Math.Sin(k * Jedn.Deg) * dl; z -= Math.Cos(k * Jedn.Deg) * dl;
            k += 90;
        }
        return (sx + x, sz + z);
    }

    /// <summary>Kurs do sterowania [°] z poprawką na znos (WCA = asin(W·sin(WD − TC) / TAS)).</summary>
    public static double KursZWiatrem(double kursDrogi, double tasKt, double wiatrZDeg, double wiatrKt)
    {
        double tas = Math.Max(90, tasKt);
        double wca = Math.Asin(Math.Clamp(wiatrKt * Math.Sin((wiatrZDeg - kursDrogi) * Jedn.Deg) / tas, -0.5, 0.5)) / Jedn.Deg;
        return ((kursDrogi + wca) % 360 + 360) % 360;
    }

    /// <summary>Kurs dla 2. pilota-bota od bota nawigatora (ten sam, który nawigator melduje); null = nie ma nawigatora albo celu.</summary>
    (double KursDeg, double OdlM, bool Okret)? KursNawigatora(Samolot s, Systemy y)
    {
        if (!Ma("navigator") || CelNawigatora(s, y) is not var (cx, cz, _)) return null;
        double dx = cx - s.Poz.X, dz = cz - s.Poz.Z;
        double kurs = KursZWiatrem(Math.Atan2(dx, -dz) / Jedn.Deg, s.TasKt, s.Wiatr.ZKierunku, s.Wiatr.NaWysokosciKt(s.Poz.Y)) + nawBlad;
        return (kurs, Math.Sqrt(dx * dx + dz * dz), y.Misja.Etap == EtapMisji.Kontakt);   // przed rozkazem ataku czeka z dala od dział okrętu
    }

    double kursCzlowieka = -1;
    /// <summary>Ostatni kurs podany pilotom przez nawigatora (człowieka albo bota), −1 = żaden. Idzie w telemetrii do wiersza TY pilotów.</summary>
    public double KursDlaPilotow(Samolot s, Systemy y)
    {
        if (s.NaWodzie && y.Misja.Etap != EtapMisji.Odprawa || y.Misja.Etap == EtapMisji.Koniec) return -1;
        return Ma("navigator") && !NawigatorCicho ? nawKurs >= 0 ? nawKurs : -1 : kursCzlowieka;
    }

    /// <summary>Kurs z arkusza nawigatora-człowieka (Nawigowanie.Pakuj): meldunek dla załogi, a 2. pilot-bot przy sterach od razu na niego skręca.</summary>
    public void KursOdNawigatora(int arg, Samolot s, Systemy y)
    {
        kursCzlowieka = Nawigowanie.Rozpakuj(arg).Kurs;
        y.Meldunki.Add(Nawigowanie.Meldunek(arg));
        if (Ma("copilot") && Pilot.Steruje) { Pilot.UstawKurs(kursCzlowieka); y.Meldunki.Add($"Drugi pilot: biorę kurs {kursCzlowieka:000}°."); }
    }

    void NawigatorMeldunki(double dt, Samolot s, Systemy y)
    {
        var m = y.Misja;
        if (s.NaWodzie && m.Etap != EtapMisji.Odprawa) return;
        if (m.Etap == EtapMisji.Odprawa && !(y.Dziala[0] && y.Dziala[1])) return;   // na odprawie dopiero po rozruchu silników
        if (CelNawigatora(s, y) is not var (cx, cz, opis)) return;
        double dx = cx - s.Poz.X, dz = cz - s.Poz.Z;
        double odlKm = Math.Sqrt(dx * dx + dz * dz) / 1000;
        double droga = Math.Atan2(dx, -dz) / Jedn.Deg;
        double kurs = KursZWiatrem(droga, s.TasKt, s.Wiatr.ZKierunku, s.Wiatr.NaWysokosciKt(s.NaWodzie ? 450 : s.Poz.Y)) + nawBlad;
        kurs = (Math.Round(kurs) % 360 + 360) % 360;
        double roz = Math.Abs(((kurs - nawKurs) % 360 + 540) % 360 - 180);
        bool nowy = m.Etap != nawEtap || m.AtakTrwa != nawAtak;
        // (zgadnięte) nowy kurs, gdy zmiana > 5°, co najmniej co 3 min przypomnienie, nie częściej niż co 20 s
        if (!nowy && (m.Czas - nawCzas < 20 || roz < 5 && m.Czas - nawCzas < 180)) return;
        nawAtak = m.AtakTrwa; nawEtap = m.Etap; nawKurs = kurs; nawCzas = m.Czas;
        double v = Math.Max(110, s.NaWodzie ? 140 : s.TasKt) * Jedn.Kt;
        y.Meldunki.Add($"Nawigator: kurs {kurs:000}°, {opis}, {odlKm * 1000 / 1852:F0} Mm (ok. {odlKm * 1000 / v / 60:F0} min).");
    }

    // ---------------- drugi pilot ----------------
    bool DrugiPilot(Samolot s, Systemy y, ListaRozruchu.Wsk w)
    {
        // przygotowanie pulpitu (kroki 1–2 listy pilota); zapłon i przepustnice zostawia pilotowi
        // tylko na wodzie: w locie lista chciała obrotów na maksimum, walczyła z obrotami przelotowymi i nie dochodziła do klucza bomb ani IFF (do 2026-12-27)
        if (s.NaWodzie && Ustaw(y, ListaRozruchu.RuchRozruchu("pilot", y.K, w, 2))) return true;
        if (Ustaw(y, ListaRozruchu.RuchWLocie("copilot", y.Misja.Etap, y.K, w))) return true;   // celownik, P.D.I., klucz bomb; IFF na powrót
        if (PilotPrzygotujAtak(y)) return true;
        // wysokościomierze na ciśnienie z rozkazu (QNH)
        foreach (var b in new[] { "BARO_L", "BARO_P" })
        {
            int i = Kabina.I(b);
            if (Math.Abs(y.K.W[i] - y.Misja.Qnh) > 0.005 && y.K.Ustaw(i, (float)y.Misja.Qnh))
            {
                if (b == "BARO_P") y.Meldunki.Add($"Drugi pilot: wysokościomierze na {y.Misja.Qnh:F2} inHg.");
                return true;
            }
        }
        return false;
    }

    readonly HashSet<string> wywolania = new();
    bool byloWysoko;
    void DrugiPilotWywolania(Samolot s, Systemy y)
    {
        void Raz(string klucz, string tekst) { if (wywolania.Add(klucz)) y.Meldunki.Add("Drugi pilot: " + tekst); }
        double ias = s.IasKt, h = s.WysNadWoda / Jedn.Ft;
        if (s.NaWodzie)
        {   // rozbieg: (zgadnięte) wywołania 40 / 60 / 75 kt
            if (ias > 40) Raz("r40", "40 węzłów."); if (ias > 60) Raz("r60", "60 węzłów."); if (ias > 75) Raz("r75", "75 — możesz odrywać.");
            if (ias < 15) { wywolania.Remove("r40"); wywolania.Remove("r60"); wywolania.Remove("r75"); }
        }
        // podejście: wysokość nad wodą przy opadaniu z klapami
        if (h > 800) byloWysoko = true; else if (s.NaWodzie && ias < 15) byloWysoko = false;   // odbicie na rozbiegu to nie podejście
        if (byloWysoko && !s.NaWodzie && s.KlapyKat > 0.2 && s.Vy < -1)
            foreach (var p in new[] { 500, 200, 100, 50 }) if (h < p) Raz($"h{p}", $"{p} stóp, {ias:F0} węzłów.");
        if (h > 800) foreach (var p in new[] { 500, 200, 100, 50 }) wywolania.Remove($"h{p}");
        // ostrzeżenia (limity z instrukcji: klapy ≤ 108 kt, Vne 210 kt)
        if (s.KlapyKat > 0.05 && ias > 110) Raz("klapy", $"klapy przy {ias:F0} węzłach — limit 108!"); else if (s.KlapyKat < 0.02 || ias < 100) wywolania.Remove("klapy");
        if (ias > 200) Raz("vne", $"{ias:F0} węzłów — Vne 210!"); else if (ias < 185) wywolania.Remove("vne");
    }
}

/// <summary>Bot strzelca jednego km / wieżyczki: wybór celu, wyprzedzenie, rozrzut, krótkie serie, obsługa zacięć.</summary>
public class BotStrzelca
{
    // (zgadnięte, 2026-12-21: user „strzelcy są zbyt celni” — było ~7% trafień z wystrzelonych, teraz ~1–2%)
    // Bot to przeciętny strzelec po szkoleniu: zna zasadę wyprzedzenia, ale źle ocenia odległość i prędkość celu,
    // reaguje z opóźnieniem, lufa „pływa” (drgania, ruch samolotu), a z każdą minutą walki jest gorzej.
    // Historycznie strzelcy pokładowi trafiali ułamkiem procenta do kilku procent pocisków; człowiek ze smugami ma być lepszy.
    public const double Zasieg = 700;          // m — ogień dopiero od ~700 m (taktyka: krótkie serie z bliska)
    public const double ZasiegSledzenia = 1600; // m — lufa idzie za celem wcześniej
    public const double SigmaBazowa = 0.016, SigmaNaKm = 0.012;   // rad: błąd ustawienia celownika na serię, rośnie z odległością
    public const double SigmaDrgan = 0.005, TauDrgan = 0.35;      // rad, s: lufa pływa w trakcie serii (losowy dryf)
    public const double BladWyprzSrodek = -0.15, BladWyprzSigma = 0.30;   // wyprzedzenie ×(1+e): zwykle za małe, ocena odległości ±30%
    public const double Reakcja = 1.3;         // s od wejścia celu w pole do pierwszej serii (średnio)
    public const double TauOceny = 0.9;        // s: ocena prędkości celu nadąża z opóźnieniem (zwroty myśliwca mylą strzelca)
    readonly Random los;
    double seria, przerwa, reakcja, obslugaT, wyprz;
    W3 blad, drgania;                          // błąd tej serii i dryf lufy (rad, w układzie celownika)
    W3 vOcena; int ocenaCelu = -1;             // jak strzelec ocenia prędkość celu (świat)
    public int Cel = -1;
    /// <summary>0..1: wyszkolenie tego strzelca (losowe 0,25–0,6 — przeciętny, nie as).</summary>
    public readonly double Umiejetnosc;
    /// <summary>0..1: zmęczenie i stres — rośnie przy strzelaniu i śledzeniu celu, opada w spokoju; psuje celność i refleks.</summary>
    public double Zmeczenie;
    /// <summary>Strach i morale tego strzelca (EmocjeZalogi.cs); null = bez emocji (dawne zachowanie).</summary>
    public Emocje? Stan;
    W3? ostatniKier;
    public BotStrzelca(int ziarno) { los = new Random(ziarno); Umiejetnosc = 0.25 + 0.35 * los.NextDouble(); NowyBlad(500); }

    double Gauss() { double u = 1 - los.NextDouble(), v = los.NextDouble(); return Math.Sqrt(-2 * Math.Log(u)) * Math.Cos(2 * Math.PI * v); }
    double Gorzej => (1.4 - 0.6 * Umiejetnosc) * (1 + 0.7 * Zmeczenie) * (Stan?.Rozrzut ?? 1);
    void NowyBlad(double odl)
    {
        double sg = (SigmaBazowa + SigmaNaKm * odl / 1000) * Gorzej;
        blad = new W3(Gauss() * sg, Gauss() * sg, 0);
        wyprz = 1 + BladWyprzSrodek + BladWyprzSigma * (1.3 - 0.6 * Umiejetnosc) * Gauss();
    }

    /// <summary>Punkt celowania z wyprzedzeniem (świat): gdzie będzie myśliwiec, gdy doleci pocisk (V0 + prędkość własna), plus opad.
    /// mnoznik = ile z prawdziwego wyprzedzenia strzelec bierze (1 = idealnie).</summary>
    public static W3 Wyprzedzenie(W3 wylot, W3 vNasza, W3 pCelu, W3 vCelu, double mnoznik = 1)
    {
        var rel = pCelu - wylot; var vRel = vCelu - vNasza;
        double t = rel.Dl / Km.V0;
        for (int i = 0; i < 3; i++) t = (rel + vRel * t).Dl / Km.V0;
        return rel + vRel * (t * mnoznik) + new W3(0, 0.5 * 9.81 * t * t * mnoznik, 0);
    }

    /// <summary>Krok bota: kierunek lufy (świat, wektor jednostkowy) albo null (brak celu — lufa złożona), spust i obsługa km.
    /// mozna(kierunekŚwiat) = czy ta broń w ogóle może tam celować (granice, okno włazu, przerywacz).</summary>
    public (W3? Kier, bool Spust, bool Obsluga) Krok(double dt, W3 wylot, W3 vNasza, Mysliwiec[] wrogowie, Km km, Func<W3, bool> mozna)
    {
        if (Stan is { Zastygl: > 0 }) { seria = 0; reakcja = Math.Max(reakcja, 0.5); return (ostatniKier, false, false); }   // zastygł: trzyma km, ale nic nie robi
        int best = -1; double bd = ZasiegSledzenia;
        for (int i = 0; i < wrogowie.Length; i++)
        {
            var w = wrogowie[i];
            if (!w.Jest || w.Etap == EtapWroga.Spada) continue;
            var p = Wyprzedzenie(wylot, vNasza, w.P, w.Vw);
            double d = (w.P - wylot).Dl;
            if (i == Cel) d *= 0.8;   // trzyma się swojego celu
            if (d < bd && mozna(p.Norm())) { bd = d; best = i; }
        }
        if (best != Cel) { Cel = best; reakcja = Reakcja * (0.6 + 0.8 * los.NextDouble()) * (1.3 - 0.5 * Umiejetnosc) * (1 + 0.5 * Zmeczenie) * (Stan?.Zwloka ?? 1); seria = 0; }
        bool obsluga = false;
        if ((km.Stan is StanKm.Zaciety or StanKm.Pusty || km.TrzebaNapiac) && km.Czynnosc <= 0)
        {
            obslugaT += dt;
            if (obslugaT > (0.6 + 0.6 * los.NextDouble()) * (1 + Zmeczenie)) { obsluga = true; obslugaT = 0; }
        }
        else obslugaT = 0;
        if (best < 0) { Zmeczenie = Math.Max(0, Zmeczenie - 0.008 * dt); ocenaCelu = -1; ostatniKier = null; return (null, false, obsluga); }
        var cel = wrogowie[best];
        // ocena prędkości celu: nadąża z opóźnieniem (przy nowym celu zaczyna od „leci prosto na nas/obok” — tu: od prawdziwej)
        if (ocenaCelu != best) { vOcena = cel.Vw; ocenaCelu = best; }
        else vOcena = vOcena + (cel.Vw - vOcena) * Math.Min(1, dt / (TauOceny * (1.3 - 0.5 * Umiejetnosc)));
        var punkt = Wyprzedzenie(wylot, vNasza, cel.P, vOcena, wyprz);
        double odl = (cel.P - wylot).Dl;
        // dryf lufy (proces Ornsteina–Uhlenbecka): drgania km i samolotu, ręce strzelca
        double sd = SigmaDrgan * Gorzej, a = Math.Min(1, dt / TauDrgan);
        drgania = drgania * (1 - a) + new W3(Gauss(), Gauss(), 0) * (sd * Math.Sqrt(2 * a));
        // błąd celowania w płaszczyźnie prostopadłej do linii celowania
        var kier = punkt.Norm();
        var bok = W3.Cross(kier, W3.Gora).Norm(); if (bok.Dl < 0.5) bok = W3.Prawo;
        var gora = W3.Cross(bok, kier);
        kier = (kier + bok * (blad.X + drgania.X) + gora * (blad.Y + drgania.Y)).Norm();
        reakcja -= dt;
        bool spust = false;
        if (reakcja <= 0 && odl < Zasieg * (Stan?.Zasieg ?? 1))
        {
            if (seria > 0)
            {
                seria -= dt; spust = seria > 0;
                blad = blad * (1 - 0.15 * Umiejetnosc * dt);   // trochę poprawia po smugach
                if (!spust) przerwa = (0.8 + 1.0 * los.NextDouble()) * (1 + 0.5 * Zmeczenie) + (km.Cieplo > 0.6 ? 2 : 0);
            }
            else if ((przerwa -= dt) <= 0) { seria = (0.8 + 0.8 * los.NextDouble()) * (Stan?.Seria ?? 1); NowyBlad(odl); spust = true; }
        }
        else seria = 0;
        // zmęczenie: strzelanie męczy bardziej niż samo śledzenie celu; pełne po ok. 2 min ciągłej walki
        Zmeczenie = Math.Min(1, Zmeczenie + (spust ? 0.012 : 0.004) * dt);
        ostatniKier = kier;
        return (kier, spust, obsluga);
    }
}
