# Stanowisko bombardiera (gra)

Model od 2026-12-29 składa się z dwóch plików w `game/assets/stanowiska/`:

- `BOMBARDIER.glb` (GPT, ok. 93 tys. trójkątów): okno z pokrywą i szybami, inklinometr, korba, tablica bomb, tablica przyrządów, interwałomierz, blokada zamków, klucz zrzutu, skrzynka nad drzwiami, przewody. Układ według instrukcji PBM-3D (rys. 42–53).
- `STATION_BOMBARDIER.glb` (Claude, 2026-12-22, `tools/models/dziob_bombardiera.py`): celownik z łożem, worek, nagrzewnica, prawa burta z interkomem, wręgi, lampa oraz napisy wszystkich płyt.

Łączy je `tools/models/bombardier_gpt.py`: usuwa stare części i kładzie dotychczasowe napisy 0,4 mm nad nowymi licami. Okna dziobu są wycięte w poszyciu w `samolot.gdshader`.
Kod: `src/Sim/KabinaBombardier.cs` (elementy), `src/Sim/SystemyBombardier.cs` (tablica bomb, drzwi, zrzut), `src/Gra/KokpitBombardier.cs`
(dźwigienki, lampki, wskazówki, światła). Celownik i P.D.I.: `src/Sim/SystemyPulpit.cs`. Test: `testy: dotnet run -c Release -- uzbrojenie`.

## Procedura

Prąd na dziobie daje mechanik (szyna i obwód G7). Celownik i P.D.I. zasila MASTER i obwód D8 mechanika. Piloci: klucz bomb (pulpit 32).

1. MASTER ON, STABIL. POWER ON.
2. Szyny ON (lampki pokazują, gdzie wisi bomba), dźwignia zamków w górę (UNLOCK), BOMB FUSING na NOSE & TAIL.
3. Interwałomierz: TRAIN = seria (liczba bomb i odstęp), SELECT = po jednej. Domyślnie seria 2 bomb co 20 ft.
4. **Z celownika**: osłona i BOMB RELEASE AUTO ON. Drzwi otwierają się ok. 8 s przed zrzutem, środek serii idzie w cel.
   **Kluczem**: osłona i MANUAL ON; pierwsze naciśnięcie klucza otwiera drzwi komór (na 30 s), następne zrzuca.
5. Drzwi przełącznikami L i P: OPEN otwiera i zostawia otwarte, CLOSE trzeba trzymać do zamknięcia.
6. Awaryjnie: czerwony przycisk w rurce — wszystkie bomby, zawsze uzbrojone; zamki muszą być odblokowane.

W misji cel dostaje się rozkazem ataku po potwierdzonym meldunku o okręcie; po każdym zrzucie gra podaje ocenę bomb (`docs/MISJA_PATROLOWA.md`).
Gdy czegoś brakuje, gra pisze czego (np. „brak: MASTER ON”). Awaryjny zrzut pilotów (tablica 24) działa jak dawniej. Piloci mogą zablokować wyrzutniki dźwignią RACK LOCK BOMB (tablica 18, domyślnie UNLOCK): wtedy nic nie spadnie. Torpedy zrzucają piloci (klucz pulpit 13, zrzut pulpit 14), nie bombardier.

## Źródła

- **AN 01-35EE-1** (PBM-3D), s. 62–66, rys. 42–53: układ okna, tablic i osprzętu (model GPT).
- **AN 01-35ED-1** (PBM-5), rozdz. V par. 1b–1g i rys. 43–47, 56, 57: tablica bomb, zamki, interwałomierz, tablica przyrządów, okna, skrzynka nad drzwiami.
- Rys. 2 tej instrukcji: miejsce obu tablic na lewej burcie, nagrzewnica, inklinometr.
- Norden Mk 15: wymiary egzemplarza kolekcjonerskiego, bez zdjęcia z PBM.

## Założenia (zgadnięte, do poprawienia, gdy znajdzie się źródło)

- Model GPT: wymiary i położenia w milimetrach, głębokości skrzynek, trasy przewodów, kształt zatrzasków pokrywy, bęben i linki blokady zamków, odcienie farb.
- Inklinometr stoi głębiej we wnętrzu niż na rysunku, bo w tym miejscu jest poszycie.
- Napisy pochodzą z układu PBM-5. Rysunek dużej tarczy interwałomierza zmniejszony do 92%, żeby liczby nie wchodziły pod obręcz. Miejsce tabliczki blokady zamków i podziałki inklinometru dobrane.
- Tabliczka „BOMBSIGHT WINDOW COVER, STOW AFT…” usunięta, bo klapa w PBM-3D jest na zawiasie.
- Według przypisu do rys. 52 zrzut AUTO i zasilanie stabilizatora nie były używane w PBM-3D. W grze nadal działają.
- Starsze: wymiary tablic (z proporcji rysunków), dokładne położenia, nieczytelne w skanie napisy, treść tablicy WARNING, kolory lampek,
  przebieg kabli, kształt rączki klucza zrzutu, lina i torba na prawej burcie.
- Jedna bomba 500 lb na szynę; kolejność: zewnętrzna L, zewnętrzna P, wewnętrzna L, wewnętrzna P. Podział „przednia/tylna” w komorze.
- Podziałka odstępu 20–500 ft, domyślna seria 2 bomb co 20 ft. Czas otwarcia drzwi 3 s, otwarcie po kluczu na 30 s.
- Uzbrojenie wymaga jednocześnie NOSE & TAIL i klucza pilotów. Bez stabilizatora celownik myli się o przechył i pochylenie samolotu.

## Czego nie ma

- Guzik CALL interkomu jest w modelu częścią bryły zbiorczej (bez węzła) — klika się go, ale się nie wciska wizualnie.
- Gniazda użytkowe, pokrętła Nordena, korba i pokrywa okna nie działają.
- Bombardier nie steruje samolotem: pilot leci według P.D.I.
- Płynność na prawdziwej karcie graficznej niezmierzona.

## Bot w tym fotelu (2026-12-27)

Gdy nikt nie siedzi w dziobie, stanowisko obsadza bot (`src/Sim/BotBombardier.cs`, liczy host). Człowiek, który usiądzie, przejmuje je od razu, a zaznaczony cel zostaje już bez błędów bota.

- Po kontakcie przygotowuje tablicę według tej samej listy co wiersz TY i ustawia serię 4 bomb co 50 ft. Po rozkazie ataku zaznacza okręt z ok. 4,5 km i podaje pilotowi poprawki głosem; P.D.I. działa jak przy graczu.
- Nie zrzuca, gdy tor mija cel o ponad 120 m albo przechył przekracza 15°. Brak prądu, klucza bomb albo blokadę wyrzutników (tablica 18) zgłasza; sam blokady nie zdejmuje.
- Po ataku i na rozkaz „Nie zrzucaj” wyłącza AUTO i zapalniki.
- Kartka pod Tab: „Zrzucaj bomby”, „Nie zrzucaj”, „Raport bombardiera”.
- Torpedy zrzuca pilot. Gdy nikt nie trzyma sterów, robi to 2. pilot-bot: rozkaz „Atakuj okręt” albo „Kurs nawigatora” w czasie ataku. Najpierw bomby, potem obie torpedy z burty okrętu. Pod ogniem leci wężykiem, a po ciężkich trafieniach przerywa atak i leci do bazy.

Zgadnięte (stałe na początku pliku): wszystkie błędy celowania, czasy reakcji, progi odległości, przechyłu i toru, odstęp serii, wysokość 1000 ft i 600 ft, prędkość 140 kt, wężyk, próg przerwania ataku.

Testy: `bot_bombardier` (ok. 1 min), na żądanie `bot_bombardier_tabela` (`ZIARNA=1-16`, `OBRONA=1` włącza działa okrętu) i `MISJA_BOT=1 misja_cala`.

## Elementy

| Element | Opis | Położenia | Na początku |
|---|---|---|---|
| `BOM_WSKAZNIKI` | Lampki tablicy bomb (rys. 46-2) | ON / DIM (przyciemnione) / TEST (świecą wszystkie) | ON |
| `BOM_SZYNA_1` | Wybór szyny bomb: lewa komora, zewnętrzna (rys. 46-21) | OFF / ON | OFF |
| `BOM_SZYNA_2` | Wybór szyny bomb: lewa komora, wewnętrzna (rys. 46-21) | OFF / ON | OFF |
| `BOM_SZYNA_3` | Wybór szyny bomb: prawa komora, wewnętrzna (rys. 46-21) | OFF / ON | OFF |
| `BOM_SZYNA_4` | Wybór szyny bomb: prawa komora, zewnętrzna (rys. 46-21) | OFF / ON | OFF |
| `BOM_GLOWNY` | MASTER — wyłącznik główny tablicy bomb (rys. 46-5) | OFF / ON | OFF |
| `BOM_RECZNY_OSL` | Osłona wyłącznika zrzutu ręcznego | zamknięta / podniesiona | zamknięta |
| `BOM_RECZNY` | Zrzut RĘCZNY — kluczem zrzutu (rys. 46-6) (pod osłoną `BOM_RECZNY_OSL`) | OFF / ON | OFF |
| `BOM_AUTOMAT_OSL` | Osłona wyłącznika zrzutu automatycznego | zamknięta / podniesiona | zamknięta |
| `BOM_AUTOMAT` | Zrzut AUTOMATYCZNY — z celownika (rys. 46-7) (pod osłoną `BOM_AUTOMAT_OSL`) | OFF / ON | OFF |
| `BOM_DRZWI_L` | Drzwi lewej komory bombowej (rys. 46-8) | CLOSE (trzymaj) / stoją / OPEN | stoją |
| `BOM_DRZWI_P` | Drzwi prawej komory bombowej (rys. 46-8) | CLOSE (trzymaj) / stoją / OPEN | stoją |
| `BOM_STABILIZATOR` | Stabilizator celownika — zasilanie (rys. 46-17) | OFF / ON | OFF |
| `BOM_SWIATLO_TABLICY` | Podświetlenie tablicy bomb (rys. 46-18) | WYŁ. … wł., 100% | WYŁ. |
| `BOM_SALWA` | ZRZUT AWARYJNY — przycisk w rurce, wszystkie bomby naraz, UZBROJONE (rys. 46-10) | puszczony / wciśnięty | puszczony |
| `BOM_ZAPALNIKI` | Zapalniki bomb (rys. 46-15) | SAFE / NOSE & TAIL (uzbrojone) | SAFE |
| `BOM_GNIAZDO` | Gniazdo użytkowe bombardiera (rys. 46-14) — *nieaktywny* | OFF / ON | OFF |
| `BOM_KLUCZ` | Klucz zrzutu na przewodzie (firing key, rys. 46-11): 1. naciśnięcie otwiera drzwi, następne zrzuca | puszczony / wciśnięty | puszczony |
| `BOM_ZAMKI` | Zamki szyn bombowych (rys. 46-23) | LOCK (zablokowane) / UNLOCK (dźwignia w górę) | LOCK (zablokowane) |
| `BOM_SELECT_TRAIN` | Interwałomierz (rys. 46-24) | TRAIN (seria) / SELECT (po jednej) | TRAIN (seria) |
| `BOM_LICZBA` | Interwałomierz — liczba bomb w serii | 0 … 50 | 2 |
| `BOM_ODSTEP` | Interwałomierz — odstęp bomb w serii | 20 ft … 500 ft | 20 ft |
| `BOM_CISNIENIE` | Wysokościomierz bombardiera — nastawa ciśnienia (rys. 47-3) | 28.50 inHg … 31.00 inHg | 29.92 inHg |
| `BOM_SWIATLO_PRZYRZADOW` | Podświetlenie tablicy przyrządów (rys. 47-6) | WYŁ. … wł., 100% | WYŁ. |
| `BOM_REFLEKTOREK` | Reflektorek bombardiera (rys. 47-5) | OFF / ON | OFF |
| `BOM_TERMOMETR` | Termometr powietrza — wyłącznik (rys. 47-4) | OFF / ON | ON |
| `BOM_JB_SWIATLO` | Lampa przedziału bombardiera (rys. 45) | OFF / ON | OFF |
| `BOM_JB_WIEZYCZKA` | Zasilanie wieżyczki dziobowej (rys. 45); OFF = wieżyczka bez prądu | OFF / ON | ON |
| `BOM_JB_GNIAZDO` | Gniazdo użytkowe nad drzwiami (rys. 45) — *nieaktywny* | OFF / ON | OFF |
| `BOM_GLOSNOSC` | Interkom bombardiera — głośność | 0% … 100% | 60% |
| `BOM_IC_PRZYCISK` | Interkom bombardiera — guzik CALL pod pokrętłem (brzęczyk u załogi, zasilanie obwód D9) | puszczony / wciśnięty | puszczony |
