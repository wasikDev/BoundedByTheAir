# Katalog awarii — PBM-3D Mariner (stan kodu 2026-12-13)

Spis wszystkiego, co w naszej grze może się zepsuć, zgasnąć, urwać albo przestać działać — z progami liczbowymi wziętymi
**z kodu**, a nie z życzeń. Ma służyć trzem celom: (1) materiał do pokładowych podręczników stanowisk,
(2) ściągawka dla prowadzącego test pre-alfy na 5 graczy, (3) lista braków i pomysłów na dalsze awarie.

**Źródło prawdy:** gałąź PR 102 (`claude/project-thread-e7fo3g-siec`), która zawiera też PR 94–101.
Pliki: `game/src/Sim/Systemy.cs` (losowe awarie, elektryka, podciśnienie, olej, śmigła, autopilot),
`Sim/SystemyMechanik.cs` (paliwo, głowice, gaźnik, agregat), `Sim/Silnik.cs`, `Sim/Samolot.cs` (skrzydła, pływaki),
`Sim/SystemyRadio.cs`, `Sim/SystemyRadar.cs`, `Gra/KokpitNawigator.cs`. Część progów to **założenia gry (C)** — oznaczone,
bo instrukcja AN 01-35ED-1 ich nie podaje.

Oznaczenia stanowisk: **P1** pilot, **P2** drugi pilot, **MECH** mechanik pokładowy, **RADIO** radiooperator,
**NAW** nawigator/radar. Gdy przy tablicy mechanika nie stoi człowiek, część czynności robi **mechanik komputerowy (AI)** —
zaznaczono przy każdej awarii.

---

## Spis

**Część A — losowe awarie (spadają same w locie)**
A1 Wyciek oleju · A2 Pompa paliwa napędzana silnikiem · A3 Prądnica · A4 Pompa podciśnienia · A5 Regulator śmigła ·
A6 Silnik klap · A7 Wyciek paliwa · A8 Iskrownik · A9 Pompa przetłaczająca (też z winy załogi)

**Część B — awarie i usterki z winy załogi lub warunków**
B1 Przegrzanie głowic · B2 Nadmierne ładowanie (detonacja) · B3 Zatarcie silnika · B4 Oblodzenie gaźnika ·
B5 Zgaśnięcie silnika (mieszanka, zawór, zbiornik, zapłon) · B6 Nieudany rozruch / zalany silnik ·
B7 Pompa przetłaczająca na pustym zbiorniku · B8 Spust paliwa zostawiony otwarty · B9 Bezpiecznik termiczny śmigła ·
B10 Śmigło bez prądu (skok zamrożony) · B11 Utrata prądu (szyna, akumulator, przeciążenie) · B12 Przyrządy elektryczne martwe ·
B13 Autopilot się rozłącza · B14 Agregat nie zaskakuje / gaśnie

**Część C — uszkodzenia płatowca**
C1 Pogięcie skrzydła · C2 Urwanie skrzydła (przeciążenie) · C3 Urwanie skrzydła (flatter, przekroczenie Vne) ·
C4 Oderwanie pływaka

**Część D — stanowiska radio / nawigator / radar**
D1 Zerwana antena wleczona · D2 Nadajnik GO-9 nie dociera do bazy · D3 Radar nie daje obrazu / echa ·
D4 Kompas zdalny nawigatora stoi lub kłamie

**Część E — braki z pierwszej wersji i co z nimi zrobiono**

**Część F — awarie dodane 2026-12-13 (wg AN 01-35ED-1)**: pożary i gaśnice, korba klap, pompy ręczne, zrzut paliwa, woda w kadłubie, klapy >108 kt, radio, radar, AP, oblodzenie, szyba, woda w paliwie

**Objaw → co robi gracz → kto** — tabela na końcu części F

---

## Jak działają losowe awarie (mechanizm)

- Włącznik: **F6** (domyślnie włączone), **F7** awaria teraz, **F8** napraw wszystko, **F11** pokaż aktywne (prowadzący test).
- Losują się **tylko w powietrzu** (nie na wodzie). Pierwsza po **4–10 min** lotu (240–600 s), kolejne co **7–15 min**
  (420–900 s). Najwyżej **3 aktywne naraz** (licznik obejmuje też awarie wywołane przez załogę, np. spaloną pompę).
- 26 rodzajów (z częścią F) z równym prawdopodobieństwem (strony L/P liczą się osobno). Awaria silnika klap nie wypada, gdy klapy są
  schowane i przełącznik stoi na OFF (nikt by jej nie zauważył).
- Większość awarii z części A **zostaje do końca lotu** (wyjątki z części F: pożary da się ugasić, lampy radia wymienić,
  radar zrestartować, wodę w paliwie spuścić, przeciek uszczelnić). Inaczej naprawa tylko F8 (wyjątek: wyłącznik klap
  da się kasować). Załoga gra więc „obejście”, nie naprawę.
- Objawy idą na przyrządy (dla wszystkich z telemetrii) i w **meldunkach „Mechanik: …”** na dole ekranu u wszystkich
  graczy. Meldunki mają odstęp (nie powtarzają się częściej niż co 20–600 s, zależnie od rodzaju).

---

# Część A — losowe awarie

### A1. Wyciek oleju (L / P) — `WyciekOlejuL/P`
- **Wyzwalacz:** losowy.
- **Przebieg:** olej ubywa tylko gdy silnik pracuje: pełny zapas → zero w **7 min** (420 s). Ciśnienie oleju zaczyna
  spadać, gdy zostanie < 35 % (po ok. **4,5 min**), temperatura oleju rośnie o (0,35 − zapas) × 300 °C ponad normę.
- **Objawy:** manometr i termometr oleju danego silnika (tablica pilotów i mechanika). Meldunek przy zapasie < 60 %
  (ok. 2,8 min): „spada ciśnienie oleju, X psi, temperatura Y°C” (co 50 s).
- **Kto widzi / reaguje:** MECH (pierwszy), P1/P2 na przyrządach. Decyzja o wyłączeniu: pilot.
- **Reakcja:** zdjąć moc, **zchorągiewkować** (klapka + FEATHER), zapłon OFF, mechanik zamyka zawór paliwa
  (`FE_PAL_SIL` → OFF) i osłony silnika (AN rozdz. IV p. 4). Dalej lot na jednym silniku.
  Zchorągiewkowany silnik stoi — olej już nie ubywa (ubywa tylko przy `Dziala`).
- **Skutek zignorowania:** gdy ciśnienie < 25 psi przy > 600 obr/min, rośnie zużycie silnika — przy pełnych obrotach
  **ok. 60 s do zatarcia** (B3). Wcześniej moc spada nawet o 30 %.
- **Odwracalność:** wycieku nie da się zatrzymać. Wyłączony w porę silnik można **ponownie uruchomić** na chwilę
  (np. do wodowania) — olej, który został, wystarczy na krótko.

### A2. Pompa paliwa napędzana silnikiem (L / P) — `PompaPaliwaL/P`
- **Wyzwalacz:** losowy.
- **Przebieg:** ciśnienie paliwa daje tylko pompa w skrzydle (booster): NORMAL **9 psi**, EMERGENCY **17 psi**
  (norma ~17–18). Poniżej 12 psi silnik dostaje mniej mocy (60 % + psi/30), poniżej 3 psi dławi się na gazie
  (wystarcza tylko na mały gaz).
- **Objawy:** spadek ciśnienia paliwa danego silnika, spadek ładowania/mocy, ściąganie samolotu w bok.
  Meldunek „ciśnienie paliwa X psi! Pompa w skrzydle!” (co 40 s) przy < 10 psi.
- **Kto reaguje:** MECH — zawór silnika `FE_PAL_SIL_L/P` na **HULL TANK**: pompa przetłaczająca daje 17,5 psi (AN 01-35EE-1; pomp BOOST w skrzydłach PBM-3D nie ma).
  Mechanik AI robi to sam.
- **Skutek zignorowania:** silnik dławi się i może zgasnąć (B5).
- **Odwracalność:** obejście pełne, dopóki jest prąd i paliwo w kadłubie.

### A3. Prądnica (L / P) — `PradnicaL/P`
- **Wyzwalacz:** losowy.
- **Objawy:** amperomierz prądnicy na zero, woltomierz mechanika (pozycja L GEN / R GEN) bez napięcia. Meldunek
  „prądnica … nie ładuje” (co 10 min). Każda prądnica daje ok. **300 A** (C) — jedna wystarcza na wszystko.
- **Kto reaguje:** MECH. Przy jednej — nic. **Obie** (losowo dwie albo jedna + silnik stoi): meldunek „obie prądnice nie
  ładują, jedziemy na akumulatorze” → wyłączać odbiorniki (radar 15–50 A, GO-9 do 53 A, reflektory 20 A, ogrzewanie
  szyb 40 A), uruchomić **agregat** (APU, do 100 A, B14).
- **Skutek zignorowania:** akumulator **34 Ah** (C); przy typowym poborze kilkadziesiąt minut, potem szyna martwa (B11).
- **Odwracalność:** prądnica nie wraca; agregat ją zastępuje częściowo.

### A4. Pompa podciśnienia — `PompaPodcisnienia`
- **Wyzwalacz:** losowy.
- **Przebieg (od 2026-12-13, F9):** pompa jest na każdym silniku; `PompaPodcisnienia` psuje lewą, `PompaPodcisnieniaP` prawą.
  Jedna sprawna daje ~2,9 inHg — żyroskopy słabsze; obie albo jedna + stojący silnik drugiej strony = zero.
  Poniżej 3,5 inHg żyroskopy słabną, poniżej 1,5 nie trzymają wcale i dryfują.
- **Objawy:** wakuometr; sztuczne horyzonty i żyrokompas (oraz żyroskopy autopilota) powoli „odpływają” z szumem.
  Meldunek „podciśnienie X inHg — horyzontom i żyrokompasowi nie ufać” (co 5 min).
- **Kto reaguje:** P1/P2 — lot na zakrętomierzu (elektryczny), kompasie, wariometrze; NAW — kurs z kompasu zdalnego
  (elektryczny, działa). Autopilot sam się rozłączy (B13).
- **Skutek zignorowania:** w chmurach/nocą utrata orientacji przestrzennej.
- **Odwracalność:** nie (do F8).

### A5. Regulator śmigła (L / P) — `RegulatorL/P`
- **Wyzwalacz:** losowy.
- **Przebieg:** w trybie AUTOMAT regulator ciągnie łopaty na najmniejszy skok → **rozbieganie obrotów** powyżej 2800.
- **Objawy:** obrotomierz; wyższy dźwięk silnika; meldunek przy > 2950 obr/min „Regulator nie trzyma — stały skok albo
  chorągiewka!” (co 45 s).
- **Kto reaguje:** P1/P2 — przełącznik śmigła `SMIG_TRYB`: **DEC RPM** kilka sekund (zwiększa skok 4°/s), potem
  **STAŁY SKOK**; obroty dalej ustawia się ręcznie INC/DEC (AN p. 4k(4)). Uwaga na B9 (≤ 20 s trzymania).
- **Skutek zignorowania:** w grze tylko hałas i strata ciągu — **brak uszkodzenia od nadobrotów** (patrz E).
- **Odwracalność:** obejście pełne (ręczny skok); regulatora nie da się naprawić.

### A6. Silnik klap — `SilnikKlap`
- **Wyzwalacz:** losowy (gdy klapy są w ruchu albo wysunięte).
- **Przebieg:** wyskakuje wyłącznik `BEZP_KLAPY`; klapy stają tam, gdzie były. Po wciśnięciu wyłącznika silnik rusza,
  ale wyłącznik znów wyskakuje losowo (średnio po ok. 1,7 s ruchu) — zwarcie.
- **Objawy:** wskaźnik klap stoi mimo przełącznika; wyłącznik w pozycji WYSUNIĘTY.
- **Kto reaguje:** P1/P2 — kasować `BEZP_KLAPY` i przesuwać klapy krokami; albo wodować bez klap (większa prędkość,
  przeciągnięcie bez mocy 67–81 kt zamiast 57–69 kt z klapami, AN).
- **Skutek zignorowania:** dłuższy, szybszy dobieg na wodzie; przy wodowaniu na fali — ryzyko C4.
- **Odwracalność:** częściowa (krokami) albo ręczną korbą klap (F3).

### A7. Wyciek paliwa — `WyciekPaliwa`
- **Wyzwalacz:** losowy.
- **Przebieg (PR 105):** cieknie najpełniejszy zbiornik kadłubowy, **ok. 80 gal/h**; meldunek podaje, który.
  Bez pociągniętego CO₂ (F8) opary mogą zapalić przedział zbiorników (F2).
- **Z trafień (od 2026-12-27):** pocisk, którego tor przechodzi przez zbiornik (2 w skrzydłach, 3 pod podłogą kadłuba), robi w nim dziurę.
  Wszystkie zbiorniki w grze są samouszczelniające: mała dziura cieknie i zasklepia się (stała czasowa 25 s), duża zostaje i cieknie do
  poziomu, na którym leży. Trafiony zbiornik może się zapalić: w skrzydle ogień na skrzydle (niżej), w kadłubie pożar „pod podłogą” (F2).
  Liczby w `Sim/SystemyZbiorniki.cs`: tabela `DaneZbiornikow` (co, gdzie, czy samouszczelniające, czy sięga CO₂) i `WZbiornik` (skutek broni).

  | Broń | Dziura się nie zasklepi | Wyciek z niej | Mała dziura | Zapłon |
  |---|---|---|---|---|
  | 7,7 mm | 4 % | 25 gal/h | 6 gal/h | 1 % |
  | odłamek | 10 % | 35 | 8 | 1 % |
  | 13,2 mm | 15 % | 40 | 12 | 3 % |
  | 20 mm | 65 % | 110 | 60 | 12 % |
  | 25 mm | 85 % | 180 | 80 | 16 % |

  Wszystkie te liczby są **zgadnięte**. Zbiornik, z którego już cieknie, zapala się do 2× łatwiej; CO₂ zmniejsza szansę do 15 %, tylko w kadłubie.
- **Ogień zbiornika w skrzydle** (`PozarZbiornikaL/P`): 0→100 % w 120 s, bez paliwa gaśnie w 25 s. Gaśnica nie sięga. **Ratunek: nurkowanie**,
  powyżej ok. 160 kt ogień maleje. Po 45 s silnego ognia przepala się dźwigar i skrzydło odpada (wartości zgadnięte).
- **Objawy:** wskaźniki ilości paliwa u mechanika spadają szybciej niż wynika z przepływomierzy; lampki niskiego
  paliwa u pilotów (progi 40/25/15/8 % paliwa startowego) zapalają się wcześniej. Meldunek „paliwa ubywa szybciej niż
  powinno — mamy wyciek!” (co ok. 7 min).
- **Kto reaguje:** MECH liczy zapas i melduje; NAW przelicza zasięg; P1 decyduje o skróceniu patrolu/powrocie.
  Dobra praktyka (C): spalać najpierw zbiornik, z którego cieknie (zawór silnika HULL TANK + wybór zbiornika kadłubowego).
- **Skutek zignorowania:** suche zbiorniki → oba silniki gasną (B5) → wodowanie na otwartym oceanie.
- **Odwracalność:** nie.

### A8. Iskrownik (L / P) — `IskrownikL/P`
- **Wyzwalacz:** losowy. Psuje się iskrownik **lewy** danego silnika.
- **Objawy:** na BOTH silnik ma **95 %** mocy (lekki spadek ładowania/obrotów, nierówna praca w odsłuchu — dźwięk
  jeszcze nie odwzorowany). Na pozycji **L** silnik **gaśnie**, na **R** — 96 %.
- **Kto reaguje:** P1/P2 — próba iskrowników (przełączyć na L i R jak przy próbie przed startem, AN rozdz. II), zostawić **R**.
- **Skutek zignorowania:** 5 % mocy mniej — drobiazg; groźne dopiero, gdy ktoś przełączy na L.
- **Odwracalność:** obejście pełne.

### A9. Pompa przetłaczająca (L / P) — `PompaPrzetlL/P`
- **Wyzwalacz:** losowy **albo** z winy załogi (B7).
- **Przebieg:** pompa nie dolewa skrzydła z kadłuba i nie zasila silnika na HULL TANK.
- **Objawy:** wskaźnik zbiornika skrzydłowego spada poniżej 175 gal i nie wraca; pompa nie pobiera prądu.
- **Kto reaguje:** MECH — zawór krzyżowy `FE_PAL_KRZYZ` na **CROSSOVER**: druga pompa obsługuje obie strony
  (AN p. 4k(6)). AI robi to sam.
- **Skutek zignorowania:** skrzydło (252 gal) się wypije, silnik zgaśnie (B5) mimo pełnego kadłuba.
- **Odwracalność:** obejście pełne, dopóki działa druga pompa. Obie zepsute = paliwo z kadłuba niedostępne
  (w AN: ręczna pompa awaryjna, rys. 29 — w grze jej nie ma, patrz F).

---

# Część B — z winy załogi lub warunków

### B1. Przegrzanie głowic cylindrów
- **Wyzwalacz:** duża moc przy małej prędkości (wznoszenie, rozbieg, długie kołowanie), zamknięte osłony
  (`FE_OSLONY` CLOSE), mieszanka AUTO LEAN (+12 % grzania), sprężarka HIGH (+5 %). Model temperatury — C.
- **Progi:** norma pracy 180–218 °C; do 235 °C najwyżej godzina; **> 235 °C**, a na mocy startowej **> 248 °C** (AN 01-35EE-1, s. 49 i 55) —
  zużycie silnika rośnie o (T − granica)/40 na minutę: **40 °C ponad granicę ≈ 1 min do zatarcia**, 20 °C ≈ 2 min.
- **Objawy:** termometr głowic u mechanika; meldunek „głowice X°C — za gorąco!” (co 40 s). Spadek mocy do 30 % przed zatarciem.
- **Reakcja:** MECH otwiera osłony, przechodzi na AUTO RICH; P1 zdejmuje moc / zwiększa prędkość.
  AI: otwiera osłony powyżej 205 °C, przymyka poniżej 175 °C (osłony otwarte = większy opór).
- **Skutek:** B3. **Odwracalność:** temperatura tak; zużycie silnika **nie cofa się** do końca lotu.

### B2. Nadmierne ładowanie — detonacja
- **Wyzwalacz:** sprężarka na **HIGH** nisko (AN: nie poniżej 11 500 ft, nie do startu) i za dużo przepustnicy.
  Na LOW ładowanie jest fizycznie ograniczone do ~53 inHg, na HIGH do 66 inHg.
- **Progi:** limit startowy 49 inHg; **powyżej 52 inHg** zużycie rośnie o (MP − 52)/8 na minutę: przy **60 inHg ≈ 1 min do zatarcia**.
- **Objawy:** manometr ładowania; meldunek „X cali ładowania — za dużo, stuka!” (co 30 s).
- **Reakcja:** P1 cofa przepustnicę, MECH `FE_SPR` → LOW. AI przełącza LOW poniżej 11 500 ft.
- **Skutek:** B3. **Odwracalność:** jak B1.

### B3. Zatarcie silnika
- **Wyzwalacz:** licznik zużycia silnika dochodzi do 1 — z braku oleju (A1), przegrzania (B1), detonacji (B2)
  lub przekroczonych limitów (moc startowa ponad 5 min, głowice ponad 218 °C przez ponad godzinę, gaz na zimnym oleju, częste zmiany biegu sprężarki);
  przyczyny się sumują. Moc spada liniowo do −30 % przed zatarciem.
- **Objawy:** silnik staje, śmigło hamuje (opór jak 2500 KM tarcia — wiatrakuje słabo); meldunek
  „… się zatarł! Chorągiewka, zapłon OFF!”.
- **Reakcja:** P1/P2 chorągiewkowanie (zmniejsza opór), trym, lot na jednym silniku; MECH zamyka paliwo i osłony.
- **Odwracalność:** **nie** — rozruch odmawia („jest zatarty, nie ruszy”) do F8.

### B4. Oblodzenie gaźnika
- **Wyzwalacz (założenie gry):** temperatura w gaźniku −8…+10 °C przy przepustnicy < 80 % (wilgotne powietrze nad
  oceanem). W tropiku (28 °C przy wodzie) zdarza się głównie wyżej i przy zdławionym silniku (zniżanie, patrol na małej mocy).
  Narasta w ok. 4 min do pełnego.
- **Objawy:** powolny spadek ładowania — przy pełnym lodzie do −35 %; termometr gaźnika; meldunek „traci ładowanie —
  chyba lód w gaźniku” (co 2 min) od 25 %.
- **Reakcja:** MECH `FE_POW` → **ALTERNATE** (ciepłe powietrze: −5 % mocy, lód znika w ok. 25 s). AI robi to od 15 %.
- **Odwracalność:** pełna.

### B5. Zgaśnięcie silnika — mieszanka, zawór, zbiornik, zapłon
Silnik gaśnie (bez uszkodzenia, można go znów uruchomić), gdy:
- mieszanka **IDLE CUT-OFF** (`FE_MIES`) — po wypaleniu paliwa z pompki rozruchowej (2–6 s);
- zawór silnika `FE_PAL_SIL` na OFF / BOMB BAY / DRAIN WING TANK, albo HULL TANK przy `FE_PAL_KADL` = OFF
  lub pustym wybranym zbiorniku — silnik pije paliwo z przewodu za zaworem (ok. 1 l: przewód, odstojnik, pompa, gaźnik):
  moc startowa **ok. 4 s**, przelotowa **ok. 11 s**, mały gaz **ponad minutę**; potem ciśnienie spada i po 2 s głodu
  silnik gaśnie, także w locie, gdy śmigło dalej obraca go wiatrem;
- pusty zbiornik skrzydłowy, gdy nic go nie dolewa (A9, B7, przełącznik zbiornika `FE_ZBIORNIK` na OFF);
- zapłon OFF, gałka **PULL OFF** wyciągnięta (gasi oba!), iskrownik z awarią A8 wybrany na L;
- głód paliwa (ciśnienie < ok. 3 psi przy dużym gazie) dłużej niż 2 s; obroty < 250 bez rozrusznika; brak paliwa w ogóle.
- **Objawy:** spadek obrotów i ładowania, asymetria ciągu, odbicie w kierunku. Mechanik melduje „zgasł!” z przyczyną (E10).
- **Reakcja:** usunąć przyczynę, rozruch (B6). W powietrzu silnik obracany wiatrem (> 400 obr/min, bez chorągiewki)
  zaskakuje sam, gdy wróci paliwo (zawór, pompa, zbiornik) przy zapłonie ON i mieszance innej niż IDLE CUT-OFF.
  Chorągiewka, jeśli to nie pomaga.

### B6. Nieudany rozruch / zalany silnik
- **Warunki rozruchu:** zapłon BOTH i PULL OFF wciśnięta; prąd (rozrusznik 300 A; AI odmawia poniżej 20 V —
  AN: nie uruchamiać z samych akumulatorów); obwód rozruszników `FE_OBW_L1`; śmigło nie w chorągiewce;
  paliwo z pompki rozruchowej (obwód L1, ciśnienie pomocnicze > 5 psi) albo z gaźnika (mieszanka ≠ IDLE CUT-OFF, > 6 psi).
- **Zalanie:** pompka trzymana za długo (paliwo > 1,3 jednostki, ok. 3 s pompowania) — silnik nie zaskoczy, dopóki paliwo
  nie odparuje (ok. 30 s na jednostkę).
- **Objawy:** meldunek „nie zaskoczył — zapłon wyłączony / brak paliwa / zalany”.
- **Kto:** MECH (rozrusznik, pompka, mieszanka), P1 zapłon. **Odwracalność:** pełna.

### B7. Pompa przetłaczająca na pustym zbiorniku
- **Wyzwalacz:** pompa pracuje (AUTOMATIC dolewa albo HULL TANK), a wybrany zbiornik kadłubowy jest pusty.
- **Objawy:** **czerwona lampka FUEL TRANSFER** u mechanika (tablica elektryczna, 15).
- **Próg:** po **5 min** pracy na sucho pompa się pali (AN: „apt to overheat and burn”) → A9.
- **Reakcja:** MECH przełącza zbiornik kadłubowy (przedni → środkowy → tylny; AI robi to sam).
- **Odwracalność:** do 5 min pełna; potem awaria trwała.

### B8. Spust paliwa zostawiony otwarty
- `FE_PAL_SPUST` na DRAIN wypuszcza **1 gal/min z każdego skrzydła** — bez meldunku. Widać tylko na wskaźnikach.
  Pełna odwracalność (zamknąć), utracone paliwo przepada.

### B9. Bezpiecznik termiczny śmigła
- **Wyzwalacz:** silnik skoku pracuje ciągle > **20 s** (INC/DEC trzymane, chorągiewkowanie, które się nie kończy).
- **Objawy:** bezpiecznik `SMIG_BEZP_L/P` w pozycji WYSKOCZYŁ, meldunek; **skok zamrożony** (B10).
- **Reakcja:** P1/P2 — odczekać, wcisnąć bezpiecznik. **Odwracalność:** pełna.

### B10. Śmigło bez prądu — skok zamrożony
- Curtiss Electric zmienia skok silnikiem elektrycznym: bez prądu na szynie (< 18 V), bez bezpiecznika termicznego
  lub `FE_SMIG_L/P` skok **stoi** — **nie da się też zchorągiewkować**. To łączy awarie elektryczne z awarią silnika:
  przy martwej szynie zgaśnięty silnik będzie wiatrakował.

### B11. Utrata prądu — szyna, akumulator, przeciążenie
- **Szyna martwa:** `FE_AKU` albo `FE_SZ_BATERIA` OFF i żadna prądnica nie daje prądu → 0 V natychmiast.
- **Akumulator:** 34 Ah (C); ładuje się tylko z prądnic/agregatu (prądnice od 1300 obr/min silnika).
- **Przeciążenie:** pobór > moc źródeł (np. dwa rozruchy, wszystkie odbiorniki, jedna prądnica) → 25,5 V i akumulator się
  rozładowuje mimo pracy prądnic.
- **Poniżej 18 V** nie działa: klapy, pompy przetłaczające, osłony i chłodnice, skok śmigieł, autopilot,
  radio, radar, przyrządy elektryczne, rozruch.
- **Kto:** MECH (woltomierz, amperomierze, wyłączniki szyny), cała załoga ogranicza odbiorniki.
- **Odwracalność:** pełna, jeśli zostanie choć jedno źródło.

### B12. Przyrządy elektryczne martwe
- Przyrządy elektryczne (zakrętomierze, termometry, wysokościomierz radiowy, kompasy zdalne) wymagają prądu,
  wyłącznika pilotów `BEZP_PRZYRZ` **i** przetwornicy `FE_INWERTER` u mechanika. Wyłączenie któregoś = wskazówki stają.

### B13. Autopilot się rozłącza
- Sperry A-3 działa tylko przy: prądzie, `AP_BLOKADA`, odblokowanych klatkach żyroskopów, ciśnieniu oleju
  autopilota > 100 psi (jakikolwiek silnik > 600 obr/min) i podciśnieniu dającym ≥ 50 % siły żyroskopu.
  Rozłącza się bez ostrzeżenia, gdy coś odpadnie (A4, B11, oba silniki stoją).

### B14. Agregat prądotwórczy nie zaskakuje / gaśnie
- Linka rozrusznika: szansa zaskoczenia **50 %** na zimno, **85 %** na ciepło (C). Wymaga zapłonu `FE_APU_ZAP`
  i zaworu `FE_PAL_APU`; pali z **przedniego zbiornika kadłubowego** — gdy ten się skończy, agregat gaśnie.

---

# Część C — uszkodzenia płatowca

Progi z instrukcji: +3,0/−1,5 g przy 44 000 lb do +2,4/−1,2 g przy 56 000 lb (n·W ≈ const), Vne 210 kt.
W grze mierzone ugięciem końcówki skrzydła (oscylator 2,5 Hz, liczony osobno dla lewego i prawego — liczy się
siła nośna danej strony, więc ostry zakręt z przechyleniem obciąża skrzydła nierówno).

### C1. Pogięcie skrzydła
- **Wyzwalacz:** ugięcie końcówki > **1,2 m** (≈ limit + g) albo < **−0,6 m** (≈ limit − g).
- **Skutek:** trwałe pogięcie = 30 % nadwyżki; komunikat „Przeciążenie! Skrzydło … pogięte” (wszyscy).
  Widać w modelu (wygięte skrzydło). **Na lot nie wpływa** (patrz E). Zostaje do F8/nowego lotu.

### C2. Urwanie skrzydła z przeciążenia
- **Wyzwalacz:** ugięcie > **1,8 m** (1,5 × limitu, ok. +4,5 g przy masie odniesienia).
- **Skutek:** odpada zewnętrzna część (od 9,6 m od osi, ~1500 kg, z pływakiem i lotką), samolot przewala się na tę stronę —
  w praktyce nie do opanowania. Kawałek spada fizycznie, trzask. **Koniec lotu.**

### C3. Urwanie skrzydła — flatter
- **Wyzwalacz:** prędkość > **1,25 × Vne = 262 kt IAS** (np. nurkowanie). Zawsze urywa jedno skrzydło.
- Między 210 a 262 kt nic się nie dzieje (brak ostrzeżenia/drgań — patrz E).

### C4. Oderwanie pływaka
- **Wyzwalacz:** siła wody na pływak > **100 kN** (C, ok. 3 × najwyższej siły z normalnej eksploatacji): wodowanie
  z przechyleniem, przy dużej prędkości na pływaku, wysoka fala (F5 — stan morza).
- **Skutek:** −380 kg, środek masy przesuwa się, opór kadłuba maleje; na wodzie samolot przechyla się na stronę bez
  pływaka, końcówka skrzydła ryje w wodzie (duży opór, obrót). Komunikat „Pływak … oderwany!”.
- **Reakcja (prawdziwa praktyka, w grze wolna inicjatywa):** załoga przechodzi na przeciwne skrzydło jako przeciwwaga —
  w grze **masa załogi nie przesuwa środka masy**, więc to nie działa (patrz E, F).
- **Odwracalność:** nie.

---

# Część D — radio, nawigacja, radar

Te stanowiska nie mają jeszcze losowych awarii — mają **usterki z obsługi** i zależności od prądu.

### D1. Zerwana antena wleczona (RADIO)
- **Wyzwalacz:** antena wypuszczona (> 5 %) na wodzie albo zbyt nisko: wysokość nad wodą < 3 m + 0,6 × długość
  (pełne 250 ft = 76 m → **poniżej ~49 m** urywa). Wypuszczanie/zwijanie trwa ok. 40 s.
- **Objawy:** komunikat radiooperatora „antena wleczona zerwana (zaczepiła o wodę)”; nadajnik na antenie wleczonej
  nie daje prądu anteny.
- **Reakcja:** nadawać na antenie stałej (zasięg **900 km** zamiast 3000 km przy pełnym dostrojeniu).
- **Odwracalność:** **nie** — w obecnym kodzie nawet F8 jej nie przywraca (tylko nowe uruchomienie gry; patrz E).

### D2. Nadajnik GO-9 nie dociera do bazy (RADIO)
- Przyczyny: brak `FE_RADIO`/`FE_SZ_NADAJNIK`, nadajnik nierozgrzany (30 s), źle dostrojony obwód PA lub antena
  (wysoki prąd anody, niski prąd anteny), zły kanał (baza słucha 4235 kHz, kanał 2), depesza < 2,5 s, odległość >
  zasięgu (antena wleczona do 3000 km, stała do 900 km, × jakość strojenia).
- Komunikaty: „baza nasłuchuje na 4235 kHz”, „za krótka depesza”, „baza nie odpowiada (za słaby sygnał)”.
- Skutek dla misji: bez potwierdzenia bazy misja nie przechodzi do etapu „zameldowano”.

### D3. Radar bez obrazu / bez echa (NAW)
- Wymaga prądu, `RADAR_ZAS`, `FE_SZ_RADAR`, rozgrzania **60 s**, nadajnika `RADAR_NAD`.
- Echo okrętu tylko w trybie SEARCH (nie BEACON), w zakresie, przy strojeniu 0,30 ± 0,15 i w horyzoncie radarowym
  (4120 × (√wysokość + √15) m, najwyżej 55 km). Lot za nisko = cel „znika”.

### D4. Kompas zdalny nawigatora stoi lub kłamie (NAW)
- Stoi przy braku prądu przyrządów (B12), wyłączonym wzmacniaczu `NAV_KOMPAS_ZAS` albo zablokowanym aretażu.
- Kłamie o różnicę, jeśli nastawa deklinacji `NAV_DEKLINACJA` jest zła (pokazuje kurs magnetyczny + nastawa).

---

# Część E — braki i rozbieżności z pierwszej wersji katalogu (stan po PR 105 i PR z awariami F)

| # | Było | Stan teraz |
|---|---|---|
| E1 | Wyciek paliwa ~1190 gal/h przy opisie 20 gal/h | **poprawione (PR 105):** 80 gal/h z jednego zbiornika kadłubowego, meldunek z nazwą zbiornika |
| E2 | Antena wleczona nienaprawialna przez F8 | **poprawione (PR 105)** |
| E3 | Pompa podciśnienia: jedna awaria zabija obie | **poprawione (F9):** `PompaPodcisnienia` = lewa, `PompaPodcisnieniaP` = prawa; jedna zostawia ~2,9 inHg |
| E4 | Nadobroty bez szkody | **poprawione (PR 105):** > 3100 obr/min zużywa silnik |
| E5 | Pogięcie skrzydła tylko wizualne | bez zmian |
| E6 | Brak ostrzeżenia między Vne a 1,25 Vne | bez zmian |
| E7 | Klapy powyżej 108 kt bez skutku | **poprawione (F11)** |
| E8 | Twarde wodowanie nie uszkadza kadłuba | **poprawione (F12)** |
| E9 | Brak wody w kadłubie | **poprawione (F6)** |
| E10 | Brak meldunku o zgaśnięciu silnika | **poprawione (PR 105)** |
| E11 | Meldunki zawsze „Mechanik:” | bez zmian |
| E12 | Masa załogi nie przesuwa środka ciężkości | bez zmian (ale woda w przedziałach już go przesuwa) |
| E13 | Brak pożaru, gaśnic, zrzutu paliwa | **poprawione (F1, F2, F5)** |
| E14 (nowe) | Spalone paliwo nie zmniejszało masy samolotu | **poprawione:** masa = masa startowa + zmiana paliwa (spalanie, zrzut) + woda + lód |

---

# Część F — awarie dodane do gry (2026-12-13)

Kod: `game/src/Sim/SystemyAwarieF.cs` (instalacje), `Sim/KabinaAwarie.cs` (nowe elementy), `Gra/KokpitAwarie.cs`
(bryły i efekty), testy `cd game/testy && dotnet run -c Release -- awarie`. Tempa, progi i miejsca w kadłubie to
**założenia gry (C)**, procedury wg AN 01-35ED-1 rozdz. IV. Nowe losowe awarie wchodzą do tej samej puli co część A
(teraz 26 rodzajów). Klapy uszkodzone i przeciek dna **nie losują się** — biorą się tylko z błędów pilota.
Prowadzący test może wywołać awarię na starcie flagą `--awaria=PozarSilnikaL,PozarKadluba:2,PrzeciekKadluba` (nazwy z `enum Awaria`).

### F1. Pożar silnika (L / P) — `PozarSilnikaL/P`
- **Wyzwalacz:** losowy; samozapłon przy głowicach > 290 °C (ok. 0,4 %/s); 35 % szans przy zatarciu silnika.
- **Przebieg:** ogień rośnie (0→100 % w ok. 2,5 min), dopóki paliwo idzie (zawór silnika otwarty
  przy niepustym zbiorniku). Głowice idą w górę, od 50 % ogień niszczy silnik. 35 s ognia od 85 % = **silnik odpada**,
  60 s = **przepalony dźwigar, odpada całe skrzydło** (także po odcięciu paliwa, dopóki ogień nie zejdzie poniżej 85 %).
- **Objawy:** płomień i smuga dymu za gondolą (widać z zewnątrz i z okien), meldunek „POŻAR LEWEGO SILNIKA!” i co 20 s stan w %.
- **Procedura (P1/P2 + MECH):** mechanik zawór silnika `FE_PAL_SIL` → OFF i osłony `FE_OSLONY` → CLOSE, pilot chorągiewka
  (klapka + FEATHER), zapłon OFF dopiero, gdy śmigło stanie (AN rozdz. IV-4). Kolejność z procedury martwego silnika: osobnej
  procedury pożaru silnika ani gaśnic w gondolach instrukcje PBM-5 i PBM-3D (AN 01-35EE-1) nie podają.
- **Gaszenie (od 2026-12-27; wszystkie liczby zgadnięte):** po odcięciu przez 12 s dopala się paliwo z przewodów, potem ogień słabnie
  100 % → 0 w 300 s; śmigło stoi × 3 (nie pompuje oleju), osłony zamknięte × 1,5, prędkość powyżej 120 kt do × 1,75 przy 210 kt,
  wyciek oleju przy obracającym się śmigle × 0,6. Zmierzone przy ok. 130 kt (test `pozar_silnika`):

  | Ogień przy odcięciu | cała procedura | sam zawór |
  |---|---|---|
  | mały (15 %) | 21 s | 54 s |
  | rozwinięty (50 %) | 42 s | 152 s |
  | pełny (100 %), po 10 s zwłoki | 73 s, silnik zostaje | silnik odpada |
  | pełny (100 %), po 25 s zwłoki | silnik odpada, skrzydło zostaje | nie mierzono |
- **Boty:** mechanik zamyka zawór i osłony; drugi pilot-bot, gdy prowadzi, od razu daje śmigło w chorągiewkę. Za sterami robi to gracz.
- **Odwracalność:** ugaszony pożar znika; zużycie silnika zostaje.

### F2. Pożar w kadłubie — `PozarKadluba` (7 miejsc)
- **Miejsca (od 2026-12-26 tylko sprzęt, który ma się od czego zapalić):** tablica elektryczna mechanika, nadajnik GO-9, radar, przewód
  paliwa lewego i prawego silnika, główna wiązka kabli w tylnym kadłubie. Ogień stoi na tym sprzęcie, przy przewodzie paliwa także na
  tym, co skapało na podłogę. Siódme miejsce (od 2026-12-27): zbiornik paliwa pod podłogą, tylko od trafienia w zbiornik (A7).
- **Wyzwalacze:** pocisk albo odłamek, który naprawdę przeszedł przez ten sprzęt, i tylko gdy jest źródło ognia: napięcie w sieci (GO-9
  rozgrzany, radar włączony) albo paliwo w przewodzie (zawór silnika inny niż OFF). Trafienie w pusty przedział nie zapala niczego.
  Przy włączonych losowych pożarach (domyślnie wyłączone) dodatkowo: **zwarcie prądnicy** przy prądnicy `FE_GEN_L/P` ON przez 90 s →
  tablica (po 60 s meldunek „czuć spaleniznę… LEFT/RIGHT GEN. OFF!”, AN rozdz. I); **opary paliwa** — wyciek (A7) bez CO₂ → przewód paliwa;
  **zrzut paliwa przy nadawaniu** → wiązka w tylnym kadłubie.
- **Przebieg:** ogień rośnie (0→100 % w 3 min, a z odciętym prądem albo zaworem paliwa OFF, przy paliwie też z CO₂, w 6 min). Po 30 s
  powyżej 60 % niszczy sprzęt: tablica — przetwornicę (przyrządy stoją, aż mechanik zrobi przerwę INVERTER), GO-9 — lampy nadajnika i odbiornika, radar — radar.
  Przy przewodzie paliwa po 90 s (z odciętym paliwem albo CO₂: 240 s) — **wybuch oparów, odpada całe skrzydło**.
- **Objawy:** płomienie, dym i pomarańczowe światło w przedziale, meldunek z miejscem.
- **Procedura (każdy gracz, najlepiej najbliższy):** zdjąć gaśnicę z uchwytu (`GASNICA_1…4`: bombardier, mechanik,
  przejście za grodzią dźwigara — 5 lb, kadłub tylny), podejść do ognia i **trzymać LPM na ogniu** (`OGIEN`). Gaśnica 2 lb
  starcza na ok. 12 s, 5 lb na 25 s; ogień maleje z pełnego do zera w ok. 7 s gaszenia. Pusta gaśnica — meldunek, następna.
- **Od 2026-12-26:** gaśnicę widać w ręku tego, kto ją zdjął; ogień ma do czterech ognisk (progi 0/30/55/78 %) i gaśnie, gdy strumień trafia w to,
  które pali się teraz. Tempo gaszenia bez zmian. Kliknięcie ognia bez gaśnicy samo zdejmuje ją z uchwytu do 2,4 m albo podświetla najbliższą.

### F3. Ręczna korba klap — `KLAPY_KORBA`, `KLAPY_KORBA_KREC`
- Korba w uchwycie na grodzi (przedział koi, lewa strona), przekładnia pod stropem w przejściu (AN rys. 41).
- **Użycie:** przełącznik klap na pulpicie na **OFF** (inaczej korba nie chodzi — meldunek), korbę klikać: „w przekładni —
  OPUSZCZANIE / PODNOSZENIE”, potem **trzymać LPM na przekładni**. Pełny skok klap ok. **75 s** kręcenia.
- Dopełnienie A6 (silnik klap) i B11 (brak prądu); nie pomaga przy F11 (klapy zaklinowane).

### F4. Awaryjna ręczna pompa paliwa — `POMPA_PAL_RECZNA`
- Kozioł z długą dźwignią i uchem na podłodze pod tablicą mechanika, za schodkami (AN rys. 29). **Działa tylko przy zaworze krzyżowym CROSSOVER**
  (`FE_PAL_KRZYZ`), pompuje z wybranego zbiornika kadłubowego (`FE_PAL_KADL`) do uboższego skrzydła, ok. **8 gal/min** trzymania.
- Na awarię obu pomp przetłaczających (A9 ×2): bez niej paliwo z kadłuba jest niedostępne. Zadanie dla wolnego gracza.

### F5. Awaryjny zrzut paliwa — `FE_ZRZUT_SR`, `FE_ZRZUT_TYL`
- FUEL JETTISON (36) na tablicy elektrycznej mechanika, pod białymi osłonkami: najpierw podnieść osłonkę. Zrzut ze zbiorników kadłubowych środkowego i tylnego,
  **40 gal/min** z każdego (AN 01-35EE-1, wymaga prądu). Meldunek co 30 s, ile zrzucono.
- **Samolot naprawdę lżeje** (masa liczy paliwo) — po utracie silnika przy dużej masie zrzut pozwala utrzymać wysokość (AN IV-4j).
- **AN:** przed zrzutem wyłączyć radio i zasilanie wieżyczki ogonowej. Nadawanie podczas zrzutu = pożar w kadłubie tylnym (F2).

### F6 + F12. Woda w kadłubie, przeciek dna — `PrzeciekKadluba`
- **Wyzwalacz:** twarde wodowanie — przyziemienie po locie z opadaniem > **3,5 m/s** (~700 ft/min) albo obciążenie samego dna (bez pływaków, uśrednione 0,05 s) > **3,2 g** (np. pchanie nosa w falę na rozbiegu przy wysokim morzu). Poprawny rozbieg (trym 4,5°) daje 1,4–2,4 g, także przy wysokim morzu.
  Pęka dno w przedziale kabiny albo środkowym, przeciek 6–40 L/s (zależnie od uderzenia).
  Dno już dziurawe pęka tak samo, a dziura się poszerza (do 2027-01-02 otwarty przeciek blokował pęknięcie).
  **Uderzenie zostaje na resztę lotu** (Sim/Wstrzas.cs, od 2027-01-02): powyżej 3,2 g skrzydła, usterzenie, łoża silników i dno tracą część wytrzymałości
  (4,2 g: ok. 20 %, sumuje się z dziurami i następnymi uderzeniami, najwyżej 65–70 %). Skutek: skrzydło, ogon albo silnik urywa się przy słabszym przeciążeniu. Naprawa: F8 albo nowy lot. Współczynniki zgadnięte.
- **Przebieg:** na wodzie woda wlewa się dziurą (szybciej, im głębiej siedzi kadłub); w locie wycieka tą samą dziurą.
  Woda jest **masą w swoim przedziale** — samolot siada głębiej i przegłębia się; pełny przedział przelewa się do sąsiednich;
  dość wody = kadłub tonie (wypór się kończy). 5 przedziałów wodoszczelnych: dziobowy, kabina, środkowy, tylny, ogonowy.
- **Objawy:** strumień wody z dna w miejscu przecieku, tafla wody w przedziale (gdy wyżej niż podłoga), meldunek co minutę ile ton.
- **Procedura (2 graczy):** jeden **trzyma LPM na przecieku** (`PRZECIEK`, ok. 25 s) — dziura uszczelniona, cieknie o 85 % mniej;
  drugi ustawia **zawór zęzy** (`ZEZA_WYBOR`, przedział) i **trzyma pompę zęzową** (`ZEZA_POMPA`, ok. 4 L/s). Uwaga: sama pompa
  nie nadąży za dużym nieuszczelnionym przeciekiem.
- **Kilka dziur naraz:** strumień i miejsce do uszczelniania są przy największej; po jej uszczelnieniu przechodzą do następnej (meldunek podaje przedział).
- **Pompy ręczne** (2026-12-24): model `POMPY.glb` ← `tools/models/pompy.py` (tylko numpy), ruch i napisy `Gra/KokpitPompy.cs`.
  Stoją na grodzi pod tablicą mechanika (st. 7,1, wejście przez drzwi grodzi albo schodkami 53). Celownik na pompie albo zaworze
  pokazuje litry wody w przedziałach; pompa, która nic nie ciągnie, mówi dlaczego (zawór OFF, suchy przedział, brak CROSSOVER).
  Źródła: AN rys. 29 i 32, rozdz. II 3i (pompa w „fuel trunk section”, 120 ruchów/min), SAD s. 85 poz. 66.
  Uproszczenie: według AN pompa z rys. 32 odwadnia zbiorniki paliwa w kadłubie; wodę z zęz usuwały przenośne pompy elektryczne
  z gniazd 24 V (AN V-8), których gra nie ma. **Zgadnięte:** 4 L/s, wymiary, barwy, numery przedziałów na tarczy, dokładne miejsce na grodzi.

### F7. Lot na jednym silniku z ciężkim samolotem
- Nie osobna awaria, tylko połączenie: F1/A1 + masa (F4, klawisz masy) + zrzut paliwa (F5) + chorągiewka i osłony.
  Wszystkie elementy są w grze; scenariusz można ustawić flagą `--awaria=PozarSilnikaL` przy dużej masie.

### F8. Rozcieńczanie oparów CO₂ — `FE_CO2`
- Czerwona rączka na płytce u mechanika (AN rys. 40). Pociągnięta: wyciek paliwa nie zapala przedziału zbiorników,
  a pożar tam rośnie 2× wolniej i wybucha dopiero po 240 s zamiast 90 s. Zmniejsza też szansę zapłonu trafionego zbiornika w kadłubie (A7). Ciągnąć przed walką; bot mechanika robi to sam.

### F9. Pompa podciśnienia jednej strony — `PompaPodcisnienia` (L), `PompaPodcisnieniaP`
- Jedna pompa: ~2,9 inHg, żyroskopy słabsze, ale żyją. Groźnie robi się, gdy stanie silnik drugiej strony — wtedy zero.

### F11. Klapy uszkodzone przy przekroczeniu 108 kt — `KlapyUszkodzone`
- Klapy wysunięte > 5 % przy > 113 kt: meldunek „drgają! Limit 108 kt”. Powyżej **125 kt** przez ok. 4 s (szybciej przy większej
  prędkości) — klapy **zaklinowane** w tym położeniu, wyskakuje wyłącznik klap, dodatkowy opór. Nie da się ich ruszyć ani korbą.

### F13. Radio: lampy — `LampaNadajnika`, `OdbiornikRadia`
- **Lampa nadajnika:** losowa albo z przegrzania — kluczowanie przy prądzie anody > 80 % (źle dostrojony obwód PA) łącznie 25 s.
  Objaw: brak prądu anteny, baza nie słyszy. **Odbiornik:** losowy RAX milknie (LOW / MEDIUM / HIGH).
- **Naprawa (RADIO):** wyłączyć dane urządzenie (`GO9_ZAS` albo `RAX_*_WL` na OFF), **trzymać LPM na skrzynce lamp zapasowych** (przy
  stanowisku, na podłodze) ok. 12 s. Zapas: **3 lampy** na lot.

### F14. Radar — `Radar`
- Obraz gaśnie, nadajnik nie pracuje. **Naprawa (NAW):** `RADAR_ZAS` OFF na co najmniej 60 s, włączyć, rozgrzać (60 s).
  W 60 % wraca sprawny, w 40 % „słaby magnetron” — zasięg wykrycia okrętu o połowę mniejszy do końca lotu.

### F15. Przetwornica — `Przetwornica` (PR 105)
- Przyrządy AC i kompasy stoją; mechanik `FE_INWERTER` OFF na 10 s, potem ON (przerwa zgadnięta).

### F16. Olej autopilota — `OlejAutopilota`
- Ciśnienie oleju AP spada przez ok. 3 min; od ok. 75 % meldunek „autopilot szarpie”, poniżej 100 psi AP się rozłącza. Lot ręczny.

### F17. Oblodzenie płatowca i śmigieł
- Tylko powyżej izotermy 0 °C (w tropiku ok. 14 000 ft): co minutę 20 % szans na chmurę na 2–6 min. W chmurze lód na
  skrzydłach (pełny w 5 min: +1,5 m² oporu, +600 kg) i na śmigłach (pełny w 3,5 min: −18 % mocy).
- **Procedura (MECH):** `FE_ODLODZ_SKRZ` ON (odladzacze gumowe, lód schodzi w ~1 min), śmigła: ANTI-ICER `FE_ODLODZ_REO`
  (ilość alkoholu, OFF = wyłączone). Albo zejść niżej — poniżej +3 °C lód sam topnieje.

### F18. Pęknięta szyba — `SzybaPeknieta`
- Od 2026-12-26 pojawia się, gdy pocisk albo odłamek naprawdę trafi w oszklenie kabiny pilotów. Meldunek, +0,08 m² oporu, przestrzelina
  z pęknięciami na szybie, szum opływu w pobliżu otworu. Odłamki szkła ranią lekko, głównie twarz i ręce, do 1,5 m od szyby.
- Okna i wieżyczki pękają tak samo, bez tej awarii. Szyby wracają po F8 (naprawa wszystkiego) i w nowej misji.

### F20. Woda w paliwie — `WodaWPaliwie`
- Losowo jeden silnik co 3–10 s traci na pół sekundy 70 % mocy (przerywa, odbicie w kierunku). Meldunek mechanika co minutę.
- **Naprawa (MECH):** spust osadnika `FE_PAL_SPUST` DRAIN łącznie **25 s** (wypuszcza też ~1 gal/min ze skrzydeł) — potem zamknąć.
  Mechanik komputerowy robi to sam.

### Pominięte na razie
- Nic: dziury w zbiornikach są w A7, ranni członkowie załogi weszli ze strzelcami.

---

## Przestrzelony sprzęt i pancerz (od 2026-12-26)

Pocisk albo odłamek musi naprawdę dolecieć do obrysu urządzenia (`Systemy.SprzetPsuty`), dawniej radio i radar psuły się losowo od każdej
dziury w okolicy. Szansa zepsucia: 7,7 mm ok. 26 %, 13,2 mm ok. 47 %, 20 i 25 mm zawsze.

| Trafione | Skutek | Co zrobić |
|---|---|---|
| Nadajnik GO-9 | `LampaNadajnika` | F13: lampa z zapasu |
| Odbiorniki RAX | `OdbiornikRadia` (jeden z trzech) | F13: inny odbiornik albo lampa z zapasu |
| Radar | `Radar`; po restarcie nadaje tylko słabo (zasięg o połowę mniejszy) | F14 |
| Tablica mechanika | rozbity zegar (7,7 mm: jeden, odłamki: do trzech), wskazówka stoi; co trzecie trafienie także prądnica, pompa przetłaczająca albo przetwornica | zegara w locie nie naprawisz: czytać z tablicy pilotów i z drugiego wskaźnika |

Płyty pancerne (`Sim/Pancerz.cs`, rozmieszczenie wg AN 01-35ED-1, rys. 3–8, czyli PBM-5): 2 za fotelami pilotów, 6 za pokładem lotniczym,
po 1 za włazami burtowymi, osłony twarzy i ciała w wieżyczkach (obracają się z nimi), 2 przy przewodach paliwa. Zatrzymują 7,7 mm i odłamki;
13,2 mm przechodzi przez płytę 9,5 mm, jeśli trafi prawie prosto. Zgadnięte: grubości (poza wieżyczką dziobową i grzbietową), wymiary płyt,
miejsce płyt przewodów paliwa, zdolność przebijania.

## Objaw → co robi gracz → kto (nowe awarie)

| Objaw | Co robić | Kto |
|---|---|---|
| Płomień i dym za silnikiem, „POŻAR SILNIKA” | zawór silnika OFF, osłony CLOSE; chorągiewka; zapłon OFF, gdy śmigło stanie; ewent. nurkowanie | P1/P2 + MECH |
| Dym i ogień w przedziale | zdjąć gaśnicę, trzymać LPM na ogniu | najbliższy gracz |
| „czuć spaleniznę od tablicy” | prądnica (`FE_GEN_L/P`) OFF | MECH |
| Woda tryska z dna, „woda w kadłubie” | trzymać na przecieku; zawór zęzy + pompa zęzowa | 2 wolnych graczy |
| Klapy nie jadą, nie ma prądu | przełącznik klap OFF, korba w przekładnię, kręcić | dowolny gracz (P2) |
| Paliwo w kadłubie, puste skrzydła, pompy przetłaczające padły | CROSSOVER + pompa ręczna paliwa | MECH + pomocnik |
| Trzeba odciążyć samolot | zrzut paliwa (radio OFF!) | MECH, RADIO |
| Silnik przerywa co kilka sekund | spust osadnika 25 s | MECH |
| Lód na skrzydłach/śmigłach | odladzacze skrzydeł, alkohol na śmigła, niżej | MECH, P1 |
| Baza nie słyszy, prąd anteny zero | GO-9 OFF, wymiana lampy (skrzynka) | RADIO |
| Odbiornik milczy | drugi odbiornik albo wymiana lampy | RADIO |
| Radar zgasł | zasilanie OFF 60 s, ON, rozgrzać | NAW |
| Autopilot szarpie / się wyłącza | lot ręczny | P1/P2 |
| „Klapy drgają, limit 108 kt” | zwolnić albo schować klapy, zanim się zaklinują | P1/P2 |


---

## Szybka ściągawka dla prowadzącego test

| Objaw | Najpierw sprawdź | Kto |
|---|---|---|
| Spada ciśnienie oleju | A1 → chorągiewka zanim zatrze | P1 + MECH |
| Spada ciśnienie paliwa | A2 → booster EMERGENCY | MECH |
| Rosną obroty ponad 2800 | A5 → DEC RPM, STAŁY SKOK | P1/P2 |
| Spada ładowanie powoli | B4 lód → ALTERNATE; A8 iskrownik → próba L/R | MECH / P1 |
| Silnik nagle staje | B5: mieszanka, zawór, zbiornik, PULL OFF | MECH + P1 |
| Horyzonty odpływają | A4 → przyrządy elektryczne, kompas | P1/P2, NAW |
| Klapy nie jadą | A6 → kasować BEZP_KLAPY krokami; B11 prąd | P1/P2 |
| Prądnica nie ładuje | A3; obie → odbiorniki OFF, agregat | MECH |
| Paliwa ubywa za szybko | A7, B8 (spust!) | MECH + NAW |
| Czerwona lampka FUEL TRANSFER | B7 → zmienić zbiornik kadłubowy w 5 min | MECH |
| Baza nie odpowiada | D2 (kanał 2, strojenie, długość depeszy) | RADIO |
| Radar bez echa | D3 (SEARCH, strojenie 0,30, wysokość) | NAW |
