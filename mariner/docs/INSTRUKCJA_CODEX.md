# Codex (opcjonalnie, tylko lokalnie)

Konto OpenAI jest współdzielone ze znajomymi, więc **Codex nie łączy się z GitHubem i nie zapisuje do repo** (decyzja 2026-12-05).
Repo jest publiczne, więc Codex może je **czytać** z linków (np. przegląd PR-a Claude).
Przyjmowanie paczek, walidację i PR-y robi Claude (patrz [WSPOLPRACA.md](WSPOLPRACA.md)).

Codex może się przydać tylko lokalnie, na komputerze użytkownika, na plikach z paczki ChatGPT:
- drugi przegląd `build.py`/`render.py` przed wysłaniem paczki do Claude (czy skrypt odtwarza GLB od zera, czy nie ma ścieżek z dysku ChatGPT);
- pomoc ChatGPT w poprawce skryptu.

Polecenie do wklejenia (lokalnie, w folderze z rozpakowaną paczką):
```
Przeczytaj README.md tej paczki i mariner/docs/KONTRAKT_MODELU.md (dołączony). Sprawdź, czy build.py odtwarza GLB od zera
bez ścieżek spoza paczki i bazy, czy render.py renderuje z prawdziwego GLB, i czy nazwy obiektów spełniają prefiksy kontraktu.
Nie zmieniaj kształtu modelu. Wypisz listę problemów; poprawki tylko techniczne i opisane.
```

Plik [/AGENTS.md](../../AGENTS.md) zostaje w repo na wypadek, gdyby Codex dostał kiedyś osobny dostęp.
