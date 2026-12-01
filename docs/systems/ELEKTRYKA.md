# Instalacja elektryczna 24 V B-17F

> Plik generowany przez `tools/gen_systems_docs.py` z tych samych danych co symulacja
> (`tools/gen_systems_data.py`). Nie edytuj ręcznie. Liczby to `HIST-TODO` wg AN 01-20EF-1.

## Schemat

Żółte: źródła prądu. Niebieskie: szyny (miejsca, gdzie łączą się kable). Szare: odbiorniki.
Podwójna linia to kabel między szynami; kabel ma opór, więc długi przewód do ogona daje
spadek napięcia przy dużym prądzie, a jego przecięcie odcina wszystko za nim.

```mermaid
flowchart LR
  classDef src fill:#fde68a,stroke:#b45309,color:#111
  classDef bus fill:#bfdbfe,stroke:#1d4ed8,color:#111,stroke-width:2px
  classDef load fill:#e5e7eb,stroke:#374151,color:#111
  main[["Szyna główna<br/>(skrzynka za pilotami)"]]:::bus
  bat_L[["Szyna akumulatora L"]]:::bus
  bat_R[["Szyna akumulatora P"]]:::bus
  radio[["Szyna radiowa<br/>(przedział radiooperatora)"]]:::bus
  aft[["Szyna tylna<br/>(kadłub, wieżyczka kulowa)"]]:::bus
  nacelle_1[["Gondola 1"]]:::bus
  nacelle_2[["Gondola 2"]]:::bus
  nacelle_3[["Gondola 3"]]:::bus
  nacelle_4[["Gondola 4"]]:::bus
  gen_1(["Prądnica 1<br/>200 A, 28.5 V"]):::src
  gen_1 -- "regulator + przekaźnik zwrotny" --> nacelle_1
  gen_2(["Prądnica 2<br/>200 A, 28.5 V"]):::src
  gen_2 -- "regulator + przekaźnik zwrotny" --> nacelle_2
  gen_3(["Prądnica 3<br/>200 A, 28.5 V"]):::src
  gen_3 -- "regulator + przekaźnik zwrotny" --> nacelle_3
  gen_4(["Prądnica 4<br/>200 A, 28.5 V"]):::src
  gen_4 -- "regulator + przekaźnik zwrotny" --> nacelle_4
  battery_L(["Akumulator lewy<br/>24 V, 34 Ah"]):::src
  battery_L -- "wyłącznik" --> bat_L
  battery_R(["Akumulator prawy<br/>24 V, 34 Ah"]):::src
  battery_R -- "wyłącznik" --> bat_R
  apu(["APU (agregat)<br/>100 A"]):::src
  apu -- "wyłącznik" --> radio
  nacelle_1 == "kabel" === main
  nacelle_2 == "kabel" === main
  nacelle_3 == "kabel" === main
  nacelle_4 == "kabel" === main
  bat_L == "kabel" === main
  bat_R == "kabel" === main
  main == "kabel, wyłącznik 250 A" === radio
  radio == "kabel, wyłącznik 200 A" === aft
  L0["Rozruszniki inercyjne 1-4<br/><small>bezpiecznik 200 A</small>"]:::load
  main --> L0
  L1["Pompy chorągiewkowania 1-4<br/><small>bezpiecznik 150 A</small>"]:::load
  main --> L1
  L2["Pompy pomocnicze paliwa (booster) 1-4<br/><small>bezpiecznik 20 A</small>"]:::load
  main --> L2
  L3["Napędy zaworów odcinających paliwo 1-4<br/><small>40 W, bezpiecznik 5 A</small>"]:::load
  main --> L3
  L4["hyd_pump<br/><small>bezpiecznik 60 A</small>"]:::load
  main --> L4
  L5["Pompa przelewu paliwa<br/><small>bezpiecznik 25 A</small>"]:::load
  main --> L5
  L6["Silnik podwozia<br/><small>bezpiecznik 200 A</small>"]:::load
  main --> L6
  L7["Silnik klap<br/><small>bezpiecznik 120 A</small>"]:::load
  main --> L7
  L8["Silnik drzwi bomb<br/><small>bezpiecznik 100 A</small>"]:::load
  main --> L8
  L9["Wieżyczka górna<br/><small>wyłącznik 60 A</small>"]:::load
  main --> L9
  L10["Wieżyczka kulowa<br/><small>wyłącznik 60 A</small>"]:::load
  aft --> L10
  L11["Przetwornica główna (AC 400 Hz)<br/><small>350 W, bezpiecznik 25 A</small>"]:::load
  main --> L11
  L12["Przetwornica zapasowa<br/><small>350 W, bezpiecznik 25 A</small>"]:::load
  main --> L12
  L13["Grzanie rurki Pitota<br/><small>220 W, bezpiecznik 15 A</small>"]:::load
  main --> L13
  L14["Oświetlenie przyrządów<br/><small>60 W, bezpiecznik 10 A</small>"]:::load
  main --> L14
  L15["Reflektory lądowania<br/><small>1200 W, bezpiecznik 60 A</small>"]:::load
  main --> L15
  L16["Radio dowodzenia<br/><small>250 W, bezpiecznik 20 A</small>"]:::load
  main --> L16
  L17["Radiokompas<br/><small>120 W, bezpiecznik 15 A</small>"]:::load
  main --> L17
  L18["command_tx<br/><small>200 W, bezpiecznik 20 A</small>"]:::load
  radio --> L18
  L19["iff<br/><small>80 W, bezpiecznik 10 A</small>"]:::load
  radio --> L19
  L20["Interkom<br/><small>60 W, bezpiecznik 10 A</small>"]:::load
  radio --> L20
  L21["Nadajnik łącznikowy<br/><small>500 W, bezpiecznik 40 A</small>"]:::load
  radio --> L21
  L22["Odbiornik łącznikowy<br/><small>60 W, bezpiecznik 10 A</small>"]:::load
  radio --> L22
  L23["Kombinezony grzewcze<br/><small>pilot, drugi pilot, bombardier, nawigator, mechanik</small>"]:::load
  main --> L23
  L24["Kombinezony grzewcze<br/><small>radiooperator</small>"]:::load
  radio --> L24
  L25["Kombinezony grzewcze<br/><small>strzelec kulowy, strzelec burtowy L, strzelec burtowy P, strzelec ogonowy</small>"]:::load
  aft --> L25
```

## Jak to działa

1. **Prądnice** w gondolach dają prąd dopiero od ok. 1400 obr/min silnika. Każda ma regulator
   napięcia (utrzymuje 28,5 V) i przekaźnik zwrotny: łączy prądnicę z szyną, gdy jej napięcie
   jest wyższe niż szyny, i rozłącza, gdy prąd zaczyna płynąć wstecz (stojący silnik).
2. **Akumulatory** trzymają szynę, gdy silniki stoją, i dają prąd do rozruchu. Mają pojemność
   w Ah, na mrozie słabną, a ładowane przyjmują coraz mniej prądu, im są pełniejsze.
3. **Szyna główna** zbiera wszystko. Symulacja co krok liczy napięcia wszystkich szyn naraz
   (prawa Kirchhoffa), więc napięcie spada, gdy włączysz duży odbiornik, a prądnice same
   dzielą się obciążeniem.
4. **Odbiorniki**: silniki (rozruszniki, podwozie, klapy, pompy) pobierają duży prąd przy
   ruszaniu i mniejszy, gdy się rozkręcą; radia i przetwornice pobierają stałą moc i wyłączają
   się, gdy napięcie spadnie poniżej ok. 20 V; grzałki i światła to zwykłe oporniki.
5. **Bezpieczniki i wyłączniki** nagrzewają się od prądu ponad znamionowy (I²t). Bezpiecznik
   się przepala i trzeba go wymienić; wyłącznik można włączyć ponownie.

## Co się dzieje przy uszkodzeniach

| Usterka | Skutek w symulacji |
|---|---|
| Przecięty kabel do radia (komora bombowa) | szyna radiowa i tylna bez prądu: interkom, radio, wieżyczka kulowa, kombinezony z tyłu |
| Zwarcie odbiornika | duży prąd, bezpiecznik przepala się po chwili; do tego czasu napięcie szyny spada |
| Zwarcie szyny | prądnice dają prąd maksymalny, napięcie bliskie zera, wszystko na szynie gaśnie |
| Prądnica stoi (silnik zgaszony, chorągiewka) | przekaźnik zwrotny ją odłącza, pozostałe przejmują obciążenie |
| Wszystkie prądnice stoją | akumulatory tracą ok. 7% na minutę przy pełnym obciążeniu, po kilkunastu minutach napięcie < 20 V i radia gasną |
| Zatarty silnik elektryczny (np. podwozia) | stoi, pobiera prąd rozruchowy, aż przepali bezpiecznik |

## Źródła

| Element | Rodzaj | Szyna | Dane | Przełącznik |
|---|---|---|---|---|
| `gen_1` | prądnica | nacelle_1 | 200 A, pełne napięcie od 1400 obr/min | `elec/gen_1` |
| `gen_2` | prądnica | nacelle_2 | 200 A, pełne napięcie od 1400 obr/min | `elec/gen_2` |
| `gen_3` | prądnica | nacelle_3 | 200 A, pełne napięcie od 1400 obr/min | `elec/gen_3` |
| `gen_4` | prądnica | nacelle_4 | 200 A, pełne napięcie od 1400 obr/min | `elec/gen_4` |
| `battery_L` | akumulator | bat_L | 34 Ah, 25.6 V | `elec/battery_L` |
| `battery_R` | akumulator | bat_R | 34 Ah, 25.6 V | `elec/battery_R` |
| `apu` | zewnętrzne / APU | radio | 100 A | `elec/apu` |

## Odbiorniki

| Element | Szyna | Rodzaj | Dane | Zabezpieczenie | Przełącznik |
|---|---|---|---|---|---|
| `starter_1` | main | silnik | rozruch 350 A, praca 90 A, rozpęd 6.0 s | bezpiecznik 200 A | `starter/0/energize` |
| `feather_pump_1` | main | silnik | rozruch 250 A, praca 80 A, rozpęd 0.4 s | bezpiecznik 150 A | `prop/feather_0` |
| `booster_1` | main | silnik | rozruch 40 A, praca 10 A, rozpęd 0.5 s | bezpiecznik 20 A | `fuel/booster_1` |
| `fuel_shutoff_1` | main | rezystancyjny | 40 W | bezpiecznik 5 A | `zawsze` |
| `starter_2` | main | silnik | rozruch 350 A, praca 90 A, rozpęd 6.0 s | bezpiecznik 200 A | `starter/1/energize` |
| `feather_pump_2` | main | silnik | rozruch 250 A, praca 80 A, rozpęd 0.4 s | bezpiecznik 150 A | `prop/feather_1` |
| `booster_2` | main | silnik | rozruch 40 A, praca 10 A, rozpęd 0.5 s | bezpiecznik 20 A | `fuel/booster_2` |
| `fuel_shutoff_2` | main | rezystancyjny | 40 W | bezpiecznik 5 A | `zawsze` |
| `starter_3` | main | silnik | rozruch 350 A, praca 90 A, rozpęd 6.0 s | bezpiecznik 200 A | `starter/2/energize` |
| `feather_pump_3` | main | silnik | rozruch 250 A, praca 80 A, rozpęd 0.4 s | bezpiecznik 150 A | `prop/feather_2` |
| `booster_3` | main | silnik | rozruch 40 A, praca 10 A, rozpęd 0.5 s | bezpiecznik 20 A | `fuel/booster_3` |
| `fuel_shutoff_3` | main | rezystancyjny | 40 W | bezpiecznik 5 A | `zawsze` |
| `starter_4` | main | silnik | rozruch 350 A, praca 90 A, rozpęd 6.0 s | bezpiecznik 200 A | `starter/3/energize` |
| `feather_pump_4` | main | silnik | rozruch 250 A, praca 80 A, rozpęd 0.4 s | bezpiecznik 150 A | `prop/feather_3` |
| `booster_4` | main | silnik | rozruch 40 A, praca 10 A, rozpęd 0.5 s | bezpiecznik 20 A | `fuel/booster_4` |
| `fuel_shutoff_4` | main | rezystancyjny | 40 W | bezpiecznik 5 A | `zawsze` |
| `hyd_pump` | main | silnik | rozruch 120 A, praca 35 A, rozpęd 0.6 s | bezpiecznik 60 A | `hyd/pump_run` |
| `fuel_transfer_pump` | main | silnik | rozruch 60 A, praca 15 A, rozpęd 0.5 s | bezpiecznik 25 A | `fuel/transfer_pump` |
| `gear_motor` | main | silnik | rozruch 400 A, praca 110 A, rozpęd 1.0 s | bezpiecznik 200 A | `gear/motor` |
| `flap_motor` | main | silnik | rozruch 250 A, praca 70 A, rozpęd 0.8 s | bezpiecznik 120 A | `flaps/motor` |
| `bomb_door_motor` | main | silnik | rozruch 200 A, praca 50 A, rozpęd 0.8 s | bezpiecznik 100 A | `bombbay/door_motor` |
| `top_turret` | main | silnik | rozruch 120 A, praca 35 A, rozpęd 0.6 s | wyłącznik 60 A | `turret/top_power` |
| `ball_turret` | aft | silnik | rozruch 120 A, praca 35 A, rozpęd 0.6 s | wyłącznik 60 A | `turret/ball_power` |
| `inverter_main` | main | stała moc (odpada przy niskim napięciu) | 350 W | bezpiecznik 25 A | `elec/inverter_main` |
| `inverter_spare` | main | stała moc (odpada przy niskim napięciu) | 350 W | bezpiecznik 25 A | `elec/inverter_spare` |
| `pitot_heat` | main | rezystancyjny | 220 W | bezpiecznik 15 A | `elec/pitot_heat` |
| `instrument_lights` | main | rezystancyjny | 60 W | bezpiecznik 10 A | `elec/panel_lights` |
| `landing_lights` | main | rezystancyjny | 1200 W | bezpiecznik 60 A | `elec/landing_lights` |
| `command_radio` | main | stała moc (odpada przy niskim napięciu) | 250 W | bezpiecznik 20 A | `radio/command` |
| `radio_compass` | main | stała moc (odpada przy niskim napięciu) | 120 W | bezpiecznik 15 A | `radio/compass` |
| `command_tx` | radio | stała moc (odpada przy niskim napięciu) | 200 W | bezpiecznik 20 A | `radio/command_tx` |
| `iff` | radio | stała moc (odpada przy niskim napięciu) | 80 W | bezpiecznik 10 A | `radio/iff` |
| `interphone` | radio | stała moc (odpada przy niskim napięciu) | 60 W | bezpiecznik 10 A | `radio/interphone` |
| `liaison_tx` | radio | stała moc (odpada przy niskim napięciu) | 500 W | bezpiecznik 40 A | `radio/liaison_tx` |
| `liaison_rx` | radio | stała moc (odpada przy niskim napięciu) | 60 W | bezpiecznik 10 A | `radio/liaison_rx` |
| `suit_pilot` | main | rezystancyjny | 250 W | bezpiecznik 15 A | `suit/pilot` |
| `suit_copilot` | main | rezystancyjny | 250 W | bezpiecznik 15 A | `suit/copilot` |
| `suit_bombardier` | main | rezystancyjny | 250 W | bezpiecznik 15 A | `suit/bombardier` |
| `suit_navigator` | main | rezystancyjny | 250 W | bezpiecznik 15 A | `suit/navigator` |
| `suit_engineer` | main | rezystancyjny | 250 W | bezpiecznik 15 A | `suit/engineer` |
| `suit_radio` | radio | rezystancyjny | 250 W | bezpiecznik 15 A | `suit/radio` |
| `suit_ball` | aft | rezystancyjny | 250 W | bezpiecznik 15 A | `suit/ball` |
| `suit_waist_L` | aft | rezystancyjny | 250 W | bezpiecznik 15 A | `suit/waist_L` |
| `suit_waist_R` | aft | rezystancyjny | 250 W | bezpiecznik 15 A | `suit/waist_R` |
| `suit_tail` | aft | rezystancyjny | 250 W | bezpiecznik 15 A | `suit/tail` |
