# Ręce załogi przy przełącznikach

Gdy gracz albo bot rusza elementem kabiny, jego postać sięga do tego elementu, naciska go albo chwyta i wraca. Widzą to pozostali gracze.
Własnych rąk w widoku z oczu nie widać (gra nie rysuje własnego ciała); własną postać widać w widoku z zewnątrz.

- **Kto**: host zna sprawcę (`Siec.ReceHost`): gracz = nadawca zmiany, bot = `BotyZalogi.Ruchy` i `Systemy.RuchyMechanika`. Komunikat `Reka_` idzie tym samym kanałem co stan kabiny i przed nim. `Protokol` 9: host i klienci muszą mieć tę samą wersję.
- **Gdzie**: `Kokpit.MiejsceChwytu`: koniec dźwigni dłuższej niż 3,5 cm (chwyt całą dłonią), środek krótszej (palce).
- **Ruch**: `PostacSieganie.cs`. Bliższa ręka; ranna i trzymająca latarkę odpada. Kolejność: sama ręka; wysunięty bark i pochylony tułów; na końcu całe ciało (`Przesun`): biodra zjeżdżają z miejsca, tułów pochyla się głębiej, a do elementów wysoko z tyłu postać wstaje i obraca się razem z nogami. Siedzący zgina się w pasie i prawie nie cofa bioder, bo za plecami ma oparcie (wyjątek: bombardier na poduszce). Stopy zostają na podłodze (`NogaDoStopy`), a gdy jest za daleko, robią krok. Kilka szybkich ruchów czeka w kolejce (do 3).
- **Obraz elementu** (`KokpitChwyt.cs`): u patrzących przełącznik i jego dźwięk ruszają się, gdy dłoń dojdzie (0,24–0,5 s, w kolejce do 1,5 s). Stan kabiny działa od razu, a gracz klikający widzi swój przełącznik bez zwłoki.
- **Bot** patrzy na to, co przełącza. Klucz telegraficzny: dłoń radiooperatora leży na nim w czasie nadawania, także automatem.

- **Wolant** (`PostacModel.DlonNaObreczy`, od 2026-12-26): dłonie siedzących pilotów obejmują obręcz. Miejsce i pochylenie obręczy czyta się z węzła `PIV_WOLANT_*`, a ułożenie rury w dłoni i zgięcie palców jest dopasowane do siatki dłoni. Dłoń idzie z obręczą do ok. ±35°, dalej ślizga się po niej. Zgadnięte: chwyt 26° powyżej poziomu, zwrot dłoni.

## Przegląd

`--headless --solo --audyt-siegania=plik.tsv` (ok. 15 s): dla każdego stanowiska i elementu brakująca odległość palców siatki, przez które przechodzi oś ręki, i kolumna `tyl`: o ile metrów pośladki cofnęły się względem siedzenia prosto.
Zrzuty: `--siega=stanowisko:ELEMENT,…` (dłoń bota leży na elemencie). Próby sieci: `--log-rece`.

Stan 2026-12-24: wszystkie elementy przy fotelach w zasięgu (brakuje poniżej 2 cm). Drzwi WLAZ_53 (od 2026-12-26) otwiera się, stojąc przy nich.
Przenikanie: szuflada i kompas nawigatora (ręka przechodzi przez blat), kilka dalekich elementów pulpitu pilotów i panelu mechanika. Ręka i ciało omijają przeszkody tylko łukiem, bez wykrywania kolizji.

## Zgadnięte

Czasy ruchu (+0,7 s na każdy metr przesunięcia bioder), łuk, granice pochylenia (fotel 34–46°, przy przesuniętych biodrach do 1,7 raza więcej; wieżyczka 12°, na stojąco 58°), wysunięcie barku 24°,
przesunięcie bioder (fotel do 36 cm, na stojąco 40 cm, przy wstawaniu 75 cm, wieżyczka 10 cm, w stronę oparcia 6 cm), udział miednicy w pochyleniu 35%, obrót ciała (z fotela do 74°, po wstaniu do 132°), długość dłoni do palców 16,5 cm i do chwytu 9,5 cm.
