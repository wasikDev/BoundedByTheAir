// Które nagrania głosu odtworzyć dla meldunku ATA albo bazy (Gra/GlosRadia.cs odtwarza, Sim/SystemyPulpit.cs pisze tekst).
// Bez Godota, żeby dało się to sprawdzić testem `glosy` (czy każda kwestia ma swój plik).
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Mariner.Sim;

public static class GlosyRadia
{
    static readonly Regex reWiatr = new(@"wiatr(?: przy powierzchni)? (\d{3}) (\d+) kt", RegexOptions.IgnoreCase), reQnh = new(@"ciśnienie (\d+)[.,](\d+)"), reMorze = new(@"morze (\d)");

    /// <summary>Kwestie (głos, kawałki) dla meldunku ATA lub bazy; pusta lista = bez głosu.</summary>
    public static List<(string glos, string kawalek)> Kwestie(string t)
    {
        var w = new List<(string, string)>();
        void Cyfry(string glos, string s) { foreach (char c in s) if (char.IsDigit(c)) w.Add((glos, c.ToString())); }
        void Wiatr(string glos)
        {
            var m = reWiatr.Match(t);
            if (m.Success) { Cyfry(glos, m.Groups[1].Value); Cyfry(glos, m.Groups[2].Value); }
        }
        void Qnh(string glos)
        {
            var m = reQnh.Match(t);
            if (m.Success) Cyfry(glos, m.Groups[1].Value + m.Groups[2].Value);
        }
        if (t.StartsWith("1 · wieża"))
        {
            const string W = "wieza";
            if (t.Contains("niezidentyfikowany")) { w.Add((W, "niezidentyfikowany")); return w; }
            if (t.Contains("w powietrzu")) { w.Add((W, "w_powietrzu")); return w; }
            w.Add((W, "wywolanie")); w.Add((W, "wiatr")); Wiatr(W); w.Add((W, "wezly"));
            var mm = reMorze.Match(t);
            if (mm.Success) { w.Add((W, "morze")); w.Add((W, "morze_" + mm.Groups[1].Value)); }
            w.Add((W, "cisnienie")); Qnh(W);
            w.Add((W, t.Contains("zgoda na start") ? "start" : "wodowanie"));
        }
        else if (t.StartsWith("2 · patrol"))
        {
            const string P = "patrol";
            if (t.Contains("nic na wodzie")) w.Add((P, "patrol_0"));
            else if (t.Contains("myśliwce")) w.Add((P, "patrol_1"));
            else if (t.Contains("rafą")) w.Add((P, "patrol_3"));
            else if (t.Contains("ciśnienie"))
            {
                w.Add((P, "patrol_2a")); Qnh(P); w.Add((P, "patrol_2b")); Wiatr(P); w.Add((P, "patrol_2c"));
            }
        }
        else if (t.StartsWith("3 · tender"))
        {
            const string T = "tender";
            if (t.Contains("łódź z boją")) w.Add((T, "tender_0"));
            else { w.Add((T, "tender_1a")); Wiatr(T); w.Add((T, "tender_1b")); }
        }
        else if (t.StartsWith("Baza: NIEZIDENTYFIKOWANY")) w.Add(("wieza", "alarm"));
        else if (t.StartsWith("Baza: radar bazy widzi")) w.Add(("wieza", "iff_swoi"));
        else if (t.StartsWith("Baza: jest odpowiedź IFF")) w.Add(("wieza", "iff_odwolanie"));
        return w;
    }

}
