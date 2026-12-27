// Które nagrania głosu odtworzyć dla meldunku ATA albo bazy (Gra/GlosRadia.cs odtwarza, Sim/SystemyPulpit.cs pisze tekst).
// Bez Godota, żeby dało się to sprawdzić testem `glosy` (czy każda kwestia ma swój plik).
using System;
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
        else if (t.StartsWith("Misja: baza potwierdziła SOS")) w.Add(("patrol", "dumbo_sos"));
        else if (t.StartsWith("Misja: samolot zatonął — załoga w pontonie")) w.Add(("patrol", "dumbo_namiar"));
        else if (t.StartsWith("Misja: Dumbo nad wami")) w.Add(("patrol", "dumbo_widzimy"));
        else if (t.Contains("Zakotwiczono przy tenderze")) w.Add(("tender", "kotwica_ok"));
        else if (t.StartsWith("Pogoda: napływa zachmurzenie")) w.Add(("wieza", "front_pulap"));
        else if (t.StartsWith("Pogoda: ciemne chmury na horyzoncie")) w.Add(("wieza", "front_nadchodzi"));
        else if (t.StartsWith("Pogoda: przejaśnia")) w.Add(("wieza", "front_minal"));
        else if (t.StartsWith("Baza: radar bazy widzi")) w.Add(("wieza", "iff_swoi"));
        else if (t.StartsWith("Baza: jest odpowiedź IFF")) w.Add(("wieza", "iff_odwolanie"));
        return w;
    }


    /// <summary>Efekt dźwiękowy (assets/audio/biblioteka/&lt;nazwa&gt;.ogg) do meldunku o kotwicy, pontonie i tonięciu; null = brak.</summary>
    public static string? Efekt(string t)
    {
        if (t.StartsWith("Kotwica rzucona") || t.StartsWith("Kotwica podniesiona")) return "kotwica_lancuch";
        if (t.StartsWith("Ponton nadmuchany i rzucony")) return "ponton_pompowanie";
        if (t.StartsWith("Misja: kadłub nabiera wody") || t.StartsWith("Misja: kadłub zalany") || t.StartsWith("Misja: samolot zatonął")) return "tonienie_kadluba";
        return null;
    }

    static readonly Regex reGodzina = new(@"na godzinie (\d+),");

    /// <summary>Meldunki załogi przez interkom (etap 2): kwestie z nagrań mechanika, strzelca i bombardiera.
    /// Liczby silników jak w US Navy: 1 = lewy, 2 = prawy. Pusta lista = meldunek bez głosu.</summary>
    public static List<(string glos, string kawalek)> Interkom(string t)
    {
        var w = new List<(string, string)>();
        string nr = t.Contains("lewy") || t.Contains("lewego") || t.Contains("LEWEGO") ? "1" : "2";
        const string M = "mechanik", S = "strzelec", B = "bombardier";
        if (EmocjeZalogi.Nagranie(t) is var (gl, pl)) w.Add((gl, pl));   // strach, złość, ulga (EmocjeKwestie.cs)
        else if (t.StartsWith("Mechanik: "))
        {
            if (t.Contains("nie zaskoczył")) w.Add((M, $"silnik_{nr}_nie_zaskoczyl"));
            else if (t.Contains(" zaskoczył")) w.Add((M, $"silnik_{nr}_pracuje"));
            else if (t.Contains(" zgasł!")) w.Add((M, $"silnik_{nr}_zgasl"));
            else if (t.Contains("się zatarł")) w.Add((M, $"silnik_{nr}_zatarty"));
            else if (t.Contains("rozruch ")) w.Add((M, $"rozruch_{nr}"));
            else if (t.Contains("wybiło bezpiecznik")) w.Add((M, "bezpiecznik"));
            else if (t.Contains("wciśnięty, trzyma")) w.Add((M, "bezpiecznik_trzyma"));
        }
        else if (t.StartsWith("Agregat zaskoczył")) w.Add((M, "agregat"));
        else if (t.StartsWith("Kuchnia:")) w.Add((M, "kuchnia"));
        else if (t.StartsWith("POŻAR LEWEGO SILNIKA") || t.StartsWith("POŻAR PRAWEGO SILNIKA")) w.Add((M, $"pozar_silnika_{nr}"));
        else if (t.StartsWith("Pożar ") && t.Contains("silnika ugaszony")) w.Add((M, "pozar_silnika_ugaszony"));
        else if (t.StartsWith("POŻAR W KADŁUBIE"))
        {
            int i = Array.FindIndex(Systemy.MiejscaPozaru, m => t.Contains(m));
            if (i is >= 0 and not 5) w.Add((B, "pozar_" + (i is 4 or Systemy.MiejsceZbiornik ? 2 : i)));   // oba przewody paliwa: „przedział zbiorników”; radar nie ma nagrania
        }
        else if (t.StartsWith("Pożar ugaszony")) w.Add((B, "pozar_ugaszony"));
        else if (t.StartsWith("Woda w kadłubie")) w.Add((B, "woda"));
        else if (t.StartsWith("Przeciek") && t.Contains("uszczelniony")) w.Add((B, "przeciek_uszczelniony"));
        else if (t.StartsWith("Uderzenie w wodę") && t.Contains("Toniemy")) w.Add((B, "toniemy"));
        else if (t.StartsWith("Radar: obraz zgasł")) w.Add((B, "radar"));
        else if (t.StartsWith("Misja: kadłub nabiera wody")) w.Add((M, "woda_kadlub"));
        else if (t.StartsWith("Misja: kadłub zalany")) w.Add((M, "opuszczac"));
        else if (t.StartsWith("Ponton nadmuchany i rzucony")) w.Add((M, "ponton_wsiadac"));
        else if (t.StartsWith("Bombardier: BOMBY POSZŁY")) w.Add((B, "bomby"));
        else if (t.StartsWith("Bombardier: minęliśmy cel")) w.Add((B, "bomby_pudlo"));
        else if (t.StartsWith("Bombardier: drzwi komór")) w.Add((B, "bomby_drzwi"));
        else if (t.StartsWith("TRAFIENIE TORPEDĄ")) w.Add((B, "torpeda_trafila"));
        else if (t.StartsWith("Torpeda") && t.Contains("pudło")) w.Add((B, "torpeda_pudlo"));
        else if (t.StartsWith("Okręt nieprzyjaciela tonie")) w.Add((B, "cel_tonie"));
        else if (t.StartsWith("Dwa myśliwce"))
        {
            w.Add((S, "mysliwce"));
            var m = reGodzina.Match(t);
            if (m.Success) w.Add((S, "godzina_" + m.Groups[1].Value));
            w.Add((S, t.Contains("wyżej") ? "wyzej" : t.Contains("niżej") ? "nizej" : "poziom"));
        }
        else if (t.StartsWith("Dostajemy!")) w.Add((S, "dostajemy"));
        else if (t.StartsWith("Zero wpadło")) w.Add((S, "zestrzelony_1"));
        else if (t.StartsWith("Drugie Zero wpadło")) w.Add((S, "zestrzelony_2"));
        else if (t.Contains("Zero odleciało")) w.Add((S, "odlatuje"));
        else if (t.EndsWith(" nie żyje!")) w.Add((S, "zabity"));
        else if (t.EndsWith("!") && (t.Contains(" — ranny ") || t.Contains(" — ciężko ranny "))) w.Add((S, "ranny"));
        return w;
    }
}
