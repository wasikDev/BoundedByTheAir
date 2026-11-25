# Instalacja tlenowa B-17F

> Plik generowany przez `tools/gen_systems_docs.py` z tych samych danych co symulacja
> (`tools/gen_systems_data.py`). Nie edytuj ręcznie. Liczby to `HIST-TODO` wg AN 01-20EF-1.

## Schemat

Żółte: grupy butli niskociśnieniowych (ok. 400 psi). Zielone: regulatory na stanowiskach.
Szare: zawór napełniania. Linia przerywana: zawory zwrotne od wspólnego zaworu napełniania.

```mermaid
flowchart LR
  classDef tank fill:#fde68a,stroke:#b45309,color:#111,stroke-width:2px
  classDef line fill:#e5e7eb,stroke:#374151,color:#111
  classDef use fill:#bbf7d0,stroke:#15803d,color:#111
  classDef amb fill:#bfdbfe,stroke:#1d4ed8,color:#111
  filler["Zawór napełniania<br/>(z ziemi)"]:::line
  cylinders_nose[("Butle: nos<br/>40 L, 400 psi")]:::tank
  cylinders_cockpit[("Butle: kabina pilotów<br/>60 L, 400 psi")]:::tank
  cylinders_radio[("Butle: przedział radiowy<br/>40 L, 400 psi")]:::tank
  cylinders_aft[("Butle: kadłub tylny<br/>60 L, 400 psi")]:::tank
  line_bombardier(["Regulator: bombardier"]):::use
  line_navigator(["Regulator: nawigator"]):::use
  line_pilot(["Regulator: pilot"]):::use
  line_copilot(["Regulator: drugi pilot"]):::use
  line_engineer(["Regulator: mechanik"]):::use
  line_radio(["Regulator: radiooperator"]):::use
  line_ball(["Regulator: strzelec kulowy"]):::use
  line_waist_L(["Regulator: strzelec burtowy L"]):::use
  line_waist_R(["Regulator: strzelec burtowy P"]):::use
  line_tail(["Regulator: strzelec ogonowy"]):::use
  filler -. "zwrotny" .-> cylinders_nose
  filler -. "zwrotny" .-> cylinders_cockpit
  filler -. "zwrotny" .-> cylinders_radio
  filler -. "zwrotny" .-> cylinders_aft
  cylinders_nose --> line_bombardier
  cylinders_nose --> line_navigator
  cylinders_cockpit --> line_pilot
  cylinders_cockpit --> line_copilot
  cylinders_cockpit --> line_engineer
  cylinders_radio --> line_radio
  cylinders_radio --> line_ball
  cylinders_aft --> line_waist_L
  cylinders_aft --> line_waist_R
  cylinders_aft --> line_tail
```

## Jak to działa

1. **Niezależne grupy**: każda grupa butli zasila swoje stanowiska. Zawory zwrotne łączą je
   tylko z zaworem napełniania, więc przestrzał jednej grupy nie opróżnia pozostałych.
   W teście dziura 30 mm² w butlach kadłuba tylnego opróżnia je w ok. 24 s, strzelec ogonowy
   traci przytomność po kilku minutach, a pilot dalej ma 405 psi.
2. **Regulator na żądanie (A-12/A-14)** daje tlen tylko przy wdechu. AUTO-MIX dodaje
   powietrze, tym mniej, im wyżej (na 25 000 ft ok. połowa wdechu to tlen); wyłączony daje
   100% tlenu i zużywa ok. 2,3 razy więcej. EMERGENCY: lekkie nadciśnienie w masce.
3. **Ciągły przepływ (A-8B)**: przepływ ustawia się gałką wysokości i płynie także między
   wdechami. W spoczynku marnuje tlen (3,0 zamiast 1,3 L/min na 25 000 ft), przy wysiłku
   nie nadąża za oddechem.
4. **Oddech**: wentylacja rośnie z wysiłkiem (8 -> 30 L/min). 10 osób w spoczynku na
   25 000 ft zużywa ok. 13 L/min tlenu, co daje zapas na ok. 7,5 h.
5. **Niedotlenienie**: tlen we wdechu -> tlen w pęcherzykach -> wysycenie krwi (SpO2)
   z bezwładnością. Poniżej 90% postać jest upośledzona, poniżej 70% traci przytomność,
   po kilku minutach poniżej 55% umiera. Bez tlenu: 25 000 ft ok. 3 min (z wysiłkiem
   ok. 1 min), 35 000 ft ok. 50 s. Na 10 000 ft SpO2 ok. 94%.
6. **Zamarzanie maski**: wilgoć oddechu zamarza poniżej ok. −20 °C; przy −40 °C po ok.
   pół godzinie lód dławi przepływ. Zgniecenie maski dłonią kruszy lód.
7. **Butla przenośna A-4** przy chodzeniu po samolocie: przy wysiłku na 25 000 ft
   starcza na ok. 7 min. Napełnia się z gniazda dowolnego stanowiska.

## Wskaźniki i sterowanie

| Wartość | Skąd |
|---|---|
| OXYGEN PSI (piloci), O2 PSI (nawigator), `oxy_psi/<stanowisko>` | przewód stanowiska |
| FLOW / O2 FLOW, `oxy_flow/<stanowisko>` | mrugacz regulatora (wdech) |
| `spo2/<stanowisko>` | wysycenie krwi członka załogi |
| `oxy/<st>/mask`, `automix`, `emergency`, `refill` | maska, AUTO-MIX, EMERGENCY, napełnianie butli |
