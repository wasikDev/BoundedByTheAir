# Wnętrze tyłu samolotu, łóżka i kuchnia (2026-12-22)

## Dwa łóżka i zbiornik 225 gal (2026-12-29)

Osiem koi to układ PBM-3C. Instrukcja PBM-3D (AN 01-35EE-1, s. 2 i rys. 23) daje dwa pojedyncze łóżka w przednim pomieszczeniu
i dodatkowy zbiornik paliwa 225 gal w tylnym, dlatego koje zniknęły z modelu, z przeszkód i ze `szkielet_tylu.py`.

| Co | Gdzie |
|---|---|
| Model (GPT) | `assets/stanowiska/LOZKA.glb`: `LOZKA_BAZA`, `LOZKA_DETAL`, `KOC_L`, `KOC_P`, `ZBIORNIK_225` |
| Usunięcie koi z `PBM3D_gra.glb`, przeszkody w `PBM3D_geometria.json` | `tools/models/lozka_gpt.py` |
| Branie koca (R) tylko przy łóżkach, s 8,69 | `Gra/Zimno.cs` |

**Zgadnięte:** wymiary łóżek i pościeli, kształt i miejsce zbiornika (rysunek jest schematem; objętość bryły pasuje do 225 gal),
osprzęt zbiornika i przebieg rur. Zbiornik to sam wygląd: nie ma w nim paliwa, nie cieknie i nie pali się.

**Zostało na upiększanie:** odpowietrzenie zbiornika kończy się w kabinie zamiast na burcie, rura celownika idzie pod krawędzią
prawego łóżka, kabel interkomu wisi pętlą.

## Tunel do wieżyczki ogonowej (2026-12-29)

Rys. 23 instrukcji PBM-3D pokazuje w grodzi 33 wysoki otwór z progiem wysoko nad podłogą i skrzynkowy stopień przed nim,
a arkusz PBM-3C prosty pomost do wieżyczki. Wcześniej były niskie drzwi przy podłodze i pomost po dnie kadłuba.

| Co | Gdzie |
|---|---|
| Model (GPT) | `assets/stanowiska/TUNEL.glb`: `GRODZ_33`, `DRZWI_33`, `STOPIEN_33`, `POMOST`, `KLAPA_TUNEL`, `AMUNICJA`, `BOJE`, `KAMERA`, `SPADOCHRONY`, `WYPOSAZENIE`, `TUNEL_DETAL` |
| Usunięcie starych brył, podłogi, drzwi i przeszkody w `PBM3D_geometria.json` | `tools/models/tunel_gpt.py` |
| Próg 1,93 m, otwór 0,55 × 1,45 m, stopień 1,49 m, pomost 1,93 → 4,07 m | tamże |

Drzwi są zawsze otwarte, klapa zamknięta, spadochrony, kamera i amunicja to sam wygląd.

**Zgadnięte:** dokładne wymiary, miejsce klapy w naszym kadłubie, strona stojaka kamery, wygląd boi, kamery i skrzynek, uchwyty,
konstrukcja pod pomostem. Klapy w usterzeniu nie ma, bo źródła nie pokazują jej miejsca.

## Szkielet, tunel, karabiny (2026-12-22)

Tylko wygląd: bez zmian w fizyce, danych sieciowych i miejscach, po których się chodzi.

| Co | Gdzie |
|---|---|
| Wręgi, podłużnice, nity, rurki i kable | `assets/stanowiska/SZKIELET_TYL.glb` ← `tools/models/szkielet_tylu.py` |
| Karabiny AN-M2 .50 (burty, grzbiet, ogon) | `assets/stanowiska/KM_M2.glb` ← `tools/models/km_m2.py` |
| Jeden kolor wykładziny, podmiana karabinów, ramki okienek | `KokpitMechanik.UjednolicWnetrze`, `SamolotWizual` |
| Usunięta półka w powietrzu | `shadery/samolot.gdshader` |

Skrypty wymagają tylko numpy. Szkielet mierzy poszycie i wykładzinę z siatek gry, więc po zmianie kadłuba wystarczy
uruchomić go ponownie; na końcu sprawdza, czy nic nie wystaje na zewnątrz (dopuszczalnie ok. 1 mm).

Źródła: AN 01-35ED-1 rys. 2, 63 i 64 oraz rozdz. V par. 5 (taśmy wieżyczki ogonowej), przekrój prasowy PBM.

**Wartości zgadnięte:** rozstaw wręg 0,40–0,50 m, przekroje blach, liczba podłużnic, przebieg rurek i kabli, drobne wymiary
karabinów, kształt skrzynki amunicji, odcień zieleni (#687552), wyposażenie kuchni (od 2026-12-26 osobny model, [KUCHNIA.md](KUCHNIA.md)), kolor i grubość ramek okienek.

**Zostało:** karabiny wieżyczki dziobowej (stary model), duża skrzynka amunicji pod sufitem z rys. 64 i płyta pancerna przy włazie.

## Poprawki po uwagach z 2026-12-22 (gaśnice, drabinka, tablica pilotów, strzelcy)

| Co | Źródło i miejsce |
|---|---|
| Drabinka 85 | SAD s. 85: „wing access ladder” do otworu 27; AN: włazy są w spodniej blasze skrzydła. Na rzucie w przejściu między łóżkami jej nie ma, więc stoi złożona na grodzi przedniego dźwigara. Miejsce zgadnięte |
| Stopień w suficie kuchni | SAD s. 85: podest pilotów jest wyżej niż pokład lotniczy i z kuchni widać ten uskok. Zostaje; 30 cm z odczytu rysunku |
| Gaśnice | AN: bombardier, mechanik, przejście (5 lb), tył przed wieżyczką grzbietową. Każda na ścianie, dokładne punkty zgadnięte |
| Rama iluminatora H02 (lewa) | w `PBM3D_gra.glb` stoi na osi kadłuba; przesuwa ją `samolot.gdshader` (`rama_h02`). Do poprawy w modelu |
| Gródź za tablicą pilotów | `KokpitAwarie.PrzedzialyDrobne`, obrys z poszycia na st. 2,435. Kształt zgadnięty |
| Siedzisko grzbietowe | `SamolotWizual.SiedziskoGrzbietowe`, wymiary dobrane do postaci |
| Sufit tunelu ogonowego | `tools/models/polszer_ogon.py`; po zmianie kadłuba uruchomić ponownie |
