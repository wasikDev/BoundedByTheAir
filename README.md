# BoundedByTheAir

Kooperacyjny symulator załogi bombowca **Boeing B-17G Flying Fortress**
(8. Armia Powietrzna USAAF, 1944) w Godot 4. Gracze (1–10) są fizycznie
obecni w kadłubie, obsadzają stanowiska i komunikują się przez interkom.

Architektura: [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md).

## Stan: M2 w toku — napęd, masy, ziemia i kokpit (M2a–M2d) gotowe

| Etap | Zakres | Stan |
| --- | --- | --- |
| M0 | szkielet, testy headless, CI, architektura | ✅ |
| M1 | FDM na prostym modelu, ISA, floating origin, postać w kadłubie z przeciążeniami | ✅ |
| M2 | pełny FDM B-17G, silniki, turbo, kokpit, walidacja historyczna | w toku: M2a napęd ✅; M2b masa i paliwo ✅, M2c ziemia i start ✅, M2d kokpit ✅, M2e walidacja |
| M3 | co-op | |
| M4 | zniszczenia, balistyka, ogień, ranni | |
| M5 | wszystkie stanowiska i systemy | |
| M6 | formacja AI, myśliwce, eskorta, flak | myśliwce Bf 109 (etap 1, docs/FIGHTERS.md) |
| M7 | świat, pogoda, pełna misja | |
| M8 | kampania, optymalizacja, VOIP | |

### Kadłub ze stanowiskami (model użytkownika, B-17F R75)

Cały kadłub z wnętrzem i stanowiskami to model użytkownika (paczka R75);
zastępuje proceduralne poszycie, grodzie i bryły z sekcji „Wnętrze wg zdjęć”
(te zostają jako wariant zapasowy, gdy `fuselage_model_path` jest pusty).

- Model: `assets/models/b17g/fuselage/b17f_fuselage.glb`, przygotowany
  skryptem `tools/import_fuselage.py` z `B17F_R75_Przejscie.glb`: w układzie
  samolotu (przesunięcie (0, -1, -4,95), skala 1, dopasowane do sylwetki
  modelu zewnętrznego), bez postaci załogi i kamer podglądu.
- `nodes/aircraft/fuselage_model.gd` (FuselageModel): stonowane materiały,
  poszycie dwustronne (`fuselage_skin.gdshader`: od środka zielony podkład,
  z zewnątrz farba jak skrzydła, wycięcie spodu przy otwartych drzwiach
  komory), w widoku z zewnątrz zostaje sama bryła.
- Model zewnętrzny bez kadłuba: `assets/models/b17g/b17g_wings.glb`
  (`tools/strip_exterior_fuselage.py`), skrzydła, silniki i usterzenie.
- Stanowiska z logiką zostają z modułów: kokpit (tablica z przyrządami,
  pulpit, wolanty, pedały i fotele z modelu kokpitu przesunięte na tablicę
  R75), radiostacja z gałkami (RadioRoom, zespoły na miejscu radiostacji
  R75), komora bombowa (BombBay: bomby, drzwi, pulpit na grodzi).
- Kolizje, uchwyty, stanowiska i wejścia: `tools/gen_m1_data.py`
  (`interior_tres`, wymiary zmierzone na modelu). Rampy zamiast stopni
  (pokład pilotów, wejście do części burtowej). Do nosa (tunel pod
  pokładem pilotów) i ogona dochodzi się samemu (bez teleportu, patrz
  „Przejścia i stanowiska strzelców”).
- Część burtowa (od R83) ma ok. 1,83 m od podłogi do sufitu: strzelcy
  burtowi stoją prosto. Postać nadal sama się pochyla pod niskim sufitem
  (`CrewMember.height`, oko niżej), np. przy radiu i w przejściu do ogona.
- Komora bombowa R81 (źródło kadłuba od tej paczki: `B17F_R82.glb` z paczki
  R82, czyli R81 z mniejszym otworem ogona): 3,27 m między grodziami, gródź
  S5 i radio o 0,5 m dalej do tyłu niż w R75. Bomby to 8 atrap 500 lb
  (AN-M64, 1,502 m, pełna skala) z modelu (`Atrapa500_*`):
  `FuselageModel.take_bombs()` oddaje je do BombBay (zaczepy, zawleczki,
  zrzut). Stojaki, liny i kładka z modelu. Drzwi radia są ok. 0,2 m przed
  ramą kuli Sperry: kolizja obudowy kuli węższa niż rama (przeciskanie się).
- Kadłub R83 (`B17F_R83.glb` z paczki R83, obecne źródło
  `tools/import_fuselage.py`): wyższa część burtowa i podniesiony przedział
  ogonowy (strzelec klęczy, pokład y −0,233, oko 0,65 przy tylnej szybie).
  Import pomija 3 osadzone figury strzelców (`Stanowisko_Strzelec*`, postacie
  stawia CrewFigures), podwozie (`Golen_`, `Zastrzal_`, `Wneka_krawedz`),
  animacje i skóry. Usterzenie R83 (ster wysokości 13,1 m) bierze
  `tools/import_r76_exterior.py --tail-full B17F_R83.glb KATALOG`.
- Kadłub R87 (`B17F_R87.zip`, „według schematów”, obecne źródło obu
  importów): kadłub wyższy o ok. 0,35 m od nosa do części burtowej, pokład
  pilotów 0,12 m wyżej (model kokpitu `CockpitModel.OFFSET` y −0,235),
  wieżyczka górna 0,36 m wyżej (środek y 1,92), fotel i stolik radia
  wyżej, skrzydła i gondole bliżej nosa (piasty śmigieł x ±3,03 i ±6,54),
  wyższy statecznik. Skrzydła, gondole i usterzenie:
  `tools/import_r76_exterior.py --full B17F_R87.glb KATALOG` (z pełnego
  modelu, z przycięciem nieużywanych siatek). Ogon, komora bombowa R81,
  nos z oszkleniem i karabiny burt bez zmian.
- Płatowiec R101 (`B17F_R101_dla_Claude.zip`): jedno poszycie `Skin` od
  nosa do ogona z dopracowanym, zwężającym się nosem, kabina pilotów R97
  (wewnętrzne poszycie kabiny i nosa, żebra, fotele pilotów, gródź S4)
  i 14 przeszkleń nosa i kabiny. Model jest w układzie samolotu i stoi
  tak, jak ustawił go autor: `tools/import_r101.py B17F_R101.glb
  assets/models/b17g/r101/b17f_r101.glb` (bez skrzydeł, wieżyczek i ogona,
  identycznych z R87, bez tablicy i pulpitów R96, sylwetek pilotów i kamer).
  `FuselageModel` dokłada R101 pod model kadłuba i usuwa z R87 części
  o tych samych nazwach oraz stary szkielet nosa i okładziny ram
  (`R101_DROP_R87`); podłogę nosa i gródź S3 przycina do węższego obrysu,
  a wyposażenie przy ścianach nosa przesuwa do środka (`R101_FIT_MESHES`,
  `R101_PUSH_GROUPS`). Szyby R101: shader `plexi.gdshader` (Fresnel: z
  wnętrza przejrzyste, z zewnątrz kopuła nosa widoczna). Fotele pilotów
  Rev2 znikają (fotele ma R97).
  Zrzuty: `tools/capture_r101.gd`.
- Skorupa kadłuba (`tools/build_hull_shell.py`, wymaga `shapely` >= 2.1):
  poszycie liczone z przekrojów R101 (superelipsy co 5 cm) z poprawkami
  według rzutu trzech widoków (prosty spód nosa, pochylony wiatrochron,
  kopuła nosa jako stożek). Szyby leżą w linii poszycia i wyginają się z
  kadłubem, krawędzie otworów są przycięte dokładnie po konturze okna.
  `FuselageModel._use_hull_shell` zastępuje nią `Skin`, szyby z ramami i
  wewnętrzne poszycie R97 (`HULL_REPLACES`); bez pliku
  `assets/models/b17g/hull/b17f_hull.glb` zostaje poszycie R101.

### Skrzydła, gondole i usterzenie (model użytkownika, B-17F R76)

Paczka R76 (wspólny początek sceny z R75) zastępuje skrzydła, silniki i usterzenie modelu AI.
`tools/import_r76_exterior.py KATALOG_PACZKI assets/models/b17g/exterior` robi dwa pliki:
`b17f_wings_r76.glb` (skrzydła z klapami i lotkami, 4 gondole ze śmigłami `Smiglo_1..4`) i
`b17f_tail_r76.glb` (usterzenie, obecnie z paczki R80: `Usterzenie_R80.glb`). Scena `b17f_exterior_r76.tscn` składa oba (to `exterior_model`
w danych). Nowe usterzenie: `python3 tools/import_r76_exterior.py --tail Usterzenie.glb assets/models/b17g/exterior`,
reszta bez zmian.

- Narzędzie zmienia tylko JSON glTF: przesunięcie jak kadłub (0, -1, -4,95), węzły zawiasów
  `Zawias_<Lotka|Klapa|Ster_wysokosci>_<L|P>` i `Zawias_Ster_kierunku` (oś zawiasu z przekrojów siatki,
  lokalne X wzdłuż zawiasu) oraz puste węzły `FX_<id>` (osłony, spód gondoli, turbosprężarki, zbiorniki,
  końcówki skrzydeł, statecznik) z bryły.
- `ExteriorControls` (nodes/aircraft) obraca zawiasy wg `FlightModel.panel_deflection` (rzeczywiste
  wychylenie z uszkodzeniami). Import bez LOD i kompresji siatek, tekstury pominięte.
- Materiały: poszycie (Kamuflaz/Dol/Panel/Listwa) malowane jak kadłub R75 (`b17f_paint`, OD41/NG43,
  bez rysowanych styków: model ma listwy), reszta w kolorach autora strojonych jak `_tame_materials`.
- Osie silników FDM = piasty R76 (`gen_m1_data.py`), poszycie do trafień w obrysie R76 (`gen_airframe_data.py`).
- Zrzuty: `tools/capture_r76.gd` (Forward+ przez lavapipe, patrz nagłówek).

### Przejścia i stanowiska strzelców

- **Celownik**: krzyżyk zawsze dokładnie na środku ekranu (tam działa
  wskazywanie przełączników, gałek i dźwigni), podpowiedź pod nim; nad
  elementem do obsługi krzyżyk świeci na żółto. Przy broni kropka, a kamera
  patrzy wzdłuż luf przez celownik: środek ekranu = tor pocisków.
- **Bez teleportu**: stanowisko zajmuje się F tylko przy nim. Do nosa:
  otwór z drabinką w pokładzie pilotów między fotelami (patrząc w dół W
  schodzi, patrząc przed siebie W wchodzi), tunel pod pokładem na czworakach
  (ok. 0,66 m, zamknięty właz wejściowy), rampa do nosa przez drzwi grodzi.
  Do ogona na czworakach (podłoga się wznosi, sufit obniża). Postać sama
  się schyla i przechodzi na czworaki (`CrewMember.MIN_HEIGHT` 0,6 m),
  wolniej (0,55 m/s). Strefy wspinania: `InteriorData.climb_*`.
- **Broń** (`CrewWeapon`): karabiny ruchome `FlexibleGun` (burty, nos,
  lewy policzek, ogon, .30 radiooperatora) i wieżyczki z napędem
  `PoweredTurret` (górna Sperry A-1 za pilotami: głowa w kopule, F stojąc
  na podeście; kulowa A-2: F przy obudowie w części burtowej). Wieżyczki
  obracają części modelu R75 (kopuła, kula, karabiny), obrót w poziomie bez
  ograniczeń, ok. 40°/s, podniesienie 30°/s (HIST-TODO: prędkości napędu).
  Bryły wieżyczek to paczki użytkownika: górna `B17F_R75_Gorna_wiezyczka_Sperry`
  (w `b17f_fuselage.glb`, węzeł `Sperry_A1_Gorna_R75`) i kulowa
  `Sperry_B17F_R75_v3` (`assets/models/b17g/turrets/sperry_ball_r75.glb`,
  `FuselageModel.add_ball_turret` zastępuje starą kulę R75). Części dzielone
  wg grup paczki na stałe / azymut / podniesienie (`SPERRY_*_GROUPS`,
  nazwy `SperryTop_az_*`, `SperryBall_el_*`), atrapy luf z paczek usunięte
  (w ich miejscu szczegółowe AN/M2, `mg50_detail.glb`). Kula zostaje
  widoczna od środka (strzelec patrzy przez jej okna). Wieżyczka górna ma
  celownik odblaskowy z pomarańczową siatką na linii oka.
  Geometria modeli użytkownika jest jak w plikach (import bez automatycznych
  LOD-ów i kompresji siatek, normalne detali kompletu z pliku); materiały są
  lekko strojone (`_tame_materials`, przygaszone szkło przyrządów), co
  użytkownik wybrał po porównaniu z oryginałem.
- **Detale wnętrza** (`tools/build_interior_details.py` →
  `assets/models/b17g/details/interior_details.glb`, `FuselageModel.add_details`):
  gaśnice CO2, apteczki, butle tlenu G-1 i przenośne A-4, regulatory tlenu
  z wężem, skrzynki interkomu, spadochrony, linki sterowe pod sufitem,
  wiązki kabli z puszkami połączeniowymi na burtach, rura tlenowa nisko
  wzdłuż burt (radio–ogon) z odgałęzieniami do regulatorów, przewody
  w komorze bombowej, skrzynki amunicji w ogonie, panel mechanika za
  fotelem drugiego pilota przed wręgami kokpitu i butlami tlenu (wzór: panel
  mechanika B-29, zdjęcie użytkownika; B-17F takiego stanowiska nie miał).
  Celownik Norden to model z paczki użytkownika `B17F_R75_Norden`
  (`FuselageModel.NORDEN_NODE`, statyczny, widoczny też z zewnątrz). Stawiane promieniem na
  poszyciu R75, tylko grafika.
- **Komplet detali R75** (paczka użytkownika `B17F_Detale_wnetrza_R75`,
  modele w `assets/models/b17g/details/kit/`): przyrządy tablicy pilotów,
  nawigatora i mechanika to modele z kompletu (`InstrumentData.model_path`)
  z żywymi wskazówkami (`Cockpit._build_model_instrument`); nadruk tarczy
  wyznacza zakres w `tools/gen_cockpit.py`. Panel mechanika
  (`tools/eng_panel_layout.py`, wspólny układ dla gen_cockpit i detali):
  bloki zegarów w kolorowych ramkach (silniki 1-2, 3-4, paliwo, instalacje),
  rząd obciążenia prądnic z woltomierzem, przełączniki z osłonami, pulpit
  z dźwigniami mieszanki i skoku śmigieł, wszystkie zegary żywe. Skrzynki interkomu ze
  słuchawkami na wieszakach, bezpieczniki i skrzynka rozdzielcza pod
  panelem mechanika, panel oświetlenia, przyrządy nawigatora na stole,
  słuchawki i mikrofon u radiooperatora: `kit()` w
  `tools/build_interior_details.py` (siatki łączone wg materiału).
  Wkłady do tablicy R58 z paczki (`R75_wklady`) nie są użyte: w grze
  tablicę pilotów daje model kokpitu, tarcze R58 są schowane.
- **Strzelanie**: LPM (kursor złapany), efekty luf (`GunFx`: błysk, dym,
  łuski, pociski ze smugaczami) na wylotach każdej broni.
- **Właz w dachu radia** (B-17F): wycięcie poszycia (`hatch_cut` w
  `fuselage_skin.gdshader`), rama, odchylona klapa, karabin .30 na
  poprzeczce; wręga nad włazem schowana (zasłaniała celownik).
- Tarcze nawigatora leżą na tablicach R75 (ta sama tekstura co w nosie z #10,
  w skali 1), kompas magnetyczny na przyrządzie lewej burty.
- Zrzuty: `tools/capture_stations.gd` -> `reports/screens/stations/`.

### Audyt: broń, przyciski, tekstury

Wyniki i to, co zostało: [docs/AUDYT.md](docs/AUDYT.md). W skrócie: karabin
nosa i policzkowy w gniazdach kulowych w pleksi, ogon na poprzeczce; każdy
element kokpitu ma sprawdzony skutek w symulacji (test); drzwi komory,
wieżyczki i radiostacja zasilane z instalacji 24 V; z zewnątrz malowanie
B-17F (oliwka/szary) zamiast gołego metalu. Zrzuty: `tools/capture_audit.gd`.

### Wnętrze wg zdjęć (M2)

Na podstawie zdjęć muzealnego B-17 (`/mnt/project-files/reference/b17_interior/`
w projekcie):

- **Poszycie kadłuba** (`InteriorBuilder.build_shell`): przekrój zmienny wzdłuż
  osi, wręgi co 0,5 m, podłużnice, zielona farba podkładowa, okna jako szyby
  w poszyciu, pikowane obicie w kokpicie i na grodziach. Grodzie mają kształt
  przekroju z wyciętymi drzwiami.
- **Kokpit**: wolanty (kolumna wychyla się sterem wysokości, koło obraca
  lotkami) i pedały steru kierunku, podstawa pulpitu, oparcia foteli,
  słupek wiatrochronu, wieżyczka górna za pilotami.
- **Komora bombowa**: stojaki przy kładce i 12 bomb 500 lb.
- **Radiooperator**: stół, radiostacje, butle tlenowe, okienka, właz
  w suficie, nowa gródź z drzwiami za radiem; stanowisko „radio” (F przy
  krześle; stery działają tylko w fotelach pilotów).
- **Część burtowa**: okna przesunięte (prawe z przodu, lewe z tyłu),
  karabiny .50 z taśmami i skrzynkami amunicyjnymi, wieżyczka kulowa
  ze słupem (słup ma kolizję, obchodzi się go bokiem).

- **Nos** (przekroje dopasowane do modelu zewnętrznego): oszklenie z trzech
  tafli, bombardier z celownikiem Norden i sterowaniem wieżyczki podbródkowej,
  nawigator ze stołem i mapą, karabiny policzkowe. Wejście włazem z pokładu
  za fotelami pilotów (F; lewo nawigator, prawo bombardier).
- **Ogon**: komora strzelca z blachy z paczki użytkownika `B17F_R80_Ogon`
  (kadłub `b17f_fuselage.glb` z pełnego `B17F_R80.glb` przez `tools/import_fuselage.py`,
  bez `Platowiec_R75`; `FuselageModel.STINGER_NODE`: burty i dach malowane jak poszycie,
  dwa okna na burtę, okienko w tylnej blasze, siodło, klęczniki, płyta z podparciem
  piersi; atrapy luf usunięte).
  Podwójne .50 AN/M2 wychodzą przez płócienny fartuch, strzelec patrzy nad
  płytą przez tylne okienko (`InteriorData.gun_eyes`).
  Wejście przez drzwi w tylnej grodzi części burtowej (F).
- Stanowisko tylko się zajmuje (F: usiądź). Zasięg ręki 1,9 m od oka
  z małą tolerancją celownika (`Cockpit.PICK_REACH_M`, `PICK_CONE`); element
  pod celownikiem wygrywa z fotelem. Mechanik ma stołek przy panelu
  (stanowisko `engineer`); jego zawory paliwa, generatory, pompy, selektor
  wskaźnika paliwa i dźwignie klap osłon działają na instalacje
  (`tools/eng_panel_layout.py` CONTROLS). Przyciski, przełączniki, dźwignie,
  radiostacja i komora bombowa działają celownikiem także na stojąco obok.
  Fotel pilota wiąże stery, stanowisko bojowe swoją broń i napęd wieżyczki.
- Podpowiedź „F: usiądź: …” na środku ekranu przy stanowisku; po
  wstaniu wraca się do włazu.
- Regulatory tlenu przy stanowiskach, tarcze radiostacji, taśmy amunicji,
  drewniana kładka w części burtowej, osłona wieżyczki kulowej.

Ograniczenia: bryły są proste (prostopadłościany, kapsuły), przekroje
kadłuba przybliżone (HIST-TODO: rysunki Boeinga), bomby nie znikają
po zrzucie (M4/M5). Do nosa i ogona nie da się przejść pieszo (właz
przenosi na stanowisko), stanowiska nosa i ogona nie mają jeszcze
obsługi broni (M5). Kokpit dopracowuje osobny wątek.

### Załoga AI (postacie użytkownika, B-17F R83)

Dziesięć figur z paczki `B17F_R83` (folder `Rigi`,
`assets/models/b17g/crew/r83_*.glb`, skala 1:1, szkielet FK z 18 kośćmi,
poza stanowiska jako spoczynek szkieletu; geometria jak w R79) stoi na stanowiskach obsadzonych
przez AI: piloci, nawigator, bombardier, radiooperator, mechanik w wieżyczce
górnej, strzelec kuli, dwaj burtowi i ogonowy (`nodes/crew/crew_figures.gd`).
Oko figury trafia w punkt oka gracza na stanowisku (przy karabinach: oko przy
celowniku), twarz w kierunku stanowiska lub lufy; figury wieżyczek obracają
się z nimi. Gdy gracz siada na stanowisku (F), jego figura znika i stanowisko
wiąże stery albo broń jak dotąd; po wstaniu wraca. Figura chowa się też, gdy
gracz wejdzie w jej obrys (figury nie mają kolizji). Widać je z zewnątrz
przez okna.

Ruch (`CrewFigures.Life`) na kościach: spojrzenie rozkłada się na kości
Neck i Head, a tułów (Spine) skręca się trochę za wzrokiem: rozglądanie, zerkanie pilotów na tablicę i na siebie, odwracanie
się do gracza, który podejdzie, i do błysków flaku. Ciało przechyla się na
sprężynie z przeciążeniem z FDM (siedzący: tylko tułów na kości Spine, nogi
zostają; stojący: cała postać wokół stóp), drga od wstrząsów i lekko oddycha. Strzelcy
AI przeszukują niebo karabinem lub wieżyczką (figura obraca się z bronią),
po flaku celują w jego stronę; na stanowisku gracza broń prowadzi gracz.
Ręce i nogi stoją w pozie stanowiska (kości są, kod ich jeszcze nie rusza).
Nagrania: `tools/capture_crew_motion.gd`.

Burtowi są w skali 1:1 i pochylają się nad karabinem: kolana i biodra
ugięte na kościach, oko zniża się w stronę celownika (najwyżej o 0.35 m,
`CrewFigures.MAX_CROUCH_DROP`), a dłonie trzymają uchwyty i idą za bronią.
Karabiny burt wiszą nisko (celownik ok. 0.9 m nad podłogą, w R75 i R83),
więc pełny przysiad do celownika wyglądałby nienaturalnie.
Kompromisy z wnętrzem (do decyzji): kula Sperry ma ok. 0.49 m
promienia, strzelec kuli jest w skali 0.82; w kabinie ogonowej R80 oko przy celowniku jest
tylko 0.5 m nad klęcznikami, a figura ma 1.17 m od kolan do oka: strzelec ma
oko przy celowniku, a kolana schodzą pod pomost (w stożku, z zewnątrz
niewidoczne); na klęcznikach głowa przebiłaby dach kabiny. Zrzuty: `tools/capture_crew.gd` →
`reports/screens/crew/`.

### Komora bombowa (model użytkownika, B-17F Rev7)

- Model: `assets/models/b17g/bombbay/b17f_bomb_bay.glb`, przygotowany
  skryptem `tools/import_bombbay.py` z `B17_Bay_Game_Scenery.glb`:
  poszycie przeniesione na przekrój kadłuba, kładka, liny i słupki bez
  zmian szerokości (przejście 0,75 m między linami), 12 bomb AN-M64
  (500 lb) jako osobne węzły, grodzie w z = -1,5 i 2,49.
- `nodes/bombbay/bomb_bay.gd` (BombBay) dodaje stojaki z zaczepami, drzwi
  komory (dwa skrzydła, ok. 7 s), pulpit na grodzi przedniej i zawleczki
  bomb; logika w `sim/bombbay/bomb_bay_state.gd` (BombBayState).
- **Obsługa** (stojąc w komorze, kursor złapany, LPM na wskazanym
  elemencie): dźwignia drzwi (otwórz/zamknij), rączka BOMB RELEASE (zrzut
  kolejno co 0,35 s, tylko przy w pełni otwartych drzwiach), czerwona
  rączka SALVO (otwiera drzwi i zrzuca wszystko), bok bomby: wyjęcie
  lub włożenie zawleczki (bez zawleczki bomba spada uzbrojona). Zrzucona
  bomba spada w świecie i zmniejsza masę ładunku w modelu masy.
- Zrzuty: `tools/capture_bombbay.gd` -> `reports/screens/bombbay/`.

### Efekty walki i uszkodzeń (`nodes/fx/`)

Scena demonstracyjna: `scenes/fx_test/fx_test.tscn` (lot na 25 000 ft,
F2 widok z zewnątrz, F3 nakładka z klawiszami). Zrzuty:
`tools/capture_fx.gd` (patrz nagłówek pliku, Forward+ przez lavapipe).

- **Cząstki w strumieniu powietrza** (`fx_air.gdshader`, jeden shader dla
  wszystkich): cząstka startuje z prędkością punktu samolotu (v + ω×r z FDM)
  i zwalnia do prędkości wiatru, więc smugi same układają się za samolotem;
  ciecze opadają, gorący dym się unosi. Przesunięcia floating origin są
  kompensowane w shaderze (`fx_origin_shift/epoch`).
- **Pożary**: płomienie (HDR, addytywne) + czarny dym na setki metrów +
  migające światło; narastają w kilka sekund. Pożar turbosprężarki
  (`Powerplant.turbo_fire`) włącza się sam.
- **Wycieki**: paliwo (biała mgiełka spod skrzydła), olej (brązowe krople
  i szaroniebieski dym na gorącym silniku, z `Powerplant.oil_leak_l_s`),
  płyn hydrauliczny (czerwony), tlen, alkohol odladzania. Dym silnika przy
  awarii/zużyciu, kłąb przy rozruchu, smugi kondensacyjne poniżej -30 °C.
- **Ogień przeciwlotniczy** (`FlakField`): salwy 4–8 pocisków w przewidywane
  położenie; wybuch = błysk, odłamki, czarny kłąb ~15 m wiszący w powietrzu.
- **Lufy** (`GunFx`): błysk wylotowy (gwiazda + stożki, inny co strzał),
  światło, dym prochowy, łuski i ogniwa; pociski z balistyką
  (`sim/ballistics`), co piąty smugacz świeci (~1 700 m dla .50). Radio: .30.
- **Wybuchy**: bomby 500 lb na ziemi (kula ognia, fala, ziemia, słup pyłu),
  eksplozja w powietrzu, iskry trafień w poszycie.
- **Punkty zaczepienia** (`FxAnchors`): domyślne z danych (silniki,
  zbiorniki, rozpiętość, stanowiska karabinów), nadpisywane przez
  `AircraftData.fx_anchors` i **puste węzły `FX_<id>` w modelu** — po
  wymianie bryły wystarczy dodać je w Blenderze (np. `FX_engine_2_turbo`,
  `FX_tank_main_3`, `FX_gun_waist_left`).
- **Ślady na poszyciu** (`HullDamage`, kalkomanie): dziury po pociskach i
  odłamkach (wywinięta blacha, okopcenie), okopcenie rosnące przy pożarze,
  smugi oleju za gondolą. Silne trafienia odrywają kawałki blachy.
- **Więcej efektów**: falowanie gorącego powietrza nad ogniem i za
  turbosprężarkami, żarzące się koła turbin przy dużym doładowaniu, płomień
  z wydechu przy rozruchu, płonące krople paliwa spod skrzydła, iskrzenie
  przebitej instalacji (`on_arc`), gaśnice CO2, kondensacja w wirach końcówek
  skrzydeł przy przeciążeniu, kurz spod śmigieł i dym opon przy przyziemieniu,
  folia Window, rakiety sygnałowe (pistolet Very), bomby dymne znacznikowe,
  pożary i słupy dymu na ziemi po bombach, pył od pocisków w ziemi, wstrząs
  kamery przy bliskich wybuchach. Dym ma miękkie krawędzie przy przecinaniu
  brył, łuski i odłamki są bryłami (koziołkują).
- **Wejście z systemów** (docs/SYSTEMS.md §11.3): `AircraftFx.on_leak(id,
  płyn, l/s, pozycja)`, `on_leak_stopped`, `on_fire_zone`, `on_spark`,
  `on_hit`. Ruchomy karabin podpina efekty przez `attach_gun(id, wylot)`.

Klawisze w `fx_test`: J flak, K (trzymaj) strzelanie, N pożar turbo,
M wyciek oleju, O paliwo, U hydraulika, I tlen, H pożar skrzydła, Y wybuch
bomby na ziemi, 6 trafienia odłamków, 7 iskrzenie, 8 gaśnice, 9 Window,
0 rakieta sygnałowa, R bomba dymna, 1/2 zakręt (wiry), X wyczyść.

### Co jest w M2d (kokpit)

- **Przyrządy** (`sim/instruments/flight_instruments.gd`): wskazania
  z bezwładnością i błędami jak w prawdziwych przyrządach — prędkościomierz
  (IAS), wysokościomierz z nastawą ciśnienia, wariometr z opóźnieniem
  (ok. 2,5 s), sztuczny horyzont, kompas, zakrętomierz z kulką,
  dla każdego silnika obroty, ciśnienie ładowania, temperatura głowic
  i oleju, ciśnienie oleju; paliwo, klapy, lampki podwozia.
- **Tablica i pulpit** (`nodes/cockpit/cockpit.gd`, dane
  `data/aircraft/testbox/cockpit.tres`, generator `tools/gen_cockpit.py`):
  31 przyrządów i 34 elementy sterowania (gazy, dźwignie obrotów śmigieł,
  mieszanka, pokrętło doładowania turbo, zapłon, rozruszniki, chorągiewkowanie,
  żaluzje, podwozie, klapy, hamulec postojowy, blokada kółka, trymery).
- **Obsługa myszą** (siedząc w fotelu, kursor złapany): środek ekranu
  wskazuje element i pokazuje jego nazwę i wartość. Klik przełącza
  przełącznik, przytrzymanie wciska przycisk (rozrusznik), przeciąganie
  w górę/w dół przesuwa dźwignię lub kręci pokrętłem; na kółku trymera
  LPM/PPM kręci w jedną lub drugą stronę.

Ręcznie: F przy fotelu pilota, spójrz na tablicę (zrzuty
`reports/screens/03b_cockpit_panel.png`, `03c_cockpit_pedestal.png`),
przeciągnij dźwignię gazu 1 i obserwuj obrotomierz i ciśnienie ładowania
silnika 1. Na pasie (klawisz 5) wyłącz zapłon jednego silnika i zobacz,
jak spadają jego obroty.

Ograniczenia: tablica jest uproszczona geometrycznie (prostopadłościany,
tarcze z Label3D), układ przyrządów nie odwzorowuje jeszcze
dokładnie oryginału (HIST-TODO: rozmieszczenie wg instrukcji
AN 01-20EG-1); brak oświetlenia nocnego i przyrządów nawigatora.

### Co jest w M2c (ziemia, start i lądowanie)

- **Podwozie** (`sim/fdm/landing_gear.gd`, dane `data/schema/gear_data.gd`):
  koła główne z amortyzatorami (sprężyna, tłumik, dobicie), kółko ogonowe
  samonastawne z blokadą, tarcie opon z poślizgu, hamulce lewy/prawy
  i postojowy, chowanie podwozia silnikiem (20 s), opór goleni.
- **Lądowanie na brzuchu**: płozy w miejscach wystających kół, kadłuba,
  końcówek skrzydeł i śmigieł (uderzenie śmigłem przy kapotażu).
- **Klapy** krokodylowe jako przyrost CL, moment nurkujący, wcześniejsze
  przeciągnięcie i opór; wysuwane silnikiem (15 s).
- **Efekt przyziemny** (McCormick): mniejszy opór indukowany, większe
  nachylenie CL, mniejszy downwash na usterzeniu.
- Pas startowy w scenie testowej: **5** stawia samolot na progu z
  silnikami na biegu jałowym i gracza w fotelu pilota. B hamulce,
  P postojowy, L blokada kółka, G podwozie, [ ] klapy.

### Co jest w M2b (masa i paliwo)

- **MassModel** (`sim/fdm/mass_model.gd`): masa, środek ciężkości i momenty
  bezwładności liczone w każdym kroku z pustego płatowca, paliwa, ładunku
  i postaci w kadłubie (twierdzenie Steinera, osie główne).
- **Zbiorniki** (`data/schema/tank_data.gd`): 4 główne po 425 gal (każdy
  zasila swój silnik, pusty zbiornik = silnik gaśnie) i Tokyo tanks
  2 × 540 gal przelewane do zbiorników zewnętrznych; domyślnie puste
  (ustawienie misji). Zużycie z przepływu paliwa każdego silnika.
- **Ładunek** (`data/schema/point_mass_data.gd`): 10 załogantów po 100 kg,
  8 × 500 lb bomb (komora R81), amunicja .50 na stanowiskach. Postać gracza w kadłubie
  jest ruchomą masą (zastępuje załoganta AI) i przesuwa CG, gdy chodzi.
- **Trymery** steru wysokości, lotek i kierunku (Home/End: trymer SW).

### Co jest w M2a (napęd)

- **Silnik** (`sim/powerplant/powerplant.gd`, dane `data/engines/r1820_97.tres`):
  Wright R-1820-97. Moc z MAP i obrotów (kalibracja: 1200 KM/2500/46 inHg
  startowa i 1000 KM/2300/38 inHg nominalna), straty pompowania i tarcia,
  wzbogacenie powyżej 40 inHg, mieszanka (auto-rich, auto-lean, odcięcie),
  rozruch rozrusznikiem, bieg jałowy ok. 600 obr/min, zużycie paliwa.
- **Turbo GE**: pokrętło boost 0..10 (8 = 46 inHg startowe), spręż ograniczony
  energią spalin, obroty turbiny (maks. 26 400), utrzymanie mocy nominalnej
  do ok. 25 000 ft; wyżej przy dużym boost turbina przekracza obroty,
  niszczy się (możliwy pożar turbo). Usterki: rozbiegnięcie turbo, awaria
  turbo, awaria regulatora, awaria silnika (`inject_failure`).
- **Temperatury**: CHT i olej z mocy, mieszanki, prędkości, gęstości
  i osłon silnika; przegrzanie (CHT > 260 °C) obniża sprawność, a potem
  niszczy silnik. Długi rozruch na ziemi z zamkniętymi osłonami przegrzewa.
- **Śmigło Hamilton Standard Hydromatic** (`data/propellers/hs_23e50.tres`):
  Ct/Cp z teorii elementu łopaty (`tools/gen_m2_data.py`), regulator stałych
  obrotów (dźwignia 1200..2500), chorągiewkowanie pompą z rezerwy oleju;
  bez oleju łopaty schodzą na mały skok, śmigło wiatrakuje i się rozbiega.
- **Wpływ na lot**: ciąg w osi piasty, reakcja momentu śmigieł (przechyla
  w lewo), P-factor (przy dużym kącie natarcia nos w lewo), efekt
  żyroskopowy, strumień zaśmigłowy dodawany do paneli skrzydła i usterzenia
  za tarczą. Nakładka F3 pokazuje obroty, MAP, moc, turbo, CHT, olej i kąt łopat.

### Co jest w M1

- **Model lotu** (`sim/fdm/`): stan 6DOF w podwójnej precyzji, krok 120 Hz,
  16 paneli strip theory (4 na każde skrzydło, usterzenie, opór kadłuba
  i gondoli). Każdy panel liczy kąt natarcia z prędkości liniowej i kątowej,
  wiatru, podmuchów i downwashu; współczynniki z tablic -180..180° z
  przeciągnięciem, **histerezą** i opóźnieniem oderwania. Asymetryczne
  przeciągnięcie daje przewrót przez skrzydło i spiralę/korkociąg, z którego
  wychodzi się poprawną techniką.
- **Atmosfera** (`sim/atmosphere/`): ISA, wiatr zależny od wysokości,
  turbulencja z długościami skali Drydena (MIL-F-8785C) i gradientem między
  skrzydłami.
- **Floating origin** (`nodes/world/world_origin.gd`): origin przeskakuje co
  500 m za samolotem graczy (dokładność float32 ok. 0,06 mm, kamera nie drży
  względem kabiny), płynnie dzięki interpolacji fizyki; tor lotu jest identyczny z przesunięciami i bez.
- **Załoga w kadłubie** (`nodes/crew/`, `sim/crew/`): osobna przestrzeń
  fizyki wnętrza, grawitacja efektywna z FDM (z członami od obrotu
  i przyspieszenia kątowego). Potknięcia, upadki, rzucanie przy ujemnym g,
  trzymanie się uchwytów.
- **Samolot testowy** (`data/aircraft/testbox/`): "prostopadłościan ze
  skrzydłami" w skali B-17, z wnętrzem (kokpit, komora bombowa z wąską
  kładką, okna burtowe). Dane generuje `tools/gen_m1_data.py`.
- Tymczasowy napęd (stała moc, bez silników) — prawdziwe R-1820 z turbo w M2.

### Co sprawdzić ręcznie (scena startowa)

1. F5. Stoisz w części burtowej; samolot leci na autopilocie na 1500 m.
   Kliknij, żeby złapać kursor myszy.
2. Przejdź do przodu (W) przez pomieszczenie radiooperatora i komorę bombową
   po wąskiej kładce do kokpitu.
3. Wciśnij **2** (zakręt 60° w prawo): przeciążenie ~2 g dociska do podłogi
   (nakładka pokazuje "pion ~2.0"), ale da się stać.
4. Wciśnij **3** (nurkowanie): przy ujemnym g postać odrywa się od podłogi
   i uderza w sufit. **4** wraca do lotu poziomego.
5. Wciśnij **T** (silna turbulencja) i stań w komorze bombowej: postać się
   chwieje i potyka; z **Shift** przy linie lub poręczy trzyma się.
6. Usiądź na fotelu pilota (**F** przy fotelu), wyłącz autopilot (**Z**)
   i leć: W/S drążek, A/D lotki, Q/E pedały, PgUp/PgDn gaz. Pełny drążek do
   siebie bez gazu = przeciągnięcie; z pełnym pedałem = przewrót przez skrzydło.
7. **H**: karta pomocy stanowiska, przy którym stoisz albo siedzisz (klawisze,
   przełączniki, zegary, krótkie listy kontrolne); ← → przełączają karty,
   Esc/H zamykają. Przy każdym stanowisku stoi też notatnik (podkładka):
   LPM celownikiem otwiera tę samą kartę. Teksty: `nodes/help/station_help.gd`.
8. **F2**: widok z zewnątrz: kadłub R75 ze skrzydłami modelu zewnętrznego, śmigła kręcą się
   zależnie od przepustnicy; wnętrze jest wtedy ukryte.
8. **Swobodne rozglądanie**: trzymaj **Alt** (albo środkowy przycisk myszy)
   i ruszaj myszą: obraca się sama głowa (do 150° w bok, 75° w górę,
   80° w dół, z lekkim wychyleniem w stronę wzroku). Stery, broń i kierunek
   ciała zostają na miejscu; przy karabinie lufy celują dalej tam, gdzie
   przed rozglądaniem. Po puszczeniu wzrok wraca na wprost (na celownik).

### Gaśnice CO2 i przenośne butle tlenu A-4

Gaśnice (nos, pokład pilotów, radio, burty, ogon) i butle A-4 (radio, burty)
wiszą na uchwytach i można je wziąć (`nodes/crew/cabin_equipment.gd`,
`nodes/crew/player_equipment.gd`):

- **F** celując w gaśnicę: zdejmuje ją ze ściany (widać ją w prawej ręce).
  **LPM trzymany** gasi strefę ognia, w którą celuje wylot (2 kg CO2, ok.
  12 s wyładowania; `FireZones.extinguish` porcjami co 0,25 s). Strumień
  dusi płomień (nie rośnie, przygasa): pożar radia 80% gaśnie w ok. 4–5 s
  i ok. 0,7 kg CO2; przerwany za wcześnie ogień znowu rośnie. Po ugaszeniu
  CO2 przez 20 s nie pozwala na ponowny zapłon. **F** na wolnym uchwycie odkłada ją
  (każdy wolny uchwyt gaśnicy). Z gaśnicą w ręce się nie siada.
- **F** celując w butlę A-4: przypina ją do uprzęży, maska przechodzi na
  butlę (`CrewOxygen.on_portable`, 25 L: na 25 000 ft ok. 9 min chodząc,
  ok. 20 min w spoczynku). Siadając na stanowisku z gniazdem tlenu maska wraca do instalacji,
  a butla dopełnia się z przewodu. **F** na wolnym uchwycie odkłada butlę.
- Gracz oddycha własnym `CrewOxygen`: na stojąco bez butli powietrzem
  kabiny. Niedotlenienie ściemnia brzegi obrazu, utrata przytomności
  zatrzymuje ruch. Stan butli i gaśnicy jest w lewym dolnym rogu ekranu.
- **8** (scena testowa): pożar w strefie wnętrza najbliższej postaci.

### Myśliwce wroga: Bf 109 G-6, Fw 190 A-6 i lotnisko polowe (docs/FIGHTERS.md)

Model **Bf 109 G-6** i **lotnisko polowe** z paczki użytkownika
(`assets/models/bf109g6`, `assets/models/airfield`) oraz **Fw 190 A-6**
(`assets/models/fw190a6`).

- **6**: atak mieszanego roju (dwa Bf 109, dwa Fw 190) na samolot gracza
  (dwa z przodu wyżej, jeden od ogona, jeden z boku). Fw 190 jest cięższy,
  szybciej się przechyla (160°/s) i ma 4 × MG 151/20 + 2 × MG 17. Pilot AI: ustawienie, pościg z wyprzedzeniem,
  ogień z MG 151/20 i 2 × MG 131 w zasięgu, odejście pod bombowiec,
  oddalenie i kolejne podejście. Uszkodzone wracają do bazy.
- Pociski obu stron trafiają naprawdę (`CombatHits`): .50 B-17 w strefy
  Bf 109 (silnik, chłodnice, chłodnica oleju, zbiornik, pilot za pancerzem,
  skrzydła, usterzenie) → dym, biała smuga glikolu, pożar, korkociąg,
  wybuch; 20 mm i 13 mm myśliwców w model uszkodzeń B-17 (dziury, linki,
  instalacje), z iskrami i odłamkami.
- **7**: przelot na 300 m nad najbliższym lotniskiem myśliwców z mapy misji
  (Erlen, Vossberg): pas trawiasty, hangar, barak, rękaw wiatrowy, sprzęt
  obsługi i zaparkowane Bf 109 oraz jeden Fw 190.

## Uruchomienie

1. Zainstaluj Godot w wersji z pliku `.godot-version` (obecnie **4.7.2-stable**).
2. Otwórz katalog repozytorium w edytorze Godota (Import → `project.godot`).
3. F5 uruchamia scenę testową lotu (`scenes/flight_test/`), opisaną wyżej.

## Testy

```bash
tools/run_tests.sh                  # wszystkie testy (Linux/macOS, pobiera Godota sam)
tools/run_tests.sh res://tests/unit # wybrany katalog
GODOT_BIN=/ścieżka/do/godot tools/run_tests.sh
```

Windows: `$env:GODOT_BIN="C:\...\Godot_v4.7.2-stable_win64_console.exe"; tools\run_tests.ps1`.

Raport HTML/JUnit trafia do `reports/`. Testy uruchamia też GitHub Actions
przy każdym pushu i PR.

## Struktura

```
core/       czyste typy bazowe (bez sceny)
sim/        czysta symulacja (bez sceny): FDM, atmosfera, fizyka załogi
data/       schematy danych i dane samolotów (.tres)
nodes/      węzły wpinające sim/ w scenę: samolot, wnętrze, załoga, floating origin
net/        sieć (od M3)
scenes/     sceny gry
assets/     modele, tekstury, dźwięk
tests/      unit/, invariants/, scene/, smoke/, perf/ (+ validation/ od M2)
tools/      skrypty (testy, narzędzia danych)
docs/       dokumentacja
```

## Znane ograniczenia M1

- Brak ziemi pod kołami: start w powietrzu, bez startu i lądowania (M2).
- Dźwignie silników (obroty, boost, mieszanka, osłony, chorągiewka,
  rozrusznik) są w symulacji, ale w grze ustawia je autopilot/klawisze gazu;
  dźwignie w kokpicie w M2d. Skręcenie strumienia zaśmigłowego (wpływ na
  statecznik pionowy) i temperatura ładunku po intercoolerze: TODO.
- Stała masa i bezwładność (MassModel w M2); płaska Ziemia.
- Brak turbulencji w śladzie innych bombowców (M6, przez `Atmosphere`).
- Postać: kapsuła bez animacji i ragdolla; upadek to stan, nie fizyka ciała.
- Sterowanie pilota z klawiatury (wychylenia narastają stopniowo) lub
  gamepada; przyrządy w kokpicie od M2 — na razie nakładka debug (F3).
- Wartości samolotu testowego to szacunki inżynierskie, nie dane B-17;
  dane B-17G (`data/aircraft/b17g/`) mają `HIST-TODO` do potwierdzenia
  w instrukcji pilota przed M2.
- Model zewnętrzny wygenerowany przez AI (image-to-3D), przygotowany przez
  `tools/import_b17_model.py` (skala do rozpiętości 31,62 m, 139 tys. trójkątów,
  śmigła wycięte jako osobne węzły). Wady: jedna zlana bryła (stery, wieżyczki,
  podwozie i klapy nie są osobne, więc się nie ruszają), brak tekstur i UV,
  wysokość +21% i długość +5% względem B-17G, w nosie wewnętrzne ścianki widoczne
  z kokpitu przez wiatrochron. Do wymiany na model docelowy (M5).
- Kadłub z wnętrzem to model użytkownika (R75); kadłub modelu zewnętrznego
  AI jest wycięty, zostają z niego skrzydła, silniki i usterzenie.
- Zrzuty ekranu: `tools/capture_screens.gd` (wymaga renderera, np. Xvfb).
- gdUnit4 6.2.3 oficjalnie deklaruje wsparcie do Godota 4.6.2; na 4.7.2
  wszystkie testy przechodzą, ale przy problemach to pierwszy podejrzany.
