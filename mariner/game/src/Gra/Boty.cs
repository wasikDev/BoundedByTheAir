// Boty na wolnych stanowiskach — część Godota (logika stanowisk w Sim/BotyZalogi.cs, liczy host).
// Host co klatkę fizyki sprawdza, które stanowiska są wolne (nikt nie siedzi w fotelu; samo stanie obok nie wypiera bota),
// obsadza je botami (lista w Siec.Boty idzie do klientów: postacie z podpisem „bot”, wzrok strzelców = kierunek luf)
// i prowadzi strzelców-botów (celowanie, spust, zdarzenia ognia jak od gracza).
using System;
using System.Collections.Generic;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class Gra
{
    readonly BotyZalogi boty = new();
    readonly Dictionary<string, double> wolneOd = new();     // czas gry, od kiedy stanowisko jest bez człowieka
    readonly Dictionary<string, BotStrzelca> botyStrzelcy = new();
    readonly Dictionary<string, (bool Spust, int Stan)> botOgienWyslany = new();
    const double PowrotBota = 10;   // (zgadnięte) s po odejściu gracza, zanim bot wróci na stanowisko
    const double PowrotDoSterow = 2;   // (zgadnięte) s, gdy samolot leci bez pilota
    int wersjaBotow = -1;
    bool rozkazyZrzutOn; int rozkazyZrzut = -1; Vector2 rozkazyZrzutKursor;   // --rozkazy=ROLA[,x,y] (zrzuty; x, y = kursor w układzie kartki)

    static readonly Dictionary<string, string> BronBota = new()
        { ["turret_bow"] = "BOW", ["turret_dorsal"] = "DORSAL", ["turret_tail"] = "TAIL", ["waist_L"] = "WAIST_L", ["waist_P"] = "WAIST_P" };

    /// <summary>Bota wypiera tylko człowiek, który SIEDZI na stanowisku. Stanie obok fotela nie usuwa bota
    /// (user 2026-12-25: „niech boty nie znikają jak idę blisko nich”; wcześniej 0,9 m przez 2 s zdejmowało bota).</summary>
    bool CzlowiekNaStanowisku(int f) => SiedziCzlowiek(f);

    bool SiedziCzlowiek(int f) { foreach (var g in siec.Gracze.Values) if (g.Fotel == f) return true; return false; }

    double wstanTest = -1, usiadzTest = -1;   // próby: --wstan=s wstaje z fotela, --usiadz=s wraca do fotela pilota
    void ProbaFotela()
    {
        if (wstanTest > 0 && czasGry > wstanTest) { wstanTest = -1; if (MojFotel() is int f and >= 0) { StanPrzyFotelu(f); siec.ProsbaOFotel(-1); } }
        if (usiadzTest > 0 && czasGry > usiadzTest) { usiadzTest = -1; siec.ProsbaOFotel(KluczeFoteli.IndexOf("pilot")); }
    }

    /// <summary>Przy starcie gry: bot-mechanik dostaje wnętrze do chodzenia.</summary>
    void BotyPrzygotuj()
    {
        int f = KluczeFoteli.IndexOf("engineer");
        if (!wn.Jest || f < 0) return;
        boty.FotelMechanika = new W3(Fotele[f].X, Fotele[f].Y - 0.78, Fotele[f].Z);
        boty.Chod = new ChodBota(geo.Wnetrze)
        {
            Yaw = KierFoteli[f],
            KtosNaSchodkach = _ =>
            {
                foreach (var g in siec.Gracze.Values) if (g.Fotel < 0 && g.Postawa < PozaSamolotem.KodStoi && wn.NaSchodkach(g.Poz.X, g.Poz.Z, 0.15)) return true;
                return false;
            },
            Mnoznik = p =>
            {
                double mn = Systemy.ChodWWodzie(Systemy.GlebokoscWody(p.Z, p.Y, k => sys.Woda[k])) * bujanieBota.Mnoznik;
                foreach (var g in siec.Gracze.Values)
                    if (g.Fotel < 0 && g.Postawa == 0 && (V3(p) - g.Poz).Length() < 0.45f) return mn * 0.35;
                return mn;
            },
        };
    }

    readonly BujanieChodu bujanieBota = new();   // manewry i turbulencja zwalniają też chodzącego bota

    /// <summary>Host, w fizyce: przydział botów i krok ich logiki (przed krokiem systemów).</summary>
    void BotyHost(double dt)
    {
        if (sys.Ponton.ZalogaNaPontonie > 0) { BotyWTratwie(); return; }   // samolot opuszczony: nikt już nie obsługuje stanowisk
        boty.Aktywne.Clear();
        ProbaFotela();
        RatunekBotow(dt);
        bool wl = Ustawienia.D.BotyNaWolnych;
        int fPilot = KluczeFoteli.IndexOf("pilot");
        bool pilotCzlowiek = fPilot >= 0 && CzlowiekNaStanowisku(fPilot);
        // w locie bez pilota 2. pilot-bot siada do sterów po 2 s i nie ustępuje komuś, kto tylko stoi obok fotela
        boty.BezPilota = !siec.KtosSteruje;
        bool ratuj = boty.BezPilota && (!sim.NaWodzie || sim.PoWodzieKt > 10);
        foreach (var st in BotyZalogi.Stanowiska)
        {
            int f = KluczeFoteli.IndexOf(st);
            if (f < 0) continue;
            bool stery = ratuj && st == "copilot";
            bool wolne = wl && (stery ? !SiedziCzlowiek(f) : !CzlowiekNaStanowisku(f) && (st != "copilot" || pilotCzlowiek));
            if (!wolne) { wolneOd.Remove(st); continue; }
            if (!wolneOd.ContainsKey(st)) wolneOd[st] = czasGry < 5 ? -PowrotBota : czasGry;   // na starcie od razu
            if (!Zajety(f) && czasGry - wolneOd[st] >= (stery ? PowrotDoSterow : PowrotBota)) boty.Aktywne.Add(st);
        }
        if (!pauza && boty.Chod is { PozaFotelem: true } cb)
            bujanieBota.Krok(dt, PostawaZalogi.Odczuwana(PostawaZalogi.Sila(sim.SilaWlasciwa, sim.Q), sim.Om, sim.Eps, cb.Poz + new W3(0, 1, 0) - sim.SrodekMasyModelu),
                -Math.Sin(cb.Yaw), -Math.Cos(cb.Yaw), 0);
        else if (!pauza) bujanieBota.Reset();
        if (!pauza) boty.Krok(dt, sim, sys);
        RuchyMechanikaHost();

        // lista botów dla sieci i postaci
        foreach (var f in new List<int>(siec.Boty.Keys))
            if (!boty.Aktywne.Contains(KluczeFoteli[f]) && !(wl && Zajety(f))) { odlozone[f] = siec.Boty[f]; siec.Boty.Remove(f); }
        foreach (var st in boty.Aktywne)
        {
            int f = KluczeFoteli.IndexOf(st);
            if (!siec.Boty.TryGetValue(f, out var b)) 
            {   // wraca ten sam człowiek, ze swoimi ranami
                if (!odlozone.Remove(f, out b)) b = new InfoGracza { Id = Siec.IdBota(f), Nazwa = "bot", Fotel = f, Yaw = KierFoteli[f] };
                siec.Boty[f] = b;
            }
            b.Fotel = f; b.Postawa = 0;
            if (st == "engineer" && boty.Chod != null)
            {   // mechanik chodzi do napraw (Sim/ChodBota.cs)
                if (boty.Chod.PozaFotelem) { b.Fotel = -1; b.Poz = V3(boty.Chod.Poz); b.Yaw = (float)boty.Chod.Yaw; b.Pitch = 0; }
                else b.Yaw = KierFoteli[f];
            }
            else if (st == "engineer" && boty.MiejsceNaprawy is W3 m)
            {   // mechanik przy naprawie: stoi przy miejscu pracy (najniżej na podłodze pokładu)
                b.Fotel = -1;
                // stoi na podłodze najbliżej miejsca pracy (w ogonie i przy burtach miejsce trafienia bywa poza przejściem,
                // a bez podłogi pod nim postać stała pod kadłubem w powietrzu); gdy nigdzie się nie da — zostaje na stanowisku
                if (wn.Jest && wn.MiejsceDoStania(m) is W3 stoi) b.Poz = new Vector3((float)stoi.X, (float)stoi.Y, (float)stoi.Z);
                else b.Fotel = f;
            }
        }
        EmocjeDoSieci();
        int wersja = 0;
        for (int f = 0; f < KluczeFoteli.Count; f++) if (siec.Boty.ContainsKey(f)) wersja = wersja * 31 + f + 1;
        if (wersja != wersjaBotow) { wersjaBotow = wersja; siec.WyslijListe(); }
    }

    double wiezaPrzel;   // kiedy bot może ruszyć następny przełącznik wieżyczki
    /// <summary>Host, w klatce: strzelcy-boty celują (wzrok = kierunek lufy; Gra.AktualizujBron obraca km) i strzelają.</summary>
    void BotyStrzelcy(double dt)
    {
        if (!siec.JestHostem) return;
        foreach (var (st, g) in BronBota)
        {
            if (!strz.St.TryGetValue(g, out var km)) continue;
            int f = KluczeFoteli.IndexOf(st);
            bool aktywny = boty.Ma(st) && sys.Ponton.ZalogaNaPontonie == 0 && f >= 0 && siec.Boty.TryGetValue(f, out _);
            km.Bot = aktywny;
            if (!aktywny)
            {   // bot zszedł (gracz przejął km): u klientów puść spust
                botyStrzelcy.Remove(st);
                if (botOgienWyslany.Remove(g, out var ost) && ost.Spust) siec.WyslijOgien(Array.IndexOf(Strzelanie.Bronie, g), false, km.Km.Pakuj());
                continue;
            }
            var b = siec.Boty[f];
            if (!botyStrzelcy.TryGetValue(st, out var bs)) botyStrzelcy[st] = bs = new BotStrzelca(st.GetHashCode());
            bs.Stan = boty.Emocje.Kto(st);
            var os = new W3(km.Os.X, km.Os.Y, km.Os.Z) - sim.SrodekMasyModelu;
            var wylot = sim.Poz + sim.Q.Obroc(os);
            var gr = Granice[g];
            bool Mozna(W3 kSw)
            {
                var (yaw, pitch) = WzrokZ(sim.Q.OdwrocObroc(kSw));
                var (az, el) = KatyLufy(g, yaw, pitch);
                if (gr.AzMin > -100 && (az < gr.AzMin || az > gr.AzMax)) return false;
                if (el < ElMin(g, az) || el > gr.ElMax) return false;
                if (g.StartsWith("WAIST")) { var (a2, e2) = OknoWlazu(az, el, g == "WAIST_L"); if (Mathf.Abs(a2 - az) > 0.03f || Mathf.Abs(e2 - el) > 0.03f) return false; }
                return sys.WiezaZasilana(g);
            }
            if (czasGry >= wiezaPrzel && sys.DoPrzygotowaniaWiezy(g) is int prz && prz >= 0) { siec.UstawElement(prz, 1); wiezaPrzel = czasGry + 0.7; }   // gotuje wieżyczkę zostawioną z wyłączonymi przełącznikami
            b.Spoczynek = g.StartsWith("WAIST") && !boty.BurtowiGotowi;
            var (kier, spust, obsl) = bs.Krok(dt, wylot, sim.V, sys.CeleStrzelcow, km.Km, Mozna);
            if (obsl) km.Km.ObslugaBota();
            if (kier is W3 k)
            {
                (b.Yaw, b.Pitch) = WzrokZ(sim.Q.OdwrocObroc(k));
                // spust dopiero, gdy lufa doszła do kierunku (napęd wieżyczki ma swoją prędkość)
                var (azC, elC) = KatyLufy(g, b.Yaw, b.Pitch);
                var (az, el) = katBroni.GetValueOrDefault(g, (gr.AzStop, 0f));
                float daz = Mathf.Abs(Mathf.Wrap(azC - az, -Mathf.Pi, Mathf.Pi));
                spust &= km.Gotowa && daz < 0.04f && Mathf.Abs(elC - el) < 0.04f;
            }
            else
            {   // brak celu: wzrok w stronę złożenia km (lufa wraca)
                b.Yaw = KierFoteli[f]; b.Pitch = 0;
                if (b.Spoczynek)
                {   // km złożony, właz zamknięty: siedzi twarzą do tyłu i zerka w stronę okienka we włazie, każdy z burtowych w swoim rytmie (kąty i czasy zgadnięte)
                    double t = czasGry + (g == "WAIST_L" ? 0 : 9);
                    double bok = 0.45 + 0.45 * Math.Sin(t * 0.31) + 0.15 * Math.Sin(t * 0.83);   // 0 = do tyłu, + = ku burcie
                    b.Yaw = Mathf.Pi + (float)(g == "WAIST_L" ? -bok : bok); b.Pitch = (float)(-0.10 + 0.08 * Math.Sin(t * 0.47));
                }
            }
            if (boty.OgienWstrzymany(st)) spust = false;   // rozkaz z kartki pod Tab
            km.Spust = spust;
            int nr = Array.IndexOf(Strzelanie.Bronie, g);
            int stan = km.Km.Pakuj() / 10000;
            var pop = botOgienWyslany.TryGetValue(g, out var pw) ? pw : (Spust: false, Stan: -1);
            if (pop.Spust != spust || pop.Stan != stan) { siec.WyslijOgien(nr, spust, km.Km.Pakuj()); botOgienWyslany[g] = (spust, stan); }
        }
    }

    /// <summary>Kierunek w układzie modelu → yaw/pitch wzroku (jak u gracza: Basis(Up, yaw) · Basis(Right, pitch) · Forward).</summary>
    static (float Yaw, float Pitch) WzrokZ(W3 d)
    {
        d = d.Norm();
        return (Mathf.Atan2(-(float)d.X, -(float)d.Z), Mathf.Asin(Mathf.Clamp((float)d.Y, -1, 1)));
    }

    /// <summary>Kąty lufy z wzroku — ten sam wzór co w AktualizujBron.</summary>
    static (float Az, float El) KatyLufy(string g, float yaw, float pitch)
    {
        var d = new Basis(Vector3.Up, yaw) * new Basis(Vector3.Right, pitch) * Vector3.Forward;
        float az = g == "TAIL" ? Mathf.Atan2(d.X, d.Z) : Mathf.Atan2(-d.X, -d.Z);
        return (az, Mathf.Asin(Mathf.Clamp(d.Y, -1, 1)));
    }

    /// <summary>Kto obsadza rolę na kartce: „bot”, nick gracza albo „pusto” (host i klient mają te same listy).</summary>
    string ObsadaRoli(int rola)
    {
        if (rola == BotyRozkazy.RZaloga) return "wszyscy";
        int boty = 0; string nastroj = ""; var ludzie = new List<string>();
        foreach (var st in rola == BotyRozkazy.RStrzelcy ? new List<string>(BronBota.Keys) : new List<string> { BotyRozkazy.Stanowiska[rola] })
        {
            if (NaStanowisku(st) is string n) ludzie.Add(n);
            else if (siec.Boty.TryGetValue(KluczeFoteli.IndexOf(st), out var b) && b.Sprawny) { boty++; nastroj = OpisNastroju(b.Emocja); }
        }
        if (boty > 0) ludzie.Insert(0, boty == 1 ? nastroj == "" ? "bot" : $"bot, {nastroj}" : $"boty: {boty}");
        return ludzie.Count == 0 ? "pusto" : string.Join(", ", ludzie);
    }

    string? NaStanowisku(string st)
    {
        int f = KluczeFoteli.IndexOf(st);
        if (f >= 0) foreach (var g in siec.Gracze.Values) if (g.Fotel == f) return g.Nazwa;
        return null;
    }

    /// <summary>Host: skąd boty biorą to, czego nie ma w symulacji (ludzie na stanowiskach, naboje, arkusz nawigatora).</summary>
    void RozkazyPrzygotuj()
    {
        hud.Rozkazy.Obsada = ObsadaRoli;
        boty.Czlowiek = NaStanowisku;
        boty.Naboje = st => strz.St.TryGetValue(BronBota[st], out var km) ? (km.Km.Amunicja, km.Km.Skrzynki) : null;
        boty.PrzekazKontakt = () => NaPolecenie(Siec.PolKontakt, 0, siec.MojeId);
    }

    // odpowiedź na moje pytanie pokazuje się u mnie dużą kartką, choćby normalnie dotyczyła innego stanowiska
    string odpowiedzOd = ""; double odpowiedzDo;
    static readonly string[] Odpowiada = { "STRZELCY", "RADIO", "MECHANIK", "NAWIGATOR", "RADAR", "DRUGI PILOT", "BOMBARDIER", "ZAŁOGA" };
    bool OdpowiedzDlaMnie(string t) => czasGry < odpowiedzDo && Komunikaty.Rozpoznaj(t).Etykieta is var e
        && (e == odpowiedzOd || e == "RAPORT" || t.StartsWith("Prośba: ") || odpowiedzOd == "ZAŁOGA" && Array.IndexOf(Odpowiada, e) >= 0);

    const double KrotkieTab = 0.25;   // s: krócej = stuknięcie, kartka zostaje otwarta
    double tabOd; ulong tabKlatka; bool tabStuk;
    /// <summary>Kartka pytań i rozkazów (Gra/KartkaRozkazow.cs): trzymany Tab i puszczenie nad pozycją albo stuknięcie i klik.</summary>
    void KartkaRozkazowKrok()
    {
        var kartkaR = hud.Rozkazy;
        if (rozkazyZrzutOn)
        {   // zrzuty: kartka otwarta na stałe
            if (gra && czasGry > 0.5 && !kartkaR.Otwarte) { kartkaR.Otworz(rozkazyZrzut); kartkaR.Wymus = rozkazyZrzutKursor; }
            return;
        }
        bool wolno = gra && !hud.MenuWidoczne && !mapa.Visible && !kartka.Visible && !hud.Pisze;
        double teraz = Time.GetTicksMsec() / 1000.0;
        if (!kartkaR.Otwarte)
        {
            if (wolno && Input.IsActionJustPressed("kolo_rozkazow")) { kartkaR.Otworz(); tabOd = teraz; tabKlatka = Engine.GetProcessFrames(); tabStuk = false; }
            return;
        }
        int w = kartkaR.Klik(out bool koniec);
        if (wolno && w < 0 && !koniec)
        {
            if (tabStuk) { if (!Input.IsActionJustPressed("kolo_rozkazow")) return; }
            else if (Input.IsActionPressed("kolo_rozkazow")) return;
            else if (teraz - tabOd < KrotkieTab || Engine.GetProcessFrames() - tabKlatka <= 2)   // klatki: stuknięcie przy przycięciu gry
                { tabStuk = true; return; }
            else w = kartkaR.Wybor;
        }
        kartkaR.Zamknij();
        kursor = false;   // pętla kursora sama przywróci tryb myszy i wyśrodkuje kursor
        if (wolno) Input.MouseMode = Input.MouseModeEnum.Captured;
        if (w < 0 || !wolno) return;
        int rola = BotyRozkazy.Wszystkie[w].Rola;
        odpowiedzOd = Odpowiada[rola]; odpowiedzDo = czasGry + (rola == BotyRozkazy.RRadio ? 150 : 4);   // radio czeka na odpowiedź bazy
        siec.WyslijPolecenie(Siec.PolBot, w);
    }
}
