# Zadanie dla Codexa: M05.01 — przeróbka M04.03 (PBM-1) na PBM-3D, część A

Pracujesz w Blenderze 5.3 na tym komputerze (serwer MCP `blender`). Modelujesz łódź latającą Martin PBM-3D Mariner (US Navy, 1944) do gry w Godot. Plany i ocenę robi Claude, zatwierdza użytkownik. Repo (tylko do czytania): https://github.com/wasikDev/BoundedByTheAir/tree/claude/project-thread-tkb1z6/mariner — przeczytaj `mariner/docs/KONTRAKT_MODELU.md`.

## Zasady (obowiązkowe)
1. **Nie nadpisuj niczego.** Źródło: plik .blend wersji M04.03 w `Documents\Codex\2026-12-04\po-cz-si-z-blenderem-za\outputs\` (scena `PBM1_M04_03_TEST`). Zapisz wynik jako NOWY folder `outputs\M05.01\` z plikiem `PBM3D_M05_01.blend`.
2. **Ogon zostaje z M03.38** (statecznik, stery, ogon kadłuba): nie przerabiaj, tylko przesuwaj, jeśli trzeba.
3. **Wszystko skryptem.** Napisz `build_m05_01.py`, który z M04.03 odtwarza M05.01 od zera (uruchamialny `blender -b --python`). Wymiary trzymaj w jednym słowniku `PARAMS` na górze skryptu; Claude będzie je poprawiał.
4. Jednostki: metry. W .blend: nos y=0, ogon w stronę -y, góra +z, prawe skrzydło +x.
5. Nie używaj generatorów 3D ani bibliotek zasobów. Tylko geometria z Pythona.
6. Każda nowa część to osobny obiekt z nazwą wg kontraktu (np. `FLOAT_L`, `FLOAT_STRUT_L_FWD`, `NACELLE_L`, `BOMBDOOR_L_FWD`, `PROP_L` + `PIV_PROP_L`). Punkt obrotu (origin) części ruchomych w osi obrotu.

## Zakres części A (wymiary z rysunku PBM-3C, Nye/SAD, s.84)
| Element | Co zrobić | Wymiar (TYMCZASOWY, w PARAMS) |
|---|---|---|
| Śmigła | 4 łopaty, Curtiss Electric, zamiast 3-łopatowych Ø3,12 m | Ø 4,62 m (15'2") |
| Pływaki | **stałe**, nie chowane: usuń/ukryj pływaki M0402, zrób pływak pod końcówką skrzydła na zastrzałach z rur opływowych (układ jak N: dwie zastrzały skośne + pionowa) | odległość pływaka od osi samolotu i wysokość zawieszenia zmierz z rzutu z przodu; dno pływaka ~0,1 m nad linią wodną przy pełnej masie |
| Gondole | **wydłużone**, wychodzą daleko za krawędź spływu; na spodzie komora bombowa z dwiema parami drzwi (osobne obiekty, zawias na krawędzi) | długość gondoli 7,62 m (25'0") od przodu osłony silnika |
| Osłona silnika | zamknięta, z klapami chłodzenia (cowl flaps) z tyłu, nie pusta skorupa | Ø zgodna z R-2600 (~1,40 m), do weryfikacji |

Rozpiętość zostaje 35,97 m (118'0"), wznios jak w M04.03.

## Czego NIE robisz w części A
- **Nie wydłużaj kadłuba.** PBM-3D jest dłuższy od PBM-1 (~24,4 m zamiast 23,5 m), ale miejsce wstawienia wstawki ustala Claude (część B, po planie wnętrza Z1).
- Bez wieżyczek, radaru, wnętrza, UV i materiałów końcowych.

## Co oddajesz (w `outputs\M05.01\`)
1. `PBM3D_M05_01.blend` i eksport `PBM3D_M05_01.glb` (Y w górę, nos Z=0, ogon +Z).
2. `build_m05_01.py` z `PARAMS`.
3. Rendery 1600×1200: przód, bok, góra, 3/4 z przodu, 3/4 z tyłu-dołu; tło jasne, ortho dla przód/bok/góra.
4. `validation.json`: liczba trójkątów na obiekt i razem, wymiary obwiedni całości, lista obiektów, ostrzeżenia (krawędzie brzegowe, odwrócone normalne, nienałożone transformacje).
5. `README.md`: co zrobiono, co zostało niepewne, które wymiary odczytałeś i skąd.

Na koniec napisz użytkownikowi krótko: ścieżkę folderu i listę niepewności. Claude obejrzy wynik w tym samym Blenderze.
