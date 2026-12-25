// Boty na wolnych stanowiskach — część Godota (logika stanowisk w Sim/BotyZalogi.cs, liczy host).
// Host co klatkę fizyki sprawdza, które stanowiska są wolne (nikt nie siedzi w fotelu ani nie stoi przy pulpicie),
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
    bool koloZrzutOn; int koloZrzut = -1, koloZrzutN = -1;   // --kolo=ROLA[,N] (zrzuty)

    static readonly Dictionary<string, string> BronBota = new()
        { ["turret_bow"] = "BOW", ["turret_dorsal"] = "DORSAL", ["turret_tail"] = "TAIL", ["waist_L"] = "WAIST_L", ["waist_P"] = "WAIST_P" };

    readonly Dictionary<int, double> stoiPrzyOd = new();
    /// <summary>Człowiek siedzi na stanowisku albo stoi przy nim (do 0,9 m od fotela, ten sam pokład) dłużej niż 2 s
    /// (przechodzący korytarzem nie wypędza bota; przy pulpicie można klikać na stojąco — wtedy bot nie przeszkadza).</summary>
    bool CzlowiekNaStanowisku(int f)
    {
        var p = Fotele[f];
        bool stoi = false;
        foreach (var g in siec.Gracze.Values)
        {
            if (g.Fotel == f) return true;
            if (g.Id == siec.MojeId && ujecieOczy != null) continue;   // zrzuty: oczy w dowolnym punkcie to tylko kamera
            if (g.Postawa >= PozaSamolotem.KodStoi) continue;   // stoi na dachu albo pływa, nie przy pulpicie
            if (!g.Sprawny) continue;   // nieprzytomny albo ciało obok fotela nie obsadza stanowiska
            if (g.Fotel < 0 && new Vector2(g.Poz.X - p.X, g.Poz.Z - p.Z).Length() < 0.9f && Mathf.Abs(g.Poz.Y - p.Y) < 2.0f) stoi = true;
        }
        if (!stoi) { stoiPrzyOd.Remove(f); return false; }
        if (!stoiPrzyOd.ContainsKey(f)) stoiPrzyOd[f] = czasGry;
        return czasGry - stoiPrzyOd[f] > 2;
    }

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
            KtosNaKlapie = _ =>
            {
                foreach (var g in siec.Gracze.Values) if (g.Fotel < 0 && g.Postawa < PozaSamolotem.KodStoi && wn.WOtworzePokladu(g.Poz.X, g.Poz.Z, 0.15)) return true;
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
        boty.Aktywne.Clear();
        ProbaFotela();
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
            if (czasGry - wolneOd[st] >= (stery ? PowrotDoSterow : PowrotBota)) boty.Aktywne.Add(st);
        }
        if (!pauza && boty.Chod is { PozaFotelem: true } cb)
            bujanieBota.Krok(dt, PostawaZalogi.Odczuwana(PostawaZalogi.Sila(sim.SilaWlasciwa, sim.Q), sim.Om, sim.Eps, cb.Poz + new W3(0, 1, 0) - sim.SrodekMasyModelu),
                -Math.Sin(cb.Yaw), -Math.Cos(cb.Yaw), 0);
        else if (!pauza) bujanieBota.Reset();
        if (!pauza) boty.Krok(dt, sim, sys);
        RuchyMechanikaHost();

        // lista botów dla sieci i postaci
        int wersja = 0;
        foreach (var st in boty.Aktywne) wersja = wersja * 31 + KluczeFoteli.IndexOf(st) + 1;
        foreach (var f in new List<int>(siec.Boty.Keys)) if (!boty.Aktywne.Contains(KluczeFoteli[f])) siec.Boty.Remove(f);
        foreach (var st in boty.Aktywne)
        {
            int f = KluczeFoteli.IndexOf(st);
            if (!siec.Boty.TryGetValue(f, out var b)) { b = new InfoGracza { Id = Siec.IdBota(f), Nazwa = "bot", Fotel = f, Yaw = KierFoteli[f] }; siec.Boty[f] = b; }
            b.Fotel = f;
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
        if (wersja != wersjaBotow) { wersjaBotow = wersja; siec.WyslijListe(); }
    }

    /// <summary>Host, w klatce: strzelcy-boty celują (wzrok = kierunek lufy; Gra.AktualizujBron obraca km) i strzelają.</summary>
    void BotyStrzelcy(double dt)
    {
        if (!siec.JestHostem) return;
        foreach (var (st, g) in BronBota)
        {
            if (!strz.St.TryGetValue(g, out var km)) continue;
            int f = KluczeFoteli.IndexOf(st);
            bool aktywny = boty.Ma(st) && f >= 0 && siec.Boty.TryGetValue(f, out _);
            km.Bot = aktywny;
            if (!aktywny)
            {   // bot zszedł (gracz przejął km): u klientów puść spust
                botyStrzelcy.Remove(st);
                if (botOgienWyslany.Remove(g, out var ost) && ost.Spust) siec.WyslijOgien(Array.IndexOf(Strzelanie.Bronie, g), false, km.Km.Pakuj());
                continue;
            }
            var b = siec.Boty[f];
            if (!botyStrzelcy.TryGetValue(st, out var bs)) botyStrzelcy[st] = bs = new BotStrzelca(st.GetHashCode());
            var os = new W3(km.Os.X, km.Os.Y, km.Os.Z) - sim.SrodekMasyModelu;
            var wylot = sim.Poz + sim.Q.Obroc(os);
            var gr = Granice[g];
            bool Mozna(W3 kSw)
            {
                var (yaw, pitch) = WzrokZ(sim.Q.OdwrocObroc(kSw));
                var (az, el) = KatyLufy(g, yaw, pitch);
                if (gr.AzMin > -100 && (az < gr.AzMin || az > gr.AzMax)) return false;
                if (el < gr.ElMin || el > gr.ElMax) return false;
                if (g.StartsWith("WAIST")) { var (a2, e2) = OknoWlazu(az, el, g == "WAIST_L"); if (Mathf.Abs(a2 - az) > 0.03f || Mathf.Abs(e2 - el) > 0.03f) return false; }
                return sys.WiezaZasilana(g);
            }
            var (kier, spust, obsl) = bs.Krok(dt, wylot, sim.V, sys.CeleStrzelcow, km.Km, Mozna);
            if (obsl) km.Km.Obsluga();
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
            }
            if (boty.OgienWstrzymany(st)) spust = false;   // rozkaz z kołowego menu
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

    /// <summary>Kołowe menu rozkazów (Gra/KoloRozkazow.cs): trzymany klawisz otwiera koło, puszczenie wysyła wybrany rozkaz do hosta.</summary>
    void KoloRozkazowKrok()
    {
        var kolo = hud.Kolo;
        if (koloZrzutOn)
        {   // zrzuty: koło otwarte na stałe z wybranym rozkazem
            if (gra && czasGry > 0.5 && !kolo.Otwarte) { kolo.Otworz(koloZrzut); kolo.Wymus = koloZrzutN; }
            return;
        }
        bool wolno = gra && !hud.MenuWidoczne && !mapa.Visible && !kartka.Visible && !hud.Pisze;
        if (!kolo.Otwarte)
        {
            if (wolno && Input.IsActionJustPressed("kolo_rozkazow")) kolo.Otworz();
            return;
        }
        if (wolno && Input.IsActionPressed("kolo_rozkazow")) return;
        int w = kolo.Zamknij();
        kursor = false;   // pętla kursora sama przywróci tryb myszy i wyśrodkuje kursor
        if (wolno) Input.MouseMode = Input.MouseModeEnum.Captured;
        if (w >= 0 && wolno) siec.WyslijPolecenie(Siec.PolBot, w);
    }
}
