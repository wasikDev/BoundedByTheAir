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

## Kod i model
| Plik | Co robi |
|---|---|
| `src/Sim/BazaLadowa.cs` | podłogi, drogi, ściany, krawędzie; bez Godota |
| `src/Sim/Rejs.cs` | miejsca okrętów i PBM-ów (`Laguna`), droga łodzi omijająca kadłuby przy każdym wietrze, prędkość, dobicie do kołyszącego się na kotwicy samolotu |
| `src/Gra/GlosOficera.cs` | głos oficera z miejsca, w którym stoi; zdania z kawałków `assets/audio/glosy/oficer` wybiera `Sim/Odprawa.cs` (cięcie `tools/audio/tnij_glosy.py`). Nowe zdanie, odległość z rozkazu albo atol = dograć kawałek; bez niego zostaje sam napis (pilnuje test `baza`) |
| `src/Gra/GraRejs.cs` | łódź na fali, kamera, ślad na wodzie, silnik, łodzie innych graczy, podpowiedzi |
| `src/Sim/Odprawa.cs` | treść odprawy i tablicy z danych misji |
| `src/Gra/BazaWizual.cs` | model, materiały, mapa, lampy, ludzie, motorówka na fali |
| `src/Gra/TrawaBazy.cs`, `shadery/trawa.gdshader` | kępki trawy do 34 m od kamery; plamy piachu wspólne z gruntem (`shadery/grunt.gdshaderinc`); gęstość wg ustawienia cząstek |
| `src/Gra/FlotaWizual.cs` | cztery niszczyciele na kotwicy i pięć PBM-ów na bojach (dziobem do wiatru, na fali) |
| `tools/models/flota/*.py` | `pbm_boja.py` (z PBM3D_gra.glb, bez wnętrza, 53 tys. trójkątów; po zmianie modelu samolotu puścić ponownie) i `niszczyciel.py` (Fletcher, 2 malowania) |
| `src/Gra/GraBaza.cs` | przebieg, podpowiedzi, napisy |
| `tools/models/baza/*.py` | tekstury, nadruki i `BAZA.glb` (`python3 tekstury.py; python3 druki.py; python3 plakaty.py; python3 baza.py`, bpy 5.3) |

Wymiary w `BazaLadowa.cs` są przepisane z `baza.py`: po zmianie modelu poprawić oba. Alfa koloru wierzchołka = światło nieba
policzone w `baza.py`. Test: `dotnet run -- baza`. Zrzuty: `--baza_ujecia=x,y,z,kurs,pochylenie,zdanie;…` z `--zrzut=plik.png`. Rejs: `--rejs_ujecia=metr,odchylenie,pochylenie;…` (ujemny metr = tyle do końca) i próba całej drogi bez okna `--headless --time-scale 6 -- --solo --rejs_proba`.

## Źródła
- *Building the Navy's Bases in World War II*, rozdz. XXVII (Majuro): japońskie drewniane molo ok. 400 stóp i pochylnia dla wodnosamolotów na Darrit, budynek szkieletowy między nimi jako biuro kapitana portu, Quonsety, namioty, drogi z koralu.
- Quonset 20 × 48 stóp: czoła ze sklejki, drewniana podłoga, wykładzina z płyty prasowanej, okap 4 stopy.

## Zgadnięte
Rozmieszczenie budynków, wygląd biura i motorówki, meble, okna boczne baraku, kolory, lampy na molo i ścieżce, drogowskaz,
treść i tempo odprawy, postać oficera i załogi na ławkach, trawa (gatunek, gęstość, wysokość), łazik i jego miejsce (proporcje Willysa MB: 3,33 × 1,57 m), ludzie na zewnątrz, plakaty (własne rysunki), kamizelki na kołkach, prędkość chodu 1,4 m/s i biegu 3,2 m/s, jasność wnętrza,
liczba i miejsca okrętów i samolotów w lagunie, szczegóły i odcienie niszczycieli (wymiary: 114,8 × 12,1 m; bez numerów burtowych), boje,
miejsce kotwiczenia samolotu załogi, prędkość motorówki (23 kt), jej przechyły, ślad na wodzie, lampka przy kompasie, głośność silnika.

## Nie ma jeszcze
Osobnych odgłosów kroków, siadania na ławce, powrotu do bazy po misji,
wchodzenia do biura i pozostałych baraków, zderzeń samolotu z okrętami i PBM-ami w lagunie.
