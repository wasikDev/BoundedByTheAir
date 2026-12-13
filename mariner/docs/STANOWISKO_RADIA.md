# Stanowisko radiooperatora (gra)

Model: `game/assets/stanowiska/STATION_RADIO.glb` i `KONSTRUKCJA_PRZEDZIAL.glb` (STANOWISKA_v10, GPT RADIOOPERATOR v11).
Kod: `src/Sim/KabinaRadio.cs` (elementy), `src/Sim/SystemyRadio.cs` (radio i świat radiowy), `src/Gra/KokpitRadio.cs`
(ruch gałek, mierniki), `src/Gra/DzwiekRadio.cs` (słuchawki).

Źródło: AN 01-35ED-1, rozdz. V par. 6. Odbiorniki RAX działają jak tabliczki na modelu i opis RAX-1 (AN s. 74 i 78).
Częstotliwości stacji, kanały GO-9 i przypisanie pokręteł pomocniczych GO-9 to **założenia gry**.

## Zasilanie

Radio działa przy włączonym „Zasilanie radia” na tablicy mechanika (rys. 28-16) i napięciu szyny powyżej 18 V. Instrukcja
każe używać radia tylko przy pracujących prądnicach lub agregacie; na samym akumulatorze też działa, ale go rozładowuje.
Nadajnik GO-9 potrzebuje też wyłącznika szyny 11 „nadajniki” (rys. 28-15). Pobór: odbiornik RAX 3 A, DZ 3 A,
GO-9 10 A w gotowości, 18 A z wysokim napięciem i ok. 35 A przy kluczowaniu.

## Słuchawki

Słychać je, gdy siedzisz na fotelu radiooperatora albo stoisz przy stole (do 1 m). Słychać szum, sygnał stacji
(Morse, 15 słów/min) i własny klucz.

## Odbiorniki RAX (trzy nad stołem)

Zakresy jak skale na modelu i odbiorniki RAX-1 w AN 01-35ED-1 s. 78 (CG-46115, -46116, -46117):

| Odbiornik | Skala | Zakresy (BAND CHANGE) |
|---|---|---|
| LOW (na stole) | 200–1500 kc | 200–300, 300–500, 500–900, 900–1500 kHz |
| MEDIUM | 1,5–9 Mc | 1500–2400, 2400–3800, 3800–6000, 6000–9000 kHz |
| HIGH (najwyżej) | 7–27 Mc | 7–10, 10–13, 13–17,5, 17,5–22,5, 22,5–27 MHz |

Przełączniki i gałki (napisy z tabliczek modelu):

- **MCW – OFF – CW**: wyłącznik i rodzaj odbioru. MCW słyszy stacje z tonem (radiolatarnia), CW włącza generator
  dudnień i dopiero wtedy słychać telegrafię bez tonu (radiostacja bazy).
- **TEL A – OFF – TEL B**: wyjście odbiornika. Słuchawki radiooperatora są na TEL B (tak stoi na starcie).
- **AVC – MAN**: AVC wyrównuje głośność (słaba stacja gra prawie tak głośno jak bliska, szum niższy), MAN daje głośność
  wprost z siły sygnału.
- **ANT. TRIM**: dostrojenie obwodu antenowego. Po zmianie zakresu albo dużej zmianie strojenia kręć na najgłośniej;
  rozstrojony daje ok. 1/4 sygnału.
- **TUNING** i **BAND CHANGE**: tabliczka strojenia pokazuje częstotliwość.

Przykład: baza 4235 kHz = RAX MEDIUM, zakres 3, CW. Radiolatarnia 355 kHz = RAX LOW, zakres 2, MCW albo CW.

## Stacje (założenie gry, w punkcie startu)

- **Radiolatarnia bazy**: 355 kHz, ton (MCW), znak „BZ” co 12 s, zasięg ok. 400 km.
- **Radiostacja bazy**: 4235 kHz, telegrafia (CW; ton słychać tylko z generatorem dudnień), „VVV NBZ” co 30 s,
  zasięg ok. 3000 km. Odpowiada „R R R” na depeszę z GO-9.

## Radionamiernik DZ (z ramą na dachu)

POWER ON, SELECTOR: ANT (zwykły odbiór) lub LOOP (namiar), FREQUENCY RANGE, TUNING, VOLUME, CW (generator dudnień).
Ramę obraca koło napędu **LOOP DRIVE** na wale pod sufitem, nad skrzynką DZ (AN: „extension drive … calibrated
loop indicator”); kąt ramy od dziobu widać na tarczy od spodu i na tabliczce. W trybie LOOP sygnał **zanika**, gdy rama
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

Gniazda PHONES odbiorników RAX, AUDIO na DZ, falomierz LM-7 (POWER, strojenie — duża tarcza w skrzynce LM-7,
CRYSTAL, BAND, CORRECTOR), pokrętła pomocnicze GO-9, interkom RL-24.

## Fotel

Radionamiernik DZ w modelu wisi na wysokości oczu od x 0,36 m, a fotel GPT stoi na x 0,43, więc oczy siedzącego
wypadały w obudowie. Gra przesuwa fotel na prowadnicy o 0,32 m do przejścia (siedzisko x 0,10). Do poprawy w modelu.
