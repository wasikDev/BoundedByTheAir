# Wygląd filmowy i efekty kamery

Moduł `nodes/visual/` nadaje grze poważniejszy, mniej „bajkowy” wygląd.
Dokłada się do sceny jedną linią (`CinematicLook.attach` w `flight_test.gd`)
i nie zmienia innych modułów. Wszystko da się wyłączyć albo osłabić w panelu
**F10** (zapis w `user://grafika.cfg`).

## Co robi

| Ustawienie (F10) | Działanie |
| --- | --- |
| Wygląd filmowy (całość) | wyłączony = środowisko i światło sprzed zmian (porównanie A/B) |
| Stonowana paleta | tonemapping AgX, nasycenie 0,86, kontrast 1,16, w obróbce chłodne cienie i ciepłe światła, lekko uniesiona czerń jak na taśmie z epoki |
| Mgła i perspektywa powietrzna | gęstość zależna od wysokości (przy ziemi gęsto, na 7–8 km rzadziej), kolor mgły = horyzont, niebo wyżej ciemnieje |
| Cienie kontaktowe (SSAO) | przyciemnienie zakamarków, wręg i styków w kadłubie |
| Adaptacja oka | automatyczna ekspozycja w wąskim zakresie: wnętrze zostaje mroczne, po spojrzeniu w okno obraz lekko ciemnieje. Uogólnienie propozycji z paczki „Próba wizualna R83” (tam: przyciemnianie o 0,85 EV przy patrzeniu w okno burtowe) na wszystkie stanowiska. |
| Brud, olej i zużycie | drugie przejście (`grime.gdshader`, `next_pass`) na nieprzezroczystych materiałach samolotu: plamy, zacieki w dół, kurz na poziomych powierzchniach. Pomija szkło, efekty i materiały z wycięciami (`discard`, np. poszycie z otworem komory). |
| Drgania kamery | silniki (siła wg obrotów i gazu), turbulencja i manewry (szybkie zmiany przeciążenia), wstrząsy od wybuchów (`FxWorld.shake`) z chwilowym odbarwieniem obrazu |
| Bezwładność głowy | oko na sprężynie: przy 2 g opada, przy ujemnym przeciążeniu unosi się (do 5 cm) |
| Winieta, ziarno, aberracja | jak obiektyw / gogle; ziarno 24 kl./s, najmocniejsze w półcieniach |
| Rozmycie ruchu | przy szybkim obrocie głowy lub samolotu (kierunkowe, z obrotu kamery) |
| Szron | na brzegach i w rogach widoku od −15°C, pełny przy −40°C (wysokość bojowa), tylko we wnętrzu |
| Filtr kroniki | domyślnie wyłączony: czerń-biel w ciepłym tonie, migotanie, rysy, kurz |

Kamera: `CinematicLook` ma `process_priority = 100`, więc nakłada drgania już
po `PlayerCrewController` (który co klatkę ustawia kamerę od nowa, bez kumulacji).
Obróbka obrazu to `CanvasLayer` z warstwą 0, pod interfejsem (napisy i celownik
zostają ostre). W widoku z zewnątrz drgania i szron są wyłączone, winieta słabsza.

## Zrzuty

`tools/capture_look.gd` (7 km, lot zamrożony, te same kadry):

    VK_ICD_FILENAMES=/opt/lavapipe/lvp_icd.json xvfb-run -s "-screen 0 1280x720x24" \
      godot --path . --fixed-fps 60 -s res://tools/capture_look.gd -- off   # przed
    ... -s res://tools/capture_look.gd                                       # po

Pliki w `reports/screens/look/*_off.png` i `*_on.png`.

## Do zrobienia

- Brud na poszyciu kadłuba (`fuselage_skin.gdshader` ma `discard`, więc jest pomijane):
  najlepiej dopisać wzór brudu w samym shaderze poszycia.
- Szron i zaparowanie na samych szybach (materiały szkła kokpitu i nosa), zamiast tylko
  na brzegach widoku.
- Teren testowy (siatka z wieżami) psuje wrażenie z wysokości; mapa misji z teksturą
  terenu dałaby najwięcej.

## Klimat sceny R88 („Pochmurny poranek”)

Na wzór `Stanowisko.blend` z paczki R88 (parametry: `screens/r88/R88_parametry_wygladu.md` w plikach projektu):
niskie (20,6°), ciepłe słońce (1.0, 0.87, 0.71 liniowo) z miękkimi cieniami (8°), niebo fizyczne
(`PhysicalSkyMaterial`, ciepły horyzont, przyciemnione), poranna mgła przy ziemi zanikająca z wysokością,
AgX +0,29 EV, cienie w stronę szarozielonej, światła brzoskwiniowe. Dwa nowe przełączniki w F10:
„Matowe, wyblakłe farby” (nasycenie ×0,68, szorstkość ≥ 0,55) i „Światło odbite w kabinie”
(chłodne od przodu i ciepłe od tyłu, przy oczach, bez cieni).

Zostaje: tablica i pulpit w modelu kokpitu są prawie czarne, a w R88 szaroniebieskie, i to jest
dziś największa różnica we wnętrzu. Zrzuty do porównania: `capture_look.gd -- r88 [off]`.
