# Tablica pilotów: układ PBM-3D (2026-12-27)

Tablicę przestawia `tools/models/tablica_3d.py`: zegary, szkła i śruby z `KOKPIT_1_0.glb` trafiają w miejsca z instrukcji PBM-3D razem z węzłami
wskazówek, a tabliczki, boczne pola, lampy fluorescencyjne i blokada wyrzutników idą do `game/assets/kokpit/TABLICA.glb`.

Kolejność po nowym modelu kokpitu: `kokpit_1_0.py` → `kokpit_1_0_ruchome.py` → `pulpit_osprzet.py` → `tablica_3d.py` → `boki_3d.py` → `wolanty_gpt.py` → `szyba3.py` → `tablica_wyzej.py` → import w Godocie →
`--wiz-json` → `nadruki_pilotow.py`. Położenia zmienia się w tabeli `MIEJSCA`, ale na świeżym `KOKPIT_1_0.glb`: drugie uruchomienie nie rusza zegarów.

## Wysokość pod szybą
`tools/models/tablica_wyzej.py <assets/kokpit> <PBM3D_gra.glb> <PBM3D_OBUDOWA3.glb>` (raz, po `szyba3.py`) podnosi tablicę, jej osprzęt i pulpit o 10 cm, żeby szyba zaczynała się
tuż nad górnym rzędem zegarów jak na rys. 6. Obudowę (osłona pod szybą, zakończenia przy
burtach, dolne wzmocnienie z przewodami, podstawa pulpitu, śruby i nity) wykonał GPT: części `OBUD3_*`, w grze osobne powierzchnie `KOKPIT_DETAL` z farbami `KP_*`
i cieniami w kolorze wierzchołków. Zastępuje ona wysoką osłonę z `szyba3.py`, daszek i dawne obrzeża tablicy.
Podłokietniki skrócone o ok. 12 cm, bo zasłaniały suwak interkomu; kolumna wolantu idzie od siebie o 8° zamiast 9°, bo dalej dotyka zegarów.
Dalsze zmiany `TABLICA.glb` i `PULPIT.glb` ze skryptów wymagają ponownego podniesienia: przywrócić pliki sprzed skryptu i puścić cały łańcuch.

Ocena, nie źródło: 10 cm, przekroje i zagięcia obudowy, pokrywki, przebieg przewodów, żebra podstawy, rozstaw nitów, odcień blachy.

## Źródło
Instrukcja pilota PBM-3D, AN 01-35EE-1, rys. 6 (zdjęcie tablicy z numerami 1–35) i opisy w rozdziale I. Wcześniej tablica miała układ PBM-5
(AN 01-35ED-1, rys. 15). Instrukcja jest chroniona prawem autorskim: skanów nie wrzucać do repo.

## Numery
Kod gry i model trzymają dawne nazwy węzłów (`INST_nn`, `PIV_NEEDLE_nn` z PBM-5). Napisy w grze podają numery z rys. 6 PBM-3D.

| Rys. 6 | Co to jest | Węzeł |
|---|---|---|
| 1, 2, 3 | pilot: prędkościomierz, zakrętomierz, wariometr | `INST_01`, `INST_23`, `INST_03` |
| 4 | lampki progu wysokości radiowej | `INST_11` |
| 5, 7, 9 | ciśnienie ładowania, lewy i prawy obrotomierz | `INST_07`, `INST_08`, `INST_35` |
| 6, 28 | żyrokompas i horyzont autopilota | `INST_06`, `INST_28` |
| 8 | gniazdo celownika torpedowego | `TABLICA.glb` |
| 10, 11 | synchroskop, podciśnienie | `INST_36`, `INST_10` |
| 12, 13, 14, 15 | 2. pilot: prędkościomierz, wysokościomierz, zakrętomierz, wariometr | `INST_12`, `INST_13`, `INST_16`, `INST_15` |
| 16, 17 | radiowysokościomierz: próg i wskaźnik | `INST_20`, `INST_04` |
| 18 | blokada wyrzutników bomb i torped | `PIV_TAB_18_1`, `PIV_TAB_18_2` |
| 19, 35 | lampy fluorescencyjne | `TABL_SWIETLOWKA_L/P` |
| 20, 21, 23 | pilot: wysokościomierz, kompas zdalny, sztuczny horyzont | `INST_19`, `INST_21`, `INST_02` |
| 22, 24 | drzwi komór i zrzut awaryjny | `PULPIT.glb` |
| 25 | zegar | `INST_05` |
| 26, 27, 29 | autopilot: blokada kursu, zawory prędkości, blokada horyzontu | `INST_26`, `INST_27`, `INST_29` |
| 30, 31, 33 | klapy, temperatura zewnętrzna, ciśnienie oleju autopilota | `INST_09`, `INST_30`, `INST_31` |
| 32, 34 | 2. pilot: kompas zdalny, kompas magnetyczny | `INST_32`, `INST_33` |

Usunięte, bo PBM-3D ich nie ma: horyzont 2. pilota, wskaźnik ślepego lądowania, lampka markera, zaślepka radiokompasu, skrajne lampy UV.

## Działanie
- Synchroskop: strzałka stoi przy równych obrotach, a obraca się w stronę FAST, gdy lewy silnik kręci się szybciej.
- RACK LOCK (18): dźwignia w górę = UNLOCK (domyślnie). W dół trzyma ładunek: BOMB blokuje bomby bombardiera i salwę pilotów, TORP. torpedy.
  Gra pisze, dlaczego nic nie spadło.
- INSTRUMENT LIGHTS (pulpit 6) włącza obie lampy fluorescencyjne. Świeci wtedy farba cyfr, kresek i wskazówek (blada zieleń), a tło tarcz i blachy zostają ciemne: maskę farby
  gra liczy z atlasu tarcz przy pierwszym włączeniu (`Kokpit.MaskaFarby`). W dzień efekt zanika.

## Odstępstwa i wartości zgadnięte
- Położenia zegarów odczytane ze zdjęcia na oko (ok. 0,93 mm na piksel skanu). Zegary 31 i 33 pomniejszone do 86 %.
- Treść tabliczek jest na zdjęciu przeważnie nieczytelna. Teksty ułożono z liczb i list z AN 01-35ED-1 (PBM-5): prędkości, listy przed startem i lądowaniem,
  ostrzeżenia. „NAVY 48” to znak wymyślony.
- Blokada wyrzutników: dwie osobne dźwignie, ich wygląd i napisy. Instrukcja podaje tylko, że w górze jest odblokowana.
- Barwa i jasność farby pod lampami oraz to, jak mało fioletu widać na blasze (`JasnoscFarby`, `FarbaUv`, `PoswiataUv`).
- Kształt, średnica, miejsce i jasność lamp fluorescencyjnych. Punkt światła w grze stoi 23 cm przed tablicą, bo gra nie liczy odbić.
- Opis i kolejność kolorów lampek progu (BELOW, ON LIMIT, ABOVE).
- Żyrokompas (6) ma pełną różę zamiast okienka z podziałką, a kompasy zdalne jedną wskazówkę-gwiazdę: zostały tarcze z poprzedniego modelu.
