# Nadruki przy przełącznikach pilotów

Tabliczki z opisem (po angielsku, styl jak w [NADRUKI_STANOWISK.md](NADRUKI_STANOWISK.md)) na tablicy, pulpicie, trymerach,
kwadrancie sufitowym i ścianach bocznych. Modele panelu od GPT zostają bez zmian: gra dokłada
`game/assets/kokpit/NADRUKI_PILOTOW.glb` (jedna siatka, 87 tabliczek, atlas 4096×2048).

## Jak powstają
1. `Godot --headless --path game -- --solo --wiz-json=wiz.json` zapisuje kotwice elementów.
2. `python3 -I tools/models/nadruki_pilotow.py game/assets/kokpit wiz.json game/assets/kokpit/NADRUKI_PILOTOW.glb` (bpy 5.3).
   Teksty i miejsca są w tabeli na początku skryptu. Skrypt wypisuje tabliczki na nierównym podłożu i nachodzące na siebie.

## Źródło i przypuszczenia
Nazwy z legend AN 01-35ED-1 (rys. 14–16, 18, 19, 22). Zdjęcia w instrukcji nie pokazują treści większości tabliczek, więc
brzmienie, skróty i miejsce napisów są przypuszczalne. Bez źródła jest też przypisanie (zgodne z działaniem w grze):
- światła zewnętrzne 3–11 (SECTION, FORMATION, RUN LTS WING/TAIL, ANCHOR, BOW, TAXI, SIGNAL, MOORING),
- wyłączniki pulpitu 12 (CABIN LIGHTS, INTERPHONE, RADAR ASG, RADIO XMTR, WINDSHLD HEAT, AUTO PILOT, PITOT HEAT) i 25
  (WING FLAPS, FUEL PUMP L/R, ELEC INSTR.),
- kolejność kolorów świateł rozpoznawczych, IFF (POWER, TRANSMIT, DESTRUCT, MODE).

## Światła 10 i 11
W modelu ich osie leżały dokładnie w miejscu przełączników celownika (35) i P.D.I. (34), bez własnych dźwigienek, więc klik
w celownik albo P.D.I. trafiał w światła. `Kokpit.RozsunSwiatla` daje im dźwigienki 27 mm niżej (miejsce przypuszczalne).

## Znane braki
- DATA CASE i MAP CASE na ścianach zasłania z fotela wieko teczki.
- Dźwigienki pulpitu wychylają się na boki zamiast góra/dół (oś obrotu w modelu obrócona o 90°), dlatego klapy nie mają
  napisów UP/DOWN przy położeniach.
- Duże puste tabliczki na tablicy przyrządów (ograniczenia, listy kontrolne) dalej są puste.
