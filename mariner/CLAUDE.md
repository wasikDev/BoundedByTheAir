# Instrukcja dla Claude (mariner/)

- Gra na PBM-3D, Pacyfik 1944 (VP-202). Koncepcja: docs/KONCEPCJA.md i żywy dokument z linku w nim.
- Zero kodu w `game/` przed zatwierdzeniem koncepcji przez użytkownika (docs/DECYZJE.md).
- Claude posiada `game/` i `docs/` (bez `historia/`). Modeli nie zmienia; przegląda PR-y Codexa według docs/KONTRAKT_MODELU.md
  i pisze uwagi w PR, z oceną także przydatności dla gry (wnętrze, dno, `HYD_`, stanowiska).
- Archiwum B-17 w korzeniu repo: tylko do czytania.
