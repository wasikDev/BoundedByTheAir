// Postawa stojącego członka załogi przy przeciążeniach (od 2026-12-21; etap 1: odczuwana grawitacja, chód, zataczanie, upadek;
// etap 2: swobodny lot ciała po wnętrzu — kula w kadłubie odbija się od burt, stropów, grodzi i mebli — i rany od uderzeń).
// Odczuwana grawitacja w punkcie kadłuba r (układ ciała = osie modelu: X prawo, Y w górę, Z do tyłu; r od środka masy):
//   G = −(f + ε×r + ω×(ω×r)),  f = siła właściwa w środku masy (Samolot.SilaWlasciwa), ω, ε = prędkość i przyspieszenie kątowe.
// Lot poziomy: G = (0, −9,81, 0). Wszystkie progi niżej to założenia gry (C) — do kalibracji w testach:
//   - stojący na nogach traci równowagę, gdy G odchyla się od pionu podłogi o ~15° (zatacza się), upada przy ~31°;
//   - poniżej ~0,35 g w podłogę nogi nie trzymają (upadek; swobodny lot po wnętrzu to etap 2);
//   - powyżej 2 g przykuca (oczy niżej), przy 3,5 g na kolanach, chód coraz wolniejszy;
//   - przewrócony ślizga się po podłodze, gdy boczne g przekracza tarcie (μ 0,4), wstaje po 1,2 s spokoju (ciężko ranny 3 s);
//     od 2026-12-26 najpierw leci, odbija się i turla (Sim/PostawaRzut.cs), a leży dopiero, gdy wyhamuje.
//   - lot (etap 2): poniżej 0,35 g w podłogę ciało (kula r 0,3 m) odrywa się i leci pod działaniem G i siły Coriolisa
//     (−2ω×v); odbicie e 0,25, tarcie i toczenie przy kontakcie (PostawaRzut.cs); ląduje (leży), gdy oprze się o podłogę przy >0,5 g i zwolni;
//     uderzenie szybsze niż 3 m/s to możliwa rana; tak samo upadek z nóg i zjazd po podłodze na przeszkodę (RanyZalogi.Uderzenie, liczy host).
//   - chwyt (etap 3, Shift): w zasięgu (1,3 m: ręka i krok; do 2026-12-22 0,85 m od barku / środka ciała) zawsze jest coś do złapania — wręgi i podłużnice
//     poszycia, podłoga, strop, gródź z futryną, mebel (Wnetrze.Uchwyt). Stojący trzymający się nie zatacza się i nie upada,
//     dopóki boczne g nie przekroczy siły chwytu; leżący i lecący (wolniej niż 4 m/s) łapie się i wisi (Stan.Trzyma),
//     przesuwa się „ręka za ręką” 0,5 m/s w kierunku patrzenia, a gdy podłoga go dociska, podciąga się i wstaje.
//     Siła chwytu (C): zdrowy 3 g, ranny 2 g, ciężko ranny 1 g; przekroczona przez 0,25 s — wyrywa z rąk.
//   - powierzchnie (2026-12-22, prośba usera): z trzymanym Shiftem ciało samo dociąga się (do 4 m/s) do powierzchni, w którą
//     ciągnie odczuwane g — burta, sufit, gródź — a przy prawie zerowym g do najbliższej; dotknąwszy jej staje na niej nogami
//     i chodzi jak po podłodze (0,6 prędkości chodu), przełazi przez meble, a w grodzi trafia w drzwi. Gdy g wraca do podłogi, schodzi i staje.
//     To chwyt rękami za wręgi, nie magnes: ponad siłę rąk (jak wyżej) i tak go wyrwie.
//   - przechył (2026-12-22, uwaga usera „samolot leci prawie bokiem, a załoga przyklejona do podłogi”): ODSTĘPSTWO OD FIZYKI.
//     W skoordynowanym zakręcie odczuwane g zawsze ciągnie w podłogę, więc nawet przy 85° nikt się nie ruszał. Od 20° przechyłu
//     albo pochylenia do g dokładamy zwykły ciężar „w dół świata” (Sila): przy 40° połowa tego (zatacza), od ok. 50° przewraca, od 60° prawie cały (85 %).
//     Pierwsza wersja (35–75°) była za słaba: user przy ok. 50° nic nie czuł.
// Siedzący w fotelu ma zapięty pas — tej klasy nie używa.
using System;

namespace Mariner.Sim;

public partial class PostawaZalogi
{
    public enum Stan { Stoi, Upadl, Leci, Trzyma }

    public const double ProgZataczania = 0.27;   // tg kąta odchylenia G od pionu (~15°)
    public const double ProgUpadku = 0.60;       // ~31°
    // szarpnięcia (2026-12-22): wolnozmienne g człowiek wyrównuje postawą (τ 0,7 s), szybkie wybija go z równowagi — prędkość tułowia
    // względem stóp gaśnie z τ 0,6 s. Progi (C) dobrane z pomiaru największych szarpnięć:
    // szkwały do 0,86, woda przy morzu 1,8 m do 0,83 (kabina, burty), chmura burzowa 0,63 w kabinie, 1,0 przy burtach, 1,3 w ogonie.
    // 2026-12-24: podmuchy osobno na każde skrzydło rzucają mocniej, więc próg upadku 0,78 → 1,1 (przy 0,78 w burzy leżało się co 4 s):
    // zatacza się częściej, a upada mniej więcej tyle razy co przedtem.
    public const double SzarpZatacza = 0.50, SzarpUpadek = 1.10;
    public const double NaFali = 1.3;            // na wodzie progi wyżej: kołysanie jest regularne i widać je z góry, podmuch nie
    public bool NaWodzie;                        // wejście: samolot na wodzie
    const double TauPostawy = 0.7, TauRownowagi = 0.6;
    W3 gWolne, vRown;
    public double Szarpniecie;                   // miara wybicia z równowagi (SzarpUpadek = upadek)
    public const double MinPion = 0.35;          // g w podłogę, poniżej — upadek
    public const double Tarcie = 0.4;            // leżący na metalowej podłodze
    public const double DryfMax = 1.5;           // m/s, zataczanie przy progu upadku
    public const double Wstawanie = 1.2, WstawanieCiezko = 3.0;   // s spokoju potrzebne, żeby wstać
    public const double ObnizenieLezacy = 1.25;  // m: oczy 1,62 → ~0,37 nad podłogą (siedzi/leży na podłodze)
    public const double ObnizenieKleczacy = 0.65;   // m: podnosi się na kolana, zanim wstanie
    public const double ObnizenieMaxG = 0.45;    // m: na kolanach przy 3,5 g
    const double TauG = 0.10;                    // s, filtr odczuwanego g (pojedyncze klatki uderzeń wody)

    public Stan S = Stan.Stoi;
    public W3 G = new(0, -Jedn.G, 0);   // odczuwana grawitacja (filtrowana), m/s², układ ciała
    public double Pion = 1;             // g w podłogę (dodatnie = przyciska do podłogi)
    public double Bok;                  // tg odchylenia G od pionu podłogi (|poziome| / pion)
    public double KierBokX, KierBokS;   // jednostkowy kierunek poziomej składowej G (x, s), w którą stronę ciągnie
    public double MnoznikChodu = 1;
    public double ObnizenieOczu;        // m, płynnie
    public double VX, VS;               // m/s, dryf/ślizg po podłodze (x, s)
    public double Spokoj;               // s spokoju do wstania
    public int Upadki;                  // licznik (komunikat w grze, testy)
    bool pierwszy = true;
    // chwyt (etap 3)
    /// <summary>Środek ciała najwyżej tyle nad podłogą: może postawić na niej nogi (także schodząc z mebla).</summary>
    public const double NadPodlogaWstaje = 1.2;
    public const double Zasieg = 1.3, ZlapMaxV = 4.0, ChodTrzymajac = 0.6, Podciaganie = 0.8, PodciaganieCiezko = 2.0;
    public bool Chwyt;                  // wejście: gracz trzyma klawisz
    public double SilaChwytu = 3.0;     // g, ile ręce utrzymają (gra ustawia wg rany)
    public bool TrzymaSieStojac;        // stoi i trzyma się czegoś w zasięgu
    public W3 PunktChwytu;
    public int Wyrwania;                // licznik: siła chwytu przekroczona (komunikat w grze, testy)
    double przeciazenieChwytu, podciaganie, wspina;
    // chodzenie po powierzchniach (Shift): kierunki w głąb powierzchni, układ modelu
    public static readonly W3[] Osie = { new(0, -1, 0), new(0, 1, 0), new(-1, 0, 0), new(1, 0, 0), new(0, 0, -1), new(0, 0, 1) };   // podłoga, sufit, burta L, P, gródź przód, tył
    public const double Przyciaganie = 4.0;      // m/s (C), największa prędkość dociągania (do 2026-12-22 stałe 1,5)
    const double PrzyspCiagu = 14;               // m/s² (C): rusza z 1 m/s i przyspiesza — czuć szarpnięcie, a nie zsuwanie
    const double HamowanieChwytu = 30;           // m/s² (C): lecący z Shiftem łapie po drodze, co się da, i wytraca prędkość aż do chwytu
    double vCiagu = 1;
    public const double BokNaBurte = 0.85;       // tg: powyżej ~40° od pionu podłogi stojący z chwytem przechodzi na burtę / gródź
    const double BokNaPodloge = 0.55;            // i wraca na nogi dopiero poniżej ~29°
    const double MinCiag = 0.12;                 // g, słabiej — ważniejsza odległość niż kierunek g
    const double OczyStojac = 1.55;              // m nad powierzchnią
    public int Pow = -1;                         // powierzchnia (indeks Osie), do której się dociąga; −1 = tylko wisi na rękach
    public bool NaPow;                           // stoi na niej nogami
    public double OczyNad = 0.12;                // m, oczy nad środkiem ciała (od powierzchni), płynnie
    /// <summary>Postawa do sieci: Stan, a stojący na powierzchni 4 + indeks Osie.</summary>
    public byte Kod => S == Stan.Trzyma && NaPow && Pow >= 0 ? (byte)(4 + Pow) : (byte)S;
    /// <summary>Zabity: nogi i ręce nie trzymają — ciało leży, ślizga się i lata jak każde inne, ale nie wstaje i się nie chwyta.</summary>
    public bool Bezwladny;

    public static W3 Odczuwana(W3 f, W3 om, W3 eps, W3 r) => -(f + W3.Cross(eps, r) + W3.Cross(om, W3.Cross(om, r)));

    // udział ciężaru w dół świata zamiast odczuwanego g (C, dla odczucia, nie fizyka)
    public const double PrzechylOd = 20 * Jedn.Deg, PrzechylDo = 60 * Jedn.Deg, PrzechylUdzial = 0.85;

    /// <summary>Siła właściwa f do ruchu ludzi po kadłubie: przy dużym przechyle domieszana grawitacja świata (q = położenie samolotu).
    /// W locie prostym i na postoju nic nie zmienia. Tylko dla załogi — nie dla lotu, obciążeń ani przyrządów.</summary>
    public static W3 Sila(W3 f, Kw q)
    {
        var dol = q.OdwrocObroc(new W3(0, -Jedn.G, 0));
        double kat = Math.Acos(Math.Clamp(-dol.Y / Jedn.G, -1, 1));
        double w = PrzechylUdzial * Jedn.Smooth(PrzechylOd, PrzechylDo, kat);
        return f * (1 - w) - dol * w;
    }

    /// <summary>Jeden krok: gSurowe = Odczuwana(...) w miejscu gracza (bez filtra). Zwraca przesunięcie (dx, ds) w metrach,
    /// które gra ma dodać do ruchu gracza (zataczanie, ślizg); ciezkoRanny wydłuża wstawanie.</summary>
    public (double dx, double ds) Krok(double dt, W3 gSurowe, bool ciezkoRanny = false, W3? stopy = null, Wnetrze? wn = null)
    {
        if (S is Stan.Leci or Stan.Trzyma) return (0, 0);   // w locie i wiszącego ruch liczą KrokLotu / KrokTrzymania
        if (pierwszy) { G = gWolne = gSurowe; vRown = W3.Zero; pierwszy = false; }
        else G += (gSurowe - G) * Math.Min(1, dt / TauG);
        gWolne += (gSurowe - gWolne) * Math.Min(1, dt / TauPostawy);
        vRown = (vRown + (gSurowe - gWolne) * dt) * Math.Max(0, 1 - dt / TauRownowagi);
        if (S != Stan.Stoi) vRown = W3.Zero;
        // dociśnięcie ugina kolana (przykucanie); wybija rzut w bok (0,7 m/s) albo nagły ubytek ciężaru (1 m/s)
        Szarpniecie = Math.Max(Math.Sqrt(vRown.X * vRown.X + vRown.Z * vRown.Z) / 0.7, Math.Max(0, vRown.Y));
        Pion = -G.Y / Jedn.G;
        double bx = G.X / Jedn.G, bs = G.Z / Jedn.G, poz = Math.Sqrt(bx * bx + bs * bs);
        Bok = poz / Math.Max(Pion, 0.05);
        if (poz > 1e-6) { KierBokX = bx / poz; KierBokS = bs / poz; } else KierBokX = KierBokS = 0;

        if (Bezwladny)
        {
            Chwyt = false;
            if (S == Stan.Stoi)
            {   // nogi miękną: osuwa się tam, gdzie stał, tułów leci w stronę g
                S = Stan.Upadl; Spokoj = 0; Wyprostowany(DoGlowy);
                ObrotV = W3.Cross(new W3(0, 1, 0), poz > 0.02 ? new W3(KierBokX, 0, KierBokS) : new W3(0, 0, 1)) * ObrotMin;
            }
        }
        double oczyCel;
        // chwyt: stojący sięga z barku (1,45 m nad stopami), leżący ze środka ciała tuż nad podłogą
        TrzymaSieStojac = false;
        if (Chwyt && wn != null && stopy is W3 sp0)
        {
            var bark = sp0 + new W3(0, S == Stan.Stoi ? 1.45 : R + 0.02, 0);
            if (wn.Uchwyt(bark.X, bark.Y, bark.Z, out var pk) <= Zasieg)
            {
                PunktChwytu = pk;
                if (S == Stan.Upadl || Pion < MinPion || Bok > BokNaBurte && poz > MinCiag)
                {   // leżący łapie się i podciąga / nogi tracą podłogę, ale ręce trzymają — wisi zamiast lecieć
                    Srodek = sp0 + new W3(0, S == Stan.Stoi && ObnizenieOczu < 0.8 ? 0.9 : R + 0.02, 0);
                    S = Stan.Trzyma; Pow = 0; NaPow = false;
                    V = W3.Zero; VX = VS = 0; podciaganie = 0; przeciazenieChwytu = 0;
                    return (0, 0);
                }
                TrzymaSieStojac = true;
            }
        }
        if (S == Stan.Stoi)
        {
            bool trzymaBok = TrzymaSieStojac && Bok * Math.Max(Pion, 0) < SilaChwytu;
            if (TrzymaSieStojac && !trzymaBok && Bok > ProgUpadku) Wyrwania++;
            double skala = NaWodzie ? NaFali : 1;
            bool wybity = Szarpniecie > SzarpUpadek * skala && !TrzymaSieStojac;
            if (Pion < MinPion || Bok > ProgUpadku && !trzymaBok || wybity) {
                S = Stan.Upadl; Upadki++; Spokoj = 0;
                // upadek z nóg (C): im mocniej rzuciło, tym mocniej uderza; oderwany od podłogi uderza dopiero w locie (Kontakt)
                if (Pion >= MinPion)
                {
                    double uraz = 3.0 + 1.6 * Math.Min(poz, 1.5) + 1.2 * Math.Clamp(Szarpniecie / SzarpUpadek - 1, 0, 2);
                    if (wn != null && stopy is W3 sr) { Rzuc(sr, uraz, wn); return (0, 0); }   // od 2026-12-26 leci i dopiero wtedy uderza (PostawaRzut.cs)
                    Uraz(uraz); Wyprostowany(DoGlowy);
                }
            }
        }
        if (S == Stan.Upadl && Pion < MinPion && stopy is W3 st)
        {   // nogi nie trzymają: ciało odrywa się od podłogi (tors ~0,9 m nad stopami stojącego, leżący tuż nad podłogą)
            S = Stan.Leci; Spokoj = 0;
            bool lezal = ObnizenieOczu > 0.8;
            Srodek = st + new W3(0, lezal ? R + 0.02 : Biodra, 0);
            V = new W3(VX, 0, VS); VX = VS = 0;
            if (!lezal) Wyprostowany(1.62 - ObnizenieOczu - Biodra);   // leżący zachowuje obrót, w jakim leżał
            return (0, 0);
        }
        if (S == Stan.Stoi)
        {
            // zataczanie: G ciągnie w bok, nogi nie nadążają — dryf w stronę G rośnie od 15° do progu upadku
            double z = Math.Clamp((Bok - ProgZataczania) / (ProgUpadku - ProgZataczania), 0, 1);
            double vc = TrzymaSieStojac ? 0 : DryfMax * z * z;   // trzymając się nie zatacza się
            double k = Math.Min(1, dt / 0.25);
            double sz = TrzymaSieStojac ? 0 : Math.Clamp((Szarpniecie / (NaWodzie ? NaFali : 1) - SzarpZatacza) / (SzarpUpadek - SzarpZatacza), 0, 1);   // kroki za tułowiem
            VX += (KierBokX * vc + vRown.X * sz - VX) * k; VS += (KierBokS * vc + vRown.Z * sz - VS) * k;
            // chód: lżej niż 0,7 g — niepewnie, ciężej niż 1,5 g — coraz wolniej; zataczanie też spowalnia
            double mn = Pion < 0.7 ? 0.3 + 0.7 * (Pion - MinPion) / (0.7 - MinPion)
                      : Pion > 1.5 ? Math.Max(0.25, 1 - 0.75 * (Pion - 1.5) / 2.0) : 1;
            MnoznikChodu = Math.Clamp(mn, 0, 1) * (1 - 0.6 * Math.Clamp((Bok - 0.15) / (ProgUpadku - 0.15), 0, 1));
            MnoznikChodu *= 1 - 0.5 * sz;
            if (TrzymaSieStojac) MnoznikChodu = Math.Min(MnoznikChodu, ChodTrzymajac) * (Bok > ProgUpadku ? 0.5 : 1);
            oczyCel = ObnizenieMaxG * Math.Clamp((Pion - 2.0) / 1.5, 0, 1);
        }
        else
        {
            MnoznikChodu = 0;
            // ślizg po podłodze: boczne g ponad tarcie przyspiesza, tarcie hamuje
            double pionN = Math.Max(Pion, 0);
            double aBok = Jedn.G * poz, aTarcia = Jedn.G * Tarcie * pionN;
            VX += KierBokX * aBok * dt; VS += KierBokS * aBok * dt;
            double v = Math.Sqrt(VX * VX + VS * VS);
            if (v > 1e-9)
            {
                double nv = Math.Max(0, v - aTarcia * dt);
                nv = Math.Min(nv, 4.0);
                VX *= nv / v; VS *= nv / v;
            }
            bool spokojnie = Pion > 0.6 && Pion < 2.5 && Bok < 0.3 && v < 0.3;
            Spokoj = spokojnie && !Bezwladny ? Spokoj + dt : 0;
            double doWstania = ciezkoRanny ? WstawanieCiezko : Wstawanie;
            KrokLezenia(dt, doWstania, stopy ?? W3.Zero, stopy is null ? null : wn);
            oczyCel = Podnoszenie > 0 ? ObnizenieKleczacy : ObnizenieLezacy;
            if (Spokoj > doWstania) { S = Stan.Stoi; Spokoj = 0; VX = VS = 0; Wyprostowany(DoGlowy); }
            else if (wn != null && stopy is W3 sl && v > ZPodlogiW)
            {   // zjeżdża coraz szybciej (ostry przechył): turla się dalej i odbija od burty, zamiast sunąć jak worek
                S = Stan.Leci; Spokoj = 0; bezruch = ladowanie = 0;
                Srodek = sl + new W3(0, R + 0.02, 0); V = new W3(VX, 0, VS); VX = VS = 0;
                return (0, 0);
            }
        }
        // oczy: upadek szybko (0,25 s), wstawanie i przykucanie wolniej
        double tau = oczyCel > ObnizenieOczu ? 0.12 : 0.4;
        ObnizenieOczu += (oczyCel - ObnizenieOczu) * Math.Min(1, dt / tau);
        return (VX * dt, VS * dt);
    }

    /// <summary>Mijanie innych stojących (stopy inne, ten sam pokład): w ciasnym przejściu da się przecisnąć, ale wolno (0,35),
    /// a stojący w sobie rozsuwają się 0,3 m/s. Nikt nikogo nie blokuje na stałe — przejścia mają miejscami 0,41 m.</summary>
    public static (double Mnoznik, double VX, double VS) Mijanie(W3 ja, double ruchX, double ruchS, W3 inny)
    {
        const double Odstep = 0.45;
        double dx = ja.X - inny.X, ds = ja.Z - inny.Z, d = Math.Sqrt(dx * dx + ds * ds);
        if (Math.Abs(ja.Y - inny.Y) > 1.0 || d >= Odstep) return (1, 0, 0);
        if (d < 1e-3) { dx = 1; ds = 0; d = 1; }
        double w = 0.3 * (1 - d / Odstep);
        return (ruchX * dx + ruchS * ds < 0 ? 0.35 : 1, dx / d * w, ds / d * w);
    }

    /// <summary>Gra po ruchu z kolizjami: ściana zatrzymała przesunięcie — zgaś tę składową prędkości.</summary>
    public void Zatrzymane(bool x, bool s)
    {
        if (S == Stan.Upadl) Uraz(Math.Max(x ? Math.Abs(VX) : 0, s ? Math.Abs(VS) : 0));   // zjechał po podłodze na burtę, gródź albo mebel
        if (x) VX = 0; if (s) VS = 0;
    }

    void Uraz(double v) { if (v > ProgUrazu) OstatnieUderzenie = Math.Max(OstatnieUderzenie, v); }

    public void Reset() { S = Stan.Stoi; zsuwaDo = null; bezruch = ladowanie = 0; Pow = -1; NaPow = false; OczyNad = 0.12; OstatnieUderzenie = 0; VX = VS = 0; V = W3.Zero; TrzymaSieStojac = false; przeciazenieChwytu = podciaganie = 0; Spokoj = 0; ObnizenieOczu = 0; MnoznikChodu = 1; pierwszy = true; urazUpadku = Lomot = 0; Wyprostowany(DoGlowy); }

    // ---------------- etap 2: lot po wnętrzu ----------------
    public const double R = 0.30;            // promień kuli ciała, m
    public const double Odbicie = 0.25;
    public const double ProgUrazu = 3.0;     // m/s prędkości uderzenia (składowa normalna); do 2026-12-24 było 4,5
    public W3 Srodek;                        // środek kuli, układ modelu (x, h, s)
    public W3 V;                             // m/s względem kadłuba
    public double OstatnieUderzenie;         // m/s, największe od ostatniego odczytu (Gra zgłasza hostowi)
    public double MaxUderzenie;              // m/s, do testów
    public bool NaPodlodze;                  // w tej klatce oparty o podłogę
    double ladowanie, chlodzenie, bezruch;
    W3 kotwica;                              // gdzie ostatnio był, zanim utknął (drga ±2 cm na skosie poszycia)
    W3? zsuwaDo;                             // stopy, dokąd zsuwa się z mebla / zęzy
    const double Zsuwanie = 0.8;             // m/s (C): z mebla, z koi albo z zęzy na podłogę

    /// <summary>Podłoga zniknęła spod nóg (np. spadł z krawędzi pokładu): spada od miejsca, gdzie stał.</summary>
    public void Spadnij(W3 stopy)
    {
        S = Stan.Leci; Spokoj = 0; Srodek = stopy + new W3(0, R + 0.02, 0); Wyprostowany(DoGlowy);
        V = new W3(VX, 0, VS); VX = VS = 0; bezruch = ladowanie = 0; zsuwaDo = null;
    }

    /// <summary>Lot ciała: f, ω, ε jak w Odczuwana, cm = środek masy samolotu (układ modelu). Zwraca stopy (gdzie postawić
    /// gracza): pod kulą. Po wylądowaniu przechodzi w Upadl (dalej Krok).</summary>
    public W3 KrokLotu(double dt, W3 f, W3 om, W3 eps, W3 cm, Wnetrze wn)
    {
        if (Bezwladny) Chwyt = false;
        if (Chwyt && V.Dl < ZlapMaxV && wn.Uchwyt(Srodek.X, Srodek.Y, Srodek.Z, out var pk) <= Zasieg)
        {   // złapał się w locie
            PunktChwytu = pk; S = Stan.Trzyma; Pow = -1; NaPow = false; OczyNad = 0.12; V = W3.Zero; zsuwaDo = null; podciaganie = 0; przeciazenieChwytu = 0;
            return Stopy(wn);
        }
        if (Chwyt && V.Dl >= ZlapMaxV && wn.Uchwyt(Srodek.X, Srodek.Y, Srodek.Z, out _) <= Zasieg)
            V = V * (Math.Max(0, V.Dl - HamowanieChwytu * dt) / V.Dl);   // za szybko na chwyt: hamuje rękami o wręgi
        if (zsuwaDo is W3 cel)
        {
            G += (Odczuwana(f, om, eps, Srodek - cm) - G) * Math.Min(1, dt / TauG);
            Pion = -G.Y / Jedn.G;
            if (Pion < 0.5) zsuwaDo = null;   // znowu odrywa go od podłoża — leci dalej
            else
            {   // najpierw w bok (z zęzy także w górę), nad wolnym miejscem w dół
                double dx = cel.X - Srodek.X, ds = cel.Z - Srodek.Z, dy = cel.Y + R - Srodek.Y, odl = Math.Sqrt(dx * dx + ds * ds);
                double k = odl > Zsuwanie * dt ? Zsuwanie * dt / odl : 1;
                Srodek += new W3(dx * k, Math.Clamp(dy, odl < 0.02 ? -2 * dt : 0, Zsuwanie * dt), ds * k);
                if (odl > 0.02 || Math.Abs(dy) > 0.02) return Stopy(wn);
                zsuwaDo = null; S = Stan.Upadl; Spokoj = 0; VX = VS = 0; V = W3.Zero;
                return cel;
            }
        }
        int n = Math.Max(1, (int)Math.Ceiling(Math.Max(V.Dl * dt / 0.08, dt / (1.0 / 240))));
        double h = dt / n;
        bool podloga = false;
        for (int i = 0; i < n; i++)
        {
            var g = Odczuwana(f, om, eps, Srodek - cm);
            G += (g - G) * Math.Min(1, h / 0.03);
            var a = G - 2.0 * W3.Cross(om, V);
            V += a * h;
            if (V.Dl > 25) V = V * (25 / V.Dl);
            var przed = Srodek;
            Srodek += V * h;
            podparcie = W3.Zero;
            podloga |= Kolizje(wn, przed, h);
            KrokObrotu(h, G, eps, Srodek, przed, podparcie, wn);
        }
        Pion = -G.Y / Jedn.G;
        NaPodlodze = podloga;
        if (chlodzenie > 0) chlodzenie -= dt;
        if (lomotCisza > 0) lomotCisza -= dt;
        // ląduje: oparty o podłogę, ciągnie w dół, wolno; tak samo zaklinowany w zęzie albo między meblami (stoi w miejscu
        // bez podłogi pod sobą — do 2026-12-21 zostawał tak na zawsze za s 15 pokładu głównego)
        if (Pion <= 0.5 || (Srodek - kotwica).Dl > 0.08) { kotwica = Srodek; bezruch = 0; } else bezruch += dt;
        ladowanie = Pion > 0.5 && (podloga && V.Dl < 1.0 || bezruch > 0.3) ? ladowanie + dt : 0;
        double oczyCel = ObnizenieLezacy;
        ObnizenieOczu += (oczyCel - ObnizenieOczu) * Math.Min(1, dt / 0.12);
        var stopy = Stopy(wn);
        if (ladowanie > 0.2)
        {
            // leży na koi, na stole albo w zęzie: zsuwa się na najbliższe wolne miejsce i dopiero tam wstaje
            var m = wn.WolneMiejsce(Srodek.X, Srodek.Y, Srodek.Z);
            if (m is W3 c && (Math.Sqrt((c.X - Srodek.X) * (c.X - Srodek.X) + (c.Z - Srodek.Z) * (c.Z - Srodek.Z)) > 0.15 || Srodek.Y - c.Y > R + 0.15))
            { zsuwaDo = c; V = W3.Zero; ladowanie = bezruch = 0; return stopy; }
            S = Stan.Upadl; Spokoj = 0; VX = V.X; VS = V.Z; V = W3.Zero; ladowanie = bezruch = 0; ObnizenieOczu = ObnizenieLezacy;
            if (m is W3 st) stopy = st;
        }
        return stopy;
    }

    /// <summary>Do której powierzchni dociąga: w stronę g, przy prawie zerowym g — najbliższa. Trzyma się poprzedniej, dopóki
    /// nowa nie jest wyraźnie lepsza (bez migotania na skosie). −1 = nic odpowiedniego w pobliżu.</summary>
    int WybierzPow(Wnetrze wn)
    {
        double g = G.Dl / Jedn.G, bw = -1e9; int best = -1;
        for (int i = 0; i < Osie.Length; i++)
        {
            double ciag = g > 1e-6 ? W3.Dot(G, Osie[i]) / (g * Jedn.G) : 0;
            if (g >= MinCiag && ciag < 0.5) continue;
            double d = wn.Odleglosc(Srodek, Osie[i], 3.0);
            if (d >= 3.0) continue;
            double w = g >= MinCiag ? ciag : -d;
            if (i == Pow) w += g >= MinCiag ? 0.15 : 1.0;
            if (i == 0 && g >= MinCiag) w -= 0.3;   // burta wygrywa z podłogą już od ~40° (ta sama granica co BokNaBurte)
            if (w > bw) { bw = w; best = i; }
        }
        return best;
    }

    /// <summary>Wiszący na rękach albo stojący na burcie / suficie (Stan.Trzyma): dociąga się do powierzchni Pow i chodzi po niej
    /// (ruch, m/s, układ modelu; składową prostopadłą pomija). Bez powierzchni w stronę g: „ręka za ręką”, dopóki ręce sięgają do czegoś. Puszczenie: przy podłodze i >0,6 g staje,
    /// inaczej leci. Zwraca stopy.</summary>
    public W3 KrokTrzymania(double dt, W3 f, W3 om, W3 eps, W3 cm, Wnetrze wn, W3 ruch, bool ciezkoRanny = false)
    {
        var g = Odczuwana(f, om, eps, Srodek - cm);
        G += (g - G) * Math.Min(1, dt / TauG);
        Pion = -G.Y / Jedn.G;
        if (Bezwladny) Chwyt = false;
        double? podl = wn.Podloga(Srodek.X, Srodek.Z, Srodek.Y - Wnetrze.Krok);
        double nadPodl = podl is double fl ? Srodek.Y - fl : 99;
        if (!NaPow) ObnizenieOczu += (ObnizenieLezacy - ObnizenieOczu) * Math.Min(1, dt / 0.3);
        if (!Chwyt)
        {   // puścił
            int powPrzed = Pow; bool stal = NaPow;
            Pow = -1; NaPow = false;
            if (!Bezwladny && Pion > 0.6 && nadPodl < NadPodlogaWstaje && MiejsceNaNogi(wn) is W3 mn) { S = Stan.Stoi; Spokoj = 0; return mn; }
            S = Stan.Leci; V = W3.Zero; ObrotOdPow(powPrzed, stal); return Stopy(wn);
        }
        int nowa = WybierzPow(wn);
        if (nowa != Pow) { Pow = nowa; NaPow = false; }
        vCiagu = NaPow ? 1 : Math.Min(Przyciaganie, vCiagu + PrzyspCiagu * dt);
        var n = Pow >= 0 ? Osie[Pow] : W3.Zero;
        // ile muszą utrzymać ręce: powierzchnia pod nogami przejmuje nacisk (i tarcie w bok), reszta na rękach
        double wymagane = G.Dl / Jedn.G;
        if (NaPow)
        {
            double nacisk = Math.Max(0, W3.Dot(G, n));
            var bok = G - n * W3.Dot(G, n);
            wymagane = Math.Sqrt(Math.Pow(Math.Max(0, bok.Dl - Tarcie * nacisk), 2) + Math.Pow(Math.Max(0, -W3.Dot(G, n)), 2)) / Jedn.G;
        }
        else if (nadPodl < R + 0.06 && G.Y < 0)
        {
            double poz = Math.Sqrt(G.X * G.X + G.Z * G.Z);
            wymagane = Math.Max(0, poz - Tarcie * -G.Y) / Jedn.G;
        }
        przeciazenieChwytu = wymagane > SilaChwytu ? przeciazenieChwytu + dt : 0;
        if (przeciazenieChwytu > 0.25) { ObrotOdPow(Pow, NaPow); S = Stan.Leci; V = W3.Zero; NaPow = false; Wyrwania++; przeciazenieChwytu = 0; return Stopy(wn); }
        if (Pow >= 0)
        {
            var krok = (ruch - n * W3.Dot(ruch, n)) * dt;
            bool wDrzwiach = false;
            if (Math.Abs(krok.Z) > Math.Max(Math.Abs(krok.X), Math.Abs(krok.Y)) && Math.Abs(krok.Z) > 1e-9
                && wn.DrzwiPrzy(Srodek, Math.Sign(krok.Z)) is W3 dr)
            {   // gródź: przeciąga się w bok do drzwi i dopiero przez nie; w drzwiach nic nie dociąga do burty
                wDrzwiach = true;
                var bok = new W3(dr.X - Srodek.X, dr.Y - Srodek.Y, 0);
                double mk = Math.Max(Math.Abs(krok.Z), 0.3 * dt);
                if (bok.Dl > 0.005) krok = new W3(0, 0, Math.Abs(dr.Z - Srodek.Z) > R + 0.1 ? krok.Z : 0) + bok * Math.Min(1, mk / bok.Dl);
            }
            var przed = Srodek;
            if (krok.Dl > 1e-9)
            {
                Srodek += krok; V = krok / dt; Kolizje(wn, przed, dt); V = W3.Zero;
            }
            double zrobione = krok.Dl > 1e-9 ? W3.Dot(Srodek - przed, krok) / (krok.Dl * krok.Dl) : 1;
            double d = wn.Odleglosc(Srodek, n, 3.0);
            if (wDrzwiach) { }
            else if ((wspina = zrobione < 0.75 ? 0.15 : Math.Max(0, wspina - dt)) > 0)
            {   // mebel na drodze: wspina się na niego (najwyżej ok. 1 m), nie na drugą stronę kadłuba
                var p2 = Srodek;
                double wys = R + (Pow == 0 ? 0.5 : 1.0);   // nad podłogą niżej: przed ślepą grodzią i tak ma wstać
                if (d < wys) { Srodek -= n * (0.8 * dt); V = -n; Kolizje(wn, p2, dt); V = W3.Zero; }
                else if (d > wys + 0.05) { Srodek += n * (1.5 * dt); V = n * 1.5; Kolizje(wn, p2, dt); V = W3.Zero; }
            }
            else if (d > R + 0.01)
            {
                var p2 = Srodek; double v = Math.Min(NaPow ? 1.5 : vCiagu, (d - R) / dt);
                Srodek += n * (v * dt); V = n * v; Kolizje(wn, p2, dt); V = W3.Zero;
            }
            d = wn.Odleglosc(Srodek, n, 3.0);
            NaPow = NaPow ? d < R + 1.1 : d < R + 0.06;   // nad meblem i w drzwiach dalej idzie, nie leci
            PunktChwytu = Srodek + n * Math.Min(d, R);
            // chód cięższy przy dużym g, jak na podłodze
            double na = Math.Max(0, W3.Dot(G, n)) / Jedn.G;
            MnoznikChodu = ChodTrzymajac * (na > 1.5 ? Math.Max(0.25, 1 - 0.75 * (na - 1.5) / 2.0) : 1);
        }
        else if (ruch.Dl > 1e-6)
        {   // ręka za ręką, wolniej
            var przed = Srodek;
            double v = Math.Min(1, 0.5 / ruch.Dl);
            V = ruch * v; Srodek += V * dt;
            Kolizje(wn, przed, dt);
            V = W3.Zero;
            if (wn.Uchwyt(Srodek.X, Srodek.Y, Srodek.Z, out var pk) <= Zasieg) PunktChwytu = pk; else Srodek = przed;   // dalej nie sięga
        }
        double oczy = NaPow ? Math.Clamp(Math.Min(OczyStojac - R, wn.Odleglosc(Srodek, -n, 2.0) - 0.15), 0.12, 2) : 0.12;
        OczyNad += (oczy - OczyNad) * Math.Min(1, dt / 0.25);
        if (NaPow) ObnizenieOczu += (Math.Max(0, 1.62 - R - OczyNad) - ObnizenieOczu) * Math.Min(1, dt / 0.15);
        // podłoga dociska — podciąga się i wstaje (dalej trzymając się)
        podl = wn.Podloga(Srodek.X, Srodek.Z, Srodek.Y - Wnetrze.Krok);
        nadPodl = podl is double fl2 ? Srodek.Y - fl2 : 99;
        double poziom = Math.Sqrt(G.X * G.X + G.Z * G.Z) / Jedn.G;
        podciaganie = Pion > 0.6 && poziom < BokNaPodloge * Pion && Pion < 2.5 && nadPodl < NadPodlogaWstaje ? podciaganie + dt : 0;
        if (podciaganie > (ciezkoRanny ? PodciaganieCiezko : Podciaganie) && MiejsceNaNogi(wn) is W3 ms)
        {
            S = Stan.Stoi; Spokoj = 0; podciaganie = 0; Pow = -1; NaPow = false; MnoznikChodu = ChodTrzymajac;
            return ms;
        }
        return Stopy(wn);
    }

    /// <summary>Wisząc na rękach: gdzie postawi nogi — wolne miejsce najwyżej pół kroku obok (nie w środku koi ani stołu).</summary>
    W3? MiejsceNaNogi(Wnetrze wn) => wn.WolneMiejsce(Srodek.X, Srodek.Y, Srodek.Z, 0.45);

    /// <summary>Stopy pod kulą: podłoga pod środkiem, a gdy jej nie ma (lot przy suficie nad otworem) — dół kuli.</summary>
    public W3 Stopy(Wnetrze wn)
    {
        double y = wn.Podloga(Srodek.X, Srodek.Z, Srodek.Y - Wnetrze.Krok) is double fl && Srodek.Y - fl < R + 0.1 ? fl : Srodek.Y - R;
        return new W3(Srodek.X, y, Srodek.Z);
    }

    /// <summary>Wypycha kulę z poszycia, podłóg, stropów, grodzi i mebli; odbija prędkość. True = oparta o podłogę.</summary>
    bool Kolizje(Wnetrze wn, W3 przed, double h)
    {
        var c = Srodek;
        bool podl = Zderz(wn, ref c, przed, R, n => Kontakt(n, h));
        Srodek = c;
        return podl;
    }

    /// <summary>Wypycha kulę o promieniu r (środek c, poprzednio przed) z poszycia, podłóg, stropów, grodzi i mebli;
    /// kontakt(n) dla każdej ścianki (n = normalna od ścianki). True = oparta o podłogę. Używa też ragdoll (Sim/RagdollZalogi.cs).</summary>
    public static bool Zderz(Wnetrze wn, ref W3 c, W3 przed, double r, Action<W3> kontakt)
    {
        bool podloga = false;
        double x = c.X, y = c.Y, s = c.Z;
        var (s0, s1) = wn.ZakresS;
        if (s1 > s0) s = Math.Clamp(s, s0 + 0.3, s1 - 0.3);
        // grodzie: przez nie tylko drzwiami (wysokość „stóp” 0,4 m pod środkiem)
        // (przód kuli: środek + r w stronę ruchu; cofamy po 1 cm aż przestanie przecinać gródź)
        if (Math.Abs(s - przed.Z) > 1e-9)
        {
            double dir = Math.Sign(s - przed.Z);
            if (!wn.Przejscie(x, przed.Z, s + dir * r, y - 0.4))
            {
                double sn = s;
                while (Math.Abs(sn - przed.Z) > 0.005 && !wn.Przejscie(x, przed.Z, sn + dir * r, y - 0.4)) sn -= dir * 0.01;
                s = Math.Abs(sn - przed.Z) > 0.005 ? sn : przed.Z;
                kontakt(new W3(0, 0, -dir));
            }
        }
        // podłoga pod środkiem i strop nad nim
        if (wn.Podloga(x, s, y - Wnetrze.Krok) is double fl && y - r < fl) { y = fl + r; kontakt(new W3(0, 1, 0)); podloga = true; }
        if (wn.Strop(x, s, y - 0.5) is double st && y + r > st) { y = st - r; kontakt(new W3(0, -1, 0)); }
        // poszycie: dach/sufit kabiny i zęza (przekrój zwęża się), potem burty
        for (int k = 0; k < 40 && wn.PolSzer(s, y + r) < Math.Abs(x) + 0.02; k++) { y -= 0.02; if (k == 0) kontakt(new W3(0, -1, 0)); }
        for (int k = 0; k < 40 && wn.PolSzer(s, y - r) < Math.Abs(x) + 0.02; k++) { y += 0.02; if (k == 0) kontakt(new W3(0, 1, 0)); }
        double lim = Math.Max(0, wn.PolSzer(s, y) - r);
        if (Math.Abs(x) > lim) { x = Math.Sign(x) * lim; kontakt(new W3(-Math.Sign(x == 0 ? c.X : x), 0, 0)); }
        // meble (prostopadłościany): najbliższy punkt pudła
        foreach (var p in wn.Przeszkody)
        {
            double cx = Math.Clamp(x, p[0], p[1]), cy = Math.Clamp(y, p[4], p[5]), cs = Math.Clamp(s, p[2], p[3]);
            double dx = x - cx, dy = y - cy, ds = s - cs, d2 = dx * dx + dy * dy + ds * ds;
            if (d2 >= r * r) continue;
            W3 nn;
            if (d2 > 1e-8) { double d = Math.Sqrt(d2); nn = new W3(dx / d, dy / d, ds / d); x = cx + nn.X * r; y = cy + nn.Y * r; s = cs + nn.Z * r; }
            else
            {   // środek w pudle: wyjście najkrótszą drogą
                double[] g = { x - p[0], p[1] - x, y - p[4], p[5] - y, s - p[2], p[3] - s };
                int m = 0; for (int j = 1; j < 6; j++) if (g[j] < g[m]) m = j;
                nn = m switch { 0 => new W3(-1, 0, 0), 1 => new W3(1, 0, 0), 2 => new W3(0, -1, 0), 3 => new W3(0, 1, 0), 4 => new W3(0, 0, -1), _ => new W3(0, 0, 1) };
                x += nn.X * (g[m] + r); y += nn.Y * (g[m] + r); s += nn.Z * (g[m] + r);
            }
            kontakt(nn);
            if (nn.Y > 0.7) podloga = true;
        }
        c = new W3(x, y, s);
        return podloga;
    }

    void Kontakt(W3 n, double h)
    {
        double vn = W3.Dot(V, n);
        if (vn >= 0) return;
        double uderz = -vn;
        Uderzyl(uderz, n);
        var vt = V - n * vn;
        // tarcie kulombowskie: zmiana prędkości stycznej ≤ μ · zmiana normalnej
        double dvn = (1 + (uderz > 0.5 ? Odbicie : 0)) * uderz;
        double vtl = vt.Dl, spadek = Math.Min(vtl, TarcieTurlania * Math.Max(dvn, -W3.Dot(G, n) * h));
        if (vtl > 1e-9) vt = vt * ((vtl - spadek) / vtl);
        V = vt + n * (uderz > 0.5 ? Odbicie * uderz : 0);
        Tocz(n, vt, uderz, h);
    }
}
