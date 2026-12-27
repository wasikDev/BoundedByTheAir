# Stanowisko mechanika pokładowego (gra)

Model: `game/assets/stanowiska/STATION_FE.glb`, `STATION_APU.glb`
(numeracja przełączników = rysunki AN 01-35ED-1 nr 24–28). Od 2026-12-25 całe stanowisko pochodzi z modelu GPT RC6A
(`tools/models/mechanik_gpt.py`, sekcja „Model GPT” na końcu): te same węzły `PIV_FE_*`, tarcze przerysowane do skal gry.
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

1. BATTERY (28-29) ON, potem agregat (z samych akumulatorów rozrusznik nie obróci silnika): zapłon APU (28-21), paliwo APU (26-4), pociągnij linkę rozrusznika
   na suficie przedziału za dźwigarem (50–85 % szans), potem AUX GEN (28-12).
2. Zawór paliwa silnika (26-5) na HULL TANK, zawór kadłubowy (26-2) FORWARD, szyna 3 (pompy przetłaczające) ON.
3. Mieszanka (24) IDLE CUT-OFF, pompka zastrzykowa (28-2/6) 1–2 s, rozrusznik (28-1/7) trzymać.
4. Gdy silnik złapie — mieszanka AUTO RICH, zawór 26-5 na SERVICE TANK, booster (28-4) NORMAL. Potem GEN FIELD + GEN (28-13/14, 30/31), INVERTER.

## Paliwo (US gal)

| Zbiornik | Pojemność |
|---|---|
| skrzydłowy (eksploatacyjny) L / P | 252 / 252 |
| kadłub przedni / środkowy / tylny | 274 / 553 / 572 |

Silnik bierze z zaworu 26-5: SERVICE TANK (swoje skrzydło), HULL TANK (zbiornik wybrany zaworem 26-2), BOMB BAY
(brak zbiornika w komorze bombowej — zero), DRAIN (spust). Przełącznik WING TANK (28-36) AUTOMATIC dolewa skrzydło
z kadłuba poniżej 175 gal (pompa przetłaczająca ok. 20 gal/min), MANUAL jest na sprężynie. Pompa przetłaczająca na
pustym zbiorniku zapala czerwoną lampkę FUEL TRANSFER (28-33) i po 5 min się pali (awaria). Zawór 26-6 CROSSOVER
łączy strony, DEFUEL spuszcza paliwo.

Pojemności wg instrukcji PBM-3D (AN 01-35EE-1). Wszystkie te zbiorniki są samouszczelniające. Przed walką pociągnąć rączkę CO₂
(`FE_CO2`): zalewa przedziały zbiorników kadłubowych i zmniejsza ryzyko pożaru, ale ognia nie gasi i nie działa w skrzydłach.

## Silnik i chłodzenie

- Mieszanka AUTO LEAN: do −15 % spalania (przy mocy startowej bez różnicy), +12 % grzania głowic, moc bez zmian (tabela silnika podaje moce na AUTO LEAN).
- Moc i spalanie na silnik (AN 01-35EE-1, s. 55; test `silnik_tabela`): 49 inHg/2800 obr/min 1900 KM, 247 gal/h; 40,5/2600 1750, 223;
  38,5/2400 1600, 190; 33,5/2150 1130, 91; 32/1975 975, 76. HIGH: 41,5/2600 1450, 205; 39,5/2400 1350, 180.
- Sprężarka HIGH: wyższe ciśnienie ładowania na wysokości, ale opór napędu; poniżej 11 500 ft łatwo przekroczyć 52 inHg
  (przekroczenie = zużycie silnika).
- Powietrze ALTERNATE: −5 % mocy, usuwa oblodzenie gaźnika (powstaje przy temp. gaźnika −8…10 °C i niepełnej przepustnicy).
- Osłony silnika (28-10/27): CLOSE/OFF/OPEN, silnik osłon ok. 12 s; otwarte chłodzą i dodają opór. Głowice > 235 °C (na mocy startowej > 248 °C)
  zużywają silnik.
- Klapy chłodnic oleju (28-11/26): AUTO trzyma ok. 75 °C.
- Ograniczenia czasowe (`Sim/SystemyLimitySilnika.cs`; moc i olej z instrukcji PBM-3D AN 01-35EE-1, głowice i sprężarka z AN 01-35ED-1):
  - moc startowa (49 inHg/2800 obr/min) najwyżej 5 min, meldunek po 4 min; dalej od razu traci moc (ok. 6 % na minutę) i po 5 min się zaciera;
  - moc bojowa (40,5/2600) kolejne 5 min, potem zatarcie po 10 min; bez limitu dopiero 38,5/2400 (w HIGH 41,5 i 39,5);
  - głowice 218–235 °C najwyżej godzinę, dalej zatarcie po ok. 10 min;
  - olej poniżej 30 °C i gaz ponad 1300 obr/min zużywa silnik tym szybciej, im olej zimniejszy, a moc większa;
  - zmiana biegu sprężarki w locie wcześniej niż po 5 min: 8 % zużycia. Próba na wodzie i zejście na LOW poniżej 11 500 ft nie szkodzą.
  - Meldunki przy 25, 50 i 75 % zużycia. Zapas 1 inHg (50 KM) nad progami i tempo zużycia są dobrane do gry. Liczniki obu mocy cofają się dopiero na mocy ciągłej, zużycie nie.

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
| Głowice (27-1) | 218–235 °C (start 235–248) | > 235 °C (start > 248) | AN 01-35EE-1: ciągle do 218, godzina do 235, start do 248 |
| Ciśn. oleju (27-2) | 25–45 i > 100 psi | < 25 psi | AN: norma 75–90; 25 i 100 z symulacji; 45 dobrane |
| Ładowanie (27-3) | 50–52 inHg | > 52 inHg | AN: start 49; 52 = detonacja w grze; 50 dobrane |
| Temp. oleju (27-5/18) | < 30 i 85–102 °C | > 102 °C | AN: praca 70–85, najwyżej 102, od 30 wolno dać moc |
| Obroty (27-6) | 2880–2950 | > 2950 | AN: start 2800; 2950 z symulacji; 2880 dobrane |
| Temp. gaźnika (27-10) | −8…10 °C | brak | symulacja: oblodzenie gaźnika |
| Ciśn. paliwa (27-16) | 10–13 psi | < 10 psi | AN: norma 17; 10 z symulacji; 13 dobrane |
| Ciśn. oleju agregatu (27-26) | brak | < 20 psi | lista rozruchu w grze |
| Woltomierz (28-23) | 18–26 V | < 18 V | AN: norma 28,5; 18 z symulacji; 26 dobrane |

Bez światełka i zawieszki, sama strefa: zimny olej (< 30 °C), za gęsty olej (> 100 psi, jest meldunek), gaźnik, agregat.
Bez stref, bo nie ma granic ani w instrukcji, ani w grze: temp. powietrza, BMEP, przepływ i poziom paliwa, temperatury agregatu, amperomierze.

## Założenia gry

- Kierunki ruchu dźwigni u sufitu (przepustnice, obroty mechanika) przyjęte: do przodu = więcej.
- Brak zbiornika w komorze bombowej (BOMB BAY TANK = brak paliwa).
- Pokrętło 37 przyjęte jako tryb oświetlenia przedziałów; przypisanie bezpieczników 28-22 do odbiorników przypuszczalne.

## Zadania w locie (pre-alfa, poprawki z katalogu awarii)

- **Wyciek paliwa**: cieknie jeden zbiornik kadłubowy (najpełniejszy), ok. 80 gal/h ponad zużycie (wcześniej przez błąd ok. 1190 gal/h).
  Meldunek mówi, który. Po trafieniu cieknie ten zbiornik, w którym jest dziura (małe dziury same się zasklepiają). Mechanik ratuje paliwo, zasilając silniki z cieknącego zbiornika (HULL TANK + FORWARD/CENTER/AFT).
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
  D7 kompas zdalny nawigatora, G13 zrzut flar (pulpit 22: 4 flary na wyrzutnię, spadochron, 3 min światła). D8 celownik i P.D.I., D9 interkom i radio pilotów, D10 wycieraczki, Pitot i gniazda pilotów.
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
- **Kuchenka** (szyna 12, do 22 A na palnik): gotuje się ręcznie w kuchni, patrz [KUCHNIA.md](KUCHNIA.md). **Gniazdo 28-18**: 15 A, kombinezony grzewcze.
- **26-6 DEFUEL HULL TANKS**: pompy przetłaczające zrzucają wybrany zbiornik kadłubowy za burtę (20 gal/min na pompę).
  **26-5 DRAIN WING TANK**: pompa przepompowuje swoje skrzydło do wybranego zbiornika kadłubowego, silnik nie ma paliwa.
- **Manometr odladzaczy 27-23**: ok. 8 psi pulsująco przy włączonych odladzaczach skrzydeł i pracującym silniku.
- Pobór prądu nowych odbiorników liczony do szyny (wentylatory 12 A, nagrzewnica 8 A, lampy 4–10 A, kuchenka do 44 A).

## Poprzedni model tablic (2026-12-24, nieużywany)

- Odtworzenie: `python3 tools/models/mechanik_v2.py -- STARY.glb game/assets/stanowiska/STATION_FE.glb` (bpy 5.3); wejście = STATION_FE.glb
  z main 67d8e09, bo z niego biorą się położenia węzłów i konstrukcja.
- Jasnoszare tablice z czarnymi przyrządami oraz czarna tablica paliwa i kwadrant: rys. 24 i 26–28. Zmiana skali wskazówki w `KokpitMechanik.cs`
  wymaga zmiany tarczy w `mechanik_v2.py`.
- Zgadnięte: odcień szarości (jak szafa GO-9), „TYPE AN5730”, tabliczki na drzwiczkach (MAIN JUNCTION BOX, ENGINE CONTROLS ACCESS),
  nazwy położeń zaworów grawerowane na tarczach, SPARE na płytce 28-38, przetarcia. Nazwy wyłączników obwodów: patrz `NADRUKI_STANOWISK.md`.

## Model GPT (2026-12-25)

Wybór usera: „całość od gpt lepiej wygląda, jedynie popraw zegary które mają złe wartości”.

- Odtworzenie: `python3 tools/models/mechanik_gpt.py Zaloga.glb game/assets` (numpy, pillow; plik z `PBM3D_RC6A_Godot.zip`).
- Tarcze rysuje `tarcze()` w tym skrypcie. Skale muszą być takie jak we `WskFE` w `KokpitMechanik.cs` i w `KokpitStrefy.cs`; zmiana skali w grze = zmiana także tam.

| Zegar | u GPT | w grze i na nowej tarczy |
|---|---|---|
| ładowanie | 10–70 | 10–75 in. Hg |
| ciśnienie oleju | 0–120 | 0–150 psi |
| ciśnienie paliwa | 0–30 | 0–25 psi |
| obroty | 0–40 | 0–35 × 100 |
| temperatura oleju (2 silniki, APU) | 0–100 | 0–120 °C |
| temperatura powietrza | −40…40 | −50…50 °C |
| powietrze gaźnika | −30…60 | −50…50 °C |
| odladzacze | 0–12 | 0–20 psi |
| olej APU | 0–120 | 0–100 psi |
| głowice APU | 0–400 | 0–300 °C |
| amperomierz AUX | −50…150 | 0–150 A |
| amperomierze L i R | −50…150 | 0–300 A |
| amperomierz akumulatora | −100…100 | −150…150 A |
| woltomierz | 0–40 | 0–30 V |

- Głowice, BMEP, przepływ paliwa i zegar miały dobre zakresy; narysowane od nowa z osią dokładnie pod wskazówką (u GPT ok. 0,5 mm obok).
- Podpisy AUX i L GEN zamienione miejscami (AN rys. 28). Tabliczki przy zegarach miały kreski zamiast liter, gałki nie miały nazw położeń.
- Listwa i tabliczka MAIN BUS są wyżej niż u GPT, bo zasłaniały nazwy wyłączników szyny.
- Skrzynka PANEL LIGHTS: gałki A, B i C zapalają i ściemniają świetlówki pod daszkami (A = ENGINE CONTROLS, B = ELECTRICAL PANEL, C = ENGINE INSTRUMENTS).
  Potrzebny prąd na szynie i bezpiecznik 14. Po zmroku mechanik komputerowy ustawia je na połowę. W AN tej skrzynki nie ma; przydział gałek, jasność i pobór (25 W) zgadnięte.
- Farby `KP_*` nie mają w pliku tekstur: `Kokpit.FarbyKokpitu()` podstawia materiały z `KOKPIT_1_0.glb`; skóra fotela ma własny kolor i te same mapy.
- Pominięte z modelu GPT: druga lampa z kloszem (świeci `LAMPA_FE`), skrzynka przy burcie w miejscu `GASNICA_2`, puste białe tabliczki na drzwiczkach.
- `GASNICA_2` wisi 6 cm dalej od burty niż przed 2026-12-25 (x 1,055), przed wiązką przewodów.
- Kreski zamiast tekstu zostały na białej karcie tablicy paliwa; tarcze zaworów paliwa nie mają nazw położeń.
- Zgadnięte (GPT, bez źródła): ciemne tablice (AN rys. 27–28 pokazuje jasne, ale dla PBM-5), przebieg przewodów, tabliczki na drzwiczkach i daszkach, wzór maty, barwa skóry.
