# Nadruki przy przełącznikach pilotów

Tabliczki z opisem (po angielsku, styl jak w [NADRUKI_STANOWISK.md](NADRUKI_STANOWISK.md)) na tablicy, pulpicie, trymerach,
kwadrancie sufitowym i ścianach bocznych. Modele panelu od GPT zostają bez zmian: gra dokłada
`game/assets/kokpit/NADRUKI_PILOTOW.glb` (jedna siatka, 96 tabliczek, atlas 4096×4096).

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

## Duże tabliczki na tablicy
Treść z AN 01-35ED-1 (rozdz. II: listy przed startem i lądowaniem, pkt 17 „Diving”, manewry, wznoszenie, autopilot).
Zdjęcia nie pokazują, co było na tych tabliczkach, więc przypisanie treści do miejsca, skróty i układ są przypuszczalne.
- Instrukcja podaje dla klap raz 108, raz 110 węzłów; na tabliczkach jest 108 (powtarza się w trzech miejscach).
- Prędkości dopuszczalne (210 węzłów do 52 000 lb, 195 przy 56 000 lb) są w instrukcji oznaczone „PBM-5 preliminary”.
- To opis prawdziwego samolotu; model lotu w grze może mieć inne granice.

## Dźwigienki i klikanie
Pivoty dźwigienek pulpitu są w modelu obrócone o 90° wokół Y. `Kokpit.Dzw` obraca je wokół lokalnego Z (góra/dół; ON i UP
w górę) i odejmuje wychylenie, z którym dźwigienka została wymodelowana. Klapki ochronne (`Oslona`) otwierają się w stronę
pilota i w górę, a TEST LAMPEK i KLUCZ SYGNAŁOWY są wciskane. Punkt celowania leży 12 mm nad płytą (`ChwytDzw`), bo przy
punkcie na płycie kursor na czubku dźwigienki wychylonej w dół nie trafiał w nic albo trafiał w sąsiednią. Kąty ±25° i 12 mm
są dobrane, nie zmierzone na oryginale.

DATA CASE i MAP CASE są na przodzie teczek, pod wiekiem (miejsce przypuszczalne).

## Czytelność (2026-12-23)

Skrypt liczony na `KOKPIT_1_0.glb`. Litery rosną automatycznie do wolnego miejsca (najwyżej ×1,35), jeden rząd zawsze tak samo; są jaśniejsze.
Promień, który trafia w dźwignię albo ramę obok, nie podnosi już tabliczki (BARO SET, PROP L). Doświetlenie i ostrość z ukosa: `Gra/KokpitNapisy.cs`,
opis w NADRUKI_STANOWISK.md. Bombardier: to samo robi `napisy_na_atlas` w `dziob_bombardiera.py` (drobne litery najwyżej ×1,6).
