# Z1 — plan wnętrza i kadłuba PBM-3D (wersja 2, rozbudowana)

Autor: Claude, 2026-12-06. Stan: **projekt do akceptacji użytkownika**. Plan „na papierze”, według którego modelujemy kadłub (M06) i potem wnętrze.

**Pliki** (rysunki PNG w folderze projektu pbm3d/z1/, w repo tylko tekst): `Z1-A_przekroj_podluzny.png`, `Z1-B_rzut_poklady.png`, `Z1-C_rzut_pod_pokladem.png`, `Z1-D_przekroje_poprzeczne.png`,
`Z1_pozycje_147.csv` (wszystkie pozycje legendy), `Z1_tabela_przekrojow.csv` (kil, grzbiet, półszerokość co 0,5 m).

**Źródła:** [AN] AN 01-35ED-1 (PBM-5, 1944) s. 6–7 i rozdz. wyposażenia awaryjnego; [s84] Nye/SAD PBM-3C rzuty; [s85] Nye/SAD PBM-3C przekrój i plan wnętrza z legendą 147 pozycji; [M05] model M05.03.

**Pewność:** **A** — narysowane na s85/s84 albo opisane w AN; **B** — pozycja z odnośnika legendy s85 lub z logiki układu, ±1 m; **C** — rekonstrukcja/domysł, do weryfikacji.
Rysunki Nye'a nie są ze sobą w pełni zgodne (3–10 %) i ludzie na s85 nie są w skali. Wymiar opisany na rysunku ma pierwszeństwo przed kreską.
Uwaga: s85 to PBM-3C (1943). PBM-3D różni się głównie silnikami, uzbrojeniem w wieżyczkach i pancerzem; układ kadłuba ten sam (B).

## 1. Układ odniesienia
z = metry od czubka dzioba do tyłu; h = metry nad kilem przy redanie; y = metry w prawo (P), ujemne w lewo (L). W GLB: Y w górę, Z do tyłu, X w prawo.

## 2. Kadłub
| Wielkość | PBM-1 (M05.03) | PBM-3D | Pewność, źródło |
|---|---|---|---|
| Długość | 23,49 | **24,33** (79'10") | A [AN] |
| Wstawki | — | **2 × 0,42 m**: W1 cięcie PBM-1 z=6,40 (P3, przed skrzydłem), W2 cięcie z=14,90 (P4) | C — decyzja Claude, niżej |
| Redan / tylna stępka | 9,75 / 16,75 | **10,17 / 17,59** | B [s84, s85] |
| Szerokość maks. | 2,46 | **2,95 ± 0,1** | B [s85 plan, s84 przód] |
| Dach osłony kabiny pilotów | 4,07 | **4,27** (14'-0") | A [s84 wymiar] |
| Grzbiet za kabiną / pod skrzydłem | 4,07–4,10 | 4,10–4,30 | B |
| Cięciwa skrzydła przy kadłubie | 7,19–12,17 | **7,61–12,59** | B (po W1) |
Wstawki: żadne źródło nie podaje, gdzie Martin wydłużył kadłub; dwie wstawki dają zgodność redanu z s84 (10,17) i tylnej stępki z s85. Do akceptacji.
**Dziób PBM-3D = wieżyczka dziobowa** (2×.50) z oknem bombardiera pod nią, nie oszklony nos PBM-1 (A [s84, s85, AN]).

## 3. Przedziały, grodzie i otwory
Pięć przedziałów wodoszczelnych (A [AN s.6]); grodzie na wręgach 5, 11, 24, 33 (A [s85 FRAME NO.]).
| Przedział | z | Gródź tylna | Poziomy | Treść (numery z legendy) |
|---|---|---|---|---|
| P1 dziobowy | 0–2,85 | wr. 5, z=2,85 | dno dziobu 0,9 | wieżyczka 2, bombardier 9/91/95/96/94/8/75/6, kotwica 7/13, polery 68, holowanie 5, właz cumowniczy 3 |
| P2 kokpit/kuchnia | 2,85–5,65 | wr. 11, z=5,65 | pokład lotniczy 2,25; kuchnia 0,75 | piloci 56/63/15/16/55/58–60/111/121/99/117, radio 22/87/102–108/140/145/146/23, radar 73/144, nawigator 82/89/122/123/124/69/19/17/118; kuchnia 28/52/101 |
| P3 środkowy | 5,65–12,45 | wr. 24, z=12,45 | koniec pokł. lotn. do 7,05; pokład główny 1,05 | mechanik 90/25/120/36/119/129/30, toaleta 32/31, koje 65/70/71/83 (8), zbiorniki pod podłogą, APU 74 i tratwy 48 nad kojami, astrokopuła 137/24, właz nawigatora 41, wody 147/4 |
| P4 rufowy | 12,45–17,00 | wr. 33, z=17,00 | pokład główny 1,05 | wieżyczka grzbietowa 1, burty 37/38/39/97/81, amunicja 40, rozdzielnica 43, destylator 44, dym 142/50/51, flary 64/72, pławy 54, platforma 126 |
| P5 ogonowy | 17,00–24,33 | — | prosty pomost od wysokiego progu (prześwit 2,3 → 1,3 m) | pomost 76, bieżnia amunicji 133, IFF 138, kompas 49, wieżyczka ogonowa 46/86 |

**Otwory** (rozmiary to rekonstrukcja C, chyba że zaznaczono):
| Otwór | z | Gdzie | Rozmiar [m] | Pewność |
|---|---|---|---|---|
| Główny właz wejściowy (12), zamykany z zewnątrz | 2,6 | prawa burta, dół (z kuchni) | 0,7 × 1,0 | A [AN] |
| Właz kotwiczny, zamykany od środka | 1,0 | lewa burta dziobu | 0,6 × 0,8 | A [AN] |
| Właz cumowniczy (3) | 0,5 | dach dziobu | 0,5 × 0,6 | B |
| Właz w dachu P1 (78) | 2,0 | dach | 0,5 × 0,6 | B |
| Właz ewakuacyjny kabiny (62) | 3,5 | dach osłony | 0,55 × 0,6 | A [s84 ESCAPE HATCH] |
| Właz sygnałowy (14) | 3,0 | dach | 0,4 × 0,5 | B |
| Właz na skrzydło (27) + drabinka 85 | 9,5 | dach pod centropłatem | 0,5 × 0,6 | B |
| Właz nawigatora (41) / astrokopuła (137) | 11,6 | dach nad kojami | Ø0,5 | A [AN] |
| Właz wyjściowy (42) | 13,0 | dach | 0,55 × 0,6 | B |
| Włazy burtowe strzelców (37, drzwi pancerne 97) | 15,6 | L i P, ~1,5 m przed tylną stępką | 1,0 × 1,2 (składane do środka) | A [AN, s84] |
| Drzwi wodoszczelne w grodziach | 2,85 / 5,65 / 12,45 / 17,00 | oś lub lewa strona (wr. 24) | 0,55 × 1,4; w wr. 33 0,55 × 1,45 z wysokim progiem (od 2026-12-29, → WNETRZE_TYLU.md) | A istnienie [AN], C wymiar |
| Schodki kuchnia → pokład lotniczy (53) + drzwi | ~6,5 | prawa strona przejścia, przed mechanikiem | szer. 0,5 | A [AN] |

## 4. Podłogi i prześwity (B/C)
| Poziom | h | Prześwit | Uwaga |
|---|---|---|---|
| Dno dziobu P1 | 0,9 | do dachu ~2,6 | bombardier klęczy |
| Kuchnia P2 (dół) | 0,75 | **~1,4 m — pochylanie się** | C: s85 nie daje pewnej wysokości; do weryfikacji, w razie potrzeby obniżyć do 0,6 |
| Pokład lotniczy P2–P3 | 2,25 | do osłony 2,0; za kabiną 1,8 | A istnienie, B wysokość |
| Pokład główny P3–P4 | 1,05 | 3,0 pod skrzydłem | zbiorniki pod podłogą (khaki) |
| Pomost P5 | kil+0,25 | 1,9 → 0,9 | czołganie się za z≈21 |
Pod podłogą P3: trzy zbiorniki kadłubowe [s85, pojemności z tabeli s85: przedni 253, środkowy 512, rufowy 533 gal]; kanał linek i wałków (67) w osi; zęzy.

## 5. Stanowiska — siadanie i sterowanie (zasada gry: sterowanie działa na stojąco, siadanie wiąże stanowisko)
Punkt siadania `SEAT_<nazwa>`: biodro 0,45 m nad podłogą, kierunek patrzenia. Pozycje w Z1-B (zielone).
| Stanowisko | SEAT_ (z, y, h) / kierunek | Siadanie wiąże | Działa na stojąco (obok) | Pewność |
|---|---|---|---|---|
| Pilot | 3,70, −0,55, 2,70 / do przodu | wolant, pedały, przepustnice (16) | wyłączniki 15, panel sufitowy 58–60, interkom 55, zegar | A |
| Drugi pilot | 3,70, +0,55, 2,70 / do przodu | wolant, pedały | przepustnice na pulpicie 63, panel sufitowy | A |
| Operator radaru | 4,90, −0,65, 2,70 / w lewo (konsola 144) | ekran i pokrętła radaru ASG | — | A miejsce [s85, AN] |
| Nawigator | 5,65, −0,50, 2,70 / w lewo (stół 89) | tablica 122, przyrządy | stół 89 z mapą, półki 123/124, oktant | A |
| Radiooperator | 4,85, +0,50, 2,70 / w prawo (stolik 87) | nadajnik/odbiorniki 102–108, klucz | przełączniki 140, bęben anteny 23 | A |
| Mechanik | 6,85, +0,50, 2,70 / do tyłu (tablica 25/120) | tablica mechanika, kwadrant przepustnic | apteczka 129, butle 30, spadochrony | A |
| Bombardier | 1,70, 0, 0,95 (klęczy na 91) / w dół-przód | celownik 8, interwałometr 94, panel 95/96 | klapa 75 | A |
| Strzelec dziobowy | 1,00, 0, ~2,0 (w wieżyczce) / do przodu | wieżyczka 2 (obrót, km) | — | A |
| Strzelec grzbietowy | 14,30, 0, ~2,8 (w wieżyczce) / dookoła | wieżyczka 1 | — | A |
| Strzelcy burtowi L/P | 15,60, ∓1,0 / na boki | **stoją** — km na łożu 38 | stopień 39, osłona 81 | A miejsce; **wiązanie do decyzji** |
| Strzelec ogonowy | 23,40, 0, ~3,6 (w wieżyczce) / do tyłu | wieżyczka 46 | — | A |
| Koje (8) | 8,4–12,4, ±0,9, dolna 1,3 / górna 2,2 | leżenie (odpoczynek) | — | A [s85 BUNK, AN 4 koje oficerskie] |
Strzelcy burtowi nie mają siedzisk (stoją przy km). Propozycja: `SEAT_waist_L/P` jako **punkt stania**, którego zajęcie wiąże km — wyjątek od zasady, do Twojej decyzji.

## 6. Ścieżki chodzenia (Z1-B, fiolet)
1. **Wejście** przez właz 12 (prawa burta, z=2,6) do kuchni (dół P2; pochylanie się).
2. **Do dziobu:** z kuchni przez drzwi w gr. 5 na dno dziobu; do wieżyczki dziobowej stopniem w górę.
3. **Na pokład lotniczy:** przejście po lewej stronie dołu do grodzi pod przednim dźwigarem (z≈7,5), schodki 53 i drzwi po prawej → pokład lotniczy tuż przed mechanikiem [AN]. Na pokładzie lotniczym do przodu między stanowiskami do pilotów.
4. **Na rufę:** przejście środkowe (132) od grodzi pod przednim dźwigarem do ogona [AN]: między kojami P3 → drzwi w gr. 24 (lewa strona) → P4 (wieżyczka grzbietowa, burty) → drzwi w gr. 33 → pomost 76 → wieżyczka ogonowa (czołganie od z≈21).
5. **Wyjścia awaryjne:** 62 (kabina), 41 (nawigator), 42 (P4), włazy burtowe 37, wejście 12, właz kotwiczny.
Szerokości (C): przejście środkowe ≥0,55; między kojami 1,1; tunel 0,5. Ruch załogi zmienia środek ciężkości (AN: trymować; podczas startu/lądowania SC za 28 % MAC) — gra to liczy.

## 7. Zbiorniki, amunicja, ratunek, cumowanie
- Paliwo: 3 zbiorniki kadłubowe P3 (253/512/533 gal), 2 w skrzydłach (214/239), 2 zrzucane w komorach gondoli (397/397), razem 2545 gal [s85 tabela] (A dla PBM-3C).
- Amunicja: skrzynki 40 przy burtach, bieżnia 133 do wieżyczki ogonowej, zapasy przy wieżyczkach (C).
- Ratunek: 3 tratwy w przedziale APU [AN], 11 spadochronów [AN, lista w CSV poz. 18], gaśnice 29/143, tlen 30, apteczka 129, pistolet M-8 (47), pławy 54, flary 64/72.
- Cumowanie: kotwica 7 i żuraw 13 (L), polery 68, pierścień 5, właz cumowniczy 3, bosak 26, wózki plażowe 35.

## 8. Wszystkie 147 pozycji
`Z1_pozycje_147.csv`: numer, nazwa EN (z legendy), nazwa PL, przedział, z, strona, poziom, pewność, uwagi. Pozycje wielokrotne (18, 29, 33, 45, 53, 57, 88, 93) opisane w uwagach.

## 9. Nazwy w modelu (do kontraktu)
`SEAT_<stanowisko>`, `ST_<stanowisko>` (strefa sterowań na stojąco), `DOOR_WT_<wręga>`, `HATCH_<nr legendy>`, `LADDER_<nr>`, `FLOOR_<poziom>` (z kolizją `COL_`), `BHD_<wręga>`, `CMP_P1..P5` (objętości przedziałów dla wody).

## 10. Otwarte decyzje
1. Wstawki W1/W2. 2. Radar ASG w garbie (poz. 10) — czy nasz PBM-3D go ma. 3. Strzelcy burtowi: punkt stania wiążący km. 4. Liczba graczy wobec 11 stanowisk. 5. Wysokość kuchni (1,4 m pod pokładem lotniczym).
