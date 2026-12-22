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
Dno: rafa 0,4 m pod wodą; plaża wznosi się od linii wody do 2,5 m n.p.m. na 28 m (ok. 1:7, `WysokoscBrzegu`), pod wodą
schodzi 1:10 — ten sam przekrój ma siatka wysepek; kontakt = sprężyna 4·10⁵ N/m na metr kadłuba, tłumienie 6·10⁴, tarcie μ 0,5.
Szkody: > 3 kt przebicie dna w przedziale, > 40 kt na rafie / > 25 kt w ląd — kadłub rozbity. Wszystko zgadnięte.

**Linia brzegu.** Obrysy z map mają odcinki 20–260 m. `Atole.Urozmaic` przy wczytaniu ścina narożniki lądu (do 10 m) i dodaje
stałe nierówności do 5 m na odcinkach > 25 m (rafa > 45 m). Zmienione są dane, więc fizyka, radar i mapa widzą ten sam brzeg.

**Obraz (Gra/Wyspy.cs, shadery/wyspy.gdshader).** Teren do 70 km jako siatka wysokości z odległości od brzegu: kafle 1/4/16 km
o oczku 8/16/40 m (do 2,8 km / 9 km / dalej), nowy zestaw podmieniany w całości. Plaża 11 m, dalej krzewy (co ~4,5 m; do 260 m z kępkami liści, 324 trójkąty, dalej kopuła 24) i las;
z daleka bryła lasu do ~17 m o nierównym wierzchu, niska przy brzegu, od 2,1–2,5 km zastępowana palmami (co ~8 m, 12–21 m;
do 380 m siatka 220 trójkątów, dalej 40) — tylko poniżej 2,5 km wysokości.
**Woda (ocean.gdshader).** Dwie mapy (16 m/px w oknie 16 km, 128 m/px w 131 km): R odległość od krawędzi rafy/lądu, G laguna,
B odległość od brzegu (± 256 / ± 2048 m). Z odległości liczona jest głębokość (laguna: 3 m po 60 m, 20 m po 200 m; ocean stromo),
a kolor to dno widziane przez wodę (Beer–Lambert). Krawędź rafy w obrazie dodatkowo poszarpana szumem o ±20–40 m (w fizyce nie).
Przybój na krawędzi rafy od oceanu, mocniejszy od nawietrznej. Wzorzec: zdjęcia lotnicze Kwajalein, USGS (domena publiczna):
usgs.gov/media/images/coral-reefs-kwajalein-atoll-republic-marshall-islands-2 i -3.
**Zgadnięte:** szerokość i nachylenie plaż, rozstaw i wysokość roślin, udział polan (~1/8), profil głębokości, barwy dna
(piasek, glony, koral), pochłanianie 0,60/0,075/0,060 1/m, turkus płytkiej wody, siła przyboju.

**Radar**: echa wysepek do horyzontu √h + √24 m, przybój słabo; liczone u każdego
gracza z własnej pozycji. **Arkusz nawigatora**: zarysy wysepek i rafy, nazwy z przynależnością, Darrit.

**Misja.** Okręt nie stoi na rafie/lądzie i skręca (1°/s), gdy przed dziobem (800 m) jest przeszkoda. Rozkaz podaje
najbliższy atol przy środku sektora (poza Majuro). Słońce: 7,1° N, deklinacja −14,5° (ok. 10 II 1944).

**Testy:** `dotnet run -c Release -- atole`. Zrzuty: `--mapa --mapa_widok=km,x_km,z_km`,
`--kamera_swiat=x,y,z,kurs,pochylenie[;…]` (kilka ujęć ze świata w jednym uruchomieniu, pliki _1, _2…).
