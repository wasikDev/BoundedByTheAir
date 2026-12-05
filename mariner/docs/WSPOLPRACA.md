# Współpraca: ChatGPT, Codex, Claude, użytkownik

## Zasada
Repozytorium jest jedynym źródłem prawdy. Co nie jest w repo, nie istnieje. Decyzje tylko w [DECYZJE.md](DECYZJE.md).

## Role
| Kto | Robi | Nie robi |
| --- | --- | --- |
| **Użytkownik** | decyzje, akceptacja wariantów, testy, **scalanie PR-ów** | — |
| **ChatGPT** (czat) | research, rekonstrukcja, projekt modelu, skrypty `build.py`/`render.py`, opisy wersji | nie zapisuje do repo sam; nie pisze kodu gry |
| **Codex** | przyjmuje paczki ChatGPT do repo, uruchamia je powtarzalnie, waliduje wg kontraktu, renderuje, otwiera PR; narzędzia w `tools/models/` | nie zmienia kształtu modelu na własną rękę; nie pisze kodu gry; nie zmienia `docs/` poza `historia/` |
| **Claude** | gra w `game/`, dokumenty w `docs/`, przegląd każdego PR z modelem | nie zmienia modeli; zgłasza uwagi w PR |

## Przepływ modelu (jedna wersja)
1. Zadanie to zgłoszenie na GitHubie (szablon „Zamówienie modelu”, etykieta `model`) z kryteriami „gotowe”.
2. ChatGPT pracuje w czacie i oddaje **paczkę wersji**: `<ETAP>_<wersja>/` z `README.md`, `build.py`, `render.py`, `validation.json`, GLB, rendery.
3. Użytkownik wrzuca paczkę do `mariner/models/przyjecie/` (przez stronę GitHub lub lokalnie) albo dołącza ją do zadania Codexa.
4. Codex: przenosi paczkę do `mariner/models/<etap>/<wersja>/`, uruchamia `build.py` i `render.py` od zera, porównuje wynik z GLB z paczki,
   uruchamia walidację kontraktu, dopisuje wynik do README wersji, otwiera PR „Model <wersja>: <co>” z odnośnikiem `Closes #<zgłoszenie>` lub `Refs #<zgłoszenie>`.
5. Claude przegląda PR (kontrakt, wymiary, zgodność ze źródłami, przydatność dla gry) i pisze uwagi w PR.
6. Użytkownik ocenia rendery i scala albo odsyła z uwagami. Uwagi z PR użytkownik przekazuje ChatGPT (lub ChatGPT czyta PR przez link).

## Przepływ kodu gry
Claude pracuje na gałęziach `claude/...`, otwiera PR-y, użytkownik scala. Codex może robić **przegląd** PR-ów Claude, nie własne zmiany w `game/`.

## Pliki binarne
- GLB i obrazy powyżej 1 MB idą przez Git LFS (`.gitattributes`). Do repo trafiają **tylko wersje wydane** i ostatnia testowa;
  starsze testowe zostają w paczkach poza repo (limit LFS GitHuba na koncie darmowym: 1 GB miejsca i 1 GB transferu miesięcznie).
- Źródła chronione prawem autorskim (np. rysunki skalowe) nie trafiają do repo; w repo tylko ich opis w [historia/ZRODLA.md](historia/ZRODLA.md).

## Komunikacja
- Pytania do innej strony: komentarz w zgłoszeniu lub PR, zaczynający się od „Do ChatGPT:”, „Do Codexa:” albo „Do Claude:”,
  Użytkownik przekazuje między czatami, dopóki narzędzia nie widzą się nawzajem.
- Spór o kształt lub dane rozstrzyga użytkownik; wynik trafia do [DECYZJE.md](DECYZJE.md).
