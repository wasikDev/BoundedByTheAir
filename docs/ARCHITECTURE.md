# Architektura — BoundedByTheAir (symulator załogi B-17G)

Status: zaakceptowana 2026-11-23. Żywa wersja z komentarzami:
https://claude.ai/artifact/1rVLwPAcnusA4JL9vivKuu — ten plik jest jej
skrótem w repozytorium; przy rozbieżności aktualizujemy oba.

## Kluczowe decyzje

| Decyzja | Wybór | Dlaczego |
| --- | --- | --- |
| Silnik | Godot 4.7.2-stable (`.godot-version`), Forward+, Jolt | Wbudowany Jolt, wersja przypięta lokalnie i w CI |
| Język | GDScript, pełne typowanie (`untyped_declaration` = błąd) | Jeden język; `core/` i `sim/` bez zależności od scen, gotowe do portu na C#/GDExtension |
| Krok symulacji | Model lotu 120 Hz (2 pod-kroki w kroku fizyki 60 Hz), wbudowana interpolacja fizyki | `max_physics_steps_per_frame = 4` (bez spirali klatek) |
| Integrator | Własny (semi-implicit Euler, RK4 jako przełącznik); samolot nie jest `RigidBody3D` | Pełna kontrola sił, deterministyczne testy headless |
| Duży świat | Floating origin + `DVec3` (64-bit) dla pozycji w świecie | Działa na standardowym silniku i szablonach eksportu |
| Postacie | Osobna przestrzeń fizyki kadłuba + grawitacja efektywna z FDM | Stabilne chodzenie, przeciążenia jako pseudo-siły |
| Dane | Typowane Resource'y `.tres` (`SimData.validate()`), import/eksport JSON | Nowy samolot = nowy katalog w `data/aircraft/` |
| Testy | gdUnit4 headless, JUnit XML | `tools/run_tests.sh`, GitHub Actions |
| Sieć | High-level multiplayer, ENet, host-authoritative, transport za interfejsem | Steam później bez zmian w grze |

## Warstwy i reguła zależności

```
core/    SimClock, DVec3, Units          — czyste, bez sceny
sim/     FDM, ISA, silniki, systemy, ...  — czyste, bez sceny
data/    schematy (SimData) + dane samolotów
nodes/   cienkie węzły wpinające sim/ w krok 120 Hz
net/     transport, replikacja, snapshoty
scenes/  sceny gry, wnętrze, UI
```

`core/` i `sim/` nie odwołują się do `nodes/`, `scenes/`, `net/` ani do
API drzewa scen — pilnuje tego `tests/invariants/test_architecture_rules.gd`.

## Drzewo scen (docelowe)

```
Mission
├─ WorldOrigin            # floating origin
│  ├─ Terrain / Weather / Clouds / FlakBatteries
│  ├─ Formation → Aircraft × N (LOD symulacji)
│  ├─ Fighters
│  └─ Projectiles         # pule, bez węzła na pocisk
├─ MissionDirector
└─ NetReplicator

Aircraft
├─ FlightModel (AeroSurfaces, Engines ×4, GroundContact)
├─ MassModel
├─ Systems (Electrical, Hydraulic, Fuel, Oxygen, Thermal, Intercom, Radio,
│           Autopilot, Bombsight, BombBay, Turrets)
├─ DamageModel
├─ Crew                   # 10 stanowisk, gracz/AI
├─ HullSpace              # osobna przestrzeń fizyki wnętrza
│  ├─ InteriorCollision
│  └─ CrewMember × 10
└─ Visual                 # tylko czyta stan; host headless działa bez niej
```

Kolejność kroku 120 Hz: wejście → systemy (elektryka, paliwo, silniki) →
FDM → kontakt z ziemią → postacie w kadłubie → balistyka i zniszczenia.
Wolne systemy (tlen, temperatura) przez `SimClock.is_due(10)`.

## Postacie w kadłubie

Postać jest `CharacterBody3D` w przestrzeni kadłuba; zamiast stałej
grawitacji dostaje efektywne przyspieszenie w swoim punkcie **r**:

    g_eff = Rᵀg − a_cg − α×r − ω×(ω×r) − 2ω×v

Składowa równoległa do podłogi większa niż tarcie (μ ≈ 0,5, wyżej przy
trzymaniu uchwytu) → potknięcie, potem upadek. Ujemne g odrywa od podłogi.
Pozycje postaci zasilają `MassModel`.

**Stanowiska (decyzja 2026-11-23):** gracz może w każdej chwili wstać ze
stanowiska, przejść przez samolot i zająć inne wolne (albo zastąpić AI).
Liczba strzelców burtowych (1 albo 2) to ustawienie lobby/misji, domyślnie 2.

## Sieć

- Klient → host: wejście stanowiska, `switch_intent(id, value, seq)`, ruch postaci.
- Host → klient: snapshoty (interpolacja ~100 ms wstecz, ekstrapolacja ≤ 250 ms),
  niezawodne zdarzenia i delty systemów.
- Predykcja: ruch własnej postaci i przełącznik w dłoni; host potwierdza `seq` lub cofa.
- Strzelanie: smugacze lokalnie od razu, host z lag compensation (≤ 200 ms)
  rozstrzyga trafienia; sieć przesyła serie `burst(gun_id, t0, t1, seed, aim)`.
- Budżet wstępny: ~87 kbit/s na klienta (cel < 96) — do zmierzenia w M3/M6.

## LOD symulacji

| Poziom | Kto | Model | Hz |
| --- | --- | --- | --- |
| L0 | samolot graczy, trafione/płonące, < 300 m od graczy | pełny FDM i systemy | 120 |
| L1 | formacja, myśliwce w walce | punkt masowy + obwiednia osiągów | 30 |
| L2 | tło | ruch po trasie | 2 |

Maks. 4 samoloty jednocześnie w L0. Przejście L1 → L0 przez trim solver.

## Testy

1. Jednostkowe (`tests/unit`) — każdy system bez sceny.
2. Niezmienniki (`tests/invariants`) — reguły architektury, energia, symetria, determinizm.
3. Walidacja historyczna (`tests/validation`, od M2) — profile lotu vs `validation/targets.tres`.
4. Wydajność (`tests/perf`, od M1).
5. Smoke (`tests/smoke`) — sceny ładują się i działają headless.

Wartości historyczne niepewne oznaczamy `HIST-TODO` w kodzie i w polu
`hist_todo` danych; test danych wypisuje je w logu.

## Stan po M1 (2026-11-23)

- Konwencja osi samolotu = osie Godota: X w prawo, Y w górę, -Z do przodu.
  Dodatni moment wokół +X = nos w górę, wokół -Z = przechylenie w prawo.
- `FlightModel` (czysta klasa) + `AircraftNode` (węzeł, priorytet fizyki -100,
  żeby załoga liczyła g_eff z bieżącego kroku).
- Panele: `SurfaceData` + `AirfoilData` (dwie gałęzie: przylegająca i oderwana,
  histereza `stall_alpha_deg` / `reattach_alpha_deg`, opóźnienie w długościach
  cięciwy). Opór indukowany per panel z AR i e.
- Turbulencja: proces Gaussa-Markowa 1. rzędu z długościami skali Drydena
  zamiast pełnych transmitancji (ta sama częstotliwość załamania widma V/L,
  deterministyczna, tania); gradient pionowy między skrzydłami.
- HullSpace: `PhysicsServer3D.space_create()`; węzeł `top_level`, ciała
  przenoszone do przestrzeni przez `body_set_space`. Grafika wnętrza jest
  osobno pod samolotem, budowana z tych samych prostopadłościanów
  (`InteriorData`) co kolizje.
- Kamera: `top_level`, bez interpolacji; co klatkę = interpolowana
  transformacja samolotu × oko postaci w układzie kadłuba.
- Wydajność (CI, llvmpipe/CPU chmury): 4 samoloty w pełnym FDM ≈ 1,1 ms na
  klatkę 60 FPS (2 kroki po 120 Hz). Raport: `reports/perf_fdm.txt`.

## Systemy pokładowe

Plan instalacji (paliwo, olej, hydraulika, elektryka, turbo, podciśnienie,
tlen, ogień, propagacja uszkodzeń): [SYSTEMS.md](SYSTEMS.md).
