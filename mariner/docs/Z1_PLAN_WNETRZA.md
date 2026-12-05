# Z1 — plan wnętrza i kadłuba PBM-3D (na papierze)

Autor: Claude, 2026-12-06. Stan: **projekt do akceptacji użytkownika**. Rysunek: `Z1_plan_wnetrza.png` (w folderze projektu pbm3d/z1/; PNG przez LFS niedostępny z chmury), tabela przekrojów: `Z1_tabela_przekrojow.csv`.
Źródła: AN 01-35ED-1 (PBM-5, s. 6–7 i 4300+ OCR), rysunki Nye/SAD PBM-3C s. 84 (rzuty) i s. 85 (przekrój i plan wnętrza, ~147 pozycji),
model M05.03 (kadłub PBM-1). Rysunki Nye'a nie są ze sobą w pełni zgodne (rozbieżności 3–10 %), więc **wymiary opisane na rysunkach mają pierwszeństwo przed odczytem z kreski**.

## 1. Układ odniesienia
z = metry od czubka dzioba do tyłu; wysokość = metry nad kilem przy redanie; x = w prawo. (W GLB: Y w górę, Z do tyłu, nos Z=0.)

## 2. Kadłub: długość, wstawki, przekrój
| Wielkość | PBM-1 (M05.03) | PBM-3D (cel) | Skąd |
|---|---|---|---|
| Długość całkowita | 23,49 | **24,33** (79'10") | AN 01-35ED-1 s. 6 |
| Wstawka | — | **2 × 0,42 m** | decyzja Claude, niżej |
| Redan | 9,75 | **10,17** | s. 84: 41,7 % długości (zgodne po wstawce) |
| Tylna stępka (koniec części rufowej dna) | 16,75 | **17,59** | s. 85: 71,8 %, s. 84: 76 % — wybrany środek bliżej s. 85 |
| Szerokość maks. kadłuba | 2,46 | **2,95 ± 0,1** | rzut z góry s. 85 (12 % długości), widok z przodu s. 84 (2,9 m w połowie wysokości, 3,2 m z listwami przy obrzeżu dna) |
| Dach kabiny pilotów nad kilem | 4,07 | **4,27** (14'-0") | s. 84, wymiar opisany |
| Grzbiet pod skrzydłem | 4,10 | 4,10–4,30 | s. 84/85 |

**Gdzie wstawki (decyzja do akceptacji):** żadne źródło nie mówi, gdzie Martin wydłużył kadłub. Dwie wstawki po 0,42 m dają najlepszą zgodność obu rysunków:
- **W1** w przedziale 3, za grodzią 11, przed dźwigarem przednim: z = 6,40 → 6,82 (w układzie PBM-1: cięcie w z = 6,40). Redan wypada wtedy na 10,17 m, jak na s. 84.
- **W2** w przedziale 4, między wieżyczką grzbietową a włazami burtowymi: z = 15,32 → 15,74 (cięcie PBM-1 w z = 14,90).
Skrzydło, redan, silniki i pływaki przesuwają się razem o +0,42, usterzenie M03.38 o +0,84. Usterzenie bez zmian kształtu.

**Szerokość:** półszerokość PBM-1 × 1,20 we wszystkich przekrojach (tabela CSV) jako punkt wyjścia; Codex dopasowuje do rzutów. Wysokości (kil, dach) zostają z PBM-1 poza przodem kabiny (dach 4,27).

**Dziób:** PBM-1 ma oszklony nos. **PBM-3D ma wieżyczkę dziobową (2 × .50)** i okno bombardiera pod nią (BOMBARDIER WINDOW COVER, s. 84). Nos do przebudowy.

## 3. Przedziały wodoszczelne (5, wg AN 01-35ED-1 s. 6 i s. 85)
| Przedział | z [m] | Gródź tylna | Zawartość |
|---|---|---|---|
| P1 dziobowy | 0 – 2,85 | wręga 5 | wieżyczka dziobowa (~0,95), bombardier klęczący + okno w dnie (~1,6), kotwica, właz wejściowy P, właz kotwiczny L |
| P2 kokpit / kuchnia | 2,85 – 5,65 | wręga 11 | góra: pilot L, drugi pilot P (~3,65), pokład lotniczy; dół: kuchnia (galley) |
| P3 środkowy | 5,65 – 12,45 | wręga 24 | góra (do ~6,9): radar, nawigator, radio, mechanik na końcu pokładu lotniczego; dalej koje (2 przedziały × 4) pod centropłatem, toaleta; pod podłogą zbiorniki kadłubowe (przedni 253, środkowy 512 gal); nad kojami APU i właz nawigatora/astrokopuła |
| P4 rufowy | 12,45 – 17,00 | wręga 33 | wieżyczka grzbietowa (~14,3), strzelcy burtowi L/P (~15,6) z włazami (~1,5 m przed tylną stępką), zbiornik rufowy 533 gal, tratwy |
| P5 ogonowy | 17,00 – 24,33 | — | tunel/pomost (przejście czołgając się), wieżyczka ogonowa (~23,4), linki sterów, zbiornik pływalnościowy |

Poziomy podłóg nad kilem (orientacyjnie, s. 85): pokład lotniczy ~2,2; kuchnia ~0,95; pokład główny P3–P4 ~1,05. Wysokość pod dachem pokładu lotniczego ~2,05 m.

## 4. Załoga i stanowiska (PBM-3D)
pilot, drugi pilot, nawigator, radiooperator, operator radaru, mechanik pokładowy, strzelec dziobowy/bombardier, strzelec grzbietowy,
2 strzelców burtowych, strzelec ogonowy = **11 stanowisk**; typowa załoga 9–11 (stanowiska burtowe obsadzane zależnie od misji).
Liczba graczy (decyzja otwarta, max 9?) — stanowiska bez gracza przejmuje AI lub zostają puste.

## 5. Skrzydło (do przebudowy razem z kadłubem)
- Rozpiętość 35,97 m (118'). **Załamanie mewy 4,40 m od osi** (14'-5½"), część wewnętrzna 15°, zewnętrzna 0° (na 30 % cięciwy). Profil: NACA 23020 przy nasadzie, zmodyfikowany 23013 na końcówce.
- Silnik 3,59 m od osi (11'-9½"), tuż wewnątrz załamania. **Oś śmigła na wysokości spodu zewnętrznego płata** (s. 84, widok z przodu).
- Cięciwa przy kadłubie: 7,61 – 12,59 (po wstawce W1).
- Dziś (PBM-1) płat nie ma ostrego załamania i wznosi się łagodnie do ~6 m, przez co silnik wisi 0,3–0,5 m za nisko względem płata.

## 6. Linie złączy pod szkielet (z próby P01)
Pętle krawędzi w siatce poszycia na: wręgach 5, 11, 24, 33 (grodzie), na krawędziach wstawek, co ~1,2 m w P3–P5; na skrzydle na żebrach (12 pasów na skrzydło).
Stacja 0 skrzydła na burcie kadłuba (skrzydło nie gnie się wewnątrz kadłuba). Szkielet i wagi — osobny etap po akceptacji dokumentu fizyki.

## 7. Otwarte
1. Wstawki W1/W2 — potwierdzić albo wskazać źródło. 2. Radar ASG/APS-15 w garbie za kokpitem: „niektóre PBM-3D” — czy nasz egzemplarz ma? 3. Liczba graczy. 4. Bomby 4000 vs 8000 lb.
