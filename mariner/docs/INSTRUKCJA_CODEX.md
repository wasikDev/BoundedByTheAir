# Codex: modelowanie w Blenderze użytkownika

Codex pracuje na komputerze użytkownika, w Blenderze 5.3 przez serwer MCP `blender` (`uvx mcp-for-blender` + dodatek na 127.0.0.1:9876).
Konto OpenAI jest współdzielone ze znajomymi, więc **Codex nie zapisuje do repo** (decyzja 2026-12-05). Repo jest publiczne: czyta je z linków.

Zadania pisze Claude (`ZADANIE_<wersja>_dla_Codexa.md`), użytkownik wkleja je Codexowi. Zasady stałe:

1. **Nigdy nie nadpisuj** poprzedniej wersji. Każda wersja to nowy folder `outputs\<wersja>\`.
2. **Wszystko skryptem**: `build_<wersja>.py` odtwarza wersję od zera (`blender -b --python`), wymiary w słowniku `PARAMS` na górze.
3. Kształt i wymiary według zadania i [KONTRAKT_MODELU.md](KONTRAKT_MODELU.md). Wymiar niepewny = wpis w `README.md` wersji, nie zgadywanie po cichu.
4. Bez generatorów 3D i bibliotek zasobów; tylko geometria z Pythona.
5. Nazwy obiektów i punkty obrotu według prefiksów kontraktu (`COL_`, `HYD_`, `PIV_`, `FX_`, `DOOR_`/`HATCH_`, `LOD1_`…).
6. Oddajesz: `.blend`, `.glb`, skrypt, rendery (przód, bok, góra ortho; 3/4 przód; 3/4 tył-dół), `validation.json`, `README.md`.
7. Uwagi Claude (`UWAGI_<wersja>.md`): odpowiedz na każdą — przyjęta / odrzucona z powodem.
