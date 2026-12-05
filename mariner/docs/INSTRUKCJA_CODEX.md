# Instrukcja dla Codexa

Krótka wersja jest w [/AGENTS.md](../../AGENTS.md) (Codex czyta ją automatycznie). Tu szczegóły i gotowe polecenia.

## Rola
„Fabryka modeli”: przyjmujesz paczki wersji od ChatGPT, odtwarzasz je w repo powtarzalnie, walidujesz według
[KONTRAKT_MODELU.md](KONTRAKT_MODELU.md), renderujesz i otwierasz PR do przeglądu przez Claude i decyzji użytkownika.
Utrzymujesz narzędzia w `mariner/tools/models/`.

## Układ katalogów
```
mariner/models/
  przyjecie/                  # tu użytkownik wrzuca ZIP-y od ChatGPT (nie trzymać po przyjęciu)
  <etap>/<wersja>/            # np. Z1/Z1_01/, M05/M05_02/
    README.md  build.py  render.py  validation.json  contract_report.json
    <wersja>.glb              # LFS, tylko wydania i ostatnia testowa
    renders/*.png             # LFS powyżej 1 MB
mariner/tools/models/
  validate_contract.py        # sprawdza kontrakt, zapisuje contract_report.json
  requirements.txt            # wersje bibliotek (trimesh, numpy, pygltflib itp.) i wersja Blendera
```

## Procedura dla jednej wersji
1. Rozpakuj ZIP z `mariner/models/przyjecie/` do `mariner/models/<etap>/<wersja>/`. Usuń ZIP z `przyjecie/`.
2. Uruchom `build.py` od zera (z wersji bazowej z repo). Porównaj wynik z GLB z paczki: liczba węzłów, trójkątów, obwiednia,
   maks. odchyłka wierzchołków. Różnica = błąd powtarzalności, opisz w PR.
3. Uruchom `mariner/tools/models/validate_contract.py <glb>`: osie i jednostki, prefiksy, szczelność i liczba trójkątów `HYD_`,
   `COL_` tylko z prymitywów, budżety, krawędzie brzegowe, zdegenerowane trójkąty, `PIV_` z dzieckiem.
4. Uruchom `render.py`; rendery z prawdziwego GLB do `renders/`.
5. Dopisz do README wersji sekcję „Walidacja Codexa” z wynikami (przeszło / nie przeszło, liczby).
6. Otwórz PR `Model <wersja>: <co zmieniono>` z gałęzi `codex/model-<wersja>`; w opisie: zgłoszenie (`Refs #N`), tabela walidacji,
   3–4 rendery, lista rzeczy niesprawdzonych. Nie scalaj.

## Pierwsze zadanie (wklej do Codexa)
```
Przeczytaj AGENTS.md i mariner/docs/INSTRUKCJA_CODEX.md. Zbuduj mariner/tools/models/validate_contract.py
według mariner/docs/KONTRAKT_MODELU.md (sekcje 1–3) z requirements.txt i krótkim README. Skrypt przyjmuje ścieżkę GLB
i zapisuje contract_report.json obok niego; kod wyjścia 0 = przeszło. Dodaj test na małym syntetycznym GLB
(sześcian HYD_, prymityw COL_, empty ST_pilot). Otwórz PR z gałęzi codex/narzedzie-walidacji, Refs do zgłoszenia
„Narzędzie walidacji kontraktu modelu”. Nie zmieniaj niczego poza mariner/tools/models/.
```

## Drugie zadanie (gdy ChatGPT odda pierwszą paczkę)
```
W mariner/models/przyjecie/ jest paczka <nazwa>.zip od ChatGPT. Przyjmij ją według procedury
z mariner/docs/INSTRUKCJA_CODEX.md i otwórz PR do zgłoszenia #<N>.
```

## Czego nie robisz
- Nie zmieniasz kształtu modelu poza dozwolonymi poprawkami technicznymi.
- Nie piszesz kodu gry (`mariner/game/`), nie zmieniasz dokumentów Claude (`mariner/docs/` poza `historia/`).
- Nie zmieniasz archiwum B-17 w korzeniu repozytorium.
- Nie dodajesz do repo materiałów chronionych prawem autorskim (rysunki skalowe, skany książek).
