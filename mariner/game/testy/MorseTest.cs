// Testy Morse'a i depesz radia (Sim/Morse.cs, Sim/RadioDepesze.cs): dotnet run -c Release -- morse
using System;
using Mariner.Sim;

static class MorseTest
{
    public static int Bledy;

    static void S(string co, double v, double min, double max)
    {
        bool ok = v >= min && v <= max;
        if (!ok) Bledy++;
        Console.WriteLine($"  [{(ok ? "OK" : "!!")}] {co}: {v:F2} (oczekiwane {min}…{max})");
    }

    /// <summary>Ręczne nadawanie: jednostki tekstu z danym tempem i losowym rozrzutem długości (jak żywa ręka).</summary>
    static string Reka(string tekst, double kropka, double rozrzut, int ziarno)
    {
        var los = new Random(ziarno);
        var dek = new MorseDekoder();
        var j = Morse.Jednostki(tekst);
        const double dt = 1.0 / 120;
        int i = 0;
        while (i < j.Length)
        {
            bool v = j[i]; int n = 0;
            while (i < j.Length && j[i] == v) { n++; i++; }
            double czas = n * kropka * (1 + rozrzut * (los.NextDouble() * 2 - 1));
            for (double t = 0; t < czas; t += dt) dek.Krok(v, dt);
        }
        for (double t = 0; t < 2; t += dt) dek.Krok(false, dt);
        return dek.Tekst.Trim();
    }

    public static void Uruchom()
    {
        S("Nadane po całym czasie = cały tekst", Morse.Nadane("CQ DE VP2 K", Morse.Czas("CQ DE VP2 K")) == "CQ DE VP2 K" ? 1 : 0, 1, 1);
        S("Nadane w połowie: część tekstu", Morse.Nadane("CQ DE VP2 K", Morse.Czas("CQ DE VP2 K") / 2).Length, 2, 8);
        int ok15 = 0, ok10 = 0, okRek = 0, okKlucz = 0;
        var L = RadioDepesze.Lista;
        for (int k = 0; k < L.Count; k++)
        {
            if (Reka(L[k].Pelna, Radio.Kropka, 0, k) == L[k].Pelna) ok15++;
            { var r = Reka(L[k].Pelna, 0.12, 0.15, k); if (r == L[k].Pelna) ok10++; else if (k < 6) Console.WriteLine($"    {L[k].Pelna} -> {r}"); }
            if (RadioDepesze.Rozpoznaj(Reka(L[k].Pelna, 0.1, 0.25, 100 + k)) == k) okRek++;
            if (RadioDepesze.Rozpoznaj(string.Join(" ", L[k].Klucze)) == k) okKlucz++;
        }
        Console.WriteLine($"  depesz w katalogu: {L.Count}, odpowiedzi: {RadioDepesze.Odpowiedzi.Count}");
        S("depesz w katalogu (kilkadziesiąt)", L.Count, 40, 100);
        S("klucz równy 15 słów/min: dekoder czyta wszystkie", ok15, L.Count, L.Count);
        S("ręka 10 słów/min ±15%: dekoder czyta wszystkie", ok10, L.Count, L.Count);
        S("ręka ±25%: baza rozpoznaje (≥ 90%)", okRek, 0.9 * L.Count, L.Count);
        S("same słowa kluczowe: baza rozpoznaje (≥ 90%)", okKlucz, 0.9 * L.Count, L.Count);
        S("bełkot nierozpoznany", RadioDepesze.Rozpoznaj("EEEE TTT XQZ") < 0 ? 1 : 0, 1, 1);
        S("bez nagłówka też rozpoznaje", RadioDepesze.Rozpoznaj("ENEMY SHIP SIGHTED BY RADAR") == 1 ? 1 : 0, 1, 1);
        var par = new float[RadioDepesze.IleParam];
        par[RadioDepesze.PQte] = 45; par[RadioDepesze.PNm] = 100; par[RadioDepesze.PWDir] = 70; par[RadioDepesze.PWKt] = 12;
        par[RadioDepesze.PMorze] = 3; par[RadioDepesze.PCzas] = 7 * 60 + 40; par[RadioDepesze.PEta] = 9 * 60 + 5; par[RadioDepesze.PEtaR] = 23 * 60 + 59;
        for (int i = 0; i < RadioDepesze.Odpowiedzi.Count; i++)
        {
            string t = RadioDepesze.TekstOdpowiedzi(i, par);
            foreach (var c in t) if (c != ' ' && !Morse.Kod.ContainsKey(c)) { Bledy++; Console.WriteLine($"  [!!] znak spoza Morse'a w odpowiedzi: {t}"); break; }
        }
        S("dane w odpowiedzi: pozycja", RadioDepesze.Wypelnij("R YOUR POSIT {QTE} DEG {NM} MILES", par) == "R YOUR POSIT 045 DEG 100 MILES" ? 1 : 0, 1, 1);
        S("dane w odpowiedzi: kurs do bazy, wiatr, czas", RadioDepesze.Wypelnij("{QDM} {WIND} {SEA} {CZAS} {ETA} {ETAR}", par) == "225 070/12 3 0740 0905 2359" ? 1 : 0, 1, 1);
        int zDanymi = 0; foreach (var t in RadioDepesze.Odpowiedzi) if (t.Contains('{')) zDanymi++;
        Console.WriteLine($"  odpowiedzi z prawdziwymi danymi: {zDanymi}");
        S("każda depesza ma opis po polsku", RadioDepesze.Lista.TrueForAll(d => d.Opis != "") ? 1 : 0, 1, 1);
    }
}
