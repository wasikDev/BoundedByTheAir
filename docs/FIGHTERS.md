# Myśliwce wroga (M6, etap 1)

Pierwszy etap walki powietrznej: Bf 109 G-6 i Fw 190 A-6
z paczek użytkownika atakują B-17F (rój pod klawiszem 6 jest mieszany:
co drugi to Fw 190), strzelcy B-17 mogą go zestrzelić. Formacja, eskorta i misyjne
przechwycenia — kolejne etapy.

## Warstwy

| Plik | Warstwa | Co robi |
| --- | --- | --- |
| `sim/fighters/fighter_data.gd` | sim | dane typów (`bf109g6()`, `fw190a6()`): masa, skrzydło, Cd0, moc z wysokością krytyczną, g, przechylanie, uzbrojenie, strefy trafień, punkty efektów |
| `sim/fighters/fighter_flight.gd` | sim | model L1 (docs/ARCHITECTURE.md „LOD”): punkt masowy, siła nośna ograniczona CLmax i g, najpierw przechył (100°/s), potem ściągnięcie; opór Cd0 + indukowany; ciąg P·η/V |
| `sim/fighters/fighter_pilot.gd` | sim | pilot AI: SETUP → ATTACK → BREAK → EXTEND → kolejne podejście; RTB po uszkodzeniu |
| `sim/fighters/fighter_damage.gd` | sim | strefy trafień (DamageTarget) i skutki w czasie |
| `nodes/fighters/fighter_model.gd` | scena | model glTF danego typu (`SPECS`) w układzie lotu (CG w 0, oś kadłuba pozioma, podwozie schowane, śmigło na piaście) albo postojowym |
| `nodes/fighters/fighter_node.gd` | scena | myśliwiec: sim + model + GunFx + dym/pożar + dźwięk silnika + upadek/wybuch |
| `nodes/fighters/fighter_group.gd` | scena | rój atakujący jeden bombowiec: rozstawienie, rodzaje ataków, straty |
| `nodes/fighters/combat_hits.gd` | scena | hak `TracerPool.hit_test`: trafienia pocisków w myśliwce i bombowce |
| `nodes/world/field_airfield.gd` | scena | lotnisko polowe w miejscach `FIGHTERS` z mapy misji |

## Osiągi (test `tests/unit/fighters`)

| | model | historycznie (HIST-TODO) |
| --- | --- | --- |
| Vmax przy ziemi | ~523 km/h | ~520–530 km/h |
| Vmax 6,6 km | ~649 km/h | ~630–640 km/h |
| przeciążenie | ≤ 6,5 g, ≤ CLmax·q·S | — |

## Taktyka

- **Czołowy** („z dwunastej wysoko”): start 3,2 km przed bombowcem, 350 m
  wyżej; ogień od 850 m; odejście od 500 m pchnięciem pod bombowiec.
- **Od ogona**: 1,4 km za, 250 m wyżej, nadmiar prędkości ~55 m/s; ogień
  od 650 m; odejście od 180 m w dół i w bok.
- **Z boku**: 1,3 km z boku, 400 m wyżej, z wyprzedzeniem.
- Wyprzedzenie liczone w układzie strzelającego (pocisk dziedziczy jego
  prędkość) + spadek ½gt²; losowy błąd celowania pilota (~6 m).
- Unikanie zderzenia: przewidywane minięcie < 45 m w 1,6 s → odejście.

Uproszczenie L1: lufy są zgrane z torem lotu (węzły GunFx obracane o −α),
nie z osią kadłuba, żeby pilot AI nie musiał sterować kątem natarcia.

## Trafienia

`CombatHits` sprawdza każdy odcinek lotu pocisku w układzie celu
(z poprawką na ruch celu w kroku); pociski strzelającego go nie trafiają
(`owner_id` w TracerPool/GunFx). Energia z prędkości względnej.

- **B-17 → Bf 109**: strefy w `FighterDamage`; co drugi .50 to M8 API
  (zapalający). Pancerz za pilotem zatrzymuje pociski z tyłu (do ~12 kJ).
  Silnik: spadek mocy, dym, czasem pożar; chłodnice: glikol (biała smuga),
  przegrzanie i zatarcie po ~40–90 s; zbiornik: wyciek, pożar → wybuch po
  4–14 s; pilot: ranny (wycofuje się) albo zabity (spirala); skrzydło
  i usterzenie: wytrzymałość → urwanie (część modelu znika, odłamki,
  korkociąg).
- **Bf 109 → B-17**: `AirframeDamage.apply_hit(HitEvent)` — MG 151/20 jako
  pocisk minowy (HE), MG 131 jako pocisk zwykły — plus `AircraftFx.on_hit`
  (iskry, dziury, odłamki poszycia).

## Wytrzymałość B-17 na ostrzał (2026-12-01)

Cel: B-17 nie ginie w jednym przelocie. Historycznie trafiało kilka procent
pocisków wystrzelonych w szyk, a pilot Fw 190 potrzebował średnio ~20
trafień 20 mm. Przed zmianą jeden przelot Fw 190 dawał 95 trafień ze 120
pocisków (79%), a każdy pocisk 20 mm dziurawił ~20 paneli.

- **Celowanie AI** (`FighterPilot`): stały błąd podejścia `AIM_BIAS_RAD`
  (ocena odległości i wyprzedzenia) i chwianie luf `AIM_WOBBLE_RAD`
  (proces O-U, nie wchodzi do sterowania, obraca lufy w `FighterNode`).
  Seria najwyżej `MAX_BURST_S` = 2,5 s, potem odejście. Ogień od ogona
  i z boku z 450 m. Rozrzut luf: 4 mrad (MG 151/20), 3 mrad (karabiny).
- **Pocisk minowy 20 mm** (`AirframeDamage`): 8 odłamków o zasięgu 1,6 m
  (było 24 po 40 m), podmuch na dźwigarach ×1,6 (było ×3), wybuch na
  pierwszym celu innym niż poszycie (zbiornik, blok silnika) też go uszkadza.
- **Bryły**: zbiorniki ≥ 100 L jako płaskie skrzynie w profilu (były kule
  do 1,2 m), bloki silników `engine/<n>` (ubytek `engine_health`),
  paliwo w zbiorniku hamuje pocisk (12 kJ/m przy pełnym).
- **Zestrzelenie** (`BomberSurvival`): oderwane skrzydło lub usterzenie,
  3 silniki stoją, ster wysokości bez linek i klapki, pożar skrzydła lub
  gondoli o dużej intensywności przez 45 s, utrata panowania lub 1500 m.
- **Seria przelotów** (`FighterPassSim`, test
  `tests/unit/airframe/test_fighter_passes.gd`, narzędzie
  `tools/sim_fighter_passes.gd`, `RUNS=<n>`): 16 przebiegów — średnio
  7,6 przelotu do zestrzelenia (mediana 7, min 2, max 14), żaden po
  pierwszym; celność 6,3%, ~9 trafień na przelot (5 × 20 mm).
- **Załoga jako cele** (`AirframeDamage._add_crew_targets`): każda z 10
  osób (CrewOxygen stanowiska tlenu) ma tułów (kapsuła 0,17 m od bioder
  w górę) i głowę (kula 0,11 m) na stanowisku bojowym; kula — jedna kula.
  Rana 0..1 z energii (głowa ×2,2), krwotok, wstrząs od 0,6 (nieprzytomny),
  śmierć przy 1. Kamizelka M1 zatrzymuje słaby odłamek tułowia (150 J).
  Skutki: nieprzytomny mechanik nic nie robi (FlightEngineer), obaj
  piloci niezdolni = zestrzelony (`BomberSurvival`), postać osuwa się
  (`CrewFigures.Life.slump`), gracz na trafionym stanowisku dostaje tę samą
  ranę (`PlayerEquipment`), meldunek `crew_report` („waist_L ranny”).
  W serii przelotów: na zestrzelony samolot średnio ~1 ranny i ~0,8 zabity.
- **Strzelcy AI B-17** (`nodes/crew/gunner_ai.gd`, wołane z
  `CrewFigures`): na stanowiskach z postacią, których nie zajmuje gracz,
  najbliższy myśliwiec w zasięgu 1100 m i w polu ostrzału, wyprzedzenie
  z prędkości względnej i spadku, błąd celowania (stały 21 mrad, chwiejny
  17 mrad), ogień od 750 m seriami 1,6 s. Nieprzytomny lub zabity strzelec
  nie strzela. Karabiny bez postaci (`CrewFigures.GUN_CREW`): nos —
  bombardier, policzkowe — nawigator, .30 w dachu — radiooperator, o ile
  przytomni i nie gra nimi gracz (postać zostaje przy stole). Sonda
  `tools/probe_gunners.gd` (3 × Fw 190, 4 min): ok. 3–4% trafień.
- Dalej: opatrunki i apteczka. Odpadanie części płatowca — osobny temat na później.

## Lotnisko polowe

`FieldAirfield.attach_mission` stawia scenę przykładową z paczki
(`lotnisko_przykladowe.glb`, 120 × 200 m) w każdym lotnisku myśliwców
z mapy misji i dodaje szereg trzech Bf 109 i jednego Fw 190 w pozycji postojowej. Przy dwóch z nich
stoi stanowisko obsługi naziemnej z zestawu 02 (`assets/models/airfield/obsluga`:
podest mechanika, przyczepa paliwowa, stół z narzędziami, kozły, kanistry,
skrzynie; samolot i płyta ze sceny przykładowej są usuwane). Siatki
znikają powyżej 9 km od kamery. Moduły (pas, płyty, droga kołowania, łuk,
hangar, barak, sprzęt) są osobno w `assets/models/airfield/` do budowy
większych lotnisk (siatka 40 × 40 m, zasady w `CZYTAJ.txt`).

## Fw 190 A-6

`FighterData.fw190a6()`: 4 000 kg, S = 18,3 m², BMW 801 D-2 (1,12 MW do
5,8 km), 7 g, przechylanie 160°/s. Uzbrojenie: 2 × MG 17 (7,92 mm) nad
silnikiem (900 naboi), 2 × MG 151/20 w nasadach (250), 2 × MG 151/20
zewnętrzne (125). Model `assets/models/fw190a6` (zastąpił wcześniejszy A-8
z paczki R83: dwa razy więcej detali, klapy i lotki, szwy poszycia, ściany
kabiny); oś kadłuba w pozycji postojowej 13°.
Silnik gwiazdowy: brak chłodnic glikolu (tylko pierścień chłodnicy oleju
z przodu osłony), więc trafienia w silnik dają dym olejowy i pożar, nie
białą smugę. Ten sam pilot AI i ten sam model uszkodzeń co Bf 109.
HIST-TODO: krzywa mocy, pancerz osłony silnika.

## Zrzuty

`tools/capture_fighters.gd` (lavapipe + xvfb, `--fixed-fps 60`) →
`reports/screens/fighters/`.

## Dalej

- Przechwycenia w misji (myśliwce startują z lotnisk `FIGHTERS`, gdy
  bombowiec jest w zasięgu), formacja B-17 jako cele, eskorta P-47.
- Fw 190 A (drugi typ, ataki czołowe w roju), rakiety Wgr. 21.
- AI strzelców B-17 (nieobsadzone stanowiska), odliczanie zestrzeleń.
- Animowane stery i schowane podwozie w modelu (osobne siatki w glTF).
- Lot L0 (pełny FDM) dla myśliwca blisko gracza.
