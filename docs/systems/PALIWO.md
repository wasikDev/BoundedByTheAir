# Instalacja paliwowa B-17F

> Plik generowany przez `tools/gen_systems_docs.py` z tych samych danych co symulacja
> (`tools/gen_systems_data.py`). Nie edytuj ręcznie. Liczby to `HIST-TODO` wg AN 01-20EF-1.

## Schemat

### Zasilanie silników

Żółte: zbiorniki. Szare: odcinki przewodów (mają małą objętość, więc mogą się opróżnić albo
zapowietrzyć). Zielone: gaźniki, z których silnik bierze paliwo. Linia przerywana: zawór
nadmiarowy, który zawraca nadmiar paliwa z powrotem na ssanie pompy.

```mermaid
flowchart TB
  classDef tank fill:#fde68a,stroke:#b45309,color:#111,stroke-width:2px
  classDef line fill:#e5e7eb,stroke:#374151,color:#111
  classDef carb fill:#bbf7d0,stroke:#15803d,color:#111
  subgraph G3["Silnik 4"]
    direction TB
    main_4[("Zbiornik 4<br/>425 gal, samouszczelniający")]:::tank
    outlet_4["przewód w skrzydle 4"]:::line
    pump_inlet_4["ssanie pompy 4"]:::line
    carb_4(["Gaźnik 4"]):::carb
    tokyo_R[("Tokyo prawy<br/>540 gal, bez wskaźnika")]:::tank
  end
  subgraph G2["Silnik 3"]
    direction TB
    main_3[("Zbiornik 3<br/>425 gal, samouszczelniający")]:::tank
    outlet_3["przewód w skrzydle 3"]:::line
    pump_inlet_3["ssanie pompy 3"]:::line
    carb_3(["Gaźnik 3"]):::carb
  end
  subgraph G1["Silnik 2"]
    direction TB
    main_2[("Zbiornik 2<br/>425 gal, samouszczelniający")]:::tank
    outlet_2["przewód w skrzydle 2"]:::line
    pump_inlet_2["ssanie pompy 2"]:::line
    carb_2(["Gaźnik 2"]):::carb
  end
  subgraph G0["Silnik 1"]
    direction TB
    tokyo_L[("Tokyo lewy<br/>540 gal, bez wskaźnika")]:::tank
    main_1[("Zbiornik 1<br/>425 gal, samouszczelniający")]:::tank
    outlet_1["przewód w skrzydle 1"]:::line
    pump_inlet_1["ssanie pompy 1"]:::line
    carb_1(["Gaźnik 1"]):::carb
  end
  main_1 -- "booster (el.)" --> outlet_1
  outlet_1 -- "zawór odcinający (el., 4 s)" --> pump_inlet_1
  pump_inlet_1 -- "pompa silnikowa" --> carb_1
  carb_1 -. "nadmiarowy 95 kPa" .-> pump_inlet_1
  main_2 -- "booster (el.)" --> outlet_2
  outlet_2 -- "zawór odcinający (el., 4 s)" --> pump_inlet_2
  pump_inlet_2 -- "pompa silnikowa" --> carb_2
  carb_2 -. "nadmiarowy 95 kPa" .-> pump_inlet_2
  main_3 -- "booster (el.)" --> outlet_3
  outlet_3 -- "zawór odcinający (el., 4 s)" --> pump_inlet_3
  pump_inlet_3 -- "pompa silnikowa" --> carb_3
  carb_3 -. "nadmiarowy 95 kPa" .-> pump_inlet_3
  main_4 -- "booster (el.)" --> outlet_4
  outlet_4 -- "zawór odcinający (el., 4 s)" --> pump_inlet_4
  pump_inlet_4 -- "pompa silnikowa" --> carb_4
  carb_4 -. "nadmiarowy 95 kPa" .-> pump_inlet_4
  tokyo_L -- "zawór spływu Tokyo" --> main_1
  tokyo_R -- "zawór spływu Tokyo" --> main_4
```

### Przelew paliwa (stanowisko mechanika)

Wszystkie zawory przelewu są normalnie zamknięte. Żeby przelać paliwo, otwierasz zawór „Z”
zbiornika, z którego bierzesz, i zawór „DO” zbiornika, do którego lejesz, potem włączasz
pompę. Zawór nadmiarowy chroni przewody, gdy zawór „DO” zostanie zamknięty przy pracującej pompie.

```mermaid
flowchart LR
  classDef tank fill:#fde68a,stroke:#b45309,color:#111,stroke-width:2px
  classDef line fill:#e5e7eb,stroke:#374151,color:#111
  classDef carb fill:#bbf7d0,stroke:#15803d,color:#111
  main_1[("Zbiornik 1<br/>425 gal, samouszczelniający")]:::tank
  main_2[("Zbiornik 2<br/>425 gal, samouszczelniający")]:::tank
  main_3[("Zbiornik 3<br/>425 gal, samouszczelniający")]:::tank
  main_4[("Zbiornik 4<br/>425 gal, samouszczelniający")]:::tank
  xfer_suction["kolektor ssący przelewu"]:::line
  xfer_discharge["kolektor tłoczący przelewu"]:::line
  main_1 -- "zawór Z 1" --> xfer_suction
  xfer_discharge -- "zawór DO 1" --> main_1
  main_2 -- "zawór Z 2" --> xfer_suction
  xfer_discharge -- "zawór DO 2" --> main_2
  main_3 -- "zawór Z 3" --> xfer_suction
  xfer_discharge -- "zawór DO 3" --> main_3
  main_4 -- "zawór Z 4" --> xfer_suction
  xfer_discharge -- "zawór DO 4" --> main_4
  xfer_suction == "pompa przelewu (el.)" ==> xfer_discharge
  xfer_suction == "pompa ręczna" ==> xfer_discharge
  xfer_discharge -. "nadmiarowy 200 kPa" .-> xfer_suction
```

## Jak to działa

Każdy silnik ma własną drogę: **zbiornik główny → booster → przewód w skrzydle → zawór
odcinający → pompa silnikowa → gaźnik**.

1. **Booster** to elektryczna pompa w zbiorniku. Daje ok. 7 PSI ciśnienia na przewodzie, żeby
   paliwo nie wrzało w przewodach na dużej wysokości. Wyłączony przepuszcza paliwo obok siebie.
2. **Zawór odcinający** ma silnik elektryczny i przestawia się ok. 4 s. Bez prądu zostaje tam,
   gdzie był. Zamknięty odcina silnik: ten dopala paliwo z przewodów i gaśnie po kilku sekundach.
3. **Pompa silnikowa** jest napędzana przez silnik, więc przy niskich obrotach daje mało.
   Zawór nadmiarowy zawraca nadmiar na ssanie i trzyma ok. 14 PSI przed gaźnikiem.
4. **Zbiorniki Tokyo** w końcówkach skrzydeł spływają zaworem do zbiorników 1 i 4. Nie mają
   wskaźnika: ile w nich zostało, wie tylko mechanik z obliczeń.
5. **Przelew**: mechanik otwiera zawór „z” jednego zbiornika i „do” drugiego, potem włącza
   pompę elektryczną (ok. 14 gal/min) albo pompuje ręcznie (wolniej). Pełny zbiornik więcej nie przyjmie.

## Fizyka, którą widać w grze

- **Korek parowy**: ciśnienie wrzenia paliwa rośnie z temperaturą, a ciśnienie powietrza maleje
  z wysokością. Wysoko, z ciepłym paliwem i bez boostera przewód się zapowietrza, pompa łapie
  parę i silnik się dławi. Z boosterem pracuje normalnie.
- **Przeciążenie ujemne i ślizg** odsłaniają wylot zbiornika: silnik krztusi się na chwilę.
- **Przestrzelina**: zbiornik samouszczelniający zasklepia małą dziurę (do ok. 400-500 mm²)
  w ok. 20-35 s, na mrozie wolniej, a po kilku trafieniach gorzej. Większa dziura cieknie dalej.
  Wyciek to zdarzenie z miejscem i natężeniem, z którego korzystają efekty wizualne.
- **Wskaźniki**: manometry paliwa 1-4 i jeden paliwomierz z przełącznikiem zbiornika 1-4
  (działa tylko z prądem).

## Zbiorniki i przewody

| Element | Rodzaj | Objętość | Strefa |
|---|---|---|---|
| `main_1` | zbiornik | 1608.8 L (425 gal) | wing_L_outer |
| `main_2` | zbiornik | 1608.8 L (425 gal) | wing_L_inner |
| `main_3` | zbiornik | 1608.8 L (425 gal) | wing_R_inner |
| `main_4` | zbiornik | 1608.8 L (425 gal) | wing_R_outer |
| `tokyo_L` | zbiornik | 2044.1 L (540 gal) | wing_L_tip |
| `tokyo_R` | zbiornik | 2044.1 L (540 gal) | wing_R_tip |
| `outlet_1` | przewód | 1.5 L (0 gal) | wing_L_outer |
| `pump_inlet_1` | przewód | 0.5 L (0 gal) | nacelle_1 |
| `carb_1` | przewód | 0.3 L (0 gal) | nacelle_1 |
| `outlet_2` | przewód | 1.5 L (0 gal) | wing_L_inner |
| `pump_inlet_2` | przewód | 0.5 L (0 gal) | nacelle_2 |
| `carb_2` | przewód | 0.3 L (0 gal) | nacelle_2 |
| `outlet_3` | przewód | 1.5 L (0 gal) | wing_R_inner |
| `pump_inlet_3` | przewód | 0.5 L (0 gal) | nacelle_3 |
| `carb_3` | przewód | 0.3 L (0 gal) | nacelle_3 |
| `outlet_4` | przewód | 1.5 L (0 gal) | wing_R_outer |
| `pump_inlet_4` | przewód | 0.5 L (0 gal) | nacelle_4 |
| `carb_4` | przewód | 0.3 L (0 gal) | nacelle_4 |
| `xfer_suction` | przewód | 1.0 L (0 gal) | bomb_bay |
| `xfer_discharge` | przewód | 1.0 L (0 gal) | bomb_bay |

## Pompy i zawory

| Element | Rodzaj | Skąd → dokąd | Dane | Przełącznik | Napęd |
|---|---|---|---|---|---|
| `booster_pump_1` | pompa | main_1 → outlet_1 | ciśnienie 50 kPa, przepuszcza, gdy stoi | `-` | `elec/booster_1` |
| `shutoff_1` | zawór | outlet_1 → pump_inlet_1 | przestawia się 4 s | `fuel/shutoff_1` | `elec/fuel_shutoff_1` |
| `engine_pump_1` | pompa | pump_inlet_1 → carb_1 | ciśnienie 400 kPa, przepuszcza, gdy stoi | `-` | `rpm/0` |
| `pump_relief_1` | zawór nadmiarowy | carb_1 → pump_inlet_1 | otwiera przy 95 kPa | `-` | `-` |
| `booster_pump_2` | pompa | main_2 → outlet_2 | ciśnienie 50 kPa, przepuszcza, gdy stoi | `-` | `elec/booster_2` |
| `shutoff_2` | zawór | outlet_2 → pump_inlet_2 | przestawia się 4 s | `fuel/shutoff_2` | `elec/fuel_shutoff_2` |
| `engine_pump_2` | pompa | pump_inlet_2 → carb_2 | ciśnienie 400 kPa, przepuszcza, gdy stoi | `-` | `rpm/1` |
| `pump_relief_2` | zawór nadmiarowy | carb_2 → pump_inlet_2 | otwiera przy 95 kPa | `-` | `-` |
| `booster_pump_3` | pompa | main_3 → outlet_3 | ciśnienie 50 kPa, przepuszcza, gdy stoi | `-` | `elec/booster_3` |
| `shutoff_3` | zawór | outlet_3 → pump_inlet_3 | przestawia się 4 s | `fuel/shutoff_3` | `elec/fuel_shutoff_3` |
| `engine_pump_3` | pompa | pump_inlet_3 → carb_3 | ciśnienie 400 kPa, przepuszcza, gdy stoi | `-` | `rpm/2` |
| `pump_relief_3` | zawór nadmiarowy | carb_3 → pump_inlet_3 | otwiera przy 95 kPa | `-` | `-` |
| `booster_pump_4` | pompa | main_4 → outlet_4 | ciśnienie 50 kPa, przepuszcza, gdy stoi | `-` | `elec/booster_4` |
| `shutoff_4` | zawór | outlet_4 → pump_inlet_4 | przestawia się 4 s | `fuel/shutoff_4` | `elec/fuel_shutoff_4` |
| `engine_pump_4` | pompa | pump_inlet_4 → carb_4 | ciśnienie 400 kPa, przepuszcza, gdy stoi | `-` | `rpm/3` |
| `pump_relief_4` | zawór nadmiarowy | carb_4 → pump_inlet_4 | otwiera przy 95 kPa | `-` | `-` |
| `tokyo_L_drain` | zawór | tokyo_L → main_1 | - | `fuel/tokyo_L` | `-` |
| `tokyo_R_drain` | zawór | tokyo_R → main_4 | - | `fuel/tokyo_R` | `-` |
| `xfer_from_1` | zawór | main_1 → xfer_suction | przestawia się 2 s, normalnie zamknięty | `fuel/xfer_from_1` | `-` |
| `xfer_to_1` | zawór | xfer_discharge → main_1 | przestawia się 2 s, normalnie zamknięty | `fuel/xfer_to_1` | `-` |
| `xfer_from_2` | zawór | main_2 → xfer_suction | przestawia się 2 s, normalnie zamknięty | `fuel/xfer_from_2` | `-` |
| `xfer_to_2` | zawór | xfer_discharge → main_2 | przestawia się 2 s, normalnie zamknięty | `fuel/xfer_to_2` | `-` |
| `xfer_from_3` | zawór | main_3 → xfer_suction | przestawia się 2 s, normalnie zamknięty | `fuel/xfer_from_3` | `-` |
| `xfer_to_3` | zawór | xfer_discharge → main_3 | przestawia się 2 s, normalnie zamknięty | `fuel/xfer_to_3` | `-` |
| `xfer_from_4` | zawór | main_4 → xfer_suction | przestawia się 2 s, normalnie zamknięty | `fuel/xfer_from_4` | `-` |
| `xfer_to_4` | zawór | xfer_discharge → main_4 | przestawia się 2 s, normalnie zamknięty | `fuel/xfer_to_4` | `-` |
| `xfer_pump` | pompa | xfer_suction → xfer_discharge | ciśnienie 150 kPa | `-` | `elec/fuel_transfer_pump` |
| `xfer_hand_pump` | pompa | xfer_suction → xfer_discharge | ciśnienie 80 kPa | `-` | `hand/fuel_transfer` |
| `xfer_relief` | zawór nadmiarowy | xfer_discharge → xfer_suction | otwiera przy 200 kPa | `-` | `-` |
