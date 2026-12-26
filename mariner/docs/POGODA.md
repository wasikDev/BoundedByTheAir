# Pogoda i pora dnia

Kod: `game/src/Sim/Pogoda.cs` (dane, bez Godota), `game/src/Gra/SwiatPogoda.cs` (obraz), `game/src/Gra/DzwiekPogoda.cs`
(dźwięk), shadery `niebo`, `chmury`, `deszcz`, `ocean` (cienie chmur).

## Wybór
Menu główne: **Pora dnia** i **Pogoda** (zapamiętane w ustawieniach). Liczą się u hosta i w locie solo; klienci dostają
rodzaj pogody i ziarno w telemetrii (`Tel.Pogoda`, `Tel.PogodaZiarno`), zegar misji (`Tel.Zegar`) już tam był.
Flagi do zrzutów: `--pogoda=0..3` (−1 losowo), `--pora=HH:MM`.

## Układy (założenie gry, C — typowe dla Marshallów w styczniu)
| | pokrycie | podstawa | grubość kłębów | widzialność | wiatr | turbulencja | morze | deszcz (udział pola) |
|---|---|---|---|---|---|---|---|---|
| Pogodnie (pasat) | 24 % | 620 m | 900 m | 40 km | 070°/12 kt | 0,6 m/s | ×1,0 | — |
| Zachmurzenie | 55 % | 560 m | 1500 m | 28 km | 065°/16 kt | 0,9 | ×1,3 | 5 % |
| Szkwały | 45 % | 480 m | 3200 m | 18 km | 055°/20 kt | 1,2 | ×1,7 | 14 % |
| Burza | 86 % | 330 m | 8500 m | 9 km | 040°/28 kt | 1,4 | ×2,6 | 38 % + wyładowania |

Deszcz moczy przednią szybę (`SystemyPulpit`, `Mokro`): ulewa 0,35/s, jedna wycieraczka zbiera 0,25/s — w ulewie obie.
Chmura też moczy szyby: 0,2/s × gęstość chmury × IAS/140 kt, do 0,7 (w chmurze deszczowej do 1,0); powyżej 0 °C, niżej osiada
szron. Po wyjściu krople schodzą w ok. 5 s, jedna wycieraczka wystarcza. W chmurze shader dodaje kroplom ciemniejszą górę i obwódkę,
bo na jednolicie białym tle ich nie było widać. Wartości zgadnięte. Test: `szyba_chmura`.

Losowo: 40 % pogodnie, 30 % zachmurzenie, 20 % szkwały, 10 % burza.

## Jedno pole chmur dla wszystkiego
Kafelkowany szum 256 × 256 na 32 km, z ziarna, wyrównany do percentyla (próg = 1 − pokrycie). Dryfuje z wiatrem.
Z niego: chmura w obrazie (podstawa i wierzchołki), cień na wodzie i na samolocie, deszcz (najgęstsze miejsca),
„w chmurze” (mgła do ~60 m widzialności, szron/lód w `SystemyAwarieF` zamiast losowania chmur), prądy pionowe
(noszenie pod kłębem ~1 m/s, w ulewie w dół 2,5 m/s, w burzy 6 m/s, słabnie przy wodzie), mnożnik turbulencji do ×4.

## Pora dnia
Słońce z zegara misji: 9° N, deklinacja −21° (koniec stycznia), czas słoneczny. Wschód ~06:15, zachód ~17:55.
Księżyc przybywający (faza 0,62), ok. +15° deklinacji. Nocą jedno światło kierunkowe przechodzi na księżyc.
Niebo: gradient z wysokości słońca, łuna o zachodzie, gwiazdy, tarcza księżyca z fazą. Mapa odbić nieba przeliczana
tylko przy zmianie (≥ 0,3° słońca), więc koszt na klatkę to kilka uniformów.

## Misja i radio
Obserwacja wzrokowa okrętu: min(9 km, widzialność) × światło (noc z księżycem ~0,3, bez ~0,1). Depesza WEATHER:
`{WX}` (FAIR SCATTERED CUMULUS / BROKEN CLOUDS SHOWERS / SCATTERED SQUALLS / THUNDERSTORMS LOW CEILING), `{VIS}`.

## Czego nie ma (na później)
Echa deszczu na radarze, objętościowe
chmury.

## Poprawka: krople na szybie i wygląd burzy
- Krople deszczu rysuje teraz tylko shader szyb (SamolotWizual.UstawSzyby): dwie warstwy kropli, spływają w dół na postoju i pod wiatr w locie, wycieraczki przecierają przednią szybę, szron. Nakładka na cały ekran (PulpitEkran) jest wyłączona.
- Burza: pokrycie 97 %, podstawa 300 m, wierzchołki 6 km, deszcz 45 % pola. Słońce schowane, ciemne niskie chmury, wierzch niskiej warstwy szary, mgła i morze ciemniejsze z większą pianą, kurtyny deszczu z daleka (kurtyny.gdshader).

## Niebo z rozpraszania, chmury objętościowe, AgX (2026-12-20)

- **Niebo** (`shadery/niebo.gdshader`): pojedyncze rozpraszanie Rayleigha i Mie plus ozon, cień Ziemi, wysokość kamery.
  Błękit zenitu, jasne pasmo przy horyzoncie, łuna i zmierzch wynikają z położenia słońca, a nie z tabel kolorów.
  Atmosfera liczona w ćwierci rozdzielczości (`use_quarter_res_pass`), słońce, księżyc i gwiazdy w pełnej.
  Noc to nadal stałe kolory dna nieba (`KNocZenit`, `KNocHoryzont`) plus księżyc.
- **Te same wzory na CPU** (`src/Gra/RozpraszanieNieba.cs`), kilka razy na sekundę: kolor mgły (średni horyzont z 8 kierunków),
  światło nieba dla chmur, kolor i siła słońca po przejściu przez atmosferę. Światło kierunkowe o zachodzie jest
  pomarańczowe i słabe, bo tak wychodzi z atmosfery.
- **Chmury objętościowe** (`shadery/chmury.gdshader`): jeden prostokąt na cały ekran. Promień biegnie przez warstwę
  od podstawy do wierzchołków, do najbliższej bryły w buforze głębi. Kształt bierze się z tego samego pola pogody
  co fizyka, deszcz i cienie na wodzie: grubsze pole oznacza wyższą wieżę z płaską podstawą, a szum 3D wygryza kłęby.
  Światło to słońce przez chmurę (Beer, „puder”, rozpraszanie do przodu z limitem), niebo z góry i morze od dołu.
  Spody nad deszczem są ciemniejsze. Daleko chmury toną w mgle. Kroki w chmurze mają od 20 m
  przy kamerze do 160 m daleko (skala √(44/kroki) z jakości chmur, limit 3 × kroki). Poza chmurą długość kroku wynika
  z pola pogody: (próg − wartość) / największe nachylenie pola (0,0017/m), więc promień nie przeskakuje brzegu.
  Wejście w chmurę jest doszukiwane połowieniem, a gęstość liczona jako średnia z końców odcinka. Dawny start
  promienia losowany białym szumem i kroki 300–1800 m w oddali dawały białe kropki na krawędziach (także na prawdziwej karcie).
- **Wysokość obrazu**: wieże sięgają `Podstawa + Grubość` (min. 1,4 km, maks. 7 km). Fizyka i „w chmurze” zostają przy
  `WysWierzchow` (0,6 grubości).
- **AgX** zamiast Filmic. Ekspozycja 1,0 w dzień. Przy słabszym świetle rośnie, ale o mniej niż spada jasność nieba
  (adaptacja oka: (0,27/L)^0,55, maks. 3,5). Pełna pokrywa przyciemnia niebo, mgłę i chmury (1 − 0,75·zachm³),
  a w burzowej chmurze mgła jest ciemnoszara.
- **Poprawka**: układ kropli deszczu jest ukryty, kiedy nie pada. Zatrzymany `CPUParticles3D` zalewał na zrzutach
  (lavapipe) niebo czarno-białymi plamami w części kierunków. Działo się to już przed tą zmianą.
- Wartości dobrane na oko (C): Mie 2,0e-5 (wilgotne powietrze), natężenie słońca 24, wygaszanie w chmurze 0,014/m
  (realny cumulus ~0,05/m, ale przy tych krokach brzegi wychodziły ziarniste), ograniczenie fazy do przodu, 50 % szarości
  w świetle chmur przy niskim słońcu, adaptacja oka.

**Spody chmur (2026-12-22, chmury.gdshader).** Średni poziom zostaje przy `Pogoda.Podstawa` (fizyka „w chmurze” bez zmian), ale obraz
faluje: garby co ~500 m i strzępy co ~100 m (najniżej 60 m pod podstawą), cienkie brzegi do 60 m wyżej, środek spodu o 30 % ciemniejszy.
Amplitudy zgadnięte.

**Chmura w kadłubie (2026-12-22).** Mgła sceny liczy się od oka, a w chmurze widzialność spada do 60 m, więc wnętrze bielało (ok. 40 %
na 10 m). Z kabiny silnik dostaje najwyżej 0,001 1/m, resztę dokłada `chmury.gdshader` od 30 m, za własnym samolotem; od 30 m zaczynają się też
same chmury (test głębi). Z zewnątrz bez zmian. Zrzuty: `--start=chmura`.

## Szyby i deszcz od nowa (2026-12-24)
- `shadery/szyby.gdshader`: woda jest soczewką. Kropla odwraca obraz świata (panorama nieba z `Swiat`, morze, mgła), strugi
  ściekają w dół poniżej ok. 45 kt, a szybciej uciekają z opływem (przód i dach w górę, boki do tyłu). Dawne szare smugi usunięte.
- Wycieraczki: shader dostaje oś, długość pióra i zakres z modelu, więc woda znika dokładnie pod piórem (pióro w modelu ma 22 cm).
- `shadery/deszcz.gdshader`: jedna siatka 6000 kresek przywiązana do świata i niesiona wiatrem zamiast cząstek na procesorze.
- Jasny pas na horyzoncie w burzy: niebo pod pokrywą ma przyciemnienie i kolor mgły (mapa odbić bez zmian).
- Zgadnięte: wielkość i liczba kropel, prędkość strug (do 0,6 m/s, na postoju 5 cm/s), czas życia kropel, gęstość i jasność kresek.

## Podmuchy osobno na każde skrzydło i błyskawice (2026-12-24)
- `Wiatr.Poryw`: pole pionowych podmuchów (wiry ok. 300, 130 i 55 m) liczone w miejscu każdego pasa skrzydła i ogona, a statecznik pionowy dostaje podmuch z boku.
  Wcześniej różnicę między skrzydłami dawała tylko słaba fala z `Podrzuty` (0,02 g), więc w burzy przechył dochodził do 2,6°.
- Lot 4 min w burzy, 130 kt, pilot testowy trzyma skrzydła poziomo (`burza_tabela`):

| | przed | po |
|---|---|---|
| 200 m, pod chmurami: największy przechył | 2,6° | 6,3° |
| 900 m, w chmurze: największy przechył | 1,7° | 18,7° |
| 900 m, przeciążenie | 0,56…1,44 g | 0,41…1,55 g |

- Pogodny lot poza chmurami bez zmian; szkwały ×0,5, chmury pasatowe ×0,35 (`Pogoda.Podmuchy`). Poniżej 100 m nad wodą podmuchy słabną, a od 15 m w dół ich nie ma.
- Skrzydło wytrzymuje chmurę burzową przy 130 kt (56 000 lb) i 165 kt (50 000 lb), a przy 190 kt lekko się pogięło: w burzy zwolnić.
- Odstępstwo od fizyki: część podmuchu wspólna dla całego samolotu jest o połowę słabsza (`Samolot.PorywWspolny`), różnice zostają całe.
- Załoga: próg upadku od szarpnięcia 0,78 → 1,1 (`PostawaZalogi.SzarpUpadek`), dotyczy też wody. W burzy zatacza się częściej, a przewraca z tyłu ok. 25 razy na 2 min (było 18).
- Błyskawica rozjaśnia mgłę sceny, dalekie chmury i kurtyny deszczu jednakowo. Wcześniej biała robiła się tylko mgła sceny, więc morze błyskało jasnym pasem pod czarnym niebem.
- Zgadnięte: siła i rozmiary wirów, mnożniki szkwałów i chmur pasatowych, osłabienie wspólnej części, próg upadku, jasność mgły przy błysku.
- Testy: `burza`; liczby na żądanie: `burza_tabela`.

## Pioruny i głośność burzy (2026-12-24)

- Wyładowanie średnio co 8 s (`Pogoda.Blysk`), 0,6–14,6 km od gracza, w dowolnym kierunku: 60 % do wody, 25 % pełznie pod chmurą, 15 % świeci tylko w chmurze. Miejsce i kształt liczą się z czasu i ziarna pogody, bez ruchu w sieci. Pioruny nie uszkadzają samolotu.
- `Gra/Pioruny.cs` + `shadery/piorun.gdshader`: kanał z odgałęzieniami; `chmury.gdshader` rozświetla chmurę wokół niego. Rozjaśnienie całej sceny jest trzy razy słabsze niż przedtem (w nocy jeszcze słabsze), bo bieliło obraz i pioruna nie było widać.
- Grzmot przychodzi z opóźnieniem 343 m/s: trzask do 1,8 km, łoskot do 6,5 km, dalej dudnienie. Deszcz o kadłub i wichura (od 16 kt wiatru) są wyraźnie słyszalne przy silnikach w przelocie.
- Zgadnięte: częstość, odległości i proporcje rodzajów, grubość i jasność kanału, zasięg światła w chmurze, głośności (z pomiaru plików, bez odsłuchu w grze).
- Zrzut: `piorun=m,stopnie[,typ[,nr]]` w `--ujecia_walki` (z `--pogoda=3`).

## Front: pogoda zmienia się w locie po kolei (2026-12-26)

Nowy układ przychodzi jako linia w świecie (`Pogoda.Linia`, szerokość przejścia 9 km). Przed linią jest stara pogoda, za nią nowa, więc ciemną
ścianę chmur widać z daleka, zanim do nas dojdzie. Fizyka, deszcz, widzialność i obraz liczą to tym samym wzorem (`Pogoda.Udzial`,
`shadery/front.gdshaderinc`). Wcześniej obraz chmur w czasie zmiany w ogóle się nie zmieniał: próg pokrycia szedł do shaderów tylko na starcie lotu.

| Czas od początku zmiany (samolot lecący w poprzek) | Co się dzieje |
|---|---|
| 0–5 min | wiatr rośnie i skręca, potem rośnie fala; nad nami jeszcze pogodnie; meldunek o wietrze |
| ok. 5 min | ciemne chmury na horyzoncie, ok. 13 Mm; meldunek z namiarem i głos wieży |
| 5–10 min | ściana rośnie, w burzy widać błyski w chmurach i słychać dudnienie |
| ok. 10 min | wejście: deszcz, turbulencja, słaba widzialność |
| 15 min | nowy układ wszędzie |
| 8–14 min później (tylko po burzy) | od nawietrznej przejaśnia się do zachmurzenia, 9 min; wiatr słabnie na końcu |

- Front idzie od strony, z której wieje wiatr nowego układu. Kto leci mu naprzeciw, wchodzi w niego wcześniej; uciekającego i tak dogoni.
- Z pogodnego nieba może teraz przyjść od razu burza (35 %), szkwały (35 %) albo zachmurzenie (30 %).
- W sieci dochodzi jedna liczba: `Tel.PogodaFront` (położenie linii). Wszyscy gracze muszą mieć tę samą wersję gry.
- Zgadnięte: wszystkie czasy i odległości, szerokość frontu, przyciemnienie dymki przed burzą (do 0,35), kształt wież, zasięg światła błysków, szanse.
- Wygląd burzy z daleka (`burza()` w `chmury.gdshader`): osobne wieże różnej wysokości z kłębami, kowadło nad najwyższymi, jasne szczyty i ciemny spód. Bliżej niż 3–12 km przechodzi w zwykły wzór chmur. Dawny wzór dawał równą szarą ścianę.
- Światło gaśnie przed deszczem: od 16 km przed czołem niebo, słońce i chmury przy samolocie szarzeją (`ZachmSwiatla` w `SwiatPogoda.cs`), a woda i chmury do 9 km przed czołem ciemnieją (`cien_przed_frontem`).
- Zgadnięte w wyglądzie: rozmiary wież i kłębów, 16 i 9 km, 75 % pokrywy przed czołem, chłodny odcień światła. Wzorem były opisy (NASA GLOBE, FAA AC 00-6A), bez porównania ze zdjęciami.
- Koszt chmur: gdy front idzie, przebieg promienia ma limit 5 zamiast 3 × kroki, a daleka burza dwie próbki cienia więcej. W samym shaderze na procesorze najwyżej ok. 2 × dłużej, na karcie niezmierzone.
- Widmo krótkich fal liczy się w tle co 0,4 kt wiatru, żeby zmiana pogody nie przycinała gry.
- Test: `pogoda_zmiana`. Próby: `--zmiana_pogody=s` (początek zmiany); zrzut: `front=cel,postęp` w `--ujecia_walki`.
