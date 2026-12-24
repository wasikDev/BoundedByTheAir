# Otwierane włazy i boczna szybka pilota — w grze od 2026-12-22

**Zrobione:** `tools/models/wlazy.py` tworzy `WLAZY.glb` (szybki L/P, dwa włazy ewakuacyjne w dachu kabiny, dwa włazy dziobu).
Rendery obejrzane i pokazane użytkownikowi (pliki projektu: pbm3d/wlazy/; granice wycięć w podglad_render/main.js, CUT).

## Co się otwierało
| Element | Źródło | Położenie (s od nosa, h nad stępką) |
| --- | --- | --- |
| Boczna szybka pilotów, przesuwna, L i P | SAD s. 84 SLIDING SASH | s 3,16–4,10, h 3,37–3,77 |
| Włazy ewakuacyjne w dachu kabiny, dwa | SAD s. 84; AN „pilot and co-pilot's escape hatches” | s 3,36–3,86, x ±0,02–0,92 |
| Właz wejściowy (P) i kotwiczny (L) w dziobie | AN, dostęp do samolotu; SAD BOW BOARDING HATCH | s 1,39–2,05, h 1,37–2,54 |
| Włazy burtowe H03 | AN; SAD: składane do środka | s 14,33, w grze już się odsuwają |
| Drzwi wodoszczelne w grodziach | AN; lista przed startem: zamknięte | brak skrzydeł w modelu |

Pasek szwu H02 (s 7,34–8,07, obie burty) nie ma potwierdzenia na rysunku s. 84. AN: otwarte włazy i okna zwiększają opór.

**Zgadnięte:** przesuwa się przednia połowa szybki, do tyłu; zawias włazu dachowego na zewnętrznej krawędzi (odczyt z rysunku);
włazy dziobu otwierane na zewnątrz na przednim zawiasie (okucia modelu GPT); kąty i grubości.

## Jak działa w grze
- Osiem elementów kabiny (`Sim/Wlazy.cs`): `SZYBKA_L/P`, `WLAZ_62_L/P`, `WLAZ_DZIOB_L/P`, `WLAZ_BURTA_L/P`. Klik w uchwyt otwiera i zamyka;
  stan jest wspólny w sieci jak każdy przełącznik. Włazy burtowe otwiera też, jak dotąd, strzelec przy km.
- Ruch, uchwyty i materiały: `Gra/KokpitWlazy.cs`, model `assets/samolot/WLAZY.glb`. Otwory w kadłubie i oszkleniu wycinają shadery
  (`w_wlazie`, `w_szybce`); po zmianie modelu od GPT uruchomić `wlazy.py` i sprawdzić te granice.
- Przy otwartym otworze głośniejsze silniki i wiatr. Krople deszczu zostają na szkle, więc przez otwartą szybkę widać czysto.
- Woda: przelew, gdy fala sięga ponad próg włazu, i bryzgi przez włazy dziobu przy kołowaniu. Szybki i dach nie przepuszczają wody.
- Test: `testy` → `wlazy`. Sieć: `tools/siec/proba_sieci.sh` z flagą klientów `--wlazy` (gracze G1–G4 klikają po dwa elementy). W locie włazy dziobu
  zatrzaskuje host, więc klikający widzi je otwarte najwyżej ok. sekundy, a skrypt pisze przy nich „RÓŻNE”; to poprawne.

**Wartości zgadnięte:** opór otwartych (0,01 m² szybka, 0,12 dach, 0,25 dziób, 0,05 burta), bryzgi do 10 L/s, zatrzaskiwanie włazów
dziobu powyżej 60 kt, czasy ruchu 0,6–1 s, zasięg dźwięku ok. 2,5 m.

**Nie zrobione:** drzwi wodoszczelne w grodziach (kolizja w `Wnetrze.Przejscie`, boty, przelewanie między przedziałami).

Wątek łowienia i pływania (gałąź `claude/project-thread-i5r5lm`): przejście gracza na zewnątrz (klawisz E). Warunek „właz otwarty”
dopisuje się w `Gra.CzemuNieWyjdzie()`. W kabinie są dwa włazy, przy x ±0,47, a nie jeden na x = 0.

**2026-12-24:** między skośnym słupkiem a zamkniętą szybką był klin prześwitu (rama szybki kończyła się ok. 12 mm za słupkiem). Wypełnia go stały
odbój w `SZYBKA_SLUPEK_*`. Uchwyt stoi na dwóch płytkach przykręconych do ramy (miejsce i kształt zgadnięte).
