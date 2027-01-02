// Główny węzeł naszej gry (lot testowy): łączy symulację, świat, wygląd samolotu, graczy, sieć i HUD.
// Host liczy fizykę 120 Hz; klienci rysują interpolowane migawki. Gracz chodzi po kadłubie,
// siada w fotelu pilota klawiszem F (dopiero wtedy WASD/joystick sterują samolotem).
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class Gra : Node3D
{
    Samolot sim = null!;
    Geometria geo = null!;
    Swiat swiat = null!;
    Okrety okrety = null!;
    Wyspy wyspy = null!;
    Flary flary = null!;
    Strzelanie strz = null!;   // km strzelców: serie, smugi, łuski (Strzelanie.cs)
    WrogWizual wrog = null!;   // para myśliwców A6M (WrogWizual.cs, Sim/Mysliwiec.cs)
    W3 pozKlatki, vKlatki; Kw qKlatki = Kw.I;
    readonly Nawigacja nawig = new();
    MapaNawigatora mapa = null!;
    KartkaDepesz kartka = null!;   // spis depesz na kartce (M przy radiu)
    bool kartkaStart;
    // omówienie po misji (klawisz O): raport liczy host, rozsyła do wszystkich
    OmowienieEkran omow = null!;
    RaportMisji? raport;
    Misja? misjaRaportu; bool raportWyslany; byte[]? raportBajty; RaportMisji? raportHost;   // host: raport końcowy zamrożony przy wodowaniu
    float[]? nawDane; string nawKto = ""; int nawZiarno;
    int etapNawPoprz = -1; bool czekamRaport, raportDemo; double koniecMisjiTest; string omowStart = "";
    bool mapaStart;
    string zglTest = "";
    SamolotWizual wiz = null!;
    EfektyWyciekow efekty = null!;
    EfektyWydechu wydechy = null!;
    BryzgiWody bryzgi = null!;
    EfektyWalki walka = null!;
    UzbrojenieWizual uzbrWiz = null!;
    SwiatlaZewnetrzne swiatlaZewn = null!;
    Checklisty checklisty = null!;
    bool testTrafienia; double testTrafCzas; int testTrafNr;
    Siec siec = null!;
    InterkomGlosNode interkomGlos = null!;
    Hud hud = null!;
    Camera3D kamera = null!;
    SwiatloKabiny swiatloKabiny = null!;
    static readonly float[] GraniceKabiny = { SwiatloKabiny.Przedzialy[0].z0, SwiatloKabiny.Przedzialy[0].z1, SwiatloKabiny.Przedzialy[1].z1,
        SwiatloKabiny.Przedzialy[2].z1, SwiatloKabiny.Przedzialy[3].z1, SwiatloKabiny.Przedzialy[4].z1 };
    Node3D wnetrze = null!;    // węzeł w układzie modelu (do awatarów)
    readonly Dictionary<long, Node3D> awatary = new();
    readonly List<Kawalek> kawalki = new();
    readonly List<Kawalek> odlamki = new();
    Dzwiek dzwiek = null!;
    // kabina (od 2026-12-09): wspólny stan przełączników (host liczy instalacje), modele panelu i paneli bocznych
    readonly Systemy sys = new();
    Kokpit kokpit = null!;
    int celEl = -1, przeciagany = -1;
    float przeciaganyV;
    int wersjaWyslana = -1;
    double wyslanoKabine;
    readonly List<Komunikat> meldunki = new();   // Sim/Komunikaty.cs; na ekranie: Gra/PanelMeldunkow.cs
    bool zimny, hudTel, startZimny = true;
    float fovZrzutu;
    float zoomFov = 66f, fovAkt = 66f;   // przybliżenie z oczu (kółko myszy), środkowy przycisk = bez przybliżenia
    bool kursor;                          // w fotelu: widoczny kursor do klikania, z Altem swobodne rozglądanie
    Vector2 pozKursora;
    Vector2? myszTest;                    // zrzuty: --mysz=x,y udaje kursor w tym miejscu
    bool bezWolantu;
    readonly Dictionary<int, double> zmienioneLokalnie = new();
    readonly Dictionary<int, float> odHosta = new();     // klient: wartości hosta wstrzymane, póki gracz rusza elementem (wchodzą po 0,6 s)
    readonly Dictionary<int, float> doWyslania = new();
    double wyslanoElementy;
    StanWizualny ostatniStan;
    bool poprzNaWodzie;
    (int k, double m3)? wodaTest;
    string zniszcz = "", awarieStart = "";
    double wychylPokaz = 0;   // --wychyl=1: pełne wychylenie sterów, lotek i klap na zrzutach (tylko obraz)

    bool gra;             // rozgrywka trwa (po menu)
    bool pauza;
    bool kameraZewn;
    bool widok3;          // kamera z trzeciej osoby (V): za samolotem, podąża za jego kursem i pochyleniem
    float poscigYaw, poscigPitch = -0.12f, poscigOdl = 34f;   // odchylenie myszą od osi samolotu i odległość (kółko)
    Quaternion poscigQ = Quaternion.Identity; bool poscigStart = true;
    Node3D? mojAwatar, awatarTest;
    SpotLight3D? latarkaOczu;   // Gra/Latarka.cs: własna latarka przy kamerze
    Vector3? awatarTestPoz;
    float[]? ostatniaTel;
    W3 ostatniaPoz;
    double czekamNaHosta;
    bool siecStat;
    double testZerwij;   // próba: po tylu sekundach klient zrywa połączenie i wraca   // pozycja samolotu w świecie (host: fizyka, klient: interpolowana migawka)
    float orbitaYaw = 2.6f, orbitaPitch = -0.12f, orbitaOdl = 45f;
    readonly List<double[]> kameraSwiat = new(); int kameraSwiatNr;   // zrzuty: --kamera_swiat=x,y,z,kurs,pochylenie[;…] — ujęcia ze świata, pliki _1, _2…
    W3? orbitaCel;
    W3 poczatek;          // pływający początek układu świata
    W3 prevPoz; Kw prevQ = Kw.I;
    int licznik;
    double[] masy = { 46500, 48000, 56500 };   // AN 01-35EE-1, s. 1 i 44: normalna, najwyżej na wzburzoną wodę, najwyżej na gładką
    int indMasy;
    double[] morza = { 0.4, 1.0, 1.8 };
    int indMorza = 1;
    readonly Sterowanie mojeStery = new();
    double pomGpu, pomCpu; int pomN;
    int ziarnoPogody;   // zrzuty: --pogoda_ziarno=N (te same chmury przy porównaniach)   // zrzuty: pomiar czasu klatki
    string audytKlikow = "", zrzut = "", wyslijTest = ""; double czekaj = 3; bool startFotel; double czasGry;
    bool mojeSteryZainicjowane;

    // gracz lokalny (układ modelu: X w prawo, Y od stępki, Z od nosa do tyłu)
    readonly InfoGracza ja = new() { Poz = new Vector3(0, 2.3f, 4.6f), Yaw = 0 };
    // punkty oczu w fotelach; nadpisywane z modelu (ST_pilot, ST_copilot), jeśli je ma
    // 0 i 1 = piloci (stery lotu); dalej pozostałe stanowiska z modelu (SEAT_*, od M05.24): na razie tylko siadanie i widok
    public static readonly List<Vector3> Fotele = new() { new(-0.45f, 3.55f, 3.35f), new(0.45f, 3.55f, 3.35f) };
    public static readonly List<string> NazwyFoteli = new() { "pilot", "drugi pilot" };
    public static readonly List<float> KierFoteli = new() { 0, 0 };   // yaw kamery przy siadaniu (rad)
    public static readonly List<string> KluczeFoteli = new() { "pilot", "copilot" };   // nazwy SEAT_ z modelu
    static readonly Dictionary<string, string> NazwyStanowisk = new()
    {
        ["radio"] = "radiooperator", ["radar"] = "operator radaru", ["navigator"] = "nawigator", ["engineer"] = "mechanik",
        ["bombardier"] = "bombardier", ["waist_L"] = "strzelec burtowy L", ["waist_P"] = "strzelec burtowy P",
        ["turret_bow"] = "wieżyczka dziobowa", ["turret_dorsal"] = "wieżyczka grzbietowa", ["turret_tail"] = "wieżyczka ogonowa",
    };
    string startStanowisko = "";
    int rozkazTest = -1;
    const float Podloga = 2.3f, Oczy = 1.62f;
    Wnetrze wn = null!;   // podłogi i grodzie z modelu (od M05.23); bez nich stary korytarz na stałej wysokości

    public override void _Ready()
    {
        Misja.WymagajKotwicy = true;   // w grze misja kończy się zakotwiczeniem przy tenderze (testy symulacji: false)
        // atole Marshalla (Sim/Atole.cs): fizyka wody i dna u hosta i klientów, obraz w Wyspy.cs; misja od nowa — okręt omija atole
        if (!Atole.Wczytane && FileAccess.FileExists("res://assets/swiat/atole.bin")) Atole.Wczytaj(FileAccess.GetFileAsBytes("res://assets/swiat/atole.bin"));
        sys.Misja = new Misja(sys.Misja.Ziarno);
        Wejscie.Zarejestruj();
        geo = Geometria.Wczytaj(FileAccess.GetFileAsString("res://assets/samolot/PBM3D_geometria.json"));
        sim = new Samolot(geo, masy[indMasy]);
        wn = new Wnetrze(geo.Wnetrze);
        BazaWizual.ZrobCzlowieka = (n, rola) => { var a = ZrobAwatar(n); if (a.GetNodeOrNull("Nazwa") is { } np) np.Free(); a.GetNode<PostacModel>("Model").Siedzi(rola, false); return a; };
        PozaPrzygotuj();   // wyjście na skrzydło, pływanie, łowienie (GraPoza.cs)
        int iDrzwi = Kabina.I("WLAZ_53");
        wn.DrzwiZamkniete = () => sys.K.Poz(iDrzwi) == 0;   // drzwi z pokładu lotniczego na schodki do kuchni (stan wspólny, przez sieć)
        string[] st = { "pilot", "copilot" };
        for (int i = 0; i < 2; i++)
            if (geo.Stanowiska.TryGetValue(st[i], out var p)) Fotele[i] = new Vector3((float)p[0], (float)p[1], (float)p[2]);
        foreach (var (n, p) in geo.Siedziska)
        {
            if (n is "pilot" or "copilot" || p.Length < 3 || NazwyFoteli.Contains(NazwyStanowisk.GetValueOrDefault(n, n))) continue;
            // strzelcy burtowi stoją (punkt na podłodze), pochyleni do celownika km: oko 1,37 m nad podłogą (od M05.28)
            float oczyNad = n.StartsWith("waist") ? OczyStrzelcaBurty : 0.78f;
            Fotele.Add(new Vector3((float)p[0], (float)p[1] + oczyNad, (float)p[2]));
            NazwyFoteli.Add(NazwyStanowisk.GetValueOrDefault(n, n));
            KluczeFoteli.Add(n);
            KierFoteli.Add(p.Length > 3 ? -Mathf.DegToRad((float)p[3]) : 0);
        }
        sim.SkrzydloUrwane += s => siec.WyslijZdarzenie(Siec.ZdUrwanie, s);
        sim.PlywakOderwany += s => siec.WyslijZdarzenie(Siec.ZdPlywak, s);
        sim.CzescOderwana += (s, r) => siec.WyslijZdarzenie(Siec.ZdCzesc, s + 2 * r + 16 * sim.BrakiPrzed);

        swiat = new Swiat { Name = "Swiat" };
        AddChild(swiat);
        okrety = new Okrety { Name = "Okrety" };
        AddChild(okrety);
        wyspy = new Wyspy { Name = "Wyspy" };
        AddChild(wyspy);
        flary = new Flary { Name = "Flary" };
        AddChild(flary);
        swiat.UstawMaskeKadluba(geo.Wnetrze.Polszer);
        Czastki.Kotwica = new Node3D { Name = "KotwicaCzastek" };
        AddChild(Czastki.Kotwica);
        Czastki.Powietrze = new Node3D { Name = "Powietrze" };
        Czastki.Kotwica.AddChild(Czastki.Powietrze);
        wiz = new SamolotWizual { Name = "Samolot" };
        AddChild(wiz);
        wiz.Zbuduj(sim.SrodekMasyModelu, sim.XWezla, geo.Wezly);
        wnetrze = new Node3D { Name = "Wnetrze", Position = wiz.PrzesuniecieModelu };
        wiz.AddChild(wnetrze);
        // efekty w układzie MODELU (wnetrze), nie samolotu: węzeł samolotu ma początek w środku masy, model jest przesunięty
        // o −środek masy — wcześniej pożar silnika wisiał ~8 m za gondolą, nad skrzydłem przy kadłubie
        efekty = new EfektyWyciekow(geo) { Name = "Efekty", Wiz = wiz };
        wnetrze.AddChild(efekty);
        wydechy = new EfektyWydechu(geo) { Name = "Wydechy" };   // płomienie i dym z wydechów (EfektyWydechu.cs)
        wnetrze.AddChild(wydechy);
        bryzgi = new BryzgiWody(geo);   // bryzgi spod dziobu i redanu na rozbiegu (BryzgiWody.cs)
        kokpit = new Kokpit { Name = "Kokpit", CzescZLufami = wiz.CzescZLufami, WiezaWlaczona = g => sys.WiezaWlaczona(g) };
        wnetrze.AddChild(kokpit);
        kokpit.Zbuduj();
        wiz.PodepnijStery(kokpit);
        kokpit.AddChild(KartkaDepesz.NaStole());
        kokpit.AddChild(MapaNawigatora.NaStole(nawig, () => ostatniaTel));
        {
            var c = sim.SrodekMasyModelu;
            Vector3 V(W3 w) => new((float)(w.X + c.X), (float)(w.Y + c.Y), (float)(w.Z + c.Z));
            var zewn = new Node3D { Name = "AwarieZewn", Position = wiz.PrzesuniecieModelu };   // widoczne też z zewnątrz
            wiz.AddChild(zewn);
            kokpit.UstawSilniki(zewn, V(sim.PozSmigiel[0]), V(sim.PozSmigiel[1]));
        }
        if (wn.Jest)   // lampy sufitowe w przedziałach (KokpitLampyPrzedzialow.cs)
            kokpit.ZbudujLampyPrzedzialow(wnetrze);
        swiatloKabiny = new SwiatloKabiny { Name = "SwiatloKabiny" };   // światło odbite w przedziałach (sondy odbić)
        wnetrze.AddChild(swiatloKabiny);
        swiatloKabiny.Zbuduj(wnetrze, wiz.WnetrzeModelu);

        kamera = new Camera3D { Near = 0.05f, Far = 90000f, Fov = 70f, Current = true };
        AddChild(kamera);

        siec = new Siec { Name = "Siec" };
        AddChild(siec);
        interkomGlos = new InterkomGlosNode { Name = "InterkomGlos" };
        AddChild(interkomGlos);
        interkomGlos.Zbuduj(siec);
        siec.ZdarzenieOdebrane += NaZdarzenie;
        siec.PolecenieOdebrane += NaPolecenie;
        siec.LekOdebrany += LekHost;
        siec.Rozlaczono += st => { if (zrzut != "") { GD.Print($"ZRZUT {zrzut} rozlaczono status={st}"); GetTree().Quit(); } gra = false; poGrze = true; mapa.Otworz(false); kartka.Otworz(false); omow.Pokaz(false); raport = null; hud.ZamknijZgloszenie(); hud.PokazMenu(true, st); Input.MouseMode = Input.MouseModeEnum.Visible; };
        siec.KabinaZmieniona += (i, v) =>
        {
            sys.K.Ustaw(i, v);
            // odmowa (osłona zamknięta, blokada, zakres): klient widział przełącznik w nowym położeniu, aż do pełnego stanu co 3 s; host odsyła od razu prawdziwą wartość
            if (siec.JestHostem && Math.Abs(sys.K.W[i] - v) > 1e-3f && i is >= 0 and < 65536)
                siec.WyslijKabineZmiany(BitConverter.GetBytes((ushort)i).Concat(BitConverter.GetBytes(sys.K.W[i])).ToArray());
            // to samo, gdy bot przestawi element z powrotem przed najbliższą wysyłką (blokada wieżyczki): dla hosta nic się nie zmieniło, a klient ma swoją wartość
            if (siec.JestHostem) ruszone.Add(i);
        };
        RecePrzygotuj();
        siec.StanKabinyOdebrany += b =>
        {   // elementy, które ten gracz właśnie rusza, zostają lokalne (bez cofania dźwigni przez opóźnienie sieci)
            double teraz = Time.GetTicksMsec() / 1000.0;
            var moje = new List<(int, float)>();
            foreach (var (i, t) in zmienioneLokalnie) if (teraz - t < 0.6) moje.Add((i, sys.K.W[i]));
            sys.K.Rozpakuj(b);
            odHosta.Clear();
            foreach (var (i, v) in moje) { odHosta[i] = sys.K.W[i]; sys.K.W[i] = v; }
        };
        siec.MeldunekOdebrany += t =>
        {   // ATA (Sim/SystemyPulpit.cs): głos w słuchawkach pilotów — słyszą tylko piloci w fotelach
            if (t.StartsWith("ATA "))
            {
                if (MojFotel() is not (0 or 1)) return;
                dzwiek.GlosRadia(t[4..], 0.8f * Kabina.GlosnoscPilota(sys.K, MojFotel() == 0 ? "L" : "P"));   // głos w słuchawkach (Gra/GlosRadia.cs)
                t = "Słuchawki ATA, kanał " + t[4..];
            }
            else if (t.StartsWith("Baza: ")) { if (MojFotel() is 0 or 1) dzwiek.GlosRadia(t, 0.6f); }
            else if (GlosyRadia.Kwestie(t).Count > 0) { if (MojFotel() is 0 or 1) dzwiek.GlosRadia(t, 0.6f); }   // Dumbo, tender, wieża (front pogody)
            else dzwiek.GlosInterkom(t);   // meldunki załogi głosem (mechanik, strzelec, bombardier)
            if (GlosyRadia.Efekt(t) is { } efekt) dzwiek.Efekt(efekt);   // kotwica, ponton, tonięcie
            meldunki.Add(new(t, czasGry, !OdpowiedzDlaMnie(t))); if (meldunki.Count > MaksKomunikatow) meldunki.RemoveAt(0); dzwiek.Trzask(0.05f);
        };
        siec.ZmianyKabinyOdebrane += b =>
        {
            double teraz = Time.GetTicksMsec() / 1000.0;
            for (int o = 0; o + 6 <= b.Length; o += 6)
            {
                int i = BitConverter.ToUInt16(b, o);
                if (i >= sys.K.W.Length) continue;
                float v = BitConverter.ToSingle(b, o + 2);
                if (zmienioneLokalnie.TryGetValue(i, out var t) && teraz - t < 0.6) { odHosta[i] = v; continue; }
                odHosta.Remove(i);
                sys.K.W[i] = v;
            }
            sys.K.Wersja++;
        };
        siec.NowyGracz += () => wersjaWyslana = -1;

        dzwiek = new Dzwiek { Name = "Dzwiek" };
        wnetrze.AddChild(dzwiek);
        dzwiek.Zbuduj(geo);

        strz = new Strzelanie { Name = "Strzelanie" };
        AddChild(strz);
        strz.Zbuduj(wnetrze, geo);
        strz.JestOkret = p => okrety.Trafiony(p) || wyspy.Budynki.Flota.Trafiony(p);
        wrog = new WrogWizual { Name = "Wrog" };
        AddChild(wrog);
        wrog.Wpadl += p => { Rozbryzg(p, 1.6f); walka.Wpadl(p, poczatek); };
        wrog.Nadlatuja += () => dzwiek.Alarm();
        wiz.Szyby = new Szyby(wiz.WezelModelu, wnetrze);
        walka = new EfektyWalki { Name = "Walka", Wiz = wiz, Model = wnetrze };
        okrety.Obrona.Walka = walka;
        walka.Okrety = okrety; walka.Piana = swiat.DodajPianeWybuchu;
        AddChild(walka);
        uzbrWiz = new UzbrojenieWizual { Name = "Uzbrojenie", Model = wnetrze, Walka = walka, Brak = p => wiz.Brak(p) };   // torpedy, bomby, wybuchy
        AddChild(uzbrWiz);
        swiatlaZewn = new SwiatlaZewnetrzne { Name = "SwiatlaZewn" };   // światła pozycyjne, reflektory, rozpoznawcze
        wnetrze.AddChild(swiatlaZewn);
        checklisty = new Checklisty { Name = "Checklisty" };            // kropka: checklisty na podkładce
        AddChild(checklisty);
        walka.Swiat = strz.Odpryski;
        strz.TrafilNas += (p, v, r, pocz) => walka.TrafilNas(p, v, vKlatki, r, pocz);
        strz.TrafilismyWroga += walka.TrafilismyWroga;
        strz.OkretOstrzelany += p => { if (siec.JestHostem || siec.Gracze.Count <= 1) sys.OstrzalOkretu(p); };
        strz.Trafienie = (a, b, bron) =>
        {
            if (bron >= 100)   // ogień myśliwców: iskry na naszym samolocie (szkody liczy host w Systemy)
                return SystemyTrafiaNas(a, b);
            foreach (var l in wrog.Lustra) if (l.Przecina(a, b, out var wZero)) { strz.MiejsceTrafienia = wZero; strz.PredkoscTrafionego = l.Vw; break; }
            if (siec.JestHostem || siec.Gracze.Count <= 1)
            {
                bool zdalny = StrzelaZdalny(bron), trafil = sys.NaszPocisk(a, b, !zdalny);
                if (zdalny && trafil) trafienZdalnieUHosta++;
                return trafil;
            }
            for (int i = 0; i < wrog.Lustra.Length; i++)
                if (wrog.Lustra[i].Przecina(a, b, out var gdzie))
                {
                    if (strz.St.TryGetValue(Strzelanie.Bronie[bron], out var moj) && moj.Moja) { trafienLokalnie++; siec.WyslijTrafienie(bron, i, SamolotWizual.Wek(gdzie)); }
                    return true;
                }
            return false;
        };
        strz.Odrzut += wieza => wstrzas.Strzal(wieza);
        UstawDziurySieci();
        siec.TrafienieOdebrane += (bron, nr, g) => { sys.TrafienieStrzelca(nr, W(g)); trafienZdalnie++; };
        siec.NowyGracz += () =>   // zacięcia, puste skrzynki i trwające serie u dołączającego jak u reszty
        {
            foreach (var k in strz.St.Values) siec.WyslijOgien(Array.IndexOf(Strzelanie.Bronie, k.Klucz), k.Spust, k.Km.Pakuj());
        };
        siec.OgienOdebrany += (b, spust, stan) =>
        {
            if (b < 0 || b >= Strzelanie.Bronie.Length || !strz.St.TryGetValue(Strzelanie.Bronie[b], out var k) || k.Moja) return;
            k.Spust = spust;
            k.Km.Rozpakuj(stan);
        };

        hud = new Hud { Name = "Hud" };
        AddChild(ranyEkran);   // obraz rannego, pod napisami HUD
        AddChild(hud);
        hud.Apteczka.Uzyto += (kogo, co, czesc) => siec.WyslijLek(kogo, (int)co, czesc);
        hud.Apteczka.Zaczeto += s => { if (s is SrodekMed.Plaster or SrodekMed.OpatrunekMaly or SrodekMed.OpatrunekDuzy or SrodekMed.Opaska or SrodekMed.Masc) dzwiek.Efekt("apteczka_bandaz", 0.6); };
        PrzygotujPomiar();   // licznik wydajności i test (GraPomiar.cs)
        pulpitEkran = new PulpitEkran { Name = "PulpitEkran" };
        AddChild(pulpitEkran);
        pulpitEkran.Meldunek += m => { meldunki.Add((m, czasGry)); if (meldunki.Count > MaksKomunikatow) meldunki.RemoveAt(0); };
        hud.Zgloszenie += ZapiszZgloszenie;
        mapa = new MapaNawigatora { Name = "Mapa", N = nawig, WyslijKurs = a => siec.WyslijPolecenie(Siec.PolKurs, a), WyslijProsbe = a => siec.WyslijPolecenie(Siec.PolBot, a) };
        hud.ZadanieNawigatora = () => nawig.CoTeraz().Tekst;
        hud.AddChild(mapa);
        kartka = new KartkaDepesz { Name = "KartkaDepesz" };
        hud.AddChild(kartka);
        kartka.Wybrano += i => wybranaDepesza = i;
        kartka.Nadaj += NadajWybrana;
        kartka.Przerwij += () => siec.WyslijPolecenie(Siec.PolDepesza, -1);
        kartka.Dziennik = dziennikRadia;
        ZbudujAwarieWnetrza();   // GraNaprawa.cs: uszkodzenia na ścianach, ogień, przepalenia, naprawa z bliska
        hud.Start += Rozpocznij;
        BotyPrzygotuj();
        RozkazyPrzygotuj();
        EmocjePrzygotuj();
        hud.UstawStanowiska(KluczeFoteli.ToArray(), NazwyFoteli.ToArray());   // wybór stanowiska w menu
        hud.WyjdzDoMenu += WyjdzDoMenuGlownego;
        hud.OkretBlisko += () =>
        {
            if (siec.Gracze.Count > 1 && MojFotel() is not (0 or 1)) meldunki.Add(("Okręt do testu może wezwać tylko pilot albo drugi pilot (z fotela).", czasGry));
            else siec.WyslijPolecenie(Siec.PolOkretBlisko, 0);
        };
        hud.UrwijCzesc += () =>
        {
            if (siec.Gracze.Count > 1 && MojFotel() is not (0 or 1)) meldunki.Add(("Próbę urwania może zrobić tylko pilot albo drugi pilot (z fotela).", czasGry));
            else siec.WyslijPolecenie(Siec.PolUrwij, 0);
        };
        // ustawienia gracza (user://ustawienia.cfg): grafika, mysz, dźwięk — po zbudowaniu świata, kamery i szyn dźwięku
        Ustawienia.Wczytaj();
        Ustawienia.Zastosuj(this);
        float fovPoprz = zoomFov;
        Ustawienia.Zmienione += () => { if (Mathf.IsEqualApprox(zoomFov, fovPoprz)) zoomFov = Ustawienia.D.PoleWidzenia; fovPoprz = Ustawienia.D.PoleWidzenia; };
        zoomFov = fovAkt = fovPoprz = Ustawienia.D.PoleWidzenia;
        omow = new OmowienieEkran { Name = "Omowienie" };
        hud.AddChild(omow);
        siec.RaportOdebrany += b =>
        {
            var r = RaportMisji.Rozpakuj(b);
            if (r == null || bazaPoLocie && raport != null) return;
            bool nowyKoncowy = r.Koncowy && (raport == null || !raport.Koncowy || raport.Ziarno != r.Ziarno);
            raport = r; omow.R = r; if (nowyKoncowy) DopiszLot(r);
            if (nowyKoncowy && !czekamRaport && OmowiOficer(r)) Meldunek(OpisPowrotu(r));   // GraPowrot.cs: motorówka i omówienie w baraku
            else if (nowyKoncowy || czekamRaport) { mapa.Otworz(false); omow.Pokaz(true); }
            czekamRaport = false;
            omow.QueueRedraw();
        };
        siec.RaportProszony += id =>
        {
            if (raportWyslany && raportBajty != null) siec.WyslijRaport(raportBajty, id);
            else siec.WyslijRaport(BudujRaport().Pakuj(), id);
        };
        siec.NawigacjaOdebrana += (id, d) =>
        {   // wynik arkusza nawigatora: dopisać do raportu końcowego i rozesłać jeszcze raz
            nawDane = d; nawZiarno = sys.Misja.Ziarno;
            nawKto = siec.Gracze.TryGetValue(id, out var g) ? g.Nazwa : "nawigator";
            if (raportWyslany && raportHost != null)
            {
                raportHost.UstawNawigacje(nawKto, d[0], d[1], d[2], d[3], (int)d[4]);
                raportBajty = raportHost.Pakuj(); siec.WyslijRaport(raportBajty);
            }
        };
        siec.NowyGracz += () => { if (raportWyslany && raportBajty != null) siec.WyslijRaport(raportBajty); };

        sim.UstawNaWodzie(new W3(0, 0, 0), Sim.Pogoda.WiatrZ * Jedn.Deg); sim.ZakotwiczPrzedLotem();   // dziobem pod wiatr pasatowy
        prevPoz = sim.Poz; prevQ = sim.Q;
        sys.PoUstawieniu(sim, false);
        // misja zaczyna się z zimnego samolotu (wszystko wyłączone, załoga przeklikuje rozruch); --start=gotowy = silniki pracują
        foreach (var a in OS.GetCmdlineUserArgs()) if (a == "--start=gotowy") startZimny = false;
        if (startZimny) sys.ZimnyCiemny(sim);

        // uruchomienie z wiersza poleceń: --solo, --host, --polacz=ADRES, --nazwa=IMIE
        foreach (var a in OS.GetCmdlineUserArgs())
        {
            if (a.StartsWith("--nazwa=")) siec.NazwaLokalna = a[8..];
        }
        foreach (var a in OS.GetCmdlineUserArgs())
        {
            // tryb zrzutów (do sprawdzania wyglądu bez okna): --zrzut=plik.png --czekaj=s --kamera=zewn --start=powietrze --orbita=yaw,pitch,odl
            FlagaRzutu(a);   // GraRzutProba.cs
            if (a.StartsWith("--zrzut=")) zrzut = a[8..];
            else if (a.StartsWith("--ujecia=")) WczytajUjecia(a[9..]);   // zrzuty: wiele stanowisk w jednym uruchomieniu (GraUjecia.cs)
            else if (a == "--pauza") pauzaZrzut = true;
            else if (a == "--okret_blisko") okretBliskoZrzut = true;   // jak przycisk w menu pauzy, po 2 s
            else if (a == "--siec-stat") siecStat = true;
            else if (a.StartsWith("--test-zerwij=")) testZerwij = double.Parse(a[14..], System.Globalization.CultureInfo.InvariantCulture);
            else if (a.StartsWith("--siec-bufor=")) siec.StalyBufor = double.Parse(a[13..], System.Globalization.CultureInfo.InvariantCulture) / 1000;
            else if (a.StartsWith("--siec-opoznienie=")) { var p = a[18..].Split(','); siec.SymOpoznienie = double.Parse(p[0], System.Globalization.CultureInfo.InvariantCulture) / 1000; if (p.Length > 1) siec.SymRozrzut = double.Parse(p[1], System.Globalization.CultureInfo.InvariantCulture) / 1000; }
            else if (a.StartsWith("--zgloszenie=")) zglTest = a[13..];   // próba zapisu zgłoszenia (F12) bez klawiatury
            else if (a.StartsWith("--koniec_misji")) koniecMisjiTest = a.Length > 15 ? double.Parse(a[15..], System.Globalization.CultureInfo.InvariantCulture) : 4;   // próby sieci: host kończy misję po N s (raport końcowy)
            else if (a.StartsWith("--omowienie")) omowStart = a == "--omowienie=demo" ? "demo" : "teraz";   // zrzuty: ekran omówienia
            else if (a.StartsWith("--kartka")) { kartkaStart = true; if (a == "--kartka=demo") { Dziennik(null, "NAD", "NBZ DE VP2 QTE? K"); Dziennik(null, "ODB", "VP2 DE NBZ R QTE 245 NM 38 K"); Dziennik(null, "OBCA", "obca telegrafia (kana) — okręt nadaje; namierz ramą DZ (B)"); Dziennik(null, "DZ", "namiar OKRĘT 062°/242°"); Dziennik(null, "RDR", "kontakt radarowy: okręt 095° rzecz., 14.7 Mm (od dziobu 009°)"); Dziennik(null, "NAD", "NBZ DE VP2 CONTACT ENEMY SHIP K"); Dziennik(null, "ODB", "VP2 DE NBZ R CONTACT RECEIVED RETURN TO BASE K"); } }   // zrzuty: spis depesz otwarty
            else if (a.StartsWith("--mapa_widok=")) { var p = a[13..].Split(','); MapaNawigatora.ZrzutWidok = new Vector3(float.Parse(p[0], System.Globalization.CultureInfo.InvariantCulture), float.Parse(p[1], System.Globalization.CultureInfo.InvariantCulture), float.Parse(p[2], System.Globalization.CultureInfo.InvariantCulture)); }   // zrzuty: wysokość widoku arkusza, środek x, z [km]
            else if (a.StartsWith("--mapa")) { mapaStart = true; if (a == "--mapa=demo") { nawig.Trasa.Add(new Vector2(20000, -30000)); nawig.Trasa.Add(new Vector2(60000, -20000)); nawig.Zliczona = new Vector2(20000, -30000); nawig.DodajNamiar(62, 2, true, 27900); nawig.Zliczona = new Vector2(45000, -25000); nawig.DodajNamiar(28, 2, false, 28260); nawig.DodajKontakt(95, 14.7f, 28280); nawig.Zliczona = Vector2.Zero; nawig.DodajNamiar(245, 0, true, 28300); } }   // zrzuty: arkusz nawigatora otwarty
            else if (a.StartsWith("--audyt-klikow=")) audytKlikow = a[15..];
            else if (a.StartsWith("--audyt-siegania=")) audytSiegania = a[17..];
            else if (a == "--log-rece") logRece = true;
            else if (a.StartsWith("--siega=")) siegaTest = a[8..];
            else if (a == "--stary-klik") Kokpit.KlikWBryle = Kokpit.PoprawionyZapas = false;
            else if (a == "--stary-zapas") Kokpit.PoprawionyZapas = false;
            else if (a.StartsWith("--czekaj=")) czekaj = double.Parse(a[9..], System.Globalization.CultureInfo.InvariantCulture);
            else if (a == "--kamera=zewn") kameraZewn = true;
            else if (a == "--kamera=wrog") { kameraZewn = true; kameraWrog = true; }   // zrzuty: orbita wokół pierwszego myśliwca
            else if (a == "--kamera=3os") widok3 = true;
            else if (a.StartsWith("--orbita="))
            {
                var p = a[9..].Split(',');
                orbitaYaw = float.Parse(p[0], System.Globalization.CultureInfo.InvariantCulture);
                orbitaPitch = float.Parse(p[1], System.Globalization.CultureInfo.InvariantCulture);
                orbitaOdl = float.Parse(p[2], System.Globalization.CultureInfo.InvariantCulture);
            }
            else if (a.StartsWith("--kamera_swiat="))
                foreach (var uj in a[15..].Split(';')) kameraSwiat.Add(uj.Split(',').Select(t => double.Parse(t, System.Globalization.CultureInfo.InvariantCulture)).ToArray());
            else if (a.StartsWith("--orbita_cel="))   // zrzuty: środek orbity w punkcie modelu x,y,z (np. wylot wydechu), zamiast środka masy
            {
                var p = a[13..].Split(',');
                orbitaCel = new W3(double.Parse(p[0], System.Globalization.CultureInfo.InvariantCulture), double.Parse(p[1], System.Globalization.CultureInfo.InvariantCulture), double.Parse(p[2], System.Globalization.CultureInfo.InvariantCulture));
            }
            else if (a.StartsWith("--patrz=")) { var p = a[8..].Split(','); ja.Yaw = float.Parse(p[0], System.Globalization.CultureInfo.InvariantCulture); ja.Pitch = float.Parse(p[1], System.Globalization.CultureInfo.InvariantCulture); }
            else if (a.StartsWith("--przechyl=")) przechylTest = double.Parse(a[11..], System.Globalization.CultureInfo.InvariantCulture);   // zrzuty: lot z zadanym przechyleniem (stopnie)
            else if (a == "--fotel") startFotel = true;
            else if (a == "--pomiar_wyjdz") pomiarWyjdz = true;   // test wydajności, potem zamknięcie gry (GraPomiar.cs)
            else if (a == "--bez-drgan") { Ustawienia.BezDrgan = true; Drgania.Sila = 0; }
            else if (a == "--rozgrzany") { sys.RadarGrzanie = 1; sys.Go9Grzanie = 1; }   // zrzuty: lampy radaru i GO-9 od razu ciepłe
            else if (a.StartsWith("--stanowisko=")) { startStanowisko = a[13..]; startFotel = true; }   // np. turret_dorsal (zrzuty)
            else if (a.StartsWith("--awatar_test=")) { var p = a[14..].Split(','); awatarTestPoz = new Vector3(float.Parse(p[0], System.Globalization.CultureInfo.InvariantCulture), float.Parse(p[1], System.Globalization.CultureInfo.InvariantCulture), float.Parse(p[2], System.Globalization.CultureInfo.InvariantCulture)); }   // zrzuty: stojąca postać innego gracza w tym miejscu
            else if (a.StartsWith("--poz=")) { var p = a[6..].Split(','); ja.Poz = new Vector3(float.Parse(p[0], System.Globalization.CultureInfo.InvariantCulture), float.Parse(p[1], System.Globalization.CultureInfo.InvariantCulture), float.Parse(p[2], System.Globalization.CultureInfo.InvariantCulture)); }   // gracz: x, wysokość stóp, stacja (zrzuty wnętrza)
            else if (a == "--baza") bazaFlaga = true;   // początek w baraku odpraw (GraBaza.cs)
            else if (a.StartsWith("--baza_siad=")) { siadProba = a[12..]; bazaFlaga = true; }   // próba siadania i kartki wiatru (GraWnetrza.cs)
            else if (a.StartsWith("--baza_ujecia=")) { bazaUjecia = a[14..]; bazaFlaga = true; }   // zrzuty z bazy
            else if (a.StartsWith("--powrot_proba")) powrotProba = a.EndsWith("=dumbo") ? "dumbo" : "rejs";   // próba końca misji bez okna (GraPowrot.cs)
            else if (a == "--baza_po_locie") bazaPoLocie = raportDemo = true;
            else if (a == "--rejs_powrot") rejsUjPowrot = true;   // --rejs_ujecia w drodze powrotnej
            else if (a == "--rejs_proba") { rejsProba = true; bazaFlaga = true; }   // próba całego rejsu bez okna (GraRejs.cs)
            else if (a.StartsWith("--rejs_ujecia=")) { rejsUjecia = a[14..]; bazaFlaga = true; }   // zrzuty z rejsu motorówką (GraRejs.cs)
            else if (a.StartsWith("--tonie_ujecia=")) tonUjecia = a[15..];
            else if (a.StartsWith("--tonie_proba=")) tonProba = a[14..];
            else if (a.StartsWith("--poza=")) pozaTest = a[7..];   // zrzuty: gracz na skrzydle / w wodzie (GraPoza.cs)
            else if (a.StartsWith("--wychyl=")) wychylPokaz = double.Parse(a[9..], System.Globalization.CultureInfo.InvariantCulture);
            else if (a == "--bez_hud") hudTel = false;
            else if (a == "--dane_lotu") hudTel = true;   // blok danych lotu od startu (jak F10)
            else if (a.StartsWith("--alarmy=")) alarmyTest = a[9..].Split(',');   // zrzuty: wymuszone alarmy (GraAlarmy.cs)
            else if (a.StartsWith("--meldunki=")) meldunkiTest = a[11..].Split('|');   // zrzuty: komunikaty jak od załogi
            else if (a == "--ogien") ogienTest = true;
            else if (a.StartsWith("--kuchnia=")) kuchniaTest = int.Parse(a[10..]);   // zrzuty: 1 = gorące garnki i żar, 2 kawa, 3 gulasz, 4 czekolada w ręku (KuchniaGra.cs)
            else if (a.StartsWith("--nastroj=")) nastrojTest = int.Parse(a[10..]);   // zrzuty: nastrój botów (Emocje.cs)
            else if (a.StartsWith("--pacjent=")) pacjenciTest.Add(a[10..]);   // zrzuty: ranny członek załogi (Rany.cs)
            else if (a == "--apteczka" || a.StartsWith("--apteczka=")) { apteczkaTest = true; apteczkaZrzut = a.Length > 11 ? a[11..] : ""; }
            else if (a.StartsWith("--moje_rany=")) mojeRanyTest = a[12..];
            else if (a == "--wrog_pali") wrogPaliTest = true;   // zrzuty: pierwszy Zero zapala się po 4 s walki
            else if (a.StartsWith("--dziury=")) dziuryTest = int.Parse(a[9..]);   // zrzuty: tyle trafień (L burta, góra skrzydeł) po 0,5 s
            else if (a == "--test-trafienia") testTrafienia = true;   // zrzuty: co 0,25 s trafienie w kadłub/skrzydło (co trzecie 20 mm)
            else if (a.StartsWith("--wrog=")) Systemy.WrogWymuszony = double.Parse(a[7..], System.Globalization.CultureInfo.InvariantCulture);   // myśliwce po s sekundach lotu
            else if (a.StartsWith("--wrog_odl=")) Systemy.WrogOdleglosc = double.Parse(a[11..], System.Globalization.CultureInfo.InvariantCulture);   // zrzuty/próby: strzelec trzyma spust od 2 s
            else if (a == "--czysty") hud.Czysty = true;   // czysty ekran od startu (jak klawisz N)
            else if (a.StartsWith("--kal=")) Kokpit.Kalibracja = float.Parse(a[6..], System.Globalization.CultureInfo.InvariantCulture);
            else if (a.StartsWith("--drzwi_bomb=")) SamolotWizual.DrzwiPokaz = float.Parse(a[13..], System.Globalization.CultureInfo.InvariantCulture);   // zrzuty: drzwi komór 0..1
            else if (a == "--bez_wolantu") bezWolantu = true;
            else if (a.StartsWith("--zniszcz=")) zniszcz = a[10..];   // pokaz destrukcji: skrzydlo, plywak, pogiecie (do zrzutów)
            else if (a.StartsWith("--woda=")) { var p = a[7..].Split(':'); wodaTest = (int.Parse(p[0]), double.Parse(p[1], System.Globalization.CultureInfo.InvariantCulture)); }   // zrzuty: --woda=przedział:m³
            else if (a.StartsWith("--awaria=")) awarieStart = a[9..];   // awarie na start (do zrzutów i testów), np. PozarKadluba:2 (miejsce),PrzeciekKadluba
            else if (a == "--start=powietrze") { startZimny = false; sim.UstawWPowietrzu(new W3(0, 1500 * Jedn.Ft, 0), Sim.Pogoda.WiatrZ * Jedn.Deg, 140); prevPoz = sim.Poz; prevQ = sim.Q; sys.Gotowy(sim, true); }
            else if (a == "--zimny") zimny = true;
            else if (a == "--start=chmura") { startZimny = false; startChmura = true; }   // zrzuty: lot w środku najbliższej grubej chmury
            else if (a.StartsWith("--pogoda_ziarno=")) ziarnoPogody = int.Parse(a[16..]);
            else if (a == "--bez_oceanu") swiat.BezOceanu();   // pomiar kosztu oceanu
            else if (a.StartsWith("--kilwater=")) swiat.DemoKilwaterV = double.Parse(a[11..], System.Globalization.CultureInfo.InvariantCulture);   // zrzuty: kilwater rozbiegu z prędkością [m/s]
            else if (a.StartsWith("--rozbieg=")) rozbiegKt = double.Parse(a[10..], System.Globalization.CultureInfo.InvariantCulture);   // zrzuty/próby: rozbieg od tej prędkości [kt] (GraRozbieg.cs); z --start=gotowy
            else if (a.StartsWith("--mokro=")) { var p = a[8..].Split(','); sys.Mokro = double.Parse(p[0], System.Globalization.CultureInfo.InvariantCulture); if (p.Length > 1) sys.Szron = double.Parse(p[1], System.Globalization.CultureInfo.InvariantCulture); }   // zrzuty: woda (i szron) na szybach od startu
            else if (a.StartsWith("--zmiana_pogody=")) Misja.ZmianaPogodyPo = double.Parse(a[16..], System.Globalization.CultureInfo.InvariantCulture);   // s misji do frontu
            else if (a.StartsWith("--pogoda=")) pogodaStart = int.Parse(a[9..]);   // 0 pogodnie, 1 zachmurzenie, 2 szkwały, 3 burza, −1 losowo
            else if (a == "--lornetka") lornetkaZrzut = true;   // zrzuty: lornetka przy oczach (GraLornetka.cs)
            else if (a.StartsWith("--latarka=")) ja.Latarka = byte.Parse(a[10..]);   // zrzuty: 1 czerwona, 2 biała (Gra/Latarka.cs)
            else if (a.StartsWith("--pora=")) { var p = a[7..].Split(':'); poraGodz = int.Parse(p[0]) + (p.Length > 1 ? int.Parse(p[1]) / 60.0 : 0); }   // np. --pora=18:10
            else if (a.StartsWith("--przy_celu="))   // zrzuty/próby: w powietrzu, N km na zachód od okrętu z misji, kursem na niego
            {
                double km = double.Parse(a[12..], System.Globalization.CultureInfo.InvariantCulture);
                startZimny = false; sim.UstawWPowietrzu(new W3(sys.Misja.CelX - km * 1000, 1500 * Jedn.Ft, sys.Misja.CelZ), 90 * Jedn.Deg, 140); prevPoz = sim.Poz; prevQ = sim.Q; sys.Gotowy(sim, true);
            }
            else if (a.StartsWith("--rozkazy=")) { var p = a[10..].Split(','); rozkazyZrzutOn = true; rozkazyZrzut = int.Parse(p[0]); if (p.Length > 2) rozkazyZrzutKursor = new(int.Parse(p[1]), int.Parse(p[2])); }   // zrzuty: kartka rozkazów otwarta na roli [z kursorem]
            else if (a.StartsWith("--rozkaz=")) rozkazTest = int.Parse(a[9..]);   // zrzuty: rozkaz o tym numerze po 3 s gry (odpowiedź na ekranie)
            else if (a.StartsWith("--wstan=")) wstanTest = double.Parse(a[8..], System.Globalization.CultureInfo.InvariantCulture);
            else if (a.StartsWith("--usiadz=")) usiadzTest = double.Parse(a[9..], System.Globalization.CultureInfo.InvariantCulture);
            else if (a == "--rozkaz_ataku") sys.Misja.ProbaRozkazu();   // zrzuty/próby: po --przy_celu, od razu etap ataku na okręt
            else if (a.StartsWith("--drazek=")) { var p = a[9..].Split(','); drazekTest = new Vector2(float.Parse(p[0], System.Globalization.CultureInfo.InvariantCulture), float.Parse(p[1], System.Globalization.CultureInfo.InvariantCulture)); }
            else if (a.StartsWith("--mysz=")) { var p = a[7..].Split(','); myszTest = new Vector2(float.Parse(p[0], System.Globalization.CultureInfo.InvariantCulture), float.Parse(p[1], System.Globalization.CultureInfo.InvariantCulture)); }
            else if (a.StartsWith("--wyslij=")) wyslijTest = a[9..];   // próba sieci (klient): --wyslij=ID:wartość,...
            else if (a.StartsWith("--fov=")) fovZrzutu = float.Parse(a[6..], System.Globalization.CultureInfo.InvariantCulture);   // zimny start: silniki stoją
            else if (a.StartsWith("--kabina="))   // zrzuty: --kabina=ID:wartość,ID:wartość
                foreach (var kv in a[9..].Split(','))
                {
                    var p = kv.Split(':');
                    if (Kabina.Jest(p[0])) sys.K.Ustaw(Kabina.I(p[0]), float.Parse(p[1], System.Globalization.CultureInfo.InvariantCulture));
                }
        }
        FlagiProby(); WczytajUjeciaWalki();   // próby sieci (SiecProba.cs)
        foreach (var a in OS.GetCmdlineUserArgs())
        {
            if (a == "--solo") Rozpocznij(0, "");
            else if (a == "--host") Rozpocznij(1, "");
            else if (a.StartsWith("--polacz=")) Rozpocznij(2, a[9..]);
        }
        if (pomiarWyjdz || Array.IndexOf(OS.GetCmdlineUserArgs(), "--pomiar") >= 0) StartPomiaru();   // test wydajności z wiersza poleceń
        foreach (var a in OS.GetCmdlineUserArgs())   // zrzuty: --ustawienia=0|1|2 otwiera okno ustawień na zakładce
            if (a.StartsWith("--ustawienia")) hud.OtworzUstawienia(a.Length > 13 ? int.Parse(a[13..]) : 0);
    }

    void Rozpocznij(int tryb, string adres)
    {
        siec.PrzerwijPonawianie();
        Error e = Error.Ok;
        if (tryb == 0) siec.Solo();
        else if (tryb == 1) e = siec.Hostuj();
        else e = siec.Polacz(adres);
        if (e != Error.Ok) { hud.PokazMenu(true, siec.Status); return; }
        gra = true;
        string wybrane = hud.WybraneStanowisko;   // menu: własne stanowisko od razu (flaga --stanowisko= ma pierwszeństwo)
        if (wybrane != "" && startStanowisko == "") { startStanowisko = wybrane; startFotel = true; }
        BazaStart(!OS.GetCmdlineUserArgs().Any(a => a is "--solo" or "--host" || a.StartsWith("--polacz=")));   // GraBaza.cs: odprawa na lądzie albo od razu samolot
        if (siec.JestHostem) UstawPogodeIPore();
        if (siec.JestHostem && poGrze) NowyLotZMenu();
        if (zimny && siec.JestHostem) sys.ZimnyStart(sim);
        hud.PokazMenu(false, siec.Status);
        Input.MouseMode = Input.MouseModeEnum.Captured;
    }

    bool poGrze;   // gracz wyszedł z lotu do menu głównego: następna misja od bazy
    void WyjdzDoMenuGlownego()
    {
        siec.Zamknij();
        PozaReset();
        gra = false; poGrze = true; startFotel = false; startStanowisko = "";
        mapa.Otworz(false); kartka.Otworz(false); omow.Pokaz(false); raport = null; hud.ZamknijZgloszenie();
        hud.PokazMenu(true, "Wróciłeś do menu głównego.");
        Input.MouseMode = Input.MouseModeEnum.Visible;
    }

    /// <summary>Nowa misja po powrocie z lotu do menu: nowy sektor, samolot przy bazie na wodzie, jak po zakończonej misji (F2).</summary>
    void NowyLotZMenu()
    {
        poGrze = false;
        sys.Misja = new Misja(System.Environment.TickCount); sys.Ponton.Reset();
        sim.UstawNaWodzie(startSamolotu, Sim.Pogoda.WiatrZ * Jedn.Deg); sim.ZakotwiczPrzedLotem();
        if (startZimny) { sys.PoUstawieniu(sim, false); sys.ZimnyCiemny(sim); } else sys.Gotowy(sim, false);
        Reset();
    }

    // ---------------- pogoda i pora dnia (Sim/Pogoda.cs, Gra/SwiatPogoda.cs) ----------------
    bool startChmura;

    /// <summary>Zrzuty (--start=chmura): samolot w locie w najgęstszym miejscu pola pogody w promieniu 8 km, 250 m nad podstawą.</summary>
    void UstawWChmurze()
    {
        double naj = -1, nx = 0, nz = 0;
        for (double x = -8000; x <= 8000; x += 250)
            for (double z = -8000; z <= 8000; z += 250)
                if (Sim.Pogoda.Gestosc(x, z, 0) is var g && g > naj) { naj = g; nx = x; nz = z; }
        sim.UstawWPowietrzu(new W3(nx, Sim.Pogoda.Podstawa + 250, nz), Sim.Pogoda.WiatrZ * Jedn.Deg, 140);
        prevPoz = sim.Poz; prevQ = sim.Q; sys.Gotowy(sim, true);
    }

    int poraStart = -2, pogodaStart = -2;   // −2 = z menu, −1 = losowo; --pora=, --pogoda= nadpisują
    double poraGodz = -1;

    /// <summary>Host na starcie: układ pogody (z menu albo flagi), zegar misji, wiatr, morze, samolot dziobem pod wiatr.</summary>
    void UstawPogodeIPore()
    {
        var los = new Random(System.Environment.TickCount);
        int pg = pogodaStart >= -1 ? pogodaStart : hud.WybranaPogoda;
        if (pg < 0) pg = los.NextDouble() switch { < 0.40 => 0, < 0.70 => 1, < 0.90 => 2, _ => 3 };   // styczeń: najczęściej pasat
        Sim.Pogoda.Ustaw((RodzajPogody)Math.Clamp(pg, 0, 3), ziarnoPogody > 0 ? ziarnoPogody : los.Next(1, 1 << 23));
        if (startChmura) UstawWChmurze();
        double godz = poraGodz >= 0 ? poraGodz : -1;
        if (godz < 0)
        {
            int pr = poraStart >= -1 ? poraStart : hud.WybranaPora;
            godz = pr >= 0 && pr < Sim.Pogoda.PoryGodz.Length ? Sim.Pogoda.PoryGodz[pr] : 4.5 + los.NextDouble() * 18;
        }
        sys.Zegar = godz * 3600;
        Sim.Pogoda.UstawZegar(sys.Zegar);
        sys.KartkaWiatru = new WiatrDnia.Kartka((int)((godz + 24 - 3) % 24 * 60), Sim.Pogoda.Cel);   // (zgadnięte) prognoza na odprawę sprzed 3 h
        sim.Wiatr.ZKierunku = Sim.Pogoda.WiatrZ; sim.Wiatr.PredkoscKt = Sim.Pogoda.WiatrKt; sim.Wiatr.Turbulencja = Sim.Pogoda.Turb;
        Ocean.UstawStan(Sim.Pogoda.Morze);
        indMorza = 0;
        if (sim.NaWodzie) { sim.UstawNaWodzie(new W3(sim.Poz.X, 0, sim.Poz.Z), Sim.Pogoda.WiatrZ * Jedn.Deg); sim.ZakotwiczPrzedLotem(); prevPoz = sim.Poz; prevQ = sim.Q; }
        GD.Print($"POGODA {Sim.Pogoda.NazwyKrotkie[(int)Sim.Pogoda.Rodzaj]} ziarno={Sim.Pogoda.Ziarno} godz={godz:F2} wiatr={Sim.Pogoda.WiatrZ:000}/{Sim.Pogoda.WiatrKt:F0}");
    }

    /// <summary>Host: płynna zmiana pogody w locie (front z misji) — wiatr i morze idą za parametrami.</summary>
    double morzePogody = -1;
    void PogodaPrzejscie(double dt)
    {
        bool zmiana = Sim.Pogoda.WTrakcieZmiany;
        if (!Sim.Pogoda.UstawZegar(sys.Zegar) && !zmiana) return;
        Sim.Pogoda.Krok(dt, sim.Poz.X, sim.Poz.Z);
        sim.Wiatr.ZKierunku = Sim.Pogoda.WiatrZ; sim.Wiatr.PredkoscKt = Sim.Pogoda.WiatrKt; sim.Wiatr.Turbulencja = Sim.Pogoda.Turb;
        // morze co 2 % wysokości fali: każda zmiana przelicza fale i ich uniformy, a skoku 1–2 cm nie widać
        if (zmiana && (Math.Abs(Sim.Pogoda.Morze - morzePogody) > 0.02 || !Sim.Pogoda.WTrakcieZmiany)) Ocean.UstawStan(morzePogody = Sim.Pogoda.Morze);
    }

    /// <summary>Klient: pogoda od hosta (układ, ziarno i postęp zmiany w telemetrii); wiatr do lokalnej fizyki tylko dla porządku.</summary>
    void PogodaZTelemetrii(float[] t, W3 poz)
    {
        int k = Math.Max(0, (int)t[Tel.Pogoda]);
        RodzajPogody R(int i) => (RodzajPogody)Math.Clamp(i, 0, 3);
        Sim.Pogoda.Synchronizuj(R(k / 100), R(k / 10 % 10), R(k % 10), t[Tel.PogodaPostep], (int)t[Tel.PogodaZiarno], t[Tel.PogodaFront], poz.X, poz.Z);
        Sim.Pogoda.UstawZegar(t[Tel.Zegar]);
        sim.Wiatr.ZKierunku = Sim.Pogoda.WiatrZ; sim.Wiatr.PredkoscKt = Sim.Pogoda.WiatrKt; sim.Wiatr.Turbulencja = Sim.Pogoda.Turb;
    }

    // ---------------- fizyka (host) ----------------
    public override void _PhysicsProcess(double delta)
    {
        if (!gra) return;
        licznik++;
        bool siedze = MojFotel() is 0 or 1;   // stery lotu tylko z foteli pilotów
        if (siedze)
        {
            if (!mojeSteryZainicjowane) { mojeStery.Kopiuj(siec.JestHostem ? sim.Ster : SteryZTelemetrii()); mojeSteryZainicjowane = true; }
            if (!hud.Pisze && Sprawny()) Wejscie.CzytajStery(mojeStery, delta, ostatniaTel is { } tIas && tIas.Length >= Tel.Ile ? tIas[Tel.Ias] : 0);
            if (!hud.MenuWidoczne) Wejscie.Dzwignie(sys.K, delta, UstawElement, i => siec.WyslijPolecenie(Siec.PolRozruch, i));
            if (siec.JestHostem || licznik % 2 == 0) siec.WyslijStery(MojFotel(), mojeStery);
        }
        else mojeSteryZainicjowane = false;

        ja.Postawa = NaZewnatrz && rybaT > 0 ? PozaSamolotem.KodRyba : NaZewnatrz ? zew!.Kod(wed.WWodzie || wed.E == Wedkowanie.Etap.Leci) : postawa.Kod;
        ja.Srodek = V3(NaZewnatrz ? rybaT > 0 ? new W3(rybaNr, rybaKg, 0) : WSwiecie ? zew!.Swiat : RamaKlatki().Model(wed.Haczyk) : PrzyKmBurtowym() ? pas.Wychylenie : postawa.Srodek); ja.Obnizenie = zew is { Siedzi: >= 0 } ? zew.Siedzi : WSwiecie ? (float)zew!.Wypelnienie : (float)postawa.ObnizenieOczu + KucObn;   // kucanie idzie do innych w tym samym polu co przykucnięcie od g
        if (siec.JestHostem && siec.Gracze.TryGetValue(siec.MojeId, out var mojeInfo))
        { mojeInfo.Poz = ja.Poz; (mojeInfo.Yaw, mojeInfo.Pitch) = WzrokStrzelca; mojeInfo.Postawa = ja.Postawa; mojeInfo.Srodek = ja.Srodek; mojeInfo.Obnizenie = ja.Obnizenie; mojeInfo.Latarka = ja.Latarka; }
        if (siec.JestHostem)
        {
            siec.ZlozStery(sim.Ster);
            prevPoz = sim.Poz; prevQ = sim.Q;
            sys.MechanikAI = !CzlowiekPrzyMechaniku() && !Zajety(KluczeFoteli.IndexOf("engineer"));   // mechanik-bot nieprzytomny, zabity albo w drodze do tratwy: nikt nie pilnuje silników
            TratwaHost();       // kto siedzi w tratwie, opuszczenie tonącego samolotu (Gra/GraTratwa.cs)
            BotyHost(delta);   // boty na wolnych stanowiskach (Gra/Boty.cs, Sim/BotyZalogi.cs)
            if (!pauza) { RozbiegProba(delta); sys.Krok(delta, sim); sim.Krok(delta); if (przechylTest is double pt) { sim.Q.Katy(out double kursT, out _, out _); sim.Q = Kw.ZKatow(kursT, 0, pt * Jedn.Deg); sim.Om = W3.Zero; } PogodaPrzejscie(delta); ZdrowieHost(delta); }
            DziuryHost();
            AmunicjaHost(); KuchniaHost(delta);
            foreach (var m in sys.Meldunki) siec.WyslijMeldunek(m);
            sys.Meldunki.Clear();
            if (sys.Misja != misjaRaportu) { misjaRaportu = sys.Misja; raportWyslany = false; raportBajty = null; }
            if (!raportWyslany && sys.Misja.Etap == EtapMisji.Koniec)
            {   // misja zakończona: raport końcowy do całej załogi (nawigator dośle swój wynik, wtedy raport idzie jeszcze raz)
                raportWyslany = true;
                raportHost = BudujRaport();
                raportBajty = raportHost.Pakuj();
                siec.WyslijRaport(raportBajty);
            }
            double teraz = Time.GetTicksMsec() / 1000.0;
            if (sys.K.Wersja != wersjaWyslana && teraz - wyslanoKabine > 0.05) WyslijKabineHost(teraz);
            if (licznik % 4 == 0) siec.WyslijMigawke(sim, Telemetria());
            if (licznik % 6 == 0) siec.WyslijPozy();
        }
        if (licznik % 6 == 0) siec.WyslijPoze(ja, WzrokStrzelca.Yaw, WzrokStrzelca.Pitch);
        NaprawaLokalna((float)delta);
        AmunicjaLokalna(); KuchniaLokalna(); ApteczkaLokalna(); KocLokalny(); KrokDonoszenia(); KrokPomocy(); KrokKocaProby();
        if (doWyslania.Count > 0 && Time.GetTicksMsec() / 1000.0 - wyslanoElementy > 0.05) WyslijElementy();
    }

    // ---------------- wieżyczki i km burtowe (od M05.28): lufy idą za wzrokiem strzelca, w granicach kątów ----------------
    // (az min, az max, el min, el max, az złożenia, prędkość rad/s); az 0 = przód (ogon: tył), + w lewo; kąty z Navy Turret Manual;
    // prędkość tylko dla km burtowych, wieżyczki rusza napęd z rozpędem (Sim/NapedWiezy.cs)
    static readonly Dictionary<string, (float AzMin, float AzMax, float ElMin, float ElMax, float AzStop, float Pred)> Granice = new()
    {
        ["BOW"] = (-1.379f, 1.379f, -0.576f, 1.518f, 0, 1.0f),           // Martin 250SH: ±79°, −33…+87°
        ["DORSAL"] = (-1e9f, 1e9f, -0.349f, 1.396f, Mathf.Pi, 1.0f),     // 250CH-1: 360°, −20…+80°, złożona lufami do tyłu
        ["TAIL"] = (-1.309f, 1.309f, -0.785f, 1.134f, 0, 1.0f),          // 250CH-2: ±75°, −45…+65°
        ["WAIST_L"] = (Mathf.Pi / 2 - StanowiskaBurtowe.MaxAz, Mathf.Pi / 2 + StanowiskaBurtowe.MaxAz, -StanowiskaBurtowe.MaxEl, StanowiskaBurtowe.MaxEl, 0, 3.0f),   // przez właz lewy: 28…152° w lewo od przodu
        ["WAIST_P"] = (-Mathf.Pi / 2 - StanowiskaBurtowe.MaxAz, -Mathf.Pi / 2 + StanowiskaBurtowe.MaxAz, -StanowiskaBurtowe.MaxEl, StanowiskaBurtowe.MaxEl, 0, 3.0f),
    };
    /// <summary>Najniższe podniesienie przy tym azymucie: lufy dziobowej omijają poszycie nosa.</summary>
    static float ElMin(string g, float az) => g == "BOW" ? Mathf.Max(Granice[g].ElMin, (float)NapedWiezy.DolDziobowej(az)) : Granice[g].ElMin;
    static readonly Dictionary<string, string> BronStanowiska = new()
        { ["turret_bow"] = "BOW", ["turret_dorsal"] = "DORSAL", ["turret_tail"] = "TAIL", ["waist_L"] = "WAIST_L", ["waist_P"] = "WAIST_P" };
    /// <summary>Numer km (Strzelanie.Bronie) na stanowisku; −1 = stanowisko bez broni albo stoi.</summary>
    public static int BronFotela(int fotel) => fotel >= 0 && fotel < KluczeFoteli.Count && BronStanowiska.TryGetValue(KluczeFoteli[fotel], out var b) ? Array.IndexOf(Strzelanie.Bronie, b) : -1;
    /// <summary>Host: z tego km strzela gracz na innym komputerze (sam zgłasza trafienia, Siec.WyslijTrafienie).</summary>
    bool StrzelaZdalny(int bron)
    {
        foreach (var g in siec.Gracze.Values) if (g.Id != siec.MojeId && BronFotela(g.Fotel) == bron) return true;
        return false;
    }
    readonly Dictionary<string, (float Az, float El)> katBroni = new();
    readonly Dictionary<string, (NapedWiezy N, DzwiekWiezy D)> napedy = new();   // wieżyczki
    float wlazL, wlazP;
    const float CzasWlazu = 1.4f;                           // s, składanie dwóch skrzydeł (zgadnięte)
    static readonly float[] azBurty = new float[2];         // azymut km burtowych (lewy, prawy): strzelec stoi za uchwytami
    readonly WstrzasStrzelca wstrzas = new();

    void AktualizujBron(float dt)
    {
        // kto stoi przy której broni: ja albo inny gracz (jego wzrok przychodzi w pozach, ~10 razy/s)
        var strzelcy = new Dictionary<string, (float Yaw, float Pitch, bool Ja)>();
        foreach (var gr_ in siec.Gracze.Values)
            if (gr_.Fotel >= 0 && gr_.Fotel < KluczeFoteli.Count && BronStanowiska.TryGetValue(KluczeFoteli[gr_.Fotel], out var b_))
                strzelcy[b_] = gr_.Id == siec.MojeId ? (WzrokStrzelca.Yaw, WzrokStrzelca.Pitch, true) : (gr_.Yaw, gr_.Pitch, false);
        foreach (var (f_, bot) in siec.Boty)   // boty strzelców: wzrok = kierunek lufy; liczy je host (u niego km „mój”)
            if (bot.Fotel == f_ && bot.Sprawny && !bot.Spoczynek && f_ < KluczeFoteli.Count && BronStanowiska.TryGetValue(KluczeFoteli[f_], out var bb) && !strzelcy.ContainsKey(bb))
                strzelcy[bb] = (bot.Yaw, bot.Pitch, siec.JestHostem);
        foreach (var (g, gr) in Granice)
        {
            if (!wiz.MaBron(g)) continue;
            var (az, el) = katBroni.GetValueOrDefault(g, (gr.AzStop, 0f));
            float azC = gr.AzStop, elC = 0;
            bool burta = g.StartsWith("WAIST");
            bool lewy = g == "WAIST_L";
            float wlaz = lewy ? wlazL : wlazP;
            bool zasilana = sys.WiezaNapedzana(g);                     // bez prądu, pompy albo z blokadą wieżyczka stoi
            if (zasilana && strzelcy.TryGetValue(g, out var wzrok))
            {
                var d = new Basis(Vector3.Up, wzrok.Yaw) * new Basis(Vector3.Right, wzrok.Pitch) * Vector3.Forward;
                azC = g == "TAIL" ? Mathf.Atan2(d.X, d.Z) : Mathf.Atan2(-d.X, -d.Z);
                elC = Mathf.Asin(Mathf.Clamp(d.Y, -1, 1));
                if (gr.AzMin > -100) azC = Mathf.Clamp(azC, gr.AzMin, gr.AzMax);
                elC = Mathf.Clamp(elC, ElMin(g, azC), gr.ElMax);
                if (burta) (azC, elC) = OknoWlazu(azC, elC, lewy);
                if (burta && wlaz < 1) { azC = az; elC = el; }          // najpierw odsuń właz
                if (burta) wlaz = Mathf.Min(1, wlaz + dt / CzasWlazu);
            }
            else if (burta && (WlazDlaPlywaka(lewy) || sys.K.Poz(Kabina.I(lewy ? "WLAZ_BURTA_L" : "WLAZ_BURTA_P")) != 0)) wlaz = Mathf.Min(1, wlaz + dt / CzasWlazu);   // otwarty ręcznie (Sim/Wlazy.cs)
            else if (burta)
            {
                if (Mathf.Abs(az) < 0.05f && Mathf.Abs(el) < 0.05f) wlaz = Mathf.Max(0, wlaz - dt / CzasWlazu);   // złożony: zamknij właz
            }
            if (burta)
            {
                float krok = gr.Pred * dt;
                az += Mathf.Clamp(azC - az, -krok, krok);
                el += Mathf.Clamp(elC - el, -krok, krok);
            }
            else
            {
                if (!napedy.TryGetValue(g, out var np))
                    napedy[g] = np = (new NapedWiezy(az, el), new DzwiekWiezy(wnetrze, strz.St.TryGetValue(g, out var kmo) ? kmo.Os : Vector3.Zero, napedy.Count));
                np.N.Krok(dt, sys.PompaWiezy(g), strzelcy.TryGetValue(g, out var st_) && !(st_.Ja && ReceZdjete), azC, elC, gr.AzMin < -100, sys.K.Poz(Kabina.IWiezy(g, "BLOKADA")) == 0);
                if (strz.St.TryGetValue(g, out var kmw)) kokpit.KmyWiez[g] = kmw.Km;
                np.N.Ogranicz(gr.AzMin, gr.AzMax, ElMin(g, (float)np.N.Az), gr.ElMax);
                np.D.Krok(np.N, !KameraPoza);
                kokpit.CisnienieWiezy[g] = (float)np.N.Cisnienie;
                kokpit.SkretRekojesci[g] = new Vector2((float)(np.N.VAz / NapedWiezy.VMax), (float)(np.N.VEl / NapedWiezy.VMax));
                (az, el) = ((float)np.N.Az, (float)np.N.El);
            }
            katBroni[g] = (az, el);
            if (g == "DORSAL")
            {
                azGrzbietowej = az; WiezyczkaGrzbietowa.El = el;
                int fg = KluczeFoteli.IndexOf("turret_dorsal");   // także bot, który odpoczywa w fotelu
                kokpit.Grzbietowa = (siec.Gracze.Values.Any(p => p.Fotel == fg) || siec.Boty.Values.Any(p => p.Fotel == fg), strz.St.TryGetValue(g, out var kg) && kg.Spust);
            }
            if (g == "BOW") obrotDziobowej = new Basis(Vector3.Up, az) * new Basis(Vector3.Right, el);
            if (strz.St.TryGetValue(g, out var km))
            {
                km.Az = az; km.El = el;
                km.Gotowa = sys.SpustWiezy(g) && (!burta || wlaz >= 1 && Mathf.Abs(azC - az) < 0.25f && Mathf.Abs(elC - el) < 0.25f);
                km.Moja = strzelcy.TryGetValue(g, out var w_) && w_.Ja;
                if (!strzelcy.ContainsKey(g)) km.Spust = false;
                // odrzut: broń cofa się o 3 cm i wraca w 0,07 s, a łoże drży (tylko obraz; tor pocisku liczy Strzelanie z Az/El)
                float cof = km.Blysk < 0.07 ? 0.03f * (1 - (float)km.Blysk / 0.07f) : 0;
                var drz = km.Drzenie * Mathf.Exp(-(float)km.Blysk * 25);
                wiz.UstawBron(g, az + drz.X, el + drz.Y, cof);
            }
            else wiz.UstawBron(g, az, el);
            if (burta)
            {
                if (km != null && wiz.OsBurty(lewy) is { } os) km.Os = os;   // łoże się przesuwa: stąd lecą pociski i tu patrzy oko
                azBurty[lewy ? 0 : 1] = az;
                if (lewy) wlazL = wlaz; else wlazP = wlaz;
                wiz.UstawWlaz(lewy, wlaz);
            }
        }
    }

    // Właz burtowy PBM-3D: otwór 1,05 × 1,05 m. Lufa nie może wyjść przez poszycie: ±62° w poziomie i ±45° w pionie od
    // prostopadłej do burty, razem z przesuwem łoża także w narożnikach (granice i pomiar z modelu GPT).
    static (float Az, float El) OknoWlazu(float az, float el, bool lewy)
    {
        float srodek = lewy ? Mathf.Pi / 2 : -Mathf.Pi / 2;
        float h = Mathf.Clamp(Mathf.Wrap(az - srodek, -Mathf.Pi, Mathf.Pi), -StanowiskaBurtowe.MaxAz, StanowiskaBurtowe.MaxAz);
        return (srodek + h, Mathf.Clamp(el, -StanowiskaBurtowe.MaxEl, StanowiskaBurtowe.MaxEl));
    }

    bool SystemyTrafiaNas(W3 a, W3 b)
    {
        if (!Systemy.TrafiaNas(pozKlatki, qKlatki, sim.SrodekMasyModelu, a, b, out var g)) return false;
        strz.MiejsceTrafienia = NaPoszyciu(a, g + (b - a).Norm() * 1.5) ?? g;
        return true;
    }

    /// <summary>Gdzie odcinek a→b (świat) wchodzi w poszycie Marinera; null = mija siatkę. Tylko do efektów.</summary>
    W3? NaPoszyciu(W3 a, W3 b)
    {
        Vector3 M(W3 w) => SamolotWizual.Wek(qKlatki.OdwrocObroc(w - pozKlatki) + sim.SrodekMasyModelu);
        return wiz.PrzebicieLubSzyba(M(a), M(b), false, out var p, out _) ? pozKlatki + qKlatki.Obroc(new W3(p.X, p.Y, p.Z) - sim.SrodekMasyModelu) : null;
    }

    // ---- strzelec lokalny: spust (LPM), R — obsługa km; do innych idzie tylko zmiana spustu i stan skrzynki ----
    int dziuryTest;
    string bronPoprz = "";
    bool spustWyslany, ogienTest, kameraWrog, wrogPaliTest; double wrogPaliT; int stanWyslany = -1;
    void StrzelecLokalny()
    {
        string hudKm = "", moja = "";
        foreach (var (k, s) in strz.St)
        {
            if (!s.Moja || s.Bot) continue;
            moja = k;
            if (moja != bronPoprz) { bronPoprz = moja; spustWyslany = false; stanWyslany = -1; }   // nowe stanowisko: inni znają stan innego km
            bool mozna = !hud.MenuWidoczne && !hud.Pisze && !Zewnatrz && Input.MouseMode == Input.MouseModeEnum.Captured && Sprawny() && !lornetka;
            if (k.StartsWith("WAIST") && pas.WisiNaPasie) mozna = false;   // wisi na pasie: ręce puściły spust
            if (mozna && Input.IsActionJustPressed("km_obsluga")) ObslugaKm(k, s.Km);   // także z rękami zdjętymi z rękojeści
            if (ReceZdjete) mozna = false;   // puszczony czuwak: spust martwy (instrukcja s. 67)
            if (celujTest) CelujProba(s, vKlatki);
            s.Spust = celujTest && celujOgien || ogienTest && czasGry > 2 || mozna && Input.IsMouseButtonPressed(MouseButton.Left);
            int nr = Array.IndexOf(Strzelanie.Bronie, k);
            int stan = s.Km.Pakuj() / 10000;   // wysyłamy stan przy zmianie spustu albo stanu km (zacięcie, wymiana), nie co strzał
            if (s.Spust != spustWyslany || stan != stanWyslany) { siec.WyslijOgien(nr, s.Spust, s.Km.Pakuj()); spustWyslany = s.Spust; stanWyslany = stan; }
            string nazwa = k switch { "WAIST_L" => "km .50 lewy", "WAIST_P" => "km .50 prawy", "BOW" => "wieżyczka dziobowa 2 × .50",
                "DORSAL" => "wieżyczka grzbietowa 2 × .50", _ => "wieżyczka ogonowa 2 × .50" };
            string przeszkoda = sys.PrzeszkodaWiezy(k);
            string uw = Strzelanie.Wieza(k) && s.Km.TrzebaNapiac && przeszkoda == "" ? "" : ReceZdjete ? "  (ręce zdjęte z rękojeści)" : przeszkoda != "" ? $"  ({przeszkoda})" : s.Przerywacz ? "  (przerywacz: lufy na własny płatowiec)"
                : s.Gotowa ? "" : "  (otwieram właz / lufa w drodze)";
            hudKm = $"{nazwa}: {s.Km.Opis(ZaworSafe(k))}{uw}   LPM — ogień · R — obsługa{(Strzelanie.Wieza(k) ? " · Alt — przełączniki" : "")} · F — {(Strzelanie.Wieza(k) ? "wstań" : "odejdź")}";
        }
        bronPoprz = moja;
        hud.KmOpis = hudKm;
    }

    /// <summary>Gracz siedzi w fotelu mechanika albo stoi przy jego tablicy (wtedy mechanik komputerowy nie rusza przełączników).</summary>
    bool CzlowiekPrzyMechaniku()
    {
        int fm = KluczeFoteli.IndexOf("engineer");
        foreach (var g in siec.Gracze.Values)
        {
            if (!g.Sprawny) continue;   // nieprzytomny mechanik nie odcina paliwa — zastępuje go mechanik komputerowy
            if (fm >= 0 && g.Fotel == fm) return true;
            if (g.Fotel < 0 && Mathf.Abs(g.Poz.Y - 2.25f) < 0.4f && new Vector2(g.Poz.X - 0.5f, g.Poz.Z - 6.6f).Length() < 0.9f) return true;
        }
        if (siec.Gracze.Count == 0 && ja.Fotel < 0 && Mathf.Abs(ja.Poz.Y - 2.25f) < 0.4f && new Vector2(ja.Poz.X - 0.5f, ja.Poz.Z - 6.6f).Length() < 0.9f) return true;
        return false;
    }

    int radioKomNr;

    // ---- Morse przy stanowisku radia: klucz Spacją, lista depesz, podgląd nadawanego i odbieranego tekstu ----
    readonly MorseDekoder dekoderLokalny = new();
    int wrogNr = -1; string wrogTekst = "";
    int wybranaDepesza; double ciszaKlucza = 99, odbiorCzas = -1; bool kluczSpacja; string odbior = "";

    static float[] ParamOdp(float[] t) => t[Tel.RadioOdpP0..(Tel.RadioOdpP0 + RadioDepesze.IleParam)];

    void StanowiskoRadia(float[] t, bool przyRadiu, double dt)
    {
        int ik = Kabina.I("RADIO_KLUCZ");
        bool sterujeRadiem = przyRadiu && !hud.MenuWidoczne && !mapa.Visible && !Zewnatrz;
        if (sterujeRadiem)
        {
            bool spacja = Input.IsActionPressed("klucz");
            // ręczny klucz w czasie nadawania automatem: najpierw przerwij automat (inaczej dwa klucze mieszają znaki)
            if (spacja && !kluczSpacja && AutoNadaje(t)) siec.WyslijPolecenie(Siec.PolDepesza, -1);
            if (spacja != kluczSpacja) { kluczSpacja = spacja; UstawElement(ik, spacja ? 1 : 0); }
            int n = RadioDepesze.Lista.Count;
            if (Input.IsActionJustPressed("depesza_nast")) wybranaDepesza = (wybranaDepesza + 1) % n;
            if (Input.IsActionJustPressed("depesza_poprz")) wybranaDepesza = (wybranaDepesza + n - 1) % n;
            if (Input.IsActionJustPressed("depesza_nadaj")) NadajWybrana(wybranaDepesza);
            if (Input.IsActionJustPressed("depesza_stop")) siec.WyslijPolecenie(Siec.PolDepesza, -1);
            if (NamiarWcisniety()) siec.WyslijPolecenie(Siec.PolNamiar, 0);
        }
        else if (kluczSpacja) { kluczSpacja = false; UstawElement(ik, 0); }
        // co nadaję (lokalnie, z klucza w kabinie — też klucz automatyczny i klucz innego gracza)
        bool k = sys.K.Wl(ik);
        if (k && ciszaKlucza > 8) dekoderLokalny.Wyczysc();
        ciszaKlucza = k ? 0 : ciszaKlucza + dt;
        dekoderLokalny.Krok(k, dt);
        // dziennik radiowy: nadana depesza trafia do dziennika po 3 s ciszy klucza
        if (k) nadanoWDzienniku = false;
        else if (!nadanoWDzienniku && ciszaKlucza > 3)
        {
            nadanoWDzienniku = true;
            string nad = dekoderLokalny.Tekst.Trim();
            if (nad != "") Dziennik(t, "NAD", nad);
        }
        // co odbieram od bazy: litery pojawiają się, gdy skończy się znak, tylko gdy stację słychać w słuchawkach
        if (t.Length >= Tel.Ile && t[Tel.RadioOdpT] >= 0 && (int)t[Tel.RadioStacja] == 1 && t[Tel.RadioSygnal] > 0.05f)
        {
            string pelna = RadioDepesze.TekstOdpowiedzi((int)t[Tel.RadioOdpId], ParamOdp(t));
            odbior = Morse.Nadane(pelna, t[Tel.RadioOdpT]); odbiorCzas = 0;
            string klucz = pelna + "@" + (int)(t[Tel.Zegar] - t[Tel.RadioOdpT]);
            if (odbior.Trim() == pelna.Trim() && klucz != ostatniaOdpWDzienniku) { ostatniaOdpWDzienniku = klucz; Dziennik(t, "ODB", pelna); }
        }
        else if (t.Length >= Tel.Ile && t[Tel.WrogNadT] >= 0 && (int)t[Tel.RadioStacja] == Systemy.StacjaOkret && t[Tel.RadioSygnal] > 0.05f)
        {   // obca telegrafia: radiooperator zapisuje litery o tych samych kropkach i kreskach, reszta to „#” (kana)
            if ((int)t[Tel.WrogNr] != wrogNr) { wrogNr = (int)t[Tel.WrogNr]; wrogTekst = Wabun.Depesza(wrogNr); Dziennik(t, "OBCA", "obca telegrafia (kana) — okręt nadaje; namierz ramą DZ (B)"); }
            odbior = "obca telegrafia (kana?): " + Wabun.Odebrane(wrogTekst, t[Tel.WrogNadT], NadawanieOkretu.Kropka); odbiorCzas = 0;
        }
        else if (odbiorCzas >= 0) { odbiorCzas += dt; if (odbiorCzas > 25) { odbior = ""; odbiorCzas = -1; } }
        // lampy odbiorników (jak w Gra/DzwiekRadio.cs: ok. 15 s do pełnej czułości, stygną szybciej)
        bool odbZas = t.Length >= Tel.Ile && t[Tel.Napiecie] > 18 && sys.K.Wl(Kabina.I("FE_RADIO"))
                      && (sys.K.Wl(Kabina.I("DZ_ZAS")) || Array.Exists(Radio.Odbiorniki, r => sys.K.Poz(Kabina.I($"RAX_{r}_WL")) != 1));
        rozgrzOdb = Math.Clamp(rozgrzOdb + (odbZas ? dt / 15 : -dt / 6), 0, 1);
        if (!przyRadiu)
        {
            bool przyRadarze = PrzyStanowisku("radar", -0.72f, 4.95f);
            if (przyRadarze && NamiarWcisniety() && !hud.MenuWidoczne && !mapa.Visible && !Zewnatrz) siec.WyslijPolecenie(Siec.PolKontakt, 0);
            string radar = t.Length >= Tel.Ile && przyRadarze ? PanelRadaru(t) : "";
            hud.PokazRadio(radar);
            return;
        }
        static string Ogon(string s, int n) => s.Length <= n ? s : "…" + s[^n..];
        var d = RadioDepesze.Lista[wybranaDepesza];
        float ad = t.Length >= Tel.Ile ? t[Tel.AutoDepesza] : -1;
        string auto = ad >= 0
            ? $"KLUCZ AUTOMATYCZNY nadaje depeszę {(int)ad + 1}: {Radio.Pasek(ad - (int)ad)} {(ad - (int)ad) * 100:F0} %   (Backspace = przerwij)\n"
            : "";
        string tx = Ogon(dekoderLokalny.Tekst.TrimEnd() + (dekoderLokalny.Biezacy != "" ? " " + dekoderLokalny.Biezacy : ""), 56);
        hud.PokazRadio(PanelRadia(t) + auto + $"NADAJĘ (Spacja = klucz ręczny): {(tx == "" ? "—" : tx)}\n"
                     + $"ODBIÓR: {(odbior == "" ? "—" : Ogon(odbior, 64))}\n"
                     + "B = namiar z ramy DZ dla nawigatora (DZ na LOOP, rama w minimum)\n"
                     + (ostatniKontakt is { } kk ? $"KONTAKT Z RADARU {Godz(kk.Czas)}: namiar rzecz. {kk.Rzecz:000}°, {kk.Mm:F1} Mm — zamelduj bazie (CONTACT ENEMY SHIP)\n" : "")
                     + $"DEPESZA {wybranaDepesza + 1}/{RadioDepesze.Lista.Count} (PgUp/PgDn wybór, M = kartka):\n{d.Pelna}\n= {d.Opis}\n"
                     + (ad >= 0 ? "" : $"[Enter] = NADAJ depeszę {wybranaDepesza + 1} kluczem automatycznym"));
    }

    static bool AutoNadaje(float[]? t) => t != null && t.Length >= Tel.Ile && t[Tel.AutoDepesza] >= 0;

    /// <summary>Przycisk NADAJ (Enter albo klik na kartce): wybrana depesza idzie kluczem automatycznym.
    /// Brak gotowości GO-9 host zgłasza komunikatem radia (co włączyć).</summary>
    void NadajWybrana(int i)
    {
        wybranaDepesza = i;
        siec.WyslijPolecenie(Siec.PolDepesza, i);
    }

    double rozgrzOdb;
    // dziennik radiowy (każdy gracz u siebie; widać go na kartce depesz, M przy radiu)
    readonly List<string> dziennikRadia = new();
    bool nadanoWDzienniku = true; string ostatniaOdpWDzienniku = "";
    void Dziennik(float[]? t, string rodzaj, string tekst)
    {
        double z = t is { Length: > Tel.Zegar } ? t[Tel.Zegar] : 0;
        dziennikRadia.Add($"{Godz(z)} {rodzaj,-4} {tekst}");
        if (dziennikRadia.Count > 60) dziennikRadia.RemoveAt(0);
    }
    (float Rzecz, float Mm, int Wzgl, double Czas)? ostatniKontakt;   // ostatni kontakt przekazany przez radar (B)
    static string Godz(double s) { int m = (int)(s / 60) % 1440; return $"{m / 60:00}{m % 60:00}"; }

    /// <summary>Pokrętła strojenia odbiorników (RAX, DZ): dokładne (przekładnia), kółko = ok. 1 kHz.</summary>
    static bool StrojenieRadia(string id) => id is "DZ_STROJ" || (id.StartsWith("RAX_") || id.StartsWith("ARA")) && id.EndsWith("_STROJ");

    /// <summary>Wskaźniki radiooperatora: nagrzewanie lamp i siła sygnału w słuchawkach (z podpowiedzią strojenia w trybie nauki).</summary>
    string PanelRadia(float[] t)
    {
        if (t.Length < Tel.Ile) return "";
        var sb = new System.Text.StringBuilder();
        bool nauka = Ustawienia.D.TrybNauki;
        if (rozgrzOdb > 0.001 && rozgrzOdb < 0.995)
            sb.Append($"LAMPY ODBIORNIKÓW {Radio.Pasek(rozgrzOdb)} grzeją się, ok. {(1 - rozgrzOdb) * 15:F0} s — szum narasta\n");
        if (sys.K.Wl(Kabina.I("GO9_ZAS")) && t[Tel.Go9Grzanie] < 0.99f)
            sb.Append(t[Tel.Napiecie] > 18 && sys.K.Wl(Kabina.I("FE_RADIO")) && sys.K.Wl(Kabina.I("FE_SZ_NADAJNIK"))
                ? $"LAMPY GO-9 {Radio.Pasek(t[Tel.Go9Grzanie])} grzeją się, ok. {(1 - t[Tel.Go9Grzanie]) * 30:F0} s — wysokie napięcie dopiero potem\n"
                : "GO-9: brak zasilania (mechanik: RADIO POWER i MAIN BUS 11)\n");
        if (rozgrzOdb > 0.001)
        {
            int st = (int)t[Tel.RadioStacja];
            float syg = st >= 0 ? t[Tel.RadioSygnal] : 0;
            string kto = st >= 0 && st < Radio.Stacje.Length && syg > 0.05f ? $"{Radio.Stacje[st].Nazwa} {Radio.Stacje[st].Khz:F0} kHz" : "szum";
            sb.Append($"SYGNAŁ {Radio.Pasek(syg * (0.3 + 0.7 * rozgrzOdb))} {kto}");
            if (nauka && syg < 0.3)
            {   // podpowiedź: odbiornik na TEL B (słuchawki) — jak daleko do najbliższej stacji
                foreach (var (r, odb) in new[] { ("MEDIUM", 1), ("LOW", 0), ("HIGH", 2) })
                {
                    if (sys.K.Poz(Kabina.I($"RAX_{r}_WL")) == 1 || sys.K.Poz(Kabina.I($"RAX_{r}_TEL")) != 2) continue;
                    if (sys.K.Poz(Kabina.I($"RAX_{r}_GNIAZDO")) != 1) { sb.Append($"RAX {r}: wtyczka słuchawek wyjęta z gniazda PHONES — włóż ją (klik na gnieździe)\n"); continue; }
                    double f = Radio.Czestotliwosc(odb, sys.K.Poz(Kabina.I($"RAX_{r}_ZAKRES")), sys.K.Wart(Kabina.I($"RAX_{r}_STROJ")));
                    var (ns, df) = Radio.NajblizszaStacja(f);
                    if (ns < 0) continue;
                    if (r == "LOW" && sys.K.Poz(Kabina.I("RAX_LOW_WL")) == 2 && f is > 375 and < 525) { sb.Append($"   RAX L: {f:F0} kHz, szukasz obcej telegrafii"); break; }   // nasłuch wroga, nie radiolatarnia
                    var s0 = Radio.Stacje[ns];
                    string tryb = !s0.Ton && sys.K.Poz(Kabina.I($"RAX_{r}_WL")) != 2 ? " (ta stacja nadaje CW — przełącz na CW)" : "";
                    sb.Append(Math.Abs(df) < 80
                        ? $"   RAX {r[0]}: {f:F0} kHz, {s0.Znak} na {s0.Khz:F0} — {(df > 0 ? "niżej" : "wyżej")} o {Math.Abs(df):F1} kHz (kółko przy wciśniętym LPM){tryb}"
                        : $"   RAX {r[0]}: {f:F0} kHz — najbliżej {s0.Nazwa.ToLowerInvariant()} {s0.Khz:F0} kHz");
                    break;
                }
            }
            sb.Append('\n');
        }
        return sb.ToString();
    }

    /// <summary>Wskaźniki radarzysty: nagrzewanie lamp i dostrojenie odbiornika (pasek jak „magic eye” strojenia).</summary>
    string PanelRadaru(float[] t)
    {
        var sb = new System.Text.StringBuilder();
        bool zas = sys.K.Wl(Kabina.I("RADAR_ZAS"));
        bool prad = t[Tel.Napiecie] > 18 && sys.K.Wl(Kabina.I("FE_SZ_RADAR"));
        float grz = t[Tel.RadarGrzanie];
        if (zas && !prad) sb.Append("RADAR: brak zasilania (mechanik: MAIN BUS 5)\n");
        else if (zas && grz < 0.99f) sb.Append($"LAMPY RADARU {Radio.Pasek(grz)} grzeją się, ok. {(1 - grz) * 60:F0} s — ekran się rozjaśnia, OPERATE zadziała po nagrzaniu\n");
        else if (zas && !sys.K.Wl(Kabina.I("RADAR_NAD"))) sb.Append("RADAR nagrzany — STANDBY (przełącz na OPERATE)\n");
        if (zas && grz > 0.3f)
        {
            bool beacon = sys.K.Wl(Kabina.I("RADAR_TRYB"));
            float cel = beacon ? 0.62f : 0.30f, v = sys.K.Wart(Kabina.I("RADAR_STROJ"));
            float q = Mathf.Exp(-Mathf.Pow((v - cel) / Kabina.SzerokoscStrojeniaRadaru(sys.K.Wl(Kabina.I("RADAR_SW_5"))), 2));
            sb.Append($"STROJENIE {Radio.Pasek(q)} {(beacon ? "BEACON" : "SEARCH")}");
            if (Ustawienia.D.TrybNauki && q < 0.9f) sb.Append($"   skala {v * 100:F0} → ok. {cel * 100:F0} ({(v > cel ? "niżej" : "wyżej")})");
            sb.Append('\n');
        }
        if (zas && sys.K.Wl(Kabina.I("RADAR_NAD"))) sb.Append("B = przekaż kontakt (echo okrętu) nawigatorowi i radiu\n");
        return sb.ToString().TrimEnd('\n');
    }

    /// <summary>Ja siedzę na danym stanowisku albo stoję przy nim (x, s środka pulpitu, pokład lotniczy).</summary>
    bool PrzyStanowisku(string fotel, float x, float s)
    {
        int f = KluczeFoteli.IndexOf(fotel);
        int moj = siec.Gracze.Count > 0 ? MojFotel() : ja.Fotel;
        if (f >= 0 && moj == f) return true;
        if (NaZewnatrz) return false;
        return moj < 0 && Mathf.Abs(ja.Poz.Y - 2.25f) < 0.4f && new Vector2(ja.Poz.X - x, ja.Poz.Z - s).Length() < 1.0f;
    }

    /// <summary>Arkusz nawigatora: siedząc przy stole albo stojąc obok (do 1,6 m).</summary>
    bool PrzyStoleNawigatora()
    {
        if (PrzyStanowisku("radio", 0.45f, 4.95f)) return false;   // przy radiu M = kartka depesz
        int n = KluczeFoteli.IndexOf("navigator");
        if (n < 0) return true;
        if (MojFotel() == n) return true;
        if (NaZewnatrz) return false;
        var f = Fotele[n];
        return MojFotel() < 0 && new Vector2(ja.Poz.X - f.X, ja.Poz.Z - f.Z).Length() < 1.6f;
    }

    /// <summary>F12: notatka testera do katalogu „zgloszenia” obok exe (w edytorze: user://): tekst, stan, zrzut ekranu.</summary>
    void ZapiszZgloszenie(string tekst)
    {
        try
        {
            string kat = OS.HasFeature("editor") ? ProjectSettings.GlobalizePath("user://zgloszenia") : System.IO.Path.Combine(System.IO.Path.GetDirectoryName(OS.GetExecutablePath()) ?? ".", "zgloszenia");
            System.IO.Directory.CreateDirectory(kat);
            string znacznik = DateTime.Now.ToString("yyyyMMdd_HHmmss");
            string nazwaGracza = siec.Gracze.TryGetValue(siec.MojeId, out var g) ? g.Nazwa : "?";
            int mf = MojFotel();
            var t = ostatniaTel;
            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"=== {DateTime.Now:yyyy-MM-dd HH:mm:ss} · {nazwaGracza} · {(mf >= 0 ? NazwyFoteli[mf] : "stoi")} · {(siec.JestHostem ? "host" : "klient")} ===");
            sb.AppendLine(tekst);
            if (t != null && t.Length >= Tel.Ile)
                sb.AppendLine($"  IAS {t[Tel.Ias]:F0} kt, wys. {t[Tel.Wys] / Jedn.Ft:F0} ft, kurs {t[Tel.Kurs] / Jedn.Deg:F0}°, na wodzie {t[Tel.NaWodzie] > 0.5f}, " +
                    $"obroty {t[Tel.Obr0]:F0}/{t[Tel.Obr1]:F0}, paliwo {t[Tel.Paliwo]:F0} lb, awarie {t[Tel.Awarie]}, misja {Mariner.Sim.Misja.OpisEtapu((int)t[Tel.MisjaEtap])}");
            sb.AppendLine($"  samolot x {ostatniaPoz.X:F0} z {ostatniaPoz.Z:F0} · gracz {ja.Poz} · graczy {siec.Gracze.Count} · zrzut {znacznik}.png");
            System.IO.File.AppendAllText(System.IO.Path.Combine(kat, "zgloszenia.txt"), sb.ToString() + "\n");
            if (DisplayServer.GetName() != "headless") GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(kat, znacznik + ".png"));
            meldunki.Add(($"Zapisano zgłoszenie: {kat}", czasGry));
        }
        catch (Exception e) { meldunki.Add(("Nie udało się zapisać zgłoszenia: " + e.Message, czasGry)); }
        Input.MouseMode = Input.MouseModeEnum.Captured; kursor = false;
    }

    // kabina u hosta: zwykle tylko zmienione elementy (ruch dźwigni = kilka par zamiast ~1,5 kB stanu), pełny stan
    // dla nowego gracza, przy dużej zmianie (reset, zimny start) i co 3 s dla pewności
    float[]? kabinaWyslana; double pelnaKabina;
    readonly HashSet<int> ruszone = new();   // elementy ruszone od ostatniej wysyłki: idą do klientów także wtedy, gdy wróciły do dawnej wartości
    void WyslijKabineHost(double teraz)
    {
        var w = sys.K.W;
        bool pelna = wersjaWyslana == -1 || kabinaWyslana == null || teraz - pelnaKabina > 3;
        var zm = new List<byte>();
        if (!pelna)
            for (int i = 0; i < w.Length; i++)
                if (w[i] != kabinaWyslana![i] || ruszone.Contains(i))
                {
                    if (zm.Count >= 6 * 80) { pelna = true; break; }
                    zm.AddRange(BitConverter.GetBytes((ushort)i)); zm.AddRange(BitConverter.GetBytes(w[i]));
                }
        if (pelna) { siec.WyslijKabine(sys.K.Pakuj()); pelnaKabina = teraz; }
        else if (zm.Count > 0) siec.WyslijKabineZmiany(zm.ToArray());
        kabinaWyslana ??= new float[w.Length];
        Array.Copy(w, kabinaWyslana, w.Length);
        ruszone.Clear();
        wersjaWyslana = sys.K.Wersja; wyslanoKabine = teraz;
    }

    /// <summary>Host: raport z bieżącego stanu misji (końcowy po wodowaniu przy bazie, inaczej wstępny).</summary>
    RaportMisji BudujRaport()
    {
        var r = RaportMisji.Z(sys.Misja, sim, sys);
        foreach (var g in siec.Gracze.Values)
            r.Zaloga.Add((g.Fotel >= 0 && g.Fotel < NazwyFoteli.Count ? NazwyFoteli[g.Fotel] : "w kadłubie", g.Nazwa, g.Rana));
        foreach (var (f, b) in siec.Boty.Concat(odlozone).OrderBy(x => x.Key)) if (b.Rana > 0) r.Zaloga.Add((NazwyFoteli[f], "bot", b.Rana));
        if (r.Koncowy)
        {
            if (nawDane != null && nawZiarno == sys.Misja.Ziarno)
                r.UstawNawigacje(nawKto, nawDane[0], nawDane[1], nawDane[2], nawDane[3], (int)nawDane[4]);
            else if (siec.Gracze.Count == 1 || MojKlucz() == "navigator")   // solo albo host przy stole nawigatora
            {
                var d = nawig.Wynik(new Vector2((float)sim.Poz.X, (float)sim.Poz.Z));
                r.UstawNawigacje(siec.NazwaLokalna, d[0], d[1], d[2], d[3], (int)d[4]);
            }
        }
        return r;
    }

    string MojKlucz() { int f = MojFotel(); return f >= 0 && f < KluczeFoteli.Count ? KluczeFoteli[f] : ""; }

    /// <summary>Zrzuty: przykładowy raport bez latania (--omowienie=demo).</summary>
    RaportMisji RaportDemo()
    {
        var r = new RaportMisji
        {
            Koncowy = true, Etap = 5, Ziarno = 1, SektorNam = 230, SektorOdlKm = 90, Zegar = 10 * 3600 + 12 * 60,
            CzasMisji = 4980, CzasStartu = 95, CzasKontaktu = 2140, CzasMeldunku = 2530, CzasWodowania = 4980, Wykrycie = "radar",
            OdlWykryciaKm = 31.5, WysWykryciaFt = 1500, ZasiegRadaruKm = 38, PaliwoZuzyteGal = 312, PaliwoZostaloGal = 1408, OdlBazyKm = 1.8,
            MaxNz = 1.6, MinNz = 0.5, MaxIasKt = 182, MaxGlowicC = 231, Przyziemienie = true, PrzyzVyFpm = 260, PrzyzIasKt = 78,
            PrzyzPochDeg = 6, PrzyzPrzeDeg = 2, PrzyzG = 1.3, PrzyzOdlBazyKm = 1.9, Odbicia = 1, Depesze = 2, LampyZuzyte = 1,
        };
        r.Awarie.Add(((int)Awaria.Przetwornica, 1210, -1, 1290, ""));
        r.Awarie.Add(((int)Awaria.LampaNadajnika, 2200, 2470, -1, ""));
        r.Awarie.Add(((int)Awaria.WyciekOlejuP, 3100, -1, -1, "prawy pracował"));
        r.Awarie.Add(((int)Awaria.PradnicaL, 3600, -1, -1, "akumulator 88%"));
        foreach (var (s, n) in new[] { ("pilot", "Szorsz"), ("drugi pilot", "Marek"), ("mechanik", "Kuba"), ("radiooperator", "Ola"), ("nawigator", "Tomek") }) r.Zaloga.Add((s, n, 0));
        r.UstawNawigacje("Tomek", 4.2f, 9.8f, 1.6f, 5.1f, 3);
        return r;
    }

    /// <summary>Siedzę w wieżyczce z kopułą (dziób, grzbiet, ogon) — tam widać niebo dookoła, oko się nie otwiera.</summary>
    bool WWiezyczce() { int f = MojFotel(); return f >= 0 && f < KluczeFoteli.Count && BronStanowiska.TryGetValue(KluczeFoteli[f], out var b) && !b.StartsWith("WAIST"); }
    int MojFotel() => siec.Gracze.TryGetValue(siec.MojeId, out var g) ? g.Fotel : -1;

    Sterowanie SteryZTelemetrii()
    {
        var s = new Sterowanie();
        if (siec.Bufor.Count == 0) return s;
        var t = siec.Bufor[^1].Tel;
        if (t.Length < Tel.Ile) return s;
        s.Przepustnica[0] = t[Tel.Przep0]; s.Przepustnica[1] = t[Tel.Przep1];
        s.Obroty[0] = t[Tel.Dzw0]; s.Obroty[1] = t[Tel.Dzw1];
        s.Klapy = t[Tel.KlapyNast]; s.TrymWys = t[Tel.TrymW]; s.TrymKier = t[Tel.TrymK];
        s.Choragiewka[0] = t[Tel.Chor0] > 0.5f; s.Choragiewka[1] = t[Tel.Chor1] > 0.5f;
        s.Zaplon[0] = t[Tel.Zap0] > 0.5f; s.Zaplon[1] = t[Tel.Zap1] > 0.5f;
        return s;
    }

    float[] Telemetria()
    {
        var t = new float[Tel.Ile];
        var s = sim; var y_ponton = sys.Ponton;
        s.Q.Katy(out double kurs, out double poch, out double prze);
        t[Tel.Ias] = (float)s.IasKt; t[Tel.PoWodzie] = (float)s.PoWodzieKt; t[Tel.Wys] = (float)s.Poz.Y; t[Tel.Vy] = (float)s.Vy; t[Tel.Kurs] = (float)kurs;
        t[Tel.Poch] = (float)poch; t[Tel.Prze] = (float)prze; t[Tel.Nz] = (float)s.Nz; t[Tel.Alfa] = (float)s.Alfa; t[Tel.Beta] = (float)s.Beta;
        t[Tel.SilaX] = (float)s.SilaWlasciwa.X; t[Tel.SilaY] = (float)s.SilaWlasciwa.Y; t[Tel.SilaZ] = (float)s.SilaWlasciwa.Z;
        t[Tel.OmX] = (float)s.Om.X; t[Tel.OmY] = (float)s.Om.Y; t[Tel.OmZ] = (float)s.Om.Z;
        t[Tel.EpsX] = (float)s.Eps.X; t[Tel.EpsY] = (float)s.Eps.Y; t[Tel.EpsZ] = (float)s.Eps.Z;
        for (int i = 0; i < 2; i++)
        {
            var e = s.Silniki[i];
            t[Tel.Mp0 + i] = (float)e.Mp; t[Tel.Obr0 + i] = (float)e.ObrotySilnika; t[Tel.Moc0 + i] = (float)(e.MocW / Jedn.Hp);
            t[Tel.Ciag0 + i] = (float)e.CiagN; t[Tel.Kat0 + i] = (float)e.Beta;
        }
        t[Tel.Przep0] = (float)s.Ster.Przepustnica[0]; t[Tel.Przep1] = (float)s.Ster.Przepustnica[1];
        t[Tel.Dzw0] = (float)s.Ster.Obroty[0]; t[Tel.Dzw1] = (float)s.Ster.Obroty[1];
        t[Tel.KlapyNast] = (float)s.Ster.Klapy; t[Tel.KlapyKat] = (float)s.KlapyKat;
        t[Tel.TrymW] = (float)s.Ster.TrymWys; t[Tel.TrymK] = (float)s.Ster.TrymKier;
        t[Tel.Chor0] = s.Ster.Choragiewka[0] ? 1 : 0; t[Tel.Chor1] = s.Ster.Choragiewka[1] ? 1 : 0;
        t[Tel.Zap0] = s.Ster.Zaplon[0] ? 1 : 0; t[Tel.Zap1] = s.Ster.Zaplon[1] ? 1 : 0;
        t[Tel.Masa] = (float)(s.Masa / Jedn.Lb); t[Tel.Paliwo] = (float)(s.MasaPaliwaKg / Jedn.Lb);
        t[Tel.UgL] = (float)(s.Ugiecie[0] + s.Pogiecie[0]); t[Tel.UgR] = (float)(s.Ugiecie[1] + s.Pogiecie[1]);
        t[Tel.PogL] = (float)s.Pogiecie[0]; t[Tel.PogR] = (float)s.Pogiecie[1];
        t[Tel.NaWodzie] = s.NaWodzie ? 1 : 0; t[Tel.Zanurz] = (float)s.ZanurzenieKadluba; t[Tel.NadWoda] = (float)s.WysNadWoda;
        t[Tel.MaxG] = (float)s.PrzeciazenieMax; t[Tel.Uderz] = (float)s.MaxUderzenieG;
        t[Tel.Morze] = (float)Ocean.Stan; t[Tel.Pauza] = pauza ? 1 : 0;
        t[Tel.Pogoda] = Sim.Pogoda.Kod; t[Tel.PogodaPostep] = (float)Sim.Pogoda.Postep; t[Tel.PogodaFront] = (float)Sim.Pogoda.Linia;
        t[Tel.Ponton] = (int)y_ponton.Stan; t[Tel.PontonX] = (float)y_ponton.X; t[Tel.PontonZ] = (float)y_ponton.Z; t[Tel.PontonKurs] = (float)y_ponton.Kurs;
        t[Tel.KotwicaX] = (float)s.KotwicaX; t[Tel.KotwicaZ] = (float)s.KotwicaZ; t[Tel.WTratwie] = y_ponton.ZalogaNaPontonie;
        t[Tel.Awaryjne] = (sys.Misja.Awaryjne ? 1 : 0) + (sys.Misja.Zagrozenie > 0 ? 2 : 0) + (sys.Misja.ZalogaWPontonie ? 4 : 0) + (sys.Misja.Zatonal ? 8 : 0);
        t[Tel.RatunekZa] = sys.Misja.CzasRatunku < 0 ? -1 : (float)Math.Max(0, sys.Misja.CzasRatunku - sys.Misja.Czas);
        t[Tel.Kotwica] = (s.KotwicaOp ? 1 : 0) + (s.KotwicaNapiecie > 0 ? 2 : 0) + (sys.Misja.Wodowano && sys.Misja.Etap != EtapMisji.Koniec ? 4 : 0); t[Tel.PogodaZiarno] = Sim.Pogoda.Ziarno;
        t[Tel.Tas] = (float)s.TasKt; t[Tel.SterW] = (float)s.SterWys; t[Tel.SterK] = (float)s.SterKier; t[Tel.Lotki] = (float)s.Lotki;
        t[Tel.KomCzas] = (float)s.KomunikatCzas;
        var y = sys;
        for (int i = 0; i < 2; i++) { t[Tel.KuZar0 + i] = (float)y.Kuchnia.Zar[i]; t[Tel.KuTemp0 + i] = (float)y.Kuchnia.Naczynia[i].Temp; t[Tel.KuStan0 + i] = Kuchnia.Spakuj(y.Kuchnia.Naczynia[i]); }
        t[Tel.KuRacje] = y.Kuchnia.Racje;
        t[Tel.Napiecie] = (float)y.Napiecie; t[Tel.PradPrzyrz] = y.PradDlaPrzyrzadow ? 1 : 0; t[Tel.Podcisnienie] = (float)y.Podcisnienie;
        t[Tel.ZyroPrze] = (float)y.ZyroPrze; t[Tel.ZyroPoch] = (float)y.ZyroPoch; t[Tel.ZyroKurs] = (float)y.ZyroKurs;
        t[Tel.ZyroPrzeAp] = (float)y.ZyroPrzeAp; t[Tel.ZyroPochAp] = (float)y.ZyroPochAp;
        t[Tel.Zegar] = (float)y.Zegar; t[Tel.Odchylanie] = (float)(-s.Q.Obroc(s.Om).Y); 
        Atmosfera.Stan(s.Poz.Y, out _, out _, out double tPow); t[Tel.TempPow] = (float)(tPow - 273.15);
        t[Tel.OlejAp] = (float)y.OlejAp; t[Tel.ApWl] = y.ApWlaczony ? 1 : 0;
        int lp = 0; for (int i = 0; i < y.LampkiPaliwa.Length; i++) if (y.LampkiPaliwa[i]) lp |= 1 << i; t[Tel.LampkiPaliwa] = lp;
        t[Tel.DrPoch] = (float)s.WolantPoch; t[Tel.DrPrze] = (float)s.WolantPrze; t[Tel.DrKier] = (float)s.PedalyKier;
        t[Tel.CisnOl0] = (float)y.CisnOleju[0]; t[Tel.CisnOl1] = (float)y.CisnOleju[1]; t[Tel.TempOl0] = (float)y.TempOleju[0]; t[Tel.TempOl1] = (float)y.TempOleju[1];
        t[Tel.CisnPal0] = (float)y.CisnPaliwa[0]; t[Tel.CisnPal1] = (float)y.CisnPaliwa[1]; t[Tel.Akum] = (float)y.Akumulator;
        t[Tel.Dziala0] = y.Dziala[0] ? 1 : 0; t[Tel.Dziala1] = y.Dziala[1] ? 1 : 0;
        t[Tel.DzwFlagi] = (s.Silniki[0].MomentRozrusznika > 0 ? Tel.DzRozrL : 0) | (s.Silniki[1].MomentRozrusznika > 0 ? Tel.DzRozrP : 0)
            | (y.PompaPrzetlPracuje[0] || y.PompaPrzetlPracuje[1] ? Tel.DzPompa : 0);
        for (int i = 0; i < 2; i++) t[Tel.Spraw0 + i] = s.Silniki[i].Zatarty ? 0 : (float)Math.Clamp(s.Silniki[i].Sprawnosc, 0, 1);
        int uz = 0; for (int i = 0; i < 2; i++) if (y.Torpedy[i].Stan == 1) uz |= 1 << i;
        for (int i = 0; i < 4; i++) if (y.BombaJest[i]) uz |= 4 << i;
        t[Tel.Uzbr] = uz; t[Tel.DrzwiBomb] = (float)y.DrzwiKomor[0]; t[Tel.DrzwiBombP] = (float)y.DrzwiKomor[1];
        for (int i = 0; i < 2; i++) { var tp = y.Torpedy[i]; t[Tel.Torp0 + 3 * i] = tp.Stan; t[Tel.Torp0 + 3 * i + 1] = (float)tp.Poz.X; t[Tel.Torp0 + 3 * i + 2] = (float)tp.Poz.Z; }
        t[Tel.WybNr] = y.WybuchNr; t[Tel.WybX] = (float)y.WybuchPoz.X; t[Tel.WybZ] = (float)y.WybuchPoz.Z; t[Tel.WybRodzaj] = y.WybuchRodzaj;
        t[Tel.CelTonie] = (float)y.CelTonie;
        t[Tel.Atak] = (int)y.Misja.Atak + (y.Misja.WynikDoZameldowania ? 8 : 0) + 16 * y.Misja.KodIff;   // stan ataku, wynik czeka na depeszę, kod IFF dnia
        t[Tel.Qnh] = (float)y.Qnh; t[Tel.Pitot] = (float)y.Pitot; t[Tel.PitotP] = (float)y.PitotP; t[Tel.Mokro] = (float)y.Mokro; t[Tel.Szron] = (float)y.Szron;
        t[Tel.Wycier] = (y.Wycieraczka[0] ? 1 : 0) | (y.Wycieraczka[1] ? 2 : 0);
        t[Tel.IcsNr] = y.IcsNr; t[Tel.IcsOd] = y.IcsOd; t[Tel.IcsMowi] = y.IcsMowi;
        t[Tel.Celownik] = (y.CelownikZasilony ? Tel.CelZas : 0) | (y.CelownikMaCel ? Tel.CelMa : 0) | (y.PdiZasilony ? Tel.CelPdi : 0) | (y.SeriaBomb ? Tel.CelSeria : 0);
        t[Tel.Pdi] = (float)y.Pdi; t[Tel.CelT] = (float)y.CelownikT; t[Tel.Iff] = y.IffStan;
        t[Tel.CelownikX] = (float)y.CelownikCel.X; t[Tel.CelownikZ] = (float)y.CelownikCel.Z;
        t[Tel.Awarie] = y.Awarie.Count; t[Tel.LosoweAwarie] = y.LosoweAwarie ? 1 : 0;
        for (int i = 0; i < 2; i++) { t[Tel.Cht0 + i] = (float)y.TempGlowic[i]; t[Tel.Gaz0 + i] = (float)y.TempGaznika[i]; t[Tel.Ff0 + i] = (float)y.Przeplyw[i]; }
        for (int i = 0; i < 5; i++) t[Tel.Zb0 + i] = (float)y.ZbiornikGal[i];
        for (int i = 0; i < 3; i++) t[Tel.PradGen0 + i] = (float)y.PradGen[i];
        t[Tel.PradAku] = (float)y.PradAku; t[Tel.Woltomierz] = (float)y.Woltomierz;
        bool testPal = sys.K.Wl(Kabina.I("FE_TEST_PAL"));
        t[Tel.LampkiMech] = (y.Napiecie > 18 ? 1 : 0) | (y.PompaNaSucho[0] && y.Napiecie > 18 ? 2 : 0) | (y.PompaNaSucho[1] && y.Napiecie > 18 ? 4 : 0)
                            | ((y.ZbiornikGal[0] < 100 || y.ZbiornikGal[1] < 100) && y.Napiecie > 18 && y.ObwPaliwomierzy ? 8 : 0);
        // siedem lampek FUEL LOW LEVEL (tablica zegarów 11): skrzydła < 100 gal jak w alarmie, kadłub < 50 gal (zgadnięte); w komorach bombowych zbiorników nie ma, tylko próba
        for (int i = 0; i < 7; i++) if (y.Napiecie > 18 && y.ObwPaliwomierzy && (testPal || i < 5 && y.ZbiornikGal[i] < (i < 2 ? 100 : 50))) t[Tel.LampkiMech] += 16 << i;
        t[Tel.OlejIl0] = (float)y.Olej[0]; t[Tel.OlejIl1] = (float)y.Olej[1];
        t[Tel.ApuTempOl] = (float)y.ApuTempOleju; t[Tel.ApuCisnOl] = (float)y.ApuCisnOleju; t[Tel.ApuCht] = (float)y.ApuTempGlowic;
        t[Tel.RadioSzum] = (float)y.RadioSzum; t[Tel.RadioSygnal] = (float)y.RadioSygnal; t[Tel.RadioStacja] = y.RadioStacja;
        t[Tel.RadioTon] = y.RadioMaTon ? (float)y.RadioTonHz : 0; t[Tel.RadioKlucz] = y.RadioKlucz ? 1 : 0; t[Tel.AutoDepesza] = (float)y.AutoDepesza;
        t[Tel.RadioOdpT] = y.BazaOdpowiada ? (float)y.BazaOdpT : -1; t[Tel.RadioOdpId] = y.BazaOdpId;
        for (int i = 0; i < RadioDepesze.IleParam; i++) t[Tel.RadioOdpP0 + i] = y.OdpParam[i];
        t[Tel.Go9Grzanie] = (float)y.Go9Grzanie; t[Tel.Go9Anoda] = (float)y.Go9PradAnody; t[Tel.Go9Antena] = (float)y.Go9PradAnteny;
        t[Tel.Go9Wysokie] = (float)y.Go9Wysokie; t[Tel.AntenaWl] = y.AntenaUrwana ? -1 : (float)y.AntenaWleczona;
        t[Tel.RadioKom] = y.RadioKomunikat; t[Tel.RadioKomNr] = y.RadioKomunikatNr;
        t[Tel.RadarGrzanie] = (float)y.RadarGrzanie; t[Tel.RadarNadaje] = y.RadarNadaje ? 1 : 0;
        t[Tel.BazaOdl] = (float)y.BazaOdlM; t[Tel.BazaNam] = (float)y.BazaNamiarDeg;
        var mi = y.Misja;
        t[Tel.MisjaEtap] = (int)mi.Etap; t[Tel.CelOdl] = (float)y.CelOdlM; t[Tel.CelNam] = (float)y.CelNamiarDeg;
        t[Tel.CelX] = (float)mi.CelX; t[Tel.CelZ] = (float)mi.CelZ; t[Tel.CelKurs] = (float)mi.CelKursDeg; t[Tel.CelKt] = (float)mi.CelKt;
        t[Tel.SektorNam] = (float)mi.SektorNamiarDeg; t[Tel.SektorOdl] = (float)mi.SektorOdlKm;
        t[Tel.PozarL] = (float)y.PozarSilnika[0]; t[Tel.PozarP] = (float)y.PozarSilnika[1];
        t[Tel.Przepal] = Przepalenia.Maska(y); t[Tel.Wybity] = y.WybityNr;
        t[Tel.OsmolL] = (float)y.Osmolenie[0]; t[Tel.OsmolP] = (float)y.Osmolenie[1];
        t[Tel.KartkaWiatru] = y.KartkaWiatru.Kod;
        t[Tel.NawKurs] = (float)boty.KursDlaPilotow(s, y);
        t[Tel.PozarKad] = (float)y.PozarKadluba; t[Tel.PozarMiejsce] = y.PozarMiejsce;
        for (int k = 0; k < 5; k++) t[Tel.Woda0 + k] = (float)y.Woda[k];
        t[Tel.PrzeciekMiejsce] = y.PrzeciekMiejsce; t[Tel.RadarJakosc] = (float)y.RadarJakosc;
        t[Tel.Lod] = (float)y.LodPlatowca; t[Tel.LodSmig] = (float)y.LodSmigiel; t[Tel.Szyba] = y.Awarie.Contains(Awaria.SzybaPeknieta) ? 1 : 0;
        for (int k = 0; k < 4; k++) t[Tel.Gasnica0 + k] = (float)y.Gasnice[k];
        var nw = mi.Nadawanie;
        t[Tel.WrogNadT] = (float)nw.NadT; t[Tel.WrogKhz] = (float)nw.Khz; t[Tel.WrogNr] = nw.Nr;
        for (int k = 0; k < Systemy.IleWrogow; k++)
        {
            var w = y.Wrogowie[k]; int b = Tel.Wr0 + Tel.WrIle * k;
            if (wrogPaliTest && k == 0 && w.Walczy && (wrogPaliT += 1.0 / 30) > 4 && !w.Pali && w.Etap != EtapWroga.Spada) { w.Pali = true; wrogPaliTest = false; }
            t[b + Tel.WrEtap] = (int)w.Etap;
            t[b + Tel.WrX] = (float)w.P.X; t[b + Tel.WrY] = (float)w.P.Y; t[b + Tel.WrZ] = (float)w.P.Z;
            t[b + Tel.WrQW] = (float)w.Q.W; t[b + Tel.WrQX] = (float)w.Q.X; t[b + Tel.WrQY] = (float)w.Q.Y; t[b + Tel.WrQZ] = (float)w.Q.Z;
            t[b + Tel.WrFlagi] = w.Flagi();
        }
        for (int k = 0; k < ObronaOkretu.IleDzial; k++)
        {
            var d = y.Obrona.Dziala[k]; int b = Tel.Okr0 + Tel.OkrIle * k;
            t[b] = (float)d.Az; t[b + 1] = (float)d.El;
            t[b + 2] = (d.Ogien ? Tel.OkrOgien : 0) | (d.Zniszczone ? Tel.OkrZniszczone : 0) | Tel.OkrStrzal * (d.Strzaly % 64);
        }
        t[Tel.RozNr] = y.Obrona.RozprysNr % 512 * 2 + (y.Obrona.RozprysTrafil ? 1 : 0); t[Tel.RozX] = (float)y.Obrona.RozprysPoz.X; t[Tel.RozY] = (float)y.Obrona.RozprysPoz.Y; t[Tel.RozZ] = (float)y.Obrona.RozprysPoz.Z;
        t[Tel.WrTrafienNas] = y.TrafienWNas; t[Tel.WrTrafien] = y.TrafienWroga; t[Tel.WrZestrzelone] = y.Zestrzelone;
        TelemetriaInstalacji(t);
        t[Tel.Efekty] = (y.Awarie.Contains(Awaria.WyciekOlejuL) ? Tel.EfOlejL : 0) | (y.Awarie.Contains(Awaria.WyciekOlejuP) ? Tel.EfOlejP : 0)
            | (y.Awarie.Contains(Awaria.WyciekPaliwa) && y.ZbiornikWycieku >= 2 ? Tel.EfPaliwoKad : 0) | (y.ZrzutTrwa ? Tel.EfZrzut : 0)
            | (y.WyciekZbiornika(2) + y.WyciekZbiornika(3) + y.WyciekZbiornika(4) > 5 ? Tel.EfPaliwoKad : 0)
            | (y.WyciekZbiornika(0) > 5 ? Tel.EfPaliwoSkL : 0) | (y.WyciekZbiornika(1) > 5 ? Tel.EfPaliwoSkP : 0);
        t[Tel.PozarSkL] = (float)y.PozarSkrzydla[0]; t[Tel.PozarSkP] = (float)y.PozarSkrzydla[1];
        return t;
    }

    // ---------------- omówienie po misji ----------------
    void Omowienie()
    {
        int etap = ostatniaTel is { Length: > Tel.MisjaEtap } ? (int)ostatniaTel[Tel.MisjaEtap] : -1;
        // nawigator (klient) po wodowaniu wysyła hostowi wynik swojego arkusza
        if (etap == (int)EtapMisji.Koniec && etapNawPoprz != etap && etapNawPoprz >= 0 && !siec.JestHostem && MojKlucz() == "navigator")
            siec.WyslijNawigacje(nawig.Wynik(new Vector2((float)ostatniaPoz.X, (float)ostatniaPoz.Z)));
        // nowa misja (F2): stary raport końcowy znika
        if (etap >= 0 && etap != (int)EtapMisji.Koniec && raport is { Koncowy: true } && !raportDemo) { raport = null; omow.R = null; omow.Pokaz(false); }
        etapNawPoprz = etap;
        if (koniecMisjiTest > 0 && czasGry > koniecMisjiTest && siec.JestHostem)
        {
            koniecMisjiTest = 0;
            sys.Misja.Etap = EtapMisji.Koniec; sys.Misja.CzasWodowania = sys.Misja.Czas;
            sys.Misja.Dziennik.Zamknij(sys.Misja.Czas, sim, sys);
        }
        if (omowStart != "" && czasGry > 1)
        {
            if (omowStart == "demo") { raportDemo = true; raport = RaportDemo(); omow.R = raport; omow.Pokaz(true); }
            else { czekamRaport = true; siec.ProsbaORaport(); }
            omowStart = "";
        }
        if (Input.IsActionJustPressed("omowienie") && !hud.MenuWidoczne && !hud.Pisze)
        {
            if (omow.Visible) omow.Pokaz(false);
            else if (raport is { Koncowy: true }) { mapa.Otworz(false); omow.Pokaz(true); }
            else { czekamRaport = true; siec.ProsbaORaport(); }   // w locie: raport wstępny od hosta
        }
    }

    // ---------------- obraz ----------------
    double menuZrzutCzas; bool pauzaZrzut, okretBliskoZrzut;   // zrzuty menu: --zrzut= bez gry (menu główne) albo --pauza (menu w locie)
    public override void _Process(double delta)
    {
        PomiarWydajnosci.Dostepny = !gra;
        if (!gra && zrzut != "" && (menuZrzutCzas += delta) > czekaj)
        {
            GetViewport().GetTexture().GetImage().SavePng(zrzut); GD.Print($"ZRZUT {zrzut} menu"); GetTree().Quit(); zrzut = "";
        }
        if (gra && okretBliskoZrzut && czasGry > 2) { okretBliskoZrzut = false; siec.WyslijPolecenie(Siec.PolOkretBlisko, 0); }
        if (gra && pauzaZrzut && czasGry > 1) { pauzaZrzut = false; hud.PokazMenu(true, siec.Status, true); Input.MouseMode = Input.MouseModeEnum.Visible; }
        if (hud.Pisze && Input.IsActionJustPressed("menu")) { hud.ZamknijZgloszenie(); Input.MouseMode = Input.MouseModeEnum.Captured; kursor = false; }
        else if (Input.IsActionJustPressed("zgloszenie") && gra && !hud.MenuWidoczne) hud.OtworzZgloszenie();
        else if (Wejscie.Przechwytuje) { }   // Esc przy przypisywaniu klawisza tylko je przerywa
        else if (Input.IsActionJustPressed("menu") && hud.ZamknijUstawienia()) { }   // Esc w ustawieniach: zapis i powrót do menu
        else if (Input.IsActionJustPressed("menu"))
        {
            bool m = !hud.MenuWidoczne;
            hud.PokazMenu(m, siec.Status, gra);
            Input.MouseMode = m || !gra ? Input.MouseModeEnum.Visible : Input.MouseModeEnum.Captured;
        }
        if (Input.IsActionJustPressed("pomoc") && !hud.Pisze) hud.PrzelaczPomoc();
        if (gra) DrazekKrok(delta);
        KartkaRozkazowKrok();
        KartkaApteczkiKrok(delta);
        if (rozkazTest >= 0 && gra && czasGry > 3) { odpowiedzOd = Odpowiada[BotyRozkazy.Wszystkie[rozkazTest].Rola]; odpowiedzDo = czasGry + 60; siec.WyslijPolecenie(Siec.PolBot, rozkazTest); rozkazTest = -1; }
        if (gra && !hud.MenuWidoczne && !hud.Rozkazy.Otwarte && !hud.Apteczka.Otwarta)
        {   // w fotelu (poza wieżyczkami i burtami) kursor do klikania; Alt trzymany = rozglądanie myszą
            int mf = MojFotel();
            bool stanowiskoBroni = mf >= 0 && (KluczeFoteli[mf].StartsWith("turret") || KluczeFoteli[mf].StartsWith("waist")) || celownikWidok || lornetka;
            bool chce = mapa.Visible || kartka.Visible || WidokNaprawy >= 0 || mf >= 0 && !stanowiskoBroni && !Zewnatrz && !DrazekMyszy && !Input.IsKeyPressed(Key.Alt) && (zrzut == "" || myszTest != null);
            if (chce != kursor || Input.MouseMode != (chce ? Input.MouseModeEnum.Visible : Input.MouseModeEnum.Captured))
            {
                Input.MouseMode = chce ? Input.MouseModeEnum.Visible : Input.MouseModeEnum.Captured;
                if (chce && !kursor) Input.WarpMouse(GetViewport().GetVisibleRect().Size / 2);
                kursor = chce;
            }
        }
        if (gra)
        {
            czasGry += delta;
            if (startFotel && czasGry > 0.2 && siec.Gracze.ContainsKey(siec.MojeId))
            {
                int f = startStanowisko == "" ? 0 : KluczeFoteli.IndexOf(startStanowisko);
                if (f < 0 && startStanowisko != "") f = NazwyFoteli.IndexOf(NazwyStanowisk.GetValueOrDefault(startStanowisko, startStanowisko));
                if (f >= 0) { siec.ProsbaOFotel(f); ja.Yaw = KierFoteli[f] + ja.Yaw; }
                startFotel = false;
            }
            if (wodaTest is { } wt) sys.Woda[wt.k] = wt.m3;
            if (awarieStart != "" && czasGry > 0.5 && siec.JestHostem)
            {
                foreach (var n in awarieStart.Split(','))
                    if (n.StartsWith("PozarKadluba:")) sys.ZapalKadlub(int.Parse(n[13..]));
                    else if (Enum.TryParse<Awaria>(n, out var aw)) sys.Wywolaj(aw, sim);
                awarieStart = "";
            }
            if (dziuryTest > 0 && czasGry > 0.5 && siec.JestHostem)
            {   // próbne trafienia: lewa burta (poziomo) i góra skrzydeł, połowa 20 mm
                var los = new Random(3);
                for (int i = 0; i < dziuryTest; i++)
                {
                    var r = i % 2 == 0 ? RodzajBroni.Dzialko20 : RodzajBroni.Km77;
                    if (i % 3 == 2) sys.NoweTrafienia.Add((new W3((los.NextDouble() < 0.5 ? -1 : 1) * (2 + 7 * los.NextDouble()), 5.2, 7 + 2 * los.NextDouble()), new W3(0.1, -1, 0.2).Norm(), r));
                    else sys.NoweTrafienia.Add((new W3(-1.3, 1.2 + 2.2 * los.NextDouble(), 9 + 7 * los.NextDouble()), new W3(1, -0.1 * los.NextDouble(), 0.15).Norm(), r));
                }
                var kt = sys.Instalacje[sys.Instalacja("LINKA_KIER")]; kt.Zycie = 0.3; kt.Miejsce = new W3(0.85, 2.8, 12.0);   // do prób napraw (J)
                dziuryTest = 0;
            }
            if (zniszcz != "" && czasGry > 0.5 && siec.JestHostem)
            {
                UrwijCzesci(zniszcz);
                zniszcz = "";
            }
            if (wyslijTest != "" && czasGry > 2.5 && !siec.JestHostem)   // próba sieci: klient zmienia elementy kabiny
            {
                foreach (var kv in wyslijTest.Split(','))
                {
                    var p = kv.Split(':');
                    if (Kabina.Jest(p[0])) UstawElement(Kabina.I(p[0]), float.Parse(p[1], System.Globalization.CultureInfo.InvariantCulture));
                }
                wyslijTest = "";
            }
            KrokUjecToniecia();   // --tonie_ujecia (GraToniecie.cs)
            KrokUjecWalki();   // --ujecia_walki=plik: lista zrzutów efektów (GraUjeciaWalki.cs)
            if (zrzut != "")
            {   // pomiar czasu rysowania klatki (zrzuty): średnia z ostatnich 4 s przed zrzutem
                var vr = GetViewport().GetViewportRid();
                RenderingServer.ViewportSetMeasureRenderTime(vr, true);
                if (czasGry > czekaj - 4) { pomGpu += RenderingServer.ViewportGetMeasuredRenderTimeGpu(vr); pomCpu += RenderingServer.ViewportGetMeasuredRenderTimeCpu(vr); pomN++; }
            }
            if (KrokUjec(delta) || pozaTest != "" || rzutProba != null || bazaUjecia != "" || rejsUjecia != "" || tonUjecia != "") { }
            else if (zrzut != "" && czasGry > czekaj && kameraSwiatNr < kameraSwiat.Count && wyspy.Gotowe && pomN >= 12)
            {
                GetViewport().GetTexture().GetImage().SavePng(zrzut.Replace(".png", $"_{++kameraSwiatNr}.png"));
                GD.Print($"UJECIE {kameraSwiatNr} gpu_ms={pomGpu / Math.Max(1, pomN):F1}"); pomGpu = pomCpu = 0; pomN = 0;
            }
            else if (zrzut != "" && czasGry > czekaj && kameraSwiatNr >= kameraSwiat.Count && (kameraSwiat.Count == 0 || pomN >= 3))
            {
                if (DisplayServer.GetName() != "headless") GetViewport().GetTexture().GetImage().SavePng(zrzut);   // headless: tylko wypis (próby sieci)
                GD.Print($"KABINA {string.Join(" ", new[] { "PRZEP_L", "KLAPY", "ZAP_L", "SWIATLA_3", "KURS_AP", "RADAR_ZAS", "GO9_ZAS", "FE_SZ_RADAR" }.Select(id => id + "=" + sys.K.W[Kabina.I(id)].ToString("F2", System.Globalization.CultureInfo.InvariantCulture)))}");
                GD.Print($"KM yaw={ja.Yaw:F2} {string.Join(" ", strz.St.Values.Select(k => $"{k.Klucz}:moja={k.Moja},gotowa={k.Gotowa},spust={k.Spust},wystrz={k.Km.Wystrzelone},az={k.Az:F2},el={k.El:F2}"))} pociskow={strz.Pociskow} smug={strz.Smug} dziury={dziury.Count} instalacje={string.Join(",", sys.Instalacje.Select(i => i.Zycie.ToString("F2")))}");
                GD.Print($"PILOT_BOT steruje={boty.Pilot.Steruje} wys={sim.Poz.Y:F0} ias={sim.IasKt:F0} vy={sim.Vy:F1} boty=[{string.Join(",", boty.Aktywne)}]");
                GD.Print($"POMIAR gpu_ms={pomGpu / Math.Max(1, pomN):F1} cpu_ms={pomCpu / Math.Max(1, pomN):F1} n={pomN}");
                GD.Print($"ZRZUT {zrzut} fps={Engine.GetFramesPerSecond()} graczy={siec.Gracze.Count} fotel={MojFotel()} migawek={siec.Bufor.Count} status={siec.Status} gracze=[{string.Join("; ", siec.Gracze.Values.Select(g => g.Nazwa + ":" + g.Fotel))}] misja={(int)(ostatniaTel is { Length: > Tel.MisjaEtap } ? ostatniaTel[Tel.MisjaEtap] : -1)}");
                GetTree().Quit();
                zrzut = "";
            }
        }
        if (!gra)
        {
            double tm = Time.GetTicksMsec() / 1000.0;
            swiat.Aktualizuj(kamera.Position, poczatek, tm);
            swiat.AktualizujPogode(sys.Zegar, poczatek + new W3(kamera.Position.X, kamera.Position.Y, kamera.Position.Z), W3.Zero, kamera.Position, tm, delta);
            return;
        }

        // stan samolotu do narysowania
        W3 poz; Kw q; StanWizualny sw; float[] tel; double czas; string kom = ""; W3 vSam;
        if (siec.JestHostem)
        {
            double f = Engine.GetPhysicsInterpolationFraction();
            poz = prevPoz + (sim.Poz - prevPoz) * f;
            var qq = SamolotWizual.Kwat(prevQ).Slerp(SamolotWizual.Kwat(sim.Q), (float)f);
            q = new Kw(qq.W, qq.X, qq.Y, qq.Z);
            sw = StanWizualny.Z(sim); tel = Telemetria(); czas = sim.Czas; ostatniaTel = tel; vSam = sim.V;
            if (sim.KomunikatCzas > 0) kom = sim.Komunikat;
        }
        else
        {
            if (!siec.Interpoluj(out var m))
            {
                czekamNaHosta += delta;
                hud.Pokaz(null, siec, MojFotel(), ja, Zewnatrz, siec.Ponawiam ? siec.Status + "\nStanowisko czeka na Ciebie do 3 min. Esc — menu."
                    : czekamNaHosta < 8 ? "Czekam na stan od hosta…"
                    : $"Czekam na stan od hosta… {czekamNaHosta:F0} s\nSprawdź: adres IPv4 hosta z Hamachi (25.x.x.x), czy host jest w grze,\nzaporę Windows u hosta (zezwolić grze), port UDP 24680 i czy wszyscy macie ten sam plik gry. Esc — menu.", wazny: true);
                return;
            }
            czekamNaHosta = 0;
            KabinaOdHosta();
            poz = m.Poz; q = m.Q; sw = m.Wiz; tel = m.Tel; czas = m.Czas; ostatniaTel = tel; vSam = m.V;
            InstalacjeZTelemetrii(tel);
            Ocean.UstawStan(tel.Length > Tel.Morze ? tel[Tel.Morze] : 1.0);
            if (tel.Length >= Tel.Ile) PogodaZTelemetrii(tel, poz);
            if (tel.Length > Tel.KomCzas && tel[Tel.KomCzas] > 0)
                kom = sw.CaleL || sw.CaleR ? "Całe skrzydło urwane!" : (sw.Braki & 15) != 0 ? "Usterzenie urwane!" : sw.Braki != 0 ? "Silnik urwany!" : sw.UrwaneL || sw.UrwaneR ? "Skrzydło urwane!" : sw.PlywakL || sw.PlywakR ? "Pływak oderwany!" : "Przeciążenie! Skrzydło pogięte";
        }

        tel = TelUjeciaWalki(tel, poz, q);   // --ujecia_walki: ustawiony Zero (GraUjeciaWalki.cs)
        if (ujeciaKatalog != "") ostatniaTel = tel;
        pozKlatki = poz; qKlatki = q; vKlatki = vSam; czasFal = czas;
        if (mojeRanyTest != "" && czasGry > 0.5) MojeRanyTest();
        DrzenieRany(czasGry);
        ranyEkran.Aktualizuj(MojeZdrowie(), !Zewnatrz, delta, dzwiek, MojStrach());
        OddechStrachu(delta);
        if (KomunikatRany() is { Length: > 0 } kr) kom = kom == "" ? kr : kom + "\n" + kr;
        KrokProbyChodu(); KrokProbyRzutu(delta);
        RuchGracza(delta);
        KrokSiadania((float)delta);
        KlawiszeGlowy(delta);
        Polecenia();
        KrokRekojesci();
        BotyStrzelcy(delta);
        AktualizujBron((float)delta);
        StrzelecLokalny();

        KrokPomiaru(delta);   // test wydajności prowadzi kamerę (GraPomiar.cs)

        // kamera w świecie (podwójna precyzja), potem pływający początek
        var qG = SamolotWizual.Kwat(q);
        Drgania.Krok(tel, delta);
        KrokGlowy(tel, delta);
        wstrzas.Krok((float)delta);   // odrzut własnego km (WstrzasStrzelca.cs)
        LornetkaKrok(qG, delta);   // GraLornetka.cs
        W3 kamSw; Basis kamBaza;
        var oczyModel = (ujecieOczy ?? OczyModel()) + ujeciePrzes;
        if (widok3)
        {
            (kamSw, kamBaza) = KameraPoscig(poz, qG, czas, (float)delta);
        }
        else if (!kameraZewn)
        {
            var lok = ObrotCiala((float)delta) * new Basis(Vector3.Up, ja.Yaw) * new Basis(Vector3.Right, ja.Pitch) * new Basis(PatrzSiadania());
            var oko = oczyModel + lok * wstrzas.Przesuniecie(Ustawienia.D.KomfortKamery);
            var wzgl = new W3(oko.X, oko.Y, oko.Z) - sim.SrodekMasyModelu;
            float ruchGlowy = SilaRuchuGlowy() * (WidokLornetki ? 0.3f : 1);   // lornetka: łokcie przy ciele, głowa mniej kiwa
            if (!NaZewnatrz) { var dk = Drgania.Kabina() * (celownikWidok ? 0 : MojFotel() >= 0 && BronFotela(MojFotel()) >= 0 ? 0.3f : 1); wzgl += new W3(dk.X, dk.Y, dk.Z); }   // drży kabina, horyzont stoi
            kamSw = poz + q.Obroc(wzgl + glowaCiala.Poz * ruchGlowy);
            var kg = V3(glowaCiala.Kat) * ruchGlowy + V3(BujanieChodu.Kat(W(BujanieOczu()))) * (WidokLornetki ? 0.3f : 1);
            kamBaza = WSwiecie ? KameraPlywaka() : new Basis(lornetkaQ) * Basis.FromEuler(kg) * lok * (WidokLornetki ? RekaLornetki() : Basis.Identity) * Drgania.Glowa() * wstrzas.Obrot(Ustawienia.D.KomfortKamery, WidokLornetki ? FovLornetki : fovAkt) * PrzechylKamery((float)delta);   // drżenie głowy: silniki, fale, trzepotanie (Drgania.cs)
            if (KameraObokRzutu() is var (okoR, patrzR)) { kamSw = poz + q.Obroc(W(okoR) - sim.SrodekMasyModelu); kamBaza = new Basis(qG) * patrzR; }
        }
        else
        {
            var kier = new Vector3(Mathf.Sin(orbitaYaw) * Mathf.Cos(orbitaPitch), -Mathf.Sin(orbitaPitch), Mathf.Cos(orbitaYaw) * Mathf.Cos(orbitaPitch));
            var srodekOrb = orbitaSwiat is W3 os ? os : orbitaCel is W3 oc ? poz + q.Obroc(oc - sim.SrodekMasyModelu) : WSwiecie ? zew!.Swiat + new W3(0, zew.Otwarty ? 4 : 1, 0) : poz;
            if (kameraWrog && tel.Length >= Tel.Ile && tel[Tel.Wr0 + Tel.WrEtap] > 0)
            {   // orbita w układzie myśliwca (yaw 0 = z przodu)
                var qw = new Quaternion(tel[Tel.Wr0 + Tel.WrQX], tel[Tel.Wr0 + Tel.WrQY], tel[Tel.Wr0 + Tel.WrQZ], tel[Tel.Wr0 + Tel.WrQW]).Normalized();
                var kw = qw * new Vector3(-kier.X, kier.Y, -kier.Z);
                srodekOrb = new W3(tel[Tel.Wr0 + Tel.WrX], tel[Tel.Wr0 + Tel.WrY], tel[Tel.Wr0 + Tel.WrZ]);
                kier = kw;
            }
            kamSw = srodekOrb + new W3(kier.X, kier.Y, kier.Z) * orbitaOdl;
            double eta = Ocean.Wysokosc(kamSw.X, kamSw.Z, czas);
            if (kamSw.Y < eta + 1.0) kamSw.Y = eta + 1.0;
            var cel = new Vector3((float)(srodekOrb.X - kamSw.X), (float)(srodekOrb.Y - kamSw.Y), (float)(srodekOrb.Z - kamSw.Z));
            kamBaza = Basis.LookingAt(cel.Normalized(), Vector3.Up);
        }
        if (KrokUjecBazy(out var bazaPoz, out var bazaObr)) { kamSw = bazaPoz; kamBaza = bazaObr; }
        if (kameraSwiatNr < kameraSwiat.Count)
        {
            var uj = kameraSwiat[kameraSwiatNr];
            kamSw = new W3(uj[0], uj[1], uj[2]);
            kamBaza = new Basis(Vector3.Up, (float)(-uj[3] * Jedn.Deg)) * new Basis(Vector3.Right, (float)(uj[4] * Jedn.Deg));
        }
        var d = kamSw - poczatek;
        if (Math.Abs(d.X) > 1500 || Math.Abs(d.Z) > 1500 || Math.Abs(d.Y) > 1500)
            poczatek = new W3(Math.Round(kamSw.X), 0, Math.Round(kamSw.Z));
        Czastki.Kotwica!.Position = SamolotWizual.Wek(new W3(0, 0, 0) - poczatek);   // cząstki w powietrzu zostają w miejscu świata
        {   // dym i mgiełki płyną z wiatrem na wysokości samolotu (bez porywów)
            var w = sim.Wiatr.Sredni(poz.Y) * (tel.Length > Tel.Pauza && tel[Tel.Pauza] > 0.5f ? 0 : delta);
            Czastki.Powietrze!.Position += new Vector3((float)w.X, 0, (float)w.Z);
        }

        wiz.Position = SamolotWizual.Wek(poz - poczatek);
        wiz.Quaternion = qG;
        if (wychylPokaz != 0) { sw.SterWys = 0.35 * wychylPokaz; sw.SterKier = 0.44 * wychylPokaz; sw.Lotki = 0.35 * wychylPokaz; sw.Klapy = 1; }
        wiz.Pokaz(sw, delta);
        ostatniStan = sw;
        if (wychylPokaz != 0) { wiz.UstawWolanty((float)wychylPokaz, (float)wychylPokaz); wiz.UstawPedaly((float)wychylPokaz); PostacModel.WolantPoch = PostacModel.WolantPrze = (float)wychylPokaz; }
        else if (tel.Length >= Tel.Ile)
        {
            var dw = Drgania.Wolant();
            float wp = Mathf.Clamp(tel[Tel.DrPoch] + dw.X, -1, 1), wr = Mathf.Clamp(tel[Tel.DrPrze] + dw.Y, -1, 1);
            wiz.UstawWolanty(wp, wr); wiz.UstawPedaly(Mathf.Clamp(tel[Tel.DrKier] + dw.Z, -1, 1));
            PostacModel.WolantPoch = wp; PostacModel.WolantPrze = wr;   // dłonie i tułów pilotów idą za wolantem
        }
        efekty.Aktualizuj(tel);
        wydechy.Aktualizuj(tel, delta);
        efekty.AktualizujNagrania(tel, sys.K, delta);
        if (bezWolantu) wiz.UkryjWolanty();
        kokpit.PokazStan(sys.K);
        kokpit.RuszWlazy(sys.K, (float)delta);
        dzwiek.Przewiew = Zewnatrz ? 0 : Math.Max(kokpit.Przewiew(oczyModel), wiz.Szyby.Przewiew(oczyModel));
        Kabina.DoOpisu = sys.K;
        {   // radar: echa atoli liczy każdy gracz ze swojej pozycji
            var dziob = q.Obroc(new W3(0, 0, -1));
            kokpit.PozWlasna = poz; kokpit.KursWlasny = Math.Atan2(dziob.X, -dziob.Z);
        }
        kokpit.PokazPrzyrzady(tel, sys.K, delta);
        AlarmyKrok(tel, delta);
        dzwiek.Aktualizuj(tel, !KameraPoza, delta);
        bool przyRadiu = PrzyStanowisku("radio", 0.45f, 4.95f);
        // RECEIVER B (pulpit 15, suwak 1–3): piloci w fotelach słyszą to, co radiooperator, z głośnością swoich słuchawek
        string? strPil = KameraPoza ? null : MojFotel() switch { 0 => "L", 1 => "P", _ => null };
        bool odbB = strPil != null && tel[Tel.Napiecie] > 18 && sys.K.Wl(Kabina.I("ODB_B")) && Kabina.NaAta(sys.K);
        dzwiek.Radio(tel, przyRadiu || odbB, delta, sys.K, odbB ? Math.Min(1, Kabina.GlosnoscPilota(sys.K, strPil!)) : 1);
        dzwiek.Ara(tel, strPil, delta, sys.K);   // odbiorniki ARA w słuchawkach pilotów
        CelownikPrzelacz();
        if (tel.Length >= Tel.Ile) SamolotWizual.UstawSzyby(tel[Tel.Mokro], tel[Tel.Szron], (int)tel[Tel.Wycier], tel[Tel.Ias], czasGry);
        if (tel.Length >= Tel.Ile) WodaKlatka(tel, poz, q, czas, delta);   // GraWoda.cs: klaskanie fal o dziób, chlusty na szyby
        InterkomGlosKlatka(tel, delta);
        pulpitEkran.Aktualizuj(tel, sys.K, MojKlucz(), KameraPoza, hud.Czysty, celownikWidok, delta);   // szyba, P.D.I., interkom, celownik
        StanowiskoRadia(tel, przyRadiu, delta);
        if (tel.Length >= Tel.Ile && (int)tel[Tel.RadioKomNr] != radioKomNr)
        {
            radioKomNr = (int)tel[Tel.RadioKomNr];
            int ki = (int)tel[Tel.RadioKom];
            if (przyRadiu && ki >= 0 && ki < Radio.Komunikaty.Length) meldunki.Add(("Radio: " + Radio.Komunikaty[ki], czasGry));
        }
        bool naWodzie = tel.Length > Tel.NaWodzie && tel[Tel.NaWodzie] > 0.5f;
        if (Drgania.Dno.Nowe > 0) bryzgi.Uderzenie((float)Drgania.Dno.Nowe);
        bool przyziemienie = naWodzie && !poprzNaWodzie && poprzWPowietrzu > 1.5;   // skoki po falach na rozbiegu liczy Drgania.Dno
        poprzWPowietrzu = Drgania.Dno.WPowietrzu;
        if (przyziemienie && tel[Tel.PoWodzie] > 30)   // przyziemienie: rozbryzg spod redanu
        {
            var red = poz + q.Obroc(new W3(0, 0, 11.5) - sim.SrodekMasyModelu);
            Rozbryzg(new W3(red.X, Ocean.Wysokosc(red.X, red.Z, czas), red.Z), Math.Clamp(tel[Tel.Ias] / 80f, 0.4f, 1.3f));
        }
        poprzNaWodzie = naWodzie;
        // pole widzenia (pionowe): z oczu 66° ≈ 98° w poziomie przy 16:9 (do 2026-12-23 58° ≈ 89°: ciasno, mało podłogi) — przy 70° (≈ 102°) wnętrze wyglądało na małe,
        // a gracz na za dużego; z zewnątrz szerzej
        fovAkt = Mathf.Lerp(fovAkt, zoomFov, 1 - Mathf.Exp(-12f * (float)delta));
        CelownikKamera(ref kamSw, ref kamBaza, poz, q, tel);   // GraCelownik.cs: widok przez celownik bombowy
        NaprawaKamera(ref kamSw, ref kamBaza, poz, q);   // GraNaprawa.cs: głowa pochylona do naprawianego odcinka
        kamera.Fov = kamNaprawa > 0 && !KameraPoza ? FovNaprawy(fovAkt) : fovZrzutu > 0 ? fovZrzutu : celownikWidok ? celFov : Zewnatrz ? 70f : WidokLornetki ? FovLornetki : fovAkt;
        kamera.GlobalTransform = new Transform3D(kamBaza, SamolotWizual.Wek(kamSw - poczatek));
        AwarieWnetrzaKlatka(tel, (float)delta);   // po kamerze: kursor trafia w odcinek i podczas lotu

        {
            var srodekM = sim.SrodekMasyModelu; var pozS = poz; var qS = q;
            wrog.Aktualizuj(tel, poczatek, delta, strz, poz, vSam, !KameraPoza);
            if (testTrafienia && (testTrafCzas += delta) > 0.25)
            {
                testTrafCzas = 0; testTrafNr++;
                W3 S(double y) => pozS + qS.Obroc(new W3(-1.2 - 3 * (testTrafNr % 4), y, 6.5 + 0.4 * (testTrafNr % 5)) - srodekM);   // z góry w lewe skrzydło przy gondoli
                walka.TrafilNas(NaPoszyciu(S(9), S(2)) ?? S(4.4), vSam + qS.Obroc(new W3(60, -500, -250)), vSam, (byte)(testTrafNr % 3 == 0 ? RodzajBroni.Dzialko20 : RodzajBroni.Km77), poczatek);
            }
            TrafieniaUjecia(pozS, qS);
            walka.Krok(delta);
            strz.Krok(delta, v => pozS + qS.Obroc(new W3(v.X, v.Y, v.Z) - srodekM), v => qS.Obroc(new W3(v.X, v.Y, v.Z)),
                      vSam, poczatek, kamSw, czas, !KameraPoza, siec.JestHostem || siec.Gracze.Count <= 1);
        }
        AktualizujAwatary();
        ReceKlatka();
        RysujLinki(); RysujSprzet();
        LinyNaWodzie(poz, q, tel); ObrazToniecia(delta, poz, q, kamSw);   // GraTratwa.cs, GraToniecie.cs
        AktualizujKawalki(kawalki, delta, czas);
        AktualizujKawalki(odlamki, delta, czas);
        for (int i = odlamki.Count - 1; i >= 0; i--)
            if (odlamki[i].T > 12) { odlamki[i].Wezel.QueueFree(); odlamki.RemoveAt(i); }
        swiat.UstawKadlub(wiz.TransformModelu.AffineInverse(), !KameraPoza);
        {   // kilwater: ślad spod redanu, prędkość pozioma kadłuba
            var redan = poz + q.Obroc(new W3(0, 0, 11.5) - sim.SrodekMasyModelu);
            bool wWodzie = tel.Length > Tel.NaWodzie && tel[Tel.NaWodzie] > 0.5f && redan.Y - Ocean.Wysokosc(redan.X, redan.Z, czas) < 2.0;
            double vPoz = Math.Sqrt(vSam.X * vSam.X + vSam.Z * vSam.Z);
            swiat.UstawOplyw(vPoz, wWodzie);
            if (SladLodzi(czas)) { }   // płynie motorówką: ślad na wodzie zostawia ona, samolot stoi na kotwicy (GraRejs.cs)
            else if (!swiat.UstawSlad((vw, c) => CialaWWodzie(c, vw, poz, q, czas), poz, vSam, q.Obroc(new W3(0, 0, -1)), czas))
                swiat.UstawKilwater(redan, vPoz, wWodzie, czas, q.Obroc(new W3(0, 0, 1)));
            swiat.Odbicie!.Aktualizuj(kamera, wiz, poz, Ocean.Wysokosc(poz.X, poz.Z, czas), swiat.SwiatloNieba);
            bryzgi.Aktualizuj(tel, poz, q, sim.SrodekMasyModelu, vSam, poczatek, czas);
        }
        swiat.UstawWidokZKabiny(!KameraPoza);
        swiat.Aktualizuj(kamera.Position, poczatek, czas);
        // adaptacja oka we wnętrzu (kamera w kadłubie: nie z zewnątrz, nie z pościgu); wieżyczki mają oszklenie dookoła → bez
        swiat.CelAdaptacjiWnetrza = BazaLadowa.WeWnetrzu(kamSw) ? AdaptacjaBaraku : KameraPoza || WWiezyczce() ? 1f : SwiatloKabiny.AdaptacjaPrzedzialu(OczyModel().Z);
        swiat.AktualizujPogode(tel.Length > Tel.Zegar ? tel[Tel.Zegar] : sys.Zegar, kamSw, vSam, kamera.Position, czas, delta);
        dzwiek.AktualizujPogode(swiat, !KameraPoza, delta);
        {
            var sl = swiat.Slonce.LightColor * swiat.Slonce.LightEnergy;
            swiatloKabiny.Aktualizuj(swiat.SwiatloNieba, sl, swiat.BlyskKabiny, kokpit.LampySufitowe, delta);
            float zOczu = KameraPoza ? float.NaN : (ujecieOczy ?? OczyModel()).Z;
            var doSlonca = (wnetrze.GlobalBasis.Inverse() * swiat.Slonce.GlobalBasis.Z).Normalized();
            swiatloKabiny.AktualizujOkna(swiat.SwiatloNieba, sl, swiat.BlyskKabiny, doSlonca, zOczu, wlazL, wlazP);
            kokpit.OczyZ = zOczu;
            kokpit.Adaptacja = swiat.Adaptacja;
            kokpit.Ekspozycja = swiat.Adaptacja * swiat.AdaptacjaWnetrza;
            SamolotWizual.UstawCelownik(swiat.Adaptacja, MojaWieza() is not { } mw || sys.CelownikWiezy(mw));
            wiz.UstawWnetrze(swiatloKabiny.Kolory, GraniceKabiny, !KameraPoza, kokpit.SwiatloLamp, swiat.Slonce.GlobalBasis.Z.Normalized(), new Vector3(sl.R, sl.G, sl.B), SamolotWizual.Kwat(q) * Vector3.Back);
        }
        okrety.Aktualizuj(poczatek, ostatniaTel, czas);
        okrety.Obrona.Aktualizuj(ostatniaTel, poczatek, poz, delta, strz);
        wyspy.Aktualizuj(kamSw, poczatek);
        wyspy.Budynki.Aktualizuj(BazaLadowa.Lokalnie(kamSw), ostatniaTel, czas, tel.Length > Tel.Zegar ? tel[Tel.Zegar] : sys.Zegar, swiat.Adaptacja, MowiOficer, czasGry);
        LodzieInnych((float)delta);   // GraRejs.cs
        RysujSpadochrony(delta);   // GraSpadochron.cs
        flary.Aktualizuj(sys.K, ostatniaTel, poz, vSam, poczatek, delta, czas);   // zrzut flar (pulpit 22, obwód U9)
        if (flary.Komunikat != null) { if (siec.JestHostem || siec.Gracze.Count <= 1) siec.WyslijMeldunek(flary.Komunikat); flary.Komunikat = null; }
        wiz.KomoryAktualizuj(ostatniaTel);
        uzbrWiz.Aktualizuj(ostatniaTel, poz, q, sim.SrodekMasyModelu, vSam, poczatek, delta, czas);
        swiatlaZewn.Brak = wiz.Brak;
        swiatlaZewn.Aktualizuj(sys.K, ostatniaTel, delta);
        checklisty.Aktualizuj(sys.K, ostatniaTel, MojFotel(), mapa.Visible || kartka.Visible);
        ostatniaPoz = poz;
        SladSieci(tel, czas, poz);
        if (siecStat && siec.Statystyka(Time.GetTicksMsec() / 1000.0) is string st) GD.Print(st);
        nawig.Krok(delta, ostatniaTel, new Vector2((float)poz.X, (float)poz.Z));
        mapa.T = ostatniaTel;
        if (testZerwij > 0 && czasGry > testZerwij) { testZerwij = 0; GD.Print("TEST zrywam połączenie"); siec.SymulujZerwanie(); }
        Omowienie();
        if (zglTest != "" && czasGry > 2) { ZapiszZgloszenie(zglTest); zglTest = ""; }
        if (mapaStart && czasGry > 1) { mapa.Otworz(true); mapaStart = false; }
        // M przy radiu: kartka ze spisem depesz (arkusz mapy wtedy się nie otwiera, patrz PrzyStoleNawigatora)
        bool przyKartce = PrzyStanowisku("radio", 0.45f, 4.95f);
        if (kartkaStart && czasGry > 1) { kartka.Otworz(true); kartkaStart = false; }
        if (Input.IsActionJustPressed("mapa") && !hud.MenuWidoczne && przyKartce) kartka.Otworz(!kartka.Visible);
        if (kartka.Visible && (!przyKartce || hud.MenuWidoczne)) kartka.Otworz(false);
        kartka.Wybrana = wybranaDepesza;
        kartka.Automat = AutoNadaje(ostatniaTel) ? ostatniaTel![Tel.AutoDepesza] : -1;

        if (Input.IsActionJustPressed("mapa") && !hud.MenuWidoczne) mapa.Otworz(!mapa.Visible && PrzyStoleNawigatora());
        {
            int mfm = MojFotel();
            int nauka = hud.PokazMisje(ostatniaTel, mfm >= 0 && mfm < KluczeFoteli.Count ? KluczeFoteli[mfm] : "", sys.K);
            kokpit.Podswietl(KameraPoza || hud.Czysty || hud.MenuWidoczne ? -1 : pokazGasnice >= 0 ? pokazGasnice : nauka, czasGry);
        }
        if (audytKlikow != "" && czasGry > 2) { kokpit.AudytKlikow(audytKlikow, Fotele, KluczeFoteli); audytKlikow = ""; GetTree().Quit(); }
        // celownik: element kabiny pod wzrokiem (stojąc też — zasada: przyciski klikalne bez „wchodzenia na stanowisko”)
        celEl = -1;
        if (!KameraPoza && !hud.MenuWidoczne)
        {
            // promień z prawdziwej kamery (świat → układ modelu): głowa kiwa się i przechyla od przeciążeń (KrokGlowy, Drgania, PrzechylKamery),
            // a promień z nieruchomych oczu trafiał wtedy obok kursora, zwykle poniżej tego, co widać (uwaga usera 2026-12-23)
            pozKursora = kursor && !kameraZewn && !widok3 ? myszTest ?? GetViewport().GetMousePosition() : GetViewport().GetVisibleRect().Size / 2;
            var doModelu = kokpit.GlobalTransform.AffineInverse();
            var dir = (doModelu.Basis * kamera.ProjectRayNormal(pozKursora)).Normalized();
            var oko = doModelu * kamera.GlobalPosition;
            celEl = przeciagany >= 0 ? przeciagany : DrazekTrzyma || lornetka || WidokNaprawy >= 0 || MojaWieza() != null && !ReceZdjete ? -1 : kokpit.Celuj(oko, dir);
        }
        while (meldunki.Count > 0 && czasGry - meldunki[0].Czas > 14) meldunki.RemoveAt(0);
        hud.Lornetka = lornetka;
        hud.PokazKabine(celEl, sys.K, KameraPoza, meldunki, mojeStanowisko, czasGry, pozKursora, kursor,
            celEl >= 0 && ostatniaTel is { } tw && tw.Length >= Tel.Ile && Kabina.Def[celEl].Id is "ZEZA_WYBOR" or "ZEZA_POMPA" ? Systemy.OpisZezy(sys.K.Poz(Kabina.I("ZEZA_WYBOR")), i => tw[Tel.Woda0 + i]) : OpisKuchni(celEl));
        hud.Pokaz(hudTel ? tel : null, siec, MojFotel(), ja, Zewnatrz, kom, BliskiFotel());
        PodpowiedzPoza();
        if (pomocOpis != "" && MojFotel() >= 0) hud.Podpowiedz(pomocOpis);
        if (ZabityObok() is int zb && zb >= 0) hud.Podpowiedz($"F (trzymaj) — ściągnij z fotela: {KtoSiedzi(zb)} ({NazwyFoteli[zb]}){(zdejmujeT > 0.2 ? $"  {zdejmujeT:F1}/{CzasZdejmowania:F1} s" : "")}");
    }

    /// <summary>Zmiana elementu kabiny przez tego gracza: od razu lokalnie (bez czekania na hosta), potem do hosta.</summary>
    void UstawElement(int idx, float v)
    {
        MojaDlon(idx); GasnicaRuszona(idx, v); GalkaWiezy(idx, v);
        if (siec.JestHostem) { siec.UstawElement(idx, v); return; }
        // host zatrzaskuje włazy dziobu pędem powietrza (Sim/Wlazy.cs) w tej samej klatce; bez tej zgody klient widział je otwarte do 3 s, aż przyszedł pełny stan
        if (v != 0 && Kabina.Def[idx].Id.StartsWith("WLAZ_DZIOB_") && ostatniaTel is { Length: > Tel.Ias } tl && tl[Tel.Ias] > Wlazy.ZatrzaskKt) return;
        sys.K.Ustaw(idx, v);
        zmienioneLokalnie[idx] = Time.GetTicksMsec() / 1000.0;
        doWyslania[idx] = sys.K.W[idx];
        if (Kabina.Def[idx].Rodzaj != RodzajEl.Ciagly) WyslijElementy();
    }

    /// <summary>Klient: host ma ostatnie słowo. Wartość, która przyszła, gdy gracz ruszał elementem (np. wybity zaraz bezpiecznik),
    /// wchodzi po chwili — wcześniej przepadała i przełącznik zostawał inny niż u reszty załogi.</summary>
    void KabinaOdHosta()
    {
        if (odHosta.Count == 0) return;
        double teraz = Time.GetTicksMsec() / 1000.0;
        foreach (var (i, v) in new List<KeyValuePair<int, float>>(odHosta))
        {
            if (zmienioneLokalnie.TryGetValue(i, out var t) && teraz - t < 0.6) continue;
            odHosta.Remove(i);
            if (sys.K.W[i] != v) { sys.K.W[i] = v; sys.K.Wersja++; }
        }
    }

    /// <summary>Klient: zmiany kabiny do hosta (ciągłe dźwignie najwyżej 20×/s).</summary>
    void WyslijElementy()
    {
        foreach (var (i, v) in doWyslania) siec.UstawElement(i, v);
        doWyslania.Clear();
        wyslanoElementy = Time.GetTicksMsec() / 1000.0;
    }

    void KlikKabiny(int idx, int krok, bool klik)
    {
        var d = Kabina.Def[idx];
        float v = sys.K.W[idx];
        if (d.Rodzaj == RodzajEl.Chwilowy && (d.Oslona == "" || sys.K.W[Kabina.I(d.Oslona)] > 0.5f || krok <= 0)) { UstawElement(idx, krok > 0 ? 1 : 0); return; }
        if (d.Rodzaj == RodzajEl.Ciagly)
        {
            float zakres = d.Max - d.Min;
            float k = d.Id == "KURS_AP" ? 5 : StrojenieRadia(d.Id) ? zakres / 2000f : d.Id.StartsWith("BARO") ? 0.01f : d.Id == "RA_PROG" ? 10 : zakres / (d.Id.StartsWith("TRYM") ? 50f : 20f);
            UstawElement(idx, v + krok * k);
            return;
        }
        float nv = d.N == 2 && klik ? (v > 0.5f ? 0 : 1) : v + krok;   // dwustanowe: klik przełącza, kółko ustawia
        if (d.Oslona != "" && sys.K.W[Kabina.I(d.Oslona)] < 0.5f && nv > v)
        {
            meldunki.Add(("Najpierw podnieś osłonę (klapkę) przełącznika.", czasGry));
            return;
        }
        if (nv < 0.5f && d.Id.EndsWith("_BLOKADA") && !LufyDoBlokady(d.Id))
        {
            meldunki.Add(("Blokada wchodzi tylko przy lufach złożonych i poziomych.", czasGry));
            return;
        }
        UstawElement(idx, nv);
    }

    Vector3 OczyModel()
    {
        int f = MojFotel();
        if (f < 0 && NaZewnatrz) return OczyPoza();
        var baza = f >= 0 ? Fotele[f] : OczyPozaFotelem();
        if (f >= 0 && BronStanowiska.TryGetValue(KluczeFoteli[f], out var bk) && bk.StartsWith("WAIST") && strz.St.TryGetValue(bk, out var km))
        {   // strzelec burtowy stoi za rękojeściami km: oko na linii celownika (pierścień ~14 cm nad osią lufy), 0,78 m za łożem;
            // celując w górę przykuca, w dół prostuje się (oczy 1,0–1,62 m nad podłogą)
            var kier = Strzelanie.Kierunek(km.Az, km.El);
            var gora = Strzelanie.Kierunek(km.Az, km.El + Mathf.Pi / 2);
            // pierścień celownika 0,175 m nad osią lufy, nad łożem; oko w linii pierścienia. Gdy lufa mocno w dół (oko musiałoby
            // być wyżej niż 1,62 m) albo w górę (niżej niż 1,0 m), strzelec pochyla się nad km — oko bliżej pierścienia.
            float podl = Fotele[f].Y - 1.37f, za = 0.78f;
            float yNadOsia = gora.Y * 0.175f;
            if (kier.Y < -0.01f) za = Mathf.Min(za, (podl + 1.62f - km.Os.Y - yNadOsia) / -kier.Y);
            if (kier.Y > 0.01f) za = Mathf.Min(za, (km.Os.Y + yNadOsia - podl - 1.0f) / kier.Y);
            za = Mathf.Max(za, 0.32f);
            var oko = km.Os - kier * za + gora * 0.175f;
            oko.Y = Mathf.Clamp(oko.Y, podl + 1.0f, podl + 1.62f);
            baza = oko + V3(pas.Wychylenie) * 0.5f;   // głowa zostaje bliżej celownika niż biodra
        }
        else if (f >= 0 && BronStanowiska.TryGetValue(KluczeFoteli[f], out var bw) && strz.St.TryGetValue(bw, out var kw))
        {   // wieżyczka: oko 0,38 m za szybką celownika (z modelu: dziób 0,27 przed osią i 0,22 nad nią, grzbiet/ogon 0,12 i 0,04),
            // jedzie z wieżyczką, więc pancerna płyta pod celownikiem nie zasłania widoku
            var kier = Strzelanie.Kierunek(bw, kw.Az, kw.El);
            var gora = Strzelanie.Kierunek(bw, kw.Az, kw.El + Mathf.Pi / 2);
            var (przod, nad) = bw == "BOW" ? (0.27f, 0.22f) : (0.12f, 0.04f);
            baza = kw.Os + kier * (przod - 0.38f) + gora * nad;
        }
        if (f < 0)
        {
            baza += oczyDojscie;
            if (!Ustawienia.D.KomfortKamery && postawa.S == PostawaZalogi.Stan.Stoi)
            {   // kołysanie w rytm kroków
                var (kp, kg) = chod.Kolysanie();
                baza += new Basis(Vector3.Up, ja.Yaw) * new Vector3((float)kp, (float)kg, 0) + BujanieOczu();
            }
        }
        if (siadT < 1) baza += siadOczy * Reszta(siadT);
        return PrzesunGlowe(baza, f >= 0 ? KierFoteli[f] : ja.Yaw);
    }

    /// <summary>Przesunięcie głowy względem tułowia (bok, góra), metry. Na razie z klawiatury numerycznej;
    /// tu też trafi pozycja z OpenTracka (UDP), żeby oba źródła dawały jedno przesunięcie.</summary>
    public Vector2 GlowaPrzes;
    const float GlowaBok = 0.30f, GlowaGora = 0.15f, GlowaDol = 0.35f, GlowaPredkosc = 0.35f;   // m, m/s

    void KlawiszeGlowy(double dt)
    {
        if (hud.Pisze || hud.MenuWidoczne || Zewnatrz) return;
        if (Input.IsActionJustPressed("glowa_srodek")) { GlowaPrzes = Vector2.Zero; return; }
        float bx = (Input.IsActionPressed("glowa_prawo") ? 1 : 0) - (Input.IsActionPressed("glowa_lewo") ? 1 : 0);
        float by = (Input.IsActionPressed("glowa_gora") ? 1 : 0) - (Input.IsActionPressed("glowa_dol") ? 1 : 0);
        GlowaPrzes += new Vector2(bx, by) * GlowaPredkosc * (float)dt;
        GlowaPrzes = new Vector2(Mathf.Clamp(GlowaPrzes.X, -GlowaBok, GlowaBok), Mathf.Clamp(GlowaPrzes.Y, -GlowaDol, GlowaGora));
    }

    /// <summary>Oczy przesunięte o GlowaPrzes w układzie tułowia (kierunek fotela albo patrzenia stojąc),
    /// skrócone tak, żeby głowa nie weszła w burtę, oszklenie ani strop (Wnetrze.PrzesunGlowe).</summary>
    Vector3 PrzesunGlowe(Vector3 oczy, float yawTulowia)
    {
        if (GlowaPrzes == Vector2.Zero) return oczy;
        var w = new Basis(MojFotel() < 0 ? cialoQ : Quaternion.Identity) * new Basis(Vector3.Up, yawTulowia) * new Vector3(GlowaPrzes.X, GlowaPrzes.Y, 0);
        if (!wn.Jest) return oczy + w;
        double t = wn.PrzesunGlowe(oczy.X, oczy.Y, oczy.Z, w.X, w.Y, w.Z, MojFotel() < 0 ? ja.Poz.Y : null);
        return oczy + w * (float)t;
    }

    /// <summary>Kto (inny człowiek albo bot, który sam nie ustąpi: nieprzytomny, zabity) siedzi w fotelu; null = wolny albo sprawny bot.</summary>
    string? KtoSiedzi(int f)
    {
        foreach (var g in siec.Gracze.Values) if (g.Fotel == f && g.Id != siec.MojeId) return g.Nazwa;
        return siec.Boty.TryGetValue(f, out var b) && b.Fotel == f && !b.Sprawny ? b.Zdr.Zabity ? "zabity" : "nieprzytomny" : null;
    }

    int BliskiFotel(bool zajete = false)
    {
        if (MojFotel() >= 0 || NaZewnatrz) return -1;
        int best = -1; float bd = 0.9f;
        for (int i = 0; i < Fotele.Count; i++)
        {
            var dd = Fotele[i] - (ja.Poz + new Vector3(0, Oczy, 0));
            float d = new Vector2(dd.X, dd.Z).Length();
            if (wn.Jest && !wn.FotelDostepny(ja.Poz.Y, Fotele[i].X, Fotele[i].Y, Fotele[i].Z)) continue;   // nie przez podłogę
            if ((KtoSiedzi(i) != null) != zajete) continue;
            if (d < bd && Math.Abs(dd.Y) < 2.2f) { bd = d; best = i; }   // najbliższe stanowisko, nie z innego piętra
        }
        return best;
    }

    void RuchGracza(double dt)
    {
        int fotel = MojFotel();
        // pisząc nie steruje się postacią, ale przeciążenia działają dalej (do 2026-12-21 piszący stał jak przyklejony)
        if (!hud.Pisze) KlawiszePostaci(ref fotel);
        // zdjęty z fotela przez kolegę: ciało ląduje obok fotela (przy zwykłym wstaniu pozycja jest już dobra)
        if (fotel < 0 && poprzFotel >= 0 && poprzFotel < Fotele.Count) StanPrzyFotelu(poprzFotel);
        poprzFotel = fotel;
        ZdejmowanieZabitego(dt);
        KrokPasa(dt, fotel);
        oczyDojscie *= Mathf.Exp(-(float)dt / 0.12f);
        if (!NaZewnatrz && przejscieT < 0) RuchCiala(dt, fotel);
        KrokProbySkoku();
        KrokBazy(dt);   // GraBaza.cs: odprawa na lądzie
        KrokPoza(dt);   // GraPoza.cs: właz, skrzydło, woda, łowienie
    }

    /// <summary>Kamera, latarka, siadanie i wstawanie.</summary>
    void KlawiszePostaci(ref int fotel)
    {
        if (Input.IsActionJustPressed("kamera")) kameraZewn = !kameraZewn;
        if (Input.IsActionJustPressed("widok3")) { widok3 = !widok3; kameraZewn = false; poscigStart = true; poscigYaw = 0; poscigPitch = -0.12f; }
        if (Input.IsActionJustPressed("kamera") && kameraZewn) widok3 = false;
        if (Input.IsActionJustPressed("latarka") && Sprawny() && !mapa.Visible)   // L przy arkuszu nawigatora czyści namiary
        {   // Gra/Latarka.cs: wyłączona → czerwona → biała
            ja.Latarka = Latarka.Nastepny(ja.Latarka);
            meldunki.Add((Latarka.Opis(ja.Latarka), czasGry)); if (meldunki.Count > MaksKomunikatow) meldunki.RemoveAt(0);
        }
        if (Input.IsActionJustPressed("usiadz") && !NaZewnatrz && przejscieT < 0 && Sprawny() && (fotel >= 0 || postawa.S == PostawaZalogi.Stan.Stoi))   // leżący/lecący nie siada
        {
            GlowaPrzes = Vector2.Zero;   // nowe miejsce — głowa na środku
            if (fotel >= 0)
            {
                // wstajesz tam, skąd usiadłeś (pozycja stojąca nie zmienia się na stanowisku); model bez wnętrza: za fotelem.
                // Kto zaczął lot od razu na stanowisku (menu, powrót po rozłączeniu), wstaje przy nim, a nie w kabinie pilotów.
                StanPrzyFotelu(fotel);
                ObrocPlynnie(KierFoteli[fotel], ja.Pitch);
                siec.ProsbaOFotel(-1);
            }
            else
            {
                int b = BliskiFotel(), zab = ZabityObok();
                float Odl(int i) => new Vector2(ja.Poz.X - Fotele[i].X, ja.Poz.Z - Fotele[i].Z).Length();
                if (b >= 0 && zab >= 0 && Odl(zab) < Odl(b)) b = -1;   // bliżej jest zabity — F go ściąga, a nie sadza obok
                if (b >= 0 && !MozeSiascZeSkrzynka(b)) return;
                if (b >= 0) { siec.ProsbaOFotel(b); ObrocPlynnie(KierFoteli[b], 0); }
                else if (zab < 0 && BliskiFotel(true) is int z && z >= 0) meldunki.Add(($"Stanowisko zajęte: {NazwyFoteli[z]} — {KtoSiedzi(z)}.", czasGry));
            }
        }
    }

    /// <summary>Pozycja po opuszczeniu fotela: tam, skąd się usiadło, a gdy to daleko — najbliższe miejsce przy fotelu.</summary>
    void StanPrzyFotelu(int f)
    {
        if (!wn.Jest) { ja.Poz = new Vector3(Fotele[f].X * 0.4f, Podloga, Fotele[f].Z + 0.9f); return; }
        if (!(wn.FotelDostepny(ja.Poz.Y, Fotele[f].X, Fotele[f].Y, Fotele[f].Z) && new Vector2(ja.Poz.X - Fotele[f].X, ja.Poz.Z - Fotele[f].Z).Length() < 0.95f)
            && wn.MiejsceDoStania(new W3(Fotele[f].X, Fotele[f].Y - 0.78, Fotele[f].Z)) is W3 obok) ja.Poz = V3(obok);
    }

    /// <summary>Zabity w fotelu w zasięgu ręki (−1 = nie ma).</summary>
    int ZabityObok()
    {
        if (MojFotel() >= 0 || NaZewnatrz || !Sprawny() || postawa.S != PostawaZalogi.Stan.Stoi) return -1;
        foreach (var g in Ludzie())
            if (g.Fotel >= 0 && g.Fotel < Fotele.Count && !g.Sprawny && new Vector2(ja.Poz.X - Fotele[g.Fotel].X, ja.Poz.Z - Fotele[g.Fotel].Z).Length() < 0.9f
                && (!wn.Jest || wn.FotelDostepny(ja.Poz.Y, Fotele[g.Fotel].X, Fotele[g.Fotel].Y, Fotele[g.Fotel].Z)) && Mathf.Abs(Fotele[g.Fotel].Y - ja.Poz.Y - Oczy) < 2.2f) return g.Fotel;
        return -1;
    }

    const double CzasZdejmowania = 2.5;   // s trzymania F (C)
    double zdejmujeT;
    /// <summary>Trzymanie F przy zabitym w fotelu ściąga go na podłogę; potem F jak zwykle — siadasz.</summary>
    void ZdejmowanieZabitego(double dt)
    {
        int z = ZabityObok();
        zdejmujeT = z >= 0 && Input.IsActionPressed("usiadz") && !hud.Pisze && !hud.MenuWidoczne && !Zewnatrz ? zdejmujeT + dt : 0;
        if (zdejmujeT > CzasZdejmowania) { zdejmujeT = 0; siec.WyslijPolecenie(Siec.PolZdejmij, z); }
    }

    readonly PasStrzelca pas = new();
    float pasYaw, pasPitch;
    bool PrzyKmBurtowym() => MojFotel() is int f && f >= 0 && f < KluczeFoteli.Count && KluczeFoteli[f].StartsWith("waist");

    /// <summary>Strzelec burtowy na pasie: rzuty samolotu wychylają go i zbijają celowanie (Sim/PasStrzelca.cs).</summary>
    void KrokPasa(double dt, int fotel)
    {
        if (!PrzyKmBurtowym()) pas.Reset();
        else if (ostatniaTel is { } tp && tp.Length >= Tel.Ile && tp[Tel.Pauza] < 0.5f)
        {
            var r = new W3(Fotele[fotel].X, Fotele[fotel].Y - 0.37, Fotele[fotel].Z) - sim.SrodekMasyModelu;
            bool wisial = pas.WisiNaPasie;
            pas.Krok(dt, PostawaZalogi.Odczuwana(PostawaZalogi.Sila(new W3(tp[Tel.SilaX], tp[Tel.SilaY], tp[Tel.SilaZ]), qKlatki), new W3(tp[Tel.OmX], tp[Tel.OmY], tp[Tel.OmZ]), new W3(tp[Tel.EpsX], tp[Tel.EpsY], tp[Tel.EpsZ]), r));
            if (pas.WisiNaPasie && !wisial) meldunki.Add(("Wisisz na pasie — km bez obsługi, dopóki rzuca.", czasGry));
        }
        // wychylenie w bok względem patrzenia obraca broń, w pionie podnosi albo opuszcza lufę
        double bok = pas.Wychylenie.X * Math.Cos(ja.Yaw) - pas.Wychylenie.Z * Math.Sin(ja.Yaw);
        float ny = (float)(-bok * PasStrzelca.KatNaMetr), np = (float)(pas.Wychylenie.Y * PasStrzelca.KatNaMetr);
        ja.Yaw += ny - pasYaw; ja.Pitch += np - pasPitch;
        pasYaw = ny; pasPitch = np;
    }

    int poprzFotel = -1;

    Vector3 oczyDojscie;   // przesunięcie oczu gasnące w ~0,3 s: wejście na stopień, oderwanie od podłogi i wstanie bez skoku kamery

    // chodzenie po burcie / suficie (Shift, Sim/PostawaZalogi.cs): obrót ciała, przy którym powierzchnia jest „podłogą”
    Quaternion cialoQ = Quaternion.Identity;

    /// <summary>Najkrótszy obrót z postawy na podłodze na powierzchnię os (indeks PostawaZalogi.Osie); sufit — przez bok.</summary>
    static Quaternion ObrotNaPow(int os) => os <= 0 || os >= PostawaZalogi.Osie.Length ? Quaternion.Identity
        : os == 1 ? new Quaternion(Vector3.Back, Mathf.Pi) : new Quaternion(Vector3.Up, V3(-PostawaZalogi.Osie[os]));

    int MojaPow() => MojFotel() < 0 && postawa.S == PostawaZalogi.Stan.Trzyma ? postawa.Pow : -1;

    /// <summary>Kamera obraca się na nową powierzchnię w ~0,5 s. Komfort kamery tego nie wyłącza: W/S/A/D idą wzdłuż tego, co widać.</summary>
    Basis ObrotCiala(float dt)
    {
        var cel = MojFotel() >= 0 ? Quaternion.Identity : ObrotNaPow(MojaPow());
        float tau = 0.18f;
        if (MojFotel() < 0 && !Ustawienia.D.KomfortKamery && postawa.S is PostawaZalogi.Stan.Leci or PostawaZalogi.Stan.Upadl)
        {   // rzucony: obraz obraca się razem z ciałem; leżący przytomny unosi głowę, wstający ją prostuje (Sim/PostawaRzut.cs)
            var c = postawa.Cialo; cel = new Quaternion((float)c.X, (float)c.Y, (float)c.Z, (float)c.W);
            if (postawa.S == PostawaZalogi.Stan.Leci) tau = 0.05f;
            else cel = Quaternion.Identity.Slerp(cel, postawa.Bezwladny ? 1 : 0.6f * (1 - (float)postawa.Podnoszenie));
        }
        cialoQ = MojFotel() >= 0 || cialoQ.AngleTo(cel) < 1e-3f ? cel : cialoQ.Slerp(cel, 1 - Mathf.Exp(-dt / tau)).Normalized();
        return new Basis(cialoQ);
    }

    /// <summary>Oczy lecącego, wiszącego i stojącego na burcie: od środka ciała „w górę” względem powierzchni.</summary>
    Vector3 OczyWCiele()
    {
        var gora = new Basis(cialoQ).Y;
        // w trakcie obrotu niżej, żeby oczy nie wyszły przez poszycie
        float zgodnosc = postawa.Pow >= 0 ? Mathf.Clamp(gora.Dot(V3(-PostawaZalogi.Osie[postawa.Pow])), 0, 1) : 0;
        return V3(postawa.Srodek) + gora * Mathf.Lerp(0.12f, (float)postawa.OczyNad, zgodnosc);
    }

    /// <summary>Oczy poza fotelem bez wygładzania (do liczenia skoku między stanami).</summary>
    Vector3 OczyPozaFotelem() => postawa.S == PostawaZalogi.Stan.Trzyma ? OczyWCiele() : V3(postawa.OczyRzuconego(W(ja.Poz), oczyStoj));

    double stekCd;   // s do następnego stęknięcia

    /// <summary>Uderzenie rzuconego ciała o podłogę, burtę albo mebel: łomot, stęknięcie, szarpnięcie kamerą.</summary>
    void LomotCiala(double dt)
    {
        stekCd -= dt;
        double v = postawa.Lomot; postawa.Lomot = 0;
        if (v <= 0 || MojFotel() >= 0) return;
        dzwiek.Lomot(v);
        if (v > 2 && stekCd <= 0 && Sprawny()) { dzwiek.Efekt("upadek_stek", Math.Clamp(0.3 + 0.12 * v, 0.4, 0.9)); stekCd = 2; }
        var patrz = new Basis(cialoQ) * new Basis(Vector3.Up, ja.Yaw) * new Basis(Vector3.Right, ja.Pitch);
        wstrzas.Uderzenie(patrz.Inverse() * V3(-postawa.LomotOd), (float)v);
    }

    void RuchCiala(double dt, int fotel)
    {
        var oczyPrzed = OczyPozaFotelem(); var stanKlatki = postawa.S; float hPrzed = ja.Poz.Y;
        // ciężki oddech przy dużym przeciążeniu (siedzący też); rzadko, żeby nie męczył
        oddechCd -= dt;
        if (ostatniaTel is { } to && to.Length >= Tel.Ile && to[Tel.Pauza] < 0.5f && oddechCd <= 0 && Sprawny())
        {
            float gl = new Vector3(to[Tel.SilaX], to[Tel.SilaY], to[Tel.SilaZ]).Length() / 9.81f;
            if (gl > 2.5f) { dzwiek.Efekt("oddech_przeciazenie", Math.Clamp((gl - 1.5) / 3, 0.3, 0.9)); oddechCd = 7; }
        }
        // przeciążenia: stojący zatacza się, przewraca, ślizga (Sim/PostawaZalogi.cs); siedzący ma pas
        double pdx = 0, pds = 0;
        // nieprzytomny albo zabity poza fotelem: ciało bezwładne (pada, ślizga się, lata), do 2026-12-21 stało wyprostowane
        postawa.Bezwladny = !Sprawny();
        if (ostatniaTel is { } tn && tn.Length >= Tel.Ile && tn[Tel.Pauza] < 0.5f)   // w środku masy, dla widoku idących postaci (KrokiAwatara)
            niepokojSamolotu.Krok(dt, -new W3(tn[Tel.SilaX], tn[Tel.SilaY], tn[Tel.SilaZ]), 0, 0, 0);
        if (fotel >= 0) { postawa.Reset(); bujanie.Reset(); }
        else if (ostatniaTel is { } tp && tp.Length >= Tel.Ile && tp[Tel.Pauza] < 0.5f && dt > 0)
        {
            var r = new W3(ja.Poz.X, ja.Poz.Y + 1.0, ja.Poz.Z) - sim.SrodekMasyModelu;   // tułów ~1 m nad stopami
            var g = PostawaZalogi.Odczuwana(PostawaZalogi.Sila(new W3(tp[Tel.SilaX], tp[Tel.SilaY], tp[Tel.SilaZ]), qKlatki),
                new W3(tp[Tel.OmX], tp[Tel.OmY], tp[Tel.OmZ]), new W3(tp[Tel.EpsX], tp[Tel.EpsY], tp[Tel.EpsZ]), r) + SzarpniecieProby();
            KrokBujania(dt, g);
            int upadki = postawa.Upadki, wyrwania = postawa.Wyrwania;
            var stanPrzed = postawa.S;
            // chwyt (Shift): trzymaj się czegoś w zasięgu ręki; siła rąk zależy od rany
            postawa.Chwyt = Input.IsActionPressed("chwyt") && !hud.Pisze && !hud.MenuWidoczne && !Zewnatrz;
            postawa.NaWodzie = tp[Tel.NaWodzie] > 0.5f;
            postawa.SilaChwytu = Math.Max(1, 3 * MojeZdrowie().SilaRak);
            if (postawa.S == PostawaZalogi.Stan.Trzyma && wn.Jest)
            {   // na powierzchni: chód wzdłuż niej; bez niej ręka za ręką w kierunku patrzenia (także w górę/w dół), 0,5 m/s
                var cialoPrzed = postawa.Srodek; bool naPow = postawa.NaPow;
                var c = hud.Pisze || hud.MenuWidoczne || Zewnatrz ? Vector2.Zero : Wejscie.Chod();
                var kier = new Basis(Vector3.Up, ja.Yaw) * new Basis(Vector3.Right, ja.Pitch) * new Vector3(c.X, 0, c.Y);
                if (kier.LengthSquared() > 1) kier = kier.Normalized();
                kier *= 0.5f * MojChod();
                if (MojaPow() is int mp && mp >= 0)
                    kier = new Basis(ObrotNaPow(mp)) * new Basis(Vector3.Up, ja.Yaw) * new Vector3(c.X, 0, c.Y) * (float)(ChodGracza.Predkosc * MojChod() * postawa.MnoznikChodu);
                var st = postawa.KrokTrzymania(dt, PostawaZalogi.Sila(new W3(tp[Tel.SilaX], tp[Tel.SilaY], tp[Tel.SilaZ]), qKlatki), new W3(tp[Tel.OmX], tp[Tel.OmY], tp[Tel.OmZ]),
                    new W3(tp[Tel.EpsX], tp[Tel.EpsY], tp[Tel.EpsZ]), sim.SrodekMasyModelu, wn, new W3(kier.X, kier.Y, kier.Z), MojaRana() >= RanyZalogi.Ciezko);
                ja.Poz = new Vector3((float)st.X, (float)st.Y, (float)st.Z);
                if (postawa.NaPow && !naPow) dzwiek.Krok();
                if (postawa.NaPow && c != Vector2.Zero) { droga += (float)(postawa.Srodek - cialoPrzed).Dl; if (droga > 0.7f) { droga = 0; dzwiek.Krok(); } }
            }
            else if (postawa.S == PostawaZalogi.Stan.Leci && wn.Jest)
            {   // swobodny lot po wnętrzu (etap 2): kula ciała odbija się od kadłuba, stopy pod nią
                var f = PostawaZalogi.Sila(new W3(tp[Tel.SilaX], tp[Tel.SilaY], tp[Tel.SilaZ]), qKlatki) - SzarpniecieProby();
                var st = postawa.KrokLotu(dt, f, new W3(tp[Tel.OmX], tp[Tel.OmY], tp[Tel.OmZ]), new W3(tp[Tel.EpsX], tp[Tel.EpsY], tp[Tel.EpsZ]), sim.SrodekMasyModelu, wn);
                ja.Poz = new Vector3((float)st.X, (float)st.Y, (float)st.Z);
            }
            else if (wn.Jest && wn.Podloga(ja.Poz.X, ja.Poz.Z, ja.Poz.Y) is double podSpodem && ja.Poz.Y - podSpodem > Wnetrze.Zeskok)
            {   // podłoga zniknęła spod nóg
                postawa.Spadnij(W(ja.Poz));
                meldunki.Add(("Spadasz piętro niżej!", czasGry));
            }
            else
                (pdx, pds) = postawa.Krok(dt, g, MojaRana() >= RanyZalogi.Ciezko, wn.Jest ? new W3(ja.Poz.X, ja.Poz.Y, ja.Poz.Z) : null, wn.Jest ? wn : null);
            if (postawa.OstatnieUderzenie > 0)
            {   // rana od uderzenia liczy host (u hosta to samo polecenie trafia od razu do NaPolecenie)
                siec.WyslijPolecenie(Siec.PolUderzenie, (int)(postawa.OstatnieUderzenie * 100));
                postawa.OstatnieUderzenie = 0;
            }
            LomotCiala(dt);
            if (postawa.Upadki != upadki && (postawa.S == PostawaZalogi.Stan.Upadl || postawa.Pion >= PostawaZalogi.MinPion))   // gdy odrywa go od podłogi — tylko komunikat o locie niżej
                meldunki.Add((postawa.Pion < PostawaZalogi.MinPion ? "Straciłeś grunt pod nogami — leżysz. Wstaniesz, gdy samolot się uspokoi."
                    : "Rzuciło tobą! Shift — złap się czegoś. Wstaniesz, gdy samolot się uspokoi.", czasGry));
            if (postawa.Wyrwania != wyrwania)
                meldunki.Add(("Wyrwało ci uchwyt z rąk — za duże przeciążenie!", czasGry));
            else if (stanPrzed != PostawaZalogi.Stan.Leci && postawa.S == PostawaZalogi.Stan.Leci && postawa.Pion < PostawaZalogi.MinPion && !postawa.Chwyt && !postawa.Bezwladny && postawa.Upadki != upadki)
                meldunki.Add(("Lecisz bezwładnie po kadłubie! Trzymaj Shift, żeby się czegoś złapać.", czasGry));
        }
        if (fotel < 0 && postawa.S is PostawaZalogi.Stan.Stoi or PostawaZalogi.Stan.Upadl && (!Zewnatrz && !hud.MenuWidoczne || pdx != 0 || pds != 0))
        {
            var c = Zewnatrz || hud.MenuWidoczne || hud.Pisze ? Vector2.Zero : Wejscie.Chod();
            var ruch = new Basis(Vector3.Up, ja.Yaw) * new Vector3(c.X, 0, c.Y) * (float)(ChodGracza.Predkosc * MojChod() * postawa.MnoznikChodu * (Kuca ? MnoznikKucania : 1f));   // m/s
            if (postawa.S == PostawaZalogi.Stan.Stoi)
            {   // brodzenie w wodzie i mijanie innych stojących (ludzi i chodzącego bota)
                if (ostatniaTel is { } tw && tw.Length >= Tel.Ile) ruch *= (float)Systemy.ChodWWodzie(Systemy.GlebokoscWody(ja.Poz.Z, ja.Poz.Y, k => tw[Tel.Woda0 + k]));
                double mn = 1;
                foreach (var g in siec.Gracze.Values.Concat(siec.Boty.Values))
                {
                    if (g.Id == siec.MojeId || g.Fotel >= 0 || g.Postawa != 0) continue;   // nad leżącym się przechodzi
                    var (m, ox, os) = PostawaZalogi.Mijanie(W(ja.Poz), ruch.X, ruch.Z, W(g.Poz));
                    mn = Math.Min(mn, m); pdx += ox * dt; pds += os * dt;
                }
                ruch *= (float)mn;
            }
            ruch *= (float)bujanie.Mnoznik;   // pod górę, w zakręcie i w turbulencji wolniej (Sim/BujanieChodu.cs)
            if (wn.Jest && postawa.S == PostawaZalogi.Stan.Stoi)
            {   // strome schodki i próg tunelu ogonowego: w pionie najwyżej 0,7 m/s (C); przy grodzi ciało samo trafia w drzwi
                double nach = wn.Nachylenie(ja.Poz.X, ja.Poz.Z, ja.Poz.Y, out bool wPoprzek);
                float zw = nach > 0.5 ? (float)Math.Min(1, ChodGracza.PionSchodki / (ChodGracza.Predkosc * nach)) : 1;
                if (wPoprzek) ruch.X *= zw; else ruch.Z *= zw;
            }
            if (postawa.S == PostawaZalogi.Stan.Stoi)
            {   // rozpęd i hamowanie (Sim/ChodGracza.cs)
                var (rx, rs) = chod.Rozped(dt, ruch.X, ruch.Z);
                ruch = new Vector3((float)rx, 0, (float)rs);
                if (wn.Jest && Mathf.Abs(ruch.Z) > Mathf.Abs(ruch.X) && Mathf.Abs(ruch.Z) > 1e-6f) ruch.X += (float)wn.KuDrzwiom(ja.Poz.X, ja.Poz.Y, ja.Poz.Z, ruch.Z);
                else if (wn.Jest && Mathf.Abs(ruch.X) > 1e-6f) ruch.Z += (float)wn.KuDrzwiomPokladu(ja.Poz.X, ja.Poz.Y, ja.Poz.Z, ruch.X);   // drzwi nad schodkami 53
                ruch += new Vector3((float)(bujanie.VX * dt), 0, (float)(bujanie.VS * dt));   // szarpnięcie samolotu lekko spycha idącego
            }
            else { chod.Reset(); ruch = Vector3.Zero; }
            ruch += new Vector3((float)pdx, 0, (float)pds);
            var przed = ja.Poz;
            if (wn.Jest)
            {
                var (x, h, s) = chod.Krok(wn, ja.Poz.X, ja.Poz.Y, ja.Poz.Z, ruch.X, ruch.Z);
                // ściana/mebel zatrzymał dryf — gaś prędkość w tej osi
                if (postawa.VX != 0 || postawa.VS != 0) postawa.Zatrzymane(pdx != 0 && Math.Abs(x - przed.X) < Math.Abs(pdx) * 0.5, pds != 0 && Math.Abs(s - przed.Z) < Math.Abs(pds) * 0.5);
                ja.Poz = new Vector3((float)x, (float)h, (float)s);
            }
            else
            {
                // stary korytarz kadłuba (model bez wnętrza): pokład od kabiny pilotów do tylnej grodzi
                var p = ja.Poz + ruch;
                p.X = Mathf.Clamp(p.X, -0.8f, 0.8f);
                p.Z = Mathf.Clamp(p.Z, 3.9f, 15.5f);
                p.Y = Podloga;
                ja.Poz = p;
            }
            // kroki z biblioteki: co ~0,7 m drogi (w poziomie)
            if (chod.Kroki(dt, postawa.S == PostawaZalogi.Stan.Stoi ? ja.Poz.DistanceTo(przed) : 0)) dzwiek.Krok();   // ślizgający się po podłodze nie tupie
        }
        else chod.Reset();
        if (MojFotel() < 0 && wn.Jest)   // nie „fotel”: wstanie zmienia go w tej samej klatce
        {   // schyla się od razu (nadproże), prostuje płynnie; do 2026-12-23 kamera wyskakiwała w górę tuż za drzwiami
            float cel = (float)wn.Oczy(ja.Poz.X, ja.Poz.Z, ja.Poz.Y, Oczy);
            // strop/belka: schyla od razu; Ctrl (kucanie 2026-12-25): w dół płynnie ~0,35 s (do 2026-12-25 opadało w jednej klatce), w górę jak zawsze
            float kuc = Kuca ? Mathf.Min(cel, OczyKucania) : cel;
            if (cel < oczyStoj) oczyStoj = cel;
            else if (kuc < oczyStoj) oczyStoj = Mathf.Max(kuc, oczyStoj - (float)dt * (Oczy - OczyKucania) / TKucaniaDol);
            else oczyStoj += (kuc - oczyStoj) * (1 - Mathf.Exp(-(float)dt / 0.18f));
        }
        else oczyStoj = Oczy;
        // skok oczu w jednej klatce (stopień, zmiana postawy) rozłożony na ~0,3 s
        bool wPowietrzu(PostawaZalogi.Stan st) => st is PostawaZalogi.Stan.Leci or PostawaZalogi.Stan.Trzyma;
        if (fotel >= 0) oczyDojscie = Vector3.Zero;
        else if (stanKlatki != postawa.S) oczyDojscie += oczyPrzed - OczyPozaFotelem();
        else if (!wPowietrzu(postawa.S) && Mathf.Abs(ja.Poz.Y - hPrzed) > 0.04f) oczyDojscie.Y += oczyPrzed.Y - OczyPozaFotelem().Y;
        while (meldunki.Count > MaksKomunikatow) meldunki.RemoveAt(0);
    }

    float droga;
    float kamPrzechyl;
    readonly ChodGracza chod = new();
    const float TKucaniaDol = 0.35f;   // s, całe kucanie w dół
    const float OczyKucania = 1.05f, MnoznikKucania = 0.5f;   // m oczy nad stopami (na oko, jak schylony pod belką), chód dwa razy wolniej
    float KucObn => Kuca ? Mathf.Clamp(Oczy - oczyStoj, 0, Oczy - OczyKucania) : 0f;   // płynnie, tak jak kamera
    bool Kuca => Input.IsKeyPressed(Key.Ctrl) && MojFotel() < 0 && postawa.S == PostawaZalogi.Stan.Stoi;
    float oczyStoj = Oczy;   // wysokość oczu stojącego nad stopami, płynnie w górę

    // siadanie i wstawanie: oczy i kierunek patrzenia przechodzą z miejsca na miejsce w 0,4 s; do 2026-12-23 skok w jednej klatce
    const float CzasSiadania = 0.4f;   // s (C)
    Vector3 siadOczy; float siadT = 1;                              // przesunięcie oczu do starego miejsca
    Quaternion obrotPatrz = Quaternion.Identity; float obrotT = 1;   // obrót do starego kierunku (u klienta zaczyna się przed zgodą hosta na fotel)
    Vector3 oczyKlatki; int fotelKlatki = -2;

    readonly BujanieChodu bujanie = new(), niepokojSamolotu = new();

    /// <summary>Raz na klatkę poza fotelem: jak manewry i turbulencja wpływają na chód (g = odczuwane w miejscu gracza).</summary>
    void KrokBujania(double dt, W3 g)
    {
        bool stoi = postawa.S == PostawaZalogi.Stan.Stoi;
        var c = !stoi || Zewnatrz || hud.MenuWidoczne || hud.Pisze ? Vector2.Zero : Wejscie.Chod();
        var kier = new Basis(Vector3.Up, ja.Yaw) * new Vector3(c.X, 0, c.Y);
        bujanie.Krok(dt, g, kier.X, kier.Z, stoi ? Math.Sqrt(chod.VX * chod.VX + chod.VS * chod.VS) : 0, postawa.TrzymaSieStojac);
    }

    /// <summary>Wychylenie oczu idącego, m w układzie samolotu; suwak „Drgania kabiny” skaluje, Komfort kamery wyłącza.</summary>
    Vector3 BujanieOczu() => Ustawienia.D.KomfortKamery || MojFotel() >= 0 || NaZewnatrz || postawa.S != PostawaZalogi.Stan.Stoi
        ? Vector3.Zero : V3(bujanie.Oczy(chod.Faza, ja.Yaw)) * Drgania.Sila;

    void ObrocPlynnie(float yaw, float pitch)
    {
        var bylo = Quaternion.FromEuler(new Vector3(ja.Pitch, ja.Yaw, 0)) * PatrzSiadania();
        ja.Yaw = yaw; ja.Pitch = pitch;
        obrotPatrz = (Quaternion.FromEuler(new Vector3(pitch, yaw, 0)).Inverse() * bylo).Normalized(); obrotT = 0;
    }

    /// <summary>Raz na klatkę, po ruchu gracza: zmiana fotela zaczyna przejście od tego, co było widać w poprzedniej klatce.</summary>
    void KrokSiadania(float dt)
    {
        int f = MojFotel();
        siadT = Mathf.Min(1, siadT + dt / CzasSiadania); obrotT = Mathf.Min(1, obrotT + dt / CzasSiadania);
        if (fotelKlatki != -2 && f != fotelKlatki && !NaZewnatrz)
        {
            siadT = 1;
            var skok = oczyKlatki - OczyModel();
            // dalej to nie siadanie, tylko wybór stanowiska z menu albo zrzut
            if (skok.Length() < 1.6f) { siadOczy = skok; siadT = 0; }
        }
        fotelKlatki = f;
        oczyKlatki = OczyModel();
    }

    static float Reszta(float t) => 1 - Mathf.SmoothStep(0, 1, t);
    Quaternion PatrzSiadania() => obrotT >= 1 ? Quaternion.Identity : Quaternion.Identity.Slerp(obrotPatrz, Reszta(obrotT));

    double poprzWPowietrzu;
    readonly GlowaZalogi glowaCiala = new();

    /// <summary>Ruch głowy od przeciążeń, uderzeń o wodę i siłowania się ze sterami (Sim/GlowaZalogi.cs) oraz wysiłek własnego pilota.</summary>
    void KrokGlowy(float[] t, double dt)
    {
        Drgania.Wysilek = 0;
        if (t.Length < Tel.Ile) { glowaCiala.Reset(); return; }
        if (t[Tel.Pauza] > 0.5f) return;
        double ciag = 0, skret = 0;
        if (MojFotel() is 0 or 1 && Sprawny())
        {   // przy małej prędkości stery są lekkie, od ok. 120 kt pilot ciągnie całym ciałem
            double opor = Math.Clamp((t[Tel.Ias] - 40) / 80, 0, 1);
            ciag = mojeStery.Pochylenie * opor; skret = mojeStery.Przechylenie * opor;
            Drgania.Wysilek = (float)Math.Clamp(Math.Max(Math.Abs(ciag), 0.7 * Math.Abs(skret)) * 1.3 - 0.3, 0, 1);
        }
        var o = OczyModel();
        glowaCiala.Krok(dt, new W3(t[Tel.SilaX], t[Tel.SilaY], t[Tel.SilaZ]), new W3(t[Tel.OmX], t[Tel.OmY], t[Tel.OmZ]), new W3(t[Tel.EpsX], t[Tel.EpsY], t[Tel.EpsZ]),
            new W3(o.X, o.Y, o.Z) - sim.SrodekMasyModelu, qKlatki, ciag, skret, t[Tel.NaWodzie] < 0.5f);
    }

    /// <summary>Ile ruchu głowy widać: suwak „Drgania kabiny” razy stanowisko; Komfort kamery, celownik bombowy i skrzydło = 0.</summary>
    float SilaRuchuGlowy()
    {
        if (Ustawienia.D.KomfortKamery || celownikWidok || NaZewnatrz) return 0;
        int f = MojFotel();
        // przy km mało: oko musi zostać na linii celownika; stojący mniej, bo przechyla go PrzechylKamery, a leżący i lecący wcale
        float st = f >= 0 ? BronFotela(f) >= 0 ? 0.25f : 1f : postawa.S == PostawaZalogi.Stan.Stoi ? 0.5f : 0f;
        return st * Drgania.Sila;
    }

    /// <summary>Przechył głowy stojącego/leżącego/lecącego w stronę, w którą ciągnie odczuwane g (Sim/PostawaZalogi.cs):
    /// stojący w przechyle i przy zataczaniu do 20°, wiszący 10°, leżący na boku 18°, lecący do 30°. Ustawienia → Komfort kamery wyłącza.</summary>
    Basis PrzechylKamery(float dt)
    {
        float cel = 0;
        if (MojFotel() < 0 && !Ustawienia.D.KomfortKamery)
        {
            var g = postawa.G;
            float prawo = (float)((g.X * Math.Cos(ja.Yaw) - g.Z * Math.Sin(ja.Yaw)) / Jedn.G);   // g w prawo względem patrzenia
            float st = Mathf.DegToRad(postawa.S switch { PostawaZalogi.Stan.Stoi => 20, PostawaZalogi.Stan.Trzyma => 10, _ => 0 });   // leżący i lecący: obraz obraca samo ciało (ObrotCiala)
            cel = Mathf.Clamp(prawo * st * 2, -st, st);
            if (postawa.S == PostawaZalogi.Stan.Stoi && postawa.Bok < (postawa.NaWodzie ? 0.15 : 0.08) || MojaPow() >= 0) cel = 0;
        }
        if (!Sprawny() && !Ustawienia.D.KomfortKamery)   // bezwładna głowa opada na bok
            cel = MojFotel() >= 0 ? Mathf.DegToRad(24) * (kamPrzechyl < 0 ? -1 : 1) : 0;   // poza fotelem kładzie go ObrotCiala
        kamPrzechyl += (cel - kamPrzechyl) * Mathf.Min(1, dt / 0.35f);
        float kop = Ustawienia.D.KomfortKamery ? 0 : ranyEkran.Kopniecie;
        return Mathf.Abs(kamPrzechyl) < 1e-4f && kop < 1e-4f ? Basis.Identity : new Basis(new Vector3(0, 0, 1), -kamPrzechyl - kop) * new Basis(Vector3.Right, -kop);
    }
    readonly PostawaZalogi postawa = new();
    double oddechCd;

    int sprezynowy = -1;

    public override void _UnhandledInput(InputEvent e)
    {
        if (!gra || hud.MenuWidoczne) return;
        if (NaprawaWejscie(e) || CelownikWejscie(e) || LornetkaWejscie(e) || DrazekWejscie(e)) return;
        if (!Sprawny() && e is InputEventMouseButton { ButtonIndex: MouseButton.Left or MouseButton.Right }) return;   // nieprzytomny i zabity nie klika
        // kabina: LPM klik / przeciąganie dźwigni, PPM w dół, kółko ±
        if (e is InputEventMouseButton kb && !Zewnatrz)
        {
            if (!kb.Pressed && sprezynowy >= 0 && kb.ButtonIndex is MouseButton.Left or MouseButton.Right)
            {   // przełącznik ze sprężyną (MANUAL zbiornika skrzydła): po puszczeniu wraca
                var ds = Kabina.Def[sprezynowy];
                if (ds.Sprezyna < 0 || sys.K.Poz(sprezynowy) == ds.Sprezyna) UstawElement(sprezynowy, ds.SprezynaDo);
                sprezynowy = -1;
            }
            if (kb.ButtonIndex == MouseButton.Left && !kb.Pressed && przeciagany >= 0)
            {
                if (Kabina.Def[przeciagany].Rodzaj == RodzajEl.Chwilowy) UstawElement(przeciagany, 0);
                przeciagany = -1;
            }
            else if (kb.Pressed && celEl >= 0)
            {
                var d = Kabina.Def[celEl];
                if (KlikKuchni(d.Id, kb.ButtonIndex)) return;
                if (d.MaSprezyne && kb.ButtonIndex is MouseButton.Left or MouseButton.Right) sprezynowy = celEl;
                if (kb.ButtonIndex == MouseButton.Left)
                {
                    if (celEl == IOgien) GasnicaOdruch();
                    if (d.Rodzaj == RodzajEl.Przelacznik) KlikKabiny(celEl, 1, true);
                    else { przeciagany = celEl; przeciaganyV = sys.K.W[celEl]; if (d.Rodzaj == RodzajEl.Chwilowy && celEl != IOgien) UstawElement(celEl, 1); }   // ogień: GasnicaKlatka, bo gasi strumień z gaśnicy w ręku
                }
                else if (kb.ButtonIndex == MouseButton.Right) { KlikKabiny(celEl, -1, d.N == 2); return; }
                if (kb.ButtonIndex == MouseButton.Left) return;
            }
            // kółko: przybliżenie (w trakcie przeciągania pokrętła — dokładne ustawianie), środkowy = bez przybliżenia
            if (kb.Pressed && kb.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown)
            {
                int kr = kb.ButtonIndex == MouseButton.WheelUp ? 1 : -1;
                if (przeciagany >= 0) { KlikKabiny(przeciagany, kr, false); przeciaganyV = sys.K.W[przeciagany]; }
                else zoomFov = Mathf.Clamp(zoomFov * (kr > 0 ? 0.85f : 1 / 0.85f), 15f, Math.Max(70f, Ustawienia.D.PoleWidzenia));
                return;
            }
            if (kb.Pressed && kb.ButtonIndex == MouseButton.Middle) { zoomFov = Ustawienia.D.PoleWidzenia; return; }
        }
        if (e is InputEventMouseMotion md && przeciagany >= 0)
        {   // przeciąganie dźwigni / pokrętła: ruch myszy w górę = więcej (przepustnice do przodu)
            var d = Kabina.Def[przeciagany];
            if (d.Rodzaj == RodzajEl.Ciagly)
            {
                // strojenie odbiorników radia: pasmo kilku kHz na skali tysięcy kHz — pokrętło z przekładnią (10× wolniej)
                // dźwignie kwadrantu: im mocniej dokręcone tarcie, tym ciężej (wolniej) idą; sprzęgło TARCIE_ZW zwalnia
                float opor = d.Id.StartsWith("PRZEP_") || d.Id.StartsWith("OBR_") ? 1 + 2 * sys.TarcieEf : 1;
                przeciaganyV += (-md.Relative.Y + md.Relative.X * 0.5f) * (d.Max - d.Min) / (StrojenieRadia(d.Id) ? 2600f : 260f * opor);
                przeciaganyV = Mathf.Clamp(przeciaganyV, d.Min, d.Max);
                if (d.Id == "KURS_AP") przeciaganyV = Mathf.PosMod(przeciaganyV, 360);
                UstawElement(przeciagany, przeciaganyV);
            }
            return;
        }
        if (e is InputEventMouseMotion mm && Input.MouseMode == Input.MouseModeEnum.Captured)
        {
            // czułość i odwrócenie osi z menu Ustawienia
            var mysz = mm.Relative * (float)Ustawienia.D.CzuloscMyszy * new Vector2(1, Ustawienia.D.OdwrocY ? -1 : 1);
            if (widok3)
            {
                poscigYaw = Mathf.Wrap(poscigYaw - mysz.X * 0.004f, -Mathf.Pi, Mathf.Pi);
                poscigPitch = Mathf.Clamp(poscigPitch - mysz.Y * 0.004f, -1.3f, 1.3f);
            }
            else if (kameraZewn)
            {
                orbitaYaw -= mysz.X * 0.004f;
                orbitaPitch = Mathf.Clamp(orbitaPitch + mysz.Y * 0.004f, -1.4f, 1.4f);
            }
            else
            {
                float czul = 0.003f * (WidokLornetki ? FovLornetki : fovAkt) / Ustawienia.D.PoleWidzenia;   // przy przybliżeniu wolniej
                ja.Yaw -= mysz.X * czul;
                ja.Pitch = Mathf.Clamp(ja.Pitch - mysz.Y * czul, -1.4f, 1.4f);
                if (MojFotel() is int f && f >= 0 && KluczeFoteli[f] != "turret_dorsal")   // grzbietowa: pełne 360°
                    ja.Yaw = KierFoteli[f] + Mathf.Clamp(Mathf.Wrap(ja.Yaw - KierFoteli[f], -Mathf.Pi, Mathf.Pi), -2.6f, 2.6f);
            }
        }
        if (e is InputEventMouseButton mp && mp.Pressed && widok3)
        {
            if (mp.ButtonIndex == MouseButton.WheelUp) poscigOdl = Mathf.Max(20, poscigOdl * 0.9f);
            if (mp.ButtonIndex == MouseButton.WheelDown) poscigOdl = Mathf.Min(300, poscigOdl * 1.1f);
            if (mp.ButtonIndex == MouseButton.Middle) { poscigYaw = 0; poscigPitch = -0.12f; }
        }
        if (e is InputEventMouseButton mb && mb.Pressed && kameraZewn && !widok3)
        {
            if (mb.ButtonIndex == MouseButton.WheelUp) orbitaOdl = Mathf.Max(12, orbitaOdl * 0.9f);
            if (mb.ButtonIndex == MouseButton.WheelDown) orbitaOdl = Mathf.Min(600, orbitaOdl * 1.1f);
        }
    }

    void Polecenia()
    {
        if (hud.MenuWidoczne) return;
        if (siec.Gracze.Count > 1 && MojFotel() is not (0 or 1) && (Input.IsActionJustPressed("reset_woda") || Input.IsActionJustPressed("reset_powietrze")
            || Input.IsActionJustPressed("masa") || Input.IsActionJustPressed("stan_morza") || Input.IsActionJustPressed("pauza")
            || Input.IsActionJustPressed("awarie_losowe") || Input.IsActionJustPressed("awaria_teraz") || Input.IsActionJustPressed("napraw") || Input.IsActionJustPressed("zimny_start") || Input.IsActionJustPressed("wrog_teraz")))
            meldunki.Add(("Polecenia testowe (F2–F9, 7/Home, P) działają tylko z fotela pilota lub drugiego pilota.", czasGry));
        if (siec.Gracze.Count > 1 && MojFotel() is not (0 or 1) && (Input.IsActionJustPressed("kotwica") || Input.IsActionJustPressed("ponton") && !PrzyLukuTratwy(ja)
            || Input.IsActionJustPressed("opusc_samolot") || Input.IsActionJustPressed("ponton_odczep")))
            meldunki.Add(("Kotwicę, ponton i opuszczenie samolotu zarządza pilot albo drugi pilot (z fotela).", czasGry));
        if (Input.IsActionJustPressed("reset_woda")) siec.WyslijPolecenie(Siec.PolResetWoda, 0);
        if (Input.IsActionJustPressed("reset_powietrze")) siec.WyslijPolecenie(Siec.PolResetPowietrze, 0);
        if (Input.IsActionJustPressed("masa")) siec.WyslijPolecenie(Siec.PolMasa, 0);
        if (Input.IsActionJustPressed("stan_morza")) siec.WyslijPolecenie(Siec.PolMorze, 0);
        if (Input.IsActionJustPressed("pauza")) siec.WyslijPolecenie(Siec.PolPauza, 0);
        if (Input.IsActionJustPressed("awarie_losowe")) siec.WyslijPolecenie(Siec.PolAwarieLosowe, 0);
        if (Input.IsActionJustPressed("awaria_teraz")) siec.WyslijPolecenie(Siec.PolAwariaTeraz, 0);
        if (Input.IsActionJustPressed("napraw")) siec.WyslijPolecenie(Siec.PolNapraw, 0);
        if (Input.IsActionJustPressed("zimny_start")) siec.WyslijPolecenie(Siec.PolZimnyStart, 0);
        if (Input.IsActionJustPressed("wrog_teraz")) siec.WyslijPolecenie(Siec.PolWrog, 0);
        if (Input.IsActionJustPressed("pokaz_awarie")) siec.WyslijPolecenie(Siec.PolPokazAwarie, 0);
        if (Input.IsActionJustPressed("kotwica")) siec.WyslijPolecenie(Siec.PolKotwica, 0);
        if (Input.IsActionJustPressed("ponton")) siec.WyslijPolecenie(Siec.PolPonton, 0);
        if (Input.IsActionJustPressed("opusc_samolot")) siec.WyslijPolecenie(Siec.PolOpusc, 0);
        if (Input.IsActionJustPressed("ponton_odczep")) siec.WyslijPolecenie(Siec.PolPontonOdczep, 0);
        if (Input.IsActionJustPressed("hud_tel")) hudTel = !hudTel;
        if (Input.IsActionJustPressed("hud_caly")) hud.Czysty = !hud.Czysty;
    }

    /// <summary>Nowa misja po zakończonej: nowy sektor, samolot na kotwicy przy bazie, jak na początku (domyślnie zimny).</summary>
    void NowyLotPoMisji()
    {
        sys.Misja = new Misja(System.Environment.TickCount); sys.Ponton.Reset();
        sim.UstawNaWodzie(startSamolotu, Sim.Pogoda.WiatrZ * Jedn.Deg); sim.ZakotwiczPrzedLotem();
        if (startZimny) { sys.PoUstawieniu(sim, false); sys.ZimnyCiemny(sim); } else sys.Gotowy(sim, false);
    }

    void NaPolecenie(int rodzaj, int arg, long kto)
    {
        // polecenia testowe (F2–F9, P) tylko z foteli pilotów: przy 5 graczach ktoś przy radiu mógłby przypadkiem zresetować lot
        if (rodzaj is not (Siec.PolOmowione or Siec.PolKartka or Siec.PolRyba or Siec.PolSkok or Siec.PolUderzenie or Siec.PolZdejmij or Siec.PolOpatrz or Siec.PolApteczka or Siec.PolKoc or Siec.PolKuchnia or Siec.PolAmunicja or Siec.PolRozruch or Siec.PolPokazAwarie or Siec.PolDepesza or Siec.PolNamiar or Siec.PolKontakt or Siec.PolCelownik or Siec.PolBot or Siec.PolKurs) && siec.Gracze.Count > 1
            && !(siec.Gracze.TryGetValue(kto, out var gk) && (gk.Fotel is 0 or 1 || rodzaj == Siec.PolPonton && PrzyLukuTratwy(gk)))) return;
        switch (rodzaj)
        {
            case Siec.PolKurs: boty.KursOdNawigatora(arg, sim, sys); break;
            case Siec.PolOmowione: if (arg != 0) omowili.Add(kto); else omowili.Remove(kto); break;
            case Siec.PolKartka: KartkaHost(kto); break;
            case Siec.PolRyba: RybaHost(kto, arg); break;
            case Siec.PolBot: if (arg >= 0 && arg < BotyRozkazy.Wszystkie.Length) boty.Rozkaz(arg, sys, sim); break;
            case Siec.PolZdejmij: ZdejmijZabitego(kto, arg); break;
            case Siec.PolOpatrz: OpatrzHost(kto, arg); break;
            case Siec.PolAmunicja: PolecenieAmunicji(kto, arg); break;
            case Siec.PolApteczka: PolecenieApteczki(kto, arg); break;
            case Siec.PolKoc: PolecenieKoca(kto, arg); break;
            case Siec.PolKuchnia: PolecenieKuchni(kto, arg); break;
            case Siec.PolUderzenie: RanyUderzenie(kto, arg / 100.0); break;
            case Siec.PolSkok: SkokHost(kto, arg); break;
            case Siec.PolResetWoda:
                if (sys.Misja.Etap == EtapMisji.Koniec)   // po wykonanej misji: nowy lot od bazy, nowy sektor
                {
                    NowyLotPoMisji(); Reset(); break;
                }
                sim.UstawNaWodzie(new W3(sim.Poz.X, 0, sim.Poz.Z), Sim.Pogoda.WiatrZ * Jedn.Deg); sim.ZakotwiczPrzedLotem();
                sys.Gotowy(sim, false);   // reset w trakcie lotu = szybki, silniki pracują
                Reset(); break;
            case Siec.PolResetPowietrze:
                sim.UstawWPowietrzu(new W3(sim.Poz.X, 3000 * Jedn.Ft, sim.Poz.Z), Sim.Pogoda.WiatrZ * Jedn.Deg, 140); sys.Gotowy(sim, true); Reset(); break;
            case Siec.PolRozruch:
                if (arg is 0 or 1) sys.UruchomSilnik(arg, sim);
                else { sys.UruchomSilnik(0, sim); sys.UruchomSilnik(1, sim); }
                break;
            case Siec.PolAwarieLosowe:
                sys.LosoweAwarie = !sys.LosoweAwarie;
                siec.WyslijMeldunek(sys.LosoweAwarie ? "Losowe awarie: WŁĄCZONE (pierwsza po kilku minutach lotu)." : "Losowe awarie: wyłączone.");
                break;
            case Siec.PolAwariaTeraz:
                var a = sys.LosowaAwaria(sim);
                siec.WyslijMeldunek(a == null ? "Brak kolejnych awarii do wylosowania." : "Wylosowano awarię (bez podpowiedzi — szukajcie objawów).");
                break;
            case Siec.PolWrog:
                siec.WyslijMeldunek(sys.WrogTeraz(sim)); break;
            case Siec.PolOkretBlisko:
                if (sys.Misja.Etap == EtapMisji.Koniec) { sys.Misja = new Misja(System.Environment.TickCount); sys.Ponton.Reset(); }
                if (sim.NaWodzie) { sim.UstawWPowietrzu(new W3(sim.Poz.X, 1500 * Jedn.Ft, sim.Poz.Z), Sim.Pogoda.WiatrZ * Jedn.Deg, 140); sys.Gotowy(sim, true); Reset(); }
                siec.WyslijMeldunek(sys.Misja.OkretWPoblizu(sim, sys)); break;
            case Siec.PolUrwij: UrwijKolejna(); break;
            case Siec.PolNapraw:
                sys.Napraw(sim); sim.Napraw(); siec.WyslijMeldunek("Wszystkie awarie naprawione."); break;
            case Siec.PolZimnyStart:
                sim.UstawNaWodzie(new W3(sim.Poz.X, 0, sim.Poz.Z), Sim.Pogoda.WiatrZ * Jedn.Deg); sim.ZakotwiczPrzedLotem(); sys.PoUstawieniu(sim, false); sys.ZimnyCiemny(sim); Reset();
                siec.WyslijMeldunek("Zimny start: wszystko wyłączone. Rozruch wg wiersza TY: mechanik akumulatory, agregat, szyny, paliwo; piloci zapłon BOTH; U — mechanik komputerowy uruchamia silniki.");
                break;
            case Siec.PolDepesza:
                sys.NadajDepesze(arg); break;
            case Siec.PolNamiar:
                var nr = sys.ZdejmijNamiar(sim);
                siec.WyslijMeldunek(nr.Meldunek);
                if (nr.Ok) siec.WyslijZdarzenie(Siec.ZdNamiar, (int)Math.Round(nr.Rzecz * 10) % 3600 + 10000 * nr.Stacja + (nr.Pewny ? 100000 : 0));
                break;
            case Siec.PolKontakt:
                var kr = sys.ZglosKontakt(sim);
                siec.WyslijMeldunek(kr.Meldunek);
                if (kr.Ok && kr.Punkt >= 0) siec.WyslijZdarzenie(Siec.ZdPozycja, (int)Math.Round(kr.Rzecz * 10) % 3600 + 3600 * (Math.Min((int)Math.Round(kr.OdlMm * 10), 1999) + 2000 * kr.Punkt));
                else if (kr.Ok) siec.WyslijZdarzenie(Siec.ZdKontakt, (int)Math.Round(kr.Rzecz * 10) % 3600 + 10000 * (int)Math.Round(kr.OdlMm * 10) + 10000000 * ((int)Math.Round(kr.Wzgl) % 360));
                break;
            case Siec.PolCelownik:
                siec.WyslijMeldunek(sys.UstawCelownik(arg, sim)); break;
            case Siec.PolPonton:
                siec.WyslijMeldunek(sys.Ponton.Przelacz(sim)); break;
            case Siec.PolOpusc:
                siec.WyslijMeldunek(sys.Ponton.Opusc(sim, IluZalogi()) + (sys.Misja.Awaryjne && sys.Misja.CzasRatunku < 0 ? " SOS nie był potwierdzony." : "")); break;
            case Siec.PolPontonOdczep:
                siec.WyslijMeldunek(sys.Ponton.Odczep()); break;
            case Siec.PolKotwica:
                siec.WyslijMeldunek(sim.KotwicaPrzelacz());
                if (!sim.KotwicaOp && KtoNaZewnatrz() is { Length: > 0 } poza) siec.WyslijMeldunek($"Uwaga, poza samolotem: {poza}.");
                break;
            case Siec.PolPokazAwarie:
                siec.WyslijMeldunek(sys.Awarie.Count == 0 ? "Aktywne awarie: brak." : "Aktywne awarie: " + string.Join(", ", sys.Awarie)); break;
            case Siec.PolMasa:
                indMasy = (indMasy + 1) % masy.Length; sim.Inicjuj(masy[indMasy]); sim.Napraw(); break;
            case Siec.PolMorze:
                indMorza = (indMorza + 1) % morza.Length; Ocean.UstawStan(morza[indMorza]); break;
            case Siec.PolPauza:
                pauza = !pauza; break;
        }
    }

    void Reset()
    {
        prevPoz = sim.Poz; prevQ = sim.Q;
        siec.WyslijZdarzenie(Siec.ZdReset, 0);
    }

    void NaZdarzenie(int rodzaj, int arg)
    {
        if (rodzaj == Siec.ZdReset)
        {
            foreach (var k in kawalki) k.Wezel.QueueFree();
            foreach (var k in odlamki) k.Wezel.QueueFree();
            kawalki.Clear(); odlamki.Clear(); mojeSteryZainicjowane = false; Wejscie.Drazek.Srodek();
            if (!naBazie || rejs is { Powrot: false }) PozaReset();   // kto jest w bazie albo do niej płynie, zostaje na odprawę
            ResetAmunicji(); ResetKuchni(); ResetApteczek(true);
        }
        if (rodzaj == Siec.ZdAmunicja) DostawaAmunicji(arg);
        if (rodzaj == Siec.ZdUrwanie) { DodajKawalek(arg, 0); dzwiek.Trzask(1.0f); }
        if (rodzaj == Siec.ZdPlywak) { DodajKawalek(arg, 1); dzwiek.Trzask(0.6f); }
        if (rodzaj == Siec.ZdCzesc) { int r = arg / 2 % 8; DodajKawalek(arg & 1, r, arg / 16); dzwiek.Trzask(r is Samolot.CzescSkrzydlo or Samolot.CzescGondola ? 1f : 0.8f); }
        if (rodzaj == Siec.ZdKontakt)   // punkt kontaktu radarowego od pozycji zliczonej (nawigator) i dane dla radia
        {
            float rz = arg % 10000 / 10f, mm = arg / 10000 % 1000 / 10f; int wz = arg / 10000000;
            double cz = ostatniaTel is { Length: > Tel.Zegar } ? ostatniaTel[Tel.Zegar] : 0;
            nawig.DodajKontakt(rz, mm, cz);
            ostatniKontakt = (rz, mm, wz, cz);
            Dziennik(ostatniaTel, "RDR", $"kontakt radarowy: okręt {rz:000}° rzecz., {mm:F1} Mm (od dziobu {wz:000}°)");
        }
        if (rodzaj == Siec.ZdPozycja)   // radar podał namiar i odległość znanego punktu (baza, atol): pozycja do przyjęcia na arkuszu
        {
            float rz = arg % 3600 / 10f, mm = arg / 3600 % 2000 / 10f; int punkt = arg / 7200000;
            if (punkt <= Atole.Lista.Length)
                nawig.PozycjaZRadaru(punkt == 0 ? Vector2.Zero : new Vector2((float)Atole.Lista[punkt - 1].X, (float)Atole.Lista[punkt - 1].Z), rz, mm, ostatniaTel is { Length: > Tel.Zegar } ? ostatniaTel[Tel.Zegar] : 0);
        }
        if (rodzaj == Siec.ZdNamiar)   // linia namiaru od pozycji zliczonej w chwili meldunku (każdy gracz u siebie)
        {
            nawig.DodajNamiar(arg % 10000 / 10f, arg / 10000 % 10, arg >= 100000, ostatniaTel is { Length: > Tel.Zegar } ? ostatniaTel[Tel.Zegar] : 0);
            int stn = arg / 10000 % 10; float rzn = arg % 10000 / 10f;
            Dziennik(ostatniaTel, "DZ", $"namiar {(stn == Systemy.StacjaOkret ? "OKRĘT" : stn == 0 ? "BZ" : "stacja")} {rzn:000}°/{(rzn + 180) % 360:000}°{(arg >= 100000 ? "" : " (niewyraźny)")}");
        }
    }

    bool Zewnatrz => kameraZewn || widok3;

    // ---------------- kamera z trzeciej osoby: za samolotem ----------------
    // Podąża za kursem i pochyleniem z lekkim opóźnieniem; przechylenie bierze tylko w części (horyzont nie wiruje).
    // Mysz rozgląda się wokół samolotu (względem jego osi), kółko oddala, środkowy przycisk wraca za ogon.
    (W3, Basis) KameraPoscig(W3 poz, Quaternion qG, double czas, float dt)
    {
        if (poscigStart) { poscigQ = qG; poscigStart = false; }
        poscigQ = poscigQ.Slerp(qG, 1 - Mathf.Exp(-dt * 3.5f)).Normalized();
        var b = new Basis(poscigQ);
        var przod = -b.Z;
        if (Mathf.Abs(przod.Y) > 0.98f) przod = (przod + b.Y * 0.05f).Normalized();
        var gora = (b.Y * 0.3f + Vector3.Up * 0.7f).Normalized();
        var baza = Basis.LookingAt(przod, gora) * new Basis(Vector3.Up, poscigYaw) * new Basis(Vector3.Right, poscigPitch);
        var off = baza * new Vector3(0, 0, poscigOdl) + baza.Y * (poscigOdl * 0.06f);
        var kam = poz + new W3(off.X, off.Y, off.Z);
        double eta = Ocean.Wysokosc(kam.X, kam.Z, czas);
        if (kam.Y < eta + 1.5)
        {
            kam.Y = eta + 1.5;
            var cel = new Vector3((float)(poz.X - kam.X), (float)(poz.Y - kam.Y), (float)(poz.Z - kam.Z));
            baza = Basis.LookingAt(cel.Normalized(), Vector3.Up);
        }
        return (kam, baza);
    }

    // ---------------- awatary graczy (inni zawsze, własny w widoku z 3. osoby i z zewnątrz) ----------------
    readonly SladyRan slady = new();
    bool byliRanni;
    void AktualizujAwatary()
    {
        bool ranni = MojaRana() > 0;
        PacjenciTest();
        foreach (var g in siec.Gracze.Values.Concat(siec.Boty.Values))
        {
            if (g.Id == siec.MojeId) continue;
            if (!awatary.TryGetValue(g.Id, out var a))
            {
                a = ZrobAwatar(g.Nazwa);
                wnetrze.AddChild(a);
                awatary[g.Id] = a;
            }
            var przed = a.Position;
            if (WTratwie(g)) AwatarWTratwie(a, g);
            else if (g.Fotel < 0 && PozaSamolotem.KodSwiata(g.Postawa)) AwatarWSwiecie(a, g.Postawa, GdzieGracz(g), g.Yaw, g.Pitch, g.Obnizenie, g.Id, true);
            else if (g.Fotel < 0 && g.Postawa >= PozaSamolotem.KodStoi) AwatarPoza(a, g.Postawa, g.Poz, g.Yaw, g.Pitch);
            else if (g.Fotel < 0 && g.Postawa >= 4) AwatarNaPow(a, g.Postawa - 4, g.Srodek, g.Yaw, g.Pitch, g.Obnizenie);
            else if (!RagdollAwatara(a, g.Fotel < 0 ? g.Postawa : (byte)0, g.Poz, g.Srodek, g.Yaw, g.Sprawny, g.Fotel, g.Pitch))
            {   // stojący: przykucnięty przy dużym g (InfoGracza.Obnizenie)
                a.GetNodeOrNull<PostacModel>("Model")?.KrokSpoczynku(g.Spoczynek, (float)GetProcessDeltaTime());
                UstawAwatar(a, g.Fotel, g.Poz, g.Yaw, g.Pitch, true, Mathf.Max(0.9f, OczyAwatara(g.Poz) - (g.Fotel < 0 ? g.Obnizenie : 0)));
                // pozy przychodzą ok. 20 razy/s: chodzącego wygładzamy, żeby nie skakał (skok > 2 m = przejście do fotela, bez wygładzania)
                bool idzie = g.Fotel < 0 && przed.DistanceTo(a.Position) < 2;
                if (idzie) a.Position = przed.Lerp(a.Position, 1 - Mathf.Exp(-14f * (float)GetProcessDeltaTime()));
                if (g.Id > 0 && g.Fotel >= 0 && g.Fotel < KluczeFoteli.Count && KluczeFoteli[g.Fotel].StartsWith("waist") && g.Srodek.Length() < 0.5f) a.Position += g.Srodek;   // strzelec na pasie
                KrokiAwatara(a, idzie ? przed.DistanceTo(a.Position) : 0, g.Zdr.Utyka);
                PozaEmocji(a, g);
                PozaRannego(a, g.Zdr);
                Balans(a, g.Fotel, g.Poz);
                WstajeAwatar(a, g.Fotel);
            }
            slady.Postaci(a, g, wnetrze, wn, (float)GetProcessDeltaTime());
            if (g.Zdr.Stopien > 0) ranni = true;
            Latarka.Ustaw(a.GetNodeOrNull<SpotLight3D>("Biodra/Glowa/Latarka"), g.Latarka, swiat.Adaptacja);
            if (a.GetNodeOrNull<Label3D>("Nazwa") is Label3D l)
            {
                int fb = g.Id < 0 ? (int)(-100 - g.Id) : g.Fotel;   // bot przy naprawie stoi, ale podpis ma stanowiska
                string tekst = fb >= 0 && fb < NazwyFoteli.Count ? $"{g.Nazwa}\n{NazwyFoteli[fb]}" : g.Nazwa;
                // nastrój bota widać przy nim dopiero, gdy jest z nim źle (reszta: kartka pod Tab)
                if (g.Id < 0 && !g.Sprawny) tekst += g.Zdr.Zabity ? "\nNIE ŻYJE" : g.Zdr.Krwawiacy ? "\nNIEPRZYTOMNY, krwawi" : "\nNIEPRZYTOMNY";
                else if (g.Id < 0 && g.Zdr.Krwawiacy) tekst += "\nkrwawi";
                else if (g.Id < 0 && (Emocje.CzyZastygl(g.Emocja) || Emocje.Rozpakuj(g.Emocja).Nastroj is Nastroj.Przerazony or Nastroj.Przybity)) tekst += $"\n{OpisNastroju(g.Emocja)}";
                if (l.Text != tekst) l.Text = tekst;
                l.Visible = !hud.Czysty;
            }
        }
        foreach (var id in new List<long>(awatary.Keys))
            if (!siec.Gracze.ContainsKey(id) && !(id < 0 && siec.Boty.ContainsKey((int)(-100 - id))) || id == siec.MojeId) { ragdolle.Remove(awatary[id]); wstajacy.Remove(awatary[id]); slady.Zapomnij(awatary[id]); kroki.Remove(awatary[id]); balans.Remove(awatary[id]); plywacy.Remove(awatary[id]); skoczkowie.Remove(awatary[id]); awatary[id].QueueFree(); awatary.Remove(id); }

        if (byliRanni && !ranni) slady.Sprzatnij();
        byliRanni = ranni;

        if (awatarTestPoz is Vector3 tp)
        {
            if (awatarTest == null) { awatarTest = ZrobAwatar("test"); wnetrze.AddChild(awatarTest); }
            UstawAwatar(awatarTest, -1, tp, Mathf.Pi, 0, true, OczyAwatara(tp));
            Balans(awatarTest, -1, tp);
            Latarka.Ustaw(awatarTest.GetNodeOrNull<SpotLight3D>("Biodra/Glowa/Latarka"), ja.Latarka, swiat.Adaptacja);
        }

        bool widac = Zewnatrz;
        if (widac && mojAwatar == null) { mojAwatar = ZrobAwatar(""); wnetrze.AddChild(mojAwatar); }
        if (mojAwatar != null)
        {
            mojAwatar.Visible = widac;
            if (widac && zew is { S: PozaSamolotem.Stan.Tratwa }) AwatarWTratwie(mojAwatar, ja);
            else if (widac && WSwiecie) AwatarWSwiecie(mojAwatar, zew!.Kod(false), zew.Swiat, ja.Yaw, ja.Pitch, zew.Siedzi >= 0 ? zew.Siedzi : (float)zew.Wypelnienie, siec.MojeId, false);
            else if (widac && NaZewnatrz) AwatarPoza(mojAwatar, zew!.Kod(wed.WWodzie), ja.Poz, ja.Yaw, ja.Pitch);
            else if (widac && MojFotel() < 0 && postawa.Kod >= 4) AwatarNaPow(mojAwatar, postawa.Kod - 4, V3(postawa.Srodek), ja.Yaw, ja.Pitch, (float)postawa.ObnizenieOczu);
            else if (widac && !RagdollAwatara(mojAwatar, MojFotel() < 0 ? (byte)postawa.S : (byte)0, ja.Poz, ja.Srodek, ja.Yaw, Sprawny(), MojFotel(), ja.Pitch))
            {
                UstawAwatar(mojAwatar, MojFotel(), ja.Poz, ja.Yaw, ja.Pitch, true, Mathf.Max(0.9f, OczyAwatara(ja.Poz) - (MojFotel() < 0 ? (float)postawa.ObnizenieOczu + KucObn : 0)));
                Balans(mojAwatar, MojFotel(), ja.Poz);
                WstajeAwatar(mojAwatar, MojFotel());
            }
            Latarka.Ustaw(mojAwatar.GetNodeOrNull<SpotLight3D>("Biodra/Glowa/Latarka"), widac ? ja.Latarka : Latarka.Wylaczona, swiat.Adaptacja);
        }
        if (mojAwatar != null && widac && siec.Gracze.TryGetValue(siec.MojeId, out var mg)) slady.Postaci(mojAwatar, mg, wnetrze, wn, (float)GetProcessDeltaTime());
        AmunicjaWidok(); ApteczkaWidok(); KuchniaWidok();
        // własna latarka w widoku z oczu: przy kamerze (świeci tam, gdzie patrzysz, także przy rozglądaniu Alt)
        latarkaOczu ??= Latarka.Zrob(kamera, false);
        Latarka.Ustaw(latarkaOczu, widac ? Latarka.Wylaczona : ja.Latarka, swiat.Adaptacja);
    }

    /// <summary>Awatar stojący na burcie, suficie albo grodzi: zwykła postać z krokami, obrócona razem z powierzchnią.</summary>
    void AwatarNaPow(Node3D a, int os, Vector3 srodek, float yaw, float pitch, float obnizenie)
    {
        if (os >= PostawaZalogi.Osie.Length) return;
        if (ragdolle.Remove(a)) PrzywrocCzesci(a);
        var poz = a.Position; var q = a.Basis.GetRotationQuaternion();
        UstawAwatar(a, -1, Vector3.Zero, yaw, pitch, true, Mathf.Max(0.62f, Oczy - obnizenie));
        float k = 1 - Mathf.Exp(-10f * (float)GetProcessDeltaTime());
        var celQ = ObrotNaPow(os) * new Quaternion(Vector3.Up, yaw);
        var cel = srodek + V3(PostawaZalogi.Osie[os]) * (float)PostawaZalogi.R;
        bool blisko = poz.DistanceTo(cel) < 2;
        a.Basis = new Basis(blisko ? q.Slerp(celQ, k).Normalized() : celQ);
        a.Position = blisko ? poz.Lerp(cel, k) : cel;
        KrokiAwatara(a, blisko ? poz.DistanceTo(a.Position) : 0);
    }

    readonly Dictionary<Node3D, Vector2> balans = new();
    double? przechylTest;

    /// <summary>Widać, że samolot się kładzie: stojący balansuje całym ciałem przeciw przechyłowi (do 22°), siedzącego w pasach
    /// przegina tułowiem w stronę, w którą ciągnie (do 14°). Kąty i czas zgadnięte. Strzelców w wieżyczkach nie rusza —
    /// siedzą ciasno w obudowie. Wołać na końcu, po ustawieniu pozy.</summary>
    void Balans(Node3D a, int fotel, Vector3 stopy)
    {
        if (fotel >= 0 && KluczeFoteli[fotel].StartsWith("turret")) return;
        var cel = Vector2.Zero;
        if (ostatniaTel is { } tp && tp.Length >= Tel.Ile)
        {
            var r = W((fotel >= 0 ? Fotele[fotel] : stopy + Vector3.Up)) - sim.SrodekMasyModelu;
            var g = PostawaZalogi.Odczuwana(PostawaZalogi.Sila(new W3(tp[Tel.SilaX], tp[Tel.SilaY], tp[Tel.SilaZ]), qKlatki), new W3(tp[Tel.OmX], tp[Tel.OmY], tp[Tel.OmZ]), new W3(tp[Tel.EpsX], tp[Tel.EpsY], tp[Tel.EpsZ]), r);
            float pion = Mathf.Max((float)-g.Y, 0.3f * 9.81f);
            var bok = new Vector2((float)g.X, (float)g.Z) / pion;   // tg odchylenia, w stronę ciągnięcia
            float max = Mathf.DegToRad(fotel >= 0 ? 14 : 22), l = bok.Length();
            if (l > 0.03f) cel = bok / l * Mathf.Min(max, Mathf.Atan(l)) * (fotel >= 0 ? 1 : -1);
        }
        var w = balans.GetValueOrDefault(a);
        w += (cel - w) * (1 - Mathf.Exp(-(float)GetProcessDeltaTime() / 0.25f));
        balans[a] = w;
        float kat = w.Length();
        if (kat < 0.01f) return;
        var q = new Basis(new Vector3(w.Y, 0, -w.X) / kat, kat);   // głowa idzie w stronę w (X, Z)
        if (fotel < 0) a.Basis = q * a.Basis;
        else if (a.GetNodeOrNull<Node3D>("Biodra") is Node3D bi) bi.Basis = a.Basis.Inverse() * q * a.Basis * bi.Basis;
    }

    readonly Dictionary<Node3D, (float Faza, float Wychylenie)> kroki = new();

    /// <summary>Idący awatar stawia kroki (krok 0,7 m, noga ±0,4 rad, ręce naprzemiennie) z drogi przebytej w tej klatce;
    /// po zatrzymaniu nogi wracają do pionu. Wywołać po UstawAwatar (dokłada się do pozy stojącej/schylonej).</summary>
    void KrokiAwatara(Node3D a, float droga, int utyka = 0)
    {
        float dt = (float)GetProcessDeltaTime();
        var (faza, wych) = kroki.GetValueOrDefault(a);
        float v = dt > 1e-5f ? droga / dt : 0;
        faza = Mathf.Wrap(faza + droga * Mathf.Pi / 0.7f, 0, Mathf.Tau);
        wych += (0.4f * Mathf.Clamp(v / 1.0f, 0, 1) - wych) * Mathf.Min(1, dt / 0.15f);
        kroki[a] = (faza, wych);
        if (wych < 0.01f) return;
        if (niepokojSamolotu.Niepokoj > 0.01 && a.GetNodeOrNull<Node3D>("Biodra") is Node3D bt)   // gdy rzuca, idzie szeroko, kołysząc tułowiem (do 4°, na oko)
            bt.RotateObjectLocal(Vector3.Back, 0.07f * (float)niepokojSamolotu.Niepokoj * (wych / 0.4f) * Mathf.Sin(faza));
        if (utyka != 0 && a.GetNodeOrNull<Node3D>("Biodra") is Node3D bi)   // tułów przechyla się na zdrową nogę, gdy ranna jest obciążona
            bi.RotateObjectLocal(Vector3.Back, 0.16f * utyka * (wych / 0.4f) * Mathf.Max(0, Mathf.Sin(faza) * utyka));
        foreach (var (lit, zn) in new[] { ("L", 1f), ("P", -1f) })
        {
            float w = Mathf.Sin(faza) * zn;                                   // + = noga do przodu
            float ugiecie = Mathf.Max(0, Mathf.Cos(faza) * zn);               // noga przenoszona do przodu zgina kolano
            if (utyka != 0 && (utyka < 0) == (lit == "L")) { w *= 0.45f; ugiecie *= 0.3f; }   // ranna noga: krótki krok, sztywne kolano
            if (a.GetNodeOrNull<Node3D>("Udo" + lit) is Node3D ud) ud.RotateX(w * wych);
            if (a.GetNodeOrNull<Node3D>("Udo" + lit + "/Lydka") is Node3D ly) ly.RotateX(-ugiecie * wych * 1.5f);
            if (a.GetNodeOrNull<Node3D>("Biodra/Reka" + lit) is Node3D rk) rk.RotateX(-w * wych * 0.8f);
        }
    }

    /// <summary>Wysokość oczu stojącej postaci nad stopami: pod stropem, w drzwiach grodzi i pod kanałem schylona (jak kamera).</summary>
    float OczyAwatara(Vector3 stopy) => wn.Jest ? (float)wn.Oczy(stopy.X, stopy.Z, stopy.Y, Oczy) : Oczy;

    // Postać: węzły ruchu; wygląd w PostacModel.cs. Stoi albo siedzi (uda do przodu, ręce na sterach/rękojeściach).
    // Korzeń = stopy; biodra 0,95 m nad stopami, oczy 1,62 m.
    const float HBiodra = 0.95f, BiodraOczy = 0.67f;
    const float OczyStrzelcaBurty = 1.37f;   // oczy strzelca burtowego nad podłogą (tak liczone są Fotele)
    static Basis obrotDziobowej = Basis.Identity;   // kula dziobowa z fotelem i strzelcem
    static float azGrzbietowej = Mathf.Pi;   // azymut wieżyczki grzbietowej: siedzisko i strzelec obracają się z nią
    static void UstawAwatar(Node3D a, int fotel, Vector3 pozStop, float yaw, float pitch, bool glowa, float oczy = Oczy)
    {
        bool siedzi = fotel >= 0 && !KluczeFoteli[fotel].StartsWith("waist");   // strzelcy burtowi stoją
        float tulow;
        if (fotel >= 0)
        {
            tulow = KierFoteli[fotel];
            var oko = Fotele[fotel];
            a.Position = oko - new Vector3(0, siedzi ? BiodraOczy + HBiodra : OczyStrzelcaBurty, 0);
            if (!siedzi) a.Position -= new Vector3(0.06f * Mathf.Sign(oko.X), 0, 0);   // czubki butów nie wchodzą w poszycie przy podłodze
            if (KluczeFoteli[fotel] == "turret_dorsal")
            {   // fotel wisi pod pierścieniem i jedzie z wieżyczką (GRZBIET_SIEDZISKO), strzelec razem z nim
                tulow = azGrzbietowej;
                var wOsi = new Vector3(0, 0, SamolotWizual.OkoZaOsiaGrzbietowej);
                a.Position += new Basis(Vector3.Up, tulow) * new Vector3(0, 0, WiezyczkaGrzbietowa.BiodraZaOsia) - wOsi;
            }
        }
        else { tulow = yaw; a.Position = pozStop; }
        if (fotel >= 0 && !siedzi)
        {   // burtowy obchodzi km: stoi za uchwytami, przodem do lufy; do dziobu mniej, bo stoi tam krzesełko (odległości zgadnięte)
            float zn = Mathf.Sign(Fotele[fotel].X), sr = -zn * Mathf.Pi / 2;
            float odch = Mathf.Clamp(Mathf.Wrap(azBurty[zn < 0 ? 0 : 1] - sr, -Mathf.Pi, Mathf.Pi), -StanowiskaBurtowe.MaxAz, StanowiskaBurtowe.MaxAz);
            var k = Strzelanie.Kierunek(sr + odch, 0);
            a.Position = new Vector3(zn * Mathf.Min(0.92f - 0.68f * Mathf.Abs(k.X), 0.42f), a.Position.Y, 14.33f + Mathf.Clamp(-0.68f * k.Z, -0.12f, 0.45f));
            tulow = sr + odch;
        }
        if (fotel >= 0 && a.GetNodeOrNull<PostacModel>("Model") is { } pm) pm.Siedzi(KluczeFoteli[fotel], siedzi);
        a.Basis = new Basis(Vector3.Up, tulow);   // także powrót do zwykłej skali po wieżyczce dziobowej
        float nogi = siedzi ? Mathf.Pi / 2 : 0, rece = siedzi ? 1.1f : 0.08f, lydki = -nogi;
        // schylony (2026-12-14: inni gracze szli wyprostowani przez nadproża i strop kuchni): najpierw ugięte kolana
        // (biodra niżej, do 0,30 m), resztę daje pochylenie tułowia do przodu
        if (fotel >= 0) oczy = siedzi ? Oczy : OczyStrzelcaBurty;   // strzelec burtowy: stopy na podłodze, ugięte kolana
        float spadek = Mathf.Clamp(Oczy - oczy, 0, 1.0f), zKolan = Mathf.Min(spadek, 0.30f);
        float kat = Mathf.Acos(1 - zKolan / 0.9f), pochyl = Mathf.Acos(Mathf.Clamp(1 - (spadek - zKolan) / BiodraOczy, -1, 1));
        if (!siedzi) { nogi = kat; lydki = -2 * kat; rece = 0.08f + pochyl * 0.6f; }
        if (fotel >= 0 && !siedzi && a.GetNodeOrNull<PostacModel>("Model") is { Spoczynek: > 0 } od)
        {   // strzelec burtowy odpoczywa na krzesełku przy włazie, twarzą do tyłu; wstając, płynnie przechodzi do km
            float s = Mathf.SmoothStep(0, 1, od.Spoczynek), zn = Mathf.Sign(Fotele[fotel].X);
            tulow = Mathf.LerpAngle(tulow, Mathf.Pi, s);
            a.Rotation = new Vector3(0, tulow, 0);
            a.Position = a.Position.Lerp(new Vector3(zn * SamolotWizual.SiedziskoBurtyX, a.Position.Y, SamolotWizual.SiedziskoBurtyZ), s);
            zKolan = Mathf.Lerp(zKolan, HBiodra - SamolotWizual.SiedziskoBurtyH - 0.09f, s);   // 0,09 = połowa grubości uda
            nogi = Mathf.Lerp(nogi, Mathf.Pi / 2, s); lydki = Mathf.Lerp(lydki, -Mathf.Pi / 2 - 0.12f, s);
            pochyl = Mathf.Lerp(pochyl, zn < 0 ? 0.42f : -0.10f, s);   // lewy pochylony, ręce na kolanach; prawy oparty
            rece = Mathf.Lerp(rece, 0.08f, s);
        }
        if (fotel >= 0 && KluczeFoteli[fotel] == "turret_dorsal") pochyl = WiezyczkaGrzbietowa.Pochyl;   // oparty
        bool dziobowa = fotel >= 0 && KluczeFoteli[fotel] == "turret_bow";
        if (dziobowa)
        {   // siedzi w kuli i obraca się z nią: biodra na siedzisku, stopy na podnóżku, skulony, żeby zmieścić głowę pod szkłem
            pochyl = StrzelecDziobowy.Pochyl; (nogi, lydki) = StrzelecDziobowy.Nogi;
            a.Basis = obrotDziobowej.Scaled(Vector3.One * StrzelecDziobowy.Skala);
            a.Position = StrzelecDziobowy.Os + obrotDziobowej * (StrzelecDziobowy.Biodra - new Vector3(0, HBiodra * StrzelecDziobowy.Skala, 0));
            var wzrok = obrotDziobowej.Inverse() * (new Basis(Vector3.Up, yaw) * new Basis(Vector3.Right, pitch) * Vector3.Forward);
            tulow = 0; yaw = Mathf.Atan2(-wzrok.X, -wzrok.Z); pitch = Mathf.Asin(Mathf.Clamp(wzrok.Y, -1, 1));   // głowa względem kuli
        }
        foreach (var (n, k) in new[] { ("UdoL", nogi), ("UdoP", nogi), ("UdoL/Lydka", lydki), ("UdoP/Lydka", lydki), ("Biodra/RekaL", rece), ("Biodra/RekaP", rece), ("Biodra/RekaL/Przedramie", siedzi ? 0 : 0.12f), ("Biodra/RekaP/Przedramie", siedzi ? 0 : 0.12f) })
            if (a.GetNodeOrNull<Node3D>(n) is Node3D w) w.Rotation = new Vector3(k, 0, 0);
        foreach (var n in new[] { "UdoL/Lydka/Stopa", "UdoP/Lydka/Stopa" })   // przy ugiętych kolanach stopa płasko na podłodze (czubki butów wystawały pod kadłubem)
            if (a.GetNodeOrNull<Node3D>(n) is Node3D w) w.Rotation = new Vector3(siedzi ? 0 : -(nogi + lydki), 0, 0);
        foreach (var n in new[] { "UdoL", "UdoP" })
            if (a.GetNodeOrNull<Node3D>(n) is Node3D w) w.Position = new Vector3(w.Position.X, HBiodra - zKolan, 0);
        if (a.GetNodeOrNull<Node3D>("Biodra") is Node3D bi) { bi.Position = new Vector3(0, HBiodra - zKolan, 0); bi.Rotation = new Vector3(-pochyl, 0, 0);
            if (fotel is 0 or 1) bi.Rotation = PostacModel.TulowPilota(); }
        if (a.GetNodeOrNull<Node3D>("Biodra/Glowa") is Node3D g)
        {
            g.Visible = glowa;
            g.Rotation = new Vector3(Mathf.Clamp(pitch + pochyl, -0.9f, 1.4f), Mathf.Clamp(Mathf.Wrap(yaw - tulow, -Mathf.Pi, Mathf.Pi), -1.3f, 1.3f), 0);
        }
    }

    /// <summary>Węzły ruchu postaci (bez siatek) i model ze szkieletem, który za nimi idzie (PostacModel.cs).</summary>
    static Node3D ZrobAwatar(string nazwa)
    {
        static Node3D Wezel(Node3D rodzic, string nazwa, Vector3 p) { var w = new Node3D { Name = nazwa, Position = p }; rodzic.AddChild(w); return w; }
        var n = new Node3D();
        var biodra = Wezel(n, "Biodra", new Vector3(0, HBiodra, 0));
        var glowa = Wezel(biodra, "Glowa", new Vector3(0, BiodraOczy, 0));
        Latarka.Zrob(glowa, true);   // latarka w ręce (widać tylko zapaloną; Gra/Latarka.cs)
        foreach (var (zn, lit) in new[] { (-1f, "L"), (1f, "P") })
        {
            var reka = Wezel(biodra, "Reka" + lit, new Vector3(0.23f * zn, 0.56f, 0));
            Wezel(Wezel(reka, "Przedramie", new Vector3(0, -0.29f, 0)), "Dlon", new Vector3(0, -0.26f, 0));
            var udo = Wezel(n, "Udo" + lit, new Vector3(0.10f * zn, HBiodra, 0));
            Wezel(Wezel(udo, "Lydka", new Vector3(0, -0.45f, 0)), "Stopa", new Vector3(0, -0.42f, 0));   // kostka
        }
        n.AddChild(PostacModel.Zrob(nazwa));
        if (nazwa != "")
            n.AddChild(new Label3D { Name = "Nazwa", Text = nazwa, FontSize = 36, OutlineSize = 8, Modulate = new Color(1, 1, 1, 0.85f), Position = new Vector3(0, 1.85f, 0), PixelSize = 0.0011f, Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, NoDepthTest = false });
        return n;
    }

    // ---------------- oderwane części ----------------
    // Kawałek = ta sama siatka samolotu z maską w shaderze (bez zmian w modelu); odłamki = drobne blachy z miejsca złomu.
    class Kawalek { public Node3D Wezel = null!; public W3 Poz, V, Om; public Kw Q; public double T; public bool WWodzie; public float Rozmiar = 1; }
    static BoxMesh? siatkaOdlamka;
    readonly RandomNumberGenerator los = new();

    int nrProbyUrwania;
    /// <summary>Próba z menu pauzy: kolejne naciśnięcia odrywają kolejne części, na końcu wszystko wraca na miejsce.</summary>
    void UrwijKolejna()
    {
        string[] kolej = { "statecznik", "silnik_p", "poziom", "gondola_p", "cale" };
        int n = nrProbyUrwania++ % (kolej.Length + 1);
        if (n == kolej.Length) { sys.Napraw(sim); sim.Napraw(); siec.WyslijMeldunek("Próba urwania: samolot znów cały."); }
        else UrwijCzesci(kolej[n]);
    }

    /// <summary>Lista po przecinku (--zniszcz=, ujęcia urwij=): pogiecie, plywak, skrzydlo (pół), cale, statecznik, poziom, silnik, gondola; domyślnie lewa strona, _p = prawa.</summary>
    void UrwijCzesci(string lista)
    {
        foreach (var c in lista.Split(','))
        {
            int st = c.EndsWith("_p") ? 1 : 0;
            switch (c.Replace("_p", ""))
            {
                case "pogiecie": sim.Pogiecie[1] = 0.25; sim.Pogiecie[0] = 0.15; break;
                case "plywak": sim.UrwijPlywak(1); break;   // jak dotąd: prawy
                case "skrzydlo": sim.Urwij(st); break;
                case "cale": sim.Urwij(st, true); break;
                case "statecznik": sim.UrwijStatecznik(st); break;
                case "poziom": sim.UrwijPoziom(st); break;
                case "silnik": sim.UrwijSilnik(st); break;
                case "gondola": sim.UrwijSilnik(st, true); break;
            }
        }
    }

    /// <summary>przed = Samolot.BrakiPrzed (tylko rodzaje Samolot.Czesc…).</summary>
    void DodajKawalek(int strona, int rodzaj, int przed = 0)
    {
        if (kawalki.Count >= 20) { kawalki[0].Wezel.QueueFree(); kawalki.RemoveAt(0); }
        var stan = ostatniStan;
        if (rodzaj >= 2)
        {
            stan.Braki = przed & 255; stan.UrwaneL = (przed & 256) != 0; stan.UrwaneR = (przed & 512) != 0; stan.PlywakL = (przed & 1024) != 0; stan.PlywakR = (przed & 2048) != 0;
        }
        var mi = wiz.ZrobKawalek(strona, rodzaj, stan);
        if (mi == null) return;
        int zn = strona == 0 ? -1 : 1;
        // środek odłamanej części (układ modelu): zewnętrzne skrzydło z pływakiem albo sam pływak z zastrzałami
        // z geometrii modelu: wysokość zewnętrznego skrzydła i obrys pływaka
        var pas = geo.Skrzydlo.Pasy[^1];
        var pl = geo.Plywaki[strona == 0 ? "L" : "R"];
        double ySkrz = pas.C4[1];
        var srodek = rodzaj == 0 ? new W3(zn * 13.5, ySkrz, pas.C4[2]) : new W3(zn * 12.34, (pl.Min[1] + ySkrz) / 2, (pl.Min[2] + pl.Max[2]) / 2);
        var zrodlo = rodzaj == 0 ? new W3(zn * sim.XZlomu, ySkrz, pas.C4[2]) : new W3(zn * 12.34, ySkrz - 0.3, (pl.Min[2] + pl.Max[2]) / 2);
        W3 vRel = rodzaj == 0 ? new W3(zn * 4, 3, 0) : new W3(zn * 1.5, -1, 3);
        W3 om = rodzaj == 0 ? new W3(0.3, zn * 0.8, -zn * 2.5) : new W3(-2.0, zn * 0.6, zn * 1.2);
        float rozmiar = rodzaj == 0 ? 3 : 1.5f; int ile = rodzaj == 0 ? 14 : 7;
        if (rodzaj >= 2)   // środek części, miejsce pęknięcia, prędkość odejścia i obrót (zgadnięte)
            (srodek, zrodlo, vRel, om, rozmiar, ile) = rodzaj switch
            {
                Samolot.CzescSkrzydlo => (new W3(zn * 7, 4.6, 8.8), new W3(zn * 1.6, 4, 9), new W3(zn * 3, 3, 2), new W3(0.5, zn * 0.5, -zn * 1.5), 4, 20),
                Samolot.CzescStatecznik => (new W3(zn * 3.95, 6.2, 21.7), new W3(zn * 3.7, 5, 21.8), new W3(zn * 3, 1.5, 3), new W3(1.5, zn * 2.2, -zn * 1.2), 1.5f, 8),
                Samolot.CzescPoziom => (new W3(zn * 2.7, 5, 22), new W3(zn * 1, 4.5, 21.8), new W3(zn * 2, 2.5, 3), new W3(2.2, zn * 0.8, -zn * 1.5), 2, 10),
                Samolot.CzescSilnik => (new W3(zn * 3.594, 4.34, 6.4), new W3(zn * 3.594, 4.34, 7.1), new W3(zn * 0.5, -1.5, -1), new W3(-1.2, zn * 0.5, 0.8), 2, 10),
                _ => (new W3(zn * 3.594, 4.2, 8.5), new W3(zn * 3.594, 4.2, 8), new W3(zn * 0.5, -3.5, 1), new W3(0.9, zn * 0.4, 0.4), 3, 14),
            };
        var wzgl = srodek - sim.SrodekMasyModelu;
        W3 poz = sim.Poz; Kw q = sim.Q; W3 v = sim.V;
        if (!siec.JestHostem && siec.Interpoluj(out var m)) { poz = m.Poz; q = m.Q; v = m.V; }
        var wezel = new Node3D();
        mi.Position = -SamolotWizual.Wek(srodek);
        wezel.AddChild(mi);
        AddChild(wezel);
        kawalki.Add(new Kawalek { Wezel = wezel, Poz = poz + q.Obroc(wzgl), V = v + q.Obroc(vRel), Om = om, Q = q, Rozmiar = rozmiar });
        // odłamki poszycia z miejsca pęknięcia
        var pz = poz + q.Obroc(zrodlo - sim.SrodekMasyModelu);
        siatkaOdlamka ??= new BoxMesh { Size = new Vector3(0.35f, 0.02f, 0.25f), Material = new StandardMaterial3D { AlbedoColor = new Color(0.32f, 0.34f, 0.36f), Metallic = 0.6f, Roughness = 0.5f } };
        for (int i = 0; i < ile; i++)
        {
            if (odlamki.Count >= 40) { odlamki[0].Wezel.QueueFree(); odlamki.RemoveAt(0); }
            float sk = los.RandfRange(0.4f, 1.6f);
            var w = new Node3D();
            w.AddChild(new MeshInstance3D { Mesh = siatkaOdlamka, Scale = new Vector3(sk, 1, sk * los.RandfRange(0.5f, 1.5f)), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
            AddChild(w);
            var dv = new W3(los.RandfRange(-6, 6), los.RandfRange(-2, 8), los.RandfRange(-6, 6));
            var dom = new W3(los.RandfRange(-15, 15), los.RandfRange(-15, 15), los.RandfRange(-15, 15));
            odlamki.Add(new Kawalek { Wezel = w, Poz = pz, V = v + dv, Om = dom, Q = q, Rozmiar = 0.3f });
        }
    }

    void AktualizujKawalki(List<Kawalek> lista, double dt, double czas)
    {
        foreach (var k in lista)
        {
            k.T += dt;
            double eta = Ocean.Wysokosc(k.Poz.X, k.Poz.Z, czas);
            bool woda = k.Poz.Y < eta;
            if (woda && !k.WWodzie)
            {
                float sila = (float)Math.Clamp(k.V.Dl / 40.0, 0.15, 1.0) * k.Rozmiar;
                Rozbryzg(new W3(k.Poz.X, eta, k.Poz.Z), sila);
                if (k.Rozmiar > 1) dzwiek.Plusk(SamolotWizual.Wek(k.Poz - poczatek), sila);
            }
            k.WWodzie = woda;
            double opor = woda ? 2.0 : (k.Rozmiar < 1 ? 0.25 : 0.02);   // blachy szybko tracą prędkość w powietrzu
            k.V = k.V + new W3(0, -Jedn.G * (woda ? 0.15 : 1), 0) * dt - k.V * (opor * dt);
            if (woda) k.Om = k.Om * (1 - 2 * dt);
            k.Poz += k.V * dt;
            k.Q = (k.Q * new Kw(1, k.Om.X * dt * 0.5, k.Om.Y * dt * 0.5, k.Om.Z * dt * 0.5)).Norm();
            k.Wezel.Position = SamolotWizual.Wek(k.Poz - poczatek);
            k.Wezel.Quaternion = SamolotWizual.Kwat(k.Q);
        }
    }

    static StandardMaterial3D? matPiany;

    /// <summary>Jednorazowy rozbryzg wody (cząstki na CPU, sam się usuwa).</summary>
    void Rozbryzg(W3 gdzie, float sila)
    {
        matPiany ??= Czastki.Mat(new Color(0.93f, 0.96f, 1f, 0.8f));
        var p = new CpuParticles3D
        {
            Emitting = true, OneShot = true, Amount = (int)(20 + 60 * Math.Min(sila, 2)), Lifetime = 1.6 + sila, Explosiveness = 0.9f,
            Mesh = new QuadMesh { Size = new Vector2(0.6f, 0.6f) * (0.6f + sila), Material = matPiany },
            Direction = Vector3.Up, Spread = 35, InitialVelocityMin = 3 + 4 * sila, InitialVelocityMax = 6 + 10 * sila,
            Gravity = new Vector3(0, -9.8f, 0), ScaleAmountMin = 0.6f, ScaleAmountMax = 1.6f,
            EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere, EmissionSphereRadius = 0.5f + sila,
            Position = SamolotWizual.Wek(gdzie - poczatek),
        };
        var grad = new Gradient();
        grad.SetColor(0, new Color(1, 1, 1, 0.9f)); grad.SetColor(1, new Color(1, 1, 1, 0));
        p.ColorRamp = grad;
        Czastki.WKotwicy(p, p.Position);
        p.Finished += p.QueueFree;
    }
}

/// <summary>Indeksy telemetrii w migawce (HUD hosta i klientów czyta to samo).</summary>
public static class Tel
{
    public const int Ias = 0, Wys = 1, Vy = 2, Kurs = 3, Poch = 4, Prze = 5, Nz = 6, Alfa = 7, Beta = 8,
        Mp0 = 9, Mp1 = 10, Obr0 = 11, Obr1 = 12, Moc0 = 13, Moc1 = 14, Ciag0 = 15, Ciag1 = 16, Kat0 = 17, Kat1 = 18,
        Przep0 = 19, Przep1 = 20, Dzw0 = 21, Dzw1 = 22, KlapyNast = 23, KlapyKat = 24, TrymW = 25, TrymK = 26,
        Chor0 = 27, Chor1 = 28, Zap0 = 29, Zap1 = 30, Masa = 31, Paliwo = 32, UgL = 33, UgR = 34, PogL = 35, PogR = 36,
        NaWodzie = 37, Zanurz = 38, NadWoda = 39, MaxG = 40, Uderz = 41, Morze = 42, Pauza = 43, Tas = 44,
        SterW = 45, SterK = 46, Lotki = 47, KomCzas = 48,
        // od 2026-12-09: instalacje i przyrządy kabiny (Systemy.cs)
        Napiecie = 49, PradPrzyrz = 50, Podcisnienie = 51, ZyroPrze = 52, ZyroPoch = 53, ZyroKurs = 54, ZyroPrzeAp = 55, ZyroPochAp = 56,
        Zegar = 57, Odchylanie = 58, TempPow = 59, OlejAp = 60, LampkiPaliwa = 61, ApWl = 62, DrPoch = 63, DrPrze = 64,
        CisnOl0 = 65, CisnOl1 = 66, TempOl0 = 67, TempOl1 = 68, CisnPal0 = 69, CisnPal1 = 70, Akum = 71, Dziala0 = 72, Dziala1 = 73,
        Awarie = 74, LosoweAwarie = 75,
        // od 2026-12-10: stanowisko mechanika (SystemyMechanik.cs)
        Cht0 = 76, Cht1 = 77, Gaz0 = 78, Gaz1 = 79, Ff0 = 80, Ff1 = 81, Zb0 = 82, /* Zb0..Zb4 = 82..86 */ PradGen0 = 87, /* 87..89 */
        PradAku = 90, Woltomierz = 91, LampkiMech = 92, ApuTempOl = 93, ApuCisnOl = 94, ApuCht = 95,
        // od 2026-12-10: stanowisko radia (SystemyRadio.cs)
        RadioSzum = 96, RadioSygnal = 97, RadioStacja = 98, RadioTon = 99, RadioKlucz = 100, RadioOdpT = 101,
        Go9Grzanie = 102, Go9Anoda = 103, Go9Antena = 104, Go9Wysokie = 105, AntenaWl = 106, RadioKom = 107, RadioKomNr = 108,
        // od 2026-12-12: radar (SystemyRadar.cs)
        RadarGrzanie = 109, RadarNadaje = 110, BazaOdl = 111, BazaNam = 112,
        MisjaEtap = 113, CelOdl = 114, CelNam = 115, CelX = 116, CelZ = 117, CelKurs = 118, SektorNam = 119, SektorOdl = 120,
        // od 2026-12-13: awarie z katalogu, sekcja F (SystemyAwarieF.cs)
        PozarL = 121, PozarP = 122, PozarKad = 123, PozarMiejsce = 124, Woda0 = 125, /* 125..129 */ PrzeciekMiejsce = 130, RadarJakosc = 131,
        Lod = 132, LodSmig = 133, Szyba = 134, Gasnica0 = 135, /* 135..138 */
        // od 2026-12-13: Morse (Sim/Morse.cs, Sim/RadioDepesze.cs)
        RadioOdpId = 139, RadioOdpP0 = 140, /* 140..147 = RadioDepesze.IleParam */
        // od 2026-12-14: okręt nieprzyjaciela nadaje (Sim/NasluchWroga.cs): s od początku depeszy (−1 cisza), kHz, numer tekstu
        WrogNadT = 148, WrogKhz = 149, WrogNr = 150,
        // od 2026-12-14: para myśliwców A6M5 (Sim/Mysliwiec.cs): na każdy 9 wartości od Wr0 + 9·k (WrEtap, WrX..WrZ, WrQW..WrQZ, WrFlagi)
        Wr0 = 151, /* 151..168 */ WrTrafienNas = 169, WrTrafien = 170, WrZestrzelone = 171,
        // od 2026-12-14: instalacje (Systemy.Instalacje): na każdą 4 wartości od Inst0 + 4·i (życie, miejsce trafienia x, y, z)
        Inst0 = 172, /* 172..223 */
        // od 2026-12-14: efekty zewnętrzne (Gra/EfektyWyciekow.cs): maska bitów EfOlejL… (wycieki, zrzut paliwa)
        Efekty = 224,
        // od 2026-12-19: klucz automatyczny radia (Systemy.AutoDepesza): −1 stoi, inaczej numer depeszy + nadana część
        AutoDepesza = 225,
        // od 2026-12-19: dźwięki z biblioteki (Gra/Dzwiek.cs): maska DzRozrL… i sprawność silników 0..1 (0 = zatarty)
        DzwFlagi = 226, Spraw0 = 227, Spraw1 = 228,
        // od 2026-12-19: uzbrojenie (Sim/SystemyUzbrojenie.cs): maska ładunku (bit 0–1 torpedy na zaczepach, 2–5 bomby), drzwi 0..1,
        // torpedy po 3 wartości (stan, x, z), licznik wybuchów z miejscem i rodzajem, tonięcie okrętu 0..1
        Uzbr = 229, DrzwiBomb = 230, Torp0 = 231, /* 231..236 */ WybNr = 237, WybX = 238, WybZ = 239, WybRodzaj = 240, CelTonie = 241,
        // od 2026-12-19: reszta pulpitu pilotów (Sim/SystemyPulpit.cs): QNH, zatkanie Pitota, woda i szron na szybie, wycieraczki (bity L/P),
        // interkom (licznik wywołań, kto, kto mówi), celownik (bity CelZas…, P.D.I. −1..1, s do zrzutu), IFF (Systemy.IffStan)
        Qnh = 242, Pitot = 243, Mokro = 244, Szron = 245, Wycier = 246, IcsNr = 247, IcsOd = 248, IcsMowi = 249,
        Celownik = 250, Pdi = 251, CelT = 252, Iff = 253, CelownikX = 254, CelownikZ = 255,
        // od 2026-12-19: pogoda (Sim/Pogoda.cs): rodzaj układu i ziarno pola chmur; reszta liczy się u każdego z zegara i czasu
        Pogoda = 256, PogodaZiarno = 257, PogodaPostep = 258, Kotwica = 259, Ponton = 260, PontonX = 261, PontonZ = 262, PontonKurs = 263, Awaryjne = 264, RatunekZa = 265,
        // od 2026-12-21: odczuwana grawitacja dla stojącej załogi (Sim/PostawaZalogi.cs): siła właściwa w środku masy, ω i ε, układ ciała
        SilaX = 266, SilaY = 267, SilaZ = 268, OmX = 269, OmY = 270, OmZ = 271, EpsX = 272, EpsY = 273, EpsZ = 274,
        // od 2026-12-22: drzwi prawej komory osobno (DrzwiBomb = lewa); przełączniki bombardiera ruszają każdą z nich
        DrzwiBombP = 275,
        DrKier = 276, Atak = 277, CelKt = 278,   // pedały −1..1 (+ = prawy)
        // od 2026-12-23: działa przeciwlotnicze okrętu (Sim/ObronaOkretu.cs): na każde 3 wartości od Okr0 + 3·i (azymut i podniesienie lufy
        // względem okrętu [rad], stan: bity OkrOgien, OkrZniszczone + OkrStrzal · licznik strzałów), licznik rozprysków 127 mm i miejsce ostatniego
        Okr0 = 279, /* 279..296 */ RozNr = 297, RozX = 298, RozY = 299, RozZ = 300,
        // od 2026-12-24: prędkość pozioma po wodzie, kt (IAS na kotwicy to sam wiatr)
        PoWodzie = 301,
        // od 2026-12-24: osmolenie osłon silników po pożarze 0..1 (Systemy.Osmolenie)
        OsmolL = 302, OsmolP = 303,
        // od 2026-12-26: kurs podany pilotom przez nawigatora, ° rzeczywiste (−1 = żaden)
        NawKurs = 304,
        // od 2026-12-26: kartka z wiatrem na dzień (Sim/WiatrDnia.cs, Kartka.Kod; −1 = brak)
        KartkaWiatru = 305,
        // od 2026-12-26: przepalone urządzenia (Przepalenia.Maska) i ostatnio wybity bezpiecznik (Systemy.WybityNr)
        Przepal = 306, Wybity = 307,
        // od 2026-12-26: linia frontu pogody wzdłuż kierunku, z którego idzie, m (Pogoda.Linia)
        PogodaFront = 308,
        // od 2026-12-26: kuchnia (Sim/Kuchnia.cs): żar palników 0..1, temperatury naczyń, ich stan (Kuchnia.Rozpakuj), racje na półce
        KuZar0 = 309, KuZar1 = 310, KuTemp0 = 311, KuTemp1 = 312, KuStan0 = 313, KuStan1 = 314, KuRacje = 315,
        // od 2026-12-27: ogień zbiornika w skrzydle 0..1 (Systemy.PozarSkrzydla)
        PozarSkL = 316, PozarSkP = 317,
        // od 2026-12-27: zatkanie prawej rurki Pitota (pulpit PBM-3D ma osobne grzanie lewej i prawej)
        PitotP = 318,
        // od 2026-12-27: kotwica na dnie (świat, m; lina rysowana u każdego), ilu ludzi zeszło do tratwy po opuszczeniu samolotu (0 = nie opuszczony)
        KotwicaX = 319, KotwicaZ = 320, WTratwie = 321,
        // od 2026-12-28: zapas oleju silników 0..1 (olejomierz mechanika)
        OlejIl0 = 322, OlejIl1 = 323, Ile = 324;
    public const int OkrIle = 3, OkrOgien = 1, OkrZniszczone = 2, OkrStrzal = 4;
    public const int CelZas = 1, CelMa = 2, CelPdi = 4, CelSeria = 8;
    public const int DzRozrL = 1, DzRozrP = 2, DzPompa = 4;
    public const int EfOlejL = 1, EfOlejP = 2, EfPaliwoKad = 4, EfZrzut = 8, EfPaliwoSkL = 16, EfPaliwoSkP = 32;
    public const int InstIle = 4, InstLiczba = 13;
    public const int WrEtap = 0, WrX = 1, WrY = 2, WrZ = 3, WrQW = 4, WrQX = 5, WrQY = 6, WrQZ = 7, WrFlagi = 8, WrIle = 9;
}
