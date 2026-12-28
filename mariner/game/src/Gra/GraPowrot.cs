// Koniec misji (od 2026-12-26): motorówka podpływa po załogę, wiezie ją do mola, a oficer w baraku omawia i ocenia lot (Sim/OmowienieOficera.cs).
// Każdy gracz robi to sam ze stanu misji i raportu, które i tak dostaje od hosta. Po ratunku Dumbo gracz trafia od razu na molo.
// Kto jest zabity albo nieprzytomny, i po zakończeniach bez ratunku, zostaje raport na ekranie jak dawniej. Opis: docs/BAZA_LADOWA.md.
// ZGADNIĘTE: skąd i po jakim czasie podpływa łódź, czas do ratunku Dumbo.
using System;
using System.Collections.Generic;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class Gra
{
    Rejs? podjazd;                   // łódź płynąca po załogę albo stojąca przy lewym włazie burtowym
    bool lodzNaSkroty;               // samolot za daleko od mola albo nie ma wolnej drogi: ściemnienie zamiast rejsu
    double koniecT = -1, dumboT, wstanT;
    bool odprawaPoLocie;             // oficer omawia lot (true) albo daje odprawę przed lotem
    const double CzekaNaLodz = 4, CzekaNaDumbo = 7;   // s
    double Podplywa => zrzut != "" ? 8 : 260;       // m od samolotu; na zrzutach od razu przy burcie

    /// <summary>Misja zakończona i jest raport końcowy.</summary>
    bool PoLocie => raport is { Koncowy: true } && ostatniaTel is { } t && t.Length >= Tel.Ile && (int)t[Tel.MisjaEtap] == (int)EtapMisji.Koniec;

    /// <summary>Omówienie będzie u oficera: raport nie wyskakuje od razu na ekran.</summary>
    bool OmowiOficer(RaportMisji r) => BazaLadowa.Jest && zew != null && Sprawny() && (!r.Awaryjne || r.Uratowani);

    string OpisPowrotu(RaportMisji r) => r.Uratowani ? "Załoga Dumbo zabiera was na pokład i odwozi do bazy. Oficer czeka z omówieniem."
        : naBazie ? "Misja zakończona. Oficer czeka w baraku odpraw z omówieniem."
        : "Motorówka płynie po was. Zejdź do niej lewym włazem burtowym za skrzydłem (E). Oficer w bazie omówi lot. Raport od razu: O.";

    W3 MiejsceNaPomoscie => new(-19.6 + 0.8 * (siec.MojeId % 4), 0.95, 63);

    /// <summary>Co klatkę, przed odprawą (KrokBazy).</summary>
    void KrokPowrotu(double dt, float[] t)
    {
        KrokProbyPowrotu(dt);
        if (!PoLocie || naBazie || rejs != null || bazaCzeka) { koniecT = -1; dumboT = wstanT = 0; ZabierzLodz(); return; }
        if (koniecT < 0) { koniecT = 0; lodzNaSkroty = false; }
        koniecT += dt;
        if (raport!.Awaryjne)
        {
            if (!raport.Uratowani || !BazaLadowa.Jest || MojeZdrowie().Zabity || (dumboT += dt) < CzekaNaDumbo) return;
            if (MojFotel() is int f and >= 0)
            {   // najpierw z fotela (host musi to potwierdzić), dopiero potem na ląd
                if ((wstanT -= dt) <= 0) { wstanT = 1; StanPrzyFotelu(f); siec.ProsbaOFotel(-1); }
                return;
            }
            if (przejscieT < 0) ZacznijPrzejscie(() => NaPomost("Dumbo wysadził was przy molo. Idź ścieżką do baraku odpraw, oficer czeka."));
            return;
        }
        if (koniecT < CzekaNaLodz || lodzNaSkroty || !BazaLadowa.Jest) return;
        var (cel, kurs) = CelRejsu();
        if (podjazd == null)
        {
            var r = (cel - BazaLadowa.Lodz).Dl < 4500 ? new Rejs(Sim.Pogoda.WiatrZ, cel, kurs) : null;
            if (r is not { Wolna: true }) { lodzNaSkroty = true; Meldunek("Motorówka stoi przy lewym włazie burtowym."); return; }
            podjazd = r; podjazd.Przeskocz(podjazd.Dlugosc - Podplywa); rejsCel = cel; odplywaT = -1; mojaFala = new();
        }
        if ((cel - rejsCel).Dl > 120) { ZabierzLodz(); return; }   // samolot odpłynął: łódź podpłynie od nowa
        podjazd.UstawCel(cel, kurs);
        bool zajete = false; foreach (var l in lodzie.Values) zajete |= (l.Poz - podjazd.Poz).Dl < 14;
        if (zajete && podjazd.Zostalo < 40) { podjazd.Przeskocz(podjazd.Dlugosc - Podplywa); mojaFala = new(); }   // przy burcie odbija łódź kogoś innego, nasza podchodzi po niej
        bool juz = podjazd.Doplynal; podjazd.Krok(dt);
        if (podjazd.Zostalo < 15 && zew!.Wlazy.Find(x => x.DoWody) is { } wl) OtworzWlaz(wl);
        if (!juz && podjazd.Doplynal) Meldunek("Motorówka stoi przy lewym włazie burtowym.");
        wyspy.Budynki.LodzPoza = mojaFala.Krok(podjazd.Poz, podjazd.Kurs, podjazd.V, podjazd.Zwrot, Fala, (float)dt);
    }

    void ZabierzLodz() { if (podjazd == null) return; podjazd = null; if (rejs == null && odplywaT < 0) wyspy.Budynki.LodzPoza = null; }

    /// <summary>Lewy właz burtowy po misji prowadzi do motorówki, nie do wody.</summary>
    bool WlazDoLodzi(WlazZalogi w) => (podjazd != null || lodzNaSkroty) && !naBazie && PoLocie && ReferenceEquals(w, zew!.Wlazy.Find(x => x.DoWody));

    /// <summary>E w kadłubie przy włazie: zejście do łodzi. true = klawisz obsłużony.</summary>
    bool ZejdzDoLodzi(WlazZalogi w)
    {
        if (!WlazDoLodzi(w)) return false;
        if (podjazd is { Doplynal: false }) { Meldunek("Motorówka zaraz podejdzie do burty."); return true; }
        OtworzWlaz(w);
        ZacznijPrzejscie(() =>
        {
            GlowaPrzes = Vector2.Zero; postawa.Reset(); oczyDojscie = Vector3.Zero;
            var (c, k) = CelRejsu(); var r = lodzNaSkroty ? null : new Rejs(Sim.Pogoda.WiatrZ, c, k, powrot: true);
            if (r is not { Wolna: true }) { NaPomost("Motorówka dowiozła cię do mola. Idź ścieżką do baraku odpraw, oficer czeka."); return; }
            podjazd = null; rejs = r; rejsCel = c; ePuszczone = false; eTrzyma = 0; odplywaT = -1; mojaFala = new(); naBazie = true; WyczyscOdprawe();
            zew!.Wioz(BazaLadowa.Swiat(rejs.Poz), RamaKlatki()); ja.Poz = V3(zew.M); kursPoprz = KursKlatki();
            ja.Yaw = Mathf.Wrap((float)(-rejs.Kurs * Jedn.Deg) - KursKlatki(), -Mathf.Pi, Mathf.Pi); ja.Pitch = 0;
        });
        return true;
    }

    /// <summary>Na pomost przy molo, twarzą do schodów i lądu.</summary>
    void NaPomost(string meldunek)
    {
        rejs = null; podjazd = null; odplywaT = -1; wyspy.Budynki.LodzPoza = null; naBazie = true; WyczyscOdprawe(); GlowaPrzes = Vector2.Zero; postawa.Reset(); oczyDojscie = Vector3.Zero;
        zew!.PostawNaLadzie(BazaLadowa.Swiat(MiejsceNaPomoscie), RamaKlatki()); ja.Poz = V3(zew.M); kursPoprz = KursKlatki();
        ja.Yaw = Mathf.Wrap(-Mathf.Pi / 2 - KursKlatki(), -Mathf.Pi, Mathf.Pi); ja.Pitch = 0;
        Meldunek(meldunek);
    }

    void WyczyscOdprawe() { omowieniaDoHosta = false; if (siec.JestHostem) omowili.Clear(); odprawa = null; zdanieNr = -1; odprawaByla = false; zdanieCzeka = 1.2; glosOficera.Cisza(); PokazNapis(""); }

    /// <summary>Host po omówieniu: nowy rozkaz, samolot znów na kotwicy za okrętami. Kto jest na lądzie, zostaje i słucha nowej odprawy.</summary>
    readonly HashSet<long> omowili = new();   // host: kto z graczy skończył słuchać omówienia po locie (PolOmowione)
    double nastepnyOstrzezenieT = -1e9;       // host: kiedy ostrzegł, że ktoś jeszcze słucha; drugie E w ciągu 12 s startuje mimo to
    bool omowieniaDoHosta;                    // klient: ostatnio zgłoszony stan odprawaByla (żeby wysyłać tylko zmiany)

    /// <summary>Klient i host: zgłasza hostowi, że omówienie po locie skończone (albo że zaczęło się od nowa).</summary>
    void ZglosOmowienie()
    {
        bool teraz = odprawaPoLocie && odprawaByla;
        if (teraz == omowieniaDoHosta) return;
        omowieniaDoHosta = teraz; siec.WyslijPolecenie(Siec.PolOmowione, teraz ? 1 : 0);
    }

    /// <summary>Host: E w baraku po omówieniu. false = ktoś jeszcze słucha, host został ostrzeżony i musi nacisnąć E drugi raz.</summary>
    bool MozeNastepnyLot()
    {
        var czekaja = new List<string>();
        foreach (var g in siec.Gracze.Values) if (g.Id != siec.MojeId && !omowili.Contains(g.Id)) czekaja.Add(g.Nazwa);
        if (czekaja.Count == 0 || czasGry - nastepnyOstrzezenieT < 12) return true;
        nastepnyOstrzezenieT = czasGry;
        Meldunek($"Omówienia jeszcze nie skończył: {string.Join(", ", czekaja)}. E jeszcze raz — start mimo to.");
        return false;
    }

    void NastepnyLot()
    {
        omowili.Clear(); nastepnyOstrzezenieT = -1e9;
        omow.Pokaz(false);
        startSamolotu = BazaLadowa.Swiat(Laguna.Samolot);
        NowyLotPoMisji(); Reset();
        siec.WyslijMeldunek("Nowy rozkaz. Oficer zaczyna odprawę w baraku, samolot czeka na kotwicy za niszczycielami.");
    }

    // ---------------- próba: --powrot_proba (rejs i omówienie) albo --powrot_proba=dumbo, z --solo i --time-scale ----------------
    string powrotProba = ""; int powrotEtap; double powrotT, powrotE;
    void KrokProbyPowrotu(double dt)
    {
        if (powrotProba == "") return;
        powrotT += dt; Input.ActionRelease("wlaz");
        void E() { if ((powrotE += dt) > 1.5) { Input.ActionPress("wlaz"); powrotE = 0; } }
        void Dalej(string s) { GD.Print($"PROBA_POWROTU {s} (t {czasGry:F0} s)"); powrotEtap++; powrotT = 0; }
        if (powrotT > 400) { GD.Print($"PROBA_POWROTU utknęła na etapie {powrotEtap}"); powrotProba = ""; GetTree().Quit(1); return; }
        switch (powrotEtap)
        {
            case 0:
                if (czasGry < 4) return;
                if (powrotProba == "dumbo") { sys.Misja.Awaryjne = true; sys.Misja.Wynik = "URATOWANI"; }
                sys.Misja.CzasKontaktu = 900; sys.Misja.CzasMeldunku = 1000; sys.Misja.Atak = StanAtaku.Zatopiony; sys.Misja.Dziennik.CzasStartu = 60; koniecMisjiTest = czasGry; Dalej("koniec misji"); break;
            case 1:
                if (naBazie) { powrotEtap = 3; powrotT = 0; GD.Print("PROBA_POWROTU na molo bez rejsu"); break; }
                if (!PoLocie || podjazd is not { Doplynal: true }) break;
                if (MojFotel() >= 0) { if (powrotE <= 0) siec.ProsbaOFotel(-1); powrotE = 1; break; }
                ja.Poz = V3(zew!.Wlazy.Find(x => x.DoWody)!.Wewn); powrotE = 0; Dalej($"łódź przy włazie, raport na ekranie {omow.Visible}"); break;
            case 2: if (rejs is not { Powrot: true, Doplynal: false }) E(); if (rejs is { Powrot: true, Doplynal: false }) powrotE = 0; if (naBazie && rejs == null) Dalej($"na pomoście {BazaLadowa.Lokalnie(zew!.Swiat).X:F1}"); break;
            case 3: if (powrotT > 2) { zew!.PostawNaLadzie(BazaLadowa.Swiat(BazaLadowa.StartGracza), RamaKlatki()); Dalej("w baraku"); } break;
            case 4: if (odprawaByla) Dalej($"omówienie skończone, zdań {odprawa!.Count}, raport na ekranie {omow.Visible}"); break;
            case 5: E(); if (!PoLocie) Dalej($"nowa misja, na lądzie {naBazie}, samolot {sim.Poz.X:F0}; {sim.Poz.Z:F0}"); break;
            case 6: if (MowiOficer != null && !odprawaPoLocie) { GD.Print($"PROBA_POWROTU koniec, odprawa: {MowiOficer.Tekst}"); powrotProba = ""; GetTree().Quit(); } break;
        }
    }
}
