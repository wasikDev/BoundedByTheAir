# Kokpit w grze — elementy, instalacje, awarie, test dwóch pilotów (stan 2026-12-09)

**Od 2026-12-23: kokpit 1.0** (`game/assets/kokpit/KOKPIT_1_0.glb`), jeden moduł od GPT (Kokpit HD) przerobiony skryptem
`tools/models/kokpit_1_0.py`; zasady wyglądu i budowy: [STANDARD_WNETRZA.md](STANDARD_WNETRZA.md). Zawiera tablicę, pulpit, kwadrant,
ściany, fotele, podłogę, kolumny, wolanty i pedały (`PIV_KOLUMNA_*`, `PIV_WOLANT_*`, `PIV_PEDAL_*`); z `PBM3D_gra.glb` stary kokpit jest
wycięty, zostają tam oszklenie, ramy szyb i wycieraczki. Skala każdej tarczy i ruch wskazówki muszą się zgadzać: atlas rysuje
`tools/models/kokpit_1_0_tarcze.py` według wzorów z `Kokpit.cs`.
Osprzęt pulpitu (przełączniki, lampki, klucze, napisy): [PULPIT.md](PULPIT.md).
Historia: panel v1.2 i panele boczne v1.1 (skrypty `m05_31_*`, `m05_32_*`) oraz `rc5a_pedaly.py` są już nieużywane w kabinie pilotów.

Kod: `game/src/Sim/Kabina.cs` (lista elementów i wspólny stan), `game/src/Sim/Systemy.cs` (instalacje i awarie,
czyste C#, testowane w `testy/`), `game/src/Gra/Kokpit.cs` (ruch dźwigni, wskazówki, lampki, celowanie).

## Obsługa
- W fotelu widać kursor myszy (Alt trzymany = rozglądanie myszą); stojąc celownik na środku ekranu.
  Najedź na element (do 1,45 m od oczu; liczy się cała widoczna bryła przełącznika, `KokpitTrafienie.cs`) — nad kursorem pojawia się tabliczka: nazwa, miejsce, stan i podpowiedź.
- Kółko myszy przybliża i oddala widok (pole widzenia 15–70°, środkowy przycisk = bez przybliżenia).
- **LPM** przełącza (dwa stany) albo daje następny stan; **PPM** poprzedni stan. Przyciski chwilowe działają, póki trzymasz LPM.
- Dźwignie i gałki (przepustnice, obroty, trymery, pokrętła): **przeciągnij z LPM**; kółko w trakcie przeciągania = dokładne ustawianie.
- Osłony (chorągiewki, zrzut torped i flar, IFF): najpierw podnieś osłonę, dopiero potem przełącznik.
  Zamknięcie osłony cofa przełącznik.
- Klikać można stojąc obok — nie trzeba siedzieć. W fotelu działają też skróty: **Shift/Ctrl** przepustnice,
  **Y/H** obroty, **1/2/3** wybór silnika, **]/[** klapy (trzymasz DOWN/UP, puszczasz = OFF), **T/G**, **Z/X** trymery,
  **K** chorągiewka (podnosi też osłonę), **I** zapłon OFF/BOTH, **U** rozruch silnika (robi go mechanik).
- Lot testowy: **F6** losowe awarie wł./wył., **F7** awaria teraz, **F8** napraw wszystko, **F9** zimny samolot
  (wszystko wyłączone, jak na początku misji; szybki start z pracującymi silnikami: **F2** w trakcie lotu albo flaga `--start=gotowy`), **F10** telemetria (od 2026-12-23 domyślnie schowana), **N** czysty ekran (cały HUD), **F11** pokaż aktywne awarie (dla prowadzącego test).

## Instalacje (uproszczone, ale spójne z przyrządami)
- **Prąd 24 V**: dwie prądnice ładują powyżej 1300 obr/min silnika, akumulator 34 Ah. Obciążenie liczone z włączonych
  wyłączników (światła, radar, nadajniki, ogrzewanie szyby i pitota). Bez prądu nie działa silnik klap, pompy
  pomocnicze, autopilot, przyrządy elektryczne; akumulator rozładowuje się w kilkadziesiąt minut.
- **Podciśnienie** (pompy na obu silnikach) zasila sztuczne horyzonty, żyrokompas i autopilota. Spadek = przyrządy żyroskopowe dryfują.
- **Paliwo**: pompa napędzana przez silnik; gdy padnie, mechanik ustawia zawór silnika na HULL TANK i karmi go pompa przetłaczająca.
  Zbiorniki, zawory i pompy przetłaczające: [STANOWISKO_MECHANIKA.md](STANOWISKO_MECHANIKA.md).
  Bez ciśnienia silnik dławi się na większym gazie.
- **Olej**: ciśnienie zależy od obrotów i ilości oleju; przy wycieku po ok. 7 min spada ciśnienie, rośnie temperatura,
  a ok. minuty pracy bez oleju zaciera silnik (nie da się go już uruchomić).
- **Śmigła Curtiss Electric**: dźwigienka `SMIG_TRYB` w cztery strony: w górę AUTOMATIC (regulator), w dół MANUAL (stały skok), w bok DEC/INC R.P.M.
  Trzymanie INC/DEC dłużej niż ok. 20 s wybija bezpiecznik termiczny (pulpit 8) — wciśnij, żeby skasować.
  Chorągiewkowanie przyciskiem pod osłoną.
- **Klapy** elektryczne: przełącznik UP/OFF/DOWN, wyłącznik silnika klap `BEZP_KLAPY` (pulpit 25).
- **Autopilot Sperry A-3** (uproszczony): wymaga podciśnienia i prądu, odblokowania klatek żyroskopów
  `AP_KLATKA_K/H`, otwarcia zaworów, `AP_BLOKADA` i włącznika `AP`. Trzyma kurs z pokrętła `KURS_AP` i pochylenie z chwili włączenia,
  siłą najwyżej jednego pilota. Od 115 kt mocniej pracuje sterem wysokości, żeby pochylenie trzymać tak samo szybko jak wolno.
- **Rozruch**: zapłon BOTH, gałka PULL OFF wciśnięta, potem **U** albo polecenie dla mechanika — rozruch trwa kilka sekund.

## Losowe awarie
Pierwsza po 4–10 min lotu, kolejne co 7–15 min, najwyżej 3 naraz. Mechanik melduje objawy na dole ekranu.

| Awaria | Objaw | Co zrobić |
|---|---|---|
| Wyciek oleju L/P | spada ciśnienie oleju, rośnie temperatura | zdjąć moc, zchorągiewkować i wyłączyć silnik, zanim się zatrze |
| Pompa paliwa L/P | spada ciśnienie paliwa, silnik się dławi | mechanik: zawór silnika na HULL TANK |
| Prądnica L/P | jedna prądnica nie ładuje | nic, jeśli druga działa; obie = oszczędzać prąd |
| Pompa podciśnienia | podciśnienie poniżej ok. 3,2 inHg, horyzonty dryfują | latać na przyrządach elektrycznych/kompasie, AP nie ufać |
| Regulator śmigła L/P | rozbiegane obroty | DEC RPM kilka sekund, potem STAŁY SKOK albo chorągiewka |
| Silnik klap | wyskakuje wyłącznik klap przy ruchu | skasować wyłącznik, klapy krokami, albo lądować bez klap |
| Wyciek paliwa | paliwa ubywa szybciej | skrócić lot |
| Iskrownik L/P | silnik gorzej pracuje na BOTH, gaśnie na L | zapłon na R |

## Gra dwóch pilotów (Hamachi albo internet)
- Host: menu **Hostuj grę** (port **UDP 24680**). Drugi gracz: **Dołącz** i adres IP hosta.
- **Hamachi**: obaj w tej samej sieci Hamachi; drugi gracz wpisuje adres IPv4 hosta z Hamachi (25.x.x.x).
  Przy pierwszym uruchomieniu Windows zapyta o zaporę — trzeba **zezwolić** (sieci prywatne i publiczne),
  inaczej połączenie nie przejdzie. Bez Hamachi: przekierować UDP 24680 na routerze hosta.
- Host liczy fizykę i instalacje; drugi gracz wysyła swoje kliknięcia, host rozsyła wspólny stan kabiny.
  Każdy pilot widzi przełączniki i dźwignie przestawione przez drugiego. Wolanty są sprzężone, dźwignie wspólne.
- Obaj mogą klikać ten sam element — wygrywa ostatnia zmiana. Przyrządy obu stron pokazują ten sam stan samolotu.
- Sprawdzone 2026-12-09: dwie kopie gry na jednym komputerze (host + klient 127.0.0.1) — zmiany w obie strony docierają.
  Na Windowsie przez Hamachi jeszcze niesprawdzone.

## Znane braki
- Opisy przełączników: [NADRUKI_PILOTOW.md](NADRUKI_PILOTOW.md).
- Elementy bez działania w świecie mają na tabliczce dopisek „nieaktywny” (w tabeli niżej *nieaktywny*); od 2026-12-20 nie ma już żadnego martwego przełącznika w kabinie (zob. „Dorobione 2026-12-20”).
- Pochylenia reflektorków bocznych (`REFL_L_EL`, `REFL_P_EL`) nie da się jeszcze chwycić myszą — 114 ze 116 elementów jest klikalnych.

## Elementy pulpitu, tablicy i burt pilotów (118)
Tabela generowana: `cd game/testy && dotnet run -c Release -- kabina_md`.

| Id | Element | Stany / zakres | Domyślnie |
|---|---|---|---|
| `ZAP_L` | Zapłon silnika L (pulpit 1) | OFF / L (iskrownik lewy) / R (iskrownik prawy) / BOTH | BOTH |
| `ZAP_P` | Zapłon silnika P (pulpit 1) | OFF / L (iskrownik lewy) / R (iskrownik prawy) / BOTH | BOTH |
| `ZAP_GL` | Gałka PULL OFF — wyłącza zapłon obu silników (pulpit 1) | wciśnięta (zapłon działa) / WYCIĄGNIĘTA — zapłon odcięty | wciśnięta (zapłon działa) |
| `ATA_KANAL` | Nadajnik ATA — kanał (pulpit 2) | kanał 1 / kanał 2 / kanał 3 / kanał 4 | kanał 1 |
| `ATA_EMISJA` | Nadajnik ATA — rodzaj emisji (pulpit 2) | TONE (ton) / CW (telegrafia) / VOICE (głos) | VOICE (głos) |
| `ATA_ZAS` | Nadajnik ATA — TRANS. POWER, zasilanie (pulpit 2) | OFF / ON | ON |
| `FILTR` | Filtr pasma radia (pulpit 23) | VOICE / BOTH / RANGE | VOICE |
| `TEST_PALIWA` | Próba lampek poziomu paliwa TEST / NORMAL (pulpit 24) | puszczony / wciśnięty | puszczony |
| `ROZP_1` | Światło rozpoznawcze górne białe (UPPER) (pulpit 4) | ON (świeci stale) / OFF / SIGNAL (z klucza) | OFF |
| `ROZP_2` | Światło rozpoznawcze czerwone (pulpit 4) | ON (świeci stale) / OFF / SIGNAL (z klucza) | OFF |
| `ROZP_3` | Światło rozpoznawcze zielone (pulpit 4) | ON (świeci stale) / OFF / SIGNAL (z klucza) | OFF |
| `ROZP_4` | Światło rozpoznawcze bursztynowe (pulpit 4) | ON (świeci stale) / OFF / SIGNAL (z klucza) | OFF |
| `WYCIER_L` | Wycieraczka lewa (pulpit 5) | OFF / ON | OFF |
| `WYCIER_P` | Wycieraczka prawa (pulpit 5) | OFF / ON | OFF |
| `KLUCZ_SYG` | Klucz sygnałowy świateł rozpoznawczych (pulpit 16) | puszczony / wciśnięty | puszczony |
| `SW_PRZYRZ` | INSTRUMENT LIGHTS — lampy fluorescencyjne tablicy (pulpit 6) | OFF / ON | OFF |
| `SMIG_TRYB_L` | Przełącznik śmigła L (pulpit 7) | DEC. R.P.M. (w lewo: zwiększa skok) / MANUAL (w dół: stały skok) / AUTOMATIC (w górę: regulator) / INC. R.P.M. (w prawo: zmniejsza skok) | AUTOMATIC (w górę: regulator) |
| `SMIG_BEZP_L` | Bezpiecznik termiczny śmigła L (pulpit 8) — wciśnij, żeby skasować | WYSKOCZYŁ (pasek biało-czerwony) / w normie | w normie |
| `CHOR_OSL_L` | Klapka osłony chorągiewkowania L | zamknięta / podniesiona | zamknięta |
| `CHOR_L` | Chorągiewkowanie śmigła L (pulpit 17) (pod osłoną `CHOR_OSL_L`) | NORMAL / FEATHER | NORMAL |
| `AP_BLOKADA` | GYROPILOT — uchwyt sprzęgła autopilota (pulpit 20) | wciśnięty — OFF / WYCIĄGNIĘTY — ON (serwa sprzęgnięte) | wciśnięty — OFF |
| `PRZELICZNIK` | Przelicznik torpedowy — jasność podziałki (pulpit 19) | WYŁ. … wł., 100% | wł., 60% |
| `PRZELICZNIK_WL` | Przelicznik torpedowy — wyłącznik (pulpit 19) | ALT / ON | ALT |
| `FLARY_OSL_1` | Osłona zrzutu flary 1 | zamknięta / podniesiona | zamknięta |
| `FLARY_1` | Zrzut flary 1 (pulpit 22) (pod osłoną `FLARY_OSL_1`) | SAFE / ZRZUT | SAFE |
| `FLARY_OSL_2` | Osłona zrzutu flary 2 | zamknięta / podniesiona | zamknięta |
| `FLARY_2` | Zrzut flary 2 (pulpit 22) (pod osłoną `FLARY_OSL_2`) | SAFE / ZRZUT | SAFE |
| `BEZP_FLARY` | Wyłącznik automatyczny: zrzut flar (pulpit 25) | WYSUNIĘTY / wył. / wciśnięty / wł. | wciśnięty / wł. |
| `BEZP_PITOT_L` | Wyłącznik automatyczny: grzanie rurki Pitota lewej (pulpit 25) | WYSUNIĘTY / wył. / wciśnięty / wł. | wciśnięty / wł. |
| `BEZP_PITOT_P` | Wyłącznik automatyczny: grzanie rurki Pitota prawej (pulpit 25) | WYSUNIĘTY / wył. / wciśnięty / wł. | wciśnięty / wł. |
| `BEZP_TORPDIR` | Wyłącznik automatyczny: przelicznik torpedowy (pulpit 25) | WYSUNIĘTY / wył. / wciśnięty / wł. | wciśnięty / wł. |
| `BEZP_KLAPY` | Wyłącznik automatyczny: silnik klap (pulpit 25) | WYSUNIĘTY / wył. / wciśnięty / wł. | wciśnięty / wł. |
| `CHOR_OSL_P` | Klapka osłony chorągiewkowania P | zamknięta / podniesiona | zamknięta |
| `CHOR_P` | Chorągiewkowanie śmigła P (pulpit 21) (pod osłoną `CHOR_OSL_P`) | NORMAL / FEATHER | NORMAL |
| `KLAPY` | Klapy (pulpit 26) | UP / OFF / DOWN | OFF |
| `SMIG_TRYB_P` | Przełącznik śmigła P (pulpit 27) | DEC. R.P.M. (w lewo: zwiększa skok) / MANUAL (w dół: stały skok) / AUTOMATIC (w górę: regulator) / INC. R.P.M. (w prawo: zmniejsza skok) | AUTOMATIC (w górę: regulator) |
| `SMIG_BEZP_P` | Bezpiecznik termiczny śmigła P (pulpit 28) — wciśnij, żeby skasować | WYSKOCZYŁ (pasek biało-czerwony) / w normie | w normie |
| `SWIATLA_1` | Reflektor lądowania lewy (pulpit 18) | UP (chowa się) / OFF / DOWN (wysuwa się i świeci) | OFF |
| `SWIATLA_2` | Reflektor lądowania prawy (pulpit 18) | UP (chowa się) / OFF / DOWN (wysuwa się i świeci) | OFF |
| `SWIATLA_3` | Światła sekcji (pulpit 18) | BRT. (jasno) / OFF / DIM (słabo) | OFF |
| `SWIATLA_4` | Światła sekcji i szyku razem: stale, zgaszone, błyski (pulpit 18) | ON (stale) / OFF / FLASH (błyska) | ON (stale) |
| `SWIATLA_5` | Światła szyku (pulpit 18) | BRT. (jasno) / OFF / DIM (słabo) | OFF |
| `SWIATLA_6` | Światła kotwiczne (pulpit 18) | OFF / ON | OFF |
| `SWIATLA_7` | Światła pozycyjne skrzydeł (pulpit 18) | BRIGHT (jasno) / OFF / DIM (słabo) | OFF |
| `SWIATLA_8` | Światło pozycyjne ogona (pulpit 18) | BRIGHT (jasno) / OFF / DIM (słabo) | OFF |
| `PODSW_DOL` | LOWER PANEL LIGHTS — podświetlenie pulpitu (pulpit 9) | WYŁ. … wł., 100% | WYŁ. |
| `PODSW_GORA` | UPPER PANEL LIGHTS — podświetlenie góry pulpitu i tablicy (pulpit 30) | WYŁ. … wł., 100% | WYŁ. |
| `REFL_JASN_L` | PILOT SPOTLIGHT — jasność reflektorka lewego (pulpit 11) | WYŁ. … wł., 100% | wł., 100% |
| `REFL_JASN_P` | CO-PILOT SPOTLIGHT — jasność reflektorka prawego (pulpit 31) | WYŁ. … wł., 100% | wł., 100% |
| `GNIAZDO_L` | Gniazdo UTILITY 1. pilota — kombinezon grzewczy (pulpit 10) | OFF / ON | OFF |
| `GNIAZDO_P` | Gniazdo UTILITY 2. pilota — kombinezon grzewczy (pulpit 10) | OFF / ON | OFF |
| `BEZP_REFL` | Wyłącznik automatyczny: reflektory lądowania (pulpit 12) | OFF / ON | ON |
| `BEZP_SWIATLA` | Wyłącznik automatyczny: światła zewnętrzne (pulpit 12) | OFF / ON | ON |
| `BEZP_TABLICA` | Wyłącznik automatyczny: oświetlenie tablicy i pulpitu (pulpit 12) | OFF / ON | ON |
| `BEZP_PRZYRZ` | Wyłącznik automatyczny: przyrządy elektryczne pilotów (zakrętomierze, temp., wys. radiowy, kompasy zdalne) (pulpit 12) | OFF / ON | ON |
| `BEZP_TORP` | Wyłącznik automatyczny: przewody torped (pulpit 12) | OFF / ON | ON |
| `AP` | Wyłącznik autopilota (pulpit 29) | OFF / ON | OFF |
| `KAMERA` | Kamera torpedowa (pulpit 33) | OFF / ON | OFF |
| `KLUCZ_TORP` | Gniazdo klucza odpalania torpedy (pulpit 13) | pusto / klucz włożony | pusto |
| `KLUCZ_BOMB` | Gniazdo klucza odpalania bomb (pulpit 32) | pusto / klucz włożony | pusto |
| `TORP_OSL_1` | Osłona zrzutu torpedy L | zamknięta / podniesiona | zamknięta |
| `TORP_1` | Zrzut torpedy L (pulpit 14) (pod osłoną `TORP_OSL_1`) | SAFE / ZRZUT | SAFE |
| `TORP_OSL_2` | Osłona zrzutu torpedy P | zamknięta / podniesiona | zamknięta |
| `TORP_2` | Zrzut torpedy P (pulpit 14) (pod osłoną `TORP_OSL_2`) | SAFE / ZRZUT | SAFE |
| `ICS_1` | Interkom: głośność 1. pilota (pulpit 15) | 0% … 100% | 60% |
| `ICS_2` | Interkom: głośność 2. pilota (pulpit 15) | 0% … 100% | 60% |
| `ICS_SUWAK` | Interkom: suwak położeń pilotów 1–4 (pulpit 15) | 1 — 1. pilot na radiostacji ATA, 2. pilot na interkomie / 2 — 1. pilot na interkomie, 2. pilot na radiostacji ATA / 3 — obaj na interkomie, słychać też ATA / 4 — obaj tylko na interkomie | 3 — obaj na interkomie, słychać też ATA |
| `ODB_B` | Interkom: RECEIVER B — odbiornik radiooperatora w słuchawkach pilotów (pulpit 15) | OUT / IN (położenia 1–3) | OUT |
| `ICS_PRZYCISK` | Interkom: RADIOMAN RECALL — wezwanie radiooperatora (pulpit 15) | puszczony / wciśnięty | puszczony |
| `TRYM_W` | Trymer steru wysokości (koło przy pilocie) | nos w dół 100% … nos w górę 100% | neutralnie |
| `TRYM_L` | Trymer lotek (koło przy pilocie) | w lewo 100% … w prawo 100% | w prawo 8% |
| `TRYM_K` | Trymer steru kierunku (koło przy 2. pilocie) | w lewo 100% … w prawo 100% | neutralnie |
| `PRZEP_L` | Przepustnica L (kwadrant) | IDLE … 100% | 5% |
| `PRZEP_P` | Przepustnica P (kwadrant) | IDLE … 100% | 5% |
| `OBR_L` | Regulator obrotów śmigła L (kwadrant) | 1200 obr/min … 2800 obr/min | 2800 obr/min |
| `OBR_P` | Regulator obrotów śmigła P (kwadrant) | 1200 obr/min … 2800 obr/min | 2800 obr/min |
| `TARCIE` | Gałka tarcia dźwigni (kwadrant) | 0% … 100% | 30% |
| `TARCIE_ZW` | Sprzęgło zwalniania tarcia (kwadrant) | tarcie działa / tarcie zwolnione | tarcie działa |
| `ARA1_STROJ` | Odbiornik ARA 1 — strojenie (kwadrant) | 190 kHz … 550 kHz | 298 kHz |
| `ARA1_A` | Odbiornik ARA 1 — głośność | 0% … 100% | 50% |
| `ARA1_B` | Odbiornik ARA 1 — tryb | CW / MCW / VOICE | MCW |
| `ARA2_STROJ` | Odbiornik ARA 2 — strojenie (kwadrant) | 190 kHz … 550 kHz | 298 kHz |
| `ARA2_A` | Odbiornik ARA 2 — głośność | 0% … 100% | 50% |
| `ARA2_B` | Odbiornik ARA 2 — tryb | CW / MCW / VOICE | MCW |
| `ZEGAR` | Zegar — nastawa (tablica 25) | obróć, żeby przestawić … obróć, żeby przestawić | obróć, żeby przestawić |
| `KURS_AP` | Żyrokompas — indeks kursu autopilota (tablica 6) | kurs 000° … kurs 360° | kurs 070° |
| `BARO_L` | Wysokościomierz pilota — nastawa ciśnienia (tablica 20) | 28.50 inHg … 31.00 inHg | 29.92 inHg |
| `BARO_P` | Wysokościomierz 2. pilota — nastawa ciśnienia (tablica 13) | 28.50 inHg … 31.00 inHg | 29.92 inHg |
| `RA_PROG` | Próg wysokościomierza radiowego (tablica 16) | 0 ft … 500 ft | 50 ft |
| `RA_ZAKRES` | Zakres wysokościomierza radiowego (tablica 17) | 0–400 ft / 0–4000 ft | 0–400 ft |
| `AP_KLATKA_K` | Blokada żyroskopu kursu autopilota (tablica 26) | CAGED (zablokowany) / UNCAGED | CAGED (zablokowany) |
| `AP_KLATKA_H` | Blokada horyzontu autopilota (tablica 29) | CAGED (zablokowany) / UNCAGED | CAGED (zablokowany) |
| `AP_ZAWOR_1` | Zawór prędkości serwa lotek (tablica 27) | zamknięty … otwarty 3.0 obrotu | zamknięty |
| `AP_ZAWOR_2` | Zawór prędkości serwa steru wysokości (tablica 27) | zamknięty … otwarty 3.0 obrotu | zamknięty |
| `AP_ZAWOR_3` | Zawór prędkości serwa steru kierunku (tablica 27) | zamknięty … otwarty 3.0 obrotu | zamknięty |
| `DRZWI_BOMB` | Ręczny przełącznik drzwi komór bombowych (tablica 22) | DOORS / EMERGENCY | DOORS |
| `RYGIEL_BOMB` | Blokada wyrzutników bomb (tablica 18) | LOCK (dźwignia w dół) / UNLOCK (dźwignia w górę) | UNLOCK (dźwignia w górę) |
| `RYGIEL_TORP` | Blokada wyrzutników torped (tablica 18) | LOCK (dźwignia w dół) / UNLOCK (dźwignia w górę) | UNLOCK (dźwignia w górę) |
| `ZRZUT_AWAR` | Ręczny awaryjny zrzut (tablica 24) | wsunięty / WYCIĄGNIĘTY | wsunięty |
| `REFL_L` | Reflektorek lewy — wyłącznik | OFF / ON | OFF |
| `REFL_L_AZ` | Reflektorek lewy — obrót | -60° … 60° | 0° |
| `REFL_L_EL` | Reflektorek lewy — pochylenie | -20° … 70° | 0° |
| `STACJA_L` | Stanowisko interkomu lewy — głośność | 0% … 100% | 50% |
| `TECZKA_L` | Teczka z dokumentami (lewa ściana) | zamknięta / otwarta | zamknięta |
| `REFL_P` | Reflektorek prawy — wyłącznik | OFF / ON | OFF |
| `REFL_P_AZ` | Reflektorek prawy — obrót | -60° … 60° | 0° |
| `REFL_P_EL` | Reflektorek prawy — pochylenie | -20° … 70° | 0° |
| `STACJA_P` | Stanowisko interkomu prawy — głośność | 0% … 100% | 50% |
| `TECZKA_P` | Teczka na mapy (prawa ściana) | zamknięta / otwarta | zamknięta |
| `IFF_OSL_1` | IFF — osłona przełącznika 1 | zamknięta / podniesiona | zamknięta |
| `IFF_1` | IFF — przełącznik 1 (zasilanie) (pod osłoną `IFF_OSL_1`) | OFF / ON | OFF |
| `IFF_OSL_2` | IFF — osłona przełącznika 2 | zamknięta / podniesiona | zamknięta |
| `IFF_2` | IFF — przełącznik 2 (nadawanie) (pod osłoną `IFF_OSL_2`) | OFF / ON | OFF |
| `IFF_OSL_3` | IFF — osłona przełącznika 3 | zamknięta / podniesiona | zamknięta |
| `IFF_3` | IFF — przełącznik 3 (DESTRUCT) (pod osłoną `IFF_OSL_3`) | OFF / ON | OFF |
| `IFF_TRYB` | IFF — tryb | 1 / 2 / 3 / 4 | 1 |
| `PODKLADKA_L` | Podkładka z checklistą (lewa burta, pilot) — klik: kolejna strona, po ostatniej chowa (jak kropka) | puszczony / wciśnięty | puszczony |
| `PODKLADKA_P` | Podkładka z checklistą (prawa burta, drugi pilot) — klik: kolejna strona, po ostatniej chowa (jak kropka) | puszczony / wciśnięty | puszczony |

## Dźwięki elementów (2026-12-13)

Każda zmiana elementu kabiny gra krótki dźwięk z miejsca elementu (`src/Gra/KokpitDzwieki.cs`, próbki z
`Synteza.Klikniecie`): dźwigienka, zapadka pokrętła/przełącznika obrotowego, przycisk, osłona, dźwignia kwadrantu
(co 1/8 zakresu), tik pokrętła ciągłego (co 1/24) i koła trymera (co 1/60). Szyna „Efekty”. Wyzwalaczem jest zmiana
stanu kabiny, więc słychać też ruchy innych graczy w pobliżu, bez dodatkowego ruchu w sieci. Więcej niż 6 zmian
w jednej klatce (reset, dołączenie do gry) = cisza. Odsłuch: `testy: dotnet run -c Release -- kliki _ kliki.wav`.

## Dorobione 2026-12-19 (PR 152): reszta pulpitu pilotów
- **Uzbrojenie** (`Sim/SystemyUzbrojenie.cs`, `Gra/UzbrojenieWizual.cs`): 2 torpedy Mk 13 na belkach między kadłubem a gondolą, 4 bomby 500 lb na dolnych zaczepach komór w gondolach (4 zaczepy na komorę, górne puste). Wygląd komór, drzwi L/P i ładunku: `Gra/KomoryBombowe.cs`, model `KOMORY_BOMBOWE.glb` z `tools/models/komory_bombowe.py`; otwór w gondoli wycina `samolot.gdshader`. Flaga zrzutów `--drzwi_bomb=0..1`.
  Torpeda: klucz w gnieździe (pulpit 13) + osłona + ZRZUT (pulpit 14). Dobry zrzut do 800 ft i 200 kt; bieg 33,5 kt, 6300 jardów,
  uzbraja się po 350 m. Bomby od pilotów tylko salwą: gałka awaryjnego zrzutu (tablica 24); blokada wyrzutników RACK LOCK BOMB / TORP. (tablica 18) musi być w górze (UNLOCK, tak jest domyślnie); z kluczem bomb (pulpit 32) uzbrojone.
  Od 2026-12-22 bombardier ma własną tablicę bomb — zob. `STANOWISKO_BOMBARDIERA.md`.
  Drzwi komór otwierają się same (3 s) albo od razu na EMERGENCY (tablica 22). Torpeda 0,7, bomba 0,4, bliski wybuch 0,12 —
  od 1,0 okręt tonie (ok. 3 min). Torpedy wymagają wyłącznika TORP. LEADS (`BEZP_TORP`, pulpit 12). Kamera (pulpit 33) i przelicznik (pulpit 19) dopisują wynik/wyprzedzenie do meldunku.
- **Światła zewnętrzne** (`Gra/SwiatlaZewnetrzne.cs`, pulpit 18): reflektory lądowania `SWIATLA_1/2` UP/OFF/DOWN (DOWN wysuwa je w ok. 5 s i zapala),
  światła sekcji `SWIATLA_3` i szyku `SWIATLA_5` BRT/OFF/DIM ze wspólnym ON/OFF/FLASH `SWIATLA_4`, kotwiczne `SWIATLA_6`, pozycyjne skrzydeł i ogona
  `SWIATLA_7/8` BRIGHT/OFF/DIM. Bezpieczniki: `BEZP_REFL` i `BEZP_SWIATLA` (pulpit 12).
  Rozpoznawcze `ROZP_1…4` (pulpit 4) ON / OFF / SIGNAL; SIGNAL świeci tylko przy wciśniętym kluczu (pulpit 16). Rozmieszczenie przypuszczalne.
- **Odbiorniki ARA** (`Gra/DzwiekAra.cs`): słuchawki pilotów, zasilanie `FE_RADIO` i obwód L8 u mechanika, BZ 355 kHz MCW, nadawanie okrętu 380–520 kHz, filtr pasma.
- **Tarcie kwadrantu**: gałka spowalnia przeciąganie dźwigni gazu/obrotów; poniżej 25 % (albo sprzęgło zwolnione) dźwignie pełzną do tyłu.
- **Checklisty** (`Gra/Checklisty.cs`): klawisz L, rozruch stanowiska z odhaczaniem + fazy lotu dla pilotów i mechanika.

## Dorobione 2026-12-19: ostatnie martwe przełączniki (`Sim/SystemyPulpit.cs`, `Gra/PulpitEkran.cs`, `Gra/GraCelownik.cs`)
- **ATA** (pulpit 2): głos z drugiej strony w słuchawkach pilotów (tylko piloci w fotelach widzą „Słuchawki ATA…”). Wymaga TRANS. POWER
  (`ATA_ZAS`), rodzaju emisji VOICE, `FE_RADIO` i obwód L8 u mechanika, prądu, głośności > 5 % i położenia suwaka interkomu z radiostacją. Zasięg = radiohoryzont (antena wieży 100 ft). Kanał 1 wieża: zgoda na start, „w powietrzu”,
  zgoda na wodowanie z wiatrem, morzem i **QNH**; kanał 2 patrol (co 5–10 min wiadomości i ostrzeżenia); kanał 3 tender (boja);
  kanał 4 awaryjny. Głos załogi nadal przez Discord.
- **QNH**: każda misja ma ciśnienie przy bazie 29,72–30,12 inHg (w rozkazie i od wieży). Wysokościomierze pokazują
  wysokość + (nastawa − QNH)·1000 ft — przy 29,92 i innym QNH kłamią, aż pilot przestawi gałkę.
- **Interkom** (pulpit 15): suwak 1–4 mówi, kto z pilotów jest na interkomie, a kto na radiostacji ATA (tabliczki 1ST PILOT / 2ND PILOT obok). Domyślnie 3.
  Pilot na ATA nie słyszy załogi i nie nadaje przyciskiem na wolancie. RADIOMAN RECALL = brzęczyk tylko u radiooperatora. RECEIVER B (położenia 1–3)
  daje pilotom w słuchawki to, co słyszy radiooperator. Zasilanie: obwód D9 mechanika. Głośność pilota = ICS_1 × STACJA_L, drugiego ICS_2 × STACJA_P.
- **IFF**: przełącznik 1 zasilanie (obwód D9), 2 nadawanie, tryb = kod dnia z rozkazu (1–4), 3 DESTRUCT niszczy urządzenie na resztę lotu.
  Po kontakcie, wracając w 25 Mm od bazy, baza sprawdza IFF; bez poprawnej odpowiedzi — alarm (odwołany, gdy IFF odpowie).
- **Szyby**: woda z rozbryzgu przy rozbiegu (12–80 kt) i z chmur nad 0 °C, szron w chmurze poniżej 0 °C. Wycieraczki (pulpit 5, prąd)
  zbierają wodę; szron zdejmuje ciepłe powietrze z nagrzewnicy mechanika przez wywietrznik na prawej burcie (grzania szyb prądem PBM-3D nie ma). Pilot widzi krople/szron i pióra wycieraczek
  na ekranie (model gry nie ma jeszcze wycieraczek `PIV_WYCIER_*` — są dopiero w RC4); silnik wycieraczek słychać.
- **Rurka Pitota**: w chmurze poniżej 0 °C bez grzania zamarza w ok. 1,5 min — prędkościomierz opada do zera; grzanie odtyka w ok. 20 s.
  Są dwie rurki z osobnymi bezpiecznikami `BEZP_PITOT_L/P` (pulpit 25): lewa dla 1. pilota, prawa dla 2. pilota.
- **Gniazda UTILITY** (`GNIAZDO_L/P`, pulpit 10): kombinezony grzewcze pilotów, każdy osobno (15 A); w kabinie poniżej 5 °C bez nich piloci meldują zimno.
- **Światło pulpitu i tablicy**: `BEZP_TABLICA` (PANEL LIGHTS, pulpit 12) obok obwodu D1 mechanika. LOWER / UPPER PANEL LIGHTS (9, 30) oświetlają pulpit,
  INSTRUMENT LIGHTS `SW_PRZYRZ` (6) lampy fluorescencyjne tablicy, SPOTLIGHT `REFL_JASN_L/P` (11, 31) ściemniają reflektorki pilotów.
- **Celownik bombowy i P.D.I.**: prąd daje MASTER na tablicy bomb i obwód D8 mechanika. Pulpit PBM-3D ma w miejscach 34 i 35 zaślepki, piloci nic tu nie włączają. P.D.I. to na razie zegar na ekranie pilota,
  bo tablica w modelu nie ma P.D.I. Bombardier (fotel w dziobie) wciska **B** — widok przez okular pod dziobem, mysz = linia celowania,
  kółko = powiększenie, **LPM** zaznacza cel na wodzie (w 120 m od okrętu — celownik śledzi okręt), **PPM** kasuje. Celownik liczy punkt
  upadku tym samym modelem co lot bomb, pokazuje poprawkę kursu (P.D.I. i linia dryfu), ok. 8 s przed zrzutem otwiera drzwi komór
  i zrzuca serię z interwałomierza (domyślnie **parę**), gdy punkt upadku dojdzie do celu. Od 2026-12-22 tablica bomb musi być przygotowana
  (MASTER, szyny, zamki, AUTO.; `STANOWISKO_BOMBARDIERA.md`). Mija cel o > 400 m w bok — nie zrzuca.
  Bez klucza bomb (pulpit 32) i zapalników NOSE & TAIL bomby idą na bezpiecznik. Uproszczenia: celownik nie zna wiatru — bomby też go nie czują (jak w grze od PR 152).
- Reszta (D8–D10, gniazda słuchawek, DZ_AUDIO, LM-7, GO9_S*, RADAR_SW_5 i pokrętła 9–10) — zob. „Dorobione 2026-12-20”.

## Dorobione 2026-12-20: ostatnie martwe przełączniki i podkładki
Wszystkie opisy skutków to **założenia gry (C)** — instrukcje obsługi tych elementów nie ma; wypisane wprost, żeby user mógł je zmienić.
- **D8–D10 (tablica mechanika)**: D8 = celownik bombowy i P.D.I., D9 = interkom, IFF i radio pilotów ATA/ARA, D10 = wycieraczki,
  grzanie Pitota, gniazda pilotów. Wyłączony obwód odcina te elementy (jak pozostałe obwody). Nie wybijają się losowo.
- **Gniazda PHONES** (`RAX_*_GNIAZDO`): słuchawki radiooperatora słyszą odbiornik tylko z wtyczką w gnieździe (domyślnie włożona) i na TEL B.
- **DZ AUDIO**: OFF = DZ nie gra w słuchawkach (szum, stacja); namiar ramą działa dalej. Domyślnie ON (wcześniej martwy OFF).
- **GO-9, pokrętła pomocnicze**: położenie 1 = fabryczne. M.O., I.P.A., sprzężenie, obciążenie, zakresy stopnia mocy/generatora, zakres: każde
  odchylenie odejmuje 10 % prądu anteny. Nastawy kanałów 2–4 rozstrajają stopień mocy tego kanału (przesuwają optimum pokrętła mocy o 0,04 na pozycję).
  Przełącznik miernika sekcji 1: prąd anteny / anody / siatki. S3_DOL_1 = ton podsłuchu klucza (700/550/850 Hz), S3_DOL_2 = głośność podsłuchu
  (głośny/cichy/wyłączony), S3_DOL_SW = sztuczna antena (test — nic nie idzie w eter).
- **LM-7**: tarcza falomierza w zakresie 1 = 400–5000 kHz, 2 = 5000–10000 kHz; przy kluczowanym GO-9 i tarczy w oknie ±15 kHz (kwarc ON: ±6 kHz,
  korektor przesuwa odczyt ±20 kHz) pojawia się komunikat „LM-7: rezonans…”. Pobór 2 A.
- **Radar**: SW_5 AFC = szersze okno strojenia (sigma 0,20 zamiast 0,12; echo okrętu w oknie ±0,24 zamiast ±0,15 skali). POKR_9 otwarty środek =
  dziura bez ech i szumu o promieniu do 15 % zakresu (domyślnie wył.). POKR_10 sektor = antena omiata tylko wycinek przed dziobem (±27° przy
  maksimum, ta sama prędkość kątowa, wahadło „piłą”), echo poza sektorem nie jest malowane ani przekazywane klawiszem B.
- **Podkładki z checklistą** (`PODKLADKA_L/P`): deska z papierem na burtach przy fotelach pilotów (x ±1,075, h 3,30, s 3,78 — miejsce zgadnięte,
  do sprawdzenia w Godocie); klik = kolejna strona (jak kropka), po ostatniej chowa. Nowa strona pilotów „PULPIT: SZYBY, ŁĄCZNOŚĆ, ŚWIATŁA”.
- Test: `dotnet run -c Release -- przelaczniki`.

## Sprawdzanie klikalności

`Godot --headless --path game -- --solo --audyt-klikow=plik.tsv` liczy dla każdego elementu i fotela, jaka część widocznej bryły łapie
klik i co łapie zamiast niej; `plik.tsv.wolne` wymienia ruchome węzły modelu bez elementu gry. `--stary-klik` włącza dawne celowanie w punkt
(do porównań).

`--stary-zapas` cofa samo wyśrodkowanie zapasu. Promień kliku wychodzi z prawdziwej kamery: przy przeciążeniu 1,2–1,4 g głowa siada
o 16–27 mm i dawny promień (z nieruchomych oczu) trafiał o tyle wyżej niż kursor, więc trzeba było klikać poniżej przełącznika.

## Osprzęt przy fotelach pilotów (2026-12-23, `Sim/KabinaPiloci.cs`, `Gra/KokpitPiloci.cs`)

Od 2026-12-27 w układzie PBM-3D: model i źródło w [BOKI.md](BOKI.md). Każdy pilot ma własny komplet:

| Element | Id (`_L` / `_P`) | Działanie |
|---|---|---|
| Wywietrznik (tylko prawa burta) | `NAWIEW_P` | otwarty przyspiesza odszranianie szyb ciepłym powietrzem z nagrzewnicy (zamknięty: 20 % tempa) |
| Skrzynka interkomu, gałka | `STACJA` | głośność interkomu i odbiorników ARA w słuchawkach (ARA pełna od połowy skali) |
| Skrzynka interkomu, wtyczki | `WTYK_TEL`, `WTYK_MIC` | bez wtyczki słuchawek nie słychać ARA ani brzęczyka; bez mikrofonu przycisk na wolancie nie nadaje |
| Czerwony przycisk na wolancie | `WOLANT_PRZYCISK` | nadawanie przez interkom; działa, gdy suwak interkomu nie stawia tego pilota na ATA |
| SPOTLIGHT, oprawa lampki | `REFL_…_EL` | pochylenie; obrót (`REFL_…_AZ`) łapie się za wspornik |
| Klamki prowadnicy okna | `SZYBKA` | przesuwają boczną szybkę |

Przypuszczenia: podział ról wtyczek, wpływ wywietrznika na szron, jedna gałka dla interkomu i ARA; reszta w [BOKI.md](BOKI.md). Bez funkcji zostają:
dźwignia przy siedzisku fotela, okrągłe dysze nisko na burtach i trzy czarne gałki na burcie za fotelami.

## Wieżyczki (2026-12-27, `Sim/KabinaWieze.cs`, `Gra/KokpitWieze.cs`, `Gra/GraWiezyczki.cs`)

Źródło: AN 01-35EE-1, s. 67, 72 (rys. 61) i 75. Te same funkcje w dziobowej, grzbietowej i ogonowej (`WZ_BOW_…`, `WZ_DORSAL_…`, `WZ_TAIL_…`):

| Element | Napis | Domyślnie | Wyłączony |
|---|---|---|---|
| `BLOKADA` | LANDING LOCK | odblokowana | lufy zablokowane; wchodzi tylko przy lufach złożonych i poziomych (±7°) |
| `ZASIL` | MAIN POWER | ON | nic nie działa, gaśnie czerwona lampka |
| `POMPA` | PUMP | ON | wieżyczka dobiega i staje, ciśnienie powoli spada |
| `CELOWNIK` | GUN SIGHT | ON | siatka celownika gaśnie |
| `BRON` | GUNS | ON | spust nie działa |
| `LAMPA` | DOME LIGHT | OFF | lampka nad skrzynkami |
| `ZAWOR` | GUN CHARGER: SAFE / FIRE | FIRE | SAFE: po wciśnięciu gałki zamki zostają z tyłu |
| `NAPNIJ` | czarna gałka zaworu (wciskana) | puszczona | napina oba km naraz ciśnieniem z instalacji |
| `LUSKA_L`, `LUSKA_P` | okna LEFT GUN, RIGHT GUN | | kliknięcie wyjmuje utkwioną łuskę, tylko przy zamku z tyłu |

- Alt (trzymany) = puszczony czuwak rękojeści: pompa i lufy stają, spust jest martwy, LPM klika środkiem ekranu. Bez Altu LPM tylko strzela.
- Bot, który siada do wyłączonej wieżyczki, sam załącza ją po kolei (co 0,7 s). Lampki nie rusza.
- `BOM_JB_WIEZYCZKA` na skrzynce bombardiera odcina prąd wieżyczki dziobowej.
- Model: `PLYTY_WIEZ.glb` (`tools/models/wiezyczki_plyty.py`), farby KP_* z kokpitu, lakier krepowany z radia.
- Zgadnięte: układ dla ogonowej (rysunek PBM-3D jest tylko dla grzbietowej), wymiary i pochylenie skrzynek, skala ciśnieniomierza 0–1500 psi, dźwignia blokady na lewej
  skrzynce i jej tabliczka, pałąki przy GUNS, trasy przewodów,
  tempo wzrostu i ucieczki ciśnienia, tolerancja blokady. Przyciski RESET to na razie atrapy, a brak blokady przy starcie i wodowaniu nic nie psuje.
- Napinanie i zacięcia (AN 01-35EE-1, s. 67: zawór nad lewym kolanem, SAFE zostawia zamek z tyłu do usunięcia zacięcia; `Sim/Km.cs`):
  każda lufa zacina się osobno, druga strzela dalej. Niewypał usuwa samo napięcie (R albo gałka). Urwana łuska: SAFE, gałka, łuska ręką, FIRE, gałka.
  Taśma założona po opróżnieniu też czeka na napięcie. Jedno napięcie bierze 13% ciśnienia, poniżej 55% gałka nie działa.
- Zgadnięte przy napinaniu: kształt zaworu i okien komór (instrukcja ich nie rysuje), czasy (0,9 s napięcie, 1,5 s łuska, bot 7 s), udział łusek (25%, przy gorącej lufie 45%), pobór ciśnienia.

### Wieżyczka dziobowa (2026-12-28, `Gra/WiezyczkaDziobowa.cs`)

- Model z wnętrzem od GPT (`WIEZ_BOW.glb`, `tools/models/wiezyczka_dziobowa.py`): kula z ramami, 13 tafli, siedzisko, rękojeści, celownik, własna płyta przełączników
  wg AN 01-35ED-1, rys. 58 (Martin 250SH-1A). Km z `KM_M2.glb`, okna komór i zawór napinania z `PLYTY_WIEZ.glb`. Skrypt dokłada zacienienie, przetarcia i farby kokpitu.
- Id przełączników bez zmian. Napisy z rysunku: `ZASIL` = MAIN POWER, `BRON` = GUN, `CELOWNIK` = SIGHT, `LAMPA` = SPOT LIGHT, `POMPA` = cięgno PUMP MOTOR (ON PULL, OFF PUSH).
  `BLOKADA` to czerwona dźwignia przy lewym łożu. UTILITY RECEPT., CAMERA, bezpieczniki i pompa ręczna (prawa strona) są atrapami.
- Cała kula obraca się razem ze strzelcem. Przy strzale cofają się same km, bo kula ma od kadłuba 4 mm luzu.
- **Ogranicznik opuszczania** (`NapedWiezy.DolDziobowej`): przy dawnych −33° lufy wchodziły w poszycie nosa. Zmierzone na siatkach gry: styk na wprost od −30,5°, przy azymucie 60° od −27°,
  70° od −17,5°, 79° od −5°. Teraz lufy stają ok. 1° wcześniej: −29,5° do azymutu 54°, potem krzywka do −4,2° przy 79°. Bot celuje w tych samych granicach.
- Szyba pancerna przed strzelcem stoi wewnątrz kopuły: bez deszczu, szronu i chlustów (dotyczy też grzbietowej i ogonowej).
- Pancerz ciała w `Sim/Pancerz.cs` jedzie teraz z kulą i ma 40 × 20 cm, żeby się w niej zmieścić.
- Zgadnięte: sam ogranicznik (instrukcja go nie opisuje, wynika z naszej bryły), wymiary płyty ciała, poza strzelca i jego skala 0,9 (zwykła postać nie mieści się pod szkłem),
  wychylenie rękojeści do 8°, miejsca ciśnieniomierza, pompy ręcznej i podnóżka, dwie dźwigienki GUN i SIGHT zamiast jednej z rysunku, skala 0–1500 psi.

### Wieżyczka grzbietowa (2026-12-30, `Gra/WiezyczkaGrzbietowa.cs`)

- Model od GPT (`WIEZ_DORSAL.glb`, `tools/models/wiezyczka_grzbietowa.py`), Martin 250CH-1: kopuła z 20 taflami, kołnierz na dachu, ramiona z napędami, kosz ze skrzynkami
  amunicji i podnóżkami, składany fotel, rękojeści. Km i celownik z `KM_M2.glb`, płyty przełączników, zawór i okna komór z `PLYTY_WIEZ.glb`; id przełączników, napęd, napinanie i zacięcia bez zmian.
- Osie jak dotąd: azymut (0; 4,135; 14,360), podniesienie (0; 4,600; 14,360), 360°, −20…+80°.
- Kopuła, ramy, szkło i kołyski siedzą w dawnych węzłach `WIEZ_DORSAL_AZ`, `SZYBY_WIEZ_DORSAL_AZ`, `WIEZ_DORSAL_EL`, więc działają dziury, pęknięcia, krople i urwania.
  Kosz i fotel wiszą pod AZ, rękojeści i wspornik płyt pod EL. Przesłony szczelin i giętkie rynny taśm liczy kod przy każdej zmianie podniesienia.
- Pusty fotel jest złożony w dół wokół lewej szyny, zajęty (także przez odpoczywającego bota) podniesiony. Rękojeści wychylają się jak w dziobowej, dłonie strzelca idą za nimi.
- Zawór napinania przesunięty do (−0,255; −0,307; −0,017) od osi luf, bo w starym miejscu wchodziłby w oparcie i pierścień. Przy strzale cofają się same km.
- Zgodne z AN 01-35EE-1, s. 72 i rys. 61: dwa stopnie i pokrywy skrzynek pod nogami, fotel podnoszony do prawej szyny, pompa z lewej, płyta z prawej, spusty z przodu rękojeści, czuwak pod bokiem dłoni.
  Typu 250CH-1 ta instrukcja nie podaje, jest w AN 01-35ED-1 (PBM-5).
- Zgadnięte: krzywizna i podział kopuły, przekroje ram i ramion, wymiary kosza, napędy, kształt rękojeści, samoczynne składanie fotela, biodra strzelca 11 cm za osią i odchylenie 7°,
  położenie dłoni. KAMERA i jej przełącznik z instrukcji: brak.
