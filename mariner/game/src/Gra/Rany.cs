// Rany załogi w grze (od 2026-12-15; rozbudowa 2026-12-22: części ciała, krwawienie, omdlenia, pierwsza pomoc — Sim/ZdrowieZalogi.cs).
// Host: każde przebicie poszycia (Systemy.NoweTrafienia) sprawdza ciała graczy (Sim/RanyZalogi.cs), potem co klatkę fizyki liczy krew, ból
// i przytomność; stan idzie do wszystkich w liście graczy i w pozach. Naprawa wszystkiego (F8, nowa misja) leczy.
// Skutki u siebie: ranny chodzi wolniej i drżą mu ręce, ranny pilot słabiej steruje (Siec.ZlozStery); nieprzytomny i zabity nie chodzi,
// nie klika, nie steruje i nie strzela, a poza fotelem leży bezwładnie. Wygląd: RanyEkran.cs (własny obraz), SladyRan.cs (postacie), Ragdoll.cs.
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class Gra
{
    readonly Random losRan = new(4242);
    float drzenieYaw, drzeniePitch;
    static readonly ZdrowieZalogi zdrowy = new();

    ZdrowieZalogi MojeZdrowie() => siec.Gracze.TryGetValue(siec.MojeId, out var g) ? g.Zdr : zdrowy;
    int MojaRana() => MojeZdrowie().Stopien;
    /// <summary>Żyję i jestem przytomny.</summary>
    bool Sprawny() => MojeZdrowie().Sprawny;

    /// <summary>Host: jedno przebicie poszycia (układ modelu) — czy kogoś trafiło. szyba = miejsce, w którym pocisk rozbił szkło.</summary>
    void RanyHost(W3 wlot, W3 kier, RodzajBroni r, Vector3? szyba)
    {
        bool zmiana = false;
        foreach (var g in Ludzie())
        {
            if (g.Zdr.Zabity || PozaKadlubem(g)) continue;
            bool fotel = g.Fotel >= 0 && g.Fotel < Fotele.Count, siedzi = fotel && !KluczeFoteli[g.Fotel].StartsWith("waist");
            var (dol, gora) = siedzi ? RanyZalogi.CialoSiedzacy(W(Fotele[g.Fotel]))
                : fotel ? RanyZalogi.Cialo(W(Fotele[g.Fotel]) - new W3(0, Oczy, 0))
                : RanyZalogi.Cialo(W(g.Poz), W(g.Srodek), (PostawaZalogi.Stan)g.Postawa, g.Yaw);
            var (st, cz) = RanyZalogi.Skutek(wlot, kier, r, dol, gora, losRan, siedzi, sys.Pancerz);
            bool szklo = false;
            if (st == 0 && szyba is { } sz) { (st, cz) = RanyZalogi.SkutekSzkla(W(sz), kier, r, dol, gora, losRan); szklo = st > 0; }
            if (st == 0) continue;
            Zran(g, cz, st, true, szklo); zmiana = true;
        }
        if (zmiana) siec.WyslijListe();
    }

    void Zran(InfoGracza g, CzescCiala cz, int stopien, bool pocisk, bool szklo = false)
    {
        bool przytomny = g.Zdr.Sprawny;
        g.Zdr.Zran(cz, stopien, pocisk, losRan);
        siec.WyslijMeldunek(g.Zdr.Zabity ? $"{Imie(g)} — trafiony {ZdrowieZalogi.Gdzie[(int)cz]}, nie żyje!"
            : $"{Imie(g)} — {(g.Zdr.Rana[(int)cz] >= 2 ? "ciężko ranny" : "ranny")} {(szklo ? "odłamkami szkła " : "")}{ZdrowieZalogi.Gdzie[(int)cz]}{(przytomny && !g.Zdr.Sprawny ? ", stracił przytomność" : "")}!");
    }

    /// <summary>Host: gracz uderzył ciałem o wnętrze kadłuba z prędkością v (m/s) — może być ranny (stłuczenie, bez krwi).</summary>
    void RanyUderzenie(long kto, double v, string zginal = "rzucony o kadłub, nie żyje!")
    {
        if (!siec.Gracze.TryGetValue(kto, out var g) || g.Zdr.Zabity) return;
        int sk = RanyZalogi.Uderzenie(v, losRan);
        if (sk == 0) return;
        if (sk >= RanyZalogi.Zabity) { g.Zdr.Zabij(); siec.WyslijMeldunek($"{g.Nazwa} — {zginal}"); }
        else Zran(g, RanyZalogi.CzescUderzenia(losRan), sk, false);
        siec.WyslijListe();
    }

    /// <summary>Host: samolot uderzył w wodę, rafę albo brzeg — wstrząs dla wszystkich w kadłubie, mocniejszy dla stojących (trzymający się = w pasach).</summary>
    void RanyWstrzas()
    {
        double g = sys.UderzenieZalogi, dv = sys.WstrzasZalogi;
        if (g <= 0 && dv <= 0) return;
        sys.UderzenieZalogi = sys.WstrzasZalogi = 0;
        var zabici = new List<string>(); var ranni = new List<string>();
        foreach (var x in Ludzie().ToList())
        {
            if (x.Zdr.Zabity || PozaKadlubem(x)) continue;
            bool siedzi = x.Fotel >= 0 && x.Fotel < Fotele.Count, wPasach = siedzi || x.Postawa == (int)PostawaZalogi.Stan.Trzyma || x.Postawa is >= 4 and < 10;
            double v = RanyZalogi.WstrzasNaMiejscu(g, dv, wPasach, siedzi ? Fotele[x.Fotel].Z : Tulow(x).Z) * (0.8 + 0.4 * losRan.NextDouble());
            int sk = RanyZalogi.Uderzenie(v, losRan);
            if (sk == 0) continue;
            if (sk >= RanyZalogi.Zabity) x.Zdr.Zabij();
            else
            {
                x.Zdr.Zran(RanyZalogi.CzescUderzenia(losRan), sk, false, losRan);
                if (v > 9) x.Zdr.Zran(RanyZalogi.CzescUderzenia(losRan), 1, losRan.NextDouble() < 0.5, losRan);      // druga rana, czasem krwawi
                if (sk == RanyZalogi.Ciezko && losRan.NextDouble() < (v - 5) / 8) x.Zdr.Zemdlej(20 + 60 * losRan.NextDouble());
            }
            (x.Zdr.Zabity ? zabici : ranni).Add(Imie(x) + (x.Zdr.Nieprzytomny ? " (nieprzytomny)" : ""));
        }
        if (zabici.Count + ranni.Count == 0) return;
        siec.WyslijMeldunek("Uderzenie!" + (zabici.Count > 0 ? $" Zginęli: {string.Join(", ", zabici)}." : "") + (ranni.Count > 0 ? $" Ranni: {string.Join(", ", ranni)}." : ""));
        siec.WyslijListe();
    }

    readonly Dictionary<long, double> pomocBota = new();
    const double CzasPomocyBota = 20, CzasPomocyKolegi = 40;   // s (C): gracz nieprzytomny i nie ma innego gracza; ranny bot (najpierw mogą pomóc gracze)

    /// <summary>Host, w fizyce: krew, ból, przytomność; bot opatruje nieprzytomnego, gdy nie ma innego sprawnego gracza.</summary>
    void ZdrowieHost(double dt)
    {
        RanyWstrzas();
        double g1 = sim.SilaWlasciwa.Y / Jedn.G;
        bool zmiana = OparzeniaHost(dt);
        int sprawneBoty = siec.Boty.Values.Count(b => b.Sprawny);
        foreach (var g in Ludzie())
        {
            var z = g.Zdr;
            if (z.Zabity) continue;
            bool sprawny = z.Sprawny, bot = g.Id < 0;
            if (!bot) CieploHost(g, dt);      // boty nie marzną: nie umieją odejść od dziury ani wziąć koca
            z.KrokOddechu(dt, !PozaKadlubem(g) && (g.Fotel >= 0 || g.Postawa < PozaSamolotem.KodStoi) && sys.WodaNad(sim, W(Usta(g))) > 0.05);
            if (!z.Zabity) z.Krok(dt, PozaKadlubem(g) ? 1 : g1);
            if (z.Zabity) { siec.WyslijMeldunek(z.Utopiony ? $"{Imie(g)} — utonął!" : z.Morfina >= ZdrowieZalogi.MorfinaSmierc ? $"{Imie(g)} — za dużo morfiny, nie żyje!" : z.Cieplo <= ZdrowieZalogi.CieploSmierci ? $"{g.Nazwa} — zamarzł, nie żyje!" : $"{Imie(g)} — wykrwawił się, nie żyje!"); zmiana = true; continue; }
            if (sprawny != z.Sprawny) { siec.WyslijMeldunek(z.Sprawny ? $"{Imie(g)} odzyskał przytomność." : $"{Imie(g)} stracił przytomność!"); zmiana = true; }
            bool sam = z.Krwawiacy && (bot ? sprawneBoty > 0 : !z.Sprawny && sprawneBoty > 0);
            if (sam && !bot) foreach (var x in siec.Gracze.Values) if (x != g && x.Sprawny) { sam = false; break; }
            if (!sam) { pomocBota.Remove(g.Id); continue; }
            double t = pomocBota.GetValueOrDefault(g.Id) + dt;
            if (t > (bot ? CzasPomocyKolegi : CzasPomocyBota)) { t = 0; int nr = z.Opatrz(); siec.WyslijMeldunek($"{(bot ? "Załoga opatrzyła" : "Bot opatrzył")}: {Imie(g)}, {ZdrowieZalogi.Nazwy[nr]}."); zmiana = true; }
            pomocBota[g.Id] = t;
        }
        if (zmiana) siec.WyslijListe();
    }

    // ---------------- pierwsza pomoc (J) ----------------
    const double ZasiegPomocy = 1.4;
    const long Nikt = long.MinValue;   // numery botów są ujemne
    long pacjent = Nikt; double pomocT; string pomocOpis = "";

    static Vector3 Tulow(InfoGracza g) => g.Fotel >= 0 && g.Fotel < Fotele.Count ? Fotele[g.Fotel] - new Vector3(0, 0.6f, 0)
        : g.Postawa >= PozaSamolotem.KodStoi ? g.Poz + new Vector3(0, 1, 0) : g.Postawa is 0 or 1 ? g.Poz + new Vector3(0, g.Postawa == 0 ? 1.0f : 0.2f, 0) : g.Srodek;

    /// <summary>Gdzie są usta (układ modelu): od nich zależy, czy pod wodą da się oddychać.</summary>
    static Vector3 Usta(InfoGracza g) => g.Fotel >= 0 && g.Fotel < Fotele.Count ? Fotele[g.Fotel] - new Vector3(0, 0.1f, 0)
        : g.Postawa == 0 ? g.Poz + new Vector3(0, 1.5f - g.Obnizenie, 0) : g.Postawa == 1 ? g.Poz + new Vector3(0, 0.25f, 0) : g.Srodek;

    bool apteczkaJ; ulong apteczkaKlatka;   // J, które właśnie zamknęło albo otworzyło apteczkę

    /// <summary>Stojący przy mnie w zasięgu rąk (z fotela leczy się tylko siebie).</summary>
    bool WZasiegu(InfoGracza g)
    {
        var d = Tulow(g) - ja.Poz;
        return new Vector2(d.X, d.Z).Length() < ZasiegPomocy && d.Y > -0.6f && d.Y < 2.0f;
    }

    InfoGracza? Najblizszy(Func<ZdrowieZalogi, bool> kto)
    {
        InfoGracza? cel = null; float bd = float.MaxValue;
        if (MojFotel() < 0)
            foreach (var g in Ludzie())
                if (g.Id != siec.MojeId && g.Fotel != FotelTratwy && kto(g.Zdr) && WZasiegu(g) && Tulow(g).DistanceTo(ja.Poz) is var d && d < bd) { bd = d; cel = g; }
        return cel;
    }

    /// <summary>Potrzebuje pomocy, którą ta apteczka jeszcze ma (wtedy J leczy, a nie naprawia instalację).</summary>
    static bool Pilne(ZdrowieZalogi z, Apteczka a)
    {
        bool Ma(SrodekMed s) => a.Ile[(int)s] > 0 && z.Najlepsza(s) >= 0;
        return Ma(SrodekMed.Plaster) || Ma(SrodekMed.OpatrunekMaly) || Ma(SrodekMed.OpatrunekDuzy) || Ma(SrodekMed.Masc)
            || z.Nieprzytomny && !z.Zabity && !z.SpiPoMorfinie && z.Krew >= ZdrowieZalogi.KrewPrzebudzenia && a.Ile[(int)SrodekMed.Amoniak] > 0;
    }

    /// <summary>J: z apteczką otwiera ją przy rannym (albo dla siebie), bez niej trzymane zakłada opatrunek osobisty. True = J zajęte.</summary>
    bool PierwszaPomoc(double dt)
    {
        pomocOpis = "";
        if (hud.Apteczka.Otwarta) return true;
        if (!Sprawny() || Zewnatrz || postawa.S == PostawaZalogi.Stan.Leci) { pacjent = Nikt; return false; }
        if (!Input.IsActionPressed("napraw_inst")) apteczkaJ = false;
        bool wolno = !hud.Pisze && !hud.MenuWidoczne && !apteczkaJ;
        var moje = MojeZdrowie();
        if (MojaApteczka() is { } ap)
        {
            var ranny = Najblizszy(z => Pilne(z, ap));
            if (ranny == null && !Pilne(moje, ap)) return false;
            pomocOpis = $"J — otwórz apteczkę: {(ranny == null ? "opatrz się" : $"{Imie(ranny)}{(ranny.Sprawny ? "" : ", NIEPRZYTOMNY")}")}";
            if (wolno && Input.IsActionJustPressed("napraw_inst")) OtworzNaJ(ranny?.Id ?? siec.MojeId);
            return true;
        }
        var cel = Najblizszy(z => z.DoOpatrzenia(true) >= 0);
        bool sam = cel == null && moje.DoOpatrzenia(true) >= 0;
        long id = sam ? siec.MojeId : cel?.Id ?? Nikt;
        if (id != pacjent) { pacjent = id; pomocT = 0; }
        if (id == Nikt || !moje.Pakiet)
        {   // nie ma czym opatrzyć: podpowiedź, gdzie wisi apteczka; J dalej naprawia instalacje
            if (moje.Krwawiacy || Najblizszy(z => z.Krwawiacy) != null) pomocOpis = $"{(id == Nikt ? "Opatrunek przesiąka, potrzebny duży" : "Opatrunek osobisty zużyty")} — {GdzieApteczka()}";
            return false;
        }
        int nr = (sam ? moje : cel!.Zdr).DoOpatrzenia(true);
        double czas = sam ? ZdrowieZalogi.CzasOpatrunkuSam : ZdrowieZalogi.CzasOpatrunku;
        bool trzyma = wolno && Input.IsActionPressed("napraw_inst");
        if (trzyma && pomocT == 0) dzwiek.Efekt("apteczka_bandaz", 0.6);
        pomocT = trzyma ? pomocT + dt : 0;
        string kogo = sam ? $"swoją ranę ({ZdrowieZalogi.Nazwy[nr]})" : $"ranę: {Imie(cel!)}, {ZdrowieZalogi.Nazwy[nr]}{(cel.Sprawny ? "" : ", NIEPRZYTOMNY")}";
        pomocOpis = trzyma ? $"Opatruję {kogo}  {pomocT:F1}/{czas:F0} s" : $"J (trzymaj) — opatrunek osobisty na {kogo}";
        if (pomocT > czas) { pomocT = 0; siec.WyslijPolecenie(Siec.PolOpatrz, sam ? 0 : (int)id); }
        return true;
    }

    void OtworzNaJ(long kogo) { apteczkaKlatka = Engine.GetProcessFrames(); OtworzApteczke(kogo); }

    /// <summary>Host: a stoi przy b (zasięg z zapasem na opóźnienie pozycji).</summary>
    static bool Dosiega(InfoGracza a, InfoGracza b)
    {
        var d = Tulow(b) - Tulow(a);
        return a.Fotel < 0 && new Vector2(d.X, d.Z).Length() <= 2.2f && Mathf.Abs(d.Y) <= 2.2f;
    }

    /// <summary>Host: kto założył komu swój opatrunek osobisty (0 = sobie).</summary>
    void OpatrzHost(long kto, long kogo)
    {
        if (kogo == 0) kogo = kto;
        if (!siec.Gracze.TryGetValue(kto, out var a) || Osoba(kogo) is not { } b || !a.Sprawny || !a.Zdr.Pakiet) return;
        if (kto != kogo && !Dosiega(a, b)) return;
        if (b.Zdr.OpatrunekOsobisty() is not { } opis) return;
        a.Zdr.Pakiet = false;
        siec.WyslijMeldunek(kto == kogo ? $"{a.Nazwa} opatrzył się: {opis}." : $"{a.Nazwa} opatrzył: {Imie(b)} — {opis}.");
        siec.WyslijListe();
    }

    /// <summary>Host: gracz kto ściąga nieprzytomnego albo zabitego z fotela f (2026-12-22; dotąd ciało blokowało stanowisko do końca lotu).</summary>
    void ZdejmijZabitego(long kto, int f)
    {
        if (f < 0 || f >= Fotele.Count || !siec.Gracze.TryGetValue(kto, out var g) || !g.Sprawny || g.Fotel >= 0) return;
        if (new Vector2(g.Poz.X - Fotele[f].X, g.Poz.Z - Fotele[f].Z).Length() > 1.3f || wn.Jest && !wn.FotelDostepny(g.Poz.Y, Fotele[f].X, Fotele[f].Y, Fotele[f].Z)) return;
        foreach (var z in siec.Gracze.Values)
        {
            if (z.Fotel != f || z.Sprawny) continue;
            siec.ZwolnijFotel(z.Id);
            siec.WyslijMeldunek($"{g.Nazwa} ściąga {z.Nazwa} z fotela ({NazwyFoteli[f]}). Stanowisko wolne.");
            return;
        }
        if (siec.Boty.TryGetValue(f, out var b) && b.Fotel == f && !b.Sprawny)
        {
            NaPodloge(b, f);
            siec.WyslijMeldunek($"{g.Nazwa} ściąga z fotela: {NazwyFoteli[f]} ({(b.Zdr.Zabity ? "nie żyje" : "nieprzytomny")}). Stanowisko wolne.");
        }
    }

    /// <summary>Host: naprawa wszystkiego / nowa misja — wszyscy zdrowi.</summary>
    void RanyLecz()
    {
        bool zmiana = BotyOdNowa();
        foreach (var g in siec.Gracze.Values) if (!g.Zdr.Zdrowy || !g.Zdr.Pakiet) { g.Zdr.Ulecz(); zmiana = true; }
        siec.LeczRezerwacje(); ResetApteczek(false);
        if (zmiana) siec.WyslijListe();
    }

    /// <summary>Mój mnożnik chodu: rany i niesiona skrzynka amunicji.</summary>
    float MojChod() => (float)MojeZdrowie().Chod * (NioseSkrzynke() ? ChodZeSkrzynka : 1f);

    /// <summary>Drżenie rąk rannego: wolne kołysanie wzroku (i promienia klikania), mocniejsze przy bólu i ranie ręki.</summary>
    void DrzenieRany(double czas)
    {
        float a = (float)MojeZdrowie().Drzenie + DrzenieStrachu();
        float ny = a * (Mathf.Sin((float)czas * 1.7f) * 0.6f + Mathf.Sin((float)czas * 4.3f) * 0.4f);
        float np = a * (Mathf.Sin((float)czas * 1.3f + 1f) * 0.6f + Mathf.Sin((float)czas * 3.7f) * 0.4f);
        float dr = (float)MojeZdrowie().Dreszcze * 0.0035f * (0.55f + 0.45f * Mathf.Sin((float)czas * 1.1f));   // dreszcze: szybkie, falami
        ny += dr * Mathf.Sin((float)czas * 47); np += dr * Mathf.Sin((float)czas * 53 + 1);
        ja.Yaw += ny - drzenieYaw; ja.Pitch += np - drzeniePitch;
        drzenieYaw = ny; drzeniePitch = np;
    }

    string KomunikatRany()
    {
        var z = MojeZdrowie();
        if (z.Zabity) return (z.Utopiony ? "UTONĄŁEŚ" : "ZGINĄŁEŚ") + " — możesz tylko patrzeć (F8 / nowa misja przywraca załogę).";
        if (z.Oddech < 0.97 && !z.Nieprzytomny) return $"POD WODĄ — wstrzymujesz oddech, zostało {z.Oddech * ZdrowieZalogi.CzasOddechu:F0} s. Do włazu albo w górę!";
        if (z.Nieprzytomny) return z.Oddech < 0.5 ? "TONIESZ — straciłeś przytomność pod wodą, ktoś musi cię wynieść." : z.Krwawiacy ? "STRACIŁEŚ PRZYTOMNOŚĆ — krwawisz, ktoś musi cię opatrzyć (J)." : z.SpiPoMorfinie ? "ŚPISZ PO MORFINIE — za duża dawka, to potrwa kilka minut." : z.Cieplo < ZdrowieZalogi.CieploPrzebudzenia ? "STRACIŁEŚ PRZYTOMNOŚĆ Z ZIMNA — ktoś musi cię ściągnąć i okryć kocem." : "STRACIŁEŚ PRZYTOMNOŚĆ — zaraz się ockniesz.";
        string zimno = KomunikatZimna(z);
        if (z.Stopien == 0) return zimno;
        var l = new List<string>();
        for (int i = 0; i < ZdrowieZalogi.Czesci; i++) if (z.Rana[i] > 0) l.Add(ZdrowieZalogi.Nazwy[i] + (z.Opaska[i] ? " (opaska uciskowa)" : z.Przesiaka[i] ? " (przesiąka)" : z.Krwawi[i] ? " (krwawi)" : z.Oparzona[i] ? " (oparzenie)" : z.Opatrzona[i] ? " (opatrzona)" : ""));
        return $"{(z.Stopien >= 2 ? "CIĘŻKO RANNY" : "RANNY")}: {string.Join(", ", l)}{(z.Krwawiacy ? $". Krew {z.Krew * 100:F0}% — opatrz ranę (J)." : ".")}{(z.Zakazony ? " Rana się jątrzy — sulfadiazyna z apteczki." : "")}{(z.Cieplo < 36 ? "\n" + zimno : "")}";
    }

    // ---------------- zrzuty: --pacjent=x,y,z|stanowisko;NogaL:2,Klatka:1;omdlaly;apteczka (kilka flag = kilka postaci) ----------------
    // --moje_rany=NogaL:2,…[;krew=0.7][;omdlaly]: to samo dla siebie
    readonly RanyEkran ranyEkran = new();
    string mojeRanyTest = "";
    void MojeRanyTest()
    {
        if (!siec.Gracze.TryGetValue(siec.MojeId, out var g)) return;
        foreach (var c in mojeRanyTest.Split(';', ','))
            if (c.StartsWith("krew=")) g.Zdr.Krew = Lf(c[5..]);
            else if (c.StartsWith("cieplo=")) g.Zdr.Cieplo = Lf(c[7..]);
            else if (c.StartsWith("mokry=")) g.Zdr.Mokry = Lf(c[6..]);
            else if (c == "koc") g.Zdr.Koc = true;
            else if (c == "omdlaly") g.Zdr.Zemdlej(3);
            else if (c.Split(':') is { Length: 2 } p) g.Zdr.Zran(Enum.Parse<CzescCiala>(p[0]), int.Parse(p[1]), true, losRan);
        mojeRanyTest = "";
    }

    /// <summary>Ranną rękę trzyma zgiętą przy brzuchu (stojący i siedzący); po UstawAwatar.</summary>
    static void PozaRannego(Node3D a, ZdrowieZalogi z)
    {
        foreach (var (lit, cz, zn) in new[] { ("L", CzescCiala.RekaL, -1f), ("P", CzescCiala.RekaP, 1f) })
        {
            if (z.Rana[(int)cz] < 1 || a.GetNodeOrNull<Node3D>("Biodra/Reka" + lit) is not Node3D rk) continue;
            rk.Rotation = new Vector3(0.25f, 0, 0);
            if (rk.GetNodeOrNull<Node3D>("Przedramie") is Node3D p) p.Basis = new Basis(Vector3.Up, zn * 1.0f) * new Basis(Vector3.Right, 1.75f);
        }
    }

    readonly List<string> pacjenciTest = new();
    void PacjenciTest()
    {
        foreach (var opis in pacjenciTest)
        {
            var p = opis.Split(';'); long id = 900 + siec.Gracze.Count;
            var g = new InfoGracza { Id = id, Nazwa = "Kowalski", Fotel = KluczeFoteli.IndexOf(p[0]) };
            g.Yaw = Mathf.Pi;
            if (g.Fotel < 0) { var v = p[0].Split(','); g.Poz = new Vector3(Lf(v[0]), Lf(v[1]), Lf(v[2])); g.Srodek = g.Poz + new Vector3(0, 0.3f, 0); }
            if (p.Length > 1) foreach (var r in p[1].Split(',')) if (r.Split(':') is { Length: 2 } c) { int i = (int)Enum.Parse<CzescCiala>(c[0]); g.Zdr.Rana[i] = byte.Parse(c[1]); g.Zdr.Krwawi[i] = true; }
            if (p.Length > 2 && p[2] == "opatrzony") while (g.Zdr.Opatrz() >= 0) { }
            if (p.Length > 2 && p[2] == "omdlaly") g.Zdr.Zemdlej(9999);
            if (p[^1] == "koc") g.Zdr.Koc = true;
            if (p[^1] == "apteczka") siec.Apteczki[1].Kto = id;
            siec.Gracze[id] = g;
        }
        pacjenciTest.Clear();
        foreach (var g in siec.Gracze.Values) if (g.Id >= 900 && !g.Sprawny && g.Fotel < 0 && czasGry > 1.5) g.Postawa = 1;
    }
}
