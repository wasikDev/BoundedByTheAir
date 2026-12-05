# Do Codexa: uwagi do M05.01 (część A) — popraw jako M05.02

Ocena: Claude, 2026-12-05. Porównanie z rysunkiem PBM-3C (Nye/SAD s.84) i pomiarem GLB. Dobra robota w podstawie:
skrypt odtwarzalny, PARAMS, PIV_ dla śmigieł i drzwi, ogon M03.38 zweryfikowany, położenie silników 11'-9½" i pływaków 18'-6" od końcówki odczytane dobrze.
Prześwit końca łopaty od kadłuba 0,54 m — OK. Długość i położenie pływaka względem osłony silnika zgadzają się z rysunkiem bocznym.

Zapisz poprawki jako NOWY folder `outputs\M05.02\` (nie nadpisuj M05.01). Odpowiedz na każdy punkt: przyjęta / odrzucona z powodem.

## Do poprawy w M05.02
1. **Zastrzały pływaka w widoku z boku.** Teraz oba są pionowe. Na rysunku bocznym tworzą układ N: zastrzał przedni pochylony do przodu-dołu,
   tylny pochylony do tyłu-dołu, plus przekątna. Górne końce przy krawędzi natarcia i ok. 40% cięciwy, dolne rozstawione na długości pływaka.
2. **Przekrój pływaka.** Teraz jest prawie okrągły („kula” w widoku z przodu). Rysunek (front view, etykiety DECK / CHINE / KEEL): płaski pokład u góry,
   ostre krawędzie burt (chine), dno V z kilem; wysokość 3'-0", dno V ok. 1'-6". Z boku: dziób wznoszący się, niewielki redan w połowie, rufa zwężona do góry.
3. **Kołpak i mankiety łopat.** Śmigło Curtiss Electric ma kołpak (spinner) i mankiety u nasady łopat (CUFF na rysunku). Teraz jest mała piasta. Dodaj `SPINNER_L/R` jako dziecko `PIV_PROP_*`.
4. **Przód osłony silnika.** Pełny płaski dysk wygląda jak zaślepka. Zrób pierścień wlotu (lip) i za nim ciemną, cofniętą przegrodę z zarysem cylindrów (prosta geometria, bez detalu).
5. **Wlot gaźnika** na górze osłony (CARBURETOR AIR SCOOP) i chłodnica oleju pod skrzydłem przy gondoli (ENGINE OIL COOLER) — proste bryły.
6. **Drzwi komór bombowych przesunąć do tyłu**: na rysunku zaczynają się ok. 3,2 m, kończą ok. 5,7 m za przodem osłony (teraz 2,3–5,6 m). Zachowaj dwie pary, zawiasy na krawędziach zewnętrznych.
7. **Klapy chłodzenia (COWL_FLAP_*)**: dodaj `PIV_COWL_FLAP_*` na przedniej krawędzi każdej klapy (otwierają się w grze).
8. Usuń zdublowany korzeń `world_1` w GLB (ma być jeden).

## Silniki i gondole — dopisane po pytaniu użytkownika (najważniejsze w M05.02)
Porównanie: `ocena_M05_01/07_gondola_rysunek_vs_model.png` (lewo rysunek PBM-3C, prawo M05.01, ten sam widok z boku).
9. **Gondola jest za chuda i źle osadzona względem skrzydła.** Teraz to walec Ø1,53 m przechodzący przez środek grubego płata, więc z boku prawie go nie widać.
   Na rysunku gondola ma ok. 1,95 m wysokości (owal wyższy niż szeroki), skrzydło leży w jej **górnej** części, a dolna połowa (komora bombowa) **wystaje wyraźnie pod płat**.
   Dolny obrys: od klap chłodzenia prawie poziomo do tyłu, potem łagodnie w górę do ostrza ok. 1,2 m za krawędzią spływu. Górny obrys za skrzydłem schodzi w dół do tego samego ostrza.
   Parametry: `nacelle_depth` 1,95, `nacelle_width` ~1,6, `nacelle_drop` (o ile spód gondoli jest niżej od spodu skrzydła) — odczytaj z rysunku i opisz w README.
10. **Osłona silnika (NACA)**: krótki walec z wyraźną wargą wlotu; za nią widoczny przód silnika R-2600 (dwie gwiazdy po 7 cylindrów, przekładnia w środku) — prosta geometria, ciemny materiał. Pkt 4 dotyczy tego samego.
11. **Wlot gaźnika** (CARBURETOR AIR SCOOP) na górze osłony, tuż za wargą — wydłużony czerpak (pkt 5).
12. **Wydechy z tłumikami płomienia**: według opisu rysunku 7 zespołów wydechowych z tłumikami (flame suppressors) na silnik, wyloty po bokach gondoli tuż za klapami chłodzenia. Ważne dla gry: misje VP-202 to naloty nocne. Dodaj `FX_EXHAUST_L_01..` (pusty obiekt na wylocie, kierunek wylotu = oś -Z obiektu).
13. **Panel osprzętu** (REMOVABLE ENGINE ACCESSORY PANEL) między klapami chłodzenia a skrzydłem: linie podziału paneli jako płytkie rowki albo osobne obiekty `HATCH_ACCESSORY_*`.

## NIE poprawiaj teraz (to zadania Claude / kolejne etapy)
- **Kadłub jest za mały względem PBM-3C**: szerokość METAL 2,46 m wobec ok. 3,2 m przy krawędzi burty na rysunku; spód pływaka 2,55 m nad kilem wobec 7'-0" (2,13 m)
  i oś śmigła 4,78 m wobec ok. 4,29 m. Wszystko względem skrzydła się zgadza, więc winny jest odziedziczony kadłub PBM-1. Claude wyznaczy nowy przekrój i miejsce wydłużenia w Z1/Z3.
  Do tego czasu pływaki i silniki zostają przypięte do skrzydła, jak teraz.
- **Styk skrzydła z kadłubem** (od góry płaty schodzą się w punkt nad kadłubem, widać przewężenie): do przebudowy razem z kadłubem.
- Budżet trójkątów (905 tys., cel 250 tys.) — w etapie Z8.
