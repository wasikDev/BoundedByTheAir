# Współpraca: Claude, Codex, użytkownik

## Zasada
Repozytorium jest jedynym źródłem prawdy. Co nie jest w repo, nie istnieje. Decyzje tylko w [DECYZJE.md](DECYZJE.md).
Repozytorium jest **publiczne**: Codex **czyta** je z linków, ale **nie zapisuje** (wspólne konto OpenAI ze znajomymi). Do repo zapisuje tylko Claude.
Wszystko w repo jest publiczne: żadnych materiałów chronionych prawem autorskim ani danych prywatnych.
ChatGPT nie uczestniczy w pracy (decyzja 2026-12-05); można go zapytać o drugą opinię, ale jego odpowiedź nie jest źródłem.

## Role
| Kto | Robi | Nie robi |
| --- | --- | --- |
| **Użytkownik** | decyzje, akceptacja wersji, wklejanie zadań do Codexa, **scalanie PR-ów** | — |
| **Claude** | research i źródła, plany 2D (Z1), wymiary (`PARAMS`), zadania dla Codexa, ocena każdej wersji w Blenderze użytkownika, przyjęcie do repo, walidacja, gra w `game/` | nie zmienia kształtu modelu w pliku Codexa bez zgody; poprawki zleca zadaniem |
| **Codex** | modelowanie w Blenderze na komputerze użytkownika (serwer MCP `blender`), skrypt `build_*.py`, eksport GLB, rendery, `validation.json` | nie zapisuje do repo; nie nadpisuje poprzednich wersji; nie używa generatorów 3D |

## Przepływ modelu (jedna wersja)
1. Claude pisze zadanie (plik `ZADANIE_<wersja>_dla_Codexa.md` + zgłoszenie Z1–Z9) z wymiarami i kryteriami „gotowe”.
2. Użytkownik wkleja zadanie do Codexa. Codex pracuje w Blenderze użytkownika i zapisuje **nowy** folder
   `outputs\<wersja>\` (.blend, .glb, `build_*.py`, rendery, `validation.json`, `README.md`).
3. Claude ogląda wersję w tym samym Blenderze (sesja zdalna, tylko odczyt) i pisze ocenę: plik `UWAGI_<wersja>.md` gotowy do wklejenia Codexowi.
4. Po akceptacji użytkownika Claude przenosi wersję do `mariner/models/<etap>/<wersja>/`, odtwarza ją skryptem,
   waliduje wg kontraktu (`mariner/tools/models/`) i otwiera PR „Model <wersja>: <co>” z `Refs #<zgłoszenie>`. Użytkownik scala.

## Przepływ kodu gry
Claude pracuje na gałęziach `claude/...`, otwiera PR-y, użytkownik scala.

## Pliki binarne
- GLB i obrazy powyżej 1 MB idą przez Git LFS (`.gitattributes`). Do repo trafiają **tylko wersje wydane** i ostatnia testowa;
  starsze zostają na komputerze użytkownika (limit LFS GitHuba na koncie darmowym: 1 GB miejsca i 1 GB transferu miesięcznie).
- Źródła chronione prawem autorskim (np. rysunki skalowe) nie trafiają do repo; w repo tylko ich opis w [historia/ZRODLA.md](historia/ZRODLA.md).

## Komunikacja
- Wiadomości dla Codexa zaczynają się od „Do Codexa:”, odpowiedzi od „Do Claude:”, i zawsze podają numer wersji lub zgłoszenia.
- Spór o kształt lub dane rozstrzyga użytkownik; wynik trafia do [DECYZJE.md](DECYZJE.md).
