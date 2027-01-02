// Wnętrza bazy od strony gracza: siadanie na ławkach, krzesłach i kojach (F), kroki zależne od podłoża, tablice z prawdziwym stanem gry
// (BazaEkrany.cs) i dziennik lotów. Działa się tam, gdzie się stoi: jedyna czynność to siadanie, a nawigator, który stanie przy tablicy
// wiatrów, przepisuje świeżą prognozę na swoją kartkę. Zasady i miejsca: Sim/BazaLadowa.cs, Sim/PozaSamolotem.cs. Opis: docs/BAZA_LADOWA.md.
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class Gra
{
    List<WpisLotu>? dziennikLotow;
    double tabliceT, przyWietrzeT;

    // ---------------- siadanie ----------------

    /// <summary>Na tym miejscu siedzi już ktoś z załogi.</summary>
    bool MiejsceZajete(int nr) => siec.Gracze.Values.Any(g => g.Id != siec.MojeId && g.Fotel < 0 && g.Postawa == PozaSamolotem.KodSiedzi && (int)g.Obnizenie == nr);

    int MiejsceObok() => zew is { S: PozaSamolotem.Stan.NaLadzie, Siedzi: < 0 } && rejs == null
        ? BazaLadowa.SiedzenieObok(zew.Swiat, W(new Basis(Vector3.Up, ja.Yaw + KursKlatki()) * Vector3.Forward), MiejsceZajete) : -1;

    /// <summary>F na lądzie: siada tam, gdzie stoi obok miejsce, albo wstaje.</summary>
    void KrokSiedzeniaWBazie(bool klawisze)
    {
        if (zew is not { S: PozaSamolotem.Stan.NaLadzie }) return;
        // dwóch usiadło w tej samej chwili: zostaje ten z niższym numerem, tak samo u wszystkich
        if (zew.Siedzi >= 0 && siec.Gracze.Values.Any(g => g.Id < siec.MojeId && g.Fotel < 0 && g.Postawa == PozaSamolotem.KodSiedzi && (int)g.Obnizenie == zew.Siedzi)) { zew.Wstan(); return; }
        if (!klawisze || !Input.IsActionJustPressed("usiadz")) return;
        if (zew.Siedzi >= 0) { zew.Wstan(); return; }
        int nr = MiejsceObok(); if (!zew.Usiadz(nr)) return;
        ObrocPlynnie(Mathf.Wrap((float)BazaLadowa.Siedzenia[nr].Yaw - KursKlatki(), -Mathf.Pi, Mathf.Pi), 0); dzwiek.Efekt("siada_lawka", 0.35);
    }

    string PodpowiedzSiedzenia() => zew is not { S: PozaSamolotem.Stan.NaLadzie } ? "" : zew.Siedzi >= 0 ? "F — wstań   ·   " : MiejsceObok() >= 0 ? "F — usiądź   ·   " : "";

    // ---------------- kroki ----------------

    const float KrokIdac = 0.7f, KrokBiegnac = 1.05f;   // m między stąpnięciami
    void KrokiNaLadzie()
    {
        droga += (float)zew!.Droga; bool biegnie = zew.V.Dl > 2.2;
        if (droga <= (biegnie ? KrokBiegnac : KrokIdac)) return;
        droga = 0; dzwiek.Krok(BazaLadowa.PoCzym(zew.Swiat, Fala(zew.Swiat.X, zew.Swiat.Z)), biegnie ? 1.35 : 1);
    }

    readonly Dictionary<long, float> krokiInnych = new();
    /// <summary>Krok innego gracza na lądzie, słyszany z miejsca, w którym stąpa.</summary>
    void KrokInnego(Node3D a, long id, W3 stopy, float ile, float v)
    {
        if (id == siec.MojeId || ile <= 0) return;
        float d = krokiInnych.GetValueOrDefault(id) + ile; bool biegnie = v > 2.2f;
        if (d > (biegnie ? KrokBiegnac : KrokIdac)) { d = 0; dzwiek.KrokObok(a, BazaLadowa.PoCzym(stopy, Fala(stopy.X, stopy.Z)), biegnie ? 1.35 : 1); }
        krokiInnych[id] = d;
    }

    // ---------------- tablice ----------------

    void DopiszLot(RaportMisji r)
    {
        dziennikLotow ??= WpisLotu.Wczytaj();
        if (dziennikLotow.Count > 0 && dziennikLotow[^1].Ziarno == r.Ziarno) return;   // ten sam lot jeszcze raz (powrót po rozłączeniu)
        dziennikLotow.Add(WpisLotu.Z(r)); WpisLotu.Zapisz(dziennikLotow);
    }

    DaneBazy DaneTablic(float[] t)
    {
        dziennikLotow ??= bazaUjecia != "" ? DziennikDemo() : WpisLotu.Wczytaj();
        var d = new DaneBazy { Dziennik = dziennikLotow, Zegar = t[Tel.Zegar], Nam = t[Tel.SektorNam], Km = t[Tel.SektorOdl], Samolot = BazaLadowa.Lokalnie(pozKlatki), KursSamolotu = (-KursKlatki() / Jedn.Deg + 360) % 360 };
        d.Samolot = new W3(d.Samolot.X, 0, d.Samolot.Z);
        for (int i = 0; i < NazwyFoteli.Count; i++)
        {
            var g = siec.Gracze.Values.FirstOrDefault(x => x.Fotel == i);
            d.Zaloga.Add((NazwyFoteli[i], g != null ? g.Nazwa : siec.Boty.TryGetValue(i, out var bw) ? bw.Zdr.Zabity ? "nie żyje" : "z załogi" : "wolne", g != null));
        }
        d.NaLadzie = string.Join(", ", siec.Gracze.Values.Where(g => g.Fotel < 0 && g.Postawa is PozaSamolotem.KodLad or PozaSamolotem.KodSiedzi).Select(g => g.Nazwa));
        d.StanSamolotu = (int)t[Tel.MisjaEtap] == (int)EtapMisji.Koniec && raport is { } r && (r.Zatonal || r.KadlubRozbity) ? "STRACONY" : t[Tel.NaWodzie] < 0.5f ? "W LOCIE" : Math.Sqrt(vKlatki.X * vKlatki.X + vKlatki.Z * vKlatki.Z) > 2 ? "KOŁUJE" : "NA KOTWICY";
        d.StanMotorowki = rejs != null || podjazd != null ? "W REJSIE" : "PRZY POMOŚCIE";
        return d;
    }

    /// <summary>Co klatkę, gdy kamera jest w bazie: dane tablic raz na sekundę i kartka wiatru dla tego, kto stoi przy tablicy.</summary>
    void KrokTablic(double dt, float[] t)
    {
        SiadProba(dt, t);
        var b = BazaLadowa.Lokalnie(poczatek + W(kamera.Position));
        if (b.X < -40 || b.X > 160 || Math.Abs(b.Z) > 130 || b.Y > 60) return;
        if ((tabliceT -= dt) <= 0) { tabliceT = bazaUjecia != "" ? 0 : 1; wyspy.Budynki.Tablice(DaneTablic(t)); }
        if (!naBazie || zew is not { S: PozaSamolotem.Stan.NaLadzie } || !BazaLadowa.PrzyTablicyWiatru(zew.Swiat)) { przyWietrzeT = 0; return; }
        double przed = przyWietrzeT; przyWietrzeT += dt;
        if (przed < 2 && przyWietrzeT >= 2 && KartkaStara(WiatrDnia.Kartka.ZKodu((int)t[Tel.KartkaWiatru]), t[Tel.Zegar])) siec.WyslijPolecenie(Siec.PolKartka, 0);
    }

    static bool KartkaStara(WiatrDnia.Kartka k, double zegar) => !k.Jest || k.Uklad != Sim.Pogoda.Cel || Math.Abs(Math.IEEERemainder(zegar / 60 - k.Minuta, 1440)) > 30;

    /// <summary>Host: ktoś stoi przy tablicy w baraku meteo, więc nawigator dostaje prognozę z tej godziny zamiast porannej.</summary>
    void KartkaHost(long kto)
    {
        if (!siec.Gracze.TryGetValue(kto, out var g) || g.Fotel >= 0 || g.Postawa is not (PozaSamolotem.KodLad or PozaSamolotem.KodSiedzi) || !BazaLadowa.PrzyTablicyWiatru(GdzieGracz(g)) || !KartkaStara(sys.KartkaWiatru, sys.Zegar)) return;
        sys.KartkaWiatru = new WiatrDnia.Kartka((int)(sys.Zegar / 60) % 1440, Sim.Pogoda.Cel);
        siec.WyslijMeldunek($"{g.Nazwa} przepisuje w baraku meteo nową rozpiskę wiatru, wydaną {sys.KartkaWiatru.Wydana}. Kartka czeka na stole nawigatora.");
    }

    // próba bez okna: --baza_siad=x,z z --solo, --host albo --polacz=…: siada przy (x, z), potem idzie do tablicy wiatrów; wypisuje, co widzi u innych
    string siadProba = ""; double probaSiadT; int siadEtap;
    void SiadProba(double dt, float[] t)
    {
        if (siadProba == "" || !naBazie || zew == null) return;
        probaSiadT += dt; Input.ActionRelease("usiadz");
        void Stan(string co) => GD.Print($"PROBA_SIADANIA {co}: siedzę na {zew.Siedzi}; inni: {string.Join(", ", siec.Gracze.Values.Where(g => g.Id != siec.MojeId).Select(g => $"{g.Id % 1000} postawa {g.Postawa} miejsce {g.Obnizenie:0} ({BazaLadowa.Lokalnie(GdzieGracz(g)).X:F1}; {BazaLadowa.Lokalnie(GdzieGracz(g)).Z:F1})"))}; kartka {WiatrDnia.Kartka.ZKodu((int)t[Tel.KartkaWiatru]).Wydana}, zegar {t[Tel.Zegar] / 3600:F2}");
        void Idz(double x, double z) { zew.PostawNaLadzie(BazaLadowa.Swiat(new W3(x, 2.75, z)), RamaKlatki()); ja.Poz = V3(zew.M); }
        string mojaPara = siadProba;   // Nazwa@x,z|Nazwa@x,z: każdy gracz ma swoje miejsce (dwóch na tym samym = próba „kto pierwszy”); bez @ wszyscy to samo
        if (siadProba.Contains('@')) mojaPara = siadProba.Split('|').Select(x => x.Split('@')).Where(x => x[0] == siec.NazwaLokalna).Select(x => x[1]).FirstOrDefault() ?? "111.6,-21";
        var p = Array.ConvertAll(mojaPara.Split(','), x => double.Parse(x, System.Globalization.CultureInfo.InvariantCulture));
        switch (siadEtap)
        {
            case 0 when probaSiadT > 25 || siec.Gracze.Count > 1 && probaSiadT > 6 || siec.Gracze.Count == 1 && !siec.Polaczony && probaSiadT > 3: Idz(p[0], p[1]); probaSiadT = 0; siadEtap = 1; break;
            case 1 when probaSiadT > 1: Input.ActionPress("usiadz"); siadEtap = 2; break;
            case 2 when probaSiadT > 4: Stan("po siadaniu"); zew.Wstan(); siadEtap = 3; break;
            case 3 when probaSiadT > 6: Stan("po wstaniu"); Idz(111.6, -21); siadEtap = 4; break;
            case 4 when probaSiadT > 10: Stan("przy tablicy wiatrów"); siadEtap = 5; break;
            case 5 when probaSiadT > 14: GetTree().Quit(); siadProba = ""; break;
        }
    }

    /// <summary>Zrzuty: kilka przykładowych lotów, bez zapisu na dysk.</summary>
    static List<WpisLotu> DziennikDemo()
    {
        var l = new List<WpisLotu>(); var los = new Random(4);
        for (int i = 0; i < 7; i++) l.Add(new WpisLotu { Data = $"{12 + 2 * i}.12.26", Ziarno = i, Nam = los.Next(0, 36) * 10, Km = 70 + 10 * los.Next(0, 5), Minuty = 55 + los.Next(0, 70), Kontakt = i != 1, Atak = i == 1 ? 0 : i % 3 == 0 ? (int)StanAtaku.Zatopiony : i % 3 == 1 ? (int)StanAtaku.Uszkodzony : (int)StanAtaku.Chybiony, Ocena = 1 + i % 3, Bomby = 4, BombyTraf = i % 3, Ranni = i == 2 ? 2 : 0 });
        return l;
    }
}
