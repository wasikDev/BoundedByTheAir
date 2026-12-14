// Nasłuch nieprzyjaciela (pre-alfa): japoński okręt z misji patrolowej nadaje telegrafią na fali średniej.
// Realia: marynarka japońska kluczowała kaną (kod Wabun, ten sam alfabet kropek i kresek, ale znaki kana), depesze zaczynała
// sygnałem ホレ (kreski „DO” w zapisie łacińskim) i kończyła ラタ („SN”); treść szła grupami szyfrowymi. Amerykański radiooperator
// bez szkolenia nasłuchowego nie przeczyta treści (litery bez sensu i znaki, których nie ma w alfabecie łacińskim), ale nośną
// namierzy ramą radionamiernika DZ, bo okręt nadaje na fali średniej (zakres DZ 200–1600 kHz). Fala przyziemna nad morzem
// sięga kilkuset km i prawie nie zależy od wysokości lotu, więc o sile sygnału decyduje odległość.
// Założenia gry: częstotliwość 380–520 kHz (losowana na misję, wywiad podaje pasmo w rozkazie), zasięg 320 km, okręt nadaje
// co 3–6 min po ok. 45 s, a gdy zobaczy samolot (≤ 28 km, w powietrzu) — od razu i potem co 1,5–2 min krótkie meldunki.
// Liczy host; klienci dostają w telemetrii czas od początku depeszy, częstotliwość i numer tekstu (tekst odtwarzają z numeru).
using System;
using System.Collections.Generic;
using System.Text;

namespace Mariner.Sim;

/// <summary>Kod Wabun (Morse kaną): znaki katakana i ich kropki/kreski.</summary>
public static class Wabun
{
    public static readonly Dictionary<char, string> Kana = new()
    {
        ['イ'] = ".-", ['ロ'] = ".-.-", ['ハ'] = "-...", ['ニ'] = "-.-.", ['ホ'] = "-..", ['ヘ'] = ".", ['ト'] = "..-..", ['チ'] = "..-.",
        ['リ'] = "--.", ['ヌ'] = "....", ['ル'] = "-.--.", ['ヲ'] = ".---", ['ワ'] = "-.-", ['カ'] = ".-..", ['ヨ'] = "--", ['タ'] = "-.",
        ['レ'] = "---", ['ソ'] = "---.", ['ツ'] = ".--.", ['ネ'] = "--.-", ['ナ'] = ".-.", ['ラ'] = "...", ['ム'] = "-", ['ウ'] = "..-",
        ['ヰ'] = ".-..-", ['ノ'] = "..--", ['オ'] = ".-...", ['ク'] = "...-", ['ヤ'] = ".--", ['マ'] = "-..-", ['ケ'] = "-.--", ['フ'] = "--..",
        ['コ'] = "----", ['エ'] = "-.---", ['テ'] = ".-.--", ['ア'] = "--.--", ['サ'] = "-.-.-", ['キ'] = "-.-..", ['ユ'] = "-..--", ['メ'] = "-...-",
        ['ミ'] = "..-.-", ['シ'] = "--.-.", ['ヱ'] = ".--..", ['ヒ'] = "--..-", ['モ'] = "-..-.", ['セ'] = ".---.", ['ス'] = "---.-", ['ン'] = ".-.-.",
    };
    static readonly char[] znaki;
    static Wabun() { znaki = new char[Kana.Count]; Kana.Keys.CopyTo(znaki, 0); }

    public const string Poczatek = "ホレ", Koniec = "ラタ";   // „DO” i „SN” w zapisie łacińskim

    /// <summary>Kropki i kreski znaku: najpierw alfabet łaciński z cyframi, potem kana.</summary>
    public static bool Wzor(char c, out string w) => Morse.Kod.TryGetValue(c, out w!) || Kana.TryGetValue(c, out w!);

    /// <summary>Co zapisze radiooperator znający tylko alfabet łaciński: litera o tym samym wzorze albo „#”.</summary>
    public static char Odpis(char c) => Kana.TryGetValue(c, out var w) ? Morse.Znak(w) : c;

    /// <summary>Odpis tego, co już przeszło w eterze po czasie t (litery po skończeniu znaku), jak Morse.Nadane.</summary>
    public static string Odebrane(string tekst, double t, double kropka)
    {
        int k = (int)Math.Floor(t / kropka), poz = 0;
        var sb = new StringBuilder();
        bool pierwszy = true;
        foreach (var c in tekst)
        {
            if (c == ' ') { if (!pierwszy) { poz += 4; if (poz > k) break; sb.Append(' '); } continue; }
            if (!Wzor(c, out var w)) continue;
            foreach (var e in w) poz += (e == '.' ? 1 : 3) + 1;
            if (poz > k) break;
            sb.Append(Odpis(c));
            poz += 2;
            pierwszy = false;
        }
        return sb.ToString();
    }

    static string Grupa(Random r, int n)
    {
        var sb = new StringBuilder();
        for (int i = 0; i < n; i++) sb.Append(znaki[r.Next(znaki.Length)]);
        return sb.ToString();
    }

    /// <summary>
    /// Tekst depeszy okrętu z numeru (ten sam u hosta i klientów). Nieparzysty numer = meldunek alarmowy (krótszy, powtórzony).
    /// Budowa: ホレ, znak wywoławczy adresata ×2 i nadawcy, grupy szyfrowe po 5 znaków, ラタ.
    /// </summary>
    public static string Depesza(int nr)
    {
        var r = new Random(nr * 7919 + 13);
        bool alarm = (nr & 1) == 1;
        var zw = new Random(nr >> 6);   // znaki wywoławcze stałe dla serii depesz jednego okrętu
        string adresat = Grupa(zw, 3), nadawca = Grupa(zw, 3);
        var sb = new StringBuilder();
        sb.Append(Poczatek).Append(' ').Append(adresat).Append(' ').Append(adresat).Append(' ').Append(nadawca);
        int grup = alarm ? 3 + r.Next(2) : 6 + r.Next(3);
        var tresc = new List<string>();
        for (int i = 0; i < grup; i++) tresc.Add(Grupa(r, 5));
        foreach (var g in tresc) sb.Append(' ').Append(g);
        if (alarm) foreach (var g in tresc) sb.Append(' ').Append(g);   // pilne: treść powtórzona
        sb.Append(' ').Append(Koniec);
        return sb.ToString();
    }
}

/// <summary>Harmonogram nadawania okrętu z misji (host; klienci tylko odtwarzają z telemetrii).</summary>
public class NadawanieOkretu
{
    public const double Kropka = 0.06;            // s: ok. 20 słów/min, wprawny telegrafista okrętowy
    public const double ZasiegKm = 320;           // fala przyziemna nad morzem (założenie gry)
    public const double WidziSamolotM = 28000;    // obserwatorzy okrętu widzą łódź latającą w powietrzu
    public readonly double Khz;                   // stała na misję, 380–520 kHz co 5 kHz
    public double NadT = -1;                      // s od początku bieżącej depeszy, −1 = cisza
    public int Nr;                                // numer tekstu (< 2048, nieparzysty = alarm)
    public int Ile;                               // ile depesz nadał w tej misji
    public bool Widzi;                            // okręt widzi samolot
    public string Tekst = "";
    double czas, doNastepnej;
    readonly int seria;
    readonly Random los;

    public NadawanieOkretu(int ziarno)
    {
        los = new Random(ziarno ^ 0x5A17);
        Khz = 380 + 5 * los.Next(0, 29);
        seria = los.Next(0, 16) * 64;
        doNastepnej = 150 + 120 * los.NextDouble();   // pierwsza depesza 2,5–4,5 min po rozpoczęciu misji
    }

    public static double CzasDepeszy(string t) => Morse.Czas(t, Kropka);

    public void Krok(double dt, Samolot s, double odlM, bool koniecMisji)
    {
        bool widzi = !koniecMisji && !s.NaWodzie && odlM < WidziSamolotM;
        if (widzi && !Widzi && NadT < 0) doNastepnej = Math.Min(doNastepnej, 8 + 12 * los.NextDouble());   // od razu meldunek o samolocie
        Widzi = widzi;
        if (NadT >= 0)
        {
            NadT += dt;
            if (NadT > czas) { NadT = -1; doNastepnej = Widzi ? 80 + 40 * los.NextDouble() : 180 + 180 * los.NextDouble(); }
            return;
        }
        if (koniecMisji) return;
        doNastepnej -= dt;
        if (doNastepnej > 0) return;
        Ile++;
        Nr = ((seria + Ile) % 1024) * 2 + (Widzi ? 1 : 0);
        Tekst = Wabun.Depesza(Nr);
        czas = CzasDepeszy(Tekst);
        NadT = 0;
    }

    /// <summary>Czy w chwili t od początku depeszy nr klucz okrętu jest wciśnięty (odtwarzacz dźwięku).</summary>
    public static bool Kluczuje(string tekst, double t) => Morse.Kluczuje(tekst, t, Kropka);
}
