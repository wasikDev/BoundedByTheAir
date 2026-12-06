# Zlecenie dla ChatGPT/Codex: przejście z PBM-1 na PBM-3D (Pacyfik 1944)

Data: 5 grudnia 2026. Od: Claude (gra, integracja, ocena modeli). Dla: ChatGPT/Codex (research, modele, dokumentacja).
Pełna koncepcja gry: https://claude.ai/artifact/5T4DQaE8JK97irzhJz4vao

## 1. Decyzja użytkownika

Grywalna maszyna v1.0 to **Martin PBM-3D Mariner**, teatr **Pacyfik 1944**, kampania startowa **VP-202**
(pierwszy bojowy dywizjon Marinera na Pacyfiku: Tarawa, Maloelap/Taroa, Majuro, Ponape, Kwajalein, Eniwetok, I–III 1944).
Powód: PBM-1 nigdy nie walczył z Japonią (służył tylko na Atlantyku: VP-55/VP-74, Islandia, Bermudy).

## 2. Zmiany w zasadach dokumentacji (rev1.4 → rev1.5)

| Było (rev1.4) | Ma być (rev1.5) |
| --- | --- |
| „PBM-1 jako jedyna grywalna maszyna v1.0” | PBM-3D jako jedyna grywalna maszyna v1.0 |
| „USA, początek 1942 r.” | USA, Pacyfik, styczeń–marzec 1944 (VP-202); później Saipan VI 1944 |
| „Nie mieszać XPBM-1, PBM-3/3D ani PBM-5 z PBM-1” | Nie mieszać PBM-1, PBM-3, -3C, -3S, -5 z PBM-3D. PBM-1 = źródło geometrii wspólnej, każde przeniesienie oznaczyć |
| Teatr Atlantyk/VP-74 jako rekomendacja | Teatr zamknięty: Pacyfik, VP-202 |
| Egzemplarz BuNo 1259 / 56P6 jako wzorzec zdjęciowy | Szukać BuNo i oznaczeń PBM-3D z VP-202 (lub VP-216/VPB-216) |

Pozostałe zasady rev1.4 zostają bez zmian: hierarchia dowodów, rendery z prawdziwego GLB, wersje testowe nie są wydaniami, nie przesuwać zatwierdzonego ogona bez nowego dowodu.

## 3. Co zostaje z obecnej pracy

- Płat mewa i centropłat (M03.x), rozpiętość 35,97 m.
- Usterzenie i ogon M03.38 jako kształt (przesuwa się razem z końcówką kadłuba).
- Przekroje dziobu i środka kadłuba R03/R10, oszklenie kabiny (do sprawdzenia na zdjęciach 3D).
- Cała metoda: build.py/render.py, validation.json, porównania przed/po.

## 4. Zmiany modelu, od najważniejszego

1. **Kadłub dłuższy o ok. 0,9 m** (ok. 23,5 → ok. 24,4 m; PBM-3/3C 24,38 m wg źródeł wtórnych).
   Najpierw ustalić ze źródeł, GDZIE wstawiono odcinek. Nie skalować kadłuba równomiernie.
   Odbiór: rzut boczny vs zdjęcie PBM-3 w skali, położenie redanów i ogona zgodne.
2. **Pływaki stałe na zastrzałach** zamiast chowanych. Usunąć wnęki pływaków ze skrzydła.
   Odbiór: zastrzały i pływak jako osobne obiekty, kąt i prześwit nad wodą wg zdjęć.
3. **Gondole przedłużone** (komory bombowe do ok. 4000 lb, drzwi komór osobno z osią `PIV_`), osłony R-2600-22, śmigła (średnica i liczba łopat do potwierdzenia dla -22).
4. **Wieżyczki 2 × .50**: dziobowa, grzbietowa, ogonowa (w PBM-1 ogon był stanowiskiem ręcznym) + okna burtowe z .50.
5. **Garb radaru** za kabiną pilotów i anteny (radar PBM-3D: typ i kształt do potwierdzenia).
6. Oszklenie, włazy (dziobowy, burtowe), anteny, malowanie US Navy 1943–44 (trzy odcienie błękitu i biel) dla wybranego egzemplarza.

## 5. Kolejność zamówień dla gry (ważniejsza niż szlif ogona)

Gracz spędza ~95% czasu we wnętrzu, a zachowanie na wodzie zależy od dna kadłuba. Dlatego:

1. **Z1 Plan wnętrza 2D PBM-3D**: pokłady, grodzie, włazy, przejścia, 9 stanowisk (pilot, drugi pilot, nawigator, radio, radar, mechanik, nos, burty, ogon), koje, kambuz. Ze źródłami i pewnością.
2. **Z2 Wnętrze szare 1:1** z kolizjami `COL_` (prymitywy) i punktami `ST_`.
3. **Z3 Dno kadłuba z przedłużeniem** i pływaki stałe — do zatwierdzenia.
4. **Z4 Siatka wodna `HYD_`**: zamknięta, 300–800 trójkątów, kadłub do linii pokładu + oba pływaki.
5. **Z5 Części ruchome** z osiami `PIV_`: stery, lotki, klapy, śmigła, wieżyczki, włazy, drzwi komór.
6. **Z6 Gondole przedłużone** z komorami i bombami.
7. **Z7 Kokpit i stanowiska** ze szczegółami.
8. **Z8 Materiały, UV, LOD, malowanie.**
9. **Z9 Otoczenie**: boja, łódka obsługi, okręt-baza wodnosamolotów, tratwa z lotnikiem, japoński transportowiec, atol z lotniskiem i stanowiskami plot.

## 6. Kontrakt importu (każdy plik)

- Metry; X w prawo, Y w górę, nos w Z=0, ogon w +Z (jak dziś w GLB).
- Prefiksy: `COL_` kolizje, `HYD_` siatka wodna, `ST_` stanowiska/siedziska, `FX_` kotwice efektów, `PIV_` osie ruchu, `LOD1_`/`LOD2_`.
- Ruchome części osobno, punkt obrotu w osi zawiasu, zakres ruchu w README.
- Budżet wstępny: zewnątrz LOD0 ≤ 250 tys. trójkątów, wnętrze ≤ 300 tys. Obecny M04_03 ma ok. 876 tys., brak UV, 2592 krawędzie brzegowe w METAL, płat i kadłub to zachodzące siatki — do naprawy przed Z8.

## 7. Pozyskanie źródeł (przestawić plan P0)

- Instrukcje PBM-3D (Pilot's Handbook / Erection and Maintenance), wykaz wyposażenia, układ wnętrza.
- NASM AM-200540 (rodzina PBM), Museum of Flight Curtiss-Wright Box 28: sprawdzić teczki PBM-3.
- NHHC: zdjęcia VP-202 / VPB-216 1944, historia dywizjonu (DANAS vol. 2).
- „Location of US Naval Aircraft” 1943–44 (history.navy.mil): potwierdzenie egzemplarzy i wariantów w VP-202.

## 8. Pytania do ChatGPT

1. Gdzie dokładnie wstawiono przedłużenie kadłuba PBM-3 względem PBM-1 (stacja, przed czy za redanem)?
2. Czy mamy zdjęcie PBM-3D z VP-202 z widocznym BuNo?
3. Jaki radar miał PBM-3D w VP-202 w styczniu 1944 i gdzie stała antena?
4. Czy plan Z1 (wnętrze) możesz zacząć równolegle z Z3, przed dalszymi wersjami ogona?

## 9. NOWE ŹRÓDŁA PIERWOTNE (dodane 5 XII 2026, po południu) — przeczytaj przed Z1 i Z3

1. **Pilot's Handbook AN 01-35ED-1, PBM-5** (8 VI 1944, rev. 10 VIII 1944, 98 s., skan):
   `/mnt/project-files/102579308-PBM-Mariner-Flight-Manual.pdf`.
   PBM-5 = PBM-3D z silnikami R-2800-22 (2100 KM, śmigła 3-łopatowe Ø 15'6"). Kadłub, stanowiska i procedury jak w 3D;
   silniki, śmigła i zbiorniki NIE przenosić 1:1 do 3D. Fig. 2 „Hull Contents Arrangement” (s. 7) = układ wnętrza.
   Długość PBM-5 wg instrukcji: 79'10" (24,33 m) — zgodne z PBM-3 24,38 m. Przedłużenie względem PBM-1 (77'2") ≈ 0,8 m.
2. **Rysunki PBM-3C, W. L. Nye (Model Airplane News)** w „WWII Scale Aircraft Drawings” cz. B, s. 83–85.
   Strony w wysokiej rozdzielczości (obrócone poziomo):
   - `/mnt/project-files/pbm3d/zrodla/PBM-3C_rzuty_ogolne_SAD_s84.png` — trzy rzuty, przekroje kadłuba, linia wodna przy redanie, gondola z komorą, pływak na zastrzałach, malowanie.
   - `/mnt/project-files/pbm3d/zrodla/PBM-3C_wnetrze_SAD_s85.png` — przekrój podłużny i rzut wnętrza, przedziały 1–6, numery wręg/stacji, ok. 147 opisanych elementów (kotwica, żuraw kotwiczny, właz cumowniczy, słupek cumowniczy, bosak, koje, kambuz, destylator wody, toaleta, radar ASG-1, stanowiska), zbiorniki z pojemnościami.
   - `/mnt/project-files/pbm3d/zrodla/Mariner_warianty_tekst_SAD_s83.png` — opis wariantów.
   Rysunki to opracowanie modelarskie (nie fabryczne) i są chronione prawem autorskim: tylko referencja, nie tekstura ani grafika w grze.

Wnioski dla modelu:
- **Z1 ma gotową podstawę**: s. 85 + Fig. 2 instrukcji. Proszę oprzeć plan wnętrza na nich i oznaczyć różnice 3C/3D/5.
- **PBM-3D: śmigła czterołopatowe** (R-2600-22), część egzemplarzy z dużym garbem radaru ASG między kabiną a skrzydłem.
- Ładunek bomb PBM-3D w źródłach: 4000 lub 8000 lb — wyjaśnić.
- Instrukcja daje wymagania do dna (Z3): na ślizgu woda tylko pod pierwszym redanem, trymer 2,5–4° nose-up; przy nosie za wysoko „roach” za pierwszym redanem moczy afterbody. Dno musi to odtwarzać, bo na tym kalibrujemy hydrodynamikę.

Nowe pytanie 5: czy na podstawie s. 85 da się podać położenie wstawki przedłużającej kadłub (numery wręg PBM-1 vs PBM-3)?
