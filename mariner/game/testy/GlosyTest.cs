// Głosy ATA (Sim/GlosyRadia.cs): każda kwestia, którą pisze Sim/SystemyPulpit.cs, ma nagrania w assets/audio/glosy/.
// dotnet run -c Release -- glosy
using System;
using System.IO;
using Mariner.Sim;

static class GlosyTest
{
    public static int Bledy;

    public static void Uruchom()
    {
        string kat = Path.Combine(AppContext.BaseDirectory, "../../../../assets/audio/glosy/");
        (string tekst, int ile)[] przyklady =
        {
            ("1 · wieża: Mariner, wiatr 270 15 kt, ciśnienie 29.92, zgoda na start, kurs na sektor wg rozkazu.", 2 + 3 + 2 + 2 + 4 + 1),
            ("1 · wieża: Mariner, wiatr 090 7 kt, ciśnienie 29,88, zgoda na start, kurs na sektor wg rozkazu.", 2 + 3 + 1 + 2 + 4 + 1),
            ("1 · wieża: Mariner w powietrzu, ciśnienie 29.92. Powodzenia, przejdźcie na częstotliwość patrolu (kanał 2).", 1),
            ("1 · wieża: niezidentyfikowany samolot, podaj się! Włącz IFF, kod dnia z rozkazu.", 1),
            ("1 · wieża: Mariner, wiatr 100 12 kt, morze 3, ciśnienie 29.90, zgoda na wodowanie w strefie bazy.", 2 + 3 + 2 + 1 + 2 + 1 + 4 + 1),
            ("2 · patrol: tu Mariner z sektora sąsiedniego, nic na wodzie, pogoda się psuje na zachodzie.", 1),
            ("2 · patrol: uwaga, obserwatorzy meldują myśliwce nieprzyjaciela nad atolem, lecieć nisko i czujnie.", 1),
            ("2 · patrol: baza podaje ciśnienie 29.92, wiatr przy powierzchni 080 14 kt.", 1 + 4 + 1 + 3 + 2 + 1),
            ("2 · patrol: Mariner z sektora północnego wraca, kontakt radarowy okazał się rafą.", 1),
            ("3 · tender: łódź z boją przy waszej lewej burcie, cumowanie po powrocie przy boi 7.", 1),
            ("3 · tender: widzimy was, boja 7 wolna, łódź motorowa czeka. Wiatr 100 8 kt.", 1 + 3 + 1 + 1),
            ("4 · awaryjny: cisza, tylko trzaski. (Kanał na wypadek wodowania awaryjnego i SOS głosem.)", 0),
            ("Baza: NIEZIDENTYFIKOWANY samolot od strony patrolu! Tender w gotowości przeciwlotniczej.", 1),
            ("Baza: radar bazy widzi waszą odpowiedź IFF — rozpoznani jako swoi.", 1),
            ("Baza: jest odpowiedź IFF — odwołuję alarm, witajcie w domu.", 1),
        };
        foreach (var (tekst, ile) in przyklady)
        {
            var k = GlosyRadia.Kwestie(tekst);
            int brak = 0;
            foreach (var (g, n) in k) if (!File.Exists(Path.Combine(kat, g, n + ".ogg"))) { brak++; Console.WriteLine($"    brak pliku {g}/{n}.ogg"); }
            bool ok = k.Count == ile && brak == 0;
            if (!ok) Bledy++;
            Console.WriteLine($"  [{(ok ? "OK" : "!!")}] {k.Count} kawałków (oczek. {ile}): {string.Join(" ", k.ConvertAll(x => x.kawalek))}");
        }
    }
}
