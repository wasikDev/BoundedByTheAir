// Boty ranne, nieprzytomne i zabite oraz ich ucieczka z tonącego samolotu (od 2027-01-02, decyzja usera: boty mogą ginąć i zostawiać
// puste stanowiska). Host. Nieprzytomny i zabity zostaje w siec.Boty jako ciało (w fotelu osunięty w pasach, poza nim na podłodze)
// i nie ma go w boty.Aktywne, więc stanowiska nikt nie obsługuje, dopóki ktoś go nie ocuci albo nie usiądzie na jego miejscu.
// Ucieczka: woda do pasa albo rozbity kadłub → wstaje, idzie do prawego włazu burtowego, wyrzuca tratwę i wsiada.
// ZGADNIĘTE: wszystkie czasy i odległości.
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class Gra
{
    sealed class MarszBota { public ChodBota? Chod; public double Czekaj; public bool DoDomu; }
    readonly Dictionary<int, MarszBota> marsz = new();      // klucz = fotel; bot jest w drodze do włazu, czeka przy nim albo wraca
    readonly Dictionary<int, InfoGracza> odlozone = new();  // boty, które ustąpiły miejsca człowiekowi (z ranami)
    static readonly W3 PrzyLuku = new(0.45, 1.3, 13.95);
    const double CzasSpokoju = 15;          // s bez zagrożenia, zanim wracają na stanowiska
    const double OdstepWsiadania = 1.5;     // s między ludźmi przechodzącymi przez właz
    double spokojOd, lukWolnyOd;

    /// <summary>Gracze i boty razem.</summary>
    IEnumerable<InfoGracza> Ludzie() => siec.Gracze.Values.Concat(siec.Boty.Values);
    InfoGracza? Osoba(long id) => id < 0 ? siec.Boty.GetValueOrDefault((int)(-100 - id)) : siec.Gracze.GetValueOrDefault(id);
    /// <summary>W tratwie, w wodzie, na lądzie albo pod spadochronem: uderzenia, pociski i woda w kabinie go nie dotyczą.</summary>
    static bool PozaKadlubem(InfoGracza g) => g.Fotel == FotelTratwy || g.Fotel < 0 && PozaSamolotem.KodSwiata(g.Postawa);
    /// <summary>Imię do meldunku: gracz ma swoje, bot nazwę stanowiska.</summary>
    static string Imie(InfoGracza g)
    {
        int f = (int)(-100 - g.Id);
        if (g.Id >= 0 || f < 0 || f >= NazwyFoteli.Count) return g.Nazwa;
        string n = NazwyFoteli[f]; return char.ToUpper(n[0]) + n[1..];
    }

    /// <summary>Stanowisko ma swojego człowieka, który teraz na nim nie pracuje: ciało, uciekinier albo rozbitek w tratwie.</summary>
    bool Zajety(int f) => siec.Boty.TryGetValue(f, out var b) && (!b.Sprawny || marsz.ContainsKey(f) || b.Fotel == FotelTratwy);

    bool SamolotTonie => sim.NaWodzie && (sys.KadlubRozbity || sim.Tonie || sys.Misja.Zatonal);

    /// <summary>Host, przed przydziałem stanowisk: kto stracił przytomność, kto ucieka, kto wraca.</summary>
    void RatunekBotow(double dt)
    {
        if (pauza) return;
        bool alarm = SamolotTonie || sim.NaWodzie && sys.Misja.Zagrozenie > 0 && siec.Gracze.Values.Any(WTratwie);
        bool wolno = sim.NaWodzie && sim.PoWodzieKt < 15;
        spokojOd = alarm ? 0 : spokojOd + dt;
        int kolejka = 0;
        foreach (var (f, b) in siec.Boty.OrderBy(x => Math.Abs(Fotele[x.Key].Z - PrzyLuku.Z)).ToList())
        {
            if (!b.Sprawny)
            {
                if (b.Fotel == FotelTratwy) continue;
                marsz.Remove(f);
                if (b.Fotel < 0) { b.Postawa = (byte)PostawaZalogi.Stan.Upadl; b.Srodek = b.Poz + new Vector3(0, 0.16f, 0); }
                else if (SiedziCzlowiek(f)) NaPodloge(b, f);      // ktoś usiadł na jego miejscu
                continue;
            }
            if (!wn.Jest) { if (b.Postawa == 1) { b.Postawa = 0; b.Fotel = f; } continue; }
            if (b.Postawa == (byte)PostawaZalogi.Stan.Upadl) { b.Postawa = 0; marsz[f] = new MarszBota { Czekaj = 1, DoDomu = true }; }   // ocknął się na podłodze
            bool mokro = sys.WodaNad(sim, W(Tulow(b))) > 0;
            if (!marsz.TryGetValue(f, out var m))
            {
                if (b.Fotel == FotelTratwy)
                {
                    if (spokojOd < CzasSpokoju || sys.Ponton.Odleglosc(sim) > Ponton.ZasiegZebrania) continue;
                    b.Poz = V3(StojPrzyLuku()); b.Fotel = -1; m = new MarszBota { DoDomu = true };
                }
                else if (wolno && (alarm || mokro)) m = new MarszBota { Czekaj = alarm ? 1 + 0.6 * kolejka++ : 0.5 };
                else continue;
                marsz[f] = m;
                if (!m.DoDomu && !alarm) siec.WyslijMeldunek($"{Imie(b)}: woda po pas, uciekam do włazu!");
            }
            bool suchoWDomu = sys.WodaNad(sim, W(Fotele[f]) - new W3(0, 0.6, 0)) < -0.1;
            if (!m.DoDomu && spokojOd > CzasSpokoju && suchoWDomu) m.DoDomu = true;
            else if (m.DoDomu && (alarm && wolno || !suchoWDomu)) m.DoDomu = false;
            Maszeruj(f, b, m, dt, alarm);
        }
    }

    W3 StojPrzyLuku() => wn.MiejsceDoStania(PrzyLuku) ?? PrzyLuku;

    void Maszeruj(int f, InfoGracza b, MarszBota m, double dt, bool alarm)
    {
        if ((m.Czekaj -= dt) > 0) return;
        if (m.Chod == null)
        {
            m.Chod = new ChodBota(geo.Wnetrze)
            {
                Yaw = b.Yaw,
                Mnoznik = p => Systemy.ChodWWodzie(Systemy.GlebokoscWody(p.Z, p.Y, k => sys.Woda[k])) * b.Zdr.Chod,
                // drzwi otwiera zawsze (w tłoku na schodkach wszyscy czekaliby na siebie), zamyka tylko za ostatnim
                KtosNaSchodkach = _ => sys.K.Poz(Kabina.I("WLAZ_53")) != 0 && Ludzie().Any(g => g != b && g.Fotel == -1 && g.Postawa < PozaSamolotem.KodStoi && wn.NaSchodkach(g.Poz.X, g.Poz.Z, 0.15)),
            };
            if (b.Fotel >= 0) m.Chod.Wstan(new W3(Fotele[f].X, Fotele[f].Y - 0.78, Fotele[f].Z));
            if (!m.Chod.PozaFotelem) { m.Chod.PozaFotelem = true; m.Chod.Poz = b.Fotel >= 0 ? StojPrzyLuku() : W(b.Poz); }
        }
        var cel = m.DoDomu ? wn.MiejsceDoStania(new W3(Fotele[f].X, Fotele[f].Y - 0.78, Fotele[f].Z)) ?? StojPrzyLuku() : StojPrzyLuku();
        bool jest = m.Chod.Idz(dt, cel, sys.K, true);
        b.Fotel = -1; b.Postawa = 0; b.Pitch = 0; b.Poz = V3(m.Chod.Poz); b.Yaw = (float)m.Chod.Yaw;
        if (!jest) return;
        if (m.DoDomu) { m.Chod.Reset(sys.K); marsz.Remove(f); b.Fotel = f; return; }   // dalej zwykły przydział: obsada albo ustąpienie miejsca
        m.Chod.Obroc(-Math.PI / 2, dt);      // twarzą do prawej burty
        if (!alarm || czasGry < lukWolnyOd) return;
        var p = sys.Ponton;
        if (p.Stan == StanPontonu.Schowany)
        {
            if (!sim.NaWodzie || sim.V.Dl > 6 * Jedn.Kt) return;
            siec.WyslijMeldunek($"{Imie(b)}: {p.Przelacz(sim)}"); lukWolnyOd = czasGry + 3; return;
        }
        if (p.Stan is not (StanPontonu.Przy or StanPontonu.Dryfuje) || p.Odleglosc(sim) > Ponton.ZasiegZebrania) return;
        sys.K.Ustaw(Kabina.I("WLAZ_BURTA_P"), 1);
        m.Chod.Reset(sys.K); marsz.Remove(f); b.Fotel = FotelTratwy; lukWolnyOd = czasGry + OdstepWsiadania;
    }

    /// <summary>Ciało z fotela na podłogę obok.</summary>
    void NaPodloge(InfoGracza b, int f)
    {
        var p = new W3(Fotele[f].X, Fotele[f].Y - 0.78, Fotele[f].Z);
        b.Poz = V3(wn.Jest ? wn.MiejsceDoStania(p) ?? p : p); b.Yaw = KierFoteli[f];
        b.Fotel = -1; b.Postawa = (byte)PostawaZalogi.Stan.Upadl; b.Srodek = b.Poz + new Vector3(0, 0.16f, 0);
    }

    /// <summary>Nowy lot i naprawa wszystkiego: cała załoga zdrowa i na miejscach.</summary>
    bool BotyOdNowa()
    {
        bool zmiana = marsz.Count > 0;
        foreach (var (f, b) in siec.Boty)
        {
            if (!b.Zdr.Zdrowy || !b.Zdr.Pakiet || b.Postawa != 0 || b.Fotel == FotelTratwy) zmiana = true;
            b.Zdr.Ulecz(); b.Postawa = 0; b.Fotel = f;
        }
        marsz.Clear(); odlozone.Clear(); pomocBota.Clear(); lukWolnyOd = 0;
        return zmiana;
    }
}
