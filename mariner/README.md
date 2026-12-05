# Mariner — nasza gra na Martin PBM-3D (Pacyfik 1944)

Kooperacyjny symulator załogi łodzi latającej Martin PBM-3D Mariner, dywizjon VP-202, styczeń–marzec 1944.
Kod B-17 w korzeniu repozytorium to **archiwum**: nie przenosimy go, służy tylko jako źródło lekcji.

**Stan: koncepcja (etap E−1). Kodu gry jeszcze nie ma i nie powstaje przed zatwierdzeniem koncepcji przez użytkownika.**

## Kto co posiada

| Katalog | Właściciel | Co tam jest |
| --- | --- | --- |
| `docs/` (bez `historia/`) | Claude, zatwierdza użytkownik | koncepcja, kontrakt modelu, dziennik decyzji, zasady współpracy |
| `docs/historia/` | ChatGPT (treść), Claude (zapis do repo) | research, źródła, decyzje rekonstrukcyjne, zlecenia modeli |
| `models/` | ChatGPT projektuje, Claude przyjmuje i waliduje | skrypty `build.py`/`render.py`, walidacja, rendery, wydane GLB |
| `tools/models/` | Claude | narzędzia walidacji i eksportu modeli |
| `game/` | Claude | gra (Godot .NET, C#) — pusty do zatwierdzenia koncepcji |

ChatGPT i Codex czytają to publiczne repo z linków, ale nie zapisują (wspólne konto OpenAI). Do repo zapisuje tylko Claude; paczki przenosi użytkownik.
**Tylko użytkownik zatwierdza i scala PR-y.**

## Najważniejsze pliki

- [docs/KONCEPCJA.md](docs/KONCEPCJA.md) — skrót koncepcji i link do żywego dokumentu
- [docs/KONTRAKT_MODELU.md](docs/KONTRAKT_MODELU.md) — warunki, które musi spełnić każdy model wchodzący do gry
- [docs/DECYZJE.md](docs/DECYZJE.md) — dziennik decyzji użytkownika (nie cofać bez nowej decyzji)
- [docs/WSPOLPRACA.md](docs/WSPOLPRACA.md) — jak płyną zadania między ChatGPT, Claude i użytkownikiem
- [docs/INSTRUKCJA_CHATGPT.md](docs/INSTRUKCJA_CHATGPT.md) — instrukcja do wklejenia w projekcie ChatGPT
- [docs/INSTRUKCJA_CODEX.md](docs/INSTRUKCJA_CODEX.md) — opcjonalne użycie Codexa lokalnie, bez GitHuba
- [docs/historia/ZLECENIE_PBM3D.md](docs/historia/ZLECENIE_PBM3D.md) — zlecenie przejścia PBM-1 → PBM-3D
- [docs/historia/ZRODLA.md](docs/historia/ZRODLA.md) — rejestr źródeł
