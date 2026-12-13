# Stanowisko radiooperatora (gra)

Model: `game/assets/stanowiska/STATION_RADIO.glb` i `KONSTRUKCJA_PRZEDZIAL.glb` (STANOWISKA_v10, GPT RADIOOPERATOR v11).
Kod: `src/Sim/KabinaRadio.cs` (elementy), `src/Sim/SystemyRadio.cs` (radio i świat radiowy), `src/Gra/KokpitRadio.cs`
(ruch gałek, mierniki), `src/Gra/DzwiekRadio.cs` (słuchawki).

Źródło: AN 01-35ED-1, rozdz. V par. 6. Napisy na panelach modelu GPT pokazują tylko część funkcji, więc przypisanie
funkcji do części gałek i wszystkie częstotliwości to **założenia gry**.

## Zasilanie

Radio działa przy włączonym „Zasilanie radia” na tablicy mechanika (rys. 28-16) i napięciu szyny powyżej 18 V. Instrukcja
każe używać radia tylko przy pracujących prądnicach lub agregacie; na samym akumulatorze też działa, ale go rozładowuje.
Nadajnik GO-9 potrzebuje też wyłącznika szyny 11 „nadajniki” (rys. 28-15). Pobór: odbiornik RAX 3 A, DZ 3 A,
GO-9 10 A w gotowości, 18 A z wysokim napięciem i ok. 35 A przy kluczowaniu.

## Słuchawki

Słychać je, gdy siedzisz na fotelu radiooperatora albo stoisz przy stole (do 1 m). Słychać szum, sygnał stacji
(Morse, 15 słów/min) i własny klucz.

## Odbiorniki RAX (trzy nad stołem)

| Odbiornik | Zakres 1 | Zakres 2 |
|---|---|---|
| długofalowy (LOW, na stole) | 190–360 kHz | 360–550 kHz |
| średniofalowy (MEDIUM) | 550–1000 kHz | 1000–1600 kHz |
| krótkofalowy (HIGH, najwyżej) | 1600–4500 kHz | 4500–9050 kHz |

Włącz odbiornik (OFF/ON), wyjście na TEL B, wybierz zakres, a potem stroić. Tabliczka strojenia pokazuje częstotliwość.

## Stacje (założenie gry, w punkcie startu)

- **Radiolatarnia bazy**: 355 kHz, ton (MCW), znak „BZ” co 12 s, zasięg ok. 400 km.
- **Radiostacja bazy**: 4235 kHz, telegrafia (CW; ton słychać tylko z generatorem dudnień), „VVV NBZ” co 30 s,
  zasięg ok. 3000 km. Odpowiada „R R R” na depeszę z GO-9.

## Radionamiernik DZ (z ramą na dachu)

POWER ON, SELECTOR: ANT (zwykły odbiór) lub LOOP (namiar), FREQUENCY RANGE, TUNING, VOLUME, CW (generator dudnień).
Ramę obraca pokrętło napędu obok (tabliczka pokazuje kąt ramy od dziobu). W trybie LOOP sygnał **zanika**, gdy rama
wskazuje stację, co daje namiar z dwuznacznością 180°. Przytrzymanie UNILATERAL (antena pomocnicza) rozstrzyga stronę:
sygnał jest najmocniejszy, gdy rama wskazuje stację.

## Nadajnik GO-9 (szafa obok stołu)

1. Zasilanie (żarzenie) ON i ok. 30 s rozgrzewania lamp (miernik żarzenia).
2. Kanał: 1 = 500 kHz (morska/ratunkowa), 2 = 4235 kHz (baza), 3 = 6470 kHz, 4 = 8470 kHz.
3. Antena (przełącznik w sekcji 3): stała „V” albo wleczona.
4. Wysokie napięcie ON, potem z kluczem wciśniętym:
   - stroić stopień mocy (dolne pokrętło sekcji 1) na **spadek** prądu anody,
   - stroić antenę (duże pokrętło sekcji 1) na **największy** prąd anteny (górny miernik sekcji 1).
5. Depesza: na kanale 2 przynajmniej ok. 3 s klucza w jednej serii. Baza odpowiada po ok. 8 s, jeśli usłyszała
   (zasięg: antena stała ok. 900 km, wleczona ok. 3000 km, razy ułamek prądu anteny).

Nastawy strojenia zależą od kanału, a przy antenie wleczonej także od długości wypuszczonej linki.

## Antena wleczona

Bęben pod sufitem: kręć (tabliczka pokazuje długość, do 250 ft, ok. 40 s). Linka z ciężarkiem wisi pod kadłubem,
więc **przed wodowaniem trzeba ją zwinąć**. Na wodzie albo zbyt nisko nad wodą zostanie zerwana i już jej nie ma.
Licznik długości to dolny miernik sekcji 3.

## Nieaktywne (na razie)

Gniazda słuchawek i przełączniki wyjścia RAX, AUDIO i przełącznik pomocniczy DZ, falomierz LM-7, pokrętła pomocnicze
GO-9, interkom RL-24.

## Fotel

Radionamiernik DZ w modelu wisi na wysokości oczu od x 0,36 m, a fotel GPT stoi na x 0,43, więc oczy siedzącego
wypadały w obudowie. Gra przesuwa fotel na prowadnicy o 0,32 m do przejścia (siedzisko x 0,10). Do poprawy w modelu.
