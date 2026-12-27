# Nadruki przy przełącznikach stanowisk załogi

Każdy klikalny element stanowisk mechanika, radiooperatora, nawigatora i radaru ma opis na modelu: albo napis
z modelu GPT, albo nasz nadruk. Napisy są po angielsku, w stylu tabliczek z epoki (jasne litery na ciemnej
tabliczce). Polska nazwa i stan są w tabliczce nad kursorem.

**Od 2026-12-24** tablice mechanika i stanowisko nawigatora mają napisy grawerowane na płytach (`tools/models/mechanik_v2.py`,
`nawigator_v2.py`), tak jak radio i radar. Gra ukrywa dawne nadruki tych stanowisk poza `NADRUK_FE_APU_LINKA`, a skrypty
`nadruki_atlas_fe.py`, `tarcze_fe.py` i `napisy_paliwa_fe.py` dotyczą tylko starego modelu. Treści napisów (także przypuszczalne) zostały.

## Jak powstają

1. `tools/models/nadruki_atlas_fe.py` wpisuje prawdziwe napisy w 24 puste miejsca atlasu tabliczek mechanika
   (`MAT_FE_SwitchLabels` w `STATION_FE.glb`; GPT zostawił tam kropkowane linie). Podmienia tylko obraz w GLB.
   Miejsca przypisane do przełączników mapowaniem UV → 3D → najbliższy pivot.
   Potem `tools/models/tarcze_fe.py STATION_FE.glb STATION_FE.glb` (2026-12-23) rysuje tarcze zegarów z cyframi, wypełnia
   11 tabliczek, które model miał jako kropki, i powiększa litery z punktu wyżej. Uruchamiać raz, po nim (wejście: plik sprzed tego skryptu, main f2f3413).
2. Gra zapisuje listę elementów z kotwicami: `Godot --path game -- --solo --wiz-json=wiz.json`.
3. `tools/models/nadruki_stanowisk.py` (bpy 5.3) tworzy `assets/stanowiska/NADRUKI_STANOWISK.glb` z 76 tabliczkami
   i własnym atlasem. Modele stanowisk zostają bez zmian. Miejsce liczone samo:
   - płaszczyzna panelu z najczęstszej normalnej w siatce ±3 cm wokół przełącznika,
   - obrys przełącznika (siatki pod jego pivotem) → tabliczka 3 mm pod nim, potem nad, potem z boku,
   - płasko, nie na napisie z modelu, nie na innej tabliczce, widoczna z fotela; tabliczki w rzędzie wyrównane,
   - litery 5,5 mm (radar 6,5), w ciasnych miejscach mniejsze; wyłączniki obwodów 2,8 mm w dwóch liniach.

Po zmianie modelu stanowiska: odtworzyć `wiz.json` i uruchomić oba skrypty ponownie.

## Czytelność (2026-12-23)

- Cyfry na zegarach mechanika wynikają ze skal wskazówek w grze (`KokpitMechanik.cs`), nie ze zdjęć tarcz. Zmiana skali
  w grze wymaga zmiany w `mechanik_v2.py` (dawniej `tarcze_fe.py`). Kolorowe strefy (`KokpitStrefy.cs`) leżą na zewnątrz kresek.
- `Gra/KokpitNapisy.cs`: filtr anizotropowy na wszystkich materiałach z literami oraz doświetlenie liter w dzień
  (`Doswietlenie` = 0,22, ocena na zrzutach). W nocy wygasa do zera. To ułatwienie gry.

## Opisy przypuszczalne

Źródło nazw to AN 01-35ED-1 (rys. 27 i 28 oraz listy kontrolne). Poniższe są przypuszczeniem i wymagają
sprawdzenia, gdy znajdziemy lepsze źródło (model zostawia ich miejsca bez napisu):

- **Wyłączniki obwodów mechanika (rys. 28-22, 24 szt.; nieaktualne od 2026-12-27, patrz „Tablica elektryczna PBM-3D” w `STANOWISKO_MECHANIKA.md`)**: nazwy z listy wyłączników w AN (przed startem
  i w nocy): INVERTER, COWL FLAPS, STARTER RELAY, POWER BATTERY, WING FLAP, AUX GEN, FWD HULL PWR, PROP POWER,
  FUEL TRANSFER, FUEL GAGES, PILOT INSTR., RADIO POWER, FLARE RELEASE, PANEL & FLOOD LTS (górny rząd 1–14),
  PILOT PANEL LTS, CABIN LIGHTS, LANDING LIGHTS, L WING PWR, R WING PWR, AFT HULL PWR, NAV INSTR., SPARE ×3
  (dolny rząd 1–10). Nazwy są z AN, ale **kolejność na tablicy jest przypuszczeniem**, a lista AN ma 21 pozycji,
  więc 3 ostatnie to SPARE.
- **Tabliczki przy zegarach mechanika (rys. 27)**: HEAD TEMP 1–3, OIL TEMP L/R, ENGINE RPM, FUEL FLOW PER ENGINE, FUEL LOW LEVEL
  WARNING LIGHTS, APU OIL TEMP, APU OIL PRESSURE, APU HEAD TEMP, SELECTED HULL TANK. Nazwa zegara obok, treść bez źródła.
- **Mechanik, pokrętło 37** (spoza rys. 28): LIGHT SELECTOR.
- **Nadajnik GO-9, pokrętła pomocnicze**: M.O. TUNING, I.P.A. TUNING, METER, PRESET 1–3, ANT. COUPLING, LOADING,
  P.A. BAND, M.O. BAND, BAND, TONE, SIDETONE, TEST.
- **Radar (model zastępczy v04)**: RANGE MARKS, A.F.C., S.T.C., BEACON GAIN, MARKER INT., SWEEP CENTER, SECTOR,
  DIAL LIGHT. Do poprawy po researchu APS-15.
- Pozostałe nowe nadruki opisują elementy, których działanie znamy z gry (np. RADAR POWER, GO-9 CHANNEL,
  OIL TEMP L, SZYNY mechanika wg rys. 28-15).
