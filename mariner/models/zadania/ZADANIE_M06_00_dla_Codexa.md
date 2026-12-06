# Zadanie dla Codexa: M06.00 — kadłub i skrzydło PBM-3D (szkic)

Plan: `pbm3d/z1/Z1_PLAN_WNETRZA.md` (wersja 2) z rysunkami Z1-A…D, `Z1_tabela_przekrojow.csv` i `Z1_pozycje_147.csv` (dostaniesz od użytkownika). Kontrakt: mariner/docs/KONTRAKT_MODELU.md.
Baza: M05.03. Wynik: NOWY folder `outputs\M06.00\`. Zasady jak dotąd (skrypt `build_m06_00.py` z PARAMS, nic nie nadpisujesz, bez generatorów).
Referencje: rysunki PBM-3C s. 84 i s. 85 (PNG od użytkownika) — wstaw je jako tła w skali (kalibracja: rozpiętość 118' w widoku z przodu,
gondola 25'-0" i podziałka 0–17 ft w widoku z boku). **Wymiary opisane na rysunku i w tabeli niżej mają pierwszeństwo przed kreską.**

## 1. Kadłub — nowa siatka, nie rozciąganie METAL
Zrób kadłub od nowa jako jedną zamkniętą siatkę `SKIN_kadlub` (loft z przekrojów), bez szczelin, bez krawędzi brzegowych.
- Długość 24,33 m. Dwie wstawki po 0,42 m: cięcia w układzie PBM-1 w z = 6,40 i z = 14,90 (Z1 §2). Redan 10,17, tylna stępka 17,59.
- Wysokości kil/grzbiet z PBM-1 (CSV), dach kabiny pilotów 4,27 m nad kilem (14'-0").
- Półszerokość = PBM-1 × 1,20 (szer. maks. ≈ 2,95 m), dopasuj do rzutu z góry s. 85 i widoku z przodu s. 84; podaj w README różnice > 0,1 m.
- Dno: redan, obrzeża (chine) ostre, kil; listwy przeciwbryzgowe jak na s. 84 (PAD). Przekroje wg „typical hull cross sections” s. 84.
- **Dziób PBM-3D:** zamiast oszklonego nosa PBM-1 — gniazdo wieżyczki dziobowej (osobny obiekt `TURRET_BOW`, prosta bryła, `PIV_TURRET_BOW`) i okno bombardiera pod nią.
- Kabina pilotów: przenieś osłonę z M05.03 na nowy kadłub (dach osłony 4,27; pokład lotniczy będzie na 2,25 — sprawdź, że pod osłoną jest ≥ 2,0 m).
- Wnętrze kadłuba musi pomieścić podłogi z Z1 §4 (0,75 / 0,9 / 1,05 / 2,25) i przejścia z §6; zgłoś miejsca, gdzie skorupa zabiera prześwit.
- Otwory z Z1 §3 na razie tylko jako puste obiekty `HATCH_<nr>` / `DOOR_WT_<wręga>` w środku otworu (bez wycinania), żeby etap wnętrza miał punkty odniesienia.
- Pętle krawędzi (linie złączy) na z = 2,85 / 5,65 / 12,45 / 17,00 (grodzie), na brzegach wstawek i co ~1,2 m w P3–P5. Nic więcej z rigiem teraz.
- Budżet: `SKIN_kadlub` ≤ 60 tys. trójkątów.

## 2. Skrzydło — nowa siatka z załamaniem mewy
`SKIN_skrzydlo` jedna zamknięta siatka (jak w próbie P01), z centropłatem.
- Rozpiętość 35,97; **załamanie 4,40 m od osi**; część wewnętrzna 15°, zewnętrzna 0° (linia 30 % cięciwy); NACA 23020 → zmod. 23013; obrys i cięciwy z M05.03/P01 (dopasuj do s. 84).
- **Wysokość: oś śmigła = spód zewnętrznego płata przy załamaniu.** Ustal wysokość osi silnika z widoku z przodu s. 84 (spodziewane 4,3–4,6 m nad kilem; dziś 4,78) i opisz.
- Nasada na grzbiecie kadłuba (4,1–4,3), cięciwa przy kadłubie 7,61–12,59 (po wstawce W1). Stacja 0 skrzydła na burcie kadłuba.
- Pętle krawędzi na 12 żebrach na skrzydło (granice pasów) + na załamaniu i burcie. Budżet ≤ 40 tys. trójkątów.

## 3. Przenieś części z M05.03 bez zmian kształtu
Gondole, osłony, klapy, panele, wydechy, śmigła, pływaki i zastrzały: przesuń z silnikiem/skrzydłem (+0,42 w z i nowa wysokość). Zastrzały wydłuż/skróć do nowego płata, spód pływaka **7'-0" (2,13 m) nad kilem**, jeśli rysunek z przodu temu nie przeczy (jeśli przeczy — opisz). Usterzenie M03.38: przesuń o +0,84, nie zmieniaj.
**Popraw odwrócony kołpak** (UWAGI_M05_03 pkt 1) i dodaj test kierunku.

## 4. Usuń
`METAL`, `M0310_CONTINUOUS_WING`, oszklenie nosa PBM-1 (NOSE_*). Okna, włazy i iluminatory PBM-1 na razie pomiń — wrócą w etapie detali według s. 84/85.

## 5. Oddajesz
.blend, .glb, skrypt, rendery (przód, bok, góra ortho z nałożonym rysunkiem 50 %; 3/4 przód; 3/4 tył-dół), `validation.json` (trójkąty na obiekt, krawędzie brzegowe, długość, redan, szer. maks., wysokość osi śmigła, spód pływaka), `README.md` z listą niepewności i odchyłek od rysunku.
