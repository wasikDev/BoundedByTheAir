import sys, json; sys.path.insert(0, '/tmp/pod')
from gen_common import *

T = 'NAWIGATOR I RADARZYSTA'
S = []
def add(tresc, klasa=''):
    S.append(strona(len(S) + 1, tresc, 'PODRĘCZNIK POKŁADOWY Nr 4', T, klasa))
def tab(rows, fs=None):
    st = f' style="font-size:{fs}"' if fs else ''
    return f'<table{st}>' + ''.join(f'<tr><td class="n">{n}</td><td>{t}</td></tr>' for n, t in rows) + '</table>'

okladka(add, 'No. 4 — NAVIGATOR · RADAR OPERATOR', 'PODRĘCZNIK POKŁADOWY NAWIGATORA I RADARZYSTY', 'stół nawigacyjny i radar poszukiwawczy',
        '/tmp/pod/n_okladka.png', 'Stół nawigatora: kompas zdalny Gyro Fluxgate, tablica NAV, kompas D-12')

add("""
<h1>Uwagi wstępne<small>do nawigatora i radarzysty</small></h1>
<p>Nad oceanem nie ma punktów odniesienia. Pozycję samolotu zna tylko nawigator — z kursu, prędkości, czasu i tego, co mu podadzą
radar i radio. Prawdziwej pozycji <b>nie widać</b> na żadnym ekranie. Radarzysta jest okiem załogi: szuka okrętu w sektorze
i daje nawigatorowi odległość i namiar bazy.</p>
<p>Obaj siedzą przy lewej burcie, metr od siebie: radarzysta bliżej pilotów, twarzą do przodu, nawigator za nim, twarzą do burty.
W pre-alfie stanowiska zwykle obsadza <b>jeden gracz</b> — przesiada się między nimi (<span class="key">F</span>).</p>
<h2>Spis treści</h2>
<table>
<tr><td class="n">I</td><td>Obsługa stanowisk w grze</td><td style="text-align:right">3</td></tr>
<tr><td class="n">II</td><td>Opis stanowisk (rys. 1–2)</td><td style="text-align:right">4</td></tr>
<tr><td class="n">III</td><td>Arkusz nawigacyjny (rys. 3)</td><td style="text-align:right">8</td></tr>
<tr><td class="n">IV</td><td>Obraz radaru (rys. 4)</td><td style="text-align:right">10</td></tr>
<tr><td class="n">V</td><td>Procedury</td><td style="text-align:right">11</td></tr>
<tr><td class="n">VI</td><td>Misja patrolowa · usterki</td><td style="text-align:right">13</td></tr>
<tr><td class="n">—</td><td>Karta nawigatora (do wycięcia)</td><td style="text-align:right">15</td></tr>
</table>
<div class="note"><b class="t">OZNACZENIA</b>Numery w kółkach są numerami tego podręcznika. Tabliczka nad kursorem w grze podaje nazwę i stan,
np. <i>„Radar — strojenie odbiornika: skala 30”</i>. <span class="ina">Kursywą</span> — element jest, ale w tej wersji gry nic nie robi.
Odległości w milach morskich (Mm = 1852 m), kursy w stopniach rzeczywistych.</div>
<div class="note"><b class="t">ZAŁOŻENIA GRY</b>Radar wzorowany na AN/APS-15 (PBM-3D). Funkcje gałek, zasięgi i nastawy strojenia
ustalono na potrzeby gry. Model konsoli radaru jest tymczasowy.</div>
""")

add("""
<div class="sec">SEKCJA I</div><h1>Obsługa stanowisk w grze</h1>
<h2>Miejsca</h2>
<table style="font-size:8pt">
<tr><td><b>Radarzysta</b></td><td>lewa burta, zaraz za pilotami; fotel twarzą do przodu. Ekran PPI jest więc ustawiony jak samolot: <b>dziób u góry</b>.</td></tr>
<tr><td><b>Nawigator</b></td><td>lewa burta, za radarzystą; taboret twarzą do burty, <b>dziób po prawej ręce</b>. Na stole kompas D-12 i arkusz.</td></tr>
</table>
<h2>Mysz i klawisze</h2>
<table>
<tr><td><span class="key">F</span></td><td>usiądź / wstań (klikać można też na stojąco)</td></tr>
<tr><td><span class="key">LPM</span> / <span class="key">PPM</span></td><td>następna / poprzednia pozycja; przeciągnij — pokrętło</td></tr>
<tr><td>kółko</td><td>przybliżenie widoku (przy ekranie radaru konieczne)</td></tr>
<tr><td><span class="key">Alt</span></td><td>rozglądanie się w fotelu</td></tr>
<tr><td><span class="key">M</span></td><td><b>arkusz nawigacyjny</b> — przy stole nawigatora (siedząc albo stojąc obok); drugi raz zamyka</td></tr>
<tr><td><span class="key">F12</span></td><td>zgłoszenie błędu / notatka</td></tr>
<tr><td><span class="key">F2</span></td><td>nowa misja (po końcu poprzedniej)</td></tr>
</table>
<h2>Rozkaz misji</h2>
<p>W prawym górnym rogu ekranu jest wiersz <span class="pl">MISJA</span>: etap i sektor patrolu (namiar i odległość od bazy). Ten sam
sektor jest na arkuszu jako czerwony okrąg. Pod nim wiersz <span class="pl">TY</span> — zadanie dla stanowiska, przy którym siedzisz.</p>
<h2>Z kim rozmawiasz</h2>
<p>Głos przez Discord. Arkusz jest <b>tylko Twój</b> — nikt inny go nie widzi. Pilotom podajesz kurs głosem:
<i>„Nawigator: kurs 330, do sektora 38 mil, 17 minut”</i>. Radarzysta podaje: <i>„Radar: echo 20 w lewo, 24 mile”</i>.</p>
<div class="note warn"><b class="t">UWAGA</b>Radar potrzebuje prądu od mechanika (szyna 10 „radar”, 28-15) i bezpiecznika „radar ASG” u pilotów (pulpit 12).
Kompas zdalny — prądu przyrządów (przetwornica). Poproś o nie przed startem. Misja zaczyna się z zimnego samolotu: wzmacniacz kompasu (<span class="pl">COMPASS AMPL</span>) i radar są wyłączone — włącz je, gdy będzie prąd.</div>
""")

# n_fig2: render STATION_RADAR.glb (AN/APS-15, PR 156) z punktami PPI i ASC dopisanymi przy wycinaniu (zob. README)
f1 = figura('/tmp/pod/n_fig1.png', '/tmp/pod/n_fig1.json', [
    ('PIV_NAV_CAGING_SWITCH', '1', 0, 0), ('PIV_NAV_COMPASS_NEEDLE_0', '2', 0, -70), ('PIV_NAV_COMPASS_VARIATION_KNOB', '3', 0, 30),
    ('PIV_NAV_AMPLIFIER_SWITCH_OPTIONAL', '4', 0, 0), ('PIV_NAV_ASI_NEEDLE_0', '5', 0, 40), ('PIV_NAV_ALT_NEEDLE_1', '6', 0, 45),
    ('PIV_NAV_CLOCK_NEEDLE_1', '7', 0, 35), ('PIV_NAV_LIGHT_COMPASS', '8', 0, 30), ('PIV_NAV_LIGHT_TABLE', '9', 0, 30),
    ('PIV_NAV_LIGHT_PANEL', '10', 0, 30), ('PIV_NAV_D12_VERGE', '11', 0, -10), ('PIV_NAV_CHART_DRAWER', '12', 0, 0), ('PIV_NAV_17_DOOR', '13', 0, 0)],
    'Rys. 1 — Stanowisko nawigatora (widok od przejścia)', r=17, fs=19)
add(f'<div class="sec">SEKCJA II</div><h1>Opis stanowisk</h1><div style="width:96mm;margin:0 auto">{f1}</div>')

add("""<h2>Stanowisko nawigatora (rys. 1)</h2>
<table style="font-size:8pt">
<tr><td class="n">1</td><td>Aretaż kompasu zdalnego <span class="pl">CAGING</span></td><td>zablokowany = wskazówka stoi (np. w ostrym zakręcie)</td></tr>
<tr><td class="n">2</td><td>Kompas zdalny <span class="pl">GYRO FLUXGATE MASTER</span></td><td>kurs magnetyczny + nastawa deklinacji</td></tr>
<tr><td class="n">3</td><td>Nastawa deklinacji (pokrętło pod tarczą, skala E/W)</td><td>ustaw <b>8° E</b> → kompas wskazuje kurs rzeczywisty</td></tr>
<tr><td class="n">4</td><td>Wzmacniacz kompasu zdalnego</td><td><span class="pl">OFF / ON</span> (na starcie ON)</td></tr>
<tr><td class="n">5</td><td>Prędkościomierz (węzły)</td><td>40 kt na godz. 8, 140 u góry, 240 na godz. 5</td></tr>
<tr><td class="n">6</td><td>Wysokościomierz</td><td>długa wskazówka setki, krótka tysiące stóp</td></tr>
<tr><td class="n">7</td><td>Zegar</td><td>czas gry; ten sam w dzienniku arkusza</td></tr>
<tr><td class="n">8–10</td><td>Ściemniacze <span class="pl">COMPASS / TABLE / PANEL</span></td><td>podświetlenie kompasu, lampa stołu, tablica</td></tr>
<tr><td class="n">11</td><td>Kompas nawigatora D-12</td><td>róża trzyma północ <b>magnetyczną</b>; pierścień kursowy kręcisz ręcznie</td></tr>
<tr><td class="n">12</td><td>Szuflada na mapy</td><td>otwiera się</td></tr>
<tr><td class="n">13</td><td>Szafka (rys. 2 instrukcji, poz. 17)</td><td>otwiera się</td></tr>
</table>
<div class="note"><b class="t">DEKLINACJA</b>W rejonie patrolu deklinacja wynosi <b>8° E</b>: kurs rzeczywisty = kurs magnetyczny + 8°.
Kompas D-12 i kompas magnetyczny pilotów pokazują kurs magnetyczny. Kompas zdalny z nastawą 8° E i arkusz — rzeczywisty.
Podając kurs pilotom, mów, który: <i>„kurs rzeczywisty 330, magnetyczny 322”</i>.</div>
<p style="font-size:8pt">Kompas zdalny nie działa bez prądu przyrządów (przetwornica, bezpiecznik przyrządów elektrycznych) albo przy wyłączonym wzmacniaczu
— wskazówka zostaje tam, gdzie była. Gdy wskazuje dziwnie, sprawdź na D-12 (pamiętaj o 8°).</p>
""")

f2 = figura('/tmp/pod/n_fig2.png', '/tmp/pod/n_fig2.json', [
    ('PIV_SWITCH_00', '1', 0, 0), ('PIV_SWITCH_01', '2', 0, 0), ('PIV_SWITCH_02', '3', 0, 0), ('PIV_SWITCH_04', '4', 0, 0), ('PIV_SWITCH_05', '5', 0, 0),
    ('PIV_CONTROL_00', '6', 0, 0), ('PIV_CONTROL_03', '7', 0, 0), ('PIV_CONTROL_01', '8', 0, 0), ('PIV_CONTROL_06', '9', 0, 0),
    ('PIV_CONTROL_07', '10', 0, 0), ('PIV_CONTROL_10', '11', 0, 0),
    ('PIV_CONTROL_02', '12', 0, 0), ('PIV_CONTROL_04', '13', 0, 0), ('PIV_CONTROL_05', '14', 0, 0), ('PIV_SWITCH_03', '15', 0, 0),
    ('PIV_CONTROL_08', '16', 0, 0), ('PIV_CONTROL_09', '17', 0, 0), ('PIV_CONTROL_11', '18', 0, 0), ('PPI', 'A', 0, 0), ('ASC', 'B', 0, 0)],
    'Rys. 2 — Radar AN/APS-15: skrzynka sterowania C-60/AP (po lewej) i wskaźnik (A — PPI, B — wskaźnik A)', r=21, fs=21, styl='width:100%')
add(f2 + """<table style="font-size:8pt">
<tr><td class="n">1</td><td>Zasilanie <span class="pl">POWER</span></td><td>żarzenie lamp, ok. <b>60 s</b> rozgrzewania; 15 A</td></tr>
<tr><td class="n">2</td><td>Nadajnik <span class="pl">TRANSMITTER</span></td><td>STAND-BY / OPERATE — OPERATE nadaje (po rozgrzaniu); +30 A</td></tr>
<tr><td class="n">3</td><td>Obrót anteny <span class="pl">ANTENNA</span></td><td>STOP / ROTATE (6 obr./min); +5 A</td></tr>
<tr><td class="n">4</td><td>Tryb <span class="pl">FUNCTION</span></td><td>SEARCH — echa; BEACON — radiolatarnia radarowa bazy</td></tr>
<tr><td class="n">5</td><td>Automatyczne strojenie <span class="pl">A.F.C.</span></td><td>ON — odbiornik sam trzyma się nadajnika: <b>szersze okno strojenia</b> (TUNING ±24 zamiast ±15)</td></tr>
</table>""")

add("""<h2>Radar (rys. 2), ciąg dalszy</h2>
<table style="font-size:7.4pt">
<tr><td class="n">6</td><td>Strojenie odbiornika <span class="pl">TUNING</span></td><td><b>SEARCH ≈ 30</b> · <b>BEACON ≈ 62</b> (skala 0–100)</td></tr>
<tr><td class="n">7</td><td>Wzmocnienie <span class="pl">RCVR GAIN</span></td><td>więcej = słabsze echa, ale i więcej ech od fal</td></tr>
<tr><td class="n">8</td><td>Pochylenie anteny <span class="pl">ANT. TILT</span></td><td>−20° … +20°; w górę zmniejsza echa od fal</td></tr>
<tr><td class="n">9</td><td>Tłumienie bliskich ech <span class="pl">S.T.C.</span></td><td>osłabia fale i bliskie echa</td></tr>
<tr><td class="n">10</td><td>Wzmocnienie beacona <span class="pl">BEACON GAIN</span></td><td>BEACON: mocniejsze echo radiolatarni</td></tr>
<tr><td class="n">11</td><td>Sektor <span class="pl">SECTOR</span></td><td>0 = pełny obrót; w prawo antena <b>kołysze się tylko przed dziobem</b> (do ±27°); poza sektorem nic nie widać ani nie przekażesz (B)</td></tr>
<tr><td class="n">12</td><td>Zakres <span class="pl">RANGE – MILES</span></td><td>5 · <b>20</b> · 50 · 100 Mm (promień ekranu)</td></tr>
<tr><td class="n">13</td><td>Jasność <span class="pl">INTENSITY</span></td><td>jasność obrazu (za jasno = rozlewa się)</td></tr>
<tr><td class="n">14</td><td>Ostrość <span class="pl">FOCUS</span></td><td>najostrzej ok. 5–6, poza tym echa się rozmywają</td></tr>
<tr><td class="n">15</td><td>Znaczniki <span class="pl">RANGE MARKS</span></td><td>ON — pierścienie odległości na PPI i kreski na A (1 · 5 · 10 · 20 Mm wg zakresu)</td></tr>
<tr><td class="n">16</td><td>Jasność znaczników <span class="pl">MARKER INT.</span></td><td>jasność pierścieni (przy RANGE MARKS ON)</td></tr>
<tr><td class="n">17</td><td>Otwarty środek <span class="pl">OPEN CENTER</span></td><td>ciemna dziura na środku PPI bez fal i ech, do 15 % promienia; 0 = wył.</td></tr>
<tr><td class="n">18</td><td>Podświetlenie skal <span class="pl">DIAL LIGHTS</span></td><td>ciepła poświata ekranu na pulpicie</td></tr>
<tr><td class="n">A</td><td>Wskaźnik PPI (duży)</td><td>mapa ech wokół samolotu, dziób u góry</td></tr>
<tr><td class="n">B</td><td>Wskaźnik A (mały)</td><td>odległość echa w kierunku, w który patrzy antena</td></tr>
</table>
<h2>Zasięgi</h2>
<table style="font-size:7.4pt">
<tr><th>Cel</th><th>Tryb, strojenie</th><th>Widać do</th></tr>
<tr><td>okręt z misji</td><td>SEARCH, 30 (±15; z A.F.C. ±24)</td><td>ok. <b>30 Mm</b> (55 km); nisko mniej — horyzont radarowy</td></tr>
<tr><td>statki bazy</td><td>SEARCH, 30</td><td>ok. 25 Mm</td></tr>
<tr><td>radiolatarnia radarowa bazy</td><td>BEACON, 62</td><td>ok. <b>100 Mm</b>, mocne echo</td></tr>
<tr><td>fale</td><td>SEARCH</td><td>blisko samolotu, tym dalej, im wyżej lecisz</td></tr>
</table>
<table style="font-size:8pt">
<tr><th>Wysokość lotu</th><td>50 ft</td><td>100 ft</td><td>200 ft</td><td>≥ 300 ft</td></tr>
<tr><th>Okręt widać do</th><td>ok. 17 Mm</td><td>ok. 21 Mm</td><td>ok. 26 Mm</td><td>30 Mm (granica radaru)</td></tr>
</table>
<p style="font-size:7.4pt">Bliżej niż wysokość lotu nie ma ech — na środku PPI ciemne koło. Wysp i innych samolotów w tej wersji nie ma.</p>
""")

add("""<div class="sec">SEKCJA III</div><h1>Arkusz nawigacyjny</h1>
<div class="fig"><svg viewBox="0 0 1600 900" style="width:100%"><image href="%s" width="1600" height="900"/></svg>
<div class="cap">Rys. 3 — Arkusz nawigacyjny (klawisz M): sektor, trasa, róża przy bazie, dziennik</div></div>
<table style="font-size:8pt">
<tr><td><b>Siatka</b></td><td>co 10 Mm (przy małej skali co 50 Mm), północ u góry; baza w punkcie 0, przy niej róża kierunków</td></tr>
<tr><td><b>Sektor</b></td><td>czerwony okrąg ±15 km i przerywana linia z bazy; napis: namiar / odległość</td></tr>
<tr><td><b>Trasa</b></td><td>granatowa; przy odcinkach kurs rzeczywisty i długość w Mm</td></tr>
<tr><td><b>ZL</b></td><td>trójkąt: pozycja z zliczenia drogi, z godziną</td></tr>
<tr><td><b>Fix</b></td><td>pozycja ustalona przez Ciebie (Shift + LPM)</td></tr>
</table>
""".replace('%s', b64('/tmp/pod/n_mapa.png')))

add("""<h2>Obsługa arkusza</h2>
<table style="font-size:8pt">
<tr><td><span class="key">LPM</span></td><td>punkt zwrotny trasy; przy odcinku pojawia się kurs i długość</td></tr>
<tr><td><span class="key">Backspace</span> / <span class="key">Delete</span></td><td>usuń ostatni punkt / całą trasę</td></tr>
<tr><td><span class="key">PPM</span> + przeciągnij</td><td>linijka: kurs, Mm i km — do namiarów i odległości</td></tr>
<tr><td><span class="key">Shift</span> + <span class="key">LPM</span></td><td><b>fix</b>: tu jesteśmy; zliczenie liczy się dalej od tego miejsca</td></tr>
<tr><td>kółko · środkowy przycisk</td><td>skala · przesuwanie arkusza</td></tr>
<tr><td><span class="key">Spacja</span> · <span class="key">B</span></td><td>wyśrodkuj na ZL · na bazie</td></tr>
</table>
<h2>Dziennik nawigatora (prawy górny róg)</h2>
<table style="font-size:8pt">
<tr><td class="pl">czas</td><td>godzina gry (np. 0740)</td></tr>
<tr><td class="pl">kurs (kompas)</td><td>kurs rzeczywisty samolotu</td></tr>
<tr><td class="pl">prędk. rzecz.</td><td>prędkość rzeczywista względem powietrza (TAS)</td></tr>
<tr><td class="pl">wysokość</td><td>w stopach</td></tr>
<tr><td class="pl">dryfometr</td><td>znos w stopniach (L/P) i prędkość nad wodą; poniżej ok. 3500 m, gdy widać wodę</td></tr>
<tr><td class="pl">ostatni fix</td><td>godzina i ile minut temu</td></tr>
<tr><td class="pl">do bazy (ZL)</td><td>kurs i odległość do bazy z pozycji zliczonej</td></tr>
</table>
<div class="note warn"><b class="t">ZLICZENIE NIE ZNA WIATRU</b>Pozycja ZL liczy się sama z kompasu i prędkości rzeczywistej — tak jakby nie było wiatru.
Wiatr znosi samolot, więc ZL z każdą minutą odchodzi od prawdy. Poprawiasz to dryfometrem (kurs) i fixem z radaru (pozycja).</div>
<div class="note"><b class="t">OMÓWIENIE LOTU</b>Na wodzie przy bazie (odprawa) fix stawia się sam. Po zakończeniu misji arkusz pokazuje na zielono
<b>prawdziwy ślad</b> samolotu i okręt — porównaj ze swoim zliczeniem.</div>
""")

ppi = """<svg viewBox="0 0 400 400" style="width:62mm">
<circle cx="200" cy="200" r="180" fill="#2a271f" stroke="#1d1a16" stroke-width="6"/>
<circle cx="200" cy="200" r="22" fill="#14120d"/>
<g fill="none" stroke="#c9a24a" stroke-width="1" stroke-dasharray="3 5" opacity=".7"><circle cx="200" cy="200" r="90"/><circle cx="200" cy="200" r="135"/></g>
<line x1="200" y1="200" x2="200" y2="20" stroke="#c9a24a" stroke-width="1.5" stroke-dasharray="8 5"/>
<path d="M200 200 L 330 75 A 180 180 0 0 0 290 44 Z" fill="#e8b85a" opacity=".25"/>
<line x1="200" y1="200" x2="330" y2="75" stroke="#f0c060" stroke-width="3"/>
<circle cx="140" cy="95" r="7" fill="#ffd27a"/><circle cx="262" cy="292" r="10" fill="#ffd27a"/>
<g fill="#c9a24a" opacity=".55"><circle cx="230" cy="180" r="3"/><circle cx="175" cy="228" r="2"/><circle cx="214" cy="236" r="3"/><circle cx="180" cy="170" r="2"/></g>
<g font-family="Oswald" font-size="17" fill="#f4ecd8"><text x="206" y="38">DZIÓB</text><text x="120" y="82">okręt</text><text x="274" y="318">baza (BEACON)</text>
<text x="232" y="212">fale</text><text x="304" y="66">wiązka</text></g></svg>"""
add(f"""<div class="sec">SEKCJA IV</div><h1>Obraz radaru</h1>
<div style="display:flex;gap:4mm;align-items:center">{ppi}
<div style="font-size:8pt"><b>Wskaźnik PPI</b>: samolot w środku, dziób u góry. Wiązka obiega ekran raz na 10 s, echa rozbłyskują i powoli gasną.
<br><br><b>Namiar</b> echa = kąt od pionu, w prawo dodatnio (zegar: godz. 3 = 090, godz. 9 = 270 albo „90 w lewo”).
<br><br><b>Odległość</b> = (odległość od środka / promień ekranu) × zakres. Kropkowane pierścienie na rysunku to pomoc — na ekranie pojawiają się dopiero po włączeniu <span class="pl">RANGE MARKS</span> (15).</div></div>
<p style="font-size:7.5pt;text-align:center">Rys. 4 — Wskaźnik PPI (schemat)</p>
<h2>Wskaźnik A</h2>
<p>Pozioma linia z „trawą” szumu. Gdy antena patrzy na echo, linia podskakuje: lewy brzeg = samolot, prawy brzeg = pełny zakres.
Odległość czytaj stąd — jest dokładniejsza niż z PPI. Antenę możesz zatrzymać (<span class="pl">ANTENNA</span> STOP)
dokładnie w chwili, gdy wiązka przechodzi przez echo, i spokojnie odczytać skok na A.</p>
<h2>Echa od fal</h2>
<p>Wokół środka plama drobnych ech — morze. Rośnie z wysokością lotu i wzmocnieniem. Zmniejszysz ją, pochylając antenę w górę (8, <span class="pl">ANT. TILT</span>)
albo ściszając wzmocnienie (7, <span class="pl">RCVR GAIN</span>) albo włączając S.T.C. (9). Okręt jest <b>jednym, wyraźnym, powtarzalnym</b> echem — fale migoczą.</p>
<div class="note"><b class="t">ZAKRES</b>Szukaj na 50 Mm (dalej i tak nie widać okrętu), kontakt dokładnie mierz na 20 Mm, 5 Mm — tylko przy bazie i przy wodowaniu.</div>
""")

add("""<div class="sec">SEKCJA V</div><h1>Procedury</h1>
<h2>A. Radar — włączenie</h2>
<ol>
<li>Samolot jest zimny: radar wyłączony. Mechanik: szyna 10 ON. Piloci: bezpiecznik „radar ASG” (pulpit 12).</li>
<li><span class="pl">POWER</span> ON — ekran jaśnieje, lampy grzeją się ok. 60 s.</li>
<li><span class="pl">FUNCTION</span> SEARCH, <span class="pl">TUNING</span> 30 (z <span class="pl">A.F.C.</span> ON łatwiej trafić), <span class="pl">RANGE</span> 20 Mm, <span class="pl">RCVR GAIN</span> ok. 5, <span class="pl">ANTENNA</span> ROTATE.</li>
<li>Po 60 s <span class="pl">OPERATE</span>. Na wodzie widać statki bazy blisko.</li>
<li>Radar bierze razem 50 A — przy samym akumulatorze nie trzymaj go długo na OPERATE.</li>
</ol>
<h2>B. Kurs na sektor (nawigator, przed startem)</h2>
<ol>
<li><span class="key">M</span>. Odczytaj sektor (np. 330° / 80 km = 43 Mm).</li>
<li>Postaw punkt trasy w środku okręgu (LPM od bazy) — przy odcinku masz kurs i odległość.</li>
<li>Policz czas: 43 Mm przy 140 kt ≈ 18 min. Zapisz godzinę startu.</li>
<li>Podaj pilotom: <i>„Kurs rzeczywisty 330, magnetyczny 322, 43 mile, 18 minut”</i>.</li>
</ol>
<h2>C. Dryfometr i poprawka na wiatr</h2>
<p>Po wejściu na kurs zajrzyj do dziennika: <span class="pl">znos 4.0° L</span> znaczy, że samolot leci 4° na lewo od dziobu.</p>
<ul>
<li>Droga nad wodą = kurs − znos L (albo + znos P).</li>
<li>Aby iść zadaną drogą, steruj <b>pod wiatr</b>: znos L → kurs <b>+</b> znos; znos P → kurs <b>−</b> znos.</li>
<li>Prędkość nad wodą mniejsza od rzeczywistej = wiatr z przodu; czas lotu licz z prędkości nad wodą.</li>
</ul>
<p style="font-size:8pt">Przykład: trasa 330, znos 4° L, nad wodą 128 kt → kurs dla pilotów <b>334</b>, 43 Mm ≈ 20 min.</p>
""")

add("""<h2>D. Fix z radaru (BEACON)</h2>
<ol>
<li>Radarzysta: <span class="pl">FUNCTION</span> BEACON, <span class="pl">TUNING</span> 62, zakres tak, żeby baza była na ekranie (do 100 Mm).</li>
<li>Mocne echo bazy — podaje <b>namiar od dziobu</b> i <b>odległość</b>: <i>„baza 150 w prawo, 36 mil”</i>.</li>
<li>Nawigator: namiar rzeczywisty bazy = kurs + namiar od dziobu (w lewo odejmij). Kurs 330 + 150 = 480 − 360 = <b>120</b>.</li>
<li>Samolot leży od bazy w kierunku <b>odwrotnym</b>: 120 + 180 = <b>300</b>, w odległości 36 Mm.</li>
<li>Na arkuszu: PPM od bazy, linijka na 300° i 36 Mm — w tym miejscu <b>Shift + LPM</b>. Gotowe.</li>
<li>Radarzysta wraca na <span class="pl">SEARCH</span> i 30 — w BEACON okrętu nie widać.</li>
</ol>
<div class="note"><b class="t">NAMIAR Z RADIA</b>Radiooperator może dać namiar ramą na radiolatarnię „BZ” (tylko kierunek, bez odległości).
To linia pozycyjna: samolot leży gdzieś na prostej przez bazę w kierunku namiar + 180°. Przecięcie tej linii z ZL daje przybliżony fix.</div>
<h2>E. Szukanie okrętu</h2>
<ol>
<li>Radar: SEARCH, 30, zakres 50 Mm, wysokość lotu 300–1000 ft (niżej horyzont bliżej, wyżej więcej ech od fal).</li>
<li>Okręt płynie ok. 8 kt, więc w czasie Twojego lotu mógł wyjść z okręgu. Okrąg 15 km i zasięg radaru 30 Mm wystarczają,
jeśli dolecisz w pobliże środka sektora.</li>
<li>Nic na ekranie przy środku sektora? Pętla wokół środka promieniem ok. 15 Mm.</li>
<li>Echo: <i>„Radar: kontakt, 40 w lewo, 22 mile”</i>. Na ekranie misji pojawia się <span class="pl">KONTAKT</span> —
radiooperator nadaje meldunek (podręcznik Nr 3). Nawigator zapisuje godzinę i stawia fix.</li>
</ol>
""")

add("""<h2>F. Powrót</h2>
<ol>
<li>Fix z BEACON jak najszybciej po meldunku (D).</li>
<li>Linijka z fixu do bazy — kurs i odległość; dziennik pokazuje też <span class="pl">do bazy (ZL)</span>.</li>
<li>Co 10 min: dryfometr i nowy fix. Radio daje namiary ramą na „BZ”.</li>
<li>W 30 km od bazy pojawi się meldunek misji. Radarzysta: zakres 20, potem 5 Mm, prowadzi na bazę: <i>„baza 10 w prawo, 3 mile”</i>.</li>
<li>Wodowanie najdalej <b>5 km od bazy</b>; misja kończy się, gdy prędkość spadnie poniżej 10 kt.</li>
</ol>
<h2>G. Po locie</h2>
<p>Radar <span class="pl">STAND-BY</span>, <span class="pl">POWER</span> OFF (oszczędza prąd na wodzie). Nawigator: <span class="key">M</span> — omówienie:
zielony ślad pokazuje, gdzie naprawdę był samolot. Dobra robota to fix w odległości poniżej 2 Mm od zielonej linii.</p>
<div class="sec" style="margin-top:4mm">SEKCJA VI</div><h1>Misja patrolowa</h1>
<table style="font-size:8pt">
<tr><th>Etap</th><th>Nawigator</th><th>Radarzysta</th></tr>
<tr><td>Odprawa</td><td>sektor, kurs, czas (B)</td><td>radar rozgrzany (A)</td></tr>
<tr><td>Patrol</td><td>dryfometr, ZL, fix z BEACON</td><td>SEARCH 50 Mm, fix na prośbę</td></tr>
<tr><td>Kontakt</td><td>godzina, fix, pozycja okrętu dla radia</td><td>namiar i odległość echa</td></tr>
<tr><td>Zameldowano</td><td>kurs do bazy (F)</td><td>BEACON — fix</td></tr>
<tr><td>Powrót</td><td>poprawki co 10 min</td><td>prowadzenie na bazę, 5 Mm</td></tr>
</table>
""")

add("""<h1>Usterki</h1>
<table style="font-size:8pt">
<tr><th>Objaw</th><th>Przyczyna / co zrobić</th></tr>
<tr><td>Ekran radaru ciemny</td><td>brak prądu: szyna 10 (mechanik), „radar ASG” (piloci); napięcie &lt; 18 V; POWER OFF</td></tr>
<tr><td>Ekran świeci, brak wiązki</td><td>lampy się grzeją (60 s) albo STAND-BY; ANTENNA na STOP</td></tr>
<tr><td>Wiązka stoi w miejscu</td><td>ANTENNA STOP</td></tr>
<tr><td>Same fale, żadnych ech</td><td>TUNING nie na 30; tryb BEACON; okręt za horyzontem — wyżej</td></tr>
<tr><td>Baza nie widać w BEACON</td><td>TUNING nie na 62; zakres za mały (echo poza ekranem); &gt; 100 Mm</td></tr>
<tr><td>Cały środek ekranu zasypany</td><td>za duże wzmocnienie; pochyl antenę w górę</td></tr>
<tr><td>Kompas zdalny stoi</td><td>aretaż; wzmacniacz OFF; brak prądu przyrządów (mechanik: przetwornica SPARE)</td></tr>
<tr><td>Kompas zdalny różni się od D-12 o 8°</td><td>wszystko dobrze — to deklinacja</td></tr>
<tr><td>Dryfometr: „nie widać wody”</td><td>za wysoko (&gt; ok. 3500 m)</td></tr>
<tr><td>ZL daleko od fixu</td><td>wiatr; zrób fix częściej i poprawiaj kurs wg dryfometru</td></tr>
<tr><td>„Radar: obraz zgasł”</td><td>POWER OFF ≥ 60 s, ON, 60 s grzania; czasem zostaje słaby (zasięg ½)</td></tr>
<tr><td>M nic nie robi</td><td>stań bliżej stołu nawigatora</td></tr>
</table>
<div class="note"><b class="t">ARKUSZ JEST LOKALNY</b>Arkusz nie idzie przez sieć: gdy zmienisz komputer lub wyjdziesz z gry, trasa przepada.
Ważne liczby zapisuj na kartce — jak w 1944.</div>
""")

add("""
<div style="border:.5mm dashed #1d1a16;padding:3mm;margin-top:2mm">
<div style="font-family:Oswald;font-weight:700;letter-spacing:.2em;text-align:center;font-size:11pt">NAVIGATOR'S CARD</div>
<div style="text-align:center;font-size:8pt;margin-bottom:2mm">karta nawigatora i radarzysty — wytnij i trzymaj przy klawiaturze</div>
<table style="font-size:7.8pt">
<tr><th colspan="2">Arkusz (M)</th></tr>
<tr><td>LPM</td><td>trasa · Backspace/Del usuwa</td></tr>
<tr><td>PPM</td><td>linijka · Shift+LPM fix · Spacja ZL · B baza</td></tr>
<tr><th colspan="2">Kursy</th></tr>
<tr><td>deklinacja</td><td>8° E: rzeczywisty = magnetyczny + 8</td></tr>
<tr><td>znos L</td><td>kurs + znos · znos P: kurs − znos</td></tr>
<tr><th colspan="2">Radar</th></tr>
<tr><td>włączenie</td><td>szyna 10 · ASG · POWER · 60 s · OPERATE · ROTATE</td></tr>
<tr><td>okręt</td><td>SEARCH · TUNING 30 · 50 Mm · do 30 Mm · wysoko</td></tr>
<tr><td>baza</td><td>BEACON · TUNING 62 · do 100 Mm</td></tr>
<tr><td>odległość</td><td>r / promień × zakres · dokładnie na wskaźniku A</td></tr>
<tr><th colspan="2">Fix z BEACON</th></tr>
<tr><td>1</td><td>namiar rzecz. bazy = kurs + namiar od dziobu</td></tr>
<tr><td>2</td><td>od bazy: ten namiar + 180°, odległość z radaru</td></tr>
<tr><td>3</td><td>PPM od bazy · Shift+LPM</td></tr>
<tr><th colspan="2">Misja</th></tr>
<tr><td>sektor</td><td>okrąg 15 km · okręt 8 kt · wodowanie ≤ 5 km od bazy</td></tr>
<tr><th colspan="2">Klawisze</th></tr>
<tr><td colspan="2"><span class="key">F</span> fotel · <span class="key">M</span> arkusz · <span class="key">Alt</span> rozglądanie · kółko zoom · <span class="key">F12</span> zgłoszenie błędu</td></tr>
</table></div>
<p style="text-align:center;margin-top:4mm;font-size:7.5pt">Podręcznik opisuje wersję pre-alfa naszej gry. Gdy coś działa inaczej niż tutaj — zgłoś to (F12).</p>
""")

open('/tmp/pod/nawigator.html', 'w').write(dokument('Podręcznik pokładowy Nr 4 — nawigator i radarzysta', S))
print(len(S), 'stron')
