# Stanowisko radiooperatora (gra)

Model: `game/assets/stanowiska/STATION_RADIO.glb` i `KONSTRUKCJA_PRZEDZIAL.glb`, oba z `tools/models/radio_v3.py` (wygląd wg stanowiska
mechanika: farby KP_* z kokpitu, zacienione zakamarki, przybrudzenia). Aparatura, napisy, skale i węzły `PIV_*` pochodzą bez zmian
z `radio_v2.py --czyste` (zdjęcia RAX-1, DZ-2, LM-13, rysunki AN 53 i 66), a stół, półki, szafka, przetwornica, fotel, podłużnice
i przewody są nowe, wg AN 01-35ED-1 rys. 53. Słuchawki, detale klucza, zawiasy i ramki GO-9 oraz wiązka z obejmami są z modelu GPT RC6C
(`pbm3d/radio_porownanie_RC6C/PBM3D_RC6C_R_Radio.glb` w plikach projektu). Z dawnego modelu GPT został bęben anteny i szyny fotela.
Zgadnięte: szary GO-9 i część jego napisów, klucz, położenia BAND CHANGE odbiornika HIGH, odcień jasnego blatu, zielone listwy
i tabliczki z nazwami urządzeń, puszka rozgałęźna i przebieg przewodów, mata, kolor skóry fotela, miejsca przetarć.
Ok. 340 tys. trójkątów (standard: do 250 tys.). Skale RAX i DZ obracają się w okienkach ze strojeniem.
Tarcza LM-7 (setki na bębnie, jednostki na dużej tarczy) w zakresie LOW pokazuje kHz − 400, np. 4235 kHz = 3835, jak w tabelce
FREQ. CHECK na szafie GO-9 (założenie gry; prawdziwy LM miał osobną książkę kalibracji).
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
  zasięg ok. 3000 km. Odpowiada Morse'em na depeszę z GO-9 (katalog odpowiedzi w `RadioDepesze.cs`).

## Okręt nieprzyjaciela — nasłuch i namiar (`src/Sim/NasluchWroga.cs`)

Okręt z misji patrolowej nadaje telegrafią (CW) na fali średniej. Realia: marynarka japońska kluczowała kaną (kod **Wabun**:
te same kropki i kreski, inne znaki), depeszę zaczynała sygnałem ホレ (zapisywanym po łacinie jako „DO”) i kończyła ラタ („SN”),
treść szła grupami szyfrowymi. Radiooperator bez szkolenia nasłuchowego zapisze litery o tych samych wzorach, a znaki kana,
których nie ma w alfabecie łacińskim, jako „#”. Nośną da się jednak namierzyć ramą DZ, bo fala średnia mieści się w zakresie DZ.

- **Częstotliwość**: 380–520 kHz co 5 kHz, losowana na misję (pasmo podaje rozkaz od wywiadu radiowego). Słychać na RAX LOW
  w trybie **CW** i na DZ z **CW (BFO)**; na MCW nośnej nie słychać.
- **Zasięg** 320 km (fala przyziemna nad morzem). Wysokość lotu prawie nie ma znaczenia; liczy się odległość.
- **Kiedy nadaje**: pierwsza depesza 2,5–4,5 min po rozpoczęciu misji, potem co 3–6 min, ok. 45 s każda (ok. 20 słów/min).
  Gdy okręt zobaczy samolot w powietrzu (≤ 28 km), w ciągu 8–20 s nadaje krótki meldunek (treść powtórzona) i potem co 1,5–2 min.
- **Namiar (klawisz B przy radiu)**: DZ na LOOP, stacja słyszana na DZ w ostatnich 30 s. Gra bierze kąt ramy od dziobu
  i kurs z kompasu, dodaje ±1,5° błędu przyrządu i wysyła wszystkim meldunek „Radio → nawigator: namiar…”, a nawigatorowi
  rysuje linię na arkuszu (M). Linia jest obustronna (dwa minima ramy); przerywana, gdy rama nie stała w wyraźnym minimum.
  Tak samo można namierzyć radiolatarnię BZ (linia fioletowa).
- Liczy host; klienci dostają w telemetrii czas od początku depeszy, częstotliwość i numer tekstu (`Tel.WrogNadT/WrogKhz/WrogNr`).
  Omówienie misji podaje liczbę namiarów okrętu i najlepszy błąd.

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
5. Depesza Morse'em na kanale 2 (ponad 1 s klucza, koniec = 6 s ciszy). Baza słyszy ją w zasięgu (antena stała
   ok. 900 km, wleczona ok. 3000 km, razy ułamek prądu anteny), odczytuje i po 6–10 s odpowiada Morse'em.

## Morse i depesze (`src/Sim/Morse.cs`, `src/Sim/RadioDepesze.cs`)

- **Spacja** (przy stanowisku radia) albo LPM na kluczu = klucz. Kropka krótko, kreska ≥ 2 kropki, przerwa ≥ 2 kropki
  kończy literę, ≥ 5 kropek wstawia odstęp. Dekoder uczy się tempa radiooperatora (5–40 słów/min).
- **PgUp/PgDn** wybór depeszy z katalogu (45 po angielsku) albo klik w wiersz na kartce (M przy radiu).
- **Osobny przycisk NADAJ**: Enter, przycisk „▶ NADAJ DEPESZĘ” na dole kartki albo dwuklik w wiersz. Wybrana depesza idzie
  kluczem automatycznym (15 słów/min, klucz rusza się w kabinie); panel radia i przycisk pokazują postęp w %.
  **Backspace** albo „■ PRZERWIJ” zatrzymuje klucz; wciśnięcie Spacji (klucz ręczny) też najpierw przerywa automat.
- Przycisk sprawdza GO-9 przed nadaniem i mówi, czego brakuje (zasilanie/RADIO POWER/szyna 11, grzanie lamp, wysokie
  napięcie); zły kanał tylko ostrzega. Utrata wysokiego napięcia w trakcie przerywa nadawanie. Gdy baza usłyszała
  depeszę, przychodzi komunikat, że odpowiedź będzie za kilka sekund na RAX MEDIUM 4235 kHz (CW).
- Baza rozpoznaje depeszę po słowach kluczowych (wystarczy np. „ENEMY RADAR”) albo podobieństwie treści i odpowiada jednym
  z kilku wariantów (146 odpowiedzi), na niezrozumiałą „QRM AGN”, „SAY AGAIN” itp. Odpowiedź słychać na RAX (CW), a panel
  w prawym dolnym rogu pokazuje odebrane litery, gdy stacja jest w słuchawkach.
- Misja: kontakt zalicza tylko depesza z grupy CONTACT (pierwsze 7 na liście). Pełna lista: docs/DEPESZE.md.

Nastawy strojenia zależą od kanału, a przy antenie wleczonej także od długości wypuszczonej linki.

## Antena wleczona

Bęben pod sufitem: kręć (tabliczka pokazuje długość, do 250 ft, ok. 40 s). Linka z ciężarkiem wisi pod kadłubem,
więc **przed wodowaniem trzeba ją zwinąć**. Na wodzie albo zbyt nisko nad wodą zostanie zerwana i już jej nie ma.
Licznik długości to dolny miernik sekcji 3.

## Dawniej nieaktywne, od 2026-12-20 działają (założenia gry — brak instrukcji obsługi)

- **Gniazda PHONES** odbiorników RAX: słuchawki słyszą odbiornik tylko z wtyczką w gnieździe (domyślnie włożona) i przy wyjściu TEL B.
- **AUDIO na DZ**: OFF = DZ nie gra w słuchawkach, namiar ramą działa dalej; domyślnie ON.
- **Falomierz LM-7** (POWER 2 A, strojenie, CRYSTAL, BAND, CORRECTOR): tarcza w zakresie 1 = 400–5000 kHz, 2 = 5000–10000 kHz; gdy kluczujesz GO-9
  i tarcza trafia w jego częstotliwość (±15 kHz, z kwarcem ±6 kHz; korektor przesuwa odczyt ±20 kHz), pojawia się komunikat o rezonansie.
- **Pokrętła pomocnicze GO-9**: położenie 1 = fabryczne; M.O., I.P.A., sprzężenie, obciążenie, zakresy i „zakres” odejmują po 10 % prądu anteny, gdy odchylone;
  nastawy kanałów 2–4 rozstrajają stopień mocy tego kanału; przełącznik miernika sekcji 1 wybiera prąd anteny / anody / siatki;
  ton i głośność podsłuchu własnego klucza; TEST = sztuczna antena (nic nie idzie w eter).
- Interkom RL-24 działa od PR 155 (brzęczyk u całej załogi).

## Lampka stołu (od 2026-12-21, założenie gry)

Lampka na giętkim ramieniu stoi na szafie GO-9 i świeci na blat (`RADIO_LAMPA`: OFF / przyciemniona / pełna, klik w klosz).
Zasilanie z obwodu G14 mechanika. Po zmroku (słońce niżej niż 3°) lista rozruchu każe ją zapalić, bot radia robi to sam.
Bryła z prymitywów w kodzie (`src/Gra/KokpitLampki.cs`), bez modelu od GPT.

## Fotel

Radionamiernik DZ w modelu wisi na wysokości oczu od x 0,36 m, a fotel GPT stoi na x 0,43, więc oczy siedzącego
wypadały w obudowie. Gra przesuwa fotel na prowadnicy o 0,32 m do przejścia (siedzisko x 0,10). Do poprawy w modelu.
