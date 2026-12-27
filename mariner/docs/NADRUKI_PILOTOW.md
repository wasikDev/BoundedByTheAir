# Nadruki przy przełącznikach pilotów

Tabliczki z opisem (po angielsku, styl jak w [NADRUKI_STANOWISK.md](NADRUKI_STANOWISK.md)) na
kwadrancie sufitowym i ścianach bocznych (trymery i burty: [BOKI.md](BOKI.md)). Modele panelu od GPT zostają bez zmian: gra dokłada
`game/assets/kokpit/NADRUKI_PILOTOW.glb` (jedna siatka, 10 tabliczek, atlas 4096×512).
Pulpit i tabliczka BOMB BAY DOORS / BOMB JETTISON mają od 2026-12-24 własne napisy: [PULPIT.md](PULPIT.md).
Tablica przyrządów ma od 2026-12-27 własne tabliczki, razem ze źródłem treści: [TABLICA.md](TABLICA.md).

## Jak powstają
1. `Godot --headless --path game -- --solo --wiz-json=wiz.json` zapisuje kotwice elementów.
2. `python3 -I tools/models/nadruki_pilotow.py game/assets/kokpit wiz.json game/assets/kokpit/NADRUKI_PILOTOW.glb` (bpy 5.3).
   Teksty i miejsca są w tabeli na początku skryptu. Skrypt wypisuje tabliczki na nierównym podłożu i nachodzące na siebie.

## Źródło i przypuszczenia
Nazwy z legend AN 01-35ED-1 (rys. 14–16, 18, 19, 22). Zdjęcia w instrukcji nie pokazują treści większości tabliczek, więc
brzmienie, skróty i miejsce napisów są przypuszczalne. Bez źródła jest też przypisanie (zgodne z działaniem w grze):
- IFF (POWER, TRANSMIT, DESTRUCT, MODE).

## Dźwigienki i klikanie
Dźwigienki pulpitu stoją w modelu prosto, `Kokpit.Dzw` obraca je wokół osi X (ON i UP w górę), `DzwBok` na boki, `DzwKrzyz` w cztery strony (śmigła). Punkt celowania leży 12 mm nad płytą
(`ChwytDzw`), bo przy punkcie na płycie kursor na czubku dźwigienki wychylonej w dół trafiał w sąsiednią. Kąty ±25° i 12 mm są dobrane.

DATA CASE i MAP CASE są na przodzie teczek, pod wiekiem (miejsce przypuszczalne).

## Czytelność (2026-12-23)

Skrypt liczony na `KOKPIT_1_0.glb`. Litery rosną automatycznie do wolnego miejsca (najwyżej ×1,35), jeden rząd zawsze tak samo; są jaśniejsze.
Promień, który trafia w dźwignię albo ramę obok, nie podnosi już tabliczki (BARO SET, PROP L). Doświetlenie i ostrość z ukosa: `Gra/KokpitNapisy.cs`,
opis w NADRUKI_STANOWISK.md. Bombardier: to samo robi `napisy_na_atlas` w `dziob_bombardiera.py` (drobne litery najwyżej ×1,6).
