# Stanowisko radarzysty (gra)

Model: `game/assets/stanowiska/STATION_RADAR.glb` — radar **AN/APS-15** (Claude, 2026-12-19, skrypt `tools/models/radar_aps15.py`,
18,5 tys. trójkątów, napisy i skale na płytach w atlasie `RADAR_PANELE`). Zastąpił model zastępczy GPT RADARZYSTA v04.
Kod: `src/Sim/KabinaRadar.cs`, `src/Sim/SystemyRadar.cs`, `src/Gra/KokpitRadar.cs` (obraz ekranów shaderem).
Radarzysta siedzi przy lewej burcie (x −0,75, s 4,87), twarzą do przodu.

## Źródła

- **AN 01-35ED-1** (PBM-5, rozdz. V par. 4): fotel radarzysty po lewej stronie pokładu, przed stołem nawigatora, twarzą do przodu,
  nieregulowany, tapicerowany, pas typu pilota; skrzynka interfonu „outboard of Radar operator's left shoulder”.
- **RADTWOA** (Radar Bulletin 2A, US Navy 1945), AN/APS-15: radar X-band do patrolu, wskaźnik z ekranami PPI i A, skrzynka sterowania,
  antena w kopule (wiązka 3°), zakresy 5/20/50/100 mil ze znacznikami co 1/5/10/20 mil, pochylenie ±20° ze stabilizacją,
  sektor, „open center”, beacon. PBM-3C/3D miały kopułę APS-15 za kokpitem.
- **NASM A20070050000**: skrzynka sterowania **C-60/AP** do AN/APS-15 (Philco), 22,9 × 39,1 × 8,9 cm — tyle ma w modelu.
- Założenie (brak zdjęcia płyty): rozmieszczenie gałek na płytach i ich podział między wskaźnik i skrzynkę sterowania.

## Model

- Stół (blat 0,72 m nad pokładem) na wsporniku burtowym i dwóch nogach; wskaźnik na tacy z 4 amortyzatorami, PPI 5" i ekran A 3",
  uchwyty, żaluzje, tabliczka ostrzegawcza, złącza i kable do burty.
- Skrzynka C-60/AP na wsporniku, obrócona 25° do fotela i odchylona 12°.
- Skrzynka interfonu na burcie przy lewym barku, słuchawki na haku, podkładka z dziennikiem radaru (RADAR LOG) pod iluminatorem
  (od 2026-12-22; wcześniej zasłaniała szybę i wchodziła w jej ramę).
- Pivoty jak w starym modelu (`PIV_CONTROL_00…11`, `PIV_SWITCH_00…05`, `PIV_RADAR_SEAT_*`). Pokrętła w spoczynku = minimum
  (kreska na 7:30), 270° w prawo; dźwigienki w spoczynku do góry.

| Płyta | Element | Pivot |
|---|---|---|
| Skrzynka C-60/AP | POWER, TRANSMITTER, ANTENNA, FUNCTION (SEARCH/BEACON), A.F.C. | SWITCH_00, 01, 02, 04, 05 |
| | TUNING, RCVR GAIN, ANT. TILT, S.T.C., BEACON GAIN, SECTOR | CONTROL_00, 03, 01, 06, 07, 10 |
| Wskaźnik | RANGE (5/20/50/100), INTENSITY, FOCUS | CONTROL_02, 04, 05 |
| | RANGE MARKS, MARKER INT., OPEN CENTER, DIAL LIGHTS | SWITCH_03, CONTROL_08, 09, 11 |

## Obsługa

1. Zasilanie: wyłącznik szyny 10 „radar” u mechanika (rys. 28-15) i bezpiecznik „radar ASG” u pilotów (pulpit 12).
2. Skrzynka sterowania: **POWER** (żarzenie, ok. 60 s rozgrzewania), **TRANSMITTER** STAND-BY/OPERATE,
   **ANTENNA** STOP/ROTATE (6 obr/min), **FUNCTION** SEARCH/BEACON.
3. Wskaźnik: **RANGE** 5 / 20 / 50 / 100 Mm, **INTENSITY**, **FOCUS**, **RANGE MARKS** i **MARKER INT.**
4. Skrzynka sterowania: **TUNING**, **RCVR GAIN**, **ANT. TILT** (±20°, zmienia zasięg ech od fal), **S.T.C.**, **BEACON GAIN**.
5. Od 2026-12-20 działają też (założenia gry): **A.F.C.** = szersze okno strojenia (TUNING ±24 zamiast ±15), **OPEN CENTER** = dziura w środku PPI do 15 % promienia (domyślnie wył.),
   **SECTOR** = antena omiata tylko wycinek przed dziobem (do ±27°), echo poza sektorem nie jest malowane ani przekazywane klawiszem B. Nie ma już nieaktywnych elementów radaru.

Pobór: 15 A po włączeniu, +30 A nadajnik, +5 A obrót anteny.

## Obraz

- **PPI (duży ekran)**: wiązka obiega ekran, echa świecą i gasną (poświata). Pośrodku ciemne koło do odległości równej
  wysokości lotu (brak ech bliżej niż wysokość), dalej echa od fal (więcej przy dużym wzmocnieniu i małym zakresie).
- **Wskaźnik A (mały ekran)**: linia podstawy z „trawą” szumu, echo bazy podskakuje, gdy antena patrzy na bazę.

## Baza (założenie gry, w punkcie startu)

- SEARCH: statki bazy widać do ok. 25 Mm, strojenie ok. 30 % skali.
- BEACON: radiolatarnia radarowa bazy widoczna do ok. 100 Mm, mocne echo, strojenie ok. 62 % skali.

Okręt-cel misji patrolowej (SEARCH, strojenie ok. 30 %) widać do ok. 55 km, zależnie od horyzontu radarowego (MISJA_PATROLOWA.md). Wysp i innych samolotów jeszcze nie ma.
