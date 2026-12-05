# AGENTS.md — instrukcja dla Codexa

> Obecnie Codex nie ma dostępu do tego repozytorium (wspólne konto OpenAI). Plik zostaje na przyszłość.

To repozytorium ma dwie części:
- **Korzeń (`core/`, `sim/`, `nodes/`, `scenes/`, `tools/`, `docs/` itd.)** — archiwum gry o B-17. **Nie zmieniaj.**
- **`mariner/`** — nowa gra na łodzi latającej Martin PBM-3D Mariner. Tu pracujesz.

Pełna instrukcja: [mariner/docs/INSTRUKCJA_CODEX.md](mariner/docs/INSTRUKCJA_CODEX.md). Najważniejsze:

1. Twoje katalogi: `mariner/models/`, `mariner/tools/models/`, `mariner/docs/historia/`. Nie zmieniaj `mariner/game/` ani innych
   plików w `mariner/docs/` (należą do Claude); propozycje zmian zgłaszaj w PR jako komentarz „Do Claude:”.
2. Nie zmieniasz kształtu modeli na własną rękę. Uruchamiasz skrypty ChatGPT, walidujesz i raportujesz. Poprawki techniczne
   (nazwy, osie, normalne, szczelność `HYD_`) tylko jako osobny commit z opisem i tylko gdy README wersji na to pozwala.
3. Każdy model musi spełniać [mariner/docs/KONTRAKT_MODELU.md](mariner/docs/KONTRAKT_MODELU.md).
4. Jedna wersja modelu = jeden PR z gałęzi `codex/model-<wersja>`, z odnośnikiem do zgłoszenia (`Refs #N`). Nie scalaj PR-ów:
   scala tylko użytkownik.
5. Decyzje są w [mariner/docs/DECYZJE.md](mariner/docs/DECYZJE.md); nie działaj wbrew nim.
6. GLB i obrazy > 1 MB przez Git LFS; do repo tylko wersje wydane i ostatnia testowa.
