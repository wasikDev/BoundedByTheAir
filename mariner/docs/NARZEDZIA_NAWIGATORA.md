# Narzędzia nawigatora

Klawisz **M** przy stole nawigatora (siedząc albo stojąc obok) otwiera arkusz. Kod: `src/Gra/MapaNawigatora.cs` (stan i rysunek),
`src/Sim/Nawigowanie.cs` (rachunki i podpowiedzi), `src/Sim/WiatrDnia.cs` (wiatr w ciągu dnia i kartka). Przebudowa 2026-12-26.

Prawdziwej pozycji samolotu na arkuszu nie ma. Trójkąt **ZL** to pozycja zliczona z kompasu, prędkości rzeczywistej i wiatru, jaki zna nawigator.
Po zakończeniu misji arkusz pokazuje na zielono prawdziwy ślad i okręt.

- **TERAZ** (pasek u góry, ten sam tekst w wierszu TY): jedna następna czynność, a przycisk, którym się ją robi, pulsuje na żółto.
- **CEL I KURS**: cel SEKTOR / OKRĘT / BAZA / TRASA (zmienia się sam z etapem misji), kurs z poprawką na wiatr, odległość i czas.
  **PODAJ KURS PILOTOM** wysyła meldunek do załogi, piloci widzą w wierszu TY, o ile skręcić, a 2. pilot-bot przy sterach skręca sam.
- **TRASA SZUKANIA W SEKTORZE**: rosnący kwadrat od środka sektora; punkt zalicza się z 2 km, wtedy trzeba podać następny kurs.
- **POZYCJA**: radar (człowiek klawiszem B, bot na prośbę z arkusza) podaje okręt, a gdy go nie ma, najbliższy znany punkt: bazę albo atol
  (w BEACON radiolatarnię bazy do 100 Mm). Radio: namiar na BZ daje linię przez bazę, dwa namiary z różnych kierunków dają punkt.
  Pozycja czeka na mapie jako żółte kółko, dopóki nawigator jej nie przyjmie. Narzędzie POZYCJA (albo Shift + klik) stawia ją ręcznie.
- **WIATR**: z kartki, dopóki nie ma pomiaru. **ZMIERZ WIATR** liczy go ze znosu i prędkości nad wodą; działa, gdy widać wodę (do ok. 3500 m)
  i samolot od 4 s leci bez zakrętu. Pomiar ważny godzinę.
- Narzędzia kliknięcia: TRASA, LINIJKA, POZYCJA, PRZESUŃ; gumki i widok. Dawne skróty działają (prawy przycisk = linijka, środkowy = przesuwanie,
  kółko, Backspace, Delete, Spacja, B, L).

## Kartka z wiatrem

Wiatr zmienia się w ciągu doby (skręt do ok. ±26°, prędkość do ok. ±32 %, z ziarna pogody i zegara). Kartka leży na stole, jest na arkuszu
i na podkładce pilotów (kropka): godzina, skąd wieje, węzły przy wodzie, na 1500 i 5000 ft. Na odprawie jest sprzed 3 godzin. Im dalej od wydania,
tym większy błąd (3° na początku, do 25°), a frontu, który przyszedł później, kartka nie zna. Nową daje baza: depesza
**WEATHER REPORT REQUEST** i jej odpowiedź, albo przycisk POPROŚ RADIO O NOWĄ KARTKĘ (radio-bot robi to sam, ok. 1,5 min).

Zgadnięte: wielkość zmian wiatru i błędy kartki, ważność pomiaru (60 min, przypomnienie po 20) i pozycji (25 min), poprawka kursu od 5°, 2 km na punkt trasy.

Zrzuty: `--stanowisko=navigator --mapa` (albo `--mapa=demo`); w `--ujecia` `MAPA:1` otwiera arkusz, `KURS:110` podaje pilotom kurs.
