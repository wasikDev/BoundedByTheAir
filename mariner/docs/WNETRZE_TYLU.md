# Wnętrze tyłu samolotu, koje i kuchnia (2026-12-22)

Tylko wygląd: bez zmian w fizyce, danych sieciowych i miejscach, po których się chodzi.

| Co | Gdzie |
|---|---|
| Wręgi, podłużnice, nity, rurki i kable; pomost i prowadnice amunicji w tunelu; pościel, naczynia | `assets/stanowiska/SZKIELET_TYL.glb` ← `tools/models/szkielet_tylu.py` |
| Karabiny AN-M2 .50 (burty, grzbiet, ogon) | `assets/stanowiska/KM_M2.glb` ← `tools/models/km_m2.py` |
| Jeden kolor wykładziny, podmiana karabinów, ramki okienek | `KokpitMechanik.UjednolicWnetrze`, `SamolotWizual` |
| Usunięte zastępcze klocki w tunelu i półka w powietrzu | `shadery/samolot.gdshader` |

Skrypty wymagają tylko numpy. Szkielet mierzy poszycie i wykładzinę z siatek gry, więc po zmianie kadłuba wystarczy
uruchomić go ponownie; na końcu sprawdza, czy nic nie wystaje na zewnątrz (dopuszczalnie ok. 1 mm).

Źródła: AN 01-35ED-1 rys. 2, 63 i 64 oraz rozdz. V par. 5 (taśmy wieżyczki ogonowej), przekrój prasowy PBM.

**Wartości zgadnięte:** rozstaw wręg 0,40–0,50 m, przekroje blach, liczba podłużnic, przebieg rurek i kabli, drobne wymiary
karabinów, kształt skrzynki amunicji, odcień zieleni (#687552), wymiary pomostu i prowadnic oraz ich wysokość w wąskiej
części tunelu, wyposażenie kuchni (od 2026-12-26 osobny model, [KUCHNIA.md](KUCHNIA.md)) i koi, kolor i grubość ramek okienek.

**Zostało:** karabiny wieżyczki dziobowej (stary model), duża skrzynka amunicji pod sufitem z rys. 64 i płyta pancerna przy
włazie, skrzynia kamery na początku tunelu bez faktury.

## Poprawki po uwagach z 2026-12-22 (gaśnice, drabinka, tablica pilotów, strzelcy)

| Co | Źródło i miejsce |
|---|---|
| Drabinka 85 | SAD s. 85: „wing access ladder” do otworu 27; AN: włazy są w spodniej blasze skrzydła. Na rzucie w przejściu między kojami jej nie ma, więc stoi złożona na grodzi przedniego dźwigara. Miejsce zgadnięte |
| Stopień w suficie kuchni | SAD s. 85: podest pilotów jest wyżej niż pokład lotniczy i z kuchni widać ten uskok. Zostaje; 30 cm z odczytu rysunku |
| Gaśnice | AN: bombardier, mechanik, przejście (5 lb), tył przed wieżyczką grzbietową. Każda na ścianie, dokładne punkty zgadnięte |
| Rama iluminatora H02 (lewa) | w `PBM3D_gra.glb` stoi na osi kadłuba; przesuwa ją `samolot.gdshader` (`rama_h02`). Do poprawy w modelu |
| Gródź za tablicą pilotów | `KokpitAwarie.PrzedzialyDrobne`, obrys z poszycia na st. 2,435. Kształt zgadnięty |
| Siedzisko grzbietowe | `SamolotWizual.SiedziskoGrzbietowe`, wymiary dobrane do postaci |
| Sufit tunelu ogonowego | `tools/models/polszer_ogon.py`; po zmianie kadłuba uruchomić ponownie |
