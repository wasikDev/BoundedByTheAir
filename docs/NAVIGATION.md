# Nawigator: plan lotu, mapa i rachunek paliwa

Stanowisko nawigatora jako rola w grze: nawigator planuje trasę z odprawy tak,
żeby starczyło paliwa i żeby szyk omijał flak, potem prowadzi samolot po trasie.

## Etapy

| Etap | Zakres | Stan |
|---|---|---|
| N1 | Misja z odprawy (`MissionData`), plan lotu (`FlightPlan`), żywa mapa na stole i dziennik nawigatora (`NavChart`) | PR #35 |
| N2 | Prawdziwy wiatr inny niż prognoza (`MissionData.true_wind_*` → `Atmosphere`), dryfomierz B-3 (`DriftMeter`) mierzy znos i prędkość względem ziemi, wiatr do dziennika (`FlightPlan.measured_winds`) | PR #35 |
| N3 | Pozycja zliczeniowa (`DeadReckoning`) na mapie vs pozycja prawdziwa, namiary z obserwacji, teren misji na ziemi (`MissionTerrain`, `MissionGround`) | PR #35 |
| N4 | Prowadzenie: aktywny odcinek (`FlightPlan.active_leg`), kurs i wysokość dla pilota i autopilota (`AircraftNode.give_nav_order`, prowadzenie ciągłe) | PR #35 |
| N5 | Cel misji: wyznaczony czas nad celem, krążenie nad zbiórką, zamawianie paliwa na ziemi, wynik zrzutu i prawdziwy ślad (`MissionResult`) | PR #35 |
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

## N2: wiatr i dryfomierz

- Misja ma wiatr prawdziwy (`true_wind_from_deg`, `true_wind_mph`), inny niż
  prognoza: na wysokości silniejszy (100 mph na 25 000 ft) i z 305°. Wieje w
  symulacji od startu sceny (samolot startuje w locie już z wiatrem).
- Dryfomierz B-3 stoi przy fotelu nawigatora (z prawej). Celownik na okularze,
  LPM: widok w dół przez przyrząd (przykręcony do kadłuba, góra = przód).
  - kółko albo mysz w poziomie: obrót siatki, aż ziemia płynie wzdłuż linii;
    kąt siatki = znos (P/L),
  - LPM, gdy punkt ziemi jest na przednim drucie poprzecznym, i LPM, gdy dojdzie
    do tylnego: z wysokości (wysokościomierz) i czasu wychodzi prędkość względem
    ziemi (druty ±8°, odległość 2·h·tan 8°),
  - przyrząd liczy wiatr jak E-6B z kursu (FLUXGATE), TAS (z IAS i wysokości),
    znosu i GS; PPM wpisuje go do dziennika,
  - Esc lub F: odejście od okularu.
- Wiatr zmierzony zastępuje prognozę na odcinkach do ±3000 ft od wysokości
  pomiaru; dziennik oznacza go gwiazdką, mapa wypisuje pod prognozą.
- Na paliwo w obie strony wiatr wpływa mało (tam z wiatrem, z powrotem pod
  wiatr), ale znos jest duży: bez pomiaru samolot zjeżdża z trasy (N3).

## N3: pozycja zliczeniowa i teren

- Teren misji (`MissionTerrain`) jest liczony raz z ziarna misji: linia
  własnego wybrzeża i wybrzeża wroga (szum), rzeki, lasy, miasta i lotniska z
  odprawy. Ta sama geometria rysuje się na arkuszu mapy i na ziemi w świecie
  (`MissionGround` piecze ją do tekstury 4096 px, shader ziemi czyta ją po
  współrzędnych świata w milach). Z samolotu widać więc to samo wybrzeże,
  rzeki i miasta co na mapie, i z nich bierze się namiar.
- Pozycja zliczeniowa (`DeadReckoning`) idzie 4 razy na sekundę z kursu
  (FLUXGATE), TAS z IAS i wysokości oraz wiatru z dziennika (prognoza albo
  zmierzony). Prawdziwy wiatr jest inny, więc DR odjeżdża od pozycji
  prawdziwej: na domyślnym planie bez poprawek ok. 40 mi po dwóch godzinach.
- Na mapie: przerywany ślad DR (punkt co 30 s), krzyżyk „DR hh:mm”, trójkąty
  namiarów z godziną i ramka z odcinkiem, odejściem od trasy, odległością i
  czasem do punktu oraz kursem (już z poprawką na wiatr).
- Namiar: PPM na pustej mapie stawia pozycję w tym miejscu (nawigator
  rozpoznał wybrzeże, miasto, rzekę). Od niego DR liczy dalej.
- `FlightPlan.update_progress` przełącza aktywny odcinek, gdy DR jest 3 mi od
  punktu albo go minął; `guidance()` daje dane do ramki i do N4.

## N4: kurs dla pilota

- W ramce prowadzenia na mapie są dwa przyciski (celownik + LPM):
  - **PODAJ KURS PILOTOWI**: nawigator podaje kurs do utrzymania (z
    poprawką na wiatr z dziennika, z pozycji zliczeniowej do aktywnego
    punktu) i wysokość punktu (najmniej 3000 ft),
  - **CIĄGLE**: prowadzenie ciągłe, kurs podawany co 30 s.
- Włączony autopilot od razu przejmuje kurs i wysokość. Pilot w fotelu
  widzi polecenie u góry ekranu („Nawigator: kurs 259°, 24 000 ft — do: …”),
  przez kilka sekund po nowym poleceniu na żółto.
- Kurs jest tak dobry jak pozycja zliczeniowa i wiatr: bez pomiaru
  dryfomierzem i namiarów samolot posłusznie leci tam, gdzie nawigator
  myśli, że jest trasa.

## N5: cel misji

- Odprawa wyznacza **czas nad celem** (misja 1: 10:05, okno ±5 min). Mapa
  pisze pod prognozą wiatru czas wyznaczony i planowany; poza oknem na
  czerwono. Plan domyślny jest 10 min za wcześnie.
- **Kółko na punkcie zbiórki** zmienia krążenie (co 5 min, 15–90 min): tym
  nawigator ustawia czas nad celem. Każde 5 min krążenia kosztuje paliwo,
  więc czas i paliwo trzeba wyważyć. Wydłużenie trasy punktami zwrotnymi też
  przesuwa czas.
- **Paliwo zamawia się** kółkiem na nagłówku dziennika (±50 gal), tylko gdy
  samolot stoi na ziemi (np. po „5: start z pasa”); zbiorniki napełniają się
  równo. W locie nagłówek tylko pokazuje paliwo.
- **Wynik misji** (`MissionResult`): pierwsza bomba z komory zapisuje
  prawdziwą pozycję zrzutu, punkt trafienia (odrzut bomby z wysokości i
  prędkości względem ziemi), odległość od celu (do 0,5 mi w celu, do 1,5 mi
  blisko), czas względem wyznaczonego i błąd pozycji zliczeniowej. Mapa
  rysuje punkt zrzutu i krzyżyk trafienia.
- Po powrocie nad bazę (prawdziwa pozycja do 5 mi) mapa odsłania **prawdziwy
  ślad lotu** na czerwono obok śladu DR, z paliwem na końcu: odprawa po misji.
- Odrzut bomby liczy się prosto (czas spadania z oporem ~8%), nie z balistyki
  komory; celownika bombowego jeszcze nie ma, więc zrzuca bombardier wtedy,
  gdy uzna, że jest nad punktem zrzutu.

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

Karta planowania (`FuelChart`): przelot 2000 obr./min, AUTO-LEAN, 155 mph IAS,
ok. 55 900 lb: 0 ft 185, 10 000 ft 200, 20 000 ft 229, 25 000 ft 245,
30 000 ft 265 gal/h (razem). 10 000 i 20 000 ft zgadzają się z pomiarem
symulacji po kalibracji spalania (PR #31: 200 i 229 gal/h). Na 25 000 ft
symulacja wymaga pełnego gazu, a przy doładowaniu 8 turbo przekracza obroty:
tam plan i rzeczywistość się rozjadą, dopóki ktoś nie obejrzy oporu lub turbo.

HIST-TODO: wartości karty z „Flight Operation Instruction Chart” AN 01-20EF-1.
