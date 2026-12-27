# Lot testowy — co jest w grze i jak to działa (stan 2026-12-06)

Pierwsza grywalna wersja naszej gry: ocean Pacyfiku bez wysp, PBM-3D na bryle M05.15 (model użytkownika, wcześniej M05.03),
model lotu i pływania, chodzenie po kadłubie, siadanie w fotelu pilota, gra sieciowa od pierwszego dnia.
Kod: [`../game/`](../game/). Godot 4.7.2 .NET (C#), .NET 8.

## Uruchomienie
- Windows: rozpakować ZIP z buildu, uruchomić `MarinerPBM3D.exe` (obok musi leżeć `MarinerPBM3D.pck` i katalog `data_PBM3D_windows_x86_64`).
- Menu: **Lot solo**, **Hostuj grę** (port UDP 24680, do 9 graczy), **Dołącz** (adres IP hosta).
  Przez internet host musi przekierować UDP 24680 na routerze albo użyć VPN typu LAN (np. Hamachi, ZeroTier, Tailscale).
  Klikalny kokpit, instalacje, awarie i gra dwóch pilotów: [KOKPIT_GRA.md](KOKPIT_GRA.md).
- Z wiersza poleceń: `MarinerPBM3D.exe -- --solo` / `-- --host` / `-- --polacz=1.2.3.4`, opcjonalnie `--nazwa=Imię`.

## Sterowanie
Pomoc w grze pod **F1**. Najważniejsze: **F** usiądź/wstań (tylko przy fotelu pilota lub drugiego pilota),
w fotelu **W/S** drążek, **A/D** lotki, **Q/E** pedały, **Shift/Ctrl** przepustnice, **1/2/3** wybór silnika,
**Y/H** obroty, **]/[** klapy (przełącznik DOWN/UP, póki trzymasz), **U** rozruch, **T/G** trymer wysokości, **Z/X** trymer kierunku, **K** chorągiewka, **I** zapłon,
**C** kamera zewnętrzna. Stojąc: **WASD** chodzenie po kadłubie, mysz rozglądanie.
Lot testowy: **F2** na wodę, **F3** w powietrze (3000 ft, 140 kt), **F4** masa 44/50/56 tys. lb, **F5** stan morza, **P** pauza
(w grze sieciowej: host albo gracz w fotelu pilota). Joystick: drążek = lotki i ster wysokości, prawa gałka X = pedały.
**` albo 8** (fotel pilota): **drążek myszą**. Mysz wychyla wirtualny drążek, a po 0,6 s bez ruchu drążek sam wraca na środek (1,2 pełnego wychylenia na sekundę; oba na oko,
zwłoka w Ustawieniach, 0 = nie wraca, z Altem stoi); do siebie = nos w górę,
PPM = środek, Alt (trzymany) = rozglądanie i klikanie celownikiem na środku ekranu, pedały dalej Q/E. Mały wskaźnik na dole ekranu: kropka = ręka,
kółko = drążek, który za nią dochodzi. Opór i bezwładność te same co przy joysticku. Wartości na oko: 300 px do oporu przy czułości 1,0,
martwa strefa 3 %, krzywa 0,7x + 0,3x³ (`Sim/DrazekMyszy.cs`). Czułość i odwrócenie osi: Ustawienia, zakładka Sterowanie.
Test: `dotnet run -c Release -- drazek`; zrzut: `--drazek=x,y`.

Zasada z B-17 zachowana: nie ma „wchodzenia” w stanowisko; stery lotu działają tylko u gracza, który siedzi w fotelu
pilota albo drugiego pilota (oba wolanty sprzężone, dźwignie wspólne).

## Fizyka (`game/src/Sim/`, czyste C#, bez Godota)
| Część | Jak liczona | Źródło liczb |
| --- | --- | --- |
| Bryła sztywna | 6 stopni swobody, 120 Hz × 2 podkroki, półjawny Euler | — |
| Atmosfera | ISA + 13 °C (28 °C przy wodzie, tropik) | — |
| Skrzydło | 12 pasów na skrzydło z geometrii modelu (cięciwa, położenie, wznios mewy z bryły); nachylenie 5,0/rad, zwichrzenie −2°, zaklinowanie 3,5°, łagodne przeciągnięcie bez opadania skrzydła; klapy na pasach 0–6, lotki 7–11; efekt przypowierzchniowy | AN 01-35ED-1 §14 (charakter przeciągnięcia), pole 1408 ft² |
| Usterzenie | 2+2 pasy poziome, 2 stateczniki pionowe; odchylenie strumienia za skrzydłem; nadmuch śmigieł (stąd skuteczny ster kierunku przy mocy, jak w instrukcji) | rzut PBM-3C s. 84 (przez model) |
| Silniki | R-2600-22 1900 KM: ciśnienie ładowania z przepustnicy i sprężarki, moc i zużycie paliwa z tabeli silnika, reduktor 16:7 | instrukcja PBM-3D AN 01-35EE-1, s. 1 i 55 (test `silnik_tabela`) |
| Śmigła | stałoobrotowe, 4 łopaty Ø 4,08 m (z modelu), przekrój łopaty na 0,75 R + prędkość indukowana; regulator obrotów, chorągiewka, wiatrakowanie; reakcja momentu | — |
| Woda | przekroje kadłuba co 0,5 m wyciągnięte z bryły (półszerokość na 26 wysokościach): wypór, ślizg z nachyleniem stępki (dziób nabiega na wodę, redan), uderzenie, tarcie, opór boczny, „garb” oporu; 2 pływaki | AN 01-35ED-1 s. 36–41 (kołowanie, garb, redan, morświnowanie) |
| Fale | 14 fal wiatrowych + 2 martwe fale, Gerstner, ziarno stałe — fizyka, shader i klienci liczą to samo morze | Hs ≈ 0,9 m, pasat z 070° 12 kt |
| Obciążenia | ugięcie końcówki z siły nośnej skrzydła (oscylator 2,5 Hz); 0,45 m przy 1 g/50 klb, limit 1,2 m (pogięcie trwałe), złom 1,8 m → urwanie zewnętrznej części skrzydła z pływakiem, utrata siły nośnej i masy, oderwany kawałek spada do wody; przekroczenie Vne (zależnej od masy) o 25% → flatter | decyzje użytkownika 2026-12-05, limity g z AN 01-35ED-1 §17 |

Wyniki testów konsolowych (`cd mariner/game/testy && dotnet run -c Release`), 22/22 zgodnych:

| Próba | Wynik | Odniesienie |
| --- | --- | --- |
| ciąg statyczny 1 silnika | 37 kN przy 2800 obr/min | szacunek z teorii strumieniowej 33–40 kN |
| lot poziomy 140 kt, 1000 ft | pochylenie 3,5°, ster 1,9°, ugięcie 0,46 m | ugięcie 0,45 m (decyzja) |
| prędkość maksymalna (moc bojowa, 2600 obr/min) | 178 kt TAS | PBM-3D ok. 175–180 kt |
| wznoszenie 120 kt, 50 klb, moc ciągła 38,5 inHg/2400 | ~740 ft/min | PBM-3D ok. 600–900 ft/min |
| przeciągnięcie bez mocy, klapy, 38/56 klb | 65 / 79 kt | AN 01-35ED-1: 67 / 81 kt |
| zanurzenie w spoczynku | 1,19 m, oparty na jednym pływaku | — |
| start z wody 44 / 50 / 56 klb, klapy 20°, bez wiatru, trym na redanie 4,5° | oderwanie ok. 27 / 33 / 37 s przy 64–77 kt, galopowanie ±0,4 / 0,6 / 0,9°; nos 8,5° → ±2° i woda za redanem (rys. 37) | szacunek z mocy i oporu kadłuba (Savitsky): ok. 22–30 / 30–40 / 45–55 s; instrukcja nie podaje czasu |
| limit / złom skrzydła przy wyrwaniu z 210 kt | limit przy ~2,5 g, urwanie przy ~3,8 g | 2,6 g przy 50 klb; złom 1,5× limitu |
| koszt kroku fizyki | ~0,1 ms (1,2% rdzenia przy 120 Hz) | — |

### Przegląd modelu lotu i wytrzymałości (2026-12-21)

Test `przeglad` pilnuje poprawionych błędów:
- Autopilot wychylał ster kierunku w złą stronę (powiększał ślizg); po zgaszeniu silnika ślizg 1,6° → ok. 0,5°. Ten sam zły znak mieli piloci testowi.
- Autopilot przy dużej prędkości (2026-12-27, test `autopilot`): serwo steru wysokości dobiera wychylenie, nie siłę (najwyżej jeden pilot).
  Przy źle ustawionym trymerze nos odchodził o 1,3° przy 168 kt i 2,3° przy 220 kt, teraz o 0,7–0,8°. Lotki i ster kierunku bez zmian:
  przeliczone tak samo bardziej szarpały w turbulencji i wolniej kończyły zakręt. Bez skrzydła autopilot działa po staremu i traci samolot.
- Po stracie obu skrzydeł bezwładność przechylania wychodziła ujemna (stąd obrót rosnący bez końca). Teraz nie zależy od załadunku,
  a masa urwanej części pochodzi z tego samego rozkładu co ugięcie skrzydła; pływak odejmowany jest raz, razem z oporem.
- Sam ciężar nie obraca już samolotu, któremu odpadła część: moment od przesuniętego środka masy biorą siły powietrza i wody.
- Urwane skrzydło nie zahacza o wodę w miejscu dawnej końcówki.
- Lot po urwaniu skrzydeł (2026-12-26): opór i siła nośna liczą się z rozpiętości, która została (bez obu połówek wydłużenie 4,7 zamiast 9,9),
  a każdy poszarpany koniec dodaje 0,6 m² oporu. Przy 50 000 lb bez obu połówek pełna moc daje ok. +70 ft/min (było +1070), 85% gazu ok. −270 ft/min;
  przy 42 000–44 000 lb samolot utrzyma wysokość dopiero blisko pełnego gazu. Całe skrzydło liczy się dokładnie jak wcześniej.
  Zgadnięte: opór złomu 0,6 m² i sprawność kikuta 0,65 (całe 0,8), dobrane tak, żeby pełna moc ledwo wystarczała. Pomiary: `zlom_lot_tabela`, `zlom_lot_bot`.
- Odpadanie całych części (2026-12-26): skrzydło przy kadłubie razem z silnikiem (`Samolot.Urwij(strona, true)`), statecznik pionowy (`UrwijStatecznik`),
  połowa poziomego razem z pionowym (`UrwijPoziom`), silnik na przegrodzie ogniowej albo z całą gondolą (`UrwijSilnik(strona, gondola)`). Zdarzenie `CzescOderwana`, maska `Braki`, punkt „czy jeszcze jest”: `Brak(p)`.
  Kiedy: skrzydło pęka przy kadłubie, gdy najbardziej postrzelany jest odcinek bliżej kadłuba, po 60 s pełnego pożaru silnika i po wybuchu oparów w kadłubie; silnik odpada po 35 s pełnego pożaru,
  po ok. 6 trafieniach 20 mm w jego łoże albo gdy piasta wejdzie pod wodę szybciej niż 80 kt (od 120 kt cała gondola, z ostrzału po ok. 8 trafieniach w jej tył);
  usterzenie, gdy ostrzał zniszczy odcinek (ok. 4 trafień 20 mm) albo siła przekroczy to, co zostało z 60 kN (poziome) i 62 kN (pionowe) na stronę. Nieuszkodzone zostaje na miejscu do 240 kt (największe z prób 46 i 49 kN, `zlom_lot_ogon`).
  Pociski 7,7 mm i odłamki granatów same nie urywają żadnej z tych części (user 2026-12-27): osłabiają odcinek najwyżej do połowy (zgadnięte).
  Razem z częścią znika to, co w niej było: silnik i jego ogień, paliwo skrzydła, bomby i torpeda z komory, światła. Zgadnięte: wszystkie progi, masy (silnik 1450, gondola 450, statecznik 110, poziome 190 kg na stronę), opór przegrody 0,9 m², wnętrze złomu (model `BRK_*` od GPT, `assets/samolot/PBM3D_BRK.glb`, podmiana w `Gra/ZlomWizual.cs`).
  Próba w grze: Esc → „Test: urwij kolejną część”.
- Skrzydło na ujemnym kącie ma mniejszą największą siłę nośną niż na dodatnim (0,67) i klapy jej nie zwiększają.
- Przy kołowaniu wypuszczone klapy zasłaniają stery kierunku (AN 01-35ED-1, sekcja II § 8b).

Wartości przyjęte, bez pomiaru PBM: 0,67 (typowe dla profili NACA 230xx), zanik zasłaniania sterów z klapami (10–100%) i prędkością
(25–45 kt), bezwładność przechylania 6,0·10⁵ kg·m², pływak 380 kg.

### Siły na sterach, trafienia, moc (2026-12-22)

| Zmiana | Wynik w grze | Skąd |
| --- | --- | --- |
| Moc na wysokości (`Silnik.SprezNiski`, `SprezWysoki`; zmienione 2026-12-27) | 1600 KM do ok. 5000 ft w LOW, 1350 KM do 16 500 ft w HIGH; 191 kt na 16 100 ft (50 000 lb) | AN 01-35EE-1, s. 55; źródło wtórne PBM-3D: 183 kt na 16 100 ft |
| Po poprawce silnika (2026-12-27) dobrane na nowo | opór kadłuba 2,35 → 3,0 m², powierzchnia łopat 1,0 → 1,65, najmniejszy kąt łopat 15 → 19°, trymer lotek na starcie 8 → 10,3% | dobrane próbą, tak by prędkość, start i lot z puszczonym wolantem zostały jak wcześniej |
| Siły na sterach (`Samolot.Wychylenie`) | jeden pilot wychyla do oporu do 115 kt (ster wysokości) lub 125 kt (lotki, kierunek), wyżej (V₀/V)² tego; siły dwóch pilotów się dodają; trymer zdejmuje siłę | instrukcja: siły bywają za duże dla jednego pilota; prędkości zgadnięte |
| Trymer lotek (`TRYM_L`, `Samolot.TrymLot`) | koło do oporu = 15% lotek; na starcie 10,3% w prawo, co przy ok. 135–140 kt równoważy reakcję śmigieł (przechył w lewo); przy innej prędkości i mocy trzeba dotrymować | zakres zgadnięty, położenie startowe dobrane próbą |
| Wyrwanie z 210 kt | jeden pilot pogina skrzydło, dwóch albo jeden z pełnym trymerem do góry je urywa | decyzja 2026-12-05: skrzydło da się urwać |
| Przechylanie (`SkutecznoscLotek` 0,27, było 0,45) | 16°/s przy 120 kt (było 27), 13°/s przy 180 kt (było 43) | typowe kryterium pb/2V ok. 0,07; brak danych PBM |
| Vne (`Samolot.VneKt`) | 210 kt do 52 000 lb, 205 przy 54 000, 195 przy 56 000; flatter dalej przy 1,25 × | AN 01-35ED-1 § 17 |
| Klapy | niszczą się powyżej 110 kt: 115 kt po ok. 6 s, 125 kt po ok. 2 s | limit 108–110 kt z instrukcji, czasy zgadnięte |
| Zadzieranie po dodaniu gazu (`EpsMocy`) | klapy 20°, pełna moc, 100 kt: ster o ok. 7–8° niżej niż bez mocy; bez klap w przelocie prawie nic | instrukcja: po oderwaniu trymer ok. 5° w dół; wielkość dobrana |
| Trafienia (`Samolot.Postrzel`) | pas skrzydła traci do 50% siły nośnej i do 80% wytrzymałości (całe skrzydło najmniej 35%), usterzenie do 50% skuteczności; trafienie 20 mm = 0,27, 7,7 mm = 0,036 (najwyżej do 0,5) | zgadnięte |

Złom skrzydła jest dalej w jednym miejscu (9,6 m od osi), a ogon się nie odrywa, bo model nie ma na to części.
Odbicie w omówieniu liczy się od 0,5 m prześwitu pod stępką; wcześniej liczyło się samo muskanie fal.
**Na później (decyzja 2026-12-22):** ruchomy środek ciężkości od załogi, paliwa i ładunku.

## Świat (`game/src/Gra/Swiat.cs`, `game/shadery/`)
- Ocean: jedna siatka pierścieniowa wokół kamery (od 5 cm przy kamerze do 60 km), fale w shaderze wierzchołków,
  normalne na piksel, drobna faktura z tekstury szumu, piana na grzbietach, odbicie nieba przez PBR Godota.
- Niebo tropiku, słońce Wysp Marshalla (styczeń, ok. 10:00), zamglenie powietrza (widoczność ok. 30–40 km),
  cumulusy pasatowe na wysokości ok. 600 m (jedna płaszczyzna z szumem — tania).
- Pływający początek układu (co 1,5 km), więc precyzja nie spada przy długich lotach.

## Sieć (`game/src/Gra/Siec.cs`)
Host liczy fizykę i rozsyła migawki 30 Hz (pozycja w double, obrót, prędkość, stery, śmigła, ugięcia, telemetria do HUD);
klienci rysują z interpolacją 100 ms. Stery i dźwignie z foteli 60 Hz do hosta. Pozy graczy (chodzenie) 20 Hz.
Fotele przydziela host (jeden gracz na fotel). Zdarzenia (reset, urwanie skrzydła) idą niezawodnie.
Przepływ ok. 6 kB/s na klienta. Przewidywania lotu u pilota-klienta na razie brak (decyzja 2026-12-05: dopiero gdy opóźnienie zacznie przeszkadzać).

**Od 2026-12-22 (przegląd na 5 graczy):** gracza poznaje się po znaku instalacji (`user://znak_gracza.txt`) i imieniu; gdy wraca, zanim host
zauważy zerwanie, stare milczące połączenie jest zwalniane. Host sprawdza `Siec.WersjaSieci` (układ telemetrii, kabiny, foteli; przy zmianie
wywołań RPC podnieś `Protokol`). Pilot, którego sieć zamilkła, puszcza stery po 1 s. Pozycje i czasy w telemetrii, którym nie wystarcza
Half, są w `Siec.Dokladne` — nowe pole z pozycją w metrach albo czasem dopisz tam.
Próba bez ludzi: `tools/siec/proba_sieci.sh` (host + 4 klientów bez okien, porównanie całego stanu co sekundę).

## Model tymczasowy i podmiana
Gra czyta tylko `game/assets/samolot/PBM3D_gra.glb` i `PBM3D_geometria.json`. Oba robi narzędzie
[`tools/models/przygotuj_do_gry.py`](../tools/models/przygotuj_do_gry.py) (Blender 5.3 / bpy) z dowolnej wersji modelu:
scala statykę w jedną siatkę (mało wywołań rysowania), wydziela śmigła i stery z osiami w zawiasach, a z bryły kadłuba,
skrzydła, usterzenia i pływaków wyciąga geometrię do fizyki. Nowa bryła = jedno uruchomienie narzędzia, kod bez zmian.
Obecnie: M05.15 (920 tys. trójkątów; Godot sam robi LOD przy imporcie). Od M05.15 narzędzie rozpoznaje skrzydło `SKIN_skrzydlo`, lotki `AILERON_L/R` i klapy `FLAP_L/R` (ruchome węzły `PIV_LOTKA_*`, `PIV_KLAPA_*`), oszklenie wieżyczek po materiałach `glazing`/`oslony` i liczy średnicę śmigła promieniowo (łopaty mogą stać ukośnie).

**Od 2026-12-21: model GPT 1.0 RC5A** (wersja testowa, nie 1.0). GPT oddaje gotowy `PBM3D_gra.glb` (te same nazwy węzłów
+ wycieraczki `PIV_WYCIER_L/P` z osią i zakresem w `extras`), bez `.blend`, więc narzędzie powyżej nie działa. Zmiany po stronie gry:
- `shadery/samolot.gdshader` czyta mapy PBR z modelu: kolor (sRGB), ORM (R okluzja, G chropowatość, B metaliczność) i normalne;
  materiały z mapami biorą współczynniki wprost z glTF, stare materiały bez map zostają z dawnymi granicami. Napęd R-2600 ma kolory wierzchołków.
- Przekroje kadłuba do hydrodynamiki: [`tools/models/rc5a_przekroje.py`](../tools/models/rc5a_przekroje.py) (stare stacje + różnica statyki RC5A).
  RC5A ma pełniejsze V dna przed redanem i tylny redan niżej o ok. 32 cm (źródło niepotwierdzone). Start 56 klb: 37 s / 59 kt (było 44 s / 67 kt).
- Wycieraczki z modelu chodzą w rytmie zbierania wody w shaderze szyb; pióro rysowane shaderem jest wtedy wyłączone.
- Kopuła radaru nad kabiną była w RC5A zamkniętą bryłą, której dół (do y 3,62 m) stał w kabinie za fotelami pilotów.
  [`tools/models/rc5a_kopula_radaru.py`](../tools/models/rc5a_kopula_radaru.py) podnosi wierzchołki kopuły i podstawy masztu spod poszycia na poszycie + 2 cm;
  `rc5a_przekroje.py` pomija kopułę i maszt (dach kadłuba w przekrojach znów ok. 4,1 m zamiast 5,5 m). Przy nowej wersji GLB od GPT uruchomić oba skrypty.
- Moduły wnętrza z `PBM3D_RC5A_FULL.glb` nie są brane: gra ładuje własne stanowiska z `assets/stanowiska/` (radar = AN/APS-15).

**Od 2026-12-25: wykończenie poszycia z RC5C.** Bryły zewnętrzne RC5C są identyczne z RC5A, a jego kabina jest starsza od naszego kokpitu 1.0,
więc nie podmieniamy GLB. [`tools/models/rc5c_poszycie.py`](../tools/models/rc5c_poszycie.py) przenosi do `PBM3D_gra.glb` tylko 7 zestawów map
(osad przy linii wody, zacieki, okopcenie za wydechem, przetarcia, chodniki na skrzydle) i siatki napisów `RC5C_Stencil` w węźle STATYKA.
- Napisy: `samolot.gdshader` z `napisy = 1` wycina tło atlasu; siatka trafień je pomija (leżą 3,5 mm nad blachą).
- Numer 03, napisy i stopień zużycia to interpretacja GPT, nie źródło. Duże „NAVY / PBM-3D” na statecznikach i „RESCUE” przy włazie dziobu są niepotwierdzone dla początku 1944.

**Od 2026-12-27: mapy poszycia z RC5E.** Bryły i UV znów bez zmian, więc ten sam skrypt przenosi tylko 9 zestawów map (góra i spód statecznika
poziomego mają teraz własne) i atlas napisów. Tekstury poszycia zajmują na karcie ok. 120 MB zamiast 67 MB (S3TC/BC5 z mipmapami).
PBM-y na bojach biorą te same tekstury: po podmianie map przebudować `tools/models/flota/pbm_boja.py`.
- Nieprzeniesione: barwy wierzchołków na ramach i okuciach oraz odsunięcie włazów i drzwi komór (shader i tak wycina te otwory w poszyciu).
- Podział blach, nity, zużycie, numer 03 i napisy to nadal interpretacja GPT. Trójbarwne malowanie 607/608/601 odpowiada schematowi US Navy z lutego 1943.

**Od 2026-12-27: detale zewnętrzne z RC5D.3.** [`tools/models/rc5d3_detale.py`](../tools/models/rc5d3_detale.py) dokłada do `PBM3D_gra.glb` i `WLAZY.glb`
tylko nowe siatki: cztery lampy rozpoznawcze na prawej końcówce, gniazdo lampy sygnałowej i okucia włazów w dachu kabiny, uchwyty, anteny pomocnicze,
zawiasy oraz obrysy włazu za skrzydłem i włazu tunelu (nie otwierają się). Światła gry (`Gra/SwiatlaZewnetrzne.cs`) świecą w kloszach modelu.
Lampy rozpoznawcze i gniazdo są w AN 01-35EE-1 (PDF s. 85–86). Zgadnięte: kolejność i rozstaw lamp, wymiary i miejsca włazów, kształt okuć.
Pominięte: światła formacyjne (brak źródła na miejsca) i właz ogonowy (w paczce przed statecznikiem, na rys. 39 wyjście jest za nim).

## Dźwięk (`game/src/Audio/Synteza.cs`, `game/src/Gra/Dzwiek.cs`)
- Bez plików audio i bez cudzych nagrań: przy starcie gry (ok. 60 ms) synteza liczy krótkie zapętlone próbki, potem w klatce zmienia się tylko wysokość i głośność. Archiwalne nagrania z B-17 to miksy demonstracyjne, nie nadają się na pętle.
- Silnik R-2600: 14 cylindrów, 7 zapłonów na obrót, każdy cylinder trochę inny (bulgotanie gwiazdy), rezonans kolektora; wzorzec przy 2000 obr/min, wysokość ∝ obroty, głośność z obrotów i mocy. Każdy silnik ma własny wariant i gra z miejsca swojego śmigła (dźwięk 3D).
- Śmigło 4-łopatowe: ton przejścia łopat (75 Hz przy 2000 obr/min, 105 Hz przy 2800) z harmonicznymi; głośność ∝ (prędkość końcówek)³ i mocy.
- Opływ (∝ TAS²), woda pod kadłubem (syk + klaśnięcia, ∝ prędkości na wodzie), plusk przy przyziemieniu i przy wpadnięciu części do wody, trzask przy pęknięciu skrzydła lub zastrzałów.
- W kabinie szyna „Samolot” idzie przez filtr dolnoprzepustowy 2,2 kHz (ściany kadłuba), na zewnątrz pełne pasmo.
- Wszystko liczone z telemetrii, więc host i klienci słyszą to samo bez dodatkowego ruchu w sieci.
- Odsłuch bez gry: `dotnet run -c Release -- odsluch _ plik.wav` w `testy/` (55 s prawdziwej symulacji startu z wody, filtr kabiny).

## Szkielet skrzydła i części uszkodzeń (od M05.17)
- **Linia ugięcia z fizyki** (`Samolot.LiniaUgiecia`): w 13 węzłach na stronę (krawędzie 12 pasów) liczony jest moment gnący. Daje go siła nośna pasów minus odciążenie masą: konstrukcja skrzydła ok. 2000 kg na stronę ∝ cięciwie, silnik z gondolą 1900 kg, pływak 380 kg, wszystko razy przeciążenie. Krzywizna to M/EI przy EI ∝ c³, całkowana od utwierdzenia w nasadzie. Kształt jest skalowany do ugięcia końcówki z oscylatora (2,5 Hz) i do trwałego pogięcia. W locie poziomym przy 50 klb: silnik 4% ugięcia końcówki, połowa rozpiętości 32%. Lotki i utrata pasów zmieniają kształt.
- **Kości:** `B_WING_L/R_01…12` z `*_RIG.glb` dostają co klatkę obrót wokół osi cięciwy o nachylenie linii ugięcia i podniesienie głowy kości. Pozostałe części skrzydła (gondole, klapy, lotki, pływaki) shader wygina tą samą linią, więc nic się nie rozjeżdża.
- **Sieć:** linia ugięcia idzie w migawce (26 liczb), klienci widzą to samo.
- **Kawałek po urwaniu:** gotowe poszycie `FRG_WING_*` z poszarpaną krawędzią z shadera, osprzęt za złomem `ZEWN_*` (pływak, zastrzały, światło), lotka i zewnętrzna część klapy oraz zaślepka `BRK_`. Zamiast kopii całej statyki (ok. 180 tys. trójkątów) kawałek ma ok. 8 tys.
- **Narzędzie:** sam znajduje `<nazwa>_DAMAGE.glb` i `<nazwa>_RIG.glb` obok wejścia. Źródła M05.17 leżą poza repo w `pbm3d/modele/M05.17/`.
- **Starsze modele** bez tych plików działają jak dotąd.

## Destrukcja (bez zmian w modelu)
Model nie ma szkieletu, więc wszystko robi shader `samolot.gdshader` na scalonej siatce:
- ugięcie skrzydeł z fizyki (jak dotąd) i **zmarszczki poszycia** przy trwałym pogięciu (zaburzenie normalnych między nasadą a połową rozpiętości);
- **urwanie skrzydła** po stacji 9,6 m: linia złomu jest poszarpana szumem (do ±0,3 m), brzeg rozdarcia ciemny; ta sama siatka z odwrotną maską rysuje odlatujący kawałek, więc brzegi pasują;
- **oderwanie pływaka** (nowe w fizyce): gdy woda naciska na pływak z siłą > 100 kN (ok. 3× najwyższej z normalnej eksploatacji: start 18 kN, wodowanie 23 kN, fala 1,8 m 30 kN), zastrzały pękają, pływak odpada (−380 kg, mniejszy opór, brak wyporu po tej stronie). Wodowanie z przechyłem 16° przy 90 kt urywa go (≈200 kN);
- odłamki blach z miejsca pęknięcia (14 przy skrzydle, 7 przy pływaku, znikają po 12 s, limit 40) i rozbryzgi wody (cząstki CPU, jednorazowe) przy wpadnięciu części do wody i przy przyziemieniu.
- Pokaz do zrzutów: `--zniszcz=skrzydlo,plywak,pogiecie,cale,statecznik,poziom,silnik,gondola` (lewa strona, `_p` = prawa; `skrzydlo` = pół); `--wychyl=1` pokazuje pełne wychylenia sterów, lotek i klap.

Czego nie da się zrobić bez modelu: dziury po pociskach w konkretnych blachach, odpadające lotki, stery, osłony silników i drzwi, wnętrze widoczne w złomie (dźwigary, żebra). To wymaga szkieletu i części `FRG_`/`BRK_` (jak w próbie P01).

## Uproszczenia i braki (świadome, do kolejnych etapów)
- Brak wnętrza w modelu: z fotela pilota skorupa kadłuba jest „przezroczysta” od środka, a chodzi się po płaskim pokładzie w korytarzu kadłuba.
- Brak ciągłego rozbryzgu i śladu na wodzie przy rozbiegu oraz dymu z wydechów; dźwięk jest syntetyczny (bez rozruchu silników i przerywania zapłonu).
- Klapy chłodzenia i wieżyczki mają w M05.15 osie (PIV_), ale gra ich jeszcze nie rusza.
- Woda w kadłubie, uszkodzenia od uderzeń w wodę, środek ciężkości od załogi — jeszcze nie (uderzenie jest mierzone w HUD).
- Dane silnika i śmigła PBM-3D są przybliżone (instrukcja dotyczy PBM-5 z R-2800); pole skrzydła skalowane do 1408 ft², bo obrys modelu daje ok. 147 m².

## Osie zawiasów (od M05.20)
Model ma puste `PIV_ELEVATOR_*`, `PIV_RUDDER_*`, `PIV_AILERON_*`, `PIV_FLAP_*` z lokalną osią X wzdłuż zawiasu (w prawo lub w górę).
`przygotuj_do_gry.py` zapisuje ją jako `wezly.<PIV_…>.os` w PBM3D_geometria.json, a gra obraca powierzchnię wokół tej osi
(skośne lotki i klapy, wznios steru wysokości 10°, pochylone stateczniki). Bez `os` – stare zachowanie (oś X/Y gry).
Osłony silników są podzielone na 6 paneli `COWL_<L|R>_P1…P6` (na razie w statyce; odpadanie w kolejnym kroku).
Skrypty: M05.20 z M05.19 `tools/models/m05_20_zawiasy_oslony.py`, M05.21 z M05.20 `tools/models/m05_21_ster_kierunku.py`
(statecznik pionowy i ster od nowa wg PBM-3C: zawias pionowy na st. 22,03 m, czapka, klapka wyważająca `TAB_RUDDER_*`),
M05.22 `tools/models/m05_22_wygladzenie.py` (wygładzenie kadłuba, gondoli, owiewek i skóry skrzydła; uruchamiany też na `_RIG.glb`).

## Puste przedziały i chodzenie (od M05.23)
- Model: `tools/models/m05_23_wnetrze.py` dokłada do .blend osobne obiekty (kolekcja `WNETRZE`) liczone z przekrojów `METAL`:
  grodzie `BHD_5` (pod podestem), `BHD_11`, `BHD_DZWIGAR` (+`_GORA`), `BHD_24`, `BHD_33` z drzwiami; podłogi `FLOOR_P1_dziob` (0,90),
  `FLOOR_kuchnia` (0,75), `FLOOR_podest` (2,55), `FLOOR_lotniczy` (2,25; lewy tylny róg nad przejściem otwarty), `FLOOR_glowny` (1,05), pomost `FLOOR_pomost_76`;
  schodki `LADDER_53` (od 2026-12-26 z lewego przejścia w prawo, w poprzek kadłuba, z drzwiami `WLAZ_53` u góry, jak w AN I-1a i SAD s. 85; schodki, ścianka i drzwi: `ZEJSCIE.glb` ← `tools/models/zejscie.py`, tam lista wymiarów ocenionych), stopień `STEP_podest`, sufit `CEIL_P3` (3,10) pod centropłatem; puste `CMP_P1…P5` (przedziały) i `NAV_WNETRZE` (dane chodzenia).
  Stacje z Z1 v2 przeliczone na kadłub M05 bez wstawek (st. < 6,40 bez zmian, potem −0,42, za 15,32 −0,84). Ponowne uruchomienie po zmianie kadłuba przelicza wszystko.
- Narzędzie: obiekty wnętrza → węzeł `WNETRZE`; `geometria.wnetrze` (podłogi, otwory, grodzie z drzwiami, półszerokość wnętrza s×h), `geometria.przedzialy`.
- Gra: shader rysuje obie strony poszycia, strona wewnętrzna w Interior Green (ANA 611); lampy kabinowe bez cieni.
  `src/Sim/Wnetrze.cs`: najwyższa podłoga w zasięgu stopnia 0,40 m, przez grodzie tylko drzwiami, ściany z półszerokości, pod niskim stropem schylanie (kuchnia).
  Model bez danych wnętrza = stary korytarz. Test: `dotnet run -c Release -- wnetrze` w `testy/`.
- Zrzuty: `--poz=x,h,s` (stopy gracza) i `--patrz=yaw,pitch` (0 = do przodu, 3,14 = do tyłu).
- Kokpit w ogólnych bryłach (M05.24, `tools/models/m05_24_kokpit.py`, wymiary z K-0…K-9): tablica, pulpit z trymerami, fotele z pancerzem,
  kolumny z wolantami, pedały, kwadrant sufitowy, panele ścian, gaśnica; puste `SEAT_pilot/copilot` (SRP). Wszystko w węźle `WNETRZE`.
- Pozostałe stanowiska w bryłach (M05.25, `tools/models/m05_25_stanowiska.py`): radio, radar, nawigator, mechanik, kuchnia, toaleta, 8 koi,
  bombardier, stanowiska burtowe, amunicja, IFF; puste `SEAT_*` (też punkty stania `SEAT_waist_L/P`). Meble jeszcze nie blokują chodzenia.

### Płynniejsze chodzenie (2026-12-23, uwaga z testu we czwórkę)

`game/src/Sim/ChodGracza.cs`, test `chod`, próba w grze `--proba_chodu` (`game/src/Gra/GraChodProba.cs`). Wartości dobrane na oko:

| Co | Było | Jest |
|---|---|---|
| Prędkość chodu | 1,4 m/s | 1,8 m/s (w pionie na schodkach nadal najwyżej 0,7 m/s) |
| Ruszanie / zatrzymanie | w jednej klatce | ok. 0,2 s; po puszczeniu klawisza jeszcze 8 cm |
| Róg mebla, zwężająca się burta | zatrzymuje | obchodzi do 60° w bok; idąc prosto w ścianę nadal się stoi |
| Głowa w chodzie | jedzie jak po szynach | ±1,2 cm w pionie, ±0,8 cm w bok, w rytm dźwięku kroków; „Komfort kamery” wyłącza |
| Prostowanie się za niskimi drzwiami | tak szybko, jak się idzie | płynnie, τ 0,18 s; schylanie bez zmian, żeby kamera nie wchodziła w nadproże |
| Siadanie i wstawanie | skok kamery w jednej klatce | 0,4 s |
| Domyślne pole widzenia z oczu (pionowe) | 58° | 66°; suwak w Ustawieniach zostaje, nieruszane 58 ze starego pliku przechodzi na 66 |

### Bujanie w chodzie (2026-12-25)

Manewry i turbulencja zmieniają prędkość idącego i lekko nim bujają, poniżej progów zataczania i upadku (te bez zmian).
`game/src/Sim/BujanieChodu.cs`, test `bujanie`. Stojący w miejscu, siedzący i trzymający się Shiftem nie jest bujany. Wartości na oko:

| Co | Ile |
|---|---|
| Pod górę / w dół (nos 10° w górę) | ×0,84 / ×1,10; do ok. 3,5° pochylenia bez zmian |
| Zakręt 1,4 g | ×0,83 |
| Pogodnie | chód bez wyraźnej zmiany, oczy średnio 0,5 cm |
| Chmura burzowa | chód średnio ×0,78 (najmniej ×0,61), oczy średnio 3 cm, do 7 cm, znos z drogi do 20 cm |

Wychylenie oczu niesie ze sobą przechył głowy (do ok. 2,5°). Suwak „Drgania kabiny” je skaluje, „Komfort kamery” wyłącza; prędkość i znos
zostają. Idące postacie innych graczy kołyszą tułowiem, a chodzący bot-mechanik też zwalnia.

## Siadanie na stanowiskach i kolizje z meblami (od M05.26)

- `F` przy dowolnym stanowisku (do 0,9 m) = usiądź, drugi raz = wstań. Miejsca z pustych `SEAT_*` w modelu (12):
  piloci, radio, radar, nawigator, mechanik, bombardier, strzelcy burtowi L/P, wieżyczki dziobowa, grzbietowa, ogonowa.
  Lotem steruje się tylko z foteli pilotów (także w sieci).
- Flaga `--stanowisko=nazwa` sadza gracza na starcie (np. `--stanowisko=turret_tail`).
- Meble są przeszkodami (prostopadłościany w `geometria.wnetrze.przeszkody`); meble piętro wyżej nie blokują idącego pod spodem.
- Wieżyczki i karabiny burtowe są od M05.28 (niżej).

## Nowa siatka kadłuba (M05.27)

- `tools/models/m05_27_kadlub.py` (+ `kadlub_przekroje.py`) buduje METAL od nowa z przekrojów starej bryły: czworokąty,
  linie wzdłuż kadłuba wygładzone, redany, obła i otwory zachowane, wnęka wieżyczki dziobowej jako kula.
  Uruchamiać na M05.22 przed skryptami wnętrza (23→26), bo te liczą się z przekrojów METAL.
- Skrypty wnętrza tną przekroje z przesunięciem 0,013 mm, bo nowa siatka ma wiersze wierzchołków dokładnie na okrągłych stacjach.
- Kadłub ma znów kolor farby (atrybut `PBM3C_Paint` przeniesiony ze starej siatki) i okrągłe otwory pod wieżyczkami grzbietową i ogonową.

## Wieżyczki i karabiny burtowe (M05.28)

- `tools/models/m05_28_wiezyczki_bron.py`: dziobowa kulista 250SH-1A, grzbietowa 250CH-1, ogonowa 250CH-2 (po 2× km .50 AN/M2,
  kołyska, celownik Mk 9, pancerz), burtowe 2× .50 na łożach przy włazach H03. Obiekty z `["bron"]=1` skrypt usuwa i tworzy od nowa.
- Narzędzie do gry robi z nich węzły `WIEZ_<G>_AZ` / `WIEZ_<G>_EL` (+ `SZYBY_…` dla kopuł) oraz `WLAZ_H03_L/P`; osie obrotu w `geometria.bron`.
- W grze siedzący strzelec celuje wzrokiem (mysz), wieżyczka goni wzrok z rozpędem do 1 rad/s (napęd: Sim/NapedWiezy.cs; burta 3 rad/s) w granicach:
  dziób az ±79°, el −33…+87°; grzbiet 360°, el −20…+80° (spoczynek az 180°); ogon az ±75°, el −45…+65°.
- Przełączniki wieżyczek (Alt): opis w KOKPIT_GRA.md, „Wieżyczki”.
- Burta: po usiądnięciu właz H03 odsuwa się do tyłu, karabin wychyla się dopiero przy otwartym włazie; po wstaniu karabin wraca, właz się zamyka.
- Na razie bez strzelania, kąty wieżyczek nie idą przez sieć, karabin burtowy może przechodzić przez ścianę przy obrocie.

## Widok z 3. osoby (V)

- `V` przełącza kamerę za samolotem: podąża za kursem i pochyleniem z lekkim opóźnieniem, przechylenie tylko w 30% (horyzont nie wiruje).
  Mysz rozgląda się wokół samolotu, kółko oddala (20–300 m), środkowy przycisk wraca za ogon. `C` dalej daje swobodną orbitę.
- W widokach z zewnątrz widać też własną postać (ogólne bryły: kombinezon, kamizelka, czapka; siedzi na stanowisku, stoi przy burcie).
- Flaga zrzutów `--kamera=3os`.
- Dziób kadłuba (M05.27): przekroje od s 0,035 co 1,5 cm, czapa tylko na czubku — bez zębów przy wardze wnęki wieżyczki dziobowej.

## Dziób kadłuba od nowa (M05.29)

- Stara bryła miała pod wieżyczką dziobową węższy „podbródek” ze schodkiem i guzami. `kp.dziob_z_wzorca`: pierścienie s < 1,9 m
  to przekrój ze stacji 1,9 skalowany po gładkich krzywych szerokości, stępki i wierzchu; przed 0,16 m zaokrąglony czubek (czapa eliptyczna).
- Farba kadłuba: czysta linia podziału góra Sea Blue / spód jasny (dopasowana do starego malowania na burtach, pas przejścia ~20 cm).
- Wnęka wieżyczki r 0,565 (kula wieżyczki 0,535); stara ramka FRAME_TURRET_BOW usuwana (zastępuje ją BALL_BOW), wykładzina gniazda przycięta.
- Dziób jest do 13 cm pełniejszy niż w starej bryle.

## Porządki: wnętrze w kadłubie, osłona kabiny (M05.30)

- `tools/models/m05_30_porzadki.py` (po m05_28): wierzchołki obiektów wnętrza (właściwość `wnetrze`) dosuwane 12 mm do środka poszycia
  (ściany wystające najpierw zagęszczane), pod osłoną kabiny 3 cm pod osłonę; brzeg otworu kabiny w METAL dociągnięty do ramy
  (było do 44 mm szczeliny); szyby osłony i okno bombardiera = `MAT_GLASS_TURRET` (przezroczyste jak kopuły).
- Test modelu: `blender -b --python tools/models/test_wnetrze_w_kadlubie.py -- model.blend` — nic z wnętrza poza poszyciem (3 mm),
  nic nie przebija osłony, szczelina pod osłoną ≤ 10 mm, szyby przezroczyste; kod wyjścia 1 przy błędzie. Przed M05.30: 13 obiektów i 44 mm.

## Zamknięcie kokpitu, stanowisko pilotów do przodu (M05.31)

- `tools/models/m05_31_zamkniecie_kokpitu.py` (po m05_30): stanowisko pilotów 25 cm do przodu (decyzja 2026-12-09, zdjęcie kabiny:
  za dużo miejsca między szybą a tablicą): fotele z pancerzem, kolumny, wolanty, pedały, pulpit, tablica, bryła paneli bocznych
  (dociśnięta do węższej burty), punkty `SEAT_`/`ST_` (oczy pilota st. 3,62 → 3,37); podest od st. 2,60. Kwadrant sufitowy zostaje.
- Nowe wnętrze (Interior Green): osłona pod przednią szybą od górnej krawędzi tablicy do dolnej ramy szyby, ścianki obok tablicy,
  grodź nad podestem z niskim przejściem do dziobu (na środku; położenie do potwierdzenia), belka nad kwadrantem, pas pod oknem,
  listwa przy podeście, obłożenie burty za panelami bocznymi. Test modelu przechodzi (0 wystających, nic nie przebija osłony).
- `m05_31_panel_v12.py` (panel GPT v1.1 → v1.2: lampka PED_18, kwadrant 9 cm niżej, bez TANGENT, tablica i pulpit 25 cm do przodu) i
  `m05_31_panele_boczne_v11.py` (panele boczne v1.0 → v1.1: rama wnęki 18 mm, teczki jak płótno, owal, 25 cm do przodu i dociśnięte
  do burty; 3. argument = .blend z poszyciem METAL). Oba GLB na razie tylko do podglądu, jeszcze nie w grze.
- Chodzenie (`NAV_WNETRZE`, liczone w `m05_31_zamkniecie_kokpitu.py`): podest od st. 2,60, pulpit jako przeszkoda 25 cm dalej,
  grodź nad podestem jako ściana (`COCKPIT_BHD_5_GORA`, h 2,62–2,955; otworem nie da się przejść), półszerokość pod osłoną na
  wysokości bioder liczona z poszycia (wcześniej 0 w otworach okien, z boku podestu nie dało się chodzić).
  **Fotele bez kolizji** (decyzja użytkownika 2026-12-09): z przeszkód znikają wszystkie fotele i stołki (`CHAIR_*`).
  W grze od M05.32 (klikalny kokpit, [KOKPIT_GRA.md](KOKPIT_GRA.md)).

## Ciężar sterów i ruch głowy (uwaga z testu we czwórkę, 2026-12-22)

- **Wolant, kolumna i pedały** (`Samolot.KrokWolantow`): masa na sprężynie (9 rad/s, tłumienie 0,55), 90 % wychylenia po ok. 0,24 s i 12 % przelotu.
  Porywy szarpią nimi seriami, tym mocniej, im szybciej i im większa turbulencja: pogodnie do ok. 7° obrotu wolantu, burza 15°, chmura burzowa 30°.
  To obraz i dźwięk linek. Sam ster nie ma tej zwłoki (z nią pilot testowy rozbujywał samolot i wodował przy 5,6 g zamiast poniżej 2,9 g),
  a z szarpnięcia dostaje 10 %.
- **Opór**: klawisz dochodzi do pełnej siły w 0,6 s przy małej prędkości i w ok. 1 s przy 150 kt; joystick (bez force feedbacku) idzie za ręką
  z szybkością 6 → 2,5 pełnego wychylenia na sekundę. Ograniczenie wychylenia przy dużej prędkości bez zmian (`Samolot.Wychylenie`).
- **Drżenie wolantu** (`Drgania.Wolant`, tylko obraz): silniki, rozruch, dno o fale, trzepotanie przed przeciągnięciem, zaparte ręce.
- **Piloci**: dłonie trzymają obręcz i idą za wolantem, tułów pracuje (`PostacModel.DlonNaWolancie`, `TulowPilota`). Wcześniej ręce wisiały w miejscu.
- **Głowa** (`Sim/GlowaZalogi.cs`): kamera z oczu na sprężystej szyi (11 rad/s, tłumienie 0,42), liczona z telemetrii w miejscu siedzenia:
  1 g to ok. 5 cm i 2°, spóźnienie za obrotem 0,1 s, 8 % przechyłu prostowane ku horyzontowi, najwyżej 7 cm i 4°. Przy km 25 %, stojąc 50 %,
  w celowniku bombowym 0. Suwak „Drgania kabiny” skaluje całość, „Komfort kamery” wyłącza ruch głowy i zostawia 35 % drgań.
- Wszystkie te wartości są dobrane na oko; brak danych o siłach na sterach PBM. Test: `dotnet run -c Release -- czucie`.

## Odcinek od rozruchu do wznoszenia (2026-12-23)

Punkt wyjścia: użytkownik wybrał „Ruch i odczucie lotu” jako to, co najbardziej psuje wrażenie. Przebieg w liczbach: `dotnet run -c Release -- przebieg`
(rozruch, kołowanie, rozbieg, wznoszenie co 2 s), test: `-- odczucie`. W grze: `--start=gotowy --rozbieg=kt` przewija rozbieg i prowadzi go pilot testowy.

- **Uderzenia o fale** (`Sim/UderzeniaDna.cs`): fizyka już wcześniej dawała na rozbiegu kilkanaście uderzeń po 1,2–2,3 g, ale huku nie było, a kabina drżała
  przypadkowym szumem 3 Hz, niezwiązanym z falami. Teraz jedno zdarzenie wywołuje huk (`UderzenieFali`), wstrząs kabiny i wskazówek (`Drgania`),
  bryzg (`BryzgiWody.Uderzenie`) i wodę na szybie. Liczone z telemetrii, więc klienci mają to samo.
- **Głośność silników w kabinie** (`DzwiekSilniki.GlosKabiny`): Godot obcina głośność źródła na +6 dB już po uwzględnieniu odległości, a pętle miały UnitSize 25
  przy silniku 5 m od pilota (+14 dB). Od ok. 45 % mocy w górę silniki grały więc stale tak samo głośno. Pomiar szyny w Godocie: przelot −6,3 dB, start −6,2 dB,
  czyli dodanie gazu nic nie zmieniało. Teraz start zostaje tak głośny jak był, a przelot jest ok. 5 dB cichszy, kołowanie ok. 3 dB. Na szynie „Samolot” jest ogranicznik (−1 dB).
- **Rozruch** (`Systemy.Kaszel`): po zaskoczeniu wypadają zapłony, zimny silnik wyrównuje do ok. 7 s, ciepły ok. 2,5 s. Ze sprawności w telemetrii idą też strzały, dym i dźwięk przerywania.
- **Drgania od silników** (`Drgania.Kabina`): przesuwają oczy względem kabiny (do ok. 1,5 mm), a nie obracają obrazu, więc tablica drży, a horyzont stoi.
  Falują w rytmie różnicy obrotów śmigieł, tej samej, która stroi dźwięk prawego silnika. Szorstko ok. 1150 obr/min.
- **Podrzuty w powietrzu** (`Wiatr.Podrzuty`): najszybsza składowa turbulencji miała ok. 0,4 Hz, więc kabina w locie stała nieruchomo. Doszły fale powietrza 25–47 m,
  łatami, także przechylające. Pogodnie 0,021 g RMS powyżej 0,7 Hz (było 0,012). Do 15 m nad wodą wyłączone: rozbieg i wodowanie bez zmian.
- **Szyba**: bryzg zalewa ją na garbie oporu (20–42 kt), potem mokną ją tylko uderzenia o fale, a po oderwaniu pęd powietrza osusza ją w niecałe 20 s (było ponad minutę).
  Woda spływa po szybie smugami (`film`). Droga kropel jest teraz sumowana (`droga_pod`, `droga_spad`); wcześniej liczyła się jako prędkość × czas,
  więc krople przeskakiwały przy każdej zmianie prędkości. W nocy film prawie nie odbija światła lamp kabiny (`dzien`).
- **Bryzg spod dziobu** (`BryzgiWody`): brał pierwszą ledwie mokrą stację kadłuba, więc jego siła była bliska zera. Teraz liczy się w miejscu,
  gdzie dno jest ok. 0,3 m pod wodą. Jest też gęstszy.
- Wszystkie siły, czasy i częstotliwości są dobrane na oko; nie ma danych o drganiach PBM.

## Woda: dryf, uderzenia, chlusty na szybach (2026-12-24)

- **Dryf.** Bez napędu samolot płynie z wiatrem: ok. 1 kt przy 12 kt, ok. 2,7 kt przy 28 kt, i sam ustawia się dziobem pod wiatr. Wcześniej stał
  (wzór na garb oporu dawał ok. 460 N „tarcia” przy v = 0, a tłumienie falowe hamowało powolną jazdę), a fala pchała go pod wiatr.
  Od 9 kt po wodzie opór kadłuba liczy się jak dawniej.
- **Fala niesie** (`Samolot.FalaNiesie`): do 12 kt kadłub zjeżdża ze zbocza fali i dostaje stały napór fal odbitych; do 30 kt to zanika.
- **Kotwica na starcie** (`ZakotwiczPrzedLotem`): każdy lot z wody zaczyna się na kotwicy. Wybiera ją gaz (5 kN ciągu jednego silnika) albo klawisz 4.
- **Prędkość po wodzie** (`Tel.PoWodzie`): dźwięk wody, drżenie i mokra szyba brały prędkość z wiatrem (IAS), więc w burzy na kotwicy gra
  zachowywała się jak przy kołowaniu 28 kt.
- **Uderzenia dna**: siła wstrząsu rośnie szybciej niż siła uderzenia (0,3 → 0,3; 1 → 1,6), mocne mają tępy huk i grzechot (nagranie `woda_huk_dna`).
  Fizyka uderzeń i próg pękania dna bez zmian.
- **Dziób w fali** (`Sim/NurekDziobu`, `Gra/GraWoda.cs`): poniżej 14 kt klaśnięcie o obło; szybciej, na garbie oporu i po uderzeniu dna chlust na szyby.
- **Chlust** (`shadery/szyby.gdshader`, uniform `chlust`): spieniony płat wbiega od dolnej ramy, rozrywa się w smugi i znika w ok. 2 s; wycieraczki go zbierają.
- **Zgadnięte:** siła i częstość chlustów, wzmocnienie wstrząsu, brzmienie obu nowych dźwięków, miękkość liny kotwicznej. Dryf ok. 9 % wiatru to
  wynik oporów, nie pomiar PBM.
- Testy: `woda_ruch`; tabela dryfu na żądanie: `woda_ruch_tabela`. Zrzuty: `chlust=wiek[,siła[,strona]]` w `--ujecia_walki`.

## Rzucanie załogą (2026-12-26)

Kto traci równowagę, leci zamiast od razu leżeć: szarpnięcie i przechył nadają mu prędkość (do 3,5 m/s), ciało obraca się, odbija od podłogi,
burt i mebli, turla się, a po ok. 1,2 s spokoju podnosi się na kolana i wstaje. Progi upadku i protokół sieci bez zmian; inni gracze widzą
ragdoll, który wstaje płynnie (0,7 s). Kod: `game/src/Sim/PostawaRzut.cs` (wszystkie liczby zgadnięte, na górze pliku), test `rzut`.
Stawy ragdolla mają ludzkie zakresy (`game/src/Sim/RagdollStawy.cs`, stopnie na oko): biodro −15…110 w przód, 38 na zewnątrz, 12 do środka; kolano 0…130;
bark −45…165 w przód, 95 na zewnątrz, 30 do środka; łokieć 0…140; szyja 40. Dotyczy też omdlałych. Tylko wygląd, każdy komputer liczy u siebie.
Zrzuty: `--rzut=gx,gz,czas --rzut_obok=x,h,s --poz=… --zrzut=katalog/x.png` z `--fixed-fps 20` (`GraRzutProba.cs`).
