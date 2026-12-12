# Katalog awarii — PBM-3D Mariner (stan kodu 2026-12-12)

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

**Część E — czego w grze NIE ma i rozbieżności w kodzie** (do decyzji)

**Część F — propozycje nowych awarii (wg AN 01-35ED-1 i realiów 1944)** — oddzielnie, z oceną dla 5 graczy

---

## Jak działają losowe awarie (mechanizm)

- Włącznik: **F6** (domyślnie włączone), **F7** awaria teraz, **F8** napraw wszystko, **F11** pokaż aktywne (prowadzący test).
- Losują się **tylko w powietrzu** (nie na wodzie). Pierwsza po **4–10 min** lotu (240–600 s), kolejne co **7–15 min**
  (420–900 s). Najwyżej **3 aktywne naraz** (licznik obejmuje też awarie wywołane przez załogę, np. spaloną pompę).
- 15 rodzajów z równym prawdopodobieństwem (strony L/P liczą się osobno). Awaria silnika klap nie wypada, gdy klapy są
  schowane i przełącznik stoi na OFF (nikt by jej nie zauważył).
- Wylosowana awaria **zostaje do końca lotu** — w grze nie ma naprawy w locie poza F8 (jedyny wyjątek: wyłącznik klap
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
- **Kto reaguje:** MECH — `FE_BOOST_L/P` na **EMERGENCY** (wymaga szyny `FE_SZYNA_6` i bezpiecznika pilotów `BEZP25_2/3`).
  Mechanik AI robi to sam. Wg AN alternatywa: zawór silnika na HULL TANK (pompa przetłaczająca daje 17,5 psi).
- **Skutek zignorowania:** na NORMAL silnik ciągnie ok. 90 %; przy wyłączonym boosterze albo bez prądu — dławi się
  i może zgasnąć (B5).
- **Odwracalność:** obejście pełne, dopóki jest prąd i paliwo w skrzydle.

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
- **Przebieg (uwaga, uproszczenie):** w kodzie jedna awaria odejmuje 1,6 z 2 pomp — podciśnienie spada z ~4,6 do
  **~1,2 inHg** nawet przy obu silnikach. Poniżej 3,5 inHg żyroskopy słabną, poniżej 1,5 nie trzymają wcale i dryfują.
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
- **Przebieg:** wyskakuje wyłącznik `BEZP25_1`; klapy stają tam, gdzie były. Po wciśnięciu wyłącznika silnik rusza,
  ale wyłącznik znów wyskakuje losowo (średnio po ok. 1,7 s ruchu) — zwarcie.
- **Objawy:** wskaźnik klap stoi mimo przełącznika; wyłącznik w pozycji WYSUNIĘTY.
- **Kto reaguje:** P1/P2 — kasować `BEZP25_1` i przesuwać klapy krokami; albo wodować bez klap (większa prędkość,
  przeciągnięcie bez mocy 67–81 kt zamiast 57–69 kt z klapami, AN).
- **Skutek zignorowania:** dłuższy, szybszy dobieg na wodzie; przy wodowaniu na fali — ryzyko C4.
- **Odwracalność:** częściowa (krokami). Ręcznej korby klap z AN (rys. 41) jeszcze nie ma — patrz F.

### A7. Wyciek paliwa — `WyciekPaliwa`
- **Wyzwalacz:** losowy.
- **Przebieg:** ubywa paliwa z najpełniejszego zbiornika kadłubowego (gdy kadłub pusty — ze skrzydła).
  **Tempo w kodzie: 0,9 kg/s ≈ 1190 gal/h**, choć komentarz mówi „ok. 20 gal/h” — patrz E (rozbieżność do decyzji).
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
- **Objawy:** wskaźnik zbiornika skrzydłowego spada poniżej 190 gal i nie wraca; pompa nie pobiera prądu.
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
- **Progi:** norma pracy 180–230 °C; **> 260 °C** (AN: 260 °C dopuszczalne najwyżej 1 h przy mocy nominalnej) —
  zużycie silnika rośnie o (T − 260)/40 na minutę: przy **300 °C ≈ 1 min do zatarcia**, przy 280 °C ≈ 2 min.
- **Objawy:** termometr głowic u mechanika; meldunek „głowice X°C — za gorąco!” (co 40 s). Spadek mocy do 30 % przed zatarciem.
- **Reakcja:** MECH otwiera osłony, przechodzi na AUTO RICH; P1 zdejmuje moc / zwiększa prędkość.
  AI: otwiera osłony powyżej 215 °C, przymyka poniżej 175 °C (osłony otwarte = większy opór).
- **Skutek:** B3. **Odwracalność:** temperatura tak; zużycie silnika **nie cofa się** do końca lotu.

### B2. Nadmierne ładowanie — detonacja
- **Wyzwalacz:** sprężarka na **HIGH** nisko (AN: nie poniżej 11 500 ft, nie do startu) i za dużo przepustnicy.
  Na LOW ładowanie jest fizycznie ograniczone do ~53 inHg, na HIGH do 66 inHg.
- **Progi:** limit startowy 52,5 inHg; **powyżej 56 inHg** zużycie rośnie o (MP − 56)/8 na minutę: przy **64 inHg ≈ 1 min do zatarcia**.
- **Objawy:** manometr ładowania; meldunek „X cali ładowania — za dużo, stuka!” (co 30 s).
- **Reakcja:** P1 cofa przepustnicę, MECH `FE_SPR` → LOW. AI przełącza LOW poniżej 11 500 ft.
- **Skutek:** B3. **Odwracalność:** jak B1.

### B3. Zatarcie silnika
- **Wyzwalacz:** licznik zużycia silnika dochodzi do 1 — z braku oleju (A1), przegrzania (B1) lub detonacji (B2);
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
  lub pustym wybranym zbiorniku — gaźnik ma zapas tylko na **ok. 3 s** (krócej na dużym gazie);
- pusty zbiornik skrzydłowy, gdy nic go nie dolewa (A9, B7, przełącznik zbiornika `FE_ZBIORNIK` na OFF);
- zapłon OFF, gałka **PULL OFF** wyciągnięta (gasi oba!), iskrownik z awarią A8 wybrany na L;
- głód paliwa (ciśnienie < ok. 3 psi) przy obrotach < 900; obroty < 250 bez rozrusznika; brak paliwa w ogóle.
- **Objawy:** spadek obrotów i ładowania, asymetria ciągu, odbicie w kierunku. Meldunku „zgasł” **nie ma** (patrz E) —
  widać to na przyrządach i w dźwięku.
- **Reakcja:** usunąć przyczynę, rozruch (B6). W powietrzu: chorągiewka, jeśli rozruch się nie uda.

### B6. Nieudany rozruch / zalany silnik
- **Warunki rozruchu:** zapłon BOTH i PULL OFF wciśnięta; prąd (rozrusznik 300 A; AI odmawia poniżej 20 V —
  AN: nie uruchamiać z samych akumulatorów); szyna rozruszników `FE_SZYNA_4`; śmigło nie w chorągiewce;
  paliwo z pompki rozruchowej (szyna 5, ciśnienie pomocnicze > 5 psi) albo z gaźnika (mieszanka ≠ IDLE CUT-OFF, > 6 psi).
- **Zalanie:** pompka trzymana za długo (paliwo > 1,3 jednostki, ok. 3 s pompowania) — silnik nie zaskoczy, dopóki paliwo
  nie odparuje (ok. 30 s na jednostkę).
- **Objawy:** meldunek „nie zaskoczył — zapłon wyłączony / brak paliwa / zalany”.
- **Kto:** MECH (rozrusznik, pompka, mieszanka), P1 zapłon. **Odwracalność:** pełna.

### B7. Pompa przetłaczająca na pustym zbiorniku
- **Wyzwalacz:** pompa pracuje (AUTOMATIC dolewa albo HULL TANK), a wybrany zbiornik kadłubowy jest pusty.
- **Objawy:** **czerwona lampka FUEL TRANSFER** u mechanika (rys. 28-33).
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
- **Szyna martwa:** `FE_AKU` OFF i żadna prądnica nie daje prądu → 0 V natychmiast.
- **Akumulator:** 34 Ah (C); ładuje się tylko z prądnic/agregatu (prądnice od 1300 obr/min silnika).
- **Przeciążenie:** pobór > moc źródeł (np. dwa rozruchy, wszystkie odbiorniki, jedna prądnica) → 25,5 V i akumulator się
  rozładowuje mimo pracy prądnic.
- **Poniżej 18 V** nie działa: klapy, pompy w skrzydłach i przetłaczające, osłony i chłodnice, skok śmigieł, autopilot,
  radio, radar, przyrządy elektryczne, rozruch.
- **Kto:** MECH (woltomierz, amperomierze, wyłączniki szyny), cała załoga ogranicza odbiorniki.
- **Odwracalność:** pełna, jeśli zostanie choć jedno źródło.

### B12. Przyrządy elektryczne martwe
- Przyrządy elektryczne (zakrętomierze, termometry, wysokościomierz radiowy, kompasy zdalne) wymagają prądu,
  wyłącznika pilotów `BEZP25_4` **i** przetwornicy `FE_INWERTER` u mechanika. Wyłączenie któregoś = wskazówki stają.

### B13. Autopilot się rozłącza
- Sperry A-3 działa tylko przy: prądzie, `BEZP12_6`, `AP_BLOKADA`, odblokowanych klatkach żyroskopów, ciśnieniu oleju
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
- Przyczyny: brak `FE_RADIO`/`FE_SZYNA_11`, nadajnik nierozgrzany (30 s), źle dostrojony obwód PA lub antena
  (wysoki prąd anody, niski prąd anteny), zły kanał (baza słucha 4235 kHz, kanał 2), depesza < 2,5 s, odległość >
  zasięgu (antena wleczona do 3000 km, stała do 900 km, × jakość strojenia).
- Komunikaty: „baza nasłuchuje na 4235 kHz”, „za krótka depesza”, „baza nie odpowiada (za słaby sygnał)”.
- Skutek dla misji: bez potwierdzenia bazy misja nie przechodzi do etapu „zameldowano”.

### D3. Radar bez obrazu / bez echa (NAW)
- Wymaga prądu, `RADAR_ZAS`, `FE_SZYNA_10`, `BEZP12_3`, rozgrzania **60 s**, nadajnika `RADAR_NAD`.
- Echo okrętu tylko w trybie SEARCH (nie BEACON), w zakresie, przy strojeniu 0,30 ± 0,15 i w horyzoncie radarowym
  (4120 × (√wysokość + √15) m, najwyżej 55 km). Lot za nisko = cel „znika”.

### D4. Kompas zdalny nawigatora stoi lub kłamie (NAW)
- Stoi przy braku prądu przyrządów (B12), wyłączonym wzmacniaczu `NAV_KOMPAS_ZAS` albo zablokowanym aretażu.
- Kłamie o różnicę, jeśli nastawa deklinacji `NAV_DEKLINACJA` jest zła (pokazuje kurs magnetyczny + nastawa).

---

# Część E — czego nie ma i rozbieżności w kodzie

Do decyzji — nic z tego nie zostało zmienione w tym PR.

1. **Wyciek paliwa (A7) jest ~60 × szybszy niż komentarz:** kod odejmuje 0,9 kg/s (≈ 1190 gal/h), komentarz mówi
   „ok. 20 gal/h”. Przy pełnych zbiornikach (~3000 gal) to 2–3 h do suchych zbiorników, czyli w praktyce przerwana misja.
   Trzeba wybrać: poprawić liczbę (np. 60–100 gal/h — poważne, ale do opanowania) albo poprawić komentarz.
2. **Antena wleczona (D1) nie jest naprawiana przez F8 ani reset na wodę** — zostaje zerwana do restartu gry.
3. **Pompa podciśnienia (A4)** jedną awarią wyłącza w praktyce obie pompy (−1,6 z 2). W samolocie są dwie pompy —
   realniej: awaria jednej strony (podciśnienie spada, ale zostaje ~2,9 inHg i przełącznik zaworu wyboru).
4. **Nadobroty (A5)** nie robią szkody — tylko meldunek. W realu > ~3000–3100 obr/min grozi zniszczeniem silnika.
5. **Pogięcie skrzydła (C1)** jest tylko wizualne: nie zmienia aerodynamiki ani nie obniża progu urwania.
6. **Między Vne a 1,25 Vne (210–262 kt)** brak jakiegokolwiek ostrzeżenia (buffet, drgania, dźwięk).
7. **Klapy powyżej 108 kt** (limit z AN) nic nie robią — można je wysuwać przy każdej prędkości.
8. **Twarde wodowanie** jest mierzone (`MaxUderzenieG`, HUD), ale nie uszkadza kadłuba ani dna — szkodzi tylko pływakom.
9. **Woda w kadłubie** — PR 92 dotyczył tylko rysowania oceanu we wnętrzu; zalewania/przecieków/pomp zęzowych nie ma.
10. **Brak meldunku o zgaśnięciu silnika** (B5) i o pustym zbiorniku skrzydłowym — przy człowieku-mechaniku łatwo przeoczyć.
11. **Meldunki zawsze podpisane „Mechanik:”**, także gdy przy tablicy stoi gracz — przy grze z żywym mechanikiem warto
    rozważyć, by objawy szły tylko na jego tablicę, a on meldował głosem (lepsza współpraca).
12. **Masa załogi** nie przesuwa środka ciężkości (AN: załoga do przodu = CG 25 % MAC → +5 kt przeciągnięcia).
13. **Brak pożaru, ostrzału, gaśnic, zrzutu paliwa awaryjnego** — w kodzie jest tylko spust osadników.

---

# Część F — propozycje nowych awarii (jeszcze nie ma ich w grze)

Źródło: AN 01-35ED-1 (instrukcja dla PBM-5, najbliższa dostępna; rozdz. II p. 3, rozdz. III p. 10, rozdz. IV p. 2–4),
realia PBM-3D na Pacyfiku 1944 (patrole VP-202 z Marshalli: wielogodzinne loty nad wodą, start z otwartego morza
w upale, ostrzał przeciwlotniczy statków i wysp, rzadziej myśliwce). Ocena „dla 5 graczy” = ile osób ma przy niej co robić
i czy tworzy rozmowę na pokładzie. ★★★ = bardzo warto do pre-alfy, ★★ = warto później, ★ = ozdobnik.

| # | Propozycja | Opis i źródło | Kto gra | Ocena |
|---|---|---|---|---|
| F1 | **Pożar silnika** | Z wycieku paliwa/oleju przy gorącym silniku albo z ostrzału. Objaw: dym, lampka/meldunek, rosnąca temp. Procedura: zawór paliwa OFF, chorągiewka, zapłon OFF, (CO₂ silnikowe — **do sprawdzenia w źródłach**: AN wymienia tylko 4 gaśnice ręczne i rozcieńczanie oparów w kadłubie). Nieugaszony → przepalenie dźwigara → C2. | P1, P2, MECH, ktoś z gaśnicą | ★★★ |
| F2 | **Pożar w kadłubie / instalacji elektrycznej** | Zwarcie prądnicy (AN: przy zwarciu wyłączyć wzbudzenie, „fire hazard”), dym w przedziale. Gaśnice ręczne: przedział bombardiera, stanowisko mechanika, przejście (5 lb), kadłub tylny. Gracz musi wstać, dojść, zgasić. | MECH, RADIO/NAW (chodzą) | ★★★ |
| F3 | **Ręczna korba klap** | AN IV-3a: korba na grodzi 20, przekładnia w suficie przejścia. Dopełnienie A6 — ktoś inny niż pilot kręci przez minutę-dwie. | dowolny wolny gracz | ★★★ |
| F4 | **Ręczna pompa paliwa** | AN II-3, rys. 29: przy awarii obu pomp przetłaczających CROSSOVER + pompa ręczna do zbiorników skrzydłowych. Fizyczne pompowanie przez gracza. | MECH + pomocnik | ★★★ |
| F5 | **Awaryjny zrzut paliwa** | AN IV-3d: przełączniki JETTISON (środkowy, tylny kadłubowy) u mechanika; wcześniej wyłączyć radio i zasilanie wieżyczki ogonowej, ostrzec załogę. Po utracie silnika przy dużej masie — trzeba zrzucić, żeby utrzymać wysokość (AN IV-4j). | MECH, RADIO, P1 | ★★★ |
| F6 | **Przeciek kadłuba / woda w zęzie** | Po twardym wodowaniu (E8) albo ostrzale: woda w przedziale, 5 przedziałów wodoszczelnych (AN), drzwi grodzi, pompa/czerpak. Na wodzie po wodowaniu awaryjnym — walka o pływalność do przybycia pomocy. | cała załoga | ★★★ |
| F7 | **Lot na jednym silniku z ciężkim samolotem** | Już fizycznie możliwy — brakuje „ciężaru” procedury: osłony martwego silnika zamknięte, dobrego przymknięte do 20°, klapy UP, zrzut bomb/paliwa, liczenie zasięgu (AN IV-4). Proponuję tylko scenariusz misji + lista kontrolna. | wszyscy | ★★★ |
| F8 | **Ostrzał AA — dziury w zbiornikach** | Zbiorniki Mareng samouszczelniające (AN), ale nie zbiorniki w komorach bombowych; rozcieńczanie oparów CO₂ uruchamiane rączką przed rejonem walki (AN IV-2f(5)) — zapomniane = większa szansa pożaru F1/F2. Wymaga celów, które strzelają. | MECH, P1 | ★★ (po strzelcach) |
| F9 | **Awaria jednej pompy podciśnienia + zawór wyboru** | Realniejsza wersja A4 (E3): jedna strona słabnie, drugi silnik trzyma żyroskopy; przy wyłączeniu silnika nagle zostaje tylko jedna. | P1, MECH | ★★ |
| F10 | **Nadobroty niszczące silnik** | Uzupełnienie A5/E4: > 3100 obr/min przez kilka s = zużycie jak B1. Daje A5 prawdziwą stawkę. | P1/P2 | ★★ |
| F11 | **Klapy uszkodzone przy przekroczeniu 108 kt** | AN: klapy ≤ 108–110 kt. Pogięte klapy = asymetria/zakleszczenie. Uczy dyscypliny pilotów. | P1/P2 | ★★ |
| F12 | **Uszkodzenie dna przy twardym wodowaniu** | Uderzenie > ~2,5–3 g (do ustalenia z testów) = przeciek (F6). | P1, cała załoga | ★★ |
| F13 | **Awaria odbiornika / nadajnika radia** | Spalona lampa (np. w GO-9 po długim kluczowaniu przy złym strojeniu — wysoki prąd anody), wymiana z zapasu, przełączenie na drugi odbiornik RAX. | RADIO | ★★ |
| F14 | **Awaria radaru** | Magnetron/przetwornica, zakłócenia, wilgoć — obraz gaśnie albo szumi; wymaga wyłączenia, odczekania, przestrojenia. Zmusza do nawigacji zliczeniowej. | NAW | ★★ |
| F15 | **Awaria kompasu / żyrokompasu u nawigatora** | Przetwornica (`FE_INWERTER_WYB` MAIN/SPARE już jest na tablicy, ale nieaktywna) — awaria przetwornicy głównej = przyrządy AC giną, mechanik przełącza na SPARE. Gotowa „półka”. | MECH, NAW | ★★★ (tanie) |
| F16 | **Wyciek hydrauliki / oleju autopilota** | Ciśnienie oleju AP spada, AP pracuje szarpiąco albo wcale. | P1 | ★ |
| F17 | **Oblodzenie płatowca** | Odladzacze (`FE_ODLODZ_*` są, nieaktywne). Na Pacyfiku 1944 rzadkie (tylko wysoko w chmurach burzowych) — mała wartość. | P1, MECH | ★ |
| F18 | **Pęknięta szyba / porwany właz** | Hałas, przeciąg, papiery nawigatora fruwają (AN IV-4g: włazy zamknięte = mniejszy opór). Klimat, mało mechaniki. | NAW | ★ |
| F19 | **Ranny członek załogi** | Ostrzał/turbulencja — stanowisko nieobsadzone, apteczka u mechanika (AN). Zmusza do zamiany ról. | wszyscy | ★★ (po strzelcach) |
| F20 | **Zatkany filtr / woda w paliwie** | Zatankowane z tankowca w lagunie — woda w osadnikach; przerywana praca silnika, aż mechanik spuści osadnik (`FE_PAL_SPUST` nabiera sensu). | MECH | ★★ |

**Rekomendacja do pre-alfy (najwięcej współpracy za najmniej kodu):** F15 (przetwornica SPARE — przełącznik już stoi),
F3 (korba klap), F5 (zrzut paliwa), F1 + F2 (pożar silnika i w kadłubie z gaśnicami do przyniesienia), F7 jako scenariusz.
Przed nimi warto rozstrzygnąć E1 (tempo wycieku paliwa) i E10 (meldunek o zgaśnięciu silnika).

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
| Klapy nie jadą | A6 → kasować BEZP25_1 krokami; B11 prąd | P1/P2 |
| Prądnica nie ładuje | A3; obie → odbiorniki OFF, agregat | MECH |
| Paliwa ubywa za szybko | A7, B8 (spust!) | MECH + NAW |
| Czerwona lampka FUEL TRANSFER | B7 → zmienić zbiornik kadłubowy w 5 min | MECH |
| Baza nie odpowiada | D2 (kanał 2, strojenie, długość depeszy) | RADIO |
| Radar bez echa | D3 (SEARCH, strojenie 0,30, wysokość) | NAW |
