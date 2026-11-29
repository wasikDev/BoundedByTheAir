# Wydajność renderowania

Gra na RTX 5070 Ti dawała kilkanaście klatek. Ten dokument zbiera, co
kosztowało najwięcej, co zmieniono i jak mierzyć.

## Pomiar

`tools/perf_probe.gd` ustawia lot na 7 km (zamrożony, te same kadry co
`capture_look.gd`) i z ośmiu widoków uśrednia liczniki renderowania
(wywołania rysowania, trójkąty, osobno przebieg cieni) oraz czasy CPU/GPU
klatki widoku. Na końcu drukuje zestawienie sceny (siatki, światła, węzły
z `_process`) i zapisuje `reports/perf/<etykieta>.json`.

```
VK_ICD_FILENAMES=/opt/lavapipe/lvp_icd.json xvfb-run -s "-screen 0 1280x720x24" \
  godot --path . -s res://tools/perf_probe.gd -- <etykieta> [fighters]
```

W kontenerze GPU to lavapipe (rasteryzacja na CPU), więc „ms GPU” są
tylko porównawcze; liczniki wywołań i trójkątów są takie jak na karcie.
Na prawdziwym sprzęcie: **F10 → Licznik klatek** (kl/s, najgorsza klatka,
wywołania rysowania i trójkąty łącznie z cieniami).

## Co kosztowało

Pomiar „przed” (main po #49), 1280×720:

- **Brud jako `next_pass` na każdym materiale samolotu**: cała geometria
  rysowana drugi raz. Wyłączenie wyglądu filmowego zmniejszało wywołania
  z 2216 do 1184 i trójkąty z 2,3 do 1,3 mln (stanowisko pilota).
- **Cienie słońca w 4 kaskadach do 200 m**: kadłub rysowany kilka razy
  do mapy cieni, w radiu 5772 wywołania i 11,4 mln trójkątów samych cieni,
  w tym tysiące śrub, tarcz i przełączników.
- **Ponad 4400 osobnych siatek w samolocie** (kadłub R75: 1553 węzły,
  456 materiałów; kokpit: 1121 powierzchni przy 70 różnych farbach).
  Każda to osobne wywołanie i osobny węzeł przesuwany z samolotem.
- **Siatki bez LOD-ów** (kadłub 1,9 mln trójkątów, wieżyczka kulowa,
  skrzydła R76, figury załogi): z ogona rysował się cały kokpit w pełnej
  gęstości.
- **Niebo przeliczane co klatkę** (`CinematicLook` ustawiał kolory nieba
  co klatkę, a każda zmiana to nowa mapa odbić i światła otoczenia).

## Co zmieniono

| Zmiana | Gdzie | Wpływ na obraz |
| --- | --- | --- |
| Brud jako `material_overlay` tylko na siatkach od 30 cm, bez przeglądania całego samolotu co 4 s | `CinematicLook._grime_mesh` | drobiazgi (śruby, tarcze) nie ciemnieją od plam; na zrzutach bez różnicy |
| Cienie słońca: 2 kaskady do 120 m (pierwsza do ok. 14 m) | `flight_test.gd` | ostrzejsze w kabinie, dalej niż 120 m bez cieni (z 7 km ziemia i tak ich nie dostaje) |
| Drobiazgi < 15 cm bez cienia słońca (F10: „cienie drobnych detali” przywraca) | `PerformanceTuning` | brak różnicy na zrzutach |
| Łączenie nieruchomych siatek w paczki na materiał i odcinek 2,5 m kadłuba (kadłub R75 i kokpit; te same farby z różnych plików jak jedna) | `StaticBatcher`, `FuselageModel.batch_static`, `Cockpit.batch_static` | bez zmian; wskazówki, dźwignie, wolanty, pedały, lampki, szkło, skóra z otworami i komora bombowa zostają osobno |
| LOD-y z importu: kadłub, skrzydła i ogon R76, wieżyczka kulowa, komora, karabiny, figury załogi | `*.glb.import` (`generate_lods=true`) | bez zmian; **przyrządy kokpitu, model kokpitu, detale wnętrza i radio zostają 1:1** (LOD gubił podziałki tarcz) |
| Niebo przeliczane co ok. 40 m wysokości zamiast co klatkę | `CinematicLook._update_environment` | bez zmian |
| Obiekty lotnisk znikają poniżej ok. 1,5 px na ekranie (myśliwce w locie nie) | `PerformanceTuning._tune_world` | bez zmian |
| F10: LOD wł./wył. (wył. = wszystko 1:1), rozdzielczość 3D z FSR (50–100 %), licznik klatek | `VisualSettings`, `PerformanceTuning` | domyślnie 100 % |

Zrzuty przed/po: `/mnt/project-files/screens/wydajnosc/`.

## Wyniki (lavapipe, 1280×720)

| Widok | Wywołania | Wywołania cieni | Trójkąty (mln) | Trójkąty cieni (mln) | ms GPU* |
| --- | --- | --- | --- | --- | --- |
| Fotel pilota | 2216 → 1173 | 1148 → 556 | 2,30 → 1,73 | 2,31 → 1,15 | 1007 → 793 |
| Okno pilota | 372 → 281 | 592 → 383 | 0,87 → 1,02 | 1,09 → 0,85 | 588 → 492 |
| Bombardier | 335 → 219 | 3602 → 696 | 0,31 → 0,25 | 7,18 → 1,23 | 863 → 453 |
| Radio | 4067 → 2222 | 5772 → 1319 | 3,64 → 1,98 | 11,39 → 1,32 | 1829 → 954 |
| Burta lewa | 312 → 246 | 203 → 176 | 0,79 → 0,75 | 0,40 → 0,35 | 440 → 348 |
| Ogon | 163 → 120 | 100 → 55 | 0,21 → 0,19 | 0,26 → 0,19 | 435 → 319 |
| Z zewnątrz, bok | 2548 → 1834 | 1421 → 812 | 1,91 → 0,38 | 2,18 → 0,39 | 1025 → 467 |
| Z zewnątrz, z góry | 2548 → 1834 | 4068 → 812 | 1,91 → 0,37 | 5,92 → 0,36 | 1202 → 424 |

\* czas rasteryzacji na CPU (lavapipe), tylko do porównania.

Scena: siatek 4424 → 3839, węzłów 6942 → 6373, rzucających cień 2467 → 1959.

## Pod ostrzałem

Gra spadała do kilku klatek, gdy myśliwiec trafiał samolot:

- trafienie 20 mm daje do ~25 otworów (odłamki), a każdy otwór dokładał
  kalkomanię od środka (czasem dwie) bez limitu: po kilkuset trafieniach
  ~10 000 kalkomanii; teraz najwyżej 96 od środka i 32 pęknięcia szyb
  (starsze znikają), dziury w poszyciu jak dotąd do 48 na siatkę;
- otwory czekają w kolejce i są dokładane po 6 na klatkę (seria nie zatrzymuje
  klatki), rzut otworu sprawdza tylko siatki w pobliżu toru;
- tory odłamków sprawdzają najpierw kulę otaczającą cel
  (`DamageTarget.intersect`): CPU na trafienie ok. 3× mniej.

Utrata panowania po krótkiej serii: podmuch 20 mm liczył odległość od
środka linki sterów (środek długiej linki leży gdzieś w połowie kadłuba),
więc wybuch pół metra od podłogi przecinał naraz linki steru wysokości,
kierunku i klapek. Teraz odległość od przebiegu linki, podmuch tnie linkę
tylko z bliska (15 cm), linka ma przekrój 1,2 cm zamiast 3 cm, a odłamek
częściej ją strzępi niż przecina.

## Fizyka, szarpnięcia i spadanie po serii (po #57)

Pomiar CPU bez renderowania (`--headless`, scena testowa, 4 myśliwce):

| | przed | po |
|---|---|---|
| krok fizyki | 2,7 ms × 120/s = 324 ms/s | 3,7 ms × 60/s = 222 ms/s |
| pod ostrzałem | 3,5 ms × 120/s = 420 ms/s | ok. 5 ms × 60/s = 300 ms/s |
| szarpnięcia | ok. 30 ms co 4 s i co 5 s | brak okresowych |

- Fizyka silnika 60 Hz (`physics_ticks_per_second`), `max_physics_steps_per_frame = 4`.
  Model lotu, systemy i komora bombowa robią w `AircraftNode._physics_process`
  pod-kroki po 1/120 s (`FM_RATE_HZ`), myśliwce tak samo (`FighterFlight`):
  wyniki jak wcześniej. Przy 120 Hz i 16 krokach słabsza klatka ciągnęła za sobą
  więcej kroków fizyki (spirala). Ok. 1,2 ms kroku to przesuwanie ~3500 węzłów
  grafiki samolotu, nie Jolt (sprawdzone bez kolizji wnętrza).
- Kokpit R96 był w całości wyłączony z łączenia siatek (948 osobnych siatek);
  teraz łączy się bez nowych LOD-ów, osobno zostają tylko wskazówki i osie
  dźwigni (`CockpitR94.moving_nodes`): 275 siatek.
- `CinematicLook` przeglądał całą scenę co 4 s, `PerformanceTuning` cały świat
  co 5 s. Teraz pełny przegląd raz po starcie, potem tylko siatki dodane
  (`node_added`).
- Spadanie po krótkiej serii: myśliwce strzelały z celnością ~100% (ponad 100
  trafień w jednym przejściu). Teraz rozrzut 4 mrad, błąd celowania pilota
  rosnący z odległością i serie 0,5–1,3 s z przerwami. Jeden wybuch 20 mm tnie
  najwyżej jedną (najbliższą) linkę; wcześniej przecinał naraz cztery linki
  steru wysokości i kierunku, które biegną obok siebie w podłodze. Trafienie
  zawiasu klinuje ster z prawdopodobieństwem, nie zawsze. Autopilot po
  przecięciu linki steru wysokości leci trymerem (klapka ma osobne linki).
  Sonda: 3 przebiegi po 95 s; samolot trzyma lot po pierwszym przejściu
  (25–45 trafień), spada dopiero po 100+ trafieniach i kilku awariach naraz.

## Czego jeszcze nie ruszano

- Figury załogi (10 × 46 powierzchni ze szkieletem) i wieżyczki (ruchome,
  ~700 siatek) nie są łączone; każda przesuwa się z samolotem w każdym kroku.
- Okluzja (zasłanianie przez grodzie) nie jest włączona: samolot się rusza,
  a ruchome okludery w Godot są drogie.
