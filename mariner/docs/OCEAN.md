# Ocean — obraz i zgodność z fizyką

Stan od PR „Podnieść jakość oceanu” (2026-12-20). Kod: `game/shadery/ocean.gdshader`, `game/shadery/ocean_fft/*.glsl`,
`game/src/Gra/OceanFft.cs`, `game/src/Sim/OceanWidmo.cs`, `game/src/Gra/Swiat.cs` (kilwater, wiatr), `SwiatPogoda.cs` (światło).

## Trzy warstwy fal

| Pasmo | Skąd | Kto czuje | Uwagi |
|---|---|---|---|
| 3–160 m | 16 fal Gerstnera z `Sim/Srodowisko.cs` (`Ocean.Fale`, stan morza z pogody) | fizyka **i** obraz — identyczne liczby | bez zmian w tym PR |
| 6 cm – 3 m | widmo JONSWAP od wiatru z pogody, 2 kaskady FFT 128² (kafle 24 m i 4 m), co klatkę na GPU | tylko obraz | σ wysokości 2,7–4,1 cm (12–28 kt) — kadłub 30 m tego nie czuje; test `ocean_widmo` pilnuje < 6 cm |
| < 6 cm | brak geometrii | tylko obraz | jako chropowatość (szerokość odbicia) |

Fizyka wody (hydro, rozbieg, dno kadłuba, pływaki) korzysta wyłącznie z `Ocean.Wysokosc` — ten PR jej nie zmienia.
Dlatego obraz w paśmie ≥ 3 m zgadza się z tym, co czuje kadłub, co do centymetra.

## Widmo krótkich fal (`OceanWidmo`)

- JONSWAP (Hasselmann 1973): α = 0,076·(U²/(F·g))^0,22, ωp = 22·(g²/(U·F))^(1/3), γ = 3,3; rozbieg F = 300 km (pasat, otwarty Pacyfik).
- Rozkład kierunkowy cos^2s(Δθ/2), s = 3 (krótkie fale biegną szeroko wokół wiatru). Dyspersja z napięciem powierzchniowym.
- **Kalibracja (wartość dobrana):** sam JONSWAP ma za mało krótkich fal (znane, stąd widmo Elfouhaily'ego), więc
  amplitudy pasm FFT są skalowane tak, by dawały 80 % brakującego do pomiarów Coxa i Munka (1954)
  średniego kwadratu nachylenia: mss = 0,003 + 0,00512·U. Pozostałe 20 % (fale < 6 cm) idzie w chropowatość.
- Deterministyczne (ziarno 1944, czas = czas symulacji hosta) — wszyscy gracze widzą to samo morze.

## Shader

- **Normalne:** Gerstner (analitycznie; nachylenie fali wygaszane, gdy piksel przekracza ~1/4 jej długości — z wysoka
  widać fale 10–40 m) + nachylenia z FFT z mipmapami. Gdy piksel jest większy niż fala, jej
  nachylenie (z mipmapy ≈ 0) przechodzi do chropowatości: `roughness = mss^(1/4)` (α_GGX ≈ √mss).
  Stąd szeroki „szlak” słońca i jasny, zamglony horyzont z wysoka zamiast lustra.
- **Odbicie nieba** (od PR „Poprawić ocean nocą i pod słońce”): własne, nie z mapy odbić Godota. Mapa odbić przy
  chropowatej wodzie pod kątem ścierała odbicie do ~5 % i mieszała w nie ciemne „pod horyzontem” — o zmierzchu i w nocy
  woda wychodziła czarna (pomiar: 18:15 woda 0–2/255 przy niebie 10–17). Teraz:
  - `SwiatPogoda.OdswiezPanorame`: panorama górnej półkuli 32×12 (wiersz v = √(sin wysokości)), liczona tymi samymi wzorami
    co `niebo.gdshader` (rozpraszanie + dno nocy + szarość pokrywy) i z chmurami z pola pogody widzianymi z wody
    (pokrycie na drodze promienia przez warstwę, spód chmury w kolorze światła od morza i nieba, daleko mgiełka horyzontu).
    Przeliczana razem z niebem (≤ co 20 s, przy zmianie słońca / pokrywy / wysokości kamery);
  - promień odbity w dół (w sąsiednią falę) widzi niebo nisko nad horyzontem zamiast czerni;
  - odbicie wody: Schlick (F0 0,02) przy normalnej piksela, pod kątem ścięte przez zmarszczki dopasowaniem do tablic
    Mobleya (1999): ~0,06 przy 60°, ~0,25 przy 80°, ~0,4 przy 85° od pionu; rozmycie z mipmap panoramy wg α = √mss.
- **Iskrzenie słońca i księżyca:** odbicie tarczy liczone jak suma drobnych ścianek: N = pole piksela · gęstość ścianek ·
  P(normalna w stożku tarczy), P z rozkładu Beckmanna (gaussowskie nachylenia Coxa i Munka — szlak ma ostry brzeg).
  Liczba trafień w pikselu ~ Poisson(N) (los w komórce świata wielkości piksela, zmienia się ~5×/s), każde trafienie to
  pełne odbicie tarczy — średnio tyle światła co gładki szlak, ale w błyskach. Przy bardzo małych pikselach (z kabiny
  tuż przy wodzie) w środku szlaku błyski są częstsze i słabsze (energia zostaje). Księżyc to w nocy to samo światło
  kierunkowe, więc ma ten sam szlak. Gwiazdy: rzadkie, słabe iskry tam, gdzie woda odbija dużo (pod kątem).
- **Kolor:** granat głębi (sRGB ≈ 0,03/0,10/0,19 — dobrany do zdjęć otwartego oceanu), turkus rozproszony w grzbietach
  pod słońce (przybliżenie jak w grach, nie model fizyczny), pod burzą ciemniej i bardziej szarozielono.
- **Piana:**
  - łamiące się grzbiety fal fizyki (jakobian Gerstnera < 0,55…0,8);
  - białe grzywy: rzadkie plamy 1–4 m (przy 7°B do ~7 m) w komórkach 9 i 14 m dryfujących z falą, rdzeń ~1–3 s,
    potem blednący placek; udział powierzchni wg Monahana i O'Muircheartaigha (1980): W = 3,84·10⁻⁶·U^3,41
    (12 kt ≈ 0,2 %, 16 kt ≈ 0,5 %, 20 kt ≈ 1,1 %, 28 kt ≈ 3,4 %). Daleko — średnie pokrycie zamiast progowania;
  - smugi piany wzdłuż wiatru od ~20 kt (pełne przy 30 kt) — wąskie, długie pasma;
  - kilwater: z mapy śladu (niżej);
  - opływ kadłuba: pas 0,3–1,5 m przy burcie z maski kadłuba; na postoju słaby i przerywany.
- Bez RenderingDevice (OpenGL/Compatibility) ocean działa jak dawniej (szum zamiast FFT).

## Mapa śladu (`Gra/SladWody.cs`, `shadery/slad_wody/slad.glsl`)

- Tekstura 1024² po 0,6 m (okno 614 m), liczona co klatkę na karcie. Okno jedzie za samolotem i zostawia większość miejsca za nim;
  po starcie zostaje tam, gdzie był ślad. Po 100 s bez nowej piany obliczenia stają.
- Kanały: świeża piana, stara piana, wysokość fali, prędkość pionowa. Fala to równanie falowe (2,6 m/s): kadłub i pływaki robią dołek
  i wał wody przy burtach, a reszta (ramiona śladu, zamykanie się wody za redanem) wychodzi sama, także w zakręcie.
- Świeża piana przechodzi w starą, niosą ją wiry, a każdy płat gaśnie w innym tempie, więc pas się rwie. Wzór piany (rozdarcia, koronka)
  rysuje `ocean.gdshader`; pod pianą woda jest jaśniejsza, turkusowa.
- Które części są w wodzie, liczy `Gra/GraSlad.cs` z pozycji samolotu i fal fizyki. **Fizyka i sieć nie czytają mapy**; każdy gracz ma
  własną, a kto dołączy później, zobaczy ślad dopiero od swojego wejścia.
- Bez RenderingDevice (OpenGL) zostaje dawny ślad z 32 punktów.

## Odbicie samolotu (`Gra/OdbicieSamolotu.cs`)

- Druga kamera pod lustrem wody rysuje samo poszycie (warstwa 18, bez wnętrza, nieba i cieni) w 1/2 rozdzielczości ekranu
  („Szczegóły oceanu”: Wysoka), 1/3 (Średnia) albo wcale (Niska). Część pod wodą odcina `samolot.gdshader`.
- Ocean szuka w tym obrazie miejsca, w które trafia promień odbity od fali (5 próbek wzdłuż wzroku), i zasłania nim odbite niebo.
  Siła odbicia to ten sam Fresnel co dla nieba: z boku wyraźne, z góry prawie żadne.
- Gaśnie między 120 a 260 m od kamery i między 15 a 45 m wysokości samolotu; dalej druga kamera nie pracuje.

## Wartości zgadnięte / dobrane na oko

Gęstość ścianek do iskrzenia (`iskry_gestosc` 2000/m²), próg 5 % w środku szlaku, takt migotania 5/s, gęstość i jasność
odbitych gwiazd, kolor spodu chmur w odbiciu (0,85 światła od morza + 0,15 nieba + 0,1 słońca), dopasowanie odbicia
do Mobleya (współczynnik 0,55). Kolory wody i piany, siła rozproszenia w grzbietach (0,35), skale szumu piany, rozmiary i czas życia grzyw,
gęstość smug, próg piany z jakobianu, kalibracja 80/20 do Cox–Munk.

Mapa śladu: wysokość wału wody (do 0,8 m przy burcie na garbie, 0,32 m przy pływaku), prędkość fali 2,6 m/s, zasięg bryzgu do 6 m,
zanik świeżej piany 3,2 s i starej 9–36 s, progi prędkości. Odbicie: jasność światła na spodzie płatowca (0,8 światła nieba), odległości zaniku.

## Koszt

- FFT: 2 kaskady 128², co klatkę: widmo (32 tys. wątków), 4 odwrotne FFT w pamięci wspólnej (wiersze + kolumny),
  złożenie map + piana, mipmapy. Na typowej karcie to rząd 0,1 ms (szacunek, nie mierzone na GPU).
- Shader oceanu: ~10 odczytów tekstur (było ~5), pętla 2 komórek grzyw, pętla kilwateru tylko w obszarze śladu (dziś: mapa śladu).
- Zmierzone w lavapipe (programowy Vulkan w chmurze, 960×540, te same chmury `--pogoda_ziarno=4242`):
  woda z bliska 207,6 → 257,6 ms, z 1500 ft 220,2 → 273,5 ms (+24 %). Lavapipe przesadza koszt pikseli względem GPU;
  na karcie graficznej szacunek +0,3–0,6 ms przy 1080p — **do sprawdzenia na Windows**.
- Bez RenderingDevice (OpenGL) FFT się nie uruchamia.

- Odbicie nieba i iskrzenie (PR „Poprawić ocean nocą i pod słońce”): w shaderze +1 odczyt tekstury, 3 hashe, pętla Poissona
  (zwykle 1–3 obroty) w `light()`; lavapipe w parach ujęć −4…+8 % czasu klatki (w granicach szumu), szacunek na karcie
  +0,1–0,2 ms przy 1080p (niezmierzone na GPU). Panorama na CPU: 1,4 ms (Debug, chmura) raz na ≤ 20 s.

## Zrzuty

`--kilwater=v` (m/s): ślad udający prosty rozbieg (tylko obraz, do zrzutów). `--pogoda_ziarno=N`: te same chmury przy porównaniach.
`--bez_oceanu`: ukrywa ocean (pomiary). Przy zrzutach w logu `POMIAR gpu_ms=… cpu_ms=…` (średnia z 4 s przed zrzutem). Zestaw przed/po: `pbm3d/ocean/` w plikach projektu.

Mapa śladu i odbicie (2026-12-26): druga kamera to ok. 315 wywołań rysowania i 60 tys. trójkątów, bez cieni, tylko gdy samolot jest nisko i blisko.
Lavapipe, 640×360, preset Średnie, te same trzy ujęcia przed → po (bez obliczeń mapy, która w pokazie `--kilwater` stoi): 506/593/550 → 536/576/585 ms,
czyli −3…+6 %, blisko rozrzutu pomiaru. Obliczenia mapy i koszt na prawdziwej karcie **niezmierzone**.
