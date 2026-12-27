# Baza na lądzie (Darrit, atol Majuro)

Pierwszy wycinek: odprawa w baraku, spacer na molo, motorówka do samolotu. W menu „Początek:” wybiera się odprawę w bazie
albo start od razu w samolocie (zapamiętywane, `start_w_bazie`). Flaga: `--solo --baza`.

## Przebieg
1. Gracz stoi w baraku odpraw twarzą do mapy. Po 2,5 s oficer zaczyna mówić: głos po angielsku, napisy po polsku. **E** = następne zdanie, wyjście z baraku kończy słuchanie, ponowne E w baraku = od początku.
2. Mapa na ścianie i tablica pokazują prawdziwe dane misji: sektor, odległość, IFF, częstotliwości, pogodę.
3. WASD chodzi, Shift biegnie (tylko na lądzie). Ścieżką z koralu na molo, schodami na pomost.
4. **E** przy motorówce: gracz staje obok sternika i płynie ok. 3–4 min (2,1 km) wzdłuż mola, między PBM-ami na bojach, przy burtach dwóch niszczycieli, do prawdziwego samolotu. Mysz = rozglądanie, **przytrzymane E** = pominięcie rejsu.
5. Łódź staje przy lewym włazie burtowym, **E** = wejście na pokład. Stanowisko wybrane w menu zajmuje dopiero wtedy. Łódź odpływa w stronę mola.

Gdy misja zaczyna się w bazie, samolot stoi na kotwicy w lagunie za okrętami (`Laguna.Samolot`, ok. 1,7 km od mola, 670 m od tendera), a nie w punkcie zerowym. Start „od razu w samolocie” jest jak dawniej w punkcie zerowym. W grze sieciowej o miejscu decyduje wybór hosta; gdy samolot jest dalej niż 4,5 km albo już się rusza, przy łodzi zostaje krótkie ściemnienie.

Każdy gracz robi to sam, inni widzą go na lądzie zwykłą pozą z POZA_SAMOLOTEM.md (bez nowych poleceń sieciowych). Każdy płynie własną łodzią; kto stoi na głębokiej wodzie, dostaje na ekranach innych łódź pod nogi. Łódź czeka, gdy tuż przed nią jest cudza. Kto dołącza
do trwającego lotu, trafia od razu na pokład.

## Koniec misji
1. Po zakotwiczeniu przy tenderze misja się kończy. Po 4 s od strony bazy podpływa motorówka i staje przy lewym włazie burtowym za skrzydłem. Tak samo przy starcie „od razu w samolocie”.
2. **E** przy tym włazie = zejście do łodzi i rejs tą samą drogą do mola (zwykle 3–6 min, zależnie od miejsca zakotwiczenia; **przytrzymane E** pomija). **E** = wysiadka na pomost.
3. W baraku oficer omawia lot: wynik zadania, straty, wodowanie, uwaga do najsłabszego stanowiska, ocena całości. Na tablicy jest skrót. Po ostatnim zdaniu otwiera się raport (`OMOWIENIE_PO_MISJI.md`); klawisz **O** pokazuje go w każdej chwili.
4. **E** w baraku po omówieniu = następny lot (w sieci tylko gospodarz): nowy rozkaz, samolot na kotwicy w lagunie, oficer zaczyna nową odprawę. **F2** z fotela pilota działa jak dawniej, bez powrotu do bazy; kto jest wtedy na lądzie, zostaje na lądzie.

| Zakończenie | Co się dzieje |
|---|---|
| Wodowanie awaryjne, URATOWANI | po 7 s Dumbo przenosi gracza na molo, także z fotela, wody i pontonu |
| ZATONĘLI, NIEODNALEZIENI | raport od razu na ekranie, bez powrotu |
| Gracz zabity albo nieprzytomny | raport od razu na ekranie; reszta załogi wraca do bazy i słyszy o stratach |
| Samolot dalej niż 4,5 km od mola albo brak wolnej drogi | ściemnienie zamiast rejsu |

Każdy gracz płynie sam, oficer mówi do każdego osobno, z tego samego raportu. Raport w sieci ma teraz stan ran załogi i wynik wodowania awaryjnego (`RaportMisji.Wersja` 4, `Siec.Protokol` 16).

## Wnętrza, siadanie, kroki (od 2026-12-27)
Zasada: działa się tam, gdzie się stoi, jedyna czynność to siadanie. Każdy budynek pokazuje prawdziwy stan gry, więc jest po co wejść.

| Budynek | Co w nim jest |
|---|---|
| Biuro kapitana portu (44; 32) | mapa kotwicowiska: okręty, PBM-y, nasz samolot i droga motorówki; tablica ruchu w porcie z kursem startu; ławki na werandzie z widokiem na lagunę |
| Barak załogi (106; 60) | lista stanowisk (gracze, boty, wolne) i dziennik własnych lotów (`user://dziennik_lotow.json`, wpis po każdym raporcie końcowym) |
| Mesa (106; −10) | tablica wyników: suma z dziennika lotów; stoły, wydawka, kuchnia polowa |
| Barak meteo (106; −22) | mapa pogody z frontem, gdy idzie zmiana, i prognoza wiatru godzina po godzinie. Kto stoi przy tablicy wiatrów 2 s, ten przepisuje świeżą prognozę na kartkę nawigatora, jeśli jego jest starsza niż 30 min |
| Spadochroniarnia (106; −34) | czasza na stole, spadochrony, tratwa; tablica, jak opuścić samolot, z klawiszami domyślnymi |

- **F** przy ławce, krześle albo koi siada, **F** albo WASD wstaje w miejscu, z którego się usiadło. Miejsca z ludźmi z bazy i zajęte przez graczy są pomijane; gdy dwóch usiądzie naraz, zostaje ten z niższym numerem gracza. Odprawy i omówienia można słuchać na siedząco.
- Kroki: koral, deski, beton, trawa i woda mają osobne nagrania; w biegu dłuższy i głośniejszy krok. Kroki innych graczy słychać z ich miejsca.
- Sieć: postawa 18 (Obnizenie = numer miejsca), polecenie `PolKartka`, `Siec.Protokol` 18.
- Hangar zostaje zamknięty.

## Kod i model
| Plik | Co robi |
|---|---|
| `src/Sim/BazaLadowa.cs` | podłogi, drogi, ściany, krawędzie; bez Godota |
| `src/Sim/Rejs.cs` | miejsca okrętów i PBM-ów (`Laguna`), droga łodzi omijająca kadłuby przy każdym wietrze, prędkość, dobicie do kołyszącego się na kotwicy samolotu |
| `src/Gra/GlosOficera.cs` | głos oficera z miejsca, w którym stoi; zdania z kawałków `assets/audio/glosy/oficer` wybiera `Sim/Odprawa.cs` (cięcie `tools/audio/tnij_glosy.py`). Nowe zdanie, odległość z rozkazu albo atol = dograć kawałek; bez niego zostaje sam napis (pilnuje test `baza`) |
| `src/Gra/GraRejs.cs` | łódź na fali, kamera, ślad na wodzie, silnik, łodzie innych graczy, podpowiedzi |
| `src/Gra/GraPowrot.cs` | koniec misji: łódź po załogę, ratunek Dumbo, wysiadka, następny lot |
| `src/Sim/OmowienieOficera.cs` | co oficer mówi po locie i skrót na tablicy; nagrania `om_*.ogg` |
| `src/Sim/Odprawa.cs` | treść odprawy i tablicy z danych misji |
| `src/Gra/BazaWizual.cs` | model, materiały, mapa, lampy, ludzie, motorówka na fali |
| `src/Gra/TrawaBazy.cs`, `shadery/trawa.gdshader` | kępki trawy do 34 m od kamery; plamy piachu wspólne z gruntem (`shadery/grunt.gdshaderinc`); gęstość wg ustawienia cząstek |
| `src/Gra/FlotaWizual.cs` | cztery niszczyciele na kotwicy i pięć PBM-ów na bojach (dziobem do wiatru, na fali) |
| `tools/models/flota/*.py` | `pbm_boja.py` (z PBM3D_gra.glb, bez wnętrza, 53 tys. trójkątów; po zmianie modelu samolotu puścić ponownie) i `niszczyciel.py` (Fletcher, 2 malowania) |
| `src/Sim/BazaWnetrza.cs` | plik generowany przez `baza.py`: przeszkody, miejsca do siedzenia, lampy i ludzie we wnętrzach |
| `src/Gra/GraWnetrza.cs`, `src/Gra/BazaEkrany.cs` | siadanie, kroki, dziennik lotów; rysunki tablic (rysują się tylko z bliska i po zmianie) |
| `tools/models/baza/wnetrza.py`, `czesci.py`, `druki2.py` | wnętrza baraków i biura, wspólne części, druki i etykiety; zacienienie zakamarków w `siatka.zakamarki` |
| `src/Gra/GraBaza.cs` | przebieg, podpowiedzi, napisy |
| `tools/models/baza/*.py` | tekstury, nadruki i `BAZA.glb` (`python3 tekstury.py; python3 druki.py; python3 druki2.py; python3 plakaty.py; python3 baza.py`, bpy 5.3) |

Wymiary w `BazaLadowa.cs` są przepisane z `baza.py`: po zmianie modelu poprawić oba (wnętrza przepisują się same). Próba siadania i kartki wiatru bez okna: `--baza_siad=x,z` z `--solo`, `--host` albo `--polacz=`; siódma liczba w `--baza_ujecia` sadza człowieka na miejscu o tym numerze. Alfa koloru wierzchołka = światło nieba
policzone w `baza.py`. Test: `dotnet run -- baza`. Zrzuty: `--baza_ujecia=x,y,z,kurs,pochylenie,zdanie;…` z `--zrzut=plik.png`. Rejs: `--rejs_ujecia=metr,odchylenie,pochylenie;…` (ujemny metr = tyle do końca) i próba całej drogi bez okna `--headless --time-scale 6 -- --solo --rejs_proba`. Droga powrotna: `--rejs_powrot` do ujęć, `--baza_po_locie --koniec_misji=0.2` do zrzutów omówienia w baraku, cały koniec misji `--headless --time-scale 6 -- --solo --powrot_proba` (albo `=dumbo`).

## Źródła
- *Building the Navy's Bases in World War II*, rozdz. XXVII (Majuro): japońskie drewniane molo ok. 400 stóp i pochylnia dla wodnosamolotów na Darrit, budynek szkieletowy między nimi jako biuro kapitana portu, Quonsety, namioty, drogi z koralu.
- Quonset 20 × 48 stóp: czoła ze sklejki, drewniana podłoga, wykładzina z płyty prasowanej, okap 4 stopy.

## Zgadnięte
Rozmieszczenie budynków, wygląd biura i motorówki, meble, okna boczne baraku, kolory, lampy na molo i ścieżce, drogowskaz,
treść i tempo odprawy, postać oficera i załogi na ławkach, trawa (gatunek, gęstość, wysokość), łazik i jego miejsce (proporcje Willysa MB: 3,33 × 1,57 m), ludzie na zewnątrz, plakaty (własne rysunki), kamizelki na kołkach, prędkość chodu 1,4 m/s i biegu 3,2 m/s, jasność wnętrza,
liczba i miejsca okrętów i samolotów w lagunie, szczegóły i odcienie niszczycieli (wymiary: 114,8 × 12,1 m; bez numerów burtowych), boje,
miejsce kotwiczenia samolotu załogi, prędkość motorówki (23 kt), jej przechyły, skąd i po jakim czasie podpływa po misji (260 m, 4 s), czas do ratunku (7 s), wagi oceny lotu, treść omówienia, ślad na wodzie, lampka przy kompasie, głośność silnika.

Wnętrza: przeznaczenie czterech baraków, układ i wyposażenie, imiona ludzi, barwy, natężenie lamp i słabe światło odbite od podłogi, izobary na mapie pogody (rysunek, nie obliczenie), wartości w tabeli pływów, jadłospis;
głośność i rytm kroków (0,7 m w chodzie, 1,05 m w biegu), zasięg siadania 1,1 m, czas siadania 0,45 s, próg 30 min dla kartki wiatru.

## Nie ma jeszcze
Wnętrza hangaru, zderzeń samolotu z okrętami i PBM-ami w lagunie.
