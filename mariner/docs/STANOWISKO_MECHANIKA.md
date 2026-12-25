# Stanowisko mechanika pokładowego (gra)

Model: `game/assets/stanowiska/STATION_FE.glb`, `OTOCZENIE_MECHANIKA.glb`, `STATION_APU.glb`
(numeracja przełączników = rysunki AN 01-35ED-1 nr 24–28). Tablice od 2026-12-24 robi `tools/models/mechanik_v2.py`
(wspólny warsztat z radiem: `aparatura_lib.py`) na układzie GPT MECHANIK v26: te same węzły `PIV_FE_*`, napisy grawerowane na płytach.
Kod: `src/Sim/KabinaMechanik.cs` (lista elementów), `src/Sim/SystemyMechanik.cs` (instalacje),
`src/Gra/KokpitMechanik.cs` (ruch dźwigni, wskazówki, lampki).

Mechanik siedzi tyłem do kierunku lotu na końcu pokładu lotniczego (fotel x 0,52, h 2,70, s 6,52).
Jak w kokpicie: wszystko klika się też na stojąco, kursor pokazuje tabliczkę z nazwą, elementy bez funkcji
mają dopisek „nieaktywny” (na tym stanowisku już tylko rezerwy 28-22 D8–D10). Stan przełączników idzie przez sieć razem z kabiną pilotów.

## Mechanik komputerowy

Gdy nikt nie siedzi na fotelu mechanika ani nie stoi przy jego pulpicie (0,9 m), stanowisko obsługuje
komputer: rozruch na prośbę pilota (U), osłony silników (CHT 175–215 °C, na wodzie otwarte), ciepłe powietrze
przy oblodzeniu gaźnika, sprężarka LOW poniżej 11 500 ft, przełączanie zbiorników w kadłubie (przedni → środkowy
→ tylny), zawór krzyżowy po awarii pompy przetłaczającej. Komputer nie cofa decyzji gracza — tylko je kontynuuje.
Gdy mechanikiem jest człowiek, U u pilota nie uruchamia silników.

## Oświetlenie (od 2026-12-21)

Lampka na giętkim ramieniu przy lewym górnym rogu tablicy (`FE_LAMPA`: OFF / przyciemniona / pełna, obwód G14, założenie gry).
Mechanik komputerowy i bot-mechanik przy rozruchu włączają szynę 8 (oświetlenie przedziałów); po zmroku także pokrętło 37
na DIM, podświetlenie tablicy 27-13 na 50 % i lampkę (przyciemnioną). RED nadal jest na pokrętle 37 dla gracza.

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
4 rozruszniki, 5 pompki/rozrzedzanie, 6 boostery, 7 nagrzewnica, 8 oświetlenie przedziałów, 9 wentylatory,
10 radar, 11 nadajniki, 12 kuchenka. Przyrządy elektryczne pilotów działają tylko
z włączonym INVERTER (28-35).

## Przyrządy (rys. 27)

CHT ×3, ciśnienie oleju, MP, temp. oleju, obrotomierz, OAT, BMEP, pochyłomierz, temp. gaźnika, ciśnienie paliwa,
przepływ paliwa (100–1000 lb/h), zegar, poziom paliwa wybranego zbiornika kadłuba, przyrządy APU, amperomierze
i woltomierz z przełącznikiem 28-32.

## Kontrolki przy wskaźnikach (ułatwienie gry, od 2026-12-23)

Instrukcja AN 01-35ED-1 wymienia u mechanika tylko lampki FUEL TRANSFER (28-33), POWER-ON (28-28) i niskiego poziomu paliwa (27-12).
Mrugające kontrolki przy pozostałych zegarach to dodatek gry po uwagach z testu we czwórkę; zgaszonych nie widać, wyłącza się je
w Ustawieniach. Miejsca: `src/Gra/KokpitKontrolki.cs`.

## Żółte i czerwone strefy na tarczach (od 2026-12-23)

Namalowane na stałe (`src/Gra/KokpitStrefy.cs`). Granice są wspólne ze światełkami i zawieszkami: `Granice` w `src/Sim/Alarmy.cs`.

| Zegar | Żółta | Czerwona | Skąd |
|---|---|---|---|
| Głowice (27-1) | 232–260 °C | > 260 °C | AN: przelot do 232, najwyżej 260 przez godzinę |
| Ciśn. oleju (27-2) | 25–45 i > 100 psi | < 25 psi | AN: norma 85–90; 25 i 100 z symulacji; 45 dobrane |
| Ładowanie (27-3) | 54–56 inHg | > 56 inHg | AN: start 52,5; 56 = detonacja w grze; 54 dobrane |
| Temp. oleju (27-5/18) | < 40 i 85–110 °C | > 110 °C | AN: praca 60–85, od 40 wolno dać moc; 110 dobrane |
| Obroty (27-6) | 2880–2950 | > 2950 | AN: start 2800; 2950 z symulacji; 2880 dobrane |
| Temp. gaźnika (27-10) | −8…10 °C | brak | symulacja: oblodzenie gaźnika |
| Ciśn. paliwa (27-16) | 10–13 psi | < 10 psi | AN: norma 17; 10 z symulacji; 13 dobrane |
| Ciśn. oleju agregatu (27-26) | brak | < 20 psi | lista rozruchu w grze |
| Woltomierz (28-23) | 18–26 V | < 18 V | AN: norma 28,5; 18 z symulacji; 26 dobrane |

Bez światełka i zawieszki, sama strefa: zimny olej (< 40 °C), za gęsty olej (> 100 psi, jest meldunek), gaźnik, agregat.
Bez stref, bo nie ma granic ani w instrukcji, ani w grze: temp. powietrza, BMEP, przepływ i poziom paliwa, temperatury agregatu, amperomierze.

## Założenia gry

- Kierunki ruchu dźwigni u sufitu (przepustnice, obroty mechanika) przyjęte: do przodu = więcej.
- Brak zbiornika w komorze bombowej (BOMB BAY TANK = brak paliwa).
- Pokrętło 37 przyjęte jako tryb oświetlenia przedziałów; przypisanie bezpieczników 28-22 do odbiorników przypuszczalne.

## Zadania w locie (pre-alfa, poprawki z katalogu awarii)

- **Wyciek paliwa**: cieknie jeden zbiornik kadłubowy (najpełniejszy), ok. 80 gal/h ponad zużycie (wcześniej przez błąd ok. 1190 gal/h).
  Meldunek mówi, który. Mechanik ratuje paliwo, zasilając silniki z cieknącego zbiornika (HULL TANK + FORWARD/CENTER/AFT).
- **Przetwornica** (nowa losowa awaria): główna przestaje dawać prąd zmienny, kompasy i przyrządy elektryczne stoją.
  Przełącznik INVERTER (`FE_INWERTER_WYB`) na SPARE przywraca prąd. Przełącznik jest już aktywny.
- **Zgaśnięcie silnika**: meldunek z przyczyną (zapłon, brak paliwa, IDLE CUT-OFF, ciśnienie paliwa).
- **Nadobroty**: powyżej 3100 obr/min silnik się zużywa (przy 3300 obr/min ok. 3 min do zatarcia).
- **F8** naprawia też zerwaną antenę wleczoną.

## Elementy ożywione w PR „pełna funkcjonalność panelu mechanika”

Kod: `src/Sim/KabinaObwody.cs`, `src/Sim/SystemyMechanikObwody.cs`.

- **Wyłączniki obwodów 28-22** (G1–G14, D1–D10). Wyłączony albo wybity obwód odcina zasilanie: przełącznik za nim
  zostaje w swoim położeniu, ale nie działa (`StanKabiny.Wl`). G1 przetwornica, G2 silniki osłon, G3 przekaźniki
  rozruszników (też rozruch na polecenie U), G4 akumulatory, G5 silnik klap, G6 prądnica agregatu, G7 przód kadłuba
  (nagrzewnica, wentylatory, wieżyczka dziobowa), G8 zmiana skoku śmigieł, G9 pompy przetłaczające, G10 paliwomierze
  i lampki paliwa, G11 przyrządy elektryczne pilotów, G12 radio i nadajniki, G14 oświetlenie tablicy mechanika
  i lampki stanowisk (nawigator, radio, mechanik), D1 oświetlenie tablicy pilotów i UV, D2 oświetlenie przedziałów, D3 reflektory lądowania,
  D4/D5 skrzydło L/P (pompa w zbiorniku, osłony, chłodnica), D6 tył kadłuba (wieżyczki grzbietowa i ogonowa, kuchenka),
  D7 kompas zdalny nawigatora, G13 zrzut flar (pulpit 22: 4 flary na wyrzutnię, spadochron, 3 min światła). D8–D10 (rezerwa) bez działania.
- **Wybijanie**: w locie co ok. 15–30 min losowy włączony obwód wyskakuje (meldunek z numerem), rozrusznik trzymany
  ponad 40 s wybija G3. Wciśnięty przed upływem ok. 20 s wyskakuje znowu (bimetal). Mechanik komputerowy wciska po 25 s.
- **Rozrzedzanie oleju 28-3/5** (trzymać, szyna 5, ciśnienie paliwa): paliwo do oleju, ok. 1,5 min = mocno rozrzedzony.
  Rozrzedzony olej obniża ciśnienie oleju (poniżej 25 psi silnik się zużywa), paliwo odparowuje po rozgrzaniu (>50 °C).
  Zimny olej (<45 °C) daje wyższe ciśnienie; >100 psi — meldunek, by rozgrzać albo krótko rozrzedzić (AN sekcja V).
- **Nagrzewnica dziobowa**: zawór 26-1 + szyna 7 (+ G7), zapłon ok. 25 s, benzyna ze zbiornika skrzydła P ok. 1,5 gal/h.
  Bez wentylatorów (szyna 9) wymiennik się przegrzewa: wyłącznik termiczny gasi ją (reset: szyna 7 OFF/ON), w 8 %
  przypadków pożar przy stanowisku radia. Temperatura kabiny: OAT +7 °C (bez wentylacji) / +3 °C, z nagrzewnicą do +28 °C.
  Poniżej 5 °C meldunki „marzniemy” (gniazdo 28-18 = kombinezony grzewcze je wyłącza), powyżej 33 °C bez wentylacji — duszno.
- **Oświetlenie przedziałów**: szyna 8 + D2, pokrętło 37: FULL / DIM / RED (nocne) / OFF. Bez prądu słabe światło dzienne.
- **Kuchenka** (szyna 12, 30 A): po 8 min meldunek o gorącym posiłku. **Gniazdo 28-18**: 15 A, kombinezony grzewcze.
- **26-6 DEFUEL HULL TANKS**: pompy przetłaczające zrzucają wybrany zbiornik kadłubowy za burtę (20 gal/min na pompę).
  **26-5 DRAIN WING TANK**: pompa przepompowuje swoje skrzydło do wybranego zbiornika kadłubowego, silnik nie ma paliwa.
- **Manometr odladzaczy 27-23**: ok. 8 psi pulsująco przy włączonych odladzaczach skrzydeł i pracującym silniku.
- Pobór prądu nowych odbiorników liczony do szyny (wentylatory 12 A, nagrzewnica 8 A, lampy 4–10 A, kuchenka 30 A).

## Model tablic (2026-12-24)

- Odtworzenie: `python3 tools/models/mechanik_v2.py -- STARY.glb game/assets/stanowiska/STATION_FE.glb` (bpy 5.3); wejście = STATION_FE.glb
  z main 67d8e09, bo z niego biorą się położenia węzłów i konstrukcja.
- Jasnoszare tablice z czarnymi przyrządami oraz czarna tablica paliwa i kwadrant: rys. 24 i 26–28. Zmiana skali wskazówki w `KokpitMechanik.cs`
  wymaga zmiany tarczy w `mechanik_v2.py`.
- Zgadnięte: odcień szarości (jak szafa GO-9), „TYPE AN5730”, tabliczki na drzwiczkach (MAIN JUNCTION BOX, ENGINE CONTROLS ACCESS),
  nazwy położeń zaworów grawerowane na tarczach, SPARE na płytce 28-38, przetarcia. Nazwy wyłączników obwodów: patrz `NADRUKI_STANOWISK.md`.

## Otoczenie i fotel (2026-12-25, wybór usera „Otoczenie GPT, nasze tablice”)

- Z modelu GPT RC6A: drzwiczki pod tablicami, wręgi i wykładzina, przewody MAIN FEED, mata, gaśnica pod tablicą (ozdoba), daszki z nazwami tablic i fotel.
  Tablice, tarcze, dźwignie, węzły `PIV_FE_*` i lampa `LAMPA_FE` zostają nasze.
- Odtworzenie: `python3 tools/models/mechanik_otoczenie.py Zaloga.glb game/assets` (numpy; plik z `PBM3D_RC6A_Godot.zip`). Uruchomić też po każdym
  ponownym `mechanik_v2.py`, bo usuwa ze `STATION_FE.glb` stary fotel i gładkie płyty pod tablicami.
- Farby `KP_*` w pliku nie mają tekstur: `Kokpit.FarbyKokpitu()` podstawia materiały z `KOKPIT_1_0.glb`. `KP_grip` (skóra fotela) nie występuje
  w kokpicie, więc zostaje jednolity kolor.
- Pominięte z modelu GPT: wszystko, co leżało na tablicach, druga lampa z kloszem, skrzynka przy burcie w miejscu gaśnicy, świecące rurki (są zgaszone).
- `GASNICA_2` przesunięta o 6 cm od burty (x 1,055), żeby nie wchodziła w wiązkę przewodów.
- Zgadnięte (układ GPT, bez rysunku): przebieg przewodów, treść tabliczek na drzwiczkach i daszkach, wzór maty, barwa skóry, miejsce gaśnicy pod tablicą.
