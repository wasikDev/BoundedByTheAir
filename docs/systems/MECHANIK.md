# Mechanik pokładowy i procedury B-17F

> Plik generowany przez `tools/gen_systems_docs.py` z `procedures()` w `tools/gen_systems_data.py`
> (te same dane czyta mechanik AI `sim/crew/flight_engineer.gd`). Kolejność kroków: HIST-TODO
> wg AN 01-20EF-1.

## Pożar silnika

```mermaid
flowchart TD
  classDef io fill:#fde68a,stroke:#b45309,color:#111
  classDef st fill:#fecaca,stroke:#b91c1c,color:#111
  classDef out fill:#bbf7d0,stroke:#15803d,color:#111
  warn(["Lampka FIRE n na panelu mechanika<br/>(czujnik w gondoli)"]):::io --> s0
  s0["„Pożar silnika n!”"]
  s0 --> s1
  s1["gaz silnika: zamknij / wył."]:::st
  s1 --> s2
  s2["chorągiewka silnika: wł."]:::st
  s2 --> s3
  s3["fuel/shutoff_n = wył."]
  s3 --> s4
  s4["fuel/booster_n = wył."]
  s4 --> s5
  s5["mieszanka (odcięcie) silnika: zamknij / wył."]:::st
  s5 --> s6
  s6["zapłon silnika: zamknij / wył."]:::st
  s6 --> s7
  s7["elec/gen_n = wył."]
  s7 --> s8
  s8["czekaj 3 s"]
  s8 --> s9
  s9{"Lampka FIRE n zgasła?"}
  s9 -- "tak" --> ok(["Meldunek: zgaszony, koniec"]):::out
  s9 -- "nie" --> s10
  s10["naciśnij fire/co2_n"]:::st
  s10 --> s11
  s11["czekaj 15 s"]
  s11 --> s12
  s12{"Lampka FIRE n zgasła?"}
  s12 -- "tak" --> ok
  s12 -- "nie" --> s13
  s13["naciśnij fire/co2_n"]:::st
  s13 --> s14
  s14["czekaj 15 s"]
  s14 --> s15
  s15{"Lampka FIRE n zgasła?"}
  s15 -- "tak" --> ok
  s15 -- "nie" --> s16
  s16["„Silnik n wciąż się pali! Przygotować się do skoku”"]
  s16 --> bail(["Przygotować się do skoku"]):::st
```

Każdy krok zajmuje człowiekowi swój czas (kolumna „s” niżej), więc od lampki do pierwszej butli
mija ok. 13 s. W teście przestrzelony przewód gaźnika silnika 3: lampka po 2,5 s, mechanik
zamyka paliwo, chorągiewkuje, daje CO2 i melduje „Silnik 3 zgaszony” po ok. 30 s.
Gdy za sterami siedzi człowiek (`hands_on_engine_controls = false`), mechanik nie rusza
dźwigni silnika, tylko melduje pilotowi: „Pilot: chorągiewkować 3”.

## Co mechanik AI obserwuje

| Co | Kiedy | Procedura |
|---|---|---|
| Lampka pożaru gondoli `fire_warn/<n>` | od razu, ma pierwszeństwo przed wszystkim | `engine_fire` |
| Wysokość | powyżej 10 000 ft włącza pompy paliwa, poniżej 9 000 ft wyłącza | `boosters_on` / `boosters_off` |
| Prądnica | silnik > 1500 obr./min, a prądnica nie daje prądu przez 10 s | `generator_reset` |
| Paliwo | obchód wskaźnika co 5 min; różnica > 80 gal: przelew z najpełniejszego do najuboższego, koniec przy < 30 gal | `fuel_scan`, `fuel_transfer`, `fuel_transfer_stop` |
| Tlen | powyżej 10 000 ft co 10 min wywołuje załogę przez interkom i melduje, kto nie odpowiada (SpO2 < 80%) | `oxygen_check` |

Nieprzytomny mechanik (niedotlenienie) nic nie robi. Meldunki to zdarzenia `crew_report`
(interkom, napisy); kontrola tlenu daje też `oxygen_check` z listą stanowisk.

## Procedury (checklisty)

### `engine_fire`

| # | Krok | s |
|---|---|---|
| 1 | „Pożar silnika n!” | 1.5 |
| 2 | gaz silnika: zamknij / wył. („Gaz n zamknięty”) | 1.0 |
| 3 | chorągiewka silnika: wł. („Chorągiewkowanie n”) | 1.0 |
| 4 | fuel/shutoff_n = wył. („Zawór paliwa n zamknięty”) | 1.5 |
| 5 | fuel/booster_n = wył. | 1.0 |
| 6 | mieszanka (odcięcie) silnika: zamknij / wył. | 1.0 |
| 7 | zapłon silnika: zamknij / wył. | 1.0 |
| 8 | elec/gen_n = wył. | 1.0 |
| 9 | czekaj 3 s | 3.0 |
| 10 | jeśli fire_warn/n < 0.5: „Ogień silnika n zgasł”, koniec | 0.5 |
| 11 | naciśnij fire/co2_n („Butla CO2 na silnik n”) | 1.5 |
| 12 | czekaj 15 s | 15.0 |
| 13 | jeśli fire_warn/n < 0.5: „Silnik n zgaszony”, koniec | 0.5 |
| 14 | naciśnij fire/co2_n („Druga butla CO2 na silnik n”) | 1.5 |
| 15 | czekaj 15 s | 15.0 |
| 16 | jeśli fire_warn/n < 0.5: „Silnik n zgaszony”, koniec | 0.5 |
| 17 | „Silnik n wciąż się pali! Przygotować się do skoku” | 1.0 |

### `boosters_on`

| # | Krok | s |
|---|---|---|
| 1 | fuel/booster_1 = wł. | 0.8 |
| 2 | fuel/booster_2 = wł. | 0.8 |
| 3 | fuel/booster_3 = wł. | 0.8 |
| 4 | fuel/booster_4 = wł. | 0.8 |
| 5 | „Pompy paliwa włączone” | 1.0 |

### `boosters_off`

| # | Krok | s |
|---|---|---|
| 1 | fuel/booster_1 = wył. | 0.8 |
| 2 | fuel/booster_2 = wył. | 0.8 |
| 3 | fuel/booster_3 = wył. | 0.8 |
| 4 | fuel/booster_4 = wył. | 0.8 |
| 5 | „Pompy paliwa wyłączone” | 1.0 |

### `fuel_scan`

| # | Krok | s |
|---|---|---|
| 1 | selektor wskaźnika na 1 | 1.0 |
| 2 | czekaj 2 s | 2.0 |
| 3 | odczytaj fuel_qty_gal -> tank_1 | 0.5 |
| 4 | selektor wskaźnika na 2 | 1.0 |
| 5 | czekaj 2 s | 2.0 |
| 6 | odczytaj fuel_qty_gal -> tank_2 | 0.5 |
| 7 | selektor wskaźnika na 3 | 1.0 |
| 8 | czekaj 2 s | 2.0 |
| 9 | odczytaj fuel_qty_gal -> tank_3 | 0.5 |
| 10 | selektor wskaźnika na 4 | 1.0 |
| 11 | czekaj 2 s | 2.0 |
| 12 | odczytaj fuel_qty_gal -> tank_4 | 0.5 |

### `fuel_transfer`

| # | Krok | s |
|---|---|---|
| 1 | „Przelewam paliwo z A do B” | 1.5 |
| 2 | fuel/xfer_from_A = wł. | 1.0 |
| 3 | fuel/xfer_to_B = wł. | 1.0 |
| 4 | fuel/transfer_pump = wł. | 1.0 |

### `fuel_transfer_stop`

| # | Krok | s |
|---|---|---|
| 1 | fuel/transfer_pump = wył. | 1.0 |
| 2 | fuel/xfer_from_A = wył. | 1.0 |
| 3 | fuel/xfer_to_B = wył. | 1.0 |
| 4 | „Przelew zakończony” | 1.0 |

### `generator_reset`

| # | Krok | s |
|---|---|---|
| 1 | „Prądnica n nie ładuje” | 1.5 |
| 2 | elec/gen_n = wył. | 1.0 |
| 3 | czekaj 2 s | 2.0 |
| 4 | elec/gen_n = wł. | 1.0 |
| 5 | czekaj 5 s | 5.0 |
| 6 | jeśli amps/gen_n > 2: „Prądnica n znów ładuje”, koniec | 0.5 |
| 7 | elec/gen_n = wył. | 1.0 |
| 8 | „Prądnica n wyłączona, zostają trzy” | 1.0 |

### `oxygen_check`

| # | Krok | s |
|---|---|---|
| 1 | „Kontrola tlenu, zgłaszać się” | 1.0 |
| 2 | kontrola tlenu | 8.0 |

## Panel mechanika (górny rząd, S8)

Nad blokami zegarów silników: przyciski stałej instalacji CO2 (`fire/co2_<n>`, pod czerwoną
osłoną) i czerwone lampki pożaru gondoli (`fire_warn/<n>`). Nad blokami FUEL i SYSTEMS: pompa
przelewu (`fuel/transfer_pump`), zawory „z” (`fuel/xfer_from_<n>`) i „do” (`fuel/xfer_to_<n>`),
zawory Tokyo (`fuel/tokyo_L`, `fuel/tokyo_R`) i APU (`elec/apu`).

## Sieć

`SystemControls` liczy rewizje i zbiera zmienione klucze: host wysyła `take_changes()`, nowy
gracz dostaje `snapshot()`, klient stosuje `apply()`. Mechanik AI liczy tylko na hoście; jego
ruchy dochodzą do klientów jak każdy przełącznik.
