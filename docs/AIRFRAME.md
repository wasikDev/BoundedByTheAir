# Awionika, płatowiec i uszkodzenia B-17F — projekt

Status: projekt + pierwsza implementacja (etapy A1–A4, patrz §9). Uzupełnia
[SYSTEMS.md](SYSTEMS.md): instalacje pokładowe dają przyrządom ciśnienia,
podciśnienie i prąd, a ten dokument opisuje, **jak przyrządy z nich
korzystają, jak się psują**, jak pocisk przechodzi przez płatowiec i co
dzieje się z poszyciem, dźwigarami, linkami sterów, klapkami i klapami.
Wartości niepewne mają znacznik `HIST-TODO` (źródło nadrzędne: AN 01-20EF-1).

Zasada ta sama co w SYSTEMS.md: **nie ma skryptu „trafiony przyrząd =
pokazuje zero”**. Przyrząd jest mechanizmem zasilanym konkretnym źródłem
(rurka Pitota, porty statyczne, podciśnienie, szyna DC, inwerter AC,
własna prądnica), a uszkodzenie psuje konkretną część tego łańcucha. To,
co widzi pilot, wynika z fizyki tego łańcucha.

Siatka płatowca jest przerabiana poza projektem, więc **cały model
uszkodzeń jest niezależny od siatki**: wszystko żyje w układzie samolotu
(X w prawo, Y w górę, -Z do przodu), a grafika tylko rzutuje stan na
dowolny model (shader w układzie modelu, decale, kotwice `FX_<id>`).

---

## 1. Przyrządy pilota i ich zasilanie (B-17F)

| Przyrząd | Klucz | Zasilanie / zasada | Co go psuje |
| --- | --- | --- | --- |
| Prędkościomierz | `ias_mph` | membrana: ciśnienie całkowite (Pitot) wewnątrz, statyczne w obudowie | Pitot zatkany (lód bez grzałki, przestrzelina), przewód Pitota przecięty, port statyczny zatkany, pęknięta szybka (obudowa = ciśnienie kabiny) |
| Wysokościomierz | `alt_ft` | puszki aneroidowe w obudowie na ciśnieniu statycznym | statyka zatkana (zamarza wskazanie), statyka przecięta w kabinie (ciśnienie kabiny), szybka |
| Wariometr | `vsi_fpm` | różnica ciśnień obudowa–membrana przez kapilarę | statyka zatkana (0), szybka pęknięta (obudowa wentylowana = 0) |
| Sztuczny horyzont | `pitch_deg`, `bank_deg` | żyroskop pneumatyczny (podciśnienie) | brak ssania → wirnik zwalnia, horyzont dryfuje i się przewraca; przekroczenie 60° pochylenia / 100° przechylenia → **wywrócenie** (HIST-TODO granice AN 5736) do zaaretowania |
| Żyrobusola (kurs) | `heading_deg` | żyroskop pneumatyczny | dryf ok. 3°/15 min sprawny (HIST-TODO), szybki bez ssania; wywrócenie przy 55° |
| Zakrętomierz | `turn_rate`, `slip` | żyroskop **pneumatyczny** przez zawór redukcyjny (HIST-TODO: w F może być elektryczny) + kulka (mechaniczna, bez zasilania) | brak ssania → wskazówka zakrętu opada do zera, kulka działa dalej |
| Obrotomierze | `rpm/<i>` | prądnica tachometryczna na silniku (własne zasilanie) | przecięty przewód → 0 |
| Doładowanie | `map/<i>` | przewód ciśnieniowy z kolektora | przecięty przewód → wskazuje ciśnienie kabiny |
| Temp. głowic | `cht/<i>` | termopara (własne zasilanie) | przerwa → temperatura kabiny |
| Temp. oleju | `oil/<i>` | czujnik rezystancyjny, zasilanie DC | brak prądu → wskazówka na dole skali |
| Ciśn. oleju/paliwa | `oil_psi/<i>` | wg SYSTEMS.md (czujniki grafu) | jak w grafie + usterki mechanizmu |
| Busola magnetyczna | `compass_deg` | kompas cieczowy | dewiacja od prądów i żelaza, wyciek płynu przez pękniętą szybkę → tarcza się kołysze |

Pozostałe tarcze (zegar, tlen, hydraulika, napięcie, klapy, paliwo) mają
tylko warstwę mechaniczną (§2.3), bo ich „źródło” liczą instalacje.

## 2. Model przyrządów (`sim/avionics/`)

### 2.1 Instalacja Pitota i statyki (`PitotStatic`)

- Głowica Pitota (pod nosem, HIST-TODO położenie) z **grzałką** z instalacji DC (`elec/pitot_heat` z S2). Lód narasta, gdy temperatura < 2 °C, jest wilgoć (parametr misji) i grzałka nie ma prądu; zatyka wlot. Otwór odwadniający: zatkany wlot + otwarty odwadniacz = ciśnienie spada do statycznego → **prędkość spada do zera**; zatkane oba = ciśnienie uwięzione → prędkościomierz **zachowuje się jak wysokościomierz** (rośnie przy wznoszeniu).
- Porty statyczne (dwa, po obu burtach, połączone): zatkanie obu zamraża ciśnienie w przewodzie.
- Przewody to objętości ze stałą czasową (kilkadziesiąt ms; dłuższa przy zatkaniu częściowym). Przecięcie przewodu w kabinie: przewód dostaje ciśnienie kabiny (`p_amb + Δp_kabiny`, zależne od dziur i otwartych okien — §4.4).
- Ślizg: porty statyczne po bokach widzą ciśnienie dynamiczne boczne (błąd statyki ∝ q·sinβ), jak w prawdziwym samolocie.

### 2.2 Żyroskopy (`GyroUnit`)

Stan: obroty wirnika `spin` 0..1 (napęd: podciśnienie albo napięcie
szyny; czas rozpędzania ok. 3 min, wybiegu ok. 8 min — HIST-TODO), własne
„wewnętrzne” pochylenie/przechylenie/kurs, które **dąży** do prawdy z
szybkością stawiania (erection) ∝ `spin`, plus dryf (szum losowy z
ziarnem) rosnący, gdy `spin` maleje. Przekroczenie granic = wywrócenie:
wskazania wirują i dryfują chaotycznie, dopóki pilot nie zaaretuje
(`gyro_cage/<name>`) i nie odczeka. Uszkodzenie mechanizmu (`DEGRADED`)
= większy dryf; zatarcie (`SEIZED`) = wirnik staje.

### 2.3 Mechanizm wskaźnika (`InstrumentUnit`) — wspólny dla każdej tarczy

| Usterka | Skutek |
| --- | --- |
| `STUCK` (wgięta wskazówka, zakleszczony mechanizm) | wskazówka zostaje, gdzie była (lub przy szkle przy wgnieceniu) |
| `LOOSE` (zerwana z osi) | wskazówka opada pod wpływem g_eff i drgań, kręci się przy wstrząsach |
| `DEGRADED(k)` (uszkodzony mechanizm) | bezwładność × 1/k, histereza i błąd skali |
| `OPEN` (przewód elektryczny/kapilara) | jak brak zasilania danego typu |
| szkło `CRACKED` / `SHATTERED` | widoczne pęknięcia; dla przyrządów ciśnieniowych pęknięcie = obudowa wentylowana do kabiny (§2.1) |
| `OBSCURED(k)` | olej/sadza/szron na szybce: tarcza ciemnieje, czytelność spada |
| `UNLIT` | brak podświetlenia (UV) — w nocy tarcza nieczytelna |

Do tego drgania płatowca (`vibration` z silników i uszkodzeń) dają drżenie
wskazówek. Wynik: `values[klucz]` dostaje to, co **pokazuje wskazówka**, a
`Avionics.visual[nazwa_tarczy]` to stan szkła/tarczy dla grafiki.

## 3. Trafienie i przejście pocisku (`sim/airframe/`)

```
HitEvent(pos, dir, kaliber, energia, rodzaj)
  └─► AirframeDamage.apply_hit
        ├─ promień przez komponenty uporządkowane wzdłuż toru (AABB w układzie samolotu):
        │     poszycie → dźwigar/żebro → przewód/zbiornik → przyrząd → płyta pancerna...
        │     każdy komponent pochłania część energii (opór materiału); pocisk staje albo wychodzi
        ├─ HE (20 mm, flak): kula podmuchu + stożek odłamków (N promieni z ziarnem)
        ├─ zapalające: zdarzenie zapłonu w strefie (dla S7/FireZones)
        └─ każdy dotknięty element: SkinPanel / StructureMember / ControlCable /
           InstrumentUnit / element grafu instalacji (SystemFault)
```

Komponenty mają kształt (prostopadłościan albo kula), strefę i
„twardość” (energia pochłaniana na metr). Elementy grafu instalacji mają
tylko położenie, więc dostają domyślną kulę (promień z danych). Mapowanie
na usterki: płyny → `LEAK(mm²)` z kalibru (albo `BLOCK` przy zgnieceniu);
DC → `OPEN` (przecięcie) lub `SHORT` (zwarcie, gdy w wiązce); silniki
elektryczne i pompy → `SEIZED`/`DEGRADED`; czujniki → `STUCK`/`OPEN`.
S7 z SYSTEMS.md przejmuje i rozbudowuje to mapowanie (samouszczelnianie,
opary).

Każde trafienie publikuje zdarzenie `hit(component_id, kind, pos, normal,
diameter_m)` — warstwa efektów (`AircraftFx.on_hit` z PR #17) i grafika
uszkodzeń (§6) tylko je czytają. Wszystko deterministyczne (ziarno w
zdarzeniu), więc host i klienci mogą odtworzyć te same dziury.

## 4. Poszycie (`SkinPanel`)

### 4.1 Podział

Poszycie to ok. 60 paneli w układzie samolotu: skrzydło L/P w 4 pasach po
rozpiętości × górny/dolny × przednia/tylna część cięciwy, stery, usterzenia,
kadłub w sekcjach (nos, kokpit, komora bombowa, radio, burty, ogon), szyby
(nos z pleksi, kokpit, okna burtowe). Panel zna: prostokąt (środek,
półwymiary, normalna), materiał (`DURAL`, `FABRIC` — stery B-17 kryte
płótnem!, `GLASS`, `PLEXI`, `ARMOR`), grubość, panel aerodynamiczny pod
spodem (nazwa `SurfaceData`) i strefę wnętrza.

### 4.2 Stan

Lista dziur (położenie, średnica, wlot/wylot, „płatki” rozerwanej blachy,
osmalenie), suma otwartej powierzchni, pęknięcia (rosną przy obciążeniu
uszkodzonego panelu) i flaga **zerwany** (duża dziura w szybkim locie
odrywa panel: płatki wywinięte w strumień rozdzierają dalej, gdy
`q·A_dziury` przekroczy wytrzymałość). Płótno sterów pali się i rwie
łatwiej niż blacha.

### 4.3 Skutki aerodynamiczne

Na panel aerodynamiczny (`AeroPanel.cl_factor`, `cd_extra` — pola z M1):

- `ΔCD = k_hole · A_dziur / S_panelu` (k ≈ 1,2 — płatki działają jak klapki; HIST-TODO z danych NACA o uszkodzeniach bojowych);
- `CL × (1 − k_cl · udział cięciwy z dziurami)`; dziura na górnej powierzchni psuje bardziej (podciśnienie) niż na dolnej;
- zerwane pokrycie górne przy krawędzi natarcia → wcześniejsze przeciągnięcie (`stall_shift`), bo psuje profil;
- stery: dziury w płótnie = mniejsza skuteczność (`effectiveness`) i zmiana momentu zawiasowego.

Asymetria L/P powstaje sama i pilot musi ją trzymać lotkami/trymem.

### 4.4 Wnętrze

Dziury w kadłubie: przeciąg w strefie (`cabin_draft/<strefa>`, m/s) i
nadciśnienie/podciśnienie kabiny względem statyki (zasila błąd przyrządów
z przeciętą statyką), zimno i hałas dla załogi (M4), ciąg kominowy dla
pożaru (S7).

## 5. Konstrukcja i mechanizmy płata

### 5.1 Dźwigary i elementy nośne (`StructureMember`)

Każde skrzydło: dźwigar przedni i tylny (B-17: kratownicowe), w 4 pasach.
Usterzenie poziome, pionowe, wręgi i podłużnice kadłuba w sekcjach. Stan:
`strength` 0..1 (trafienia, ogień — temperatura strefy z S7) i zmęczenie.

Obciążenie z modelu lotu w każdym kroku: moment gnący w przekroju =
Σ siła nośna paneli na zewnątrz × ramię (z `AeroPanel.cl·q·S`). Wskaźnik
`load_ratio = M / (M_dop · strength)`:

- > 1 → pęknięcie dźwigara; drugi dźwigar przejmuje obciążenie (`M_dop` pasa spada do udziału ocalałego); oba pęknięte → **skrzydło od tego przekroju odpada** (panele na zewnątrz `detached`, utrata siły nośnej i lotki);
- 0,67..1 przy uszkodzonym elemencie → rozwój pęknięcia (zmęczenie ∝ cykle obciążenia), więc „trzyma, dopóki nie przyciśniesz w zakręcie”;
- moment skręcający i trzepotanie (flutter) — HIST-TODO, na razie tylko jako drgania przy luźnej powierzchni sterowej.

### 5.2 Sterowanie linkami (`ControlChannel`, `ControlCable`)

B-17 nie ma wspomagania: wolant i pedały ciągną **pętle linek** przez
krążki i sektory do sterów. Kanały: lotki (jedna pętla L–P), ster
wysokości, ster kierunku, klapki trymu: ster wysokości, ster kierunku,
lotka lewa (HIST-TODO, które lotki mają klapki w F), autopilot C-1
(serwomechanizmy elektryczne wpięte w pętle).

Fizyka powierzchni sterowej (równowaga momentów na zawiasie, liniowa):

    k_l · (δ_cmd − δ) + q·S·c · (Ch_α·α + Ch_δ·δ + Ch_t·δ_tab) = 0

- linka cała: duża sztywność `k_l` → δ ≈ δ_cmd (przy dużej prędkości trochę mniej — sprężystość linek);
- **przecięta jedna gałąź pętli**: sztywność działa tylko w jedną stronę (można ciągnąć, nie można pchać) → ster „jednokierunkowy”;
- **przecięte obie**: `k_l = 0`, ster **pływa** w położeniu, gdzie moment zawiasowy = 0. Klapka trymu przesuwa to położenie (`δ_float = −(Ch_α·α + Ch_t·δ_tab)/Ch_δ`), więc **samolotem z przeciętymi linkami steru wysokości da się lecieć kołem trymu** — tak jak w znanych relacjach załóg;
- luzy (uszkodzony krążek): martwa strefa; zakleszczenie (pocisk w sektorze/zawiasie): ster zablokowany; zgięty zawias: duże tarcie (siła na wolancie);
- siła na wolancie = moment zawiasowy / przełożenie → `control_force/<kanał>` (do dźwięku/drgań wolantu i AI).

Klapki trymu mają własne linki z kół trymu; przecięta linka klapki =
klapka pływa (zwykle neutralnie). Pocisk w klapce: zablokowana.

### 5.3 Klapy (`FlapSystem`)

B-17F: klapy krokodylowe napędzane jednym silnikiem elektrycznym (S2:
`flap_motor`) przez **wał skrętny** i śruby po obu stronach; korba awaryjna
(HIST-TODO położenie). Stan: położenie L i P osobno. Przecięty wał po
jednej stronie = ta strona stoi, druga jedzie dalej → **asymetria klap** →
przechylenie, które pilot musi oddać lotkami (a przy małej prędkości może
nie dać rady). Zablokowana śruba = strona stoi i silnik się przeciąża
(bezpiecznik). Dziurawy panel klapy = mniejszy przyrost CL.

## 6. Grafika uszkodzeń (`nodes/damage/`) — niezależna od siatki

- **Dziury w poszyciu z zewnątrz**: materiał modelu zewnętrznego (shader z wycięciem kabiny) dostaje tablicę punktów uszkodzeń w układzie modelu (`vec4 holes[64]`). Fragmenty w promieniu dziury z poszarpanym brzegiem (szum) są **odrzucane** — przez dziurę widać wnętrze/niebo; dookoła pierścień gołego aluminium (zdarta farba), płatki i osmalenie od HE/zapalających. Działa na dowolnym modelu, bo liczy w przestrzeni modelu, a nie w UV.
- **Od środka**: przez każdą dziurę w kadłubie wpada światło — jasna plama nieba na ścianie i smuga światła (snop) w kierunku słońca, jak na zdjęciach z misji.
- **Szyby i tarcze**: pęknięcia z proceduralnej tekstury (gwiazda pęknięć z ziarnem), rozbite szkło znika, wskazówka zostaje tam, gdzie zablokował ją mechanizm; olej/sadza przyciemnia szybkę.
- **Ślady na wnętrzu kokpitu i kadłuba**: decale (dziura z jasnym brzegiem) rzutowane na dowolną siatkę w miejscu trafienia.
- **Stery i klapy** na modelu zewnętrznym: opcjonalne ścieżki węzłów w danych (`surface_nodes`) z osią zawiasu; nowa siatka płatowca, jeśli będzie miała stery jako osobne węzły, dostanie ruch i asymetrię klap bez zmian kodu.

## 7. Dane

`AirframeData` (`data/aircraft/<typ>/airframe.tres`, generowane przez
`tools/gen_airframe_data.py`): panele poszycia, elementy konstrukcji,
kanały sterowania z linkami i parametrami momentów zawiasowych, klapy,
komponenty pancerza. `AvionicsData` (`avionics.tres`): przyrządy (nazwa
tarczy z `CockpitData`, rodzaj zasilania, żyroskop, położenie i strefa),
głowica Pitota i porty statyczne.

## 8. Sieć

Host liczy wszystko. Klient dostaje trafienia jako niezawodne zdarzenia
(`hit(seed, pos, dir, kaliber, rodzaj)` — z ziarnem odtwarza dziury i
pęknięcia lokalnie), stan przyrządów (to, co pokazują wskazówki) w
`values` jak dotąd i zmiany stanu konstrukcji (pęknięcie dźwigara, odpadnięcie
części, przecięcie linki) jako zdarzenia.

## 9. Etapy

| Etap | Zakres | Stan |
| --- | --- | --- |
| A1 | Awionika: Pitot/statyka, żyroskopy, mechanizm wskaźnika, usterki, nadpisanie `values` | zrobione |
| A2 | Trafienia: przejście pocisku, HE, poszycie (dziury → CL/CD), adapter do grafu instalacji | zrobione |
| A3 | Konstrukcja (dźwigary, odpadanie), linki sterów, klapki, klapy L/P | zrobione |
| A4 | Grafika: dziury w modelu zewnętrznym, światło przez dziury, pęknięte szyby tarcz, decale | zrobione |
| A5 | Strefy ognia osłabiające konstrukcję i przepalające linki (z S7) | plan |
| A6 | Busola cieczowa z dewiacją, podświetlenie UV, flutter, siła na wolancie w sterowaniu | plan |

## 10. Otwarte pytania (HIST-TODO)

1. Które żyroskopy B-17F są pneumatyczne, a które elektryczne (zakrętomierz).
2. Położenie głowicy Pitota i portów statycznych; czy jest alternatywne źródło statyki.
3. Na których sterach są klapki trymu (lotka lewa?), przełożenia kół trymu.
4. Momenty zawiasowe sterów (Ch_α, Ch_δ, Ch_t) — dziś szacunki z teorii cienkiego profilu.
5. Wytrzymałość dźwigarów (moment dopuszczalny przy 1 g × współczynnik bezpieczeństwa) — dziś z obciążenia projektowego +3,67 g × 1,5.
