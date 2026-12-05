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

## NIE poprawiaj teraz (to zadania Claude / kolejne etapy)
- **Kadłub jest za mały względem PBM-3C**: szerokość METAL 2,46 m wobec ok. 3,2 m przy krawędzi burty na rysunku; spód pływaka 2,55 m nad kilem wobec 7'-0" (2,13 m)
  i oś śmigła 4,78 m wobec ok. 4,29 m. Wszystko względem skrzydła się zgadza, więc winny jest odziedziczony kadłub PBM-1. Claude wyznaczy nowy przekrój i miejsce wydłużenia w Z1/Z3.
  Do tego czasu pływaki i silniki zostają przypięte do skrzydła, jak teraz.
- **Styk skrzydła z kadłubem** (od góry płaty schodzą się w punkt nad kadłubem, widać przewężenie): do przebudowy razem z kadłubem.
- Budżet trójkątów (905 tys., cel 250 tys.) — w etapie Z8.
