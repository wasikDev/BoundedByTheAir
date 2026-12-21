# Atole Wysp Marshalla (od 2026-12-21)

**Dane.** `tools/swiat/przygotuj_atole.py` pobiera z Overture Maps (motyw base, typ land, wydanie 2026-12-16; dane
© OpenStreetMap contributors, licencja ODbL — atrybucja w napisach gry) ląd i rafy Marshalli (lon 160,5–173,5° E,
lat 4–12,5° N, bez Kosrae), rzutuje je azymutalnie równoodległo ze środkiem w kotwicowisku bazy (7,100° N 171,342° E,
laguna Majuro) i zapisuje `game/assets/swiat/atole.bin` (33 atole, ok. 6800 poligonów, 133 tys. wierzchołków, 1,1 MB).
Laguna = obrys pierścienia po domknięciu przerw (800–6000 m) minus ląd i rafa.

**Stan w lutym 1944** (nazwy z map US Navy): USA — Majuro, Kwajalein; garnizony japońskie ominięte — Mili, Jaluit,
Maloelap, Wotje, Eniwetok (do 17–23 II); reszta bez garnizonu/nieznane.

**Baza.** Początek świata = kotwicowisko w lagunie Majuro, ok. 2,4 km na W od pasa Darrit–Uliga–Dalap (VP-202 przeszedł
na Majuro 1 II 1944). Tender jak dotąd 790 m na NE. Na Darrit (gdzie Japończycy zostawili pochylnię dla wodnosamolotów)
baza na lądzie: pochylnia, plac, baraki Quonset, hangar, maszty radiostacji i BZ — rozmieszczenie zgadnięte.

**Fizyka (Sim/Atole.cs).** Zapytania o teren przez kafle 1 km × 5 m (rastrowane leniwie, ok. 0,07 µs/zapytanie).
Fale Gerstnera tłumione: laguna — martwa fala (L ≥ 100 m) ×0,05, fale 30–100 m ×0,25, krótsze ×0,6; rafa ×0,25; ląd 0.
Dno: rafa 0,4 m pod wodą, ląd 2,5 m n.p.m.; kontakt = sprężyna 4·10⁵ N/m na metr kadłuba, tłumienie 6·10⁴, tarcie μ 0,5.
Szkody: > 3 kt przebicie dna w przedziale, > 40 kt na rafie / > 25 kt w ląd — kadłub rozbity. Wszystko zgadnięte.

**Obraz (Gra/Wyspy.cs).** Siatka atolu do ~70 km od kamery: plaża (8 m, do −1,2 m), ziemia 2,5 m, bryła koron 19 m
(znika bliżej niż 2,1–2,5 km), palmy (MultiMesh, kafle 1 km, co ~11 m, 15–24 m) do 2,5 km i tylko poniżej 2,5 km wysokości.
Ocean dostaje dwie mapy (16 m/px w oknie 16 km, 128 m/px w 131 km): kolor laguny, płycizny przy wysepkach i na rafie,
przybój na krawędzi rafy, mniej grzyw. **Radar**: echa wysepek do horyzontu √h + √24 m, przybój słabo; liczone u każdego
gracza z własnej pozycji. **Arkusz nawigatora**: zarysy wysepek i rafy, nazwy z przynależnością, Darrit.

**Misja.** Okręt nie stoi na rafie/lądzie i skręca (1°/s), gdy przed dziobem (800 m) jest przeszkoda. Rozkaz podaje
najbliższy atol przy środku sektora (poza Majuro). Słońce: 7,1° N, deklinacja −14,5° (ok. 10 II 1944).

**Testy:** `dotnet run -c Release -- atole`. Zrzuty: `--mapa --mapa_widok=km,x_km,z_km`.
