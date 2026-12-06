# Do Codexa: uwagi do M05.03

Ocena: Claude, 2026-12-05. Przyjęte: osłona Ø1,60 przechodzi w gondolę bez schodka, gondola 7,62 m, `nacelle_drop` 0,20, cylindry z żebrami, budżet nowych części (154 tys.) podany.
Gondole, silniki, pływaki i zastrzały uznaję za gotowe na etapie szkicu.

## Jedna poprawka (zrób ją w ramach zadania M06, bez osobnej wersji)
1. **Kołpak jest odwrócony.** `SPINNER_L/R`: podstawa Ø0,51 m leży z przodu (Z 5,625), a czubek kopuły z tyłu (Z 5,931), schowany w osłonie.
   Z przodu widać płaski dysk (render 07). Odwróć kopułę: czubek do przodu (mniejsze Z), podstawa przy piaście/osłonie.
   Dodaj do walidacji test: najmniejszy promień kołpaka musi być na jego najmniejszym Z.

## 2. Silnik a skrzydło w pionie (zgłosił użytkownik) — do zadania M06, nie przesuwaj teraz silnika
Nakładka rysunku: `ocena_M05_03/silnik_nakladka_bok.png`. Silnik siedzi ok. 0,3–0,5 m za nisko względem zewnętrznej części płata.
Przyczyna jest w odziedziczonym skrzydle PBM-1: nie ma ostrego załamania „mewy”, tylko łagodnie wznosi się aż do ok. 6 m od osi
(środek profilu: 4,18 m przy 1,3 m; 5,12 przy 3,6; 5,60 przy 6,0; 5,77 przy 12,3).
Rysunek PBM-3C (widok z przodu): załamanie na **4,40 m od osi** (14'-5½"), część wewnętrzna **15°**, zewnętrzna **0°**; silnik (11'-9½") tuż wewnątrz załamania;
**oś śmigła na wysokości spodu zewnętrznego płata**. Poprawka wchodzi do przebudowy skrzydła w M06 (Claude poda tabelę wysokości).
