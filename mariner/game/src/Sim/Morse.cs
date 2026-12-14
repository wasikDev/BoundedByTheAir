// Prawdziwy Morse na stanowisku radia: alfabet z cyframi i znakami, dekoder klucza (z czasu wciśnięć, z dopasowaniem
// tempa do radiooperatora), rozpoznawanie depesz z katalogu (RadioDepesze.cs) i odpowiedzi bazy. Bez Godota (testy).
// Odstępy jak w przepisach: kreska = 3 kropki, odstęp w znaku 1, między literami 3, między słowami 7.
using System;
using System.Collections.Generic;
using System.Text;

namespace Mariner.Sim;

public static class Morse
{
    public static readonly Dictionary<char, string> Kod = new()
    {
        ['A'] = ".-", ['B'] = "-...", ['C'] = "-.-.", ['D'] = "-..", ['E'] = ".", ['F'] = "..-.", ['G'] = "--.", ['H'] = "....",
        ['I'] = "..", ['J'] = ".---", ['K'] = "-.-", ['L'] = ".-..", ['M'] = "--", ['N'] = "-.", ['O'] = "---", ['P'] = ".--.",
        ['Q'] = "--.-", ['R'] = ".-.", ['S'] = "...", ['T'] = "-", ['U'] = "..-", ['V'] = "...-", ['W'] = ".--", ['X'] = "-..-",
        ['Y'] = "-.--", ['Z'] = "--..",
        ['0'] = "-----", ['1'] = ".----", ['2'] = "..---", ['3'] = "...--", ['4'] = "....-", ['5'] = ".....", ['6'] = "-....",
        ['7'] = "--...", ['8'] = "---..", ['9'] = "----.",
        ['?'] = "..--..", ['/'] = "-..-.", ['.'] = ".-.-.-", [','] = "--..--", ['='] = "-...-", ['+'] = ".-.-.",
    };
    static readonly Dictionary<string, char> odKodu = new();
    static Morse() { foreach (var kv in Kod) odKodu[kv.Value] = kv.Key; }

    public static char Znak(string kropkiKreski) => odKodu.TryGetValue(kropkiKreski, out var c) ? c : '#';

    /// <summary>Kluczowanie tekstu jako ciąg jednostek (true = nośna), z końcowym odstępem słowa.</summary>
    public static bool[] Jednostki(string tekst)
    {
        var l = new List<bool>();
        bool pierwszy = true;
        foreach (var c0 in tekst.ToUpperInvariant())
        {
            if (c0 == ' ') { if (!pierwszy) for (int i = 0; i < 4; i++) l.Add(false); continue; }   // 3 po literze + 4 = 7
            if (!Wabun.Wzor(c0, out var k)) continue;   // też kana (nasłuch okrętu)
            foreach (var e in k) { for (int i = 0; i < (e == '.' ? 1 : 3); i++) l.Add(true); l.Add(false); }
            l.Add(false); l.Add(false);   // odstęp między literami (razem 3)
            pierwszy = false;
        }
        for (int i = 0; i < 4; i++) l.Add(false);
        return l.ToArray();
    }

    static readonly Dictionary<string, bool[]> pamiec = new();
    /// <summary>Szybki odczyt: czy w chwili t (s od początku) klucz jest wciśnięty (kropka = Radio.Kropka).</summary>
    public static bool Kluczuje(string tekst, double t, double kropka = Radio.Kropka)
    {
        if (!pamiec.TryGetValue(tekst, out var j)) { j = Jednostki(tekst); lock (pamiec) { if (pamiec.Count > 500) pamiec.Clear(); pamiec[tekst] = j; } }
        int k = (int)Math.Floor(t / kropka);
        return k >= 0 && k < j.Length && j[k];
    }

    public static double Czas(string tekst, double kropka = Radio.Kropka) => Jednostki(tekst).Length * kropka;

    /// <summary>Ile tekstu zostało już nadane po czasie t (do podglądu odbioru: litery pojawiają się po skończeniu znaku).</summary>
    public static string Nadane(string tekst, double t, double kropka = Radio.Kropka)
    {
        int k = (int)Math.Floor(t / kropka), poz = 0;
        var sb = new StringBuilder();
        bool pierwszy = true;
        foreach (var c0 in tekst.ToUpperInvariant())
        {
            if (c0 == ' ') { if (!pierwszy) { poz += 4; if (poz > k) break; sb.Append(' '); } continue; }
            if (!Kod.TryGetValue(c0, out var kod)) continue;
            foreach (var e in kod) poz += (e == '.' ? 1 : 3) + 1;
            if (poz > k) break;
            sb.Append(c0);
            poz += 2;
            pierwszy = false;
        }
        return sb.ToString();
    }

    /// <summary>Tekst bez znaków spoza alfabetu Morse'a, wielkie litery, pojedyncze spacje.</summary>
    public static string Normalizuj(string s)
    {
        var sb = new StringBuilder();
        foreach (var c0 in s.ToUpperInvariant())
        {
            char c = c0;
            if (c == ' ' || !Kod.ContainsKey(c)) { if (sb.Length > 0 && sb[^1] != ' ') sb.Append(' '); continue; }
            sb.Append(c);
        }
        return sb.ToString().Trim();
    }
}

/// <summary>
/// Dekoder ręcznego klucza: z czasu wciśnięć i przerw. Tempo (długość kropki) uczy się z nadawania: krótkie sygnały
/// to kropki, długie (≥ 2 kropki) to kreski; przerwa ≥ 2 kropki kończy literę, ≥ 5 kropek wstawia odstęp słowa.
/// </summary>
public class MorseDekoder
{
    public double Kropka = Radio.Kropka;    // s, wyuczona długość kropki
    public string Tekst => sb.ToString();
    public string Biezacy => znak.ToString(); // kropki i kreski litery w trakcie
    readonly StringBuilder sb = new(), znak = new();
    bool wcisniety; double czas, przerwa = 99;
    public double CzasNadawania;             // s z wciśniętym kluczem (od ostatniego Wyczysc)

    public void Wyczysc() { sb.Clear(); znak.Clear(); przerwa = 99; CzasNadawania = 0; Kropka = Radio.Kropka; }

    public void Krok(bool klucz, double dt)
    {
        if (klucz)
        {
            if (!wcisniety) { wcisniety = true; czas = 0; ZamknijPrzerwe(); }
            czas += dt; CzasNadawania += dt;
            return;
        }
        if (wcisniety)
        {
            wcisniety = false;
            bool kreska = czas >= 2 * Kropka;
            znak.Append(kreska ? '-' : '.');
            // nauka tempa: kropka = czas krótkiego, kreska = 1/3 długiego (ograniczone do 5–40 słów/min)
            double k = kreska ? czas / 3 : czas;
            if (czas < 1.0) Kropka = Math.Clamp(Kropka + (k - Kropka) * 0.25, 0.03, 0.24);   // długa nośna (strojenie) nie uczy tempa
            przerwa = 0;
        }
        przerwa += dt;
        if (znak.Length > 0 && przerwa >= 2.0 * Kropka) { sb.Append(Morse.Znak(znak.ToString())); znak.Clear(); }
        if (sb.Length > 0 && sb[^1] != ' ' && przerwa >= 5 * Kropka) sb.Append(' ');
        if (sb.Length > 400) sb.Remove(0, sb.Length - 400);
    }

    void ZamknijPrzerwe()
    {
        if (znak.Length > 0 && przerwa >= 2.0 * Kropka) { sb.Append(Morse.Znak(znak.ToString())); znak.Clear(); }
    }
}
