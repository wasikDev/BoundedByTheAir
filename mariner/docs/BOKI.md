# Stery, burty i sufit pilotów: układ PBM-3D (2026-12-27)

`tools/models/boki_3d.py` → `game/assets/kokpit/BOKI.glb`. Skrypt usuwa też z `KOKPIT_1_0.glb` dawne części PBM-5: skrzynki CABIN AIR, PANEL LIGHT
i INTERPHONE, wolanty, kolumny, pedały, podłokietniki, słuchawki, skrzynkę TRIM TABS i tabliczki dźwigni, a odbiorniki ARA przesuwa za dźwignie.

Kolejność po nowym modelu kokpitu: `kokpit_1_0.py` → `kokpit_1_0_ruchome.py` → `pulpit_osprzet.py` → `tablica_3d.py` → `boki_3d.py` → `szyba3.py` → `poszycie_szyby.py` → import w Godocie →
`--wiz-json` → `nadruki_pilotow.py` → import. Skrypty osprzętu wymagają pakietu `embreex` (cienie i przetarcia: `wykonczenie.py`).

Uwaga: `KOKPIT_1_0.glb` przerabia się raz. Po zmianie list `USUN` albo `ZOSTAW` trzeba najpierw przywrócić plik sprzed `boki_3d.py`.

## Źródło
Instrukcja pilota PBM-3D, AN 01-35EE-1, rys. 6 i 8–11. Jest chroniona prawem autorskim: skanów nie wrzucać do repo.

## Co jest
- **Wolant**: czarny wieniec otwarty u góry, trzy ramiona, wcięcia na palce, gładka piasta, przycisk interkomu na lewym rogu. Kolumna to prosta rura.
  Od 27.12 wolanty z przyciskami są z modelu GPT, w osobnym `WOLANTY.glb`: `tools/models/wolanty_gpt.py <assets/kokpit> <PBM3D_WOLANTY.glb>`, puszczać po każdym `boki_3d.py`
  (usuwa z `BOKI.glb` dawne wolanty). Osie, obrys i chwyt bez zmian. Zgadnięte: profile ramion, piasta, śruby, obejmy, zużycie.
- **Pedały**: długie wąskie płyty z gumą, za nimi okrągłe otwory w grodzi.
- **Burty**: gładka ściana z nitami i jasną wnęką. W niej skrzynka interkomu (`STACJA_L/P`, `WTYK_TEL_*`, `WTYK_MIC_*`), reflektorek i jego wyłącznik.
  Na lewej burcie słuchawki, na prawej jedyny wywietrznik (`NAWIEW_P`).
- **Sufit**: belka od szyby do tyłu, dźwignie śmigieł z literą P, czarna tabliczka i dopiero za nią odbiorniki ARA.
- **Trymery**: osobne wsporniki i skrzynki AILERON / ELEVATOR oraz RUDDER TAB, przy kołach bębny z podziałką obracane razem z kołem.
- Podłokietniki z giętych rur, ciemne poduszki foteli.

## Co zniknęło z gry
Nie ma tych elementów na zdjęciach PBM-3D: `NAWIEW_L`, `TABL_JASNOSC_*`, `TABL_BIALE_*`, `TABL_CZERW_*`, `ICS_RADIO_*`. Tablicę oświetlają lampy fluorescencyjne
i lampki pulpitu, a głośność ARA idzie za gałką `STACJA_*` (pełna od połowy skali). Otwarty wywietrznik przyspiesza odszranianie szyb, zamknięty zostawia 20 % tempa.

## Zgadnięte
- Wszystkie wymiary i położenia, dobrane na oko do zdjęć: kąty ramion wolantu, wielkość pedałów, promień otworów, głębokość wnęki, kształt podłokietników.
- Napisy na skrzynce interkomu i treść tabliczki na suficie (na zdjęciu nieczytelne w całości), przekładnie i podziałka bębnów trymerów.
- Brak wywietrznika na lewej burcie (na zdjęciu widać tylko prawy). Słuchawki: wygląd i miejsce.
- Kolory, siła przetarć i brudu, przeliczenie głośności ARA i odszraniania.
- Skrzynka na belce sufitowej kończy się pod szybą dachu (4,17 i 4,18 m), wyżej wystawałaby na zewnątrz.
