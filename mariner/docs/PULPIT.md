# Pulpit pilotów: jeden standard osprzętu (2026-12-24)

Gałki, dźwigienki, nakrętki, osłony, lampki, gniazda, klucze i napisy trzech płyt pulpitu oraz tabliczki BOMB BAY DOORS / BOMB JETTISON
robi `tools/models/pulpit_osprzet.py` → `game/assets/kokpit/PULPIT.glb`. Skrypt usuwa też stary osprzęt z `KOKPIT_1_0.glb`
(zostają płyty, boki i obudowa trymerów).

Kolejność po nowym modelu kokpitu: `kokpit_1_0.py` → `kokpit_1_0_ruchome.py` → `pulpit_osprzet.py` → import w Godocie →
`--wiz-json` → `nadruki_pilotow.py` (tablica i ściany; pulpit ma napisy we własnej teksturze).

## Standard
- Panel: czarna płyta z ramką i napisami sitodrukiem (DejaVu Sans Condensed Bold), trzy wielkości liter: tytuł, opis, stan. Napis nie leży pod
  dźwignią; skrypt wypisuje napisy, które na siebie nachodzą.
- Dźwigienka: nakrętka sześciokątna, kulisty trzpień. Pokrętło: karbowany bakelit z kreską i podziałką. Lampka: czerwona soczewka w oprawie.
- Czerwona osłona na zawiasie: chorągiewki, flary, torpedy. Otwiera się na 150°, bo przy 105° zasłaniała przełącznik oczom pilota.
- Klucz odpalania torpedy i bomb (`PIV_PED_13_klucz`, `PIV_PED_32_klucz`) widać tylko wtedy, gdy jest w gnieździe.
- Kąty dźwigni w `Kokpit.cs` i podziałki w skrypcie muszą się zgadzać: zmieniać razem.
- Układ `PIV_*`: X w prawo, Y w górę płyty, Z do pilota.

## Źródło
AN 01-35ED-1, rys. 16 (rozmieszczenie i numery 1–35) i rys. 15 (22: dźwignia z kulką na łuku, 24: uchwyt T).

## Odstępstwa i wartości zgadnięte
- Wymiary części odczytane ze zdjęć na oko; kształt klucza (wtyk, łańcuszek, blaszka) i czerwony kolor osłon bez źródła.
- Lampki paliwa: po lewej cztery progi 40/25/15/8 % (tak działa gra; w instrukcji są tam WING i BOMB BAY TANKS), po prawej trzy
  zbiorniki kadłubowe. Zapalają się przy 10 % zbiornika (próg zgadnięty). Piąta lewa lampka i piąty bezpiecznik pominięte, bo nic w grze nie robią.
- Światła zewnętrzne w jednym rzędzie, razem z SIGNAL i MOORING. Brzmienie części napisów jak w [NADRUKI_PILOTOW.md](NADRUKI_PILOTOW.md).
- Wybierak śmigła jest pokrętłem o czterech położeniach (DEC / FIXED / AUTO / INC), nie dźwigienką.
- BOMB BAY DOORS: opis położeń NORMAL / EMERG. i wychylenie ±38° zgadnięte.

Gniazdo i zrzut torped są jak w samolocie na dole pulpitu po stronie pilota; z wyprostowanej pozycji zasłania je siedzisko, trzeba się
przechylić w prawo (Num 6).
