# Omówienie po misji (raport z lotu patrolowego)

Po wodowaniu przy bazie (etap **Koniec** misji) każdy gracz dostaje na ekran **raport z lotu** — maszynopis na
formularzu w stylu US Navy 1944 (wzór gry, nie kopia prawdziwego formularza). Klawisz **O** zamyka i otwiera raport.
W locie **O** pokazuje **raport wstępny** (stan na teraz, z pieczątką „LOT TRWA”). F2 po misji (nowy lot) usuwa stary raport.

## Co jest w raporcie

1. **Zadanie** — sektor z rozkazu, godzina raportu, pieczątka wyniku: ZADANIE WYKONANE (kontakt zameldowany i wodowanie przy bazie),
   WYKONANE CZĘŚCIOWO (wodowanie bez meldunku), SAMOLOT UTRACONY (urwane skrzydło).
2. **Przebieg lotu** — start, kontakt (radar czy wzrok, odległość, wysokość), meldunek (czas od kontaktu), wodowanie, paliwo.
   Pod zadaniem **ocena lotu** (`OcenaLotu`, zgadnięte wagi): zadanie liczy się potrójnie (zatopiony, trafiony, bez trafień, bez kontaktu albo meldunku), wodowanie, wykrycie, meldunek, nawigacja i awarie po razie.
   Utrata samolotu = najwyżej dostatecznie, śmierć kogoś z załogi = najwyżej dobrze, załoga nieuratowana = niedostatecznie. Tę samą ocenę mówi oficer w baraku (`BAZA_LADOWA.md`, „Koniec misji”); raport otwiera się wtedy po jego słowach, nie od razu po kotwiczeniu.
3. **Ocena stanowisk** — gracz z fotela, ocena i uwagi:
   - **piloci**: wodowanie — opadanie przy przyziemieniu (ft/min), uderzenie wody (g, przez 4 s), prędkość, przechylenie, pochylenie, odbicia; przeciążenia i maks. prędkość w locie;
   - **bombardier**: wynik ataku na okręt (bomby i torpedy zrzucone, trafione, przy burcie), czy wynik zameldowano;
   - **radiooperator**: czas od kontaktu do potwierdzenia bazy (R), liczba potwierdzeń, zużyte lampy;
   - **nawigator**: błąd pozycji zliczonej przy kontakcie (to, co podałby w meldunku), średni i największy błąd zliczenia (co 15 s lotu), błąd na wodowaniu, liczba fixów. Liczy to komputer nawigatora (arkusz jest lokalny) i wysyła hostowi;
   - **operator radaru**: odległość wykrycia wobec możliwego zasięgu (horyzont radarowy), albo „radar nie wykrył — z okien”;
   - **mechanik**: paliwo, maks. temperatura głowic, ile awarii instalacji opanowano.
4. **Awarie i usterki** — kiedy (T+ min), kto powinien reagować, co zrobiono: *usunięta po…* (zniknęła z listy: ugaszona, lampa wymieniona, radar naprawiony),
   *opanowana po…* (obejście z katalogu: przerwa przetwornicy, chorągiewka przy wycieku oleju, HULL TANK po awarii pompy, stały skok, zapłon R, CROSSOVER, korba klap, uszczelniony przeciek),
   *nienaprawialna w locie* (prądnica, podciśnienie, olej AP, szyba, wyciek paliwa, klapy zaklinowane) albo **NIE OPANOWANO**; skutek (silnik pracował / w chorągiewce / zatarty, akumulator, paliwo, woda).
5. **Stan samolotu** — urwane skrzydło, pływak, pogięcie, woda w kadłubie, pęknięte dno, przegrzanie.
6. **Uwagi do omówienia** — co poprawić, z odnośnikiem do katalogu awarii (A1, F15…).

## Oceny (założenia gry, C)

| Co | BARDZO DOBRZE | DOBRZE | DOSTATECZNIE | NIEDOSTATECZNIE |
|---|---|---|---|---|
| Wodowanie | ≤ 200 ft/min i ≤ 2,2 g dna | ≤ 400 ft/min i ≤ 2,7 g dna | pozostałe | > 700 ft/min, > 3,2 g dna (pęknięte dno), urwane skrzydło/pływak |
| (wodowanie, kara o stopień) | odbicie, przechylenie > 5°, przyziemienie na dziób | | | |
| Meldunek (od kontaktu) | ≤ 5 min | ≤ 10 min | ≤ 20 min | później albo wcale |
| Nawigacja (większy z: błąd przy kontakcie, średni) | ≤ 3 km | ≤ 8 km | ≤ 15 km | > 15 km |
| Wykrycie | radar z ≥ 70 % zasięgu | ≥ 40 % | bliżej albo wzrokiem | nie znaleziono |
| Awarie | wszystkie opanowane | nieopanowanych ≤ połowa opanowanych | ≤ opanowanych | więcej (zatarcie liczy się podwójnie) |

## Technika

- `src/Sim/Omowienie.cs` — `DziennikLotu` (host, krok w `Misja.Krok`) i `RaportMisji` (zamrożony obraz, oceny, wskazówki, pakowanie do sieci, ok. 300 B).
- `src/Gra/OmowienieEkran.cs` — rysowanie arkusza; `Gra.cs` (`BudujRaport`, `Omowienie`), `Siec.cs` (RPC `Raport_`, `ChceRaport`, `Nawigacja_`).
- Host wysyła raport końcowy wszystkim przy wodowaniu, ponownie po wyniku nawigatora i nowemu graczowi (ponowne dołączenie).
- Testy: `cd game/testy && dotnet run -c Release -- omowienie`. Zrzuty: `--omowienie=demo` (przykładowy raport), `--omowienie` (wstępny), `--koniec_misji[=s]` (host kończy misję po s sekundach — próby sieci).
