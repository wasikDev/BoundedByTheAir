# Podręczniki pokładowe stanowisk (pre-alfa)

Pokładowe podręczniki dla graczy, w stylu instrukcji US Navy z 1944 r.: format A5, tekst po polsku, nazwy z tabliczek po angielsku.
Opisują to, co gra naprawdę robi w pre-alfie (stan kodu z PR 96–108 i 112).

| Nr | Stanowisko | Plik |
|---|---|---|
| 1 | piloci (pierwszy i drugi) | `Podrecznik_pokladowy_Nr1_Piloci.pdf` |
| 2 | mechanik pokładowy | `Podrecznik_pokladowy_Nr2_Mechanik.pdf` |
| 3 | radiooperator | `Podrecznik_pokladowy_Nr3_Radiooperator.pdf` |
| 4 | nawigator i radarzysta | `Podrecznik_pokladowy_Nr4_Nawigator_Radar.pdf` |
| 5 | postępowanie awaryjne całej załogi (pożar, woda, paliwo, klapy, lód, radio, radar) | `Podrecznik_pokladowy_Nr5_Postepowanie_awaryjne.pdf` |

Każdy ma: obsługę stanowiska w grze, rysunki z numerami (numery jak w tabliczkach gry tam, gdzie gra je pokazuje),
instalacje, procedury, awarie, zadania w misji patrolowej i kartę skrótów do wycięcia. Elementy nieaktywne są kursywą.

Awarie z części F katalogu awarii (PR 112: pożary, zrzut paliwa, korba klap, woda w kadłubie, lampy radia, radar…)
opisuje Nr 5, a stanowiskowe skróty są w Nr 1–4. Opisują stan gałęzi PR 112 — przed jego scaleniem gra ich nie ma.

## Jak odtworzyć

`zrodla/` zawiera generatory (Python → HTML → PDF przez Playwright):

- `gen_common.py` — szablon strony, styl, rysunki z numerami, okładka;
- `gen_pilot.py`, `gen_mech.py`, `gen_radio.py`, `gen_nav.py`, `gen_awarie.py` — treść;
- `pdf.js` — HTML → PDF i kontrola przepełnionych stron (`node pdf.js in.html out.pdf`);
- `index.html` + `shot.js` — render modeli GLB (three.js) z rzutowaniem węzłów `PIV_`/`INST_`/`PED_` na obraz (pozycje numerów);
- `fonts/` + `fonts.css` — Oswald, Old Standard TT, Courier Prime, Special Elite (licencja SIL OFL).

Generatory czytają rysunki z `/tmp/pod/` (PNG + JSON punktów), a renderer działa w `/tmp/r3` z `npm i three@0.170`
i `python3 -m http.server 8765`. Rysunki (PNG) leżą w plikach projektu: `pbm3d/podreczniki/zrodla/`
(w repo PNG idą przez LFS, którego sesja Claude nie wypycha).
