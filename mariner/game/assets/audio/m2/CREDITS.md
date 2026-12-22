# Strzały AN/M2 .50 — źródło

- `m2_*_N.ogg`, `m2_*_tail_N.ogg`: nagranie „50 Caliber MG”, autor qubodup, https://freesound.org/s/183656/,
  licencja **CC0** (wycięte z filmu agencji rządu USA, domena publiczna). Użyta tylko część 0–24 s (serie M2).
- Pocięte na pojedyncze strzały i wybrzmienia w projekcie B-17 (`tools/slice_m2_pack.py`, archiwum: commit `3c577b9`,
  2026-12-01, odsłuch zaakceptowany przez użytkownika). Perspektywy `cab_*` („przez kadłub”) i `*_far` („z daleka”) to filtry projektu.
- Przeniesione do Marinera 2026-12-14 bez zmian.

## 2026-12-14: warstwa uderzenia (PR „Nowy dźwięk M2”)
- Każdy strzał to miks: nagranie powyżej (filtr górnoprzepustowy 250 Hz, wycięty pisk 6,2 kHz z filmu) + warstwa uderzenia
  z paczki „M2 Aircraft Turret V3” dostarczonej przez właściciela projektu (**synteza, bez nagrań broni**; filtr dolnoprzepustowy 900 Hz, 0,35 s).
- `m2_turret_N` (perspektywa turret, własna wieżyczka), `m2_ext_near_N` (external, km burtowy), `m2_ext_far_N` (distant, 500 Hz).
- `m2_cab_near_N` i `m2_cab_near_tail_N`: przez kadłub = miks wieżyczki stłumiony (4. rząd, 1 kHz) i ~10 dB ciszej
  (wcześniej był to ten sam plik co ext_near, głośniejszy o 6,6 dB).
- Skrypt miksu: pliki projektu pbm3d/strzelcy/m2/ (ocena: UWAGI_M2_V3_dzwieki.md).

## 2026-12-22: nowe strzały (wersja B, wybór użytkownika po odsłuchu)
- Wszystkie `m2_turret/ext_near/cab_near/ext_far` i `*_tail` zastąpione. Strzał = synteza (fala wylotowa, gazy, dół, praca zamka,
  odbicia; `tools/audio/m2_50.py`) + warstwa trzasku z nagrania CC0 powyżej (górnoprzepustowy 700 Hz, wycięte 6,2 i 12,4 kHz).
  Paczka „M2 Aircraft Turret V3” nie jest już używana. Wybrzmienia w całości z syntezy.
- Energia strzału taka sama jak w poprzednich plikach, więc głośność z PR 220 się nie zmienia.
- `m2_cab_far_*` bez zmian (gra ich nie używa). Generator: `tools/audio/generuj_silniki_m2.py`.
