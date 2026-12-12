# Stanowisko radarzysty (gra)

Model: `game/assets/stanowiska/STATION_RADAR.glb` (STANOWISKA_v10, GPT RADARZYSTA v04, **zastępca do czasu researchu**).
Kod: `src/Sim/KabinaRadar.cs`, `src/Sim/SystemyRadar.cs`, `src/Gra/KokpitRadar.cs` (obraz ekranów shaderem).
Radarzysta siedzi przy lewej burcie (x −0,75, s 4,87), twarzą do przodu.

Napisów przy gałkach w modelu brak, więc funkcje gałek to **założenie gry**, wzorowane na radarze poszukiwawczym
typu AN/APS-15 (PBM-3D).

## Obsługa

1. Zasilanie: wyłącznik szyny 10 „radar” u mechanika (rys. 28-15) i bezpiecznik „radar ASG” u pilotów (pulpit 12).
2. Przełączniki pod ekranem (od lewej): **zasilanie** (żarzenie, ok. 60 s rozgrzewania), **nadajnik** STANDBY/OPERATE,
   **obrót anteny** STOP/ROTATE (6 obr/min).
3. Pokrętła po lewej od ekranu (od góry): **zakres** 4 / 20 / 50 / 100 Mm, **wzmocnienie**, **jasność**, ostrość (nieaktywne).
4. Pokrętła u góry po prawej: **strojenie** odbiornika i **pochylenie anteny** (±10°, zmienia zasięg ech od fal).
5. Przełączniki z lewej strony (pionowo): środkowy to **tryb SEARCH / BEACON**, pozostałe nieaktywne.

Pobór: 15 A po włączeniu, +30 A nadajnik, +5 A obrót anteny.

## Obraz

- **PPI (duży ekran)**: wiązka obiega ekran, echa świecą i gasną (poświata). Pośrodku ciemne koło do odległości równej
  wysokości lotu (brak ech bliżej niż wysokość), dalej echa od fal (więcej przy dużym wzmocnieniu i małym zakresie).
- **Wskaźnik A (mały ekran)**: linia podstawy z „trawą” szumu, echo bazy podskakuje, gdy antena patrzy na bazę.

## Baza (założenie gry, w punkcie startu)

- SEARCH: statki bazy widać do ok. 25 Mm, strojenie ok. 30 % skali.
- BEACON: radiolatarnia radarowa bazy widoczna do ok. 100 Mm, mocne echo, strojenie ok. 62 % skali.

Okręt-cel misji patrolowej (SEARCH, strojenie ok. 30 %) widać do ok. 55 km, zależnie od horyzontu radarowego (MISJA_PATROLOWA.md). Wysp i innych samolotów jeszcze nie ma.
