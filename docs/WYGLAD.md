# Wygląd filmowy i efekty kamery

Moduł `nodes/visual/` nadaje grze poważniejszy, mniej „bajkowy” wygląd.
Dokłada się do sceny jedną linią (`CinematicLook.attach` w `flight_test.gd`)
i nie zmienia innych modułów. Wszystko da się wyłączyć albo osłabić w panelu
**F10** (zapis w `user://grafika.cfg`).

## Co robi

| Ustawienie (F10) | Działanie |
| --- | --- |
| Wygląd filmowy (całość) | wyłączony = środowisko i światło sprzed zmian (porównanie A/B) |
| Stonowana paleta | tonemapping AgX, nasycenie 0,86, kontrast 1,16, w obróbce chłodne cienie i ciepłe światła, lekko uniesiona czerń jak na taśmie z epoki |
| Mgła i perspektywa powietrzna | gęstość zależna od wysokości (przy ziemi gęsto, na 7–8 km rzadziej), kolor mgły = horyzont, niebo wyżej ciemnieje |
| Cienie kontaktowe (SSAO) | przyciemnienie zakamarków, wręg i styków w kadłubie |
| Adaptacja oka | automatyczna ekspozycja w wąskim zakresie: wnętrze zostaje mroczne, po spojrzeniu w okno obraz lekko ciemnieje. Uogólnienie propozycji z paczki „Próba wizualna R83” (tam: przyciemnianie o 0,85 EV przy patrzeniu w okno burtowe) na wszystkie stanowiska. |
| Brud, olej i zużycie | nakładka (`grime.gdshader`, `material_overlay`) na nieprzezroczystych siatkach samolotu od 30 cm przekątnej (drobiazgi pod metrową plamą i tak tylko jednolicie ciemniały, a każda nakładka to drugie rysowanie siatki; docs/WYDAJNOSC.md): plamy, zacieki w dół, kurz na poziomych powierzchniach. Pomija szkło, efekty i materiały z wycięciami (`discard`, np. poszycie z otworem komory). |
| Drgania kamery | turbulencja i manewry (szybkie zmiany przeciążenia ponad ok. 0,04 g, gładko), wstrząsy od wybuchów (`FxWorld.shake`) z chwilowym odbarwieniem obrazu. Stałych drgań od silników nie ma: przy niskim fps obraz skakał co klatkę. Sprężyny liczone krokami 1/120 s, więc stabilne przy każdym fps |
| Bezwładność głowy | oko na sprężynie: przy 2 g opada, przy ujemnym przeciążeniu unosi się (do 5 cm) |
| Winieta, ziarno, aberracja | jak obiektyw / gogle; ziarno 24 kl./s, najmocniejsze w półcieniach |
| Rozmycie ruchu | przy szybkim obrocie głowy lub samolotu (kierunkowe, z obrotu kamery) |
| Szron | na brzegach i w rogach widoku od −15°C, pełny przy −40°C (wysokość bojowa), tylko we wnętrzu |
| Filtr kroniki | domyślnie wyłączony: czerń-biel w ciepłym tonie, migotanie, rysy, kurz |

Kamera: `CinematicLook` ma `process_priority = 100`, więc nakłada drgania już
po `PlayerCrewController` (który co klatkę ustawia kamerę od nowa, bez kumulacji).
Obróbka obrazu to `CanvasLayer` z warstwą 0, pod interfejsem (napisy i celownik
zostają ostre). W widoku z zewnątrz drgania i szron są wyłączone, winieta słabsza.

## Zrzuty

`tools/capture_look.gd` (7 km, lot zamrożony, te same kadry):

    VK_ICD_FILENAMES=/opt/lavapipe/lvp_icd.json xvfb-run -s "-screen 0 1280x720x24" \
      godot --path . --fixed-fps 60 -s res://tools/capture_look.gd -- off   # przed
    ... -s res://tools/capture_look.gd                                       # po

Pliki w `reports/screens/look/*_off.png` i `*_on.png`.

## Do zrobienia

- Brud na poszyciu kadłuba (`fuselage_skin.gdshader` ma `discard`, więc jest pomijane):
  najlepiej dopisać wzór brudu w samym shaderze poszycia.
- Szron i zaparowanie na samych szybach (materiały szkła kokpitu i nosa), zamiast tylko
  na brzegach widoku.
- Teren testowy (siatka z wieżami) psuje wrażenie z wysokości; mapa misji z teksturą
  terenu dałaby najwięcej.

## Klimat sceny R88 („Pochmurny poranek”)

Na wzór `Stanowisko.blend` z paczki R88 (parametry: `screens/r88/R88_parametry_wygladu.md` w plikach projektu):
niskie (20,6°), ciepłe słońce (1.0, 0.87, 0.71 liniowo) z miękkimi cieniami (8°), niebo fizyczne
(`PhysicalSkyMaterial`, ciepły horyzont, przyciemnione), poranna mgła przy ziemi zanikająca z wysokością,
AgX +0,29 EV, cienie w stronę szarozielonej, światła brzoskwiniowe. Dwa nowe przełączniki w F10:
„Matowe, wyblakłe farby” (nasycenie ×0,68, szorstkość ≥ 0,55) i „Światło odbite w kabinie”
(chłodne od przodu i ciepłe od tyłu, przy oczach, bez cieni).

Zostaje: tablica i pulpit w modelu kokpitu są prawie czarne, a w R88 szaroniebieskie, i to jest
dziś największa różnica we wnętrzu. Zrzuty do porównania: `capture_look.gd -- r88 [off]`.

## Stonowane farby i tekstury (2026-11-28)

Ustawienie „Matowe, wyblakłe farby” (F10) obejmuje teraz całą scenę, nie tylko samolot:

- Kolor materiału (`albedo_color`) traci nasycenie zależnie od tego, jak był jaskrawy: kolory mocno nasycone (żółcie, czerwienie, błękity) tracą do 58% nasycenia, a stonowane (oliwka, szarości) około 28%. Utracone nasycenie przyciemnia kolor, więc czerwień gaśnicy schodzi w ceglastą, a nie różową (`CinematicLook.tone_color`).
- Tekstury albedo dostają kopię z nasyceniem 0,55 i jasnością 0,9 (`Image.adjust_bcs`). Kopia jest liczona raz na procesorze przy wczytaniu i trzymana w pamięci podręcznej, więc karta graficzna nie robi żadnej dodatkowej pracy.
- Szorstkość materiału jest co najmniej 0,55, żeby było mniej plastikowego połysku.
- Po wyłączeniu wracają oryginalne kolory, tekstury i szorstkość.
- Pominięte są materiały przezroczyste, nieoświetlone i świecące oraz materiały shaderowe: teren, farba samolotu z `b17f_paint.gdshaderinc` i niebo.
- Jasność nieba (`energy_multiplier`) obniżona do 0,28.

Koszt GPU: tonowanie nic nie kosztuje. Brud na poszyciu (`grime`) to dodatkowe przejście (next_pass) po każdym materiale samolotu. Przy problemach z wydajnością można go wyłączyć w F10 (ustawić 0).

Poprawka po pierwszych zrzutach (różnica była prawie niewidoczna, bo największe powierzchnie to shadery, nie tekstury):
- odbarwiane są też parametry-kolory (`source_color`) materiałów shaderowych: ściany kabiny (`fuselage_skin`), obicia (`quilted`), ziemia (`ground`); świecące pominięte;
- mocniejsze odbarwienie (`tone_color` ×0,6 do ×0,35, tekstury 0,45), korekcja nasycenia całego obrazu 0,8;
- mgła ciemniejsza i szarozielona: ziemia z wysokości nie bieleje jak śnieg.

Otwarte: samolot z zewnątrz nadal piaskowy (zmiana koloru OD w `b17f_paint.gdshaderinc` nic nie dała, przyczyna gdzie indziej).

## Detal powierzchni (2026-11-28)

Ok. 2800 z 3100 powierzchni samolotu to gładki kolor bez tekstury i często bez UV, stąd „plastikowy” wygląd. `SurfaceDetail` (nodes/visual/surface_detail.gd) generuje raz na CPU trzy bezszwowe tekstury 512 px (na 0,5 m) z mapami normalnych:
- farba: plamy wyblaknięcia, „skórka pomarańczy”, pionowe zacieki, rysy;
- metal (steel/alum/brass/okucie...): szczotkowanie, utlenienie, gęste rysy;
- płótno (canvas/quilt/obszycie/pasy...): splot ok. 5 mm, przetarcia, brud.

Rodzaj wybierany po nazwie węzła i materiału. Nakładane trójplanarnie w układzie obiektu (bez UV, nie pływa), tylko na materiały bez własnej tekstury i bez mapy normalnych. Przełącznik F10 „Detal powierzchni”. Koszt GPU: kilka próbek tekstury więcej na piksel tych materiałów, bez dodatkowych przejść.

## Kokpit jak na zrzutach referencyjnych (2026-11-29)

Cel: widok z fotela pilota jak na zrzutach użytkownika (zachód słońca nad chmurami, ciemna kabina, czarne tarcze ze świecącą farbą). Porównanie referencja / przed / po: `docs/screens/kokpit-ref/`, zrzuty `capture_look.gd -- pilot`.

Największe różnice, które były do poprawienia w kodzie:

| Różnica | Przyczyna | Zmiana |
| --- | --- | --- |
| Cała kabina mleczna, szarobłękitna | auto-ekspozycja rozjaśniała ciemne wnętrze; wnętrze odbijało jasne niebo | oko tylko przyciemnia (czułość 55–100), sondy odbić we wnętrzu (tryb wnętrze, ciemne światło otoczenia), mniej światła otoczenia i doświetlenia przy kamerze |
| Tarcze szarobłękitne | szkło przyrządów odbijało niebo, tarcza z połyskiem | ciemne, prawie nieodbijające szkło, matowa czarna tarcza, podziałki i wskazówki fluorescencyjne (świecą zielonkawo, mocniej przy włączonych lampach UV tablicy) |
| Białe niebo bez chmur | niebo fizyczne z niskim kontrastem, brak chmur | niebo złotej godziny (`sky_dusk.gdshader`, smugi cirrus) i warstwa chmur kłębiastych na 3,2 km (`cloud_deck.gdshader`), przełącznik F10 „Chmury i niebo zachodu” |
| Mleczne szyby | szkło kadłuba jasne, alfa do 0,18 | ciemniejsze, alfa do 0,07 |
| Kabina khaki | kolory „olive” | Dull Dark Green (szarozielony), nity na poszyciu wnętrza (shader, zanikają z odległością) |
| Szron i podniesiona czerń | efekty filmowe | szron domyślnie 0, czerń prawie czysta, mocniejsza krzywa S |
| Słońce wysoko, miękkie cienie | klimat R88 | słońce 9°, cieplejsze, ostrzejsze cienie ram okien |

Koszt GPU: niebo nie zależy od czasu (mapa odbić liczona tylko przy zmianie słońca), chmury to jedna płaszczyzna z jednym szumem na piksel (dalej mniej oktaw), sondy odbić renderowane raz. Bez nowych przejść po geometrii.

Czego nie da się zrobić kodem (nowe modele i tekstury z UV): `docs/ZLECENIE_KOKPIT.md`.

Tablica podniesiona do kadłuba R87 (`CockpitModel.panel_lift`, 0,21 m): tablica R87 sięga 1,04 m, tablica modelu kokpitu 0,83 m, więc nad nią było widać grodź pod wiatrochronem. Podnoszone są siatki tablicy i osłony, tarcze, przełączniki, ramki i środkowa płyta (płynnie na brzegach); pulpit, wolanty, pedały, fotele i panel sufitowy zostają. Porównanie: `docs/screens/kokpit-ref/p2_tablica_podniesiona.jpg`.

## Panele R94: tablica, pulpit, sufit (2026-11-29)

Modele użytkownika `assets/models/b17g/cockpit/r94/` (opis autora `Dla_Claude.md`, rozmieszczenie `layout.json`), wstawiane przez `nodes/cockpit/cockpit_r94.gd`, gdy kokpit stoi w kadłubie użytkownika.

- **Tablica** (1,74 × 0,565 m) stoi w miejscu lica tablicy modelu kokpitu, górą na 1,04 m (tablica R87). Z modelu kokpitu znikają płyta tablicy, jej tarcze, nakładki i przełączniki (`CockpitModel.R94_PANEL_PARTS`, trójkąty wspólnych siatek w `R94_CLEAR`) i środkowa płyta `CockpitClosure`; osłona tablicy zostaje.
- **Wskazówki** `<TARCZA>_Wskazowka_<n>` obraca `CockpitR94.update` według odczytów FlightInstruments i skal odczytanych z nadruku (`CAL`): prędkość i wznoszenie nieliniowo, wysokościomierz 1000 / 10 000 ft na obrót, podwójne tarcze silnikowe (lewa wskazówka = silnik 1 albo 3). Przepływ paliwa (FLOW) stoi, bo symulacja go nie liczy.
- **Horyzont i żyrokompas** nie mają w R94 ruchomych części: w tarczach ATT i GYRO stoją działające przyrządy z kompletu.
- **Przełączniki R94** są uchwytami elementów kokpitu: chorągiewkowanie (FEATHER), rozruch (START), na pulpicie zawory paliwa (FUEL), pompy (BOOST), klapy osłon (COWL) i oświetlenie tablicy (PANEL). Pozostałe przełączniki ze starej tablicy (iskrowniki, akumulatory, chłodnice, rozcieńczanie oleju, podwozie, klapy, hamulec postojowy...) są na dwóch listwach pod tablicą, po obu stronach pulpitu.
- **Pulpit podłogowy R95** (`assets/models/b17g/cockpit/r95/`) zastępuje pulpit modelu kokpitu (części `PEDESTAL_PREFIXES`) i opisy `CockpitClosure._pedestal`: podstawa w miejscu wskazanym przez autora (0; -0,209; -2,96), na wierzchu płyta pulpitu R94. Przepustnice, obroty i mieszanka to dźwignie R95 obracane wokół osi (`CockpitR94.LEVERS`, pełny gaz i wysokie obroty do przodu, ±30° / ±24°). R95 nie ma dźwigni turbo: zostają jako rząd czterech dźwigni przed przednią krawędzią płyty, pod tablicą. Koło trymera przesunięte na bok szerszej podstawy. Bez R95 płyta R94 stoi na lewym boku kwadrantu modelu kokpitu. Podkładka pomocy pilota przeszła na lewą stronę fotela.
- **Panel radiowy** pod podsufitką przed głowami pilotów, licem w dół (pokrętła na razie bez działania).
- Szkło tarcz R94 zastąpione ciemnym szkłem kokpitu, płyty z nadrukiem przyciemnione (×0,5), farba fluorescencyjna (mapa emisji) świeci mocniej przy lampach UV tablicy, zielona kontrolka podwozia świeci przy wypuszczonym podwoziu.

Zrzuty z bliska: `capture_look.gd -- r94` (q1–q5, q5 = pulpit z fotela drugiego pilota).

### Kokpit R96 w całości (2026-11-29)

`assets/models/b17g/cockpit/r96/B17F_Kokpit_R96.glb` to złożony kokpit autora w układzie samolotu: tablica R94 (`Tablica_glowna`, środek lica 0,769 m), pulpit podłogowy R95 (`Pulpit_podlogowy`) i panel sufitowy R96 (`Pulpit_nad_pilotami`, 73° wokół X). Gdy plik jest w projekcie, `CockpitR94._build_r96` wstawia te trzy węzły w miejscach autora zamiast osobnych modeli R94/R95. Pozostałe węzły pliku (poszycie R87, ramy, szyby, pokład) są wyrzucane, bo ma je kadłub. Wyposażenie Rev2 z pliku (`Wyposazenie_Rev2`) to te same siatki co model kokpitu w tych samych miejscach, więc `CockpitModel` w trybie `r96` zostawia z siebie tylko te części (`R96_EQUIPMENT`: wolanty, pedały, fotele, panele boczne) i dalej nimi porusza.

- Sufit R96 zastępuje panel nad wiatrochronem modelu kokpitu (tarcze FAT i SUCTION). Trzy tarcze mostka obraca `CockpitR94.OVERHEAD_NEEDLES`: VOLTS 0–30 V, SUCTION 0–6 inHg, AMPS 0–300 A (prądnica 1), łuk ±125°. Skale odczytane z podglądu autora, do sprawdzenia.
- Wskazówki tablicy, przełączniki R94, dźwignie R95, dźwignie turbo i listwy przełączników działają jak wcześniej.
