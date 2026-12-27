# Przednia szyba pilotów z trzech pól (2026-12-27)

`tools/models/szyba3.py <PBM3D_SZYBA3.glb> <PBM3D_gra.glb> <KOKPIT_1_0.glb>` wstawia części z pliku GPT w miejsce dawnej szyby z czterech pól.
Uruchamiać po `boki_3d.py`, raz; przy powtórce najpierw przywrócić oba pliki sprzed skryptu. Wymaga pakietów `scipy` i `embreex`.

`tools/models/poszycie_szyby.py <PBM3D_gra.glb>` (raz, po `szyba3.py`) podnosi poszycie nosa do dolnej ramy: przy słupkach o 7,5 cm, z łagodnym
zejściem na 0,7 m do przodu. UV bez zmian, więc pasują zarówno mapy RC5C, jak i RC5E.

## Źródło
Instrukcja pilota PBM-3D, AN 01-35EE-1, rys. 6 i 10 (chroniona prawem autorskim, skanów nie wrzucać do repo): trzy pola, rozchylone słupki,
gładka ciemna osłona nad tablicą (zastąpiona nową obudową, gdy tablica poszła wyżej: `tablica_wyzej.py`, TABLICA.md).

## Gdzie trafiają części
- Szkło: `SZYBY` (pięć osobnych tafli, więc pęknięcia zatrzymują się na ramach). Ramy i nity od zewnątrz: `STATYKA`, materiały `MAT_Canopy_*`.
- Ramy od środka, osłona i nity w kabinie: `KOKPIT_DETAL`, farby `KP_*`; cienie w kolorze wierzchołków.
- Wycieraczki `PIV_WYCIER_L/P`: nowe miejsce i oś (w `extras`), zakres bez zmian 0–112°.
- Zniknęły: zielona osłona nad tablicą z drobiazgami i silniczkami wycieraczek oraz środkowy słupek.

## Sprawdzone
Otwór w kadłubie jest zakryty (promienie z sześciu miejsc kabiny), kołnierz leży do 1,3 mm od jego krawędzi, guma piór idzie 4,4 mm nad szkłem
i nie dotyka ram, belka sufitowa kończy się 6,8 mm pod szkłem dachu.

## Zgadnięte
Szerokość pól i ram, przekroje profili, rozstaw nitów, zagięcia osłony, listwy, miejsce wycieraczek, kolory.
Osłona jest wyższa niż na rys. 6, bo kształt nosa i wysokość tablicy zostały bez zmian.
