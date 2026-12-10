# Stanowisko nawigatora (gra)

Model: `game/assets/stanowiska/STATION_NAV.glb` (STANOWISKA_v10, GPT NAWIGATOR v10). Kod: `src/Sim/KabinaNawigator.cs`,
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
