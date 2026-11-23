# BoundedByTheAir

Kooperacyjny symulator załogi bombowca **Boeing B-17G Flying Fortress**
(8. Armia Powietrzna USAAF, 1944) w Godot 4. Gracze (1–10) są fizycznie
obecni w kadłubie, obsadzają stanowiska i komunikują się przez interkom.

Architektura: [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md).

## Stan: M0 — szkielet projektu

| Etap | Zakres | Stan |
| --- | --- | --- |
| M0 | szkielet, testy headless, CI, architektura | ✅ |
| M1 | FDM na prostym modelu, ISA, floating origin, postać w kadłubie z przeciążeniami | następny |
| M2 | pełny FDM B-17G, silniki, turbo, kokpit, walidacja historyczna | |
| M3 | co-op | |
| M4 | zniszczenia, balistyka, ogień, ranni | |
| M5 | wszystkie stanowiska i systemy | |
| M6 | formacja AI, myśliwce, eskorta, flak | |
| M7 | świat, pogoda, pełna misja | |
| M8 | kampania, optymalizacja, VOIP | |

M0 zawiera: `project.godot` (Forward+, Jolt, 120 Hz, interpolacja fizyki,
brak typu = błąd), rdzeń (`SimClock`, `DVec3`, `Units`), model atmosfery
ISA, schemat danych samolotu z walidacją i dane ogólne B-17G, scenę
startową z szarą bryłą samolotu oraz 19 testów headless.

## Uruchomienie

1. Zainstaluj Godot w wersji z pliku `.godot-version` (obecnie **4.7.2-stable**).
2. Otwórz katalog repozytorium w edytorze Godota (Import → `project.godot`).
3. F5 uruchamia scenę startową: szara bryła B-17 nad płaszczyzną i licznik
   zegara symulacji (powinien pokazywać 120 Hz i rosnący czas).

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
sim/        czysta symulacja (bez sceny) — od M1 FDM, silniki, systemy
data/       schematy danych i dane samolotów (.tres)
nodes/      węzły wpinające sim/ w scenę (od M1)
net/        sieć (od M3)
scenes/     sceny gry
assets/     modele, tekstury, dźwięk
tests/      unit/, invariants/, smoke/ (+ validation/, perf/ od M1–M2)
tools/      skrypty (testy, narzędzia danych)
docs/       dokumentacja
```

## Znane ograniczenia M0

- Brak modelu lotu, postaci i sieci — to zakres M1–M3.
- `Atmosphere` (wiatr, turbulencja, ślad) — M1; w M0 tylko ISA.
- Dane B-17G to wielkości ogólne z powszechnie cytowanych źródeł,
  oznaczone `HIST-TODO` do potwierdzenia w instrukcji pilota przed M2.
- gdUnit4 6.2.3 oficjalnie deklaruje wsparcie do Godota 4.6.2; na 4.7.2
  wszystkie testy przechodzą, ale przy problemach to pierwszy podejrzany.
