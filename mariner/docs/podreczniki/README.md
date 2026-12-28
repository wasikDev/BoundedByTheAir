# Podręczniki pokładowe stanowisk (pre-alfa)

Pokładowe podręczniki dla graczy, w stylu instrukcji US Navy z 1944 r.: format A5, tekst po polsku, nazwy z tabliczek po angielsku.
Opisują to, co gra robi w pre-alfie (stan main po PR 337, 2026-12-28).

| Nr | Stanowisko | Plik |
|---|---|---|
| 0 | instrukcja ogólna całej załogi (sterowanie, misja, rany, boty, karta skrótów) | `Podrecznik_pokladowy_Nr0_Instrukcja_ogolna.pdf` |
| 1 | piloci (pierwszy i drugi) | `Podrecznik_pokladowy_Nr1_Piloci.pdf` |
| 2 | mechanik pokładowy | `Podrecznik_pokladowy_Nr2_Mechanik.pdf` |
| 3 | radiooperator | `Podrecznik_pokladowy_Nr3_Radiooperator.pdf` |
| 4 | nawigator i radarzysta | `Podrecznik_pokladowy_Nr4_Nawigator_Radar.pdf` |
| 5 | postępowanie awaryjne całej załogi (pożar, woda, paliwo, klapy, lód, radio, radar) | `Podrecznik_pokladowy_Nr5_Postepowanie_awaryjne.pdf` |

Każdy ma: obsługę stanowiska w grze, rysunki z numerami (numery jak w tabliczkach gry tam, gdzie gra je pokazuje),
instalacje, procedury, awarie, zadania w misji patrolowej i kartę skrótów do wycięcia. Elementy nieaktywne są kursywą.

Awarie z części F katalogu awarii (pożary, zrzut paliwa, korba klap, woda w kadłubie, lampy radia, radar…)
opisuje Nr 5, a stanowiskowe skróty są w Nr 1–4.

## Odświeżenie 2026-12-28 (po PR 337)

- Nr 1: tablica pilotów i pulpit w układzie instrukcji PBM-3D (rys. 6, 7 i 8), nowe opisy pulpitu, interkom z suwakiem, światła, limity czasu mocy silnika, odprawa w bazie.
- Nr 2: tablica elektryczna PBM-3D (rys. 15, numery 1–36, MAIN BUS 1–12, obwody U/L), rozruch z agregatu, HULL TANK zamiast boosterów, pojemności zbiorników.
- Nr 0: baza, tratwa, tonięcie, wieżyczki (zacięcia, napinanie), bot-bombardier, nowy stan misji. Nr 3–5: nowe nazwy wyłączników (MAIN BUS 5, 10, 11), przerwa INVERTER.
- Rys. 3 w Nr 2 (tablica zegarów, rys. 16 PBM-3D) i rys. 1 (przegląd, render bez fotela: `cut=0.3`) są z nowego `TABLICA_ZEG3D.glb`. Rys. 3 robi `zrodla/zeg3d_rys3.py` z renderu `TABLICA_ZEG3D.glb` (`w=1800&h=3000&hw=0.6&dir=0,0,-1`, plik `/tmp/pod/z_c.png`); numery 1–28 postawione ręcznie na tarczach. Rys. 4 w Nr 2 i rys. 3–4 w Nr 1 nadal ze starego renderu.
- Nie sprawdzano w grze, tylko wg `docs/` i modeli: liczby w procedurach, numery tabliczek (poza rys. 1 i 2 w Nr 1 oraz rys. 2 w Nr 2, które są renderem z GLB).

## Jak odtworzyć

`zrodla/` zawiera generatory (Python → HTML → PDF przez Playwright):

- `gen_common.py` — szablon strony, styl, rysunki z numerami, okładka;
- `gen_ogolna.py` — Nr 0 (bez rysunków; stan main po PR 280);
- `gen_pilot.py`, `gen_mech.py`, `gen_radio.py`, `gen_nav.py`, `gen_awarie.py` — treść;
- `pdf.js` — HTML → PDF i kontrola przepełnionych stron (`node pdf.js in.html out.pdf`);
- `index.html` + `shot.js` — render modeli GLB (three.js) z rzutowaniem węzłów `PIV_`/`INST_`/`PED_` na obraz (pozycje numerów);
- `fonts/` + `fonts.css` — Oswald, Old Standard TT, Courier Prime, Special Elite (licencja SIL OFL).

Generatory czytają rysunki z `/tmp/pod/` (PNG + JSON punktów), a renderer działa w `/tmp/r3` z `npm i three@0.170`
i `python3 -m http.server 8765` (do `/tmp/r3` kopiuje się `index.html`, `shot.js` i GLB z `game/assets/kokpit` oraz `stanowiska`).
Rysunki Nr 1 i 2 (2026-12-28): tablica `KOKPIT_1_0.glb,TABLICA.glb,PULPIT.glb`, `grp=INST_&dir=0,0,1&cut=0.2&hw=0.27&off=0,0.03,0`;
pulpit `KOKPIT_1_0.glb,PULPIT.glb`, `grp=PIV_PED,PED_&dir=0,1,0&up=0,0,-1&cut=0.3`; tablica elektryczna `STATION_FE.glb,TABLICA_EL3D.glb`, `grp=PIV_EL3D&dir=0,0,-1&cut=0.5&hw=0.37`. Rysunki (PNG) leżą w plikach projektu: `pbm3d/podreczniki/zrodla/`
(w repo PNG idą przez LFS, którego sesja Claude nie wypycha).

## Rysunek radaru w Nr 4 (2026-12-20)

Rys. 2 pokazuje model AN/APS-15 (PR 156, `pbm3d/radar_aps15/STATION_RADAR.glb`): skrzynka sterowania C-60/AP po lewej, wskaźnik z PPI i A po prawej,
18 numerowanych elementów z tabliczkami modelu (POWER, TRANSMITTER, ANTENNA, FUNCTION, A.F.C., TUNING, RCVR GAIN, ANT. TILT, S.T.C., BEACON GAIN, SECTOR,
RANGE, INTENSITY, FOCUS, RANGE MARKS, MARKER INT., OPEN CENTER, DIAL LIGHTS). Render (three.js, widok od +s, bez tapicerki, zieleni, masonitu i blatu):

    cd /tmp/r3 && W=1500 H=1000 node shot.js "index.html?f=STATION_RADAR.glb&grp=PIV_SWITCH_00,PIV_CONTROL_02&dir=0,0,1&hw=0.29&off=-0.01,-0.115,0&hide=tapicerka,masonit,zielen,blat&w=1500&h=1000" /tmp/pod/rad_all.png

potem `wytnij('/tmp/pod/rad_all.png', '/tmp/pod/rad_all.json', (140,30,1380,870), '/tmp/pod/n_fig2.png', extra={'PPI':[915,405],'ASC':[1198,290]})`
z `gen_common.py`. Stary rysunek (poprzedni model konsoli) leży w plikach projektu jako `n_fig2_stary.png`.
