# Zlecenie: nos B-17F według rzutu trzech widoków (do zrobienia w modelu)

Podstawa: rzut trzech widoków B-17F od użytkownika (2026-11-29), nałożony na rzuty ortogonalne gry tą samą skalą (rozpiętość 31,62 m). Narzędzie: `tools/capture_ortho.gd` (bok, góra, przód i zbliżenia nosa, 25 i 150 px/m, `reports/screens/ortho/`).

## Wynik porównania (R101 w grze)

- Rozpiętość, długość, skrzydło, gondole i śmigła, statecznik pionowy z płetwą grzbietową, usterzenie poziome, wieżyczki: zgodne z rysunkiem, średnio ok. 10 cm (rozdzielczość rysunku to ok. 7 cm na piksel).
- Kopuła nosa (`Nose_bubble`): w R101 prawie walec zakończony półkulą, górą wyżej niż rama (z boku i z góry „bańka”). Na rysunku stożek zwężający się od ramy do zaokrąglonego czubka. **W grze poprawione w kodzie** (`FuselageModel._taper_nose_cone`, profil `R101_NOSE_PROFILE`): wierzchołki kopuły przeskalowane w przekroju, długość i gniazdo karabinu bez zmian. Docelowo lepiej mieć to w modelu, bo ramki szyb w kopule też się zwężają (są w tej samej siatce).
- Spód nosa: w R101 linia brzucha od skrzydła do ramy nosa podnosi się o ok. 0,55 m (y −1,30 przy z −2,5 do −0,74 przy ramie z −5,95). Na rysunku jest prawie prosta, ok. y −1,1 (±0,1 m). Przy ramie nosa spód jest ok. 0,3 m za wysoko; R87 miał tam −1,03 i był bliżej rysunku. Góra nosa (y ok. 0,8 przy ramie) zgadza się z rysunkiem.

## Do zrobienia w modelu

1. **Kopuła nosa jako stożek**: od ramy (z −5,95, przekrój ok. ±0,86 × 1,5 m) do czubka przy z ok. −7,0; połowa przekroju jako ułamek ramy: 0,94 w 1/4 długości, 0,69 w połowie, 0,43 w 3/4, czubek zaokrąglony o promieniu ok. 0,15–0,2 m, gniazdo kulowe karabinu w czubku (środek y ok. 0,05–0,1). Górna linia bez wybrzuszenia ponad ramę.
2. **Głębszy spód nosa**: poszycie `Skin` od ok. z −3,5 do ramy nosa z linią brzucha prawie prostą (y ok. −1,05…−1,15); rama kopuły i kopuła odpowiednio niżej u dołu (przekrój ramy ok. y −1,05…0,8 zamiast −0,74…0,78). Okienko celownika bombowego w dolnej części kopuły.
3. **Wnętrze nosa dopasowane do poszycia**: podłoga nosa, gródź S3 i wyposażenie przy ścianach tak, żeby nic nie wystawało (dziś gra dociąga podłogę i grodź R87 do węższego nosa R101 i przesuwa zegar, butle tlenu i skrzynkę).
4. Te same wymagania co w `docs/ZLECENIE_KOKPIT.md` (GLB, metry, +Y w górę, przód −Z, układ R101 bez przesunięć, szkło jako osobna siatka z ramkami osobno).

Po dostarczeniu modelu z punktami 1–2 zwężenie w kodzie (`_taper_nose_cone`) trzeba wyłączyć.

**Stan 2026-11-30:** punkty 1–2 (oraz pochylony wiatrochron) gra ma już we własnej skorupie `tools/build_hull_shell.py` (szyby w linii poszycia, bez ram w zagłębieniach). Model od autora jest potrzebny tylko, jeśli ma zastąpić skorupę (np. z nitami, ramkami szyb i wnętrzem nosa pod nowy kształt).
