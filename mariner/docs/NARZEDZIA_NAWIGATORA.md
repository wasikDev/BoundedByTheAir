# Narzędzia nawigatora (pre-alfa)

Klawisz **M** przy stole nawigatora (siedząc albo stojąc obok) otwiera arkusz nawigacyjny. Kod: `src/Gra/MapaNawigatora.cs`.

- Siatka co 10 Mm (co 50 Mm przy małej skali), północ u góry, baza w punkcie 0, róża kierunków przy bazie.
- Sektor z rozkazu misji: czerwony okrąg (±15 km) i linia z bazy.
- **Trasa**: LPM dodaje punkt zwrotny; przy każdym odcinku kurs rzeczywisty i odległość w Mm. Backspace usuwa ostatni punkt, Delete czyści.
- **Linijka**: PPM przeciągnięty mierzy kurs i odległość (np. do wykreślenia namiaru i odległości z radaru).
- **Zliczenie drogi (ZL)**: liczone samo z kompasu i prędkości rzeczywistej, **bez wiatru**, więc z czasem odchodzi od prawdziwej pozycji.
- **Pozycja ustalona (fix)**: Shift + LPM. Nawigator ustawia ją sam z tego, co podadzą radar (BEACON: odległość i namiar
  radiolatarni bazy), radio (namiar ramą DZ) albo obserwacja. ZL liczy się dalej od fixu. W bazie (odprawa, na wodzie) fix jest automatyczny.
- **Dryfometr**: znos (° L/P) i prędkość nad wodą, gdy widać wodę (poniżej ok. 3500 m). Z tego nawigator liczy wiatr i poprawkę kursu.
- Prawdziwy samolot nie jest pokazany. Po zakończeniu misji arkusz pokazuje na zielono prawdziwy ślad i okręt (omówienie lotu).
- Kółko myszy zmienia skalę, środkowy przycisk przesuwa, Spacja centruje na ZL, B na bazie.

Arkusz jest lokalny (nie idzie przez sieć): kurs pilotom nawigator podaje głosem.
Zrzut: `--stanowisko=navigator --mapa` (albo `--mapa=demo` z przykładową trasą).
