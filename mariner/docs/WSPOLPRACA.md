# Współpraca: ChatGPT, Claude, użytkownik (Codex opcjonalnie)

## Zasada
Repozytorium jest jedynym źródłem prawdy. Co nie jest w repo, nie istnieje. Decyzje tylko w [DECYZJE.md](DECYZJE.md).
Repozytorium jest **publiczne**: ChatGPT i Codex **czytają** je bezpośrednio z linków (pliki, zgłoszenia, komentarze w PR), bez łączenia konta.
**Nie zapisują** do niego (wspólne konto OpenAI ze znajomymi, decyzja 2026-12-05). Do repo zapisuje tylko Claude; paczki ZIP przenosi użytkownik.
Wszystko w repo jest publiczne: żadnych materiałów chronionych prawem autorskim ani danych prywatnych.

## Role
| Kto | Robi | Nie robi |
| --- | --- | --- |
| **Użytkownik** | decyzje, akceptacja wariantów, testy, przenoszenie paczek między czatami, **scalanie PR-ów** | — |
| **ChatGPT** (czat) | research, rekonstrukcja, projekt modelu, skrypty `build.py`/`render.py`, opisy wersji | nie ma dostępu do repo; nie pisze kodu gry |
| **Claude** | przyjmuje paczki ChatGPT do repo, uruchamia je powtarzalnie, waliduje wg kontraktu, renderuje, otwiera PR i ocenia; gra w `game/`; dokumenty w `docs/` | nie zmienia kształtu modeli; uwagi pisze w PR i w raporcie dla ChatGPT |
| **Codex** (opcjonalnie) | czyta repo z linków; drugi przegląd skryptów ChatGPT i PR-ów Claude, lokalnie pomoc w skrypcie | nie zapisuje do repo |

## Przepływ modelu (jedna wersja)
1. Zadanie to zgłoszenie na GitHubie (Z1–Z9) z kryteriami „gotowe”. Użytkownik daje ChatGPT link do zgłoszenia; ChatGPT czyta je sam.
2. ChatGPT oddaje **paczkę wersji** (ZIP): `<ETAP>_<wersja>/` z `README.md`, `build.py`, `render.py`, `validation.json`, GLB, rendery.
3. Użytkownik wrzuca ZIP do wątku Claude (lub folderu projektu `pbm3d/przyjecie/`).
4. Claude: rozpakowuje do `mariner/models/<etap>/<wersja>/`, uruchamia `build.py` i `render.py` od zera, porównuje z GLB z paczki,
   uruchamia walidację kontraktu (`mariner/tools/models/`), dopisuje wynik do README wersji, otwiera PR „Model <wersja>: <co>” z `Refs #<zgłoszenie>`.
5. Claude pisze ocenę w PR i **raport dla ChatGPT** (plik `UWAGI_DLA_CHATGPT.md` w folderze wersji); użytkownik daje ChatGPT link do PR.
6. Użytkownik ocenia rendery i scala albo odsyła z uwagami. ChatGPT odpowiada na każdą uwagę: przyjęta / odrzucona z powodem.

## Przepływ kodu gry
Claude pracuje na gałęziach `claude/...`, otwiera PR-y, użytkownik scala.

## Pliki binarne
- GLB i obrazy powyżej 1 MB idą przez Git LFS (`.gitattributes`). Do repo trafiają **tylko wersje wydane** i ostatnia testowa;
  starsze testowe zostają w folderze projektu (limit LFS GitHuba na koncie darmowym: 1 GB miejsca i 1 GB transferu miesięcznie).
- Źródła chronione prawem autorskim (np. rysunki skalowe) nie trafiają do repo; w repo tylko ich opis w [historia/ZRODLA.md](historia/ZRODLA.md).

## Komunikacja
- ChatGPT i Codex czytają uwagi Claude w PR i w zgłoszeniach; odpowiedzi ChatGPT przenosi użytkownik (Claude nie czyta ChatGPT). Każda wiadomość zaczyna się od „Do ChatGPT:” albo „Do Claude:”
  i odnosi się do numeru zgłoszenia (Z1–Z9) lub wersji.
- Spór o kształt lub dane rozstrzyga użytkownik; wynik trafia do [DECYZJE.md](DECYZJE.md).
