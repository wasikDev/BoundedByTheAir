# Stanowisko nawigatora (gra)

Model: `game/assets/stanowiska/STATION_NAV.glb` (od 2026-12-26 wersja GPT RC6B, `tools/models/nawigator_gpt.py`, sekcja na końcu). Kod: `src/Sim/KabinaNawigator.cs`,
`src/Gra/KokpitNawigator.cs`. Nawigator siedzi na taborecie przy lewej burcie (x −0,36, s 5,60), twarzą do burty.

- **Tablica NAV**: prędkościomierz (40 kt na godz. 8, 140 u góry, 240 na godz. 5), wysokościomierz (długa wskazówka setki,
  krótka tysiące stóp), zegar.
- **Kompas zdalny (Gyro Fluxgate Master)**: wskazuje kurs magnetyczny plus nastawę deklinacji (pokrętło pod tarczą,
  skala E/W). Deklinacja świata to 8° E (założenie gry), więc przy nastawie 8° E wskazuje kurs rzeczywisty. Działa przy
  prądzie przyrządów (inwerter i bezpiecznik przyrządów elektrycznych) z włączonym wzmacniaczem. Aretaż zatrzymuje wskazanie.
- **Kompas D-12 na stole**: róża trzyma północ magnetyczną i lekko się kołysze. Pierścień kursowy obraca się ręcznie.
- **Oświetlenie**: ściemniacze COMPASS / TABLE / PANEL (pobór do 1 A każdy).
- **Szuflada na mapy** i **drzwiczki szafki 17** otwierają się.

Kąty wskazówek kompasu zdalnego i róży D-12 skalibrowane na zrzutach (geometria GPT nie ma czubka w najdalszym wierzchołku).

## Model stanowiska (2026-12-24)

- Odtworzenie: `python3 tools/models/nawigator_v2.py -- STARY.glb game/assets/stanowiska/STATION_NAV.glb` (bpy 5.3); wejście = STATION_NAV.glb
  z main 67d8e09. Węzły `PIV_NAV_*` bez zmian, warsztat wspólny z radiem i mechanikiem (`aparatura_lib.py`).
- Zgadnięte: treść tabliczki CAUTION i tabliczki wzmacniacza kompasu, barwa blatu i siedziska (brązowa skóra), przetarcia.

## Model GPT RC6B (2026-12-26)

- GPT wziął nasz model z 2026-12-24 i dołożył detal: wręgi i podłużnice, wiązki kabli, osłony przyrządów, skrzynkę interkomu, teczkę na mapy,
  uchwyt astrografu, okucia stołu i szuflady. Węzły `PIV_NAV_*`, tarcze i napisy są nasze, bez zmian.
- Odtworzenie: `python3 tools/models/nawigator_gpt.py PBM3D_RC6B_Nawigator.glb game/assets` (numpy, pillow), potem import w Godocie.
- Zdjęte z modelu GPT: mapa ze zmyślonymi wyspami i przybory leżące na arkuszu gry, wpisy w dzienniku lotu, emisja materiałów.
  Miejsce arkusza i kartki z wiatrem (`MapaNawigatora.NaStole`) jest powtórzone w skrypcie (`ARKUSZ`, `KARTKA`).
- Ozdoby bez działania: skrzynka INTERPHONE, bezpieczniki i przycisk przy tablicy, zegarki w szufladzie.
- 169 tys. trójkątów, 104 powierzchnie (przedtem 42 tys. i 60).
