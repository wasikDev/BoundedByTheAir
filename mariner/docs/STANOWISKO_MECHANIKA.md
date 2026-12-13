# Stanowisko mechanika pokładowego (gra)

Model: `game/assets/stanowiska/STATION_FE.glb`, `KONSTRUKCJA_MECHANIK.glb`, `STATION_APU.glb`
(STANOWISKA_v10, numeracja przełączników = rysunki AN 01-35ED-1 nr 24–28).
Kod: `src/Sim/KabinaMechanik.cs` (lista elementów), `src/Sim/SystemyMechanik.cs` (instalacje),
`src/Gra/KokpitMechanik.cs` (ruch dźwigni, wskazówki, lampki).

Mechanik siedzi tyłem do kierunku lotu na końcu pokładu lotniczego (fotel x 0,52, h 2,70, s 6,52).
Jak w kokpicie: wszystko klika się też na stojąco, kursor pokazuje tabliczkę z nazwą, elementy bez funkcji
mają dopisek „nieaktywny”. Stan przełączników idzie przez sieć razem z kabiną pilotów.

## Mechanik komputerowy

Gdy nikt nie siedzi na fotelu mechanika ani nie stoi przy jego pulpicie (0,9 m), stanowisko obsługuje
komputer: rozruch na prośbę pilota (U), osłony silników (CHT 175–215 °C, na wodzie otwarte), ciepłe powietrze
przy oblodzeniu gaźnika, sprężarka LOW poniżej 11 500 ft, przełączanie zbiorników w kadłubie (przedni → środkowy
→ tylny), zawór krzyżowy po awarii pompy przetłaczającej. Komputer nie cofa decyzji gracza — tylko je kontynuuje.
Gdy mechanikiem jest człowiek, U u pilota nie uruchamia silników.

## Rozruch ręczny (na ziemi lub w wodzie)

1. BATTERY (28-29) ON, ewentualnie agregat: zapłon APU (28-21), paliwo APU (26-4), pociągnij linkę rozrusznika
   na suficie przedziału za dźwigarem (50–85 % szans), potem AUX GEN (28-12).
2. Zawór paliwa silnika (26-5) na SERVICE TANK, booster (28-4) NORMAL.
3. Mieszanka (24) IDLE CUT-OFF, pompka zastrzykowa (28-2/6) 1–2 s, rozrusznik (28-1/7) trzymać.
4. Gdy silnik złapie — mieszanka AUTO RICH. Potem GEN FIELD + GEN (28-13/14, 30/31), INVERTER.

## Paliwo (US gal)

| Zbiornik | Pojemność |
|---|---|
| skrzydłowy (eksploatacyjny) L / P | 252 / 252 |
| kadłub przedni / środkowy / tylny | 273 / 553 / 1372 |

Silnik bierze z zaworu 26-5: SERVICE TANK (swoje skrzydło), HULL TANK (zbiornik wybrany zaworem 26-2), BOMB BAY
(brak zbiornika w komorze bombowej — zero), DRAIN (spust). Przełącznik WING TANK (28-36) AUTOMATIC dolewa skrzydło
z kadłuba poniżej 190 gal (pompa przetłaczająca ok. 20 gal/min), MANUAL jest na sprężynie. Pompa przetłaczająca na
pustym zbiorniku zapala czerwoną lampkę FUEL TRANSFER (28-33) i po 5 min się pali (awaria). Zawór 26-6 CROSSOVER
łączy strony, DEFUEL spuszcza paliwo.

## Silnik i chłodzenie

- Mieszanka AUTO LEAN: −15 % spalania, +12 % grzania głowic, −3 % mocy.
- Sprężarka HIGH: wyższe ciśnienie ładowania na wysokości, ale opór napędu; poniżej 11 500 ft łatwo przekroczyć 56 inHg
  (przekroczenie = zużycie silnika).
- Powietrze ALTERNATE: −5 % mocy, usuwa oblodzenie gaźnika (powstaje przy temp. gaźnika −8…10 °C i niepełnej przepustnicy).
- Osłony silnika (28-10/27): CLOSE/OFF/OPEN, silnik osłon ok. 12 s; otwarte chłodzą i dodają opór. Głowice > 260 °C
  zużywają silnik.
- Klapy chłodnic oleju (28-11/26): AUTO trzyma ok. 75 °C.

## Elektryka

Prądnice po 300 A (wymagają GEN FIELD i GEN), agregat 100 A, akumulator pokrywa niedobór (napięcie spada do 25,5 V),
bez źródeł szyna gaśnie. Wyłączniki 28-15 (12 szt.): 1 silniki osłon, 2 klapy chłodnic, 3 pompy przetłaczające,
4 rozruszniki, 5 pompki/rozrzedzanie, 6 boostery; 7–12 nieaktywne. Przyrządy elektryczne pilotów działają tylko
z włączonym INVERTER (28-35).

## Przyrządy (rys. 27)

CHT ×3, ciśnienie oleju, MP, temp. oleju, obrotomierz, OAT, BMEP, pochyłomierz, temp. gaźnika, ciśnienie paliwa,
przepływ paliwa (100–1000 lb/h), zegar, poziom paliwa wybranego zbiornika kadłuba, przyrządy APU, amperomierze
i woltomierz z przełącznikiem 28-32.

## Założenia gry

- Kierunki ruchu dźwigni u sufitu (przepustnice, obroty mechanika) przyjęte: do przodu = więcej.
- Brak zbiornika w komorze bombowej (BOMB BAY TANK = brak paliwa).
- Ogrzewacz, odladzanie, radio, gniazdo zewn., bezpieczniki 28-22 i pokrętło 37 — nieaktywne.

## Zadania w locie (pre-alfa, poprawki z katalogu awarii)

- **Wyciek paliwa**: cieknie jeden zbiornik kadłubowy (najpełniejszy), ok. 80 gal/h ponad zużycie (wcześniej przez błąd ok. 1190 gal/h).
  Meldunek mówi, który. Mechanik ratuje paliwo, zasilając silniki z cieknącego zbiornika (HULL TANK + FORWARD/CENTER/AFT).
- **Przetwornica** (nowa losowa awaria): główna przestaje dawać prąd zmienny, kompasy i przyrządy elektryczne stoją.
  Przełącznik INVERTER (`FE_INWERTER_WYB`) na SPARE przywraca prąd. Przełącznik jest już aktywny.
- **Zgaśnięcie silnika**: meldunek z przyczyną (zapłon, brak paliwa, IDLE CUT-OFF, ciśnienie paliwa).
- **Nadobroty**: powyżej 3100 obr/min silnik się zużywa (przy 3300 obr/min ok. 3 min do zatarcia).
- **F8** naprawia też zerwaną antenę wleczoną.
