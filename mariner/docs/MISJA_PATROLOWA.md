# Misja patrolowa (pre-alfa, 5 graczy)

Cel: dać całej załodze wspólne zadanie na jeden lot.

1. **Odprawa** – samolot na wodzie przy tenderze, **zimny** (wszystko wyłączone; rozruch prowadzi wiersz TY, lista w `game/src/Sim/ListaRozruchu.cs`,
   szybki start do prób: `--start=gotowy`). Na ekranie rozkaz: sektor (namiar z bazy co 10°, 70–110 km).
2. **Patrol** – po oderwaniu od wody. Nawigator prowadzi do sektora, radar szuka (SEARCH, strojenie ~30%, nadawanie).
   Radio prowadzi nasłuch: okręt nadaje co kilka minut Morse'em kaną na 380–520 kHz; radiooperator namierza go ramą DZ (klawisz B),
   nawigator dostaje linię namiaru na arkuszu i z dwóch namiarów wyznacza kurs na okręt (`STANOWISKO_RADIA.md`, `src/Sim/NasluchWroga.cs`).
3. **Kontakt** – echo okrętu na PPI (zasięg zależy od wysokości: horyzont radarowy) albo okręt w odległości < 9 km.
4. **Zameldowano** – radiooperator wysyła depeszę do bazy (4235 kHz) i dostaje odpowiedź.
   **Atak na okręt**: razem z potwierdzeniem przychodzi ROZKAZ ATAKU (`Misja.KrokAtaku`, `Sim/SystemyAtak.cs`). Piloci włączają celownik (pulpit 35), P.D.I. (34) i wkładają klucz bomb (32),
   bombardier przygotowuje tablicę i zaznacza okręt (B, LPM), pilot leci wg P.D.I.; można też użyć torped. Po każdym zrzucie jest ocena: trafienie, wybuch przy burcie albo pudło z odległością i kierunkiem.
   Atak kończy się, gdy okręt tonie, gdy nie ma już bomb ani torped, albo po odejściu 20 km (11 Mm) od okrętu (bez zrzutu = „atak zaniechany”).
   Okręt się broni: działa 8 cm od 6 km, 25 mm od 2,2 km (`OBRONA_OKRETU.md`, test `obrona`).
   Radiooperator melduje wynik (SUNK / DAMAGED / NO HITS, koniec listy depesz). Wynik jest w raporcie z lotu. Bota-bombardiera nie ma.
   Sieć: `Tel.Atak` (277) = stan + 8 (wynik czeka na depeszę) + 16·kod IFF. Test: `misja_cala`. Zgadnięte: 20 km, progi ocen.
5. **Powrót** – baza bliżej niż 30 km (radiolatarnia BZ 355 kHz albo BEACON radaru).
6. **Kotwiczenie** – po wodowaniu (< 5 km od bazy, < 10 kt; tu zamykany jest raport lądowania) trzeba podejść do tendera (≤ 1,2 km), zwolnić poniżej 6 kt i rzucić kotwicę (**Insert**, piloci; ponownie = podniesienie). Gdy kotwica leży i samolot stoi (< 3 kt; lina może być luźna), po 15 s misja się kończy.
7. **Koniec** – podsumowanie: czasy etapów, zużyte paliwo, a u wszystkich raport z lotu (klawisz O, `OMOWIENIE_PO_MISJI.md`).
   Powrót bez kontaktu albo bez meldunku też kończy lot (po oddaleniu od bazy > 15 km, wodowaniu i zakotwiczeniu): raport „zadanie wykonane częściowo”.

F2 po zakończeniu = nowy lot od bazy, nowy sektor. Okręt (8 kt, losowy kurs) i tender są proceduralnymi bryłami (`src/Gra/Okrety.cs`), do podmiany na modele.

Stan misji liczy host (`src/Sim/Misja.cs`), klienci dostają go w telemetrii (Tel 113–120).

Flagi do testów: `--przy_celu=km` (lot 1500 ft, km na zachód od okrętu, kurs 90°).
Test sieci na jednym komputerze: host i klienci z `--headless --max-fps 30`, klienci `--polacz=127.0.0.1 --stanowisko=copilot|radio|engineer|radar|navigator`.

## Zmiana pogody w locie
Między 12 a 25 minutą misji (z ziarna; `--zmiana_pogody=s` do prób) po wzlocie przechodzi front: `Pogoda.Zmien` płynnie (5 min) przeprowadza parametry
(pokrycie, podstawa, widzialność, wiatr, morze, deszcz) do innego układu — pasat psuje się częściej, niż poprawia się burza. Pole chmur zostaje (bez skoku),
wszyscy dostają meldunek „Pogoda: …”, depesza WX bazy od razu podaje nowy układ. Sieć: `Tel.Pogoda` = baza·100 + źródło·10 + cel, `Tel.PogodaPostep` 258, `Ile` = 259.

## Kotwica (Samolot.KotwicaPrzelacz / KotwicaSily)
Każdy lot z wody zaczyna się na kotwicy (inaczej wiatr zniósłby samolot podczas rozruchu). Obsługa wybiera ją sama, gdy ciąg jednego silnika
przekroczy 5 kN (gaz ponad wolne obroty), albo pilot klawiszem 4 / Insert.

Dziób (oczko 1,3 m nad stępką), lina 48 m, głębokość 12 m, sprężyna 4 kN/m + tłumienie 6 kN·s/m (lina z łańcuchem zwisa, od 2026-12-24), trzyma do 18 kN — powyżej kotwica ciągnie się po dnie (0,6 m/s).
Wartości zgadnięte (brak danych kotwicznych w instrukcji). Rzucić można tylko na wodzie poniżej 6 kt; oderwanie od wody zwija kotwicę. Tel.Kotwica (259): bit 0 opuszczona, 1 napięta, 2 „wodowano”. Test: `kotwica`.
Wiatr na kadłub na wodzie daje w modelu małe siły (70 kt przesuwa samolot o ok. 14 m), więc napięcie liny bierze się głównie z szarpnięć i fali.

## Prowadzenie załogi (Sim/Prowadzenie.cs)
Tryb nauki: po zrobieniu listy stanowiska wiersz TY podaje bieżące zadanie radaru, radia, bombardiera i pilotów, a wiersz MISJA położenie sektora względem dziobu.
Położenie okrętu jest podawane tylko, gdy ma go radar na ekranie albo widać go z okien. Rozkaz i instrukcje stanowisk: klawisz L (`Gra/Checklisty.cs`).
Tel.CelKt 278 (prędkość okrętu do wyprzedzenia torpedy), `Ile` = 279. Test: `prowadzenie`. Zrzuty: `--checklista=N` otwiera stronę N (od 0).
Zgadnięte: okno zrzutu torpedy 900–1500 m, celność ±2°, podejście bombardiera od 8 km.

## Ponton ratunkowy (Sim/Ponton.cs)
Piloci: **End** — rzut tratwy prawą burtą (tylko na wodzie < 6 kt; lina 12 m) albo zebranie (przy samolocie lub w promieniu 15 m); **Delete** — odcięcie liny (tratwa dryfuje z wiatrem, ok. 3,5 % jego prędkości).
Ruszenie z pontonem na holu (> 8 kt) zrywa linę i ponton jest stracony. Bryła proceduralna (Gra/Okrety.cs), Tel 260–263 (stan, X, Z, kurs), `Ile` = 264. Test: `ponton`.
Wartości zgadnięte: położenie luku (1,3; 2,4; 6,0) m w modelu, lina 12 m, dryf 3,5 %. Tratwa dostaje załogę dopiero w lądowaniu awaryjnym (następny PR).

## Wodowanie awaryjne (Sim/Misja.cs: KrokAwaryjny)
Samolot siada na wodzie > 5 km od bazy w trakcie misji (po min. 60 s) → tryb awaryjny, raport lądowania zamknięty jak przy zwykłym wodowaniu.
- **SOS**: radio nadaje „SOS DITCHING” / „MAYDAY GOING DOWN” (4235 kHz); po potwierdzeniu bazy Dumbo przylatuje po 15 min + odległość/150 kt (tyle samo, co {ETAR} w depeszy). Bez SOS po 60 min nikt nie szuka → NIEODNALEZIENI.
- **Zatonięcie**: woda w kadłubie > 7 t albo dno rozbite → odliczanie 240 s (spada, gdy zagrożenie minie, np. pompa zęzowa / uszczelnienie); samolot nie tonie fizycznie, tylko w misji.
- **Ponton**: End rzuca tratwę, **Kp0** — cała załoga (5) przechodzi do pontonu (musi być ≤ 15 m od samolotu; lina odcięta). Załoga w pontonie przeżywa zatonięcie; bez niej → ZATONĘLI.
- Koniec: Dumbo (URATOWANI), zatonięcie bez pontonu (ZATONĘLI) albo brak SOS (NIEODNALEZIENI). HUD: Tel.Awaryjne 264 (bity: awaryjne, zalewa, w pontonie, zatonął), Tel.RatunekZa 265, `Ile` = 266. Test: `awaryjne`.
Wartości zgadnięte: próg wody 7 t, 240 s do zatonięcia, 60 min bez SOS. Awatary nie przenoszą się fizycznie do tratwy (abstrakcja). F2 w locie nad morzem też wywoła tryb awaryjny (reset w miejscu).

Klawisze zastępcze (od 2026-12-22): 4 = Insert, 5 = End, 6 = Delete, 7 = Home, 0 = Kp0.
