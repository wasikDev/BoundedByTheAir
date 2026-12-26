# Baza na lądzie (Darrit, atol Majuro)

Pierwszy wycinek: odprawa w baraku, spacer na molo, motorówka do samolotu. W menu „Początek:” wybiera się odprawę w bazie
albo start od razu w samolocie (zapamiętywane, `start_w_bazie`). Flaga: `--solo --baza`.

## Przebieg
1. Gracz stoi w baraku odpraw twarzą do mapy. Po 2,5 s oficer zaczyna mówić (napisy). **E** = następne zdanie, wyjście z baraku kończy słuchanie, ponowne E w baraku = od początku.
2. Mapa na ścianie i tablica pokazują prawdziwe dane misji: sektor, odległość, IFF, częstotliwości, pogodę.
3. WASD chodzi, Shift biegnie (tylko na lądzie). Ścieżką z koralu na molo, schodami na pomost.
4. **E** przy motorówce: ściemnienie i gracz stoi przy włazie burtowym. Stanowisko wybrane w menu zajmuje dopiero wtedy.

Każdy gracz robi to sam, inni widzą go na lądzie zwykłą pozą z POZA_SAMOLOTEM.md (bez nowych poleceń sieciowych). Kto dołącza
do trwającego lotu, trafia od razu na pokład.

## Kod i model
| Plik | Co robi |
|---|---|
| `src/Sim/BazaLadowa.cs` | podłogi, drogi, ściany, krawędzie; bez Godota |
| `src/Sim/Odprawa.cs` | treść odprawy i tablicy z danych misji |
| `src/Gra/BazaWizual.cs` | model, materiały, mapa, lampy, ludzie, motorówka na fali |
| `src/Gra/TrawaBazy.cs`, `shadery/trawa.gdshader` | kępki trawy do 34 m od kamery; plamy piachu wspólne z gruntem (`shadery/grunt.gdshaderinc`); gęstość wg ustawienia cząstek |
| `src/Gra/FlotaWizual.cs` | cztery niszczyciele na kotwicy i pięć PBM-ów na bojach (dziobem do wiatru, na fali); najbliższy molu to samolot załogi, znika po wejściu do motorówki |
| `tools/models/flota/*.py` | `pbm_boja.py` (z PBM3D_gra.glb, bez wnętrza, 53 tys. trójkątów; po zmianie modelu samolotu puścić ponownie) i `niszczyciel.py` (Fletcher, 2 malowania) |
| `src/Gra/GraBaza.cs` | przebieg, podpowiedzi, napisy |
| `tools/models/baza/*.py` | tekstury, nadruki i `BAZA.glb` (`python3 tekstury.py; python3 druki.py; python3 plakaty.py; python3 baza.py`, bpy 5.3) |

Wymiary w `BazaLadowa.cs` są przepisane z `baza.py`: po zmianie modelu poprawić oba. Alfa koloru wierzchołka = światło nieba
policzone w `baza.py`. Test: `dotnet run -- baza`. Zrzuty: `--baza_ujecia=x,y,z,kurs,pochylenie,zdanie;…` z `--zrzut=plik.png`.

## Źródła
- *Building the Navy's Bases in World War II*, rozdz. XXVII (Majuro): japońskie drewniane molo ok. 400 stóp i pochylnia dla wodnosamolotów na Darrit, budynek szkieletowy między nimi jako biuro kapitana portu, Quonsety, namioty, drogi z koralu.
- Quonset 20 × 48 stóp: czoła ze sklejki, drewniana podłoga, wykładzina z płyty prasowanej, okap 4 stopy.

## Zgadnięte
Rozmieszczenie budynków, wygląd biura i motorówki, meble, okna boczne baraku, kolory, lampy na molo i ścieżce, drogowskaz,
treść i tempo odprawy, postać oficera i załogi na ławkach, trawa (gatunek, gęstość, wysokość), łazik i jego miejsce (proporcje Willysa MB: 3,33 × 1,57 m), ludzie na zewnątrz, plakaty (własne rysunki), kamizelki na kołkach, prędkość chodu 1,4 m/s i biegu 3,2 m/s, jasność wnętrza,
liczba i miejsca okrętów i samolotów w lagunie, szczegóły i odcienie niszczycieli (wymiary: 114,8 × 12,1 m; bez numerów burtowych), boje.

## Nie ma jeszcze
Prawdziwego rejsu motorówką, głosu oficera, osobnych odgłosów kroków, siadania na ławce, powrotu do bazy po misji,
wchodzenia do biura i pozostałych baraków, zderzeń samolotu z okrętami i PBM-ami w lagunie (prawdziwy samolot gracza czeka ok. 3 km dalej, w punkcie startu).
