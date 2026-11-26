# Nawigator: plan lotu, mapa i rachunek paliwa

Stanowisko nawigatora jako rola w grze: nawigator planuje trasę z odprawy tak,
żeby starczyło paliwa i żeby szyk omijał flak, potem prowadzi samolot po trasie.

## Etapy

| Etap | Zakres | Stan |
|---|---|---|
| N1 | Misja z odprawy (`MissionData`), plan lotu (`FlightPlan`), żywa mapa na stole i dziennik nawigatora (`NavChart`) | ten PR |
| N2 | Prawdziwy wiatr inny niż prognoza (`Atmosphere.set_wind_layers`), dryfomierz B-3 mierzy znos, `FlightPlan.wind_override` | do zrobienia |
| N3 | Pozycja zliczeniowa (DR) na mapie vs pozycja prawdziwa, poprawki z obserwacji (wybrzeże, miasta, astrodome) | do zrobienia |
| N4 | Prowadzenie: aktywny odcinek (`FlightPlan.active_leg`), kurs i czas do zwrotu dla pilota i autopilota | do zrobienia |
| N5 | Cel misji: czas nad celem, kurs bombowy z IP, wynik misji; paliwo zamawiane przed startem | do zrobienia |
| R | Radio: namiary radiokompasu, naprowadzanie na radiolatarnie z mapy (`MapFeatureData.Kind.BEACON`) | osobne zlecenie |

## N1: co jest w grze

- **Misja** `data/missions/m01_kessen.tres` (generator `tools/gen_missions.gd`):
  fikcyjna mapa (własny ląd, morze, ląd wroga), baza na pasie sceny testowej,
  zbiórka nad radiolatarnią z krążeniem 45 min, IP, cel, punkt zborny,
  proponowane punkty zwrotne, strefy flaku, lotniska myśliwców, prognoza
  wiatru (zachodni, 70 mph na 25 000 ft: tam z wiatrem, z powrotem pod wiatr).
- **Mapa na stole** (kadłub R75, papier stołu nawigatora): arkusz 0,49 x 0,45 m
  rysowany na żywo. Góra: mapa z trasą, opisy odcinków (kurs, mile), prognoza
  wiatru, róża, podziałka. Dół: dziennik nawigatora.
- **Obsługa celownikiem** (na stojąco albo siedząc, jak przyciski):
  - LPM na punkcie zwrotnym: chwyć, przesuń wzrokiem, LPM puść,
  - PPM na odcinku: nowy punkt zwrotny; PPM na punkcie zwrotnym: usuń,
  - kółko na punkcie zwrotnym: wysokość ±1000 ft (5000–30 000 ft),
  - C przybliża (czytanie dziennika); podpowiedź pod celownikiem pokazuje
    kurs, czas, paliwo odcinka lub punktu.
  - Punkty z odprawy (baza, zbiórka, IP, cel, punkt zborny) są stałe; na
    kursie bombowym (IP → cel) nie dodaje się zwrotów.
- **Dziennik** dla każdego odcinka: kurs geograficzny, wiatr na wysokości,
  poprawka na wiatr, kurs do utrzymania, wysokość, TAS, GS, mile, czas
  (z krążeniem), godzina nad punktem, galony, ile zostaje, mile we flaku.
  Na dole: czas lotu, zużycie, zostaje po wylądowaniu i werdykt:
  PALIWO OK / NA STYK (mniej niż 100 gal ponad rezerwę) / ZA MAŁO.

## Rachunek

- Trójkąt wiatru jak na E-6B (`NavMath.wind_triangle`), TAS z IAS w ISA.
- Wznoszenie z prędkością malejącą z wysokością; jeśli nie zmieści się na
  odcinku, reszta odbywa się w krążeniu nad punktem (wlicza się w krążenie
  z odprawy, np. zbiórkę).
- Zniżanie: osobne zużycie i prędkość opadania.
- Paliwo z karty `FuelChart` (gal/h dla przelotu w szyku, wznoszenia,
  zniżania, ryczałt na rozruch i kołowanie). Paliwo na pokładzie: z
  instalacji samolotu w chwili startu sceny.
- Jednostki z epoki: mile lądowe, mph, stopy, galony USA. Mapa w milach
  (wschód, północ); świat: +X wschód, -Z północ (`NavMath.world_to_map`).

## Paliwo: karta a symulacja

Karta planowania ma wartości zbliżone do B-17F (ok. 200–225 gal/h w szyku,
400 gal/h we wznoszeniu). Pomiar symulacji (2026-11-26, autopilot testowy,
mieszanka bogata, pełne obroty) dał ok. 380–510 gal/h, a z obrotami
ok. 1900/min i mieszanką ubogą ok. 300–340 gal/h przy pełnym gazie; na
25 000 ft samolot nie utrzymywał prędkości. Plan liczony z karty będzie się
więc rozjeżdżał z rzeczywistym zużyciem, dopóki silniki/opór nie zostaną
skalibrowane albo karta nie zostanie dopasowana do symulacji (etap N3/N5:
porównanie planu z faktycznym stanem zbiorników w locie).

HIST-TODO: wartości karty z „Flight Operation Instruction Chart” AN 01-20EF-1.
