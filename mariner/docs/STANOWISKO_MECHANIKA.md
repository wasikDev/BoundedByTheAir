# Stanowisko mechanika pokładowego (gra)

Model: `game/assets/stanowiska/STATION_FE.glb`, `STATION_APU.glb`
(numeracja przełączników = rysunki AN 01-35ED-1 nr 24, 26 i 27; tablica elektryczna = AN 01-35EE-1 rys. 15, niżej). Od 2026-12-25 całe stanowisko pochodzi z modelu GPT RC6A
(`tools/models/mechanik_gpt.py`, sekcja „Model GPT” na końcu): te same węzły `PIV_FE_*`, tarcze przerysowane do skal gry.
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

## Oświetlenie (od 2026-12-21)

Lampka na giętkim ramieniu przy lewym górnym rogu tablicy (`FE_LAMPA`: OFF / przyciemniona / pełna, obwód U3, założenie gry).
Mechanik komputerowy i bot-mechanik przy rozruchu włączają wszystkie wyłączniki MAIN BUS; po zmroku także FLOODLIGHT (20)
na DIM, lampki tablic (PANEL LIGHT: 35 na tablicy elektrycznej, dwa na tablicy zegarów) na 50 % i lampkę (przyciemnioną). RED zostaje dla gracza.

## Rozruch ręczny (na ziemi lub w wodzie)

1. Akumulatory (28) i MAIN BUS 12 ON, potem agregat (z samych akumulatorów rozrusznik nie obróci silnika): AUX. IGNITION (21), paliwo APU (26-4), pociągnij linkę rozrusznika
   na suficie przedziału za dźwigarem (50–85 % szans), potem AUX. GEN. (12) i reszta MAIN BUS (29).
2. Zawór paliwa silnika (26-5) na HULL TANK, zawór kadłubowy (26-2) FORWARD, WING TANK (18, 33) AUTOMATIC.
3. Mieszanka (24) IDLE CUT-OFF, PRIMER (3, 5) 1–2 s, STARTER (1, 7) trzymać; BOOSTER (2, 6) pomaga.
4. Gdy silnik złapie — mieszanka AUTO RICH, zawór 26-5 na SERVICE TANK. Potem LEFT i RIGHT GEN. (13, 27), INVERTER (30).

## Paliwo (US gal)

| Zbiornik | Pojemność |
|---|---|
| skrzydłowy (eksploatacyjny) L / P | 252 / 252 |
| kadłub przedni / środkowy / tylny | 274 / 553 / 572 |

Silnik bierze z zaworu 26-5: SERVICE TANK (swoje skrzydło), HULL TANK (zbiornik wybrany zaworem 26-2), BOMB BAY
(brak zbiornika w komorze bombowej — zero), DRAIN (spust). Przełącznik WING TANK (18, 33) AUTOMATIC zaczyna dolewać skrzydło
z kadłuba przy 175 gal i kończy na pełnym (pompa przetłaczająca ok. 20 gal/min), MANUAL jest na sprężynie. Pompa przetłaczająca na
pustym zbiorniku zapala czerwoną lampkę FUEL TRANSFER (15) i po 5 min się pali (awaria). Zawór 26-6 CROSSOVER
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
- Osłony silnika (10, 26): CLOSE/OFF/OPEN, silnik osłon ok. 12 s; otwarte chłodzą i dodają opór. Głowice > 235 °C (na mocy startowej > 248 °C)
  zużywają silnik.
- Chłodnice oleju: same trzymają ok. 75 °C, gdy skrzydło ma prąd (MAIN BUS 8 i 9).
- Ograniczenia czasowe (`Sim/SystemyLimitySilnika.cs`; moc i olej z instrukcji PBM-3D AN 01-35EE-1, głowice i sprężarka z AN 01-35ED-1):
  - moc startowa (49 inHg/2800 obr/min) najwyżej 5 min, meldunek po 4 min; dalej od razu traci moc (ok. 6 % na minutę) i po 5 min się zaciera;
  - moc bojowa (40,5/2600) kolejne 5 min, potem zatarcie po 10 min; bez limitu dopiero 38,5/2400 (w HIGH 41,5 i 39,5);
  - głowice 218–235 °C najwyżej godzinę, dalej zatarcie po ok. 10 min;
  - olej poniżej 30 °C i gaz ponad 1300 obr/min zużywa silnik tym szybciej, im olej zimniejszy, a moc większa;
  - zmiana biegu sprężarki w locie wcześniej niż po 5 min: 8 % zużycia. Próba na wodzie i zejście na LOW poniżej 11 500 ft nie szkodzą.
  - Meldunki przy 25, 50 i 75 % zużycia. Zapas 1 inHg (50 KM) nad progami i tempo zużycia są dobrane do gry. Liczniki obu mocy cofają się dopiero na mocy ciągłej, zużycie nie.

## Tablica elektryczna PBM-3D (od 2026-12-27)

Model GPT `PBM3D_TABLICA_EL3D.glb` wg AN 01-35EE-1, rys. 15. Zastępuje tablicę przełączników z PBM-5 (rys. 28 AN 01-35ED-1).
Plik gry `assets/stanowiska/TABLICA_EL3D.glb` robi `tools/models/tablica_el3d.py`: wycina starą tablicę ze `STATION_FE.glb`,
dokłada dwa brakujące daszki lampek i rysuje tarcze. Po ponownym `mechanik_gpt.py` trzeba uruchomić go jeszcze raz.
Numery węzłów `PIV_EL3D_nn` to numery z rys. 15.

| Nr | Podpis | Element w grze | Działanie |
|---|---|---|---|
| 1, 7 | STARTER–MESH | `FE_ROZR_L/P` | rozrusznik, trzymać |
| 2, 6 | BOOSTER | `FE_CEWKA_L/P` | cewka rozruchowa: silnik łatwiej zaskakuje, trzymać |
| 3, 5 | PRIMER | `FE_POMPKA_L/P` | pompka rozruchowa |
| 4 | OIL DILUTION | `FE_ROZRZ_L/P` | rozrzedzanie oleju, pod osłonkami |
| 9, 8, 25, 24 | amperomierze | wskazówki | agregat, lewa, prawa, akumulatory |
| 11, 15 | POWER ON, FUEL TRANSFER | lampki | prąd na szynie; pompa przetłaczająca na pustym zbiorniku |
| 10, 26 | COWL FLAP | `FE_OSLONY_L/P` | klapy osłon silników |
| 12, 13, 27 | AUX., LEFT, RIGHT GEN. | `FE_GEN_POM/L/P` | prądnice |
| 14 | VOLTMETER SELECTOR | `FE_VOLT` | co pokazuje woltomierz 23, pozycja w dół = szyna główna |
| 16 | UTILITY | `FE_GNIAZDO` | gniazdo kombinezonów i lamp |
| 17 | DE-ICER | `FE_ODLODZ_SKRZ` | odladzacze gumowe skrzydeł |
| 18, 33 | WING TANK L/R | `FE_ZBIORNIK_L/P` | AUTOMATIC rusza przy 175 gal i dolewa do pełna |
| 19 | ANTI-ICER | `FE_ODLODZ_REO` | alkohol na śmigła, OFF = wyłączone |
| 20 | FLOODLIGHT | `FE_POKRETLO_37` | oświetlenie przedziałów FULL / DIM / RED / OFF |
| 21 | AUX. IGNITION | `FE_APU_ZAP` | zapłon agregatu |
| 22 | wyłączniki obwodów | `FE_OBW_U1…U11`, `L1…L11` | niżej |
| 28 | POWER / AUX. BATTERY | `FE_AKU` | wspólna klamra dwóch akumulatorów |
| 29 | MAIN BUS 1–12 | `FE_SZ_*`, `FE_RADIO` | niżej |
| 30 | INVERTER | `FE_INWERTER` | przetwornica; po awarii 10 s OFF i znów ON |
| 31 | AUX. POWER OIL HEATER | `FE_OLEJ_APU` | grzałka oleju agregatu |
| 32 | PROPELLER POWER LEFT, RIGHT | `FE_SMIG_L/P` | zasilanie zmiany skoku |
| 34 | TRANSFER PUMP STARTER | `FE_PRZETL_START` | ręczny start pompy dolewającej, wraca do środka |
| 35 | PANEL LIGHT | `FE_PODSW_EL` | lampki pod daszkami |
| 36 | FUEL JETTISON CENTER, AFTER HULL | `FE_ZRZUT_SR/TYL` | zrzut paliwa, pod białymi osłonkami |

**Podpisy tabliczek MAIN BUS (29) i wyłączników obwodów (22)**, od lewej. Skan rys. 15 jest rastrowy i ma ok. 150 dpi, więc większości tabliczek
nie da się odczytać. Kolumna „Pewność”:
**foto** = odczytane z fotografii; **foto?** = długość słów na fotografii pasuje wyraźnie najlepiej do tej nazwy;
**nazwa** = taki wyłącznik u mechanika wymienia instrukcja (s. 44 albo opis urządzenia), ale miejsce na tablicy wybraliśmy sami;
**wymyślone** = nazwy nie ma w instrukcji, opisuje to, co przełącznik robi w grze.

| Pole | Podpis | Co zasila w grze | Pewność |
|---|---|---|---|
| MAIN BUS 1, 2, 3 | BOW TURRET, DECK TURRET, TAIL TURRET | wieżyczki | foto |
| 4 | GALLEY | kuchenka | wymyślone |
| 5 | RADAR | radar | wymyślone |
| 6 | POWER FWD HULL | tablica bomb, nagrzewnica, wentylatory | nazwa |
| 7 | POWER AFT HULL | flary | nazwa |
| 8, 9 | POWER LEFT WING, POWER RIGHT WING | klapy osłon, odladzacze | nazwa |
| 10 | RADIO POWER | odbiorniki, ATA, IFF | nazwa (rys. 15-29) |
| 11 | GO-9 POWER | nadajnik GO-9 | nazwa (rys. 15-29) |
| 12 | BATTERY BUS | akumulatory do szyny | wymyślone |
| U1 | FUEL LEVEL | paliwomierze | foto |
| U2 | INSTR. PANEL | przyrządy pilotów | foto |
| U3 | PANEL & FLOOD LTS | oświetlenie tablic | nazwa |
| U4 | WING FLAP | klapy skrzydeł | nazwa |
| U5, U6 | LANDING LIGHTS | reflektory lądowania | foto |
| U7 | CABIN LIGHTS | oświetlenie przedziałów | nazwa |
| U8 | EXTERIOR LIGHTS | światła zewnętrzne | wymyślone |
| U9 | FLARE RELEASE | flary | nazwa (lista pilota) |
| U10 | P.D.I. & BOMBSIGHT | celownik i P.D.I. | wymyślone |
| U11 | INVERTER | przetwornica | nazwa |
| L1, L2, L3 | STARTER RELAY, OIL DILUTION, FUEL TRANSFER | rozruszniki, rozrzedzanie oleju, pompy przetłaczające | foto |
| L4, L5 | COWL FLAPS LEFT, RIGHT | klapy osłon silników | foto |
| L6 | AUX. GEN. | prądnica agregatu | nazwa |
| L7 | NAVIGATOR'S INSTR. | kompas zdalny nawigatora | nazwa, foto? |
| L8 | INTERPHONE | interkom i ATA | wymyślone |
| L9 | ABA | IFF | foto, nazwa (rys. 15-22) |
| L10 | PROPELLER POWER | zmiana skoku śmigieł | nazwa |
| L11 | PITOT & WIPERS | Pitot, wycieraczki, gniazda | wymyślone (Pitot Tube jest na liście pilota) |

Nazwy zbiorników FUEL JETTISON (36), CENTER i AFTER HULL, podaje instrukcja; który przełącznik jest od którego, zgadnięte. Tak samo LEFT i RIGHT przy 32.
Podpisy L10 i L11 są pod dźwigniami (na fotografii nad nimi), bo z fotela zasłaniały je osłonki FUEL JETTISON. Do 2026-12-28 L7 zasilał śmigła, a L10 nawigatora. Podpowiedź przy kursorze zaczyna się od napisu z tabliczki (`KabinaObwody.cs`).

**Zgadnięte** są też:
- zakresy i kąty tarcz (AUX. 0–150 A, silniki 0–300 A, woltomierz 0–30 V, akumulatory ±150 A), dobrane do wartości z symulacji;
- pokrętło 20 jako przełącznik trybu, a nie ściemniacz; barwa i jasność lampek 35;
- położenie dwóch górnych daszków, zmierzone na fotografii;
- podpis MAIN BUS przy dolnej pozycji przełącznika 14 (na skanie widać tylko BUS);
- siła działania cewki BOOSTER i grzałki 31, 10 s przerwy przetwornicy;
- STARTER–MESH bez osobnego rozpędzania: trzymanie robi obie rzeczy;
- 36: lewy = zbiornik środkowy, prawy = tylny;
- wygląd i podpis rączki CO₂ pod tablicą.

Zniknęły, bo PBM-3D ich na tej tablicy nie ma: GEN FIELD, klapy chłodnic oleju (chłodnice pracują same), pompy BOOST w skrzydłach,
zapasowa przetwornica i osobny wyłącznik alkoholu. Gdy padnie pompa paliwa silnika, ratuje zawór 26-5 na HULL TANK.

Prądnice mają po 300 A, agregat 100 A, akumulator pokrywa niedobór (napięcie spada do 25,5 V), bez źródeł szyna gaśnie.
Przyrządy elektryczne pilotów działają tylko z włączonym INVERTER (30).

## Tablica zegarów PBM-3D (od 2026-12-28)

Układ według AN 01-35EE-1, rys. 16. Model od GPT, `assets/stanowiska/TABLICA_ZEG3D.glb`; węzły mają numery z rysunku.
Odtworzenie: `python3 tools/models/tablica_zeg3d.py PBM3D_ZEGARY_MECH.glb game/assets`, po `mechanik_gpt.py` i `tablica_el3d.py`.
Tarcze i tabliczki rysuje skrypt. Zakresy i kąty są w dwóch miejscach i muszą się zgadzać: `SkaleZeg` w `KokpitMechanik.cs` oraz `OKRAGLE` i `LUKOWE` w skrypcie.

| Nr | Zegar albo element | Skala | Element kabiny |
|---|---|---|---|
| 1 | temperatura głowic ×3, każda z osią L i P | 0–350 °C | – |
| 2, 17 | obrotomierze lewy i prawy: długa wskazówka setki, krótka tysiące | obrót na 1000 | – |
| 3 | ładowanie L/P | 10–75 inHg | – |
| 4, 21 | wyłączniki termometrów oleju | OFF, ON | `FE_TOL_L`, `FE_TOL_P` |
| 5, 20 | temperatura oleju L i P | 0–120 °C | – |
| 6 | BMEP (P stoi na zerze: momentomierz ma tylko lewy silnik) | 0–300 psi | – |
| 7 | pochyłomierz | – | – |
| 8, 10 | ilość oleju i przełącznik silnika | 0–80 gal | `FE_OLEJ_WYB` |
| 9 | zegar | 12 h | – |
| 11, 12 | siedem lampek niskiego poziomu paliwa i ich próba | – | `FE_TEST_PAL` |
| 13, 14 | temperatura powietrza i wyłącznik | −50…50 °C | `FE_TPOW` |
| 15, 16 | temperatura oleju agregatu i wyłącznik | 0–120 °C | `FE_TAPU` |
| 18 | synchroskop, FAST = lewy silnik szybszy | – | – |
| 19 | ciśnienie paliwa L/P | 0–25 psi | – |
| 22 | ciśnienie oleju L/P | 0–200 psi | – |
| 23 | przepływ paliwa L/P | 0–2000 lb/h | – |
| 24 | paliwomierz z pokrętłem wyboru zbiornika | 0–600 gal | `FE_PAL_ZEG` |
| 25 | ciśnienie odladzaczy | 0–20 psi | – |
| 26 i pokrętło między 3 a 19 | PANEL LIGHT, lampki pod daszkami: dolna i górna połowa | OFF–pełne | `FE_PODSW_2`, `FE_PODSW_1` |
| 27, 28 | ciśnienie oleju i głowica agregatu | 0–100 psi, 0–300 °C | – |

Zniknęły: termometr gaźnika z wyłącznikiem `FE_TGAZ` (PBM-3D go tu nie ma; oblodzenie gaźnika działa dalej), daszek ENGINE INSTRUMENTS ze świetlówką
i trzecia gałka skrzynki PANEL LIGHTS (`FE_LAMPY_C`), bo na ich miejscu stoi garb z zegarami głowic.

**Zmienione względem pliku GPT** (błędy były w naszym zleceniu, nie w modelu): falista obudowa lampek 11 i długa listwa nad nimi to klamra i kreska odnośnika
z rysunku, więc ich nie ma; przełącznik z gałką przy nr 26 i pusta płytka między 3 a 19 to dwa jednakowe pokrętła PANEL LIGHT; 10, 14 i 16 chodzą na boki;
zegary głowic mają po dwie osie; obrotomierze mają krótką wskazówkę tysięcy.

**Zgadnięte:**
- dwie wskazówki L/P w zegarach 3, 6, 19 i 23 (instrukcja potwierdza podwójny wskaźnik tylko dla ciśnienia oleju, 22);
- zakresy zegarów 8, 13, 15, 24, 25, 27 i 28 oraz kąty skal; pozostałe odczytane z rysunku w przybliżeniu;
- treść tabliczek poza OIL TEMP. (5, 20) i AUXILIARY POWER PLANT OIL PRESS. (27), kolejność zbiorników na pokrętle 24 i na lampkach 11, kolor lampek;
- próg lampek kadłuba 50 gal (skrzydła 100 gal jak w alarmie); podział lampek na dwa pokrętła; głębokość garbu;
- `BOMB BAY` na pokrętle i lampkach nic nie pokazuje poza próbą, bo tych zbiorników w grze nie ma.

## Kontrolki przy wskaźnikach (ułatwienie gry, od 2026-12-23)

Instrukcja AN 01-35ED-1 wymienia u mechanika tylko lampki FUEL TRANSFER, POWER-ON i niskiego poziomu paliwa (tablica zegarów 11).
Mrugające kontrolki przy pozostałych zegarach to dodatek gry po uwagach z testu we czwórkę; zgaszonych nie widać, wyłącza się je
w Ustawieniach. Miejsca: `src/Gra/KokpitKontrolki.cs`.

## Żółte i czerwone strefy na tarczach (od 2026-12-23)

Namalowane na stałe (`src/Gra/KokpitStrefy.cs`). Granice są wspólne ze światełkami i zawieszkami: `Granice` w `src/Sim/Alarmy.cs`.

| Zegar | Żółta | Czerwona | Skąd |
|---|---|---|---|
| Głowice (1) | 218–235 °C (start 235–248) | > 235 °C (start > 248) | AN 01-35EE-1: ciągle do 218, godzina do 235, start do 248 |
| Ciśn. oleju (22) | 25–45 i > 100 psi | < 25 psi | AN: norma 75–90; 25 i 100 z symulacji; 45 dobrane |
| Ładowanie (3) | 50–52 inHg | > 52 inHg | AN: start 49; 52 = detonacja w grze; 50 dobrane |
| Temp. oleju (5, 20) | < 30 i 85–102 °C | > 102 °C | AN: praca 70–85, najwyżej 102, od 30 wolno dać moc |
| Obroty (2, 17, pod krótką wskazówką) | 2880–2950 | > 2950 | AN: start 2800; 2950 z symulacji; 2880 dobrane |
| Ciśn. paliwa (19) | 10–13 psi | < 10 psi | AN: norma 17; 10 z symulacji; 13 dobrane |
| Ciśn. oleju agregatu (27) | brak | < 20 psi | lista rozruchu w grze |
| Woltomierz (23) | 18–26 V | < 18 V | AN: norma 28,5; 18 z symulacji; 26 dobrane |

Bez światełka i zawieszki, sama strefa: zimny olej (< 30 °C), za gęsty olej (> 100 psi, jest meldunek), agregat.
Bez stref, bo nie ma granic ani w instrukcji, ani w grze: temp. powietrza, BMEP, przepływ i poziom paliwa, temperatury agregatu, amperomierze.

## Założenia gry

- Kierunki ruchu dźwigni u sufitu (przepustnice, obroty mechanika) przyjęte: do przodu = więcej.
- Brak zbiornika w komorze bombowej (BOMB BAY TANK = brak paliwa).
- Założenia tablicy elektrycznej: sekcja „Tablica elektryczna PBM-3D”.

## Zadania w locie (pre-alfa, poprawki z katalogu awarii)

- **Wyciek paliwa**: cieknie jeden zbiornik kadłubowy (najpełniejszy), ok. 80 gal/h ponad zużycie (wcześniej przez błąd ok. 1190 gal/h).
  Meldunek mówi, który. Po trafieniu cieknie ten zbiornik, w którym jest dziura (małe dziury same się zasklepiają). Mechanik ratuje paliwo, zasilając silniki z cieknącego zbiornika (HULL TANK + FORWARD/CENTER/AFT).
- **Przetwornica** (nowa losowa awaria): przestaje dawać prąd zmienny, kompasy i przyrządy elektryczne stoją.
  INVERTER (`FE_INWERTER`, 30) na OFF na 10 s i znów ON przywraca prąd (zapasowej PBM-3D na tej tablicy nie ma).
- **Zgaśnięcie silnika**: meldunek z przyczyną (zapłon, brak paliwa, IDLE CUT-OFF, ciśnienie paliwa).
- **Nadobroty**: powyżej 3100 obr/min silnik się zużywa (przy 3300 obr/min ok. 3 min do zatarcia).
- **F8** naprawia też zerwaną antenę wleczoną.

## Elementy ożywione w PR „pełna funkcjonalność panelu mechanika”

Kod: `src/Sim/KabinaObwody.cs`, `src/Sim/SystemyMechanikObwody.cs`.

- **Wyłączniki obwodów (22)**. Wyłączony albo wybity obwód odcina zasilanie: przełącznik za nim zostaje w swoim położeniu,
  ale nie działa (`StanKabiny.Wl`). Lista: sekcja „Tablica elektryczna PBM-3D”.
- **Wybijanie**: w locie co ok. 15–30 min losowy włączony obwód wyskakuje (meldunek z numerem), rozrusznik trzymany
  ponad 40 s wybija L1. Wciśnięty przed upływem ok. 20 s wyskakuje znowu (bimetal). Mechanik komputerowy wciska po 25 s.
- **Rozrzedzanie oleju (4)** (trzymać, obwód L2, ciśnienie paliwa): paliwo do oleju, ok. 1,5 min = mocno rozrzedzony.
  Rozrzedzony olej obniża ciśnienie oleju (poniżej 25 psi silnik się zużywa), paliwo odparowuje po rozgrzaniu (>50 °C).
  Zimny olej (<45 °C) daje wyższe ciśnienie; >100 psi — meldunek, by rozgrzać albo krótko rozrzedzić (AN sekcja V).
- **Nagrzewnica dziobowa**: zawór 26-1 + MAIN BUS 6, zapłon ok. 25 s, benzyna ze zbiornika skrzydła P ok. 1,5 gal/h.
  Gdy wymiennik się przegrzeje, wyłącznik termiczny ją gasi (reset: MAIN BUS 6 OFF/ON), w 8 %
  przypadków pożar przy stanowisku radia. Temperatura kabiny: OAT +7 °C (bez wentylacji) / +3 °C, z nagrzewnicą do +28 °C.
  Poniżej 5 °C meldunki „marzniemy” (gniazdo UTILITY 16 = kombinezony grzewcze je wyłącza), powyżej 33 °C bez wentylacji — duszno.
- **Oświetlenie przedziałów**: obwód U7, FLOODLIGHT (20): FULL / DIM / RED (nocne) / OFF. Bez prądu słabe światło dzienne.
- **Kuchenka** (MAIN BUS 4, do 22 A na palnik): gotuje się ręcznie w kuchni, patrz [KUCHNIA.md](KUCHNIA.md). **Gniazdo UTILITY (16)**: 15 A, kombinezony grzewcze.
- **26-6 DEFUEL HULL TANKS**: pompy przetłaczające zrzucają wybrany zbiornik kadłubowy za burtę (20 gal/min na pompę).
  **26-5 DRAIN WING TANK**: pompa przepompowuje swoje skrzydło do wybranego zbiornika kadłubowego, silnik nie ma paliwa.
- **Manometr odladzaczy (tablica zegarów 25)**: ok. 8 psi pulsująco przy włączonych odladzaczach skrzydeł i pracującym silniku.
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
- Poniższe tarcze (układ PBM-5) zastąpiła 2026-12-28 tablica zegarów PBM-3D; skrypt nadal je rysuje, a `tablica_zeg3d.py` wycina.
- Tarcze rysuje `tarcze()` w tym skrypcie. Skale odpowiadały wtedy grze.

| Zegar | u GPT | w grze i na nowej tarczy |
|---|---|---|
| ładowanie | 10–70 | 10–75 in. Hg |
| ciśnienie oleju | 0–120 | 0–150 psi |
| ciśnienie paliwa | 0–30 | 0–25 psi |
| obroty | 0–40 | 0–35 × 100 |
| temperatura oleju (2 silniki, APU) | 0–100 | 0–120 °C |
| temperatura powietrza | −40…40 | −50…50 °C |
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
  Potrzebny prąd na szynie i obwód U3. Po zmroku mechanik komputerowy ustawia je na połowę. W AN tej skrzynki nie ma; przydział gałek, jasność i pobór (25 W) zgadnięte.
- Farby `KP_*` nie mają w pliku tekstur: `Kokpit.FarbyKokpitu()` podstawia materiały z `KOKPIT_1_0.glb`; skóra fotela ma własny kolor i te same mapy.
- Pominięte z modelu GPT: druga lampa z kloszem (świeci `LAMPA_FE`), skrzynka przy burcie w miejscu `GASNICA_2`, puste białe tabliczki na drzwiczkach.
- `GASNICA_2` wisi 6 cm dalej od burty niż przed 2026-12-25 (x 1,055), przed wiązką przewodów.
- Kreski zamiast tekstu zostały na białej karcie tablicy paliwa; tarcze zaworów paliwa nie mają nazw położeń.
- Zgadnięte (GPT, bez źródła): ciemne tablice (AN rys. 27–28 pokazuje jasne, ale dla PBM-5), przebieg przewodów, tabliczki na drzwiczkach i daszkach, wzór maty, barwa skóry.
