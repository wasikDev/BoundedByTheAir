# Stanowiska strzelców burtowych (PBM-3D)

Dwa km Browning AN-M2 .50 na łożach Mk I przy włazach burtowych (lewy i prawy, st. 14,33), w przedziale za skrzydłem.
Kod: `game/src/Sim/Km.cs` (km i pocisk, bez Godota), `game/src/Gra/Strzelanie.cs` (serie, smugi, efekty),
`Gra.AktualizujBron` / `Gra.OknoWlazu` / `Gra.StrzelecLokalny` (kąty, właz, spust), `Siec.WyslijOgien`. Test: `testy` → `km`.

## Obsługa

| Klawisz | Co robi |
| --- | --- |
| F | stań przy km / odejdź (strzelec stoi, nie siedzi) |
| mysz | lufa idzie za wzrokiem w granicach otworu włazu (3 rad/s) |
| LPM | ogień; pierwszy strzał od razu po naciśnięciu |
| R | zacięcie → rączka zamka (1,6 s); pusta skrzynka (albo na żądanie) → nowa skrzynka z zapasu (7 s, reszta taśmy przepada) |

Na starcie właz jest zamknięty; gdy strzelec stanie przy km, oba skrzydła włazu składają się do środka i za otwór (~1,4 s), dopiero potem lufa wychodzi
na zewnątrz. Gdy nikt nie stoi przy km, lufa wraca wzdłuż burty i właz się zamyka.

**Boty przy burtach** bez wroga odpoczywają: km złożony wzdłuż burty (AN 01-35ED-1, s. 73: „stowed position”), właz zamknięty,
strzelec siedzi na krzesełku przy włazie, twarzą do tyłu. Do km stają, gdy wrogi samolot jest bliżej niż 6 km (razem
z meldunkiem „Strzelcy na stanowiska!”) albo gdy trwa walka z okrętem, i siadają 30 s po odejściu ostatniego wroga
(30 s **zgadnięte**; `BotyZalogi.BurtowiGotowi`, u klientów `InfoGracza.Spoczynek`).

**Krzesełka** (`SamolotWizual.SiedziskaBurtowe`): „93 Gunner's seat” z rysunku PBM-3C (SAD s. 85), po jednym przy burcie, przy
przedniej krawędzi włazu, oparciem do dziobu, siedzisko ok. 0,43 m i oparcie ok. 0,71 m nad podłogą. **Zgadnięte:** szerokość
0,36 m, rury, kolory; x 0,55 m, czyli bliżej osi niż na rysunku (ok. 0,75–0,80 m), żeby strzelec zmieścił się obok złożonego km.

## Liczby

| | Wartość | Źródło / uwaga |
| --- | --- | --- |
| kadencja | 800 strz./min | AN-M2 lotniczy 750–850 |
| v0 | 866 m/s | pocisk M2/M8 45,9 g, lufa 36″ |
| opór | Cd 0,30, gęstość z wysokości | po 500 m ~680 m/s, opad 1,9 m; po 1 000 m ~530 m/s (test `km`) |
| smugi | co 5. nabój, świeci 2,6 s (~1 800 m) | typowe ładowanie taśm |
| rozrzut | σ ≈ 1,5 mrad | łoże ręczne |
| skrzynka / zapas | 350 szt. w skrzynce + 50 w prowadnicy; 3 zapasowe skrzynki po 300 | AN 01-35ED-1 (PDF s. 78); zapas **przypuszczalny** |
| stojak (donoszenie, `Gra/Amunicja.cs`) | 8 skrzynek, prawa burta z 12,8–13,75; chód ze skrzynką ×0,6 | **zgadnięte**, także wymiary skrzynki 16 × 28 × 44 cm |
| nagrzewanie | +1/150 na strzał, stygnie τ = 40 s | zacięcie rzadkie na zimno, prawie pewne przy całej skrzynce jedną serią |
| wieżyczki | każda lufa zacina się osobno: niewypał albo urwana łuska | napinanie zaworem FIRE / SAFE, opis w KOKPIT_GRA.md, „Wieżyczki” |
| granice lufy | ±62° poziomo, ±45° pionowo od prostopadłej, także w narożnikach | otwór 1,05 × 1,05 m; łoże przesuwa się do 5 cm |

## Model wg PBM-3D (2026-12-30, GPT)

Zastąpił przesuwany właz H03 (0,66 × 0,76 m) i km na słupku. Źródła: AN 01-35EE-1, s. 20–22, 57, 73–74, rys. 20–23 i 63–66.

| Co | Gdzie |
|---|---|
| Ościeżnica, parapet, stopień, skrzynki 350, pulpit, pompa, flary, 2 spadochrony | `assets/stanowiska/BURTY.glb` (wczytuje Kokpit) |
| Skrzydła włazu, km na łożu Mk I, rynna z taśmą | `StanowiskaBurtowe.cs` ← `BURTY.glb`, `KM_BURTOWY.glb`, `RYNNA.glb` |
| Blacha skrzydeł z farbą i dziurami kadłuba | `BURTY_LICO.glb` ← `tools/models/burty_gpt.py` (z kształtu i UV poszycia) |
| Otwór w poszyciu | `samolot.gdshader`, `w_burcie`; w wykładzinie wycina go skrypt |

Skrypt `burty_gpt.py` usuwa też stare bryły i poprawia przeszkody; po nim trzeba uruchomić `szkielet_tylu.py`.

**Zgadnięte:** wymiar otworu 1,05 m (rysunki dają 1,03–1,17), kąty złożonych skrzydeł, miejsce pompy, flar i spadochronów, przebieg rynny,
czas otwierania, opór otwartego włazu (0,08 m²), odległość strzelca od km.

**Uproszczenia:** w czasie otwierania skrzydła przechodzą przez złożony km, a lufa przy wychodzeniu z parkowania przez krawędź
burty (z tym łożem inaczej się nie da). Pulpit, pompa, bezpiecznik i dźwignia DUMP to sam wygląd. Miejsca złożonych skrzydeł zatrzymują idącego także przy zamkniętym włazie.

## Sieć

Stojak i to, kto niesie skrzynkę, prowadzi host (lista graczy); dostawę dostają wszyscy (`Siec.ZdAmunicja`), stan km potwierdza jego
właściciel. Próba: flagi `--zapas0` (km bez zapasu) i `--donos` (gracz sam nosi skrzynki do prawego km).

Stan km liczy komputer strzelca. Do innych (przez hosta) idzie tylko zmiana spustu i stan skrzynki/zacięcia
(`Siec.WyslijOgien`, kanał niezawodny 4). Kąty lufy u innych wynikają z pozy strzelca (yaw/pitch, ~10 razy/s), więc każdy
komputer rysuje te same serie u siebie, bez wysyłania pocisków. Trafienia w Zero (od 2026-12-22): gracz-strzelec
u klienta rozstrzyga je na swoim ekranie i zgłasza hostowi (`Siec.WyslijTrafienie`: numer Zero i miejsce w jego układzie), skutki liczy host.
Klient widzi Zero opóźnione o sieć i bufor, więc te same serie liczone u hosta (jak dotąd) mijały cel: w próbie na 4 strzelców
z opóźnieniem 50 ms strzelcy trafili 27 i 70 razy (dwa przebiegi), a host naliczyłby 13 i 12. Km hosta i botów rozstrzyga host.

## Flagi do prób

`--stanowisko=waist_L|waist_P --patrz=yaw,pitch --ogien` — strzelec od razu przy km, spust trzymany od 2 s.
Linia `KM …` przy `--zrzut` wypisuje stan km (gotowa, spust, wystrzelone, kąty, pociski w locie, smugi).

## Myśliwce A6M „Zero”

W połowie patrolu (8–18 min od startu misji) nadlatuje para A6M5 z jednego kierunku, ok. 600 m wyżej. Gdy są bliżej niż 6 km,
ktoś z załogi melduje je „na godzinie” (np. „Dwa myśliwce na godzinie 4, 5 km, wyżej — Zero! Strzelcy na stanowiska!”).
Każdy myśliwiec wybiera rodzaj nalotu (z góry z boku, od tyłu, od przodu, z dołu od tyłu), ustawia się, atakuje z
wyprzedzeniem i strzela krótką serią (~2,5 s na nalot, 2 × 20 mm i 2 × 7,7 mm), potem odchodzi i powtarza. Po wyczerpaniu
amunicji albo przy uszkodzeniu ucieka.

- **Trafienia w nas** (host, `Systemy.TrafiaNas`): gondole silników (pożar, wyciek oleju, iskrownik, pompa), skrzydła (klapy),
  kadłub wg przedziałów (dziury w dnie = woda po wodowaniu, pożar w przedziale zbiorników, radio, radar, szyba), usterzenie.
  Meldunek „Dostajemy! N trafień — …” co najwyżej co 5 s.
- **Trafienia w Zero**: silnik (dym, stanięcie), zbiorniki skrzydłowe bez osłon (pożar → po kilku sekundach spada), kabina
  (pilot → spada). Zestrzelenie i wpadnięcie do wody są meldowane.
- Test `wrog` (bez obrony: ~10 nalotów w 4 min, ok. 100–250 trafień, głównie 7,7 mm; idealny strzelec zestrzeliwuje
  jedno Zero w ciągu kilku minut przy ~20 % celności).

Model: `assets/wrog/A6M.glb` (od użytkownika, A6M2_Zero_v03); bez pliku gra rysuje bryłę zastępczą.
Flagi: `--wrog=s` (para po s sekundach lotu), `--wrog_odl=m` (odległość pojawienia, domyślnie 8000), `--kamera=wrog`
(orbita wokół prowadzącego; z `--orbita=yaw,pitch,odl`).

## Dziury i instalacje (od 2026-12-14)

Od 2026-12-23: wlot 7,7 mm to czysty otwór, wylot i odłamek rozdarty, 20 mm wyrwa z odgiętymi płatkami blachy (siatka), pęknięciami
i drobnymi przebiciami wokół (`shadery/samolot.gdshader`, `SamolotWizual.UstawDziury`). Lista dziur w sieci ma 8 liczb na dziurę
(miejsce, promień, kierunek pocisku, rodzaj), więc host i klienci muszą mieć ten sam build. Iskry, blachę i krople rysuje
`Gra/Odpryski.cs` (tor z prędkości pocisku i trafionego samolotu), słupy wody `Gra/Pluski.cs`. Smugowe pociski wchodzące w wodę
płasko odbijają się (tylko obraz). Siły, wysokości i rozmiary zgadnięte.

- Każde trafienie w nas zostawia **dziurę w poszyciu** (shader `samolot.gdshader`, lista do 64 dziur: 7,7 mm ~3 cm,
  20 mm ~15 cm z płatkami rozerwanej blachy). Wyrwa jest przezroczysta (widać niebo, przez dziurę wpada światło), brzeg z gołą
  blachą, wgniecenie i okopcenie. 7,7 mm robi też dziurę wylotową na tym, co trafi za poszyciem. Miejsce szuka host promieniem
  w siatce modelu (`SamolotWizual.Przebicie`), lista idzie do graczy przy zmianie (`Siec.WyslijDziury`). F8 / nowy lot czyści.
- Za poszyciem pocisk trafia **instalacje** (`Sim/SystemyInstalacje.cs`, 13 tras, przebiegi przypuszczalne): linki sterów
  (wysokości, kierunku, lotek), przewody paliwa i oleju, wiązki prądnic i główna wiązka kadłuba, kable wieżyczek. 7,7 mm leci
  dalej przez wnętrze (2,5 m), 20 mm wybucha tuż za poszyciem (odłamki 0,7 m). Stan dochodzi do klientów w telemetrii
  (`Tel.Inst0`), naprawa klawiszem J (ściągawka mechanika). Test `wrog` sprawdza skutki i naprawy.
- Wydajność: test trafienia to pudełka (13 tras) tylko przy trafieniu; dziury = jedna pętla ≤64 w shaderze; siatka trafień
  (TriangleMesh) budowana raz, przy pierwszym trafieniu, tylko u hosta. Flaga do zrzutów: `--dziury=N`.
