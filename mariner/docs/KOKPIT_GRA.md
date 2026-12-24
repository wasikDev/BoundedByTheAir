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
- **Paliwo**: pompa napędzana przez silnik + elektryczna pompa w skrzydle (booster). Booster włącza mechanik
  przełącznikiem `FE_BOOST_L/P` (rys. 28-4); `BEZP25_2/3` u pilotów to tylko bezpieczniki obwodu (domyślnie wciśnięte),
  ich przypisanie jest **założeniem gry**. Zbiorniki, zawory i pompy przetłaczające: [STANOWISKO_MECHANIKA.md](STANOWISKO_MECHANIKA.md).
  Bez ciśnienia silnik dławi się na większym gazie.
- **Olej**: ciśnienie zależy od obrotów i ilości oleju; przy wycieku po ok. 7 min spada ciśnienie, rośnie temperatura,
  a ok. minuty pracy bez oleju zaciera silnik (nie da się go już uruchomić).
- **Śmigła Curtiss Electric**: przełącznik `SMIG_TRYB` — AUTOMAT (regulator), STAŁY SKOK, INC/DEC RPM.
  Trzymanie INC/DEC dłużej niż ok. 20 s wybija bezpiecznik termiczny (pulpit 8) — wciśnij, żeby skasować.
  Chorągiewkowanie przyciskiem pod osłoną.
- **Klapy** elektryczne: przełącznik UP/OFF/DOWN, wyłącznik silnika klap `BEZP25_1`.
- **Autopilot Sperry A-3** (uproszczony): wymaga podciśnienia i prądu, odblokowania klatek żyroskopów
  `AP_KLATKA_K/H`, otwarcia zaworów, `AP_BLOKADA` i włącznika `AP`. Trzyma kurs z pokrętła `KURS_AP` i pochylenie z chwili włączenia.
- **Rozruch**: zapłon BOTH, gałka PULL OFF wciśnięta, potem **U** albo polecenie dla mechanika — rozruch trwa kilka sekund.

## Losowe awarie
Pierwsza po 4–10 min lotu, kolejne co 7–15 min, najwyżej 3 naraz. Mechanik melduje objawy na dole ekranu.

| Awaria | Objaw | Co zrobić |
|---|---|---|
| Wyciek oleju L/P | spada ciśnienie oleju, rośnie temperatura | zdjąć moc, zchorągiewkować i wyłączyć silnik, zanim się zatrze |
| Pompa paliwa L/P | spada ciśnienie paliwa, silnik się dławi | mechanik: booster `FE_BOOST_L/P` na EMERGENCY (bezpiecznik `BEZP25_2/3` wciśnięty) |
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

## Elementy pulpitu i tablicy pilotów (118)
Tabela generowana: `cd game/testy && dotnet run -c Release -- kabina_md`.

| Id | Element | Stany / zakres | Domyślnie |
|---|---|---|---|
| `ZAP_L` | Zapłon silnika L (pulpit 1) | OFF / L (iskrownik lewy) / R (iskrownik prawy) / BOTH | BOTH |
| `ZAP_P` | Zapłon silnika P (pulpit 1) | OFF / L (iskrownik lewy) / R (iskrownik prawy) / BOTH | BOTH |
| `ZAP_GL` | Gałka PULL OFF — wyłącza zapłon obu silników (pulpit 1) | wciśnięta (zapłon działa) / WYCIĄGNIĘTA — zapłon odcięty | wciśnięta (zapłon działa) |
| `ATA_KANAL` | Nadajnik ATA — kanał (pulpit 2) | kanał 1 / kanał 2 / kanał 3 / kanał 4 | kanał 1 |
| `ATA_GLOS` | Nadajnik ATA — głośność (pulpit 2) | 0% … 100% | 50% |
| `FILTR` | Filtr pasma radia (pulpit 23) | VOICE / BOTH / RANGE | VOICE |
| `TEST_PALIWA` | Test lampek poziomu paliwa (pulpit 24) | puszczony / wciśnięty | puszczony |
| `ROZP_1` | Światło rozpoznawcze biała (pulpit 4) | STEADY / OFF / KEY | OFF |
| `ROZP_2` | Światło rozpoznawcze czerwona (pulpit 4) | STEADY / OFF / KEY | OFF |
| `ROZP_3` | Światło rozpoznawcze zielona (pulpit 4) | STEADY / OFF / KEY | OFF |
| `ROZP_4` | Światło rozpoznawcze bursztynowa (pulpit 4) | STEADY / OFF / KEY | OFF |
| `WYCIER_L` | Wycieraczka lewa (pulpit 5) | OFF / ON | OFF |
| `WYCIER_P` | Wycieraczka prawa (pulpit 5) | OFF / ON | OFF |
| `KLUCZ_SYG` | Klucz sygnałowy świateł rozpoznawczych (pulpit 16) | puszczony / wciśnięty | puszczony |
| `RADIO_ZAS` | Zasilanie radia pilota (pulpit 6) | OFF / ON | ON |
| `SMIG_TRYB_L` | Przełącznik śmigła L (pulpit 7) | DEC RPM (zwiększ skok) / STAŁY SKOK (ręcznie) / AUTOMAT (regulator) / INC RPM (zmniejsz skok) | AUTOMAT (regulator) |
| `SMIG_BEZP_L` | Bezpiecznik termiczny śmigła L (pulpit 8) — wciśnij, żeby skasować | WYSKOCZYŁ (pasek biało-czerwony) / w normie | w normie |
| `CHOR_OSL_L` | Klapka osłony chorągiewkowania L | zamknięta / podniesiona | zamknięta |
| `CHOR_L` | Chorągiewkowanie śmigła L (pulpit 17) (pod osłoną `CHOR_OSL_L`) | NORMAL / FEATHER | NORMAL |
| `AP_BLOKADA` | Blokada autopilota (pulpit 20) | OFF / ON (sprzęgło autopilota) | OFF |
| `PRZELICZNIK` | Przelicznik torpedowy — wyłącznik i jasność (pulpit 19) | WYŁ. … wł., 100% | WYŁ. |
| `FLARY_OSL_1` | Osłona zrzutu flary 1 | zamknięta / podniesiona | zamknięta |
| `FLARY_1` | Zrzut flary 1 (pulpit 22) (pod osłoną `FLARY_OSL_1`; 4 flary, obwód mechanika 28-22 G13) | SAFE / ZRZUT | SAFE |
| `FLARY_OSL_2` | Osłona zrzutu flary 2 | zamknięta / podniesiona | zamknięta |
| `FLARY_2` | Zrzut flary 2 (pulpit 22) (pod osłoną `FLARY_OSL_2`; 4 flary, obwód mechanika 28-22 G13) | SAFE / ZRZUT | SAFE |
| `BEZP25_1` | Wyłącznik automatyczny: silnik klap (pulpit 25) | WYSUNIĘTY / wył. / wciśnięty / wł. | wciśnięty / wł. |
| `BEZP25_2` | Wyłącznik automatyczny: pompa paliwa w skrzydle L (pulpit 25) | WYSUNIĘTY / wył. / wciśnięty / wł. | wciśnięty / wł. |
| `BEZP25_3` | Wyłącznik automatyczny: pompa paliwa w skrzydle P (pulpit 25) | WYSUNIĘTY / wył. / wciśnięty / wł. | wciśnięty / wł. |
| `BEZP25_4` | Wyłącznik automatyczny: przyrządy elektryczne (zakrętomierze, temp., wys. radiowy, kompasy zdalne) (pulpit 25) | WYSUNIĘTY / wył. / wciśnięty / wł. | wciśnięty / wł. |
| `CHOR_OSL_P` | Klapka osłony chorągiewkowania P | zamknięta / podniesiona | zamknięta |
| `CHOR_P` | Chorągiewkowanie śmigła P (pulpit 21) (pod osłoną `CHOR_OSL_P`) | NORMAL / FEATHER | NORMAL |
| `KLAPY` | Klapy (pulpit 26) | UP / OFF / DOWN | OFF |
| `SMIG_TRYB_P` | Przełącznik śmigła P (pulpit 27) | DEC RPM (zwiększ skok) / STAŁY SKOK (ręcznie) / AUTOMAT (regulator) / INC RPM (zmniejsz skok) | AUTOMAT (regulator) |
| `SMIG_BEZP_P` | Bezpiecznik termiczny śmigła P (pulpit 28) — wciśnij, żeby skasować | WYSKOCZYŁ (pasek biało-czerwony) / w normie | w normie |
| `SWIATLA_1` | Światła zewnętrzne: reflektor lądowania L (pulpit 18) | OFF / ON | OFF |
| `SWIATLA_2` | Światła zewnętrzne: reflektor lądowania P (pulpit 18) | OFF / ON | OFF |
| `SWIATLA_3` | Światła zewnętrzne: światła sekcji (pulpit 18) | OFF / ON | OFF |
| `SWIATLA_4` | Światła zewnętrzne: światła formacji (pulpit 18) | OFF / ON | OFF |
| `SWIATLA_5` | Światła zewnętrzne: pozycyjne skrzydeł (pulpit 18) | OFF / ON | OFF |
| `SWIATLA_6` | Światła zewnętrzne: pozycyjne ogona (pulpit 18) | OFF / ON | OFF |
| `SWIATLA_7` | Światła zewnętrzne: kotwiczne (pulpit 18) | OFF / ON | OFF |
| `SWIATLA_8` | Światła zewnętrzne: dziobowe (pulpit 18) | OFF / ON | OFF |
| `SWIATLA_9` | Światła zewnętrzne: kołowania (pulpit 18) | OFF / ON | OFF |
| `SWIATLA_10` | Światła zewnętrzne: sygnalizacyjne (pulpit 18) | OFF / ON | OFF |
| `SWIATLA_11` | Światła zewnętrzne: cumownicze — reflektor na dziobie w dół i do przodu (przypuszczalnie; w samolocie zapasowy, niepodłączony) (pulpit 18) | OFF / ON | OFF |
| `PODSW_DOL` | Podświetlenie dolnej tablicy (pulpit 9) | WYŁ. … wł., 100% | WYŁ. |
| `PODSW_GORA` | Podświetlenie górnej tablicy (pulpit 30) | WYŁ. … wł., 100% | WYŁ. |
| `PDI` | Wskaźnik kierunku od bombardiera P.D.I. — zasilanie (pulpit 34) | OFF / ON | OFF |
| `CELOWNIK` | Celownik bombowy bombardiera — zasilanie (pulpit 35) | OFF / ON | OFF |
| `UV_L` | Lampa UV pilota (pulpit 11) | WYŁ. … wł., 100% | WYŁ. |
| `UV_P` | Lampa UV drugiego pilota (pulpit 31) | WYŁ. … wł., 100% | WYŁ. |
| `GNIAZDO` | Gniazda użytkowe — kombinezony grzewcze pilotów (pulpit 10) | OFF / ON | OFF |
| `BEZP12_1` | Wyłącznik automatyczny: oświetlenie kabiny (pulpit 12) | OFF / ON | ON |
| `BEZP12_2` | Wyłącznik automatyczny: interkom (pulpit 12) | OFF / ON | ON |
| `BEZP12_3` | Wyłącznik automatyczny: radar ASG (pulpit 12) | OFF / ON | ON |
| `BEZP12_4` | Wyłącznik automatyczny: nadajniki radiowe (pulpit 12) | OFF / ON | ON |
| `BEZP12_5` | Wyłącznik automatyczny: ogrzewanie szyb (pulpit 12) | OFF / ON | ON |
| `BEZP12_6` | Wyłącznik automatyczny: autopilot (pulpit 12) | OFF / ON | ON |
| `BEZP12_7` | Wyłącznik automatyczny: grzanie rurki Pitota (pulpit 12) | OFF / ON | ON |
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
| `ICS_PULL` | Interkom: rączka PULL — nadawanie (pulpit 15) | puszczony / wciśnięty | puszczony |
| `ICS_PRZYCISK` | Interkom: przycisk wywołania (pulpit 15) | puszczony / wciśnięty | puszczony |
| `TRYM_W` | Trymer steru wysokości (koło przy pilocie) | nos w dół 100% … nos w górę 100% | neutralnie |
| `TRYM_L` | Trymer lotek (koło przy pilocie) | w lewo 100% … w prawo 100% | neutralnie |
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
| `ZEGAR` | Zegar — nastawa (tablica 5) | obróć, żeby przestawić … obróć, żeby przestawić | obróć, żeby przestawić |
| `KURS_AP` | Żyrokompas — indeks kursu autopilota (tablica 6) | kurs 000° … kurs 360° | kurs 070° |
| `BARO_L` | Wysokościomierz pilota — nastawa ciśnienia (tablica 19) | 28.50 inHg … 31.00 inHg | 29.92 inHg |
| `BARO_P` | Wysokościomierz 2. pilota — nastawa ciśnienia (tablica 13) | 28.50 inHg … 31.00 inHg | 29.92 inHg |
| `RA_PROG` | Próg wysokościomierza radiowego (tablica 20) | 0 ft … 500 ft | 50 ft |
| `RA_ZAKRES` | Zakres wysokościomierza radiowego (tablica 4) | 0–400 ft / 0–4000 ft | 0–400 ft |
| `AP_KLATKA_K` | Blokada żyroskopu kursu autopilota (tablica 26) | CAGED (zablokowany) / UNCAGED | CAGED (zablokowany) |
| `AP_KLATKA_H` | Blokada horyzontu autopilota (tablica 29) | CAGED (zablokowany) / UNCAGED | CAGED (zablokowany) |
| `AP_ZAWOR_1` | Zawór prędkości serwa lotek (tablica 27) | zamknięty … otwarty 3.0 obrotu | zamknięty |
| `AP_ZAWOR_2` | Zawór prędkości serwa steru wysokości (tablica 27) | zamknięty … otwarty 3.0 obrotu | zamknięty |
| `AP_ZAWOR_3` | Zawór prędkości serwa steru kierunku (tablica 27) | zamknięty … otwarty 3.0 obrotu | zamknięty |
| `DRZWI_BOMB` | Ręczny przełącznik drzwi komór bombowych (tablica 22) | DOORS / EMERGENCY | DOORS |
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
WYNIK: OK

## Dźwięki elementów (2026-12-13)

Każda zmiana elementu kabiny gra krótki dźwięk z miejsca elementu (`src/Gra/KokpitDzwieki.cs`, próbki z
`Synteza.Klikniecie`): dźwigienka, zapadka pokrętła/przełącznika obrotowego, przycisk, osłona, dźwignia kwadrantu
(co 1/8 zakresu), tik pokrętła ciągłego (co 1/24) i koła trymera (co 1/60). Szyna „Efekty”. Wyzwalaczem jest zmiana
stanu kabiny, więc słychać też ruchy innych graczy w pobliżu, bez dodatkowego ruchu w sieci. Więcej niż 6 zmian
w jednej klatce (reset, dołączenie do gry) = cisza. Odsłuch: `testy: dotnet run -c Release -- kliki _ kliki.wav`.

## Dorobione 2026-12-19 (PR 152): reszta pulpitu pilotów
- **Uzbrojenie** (`Sim/SystemyUzbrojenie.cs`, `Gra/UzbrojenieWizual.cs`): 2 torpedy Mk 13 na belkach między kadłubem a gondolą, 4 bomby 500 lb na dolnych zaczepach komór w gondolach (4 zaczepy na komorę, górne puste). Wygląd komór, drzwi L/P i ładunku: `Gra/KomoryBombowe.cs`, model `KOMORY_BOMBOWE.glb` z `tools/models/komory_bombowe.py`; otwór w gondoli wycina `samolot.gdshader`. Flaga zrzutów `--drzwi_bomb=0..1`.
  Torpeda: klucz w gnieździe (pulpit 13) + osłona + ZRZUT (pulpit 14). Dobry zrzut do 800 ft i 200 kt; bieg 33,5 kt, 6300 jardów,
  uzbraja się po 350 m. Bomby od pilotów tylko salwą: gałka awaryjnego zrzutu (tablica 24); z kluczem bomb (pulpit 32) uzbrojone.
  Od 2026-12-22 bombardier ma własną tablicę bomb — zob. `STANOWISKO_BOMBARDIERA.md`.
  Drzwi komór otwierają się same (3 s) albo od razu na EMERGENCY (tablica 22). Torpeda 0,7, bomba 0,4, bliski wybuch 0,12 —
  od 1,0 okręt tonie (ok. 3 min). Kamera (pulpit 33) i przelicznik (pulpit 19) dopisują wynik/wyprzedzenie do meldunku.
- **Światła zewnętrzne** (`Gra/SwiatlaZewnetrzne.cs`): SWIATLA_1…10 i rozpoznawcze ROZP_1…4 (KEY = klucz sygnałowy, pulpit 16).
  Rozmieszczenie przypuszczalne (model nie ma kloszy). SWIATLA_11 (zapasowy) bez działania.
- **Odbiorniki ARA** (`Gra/DzwiekAra.cs`): słuchawki pilotów, RADIO_ZAS, BZ 355 kHz MCW, nadawanie okrętu 380–520 kHz, filtr pasma.
- **Tarcie kwadrantu**: gałka spowalnia przeciąganie dźwigni gazu/obrotów; poniżej 25 % (albo sprzęgło zwolnione) dźwignie pełzną do tyłu.
- **Checklisty** (`Gra/Checklisty.cs`): klawisz L, rozruch stanowiska z odhaczaniem + fazy lotu dla pilotów i mechanika.
- ~~Nadal bez działania: ATA, ICS/STACJA, IFF, wycieraczki, celownik i PDI, gniazda, BEZP12 1/2/4/5/7~~ — zob. niżej. SWIATLA_11 zostaje pusty.

## Dorobione 2026-12-19: ostatnie martwe przełączniki (`Sim/SystemyPulpit.cs`, `Gra/PulpitEkran.cs`, `Gra/GraCelownik.cs`)
- **ATA** (pulpit 2): głos z drugiej strony w słuchawkach pilotów (tylko piloci w fotelach widzą „Słuchawki ATA…”). Wymaga RADIO_ZAS,
  BEZP12_4, prądu i głośności > 5 %. Zasięg = radiohoryzont (antena wieży 100 ft). Kanał 1 wieża: zgoda na start, „w powietrzu”,
  zgoda na wodowanie z wiatrem, morzem i **QNH**; kanał 2 patrol (co 5–10 min wiadomości i ostrzeżenia); kanał 3 tender (boja);
  kanał 4 awaryjny. Głos załogi nadal przez Discord.
- **QNH**: każda misja ma ciśnienie przy bazie 29,72–30,12 inHg (w rozkazie i od wieży). Wysokościomierze pokazują
  wysokość + (nastawa − QNH)·1000 ft — przy 29,92 i innym QNH kłamią, aż pilot przestawi gałkę.
- **Interkom**: przycisk wywołania (pulpit 15) i RL-24 radiooperatora = brzęczyk u całej załogi + komunikat; rączka PULL i RL-24
  trzymane = napis „INTERKOM: … mówi” u innych. Zasilanie BEZP12_2. Głośność brzęczyka pilota = ICS_1 × STACJA_L, drugiego ICS_2 × STACJA_P.
- **IFF**: przełącznik 1 zasilanie (BEZP12_4), 2 nadawanie, tryb = kod dnia z rozkazu (1–4), 3 DESTRUCT niszczy urządzenie na resztę lotu.
  Po kontakcie, wracając w 25 Mm od bazy, baza sprawdza IFF; bez poprawnej odpowiedzi — alarm (odwołany, gdy IFF odpowie).
- **Szyby**: woda z rozbryzgu przy rozbiegu (12–80 kt) i z chmur nad 0 °C, szron w chmurze poniżej 0 °C. Wycieraczki (pulpit 5, prąd)
  zbierają wodę; szron zdejmuje BEZP12_5 (grzanie szyb) albo nawiew nagrzewnicy. Pilot widzi krople/szron i pióra wycieraczek
  na ekranie (model gry nie ma jeszcze wycieraczek `PIV_WYCIER_*` — są dopiero w RC4); silnik wycieraczek słychać.
- **Rurka Pitota**: w chmurze poniżej 0 °C bez BEZP12_7 zamarza w ok. 1,5 min — prędkościomierze opadają do zera; grzanie odtyka w ok. 20 s.
- **Gniazda** (pulpit 10): kombinezony grzewcze pilotów (15 A); w kabinie poniżej 5 °C bez nich piloci meldują zimno.
- **BEZP12_1**: oświetlenie kabiny pilotów (podświetlenie tablic, UV, reflektorki) obok wyłącznika D1 mechanika.
- **Celownik bombowy i P.D.I.**: pulpit 35 zasila celownik u bombardiera, pulpit 34 — P.D.I. u pilotów (na razie zegar na ekranie pilota,
  bo tablica w modelu nie ma P.D.I.). Bombardier (fotel w dziobie) wciska **B** — widok przez okular pod dziobem, mysz = linia celowania,
  kółko = powiększenie, **LPM** zaznacza cel na wodzie (w 120 m od okrętu — celownik śledzi okręt), **PPM** kasuje. Celownik liczy punkt
  upadku tym samym modelem co lot bomb, pokazuje poprawkę kursu (P.D.I. i linia dryfu), ok. 8 s przed zrzutem otwiera drzwi komór
  i zrzuca serię z interwałomierza (domyślnie **parę**), gdy punkt upadku dojdzie do celu. Od 2026-12-22 tablica bomb musi być przygotowana
  (MASTER, szyny, zamki, AUTO.; `STANOWISKO_BOMBARDIERA.md`). Mija cel o > 400 m w bok — nie zrzuca.
  Bez klucza bomb (pulpit 32) i zapalników NOSE & TAIL bomby idą na bezpiecznik. Uproszczenia: celownik nie zna wiatru — bomby też go nie czują (jak w grze od PR 152).
- Reszta (SWIATLA_11, D8–D10, gniazda słuchawek, DZ_AUDIO, LM-7, GO9_S*, RADAR_SW_5 i pokrętła 9–10) — zob. „Dorobione 2026-12-20”.

## Dorobione 2026-12-20: ostatnie martwe przełączniki i podkładki
Wszystkie opisy skutków to **założenia gry (C)** — instrukcje obsługi tych elementów nie ma; wypisane wprost, żeby user mógł je zmienić.
- **SWIATLA_11**: reflektor cumowniczy na dziobie (snop 38°, w dół −32°, zasięg 70 m, pobór jak inne światła 3 A). W samolocie ten wyłącznik był zapasowy.
- **D8–D10 (tablica mechanika)**: D8 = celownik bombowy i P.D.I., D9 = interkom i radio pilota ATA (BEZP12_2, BEZP12_4), D10 = wycieraczki,
  grzanie szyb i Pitota, gniazda pilotów. Wyłączony obwód odcina te elementy (jak pozostałe obwody). Nie wybijają się losowo.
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

Bryły są w modelu od kokpitu 1.0, ale były scalone ze ścianami. `tools/models/kokpit_1_0_ruchome.py` wydziela je jako osie `PIV_*`;
**uruchomić po każdym przebudowaniu `KOKPIT_1_0.glb`** skryptem `kokpit_1_0.py`. Każdy pilot ma własny komplet:

| Element | Id (`_L` / `_P`) | Działanie |
|---|---|---|
| CABIN AIR | `NAWIEW` | otwarta kratka przyspiesza odszranianie szyb ciepłym powietrzem z nagrzewnicy (obie zamknięte: 20 % tempa) |
| PANEL LIGHTS, pokrętło | `TABL_JASNOSC` | jasność światła tablicy tego pilota (zasilanie: pulpit 12-1 i obwód D1) |
| PANEL LIGHTS, dwa przełączniki | `TABL_BIALE`, `TABL_CZERW` | światło białe (domyślnie ON) i czerwone; oba naraz = białe |
| INTERPHONE, pokrętło bliżej fotela | `STACJA` | głośność interkomu (dawne pokrętło na płytce pod skrzynką obraca się razem z nim) |
| INTERPHONE, pokrętło dalej | `ICS_RADIO` | głośność odbiorników ARA w słuchawkach |
| INTERPHONE, wtyczki | `WTYK_TEL`, `WTYK_MIC` | bez wtyczki słuchawek nie słychać ARA ani brzęczyka; bez mikrofonu przycisk na wolancie nie nadaje |
| Czerwony przycisk na wolancie | `WOLANT_PRZYCISK` | nadawanie przez interkom, jak rączka PULL |
| SPOTLIGHT, oprawa lampki | `REFL_…_EL` | pochylenie; obrót (`REFL_…_AZ`) łapie się za wspornik |
| Klamki prowadnicy okna | `SZYBKA` | przesuwają boczną szybkę |

Przypuszczenia (brak źródła): podział ról dwóch pokręteł i dwóch wtyczek, znaczenie dwóch przełączników pod PANEL LIGHTS, rola
przycisku na wolancie, wpływ kratek na szron, położenie i jasność światła tablicy. Bez funkcji zostają: dźwignia przy siedzisku fotela,
okrągłe dysze nisko na burtach i trzy czarne gałki na burcie za fotelami.
