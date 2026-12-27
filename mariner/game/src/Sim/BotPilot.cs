// Drugi pilot-bot przy sterach (prośba użytkownika 2026-12-24: „niech drugi pilot (bot) też coś pilotuje, jak ja wstanę od sterów”).
// Prowadzi samolot tylko wtedy, gdy nie steruje żaden człowiek (fotele pilotów puste albo pilot nieprzytomny); człowiek w fotelu ma stery od razu.
// Rusza tym samym co gracz: wolant i pedały (Samolot.Ster, z tą samą granicą siły), przepustnice i klapy w kabinie.
// Trymerów nie rusza (user 2026-12-24): po powrocie pilot zastaje je tak, jak zostawił.
// Domyślnie trzyma kurs, wysokość i prędkość z chwili przejęcia; z kartki rozkazów (Tab): kurs nawigatora, krążenie, lot do bazy, skręt, zmiana wysokości.
// Przy zasilonym P.D.I. i celu w celowniku prowadzi wg wskazań bombardiera. Nie startuje, nie ląduje i nie robi uników;
// gdy moc nie wystarcza do lotu, szybuje i siada na wodzie na wprost.
// Wartości oznaczone (zgadnięte) nie mają źródła.
using System;

namespace Mariner.Sim;

public enum TrybPilota { Kurs, Nawigator, Krazenie, Baza, Atak }

public class BotPilot
{
    // (zgadnięte)
    public const double Zwloka = 0.5;                  // s od puszczenia sterów do przejęcia
    public const double MinWysokosc = 500 * Jedn.Ft;   // niżej nie prowadzi: najpierw się wznosi
    public const double VMin = 115, VMax = 150, VJeden = 118;   // kt: zakres trzymanej prędkości; na jednym silniku
    public const double PrzechylMax = 20 * Jedn.Deg, PrzechylKrazenia = 15 * Jedn.Deg, PrzechylJeden = 12 * Jedn.Deg;
    public const double AlfaOstroznie = 9 * Jedn.Deg, AlfaMax = 11.5 * Jedn.Deg;   // przeciągnięcie ok. 14–15° (mniej z postrzelanym skrzydłem): od pierwszej prostuje skrzydła, od drugiej oddaje wysokość
    public const double VSzybowania = 112;   // kt, bez obu silników
    public const double VChoragiewka = 112; public const double CzasChoragiewki = 5;   // kt, s: stojący silnik w chorągiewkę dopiero, gdy brakuje prędkości (inaczej mechanik może go jeszcze uruchomić)
    public const double ZapasWysokosci = 300;          // m: niżej na jednym silniku trzyma pełny gaz mimo limitu 5 min

    public TrybPilota Tryb = TrybPilota.Kurs;
    public const double MaxWysokosc = 10000 * Jedn.Ft;   // (zgadnięte) wyżej nie wchodzi na rozkaz: załoga bez tlenu
    bool skretRozkaz;   // rozkazany skręt przy włączonym autopilocie: najpierw go wyłącz, a kursu nie bierz z chwili wyłączenia
    /// <summary>Bot trzyma teraz stery.</summary>
    public bool Steruje { get; private set; }
    public double CelKurs { get; private set; }        // rad
    public double CelWys { get; private set; }         // m
    public double CelIas { get; private set; }         // kt

    /// <summary>Bot sięga do elementu kabiny (Gra pokazuje jego dłoń); drobnych poprawek gazu nie zgłasza, żeby ręka nie skakała.</summary>
    public Action<int>? Dlon;
    readonly double[] gazDloni = new double[2];

    double bezT, calkaVy, calkaPrze, calkaPoch, calkaV, doDzwigni, drazek, wolant, pedal;
    /// <summary>Podejście do ataku na okręt (Sim/BotBombardier.cs ustawia przed Krok); null = zwykłe prowadzenie.</summary>
    public (double KursDeg, double WysM, double IasKt)? Podejscie;
    (double Wys, double Ias)? przedAtakiem;
    bool krazy, bylPdi, bezMocy, apProwadzi;
    double srodekX, srodekZ, celVyT, vyPop; bool bezWys, bezLotek;
    readonly double[] stoiT = new double[2];
    readonly bool[] poStartowej = new bool[2], poBojowej = new bool[2];
    int inicjacje;

    static double Roznica(double a, double b) => Math.IEEERemainder(a - b, 2 * Math.PI);
    static double Kurs(Samolot s) { s.Q.Katy(out double k, out _, out _); return k; }
    public static string Opis(TrybPilota t) => t switch { TrybPilota.Nawigator => "lecę wg nawigatora", TrybPilota.Krazenie => "krążę w miejscu", TrybPilota.Baza => "lecę do bazy", TrybPilota.Atak => "atakuję okręt", _ => "trzymam kurs i wysokość" };
    string Stan => $"kurs {(Math.Round(CelKurs / Jedn.Deg) % 360 + 360) % 360:000}°, {Math.Round(CelWys / Jedn.Ft / 50) * 50:F0} ft, {CelIas:F0} kt";

    /// <summary>Zdanie do raportu załogi.</summary>
    public string Raport(bool cicho) => Steruje ? $"Drugi pilot: prowadzę — {Opis(Tryb)}, {Stan}."
        : "Drugi pilot: w fotelu, " + (cicho ? "bez wywołań." : "wywołuję prędkości.");

    public void UstawTryb(TrybPilota t, Samolot s)
    {
        Tryb = t; krazy = skretRozkaz = false;
        if (Steruje) TuITeraz(s);
    }

    /// <summary>Rozkaz: nowy kurs albo wysokość względem trzymanych; działa, gdy bot ma stery. Skręt kończy krążenie i prowadzenie.</summary>
    public string Zmien(double skretDeg, double wyzejFt, Samolot s)
    {
        if (skretDeg != 0)
        {
            double od = Tryb == TrybPilota.Kurs ? CelKurs : Kurs(s);
            Tryb = TrybPilota.Kurs; krazy = false; skretRozkaz = true;
            CelKurs = od + skretDeg * Jedn.Deg;
        }
        CelWys = Math.Clamp(CelWys + wyzejFt * Jedn.Ft, MinWysokosc, MaxWysokosc);
        return Stan;
    }

    /// <summary>Kurs od nawigatora-człowieka (° rzeczywiste): kończy krążenie i prowadzenie, trzyma go aż do następnego.</summary>
    public void UstawKurs(double deg)
    {
        Tryb = TrybPilota.Kurs; krazy = false; skretRozkaz = true;
        CelKurs = deg * Jedn.Deg;
    }

    const double VNurkowania = 180;   // kt, przy pożarze zbiornika w skrzydle (zgadnięte; Vne 195–210)
    bool gasiNurkiem;

    void TuITeraz(Samolot s) { if (!skretRozkaz) CelKurs = Kurs(s); srodekX = s.Poz.X; srodekZ = s.Poz.Z; }

    /// <summary>Co krok fizyki, po złożeniu sterów ludzi, a przed Systemy.Krok.
    /// wolno = bot siedzi w fotelu i nie steruje żaden człowiek; nawigator = punkt i kurs od bota nawigatora (null = brak).</summary>
    public void Krok(double dt, Samolot s, Systemy y, bool wolno, Func<(double KursDeg, double OdlM, bool Okret)?> nawigator)
    {
        if (!wolno)
        {
            if (Steruje) y.Meldunki.Add("Drugi pilot: oddaję stery.");
            Steruje = false; bezT = 0;
            return;
        }
        bezT += dt;
        if (bezT < Zwloka) return;
        if (Steruje && inicjacje != s.Inicjacje) Steruje = false;   // samolot ustawiony od nowa: cele też od nowa
        if (!Steruje)
        {
            if (s.NaWodzie && s.PoWodzieKt < 15) return;   // stoi albo kołuje: nie ma czego prowadzić
            Przejmij(s, y);
        }
        s.Q.Katy(out double kurs, out double poch, out double przech);
        if (s.NaWodzie) { NaWodzie(dt, s, y, poch, przech); return; }

        // autopilot włączony przez pilota prowadzi dalej, bot tylko pilnuje; wyłącza go, gdy ten nie trzyma albo trzeba skręcać
        bool pdi = y.CelownikMaCel && y.PdiZasilony;
        if (Podejscie is var (_, wysA, iasA))
        {
            przedAtakiem ??= (CelWys, CelIas);
            CelWys = wysA; CelIas = iasA;
        }
        else if (przedAtakiem is var (wysP, iasP)) { CelWys = wysP; CelIas = iasP; przedAtakiem = null; }
        if (y.ApWlaczony && (pdi || Podejscie != null || skretRozkaz || Tryb != TrybPilota.Kurs || Math.Abs(s.Poz.Y - CelWys) > 100 || Math.Abs(przech) > 35 * Jedn.Deg || s.IasKt < 100))
        {
            Przestaw(y, "AP", 0);
            y.Meldunki.Add("Drugi pilot: wyłączam autopilota, prowadzę ręcznie.");
        }
        else if (y.ApWlaczony)
        {   // Sperry trzyma kurs i pochylenie, ale nie wysokość: bot dociska drążek tylko tyle, żeby jej pilnować
            if (!apProwadzi) { apProwadzi = true; calkaVy = 0; }
            double eAp = Math.Clamp(0.08 * (CelWys - s.Poz.Y), -2, 2) - s.Vy;
            calkaVy = Math.Clamp(calkaVy + eAp * dt, -60, 60);
            Rusz(dt, s, Math.Clamp(0.03 * eAp + 0.008 * calkaVy, -0.5, 0.5), 0, 0);
            Dzwignie(dt, s, y); return;
        }
        if (apProwadzi) { apProwadzi = false; calkaVy = poch / Jedn.Deg / 0.3; calkaPoch = calkaPrze = 0; if (Tryb == TrybPilota.Kurs) TuITeraz(s); }

        // ---- kierunek ----
        double celPrzech; skretRozkaz = false;
        if (pdi) { bylPdi = true; CelKurs = kurs + y.Pdi * 0.3; celPrzech = Skret(kurs); }   // wskazówka P.D.I.: pełne wychylenie = 0,3 rad
        else if (Podejscie is var (kursA, _, _)) { bylPdi = krazy = false; CelKurs = kursA * Jedn.Deg; celPrzech = Skret(kurs); }
        else
        {
            if (bylPdi) { bylPdi = false; if (Tryb == TrybPilota.Kurs) TuITeraz(s); }   // po zrzucie prosto
            celPrzech = Tryb switch
            {
                TrybPilota.Krazenie => Krazenie(kurs, Math.Atan2(srodekX - s.Poz.X, -(srodekZ - s.Poz.Z)), Odl(s, srodekX, srodekZ), 1500, 4000),
                TrybPilota.Nawigator or TrybPilota.Baza when nawigator() is var (k, odl, okret) => Krazenie(kurs, k * Jedn.Deg, odl, okret ? 8000 : 1500, okret ? 12000 : 5000),
                _ => Skret(kurs),
            };
        }
        // ---- wysokość ----
        bool jeden = !y.Dziala[0] || !y.Dziala[1];
        double celVy = Math.Clamp(0.08 * (CelWys - s.Poz.Y), -3.5, 3.5);
        celVy = Math.Min(celVy, (s.IasKt - (CelIas - 12)) * 0.4);   // za wolno: prędkość ważniejsza od wysokości
        if (!y.Dziala[0] && !y.Dziala[1]) celVy = Math.Clamp(-5.5 + (s.IasKt - VSzybowania) * 0.4, -12, 0);   // szybowanie: opadanie ustala prędkość, a nie wysokość
        // pali się zbiornik w skrzydle: nurkuje na 180 kt, dopóki ma ponad 300 m; pęd powietrza zdmuchuje ogień od ok. 160 kt (SystemyZbiorniki.cs)
        bool nurkuje = (y.PozarSkrzydla[0] > 0 || y.PozarSkrzydla[1] > 0) && s.WysNadWoda > (gasiNurkiem ? 300 : 450);
        if (nurkuje && !gasiNurkiem) y.Meldunki.Add("Drugi pilot: pali się skrzydło, nurkuję, żeby zdmuchnąć ogień!");
        gasiNurkiem = nurkuje;
        if (nurkuje) celVy = Math.Clamp((s.IasKt - VNurkowania) * 0.4, -12, 0);
        // blisko przeciągnięcia: najpierw skrzydła poziomo (mniej potrzebnej siły nośnej), potem oddaje wysokość za prędkość
        double alfa = s.Alfa / s.WzrostAlfy;   // krótsze skrzydło (urwane) leci i przeciąga przy większym kącie
        celPrzech *= Math.Clamp((AlfaMax - alfa) / (AlfaMax - AlfaOstroznie), 0, 1);
        if (jeden) celPrzech = Math.Clamp(celPrzech, -PrzechylJeden, PrzechylJeden);
        if (alfa > AlfaMax) celVy = Math.Min(celVy, -(alfa - AlfaMax) / Jedn.Deg * 2);
        double h = s.WysNadWoda;
        if (h < 60 && celVy < 0) celVy = Math.Max(celVy, -0.5 - h * 0.1);      // wyrównanie nad wodą
        if (h < 60) celPrzech = Math.Clamp(celPrzech, -h / 60 * PrzechylMax, h / 60 * PrzechylMax);
        if (!bezMocy && !y.Dziala[0] && !y.Dziala[1])
        {
            bezMocy = true;
            y.Meldunki.Add("Drugi pilot: oba silniki stoją! Szybuję, siadam na wodzie na wprost.");
        }
        else if (bezMocy && (y.Dziala[0] || y.Dziala[1])) bezMocy = false;

        double eVy = celVy - s.Vy;
        calkaVy = Math.Clamp(calkaVy + eVy * dt, -35, 45);
        double celPoch = Math.Clamp(1.0 * eVy + 0.3 * calkaVy, -10, 13);
        double e = celPoch - poch / Jedn.Deg;
        calkaPoch = Math.Clamp(calkaPoch + e * dt, -14, 14);
        // postrzelane skrzydło ciągnie w jedną stronę: całka zdejmuje stały przechył
        double ePrze = celPrzech - przech;
        calkaPrze = Math.Clamp(calkaPrze + 0.5 * ePrze * dt, -0.8, 0.8);
        Linki(s, y);
        celVyT = celVy;
        // przerwana linka lotek: przechył trzyma sterem kierunku (ślizg podnosi skrzydło)
        // i pomaga nim, gdy samych lotek brakuje
        double cWol = 2.0 * ePrze + calkaPrze + 0.8 * s.Om.Z;
        double brak = bezLotek ? 1 : Math.Clamp((Math.Abs(cWol) - 0.9) / 0.4, 0, 1);
        double kier = (1 - brak) * 3 * s.Beta + brak * (1.2 * ePrze + 0.6 * calkaPrze + 1.5 * s.Om.Z);
        Rusz(dt, s, 0.15 * e + 0.08 * calkaPoch - 2.0 * s.Om.X, cWol, kier);
        if (jeden) CelIas = Math.Min(CelIas, VJeden);
        Dzwignie(dt, s, y);
    }

    /// <summary>Przerwane linki sterów: bot zostaje przy lotkach, sterze kierunku i gazie, dopóki mechanik nie naprawi (trymerów dalej nie rusza).</summary>
    void Linki(Samolot s, Systemy y)
    {
        bool w = s.SprawnoscSterWys < 0.05, l = s.SprawnoscLotek < 0.05;
        if (w && !bezWys) y.Meldunki.Add("Drugi pilot: ster wysokości nie działa! Trzymam wysokość gazem.");
        if (l && !bezLotek) y.Meldunki.Add("Drugi pilot: lotki nie działają! Prowadzę sterem kierunku.");
        if (!w && bezWys) calkaPoch = 0;
        if (!l && bezLotek) calkaPrze = 0;
        bezWys = w; bezLotek = l;
    }

    static double Odl(Samolot s, double x, double z) => Math.Sqrt((x - s.Poz.X) * (x - s.Poz.X) + (z - s.Poz.Z) * (z - s.Poz.Z));
    double Skret(double kurs) => Math.Clamp(Roznica(CelKurs, kurs) * 1.2, -PrzechylMax, PrzechylMax);

    /// <summary>Do punktu, a bliżej niż wewn — krążenie w lewo, dopóki wiatr nie zniesie dalej niż zewn.</summary>
    double Krazenie(double kurs, double doPunktu, double odl, double wewn, double zewn)
    {
        if (odl < wewn) krazy = true; else if (odl > zewn) krazy = false;
        if (krazy) { CelKurs = kurs; return -PrzechylKrazenia; }
        CelKurs = doPunktu;
        return Skret(kurs);
    }

    void Przestaw(Systemy y, string id, float v) { int i = Kabina.I(id); if (y.K.W[i] != v && y.K.Ustaw(i, v)) Dlon?.Invoke(i); }

    /// <summary>Przełącznik chorągiewki jest pod klapką: bez jej podniesienia Ustaw nic nie robi (do 2026-12-27 bot meldował chorągiewkę, a śmigło dalej wiatrakowało).</summary>
    void Choragiewka(Systemy y, int i)
    {
        Przestaw(y, i == 0 ? "CHOR_OSL_L" : "CHOR_OSL_P", 1);
        Przestaw(y, i == 0 ? "CHOR_L" : "CHOR_P", 1);
    }

    void Przejmij(Samolot s, Systemy y)
    {
        skretRozkaz = false; Steruje = true; przedAtakiem = null; inicjacje = s.Inicjacje;
        s.Q.Katy(out _, out double poch, out _);
        krazy = bylPdi = bezMocy = apProwadzi = false; TuITeraz(s);
        CelWys = Math.Max(s.Poz.Y + s.Vy * 4, MinWysokosc);
        CelIas = Math.Clamp(s.IasKt, VMin, VMax);
        calkaVy = poch / Jedn.Deg / 0.3; calkaPoch = calkaPrze = 0; bezWys = bezLotek = false; stoiT[0] = stoiT[1] = 0; calkaV = 0; vyPop = s.Vy; doDzwigni = 0;
        for (int i = 0; i < 2; i++) gazDloni[i] = y.K.Wart(Kabina.I(i == 0 ? "PRZEP_L" : "PRZEP_P"));
        drazek = s.Ster.Pochylenie; wolant = s.Ster.Przechylenie; pedal = s.Ster.Kierunek;
        y.Meldunki.Add(s.NaWodzie ? "Drugi pilot: przejmuję stery. Sam nie startuję, zamykam gaz."
            : y.ApWlaczony && Tryb == TrybPilota.Kurs ? "Drugi pilot: przejmuję stery, pilnuję autopilota."
            : $"Drugi pilot: przejmuję stery, {Opis(Tryb)} ({Stan}).");
    }

    /// <summary>Po wodowaniu albo na rozbiegu bez pilota: gaz zamknięty, skrzydła poziomo, drążek lekko do siebie.</summary>
    void NaWodzie(double dt, Samolot s, Systemy y, double poch, double przech)
    {
        foreach (var p in new[] { "PRZEP_L", "PRZEP_P" }) Przestaw(y, p, 0);
        Rusz(dt, s, 0.1 * (4 - poch / Jedn.Deg) - 2.0 * s.Om.X, -1.5 * przech + 0.8 * s.Om.Z, -2 * s.Om.Y);
        if (s.PoWodzieKt < 10) { Steruje = false; bezT = 0; y.Meldunki.Add("Drugi pilot: stoimy na wodzie, stery wolne."); }
    }

    /// <summary>Ręce na wolancie: ruch nie szybszy niż od oporu do oporu w sekundę.</summary>
    void Rusz(double dt, Samolot s, double poch, double przech, double kier)
    {
        double k = 2 * dt;
        drazek = Jedn.Ku(drazek, Math.Clamp(poch, -1, 1), k); wolant = Jedn.Ku(wolant, Math.Clamp(przech, -1, 1), k); pedal = Jedn.Ku(pedal, Math.Clamp(kier, -1, 1), k);
        s.Ster.Pochylenie = drazek; s.Ster.Przechylenie = wolant; s.Ster.Kierunek = pedal;
    }

    /// <summary>Dwa razy na sekundę: przepustnice na prędkość, klapy w górę; trymery zostają pilota.</summary>
    void Dzwignie(double dt, Samolot s, Systemy y)
    {
        const double Co = 0.5;
        doDzwigni -= dt;
        if (doDzwigni > 0) return;
        doDzwigni = Co;
        void Daj(string id, double v, double prog) { int i = Kabina.I(id); if (Math.Abs(y.K.Wart(i) - v) > prog) y.K.Ustaw(i, (float)v); }

        double eV = (gasiNurkiem ? VNurkowania : CelIas) - s.IasKt, dV = Math.Clamp(0.008 * eV - 0.06 * (s.IasKt - calkaV) * (calkaV > 0 ? 1 : 0), -0.05, 0.05);
        if (bezWys && !y.ApWlaczony) dV = Math.Clamp(0.004 * (celVyT - s.Vy) - 0.08 * (s.Vy - vyPop) - 0.004 * Math.Max(0, s.IasKt - 170), -0.05, 0.05);   // więcej gazu zadziera nos: tłumi falowanie zmianą wznoszenia, nie prędkością
        calkaV = s.IasKt; vyPop = s.Vy;
        bool pelna = !(y.Dziala[0] && y.Dziala[1] && !s.Urwane[0] && !s.Urwane[1]);   // na dwóch silnikach wystarcza moc ciągła; bez kawałka skrzydła też potrzebna cała
        for (int i = 0; i < 2; i++)
        {
            string id = i == 0 ? "PRZEP_L" : "PRZEP_P";
            stoiT[i] = y.Dziala[i] ? 0 : stoiT[i] + Co;
            int chor = Kabina.I(i == 0 ? "CHOR_L" : "CHOR_P");
            if (y.PozarSilnika[i] > 0 && y.K.Poz(chor) == 0)
            {   // pali się: śmigło w chorągiewkę od razu, wiatrakujące pompuje olej do ognia
                Choragiewka(y, i);
                y.Meldunki.Add($"Drugi pilot: {(i == 0 ? "lewy" : "prawy")} się pali, śmigło w chorągiewkę.");
            }
            if (!y.Dziala[i])
            {   // wiatrakujące śmigło hamuje: gdy przez to brakuje prędkości, w chorągiewkę (z obu stojących żadnego: liczy się ponowny rozruch)
                string ch = i == 0 ? "CHOR_L" : "CHOR_P";
                if (y.Dziala[1 - i] && stoiT[i] >= CzasChoragiewki && s.IasKt < VChoragiewka && y.K.Poz(Kabina.I(ch)) == 0)
                {
                    Choragiewka(y, i);
                    y.Meldunki.Add($"Drugi pilot: {(i == 0 ? "lewe" : "prawe")} śmigło w chorągiewkę, brakuje prędkości.");
                }
                continue;
            }
            // na jednym silniku albo bez kawałka skrzydła: moc startowa, po niecałych 5 min bojowa, po kolejnych ciągła (SystemyLimitySilnika.cs);
            // nisko trzyma startową mimo limitu. Do wyższej wraca dopiero, gdy silnik odpocznie (licznik poniżej minuty)
            poStartowej[i] = y.CzasMocyStartowej[i] > (poStartowej[i] ? 60 : Systemy.LimitMocyStartowej - 20);
            poBojowej[i] = y.CzasMocyBojowej[i] > (poBojowej[i] ? 60 : Systemy.LimitMocyStartowej - 20);
            int stopien = !pelna ? 0 : s.WysNadWoda <= ZapasWysokosci || !poStartowej[i] ? 2 : !poBojowej[i] ? 1 : 0;
            var sil = s.Silniki[i];
            double hi = sil.BiegWysoki ? 1 : 0;
            double maxI = stopien == 2 ? (sil.BiegWysoki ? sil.GazDla(Silnik.MpWojennaHigh) : 1) : sil.GazDla((stopien == 1 ? Silnik.MpWojenna : Silnik.MpCiagla) + hi);
            Daj(id, Math.Clamp(y.K.Wart(Kabina.I(id)) + dV, 0.1, maxI), 0.002);
            // obroty: ponad zakres mocy zdejmuje, podnosi tylko, gdy gazu już brakuje
            string idO = i == 0 ? "OBR_L" : "OBR_P";
            double obrM = stopien == 2 ? 1 : stopien == 1 ? 0.875 : 0.75, obrT = y.K.Wart(Kabina.I(idO));   // 2800 / 2600 / 2400 obr/min
            if (obrT > obrM + 0.01 || obrT < obrM - 0.01 && eV > 2 && y.K.Wart(Kabina.I(id)) > maxI - 0.02) Daj(idO, obrM, 0.005);
            double g = y.K.Wart(Kabina.I(id));
            if (Math.Abs(g - gazDloni[i]) > 0.05) { gazDloni[i] = g; Dlon?.Invoke(Kabina.I(id)); }
        }

        int kl = Kabina.I("KLAPY");
        if (s.KlapyKat > 0.02 && s.IasKt > 95 && s.WysNadWoda > 60 && !bezMocy) Przestaw(y, "KLAPY", 0);
        else if (s.KlapyKat <= 0.02 && y.K.Poz(kl) == 0) Przestaw(y, "KLAPY", 1);
    }
}
