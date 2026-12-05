# Koncepcja — skrót

**Żywa wersja (do czytania i komentowania):** https://claude.ai/artifact/5T4DQaE8JK97irzhJz4vao
Przy rozbieżności obowiązuje żywa wersja; Claude aktualizuje ten skrót.

Stan: v0.2, 5 grudnia 2026, **czeka na zatwierdzenie** (etap E−1).

## Filar gry
Kooperacyjna obsługa łodzi latającej na Pacyfiku w 1944: długie loty nad pustym oceanem, wodowanie w lagunach atoli,
ratowanie ludzi z wody, przerywane krótką, groźną akcją przeciw Japończykom. 1–9 graczy, wolne stanowiska zajmuje AI.

## Samolot
Martin PBM-3D Mariner (2 × R-2600-22, śmigła 4-łopatowe, ok. 24,4 m, pływaki stałe, wieżyczki 2 × .50 nos/grzbiet/ogon,
.50 w oknach burtowych, ok. 9 osób załogi). Kampania startowa: VP-202, Tarawa → Majuro → Kwajalein → Eniwetok, I–III 1944.

## Pętla misji
Odprawa → łódka do samolotu → rozruch i kołowanie → start z wody → tranzyt i patrol (przyspieszanie czasu) → zdarzenie →
działanie (atak / śledzenie / wodowanie przy rozbitkach) → powrót → wodowanie i cumowanie → raport.

## Kluczowe mechaniki
- Hydrodynamika kadłuba na osobnej siatce `HYD_` (wyporność, ślizg, redan, morświnowanie), fala deterministyczna.
- Załoga przesuwa środek ciężkości (instrukcja AN 01-35ED-1: przed startem i lądowaniem CG za 28% MAC).
- Nawigacja zliczeniowa, paliwo, radar, radio; wodoszczelne przedziały, woda w kadłubie.

## Technologia
Godot 4 .NET, rdzeń symulacji w C# bez zależności od silnika, sieć host-authoritative od pierwszego etapu,
model wchodzi do gry wyłącznie przez [KONTRAKT_MODELU.md](KONTRAKT_MODELU.md).

## Etapy (każdy kończy się buildem i decyzją użytkownika)
E−1 koncepcja · E0 próba wody (pudełko z redanem) · E1 szkielet z siecią na szarym wnętrzu · E2 lot i woda ·
E3 misja pionowa (patrol) · E4 atak · E5 ratownictwo · E6 kampania i wygląd.
