# Hydraulika, podciśnienie i odladzanie B-17F

> Plik generowany przez `tools/gen_systems_docs.py` z tych samych danych co symulacja
> (`tools/gen_systems_data.py`). Nie edytuj ręcznie. Liczby to `HIST-TODO` wg AN 01-20EF-1.

## Hydraulika: hamulce i osłony silników

Żółte: zbiornik i akumulator. Szare: przewody. Zielone: cylindry hamulców. Linia przerywana:
zawory zwrotne i nadmiarowe.

```mermaid
flowchart LR
  classDef tank fill:#fde68a,stroke:#b45309,color:#111,stroke-width:2px
  classDef line fill:#e5e7eb,stroke:#374151,color:#111
  classDef use fill:#bbf7d0,stroke:#15803d,color:#111
  classDef amb fill:#bfdbfe,stroke:#1d4ed8,color:#111
  reservoir[("Zbiornik płynu<br/>9.5 L")]:::tank
  pump_inlet["Ssanie pompy"]:::line
  pump_out["Tłoczenie pomp"]:::line
  accumulator[("AKUMULATOR<br/>6 L, gaz 400 psi")]:::tank
  brake_L(["Cylinder hamulca<br/>koła L"]):::use
  brake_R(["Cylinder hamulca<br/>koła P"]):::use
  cowl_line_L["Przewód osłon<br/>skrzydło L"]:::line
  cowl_line_R["Przewód osłon<br/>skrzydło P"]:::line
  reservoir --> pump_inlet
  pump_inlet -- "pompa elektryczna<br/>wyłącznik 600/800 psi" --> pump_out
  reservoir -- "pompa ręczna" --> pump_out
  pump_out -. "nadmiarowy 1015 psi" .-> pump_inlet
  pump_out -. "zwrotny" .-> accumulator
  accumulator --> cowl_line_L
  accumulator --> cowl_line_R
  accumulator -- "zawór dozujący<br/>(pedał, postojowy)" --> brake_L
  brake_L -. "powrót po puszczeniu" .-> reservoir
  accumulator -- "zawór dozujący<br/>(pedał, postojowy)" --> brake_R
  brake_R -. "powrót po puszczeniu" .-> reservoir
  cowl_line_L -- "zawór i siłownik<br/>osłon 1" --> reservoir
  cowl_line_L -- "zawór i siłownik<br/>osłon 2" --> reservoir
  cowl_line_R -- "zawór i siłownik<br/>osłon 3" --> reservoir
  cowl_line_R -- "zawór i siłownik<br/>osłon 4" --> reservoir
```

## Jak działa hydraulika

1. **Akumulator** to butla z poduszką gazu (azot ok. 400 psi) oddzieloną od płynu. Pompa
   wtłacza płyn i ściska gaz; potem gaz oddaje ciśnienie, nawet gdy pompa stoi.
2. **Pompa elektryczna** ma wyłącznik ciśnieniowy: włącza się poniżej ok. 600 psi i wyłącza
   powyżej 800 psi. Słychać ją i widać na amperomierzu (ok. 35 A). Przełącznik POMPA HYD:
   automat albo wyłączona. **Pompa ręczna** (POMPA RĘCZ.) tłoczy wolniej, bez prądu.
3. **Hamulce**: pedał ustawia zawór dozujący, który trzyma w cylindrze ciśnienie
   proporcjonalne do nacisku; puszczony pedał wypuszcza płyn z powrotem do zbiornika.
   Siła hamowania kół wynika z ciśnienia w cylindrze, nie z pedału. Każde hamowanie zużywa
   trochę płynu z akumulatora: z pompą to bez znaczenia, bez pompy zostaje kilka pełnych
   hamowań (w teście: 4), potem hamulce słabną. Hamulec postojowy też trzyma ciśnienie
   z akumulatora.
4. **Osłony silników** (cowl flaps): dźwignia OSŁ ustawia położenie zadane, a siłownik
   przesuwa osłony tylko wtedy, gdy przepływa przez niego płyn (pełny ruch ok. 11 s).
   Bez ciśnienia osłony stoją tam, gdzie były: przy zamkniętych na wznoszeniu silnik
   się przegrzewa.
5. **Wyciek** (przestrzelony przewód): czerwony płyn ucieka (zdarzenie dla efektów),
   akumulator traci ciśnienie, pompa pracuje bez przerwy, aż opróżni zbiornik.

## Podciśnienie i odladzacze

```mermaid
flowchart LR
  classDef tank fill:#fde68a,stroke:#b45309,color:#111,stroke-width:2px
  classDef line fill:#e5e7eb,stroke:#374151,color:#111
  classDef use fill:#bbf7d0,stroke:#15803d,color:#111
  classDef amb fill:#bfdbfe,stroke:#1d4ed8,color:#111
  filter["Filtr powietrza<br/>(kabina)"]:::line
  manifold["Kolektor ssania<br/>(za tablicą)"]:::line
  line_2["Przewód do pompy 2<br/>(skrzydło L)"]:::line
  line_3["Przewód do pompy 3<br/>(skrzydło P)"]:::line
  out_2["Wylot pompy 2<br/>(odolejacz)"]:::line
  out_3["Wylot pompy 3<br/>(odolejacz)"]:::line
  pressure["Kolektor ciśnienia<br/>odladzaczy"]:::line
  boots_wing_L(["Odladzacze<br/>skrzydło L"]):::use
  boots_wing_R(["Odladzacze<br/>skrzydło P"]):::use
  boots_tail(["Odladzacze<br/>usterzenie"]):::use
  ambient(["Otoczenie<br/>za burtą"]):::amb
  filter -- "otwarty do kabiny" --> ambient
  filter -- "dysze żyroskopu<br/>horyzontu" --> manifold
  filter -- "dysze żyroskopu<br/>kursu" --> manifold
  filter -. "regulator ssania 4 inHg" .-> manifold
  manifold -- "zawór wyboru: 2" --> line_2
  manifold -- "zawór wyboru: 3" --> line_3
  line_2 -- "pompa silnika 2" --> out_2
  out_2 -.-> pressure
  line_3 -- "pompa silnika 3" --> out_3
  out_3 -.-> pressure
  pressure -- "odladzanie wył.: za burtę" --> ambient
  pressure -. "nadmiarowy 8 psi" .-> ambient
  pressure -- "rozdzielacz: pompuj" --> boots_wing_L
  boots_wing_L -- "wysysanie" --> manifold
  pressure -- "rozdzielacz: pompuj" --> boots_wing_R
  boots_wing_R -- "wysysanie" --> manifold
  pressure -- "rozdzielacz: pompuj" --> boots_tail
  boots_tail -- "wysysanie" --> manifold
```

## Jak działa podciśnienie i odladzanie

1. **Pompy podciśnienia** są napędzane silnikami 2 i 3. Przełącznik PODCIŚN. 2/3 wybiera,
   która ssie z kolektora żyroskopów. Powietrze z kabiny wpada przez filtr i dysze żyroskopów
   (horyzont, żyrokompas) i kręci ich wirniki. Regulator trzyma ok. 4 inHg (SUCTION).
2. **Utrata ssania** (stojący silnik wybranej pompy, przestrzelony kolektor): wskaźnik spada,
   a żyroskopy powoli tracą obroty i zaczynają dryfować. Wtedy przełącza się pompę.
   W teście: przelot 4,3 inHg, po zatrzymaniu silnika 2 spada do zera, po przełączeniu
   na pompę 3 znowu 4,3 inHg. Dziura 400 mm² w kolektorze: ok. 0,1 inHg.
3. **Odladzacze** (ODLADZ.): wylot pomp zamiast za burtę idzie do kolektora ciśnienia,
   a rozdzielacz pompuje po kolei gumowe odladzacze skrzydła L, P i usterzenia (po 8 s
   w cyklu 40 s, ok. 8-11 psi na wskaźniku DE-ICER). Napompowana guma kruszy lód grubszy
   niż ok. 1,5 mm. Po pompowaniu odladzacze są wysysane do kolektora ssania (przylegają
   do skrzydła), więc wskaźnik SUCTION na chwilę opada.
4. **Lód** narasta z intensywnością oblodzenia (`UtilityCoupling.icing_rate_mm_min`, później
   z pogody) i zwiększa opór; napompowane odladzacze też trochę go zwiększają. W teście
   2 minuty oblodzenia to 4 mm lodu i ok. 1000 N oporu więcej (80 m/s, 4000 m);
   jeden cykl odladzaczy zostawia 0,3 mm.

## Wskaźniki i przełączniki

| Na tablicy | Skąd wartość |
|---|---|
| HYD PSI, BRAKE PSI | akumulator hydrauliczny |
| SUCTION | kolektor ssania żyroskopów |
| DE-ICER | kolektor ciśnienia odladzaczy |
| POMPA HYD, POMPA RĘCZ. | wyłącznik pompy elektrycznej, pompa ręczna |
| PODCIŚN. 2/3 | zawór wyboru pompy podciśnienia |
| ODLADZ. | zawór odladzaczy i rozdzielacz |
| OSŁ 1-4 | zadane położenie osłon (faktyczne z siłowników) |
| pedały hamulców, POSTOJ. | zawory dozujące hamulców |
