# BoundedByTheAir

Kooperacyjny symulator załogi bombowca **Boeing B-17G Flying Fortress**
(8. Armia Powietrzna USAAF, 1944) w Godot 4. Gracze (1–10) są fizycznie
obecni w kadłubie, obsadzają stanowiska i komunikują się przez interkom.

Architektura: [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md).

## Stan: M1 — model lotu i załoga w kadłubie

| Etap | Zakres | Stan |
| --- | --- | --- |
| M0 | szkielet, testy headless, CI, architektura | ✅ |
| M1 | FDM na prostym modelu, ISA, floating origin, postać w kadłubie z przeciążeniami | ✅ |
| M2 | pełny FDM B-17G, silniki, turbo, kokpit, walidacja historyczna | następny |
| M3 | co-op | |
| M4 | zniszczenia, balistyka, ogień, ranni | |
| M5 | wszystkie stanowiska i systemy | |
| M6 | formacja AI, myśliwce, eskorta, flak | |
| M7 | świat, pogoda, pełna misja | |
| M8 | kampania, optymalizacja, VOIP | |

### Co jest w M1

- **Model lotu** (`sim/fdm/`): stan 6DOF w podwójnej precyzji, krok 120 Hz,
  16 paneli strip theory (4 na każde skrzydło, usterzenie, opór kadłuba
  i gondoli). Każdy panel liczy kąt natarcia z prędkości liniowej i kątowej,
  wiatru, podmuchów i downwashu; współczynniki z tablic -180..180° z
  przeciągnięciem, **histerezą** i opóźnieniem oderwania. Asymetryczne
  przeciągnięcie daje przewrót przez skrzydło i spiralę/korkociąg, z którego
  wychodzi się poprawną techniką.
- **Atmosfera** (`sim/atmosphere/`): ISA, wiatr zależny od wysokości,
  turbulencja z długościami skali Drydena (MIL-F-8785C) i gradientem między
  skrzydłami.
- **Floating origin** (`nodes/world/world_origin.gd`): origin przeskakuje co
  2 km za samolotem graczy; tor lotu jest identyczny z przesunięciami i bez.
- **Załoga w kadłubie** (`nodes/crew/`, `sim/crew/`): osobna przestrzeń
  fizyki wnętrza, grawitacja efektywna z FDM (z członami od obrotu
  i przyspieszenia kątowego). Potknięcia, upadki, rzucanie przy ujemnym g,
  trzymanie się uchwytów.
- **Samolot testowy** (`data/aircraft/testbox/`): "prostopadłościan ze
  skrzydłami" w skali B-17, z wnętrzem (kokpit, komora bombowa z wąską
  kładką, okna burtowe). Dane generuje `tools/gen_m1_data.py`.
- Tymczasowy napęd (stała moc, bez silników) — prawdziwe R-1820 z turbo w M2.

### Co sprawdzić ręcznie (scena startowa)

1. F5. Stoisz w części burtowej; samolot leci na autopilocie na 1500 m.
   Kliknij, żeby złapać kursor myszy.
2. Przejdź do przodu (W) przez pomieszczenie radiooperatora i komorę bombową
   po wąskiej kładce do kokpitu.
3. Wciśnij **2** (zakręt 60° w prawo): przeciążenie ~2 g dociska do podłogi
   (nakładka pokazuje "pion ~2.0"), ale da się stać.
4. Wciśnij **3** (nurkowanie): przy ujemnym g postać odrywa się od podłogi
   i uderza w sufit. **4** wraca do lotu poziomego.
5. Wciśnij **T** (silna turbulencja) i stań w komorze bombowej: postać się
   chwieje i potyka; z **Shift** przy linie lub poręczy trzyma się.
6. Usiądź na fotelu pilota (**F** przy fotelu), wyłącz autopilot (**Z**)
   i leć: W/S drążek, A/D lotki, Q/E pedały, PgUp/PgDn gaz. Pełny drążek do
   siebie bez gazu = przeciągnięcie; z pełnym pedałem = przewrót przez skrzydło.
7. **F2**: widok z zewnątrz: model B-17 (`assets/models/b17g/`), śmigła kręcą się
   zależnie od przepustnicy; wnętrze jest wtedy ukryte.

## Uruchomienie

1. Zainstaluj Godot w wersji z pliku `.godot-version` (obecnie **4.7.2-stable**).
2. Otwórz katalog repozytorium w edytorze Godota (Import → `project.godot`).
3. F5 uruchamia scenę testową lotu (`scenes/flight_test/`), opisaną wyżej.

## Testy

```bash
tools/run_tests.sh                  # wszystkie testy (Linux/macOS, pobiera Godota sam)
tools/run_tests.sh res://tests/unit # wybrany katalog
GODOT_BIN=/ścieżka/do/godot tools/run_tests.sh
```

Windows: `$env:GODOT_BIN="C:\...\Godot_v4.7.2-stable_win64_console.exe"; tools\run_tests.ps1`.

Raport HTML/JUnit trafia do `reports/`. Testy uruchamia też GitHub Actions
przy każdym pushu i PR.

## Struktura

```
core/       czyste typy bazowe (bez sceny)
sim/        czysta symulacja (bez sceny): FDM, atmosfera, fizyka załogi
data/       schematy danych i dane samolotów (.tres)
nodes/      węzły wpinające sim/ w scenę: samolot, wnętrze, załoga, floating origin
net/        sieć (od M3)
scenes/     sceny gry
assets/     modele, tekstury, dźwięk
tests/      unit/, invariants/, scene/, smoke/, perf/ (+ validation/ od M2)
tools/      skrypty (testy, narzędzia danych)
docs/       dokumentacja
```

## Znane ograniczenia M1

- Brak ziemi pod kołami: start w powietrzu, bez startu i lądowania (M2).
- Napęd tymczasowy (stała moc, bez RPM, turbo, temperatur i awarii) — M2.
- Stała masa i bezwładność (MassModel w M2); płaska Ziemia.
- Brak turbulencji w śladzie innych bombowców (M6, przez `Atmosphere`).
- Postać: kapsuła bez animacji i ragdolla; upadek to stan, nie fizyka ciała.
- Sterowanie pilota z klawiatury (wychylenia narastają stopniowo) lub
  gamepada; przyrządy w kokpicie od M2 — na razie nakładka debug (F3).
- Wartości samolotu testowego to szacunki inżynierskie, nie dane B-17;
  dane B-17G (`data/aircraft/b17g/`) mają `HIST-TODO` do potwierdzenia
  w instrukcji pilota przed M2.
- Model zewnętrzny wygenerowany przez AI (image-to-3D), przygotowany przez
  `tools/import_b17_model.py` (skala do rozpiętości 31,62 m, 139 tys. trójkątów,
  śmigła wycięte jako osobne węzły). Wady: jedna zlana bryła (stery, wieżyczki,
  podwozie i klapy nie są osobne, więc się nie ruszają), brak tekstur i UV,
  wysokość +21% i długość +5% względem B-17G, w nosie wewnętrzne ścianki widoczne
  z kokpitu przez wiatrochron. Do wymiany na model docelowy (M5).
- Wnętrze samolotu testowego dopasowane do kadłuba modelu tylko w przybliżeniu
  (prostopadłościany); w nosie jest szersze niż kadłub modelu.
- Zrzuty ekranu: `tools/capture_screens.gd` (wymaga renderera, np. Xvfb).
- gdUnit4 6.2.3 oficjalnie deklaruje wsparcie do Godota 4.6.2; na 4.7.2
  wszystkie testy przechodzą, ale przy problemach to pierwszy podejrzany.
