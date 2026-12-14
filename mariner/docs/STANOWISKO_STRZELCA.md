# Stanowiska strzelców burtowych (PBM-3D)

Dwa km Browning AN-M2 .50 na łożach przy włazach burtowych H03 (lewy i prawy, st. 14,33), w przedziale za skrzydłem.
Kod: `game/src/Sim/Km.cs` (km i pocisk, bez Godota), `game/src/Gra/Strzelanie.cs` (serie, smugi, efekty),
`Gra.AktualizujBron` / `Gra.OknoWlazu` / `Gra.StrzelecLokalny` (kąty, właz, spust), `Siec.WyslijOgien`. Test: `testy` → `km`.

## Obsługa

| Klawisz | Co robi |
| --- | --- |
| F | stań przy km / odejdź (strzelec stoi, nie siedzi) |
| mysz | lufa idzie za wzrokiem w granicach otworu włazu (3 rad/s) |
| LPM | ogień; pierwszy strzał od razu po naciśnięciu |
| R | zacięcie → rączka zamka (1,6 s); pusta skrzynka (albo na żądanie) → nowa skrzynka z zapasu (7 s, reszta taśmy przepada) |

Na starcie właz jest zamknięty; gdy strzelec stanie przy km, właz odsuwa się do tyłu (~0,7 s), dopiero potem lufa wychodzi
na zewnątrz. Gdy nikt nie stoi przy km, lufa wraca wzdłuż burty i właz się zamyka.

## Liczby

| | Wartość | Źródło / uwaga |
| --- | --- | --- |
| kadencja | 800 strz./min | AN-M2 lotniczy 750–850 |
| v0 | 866 m/s | pocisk M2/M8 45,9 g, lufa 36″ |
| opór | Cd 0,30, gęstość z wysokości | po 500 m ~680 m/s, opad 1,9 m; po 1 000 m ~530 m/s (test `km`) |
| smugi | co 5. nabój, świeci 2,6 s (~1 800 m) | typowe ładowanie taśm |
| rozrzut | σ ≈ 1,5 mrad | łoże ręczne |
| skrzynka / zapas | 300 szt. + 3 skrzynki na burtę | **przypuszczalne** — AN 01-35ED-1 tego nie podaje |
| nagrzewanie | +1/150 na strzał, stygnie τ = 40 s | zacięcie rzadkie na zimno, prawie pewne przy całej skrzynce jedną serią |
| granice lufy | elipsa ±50° poziomo, ±45° pionowo od prostopadłej | otwór 0,66 × 0,76 m, 0,22 m od osi łoża |

## Sieć

Stan km liczy komputer strzelca. Do innych (przez hosta) idzie tylko zmiana spustu i stan skrzynki/zacięcia
(`Siec.WyslijOgien`, kanał niezawodny 4). Kąty lufy u innych wynikają z pozy strzelca (yaw/pitch, ~10 razy/s), więc każdy
komputer rysuje te same serie u siebie, bez wysyłania pocisków. Trafienia rozstrzyga host (`Strzelanie.Trafienie`).

## Flagi do prób

`--stanowisko=waist_L|waist_P --patrz=yaw,pitch --ogien` — strzelec od razu przy km, spust trzymany od 2 s.
Linia `KM …` przy `--zrzut` wypisuje stan km (gotowa, spust, wystrzelone, kąty, pociski w locie, smugi).
