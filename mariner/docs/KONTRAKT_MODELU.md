# Kontrakt modelu

Warunki, które musi spełnić każdy plik modelu, zanim wejdzie do gry. Claude sprawdza je w przeglądzie PR; Codex sprawdza je
automatycznie narzędziem w `tools/models/` przed otwarciem PR. Zmiana kontraktu = decyzja użytkownika w [DECYZJE.md](DECYZJE.md).

## 1. Układ i jednostki
- Metry (1 jednostka = 1 m), format glTF 2.0 binarny (`.glb`).
- Osie: **X w prawo, Y w górę, Z do tyłu**. Nos kadłuba w Z = 0, ogon w +Z. (W Godot przód to −Z, więc bez obrotu.)
- Środek układu: X = 0 w płaszczyźnie symetrii, Y = 0 na linii bazowej kadłuba (baseline z rysunku PBM-3C), Z = 0 na dziobie.
- Skala zgodna z wymiarami ze [źródeł](historia/ZRODLA.md); rozbieżności opisane w README wersji.

## 2. Nazwy obiektów (prefiksy)
| Prefiks | Znaczenie | Wymagania |
| --- | --- | --- |
| `COL_` | kolizja wnętrza i zewnętrza | tylko prymitywy: prostopadłościan, kapsuła, walec, wypukła bryła ≤ 64 wierzchołki; bez materiałów |
| `HYD_` | siatka wodna (hydrodynamika) | jedna zamknięta, szczelna bryła na element (kadłub, każdy pływak), 300–800 trójkątów łącznie, normalne na zewnątrz, kadłub do linii pokładu |
| `ST_` | stanowisko | pusty obiekt (empty): położenie oczu siedzącego, oś −Z = kierunek patrzenia; nazwa `ST_<rola>` np. `ST_pilot`, `ST_nawigator` |
| `SEAT_` | siedzisko | pusty obiekt na środku siedziska, `SEAT_<rola>` |
| `PIV_` | oś ruchomej części | pusty obiekt w osi zawiasu; dziecko = część ruchoma; zakres w README (`PIV_ster_kier: −30°…+30° wokół Y`) |
| `FX_` | kotwica efektu | pusty obiekt: wydech, rozbryzg, ogień, lufa (`FX_lufa_nos_L`) |
| `DOOR_` / `HATCH_` | drzwi, włazy | jak `PIV_`, plus stan otwarty/zamknięty w README |
| `LOD1_`, `LOD2_` | uproszczenia | ta sama nazwa bazowa co LOD0 |
| `MAT_` | nazwy materiałów | `MAT_<nazwa>`; tekstury PBR (base color, ORM, normal) |

Nazwy bez spacji i polskich znaków. Każda ruchoma część osobnym obiektem.

## 3. Budżety (do potwierdzenia pomiarem w etapie E1)
- Zewnątrz LOD0 ≤ 250 tys. trójkątów; LOD1 ≤ 80 tys.; LOD2 ≤ 20 tys.
- Wnętrze ≤ 300 tys. trójkątów na cały kadłub.
- Brak krawędzi brzegowych w siatkach widocznych z bliska (poza celowymi otworami), brak zdegenerowanych trójkątów, UV bez nakładania dla tekstur unikalnych.
- Pojedynczy plik GLB ≤ 100 MB.

## 4. Wnętrze
- Przejścia o prawdziwych wymiarach (wg rysunku PBM-3C s. 85 i Fig. 2 instrukcji AN 01-35ED-1); postać 1,80 m musi przejść tam, gdzie przechodziła załoga.
- Grodzie wodoszczelne i drzwi w nich jako `DOOR_`.
- Każde stanowisko z `ST_` i `SEAT_`.

## 5. Każda wersja zawiera
`README.md` (co zmieniono, dlaczego, na jakim źródle, czego nie sprawdzono), `build.py`, `render.py`, `validation.json`,
rendery z prawdziwego GLB (nie obrazy AI), numer wersji w nazwie pliku. Wersje testowe nie trafiają do gry.

## 6. Odbiór
Wersja wchodzi do gry, gdy: walidacja Codexa przechodzi, Claude zatwierdza w przeglądzie PR, użytkownik scala.
