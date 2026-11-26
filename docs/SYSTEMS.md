# Systemy pokładowe B-17F — plan projektowy

Status: plan zaakceptowany 2026-11-24. Zrobione: **S1** (rdzeń), **S2**
(elektryka), **S3** (paliwo), **S4** (olej, turbo) i **S5** (hydraulika, podciśnienie,
odladzanie), **S6** (tlen), **S7** (ogień, gaszenie, zdarzenia dla efektów) i **S8** (panel mechanika, procedury, mechanik AI) — patrz §18. Reszta to plan. Wartości
historyczne niepewne mają znacznik `HIST-TODO` i trafią do pól `hist_todo`
danych, tak jak w reszcie projektu. Źródło nadrzędne: instrukcja pilota
B-17F **AN 01-20EF-1**; przy rozbieżnościach z pamięcią/opracowaniami
wygrywa instrukcja.

Cel: każdy system jest **grafem fizycznych podzespołów** (zbiornik, przewód,
zawór, pompa, szyna, bezpiecznik, przewód elektryczny, odbiornik), a nie
zestawem flag. Wskaźnik w kokpicie czyta czujnik wpięty w konkretny węzeł
grafu, przełącznik w kokpicie steruje konkretnym elementem grafu, a pocisk
uszkadza konkretny element grafu. Awaria „sama się propaguje”, bo wynika z
fizyki sieci, a nie ze skryptu „jeśli trafiony generator, to...”.

---

## 1. Stan dzisiaj (punkt wyjścia)

| Co | Gdzie | Co się zmieni |
| --- | --- | --- |
| Zbiorniki (4 główne + 2 Tokyo), pobór na silnik, przelew Tokyo | `MassModel.draw_fuel/step_transfers`, `TankData` | `FuelSystem` przejmuje przepływy; `MassModel.fuel_l` zostaje jedynym źródłem masy paliwa |
| Olej silnika, rezerwa chorągiewkowania, wyciek | `Powerplant.oil_l`, `oil_leak_l_s` | zbiornik oleju i przewody w `OilSystem`, `Powerplant` dostaje ciśnienie oleju z grafu |
| Dopływ paliwa do silnika | `Powerplant.fuel_available: bool` | ciśnienie paliwa na gaźniku [psi] + przepływ; zanik = przerywanie, potem zgaśnięcie |
| Turbo, awarie TURBO / RUNAWAY, pożar turbo | `Powerplant._step_turbo/_step_damage` | regulator olejowy F (patrz §7) jako osobny element grafu oleju |
| Zegar, radiokompas, tlen, woltomierz, hydraulika, podciśnienie | `FlightInstruments.values` (klucze `clock_h`, `adf_rel_deg`, `oxygen_psi`, `oxy_flow`, `volts`, `hyd_psi`, `suction_inhg`) — wspólne dla kokpitu i nawigatora | **klucze zostają**, ale wartości liczą systemy; `FlightInstruments` tylko je przepisuje (§12) |
| Dźwignie silnika | `EngineControls` | dochodzą `SystemControls` (przełączniki systemów) w tym samym stylu |

Zasada przejścia: każdy krok refaktoryzacji zostawia działające wskaźniki i
zielone testy (stare testy powerplantu/masy przechodzą bez zmian albo z
jawnie opisaną zmianą wartości oczekiwanej).

---

## 2. Rdzeń: graf podzespołów (`sim/systems/`)

Wspólna biblioteka dla wszystkich instalacji, czysta (bez sceny), zgodna z
regułami `core/`+`sim/`.

```
sim/systems/
  graph/        SystemGraph, Node, Link, Port, Sensor, Fault
  fluid/        FluidNetwork (paliwo, olej, hydraulika, tlen, podciśnienie)
  electric/     DcNetwork (24 V), AcNetwork (inwertery 400 Hz)
  thermal/      ThermalNode (oleje, akumulatory, kombinezony, ogień)
  fire/         FireZones
  systems.gd    AircraftSystems: właściciel grafów, kolejność kroków, wartości
data/schema/systems/   *.gd — schematy Resource dla węzłów i połączeń
data/aircraft/b17f/systems/*.tres  — topologia (generowana przez tools/gen_systems_data.py)
```

### 2.1 Elementy

Każdy element grafu ma:

- `id: StringName` — stabilny, czytelny (`fuel/line_nacelle_3`, `elec/bus_main_L`), używany przez sieć, zapis stanu, hitboxy i debug;
- `position: Vector3` (układ samolotu) — do trafień, wycieków, efektów;
- `zone: StringName` — strefa pożarowa/termiczna (`nacelle_3`, `wing_L_outer`, `bomb_bay`, `radio_room`...);
- `health: float` 0..1 i listę aktywnych `Fault`;
- parametry z `.tres` (pojemność, przekrój, opór, krzywa pompy...).

### 2.2 Usterki (`Fault`) — wspólny słownik

| Fault | Płyny | Elektryka | Skutek w solverze |
| --- | --- | --- | --- |
| `LEAK(area_mm2)` | dziura w zbiorniku/przewodzie | — | dodatkowy upływ do otoczenia przez kryzę ∝ √Δp |
| `BLOCK(k)` | zgnieciony przewód, lód, zanieczyszczenie | — | przewodność × k |
| `STUCK(pos)` | zawór zablokowany w pozycji | przekaźnik/stycznik zablokowany | element ignoruje sterowanie |
| `SEIZED` | pompa zatarta | silnik elektryczny zatarty (prąd zwarciowy!) | pompa = 0 wydatku; silnik el. ciągnie prąd rozruchowy aż do bezpiecznika |
| `OPEN` | — | przerwany przewód | rezystancja ∞ |
| `SHORT(r)` | — | zwarcie do masy | rezystancja do masy → prąd → bezpiecznik/pożar instalacji |
| `DEGRADED(k)` | zużyta pompa | słaby generator/regulator | parametr × k |
| `CONTAMINATED` | woda w paliwie, opiłki w oleju | — | przerywanie silnika, szybsze zużycie |

Usterki dają: wstrzyknięcia testowe (`inject_fault(id, fault)`), trafienia
(M4), zużycie i przegrzanie (np. bezpiecznik, pompa pracująca na sucho),
ustawienia misji („zmęczony samolot”).

### 2.3 Solver sieci płynowej

Model skupiony (lumped): węzły to objętości z ciśnieniem i ilością płynu,
połączenia to przewodności z nieliniową charakterystyką.

- węzeł: `volume_l`, `fluid_l`, podatność `C` (sprężystość płynu + akumulator gazowy, poduszka powietrzna w zbiorniku), wysokość `y` → ciśnienie hydrostatyczne z **g_eff** samolotu (manewry odsłaniają wloty zbiorników, ujemne g = przerwy w zasilaniu — to już mamy z HullSpace);
- połączenie: przepływ `Q = G·sign(Δp)·|Δp|^n` (n = 0,5 dla kryz/zaworów, 1 dla laminarnego), z elementami: przewód, zawór (pozycja 0..1, czas przestawienia), zawór zwrotny, zawór nadmiarowy, filtr, pompa (krzywa p(Q) zależna od obrotów źródła: silnik/elektryka/ręka), kryza wycieku do otoczenia;
- krok: niejawny względem ciśnień (macierz przewodności, kilkanaście–kilkadziesiąt węzłów na sieć, rozwiązanie bezpośrednie, linearyzacja wokół poprzedniego kroku) → stabilny przy 120 Hz i sztywnych akumulatorach;
- **bilans masy** sprawdzany w testach: Σ płynu = start − zużycie silników − wycieki, z dokładnością do 1e-6.

Częstotliwości: paliwo, olej, hydraulika 120 Hz (szybkie skutki dla silnika
i hamulców); tlen i podciśnienie 10 Hz (`SimClock.is_due(10)`).

### 2.4 Solver sieci elektrycznej DC

Analiza węzłowa prądu stałego (te same narzędzia macierzowe):

- węzły = szyny i punkty rozgałęzień (~25 dla B-17F);
- źródła: generator = SEM zależna od obrotów silnika × regulator napięcia (28,5 V), rezystancja wewnętrzna, limit prądu (przeciążenie → grzanie), **przekaźnik zwrotny** (odłącza generator, gdy jego napięcie < szyny; histereza); akumulator = SEM(stan naładowania, temperatura) + rezystancja wewnętrzna, ładowanie/rozładowanie w Ah, zimno obniża pojemność; APU („putt-putt”) jako źródło naziemne;
- odbiorniki: rezystancyjne (grzałki, oświetlenie), stałej mocy (przetwornice radiowe, inwertery), silniki el. z prądem rozruchowym i zależnością od obciążenia mechanicznego (podwozie, klapy, drzwi bomb, wieżyczki, rozruszniki inercyjne, pompy);
- bezpieczniki: model I²t z temperaturą (krótkie przeciążenie przechodzi, długie przepala), wyłączniki automatyczne z możliwością resetu, **bezpieczniki zapasowe** jako przedmioty w ekwipunku mechanika/radiooperatora;
- przewody: rezystancja i wiązka (`harness/...`) — przecięcie wiązki odcina wszystkie obwody w niej, zwarcie w wiązce może przenieść się na sąsiednie;
- spadek napięcia ma skutki: wolniejsze silniki el. (wieżyczki obracają się wolniej, podwozie dłużej), słabsze radio, przyrządy elektryczne kłamią, ogrzewanie kombinezonów słabnie.

AC (inwertery 400 Hz) to mała osobna sieć zasilana z DC przez inwerter
(sprawność, czas rozruchu, przełącznik główny/zapasowy).

### 2.5 Sterowanie i czujniki

- Przełącznik w grze = `SystemControls[id]` (wartość, pozycja dźwigni, `seq` z sieci). Kontrolki w `CockpitData`/stanowiskach odwołują się do id elementu grafu, np. `elec/gen_sw_3`, `fuel/booster_sw_2`, `fuel/transfer_valve_from`.
- Czujnik = element wpięty w węzeł, z własnym zakresem, bezwładnością i **zasilaniem** (wskaźniki elektryczne gasną/kłamią bez prądu; ciśnieniomierze mechaniczne nie). Wyjście czujnika trafia do wspólnej tablicy `values` pod kluczem przyrządu.
- Czujniki też można uszkodzić (`STUCK`, `OPEN`): wskaźnik pokazuje bzdury, a gracz musi wywnioskować prawdę z innych przyrządów. To główny mechanizm „wyciek widać na wskaźnikach, nie w HUD-zie”.

---

## 3. Paliwo

### 3.1 Topologia B-17F (pierwsze przybliżenie)

```
  LEWE SKRZYDŁO                                            PRAWE SKRZYDŁO
 [Tokyo L 9 ogniw]                                        [Tokyo R 9 ogniw]
        │ przelew grawitacyjny/pompą (HIST-TODO)                  │
   [Zb.1 zewn.]   [Zb.2 wewn.]  ── [komora bombowa: zb. promowy] ── [Zb.3 wewn.]   [Zb.4 zewn.]
        │             │                 (opcja misji)                  │              │
     booster       booster                                          booster        booster
        │             │        ┌─── zawory przelewowe ───┐             │              │
     zawór odc.    zawór odc.  │  pompa przelewowa (rewers., el.)   zawór odc.     zawór odc.
        │             │        │  + ręczna pompa awaryjna            │              │
     pompa silnika pompa sil.  └─────────────────────────┘     pompa sil.     pompa sil.
        │             │                                             │              │
     gaźnik #1     gaźnik #2      (crossfeed: HIST-TODO, §3.4)    gaźnik #3      gaźnik #4
```

| Element | Ilość | Parametry startowe | Uwagi |
| --- | --- | --- | --- |
| Zbiorniki główne | 4 | obecne dane: 4 × 425 gal | **HIST-TODO**: rozkład F (zewnętrzne/wewnętrzne, sekcje); w danych nadal jako 1700 gal + 1080 gal Tokyo = 2780 gal |
| Tokyo tanks | 2 × 9 ogniw | 540 gal na skrzydło | bez wskaźników ilości; przelew do zbiorników #1/#4; **opary w końcówce skrzydła** (§3.6) |
| Zbiornik w komorze bombowej | 0–2 | ok. 410 gal (HIST-TODO) | ustawienie misji, zabiera miejsce na bomby, zrzucany w awarii |
| Pompy napędzane silnikiem | 4 | krzywa p(Q, rpm), zawór nadmiarowy ~16 psi (HIST-TODO) | bez obrotów brak ciśnienia — wiatrak na chorągiewce = 0 |
| Pompy booster (el.) | 4 | wydatek przy starcie/lądowaniu i na wysokości | przełączniki u pilotów; prąd z szyny |
| Zawory odcinające (el.) | 4 | czas przestawienia kilka s | przełączniki u pilotów; częścią procedury chorągiewkowania i pożaru |
| Pompa przelewowa (el., rewersyjna) + zawory | 1 + zestaw | HIST-TODO: wydatek, położenie panelu | mechanik; ręczna pompa awaryjna wolniej |
| Przewody, filtry, odstojniki | ~30 | długość, przekrój, wysokość | przewody w gondolach blisko turbo = ryzyko pożaru |
| Ciśnieniomierz paliwa | 4 | w zespole wskaźników silnika (paliwo/olej/temp. oleju) | nowy klucz `fuel_psi/<i>` |
| Wskaźnik ilości (Liquidometer) | 1 + przełącznik | HIST-TODO: które zbiorniki pokazuje | elektryczny: bez prądu kłamie |

### 3.2 Fizyka

- Ilość, temperatura (paliwo marznie lub nagrzewa się w słońcu; gęstość od temperatury) i poziom w zbiorniku; położenie wlotu względem lustra paliwa przy aktualnym `g_eff` → **odsłonięcie wlotu** przy ślizgu/przechyle z małą ilością paliwa = chwilowy zanik ciśnienia.
- Pompa silnika ma ssanie ograniczone ciśnieniem par paliwa: na dużej wysokości i z ciepłym paliwem bez boostera powstaje **korek parowy** → spadek ciśnienia → przerywanie. Booster to rozwiązuje — tak jak w instrukcji.
- Silnik dostaje przepływ zależny od ciśnienia na gaźniku. Poniżej progu: przerywanie (moc pulsuje, widoczne na MAP/RPM i słyszalne), potem zgaśnięcie. Zastępuje `fuel_available`.
- Zużycie z `Powerplant.fuel_flow_kg_h` (bez zmian) pobierane z węzła gaźnika, czyli z tego zbiornika, który faktycznie jest podłączony przez otwarte zawory.

### 3.3 Przelewanie i zarządzanie

Mechanik ustawia zawory „z”/„do” i włącza pompę przelewową; paliwo płynie
wtedy, gdy różnica ciśnień i wydatek pompy na to pozwalają, a pompa pracuje
na sucho (i grzeje się), jeśli zbiornik źródłowy jest pusty. Kolejność
zużycia, bilans boczny (asymetria masy → trym lotek, już liczona w
`MassModel`) i dziennik paliwowy mechanika to rozgrywka, nie automat.
AI mechanika wykonuje te same czynności przez te same przełączniki.

### 3.4 Crossfeed

HIST-TODO: w B-17F zasilanie silnika z „cudzego” zbiornika realizuje się
przez układ przelewowy (przelewanie do zbiornika danego silnika), a nie
przez osobny zawór krzyżowy jak w niektórych innych bombowcach. Graf
obsługuje oba warianty: jeśli instrukcja potwierdzi zawór crossfeed, dodamy
go w danych bez zmian kodu.

### 3.5 Zbiorniki samouszczelniające

Ścianka ma warstwę gumy pęczniejącej od paliwa: przestrzelina `LEAK(area)`
zmniejsza się w czasie `t_seal` do `area_resid`. Skuteczność maleje dla:
dużych otworów (odłamki flak, 20 mm), wielokrotnych trafień w ten sam
panel, zimna (guma sztywnieje), otworów nad lustrem paliwa (nie ma czym
spęcznieć). Wynik: od „ubyło 20 galonów i przestało” do „leje się do końca
lotu” — widoczne tylko jako szybszy spadek na wskaźniku i różnica w
bilansie mechanika.

### 3.6 Opary i wybuchy

Każdy zbiornik ma objętość par nad lustrem; pusty zbiornik jest groźniejszy
od pełnego. Tokyo tanks gromadzą opary w zamkniętej końcówce skrzydła —
trafienie zapalające w taką strefę może dać eksplozję zamiast pożaru.
Parametry `vapor_flammability` per strefa w danych.

---

## 4. Olej

Na silnik: zbiornik w gondoli (ok. 37 gal, HIST-TODO), pompa ciśnieniowa
i pompa powrotna (napędzane silnikiem), chłodnica z **samoczynną klapką
termostatyczną** (HIST-TODO: czy F ma ręczne sterowanie), zawór
nadmiarowy (ok. 70–80 psi), przewody do regulatora śmigła, **regulatora
turbo** (§7) i do pompy chorągiewkowania (rezerwa w dolnej części zbiornika
— zachowujemy obecną logikę `feather_oil_reserve_l`).

- Ciśnienie oleju z grafu zastępuje dzisiejszy wzór `rpm/2300 × 75` we `FlightInstruments`.
- Lepkość od temperatury: zimny olej = wysokie ciśnienie, słaby przepływ, opóźniony regulator turbo; gorący = niskie ciśnienie.
- **Rozcieńczanie oleju** (oil dilution): przełącznik na silnik wpuszcza paliwo do oleju przed wyłączeniem na zimnie; za długo = zbyt rzadki olej w następnym locie. Rozgrywka startu w zimie.
- Pompa chorągiewkowania jest **elektryczna** (silnik ~100 A, HIST-TODO) — przycisk chorągiewkowania wymaga prądu z szyny i bezpiecznika. Bez prądu albo bez oleju w rezerwie: nie da się zachorągiewkować → rozbiegające się śmigło. To jeden z najważniejszych łańcuchów dramatu.
- Wyciek oleju: dym i smuga za gondolą (zdarzenie dla efektów), olej na szybach kokpitu przy silnikach wewnętrznych (HIST-TODO pomysł na efekt), spadek ilości, potem ciśnienia.

---

## 5. Hydraulika

```
 zbiornik ── pompa el. (wyłącznik ciśnieniowy ~600/800 psi) ──┬── zawór zwrotny ── AKUMULATOR
    │                                                          │                       │
    └── ręczna pompa awaryjna (drugi pilot / mechanik) ────────┘              ┌────────┴────────┐
                                                                         zawory hamulców    zawory osłon
                                                                      (pedały L/P, postój)  silników ×4
                                                                              │                 │
                                                                       cylindry hamulców   siłowniki cowl flaps
```

- Ciśnienie (obecny klucz `hyd_psi`) z węzła akumulatora; pompa cyklicznie włącza się wg wyłącznika ciśnieniowego — słychać ją i widać ciągnięty prąd.
- Hamulce: siła hamowania w `LandingGear` z ciśnienia w cylindrze (dziś jest z pedału wprost). Każde wciśnięcie zużywa objętość akumulatora; bez pompy zostaje kilka hamowań. HIST-TODO: osobny awaryjny układ hamulców.
- Osłony silnika: pozycja `EngineControls.cowl_flaps` staje się **zadaną**; faktyczna pozycja siłownika zależy od zaworu i ciśnienia (bez hydrauliki osłony zostają tam, gdzie były; powietrze może je dociskać — HIST-TODO).
- Wyciek: czerwony płyn hydrauliczny (zdarzenie dla efektów; palny w mgiełce).

---

## 6. Elektryka 24 V

### 6.1 Topologia (pierwsze przybliżenie, HIST-TODO szczegóły szyn)

```
 GEN 1 ─RCR─┐                              ┌─RCR─ GEN 3
 GEN 2 ─RCR─┤── SZYNA GŁÓWNA ─── (łącznik) ┤─RCR─ GEN 4
            │        │                     │
   AKU L ─wył.aku─┘   │                 └─wył.aku─ AKU P       APU (radio) ─ gniazdo zewn.
                     │
     ┌───────────────┼──────────────────────┬──────────────────┬───────────────────┐
  silniki el.     ogrzewanie            radio/interkom       przyrządy/AC         silniki/paliwo
  podwozie        kombinezony F-1/F-2   dynamotory          inwertery 400 Hz     boostery ×4
  klapy           (po stanowiskach)     SCR-522, BC-375     autopilot C-1        zawory odc. ×4
  drzwi bomb      szyby, pitot          interkom            busola indukcyjna    pompa przelew.
  wieżyczki       grzałki karabinów     (radio room)        Norden (żyro)        chorągiewk. ×4
  rozruszniki ×4                                                                  rozcieńcz. oleju
  pompa hydr.                                                                     klapki intercoolerów
```

RCR = przekaźnik zwrotny. Każda gałąź = przewód + bezpiecznik/wyłącznik
+ odbiornik; konkretne wartości (generatory 200 A, akumulatory 34 Ah —
HIST-TODO) w danych.

### 6.2 Zachowanie

- Woltomierz/amperomierze (obecny `volts`, nowe `amps/gen_<i>`) z solvera.
- Utrata generatorów: szyna spada do napięcia akumulatora, akumulatory się rozładowują w tempie wynikającym z rzeczywistych obciążeń — przy włączonych wieżyczkach i ogrzewaniu dziesięciu kombinezonów to minuty, nie godziny. Nie ma automatycznego zrzucania obciążeń: **mechanik i piloci decydują**, co wyłączyć. Kolejność gaśnięcia wynika z fizyki: najpierw silniki el. robią się wolne, potem radio traci zasięg, potem przekaźniki odpadają.
- Rozrusznik inercyjny: „energize” rozpędza koło zamachowe (duży prąd przez kilkanaście sekund), „mesh” sprzęga; `EngineControls.starter` rozdzielamy na dwa przełączniki. Na ziemi z APU/akumulatorami, w powietrzu ponowny rozruch możliwy, jeśli jest prąd.
- Bezpieczniki do wymiany: przepalony bezpiecznik = przedmiot, który mechanik/radiooperator wymienia na panelu bezpieczników (konkretne miejsce w kadłubie); zapas ograniczony; wymiana bezpiecznika w obwodzie ze zwarciem przepala go znowu.
- Zakłócenia: iskrzące zwarcie jest źródłem zapłonu (§10) i szumu w interkomie/radiu.

---

## 7. Turbosprężarki B-17F

W B-17F regulator turbo jest **olejowy (hydrauliczny)**, sterowany
dźwigniami na postumencie (już w kokpicie: `boost/<i>`). Elektroniczny
regulator z jednym pokrętłem to B-17G — nie modelujemy go dla F.

- Regulator = element sieci oleju danego silnika: siłownik zaworu upustowego (waste gate) zasilany olejem. Zimny olej → opóźnienie i przeregulowanie: po długim locie w zimnie gwałtowne pchnięcie przepustnicy daje **przekroczenie doładowania** (overboost). To prawdziwa przypadłość F i świetny powód, by pilot pracował dźwigniami łagodnie.
- Utrata ciśnienia oleju → waste gate otwiera się (HIST-TODO: kierunek awarii) → silnik traci moc na wysokości.
- Intercooler z klapkami (przełączniki el., HIST-TODO położenie) → temperatura powietrza za sprężarką (`carb_air_c`, dziś przybliżona) → oblodzenie gaźnika lub detonacja.
- Turbina: istniejące `turbo_rpm`, `turbo_health`, pożar turbo zostają; dochodzi temperatura turbiny i chłodzenie przepływem — trafiony kanał spalin = gorące gazy w gondoli (źródło zapłonu dla wycieków paliwa/oleju).

---

## 8. Podciśnienie i odladzanie

- Pompy podciśnienia napędzane silnikami (HIST-TODO: które dwa silniki; dziś w kodzie przyjęte #2 i #3) + zawór wyboru pompy + regulator ~4 inHg. Strona ssąca: żyroskopy (horyzont, kurs, zakrętomierz — HIST-TODO które są pneumatyczne, a które elektryczne). Strona tłocząca: **odladzacze gumowe** krawędzi natarcia przez rozdzielacz.
- Utrata ssania → żyroskopy powoli się rozkręcają i dryfują (już mają bezwładność; dochodzi prędkość wirnika jako stan).
- Śmigła: odladzanie alkoholem (zbiornik, pompa z reostatem) — HIST-TODO, czy F ma.
- Trafione odladzacze = zwiększony opór i nierówny przepływ na panelu skrzydła (wpięcie w `AeroPanel`).

---

## 9. Tlen

Rozbudowa obecnego `oxygen_psi` do pełnej sieci niskociśnieniowej (~400 psi):

- Kilka **niezależnych podsystemów** (grupy żółtych butli G-1/F-2 z zaworami zwrotnymi), każdy zasila swoje stanowiska — trafienie w jedną grupę nie odcina całego samolotu. HIST-TODO: liczba i przypisanie grup w F (dane już przewidują pozycje butli `BoxKind.OXYGEN` w `InteriorData`).
- Regulator na stanowisku: B-17F wczesny A-12 (na żądanie), później A-14 (na żądanie z rozcieńczaniem) — typ jako dane stanowiska; mrugacz przepływu i ciśnieniomierz per stanowisko (dziś `oxy_flow_l/r`, `oxy_psi_l/r` w kokpicie — nawigator i reszta dostaną swoje klucze z tego samego wzorca).
- Zużycie z **oddechu postaci**: częstość oddechu zależy od wysiłku (chodzenie, przeładowanie, noszenie rannego), wysokości i ustawienia rozcieńczania; to wiąże tlen z modelem hipoksji i rannych (M4).
- Butle przenośne A-4 przy chodzeniu, z gniazdami do napełniania przy stanowiskach.
- Usterki: przestrzelony przewód (syk, spadek ciśnienia, tlen wzbogaca pożar w strefie — §10), zamarznięta maska/regulator (wilgoć oddechu w zimnie), przerwany przewód maski.
- „Oxygen check” przez interkom: każdy gracz odpowiada; AI odpowiada lub nie, zależnie od stanu postaci.

---

## 10. Ogień i gaszenie

Ogień jest systemem stref (`FireZones`), a instalacje dostarczają mu
paliwa i iskry:

- **Paliwo dla ognia**: wycieki (paliwo > olej hydrauliczny > olej silnikowy) w strefie, opary w zbiornikach, smar, obicia, amunicja (cook-off), tlen (wzbogacenie: szybszy, gorętszy ogień).
- **Źródła zapłonu**: gorące elementy (turbo, kolektory, przestrzelony kanał spalin), zwarcia elektryczne, pociski zapalające, płomień z sąsiedniej strefy.
- **Stan strefy**: temperatura, ilość palnego materiału, tlen, przepływ powietrza (prędkość lotu, dziury, otwarte okna burtowe i drzwi bomb → ciąg kominowy). Ogień grzeje elementy grafu w strefie: przewody się przepalają (`OPEN`), zbiorniki pękają, dźwigary tracą wytrzymałość (spięcie z modelem konstrukcji M4) — tak powstaje „odliczanie” przy pożarze skrzydła.
- **Gaszenie**: gaśnice ręczne CO2 i czterochlorek węgla (Pyrene — w zamkniętym przedziale wydziela trujące opary: efekt dla załogi) jako przedmioty; stała instalacja CO2 silników z selektorem — **HIST-TODO, czy była w F**; jeśli nie, procedura pożaru silnika to: chorągiewka, odcięcie paliwa i boostera, mieszanka CUTOFF, iskrowniki i generator OFF, ewentualnie nurkowanie, żeby zdmuchnąć płomień (wpływ prędkości w modelu strefy).

---

## 11. Uszkodzenia i propagacja (spięcie z M4)

### 11.1 Od pocisku do usterki

```
pocisk/odłamek ─► HitVolume (M4, hitbox komponentu) ─► element grafu (id) ─► Fault
                                                     └► sąsiednie elementy w promieniu odłamków
```

- Mapowanie hitbox → id elementu w danych (`hit_volumes` w `.tres` systemów); jeden hitbox może zawierać wiązkę kilku elementów (wiązka przewodów + przewód paliwowy w krawędzi natarcia).
- Rodzaj usterki zależy od amunicji i elementu: 7,92 mm → małe przestrzeliny; 20 mm HE → duże dziury + odłamki; zapalające → zapłon; flak → wiele małych odłamków w promieniu.

### 11.2 Przykładowe łańcuchy (wszystkie mają wynikać z fizyki, nie ze skryptu)

1. **Gondola #3, przewód paliwowy** → mgiełka paliwa przy turbo → pożar gondoli → jeśli nie odcięto paliwa, ogień ma nieograniczone źródło → przepala ścianę ogniową → strefa skrzydła → zbiornik #3.
2. **Przewód oleju #2** → spada ilość oleju → pilot ma kilka minut, zanim olej zejdzie poniżej rezerwy chorągiewkowania → spóźnione chorągiewkowanie = rozbiegnięcie się śmigła (już działa w `Powerplant`) → drgania → uszkodzenia mocowania.
3. **Dwa generatory po jednej stronie + wiązka do wieżyczki** → amperomierze pozostałych generatorów na limicie → mechanik wyłącza ogrzewanie części stanowisk → strzelcy marzną (M4: odmrożenia).
4. **Zbiornik #1 przestrzelony nad lustrem** → samouszczelnienie nie działa → wyciek → mechanik przelewa paliwo z #1 do #2, zanim wycieknie.
5. **Grupa tlenowa radia** → ciśnienie spada na stanowiskach radia i burt → przy oxygen check jeden ze strzelców nie odpowiada → ktoś idzie z butlą przenośną.

### 11.3 Zdarzenia dla efektów wizualnych i dźwięku

System publikuje zdarzenia (`leak_started/changed/stopped`, `fire_zone_changed`,
`spark`, `pump_state`, `fuse_blown`) z id elementu, pozycją, rodzajem płynu
i natężeniem. Warstwa efektów (wątek „Dodać efekty wizualne walki i
uszkodzeń”) tylko je czyta. Rodzaje płynów dla kolorów smug: paliwo
(jasna mgiełka parująca), olej silnikowy (czarno-brązowy, dym przy
gorących elementach), płyn hydrauliczny (czerwony), tlen (niewidoczny,
tylko szron przy wylocie i dźwięk), glikol/alkohol odladzania.

---

## 12. Wartości wspólne i przyrządy

Dzisiejsza tablica `FlightInstruments.values` jest wspólna dla kokpitu i
nawigatora (zegar, radiokompas, tlen). Plan:

- `AircraftSystems` ma własny słownik `values` z kluczami w tym samym stylu (`fuel_psi/2`, `amps/gen_1`, `oxy_psi/navigator`, `hyd_psi`).
- `FlightInstruments.step()` czyta wartości systemów zamiast liczyć je sam (`volts`, `hyd_psi`, `suction_inhg`, `oxygen_psi`, `oil_psi/<i>`, `fuel_gal`). Zegar i radiokompas zostają w przyrządach (to nie systemy płynów), ale **radiokompas i zegar elektryczny** dostaną flagę zasilania z szyny AC/DC.
- Klucze, z których korzystają już kokpit i nawigator, nie zmieniają nazw. Nowe kontrolki i wskaźniki dochodzą do `CockpitData` i danych stanowisk.

## 13. Gdzie są przełączniki (kto co obsługuje)

| Miejsce | Elementy (HIST-TODO dokładne położenia wg AN 01-20EF-1) |
| --- | --- |
| Tablica pilotów | przełączniki generatorów i akumulatorów, inwertera, boosterów ×4, zaworów odcinających ×4, chorągiewkowania ×4 (są), rozruszników energize/mesh, rozcieńczania oleju, klapek intercoolerów, wskaźniki silników (dochodzi `fuel_psi`) |
| Postument | przepustnice, turbo ×4, mieszanki, obroty (są) |
| Drugi pilot / bok kokpitu | ręczna pompa hydrauliczna, zawór hamulca postojowego |
| Mechanik (za pilotami / komora bombowa) | panel przelewu paliwa, ręczna pompa przelewowa, wskaźnik ilości z przełącznikiem, amperomierze generatorów, zawory tlenu grup |
| Radio | APU, panel bezpieczników (HIST-TODO), grupa tlenowa |
| Każde stanowisko | regulator tlenu, mrugacz, ciśnieniomierz, reostat kombinezonu, przełącznik interkomu |
| Rozmieszczone w kadłubie | gaśnice ręczne, butle przenośne, zapasowe bezpieczniki, korby awaryjne (podwozie, klapy, drzwi bomb) |

Każda kontrolka = `switch_intent(id, value, seq)` w sieci (już opisane w
ARCHITECTURE.md). Kontrolkę może obsłużyć tylko postać stojąca/siedząca w
jej zasięgu.

## 14. Sieć i wydajność

- Solvery tylko na hoście (L0). Klient dostaje: wartości wskaźników (kwantyzowane, 10 Hz, delta), pozycje przełączników, aktywne wycieki/pożary jako niezawodne zdarzenia. Pełny graf nie jest przesyłany.
- Szacunek: ~200 elementów w samolocie, 4 macierze 20–40 węzłów rozwiązywane przy 120 Hz → cel < 0,3 ms na samolot L0 na CPU chmury (`tests/perf`). Sieci bez zmian stanu (np. tlen w spoczynku) są usypiane.
- Samoloty L1/L2 mają tylko skrót: ilość paliwa, „sprawny/uszkodzony” per system.

## 15. Testy

- Jednostkowe na element: pompa (krzywa), zawór zwrotny, kryza wycieku, bezpiecznik I²t, przekaźnik zwrotny (histereza), akumulator (Ah, zimno), regulator turbo olejowy.
- Niezmienniki: bilans masy płynów, bilans energii elektrycznej (Σ źródeł = Σ odbiorników + strat), brak NaN przy dowolnym zestawie usterek (test losowy z ziarnem), determinizm.
- Scenariusze: „utrata dwóch generatorów przy włączonych wieżyczkach i ogrzewaniu” → czas do rozładowania w zakresie; „przestrzelony #1, 3 mm” → samouszczelnienie po t_seal; „pożar gondoli bez odcięcia paliwa” → ogień rośnie; „z odcięciem” → gaśnie w czasie X.
- Walidacja historyczna (`tests/validation`): zużycie paliwa w profilu misji, czas ładowania akumulatora hydrauliki, wytrzymałość butli tlenowych przy 10 osobach na 25 000 ft — z celami w `validation/targets.tres` (wartości HIST-TODO do uzupełnienia z instrukcji).
- Widok debug: schemat każdej sieci rysowany z danych (węzły, ciśnienia, prądy, usterki na czerwono) — narzędzie deweloperskie, a później może tryb „szkolenia mechanika”.

## 16. Etapy (każdy = osobny PR, działa i ma testy)

| Etap | Zakres | Zależności |
| --- | --- | --- |
| S1 | Rdzeń grafu, solver płynowy i DC, schematy danych, `SystemControls`, widok debug, generator danych | — |
| S2 | Elektryka DC + AC, bezpieczniki, rozruszniki energize/mesh, przeniesienie `volts` | S1 |
| S3 | Paliwo (zbiorniki, pompy, zawory, przelew, Tokyo, zbiornik w komorze), `fuel_psi`, zastąpienie `fuel_available` i `MassModel.draw_fuel` | S1, S2 |
| S4 | Olej (ciśnienie z grafu, rozcieńczanie, el. pompa chorągiewkowania) + regulator turbo olejowy F + intercoolery | S1–S3 |
| S5 | Hydraulika (hamulce, osłony), podciśnienie, odladzanie | S1, S2 |
| S6 | Tlen pełny (grupy, regulatory, butle przenośne, oddech postaci) | S1, S2 |
| S7 | Usterki z trafień, samouszczelnianie, opary, strefy ognia, gaśnice, zdarzenia dla efektów | S1–S6 + M4 hitboxy |
| S8 | Panele i przełączniki na stanowiskach, AI mechanika, procedury (checklisty) | S2–S7 + stanowiska |

S1–S6 wchodzą w zakres M5 („elektryka, hydraulika, paliwo, tlen”), S7
jest wspólny z M4. Kolejność można zmienić, jeśli wcześniej potrzebne są
konkretne awarie do testów co-op.

## 17. Otwarte pytania

1. Rozkład zbiorników B-17F (pojemności zbiorników wewnętrznych/zewnętrznych, czy jest zawór crossfeed) — z AN 01-20EF-1.
2. Czy B-17F miał stałą instalację CO2 silników.
3. Które silniki napędzają pompy podciśnienia; które żyroskopy są pneumatyczne.
4. Położenie panelu przelewu paliwa i panelu bezpieczników.
5. Liczba i przypisanie grup tlenowych w F; typ regulatorów (A-12 czy A-14) w okresie misji, który gramy.
6. Jaki poziom realizmu procedur: czy brak automatyki ma być bezwzględny (wszystko ręcznie, AI mechanika pomaga), czy dopuszczamy tryb uproszczony w lobby.

## 18. Stan wdrożenia

Schematy i opis działania: [systems/RDZEN.md](systems/RDZEN.md) (jak liczą się instalacje),
[systems/ELEKTRYKA.md](systems/ELEKTRYKA.md), [systems/PALIWO.md](systems/PALIWO.md), [systems/OLEJ.md](systems/OLEJ.md), [systems/HYDRAULIKA.md](systems/HYDRAULIKA.md), [systems/TLEN.md](systems/TLEN.md) i [systems/OGIEN.md](systems/OGIEN.md) (generowane z danych
przez `tools/gen_systems_docs.py`; uruchom po każdej zmianie `tools/gen_systems_data.py`).

### S1 — rdzeń (`sim/systems/`, `data/schema/systems/`)

- `FluidNetwork`: węzły TANK/LINE/ACCUMULATOR/GAS, połączenia PIPE/VALVE/CHECK/RELIEF/PUMP/REGULATOR. Krok niejawny po ciśnieniach (gęsta eliminacja Gaussa), połączenia jednokierunkowe metodą zbioru aktywnego (bez drgań przy otwieraniu zaworów zwrotnych i nadmiarowych), reduktor z czułością na ciśnienie wyjściowe, hydrostatyka z `g_eff`, odsłanianie wylotu zbiornika przy ujemnym g i ślizgu, wycieki przez kryzę (także z wysokością otworu w zbiorniku), pobory odbiorników, bilans masy zachowany co do 1e-6.
- `DcNetwork`: analiza węzłowa szyn; prądnica = regulator napięcia (całkujący) + pełne wzbudzenie zależne od obrotów + przekaźnik zwrotny z histerezą; akumulator (Ah, przyjmowanie ładunku, zimno); źródło zewnętrzne/APU; odbiorniki rezystancyjne, stałej mocy (odpadają przy niskim napięciu) i silniki (prąd rozruchowy, SEM wsteczna, obciążenie, zatarcie); bezpieczniki I²t i wyłączniki; bilans energii sprawdzany testem.
- `AircraftSystems`: ścieżki `sieć/element`, `inject_fault`, napędy między sieciami (`SystemEnv.drives`: obroty silników, obroty silników elektrycznych), czujniki z bezwładnością, zasilaniem i usterkami, role elementów (`SystemsData.roles`), `debug_dump()`.
- Widok schematu (debug) z §15 jeszcze nie istnieje: na razie tekstowy `debug_dump()`.

### S2 — elektryka B-17F (`tools/gen_systems_data.py` → `data/aircraft/testbox/systems.tres`)

- 4 prądnice 200 A w gondolach z kablami do szyny głównej, 2 akumulatory 34 Ah, APU w przedziale radiowym, szyny: główna, akumulatorów, gondoli, radiowa, tylna (kable przez komorę bombową i kadłub z wyłącznikami).
- Obwody: rozruszniki inercyjne ×4, pompy chorągiewkowania ×4, boostery ×4 (czekają na S3), silniki podwozia, klap, drzwi bomb, wieżyczki górnej i kulowej, inwertery (główny/zapasowy), grzanie Pitota, światła, radio dowodzenia, radiokompas, interkom, nadajnik i odbiornik łącznikowy, kombinezony grzewcze ×10.
- `FlightModel`: tempo podwozia i klap = obroty ich silników; rozrusznik: `energize`/`mesh` albo przycisk sekwencji (`starter`: rozpędza koło, sprzęga przy ~90% obrotów); chorągiewkowanie wymaga pracującej pompy elektrycznej; woltomierz i amperomierze (`volts`, `amps/gen_<n>`) z instalacji.
- `ControlInputs` przekazuje nieznane ścieżki (np. `elec/gen_1`, `suit/tail`) do `SystemControls`, więc przełączniki kokpitu i stanowisk można wiązać z instalacją bez zmian kodu.
- Wyniki z testów: pełne obciążenie bojowe ok. 210 A; bez prądnic akumulatory tracą ok. 7%/min (kilkanaście minut), napięcie spada poniżej 20 V i przetwornice odpadają; rozruch z akumulatorów: sprzęgnięcie po ok. 13 s.
- Wszystkie wartości elektryczne to `HIST-TODO` (lista w danych).

### S3 — paliwo B-17F (ta sama paczka danych, `tests/unit/systems/test_b17_fuel.gd`)

- Zbiorniki: główne 1..4 (po 425 gal, samouszczelniające) i Tokyo L/P (po 540 gal, bez wskaźnika, spływ grawitacyjny zaworem do zbiorników 1 i 4). Na każdy silnik: wylot zbiornika → booster (elektryczny, odśrodkowy, przepływ obejściowy gdy stoi) → zawór odcinający z napędem elektrycznym (ok. 4 s przesterowania, bez prądu zostaje w miejscu) → wlot pompy → pompa silnikowa łopatkowa (obroty silnika) z zaworem nadmiarowym ~14 PSI → gaźnik.
- Fizyka: prężność par paliwa zależna od temperatury (RVP przy 38 °C), dolne ciśnienie w przewodach = prężność par − otoczenie; kawitacja pompy, gdy wlot zaczyna się opróżniać. Efekt: na dużej wysokości z ciepłym paliwem bez boosterów ciśnienie spada i silnik się dławi (korek parowy), z boosterami pracuje. Ujemne g odsłania wyloty zbiorników.
- Samouszczelnianie: przebicie do ok. 400 mm² zasklepia się w ~20 s (wolniej na zimno, gorzej przy kolejnych trafieniach), większe cieknie dalej; zdarzenia `leak_started/changed/stopped` z miejscem i natężeniem dla efektów wizualnych.
- Przelew: pompa elektryczna (~14 gal/min) i ręczna (wolniej), zawory „z”/„do” dla każdego zbiornika, zawór nadmiarowy. Zbiornik pełny nie przyjmuje więcej (odpowietrzenie przelewowe).
- Sprzężenie z silnikiem: `FlightModel` odbiera paliwo z gaźnika według rzeczywistego zużycia; brak dostawy płynnie dławi moc (`fuel_supply`), pusty gaźnik gasi silnik. Stary model przelewu w `MassModel` jest pomijany, gdy samolot ma instalację paliwową.
- Kokpit: 4 manometry paliwa (`fuel_psi/<i>`), paliwomierz z przełącznikiem zbiornika (`fuel_qty_gal`, działa tylko z zasilaniem), przełączniki boosterów, zaworów odcinających, prądnic, akumulatorów i przetwornicy. Rozmieszczenie poglądowe (HIST-TODO jak cała tablica).
- Częstotliwości: sieć paliwa 30 Hz (niżej korek parowy liczy się już niedokładnie), sieć DC 20 Hz (regulator napięcia ma wzmocnienie ograniczone tak, żeby był stabilny przy każdym kroku), czujniki 60 Hz (od S6: 30 Hz).
- Przełączniki kokpitu piszą wprost do `SystemControls` samolotu; replikacja tych wartości w sieci to zadanie na S8.
- HIST-TODO: rozkład i pojemności zbiorników F, prawdziwy schemat crossfeed (w danych jest przelew przez wspólny kolektor), ciśnienia nominalne pomp.

### S4 — olej i turbosprężarki ([systems/OLEJ.md](systems/OLEJ.md), `tests/unit/systems/test_b17_oil.gd`)

- Rdzeń: lepkość zależna od temperatury (`FluidNetworkData.viscosity_k`, `FluidNetwork.viscosity_shift_c` dla rozcieńczenia) i rura ssąca nad dnem zbiornika (`FluidLinkData.min_source_fill`).
- Cztery osobne sieci `oil_1..4` (10 Hz, po 6 węzłów, tanie): zbiornik z rezerwą chorągiewkowania, pompa ciśnieniowa z zaworem nadmiarowym 500 kPa, magistrala, łożyska, regulator śmigła, regulator turbo, karter, pompa odsysająca, chłodnica z obejściem.
- `Powerplant`: `oil_pressure_kpa` z magistrali zastępuje regułę „rezerwa i obroty” (zatarcie poniżej 35 kPa); zawór upustowy `wastegate` ustawiany regulatorem z bezwładnością zależną od lepkości oleju (przeregulowanie na zimnym oleju), bez ciśnienia oleju otwiera się; temperatura powietrza gaźnika za intercoolerem (`carb_air_c`), detonacja przy gorącym ładunku; termostatyczna klapka chłodnicy oleju.
- `FlightModel`: temperatura oleju i rozcieńczenie do sieci, ciśnienie, ilość oleju i stan regulatora z sieci do silnika; rozcieńczanie pobiera paliwo z gaźnika (ok. 1 gal/min) i odparowuje z gorącego oleju.
- Kokpit: przełączniki rozcieńczania i klapek intercoolerów 1–4; manometry oleju czytają magistralę, CARB AIR silnik 1.
- Wyniki testów: 75 °C ok. 70 psi, 10 °C ok. 120 psi, 105 °C ok. 57 psi; pchnięcie przepustnicy na zimnym oleju na 6000 m: 59 zamiast 46 inHg; bez oleju na 7000 m: 42 → 12 inHg.
- Wydajność: zgodnie z §14 instalacje mają własny budżet, `tests/perf/test_systems_perf.gd` (< 0,3 ms na samolot L0 na krok, mierzone ponad sam FDM; dziś ok. 0,22 ms), a `test_fdm_perf.gd` mierzy znowu sam model lotu. Olej 10 Hz; szybkie ścieżki: pominięte gałęzie bez przepływu, wyłączone odbiorniki DC, lepkość liczona raz na węzeł.

### S5 — hydraulika, podciśnienie, odladzanie ([systems/HYDRAULIKA.md](systems/HYDRAULIKA.md), `tests/unit/systems/test_b17_hydraulics.gd`)

- Rdzeń: nastawa sterowana (`FluidLinkData.set_control`: zawór dozujący hamulca = reduktor + zawór powrotny z nastawą z pedału), zawór odwrócony (`invert_control`: druga droga zaworu wyboru), dziura w przewodzie gazu pod podciśnieniem zasysa powietrze z otoczenia.
- Sieć `hyd` (10 Hz od S6): zbiornik, pompa elektryczna (odbiornik DC `hyd_pump`, ok. 35 A) z wyłącznikiem ciśnieniowym 600/800 psi, pompa ręczna, zawór nadmiarowy, zawór zwrotny, akumulator z poduszką gazu 400 psi, cylindry hamulców L/P, przewody osłon w skrzydłach i zawory siłowników osłon 1–4.
- Sieć `vac` (5 Hz od S6, powietrze): filtr, kolektor ssania z dyszami żyroskopów i regulatorem 4 inHg, zawór wyboru pompy 2/3, pompy na silnikach 2 i 3, kolektor ciśnienia (za burtę albo do odladzaczy), rozdzielacz i odladzacze skrzydła L, P i usterzenia (wysysane do kolektora ssania).
- `UtilityCoupling` (`FlightModel.utility`): wyłącznik ciśnieniowy, pedały/postojowy → zawory hamulców, ciśnienie w cylindrach → siła hamowania (`LandingGear.brake_from_systems`), dźwignie osłon jako położenie zadane, faktyczne z przepływu przez siłownik (`Powerplant.cowl_position`), cykl rozdzielacza (40 s, po 8 s na grupę), lód na krawędziach (`icing_rate_mm_min`, później pogoda) i opór lodu oraz napompowanych odladzaczy.
- Czujniki: `hyd_psi` (akumulator), `suction_inhg` (kolektor ssania, zastępuje przybliżenie z obrotów; awionika dalej liczy z niego obroty żyroskopów), `deicer_psi`.
- Kokpit: POMPA HYD, POMPA RĘCZ. (przycisk), PODCIŚN. 2/3, ODLADZ.
- Wyniki testów: pompa włącza się przy 600 psi, wyłącza przy 800; bez pompy 4 pełne hamowania; osłony zamykają się w ok. 11 s, a bez płynu stoją; ssanie 4,3 inHg, po zatrzymaniu silnika 2 zero, po przełączeniu na pompę 3 znowu 4,3; 2 min oblodzenia = 4 mm lodu i ok. 1000 N oporu, cykl odladzaczy zostawia 0,3 mm.
- Wydajność: instalacje razem ok. 0,25 ms na samolot na krok (budżet 0,3 ms).
- HIST-TODO: ciśnienia i wydatki wg AN 01-20EF-1, czy osłony F są hydrauliczne, awaryjny układ hamulców, które silniki mają pompy podciśnienia, cykl rozdzielacza, odladzanie śmigieł alkoholem.

### S6 — tlen ([systems/TLEN.md](systems/TLEN.md), `tests/unit/systems/test_b17_oxygen.gd`)

- Sieć `oxy` (2 Hz, tlen): zawór napełniania, 4 niezależne grupy butli (nos, kabina pilotów, przedział radiowy, kadłub tylny) za zaworami zwrotnymi, przewód do regulatora każdego z 10 stanowisk.
- `CrewOxygen` (`sim/crew/crew_oxygen.gd`): oddech (wentylacja z wysiłku), regulator na żądanie z AUTO-MIX i EMERGENCY albo ciągłego przepływu (A-8B), tlen we wdechu → pęcherzyki → SpO2 (krzywa dysocjacji, bezwładność), upośledzenie, utrata przytomności, uszkodzenie mózgu i śmierć, zamarzanie maski i jej kruszenie, butla przenośna A-4.
- `OxygenCoupling` (`FlightModel.oxygen`): pobór z oddechu jako pobór węzła przewodu, ciśnienie przewodu do regulatora; `oxy/<st>/mask|automix|emergency|refill`; wartości `oxy_psi/<st>`, `oxy_flow/<st>`, `spo2/<st>`. Kokpit i nawigator czytają swoje stanowiska.
- Wyniki testów: bez tlenu 25 000 ft ok. 3 min (z wysiłkiem ok. 1 min), 35 000 ft ok. 50 s; 10 osób na 25 000 ft ok. 13 L/min, zapas ok. 7,5 h; przestrzał grupy tylnej nie rusza pozostałych; maska zamarza po ok. 30 min przy −40 °C; butla przenośna ok. 7 min przy wysiłku.
- Do zrobienia później: wysiłek i zajętość stanowisk z gry (S8 / postacie), tlen wzbogacający pożar (S7), „oxygen check” przez interkom (S8).
- Wydajność: żeby zmieścić tlen w budżecie 0,3 ms, wolne instalacje liczą się rzadziej (tlen 2 Hz, podciśnienie 5 Hz, hydraulika 10 Hz), a czujniki 30 Hz (wskazówki i tak mają bezwładność). Dziś ok. 0,27 ms na samolot. Przy S7 trzeba będzie przyspieszyć sam solver (np. stały wzór macierzy zamiast budowania co krok).
- HIST-TODO: liczba i pojemność butli, przypisanie grup, typy regulatorów w F.

### S7 — ogień, gaszenie, zdarzenia dla efektów ([systems/OGIEN.md](systems/OGIEN.md), `tests/unit/systems/test_b17_fire.gd`)

- Trafienia → usterki instalacji robi już `AirframeDamage._damage_system` (wątek płatowca, PR #18); S7 dokłada pocisk zapalający → zapłon w strefie trafionego elementu.
- `FireZones` (`sim/systems/fire/fire_zones.gd`, `AircraftSystems.fire`, 10 Hz): strefy z pól `zone` elementów; palna mgiełka z wycieków (rozwiewana pędem powietrza), zapłon (gorąca gondola pracującego silnika, łuk ze zwarcia pod napięciem, pocisk zapalający, sąsiednia strefa), ogień karmiony mgiełką i wyposażeniem kabin, tlen przyspiesza, zdmuchiwanie powyżej 105 m/s, dawka ciepła → przepalenia kabli (OPEN) i przewodów (LEAK, które karmią ogień), wybuch zbiornika z parami > 50%, gaśnice CO2 (stałe butle silników `fire/co2_<n>`, HIST-TODO; ręczne `extinguish`).
- Zdarzenia: `fire_zone_changed`, `arc_started/stopped`, `fire_burn_through`, `tank_explosion`, `extinguisher` + wycieki; `AircraftNode._dispatch_system_fx` przekazuje je do `AircraftFx`.
- Wyniki testów: wyciek przy gaźniku silnika 3 zapala się po 2,5 s, gaśnie ok. 9 s po odcięciu paliwa; mały wyciek: ogień 0,75 przy 75 m/s, 0,10 przy 125 m/s; 2 min pożaru przepala 4 elementy; CO2 zbija ogień, ale wraca, póki paliwo cieknie; pocisk zapalający rozrywa pustawy zbiornik Tokyo, pełnego nie; łuk w skrzydle zapala wyciek; tlen skraca rozwój pożaru kabiny z 3,5 do 1,5 s.
- Do zrobienia: przyciski CO2 i gaśnice ręczne jako przedmioty (S8), ogień → wytrzymałość dźwigarów (wątek płatowca), trujące opary Pyrene, cook-off amunicji.

### S8 — panel mechanika, procedury, mechanik AI ([systems/MECHANIK.md](systems/MECHANIK.md), `tests/unit/systems/test_b17_engineer.gd`)

- Panel mechanika (`tools/eng_panel_layout.py`, górny rząd): przyciski CO2 silników pod czerwoną osłoną z lampkami pożaru gondoli `fire_warn/<n>` (próg intensywności 0,05), przelew paliwa (pompa, zawory „z” i „do” każdego zbiornika), zawory Tokyo, APU. `FireZones` wystawia też `fire/co2_left`.
- Procedury jako dane: `SystemsData.procedures` z `procedures()` w `tools/gen_systems_data.py` (kroki say / set / press / engine / wait / stop_if / read / oxy_check, każdy z czasem wykonania). Te same dane czyta mechanik AI i generator opisu.
- `FlightEngineer` (`sim/crew/flight_engineer.gd`, `FlightModel.engineer`, 4 Hz, domyślnie wyłączony): pożar silnika (pierwszeństwo), pompy paliwa powyżej 10 000 ft, reset prądnicy, obchód wskaźnika paliwa i przelew, kontrola tlenu przez interkom. Bez rąk na dźwigniach silników melduje pilotowi. Nieprzytomny nic nie robi. Meldunki: zdarzenia `crew_report`.
- Sieć: `SystemControls.revision`, `take_changes()`, `snapshot()`, `apply()`.
- Wyniki testów: pożar silnika 3 od wycieku: lampka po 2,5 s, zgaszony po ok. 30 s (jedna butla); przelew 4 → 2 rusza po obchodzie (ok. 24 gal w minutę); martwa prądnica 2: reset, potem wyłączona; kontrola tlenu wskazuje stanowiska grupy tylnej po przestrzale butli.
- Do zrobienia (inne wątki): ręczne gaśnice jako przedmioty, wysiłek i zajętość stanowisk z gry (`CrewOxygen.exertion`, `OxygenCoupling.occupied`), włączanie mechanika AI, gdy stanowisko nie jest grane, meldunki na interkomie (dźwięk/napisy), wysyłanie zmian przełączników po sieci.
