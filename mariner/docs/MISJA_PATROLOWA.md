# Misja patrolowa (pre-alfa, 5 graczy)

Cel: dać całej załodze wspólne zadanie na jeden lot.

1. **Odprawa** – samolot na wodzie przy tenderze, **zimny** (wszystko wyłączone; rozruch prowadzi wiersz TY, lista w `game/src/Sim/ListaRozruchu.cs`,
   szybki start do prób: `--start=gotowy`). Na ekranie rozkaz: sektor (namiar z bazy co 10°, 70–110 km).
2. **Patrol** – po oderwaniu od wody. Nawigator prowadzi do sektora, radar szuka (SEARCH, strojenie ~30%, nadawanie).
   Radio prowadzi nasłuch: okręt nadaje co kilka minut Morse'em kaną na 380–520 kHz; radiooperator namierza go ramą DZ (klawisz B),
   nawigator dostaje linię namiaru na arkuszu i z dwóch namiarów wyznacza kurs na okręt (`STANOWISKO_RADIA.md`, `src/Sim/NasluchWroga.cs`).
3. **Kontakt** – echo okrętu na PPI (zasięg zależy od wysokości: horyzont radarowy) albo okręt w odległości < 9 km.
4. **Zameldowano** – radiooperator wysyła depeszę do bazy (4235 kHz) i dostaje odpowiedź.
   **Atak na okręt**: razem z potwierdzeniem przychodzi ROZKAZ ATAKU (`Misja.KrokAtaku`, `Sim/SystemyAtak.cs`). Bombardier włącza celownik (MASTER na tablicy bomb), piloci wkładają klucz bomb (pulpit 32),
   bombardier przygotowuje tablicę i zaznacza okręt (B, LPM), pilot leci wg P.D.I.; można też użyć torped. Po każdym zrzucie jest ocena: trafienie, wybuch przy burcie albo pudło z odległością i kierunkiem.
   Atak kończy się, gdy okręt tonie, gdy nie ma już bomb ani torped, albo po odejściu 20 km (11 Mm) od okrętu (bez zrzutu = „atak zaniechany”).
   Okręt się broni: działa 8 cm od 6 km, 25 mm od 2,2 km (`OBRONA_OKRETU.md`, test `obrona`).
   Radiooperator melduje wynik (SUNK / DAMAGED / NO HITS, koniec listy depesz). Wynik jest w raporcie z lotu. Bota-bombardiera nie ma.
   Sieć: `Tel.Atak` (277) = stan + 8 (wynik czeka na depeszę) + 16·kod IFF. Test: `misja_cala`. Zgadnięte: 20 km, progi ocen.
5. **Powrót** – baza bliżej niż 30 km (radiolatarnia BZ 355 kHz albo BEACON radaru).
6. **Kotwiczenie** – po wodowaniu (< 5 km od bazy, < 10 kt; tu zamykany jest raport lądowania) trzeba podejść do tendera (≤ 1,2 km), zwolnić poniżej 6 kt i rzucić kotwicę (**Insert**, piloci; ponownie = podniesienie). Gdy kotwica leży i samolot stoi (< 3 kt; lina może być luźna), po 15 s misja się kończy.
7. **Koniec** – podsumowanie: czasy etapów, zużyte paliwo, a u wszystkich raport z lotu (klawisz O, `OMOWIENIE_PO_MISJI.md`).
   Potem motorówka zabiera załogę do bazy, a oficer omawia i ocenia lot (`BAZA_LADOWA.md`, „Koniec misji”).
   Powrót bez kontaktu albo bez meldunku też kończy lot (po oddaleniu od bazy > 15 km, wodowaniu i zakotwiczeniu): raport „zadanie wykonane częściowo”.

F2 po zakończeniu = nowy lot od bazy, nowy sektor. Okręt (8 kt, losowy kurs) i tender są proceduralnymi bryłami (`src/Gra/Okrety.cs`), do podmiany na modele.

Stan misji liczy host (`src/Sim/Misja.cs`), klienci dostają go w telemetrii (Tel 113–120).

Flagi do testów: `--przy_celu=km` (lot 1500 ft, km na zachód od okrętu, kurs 90°).
Test sieci na jednym komputerze: host i klienci z `--headless --max-fps 30`, klienci `--polacz=127.0.0.1 --stanowisko=copilot|radio|engineer|radar|navigator`.

## Zmiana pogody w locie
Między 12 a 25 minutą misji (z ziarna; `--zmiana_pogody=s` do prób), po wzlocie, zaczyna nadciągać front: najpierw tężeje wiatr, po ok. 5 min widać
chmury na horyzoncie, po ok. 10 min samolot w nie wchodzi. Po burzy pogoda się potem przejaśnia. Szczegóły i tabela czasu: `POGODA.md`.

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
Ruszenie z pontonem na holu (> 8 kt) zrywa linę i ponton jest stracony. Bryła proceduralna (Gra/TratwaWizual.cs), Tel 260–263 (stan, X, Z, kurs). Testy: `ponton`, `toniecie`.
Od 2026-12-27: tratwy leżą według instrukcji PBM-3D w przedziale agregatu, więc idą przez prawy właz burtowy (wcześniej punkt przed skrzydłem). Wyrzucić je może też każdy, kto przy tym włazie stoi (5).
- **Wsiadanie** (Gra/GraTratwa.cs): E przy prawym włazie albo z wody obok tratwy, E w tratwie = powrót na pokład. Rozkaz pilotów „opuścić samolot” (0) sadza w tratwie wszystkich, boty też. Gdy samolot tonie, a w tratwie siedzi część załogi, host dosadza resztę i odcina linę.
- Ludzie w tratwie: odpływają na 40 m od samolotu i trzymają się w pobliżu, dopóki pływa. Tratwy z ludźmi nie da się zwinąć ani stracić.
- Sieć: postawa 17, boty w tratwie mają fotel −2, Tel.WTratwie 321.
- **Zgadnięte:** dwie związane tratwy siedmioosobowe 3,60 × 1,75 m z rury Ø 38 cm, żółty kolor, miejsca, lina 12 m, dryf 3,5 %, tempo wiosłowania 0,45 m/s. Wiosłowania nie widać (brak animacji).

## Załoga przy zderzeniu i w tonącym samolocie (Sim/Wstrzas.cs, Gra/Rany.cs, Gra/BotyRatunek.cs; od 2027-01-02)
- **Boty mają te same rany co gracze**: od pocisków, ognia, uderzeń i wody. Nieprzytomny albo zabity nie obsługuje stanowiska; można go opatrzyć (J), ściągnąć z fotela (trzymać F) i usiąść na jego miejscu. Martwy bot nie wraca do nowego lotu albo F8. Krwawiącego kolegę boty opatrzą same po 40 s. Boty nie marzną.
- **Zderzenie**: liczy się prędkość, którą samolot stracił naraz, osobno dla każdego miejsca (dziób ×1,2, ogon ×0,75, stojący mocniej niż w pasach). 300 km/h w ląd zabija prawie wszystkich, 100 km/h rani.
- **Ucieczka**: kadłub rozbity albo woda po pas → bot wstaje, idzie do prawego włazu burtowego, poniżej 6 kt wyrzuca tratwę i wsiada. Gdy wszyscy sprawni są w tratwie, po 15 s wynoszą nieprzytomnych i odcinają linę. Gdy zagrożenie minie, po 15 s boty wracają na stanowiska. Rozkaz „opuścić samolot” (0) działa od razu dla wszystkich żywych.
- **Pod wodą**: oddech na 40 s (nieprzytomny 20 s), potem utrata przytomności, po następnych 45 s śmierć. Dotyczy też graczy.
- **Zgadnięte:** wszystkie progi, czasy i mnożniki. **Nie ma jeszcze:** gracz nie wyniesie nieprzytomnego na rękach; bot bez tratwy nie skacze do wody.

## Tonięcie (Sim/Toniecie.cs, Gra/GraToniecie.cs; od 2026-12-27)
Wcześniej rozbity kadłub spadał pod wodę po minucie i leciał w głąb bez końca, a samolot z przeciekiem po „zatonął” dalej pływał.
- Rozbity kadłub osiada w ok. 90 s i opiera się na skrzydłach (pływają: puste zbiorniki, szczelne kesony). Po 240 s albo po „zatonął” wypór ucieka i samolot idzie pod wodę: dziobem albo ogonem w dół, tam, gdzie jest więcej wody. Zatrzymuje się 60 m pod powierzchnią.
- Obraz: piana i bąble tam, gdzie znika kadłub i skrzydła; kto został w środku, ma przed oczami ciemniejącą wodę. Lina kotwicy (Sim/LinaKotwicy.cs) i lina tratwy są widoczne.
- Test `toniecie` (`toniecie_tabela` = przebieg co 20 s). Zrzuty: `--tonie_ujecia=…`, `--tonie_proba=ogon|dziob|kotwica` (opis w GraToniecie.cs).
- **Zgadnięte:** wypór skrzydeł (średnia grubość 0,45 m), 90 s osiadania, 25 i 45 s uchodzenia powietrza, przegłębienie do ok. 17–50°, opadanie ok. 1 m/s, wielkość piany, grubość lin i miejsce przewłoki kotwicznej na dziobie.
- **Nie ma jeszcze:** rozbicie samolotu mniej niż 5 km od bazy nie włącza trybu awaryjnego, więc nikt po tratwę nie przypływa.

## Wodowanie awaryjne (Sim/Misja.cs: KrokAwaryjny)
Samolot siada na wodzie > 5 km od bazy w trakcie misji (po min. 60 s) → tryb awaryjny, raport lądowania zamknięty jak przy zwykłym wodowaniu.
- **SOS**: radio nadaje „SOS DITCHING” / „MAYDAY GOING DOWN” (4235 kHz); po potwierdzeniu bazy Dumbo przylatuje po 15 min + odległość/150 kt (tyle samo, co {ETAR} w depeszy). Bez SOS po 60 min nikt nie szuka → NIEODNALEZIENI.
- **Zatonięcie**: woda w kadłubie > 7 t albo dno rozbite → odliczanie 240 s (spada, gdy zagrożenie minie, np. pompa zęzowa / uszczelnienie); potem samolot naprawdę idzie pod wodę (niżej).
- **Ponton**: End rzuca tratwę, **Kp0** — cała załoga (do 11 osób) przechodzi do pontonu (musi być ≤ 15 m od samolotu; lina odcięta). Załoga w pontonie przeżywa zatonięcie; bez niej → ZATONĘLI.
- Koniec: Dumbo (URATOWANI), zatonięcie bez pontonu (ZATONĘLI) albo brak SOS (NIEODNALEZIENI). HUD: Tel.Awaryjne 264 (bity: awaryjne, zalewa, w pontonie, zatonął), Tel.RatunekZa 265, `Ile` = 266. Test: `awaryjne`.
Wartości zgadnięte: próg wody 7 t, 240 s do zatonięcia, 60 min bez SOS. F2 w locie nad morzem też wywoła tryb awaryjny (reset w miejscu).

Klawisze zastępcze (od 2026-12-22): 4 = Insert, 5 = End, 6 = Delete, 7 = Home, 0 = Kp0.
