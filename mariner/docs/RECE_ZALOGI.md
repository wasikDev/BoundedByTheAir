# Ręce załogi przy przełącznikach

Gdy gracz albo bot rusza elementem kabiny, jego postać sięga do tego elementu, naciska go albo chwyta i wraca. Widzą to pozostali gracze.
Własnych rąk w widoku z oczu nie widać (gra nie rysuje własnego ciała); własną postać widać w widoku z zewnątrz.

- **Kto**: host zna sprawcę (`Siec.ReceHost`): gracz = nadawca zmiany, bot = `BotyZalogi.Ruchy` i `Systemy.RuchyMechanika`. Komunikat `Reka_` idzie tym samym kanałem co stan kabiny i przed nim. `Protokol` 7: host i klienci muszą mieć tę samą wersję.
- **Gdzie**: `Kokpit.MiejsceChwytu`: koniec dźwigni dłuższej niż 3,5 cm (chwyt całą dłonią), środek krótszej (palce).
- **Ruch**: `PostacSieganie.cs`. Bliższa ręka; ranna i trzymająca latarkę odpada. Kolejność: sama ręka, potem wysunięty bark i pochylony tułów. Kilka szybkich ruchów czeka w kolejce (do 3).
- **Obraz elementu** (`KokpitChwyt.cs`): u patrzących przełącznik i jego dźwięk ruszają się, gdy dłoń dojdzie (0,24–0,5 s, w kolejce do 1,5 s). Stan kabiny działa od razu, a gracz klikający widzi swój przełącznik bez zwłoki.
- **Bot** patrzy na to, co przełącza. Klucz telegraficzny: dłoń radiooperatora leży na nim w czasie nadawania, także automatem.

## Przegląd

`--headless --solo --audyt-siegania=plik.tsv` (ok. 15 s): dla każdego stanowiska i elementu brakująca odległość palców i siatki, przez które przechodzi oś ręki.
Zrzuty: `--siega=stanowisko:ELEMENT,…` (dłoń bota leży na elemencie). Próby sieci: `--log-rece`.

Znane braki (2026-12-24): piloci nie dosięgają do najdalszych elementów pulpitu po drugiej stronie (do 16 cm), bombardier do kilku (do 17 cm) i do skrzynki przyłączeniowej wcale;
szuflada i kompas nawigatora: ręka przechodzi przez blat. Ręka omija przeszkody tylko łukiem, bez wykrywania kolizji.

## Zgadnięte

Czasy ruchu, łuk, granice pochylenia (fotel 34–46°, wieżyczka 12°, na stojąco 58°), wysunięcie barku 24°, długość dłoni do palców 16,5 cm i do chwytu 9,5 cm.
