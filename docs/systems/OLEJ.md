# Instalacja olejowa i turbosprężarki B-17F

> Plik generowany przez `tools/gen_systems_docs.py` z tych samych danych co symulacja
> (`tools/gen_systems_data.py`). Nie edytuj ręcznie. Liczby to `HIST-TODO` wg AN 01-20EF-1.

## Olej (jedna instalacja na silnik, tu silnik 1)

Żółte: zbiorniki (zbiornik w gondoli i karter). Szare: odcinki przewodów. Zielone: odbiorniki
ciśnienia. Linia przerywana: zawory nadmiarowe i pobór rezerwy przez pompę chorągiewkowania.

```mermaid
flowchart LR
  classDef tank fill:#fde68a,stroke:#b45309,color:#111,stroke-width:2px
  classDef line fill:#e5e7eb,stroke:#374151,color:#111
  classDef use fill:#bbf7d0,stroke:#15803d,color:#111
  tank[("Zbiornik oleju<br/>160 L, rezerwa chorągiewkowania na dnie")]:::tank
  pump_inlet["ssanie pompy"]:::line
  gallery["Magistrala silnika<br/>(manometr OIL PSI)"]:::line
  turbo_regulator(["Regulator turbo<br/>(siłownik zaworu upustowego)"]):::use
  sump[("Karter")]:::tank
  cooler["Chłodnica oleju<br/>(klapka termostatyczna)"]:::line
  feather(["Pompa chorągiewkowania (el.)<br/>bierze olej z rezerwy"]):::use
  tank -. "dno zbiornika" .-> feather
  governor(["Regulator śmigła"]):::use
  tank -- "rura ssąca nad rezerwą" --> pump_inlet
  pump_inlet -- "pompa ciśnieniowa" --> gallery
  gallery -. "nadmiarowy 500 kPa" .-> pump_inlet
  gallery -- "łożyska" --> sump
  gallery --> governor
  governor --> sump
  gallery --> turbo_regulator
  turbo_regulator -- "spływ" --> sump
  sump -- "pompa odsysająca" --> cooler
  cooler -- "rdzeń chłodnicy" --> tank
  cooler -. "obejście zimnego oleju 170 kPa" .-> tank
```

## Jak to działa

1. **Suchy karter**: olej jest w zbiorniku w gondoli, a nie w silniku. Pompa ciśnieniowa
   (napędzana silnikiem) tłoczy go do magistrali: łożyska, regulator śmigła, regulator turbo.
   Z karteru pompa odsysająca (większa) zwraca go przez chłodnicę do zbiornika.
2. **Zawór nadmiarowy** trzyma ok. 75 psi. **Lepkość** zależy od temperatury: zimny olej płynie
   słabo, więc ciśnienie jest wysokie (ok. 120 psi przy 10 °C), a gorący daje ciśnienie niższe
   (ok. 57 psi przy 105 °C). Zimny, gęsty olej omija rdzeń chłodnicy zaworem obejściowym.
3. **Rezerwa chorągiewkowania**: rura ssąca silnika wystaje nad dno zbiornika. Gdy olej wycieka,
   silnik traci ciśnienie (i po ok. minucie się zaciera), ale ok. 10 L na dnie zostaje dla
   elektrycznej pompy chorągiewkowania. Śmigło da się więc zachorągiewkować po utracie oleju.
4. **Rozcieńczanie** (przełączniki ROZCIEŃCZ na tablicy): przed wyłączeniem silnika na mrozie
   wpuszcza się paliwo do oleju, ok. 1 gal/min. Rzadszy olej ułatwia rozruch następnego dnia;
   paliwo odparowuje, gdy olej jest gorący (ok. pół godziny lotu). Za dużo paliwa = za rzadki olej.
5. **Klapka chłodnicy oleju** działa samoczynnie: domyka się, gdy olej jest zimny (poniżej ok. 70 °C).

## Turbosprężarka i regulator olejowy

```mermaid
flowchart LR
  classDef io fill:#fde68a,stroke:#b45309,color:#111
  classDef part fill:#e5e7eb,stroke:#374151,color:#111
  lever(["Dźwignia turbo<br/>na postumencie"]):::io --> reg["Regulator olejowy"]:::part
  oil(["Olej z magistrali<br/>(lepkość = szybkość)"]):::io --> reg
  reg -- "siłownik" --> wg["Zawór upustowy"]:::part
  exh(["Spaliny<br/>(przepustnica × obroty)"]):::io --> turb["Turbina"]:::part
  wg -- "ile spalin omija turbinę" --> turb
  turb --> comp["Sprężarka"]:::part
  comp --> ic["Intercooler<br/>(klapki el.)"]:::part
  ic --> carb(["Gaźnik<br/>CARB AIR °C"]):::io
  comp -. "spręż mierzony" .-> reg
```

- W B-17F regulator turbo jest **olejowy**: dźwignia ustala zadany spręż, a siłownik zasilany
  olejem z silnika przestawia zawór upustowy. Ciepły olej: siłownik nadąża w ułamku sekundy.
- **Zimny olej** (po długim locie w mrozie): siłownik jest ociężały. Gwałtowne pchnięcie
  przepustnicy daje więcej spalin, a zawór upustowy jeszcze jest przymknięty, więc doładowanie
  skacze ponad zadane (w teście: 59 zamiast 46 inHg na 6000 m) i opada przez kilkanaście sekund.
  Grozi to nadmiernymi obrotami turbiny. Dlatego na zimnym oleju przepustnicą rusza się łagodnie.
- **Bez ciśnienia oleju** sprężyna otwiera zawór upustowy: silnik traci doładowanie, na 7000 m
  spada z ok. 42 do ok. 12 inHg.
- **Intercooler** chłodzi powietrze za sprężarką. Klapki otwarte = chłodniej (mniej detonacji przy
  dużym doładowaniu), zamknięte = cieplej (ochrona przed oblodzeniem gaźnika). Gorące powietrze
  gaźnika (powyżej 38 °C) przy dużym doładowaniu podnosi temperaturę głowic (detonacja).

## Wskaźniki i przełączniki

| Na tablicy | Skąd wartość |
|---|---|
| OIL PSI 1-4 | ciśnienie w magistrali silnika |
| temperatura oleju 1-4 | olej w silniku (grzanie od głowic, chłodnica) |
| CARB AIR | powietrze za intercoolerem silnika 1 |
| ROZCIEŃCZ 1-4 | zawór paliwa do oleju |
| INTERC. 1-4 | klapki intercoolerów |
| (mechanik, później) ilość oleju `oil_qty_gal/<i>` | zbiornik oleju |
