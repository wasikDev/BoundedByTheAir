# Standard wnętrza PBM-3D (wzorzec: kokpit 1.0, 2026-12-23)

Do tego poziomu dociągamy pozostałe przedziały: mechanik, radio, nawigator, radar, bombardier, tył.
Wzorzec w grze: `game/assets/kokpit/KOKPIT_1_0.glb`. Projekt do akceptacji usera. Liczby z kolumny „wzorzec” są zmierzone w pliku,
wartości z gwiazdką (*) to propozycje.

## 1. Zasada nadrzędna
Historyczny układ (rysunki AN, instrukcja) jest ważniejszy od ozdób. Detal musi mieć powód: łączy blachy, trzyma kabel, opisuje przełącznik.
Rzeczy bez źródła wpisujemy na listę „przypuszczenia” w opisie paczki.

## 2. Materiały
Rodziny `KP_*` z kokpitu 1.0 są wspólne dla całego samolotu. Nowego materiału nie robimy, jeśli któryś z tych pasuje.
Kolor to mnożnik liniowy mapy `Paint`.

| Rodzina | Do czego | Kolor (liniowo) | Metal | Szorstkość |
|---|---|---|---|---|
| `KP_liner` | poszycie od środka, Interior Green | 0,190 0,231 0,128 | 0,12 | 0,80 |
| `KP_rail` | wręgi, podłużnice, ramy okien i włazów | 0,136 0,187 0,099 | 0,22 | 0,68 |
| `KP_flange` | krawędzie i kołnierze wytarte | 0,320 0,359 0,205 | 0,25 | 0,68 |
| `KP_green`, `KP_primer`, `KP_shade` | skrzynki, podkład, głębokie zakamarki | 0,142 0,190 0,099 / 0,235 0,284 0,136 / 0,029 0,051 0,038 | 0,11–0,18 | 0,77–0,83 |
| `KP_black`, `KP_cast`, `KP_enamel` | czarne tablice, odlewy, obudowy | 0,037 0,045 0,038 / 0,030 0,040 0,041 / 0,025 0,037 0,030 | 0,2–0,43 | 0,61–0,79 |
| `KP_steel`, `KP_satin`, `KP_alloy` | stal, śruby, stopy | 0,36 0,38 0,36 / 0,42 0,42 0,36 / 0,26 0,30 0,27 | 0,70–0,77 | 0,33–0,49 |
| `KP_gun`, `KP_ox`, `KP_wash` | metal oksydowany, tuleje | 0,068 0,085 0,082 / 0,029 0,036 0,037 / 0,087 0,099 0,078 | 0,56–0,69 | 0,38–0,51 |
| `KP_rivet` | nity malowane | 0,307 0,334 0,194 | 0,34 | 0,54 |
| `KP_rubber`, `KP_hose`, `KP_bakelite` | guma, węże, gałki | 0,012 / 0,034 0,029 0,021 / 0,013 | 0,01–0,12 | 0,84 / 0,77 / 0,28 |
| `KP_leather`, `KP_grip` | skóra | 0,130 0,056 0,027 / 0,043 0,025 0,016 | 0,05 | 0,71 / 0,56 |
| `KP_seat`, `KP_canvas`, `KP_belt`, `KP_linen` | płótno siedzeń, pasy | 0,415 0,255 0,092 / 0,646 0,500 0,243 / 0,759 0,646 0,369 / 0,476 0,369 0,198 | 0–0,04 | 0,77–0,90 |
| `KP_red`, `KP_scarlet`, `KP_ochre` | elementy awaryjne, tlen* | 0,369 0,032 0,013 / 0,470 0,037 0,013 / 0,586 0,302 0,053 | 0,15–0,19 | 0,34–0,64 |

- Wspólne mapy: `Paint` (kolor), `Tooth` (normalne), `Gloss` (szorstkość i metal), po 1536 px, kafelkowane co **0,56 m** (ok. 27 px/cm).
  Rzut UV: `u = (x + 0,74z + 0,103y) / 0,56`, `v = (−y + 0,65z − 0,28x) / 0,56`, jednostki w metrach modelu, żeby farba biegła ciągle przez części.
  Tkaniny mają `Canvas` i `Weave` (768 px).
- Duża powierzchnia bez mapy (jednolity kolor) jest błędem. Bez map mogą być tylko drobne części: nity, śruby, gałki.
- Czysta czerń (poniżej ok. 0,02) na dużej płycie wygląda w cieniu jak dziura. Używać `KP_black` lub `KP_cast`.
- Zabrudzenie i zagłębienia: cieniowanie w kolorze wierzchołków (COLOR_0), mnożone przez kolor; w wzorcu najciemniej ok. 0,27.
- **Żadnego świecenia w pliku.** Lampki, podświetlenie i UV włącza gra, zależnie od prądu.
- Szkło przyrządów: prawie przezroczyste i ciemne (0,05 0,06 0,06, krycie 0,06), ustawia gra dla nazw z `Szklo`.

## 3. Gęstość detalu
- Nity: promień 3,8 mm, wkręty: 4,5 mm, śruby: 4 mm, zaokrąglenie krawędzi brył 2 mm (domyślne wartości generatorów GPT).
- Każdy styk dwóch blach, każda skrzynka i każdy uchwyt mają widoczne mocowanie. Kable biegną w obejmach i dochodzą do urządzenia.
- Z miejsca siedzącego gracza nie może być pustej płaszczyzny większej niż ok. 30 × 30 cm* bez wręgi, nitów, tabliczki albo osprzętu.
- Detal tylko tam, gdzie gracz podchodzi. Za meblami i pod podłogą nic.

## 4. Napisy i tarcze
- Tarcza: jasne cyfry na czarnym tle, wspólny atlas 4096 px. **Skala rysowana z tych samych wzorów, z których gra rusza wskazówką**
  (dla kokpitu: `tools/models/kokpit_1_0_tarcze.py` i `Kokpit.cs`). Tarczy nie rysujemy „na oko”.
- Każdy klikalny element ma opis czytelny z fotela. Tabliczka leży 0,5 mm nad blachą i nic jej nie zasłania.

## 5. Budowa pliku
- Jeden GLB na stanowisko, we współrzędnych samolotu: X w prawo, Y w górę od stępki, Z od dziobu do tyłu, metry.
- Ruchome części są osobnymi węzłami z osią w początku węzła; **istniejących nazw** (`PIV_*`, `INST_*`, `PED_*`, `QUAD_*`, `SPOT_*`) **nie zmieniamy**.
- Wszystko nieruchome scalone według materiału w dwa węzły: `<STANOWISKO>_BAZA` (bryły, rzuca cień, widać zawsze) i `<STANOWISKO>_DETAL`
  (nity, kable, śruby; bez cienia, znika powyżej 14 m).
- Stara wersja części jest usuwana z modelu, nie chowana pod nową. Żadna bryła nie wystaje przed płytę z napisami i nie przecina innej na widoku.
- Nic nie wychodzi za poszycie: wykładzina co najmniej 8 mm pod nim (sprawdzić też zrzutem z zewnątrz).
- Materiały i obrazy bez powtórzeń.

| Budżet | Kokpit 1.0 (wzorzec) | Inne stanowisko* | Przejścia i tył* |
|---|---|---|---|
| trójkąty | 498 tys. | do 250 tys. | do 120 tys. |
| prymitywy (rysowania) | 389, w tym 72 nieruchome | do 200 | do 60 |
| nowe tekstury | 15 obrazów | tylko tarcze i napisy, reszta wspólna | brak nowych |

Wydajność kokpitu na prawdziwej karcie graficznej nie jest jeszcze zmierzona. Po pomiarze budżet może się zmienić.

## 6. Odbiór stanowiska
1. Wszystkie nazwy węzłów używane przez grę istnieją (log gry: „elementów klikalnych N z N”, brak nowych pozycji na liście „bez miejsca w modelu”).
2. Wskazówki pokazują na skali tę samą wartość, którą podaje gra.
3. Zrzuty z miejsca gracza: dzień, noc, noc z lampami; do tego zbliżenie na napisy i ujęcie z wychylonymi dźwigniami.
4. Brak dziur, migotania nałożonych płyt, zasłoniętych tabliczek, jednolitych płaskich plam i świecenia bez prądu.
5. Lista przypuszczeń i ocena usera przed scaleniem.

## 7. Przypuszczenia w kokpicie 1.0
Zielone łuki na przyrządach silnikowych i łuk ciśnienia oleju, dokładne odcienie farb i zużycie, zielone boki skrzyni pulpitu,
tabliczka „PBM • 3D”, odległość znikania detalu (14 m), krycie szkła przyrządów, rozmieszczenie nitów i wiązek kabli (praca GPT).
