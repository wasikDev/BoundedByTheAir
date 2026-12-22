# Przegląd stanowisk załogi (2026-12-22)

Zrzuty z miejsca każdego gracza w dzień i w nocy (12 foteli, ok. 50 ujęć). Powtórzyć: `--ujecia=lista.txt` (opis w `game/src/Gra/GraUjecia.cs`).

## Poprawione

| Stanowisko | Było | Jest |
|---|---|---|
| Mechanik | tabliczki CARBURETOR AIR / MIXTURE CONTROL / SUPERCHARGER SPEED i tarcze zaworów paliwa czarne na czarnym (kolor materiału 0,004 × atlas) | napisy z atlasu czytelne; dwie puste tabliczki paliwa mają położenia zaworów (`tools/models/napisy_paliwa_fe.py`) |
| Wieżyczki | w celowniku pomarańczowa plama zasłaniająca cel | przejrzysta szybka, kropka i okrąg 50 mil stoją na celu przy ruchu głowy |
| Radar | podkładka z dziennikiem wcięta w iluminator | podkładka niżej, okno odsłonięte |
| Nawigator | nocą lampy prześwietlały arkusz na biało; CHARTS do góry nogami | lampy zależne od przyzwyczajenia oka, napis obrócony |
| Bombardier, wieżyczki | wiersz TY: „usiądź przy stanowisku”, choć gracz siedzi | własne zadania |
| Ekran | rozkaz i meldunki na danych lotu i panelu radia; lista botów na opisie km; jasne litery na jasnych płytach | napisy rozsunięte, obrys liter |
| Tryb nauki | nocą pierścień biały i oślepiający | stała jasność |

**Wartości zgadnięte:** wzór i barwa znaku celownika (kropka 2,8 mil, okrąg 50 mil, kreski do 72 mil), treść dwóch tabliczek
na tablicy paliwa, osłabienie lamp nawigatora w nocy (1/adaptacja).

## Propozycje (większe, niewykonane)

1. **Bombardier**: przedział dziobowy to bryły zastępcze (deski siedzisk, czarne pudła, prosty słupek celownika), nic do obsługi poza **B**.
   Nowy model: celownik na podstawie, skrzynka przełączników bomb, siedzisko, okno celowania.
2. **Wieżyczki**: komory km i skrzynki amunicji to gładkie bryły bez faktury, tuż przy oczach zajmują ok. połowy widoku.
   Nowe km .50 z zamkiem i taśmą, obudowa celownika, rękojeści.
3. **Dane lotu na ekranie** (blok w lewym górnym rogu) domyślnie tylko u pilotów, reszta pod F10: każde stanowisko ma swoje przyrządy.
