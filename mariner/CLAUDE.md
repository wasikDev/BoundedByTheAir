# Instrukcja dla Claude (mariner/)

- Gra na PBM-3D, Pacyfik 1944 (VP-202). Koncepcja: docs/KONCEPCJA.md i żywy dokument z linku w nim.
- Kod gry w `game/` (Godot 4.7.2 .NET, C#) — start 2026-12-06 (lot testowy, docs/LOT_TESTOWY.md). Fizyka w `game/src/Sim/` bez Godota, testy: `cd game/testy && dotnet run -c Release`.
- Model wchodzi do gry tylko przez `tools/models/przygotuj_do_gry.py` (GLB + geometria JSON w `game/assets/samolot/`).
- Claude posiada `game/`, `docs/`, `tools/models/` i zapis do `models/` (Codex nie zapisuje do GitHuba; ChatGPT nie uczestniczy).
  Pisze zadania dla Codexa i przyjmuje jego wersje (procedura: docs/WSPOLPRACA.md). Modeli nie zmienia; przegląda wersje według docs/KONTRAKT_MODELU.md
  i pisze uwagi w PR, z oceną także przydatności dla gry (wnętrze, dno, `HYD_`, stanowiska).
- Archiwum B-17: tag `archive/b17` (commit `3c577b9`), po PR 84 nie ma go w gałęzi głównej; tylko do czytania.
