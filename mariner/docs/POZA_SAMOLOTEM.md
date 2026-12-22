# Wyjście z samolotu, pływanie i łowienie (etap 1: na kotwicy)

Kod: `game/src/Sim/PozaSamolotem.cs`, `Sim/Wedkowanie.cs`, `Gra/GraPoza.cs`, `Gra/GraRyby.cs`; test `poza_samolotem`.
Każdy gracz liczy siebie, do innych idzie zwykła poza: postawa 10 stoi, 11 łowi, 12 pływa, 13 trzyma rybę.

**Mapa poszycia:** `assets/samolot/PBM3D_gora.bin` powstaje z `tools/models/powierzchnia_gora.py`. Po zmianie bryły modelu trzeba ją przeliczyć.
**Modele:** `tools/models/wedkarstwo.py` (7 ryb, linka ręczna).
**Zrzuty:** `--poza=tryb,x,z,yaw,pitch;…` (opis przy `PozaProba`).

## Źródła
- Linka na drewnianej listewce, haczyki i przynęty z piór: zestawy wędkarskie tratw ratunkowych z II wojny (Australian National Maritime Museum, obiekty 192968 i 157886). Wędki w nich nie było.
- Gatunki: lista ryb Wysp Marshalla podejrzewanych o ciguaterę (Hawaii Sea Grant).

## Wartości zgadnięte
- Ruch: chód po poszyciu 1,2 m/s, pływanie 0,9 i 1,5 m/s, stopień 0,35 m, skok 2,4 m/s w górę i 1,8 do przodu.
- Zrzucenie do wody przy prędkości samolotu ponad 3 m/s, chwycenie włazu do 1,5 m/s, motorówka od 200 m.
- Łowienie: rzut 4–16 m, linka 35 m, na zacięcie 1,6 s, średnio 18 s do brania o świcie i zmierzchu, 28 s nocą, 35 s w dzień (celowo szybciej niż w życiu), masy i częstość gatunków.
- Kształty i barwy ryb, długość z masy, 6 s trzymania ryby w ręku.

## Uproszczenia
- Przejście przez właz to krótkie ściemnienie. Klawisz E sam otwiera pokrywę włazu w kabinie i włazu burtowego (`Sim/Wlazy.cs`) i zostawia ją otwartą. Włazy w dachu przy s 9,5 i 13,0 nie mają pokryw w modelu. Pływakowi właz burtowy otwiera się z bliska.
- Fizyka samolotu nie czuje ciężaru ludzi na skrzydle.
