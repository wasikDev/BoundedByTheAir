# Audyt: tekstury, mocowanie broni, przyciski (2026-11-25)

Przegląd na gałęzi z PR #22 (stanowiska) i #24 (hydraulika S5).
Zrzuty: `tools/capture_audit.gd` -> `reports/screens/audit/` (kamera
swobodna: mocowania broni z boku i od spodu, przedziały, widok z zewnątrz).

## 1. Mocowanie broni

| Broń | Stan przed | Poprawka |
|---|---|---|
| Karabiny burtowe L/P | czop na wsporniku przy oknie (R75 `Nakladka/Osłona_przy_oknie`) | bez zmian |
| .30 radiooperatora | czop na poprzeczce włazu w dachu | bez zmian |
| Wieżyczka górna i kulowa | części modelu R75 obracane w całości | bez zmian |
| Karabin nosa | **wisiał w powietrzu** 0,55 m za pleksi (nic w promieniu 0,4 m), lufa przy odchyleniu przechodziła przez szybę | gniazdo kulowe w przedniej szybie (B-17F): czop = środek kuli na osi lufy w pleksi, komora zamka bez zmian |
| Karabin policzkowy | **wisiał w powietrzu** 0,15 m za oknem | gniazdo kulowe w lewym oknie nosa |
| Ogon (2 × .50) | czop 17 cm nad czymkolwiek | kołyska na poprzeczce między burtami (0,6 m) |

Kod: `FlexibleGun.MOUNT_PINTLE/SOCKET/CROSSBAR`, dane `InteriorData.gun_mounts`
(`tools/gen_m1_data.py`), test `test_every_flexible_gun_is_mounted`.

## 2. Przyciski, przełączniki i dźwignie

`tests/unit/sim/test_cockpit_controls_effect.gd` przestawia każdy element
kokpitu w scenariuszu, w którym działanie widać (na ziemi, w locie, przy
zimnych silnikach, z różnym paliwem w zbiornikach, z zatrzymanym silnikiem 2),
i sprawdza oczekiwany skutek. Wszystkie 69 elementów przechodzą:

| element | rodzaj | wiązanie | skutek (przykład) |
|---|---|---|---|
| GAZ 1 | dźwignia | `throttle/0` | e0:rpm 1540.13→2499.99, e0:blade_angle_deg 20.00→22.71 |
| TURBO 1 | dźwignia | `boost/0` | e0:map_inhg 33.45→27.07, e0:turbo_rpm 19056.13→15078.78 |
| OBR 1 | dźwignia | `prop_lever/0` | e0:rpm 1540.13→1200.14, e0:blade_angle_deg 20.00→29.45 |
| MIESZ 1 | dźwignia | `mixture/0` | e0:fuel_flow_kg_h 94.66→0.00 |
| GAZ 2 | dźwignia | `throttle/1` | e1:rpm 1540.13→2499.99, e1:blade_angle_deg 20.00→22.71 |
| TURBO 2 | dźwignia | `boost/1` | e1:map_inhg 33.45→27.08, e1:turbo_rpm 19056.13→15077.17 |
| OBR 2 | dźwignia | `prop_lever/1` | e1:rpm 1540.13→1200.14, e1:blade_angle_deg 20.00→29.45 |
| MIESZ 2 | dźwignia | `mixture/1` | e1:fuel_flow_kg_h 94.66→0.00 |
| GAZ 3 | dźwignia | `throttle/2` | e2:rpm 1540.13→2499.99, e2:blade_angle_deg 20.00→22.71 |
| TURBO 3 | dźwignia | `boost/2` | e2:map_inhg 33.45→27.07, e2:turbo_rpm 19056.12→15077.53 |
| OBR 3 | dźwignia | `prop_lever/2` | e2:rpm 1540.13→1200.14, e2:blade_angle_deg 20.00→29.45 |
| MIESZ 3 | dźwignia | `mixture/2` | e2:fuel_flow_kg_h 94.66→0.00 |
| GAZ 4 | dźwignia | `throttle/3` | e3:rpm 1540.13→2499.99, e3:blade_angle_deg 20.00→22.71 |
| TURBO 4 | dźwignia | `boost/3` | e3:map_inhg 33.45→27.07, e3:turbo_rpm 19056.11→15079.53 |
| OBR 4 | dźwignia | `prop_lever/3` | e3:rpm 1540.13→1200.14, e3:blade_angle_deg 20.00→29.45 |
| MIESZ 4 | dźwignia | `mixture/3` | e3:fuel_flow_kg_h 94.66→0.00 |
| ISKR 1 | przełącznik | `ignition/0` | e0:rpm 1540.13→1.32 |
| START 1 | przycisk | `starter/0` | e0:rpm 0.00→672.83 |
| OSŁ 1 | przełącznik | `cowl_flaps/0` | e0:cowl_position 1.00→0.00 |
| CHOR 1 | przełącznik | `feather/0` | e0:blade_angle_deg 31.37→82.39 |
| ISKR 2 | przełącznik | `ignition/1` | e1:rpm 1540.13→1.32 |
| START 2 | przycisk | `starter/1` | e1:rpm 0.00→672.83 |
| OSŁ 2 | przełącznik | `cowl_flaps/1` | e1:cowl_position 1.00→0.00 |
| CHOR 2 | przełącznik | `feather/1` | e1:blade_angle_deg 31.38→82.39 |
| ISKR 3 | przełącznik | `ignition/2` | e2:rpm 1540.13→1.32 |
| START 3 | przycisk | `starter/2` | e2:rpm 0.00→672.83 |
| OSŁ 3 | przełącznik | `cowl_flaps/2` | e2:cowl_position 1.00→0.00 |
| CHOR 3 | przełącznik | `feather/2` | e2:blade_angle_deg 31.39→82.39 |
| ISKR 4 | przełącznik | `ignition/3` | e3:rpm 1540.13→1.32 |
| START 4 | przycisk | `starter/3` | e3:rpm 0.00→672.83 |
| OSŁ 4 | przełącznik | `cowl_flaps/3` | e3:cowl_position 1.00→0.00 |
| CHOR 4 | przełącznik | `feather/3` | e3:blade_angle_deg 31.39→82.39 |
| BOOST 1 | przełącznik | `fuel/booster_1` | l:booster_1 0.00→10.02 |
| ZAW. PAL 1 | przełącznik | `fuel/shutoff_1` | i:fuel_psi/0 16.13→-11.19 |
| PRĄDN 1 | przełącznik | `elec/gen_1` | src:gen_1 12.34→0.00 |
| BOOST 2 | przełącznik | `fuel/booster_2` | l:booster_2 0.00→10.02 |
| ZAW. PAL 2 | przełącznik | `fuel/shutoff_2` | i:fuel_psi/1 16.20→-11.19 |
| PRĄDN 2 | przełącznik | `elec/gen_2` | src:gen_2 18.59→0.00 |
| BOOST 3 | przełącznik | `fuel/booster_3` | l:booster_3 0.00→10.02 |
| ZAW. PAL 3 | przełącznik | `fuel/shutoff_3` | i:fuel_psi/2 16.20→-11.19 |
| PRĄDN 3 | przełącznik | `elec/gen_3` | src:gen_3 18.59→0.00 |
| BOOST 4 | przełącznik | `fuel/booster_4` | l:booster_4 0.00→10.02 |
| ZAW. PAL 4 | przełącznik | `fuel/shutoff_4` | i:fuel_psi/3 16.13→-11.19 |
| PRĄDN 4 | przełącznik | `elec/gen_4` | src:gen_4 12.34→0.00 |
| AKU L | przełącznik | `elec/battery_L` | src:battery_L -12.19→0.00 |
| AKU P | przełącznik | `elec/battery_R` | src:battery_R -12.19→0.00 |
| PRZETW. | przełącznik | `elec/inverter_main` | l:inverter_main 12.29→0.00 |
| ROZCIEŃCZ 1 | przełącznik | `oil/dilute_1` | dil0 0.00→0.90 |
| INTERC. 1 | przełącznik | `turbo/intercooler_1` | e0:intercooler_shutter 1.00→0.00 |
| ROZCIEŃCZ 2 | przełącznik | `oil/dilute_2` | dil1 0.00→0.90 |
| INTERC. 2 | przełącznik | `turbo/intercooler_2` | e1:intercooler_shutter 1.00→0.00 |
| ROZCIEŃCZ 3 | przełącznik | `oil/dilute_3` | dil2 0.00→0.90 |
| INTERC. 3 | przełącznik | `turbo/intercooler_3` | e2:intercooler_shutter 1.00→0.00 |
| ROZCIEŃCZ 4 | przełącznik | `oil/dilute_4` | dil3 0.00→0.90 |
| INTERC. 4 | przełącznik | `turbo/intercooler_4` | e3:intercooler_shutter 1.00→0.00 |
| POMPA HYD | przełącznik | `hyd/pump` | i:hyd_psi 798.26→659.34 |
| POMPA RĘCZ. | przycisk | `hyd/hand_pump` | i:hyd_psi 798.26→820.22 |
| PODCIŚN. 2/3 | przełącznik | `vac/select` | i:suction_inhg 0.00→4.27 |
| ODLADZ. | przełącznik | `deice/on` | i:deicer_psi -1.42→9.52 |
| PRZETW. ZAP. | przełącznik | `elec/inverter_spare` | l:inverter_spare 0.00→12.29 |
| GRZ. PITOTA | przełącznik | `elec/pitot_heat` | l:pitot_heat 0.00→7.96 |
| OŚW. TABLICY | przełącznik | `elec/panel_lights` | l:instrument_lights 2.17→0.00 |
| REFLEKTORY | przełącznik | `elec/landing_lights` | l:landing_lights 0.00→43.10 |
| ZBIORNIK | pokrętło | `fuel/gauge_select` | i:fuel_qty_gal 423.12→169.96 |
| PODWOZIE | przełącznik | `gear_down` | gear 1.00→0.56 |
| KLAPY | kołyska | `flaps` | flaps 0.00→0.84 |
| POSTOJ. | przełącznik | `parking_brake` | pos_z -26.71→-0.34 |
| KÓŁKO | przełącznik | `tailwheel_lock` | yaw 3.11→-0.44 |
| TRYM SW | pokrętło | `elevator_trim` | pitch -0.26→0.32 |

Znalezione i poprawione:

- **Obwody bez przełącznika** (były w instalacji, nie dało się ich włączyć):
  przetwornica zapasowa, grzanie rurki Pitota (oblodzenie Pitota było już
  w `Avionics`), oświetlenie tablicy, reflektory lądowania. Przełączniki
  są na panelach bocznych (niżej); oświetlenie tablicy zapala
  `PanelLight`, reflektory `LandingLightL/R` pod skrzydłami.
- **Panele boczne przy burtach** (zgłoszenie: rozjechane, niefunkcjonalne).
  Fotele modelu są przesunięte do przodu (`SEAT_SHIFT`), więc oparcie
  zasłaniało tylną część płyty z tarczą CARB AIR, a skrzynka interkomu
  i regulator tlenu wisiały za oparciem. Płyta jedzie do przodu
  (`CockpitModel.SIDE_PANEL_SHIFT`, 0.195 m), martwe przełączniki,
  bezpieczniki i dźwignie modelu są schowane, a w ich miejscu dwa rzędy
  działających przełączników: pilot BOOST 1–4, PRĄDN 1–4, GRZ. PITOTA,
  REFLEKTORY, KOMBINEZON (`suit/pilot`); drugi pilot PRZETW., PRZETW. ZAP.,
  RADIO (`radio/command`), OŚW. TABLICY, KOMBINEZON (`suit/copilot`).
  Interkom i regulator tlenu na płycie przed panelem. Linię wzroku
  i celownik z obu foteli sprawdza `tests/scene/test_cockpit_side_panels.gd`,
  zrzuty: `tools/capture_cockpit.gd`.
- Przełącznik oświetlenia tablicy pokazywał 0 przy włączonym obwodzie
  (brak wpisu w `control_defaults`).
- **Stanowiska bez prądu**: drzwi komory bombowej, napęd wieżyczek
  i radiostacja WE działały bez instalacji 24 V. Teraz drzwi i wieżyczki
  jeżdżą z prędkością silnika odbiornika (`elec/bomb_door_motor`,
  `elec/top_turret`, `elec/ball_turret`; napęd wieżyczki włącza strzelec
  na stanowisku), radiostacja milknie bez napięcia szyny `elec/radio`
  (`tests/scene/test_station_power.gd`).

Zostaje (nie podpięte, do decyzji albo zdjęć):

- **Rekwizyty modelu bez funkcji**: przełączniki narysowane w modelu
  kokpitu (lewy dolny róg tablicy, panel „ENGINE FIRE / EMERGENCY” po
  prawej, czerwone przyciski pod tablicą) i tablica „ELECTRICAL EQUIPMENT”
  nawigatora (CABIN, PANEL, LIGHT, AUX, FAN, POWER, SPARE). To bryły
  modelu, nie elementy z danych; podpięcie wymaga ustalenia z AN 01-20EF-1,
  co który z nich robi.
- **Odbiorniki bez elementu**: APU („putt-putt”, `elec/apu`: brak modelu
  silnika APU), przelewanie paliwa (`fuel/transfer_pump`, `fuel/xfer_*`,
  `fuel/tokyo_*`: panel mechanika jest roboczy, czeka na zdjęcia),
  kombinezony grzewcze `suit/*` poza pilotami (reostaty przy stanowiskach),
  radiokompas (`radio/compass`), przełączniki
  odladzaczy ogona/skrzydeł osobno (`deice/boot_*`; teraz jeden ODLADZ.).
- Ammetry prądnic: czujniki `amps/gen_*` są w instalacji, tablica nie ma
  ich tarcz.

## 3. Tekstury i materiały

| Miejsce | Stan przed | Poprawka |
|---|---|---|
| Zewnątrz (kadłub, skrzydła, usterzenie) | goły metal (srebrny, metaliczny) — tak wyglądały B-17G od 1944, nie F | malowanie B-17F: Olive Drab 41 z góry i z boków, Neutral Gray 43 od spodu, falista granica, wyblaknięcie, łaty, styki blach, brud (`nodes/aircraft/b17f_paint.gdshaderinc`, bez UV) |
| Śmigła | jak kadłub | czarne łopaty z żółtymi końcówkami |
| Radiostacje (obudowy) | jasnoszare od tyłu i z boku (kolor sRGB brany jako liniowy) | czarne jak na zdjęciach, przeliczenie sRGB jak w `FuselageModel` |
| Poszycie od środka | płaska zieleń | nierówna farba podkładowa, brudniej przy podłodze |
| Kokpit, komora bombowa, nos | tekstury z modeli użytkownika | bez zmian (dobre) |

Zostaje: model zewnętrzny AI ma szczeliny w skrzydłach (jasne i ciemne
paski przy płatach) i jest bez UV; insygnia i numery wymagają UV albo
kalkomanii (`HullDamage` ma już mechanizm kalkomanii).

## 4. Ponowny audyt po podniesieniu kabiny (2026-12-01)

Na main po #59 (kabina +0,30 m, fotele +0,15 m) wszystkie elementy z danych
kokpitu nadal sterują symulacją (`test_cockpit_controls_effect`), ale część
była zasłonięta albo martwa. Co zmienione:

- **Panele boczne kokpitu**: dolny rząd (GRZ. PITOTA, REFLEKTORY,
  KOMBINEZON) chował się w konsoli, a podkładki pomocy pilotów zasłaniały
  PRĄDN 2–4 i PRZETW. Rzędy podniesione (`SIDE_ROW_Y` 0,38 / 0,29 w
  `tools/gen_cockpit.py`), podkładki pilota i drugiego pilota za oparciami
  foteli (`HelpBoard.OFFSETS`). `test_cockpit_side_panels` znowu przechodzi.
- **Radio** (wcześniej 12 martwych elementów):
  - sprzężenie anteny TU-5..TU-8 (`RadioSet.coupling_factor`): najlepsze
    położenie rośnie z częstotliwością zespołu, każde obok osłabia prąd anteny;
  - odbiornik słychać (stacje `RadioSet.RX_STATIONS`, `rx_audio`): głośność,
    BFO (telegrafia słyszalna tylko z BFO, ton zależy od odstrojenia), AVC
    (wyrównuje poziom, ścisza szum); synteza tonu i fonii w `FoleyAudio`;
  - pulpit: INTERKOM (`radio/interphone`, bez niego milknie interkom całej
    załogi, `AircraftNode.intercom_level`), głośność interkomu, COMPASS
    (`radio/compass`: bez prądu wskazówka radiokompasu stoi), IFF
    (`radio/iff`, nowy odbiornik SCR-535 80 W), COMMAND (`radio/command_tx`,
    nadajniki dowódcze 200 W, tylko z RADIO w kokpicie).
- **Regulatory tlenu i kombinezony** (były tylko w instalacji): skrzynki
  `StationPanels` na ścianach przy 10 stanowiskach (AUTO-MIX, AWARYJNY,
  KOMBINEZON; piloci mają kombinezony na panelach bocznych). Miejsca
  dobrane sondą (promień do ściany, bez kolizji, lico widoczne z oczu
  siedzącego), zrzuty `tools/capture_station_panels.gd`. Gracz oddycha wg
  dźwigni swojego stanowiska (`PlayerEquipment`).
- **Odladzacze**: przełączniki grup ODL. L SKRZ., ODL. P SKRZ., ODL. OGON
  (`deice/group_*`); rozdzielacz (`UtilityCoupling`) pomija wyłączone grupy.

Testy: `tests/scene/test_station_panels.gd`, nowe przypadki w
`tests/unit/sim/test_radio_set.gd`, grupy odladzaczy w
`test_cockpit_controls_effect` (108 elementów).

Zostaje: celownik Norden (rekwizyt, osobna funkcja), gałki panelu
radiowego pod sufitem kokpitu R96 (model bez części ruchomych) i tablica
ELECTRICAL EQUIPMENT nawigatora.

## 5. Pulpit radiowy pilotów i tablica nawigatora (2026-12-01)

- **Pulpit pod sufitem kokpitu R96** (`Sufit`, węzły `<NAZWA>_Ruchomy`, to
  pokrętła, nie dźwignie): elementy kokpitu z `tools/gen_cockpit.py`
  (`adf_*`, `cmd_*`, ruch "knob" w `CockpitR94.CONTROL_NODES`), obliczenia
  w `sim/radio/pilot_radio.gd`:
  - radiokompas: CONTROL (WYŁ / KOMP / ANT / RAMA; WYŁ odcina odbiornik
    `radio/compass`, wskazówka nadąża za radiolatarnią tylko w KOMP), BAND
    (radiolatarnia 330 kc tylko w zakresie 200–410 kc), AUDIO (znak
    radiolatarni w słuchawkach pilotów), wskaźnik TUNER i miernik sygnału LOOP;
  - odbiorniki dowódcze: TUNING 1–3 z tarczami RADIO 1–3 (190–550 kc,
    3–6 Mc, 6–9,1 Mc; domyślnie na stacjach z `RadioSet.RX_STATIONS`),
    RECEIVER, VOLUME, CW (dudnienia do telegrafii), MCW (fonia i znak
    radiolatarni), TEL. (słuchawki pilotów); wymagają RADIO na panelu bocznym.
- **Tablica ELECTRICAL EQUIPMENT nawigatora** (nadruk na płycie
  `R35_Nose_23_Side_Panel_-1__panel_left`): przełączniki w miejscach gniazd
  z tekstury (`StationPanels.add_nav_electrical`, punkt z UV). POWER zasila
  tablicę, CABIN lampa kabiny nosa, PANEL podświetlenie (DIM przyciemnia),
  LIGHT lampka stołu, RADIO powtarzacz radiokompasu (`nav_adf_rel_deg`).
  AUX, FAN i SPARE przełączają się, ale nie mają odbiorników.

Testy: `tests/unit/sim/test_pilot_radio.gd`,
`test_navigator_electrical_panel_switches_lights` w `test_station_panels`.
