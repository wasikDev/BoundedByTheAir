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
        (string, int)[] interkom =
        {
            ("Mechanik: lewy zaskoczył.", 1), ("Mechanik: prawy nie zaskoczył — zalany", 1), ("Mechanik: prawy zaskoczył z wiatraka.", 1),
            ("Mechanik: lewy zgasł! Brak paliwa — zawór silnika / zbiornik.", 1), ("Mechanik: prawy się zatarł! Chorągiewka, zapłon OFF!", 1),
            ("Mechanik: rozruch lewego… pompka, rozrusznik.", 1), ("Mechanik: wybiło bezpiecznik 3 na tablicy 28-22 (x) — y.", 1),
            ("Mechanik: bezpiecznik 3 (x) wciśnięty, trzyma.", 1), ("Agregat zaskoczył.", 1), ("Kuchnia: kawa i gorący posiłek gotowe.", 1),
            ("POŻAR PRAWEGO SILNIKA! Paliwo odciąć, chorągiewka, zapłon OFF!", 1), ("Pożar lewego silnika ugaszony.", 1),
            ("POŻAR W KADŁUBIE — przewód paliwa prawego silnika! Gaśnica!", 1), ("POŻAR W KADŁUBIE — nadajnik GO-9! Gaśnica!", 1), ("POŻAR W KADŁUBIE — radar! Gaśnica!", 0), ("Pożar ugaszony (radar).", 1),
            ("Woda w kadłubie! Przeciek w przedziale X (ok. 3 L/s). Uszczelnić, pompa zęzowa!", 1), ("Przeciek (X) uszczelniony — cieknie dużo mniej.", 1),
            ("Uderzenie w wodę 7 g — kadłub rozbity, woda we wszystkich przedziałach. Toniemy! Opuścić samolot.", 1),
            ("Radar: obraz zgasł, nadajnik nie pracuje.", 1), ("Bombardier: BOMBY POSZŁY! (2 × 500 lb) Pozostało 2.", 1),
            ("Bombardier: minęliśmy cel 500 m na prawo — za daleko, nie zrzucam. Nowe podejście.", 1), ("Bombardier: drzwi komór niedomknięte do zrzutu — zrzut wstrzymany!", 1),
            ("TRAFIENIE TORPEDĄ! Słup wody przy burcie okrętu.", 1), ("Torpeda L: koniec biegu, pudło.", 1), ("Okręt nieprzyjaciela tonie! Zameldować bazie wynik ataku.", 1),
            ("Dwa myśliwce na godzinie 10, 5 km, wyżej — Zero! Strzelcy na stanowiska!", 3), ("Dwa myśliwce na godzinie 12, 6 km, na naszej wysokości — Zero! Strzelcy na stanowiska!", 3),
            ("Dostajemy! 4 trafień — ogon.", 1), ("Zero wpadło do wody!", 1), ("Drugie Zero wpadło do wody!", 1), ("Zero odleciało.", 1),
            ("Misja: baza potwierdziła SOS — Dumbo przyleci za 20 min. Utrzymać się na wodzie.", 1), ("Misja: samolot zatonął — załoga w pontonie. Czekać na Dumbo.", 1),
            ("Misja: Dumbo nad wami — załoga uratowana z pontonu. Podsumowanie.", 1), ("Misja: kadłub nabiera wody — zatonie za 4 min!", 1),
            ("Misja: kadłub zalany — zatonie za minutę!", 1), ("Ponton nadmuchany i rzucony prawą burtą (lina 12 m).", 1),
            ("Pogoda: od zachodu napływa zachmurzenie, widzialność spada (przelotny deszcz).", 1), ("Pogoda: przechodzi front szkwałowy — chmury się piętrzą.", 1),
            ("Pogoda: zaburzenie tropikalne — zwarta chmura Cb.", 1), ("Pogoda: przejaśnia się, wiatr słabnie.", 1),
            ("Misja: koniec. Zakotwiczono przy tenderze po 40 min.", 1),
            ("Kowalski — ciężko ranny w lewą nogę!", 1), ("Kowalski nie żyje!", 1), ("Wszystkie awarie naprawione.", 0),
        };
        foreach (var (tekst, ile) in interkom) przyklady = [.. przyklady, (tekst, ile)];
        foreach (var (tekst, ile) in przyklady)
        {
            var k = GlosyRadia.Kwestie(tekst);
            if (k.Count == 0) k = GlosyRadia.Interkom(tekst);
            int brak = 0;
            foreach (var (g, n) in k) if (!File.Exists(Path.Combine(kat, g, n + ".ogg"))) { brak++; Console.WriteLine($"    brak pliku {g}/{n}.ogg"); }
            bool ok = k.Count == ile && brak == 0;
            if (!ok) Bledy++;
            Console.WriteLine($"  [{(ok ? "OK" : "!!")}] {k.Count} kawałków (oczek. {ile}): {string.Join(" ", k.ConvertAll(x => x.kawalek))}");
        }
    }
}
