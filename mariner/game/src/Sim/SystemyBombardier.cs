// Tablica bomb bombardiera (AN 01-35ED-1 rozdz. V par. 1c–1g, rys. 45 i 46): zasilanie, wybór szyn, zamki, interwałomierz,
// drzwi komór, zrzut kluczem, zrzut z celownika i zrzut awaryjny. Liczy host; stan idzie w telemetrii (Tel.Uzbr, DrzwiBomb, DrzwiBombP, Celownik).
//
// Wprost z instrukcji:
// - tablica ma prąd z „forward hull power” (w grze obwód G7 mechanika) i wyłącznika MASTER;
// - zrzut kluczem: szyny ON, BOMB MANUAL ON, zamki odblokowane; pierwszy impuls klucza otwiera drzwi komór;
// - TRAIN = seria: mała tarcza liczba bomb, duża odstęp; zrzut awaryjny = przycisk w rurce, wszystkie bomby, zawsze uzbrojone;
// - drzwi przełącznikiem: OPEN otwiera, CLOSE trzeba TRZYMAĆ, aż lampka pokaże zamknięcie.
//
// Założenia gry (C):
// - na każdej z 4 szyn wisi jedna bomba 500 lb; kolejność: zewnętrzne L, P, potem wewnętrzne L, P;
// - SELECT = jedna bomba na każde naciśnięcie (mała tarcza nie odlicza); odstęp serii liczony z prędkości względem wody;
// - celownik zrzuca przy MASTER + BOMB AUTO + szyny + zamki; serię zaczyna wcześniej o pół długości, żeby środek trafił w cel;
// - uzbrojone są bomby przy zapalnikach NOSE & TAIL i kluczu pilotów w gnieździe 32;
// - bez zasilania stabilizatora celownik „pochyla się” z samolotem i myli punkt upadku o wysokość × tangens przechyłu i pochylenia;
// - zamki bombardiera nie dotyczą torped ani awaryjnego zrzutu pilotów (tablica 24); blokada wyrzutników pilotów (tablica 18) trzyma wszystko.
using System;
using System.Collections.Generic;

namespace Mariner.Sim;

public partial class Systemy
{
    public readonly bool[] BombaJest = { true, true, true, true };      // bomba 0 = L przednia, 1 = P przednia, 2 = L tylna, 3 = P tylna
    public int Bomby { get { int n = 0; foreach (var b in BombaJest) if (b) n++; return n; } }
    static readonly int[] BombaSzyny = { 0, 2, 3, 1 };                  // szyna 1..4 (L zewn., L wewn., P wewn., P zewn.) → bomba
    static readonly int[] KolejnoscSzyn = { 0, 3, 1, 2 };

    public readonly double[] DrzwiKomor = new double[2];                // 0..1 otwarcie: lewa, prawa komora
    /// <summary>Mniej otwarta z komór (zrzut czeka na obie).</summary>
    public double DrzwiBomb => Math.Min(DrzwiKomor[0], DrzwiKomor[1]);
    readonly bool[] drzwiReczne = new bool[2];                          // otwarte przełącznikiem bombardiera: same się nie zamkną
    int seriaZostalo; double seriaZa, seriaOdstep; bool seriaUzbr;
    bool poprzKlucz, poprzSalwaBom, bomInit;

    /// <summary>Prąd na dziobie: szyna i obwód G7 (przód kadłuba) mechanika.</summary>
    public bool PradDziobu => Napiecie > 18 && Kabina.ObwodWl(K, 6);
    public bool TablicaBomb => PradDziobu && K.Wl(i_("BOM_GLOWNY"));
    /// <summary>Interwałomierz właśnie zrzuca serię.</summary>
    public bool SeriaBomb => seriaZostalo > 0;
    public bool KluczTest => PradDziobu && !K.Wl(i_("BOM_GLOWNY")) && K.Wl(i_("BOM_KLUCZ"));

    /// <summary>Następna bomba na włączonych szynach; −1 = żadnej.</summary>
    int NastepnaBomba()
    {
        foreach (int s in KolejnoscSzyn) if (K.Wl(i_($"BOM_SZYNA_{s + 1}")) && BombaJest[BombaSzyny[s]]) return BombaSzyny[s];
        return -1;
    }

    /// <summary>Czego brakuje do zrzutu kluczem albo z celownika („” = gotowe).</summary>
    public string BrakDoZrzutu(bool automat)
    {
        if (!PradDziobu) return "prądu na dziobie (mechanik: szyna i obwód G7)";
        if (!K.Wl(i_("BOM_GLOWNY"))) return "MASTER ON";
        if (!K.Wl(i_(automat ? "BOM_AUTOMAT" : "BOM_RECZNY"))) return automat ? "BOMB RELEASE AUTO. ON" : "BOMB RELEASE MANUAL ON";
        if (!K.Wl(i_("BOM_ZAMKI"))) return "zamki UNLOCK (dźwignia w górę)";
        if (!K.Wl(i_("RYGIEL_BOMB"))) return "blokada wyrzutników pilotów UNLOCK (tablica 18)";
        if (NastepnaBomba() < 0) return "włączonej szyny z bombą";
        if (LiczbaSerii() == 0) return "liczby bomb na interwałomierzu";
        return "";
    }

    int LiczbaSerii() => (int)Math.Round(K.Wart(i_("BOM_LICZBA")));
    bool BombyUzbrojone => K.Wl(i_("BOM_ZAPALNIKI")) && K.Wl(i_("KLUCZ_BOMB")) && Napiecie > 18;

    void ZrzucBombe(int b, Samolot s, bool uzbrojona)
    {
        if (!BombaJest[b]) return;
        BombaJest[b] = false;
        var p = PunktModelu(s, PunktBomby(b));
        spadajace.Add(new Bomba { Poz = p, V = s.V + new W3(0, -1, 0), Uzbrojona = uzbrojona });
        s.Masa -= MasaBombyKg; zrzuconaMasa += MasaBombyKg;
    }

    /// <summary>Impuls zrzutu (klucz albo celownik) przy otwartych drzwiach: jedna bomba albo seria. Zwraca liczbę bomb, które pójdą.</summary>
    int ImpulsZrzutu(Samolot s)
    {
        int naSzynach = 0;
        for (int i = 0; i < 4; i++) if (K.Wl(i_($"BOM_SZYNA_{i + 1}")) && BombaJest[BombaSzyny[i]]) naSzynach++;
        int ile = K.Poz(i_("BOM_SELECT_TRAIN")) == 1 ? 1 : Math.Min(LiczbaSerii(), naSzynach);
        if (ile == 0) return 0;
        seriaUzbr = BombyUzbrojone;
        seriaOdstep = OdstepSerii(s); seriaZostalo = ile; seriaZa = 0;
        return ile;
    }

    double OdstepSerii(Samolot s) => Kabina.OdstepBomb(K.Wart(i_("BOM_ODSTEP"))) * Jedn.Ft / Math.Max(20, Math.Sqrt(s.V.X * s.V.X + s.V.Z * s.V.Z));

    /// <summary>Pół długości serii z celownika [m] — o tyle wcześniej idzie pierwsza bomba.</summary>
    double PolSerii(Samolot s)
    {
        if (K.Poz(i_("BOM_SELECT_TRAIN")) == 1) return 0;
        int n = 0;
        for (int i = 0; i < 4; i++) if (K.Wl(i_($"BOM_SZYNA_{i + 1}")) && BombaJest[BombaSzyny[i]]) n++;
        return Math.Max(0, Math.Min(LiczbaSerii(), n) - 1) * 0.5 * Kabina.OdstepBomb(K.Wart(i_("BOM_ODSTEP"))) * Jedn.Ft;
    }

    static string OpisUzbrojenia(bool uzbr) => uzbr ? "UZBROJONE" : "na bezpiecznik";

    void BombardierOdNowa()
    {
        Array.Fill(BombaJest, true); Array.Clear(DrzwiKomor); Array.Clear(drzwiReczne);
        seriaZostalo = 0; bomInit = false;
    }

    void BombardierKrok(double dt, Samolot s)
    {
        bool klucz = K.Wl(i_("BOM_KLUCZ")), salwa = K.Wl(i_("BOM_SALWA"));
        if (!bomInit) { poprzKlucz = klucz; poprzSalwaBom = salwa; bomInit = true; }
        // ---- klucz zrzutu ----
        if (klucz && !poprzKlucz)
        {
            if (!PradDziobu) Melduj("bom_klucz", "Klucz zrzutu martwy — brak prądu na dziobie (mechanik: szyna i obwód G7).", 2);
            else if (!K.Wl(i_("BOM_GLOWNY"))) Melduj("bom_test", "Klucz zrzutu sprawny (lampka FIRING KEY TEST). Do zrzutu włącz MASTER.", 4);
            else if (BrakDoZrzutu(false) is { Length: > 0 } brak) Melduj("bom_brak", $"Bombardier: bomba nie poszła — brak: {brak}.", 2);
            else if (DrzwiBomb < 0.85)
            {
                drzwiDoZamkniecia = Math.Max(drzwiDoZamkniecia, 30);
                Melduj("bom_drzwi", "Bombardier: klucz — drzwi komór otwierają się; następne naciśnięcie zrzuca.", 2);
            }
            else if (!SeriaBomb && ImpulsZrzutu(s) is int ile and > 0)
                Meldunki.Add($"Bombardier: BOMBY POSZŁY! ({ile} × 500 lb, {OpisUzbrojenia(seriaUzbr)}) Pozostało {Bomby - ile}.");
        }
        poprzKlucz = klucz;
        // ---- seria interwałomierza ----
        if (seriaZostalo > 0)
        {
            seriaZa -= dt;
            if (seriaZa <= 0)
            {
                int b = TablicaBomb && DrzwiBomb >= 0.85 ? NastepnaBomba() : -1;
                if (b < 0) seriaZostalo = 0;
                else { ZrzucBombe(b, s, seriaUzbr); seriaZostalo--; seriaZa += seriaOdstep; }
                if (seriaZostalo == 0) drzwiDoZamkniecia = 6;
            }
        }
        // ---- zrzut awaryjny bombardiera: wszystkie bomby, uzbrojone (par. 1f) ----
        if (salwa && !poprzSalwaBom)
        {
            if (!PradDziobu) Melduj("bom_salwa", "Zrzut awaryjny bombardiera: brak prądu na dziobie (mechanik: szyna i obwód G7).", 2);
            else if (!K.Wl(i_("BOM_ZAMKI"))) Melduj("bom_salwa", "Zrzut awaryjny bombardiera: zamki zablokowane — dźwignia w górę (UNLOCK).", 2);
            else if (!K.Wl(i_("RYGIEL_BOMB"))) Melduj("bom_salwa", "Zrzut awaryjny bombardiera: piloci zablokowali wyrzutniki bomb — RACK LOCK w górę (tablica 18).", 2);
            else if (Bomby == 0) Melduj("bom_salwa", "Komory puste.", 2);
            else { salwaBom = true; Meldunki.Add("Bombardier: ZRZUT AWARYJNY — drzwi komór otwierają się, wszystkie bomby!"); }
        }
        poprzSalwaBom = salwa;
        if (salwaBom && DrzwiBomb > 0.85)
        {
            salwaBom = false;
            int ile = Bomby;
            for (int b = 0; b < 4; b++) ZrzucBombe(b, s, true);
            Meldunki.Add($"Zrzucono {ile} × 500 lb UZBROJONE.");
            drzwiDoZamkniecia = 6;
        }
    }
    bool salwaBom;

    /// <summary>Drzwi komór: silnik elektryczny ok. 3 s; EMERGENCY pilotów otwiera od razu, też bez prądu.</summary>
    void DrzwiKomorKrok(double dt, bool prad)
    {
        bool awar = K.Poz(i_("DRZWI_BOMB")) == 1;
        bool automat = salwaCzeka || salwaBom || awar || drzwiDoZamkniecia > 0;
        double szybk = awar ? 1.5 : prad ? 1 / 3.0 : 0;
        for (int i = 0; i < 2; i++)
        {
            int poz = TablicaBomb ? K.Poz(i_(i == 0 ? "BOM_DRZWI_L" : "BOM_DRZWI_P")) : 1;
            if (poz == 2) drzwiReczne[i] = true;
            double cel = automat || poz == 2 ? 1 : poz == 0 ? 0 : drzwiReczne[i] ? DrzwiKomor[i] : 0;
            DrzwiKomor[i] = Jedn.Ku(DrzwiKomor[i], cel, dt * szybk);
            if (DrzwiKomor[i] <= 0 && poz != 2) drzwiReczne[i] = false;
        }
        if (drzwiDoZamkniecia > 0) drzwiDoZamkniecia -= dt;
    }
}
