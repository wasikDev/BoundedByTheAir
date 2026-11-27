# Dźwięk — B-17F

Stan: etap A1 (2026-11-25). Wszystkie dźwięki są **syntezowane w projekcie**
(`tools/gen_audio.py`) z modeli fizycznych źródeł, bez nagrań z zewnątrz,
więc są własnym utworem projektu (licencja CC0, brak atrybucji do
dopełnienia). Generator jest deterministyczny: ten sam skrypt daje te same
pliki.

```
python3 tools/gen_audio.py                 # wszystko -> assets/audio/*.ogg + nodes/audio/audio_manifest.gd
python3 tools/gen_audio.py engine gun      # wybrane grupy
python3 tools/gen_audio.py --wav /tmp/wav  # dodatkowo WAV do odsłuchu
```

Wymaga `numpy`, `scipy`, `ffmpeg` (libvorbis). Pętle mają całkowitą liczbę
okresów wszystkich składowych i są filtrowane cyklicznie, więc sklejenie
jest bezszwowe.

## Paczka zewnętrzna: `assets/audio/gpt_b17f` (2026-11-26)

50 WAV (48 kHz, 16 bit) z paczki `B17F_Dzwieki_Godot.zip`, którą
użytkownik wygenerował w ChatGPT i przekazał do projektu. Dźwięki są
syntetyczne (opis w `assets/audio/gpt_b17f/README.md`, lista w
`manifest.csv.txt`), bez nagrań osób trzecich. Generator wpisuje je do
manifestu jako `ext_<nazwa>[_N]` (`EXT_NAMES` w `tools/gen_audio.py`), a
`AudioBank.pick()` / `pick_one()` wybiera je zamiast własnej syntezy, gdy
są; bez katalogu gra wraca do dźwięków własnych.

| Z paczki | Zastępuje / gdzie |
|---|---|
| hebel, przycisk, puszczenie | przełączniki; wciśnięcie i zwolnienie przycisku osobno |
| pokretlo (3 zapadki) | obrót o ≥2 pozycje naraz (pojedyncza zapadka: własna) |
| dzwignia | jednorazowy przesuw dźwigni zamiast pętli tarcia |
| krok | kroki po podłodze (kładka komory: własne) |
| fotel | siadanie i wstawanie załogi |
| zatrzask | drzwi komory ruszające z położenia krańcowego |
| blacha | co drugie trzeszczenie konstrukcji |
| styk, szum | interkom: styk przy zajęciu/opuszczeniu stanowiska, szum toru, gdy gracz siedzi |
| gorna/dolna start, pętla, stop | silnik wieżyczek (zamiast `turret_motor`), przenikanie ~40 ms |
| oplyw_powietrza | wiatr w kabinie (`wind_cabin`) |
| silniki_kabina | stały pomruk wnętrza pod warstwami silników (głośność z liczby pracujących, wysokość = średnie obroty / 2100) |
| drzenie_poszycia | drżenie paneli: z prędkości i szarpnięć przeciążenia |

### Paczka 2: `assets/audio/gpt_b17f_02` (2026-11-26)

73 WAV (`B17F_Audio_02_Flak_Wiatr_Uszkodzenia.zip`, ten sam sposób
powstania co paczka 1; opis w `gpt_b17f_02/README.md`). Klucze
`EXT_NAMES` mogą mieć folder (`flak/zewn_bliski`), bo nazwy się powtarzają.

| Z paczki | Zastępuje / gdzie |
|---|---|
| flak zewn_/kabina_ bliski | flak < 70 m; numer losowany przy wybuchu, wersja wg słuchacza w chwili dojścia huku (kabina: magistrala Cabin, bez filtra Interior) |
| flak zewn_/kabina_ daleki | flak średni i daleki (głośność ×1,6, bo pliki są cichsze) |
| seria_odpryskow | odłamki bębniące o poszycie przed hukiem (`shrapnel`) |
| luzny_przedmiot | po wstrząsie poszycia (50%) |
| lekki_ping, ciezki_lomot | `hit_light`, `hit_heavy` (średnie `hit` własne) |
| rozdarcie_blachy, pekanie_nitow, zgiecie_panelu | dodatkowo przy trafieniach > 0,6 (rozdarcie/nity) i > 0,3 (35%: gięcie/nity) |
| wiatr_przez_wyrwe, trzepot_blachy | wyrwa w kadłubie po trafieniu > 0,3: przepływ w miejscu trafienia, narasta 1,5 s, trzepot przy dużej; najwyżej 3 (`AircraftAudio.add_breach`) |
| gwizd_szczeliny | świst dziur (`hole_whistle`) |
| oplyw_spokojny, zawierucha | wiatr z zewnątrz (`wind_ext`) + wichura od ~0,8 prędkości odniesienia i w turbulencji |
| podmuch | pojedyncze podmuchy w oknach strzelców i włazie co 6–18 s i przy szarpnięciu |
| silnik nierowna_praca, przerywanie, dogasanie | chory silnik wg nasilenia przerw (paliwo, stan silnika), pary zewn./kabina od tej samej pozycji, przenikanie 0,3 s |
| kaszel | 70% wypadnięć zapłonu (reszta: własne strzały w kolektorze) |
| zgasniecie | zgaśnięcie w locie powyżej 400 obr/min (zamiast strzału) |

### Paczka 3: `assets/audio/gpt_r83` (2026-11-27)

Część audio z `B17F_R83_Zaloga_Audio_Fw190.zip` (21 WAV, 24 bit stereo,
syntetyczne, od użytkownika z ChatGPT). Strzały są w paczce seriami
(~0,6–1 s), a gra gra dźwięk co pocisk, więc `tools/slice_bursts.py`
tnie serie na pojedyncze strzały (od początku jednego do początku
następnego, 12 na wariant, mono ogg, poziomy jak w paczce) i zapisuje
ostatni strzał z wybrzmieniem jako ogon (`*_tail_N`). Surowych serii nie
trzymamy w repozytorium.

| Z paczki | Gdzie |
|---|---|
| B17_50 kabina blisko / daleko | strzały .50 w kadłubie; „daleko”, gdy broń > 5 m od kamery (np. ogon słyszany z kokpitu) |
| B17_50 zew blisko / daleko | strzały .50 z zewnątrz blisko / dalej niż 150 m |
| ogony serii | po puszczeniu spustu (`CombatAudio._update_feed`) |
| .30 w radiu | ta sama .50, wyżej (×1,22) i ciszej (−5 dB) |
| Luska_metal | łuski o metal (zamiast `brass`) |
| Bf109 13 mm / 20 mm blisko, daleko | broń myśliwców co pocisk, z opóźnieniem dźwięku: `WorldAudio` wpina każdy `GunFx` z amunicją `mg151_20` / `mg131` / `mg17` (sygnał `node_added`), bez zależności od klas myśliwców; MG 17 (Fw 190 A-6) bez nagrań: 13 mm ×1,3 wyżej i ciszej |
| Przelot_Bf109 | myśliwiec (węzeł z polami `flight` i `pilot`), który minie słuchacza bliżej niż 150 m: nagranie startuje 3,5 s przed zbliżeniem, przypięte do myśliwca, najwyżej raz na 12 s |

Pętle WAV mają znacznik `smpl`; gdy import go pominie, `AudioBank`
ustawia `LOOP_FORWARD` w kodzie.

## Modele źródeł

| Grupa | Co | Model |
| --- | --- | --- |
| Silnik | R-1820-97, 6 warstw obrotów (600–2500) × pod obciążeniem / bez | 9 cylindrów, czterosuw: impuls spalin co 80° wału w kolejności 1-3-5-7-9-2-4-6-8, stały rozrzut cylindrów i losowy z cyklu na cykl (większy na małym gazie, wtedy też strzały w kolektorze); rezonanse kolektora; śmigło 3-łopatowe przez przekładnię 0,5625 (ton przejścia łopat 1,6875 × obroty, harmoniczne rosną z Machem końca łopaty); popychacze zaworów, przekładnia, wirnik sprężarki |
| | obracanie rozrusznikiem, wiatrakowanie, turbo GE B-2, rozrusznik inercyjny, zapalenie, strzały | sprężanie bez zapłonu, ton łopatek turbiny/sprężarki, wycie koła zamachowego |
| Broń | AN/M2 .50: przy oknie / w kadłubie / z daleka; M1919 .30 | fala N podmuchu wylotu, turbulencja gazów, korpus podmuchu, dwa szczęki zamka; w kadłubie mody blach i krótki pogłos rury |
| | łuski, napinanie, napęd wieżyczki | mody mosiądzu, silnik amplidyny |
| Wybuchy | flak 88 mm blisko / średnio / daleko, bomby, eksplozja w powietrzu, odłamki o poszycie | fala N zależna od ładunku i odległości, huk, toczące się echo; świst odłamków |
| Uszkodzenia | przebicie blachy, ciężkie trafienie, trzeszczenie konstrukcji, pożar (ryk / trzaski), syk tlenu, hydrauliki, paliwa, łuk elektryczny 400 Hz, gaśnica CO2 | mody płyty, tarcie stick-slip nitów |
| Opływ | z zewnątrz, w kadłubie, otwór (okno, właz, komora), gwizd przestrzelin, koła, przyziemienie, hamulce | szum turbulencji z porywami, łopot 5–30 Hz |
| Mechanizmy | silniki drzwi komory, podwozia, klap; dynamotor radiostacji; szum odbiornika; zamek podwozia; zwolnienie bomby; przełączniki, przyciski, zapadki, tarcie dźwigni | silnik DC 24 V z komutatorem i przekładnią |
| Załoga | kroki po podłodze i kładce, czołganie, upadek | obcas + rezonans płyty podłogi |

## Architektura w grze (`nodes/audio/`)

Warstwa tylko czyta symulację (`core/` i `sim/` nie wiedzą o dźwięku).

- `AircraftAudio` (dziecko `AircraftNode`, tylko samolot gracza): silniki,
  opływ, ziemia, konstrukcja; tworzy `CombatAudio`, `FoleyAudio`, `WorldAudio`.
- `EngineAudio`: dwie sąsiednie warstwy obrotów przenikane ze stałą mocą,
  wysokość = obroty / obroty warstwy; obciążenie z ciśnienia ładowania
  (16 → 40 inHg); bez zapłonu obracanie / wiatrakowanie; turbo z
  `turbo_rpm` i zaworu upustowego; rozrusznik z `starter_flywheel` i
  `starter_mesh`; przerywanie przy złym paliwie i uszkodzeniu.
- `CombatAudio`: `GunFx.shot` → strzał (wariant wg słuchacza), łuski,
  napęd wieżyczek; `AircraftFx.sound_event` (`hit`, `co2`); pętle w punktach
  efektów z `AircraftFx.active_levels()` (pożar, wycieki, łuk).
- `FoleyAudio`: każda zmiana wartości wiązania kontrolki kokpitu i
  radiostacji, drzwi i zaczepy komory (`BombBayState.bomb_released`),
  kroki wszystkich załogantów.
- `WorldAudio` (dziecko `FxWorld`): `FxWorld.explosion` → dźwięk po
  czasie odległość / prędkość dźwięku na wysokości; odłamki bliskiego flaku
  (~700 m/s) przed hukiem.

### Magistrale (`AudioBuses`, tworzone w kodzie)

```
Master (ogranicznik -0,5 dB)
├─ Exterior     słuchacz na zewnątrz
├─ Interior     źródła zewnętrzne słyszane w kadłubie: EQ (+4 dB 100 Hz), dolnoprzepustowy 1100 Hz
├─ Cabin        źródła w kadłubie: krótki metaliczny pogłos
└─ Engine1..4   silniki gracza → Interior albo Exterior; filtr wg upustu turbo
```

Słuchacz = bieżąca kamera; „w kadłubie” = `AircraftNode.view_local`
skończone (widok z wnętrza).

## Testy

`tests/scene/test_audio.gd`: manifest i pętle, magistrale, warstwy wg
obrotów i obciążenia, rozruch, turbo, strzały, opóźnienie wybuchów, odłamki
przed hukiem, pętle pożarów/wycieków, trafienia, paczka GPT (pętle WAV,
wybór ext_*), tło kabiny tylko z wnętrza, wieżyczka start → pętla → stop,
flak z paczki 2 w perspektywie słuchacza, wyrwa z przepływem, stany
chorego silnika.

## Dalej

- Interkom: głosy załogi (filtr pasmowy i przester); styk i szum są z paczki GPT.
- Inne samoloty (formacja, myśliwce: Doppler, wariant „daleko”).
- Podmiana pojedynczych dźwięków na nagrania CC0 (wtedy wpis źródła i
  licencji w tej tabeli i plik `assets/audio/CREDITS.md`).
- Gdy paczka GPT ma pierwszeństwo, a pomruk wnętrza okaże się za mocny
  przy warstwach dynamicznych: gałka `0.45` w `AircraftAudio._update_airflow`.
