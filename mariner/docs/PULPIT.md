# Pulpit pilotów: układ PBM-3D (2026-12-27)

Gałki, dźwigienki, nakrętki, osłony, lampki, gniazda, klucze i napisy pulpitu oraz tabliczki BOMB BAY DOORS / BOMB JETTISON
robi `tools/models/pulpit_osprzet.py` → `game/assets/kokpit/PULPIT.glb`. Skrypt usuwa też stary osprzęt z `KOKPIT_1_0.glb`
(zostają płyty, boki i obudowa trymerów).

Kolejność po nowym modelu kokpitu: `kokpit_1_0.py` → `kokpit_1_0_ruchome.py` → `pulpit_osprzet.py` → `tablica_3d.py` ([TABLICA.md](TABLICA.md)) → `boki_3d.py` ([BOKI.md](BOKI.md)) → import w Godocie →
`--wiz-json` → `nadruki_pilotow.py` (sufit i ściany; pulpit, tablica i burty mają napisy we własnej teksturze).

## Źródło
Instrukcja pilota PBM-3D, AN 01-35EE-1, rys. 7 i 8 (zdjęcia pulpitu z numerami 1–35) i opisy w rozdziale I. Do 2026-12-26 pulpit miał układ PBM-5
(AN 01-35ED-1, rys. 15 i 16). Instrukcja jest chroniona prawem autorskim: skanów nie wrzucać do repo.

## Standard
- Panel: czarna płyta z cienką ramką i napisami sitodrukiem (DejaVu Sans Condensed Bold), trzy wielkości liter: tytuł, opis, stan.
  Skrypt wypisuje napisy, które na siebie nachodzą.
- Dźwigienka: nakrętka sześciokątna, trzpień z główką. Kierunek ruchu według napisów na płycie: `Dzw` góra i dół, `DzwBok` na boki, `DzwKrzyz` w cztery
  strony (śmigła: AUTOMATIC w górę, MANUAL w dół, DEC/INC R.P.M. w bok).
- Osłony na zawiasie są jasne, z metalu; prawa osłona chorągiewki ma tabliczkę z napisem. Otwierają się na 150°, żeby nie zasłaniały przełącznika.
- Bezpieczniki: górny rząd (25) to guziki PUSH ON, dolny (12) to dźwigienki ON.
- Nad górną płytą stoją trzy osobne skrzynki (rys. 7: 2, 1, 23), każda we własnym układzie (`skrzynka`): nadajnik ATA ze ściętą górą, wtyczką mikrofonu
  i kluczem telegraficznym pod spodem; zapłon w jasnej skrzynce z jasną tarczą; wysoki filtr pasma z przewodami po bokach. Sięgają aż do tablicy.
- Wykończenie (`wykonczenie.py`, wymaga `pip install embreex`; wspólne dla pulpitu i tablicy, uwaga usera z 27.12 „odstają trochę jakością”): cienie w zakamarkach
  w kolorze wierzchołków i w teksturze napisów, lakier wytarty na fazach, przy brzegach tabliczek i wkrętach, plamy, rysy, marszczona farba. Kolor materiału w GLB jest
  jaśniejszy od lakieru (`zapas`), resztę oddają wierzchołki, więc bez `COLOR_0` blachy wyglądałyby za jasno.
- W miejscach 34 i 35 (P.D.I., BOMB SIGHT) są zaślepki, jak na zdjęciu.
- Gniazda (10, 13, 32) mają klapkę na sprężynie. Klucz (`PIV_PED_13_klucz`, `PIV_PED_32_klucz`) widać tylko wtedy, gdy jest w gnieździe.
- Kąty dźwigni i skok suwaka w `Kokpit.cs` i podziałki w skrypcie muszą się zgadzać: zmieniać razem.
- Układ `PIV_*`: X w prawo, Y w górę płyty, Z do pilota.

## Odstępstwa i wartości zgadnięte
- Wymiary i odstępy odczytane ze zdjęć na oko. Dolna płyta jest ściśnięta w górę, bo obudowa trymerów w modelu zasłania jej dół.
- Skrzynki: pochylenie ścianek (18°, zapłon 28°), głębokość, kolor jasnej skrzynki i czerwony guzik PULL OFF (na zdjęciu widać tylko jasną gałkę).
- Siła przetarć, brudu i cieni; szczeliny wentylacyjne, wkręty i łapy po bokach skrzynek (na zdjęciu boków nie widać).
- Kolor osłon (jasnoszary), kształt klucza i łańcuszka.
- Lampki paliwa: skrzydła L/P, komory L/P i trzy kadłubowe. Komory w grze nie mają zbiorników, więc ich lampki świecą tylko w położeniu TEST, tak samo
  piąta lampka po lewej, której instrukcja nie podpisuje. Próg zapalenia 10 % zbiornika.
- Nieczytelne na zdjęciu: podpisy wycieraczek, FLARES NO. 1 / NO. 2, drugi stan wyłącznika przelicznika torped (ALT) i TORP. LEADS.
- Rola ON/OFF/FLASH (wspólny dla świateł sekcji i szyku), błysk co 1,2 s, DIM = 25 %, wysuwanie reflektora 5 s.
- Lewa rurka Pitota zasila prędkościomierz 1. pilota, prawa 2. pilota.
- Trzy lampki z kapturkami nad dolną płytą i dwie przy zapłonie to podświetlenie pulpitu (LOWER i UPPER PANEL LIGHTS); INSTRUMENT LIGHTS = lampy
  fluorescencyjne tablicy.
- Suwak interkomu domyślnie w położeniu 3.
