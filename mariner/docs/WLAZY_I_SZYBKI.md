# Otwierane włazy i boczna szybka pilota — stan prac (2026-12-22, czeka na akceptację renderów)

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

## Plan podpięcia
1. Rendery części, akceptacja użytkownika, dopiero potem wstawienie do gry.
2. Stan jako elementy `Kabina` (jak `WLAZ_53`): klikanie i wspólny stan w sieci bez nowego protokołu. H03: ten sam stan zamiast lokalnych wlazL/wlazP.
3. Otwory wycinają shadery (`samolot.gdshader`, `ShaderSzyby`), `PBM3D_gra.glb` bez zmian.
4. Skutki: szum wiatru, opór (`PoleOporuDodatkowe`), woda przez otwarte włazy (`Systemy.Woda`), krople deszczu tylko na szkle.
5. Drzwi w grodziach osobno: kolizja w `Wnetrze.Przejscie`, boty (`ChodBota`), przelewanie wody między przedziałami.

Podział z wątkiem łowienia i pływania (gałąź `claude/project-thread-i5r5lm`): tam przejście gracza na zewnątrz (klawisz E, warunek
w `Gra.CzemuNieWyjdzie()`), tutaj klapy i ich stan. Tamten wątek ma jeden właz kabiny na x = 0, a w samolocie były dwa, przy x ok. ±0,47.
