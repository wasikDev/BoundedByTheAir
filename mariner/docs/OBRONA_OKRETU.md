# Obrona przeciwlotnicza okrętu nieprzyjaciela

Okręt z misji patrolowej strzela do nas, gdy podejdziemy. Logikę liczy host (`src/Sim/ObronaOkretu.cs`), obraz i dźwięk każdy gracz
u siebie z telemetrii (`src/Gra/ObronaOkretuWizual.cs`). **Host i klienci muszą mieć ten sam build** (nowe pola `Tel`).

## Uzbrojenie

Okręt to niszczyciel typu Kagerō, wzór Maikaze (zatopiony pod Truk 17.02.1944): 118,5 × 10,8 m, zanurzenie 3,76 m. Model: `assets/flota/KAGERO.glb`,
budowa `python3 tools/models/flota/kagero.py` (bpy 5.3), ok. 11 tys. trójkątów, bez własnych tekstur (wspólna „farba” z bazy). Miejsca dział w `ObronaOkretu.NoweDziala`
pochodzą z modelu, wymiary kadłuba do trafień to `ObronaOkretu.Dlugosc` i `Szerokosc`.

| Broń | Ile | Otwarcie ognia | Działanie |
|---|---|---|---|
| 127 mm/50 typ 3, wieże podwójne | 3 wieże, 2 stanowiska ognia (dziób; dwie rufowe strzelają razem) | 6000 m | 915 m/s, ok. 5 salw na minutę (dziób 2 granaty, rufa 4), podniesienie do 55°, obrót 6°/s; zapalnik czasowy, czarny obłok, odłamki do 45 m; bliżej niż 600 m nie strzela |
| 25 mm typ 96, podwójne | 2 (podest przed tylnym kominem) | 2200 m | magazynek 15 nabojów, potem przerwa 3,8 s; smugowy co 5 |
| 13,2 mm typ 93 | 2 (po bokach mostka) | 1500 m | magazynek 30, przerwa 4 s; smugowy co 4 |

Granaty 127 mm lecą naprawdę i widać je w locie. Co czwarty rozprysk jest zapalający („sankaidan”): snop palących się rurek. Granat, który doleci do wody, robi słup wody.
Bezpośrednie trafienie 127 mm niszczy samolot (`Systemy.BezposrednieTrafienie127`): skrzydło odpada i pali się silnik, w ogonie giną stery, w kadłubie wszystko naraz.
Tonący okręt w ok. 2 przypadkach na 3 wylatuje w powietrze po 4–9 s (`WybMagazyn`): działa milkną, tonie dwa razy szybciej, bliski samolot dostaje podmuch.
Dźwięki: `assets/audio/okret/` (ElevenLabs, opisy w CREDITS.md). Torpedy i bomby głębinowe okrętu są tylko na modelu.

## Jak się bronić

- Do rozkazu ataku trzymać się dalej niż 4 Mm. Od zauważenia do obsadzenia dział mija 20 s.
- Celowniczy zakłada, że polecimy dalej prosto. Zmiana kursu i wysokości psuje mu wyprzedzenie; prosto lecieć tylko do samego celowania.
- Nasze km przygniatają obsługę dział. Bomby i torpedy niszczą działa, a na tonącym okręcie milkną one po kolei.
- W nocy okręt zauważa nas później.

## Szybki test w grze

Esc → „Test: okręt wroga przed dziobem”: okręt staje 7 km (ok. 4 Mm) przed nami, cały i z pełną obsadą, rozkaz ataku jest wydany, bomby i torpedy uzupełnione.
Z wody samolot od razu trafia w powietrze (1500 ft, silniki pracują). Można powtarzać. Przy kilku graczach tylko piloci z foteli. Flaga: `--okret_blisko`, test: `okret_blisko`.

## Wynik testu `obrona`

Średnia trafień na jeden nalot, 20 przelotów na wariant (celność podniesiona 2026-12-24 po uwadze z gry, błędy celowania ×0,7):

| Nalot | przed | teraz |
|---|---|---|
| prosto, 1000 ft | 12,1 | 17,1 (najwięcej 40) |
| z unikami | 3,8 | 5,5 (najwięcej 16) |
| z ogniem naszych km | 4,1 | 7,9 (najwięcej 20) |

Razem ok. +50 %. Przy locie prosto, bez uników i bez reakcji załogi samolot spadł w 4 z 20 przelotów (przed: 0 z 20). Obrażenia od trafienia bez zmian. Ok. 4 Mm od okrętu: 0 trafień.
`OBRONA_PROFIL=Bomby OBRONA_ILE=12` liczy jeden profil z tyloma przelotami. Trudność zmienia jedna liczba: `ObronaOkretu.Niecelnosc` (w teście `OBRONA_NIECELNOSC=0.8`; mniej = celniej).
Test `misja_cala` ma obronę wyłączoną, bo jego pilot ze skryptu nie robi uników; `MISJA_OBRONA=1` ją włącza.

Zmiana okrętu na typ Kagerō (2026-12-26), 12 przelotów na wariant: prosto 15,6 → 15,8, z unikami 2,6 → 5,7, z ogniem naszych km 7,8 → 4,7; rozrzut między przelotami jest duży.

Prawdziwe liczby 127 mm i salwy (2026-12-26), znów 12 przelotów: prosto 15,8 → 16,4 (spada 2/12 → 2/12), z unikami 5,7 → 5,1 (0/12 → 1/12), z ogniem naszych km 4,7 → 4,2.
Bezpośrednie trafienie 127 mm: 1 na 36 przelotów. `OBRONA_PROFIL=Wprost` sprawdza same bezpośrednie trafienia i wybuch komór amunicyjnych.

## Źródła

- Typ Kagerō: [Wikipedia](https://en.wikipedia.org/wiki/Kagero-class_destroyer) (wymiary, uzbrojenie, przezbrojenia 1943–44), [Maikaze](https://en.wikipedia.org/wiki/Japanese_destroyer_Maikaze)
- 25 mm typ 96: [Wikipedia](https://en.wikipedia.org/wiki/Type_96_25_mm_AT/AA_gun), [NavWeaps](https://navweaps.com/Weapons/WNJAP_25mm-60_mg.htm) (900 m/s, praktycznie 110–120 strz./min, 15 nabojów, wolny obrót)
- 127 mm/50 typ 3: [NavWeaps](https://www.navweaps.com/Weapons/WNJAP_5-50_3ns.php) (915 m/s, granat 23 kg, 5–10 strz./min, wieża C do +55°, granaty zapalające)
- Pocisk 5-calowy na wylot przez kadłub PBM, kwiecień 1945, samolot wrócił: [HistoryNet](https://historynet.com/crewing-combat-mariner/)
- 8 cm/40 typ 3 (dawny okręt): [Wikipedia](https://en.wikipedia.org/wiki/8_cm/40_3rd_Year_Type_naval_gun) (670–685 m/s, 13–20 strz./min, do +75°)
- Okręty pomocnicze: [Heijo Maru](https://www.combinedfleet.com/HeijoM_t.htm), [Ikuta Maru](http://www.combinedfleet.com/Ikuta_t.htm), [Choun Maru](https://www.combinedfleet.com/ChounM_t.htm)
- Ataki łodzi patrolowych: [USNI Proceedings, 1947](https://www.usni.org/magazines/proceedings/1947/september/role-patrol-bombers) (ostrzał z km dla uciszenia dział, straty nad dobrze bronionymi statkami)

## Zgadnięte

- Kształt i rozstawienie nadbudówek, kominów, masztów i dział Kagerō: z ogólnej wiedzy o typie, bez planów i zdjęć. Barwy: szary kadłub, brązowe linoleum na pokładzie.
- Skład na luty 1944: wieża X jeszcze jest (na ocalałych okrętach zdejmowano ją w latach 1943–44), 13,2 mm przy mostku i 25 mm podwójne zamiast potrójnych.
- Granat 127 mm: opór, błędy zapalnika, 3 s nastawiania i odłamki (zostały po 8 cm, żeby trudność się nie zmieniła; prawdziwy był mocniejszy), słaby świecący ślad w locie, co czwarty zapalający.
- Bezpośrednie trafienie zawsze wybucha i zawsze niszczy; prawdziwy granat z samym zapalnikiem czasowym mógł przelecieć na wylot.
- Wybuch komór amunicyjnych: szansa 65 %, czas, wielkość ognia i dymu, siła podmuchu.
- Dane 13,2 mm (450 strz./min, magazynek 30, 800 m/s) są z pamięci, bez sprawdzonego źródła.
- Celność: wszystkie błędy celownika, wyprzedzenia i zapalnika; 20 s alarmu; odległości otwarcia ognia; zauważenie w nocy od 700 m.
- Odłamki: zasięg 45 m i ich liczba. Przygniatanie obsługi, szansa rannych przy dziale (6 % na bliskie trafienie), 40 s na zmianę obsługi.
- Wygląd: rozmiar i czas obłoczka (ok. 18 m, 17 s), jasność i wielkość smug (25 mm 2,2 razy większe niż nasze .50), dym przy lufie.
- Dźwięki uzbrojenia: opisy dla ElevenLabs i głośności; nieodsłuchane w grze.
- Trafienie 25 mm, 13,2 mm i odłamka w nas ma własny wygląd, dziurę, dźwięk i wstrząs (`EfektyWalki.OpisTrafienia`, `Uszkodzenia.DziuraPo`), wszystko zgadnięte;
  obrażenia i rany też (`Bronie.Obrazenia`: 25 mm mocniej niż 20 mm, 13,2 mm mocniej niż 7,7 mm; odłamek jak 7,7 mm).

## Zrzuty

`--ujecia_walki` ma klucze `dolot`, `na_okret`, `okret_kam`, `rozprysk`, `smugi` (opis w `GraUjeciaWalki.cs`).
