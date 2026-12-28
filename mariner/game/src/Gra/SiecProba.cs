// Próby sieci bez ludzi: kilka kopii gry na jednym komputerze zapisuje swój obraz stanu, a skrypt je porównuje
// (tools/siec/proba_sieci.sh). Flagi: --slad=plik.jsonl (co 1 s czasu symulacji: gracze, boty, kabina, telemetria, km, dziury, pogoda),
// --ran_kogo=G1;Glowa:2;krew=0.58 (host rani gracza o 14 s), --pomoc=G2 (ten gracz ściąga go z fotela i opatruje, trzymając F i J),
// --wrog_ciagle (host: nowa para Zero, gdy nie ma żadnego), --celuj (lokalny strzelec sam celuje z wyprzedzeniem w najbliższe Zero i trzyma spust, gdy lufa doszła),
// --skacze=G1 (ten gracz skacze ze spadochronem i wraca z ratownikami; pole „swiat” w śladzie),
// --wlazy (gracze G1–G4 klikają po dwa włazy lub szybki: otwarcie, zamknięcie, ponowne otwarcie; wynik wypisuje porownaj_slady.py).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class Gra
{
    string sladPlik = ""; double sladNast = double.NaN; bool celujTest, celujOgien, wrogCiagle;
    int trafienLokalnie, trafienZdalnie, trafienZdalnieUHosta, meldunkowRazem;   // trafienia w Zero: własnego km u klienta; przyjęte u hosta od strzelców-graczy; te same serie policzone u hosta

    readonly Dictionary<int, W3> vCelu = new();
    bool donosTest, skrzynkaTest, zapasZero; double donosNast = 8;

    bool wlazyTest; int wlazySek = -1;

    // --zdarz=SEK:nazwa,SEK:nazwa (host, czas symulacji): urwij_silnik_l|p, urwij_gondola_l|p, urwij_statecznik_l|p, urwij_poziom_l|p, urwij_skrzydlo_l|p,
    // urwij_plywak_l|p, woda (przestawia samolot na wodę z wyłączonymi silnikami i rozbitym kadłubem), tratwa, opusc, okret (cel 5 km przed dziobem, bombardier-bot zrzuca)
    // --zacie=SEK (każdy gracz przy km: zacina własną broń, luska w lufie 0; dla wieżyczki dwulufowej)
    bool klikajTest; int klikajNr;
    readonly List<(double T, string Nazwa)> zdarzenia = new(); double zacieT = -1, zdarzOstatni = -1;

    void KrokZdarzen(double czas)
    {
        if (siec.JestHostem)
            foreach (var (t, n) in zdarzenia)
            {
                if (t <= zdarzOstatni || t > czas) continue;
                int st = n.EndsWith("_p") ? 1 : 0;
                switch (n)
                {
                    case var x when x.StartsWith("urwij_silnik"): sim.UrwijSilnik(st); break;
                    case var x when x.StartsWith("urwij_gondola"): sim.UrwijSilnik(st, true); break;
                    case var x when x.StartsWith("urwij_statecznik"): sim.UrwijStatecznik(st); break;
                    case var x when x.StartsWith("urwij_poziom"): sim.UrwijPoziom(st); break;
                    case var x when x.StartsWith("urwij_skrzydlo"): sim.Urwij(st, true); break;
                    case var x when x.StartsWith("urwij_plywak"): sim.UrwijPlywak(st); break;
                    case "woda":
                        sim.UstawNaWodzie(new W3(-32000, 0, 21000), Sim.Pogoda.WiatrZ * Jedn.Deg); sys.PoUstawieniu(sim, false);
                        for (int i = 0; i < 2; i++) { sys.Dziala[i] = false; sim.Silniki[i].Pracuje = false; sim.Silniki[i].UstawObroty(0); }
                        sys.LosoweAwarie = false; sys.KadlubRozbity = true; for (int k = 0; k < 5; k++) sys.Przeciek[k] = 300; break;
                    case "tratwa": GD.Print("ZDARZ tratwa: " + sys.Ponton.Przelacz(sim)); break;
                    case "opusc": GD.Print("ZDARZ opusc: " + sys.Ponton.Opusc(sim, IluZalogi())); break;
                    case "okret":
                        sys.Misja.ProbaRozkazu(); sim.Q.Katy(out double kurs, out _, out _);
                        sys.Misja.CelX = sim.Poz.X + Math.Sin(kurs) * 5000; sys.Misja.CelZ = sim.Poz.Z - Math.Cos(kurs) * 5000; sys.Misja.CelKursDeg = 90;
                        boty.Rozkaz(BotyRozkazy.PilotAtakuj, sys, sim); boty.Rozkaz(BotyRozkazy.BombyZrzucaj, sys, sim); break;
                }
                GD.Print($"ZDARZ {n} t={t}");
            }
        zdarzOstatni = czas;
        if (klikajTest && !siec.JestHostem && czas > 8 && czas < 8 + 80 && int.TryParse(siec.NazwaLokalna.AsSpan(1), out int g) && g is >= 1 and <= 4)
            for (int j = 0; j < 6; j++) { int i = (klikajNr++ * 4 + g - 1) % Kabina.Ile; KlikKabiny(i, 1, true); }   // każdy gracz jedzie po swojej czwartej części elementów, dwa obiegi
        if (zacieT >= 0 && czas >= zacieT && MojFotel() >= 2)
        {
            zacieT = -1;
            foreach (var k in strz.St.Values) if (k.Moja) { k.Km.Zaciecia[0] = Zaciecie.Luska; GD.Print($"ZACIE {k.Klucz}"); }
        }
    }

    /// <summary>Próba --wlazy: co wykonaną sekundę śladu; gracz Gn klika elementy 2n−2 i 2n−1 z Wlazy.Def tą samą drogą co kursorem.</summary>
    void KlikajWlazy()
    {
        wlazySek++;
        if (!wlazyTest || siec.JestHostem || !int.TryParse(siec.NazwaLokalna.AsSpan(1), out int n) || n < 1 || n > 4) return;
        if (wlazySek - n is not (5 or 20 or 30)) return;
        for (int i = 2 * n - 2; i < 2 * n; i++) KlikKabiny(Kabina.I(Wlazy.Def[i].Id), 1, true);
        GD.Print($"WLAZY klik {Wlazy.Def[2 * n - 2].Id} {Wlazy.Def[2 * n - 1].Id} s={wlazySek}");
    }

    void KrokDonoszenia()
    {
        if (skrzynkaTest && siec.Gracze.TryGetValue(siec.MojeId, out var m) && siec.JestHostem) m.Niesie = true;
        if (zapasZero && strz.St.Count > 0) { zapasZero = false; foreach (var k in strz.St.Values) k.Km.Skrzynki = 0; }
        if (!donosTest || czasGry < donosNast) return;
        donosNast = czasGry + 1.5;
        if (MojFotel() >= 0) { siec.ProsbaOFotel(-1); return; }
        int nr = System.Array.IndexOf(Strzelanie.Bronie, "WAIST_P"), f = KluczeFoteli.IndexOf("waist_P");
        if (!NioseSkrzynke())
        {
            if (PrzyStojaku(ja.Poz, ZasiegStojaka)) siec.WyslijPolecenie(Siec.PolAmunicja, PolWez);
            else ja.Poz = Stojak + new Vector3(-0.6f, 0, 0);
        }
        else if (KmObok(ja.Poz, ZasiegKm) != nr) ja.Poz = new Vector3(0.5f, Stojak.Y, Fotele[f].Z);
        else if (KmNr(nr) is { PrzyjmieSkrzynke: true }) { siec.WyslijPolecenie(Siec.PolAmunicja, nr); GD.Print($"DONOS oddaje, stojak={siec.StojakAmunicji}"); }
    }

    bool skokTest; int skokKrok;
    /// <summary>Próba --skacze=G1: ten gracz wstaje, staje przy prawym włazie burtowym, wychodzi w locie (E), otwiera spadochron (Spacja)
    /// i po wylądowaniu wraca z ratownikami (E) — prawdziwymi klawiszami.</summary>
    void KrokProbySkoku()
    {
        if (!skokTest || zew == null) return;
        foreach (var a in new[] { "wlaz", "skok" }) if (Input.IsActionPressed(a)) Input.ActionRelease(a);
        if (czasGry < donosNast) return;
        void Dalej(double s) { skokKrok++; donosNast = czasGry + s; GD.Print($"SKOK krok={skokKrok} t={czasGry:F1} {zew.S} wys={zew.Wysokosc:F0} v={zew.V.Dl:F1} przeciążenie={zew.PrzeciazenieLinek / Jedn.G:F1}"); }
        switch (skokKrok)
        {
            case 0: if (MojFotel() >= 0) siec.ProsbaOFotel(-1); Dalej(1.5); break;
            case 1: ja.Poz = V3(zew.Wlazy.Find(w => w.Nazwa.StartsWith("prawy"))!.Wewn); Dalej(0.3); break;
            case 2: Input.ActionPress("wlaz"); Dalej(4); break;
            case 3: Input.ActionPress("skok"); Dalej(5); break;
            case 4: if (DalekoOdSamolotu()) Dalej(5); break;
            case 5: Input.ActionPress("wlaz"); Dalej(3); break;
            case 6: Dalej(1e9); break;
        }
    }

    string ranKogo = ""; bool pomocTest;
    /// <summary>Próba omdlenia i pomocy: host o 14 s rani wskazanego gracza; ratownik wstaje, podchodzi do nieprzytomnego
    /// i trzyma prawdziwe klawisze: F (z fotela), potem J (opatrunek).</summary>
    void KrokPomocy()
    {
        if (ranKogo != "" && siec.JestHostem && czasGry > 14)
        {
            var c = ranKogo.Split(';');
            foreach (var g in siec.Gracze.Values)
                if (g.Nazwa == c[0])
                {
                    ranKogo = "";
                    foreach (var x in c.Skip(1))
                        if (x.StartsWith("krew=")) g.Zdr.Krew = Lf(x[5..]);
                        else if (x.Split(':') is { Length: 2 } p) g.Zdr.Zran(Enum.Parse<CzescCiala>(p[0]), int.Parse(p[1]), true, losRan);
                    siec.WyslijListe();
                    break;
                }
        }
        if (!pomocTest) return;
        if (MojFotel() >= 0) { if (czasGry > donosNast) { donosNast = czasGry + 1.5; siec.ProsbaOFotel(-1); } return; }
        InfoGracza? r = null;
        foreach (var g in siec.Gracze.Values) if (g.Id != siec.MojeId && !g.Sprawny && !g.Zdr.Zabity) r = g;
        void Trzymaj(string a, bool t) { if (t) Input.ActionPress(a); else Input.ActionRelease(a); }
        bool f = r is { Fotel: >= 0 }, j = r is { Fotel: < 0 } && r.Zdr.DoOpatrzenia() >= 0;
        if (lekiTest) { KrokLekowProby(); return; }
        if (f && ZabityObok() < 0 && czasGry > donosNast) { donosNast = czasGry + 1.5; StanPrzyFotelu(r!.Fotel); }
        Trzymaj("usiadz", f); Trzymaj("napraw_inst", j);
    }

    bool kocTest; int kocKrok;
    /// <summary>Próba --koc=G1: bierze koc z koi i okrywa zmarzniętego (host: --moje_rany=cieplo=33;mokry=1).</summary>
    void KrokKocaProby()
    {
        if (!kocTest || czasGry < donosNast) return;
        donosNast = czasGry + 1.5;
        if (MojFotel() >= 0) { siec.ProsbaOFotel(-1); return; }
        InfoGracza? r = null;
        foreach (var g in siec.Gracze.Values) if (g.Id != siec.MojeId && g.Zdr.Cieplo < OkryjPonizej) r = g;
        switch (kocKrok)
        {
            case 0: ja.Poz = new Vector3(0, 1.05f, KocZ[1]); kocKrok++; break;
            case 1: siec.WyslijPolecenie(Siec.PolKoc, KocWez); kocKrok++; break;
            case 2: if (r is not { Fotel: >= 0 }) return; StanPrzyFotelu(r.Fotel); kocKrok++; break;
            case 3: if (r != null) siec.WyslijPolecenie(Siec.PolKoc, (int)r.Id); kocKrok++; break;
        }
    }

    bool lekiTest; int lekiKrok;
    /// <summary>Próba --leki=G2: bierze apteczkę z wieszaka, opatruje nieprzytomnego dużym opatrunkiem, daje morfinę i odwiesza zestaw.</summary>
    void KrokLekowProby()
    {
        if (!lekiTest || czasGry < donosNast || MojFotel() >= 0) return;
        donosNast = czasGry + 1.5;
        InfoGracza? r = null;
        foreach (var g in siec.Gracze.Values) if (g.Id != siec.MojeId && g.Zdr.Rana.Any(x => x > 0)) r = g;
        void Lek(SrodekMed s) { if (r != null) siec.WyslijLek(r.Id, (int)s, r.Zdr.Najlepsza(s)); }
        void PodWieszak() => ja.Poz = new Vector3(Wieszaki[0].P.X - 0.5f, Wieszaki[0].Podloga, Wieszaki[0].P.Z);
        switch (lekiKrok)
        {
            case 0: PodWieszak(); lekiKrok++; break;
            case 1: siec.WyslijPolecenie(Siec.PolApteczka, 0); lekiKrok++; break;
            case 2: if (r == null) return; if (r.Fotel >= 0) StanPrzyFotelu(r.Fotel); else ja.Poz = r.Poz; lekiKrok++; break;
            case 3: Lek(SrodekMed.OpatrunekDuzy); lekiKrok++; break;
            case 4: Lek(SrodekMed.Morfina); lekiKrok++; break;
            case 5: PodWieszak(); lekiKrok++; break;
            case 6: siec.WyslijPolecenie(Siec.PolApteczka, PolOdwies); lekiKrok++; break;
        }
    }

    void FlagiProby()
    {
        foreach (var a in OS.GetCmdlineUserArgs())
        {
            if (a.StartsWith("--slad=")) sladPlik = a[7..];
            else if (a == "--celuj") celujTest = true;
            else if (a == "--wrog_ciagle") wrogCiagle = true;
            else if (a == "--wlazy") wlazyTest = true;
            else if (a.StartsWith("--zdarz=")) foreach (var z in a[8..].Split(',')) { var q = z.Split(':'); zdarzenia.Add((double.Parse(q[0], System.Globalization.CultureInfo.InvariantCulture), q[1])); }
            else if (a == "--klikaj") klikajTest = true;   // gracze G1–G4 klikają po kolei wszystkie elementy kabiny (6 na sekundę, 4 gracze po 1/4 listy)
            else if (a.StartsWith("--zacie=")) zacieT = double.Parse(a[8..], System.Globalization.CultureInfo.InvariantCulture);
            else if (a == "--donos") donosTest = true;      // gracz sam nosi skrzynki ze stojaka do prawego km (przeskakuje między miejscami)
            else if (a == "--zapas0") zapasZero = true;     // km zaczynają bez zapasowych skrzynek
            else if (a.StartsWith("--ran_kogo=")) ranKogo = a[11..];   // host: --ran_kogo=G1;Glowa:2;krew=0.58
            else if (a.StartsWith("--skacze=")) skokTest = a[9..] == siec.NazwaLokalna;
            else if (a.StartsWith("--pomoc=")) pomocTest = a[8..] == siec.NazwaLokalna;         // gracz ściąga nieprzytomnego z fotela (F) i opatruje go (J)
            else if (a.StartsWith("--leki=")) { lekiTest = a[7..] == siec.NazwaLokalna; pomocTest |= lekiTest; }   // jak --pomoc, ale z apteczką
            else if (a.StartsWith("--koc=")) kocTest = a[6..] == siec.NazwaLokalna;
            else if (a == "--skrzynka") skrzynkaTest = true;   // zrzuty: skrzynka w rękach
        }
        if (sladPlik != "") siec.MeldunekOdebrany += _ => meldunkowRazem++;
    }

    void SladSieci(float[] tel, double czas, W3 poz)
    {
        if (sladPlik == "" || tel.Length < Tel.Ile) return;
        if (double.IsNaN(sladNast) || czas < sladNast - 2) sladNast = Math.Ceiling(czas);
        if (czas < sladNast) return;
        if (wrogCiagle && siec.JestHostem && !sys.WrogJest && czas > 5) sys.WrogTeraz(sim);
        double nr = sladNast; sladNast = Math.Floor(czas) + 1;
        if (sladNast <= 2) GD.Print("KABINA_IDS " + string.Join(",", Kabina.Def.Select(d => d.Id)));
        KlikajWlazy(); KrokZdarzen(czas);
        var o = new Dictionary<string, object>
        {
            ["t"] = nr, ["zegar"] = Time.GetTicksMsec() / 1000.0, ["czas"] = czas, ["ja"] = siec.NazwaLokalna, ["host"] = siec.JestHostem,
            ["poz"] = new[] { poz.X, poz.Y, poz.Z },
            ["gracze"] = siec.Gracze.Values.Select(g => $"{g.Nazwa}:{g.Fotel}:{g.Rana}").OrderBy(x => x, StringComparer.Ordinal).ToArray(),
            ["zdrowie"] = siec.Gracze.Values.Select(g => $"{g.Nazwa}:{(g.Zdr.Zabity ? "zabity" : g.Sprawny ? "sprawny" : "nieprzytomny")}:krew={g.Zdr.Krew:F2}:krwawi={g.Zdr.Krwawiacy}:opatrzona={g.Zdr.Opatrzona.Count(x => x)}:postawa={g.Postawa}").OrderBy(x => x, StringComparer.Ordinal).ToArray(),
            ["cieplo"] = siec.Gracze.Values.Select(g => $"{g.Nazwa}:{g.Zdr.Cieplo:F2}:mokry={g.Zdr.Mokry:F2}:koc={g.Zdr.Koc}").OrderBy(x => x, StringComparer.Ordinal).ToArray(),
            ["apteczki"] = siec.Apteczki.Select(a => $"{(siec.Gracze.TryGetValue(a.Kto, out var n) ? n.Nazwa : $"wieszak{a.Wieszak}")}:{string.Join(",", a.Ile)}").ToArray(),
            ["boty"] = siec.Boty.Select(b => $"{b.Key}:{b.Value.Fotel}").OrderBy(x => x, StringComparer.Ordinal).ToArray(),
            ["kabina"] = sys.K.W.Select(v => MathF.Round(v, 4)).ToArray(),
            ["tel"] = tel.Select(v => float.IsFinite(v) ? v : -9999f).ToArray(),
            ["poza"] = siec.Gracze.Values.Where(g => g.Fotel < 0).Select(g => $"{g.Nazwa}:{(g.Id == siec.MojeId ? ja.Postawa : g.Postawa)}:{(g.Id == siec.MojeId ? ja.Poz : g.Poz).Round()}").OrderBy(x => x, StringComparer.Ordinal).ToArray(),   // stojący i ci na zewnątrz
            ["swiat"] = siec.Gracze.Values.Where(g => g.Fotel < 0 && PozaSamolotem.KodSwiata(g.Id == siec.MojeId ? ja.Postawa : g.Postawa))   // skoczkowie i pływacy: położenie w świecie, napełnienie czaszy
                .Select(g => { var i = g.Id == siec.MojeId ? ja : g; return $"{g.Nazwa}:{i.Postawa}:{i.Srodek.Round()}:{i.Obnizenie:F1}"; }).ToArray(),
            ["wlazy"] = Wlazy.Def.ToDictionary(w => w.Id, w => sys.K.Poz(Kabina.I(w.Id))),
            ["dziury"] = dziury.Count,
            ["szyby"] = wiz.Szyby.Lista.Select(x => $"{(int)x.N.W}:{x.P.X:F2},{x.P.Y:F2},{x.P.Z:F2},{x.P.W:F3}").ToArray(),   // przestrzeliny szyb: tafla i miejsce
            ["amunicja"] = new object[] { siec.StojakAmunicji, siec.Gracze.Values.Count(g => g.Niesie) },
            ["km"] = strz.St.Values.ToDictionary(k => k.Klucz, k => new object[] { k.Spust, (int)k.Km.Stan, k.Km.Amunicja, k.Km.Skrzynki, Math.Round(k.Az, 3), Math.Round(k.El, 3) }),
            ["pogoda"] = new object[] { Sim.Pogoda.Kod, Sim.Pogoda.Ziarno, Math.Round(Sim.Pogoda.WiatrZ, 1), Math.Round(Sim.Pogoda.WiatrKt, 1) },
            ["czesci"] = $"{ostatniStan.Braki}:{(ostatniStan.UrwaneL ? 1 : 0)}{(ostatniStan.UrwaneR ? 1 : 0)}{(ostatniStan.PlywakL ? 1 : 0)}{(ostatniStan.PlywakR ? 1 : 0)}{(ostatniStan.CaleL ? 1 : 0)}{(ostatniStan.CaleR ? 1 : 0)}",
            ["ponton"] = $"{sys.Ponton.Stan}:{sys.Ponton.ZalogaNaPontonie}",
            ["kmz"] = strz.St.Values.Select(k => $"{k.Klucz}:{k.Km.Zaciecia[0]}{k.Km.Zaciecia[1]}").OrderBy(x => x, StringComparer.Ordinal).ToArray(),
            ["wrog"] = sys.Wrogowie.Select(w => w.Jest ? w.Etap.ToString() : "-").ToArray(),
            ["morze"] = Math.Round(Ocean.Stan, 3), ["fala"] = Math.Round(Ocean.Wysokosc(100, 200, nr), 3),
            ["meldunki"] = meldunkowRazem, ["trafLok"] = trafienLokalnie, ["trafZdal"] = trafienZdalnie, ["trafZdalHost"] = trafienZdalnieUHosta, ["raport"] = raport?.Koncowy ?? false, ["status"] = siec.Status,
        };
        System.IO.File.AppendAllText(sladPlik, JsonSerializer.Serialize(o) + "\n");
    }

    /// <summary>Próba --celuj: wzrok w punkt spotkania pocisku z najbliższym Zero (widzianym u tego gracza).</summary>
    void CelujProba(Strzelanie.Stanowisko s, W3 vNas)
    {
        celujOgien = false;
        Mysliwiec? cel = null; double naj = 900;
        foreach (var l in wrog.Lustra) if (l.Walczy && (l.P - pozKlatki).Dl is double d && d < naj) { naj = d; cel = l; }
        if (cel == null) return;
        var wylot = pozKlatki + qKlatki.Obroc(new W3(s.Os.X, s.Os.Y, s.Os.Z) - sim.SrodekMasyModelu);
        var vC = vCelu.GetValueOrDefault(cel.Nr, cel.Vw); vC += (cel.Vw - vC) * 0.15; vCelu[cel.Nr] = vC;   // wygładzona: klatki mają różny czas
        var k = cel.P - wylot;
        for (int i = 0; i < 4; i++)
        {   // próbny pocisk z oporem i opadem: poprawka o tyle, ile minął cel
            var p = new Pocisk { P = wylot, V = vNas + k.Norm() * Km.V0 };
            var c = cel.P; double d2 = double.MaxValue; var chyb = W3.Zero;
            for (int n = 0; n < 150; n++)
            {
                p.Krok(0.01); c += vC * 0.01;
                var r = c - p.P;
                if (r.Dl2 > d2) break;
                d2 = r.Dl2; chyb = r;
            }
            k = k.Norm() * naj + chyb;
        }
        (ja.Yaw, ja.Pitch) = WzrokZ(qKlatki.OdwrocObroc(k));
        var (az, el) = KatyLufy(s.Klucz, ja.Yaw, ja.Pitch);
        celujOgien = Mathf.Abs(Mathf.Wrap(az - s.Az, -Mathf.Pi, Mathf.Pi)) < 0.02f && Mathf.Abs(el - s.El) < 0.02f;
    }
}
