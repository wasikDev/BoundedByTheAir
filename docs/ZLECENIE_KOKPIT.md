# Zlecenie: modele i tekstury kokpitu B-17F (do zrobienia na zewnątrz)

Cel wizualny: zrzuty referencyjne użytkownika z 2026-11-28/29 (widok lewego pilota, tablica, pulpit, radia w suficie, widok w tył). Kod i shadery dają już światło, niebo, chmury i świecącą farbę tarcz. Resztę różnicy robi geometria i tekstury: dziś ok. 90% powierzchni kokpitu to gładki kolor bez UV.

## Wymagania wspólne

- GLB, metry, oś Y w górę, przód samolotu = -Z, początek układu jak w obecnych modelach (R87).
- UV bez nakładania (osobny atlas na zestaw), tekstury PBR 2048 px: albedo, normal (OpenGL), ORM (occlusion, roughness, metallic). Tarcze i napisy fluorescencyjne: osobna mapa emisji (biała = świeci).
- Nazwy materiałów opisowe (`farba_ddg`, `czarna_krystaliczna`, `stal`, `skora`, `tarcza`, `farba_fluo`, `szklo`), szkło jako osobna siatka.
- Części ruchome jako osobne węzły z punktem obrotu w osi (wolanty, dźwignie, przełączniki, pokrętła, wskazówki).
- Budżet: cały kokpit do ok. 300 tys. trójkątów, drobne śruby w mapie normalnych, nie w geometrii.
- Zużycie jak na zdjęciach: farba starta do metalu na krawędziach i przy uchwytach, kurz w zagłębieniach, zacieki oleju niżej.

## Elementy (od największego efektu)

1. **Ręce pilota w rękawicach (widok z pierwszej osoby)**: przedramiona w kurtce skórzanej, ściągacz z dzianiny, brązowe skórzane rękawice; szkielet albo gotowe pozy: obie ręce na wolancie, prawa na przepustnicach, lewa na wolancie.
2. **Tablica przyrządów B-17F z UV**: płyta w czarnej farbie krystalicznej, starta, z nitami i śrubami; tabliczki (BOMB RELEASE, MARKER BEACON, RADIO CALL, BOMBER CALL / LDG GEAR DOWN / TAIL WHEEL LOCK, VACUUM, OIL PRESS), tabela poprawek wysokościomierza, instrukcja radiokompasu, tabliczka FLYING FORTRESS. Tarcze przyrządów z teksturą (ciemne, lekko brązowe tło, podziałki i cyfry jako farba fluorescencyjna w mapie emisji).
3. **Radiostacje w suficie kabiny**: skrzynka sterowania odbiorników SCR-274-N (3 pokrętła strojenia, CW/MCW, TEL A/B, INCREASE OUTPUT), skrzynka radiokompasu (skala 200–410 / 410–850 / 850–1750 kc, wskaźnik strojenia, AUDIO, LOOP L/R, OFF COMP ANT LOOP), przełącznik nadajnika, wiązki przewodów w oplocie, wtyczki.
4. **Pulpit między fotelami**: zawory odcinające paliwa i pompy (FUEL SHUT-OFF VALVE, FUEL BOOST PUMP), klapy osłon silników (COWL FLAPS ENG. NO. 1–4, Adel), czerwona dźwignia awaryjna, przepustnice T-1…T-4 z napisami, dźwignie turbo i mieszanki, tabliczka WARNING NEVER EXCEED 147 MPH WITH FLAPS DOWN.
5. **Wolanty B-17**: kształt jak w B-17F (rogi z drewna lub bakelitu, przetarte), kolumny, napis na piaście.
6. **Konstrukcja kabiny z UV**: ramy okien i wiatrochronu, wręgi i podłużnice sufitu, przewody i rurki wzdłuż ram, nity (normal), farba Dull Dark Green z przetarciami. Dziś kabina to poszycie kadłuba R87 z kolorem z shadera.
7. **Fotele pilotów**: siedzisko z poduszką spadochronu, pasy, oparcie z płytą pancerną (ślady zużycia jak na trzecim zrzucie).
8. **Tył kabiny**: stanowisko mechanika i spód wieżyczki górnej (pierścień, obecny ząbkowany pierścień jest za duży i widać go z fotela pilota jako „zęby” w suficie), skrzynie amunicji (napis USE M2 LINKS), żółte butle tlenowe, skrzynki bezpieczników, przewody.
9. **Postacie załogi z teksturami**: kurtki skórzane B-3, hełmofony, gogle, maski tlenowe, z UV (dziś jednolite kolory, z bliska wyglądają jak beżowe bryły).

## Stan (2026-11-29, R94)

- Punkty 2, 3 i 4 dostarczone jako panele R94 (tablica, panel radiowy w suficie, pulpit) i wstawione w grze (`docs/WYGLAD.md`, „Panele R94”).
- Pulpit między fotelami dostarczony jako R95 (podstawa z dźwigniami i płytą R94), wstawiony. Brakuje w nim dźwigni turbo (4 sztuki): dziś stoją jako proste dźwignie przed płytą.
- Do dorobienia w tablicy R94: ruchome części sztucznego horyzontu (karta z horyzontem, osobny węzeł z osią) i żyrokompasu (bęben kursu); dziś w tych tarczach stoją przyrządy z kompletu.
- Na tablicy R94 brak miejsca dla przełączników iskrowników, akumulatorów, chłodnic, rozcieńczania oleju, podwozia, klap, hamulca postojowego i blokady kółka ogonowego. Stoją na listwach pod tablicą. Jeśli mają być na tablicy, potrzebne gniazda `_Ruchomy` jak przy START.
- Osłona przeciwodblaskowa nad tablicą w kadłubie R87 (`R54_Oslona_Matowa`) ma kształt namiotu ze szczytem pod środkowym słupkiem. W B-17F jest niska i prawie płaska, z gumową krawędzią.

- R96 (2026-11-29): złożony kokpit (tablica R94, pulpit R95, panel sufitowy R96) wstawiony w całości, w miejscach autora. Nadal brak dźwigni turbo i ruchomych części ATT/GYRO.

## Do potwierdzenia przez użytkownika

- Kolorowe ramki wokół grup przyrządów silnikowych: są w tablicy R94 (białe, czerwona, żółta), sprawa zamknięta.
