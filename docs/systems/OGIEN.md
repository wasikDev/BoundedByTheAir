# Ogień i gaszenie B-17F

> Plik generowany przez `tools/gen_systems_docs.py`. Tabela stref pochodzi z tych samych danych
> co symulacja; liczby to `HIST-TODO`.

## Jak powstaje i gaśnie ogień

```mermaid
flowchart LR
  classDef io fill:#fde68a,stroke:#b45309,color:#111
  classDef st fill:#fecaca,stroke:#b91c1c,color:#111
  classDef out fill:#bbf7d0,stroke:#15803d,color:#111
  leak(["Wycieki w strefie<br/>paliwo > alkohol > hydr. > olej"]):::io --> mist["Palna mgiełka<br/>(rozwiewana pędem powietrza)"]:::st
  hot(["Gorąca gondola<br/>pracujący silnik"]):::io --> ign["Zapłon<br/>(ok. 1,5 s źródła)"]:::st
  arc(["Łuk ze zwarcia"]):::io --> ign
  inc(["Pocisk zapalający"]):::io --> ign
  nb(["Ogień w sąsiedniej strefie"]):::io --> ign
  mist --> ign
  ign --> fire["OGIEŃ<br/>intensywność 0..1"]:::st
  mist -- "karmi" --> fire
  o2(["Wyciek tlenu"]):::io -- "szybciej" --> fire
  speed(["Prędkość > 105 m/s"]):::io -. "zdmuchuje słaby" .-> fire
  co2(["Gaśnica CO2"]):::io -. "gasi, 20 s bez zapłonu" .-> fire
  fire -- "dawka ciepła" --> burn["Przepalenia<br/>kable OPEN, przewody LEAK"]:::out
  burn -- "nowe wycieki" --> leak
  inc -- "pary > 50% zbiornika" --> boom["Wybuch zbiornika"]:::out
  fire -- "pary w zbiorniku strefy" --> boom
  fire --> fx(["Efekty: płomień, dym,<br/>kapiące krople, iskry"]):::out
```

1. **Mgiełka**: wycieki z instalacji w strefie dają palną mgiełkę (paliwo pali się najłatwiej,
   olej silnikowy najtrudniej). Na zewnątrz pęd powietrza rozwiewa ją w kilka sekund, w kabinie
   zostaje dłużej. Mały wyciek przy dużej prędkości może się nie utrzymać.
2. **Zapłon** wymaga mgiełki i źródła przez ok. 1,5 s: gorące kolektory i turbo pracującego
   silnika (stygną ok. minuty po wyłączeniu), łuk ze zwarcia pod napięciem, pocisk zapalający,
   ogień w sąsiedniej strefie. W kabinie pali się też wyposażenie (obicia, smar).
3. **Ogień** rośnie, dopóki ma czym się karmić; wyciek tlenu przyspiesza go ok. 2-3 razy.
   Bez paliwa gaśnie w kilka sekund. W teście: przestrzelony przewód gaźnika silnika 3 zapala się
   po 2,5 s; po odcięciu paliwa (zawór, booster, chorągiewka) ogień gaśnie po ok. 9 s.
4. **Nurkowanie**: powyżej ok. 105 m/s słaby ogień na zewnątrz zostaje zdmuchnięty (w teście
   mały wyciek: 0,75 przy 75 m/s, 0,10 przy 125 m/s).
5. **Przepalenia**: ogień zbiera dawkę ciepła i co kilkadziesiąt sekund przepala kolejny element
   strefy: kabel (przerwa) albo przewód (nowy wyciek, który karmi ogień). Tak powstaje
   „odliczanie” przy pożarze. W teście 2 minuty pożaru gondoli przepalają 4 elementy.
6. **Wybuch par**: pocisk zapalający albo ogień przy zbiorniku, w którym pary zajmują ponad
   połowę objętości, rozrywa go. Pusty zbiornik jest groźniejszy od pełnego.
7. **Gaśnice**: stałe butle CO2 silników (2 butle, przyciski `fire/co2_<n>`, HIST-TODO czy F je
   miał) i ręczne (`FireZones.extinguish`). CO2 zbija płomień i przez 20 s nie pozwala na zapłon;
   jeśli paliwo dalej cieknie na gorący silnik, ogień wraca. Najpierw odciąć paliwo.

## Strefy

| Strefa | Gdzie | Co może się palić / przepalić | Źródła zapłonu |
|---|---|---|---|
| gondola 1 | zewnątrz | kable/odbiorniki, olej, paliwo | gorące kolektory i turbo (pracujący silnik), łuki |
| gondola 2 | zewnątrz | kable/odbiorniki, olej, paliwo | gorące kolektory i turbo (pracujący silnik), łuki |
| gondola 3 | zewnątrz | kable/odbiorniki, olej, paliwo | gorące kolektory i turbo (pracujący silnik), łuki |
| gondola 4 | zewnątrz | kable/odbiorniki, olej, paliwo | gorące kolektory i turbo (pracujący silnik), łuki |
| skrzydło L wewn. | zewnątrz | kable/odbiorniki, paliwo, płyn hydr., zbiornik paliwa | łuki, pocisk zapalający |
| skrzydło L zewn. | zewnątrz | kable/odbiorniki, paliwo, zbiornik paliwa | łuki, pocisk zapalający |
| końcówka L (Tokyo) | zewnątrz | zbiornik paliwa | łuki, pocisk zapalający |
| skrzydło P wewn. | zewnątrz | kable/odbiorniki, paliwo, płyn hydr., zbiornik paliwa | łuki, pocisk zapalający |
| skrzydło P zewn. | zewnątrz | kable/odbiorniki, paliwo, zbiornik paliwa | łuki, pocisk zapalający |
| końcówka P (Tokyo) | zewnątrz | zbiornik paliwa | łuki, pocisk zapalający |
| centropłat | zewnątrz | kable/odbiorniki | łuki, pocisk zapalający |
| wieżyczka kulowa | wnętrze | kable/odbiorniki, tlen | łuki, pocisk zapalający |
| komora bombowa | wnętrze | kable/odbiorniki, paliwo, tlen | łuki, pocisk zapalający |
| kabina pilotów | wnętrze | kable/odbiorniki, płyn hydr., tlen | łuki, pocisk zapalający |
| nos | wnętrze | kable/odbiorniki, tlen | łuki, pocisk zapalający |
| przedział radiowy | wnętrze | kable/odbiorniki, tlen | łuki, pocisk zapalający |
| ogon | wnętrze | kable/odbiorniki, tlen | łuki, pocisk zapalający |
| wieżyczka górna | wnętrze | kable/odbiorniki | łuki, pocisk zapalający |
| kadłub (strzelcy burtowi) | wnętrze | kable/odbiorniki, tlen | łuki, pocisk zapalający |

## Zdarzenia dla efektów

`fire_zone_changed` (strefa, intensywność, położenie), `arc_started` / `arc_stopped`,
`fire_burn_through`, `tank_explosion`, `extinguisher` oraz wycieki `leak_*`. `AircraftNode`
przekazuje je do `AircraftFx` (płomień, dym, kapiące krople, łuk, wybuch CO2).
