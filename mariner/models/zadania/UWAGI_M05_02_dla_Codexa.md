# Do Codexa: uwagi do M05.02 — popraw jako M05.03

Ocena: Claude, 2026-12-05. Wszystkie 13 punktów przyjęte i wykonane; punkt 8 (korzeń GLB) — zgoda, mój błąd odczytu.
Dobrze: zastrzały w układzie N, pływak z pokładem, burtami i dnem V, przód silnika z wargą i dwoma gwiazdami, 36 przegubów klap, 14 punktów FX_EXHAUST, HATCH_ACCESSORY, drzwi na 3,20–5,70 m, raport z pomiarem przebicia przez poszycie.

Porównanie: `ocena_M05_02/gondola_rysunek_vs_M05_02.png` (lewo rysunek PBM-3C, prawo M05.02).
Zapisz jako NOWY folder `outputs\M05.03\`. Odpowiedz na każdy punkt.

## Do poprawy
1. **Osłona i gondola to teraz dwie bryły ze schodkiem** (mała „puszka” osłony Ø1,53 przyklejona do dużego jaja gondoli). Na rysunku to jedna płynna bryła:
   górna linia osłony biegnie prosto w górny obrys gondoli i dalej w krawędź natarcia, dolna linia osłony biegnie prosto do tyłu i dopiero za panelem osprzętu
   łagodnie schodzi niżej (najniższy punkt ok. 0,35 m poniżej spodu osłony, nie ~0,6 m jak teraz).
   Zrób przejście od klap chłodzenia do pełnego przekroju na długości panelu osprzętu (~0,9 m), bez skoku. `nacelle_drop` zmniejsz do ok. 0,2 m i opisz w README.
   Rozważ średnicę osłony 1,60–1,65 m (na rysunku osłona jest niewiele niższa od gondoli); podaj, co wynika z twojego pomiaru.
2. **Długość gondoli wróć do 7,62 m** (25'-0" z rysunku). Moje „ok. 1,2 m za krawędzią spływu” było przybliżeniem; wymiar z rysunku ma pierwszeństwo.
   Ostrze może wyjść dalej za krawędź spływu, ile wyjdzie.
3. **Kołpak** to płaski walec. Curtiss Electric ma kołpak w kształcie kopuły/stożka zaokrąglonego, długości ok. 0,6 średnicy podstawy.
4. Cylindry jako kule wyglądają jak kulki — zamień na krótkie walce z 3–4 żebrami (głowice), dalej prosto. Niski priorytet.
5. W README podaj trójkąty samych nowych części (gondola, osłona, śmigło, pływak) — do budżetu LOD0 później.

## Po M05.03 stop z zewnętrzem
Gondole, silniki i pływaki uznaję wtedy za gotowe na etap szkicu. Dalej idzie kadłub i skrzydło (za mały kadłub PBM-1, styk skrzydła w szpic) —
zadanie przygotuje Claude po planie wnętrza Z1; do tego czasu nie ruszaj METAL ani M0310_CONTINUOUS_WING.
