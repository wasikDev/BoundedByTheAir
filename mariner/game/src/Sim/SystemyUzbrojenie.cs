// Uzbrojenie i reszta pulpitu pilotów (2026-12-19): torpedy Mk 13 pod skrzydłami, bomby w gondolach silników,
// drzwi komór, awaryjny zrzut, klucze odpalania, kamera torpedowa, przelicznik, tarcie dźwigni kwadrantu.
// Liczy host (Systemy.Krok → MisjaKrok); klienci dostają stan w telemetrii (Tel.Uzbr…), wybuchy jako licznik WybNr.
//
// Założenia gry (C), opis w docs/KOKPIT_GRA.md:
// - ładunek patrolu: 2 torpedy Mk 13 (po 2216 lb, belki pod skrzydłem między kadłubem a gondolą) i 4 bomby 500 lb
//   AN-M64 w komorach gondol (po 2). PBM-3D nosił do 2 torped albo do 8000 lb bomb/bomb głębinowych w gondolach.
// - TORPEDA: klucz odpalania w gnieździe (pulpit 13) + osłona podniesiona + przełącznik ZRZUT (pulpit 14) przy prądzie.
//   Mk 13 z pierścieniem ogonowym (1944): zrzut do ok. 800 ft i 200 kt — wyżej/szybciej coraz częściej tonie albo
//   biegnie „w kółko”/na dno. Bieg 33,5 kt, zasięg 6300 jardów, uzbraja się po ok. 350 m biegu.
// - BOMBY: tablica bombardiera (SystemyBombardier.cs) albo salwa pilotów — gałka awaryjnego zrzutu (tablica 24). Z kluczem w gnieździe bomb (pulpit 32) bomby są
//   uzbrojone, bez klucza spadają „na bezpiecznik” (plusk, bez wybuchu). Drzwi komór otwierają się same przy zrzucie
//   (silnik elektryczny ok. 3 s), przełącznik drzwi (tablica 22) na EMERGENCY otwiera je od razu (opór).
//   Awaryjny zrzut zrzuca też torpedy, ale bez uzbrojenia (nie biegną).
// - KAMERA torpedowa (pulpit 33) włączona przy zrzucie: w meldunku jest „zdjęcie” wyniku (trafienie/pudło).
// - PRZELICZNIK (pulpit 19): włączony (PRZELICZNIK_WL, wyłącznik TORP. DIR. na pulpicie 25) i z prądem podaje w meldunku przy zrzucie odległość i kąt wyprzedzenia na cel.
// - TARCIE (kwadrant): przy słabym tarciu albo zwolnionym sprzęgle dźwignie gazu i obrotów pełzną od drgań do tyłu.
using System;
using System.Collections.Generic;

namespace Mariner.Sim;

public partial class Systemy
{
    public sealed class Torpeda
    {
        public int Stan = 1;          // 0 brak, 1 podwieszona, 2 spada, 3 biegnie, 4 skończyła (trafiła, zatonęła, koniec biegu)
        public W3 Poz, V;
        public double Kurs, Droga, Czas;
        public bool Wadliwa, Uzbrojona;
        public double IasZrzutu, WysZrzutu;
    }
    sealed class Bomba { public W3 Poz, V; public bool Uzbrojona; }

    public const int BombNaPoczatek = 4;
    public const double MasaTorpedyKg = 2216 * Jedn.Lb, MasaBombyKg = 500 * Jedn.Lb;
    public const double TorpedaVms = 33.5 * Jedn.Kt, TorpedaZasieg = 6300 * 0.9144, TorpedaUzbrojenie = 350;

    public readonly Torpeda[] Torpedy = { new(), new() };
    readonly List<Bomba> spadajace = new();
    double drzwiDoZamkniecia;              // s: po zrzucie drzwi zamykają się same
    bool salwaCzeka;
    public int WybuchNr; public W3 WybuchPoz; public int WybuchRodzaj;   // Tel: licznik zdarzeń dla efektów
    public const int WybTorpedaCel = 1, WybBombaCel = 2, WybBombaWoda = 3, WybPlusk = 4, WybTorpedaTender = 5, WybMagazyn = 6;
    public double CelUszkodzenie;          // 0..1+, od 1 okręt tonie
    public double CelTonie;                // 0..1 postęp tonięcia (wizualnie)
    double zrzuconaMasa; int inicjacjeUzbr = -1;
    readonly bool[] poprzTorp = new bool[2];
    bool poprzSalwa, uzbrInit;
    readonly Random losUzbr = new(77);
    int trafieniaTorped, trafieniaBomb;

    /// <summary>Nowy lot: pełny ładunek, drzwi zamknięte, okręt cały.</summary>
    public void UzbrojenieOdNowa(Samolot s)
    {
        foreach (var t in Torpedy) { t.Stan = 1; t.Droga = t.Czas = 0; t.Wadliwa = t.Uzbrojona = false; }
        BombardierOdNowa(); spadajace.Clear(); drzwiDoZamkniecia = 0; salwaCzeka = salwaBom = false;
        if (s.Inicjacje == inicjacjeUzbr) s.Masa += zrzuconaMasa;   // po Inicjuj() masa jest już pełna
        zrzuconaMasa = 0; inicjacjeUzbr = s.Inicjacje;
        CelUszkodzenie = CelTonie = 0; magazynZa = -1; MagazynWybuchl = false; trafieniaTorped = trafieniaBomb = 0; AtakOdNowa(); ObronaOdNowa();
        uzbrInit = false;
    }

    /// <summary>Miejsca ładunku w układzie modelu (tools/models/komory_bombowe.py): bomby 0 = L zewn., 1 = P zewn., 2 = L wewn.,
    /// 3 = P wewn. na dolnych zaczepach komór w gondolach; torpedy na belkach między kadłubem a gondolą (0 = L, 1 = P).</summary>
    public static W3 PunktBomby(int b) => new((b % 2 == 0 ? -1 : 1) * (3.594 + (b < 2 ? 0.31 : -0.31)), 3.66, 10.05);
    public static W3 PunktTorpedy(int i) => new(i == 0 ? -2.19 : 2.19, 2.96, 8.9);
    W3 PunktModelu(Samolot s, W3 p) => PunktModelu(s, p.X, p.Y, p.Z);
    W3 PunktModelu(Samolot s, double x, double y, double z) => s.Poz + s.Q.Obroc(new W3(x, y, z) - s.SrodekMasyModelu);

    void UzbrojenieKrok(double dt, Samolot s)
    {
        bool prad = Napiecie > 18;
        if (s.Inicjacje != inicjacjeUzbr) { zrzuconaMasa = 0; inicjacjeUzbr = s.Inicjacje; }
        TarcieKrok(dt);
        // przełączniki: reaguje na przejście (pierwsza klatka tylko zapamiętuje)
        bool[] torpWl = { K.Wl(i_("TORP_1")), K.Wl(i_("TORP_2")) };
        bool salwa = K.Wl(i_("ZRZUT_AWAR"));
        if (!uzbrInit) { poprzTorp[0] = torpWl[0]; poprzTorp[1] = torpWl[1]; poprzSalwa = salwa; uzbrInit = true; }
        for (int i = 0; i < 2; i++)
        {
            if (torpWl[i] && !poprzTorp[i])
            {
                var t = Torpedy[i];
                if (t.Stan != 1) Melduj($"torp_pusto{i}", $"Zaczep torpedy {(i == 0 ? "L" : "P")} pusty.", 3);
                else if (!prad) Melduj("torp_prad", "Torpeda nie poszła — brak prądu na szynie.", 3);
                else if (!K.Wl(i_("BEZP_TORP"))) Melduj("torp_bezp", "Torpeda nie poszła — wyłącznik TORP. LEADS (pulpit 12) jest OFF.", 3);
                else if (!K.Wl(i_("KLUCZ_TORP"))) Melduj("torp_klucz", "Torpeda nie poszła — brak klucza odpalania w gnieździe (pulpit 13).", 3);
                else if (!K.Wl(i_("RYGIEL_TORP"))) Melduj("torp_rygiel", "Torpeda nie poszła — wyrzutniki zablokowane, dźwignia RACK LOCK TORP. w górę (tablica 18).", 3);
                else ZrzucTorpede(i, s, true);
            }
            poprzTorp[i] = torpWl[i];
        }
        if (salwa && !poprzSalwa)
        {
            if (!K.Wl(i_("RYGIEL_BOMB")) && !K.Wl(i_("RYGIEL_TORP"))) Melduj("salwa_rygiel", "Awaryjny zrzut nie poszedł — wyrzutniki zablokowane, dźwignie RACK LOCK w górę (tablica 18).", 3);
            else { salwaCzeka = true; Meldunki.Add("Awaryjny zrzut: drzwi komór otwierają się, salwa!"); }
        }
        poprzSalwa = salwa;

        BombardierKrok(dt, s);           // tablica bombardiera (SystemyBombardier.cs)
        DrzwiKomorKrok(dt, prad);
        if (salwaCzeka && DrzwiBomb > 0.85)
        {
            salwaCzeka = false;
            bool uzbr = K.Wl(i_("KLUCZ_BOMB")) && prad;
            bool ryglB = K.Wl(i_("RYGIEL_BOMB")), ryglT = K.Wl(i_("RYGIEL_TORP"));   // zablokowane wyrzutniki trzymają ładunek
            int ile = ryglB ? Bomby : 0;
            for (int b = 0; ryglB && b < 4; b++) ZrzucBombe(b, s, uzbr);
            for (int i = 0; ryglT && i < 2; i++) if (Torpedy[i].Stan == 1) ZrzucTorpede(i, s, false);
            if (ile > 0) Meldunki.Add($"Zrzucono {ile} bomb{(ile == 1 ? "ę" : "y")} 500 lb {(uzbr ? "UZBROJONE" : "na bezpiecznik (bez klucza)")}.");
            drzwiDoZamkniecia = 6;
        }

        // bomby: rzut ukośny z oporem (opadanie ok. 85 m/s po kilku sekundach)
        for (int n = spadajace.Count - 1; n >= 0; n--)
        {
            var b = spadajace[n];
            double v = b.V.Dl;
            var opor = v > 1 ? b.V * (-(9.81 / (85.0 * 85.0)) * v) : W3.Zero;
            b.V += (new W3(0, -9.81, 0) + opor) * dt;
            b.Poz += b.V * dt;
            double woda = Ocean.Wysokosc(b.Poz.X, b.Poz.Z, s.Czas);
            if (b.Poz.Y > woda) continue;
            spadajace.RemoveAt(n);
            var gdzie = new W3(b.Poz.X, woda, b.Poz.Z);
            double dCel = OdlOkretu(gdzie, Misja.CelX, Misja.CelZ, Misja.CelKursDeg, ObronaOkretu.Dlugosc, ObronaOkretu.Szerokosc);
            if (!b.Uzbrojona) { Wybuch(gdzie, WybPlusk); continue; }
            if (dCel <= 0 && CelTonie < 1)
            {
                Wybuch(gdzie, WybBombaCel); CelUszkodzenie += 0.4; trafieniaBomb++;
                Meldunki.Add(CelUszkodzenie >= 1 ? "Bezpośrednie trafienie! Okręt płonie i przechyla się." : "Bezpośrednie trafienie bombą w okręt!");
            }
            else
            {
                Wybuch(gdzie, WybBombaWoda);
                if (dCel < 15 && CelTonie < 1) { CelUszkodzenie += 0.12; Melduj("bomba_blisko", "Bliskie trafienie — wybuch tuż przy burcie okrętu.", 2); }
            }
            OcenBombe(gdzie, dCel, b.V);
        }

        // torpedy
        for (int i = 0; i < 2; i++) KrokTorpedy(i, Torpedy[i], dt, s);

        // okręt: od uszkodzenia 1 tonie (ok. 3 min), staje
        if (CelUszkodzenie >= 1)
        {
            if (CelTonie == 0)
            {
                Meldunki.Add("Okręt nieprzyjaciela tonie! Zameldować bazie wynik ataku.");
                if (los.NextDouble() < SzansaMagazynu) magazynZa = 4 + 5 * los.NextDouble();
            }
            if (magazynZa > 0 && (magazynZa -= dt) <= 0) WybuchMagazynu(s);
            Misja.CelKt = 0;
            CelTonie = Math.Min(1, CelTonie + dt / (MagazynWybuchl ? 90 : 180));
        }
        else if (CelUszkodzenie > 0.3) Misja.CelKt = Math.Min(Misja.CelKt, 4);
    }

    /// <summary>Ładunek z komory urwanej gondoli przepada razem z nią.</summary>
    void BombyPrzepadly(int strona, Samolot s)
    {
        for (int b = strona; b < 4; b += 2) if (BombaJest[b]) { BombaJest[b] = false; s.Masa -= MasaBombyKg; zrzuconaMasa += MasaBombyKg; }
    }

    void TorpedaPrzepadla(int strona, Samolot s)
    {
        if (Torpedy[strona].Stan == 1) { Torpedy[strona].Stan = 0; s.Masa -= MasaTorpedyKg; zrzuconaMasa += MasaTorpedyKg; }
    }

    /// <summary>Ogień dochodzi do komór amunicyjnych kilka sekund po rozstrzygającym trafieniu (zgadnięte: szansa i czas).</summary>
    const double SzansaMagazynu = 0.65;
    double magazynZa = -1;
    public bool MagazynWybuchl;
    void WybuchMagazynu(Samolot s)
    {
        MagazynWybuchl = true;
        // komory pod wieżami 127 mm: dziobową albo rufowymi
        var g = new W3(Misja.CelX, 0, Misja.CelZ) + ObronaOkretu.DoSwiata(new W3(0, 0, los.NextDouble() < 0.5 ? -35 : 34), Misja.CelKursDeg);
        Wybuch(g, WybMagazyn);
        foreach (var d in Obrona.Dziala) d.Zniszczone = true;
        Meldunki.Add("Wyleciały komory amunicyjne okrętu! Wszystkie działa milczą.");
        double odl = (s.Poz - g).Dl, sz = 0.5 * Math.Max(0, 1 - odl / 500);   // rad/s: podmuch nad okrętem (zgadnięte)
        s.Om += new W3((los.NextDouble() - 0.5) * sz, (los.NextDouble() - 0.5) * sz, (los.NextDouble() - 0.5) * 2 * sz);
    }

    void ZrzucTorpede(int i, Samolot s, bool uzbrojona)
    {
        var t = Torpedy[i];
        t.Stan = 2; t.Czas = 0; t.Droga = 0;
        t.Poz = PunktModelu(s, PunktTorpedy(i));
        t.V = s.V + s.Q.Obroc(new W3(0, -1.5, 0));
        t.Kurs = Math.Atan2(s.V.X, -s.V.Z);
        t.IasZrzutu = s.IasKt; t.WysZrzutu = s.Poz.Y;
        t.Uzbrojona = uzbrojona;
        s.Masa -= MasaTorpedyKg; zrzuconaMasa += MasaTorpedyKg;
        string L = i == 0 ? "L" : "P";
        if (!uzbrojona) { Meldunki.Add($"Torpeda {L} zrzucona awaryjnie (bez uzbrojenia)."); return; }
        string msg = $"Torpeda {L} poszła! ({s.IasKt:F0} kt, {s.Poz.Y / 0.3048:F0} ft)";
        if (K.Wl(i_("PRZELICZNIK_WL")) && K.Wl(i_("BEZP_TORPDIR")) && K.Wart(i_("PRZELICZNIK")) > 0.05 && Napiecie > 18)   // zgaszonej podziałki nie da się odczytać
        {
            double odl = Misja.OdlCelu(s.Poz);
            double namiar = Math.Atan2(Misja.CelX - s.Poz.X, -(Misja.CelZ - s.Poz.Z));
            double wyprz = WyprzedzenieTorpedy(Misja.CelKursDeg, Misja.CelKt, namiar / Jedn.Deg, odl, s.V.Dl, s.Poz.Y);
            msg += odl < 15000 ? $" Przelicznik: cel {odl / 0.9144:F0} jardów, wyprzedzenie {Math.Abs(wyprz):F0}° {(wyprz >= 0 ? "w prawo" : "w lewo")}." : " Przelicznik: cel poza zasięgiem.";
        }
        Meldunki.Add(msg);
    }

    /// <summary>O ile stopni w bok od namiaru na okręt celować (+ = w prawo), żeby torpeda i okręt się spotkały.</summary>
    /// Pierwszy kawałek torpeda leci w powietrzu z prędkością samolotu, dopiero potem płynie 33,5 kt.
    public static double WyprzedzenieTorpedy(double celKursDeg, double celKt, double namiarDeg, double odlM, double vMs, double wysM)
    {
        double k = (celKursDeg - namiarDeg) * Jedn.Deg, vc = celKt * Jedn.Kt, tLot = Math.Sqrt(2 * Math.Max(0, wysM) / 9.81), droga = vMs * tLot;
        double bok = 0, dal = odlM;   // punkt spotkania w układzie linii namiaru
        for (int i = 0; i < 4; i++)
        {
            double t = tLot + Math.Max(0, Math.Sqrt(bok * bok + dal * dal) - droga) / TorpedaVms;
            bok = Math.Sin(k) * vc * t; dal = odlM + Math.Cos(k) * vc * t;
        }
        return Math.Atan2(bok, dal) / Jedn.Deg;
    }

    void KrokTorpedy(int i, Torpeda t, double dt, Samolot s)
    {
        if (t.Stan is 0 or 1 or 4) return;
        t.Czas += dt;
        double woda = Ocean.Wysokosc(t.Poz.X, t.Poz.Z, s.Czas);
        if (t.Stan == 2)
        {
            t.V += new W3(0, -9.81, 0) * dt - t.V * (0.02 * dt);
            t.Poz += t.V * dt;
            if (t.Poz.Y > woda) return;
            Wybuch(new W3(t.Poz.X, woda, t.Poz.Z), WybPlusk);
            if (!t.Uzbrojona) { t.Stan = 4; return; }
            // ocena wejścia w wodę: wysokość i prędkość zrzutu (Mk 13 z pierścieniem ogonowym, 1944)
            double ft = t.WysZrzutu / 0.3048, kt = t.IasZrzutu;
            double ryzyko = Math.Max(0, (ft - 800) / 700) + Math.Max(0, (kt - 200) / 80) + 0.05;
            t.Wadliwa = losUzbr.NextDouble() < Math.Min(0.95, ryzyko);
            t.Stan = 3; t.Poz = new W3(t.Poz.X, woda - 3, t.Poz.Z);
            return;
        }
        // biegnie po kursie zrzutu (żyroskop), 3 m pod wodą
        if (t.Wadliwa && t.Czas > 4)
        {
            t.Stan = 4;
            bool kamera = K.Wl(i_("KAMERA"));
            Meldunki.Add($"Torpeda {(i == 0 ? "L" : "P")} nie biegnie — po wejściu w wodę poszła na dno (za wysoko albo za szybko?){(kamera ? " Kamera: tor urwany po kilku sekundach." : "")}");
            return;
        }
        double ds = TorpedaVms * dt;
        t.Droga += ds;
        t.Poz += new W3(Math.Sin(t.Kurs) * ds, 0, -Math.Cos(t.Kurs) * ds);
        t.Poz = new W3(t.Poz.X, woda - 3, t.Poz.Z);
        var tendPoz = new W3(450, 0, -650);
        bool wCel = CelTonie < 1 && OdlOkretu(t.Poz, Misja.CelX, Misja.CelZ, Misja.CelKursDeg, ObronaOkretu.Dlugosc, ObronaOkretu.Szerokosc) <= 0;
        bool wTender = OdlOkretu(t.Poz, tendPoz.X, tendPoz.Z, 70, 132, 17) <= 0;
        if (wCel || wTender)
        {
            t.Stan = 4;
            bool kamera = K.Wl(i_("KAMERA"));
            if (t.Droga < TorpedaUzbrojenie) { Meldunki.Add($"Torpeda uderzyła w {(wCel ? "okręt" : "tender")}, ale nie zdążyła się uzbroić (za blisko)."); return; }
            Wybuch(new W3(t.Poz.X, Ocean.Wysokosc(t.Poz.X, t.Poz.Z, s.Czas), t.Poz.Z), wCel ? WybTorpedaCel : WybTorpedaTender);
            if (wCel) { CelUszkodzenie += 0.7; trafieniaTorped++; Meldunki.Add("TRAFIENIE TORPEDĄ! Słup wody przy burcie okrętu." + (kamera ? " Kamera torpedowa: trafienie na zdjęciu." : "")); }
            else Meldunki.Add("Torpeda trafiła WŁASNY TENDER! Baza wściekła.");
            return;
        }
        if (t.Droga >= TorpedaZasieg)
        {
            t.Stan = 4;
            Meldunki.Add($"Torpeda {(i == 0 ? "L" : "P")}: koniec biegu, pudło.{(K.Wl(i_("KAMERA")) ? " Kamera: tor torpedy mija cel." : "")}");
        }
    }

    void Wybuch(W3 p, int rodzaj)
    {
        WybuchNr++; WybuchPoz = p; WybuchRodzaj = rodzaj;
        if (rodzaj is WybTorpedaCel or WybBombaCel or WybBombaWoda
            && Obrona.Wybuch(p, new W3(Misja.CelX, 0, Misja.CelZ), Misja.CelKursDeg, rodzaj != WybBombaWoda, rodzaj == WybTorpedaCel) is string m) Meldunki.Add(m);
    }

    /// <summary>Ujemne/zero = punkt w obrysie okrętu (prostokąt z zaostrzonym dziobem i rufą), dodatnie = odległość od burty [m].</summary>
    public static double OdlOkretu(W3 p, double ox, double oz, double kursDeg, double dl, double szer)
    {
        double dx = p.X - ox, dz = p.Z - oz;
        double k = kursDeg * Math.PI / 180;
        double lx = dx * Math.Cos(k) + dz * Math.Sin(k), lz = -dx * Math.Sin(k) + dz * Math.Cos(k);
        double pol = szer * 0.5 * Math.Max(0.15, 1 - Math.Max(0, Math.Abs(lz) - dl * 0.3) / (dl * 0.2));
        double ex = Math.Abs(lx) - pol, ez = Math.Abs(lz) - dl * 0.5;
        return Math.Max(ex, ez) <= 0 ? Math.Max(ex, ez) : Math.Sqrt(Math.Max(0, ex) * Math.Max(0, ex) + Math.Max(0, ez) * Math.Max(0, ez));
    }

    // ---------- tarcie dźwigni kwadrantu ----------
    // Gałka tarcia 0..1 (0 = luźno). Poniżej ok. 25 % dźwignie gazu i obrotów pełzną od drgań do tyłu, szybciej przy
    // dużej mocy; sprzęgło TARCIE_ZW zwalnia tarcie całkiem (do szybkich ruchów, np. przy wodowaniu) — wtedy też pełzną.
    public float TarcieEf => K.Wl(i_("TARCIE_ZW")) ? 0 : K.Wart(i_("TARCIE"));
    void TarcieKrok(double dt)
    {
        double tarcie = TarcieEf;
        if (tarcie >= 0.25 || !(Dziala[0] || Dziala[1])) return;
        double drgania = 0.3 + 0.7 * Math.Max(K.Wart(i_("PRZEP_L")), K.Wart(i_("PRZEP_P")));
        double v = (0.25 - tarcie) / 0.25 * 0.012 * drgania * dt;   // do ok. 1,2 %/s
        foreach (var id in new[] { "PRZEP_L", "PRZEP_P", "OBR_L", "OBR_P" })
        {
            int e = i_(id);
            float w = K.Wart(e);
            if (w > 0.02f) K.Ustaw(e, (float)Math.Max(0, w - v));
        }
    }
}
