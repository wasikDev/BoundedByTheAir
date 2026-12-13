import sys; sys.path.insert(0, '/tmp/pod')
from gen_common import *

T = 'RADIOOPERATOR'
S = []
def add(tresc, klasa=''):
    S.append(strona(len(S) + 1, tresc, 'PODRĘCZNIK POKŁADOWY Nr 3', T, klasa))
def tab(rows, fs=None):
    st = f' style="font-size:{fs}"' if fs else ''
    return f'<table{st}>' + ''.join(f'<tr><td class="n">{n}</td><td>{t}</td></tr>' for n, t in rows) + '</table>'

okladka(add, 'No. 3 — RADIOMAN', 'PODRĘCZNIK POKŁADOWY RADIOOPERATORA', 'stanowisko radiooperatora',
        '/tmp/pod/r_okladka.png', 'Stanowisko radiooperatora: odbiorniki RAX, radionamiernik DZ, nadajnik GO-9')

add("""
<h1>Uwagi wstępne<small>do radiooperatora</small></h1>
<p>Radiooperator jest jedynym łącznikiem załogi z bazą. Słuchasz radiolatarni i radiostacji bazy, bierzesz namiar ramą na
radiolatarnię, a gdy radar znajdzie okręt — <b>nadajesz meldunek</b> i czekasz na potwierdzenie. Bez Twojego meldunku misja
patrolowa nie jest wykonana, choćby okręt stał tuż pod samolotem.</p>
<p>Na patrolu panuje cisza radiowa: nadajesz tylko meldunek. Słuchać możesz zawsze.</p>
<h2>Spis treści</h2>
<table>
<tr><td class="n">I</td><td>Obsługa stanowiska w grze</td><td style="text-align:right">3</td></tr>
<tr><td class="n">II</td><td>Opis stanowiska (rys. 1–3)</td><td style="text-align:right">4</td></tr>
<tr><td class="n">III</td><td>Zasilanie i stacje</td><td style="text-align:right">10</td></tr>
<tr><td class="n">IV</td><td>Procedury</td><td style="text-align:right">11</td></tr>
<tr><td class="n">V</td><td>Usterki · misja patrolowa</td><td style="text-align:right">13</td></tr>
<tr><td class="n">—</td><td>Alfabet Morse'a</td><td style="text-align:right">14</td></tr>
<tr><td class="n">—</td><td>Karta radiooperatora (do wycięcia)</td><td style="text-align:right">15</td></tr>
</table>
<div class="note"><b class="t">OZNACZENIA</b>Tabliczki na stanowisku radia nie mają numerów rysunku, dlatego numery w kółkach są numerami tego
podręcznika. Tabliczka nad kursorem w grze podaje nazwę urządzenia i stan, np. <i>„Odbiornik RAX 1,5–9 MHz — strojenie: 4235 kHz”</i>.
<span class="ina">Kursywą</span> — element jest, ale w tej wersji gry nic nie robi.</div>
<div class="note"><b class="t">ZAŁOŻENIA GRY</b>Instrukcja samolotu wymienia urządzenia, ale nie podaje nastaw. Częstotliwości odbiorników,
kanały nadajnika, stacje bazy i nastawy strojenia są ustalone na potrzeby gry.</div>
""")

add("""
<div class="sec">SEKCJA I</div><h1>Obsługa stanowiska w grze</h1>
<h2>Gdzie siedzisz</h2>
<p>Stanowisko radia jest na pokładzie lotniczym po prawej burcie, za pilotami. Siedzisz <b>bokiem do kierunku lotu, twarzą do burty</b>:
dziób masz po lewej ręce. Przed Tobą stół z trzema odbiornikami i radionamiernikiem, po prawej szafa nadajnika, pod sufitem bęben anteny wleczonej.</p>
<p><span class="key">F</span> przy fotelu — siadasz, drugi raz — wstajesz. Klikać możesz też na stojąco.</p>
<h2>Mysz</h2>
<table>
<tr><td><span class="key">LPM</span></td><td>przełącza / następna pozycja; <b>klucz telegraficzny nadaje, póki trzymasz</b></td></tr>
<tr><td><span class="key">PPM</span></td><td>poprzednia pozycja</td></tr>
<tr><td>LPM + przeciągnij</td><td>pokrętła strojenia, koło ramy, bęben anteny</td></tr>
<tr><td>kółko</td><td>przybliżenie widoku — przy skali i miernikach konieczne</td></tr>
<tr><td><span class="key">Alt</span></td><td>rozglądanie się w fotelu</td></tr>
</table>
<h2>Słuchawki</h2>
<p>Słychać je, gdy siedzisz w fotelu albo stoisz przy stole (do ok. 1 m). W słuchawkach jest szum, sygnał stacji (Morse, ok. 15 słów na minutę)
i ton własnego klucza. Głośność wyrównuje <span class="pl">AVC</span> odbiornika (<span class="pl">MAN</span>: wg siły sygnału).</p>
<h2>Komunikaty</h2>
<p>Gdy coś się stanie z nadajnikiem lub anteną, na dole ekranu pojawia się napis <i>„Radio: …”</i> — <b>tylko u Ciebie</b>, przy radiu.
Resztę załogi informujesz głosem (Discord). W prawym górnym rogu wiersz <span class="pl">MISJA</span> i pod nim
<span class="pl">TY</span> — co teraz należy do radiooperatora.</p>
<h2>Klawisze</h2>
<table>
<tr><td><span class="key">F</span></td><td>usiądź / wstań</td><td><span class="key">F1</span></td><td>pomoc</td></tr>
<tr><td><span class="key">F2</span></td><td>nowa misja (po końcu)</td><td><span class="key">F12</span></td><td>zgłoszenie błędu / notatka</td></tr>
</table>
<div class="note warn"><b class="t">UWAGA</b>Radio nie działa bez prądu. Wyłączniki zasilania są u <b>mechanika</b>: zasilanie radia
<span class="pl">28-16</span> i szyna 11 „nadajniki” <span class="pl">28-15</span>. Zanim zaczniesz — poproś o nie.</div>
""")

# --- rys 1 przegląd ---
G = [('G_ANT', [1824 * 1.0, 544 * 1.0])]
import json
zn1 = [('PIV_RAX_MEDIUM_TUNING', 'A', -190, 0), ('PIV_DZ_UNILATERAL', 'B', 0, -165), ('PIV_AUX_KNOB0', 'C', 0, -150),
       ('PIV_RL24_PTT', 'D', 150, 0), ('PIV_RADIO_KEY_26003A', 'E', 0, -115), ('PIV_GO9_SECTION_2_METER_0', 'F', 0, -150),
       ('G_ANT', 'G', 0, -110), ('PIV_RADIO_TRAILING_REEL', 'H', -150, 0), ('PIV_RADIO_CHAIR_SWIVEL', 'J', 0, 0)]
d2 = json.load(open('/tmp/pod/r_fig2.json')); d2['pts'].update({'X_H': [95, 120], 'X_M': [95, 600], 'X_L': [95, 1250]}); json.dump(d2, open('/tmp/pod/r_fig2.json', 'w'))
d = json.load(open('/tmp/pod/r_fig1.json')); d['pts']['G_ANT'] = [(1824 - 380) * 0.7, 544 * 0.7]; json.dump(d, open('/tmp/pod/r_fig1.json', 'w'))
f1 = figura('/tmp/pod/r_fig1.png', '/tmp/pod/r_fig1.json', zn1, 'Rys. 1 — Stanowisko radiooperatora (widok od przejścia)', r=26, fs=30)
add(f"""<div class="sec">SEKCJA II</div><h1>Opis stanowiska</h1>{f1}
""" + tab([
 ('A', 'Trzy odbiorniki <b>RAX</b>: na górze HIGH 7–27 MHz, w środku MEDIUM 1,5–9 MHz, na stole LOW 200–1500 kHz — rys. 2'),
 ('B', 'Radionamiernik <b>DZ</b> z ramą na dachu kadłuba — rys. 2'),
 ('C', '<span class="ina">Falomierz LM-7</span> · koło ramy <span class="pl">LOOP DRIVE</span> nad DZ — rys. 2a'),
 ('D', '<span class="ina">Skrzynka interkomu RL-24 (PRESS TO TALK)</span> — rozmowy idą przez Discord'),
 ('E', 'Klucz telegraficzny'),
 ('F', 'Nadajnik <b>GO-9</b>: sekcje 1 (lewa), 2 (środkowa), 3 (prawa) — rys. 3'),
 ('G', '<span class="ina">Skrzynka antenowa FIXED / TRAILING / RAX</span> — antenę wybiera się na nadajniku (rys. 3-11)'),
 ('H', 'Bęben anteny wleczonej <span class="pl">TRAILING ANT. REEL</span>'),
 ('J', 'Fotel radiooperatora'),
], fs='8pt'))

f2 = figura('/tmp/pod/r_fig2.png', '/tmp/pod/r_fig2.json', [
    ('PIV_RAX_MEDIUM_MODE0', '1', 0, 0), ('PIV_RAX_MEDIUM_MODE1', '2', 0, 0), ('PIV_RAX_MEDIUM_BAND', '3', 0, -40),
    ('PIV_RAX_MEDIUM_TUNING', '4', 0, 0), ('PIV_RAX_MEDIUM_GAIN', '5', 0, 0), ('PIV_RAX_MEDIUM_PHONES', '6', 0, 0),
    ('PIV_RAX_MEDIUM_RACK_OUTPUT', '7', 0, 20),
    ('PIV_DZ_SWITCH_2', '8', 0, 0), ('PIV_DZ_SELECTOR', '9', 40, 75), ('PIV_DZ_RANGE', '10', 0, 0), ('PIV_DZ_TUNE', '11', 0, 0),
    ('PIV_DZ_VOLUME', '12', 0, 0), ('PIV_DZ_SWITCH_0', '13', 0, 0), ('PIV_DZ_UNILATERAL', '14', 0, 0), ('PIV_DZ_SWITCH_1', '15', 0, 0),
    ('PIV_AUX_KNOB0', '17', 0, 0), ('PIV_LM7_CRYSTAL', '18', 0, 0), ('PIV_LM7_BAND', '19', 0, 0), ('PIV_LM7_CORRECTOR', '20', 0, 0),
    ('PIV_AUX_SWITCH0', '21', 0, 0), ('PIV_RADIO_KEY_26003A', '22', 0, 0), ('PIV_RL24_PTT', '23', 0, 0),
    ('X_H', 'H', 0, 0), ('X_M', 'M', 0, 0), ('X_L', 'L', 0, 0)], 'Rys. 2 — Odbiorniki RAX, radionamiernik DZ, falomierz LM-7 i klucz', r=26, fs=26)
add(f2 + """<p style="font-size:8pt">Odbiorniki <b>H</b>, <b>M</b>, <b>L</b> mają takie same gałki — numery 1–7 pokazano na środkowym.</p><div class="note"><b class="t">TABLICZKI</b>Odbiorniki RAX działają tak, jak mówią ich tabliczki (odbiorniki RAX-1 z instrukcji AN 01-35ED-1).
Duża tarcza w skrzynce <span class="pl">LM-7 FREQUENCY METER</span> to strojenie falomierza, nie rama.</div>""")

add("""<h2>Odbiorniki RAX (rys. 2, 1–7)</h2>
<table style="font-size:8pt">
<tr><th></th><th>Element</th><th>Pozycje</th></tr>
<tr><td class="n">1</td><td>Wyłącznik i rodzaj odbioru</td><td><span class="pl">MCW · OFF · CW</span> — MCW: stacje z tonem (radiolatarnia); <b>CW</b>: generator dudnień, słychać też telegrafię bez tonu (baza 4235)</td></tr>
<tr><td class="n">2</td><td>Regulacja wzmocnienia</td><td><span class="pl">AVC · MAN</span> — AVC wyrównuje głośność (zalecane), MAN: głośność wg siły sygnału</td></tr>
<tr><td class="n">3</td><td>Zakres <span class="pl">BAND CHANGE</span></td><td>4 albo 5 zakresów, tabela niżej</td></tr>
<tr><td class="n">4</td><td>Strojenie <span class="pl">TUNING</span></td><td>tabliczka pokazuje kHz</td></tr>
<tr><td class="n">5</td><td>Dostrojenie anteny <span class="pl">ANT. TRIM</span></td><td>po zmianie zakresu kręć na <b>najgłośniej</b>; rozstrojone = ok. 1/4 sygnału</td></tr>
<tr><td class="n">6</td><td class="ina">Gniazdo PHONES</td><td></td></tr>
<tr><td class="n">7</td><td>Wyjście <span class="pl">TEL A · OFF · TEL B</span></td><td>słyszysz tylko na <b>TEL B</b> (ustawione na starcie)</td></tr>
</table>
<table style="font-size:7.6pt">
<tr><th>Odbiornik</th><th>Zakresy (BAND CHANGE 1, 2, 3, 4, 5)</th></tr>
<tr><td>L — na stole</td><td>200–300 · 300–500 · 500–900 · 900–1500 kHz</td></tr>
<tr><td>M — środek</td><td>1,5–2,4 · 2,4–3,8 · 3,8–6,0 · 6,0–9,0 MHz</td></tr>
<tr><td>H — góra</td><td>7–10 · 10–13 · 13–17,5 · 17,5–22,5 · 22,5–27 MHz</td></tr>
</table>
<p style="font-size:8pt">Pasmo jest wąskie: kręć powoli, z kółkiem myszy, i patrz na tabliczkę. Telegrafię bez tonu (CW) słychać tylko z przełącznikiem 1 na <span class="pl">CW</span>.</p>
<h2>Radionamiernik DZ (rys. 2, 8–15)</h2>
<table style="font-size:8pt">
<tr><td class="n">8</td><td>Zasilanie <span class="pl">POWER</span></td><td><span class="pl">OFF / ON</span></td></tr>
<tr><td class="n">9</td><td>Tryb <span class="pl">SELECTOR</span></td><td><span class="pl">ANT</span> zwykły odbiór · <span class="pl">LOOP</span> namiar ramą</td></tr>
<tr><td class="n">10</td><td>Zakres <span class="pl">FREQUENCY RANGE</span></td><td>200–400 · 400–800 · 800–1600 kHz</td></tr>
<tr><td class="n">11</td><td>Strojenie <span class="pl">TUNING</span></td><td>tabliczka pokazuje kHz; pasmo ok. 1,2 kHz</td></tr>
<tr><td class="n">12</td><td>Głośność <span class="pl">VOLUME</span></td><td>0–100 %</td></tr>
<tr><td class="n">13</td><td>Generator dudnień <span class="pl">CW</span></td><td>ON — słychać stacje telegraficzne bez tonu</td></tr>
<tr><td class="n">14</td><td>Antena pomocnicza <span class="pl">UNILATERAL</span></td><td>trzymaj LPM — rozstrzyga stronę namiaru</td></tr>
<tr><td class="n">15</td><td class="ina">AUDIO</td><td></td></tr>
</table>
""")

add("""<h2>Napęd ramy, falomierz, klucz (rys. 2, 2a, 16–23)</h2>
<div class="fig"><img src='""" + b64('/tmp/pod/r_fig2a.png') + """' style="width:62%;filter:url(#druk)"><div class="cap">Rys. 2a — Koło napędu ramy LOOP DRIVE nad radionamiernikiem (widok z fotela, rama 045°)</div></div>
<table style="font-size:8pt">
<tr><td class="n">16</td><td>Napęd ramy <span class="pl">LOOP DRIVE</span> — koło na wale pod sufitem nad DZ (rys. 2a). Wskazówka pokazuje na tarczy
kąt ramy od dziobu, w prawo (tarczę czytasz od spodu); tabliczka: <i>„rama 045° od dziobu”</i></td></tr>
<tr><td class="n">17–21</td><td class="ina">Falomierz LM-7: strojenie, CRYSTAL, BAND, CORRECTOR, POWER</td></tr>
<tr><td class="n">22</td><td>Klucz telegraficzny — nadaje, póki trzymasz LPM</td></tr>
<tr><td class="n">23</td><td class="ina">Interkom RL-24 PRESS TO TALK</td></tr>
</table>

""")

f3 = figura('/tmp/pod/r_fig3.png', '/tmp/pod/r_fig3.json', [
    ('PIV_GO9_SECTION_1_TOP_SWITCH', '1', 0, 55), ('PIV_GO9_SECTION_1_SELECTOR', '2', 0, 0), ('PIV_GO9_SECTION_1_TUNING', '3', 0, 0),
    ('PIV_GO9_SECTION_1_TOPMETER', '4', 100, 0), ('PIV_GO9_SECTION_1_LOWKNOB', '5', 0, 0), ('PIV_GO9_SECTION_1_MIDMETER', '6', 0, -105),
    ('PIV_GO9_SECTION_2_METER_0', '7', 0, 100), ('PIV_GO9_SECTION_2_METER_1', '8', 0, 100), ('PIV_GO9_SECTION_2_UPPER_SW_0', '9', 0, 55),
    ('PIV_GO9_SECTION_2_UPPER_SW_1', '10', 0, 55), ('PIV_GO9_SECTION_3_SELECTOR', '11', 0, 0), ('PIV_GO9_SECTION_3_TOPMETER', '12', 0, 100),
    ('PIV_GO9_SECTION_3_METER_0', '13', 125, 0), ('PIV_GO9_SECTION_3_METER_1', '14', 125, 0)],
    'Rys. 3 — Nadajnik GO-9: sekcja 1 (NT-52192), 2 (NT-20103), 3 (NT-52193)', r=30, fs=30)
add(f'<div style="width:118mm;margin:0 auto">{f3}</div>' + """
<p style="font-size:8pt">Mierniki: wskazówka w lewo = zero, w prawo = pełna skala. Przy zbliżeniu (kółko) łatwo odczytać ruch wskazówki.</p>""")

add("""<h2>Nadajnik GO-9 (rys. 3)</h2>
<table style="font-size:8pt">
<tr><td class="n">1</td><td>Zasilanie, żarzenie lamp <span class="pl">FILAMENT</span></td><td><span class="pl">OFF / ON</span> · ok. 30 s grzania</td></tr>
<tr><td class="n">2</td><td>Kanał <span class="pl">CHANNEL</span></td><td>1: 500 kHz (morska, ratunkowa) · <b>2: 4235 kHz (baza)</b> · 3: 6470 · 4: 8470 kHz</td></tr>
<tr><td class="n">3</td><td>Strojenie anteny <span class="pl">ANT. TUNING</span></td><td>na <b>największy</b> prąd anteny (4)</td></tr>
<tr><td class="n">4</td><td>Miernik prądu anteny</td><td>im wyżej, tym dalej Cię słychać</td></tr>
<tr><td class="n">5</td><td>Strojenie stopnia mocy <span class="pl">P.A. TUNING</span></td><td>na <b>spadek</b> prądu anody (7)</td></tr>
<tr><td class="n">6</td><td>Miernik prądu siatki</td><td>orientacyjnie</td></tr>
<tr><td class="n">7</td><td>Miernik prądu anody stopnia mocy</td><td>przy kluczu: wysoko = rozstrojony</td></tr>
<tr><td class="n">8</td><td>Miernik wysokiego napięcia</td><td>wychyla się po PLATE ON</td></tr>
<tr><td class="n">9</td><td>Emisja <span class="pl">EMISSION</span></td><td><span class="pl">CW / MCW</span> — baza słyszy obie</td></tr>
<tr><td class="n">10</td><td>Wysokie napięcie <span class="pl">PLATE</span></td><td>działa dopiero po rozgrzaniu lamp</td></tr>
<tr><td class="n">11</td><td>Antena <span class="pl">ANTENNA</span></td><td><span class="pl">STAŁA „V”</span> / <span class="pl">WLECZONA</span></td></tr>
<tr><td class="n">12</td><td>Miernik żarzenia</td><td>rośnie przez 30 s</td></tr>
<tr><td class="n">13</td><td>Miernik modulatora</td><td>orientacyjnie</td></tr>
<tr><td class="n">14</td><td>Licznik anteny wleczonej</td><td>ile linki wypuszczone</td></tr>
</table>
<p style="font-size:8pt" class="ina">Pozostałe pokrętła (I.P.A. TUNING, M.O. TUNING, PRESET 1–3, ANT. COUPLING, LOADING, P.A./M.O. BAND, BAND, TONE, METER, SIDETONE, TEST) — nieaktywne.</p>
<h2>Tuning data — nastawy GO-9</h2>
<p style="font-size:8pt">Jak tabliczki TUNING DATA na szafie. Skala pokrętła w tabliczce nad kursorem (0–100). Nastawy przybliżone — <b>dostrój na miernikach</b>; zgodność musi być w granicach ok. ±3 działek.</p>
<table style="font-size:8pt">
<tr><th>Kanał</th><th>P.A. TUNING (5)</th><th>ANT. TUNING (3), antena stała</th><th>ANT. TUNING, wleczona 250 ft</th></tr>
<tr><td>1 · 500 kHz</td><td>71</td><td>78</td><td>61</td></tr>
<tr><td><b>2 · 4235 kHz</b></td><td><b>27</b></td><td><b>34</b></td><td><b>17</b></td></tr>
<tr><td>3 · 6470 kHz</td><td>48</td><td>52</td><td>35</td></tr>
<tr><td>4 · 8470 kHz</td><td>83</td><td>66</td><td>49</td></tr>
</table>
<p style="font-size:8pt">Antena wleczona krótsza niż 250 ft: nastawa = (stała) + 8 − 25 × (długość / 250 ft). Np. kanał 2 przy 125 ft ≈ 30.</p>
""")

add("""<div class="sec">SEKCJA III</div><h1>Zasilanie i stacje</h1>
<h2>Zasilanie</h2>
<p>Radio działa, gdy mechanik włączy <span class="pl">RADIO POWER</span> (28-16), a napięcie szyny jest powyżej 18 V. Nadajnik GO-9 potrzebuje
jeszcze szyny 11 „nadajniki” (28-15). Używaj radia przy pracujących prądnicach albo agregacie: na samym akumulatorze też działa,
ale szybko go rozładowuje.</p>
<table style="font-size:8pt">
<tr><th>Odbiornik / nadajnik</th><th>Pobór</th></tr>
<tr><td>każdy RAX</td><td>3 A</td></tr><tr><td>DZ</td><td>3 A</td></tr>
<tr><td>GO-9 żarzenie</td><td>10 A</td></tr><tr><td>GO-9 z wysokim napięciem</td><td>18 A</td></tr>
<tr><td>GO-9 przy kluczu</td><td>ok. 53 A</td></tr>
</table>
<p>Nieużywane odbiorniki wyłączaj — mechanik widzi każdy amper.</p>
<h2>Stacje bazy</h2>
<p>Baza stoi w miejscu startu. Ma dwie stacje:</p>
<table style="font-size:8pt">
<tr><th></th><th>Radiolatarnia</th><th>Radiostacja</th></tr>
<tr><td>Częstotliwość</td><td><b>355 kHz</b></td><td><b>4235 kHz</b></td></tr>
<tr><td>Rodzaj</td><td>ton (MCW)</td><td>telegrafia (CW)</td></tr>
<tr><td>Nadaje</td><td>„BZ” co 12 s</td><td>„VVV NBZ” co 30 s</td></tr>
<tr><td>Zasięg</td><td>ok. 400 km</td><td>ok. 3000 km</td></tr>
<tr><td>Czym słuchać</td><td>RAX L zakres 2, MCW, albo DZ (200–400)</td><td>RAX M zakres 3, <b>CW</b></td></tr>
<tr><td>Do czego</td><td>namiar ramą, powrót do bazy</td><td>meldunek i odpowiedź „R R R”</td></tr>
</table>
<p>Sygnał słabnie z odległością; przy granicy zasięgu słychać go coraz ciszej w szumie.</p>
<div class="note"><b class="t">ZASIĘG NADAJNIKA</b>Bazie wystarcza Twój sygnał, jeśli odległość jest mniejsza niż
<b>900 km × prąd anteny</b> (antena stała) albo <b>3000 km × prąd anteny</b> (wleczona). Prąd anteny to wychylenie miernika 4:
od 0 do 1. Antena stała dostrojona daje ok. 0,75, więc ok. 680 km — na patrol (70–110 km od bazy) w zupełności wystarcza.</div>
""")

add("""<div class="sec">SEKCJA IV</div><h1>Procedury</h1>
<h2>A. Przygotowanie (na wodzie, przed startem)</h2>
<ol>
<li>Samolot jest zimny: wszystko u Ciebie wyłączone. Poproś mechanika o <span class="pl">RADIO POWER</span> i szynę 11.</li>
<li>RAX <b>L</b>: <span class="pl">MCW</span>, TEL B, AVC, zakres 2, strojenie <b>355 kHz</b>, ANT. TRIM na najgłośniej — słychać „BZ” (— · · · &nbsp;— — · ·) co 12 s.</li>
<li>RAX <b>M</b>: <span class="pl">CW</span>, TEL B, AVC, zakres 3, strojenie <b>4235 kHz</b>, ANT. TRIM na najgłośniej — co 30 s „VVV NBZ”.</li>
<li>GO-9: FILAMENT ON (lampy grzeją się 30 s), kanał 2. Nadajnik może tak czekać cały lot.</li>
<li>Bęben anteny wleczonej — <b>zwinięty</b>.</li>
</ol>
<h2>B. Nasłuch w locie</h2>
<p>Trzymaj RAX M na 4235 kHz przez cały patrol: tędy przyjdzie potwierdzenie z bazy. Radiolatarnię słuchaj na RAX L, a namiar bierz na DZ.</p>
<h2>C. Namiar ramą na radiolatarnię</h2>
<ol>
<li>DZ: POWER ON, SELECTOR <span class="pl">ANT</span>, zakres 200–400, strojenie <b>355 kHz</b> (głośny ton „BZ”).</li>
<li>SELECTOR na <span class="pl">LOOP</span>. Kręć kołem napędu ramy (16, pod sufitem) powoli, aż sygnał <b>zaniknie</b> (minimum). Minimum jest ostre, maksimum szerokie — szukaj ciszy.</li>
<li>Odczytaj kąt ramy z tarczy pod kołem albo z tabliczki: to <b>namiar względny</b> stacji (od dziobu, w prawo).</li>
<li>Minimum są dwa, co 180°. Ustaw ramę na jednym i <b>przytrzymaj UNILATERAL</b> (14): jeśli sygnał jest <b>głośny</b> — stacja jest w tę stronę; jeśli <b>cichy</b> — w przeciwną (dodaj 180°).</li>
<li>Podaj pilotom i nawigatorowi: <i>„Radio: radiolatarnia 040 od dziobu”</i>. Namiar rzeczywisty = kurs + namiar względny.</li>
</ol>
<div class="note"><b class="t">LOT NA RADIOLATARNIĘ</b>Pilot skręca, aż namiar będzie 000 (albo 360). Sprawdzaj namiar co minutę i podawaj poprawki: <i>„radiolatarnia 010 w prawo”</i>.</div>
""")

add("""<h2>D. Nadawanie depeszy (GO-9)</h2>
<ol>
<li>Lampy rozgrzane (miernik 12 wychylony, 30 s od FILAMENT ON), kanał <b>2</b>, antena (11) wybrana.</li>
<li><span class="pl">PLATE</span> ON — miernik 8 wychyla się.</li>
<li>Trzymaj klucz i kręć <span class="pl">P.A. TUNING</span> (5): prąd anody (7) wyraźnie <b>spada</b> w jednym miejscu. Zostaw tam.</li>
<li>Dalej z kluczem kręć <span class="pl">ANT. TUNING</span> (3): prąd anteny (4) <b>rośnie do maksimum</b>. Zostaw na szczycie.</li>
<li>Puść klucz. Odczekaj ok. 6 s ciszy (nadajnik uznaje koniec serii) — strojenie też jest depeszą, możesz od razu dostać odpowiedź.</li>
<li>Nadaj depeszę: znaki z łączną długością klucza <b>ponad 3 s</b>, przerwy w środku krótsze niż 6 s.</li>
<li>Po 6 s ciszy nadajnik kończy depeszę. Jeśli baza usłyszała, po ok. <b>8 s</b> na 4235 kHz słychać <b>„R R R”</b>, a na dole ekranu <i>„Radio: baza potwierdza odbiór (R)”</i>.</li>
<li>Po odpowiedzi: PLATE OFF (oszczędza prąd). FILAMENT może zostać.</li>
</ol>
<p>Treść depeszy jest dowolna; zwyczaj: <span class="pl">NBZ DE (znak) — kontakt, namiar, odległość — K</span>.</p>
<h2>E. Antena wleczona</h2>
<ol>
<li>Tylko w locie, <b>wysoko</b> (powyżej ok. 50 m przy pełnej długości).</li>
<li>Kręć bębnem (H): tabliczka pokazuje długość w stopach, licznik 14 też. Pełne 250 ft — ok. 40 s.</li>
<li>Antena (11) na <span class="pl">WLECZONA</span>, przestrój ANT. TUNING wg tabeli (dłuższa linka = niższa nastawa).</li>
</ol>
<div class="note warn"><b class="t">UWAGA — ANTENA WLECZONA</b>Linka z ciężarkiem wisi pod kadłubem. Przy wodowaniu, na wodzie albo zbyt nisko
(250 ft linki — poniżej ok. 50 m) <b>zostaje zerwana</b> i do końca lotu jej nie ma. <b>Zwiń ją przed zniżaniem do wodowania.</b>
Przywraca ją dopiero <span class="key">F8</span> „napraw wszystko” (klawisz pilota do lotów próbnych).</div>
<h2>F. Przed wodowaniem i po</h2>
<p>Antena wleczona zwinięta · PLATE OFF · RAX L zostaje na radiolatarni do końca podejścia. Na wodzie po misji: wszystko OFF, potem mechanik wyłącza RADIO POWER.</p>
""")

add("""<div class="sec">SEKCJA V</div><h1>Usterki</h1>
<table style="font-size:8pt">
<tr><th>Objaw</th><th>Przyczyna / co zrobić</th></tr>
<tr><td>Cisza, nawet szumu brak</td><td>brak prądu: mechanik — RADIO POWER 28-16, napięcie &gt; 18 V; odbiornik OFF; wyjście RAX nie na TEL B</td></tr>
<tr><td>Szum, ale bez stacji</td><td>zła częstotliwość lub zakres; poza zasięgiem; wąskie pasmo — stroić wolniej; baza 4235 na MCW (daj CW); cicho — ANT. TRIM</td></tr>
<tr><td>DZ na LOOP — stacja nie znika</td><td>trzymasz UNILATERAL (wtedy jest jedno minimum, przy 180° od stacji); albo za duża głośność DZ</td></tr>
<tr><td>GO-9 PLATE nic nie daje</td><td>lampy nierozgrzane (30 s); brak szyny 11</td></tr>
<tr><td><i>„baza nasłuchuje na 4235 kHz (kanał 2)”</i></td><td>nadawałeś na innym kanale</td></tr>
<tr><td><i>„za krótka depesza”</i></td><td>klucz łącznie ≤ 2,5 s — nadaj dłużej</td></tr>
<tr><td><i>„baza nie odpowiada (za słaby sygnał)”</i></td><td>nadajnik rozstrojony (prąd anteny niski) lub za daleko; dostrój, wypuść antenę wleczoną</td></tr>
<tr><td>Prąd anteny zero, antena WLECZONA</td><td>linka zwinięta albo zerwana — przełącz na STAŁA „V”</td></tr>
<tr><td><i>„antena wleczona zerwana”</i></td><td>za nisko lub na wodzie; zostaje antena stała</td></tr>
<tr><td>Prąd anteny zero mimo strojenia</td><td>spalona lampa nadajnika: FILAMENT OFF, LPM na skrzynce lamp 12 s (zapas 3); kluczowanie przy wysokiej anodzie pali lampy</td></tr>
<tr><td>Jeden RAX milczy</td><td>lampa odbiornika: inny RAX albo wymiana (wyłącz ten RAX)</td></tr>
<tr><td>Mechanik zrzuca paliwo</td><td><b>nie nadawać</b> (PLATE OFF) — inaczej pożar w kadłubie tylnym</td></tr>
<tr><td>Mechanik melduje spadek napięcia</td><td>za dużo odbiorników, długie kluczowanie na akumulatorze — wyłącz zbędne</td></tr>
</table>
<div class="sec" style="margin-top:4mm">SEKCJA VI</div><h1>Misja patrolowa</h1>
<table style="font-size:8pt">
<tr><td>Odprawa</td><td>procedura A; sprawdź, czy słychać obie stacje bazy</td></tr>
<tr><td>Patrol</td><td>nasłuch 4235; co jakiś czas namiar na BZ dla nawigatora</td></tr>
<tr><td>Kontakt</td><td>radar melduje okręt → nadaj depeszę (D). Na ekranie: <i>„radiooperator: depesza do bazy na 4235 kHz”</i></td></tr>
<tr><td>Zameldowano</td><td>„R R R” od bazy zalicza etap: <i>„Misja: baza potwierdziła meldunek. Wracać do bazy.”</i></td></tr>
<tr><td>Powrót</td><td>namiary na BZ dla pilotów (C), antena wleczona zwinięta</td></tr>
<tr><td>Wodowanie</td><td>przy bazie (≤ 5 km); podsumowanie pokaże czas meldunku</td></tr>
</table>
<div class="note"><b class="t">LICZY SIĘ TYLKO MELDUNEK PO KONTAKCIE</b>Potwierdzenie zebrane przed kontaktem radaru (np. przy strojeniu na wodzie) nie zalicza meldunku — nadaj jeszcze raz po kontakcie.</div>
""")

M = [('A', '· —'), ('B', '— · · ·'), ('C', '— · — ·'), ('D', '— · ·'), ('E', '·'), ('F', '· · — ·'), ('G', '— — ·'), ('H', '· · · ·'),
     ('I', '· ·'), ('J', '· — — —'), ('K', '— · —'), ('L', '· — · ·'), ('M', '— —'), ('N', '— ·'), ('O', '— — —'), ('P', '· — — ·'),
     ('Q', '— — · —'), ('R', '· — ·'), ('S', '· · ·'), ('T', '—'), ('U', '· · —'), ('V', '· · · —'), ('W', '· — —'), ('X', '— · · —'),
     ('Y', '— · — —'), ('Z', '— — · ·'), ('1', '· — — — —'), ('2', '· · — — —'), ('3', '· · · — —'), ('4', '· · · · —'), ('5', '· · · · ·'),
     ('6', '— · · · ·'), ('7', '— — · · ·'), ('8', '— — — · ·'), ('9', '— — — — ·'), ('0', '— — — — —')]
half = (len(M) + 1) // 2
rows = ''.join(f'<tr><td class="n">{a}</td><td class="pl">{b}</td><td class="n">{c}</td><td class="pl">{e}</td></tr>'
               for (a, b), (c, e) in zip(M[:half], M[half:]))
add(f"""<h1>Alfabet Morse'a<small>international code</small></h1>
<table style="font-size:9pt">{rows}</table>
<h2>Czas znaków</h2>
<p style="font-size:8pt">Kreska = 3 kropki, przerwa w znaku = 1 kropka, między literami 3, między słowami 7. Baza nadaje ok. 15 słów/min.</p>
<h2>Znaki używane w grze</h2>
<table style="font-size:8pt">
<tr><td class="pl">BZ</td><td>radiolatarnia bazy (355 kHz)</td></tr>
<tr><td class="pl">VVV NBZ</td><td>radiostacja bazy (4235 kHz) — „próba, tu NBZ”</td></tr>
<tr><td class="pl">R R R</td><td>„odebrałem” — potwierdzenie Twojej depeszy</td></tr>
<tr><td class="pl">DE · K · AR</td><td>„od” · „nadawaj” · „koniec depeszy” (zwyczajowo)</td></tr>
</table>
""")

add("""
<div style="border:.5mm dashed #1d1a16;padding:3mm;margin-top:2mm">
<div style="font-family:Oswald;font-weight:700;letter-spacing:.2em;text-align:center;font-size:11pt">RADIOMAN'S CARD</div>
<div style="text-align:center;font-size:8pt;margin-bottom:2mm">karta radiooperatora — wytnij i trzymaj przy klawiaturze</div>
<table style="font-size:7.8pt">
<tr><th colspan="2">Częstotliwości</th></tr>
<tr><td>355 kHz</td><td>radiolatarnia „BZ” (MCW) — RAX L zakr. 2 · DZ 200–400</td></tr>
<tr><td>4235 kHz</td><td>baza „VVV NBZ” (CW) — RAX M zakr. 3 na <b>CW</b> · GO-9 kanał 2</td></tr>
<tr><th colspan="2">Prąd</th></tr>
<tr><td>mechanik</td><td>RADIO POWER 28-16 · szyna 11 (28-15) dla GO-9</td></tr>
<tr><th colspan="2">Namiar (DZ)</th></tr>
<tr><td>1</td><td>ANT, 355 kHz → LOOP → koło ramy (sufit) na ciszę</td></tr>
<tr><td>2</td><td>UNILATERAL: głośno = tędy, cicho = +180°</td></tr>
<tr><td>3</td><td>namiar rzecz. = kurs + kąt ramy</td></tr>
<tr><th colspan="2">Depesza (GO-9)</th></tr>
<tr><td>1</td><td>FILAMENT ON · 30 s · kanał 2 · antena</td></tr>
<tr><td>2</td><td>PLATE ON · z kluczem: P.A. ≈ 27 na spadek anody</td></tr>
<tr><td>3</td><td>ANT. ≈ 34 (stała) / 17 (wleczona 250 ft) na max anteny</td></tr>
<tr><td>4</td><td>klucz &gt; 3 s · cisza 6 s · „R R R” po 8 s</td></tr>
<tr><th colspan="2">Antena wleczona</th></tr>
<tr><td>250 ft</td><td>40 s · zasięg ×3 · <b>zwinąć przed wodowaniem</b> (&lt; 50 m zrywa)</td></tr>
<tr><th colspan="2">Klawisze</th></tr>
<tr><td colspan="2"><span class="key">F</span> fotel · <span class="key">Alt</span> rozglądanie · kółko zoom · LPM trzymany = klucz · <span class="key">F12</span> zgłoszenie błędu</td></tr>
</table></div>
<p style="text-align:center;margin-top:4mm;font-size:7.5pt">Podręcznik opisuje wersję pre-alfa naszej gry. Gdy coś działa inaczej niż tutaj — zgłoś to (F12).</p>
""")

open('/tmp/pod/radio.html', 'w').write(dokument('Podręcznik pokładowy Nr 3 — radiooperator', S))
print(len(S), 'stron')
