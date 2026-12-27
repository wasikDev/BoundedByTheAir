# Wyjście z samolotu, spadochron, pływanie i łowienie

Kod: `game/src/Sim/PozaSamolotem.cs`, `Sim/Wedkowanie.cs`, `Gra/GraPoza.cs`, `Gra/GraRyby.cs`, `Gra/GraSpadochron.cs`, `Gra/Spadochron.cs` (siatka czaszy); test `poza_samolotem`.
Każdy gracz liczy siebie, do innych idzie zwykła poza: postawa 10 stoi, 11 łowi, 12 pływa, 13 trzyma rybę, 14 spada, 15 wisi pod czaszą, 16 stoi na lądzie, 17 siedzi w tratwie (`Gra/GraTratwa.cs`, opis w MISJA_PATROLOWA.md).
Przy 12 i 14–17 `InfoGracza.Srodek` to położenie w świecie, a `Obnizenie` napełnienie czaszy: samolot leci dalej, więc jego układ się nie nadaje.

## Wyjście i spadochron (od 2026-12-24)
- E przy włazie działa zawsze: z pracującymi silnikami, bez kotwicy, przy kołowaniu i w locie, także gdy samolot rzuca człowiekiem po kadłubie.
- Do ok. 15 kt stoi się na skrzydle. Szybciej pęd powietrza zrywa i niesie do tyłu nad ogonem (skrzydła i statecznika nie przenika się od góry).
- Każdy ma spadochron. Spacja wyrywa linkę, także w widoku z zewnątrz. Czasza wychodzi dopiero po minięciu samolotu.
- WASD: ułożenie ciała w spadaniu, ściąganie linek pod czaszą. Wiatr znosi skoczka.
- Lądowanie w wodzie, na rafie i na wysepkach. Dalej niż 200 m od samolotu E wzywa ratowników, którzy odwożą na pokład, także samolotu w locie (ułatwienie gry).
- Bez spadochronu upadek z dużej wysokości zabija; rany liczy host (`Siec.PolSkok`).
- Próba sieci: `tools/siec/proba_sieci.sh` z flagą klientów `--skacze=G1`.

**Mapa poszycia:** `assets/samolot/PBM3D_gora.bin` powstaje z `tools/models/powierzchnia_gora.py`. Po zmianie bryły modelu trzeba ją przeliczyć.
**Modele:** `tools/models/wedkarstwo.py` (7 ryb, linka ręczna).
**Zrzuty:** `--poza=tryb,x,z,yaw,pitch;…` (opis przy `PozaProba`).

## Źródła
- Instrukcja AN 01-35ED-1, sekcja IV, s. 49: wyjścia ze spadochronem to włazy dziobu, włazy burtowe i włazy z tyłu; ostrzeżenie, żeby przy przednich wyjściach nie otwierać za wcześnie, bo czasza owinie się o konstrukcję; 11 spadochronów na pokładzie.
- Opadanie 6,7 m/s policzone z równowagi oporu: czasza płaska 24 stopy (42 m²), 90 kg, Cd 0,78. Rozmiar czaszy przyjęty z pamięci, bez dokumentu.
- Linka na drewnianej listewce, haczyki i przynęty z piór: zestawy wędkarskie tratw ratunkowych z II wojny (Australian National Maritime Museum, obiekty 192968 i 157886). Wędki w nich nie było.
- Gatunki: lista ryb Wysp Marshalla podejrzewanych o ciguaterę (Hawaii Sea Grant).

## Wartości zgadnięte
- Ruch: chód po poszyciu 1,2 m/s, pływanie 0,9 i 1,5 m/s, stopień 0,35 m, skok 2,4 m/s w górę i 1,8 do przodu.
- Zerwanie z poszycia przy prędkości samolotu ponad 8 m/s, chwycenie włazu z wody do 1,5 m/s, ratownicy od 200 m.
- Spadochron: spadanie 55 m/s, wyjście czaszy 0,9 s, napełnianie 1,6 s, dryf 1,5 m/s, linka działa od 25 m wysokości, kołysanie, kształt i barwa czaszy. W teście najniższy udany skok z lotu poziomego: ok. 50 m.
- Rany: woda od 14 m/s, ląd od 7,7 m/s, śmierć coraz pewniejsza od ok. 31 m/s o wodę.
- Łowienie: rzut 4–16 m, linka 35 m, na zacięcie 1,6 s, średnio 18 s do brania o świcie i zmierzchu, 28 s nocą, 35 s w dzień (celowo szybciej niż w życiu), masy i częstość gatunków.
- Kształty i barwy ryb, długość z masy, 6 s trzymania ryby w ręku.

## Uproszczenia
- Przejście przez właz to krótkie ściemnienie. Klawisz E sam otwiera pokrywę włazu w kabinie i włazu burtowego (`Sim/Wlazy.cs`) i zostawia ją otwartą. Włazy w dachu przy s 9,5 i 13,0 nie mają pokryw w modelu. Pływakowi właz burtowy otwiera się z bliska.
- Śmigła nie ranią, a ludzie na skrzydle nie dostają pędem zaśmigłowym. Spadochronu się nie zakłada i nie widać go na plecach.
- Instrukcja nie wymienia włazów w dachu jako wyjść w locie; w grze też działają. Boty nie skaczą.
- Fizyka samolotu nie czuje ciężaru ludzi na skrzydle.
