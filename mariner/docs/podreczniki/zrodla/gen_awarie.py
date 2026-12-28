import sys; sys.path.insert(0, '/tmp/pod')
from gen_common import *

T = 'POSTĘPOWANIE AWARYJNE'
S = []
def add(tresc, klasa=''):
    S.append(strona(len(S) + 1, tresc, 'PODRĘCZNIK POKŁADOWY Nr 5', T, klasa))

# ---------- schemat kadłuba z góry (nos w lewo, prawa burta u góry) ----------
L0, SK = 30, 33.0          # px: margines, px na metr (s 0..22 m)
def X(s): return L0 + s * SK
def Y(x): return 150 - x * 95   # x w prawo (prawa burta) -> w górę
def obrys():
    pts_t, pts_b = [], []
    for i in range(0, 221):
        s = i / 10
        w = 1.23 * (min(1, (s / 3.2)) ** 0.5 if s < 3.2 else 1 if s < 13 else max(0.18, 1 - (s - 13) / 11.5))
        pts_t.append(f'{X(s):.1f},{Y(w):.1f}'); pts_b.append(f'{X(s):.1f},{Y(-w):.1f}')
    return 'M' + ' L'.join(pts_t) + ' L' + ' L'.join(reversed(pts_b)) + ' Z'
grodzie = [2.85, 7.10, 12.03, 16.16]
przedz = [(0, 2.85, 'DZIOBOWY'), (2.85, 7.10, 'KABINA · POKŁAD LOTNICZY'), (7.10, 12.03, 'ŚRODKOWY'), (12.03, 16.16, 'TYLNY'), (16.16, 22, 'OGONOWY')]
znaczniki = [  # (s, x, tekst, typ)
    (1.90, 0.55, '1', 'g'), (6.30, 0.95, '2', 'g'), (7.30, -0.55, '3', 'g'), (13.90, 0.62, '4', 'g'),
    (9.95, 0.0, 'K', 'k'), (9.85, -0.70, 'k', 'k'), (8.60, 0.28, 'P', 'p'), (8.60, -0.28, 'Z', 'p'), (6.93, 0.42, 'Ż', 'm'), (5.90, 0.80, 'L', 'm'),
]
ogien = [(6.40, 0.55), (4.90, 0.70), (8.80, 0.0), (13.60, 0.0)]
svg = [f'<svg viewBox="0 0 800 330" xmlns="http://www.w3.org/2000/svg" style="width:100%">',
       f'<path d="{obrys()}" fill="#efe5cc" stroke="#1d1a16" stroke-width="2.2"/>']
for g in grodzie:
    svg.append(f'<line x1="{X(g):.0f}" y1="{Y(1.25):.0f}" x2="{X(g):.0f}" y2="{Y(-1.25):.0f}" stroke="#1d1a16" stroke-width="1.6" stroke-dasharray="5 3"/>')
for a, b, n in przedz:
    svg.append(f'<text x="{X((a + b) / 2):.0f}" y="{Y(-1.42):.0f}" font-family="Oswald" font-size="10" text-anchor="middle" fill="#1d1a16">{n}</text>')
for s, x in ogien:
    svg.append(f'<path d="M{X(s):.0f} {Y(x) - 9:.0f} q6 7 0 14 q-7 -6 0 -14 Z" fill="#b8331f" opacity=".85"/>')
for s, x, t, typ in znaczniki:
    fill = {'g': '#b8331f', 'k': '#f4ecd8', 'p': '#f4ecd8', 'm': '#f4ecd8'}[typ]
    col = '#f4ecd8' if typ == 'g' else '#111'
    svg.append(f'<circle cx="{X(s):.0f}" cy="{Y(x):.0f}" r="10" fill="{fill}" stroke="#111" stroke-width="1.6"/>'
               f'<text x="{X(s):.0f}" y="{Y(x) + 4:.0f}" font-family="Oswald" font-weight="700" font-size="12" text-anchor="middle" fill="{col}">{t}</text>')
svg.append(f'<text x="{X(11):.0f}" y="22" font-family="Oswald" font-size="11" letter-spacing="3" text-anchor="middle">PRAWA BURTA</text>')
svg.append(f'<text x="{X(11):.0f}" y="322" font-family="Oswald" font-size="11" letter-spacing="3" text-anchor="middle">LEWA BURTA</text>')
svg.append(f'<text x="4" y="134" font-family="Oswald" font-size="11">DZIÓB</text></svg>')
schemat = ''.join(svg)

okladka(add, 'No. 5 — EMERGENCY PROCEDURES', 'POSTĘPOWANIE AWARYJNE CAŁEJ ZAŁOGI', 'pożar · woda w kadłubie · paliwo · klapy · lód · radio i radar',
        '/tmp/pod/m_okladka.png', 'Każdy członek załogi musi znać miejsca gaśnic i pomp ręcznych')

add("""
<h1>Uwagi wstępne<small>do całej załogi</small></h1>
<p>Ten podręcznik dotyczy <b>wszystkich</b>. Pożar w kadłubie gasi ten, kto jest najbliżej; przy wodzie w kadłubie potrzeba dwóch rąk;
korbę klap może kręcić każdy. Awarie zwykłe swojego stanowiska opisuje podręcznik stanowiska (Nr 1–4).</p>
<p>Prowadzący test włącza losowe awarie (<span class="key">F6</span> w fotelu pilota). Pożar silnika, pożar w kadłubie, lampy radia, radar,
olej autopilota, pęknięta szyba i woda w paliwie losują się razem z pozostałymi. <b>Klapy zaklinowane</b> i <b>przeciek dna</b>
nie losują się — biorą się wyłącznie z błędu pilota (klapy powyżej 108 kt, twarde wodowanie).</p>
<h2>Spis treści</h2>
<table>
<tr><td class="n">I</td><td>Rozmieszczenie sprzętu awaryjnego (rys. 1)</td><td style="text-align:right">3</td></tr>
<tr><td class="n">II</td><td>Pożar silnika · pożar w kadłubie</td><td style="text-align:right">4</td></tr>
<tr><td class="n">III</td><td>Woda w kadłubie</td><td style="text-align:right">6</td></tr>
<tr><td class="n">IV</td><td>Paliwo: zrzut, pompa ręczna, woda w paliwie</td><td style="text-align:right">7</td></tr>
<tr><td class="n">V</td><td>Klapy, lód, autopilot, szyba</td><td style="text-align:right">8</td></tr>
<tr><td class="n">VI</td><td>Radio i radar</td><td style="text-align:right">9</td></tr>
<tr><td class="n">—</td><td>Tabela: objaw → co robić → kto</td><td style="text-align:right">10</td></tr>
</table>
<div class="note"><b class="t">SKRÓTY</b><span class="pl">P1</span> pilot · <span class="pl">P2</span> drugi pilot · <span class="pl">MECH</span> mechanik ·
<span class="pl">RADIO</span> radiooperator · <span class="pl">NAW</span> nawigator i radarzysta · <span class="pl">KAŻDY</span> najbliższy wolny gracz.</div>
<div class="note warn"><b class="t">ZASADA</b>Kto zauważy awarię — melduje głosem: <i>co, gdzie, jak duże</i>. <i>„Ogień przy radiu, mały, biorę gaśnicę!”</i></div>
""")

add(f"""<div class="sec">SEKCJA I</div><h1>Rozmieszczenie sprzętu awaryjnego</h1>
<div class="fig">{schemat}<div class="cap">Rys. 1 — Kadłub z góry (schemat). Linie przerywane — grodzie wodoszczelne; płomienie — miejsca możliwego pożaru</div></div>
<table style="font-size:8pt">
<tr><td class="n">1</td><td>Gaśnica CO₂ 2 lb — przedział bombardiera (dziób, prawa)</td></tr>
<tr><td class="n">2</td><td>Gaśnica CO₂ 2 lb — przy stanowisku mechanika (prawa, wysoko)</td></tr>
<tr><td class="n">3</td><td>Gaśnica CO₂ <b>5 lb</b> — przejście za grodzią dźwigara (lewa, nisko)</td></tr>
<tr><td class="n">4</td><td>Gaśnica CO₂ 2 lb — kadłub tylny przy wieżyczce (prawa)</td></tr>
<tr><td class="n">K</td><td>Przekładnia klap pod stropem (środek przejścia); <b>k</b> — korba w uchwycie na grodzi (lewa)</td></tr>
<tr><td class="n">P</td><td>Awaryjna ręczna pompa paliwa — kozioł z długą dźwignią na podłodze piętro pod tablicą mechanika: drzwiami za stołem nawigatora, po schodkach w dół i w prawo</td></tr>
<tr><td class="n">Z</td><td>Pompa zęzowa i zawór wyboru zęzy — skrzynka na grodzi piętro pod tablicą mechanika: drzwiami za stołem nawigatora, po schodkach w dół i w prawo</td></tr>
<tr><td class="n">Ż</td><td>Płytka pod tablicą mechanika: zrzut paliwa (czerwone osłonki), odladzacze skrzydeł, rączka CO₂</td></tr>
<tr><td class="n">L</td><td>Skrzynka lamp zapasowych radia (na szafie nadajnika GO-9)</td></tr>
</table>
<p style="font-size:8pt">Rozmieszczenie wg instrukcji samolotu (AN 01-35ED-1 rozdz. IV), dokładne miejsca ustalone na potrzeby gry.</p>
""")

add("""<div class="sec">SEKCJA II</div><h1>Pożar silnika</h1>
<p>Bierze się z przegrzania (głowice powyżej 290 °C), z zatarcia albo losowo. Za gondolą płomień i smuga dymu, widoczne z okien;
meldunek <i>„POŻAR LEWEGO SILNIKA!”</i>, potem co 20 s stan w procentach.</p>
<div class="note warn"><b class="t">CZAS</b>Póki paliwo płynie, ogień rośnie do pełnego w ok. 2,5 min. Od połowy niszczy silnik.
<b>Minuta pełnego ognia przepala dźwigar — skrzydło odpada.</b> Instalacji gaśniczej silników w PBM nie było: jedyny sposób to odciąć paliwo.</div>
<ol>
<li><b>P1</b>: przepustnica płonącego silnika zamknięta, <b>chorągiewka</b> (klapka + FEATHER), zapłon <span class="pl">OFF</span>.</li>
<li><b>MECH</b>: zawór paliwa tego silnika <span class="pl">OFF</span> (rys. 26), osłony silnika <span class="pl">CLOSE</span>.</li>
<li>Bez paliwa ogień gaśnie w ok. 45 s. Szybciej przy prędkości ponad 120 kt — <b>P1</b> może zanurkować — i przy zamkniętych osłonach.</li>
<li>Meldunek <i>„Pożar … silnika ugaszony”</i>. Dalej lot na jednym silniku (podręcznik Nr 1). Silnika nie uruchamiać ponownie.</li>
</ol>
<p style="font-size:8pt">Meldunek <i>„Paliwo wciąż idzie — zawór OFF!”</i> znaczy, że silnik dalej pracuje albo zawór jest otwarty.</p>
<h2>Ciężki samolot na jednym silniku</h2>
<p>Przy dużej masie jeden silnik nie utrzyma wysokości. <b>MECH</b> zrzuca paliwo (IV-A) — samolot naprawdę lżeje.
<b>RADIO</b> przed zrzutem wyłącza nadajnik.</p>
""")

add("""<h1>Pożar w kadłubie</h1>
<p>Cztery miejsca: <b>stanowisko mechanika</b>, <b>stanowisko radia</b>, <b>przedział zbiorników</b> (przejście nad zbiornikami), <b>kadłub tylny</b>.
Widać płomienie, dym i pomarańczowe światło; meldunek podaje miejsce.</p>
<h2>Skąd się bierze</h2>
<table style="font-size:8pt">
<tr><td>losowo</td><td>w dowolnym z czterech miejsc</td></tr>
<tr><td>zwarcie prądnicy</td><td>prądnica uszkodzona, a nadal włączona (<span class="pl">LEFT / RIGHT GEN.</span> ON): po 60 s <i>„czuć spaleniznę od tablicy”</i>, po 90 s pożar u mechanika. <b>MECH: ta prądnica OFF.</b></td></tr>
<tr><td>opary paliwa</td><td>wyciek paliwa ze zbiornika kadłubowego bez rączki CO₂ — średnio raz na 15 min, przedział zbiorników</td></tr>
<tr><td>zrzut + radio</td><td>zrzut paliwa w czasie nadawania (wysokie napięcie GO-9 lub klucz) — kadłub tylny</td></tr>
</table>
<h2>Gaszenie (KAŻDY)</h2>
<ol>
<li>Zdejmij najbliższą gaśnicę z uchwytu (LPM na gaśnicy — <i>„ZDJĘTA (w ręku)”</i>), rys. 1: 1–4.</li>
<li>Podejdź do ognia i <b>trzymaj LPM na ogniu</b>. Pełny ogień gaśnie w ok. 7 s gaszenia.</li>
<li>Gaśnica 2 lb starcza na ok. 12 s, 5 lb na ok. 25 s. Pusta — meldunek; weź następną.</li>
<li>Meldunek <i>„Pożar ugaszony”</i>. Zgłoś, co się spaliło.</li>
</ol>
<div class="note warn"><b class="t">NIE CZEKAJ</b>Ogień rośnie do pełnego w 3 min. Po 30 s powyżej 60 % niszczy sprzęt: u mechanika przetwornicę
(przyrządy elektryczne stoją, aż mechanik zrobi 10 s przerwy INVERTER), u radia lampy nadajnika i odbiornika. <b>W przedziale zbiorników po 90 s — wybuch oparów
i utrata skrzydła</b> (z pociągniętą rączką CO₂ po 240 s).</div>
<p style="font-size:8pt">Gra nie sprawdza, kto trzyma gaśnicę: wystarczy, że któraś jest zdjęta i nie jest pusta. Po locie testowym <span class="key">F8</span> napełnia gaśnice.</p>
""")

add("""<div class="sec">SEKCJA III</div><h1>Woda w kadłubie</h1>
<p>Dno pęka przy <b>twardym wodowaniu</b> (przyziemienie z opadaniem ponad 3,5 m/s, ok. 700 ft/min, albo uderzenia fal w dno ponad 3,2 g — np. nos pchany w falę na rozbiegu; poprawny rozbieg z trymem 4,5° dna nie uszkadza).
Przeciek otwiera się w przedziale kabiny albo środkowym, 6–40 litrów na sekundę.</p>
<ul>
<li>Na wodzie woda wlewa się tym szybciej, im głębiej siedzi kadłub; w locie wycieka tą samą dziurą.</li>
<li>Woda waży: samolot siada głębiej i przegłębia się. Pełny przedział przelewa się do sąsiednich. Za dużo wody — kadłub tonie.</li>
<li>Objawy: strumień z dna, tafla wody nad podłogą, meldunek co minutę, ile ton wody.</li>
</ul>
<h2>Procedura — dwóch graczy</h2>
<ol>
<li><b>Pierwszy</b>: podejdź do strumienia i <b>trzymaj LPM na przecieku</b> ok. 25 s — uszczelniony, cieknie o 85 % mniej.</li>
<li><b>Drugi</b>: zawór wyboru zęzy (Z) na przedział z wodą, potem <b>trzymaj pompę zęzową</b> (ok. 4 L/s).</li>
<li>Zawór przestawiaj na przedział, w którym jest najwięcej wody (meldunek podaje, z którego pompujesz).</li>
</ol>
<div class="note"><b class="t">KOLEJNOŚĆ</b>Sama pompa nie nadąży za nieuszczelnionym przeciekiem. Najpierw uszczelnić, potem pompować.</div>
<p>Pięć przedziałów wodoszczelnych: dziobowy, kabina i pokład lotniczy, środkowy (zbiorniki), tylny, ogonowy (rys. 1).</p>
""")

add("""<div class="sec">SEKCJA IV</div><h1>Paliwo</h1>
<h2>A. Awaryjny zrzut paliwa (MECH)</h2>
<p>Płytka pod tablicą mechanika (Ż), dwa przełączniki pod czerwonymi osłonkami: zbiornik kadłubowy <b>środkowy</b> i <b>tylny</b>,
po <b>40 gal/min</b> z każdego. Wymaga prądu. Co 30 s meldunek, ile zrzucono.</p>
<ol>
<li><b>RADIO</b>: nadajnik GO-9 — wysokie napięcie <span class="pl">OFF</span>, nie nadawać (instrukcja: radio i wieżyczka ogonowa wyłączone).</li>
<li><b>MECH</b>: podnieś osłonkę, przełącznik <span class="pl">ON</span>. Zrzucaj tyle, ile trzeba; potem <span class="pl">OFF</span>.</li>
</ol>
<div class="note warn"><b class="t">UWAGA</b>Nadawanie w czasie zrzutu = pożar w kadłubie tylnym.</div>
<h2>B. Awaryjna ręczna pompa paliwa (MECH + pomocnik)</h2>
<p>Gdy padną obie pompy przetłaczające, paliwo z kadłuba nie trafi do skrzydeł. Pompa (P) piętro pod tablicą mechanika: drzwiami za stołem nawigatora, po schodkach w dół i w prawo:</p>
<ol>
<li><b>MECH</b>: zawór krzyżowy na <span class="pl">CROSSOVER</span>, wybrany zbiornik kadłubowy (rys. 26).</li>
<li><b>Pomocnik</b>: trzyma LPM na dźwigni pompy — ok. <b>8 gal/min</b> do uboższego skrzydła.</li>
</ol>
<h2>C. Woda w paliwie (MECH)</h2>
<p>Jeden silnik co kilka sekund przerywa na pół sekundy (samolot szarpie w bok). Meldunek mechanika co minutę.
Naprawa: spust osadnika <span class="pl">DRAIN</span> łącznie <b>25 s</b>, potem zamknąć (spust wypuszcza też trochę paliwa ze skrzydeł).
Mechanik komputerowy robi to sam.</p>
<h2>D. Rączka CO₂ (MECH)</h2>
<p>Czerwona rączka na płytce (Ż) wpuszcza CO₂ do przedziałów zbiorników. Pociągnij przy <b>wycieku paliwa</b>: opary się nie zapalą,
a pożar w przedziale zbiorników rośnie dwa razy wolniej i wybucha dopiero po 240 s.</p>
""")

add("""<div class="sec">SEKCJA V</div><h1>Klapy, lód, autopilot, szyba</h1>
<h2>A. Klapy powyżej 108 kt (P1, P2)</h2>
<p>Klapy wysunięte przy ponad 113 kt — meldunek <i>„Klapy drgają! Limit 108 kt”</i>. Zwolnij albo schowaj klapy.
Powyżej <b>125 kt</b> przez kilka sekund klapy się <b>zaklinowują</b>: zostają w tym położeniu, wyskakuje wyłącznik klap, rośnie opór.
Nie ruszy ich już nic, także korba. Wodowanie z tym, co jest.</p>
<h2>B. Ręczna korba klap (KAŻDY, zwykle P2)</h2>
<p>Gdy klapy nie jadą (silnik klap, brak prądu):</p>
<ol>
<li>Przełącznik klap na pulpicie — <span class="pl">OFF</span> (inaczej korba nie chodzi i jest meldunek).</li>
<li>Korba z uchwytu (k) — klik: <i>„w przekładni — OPUSZCZANIE”</i> albo <i>„PODNOSZENIE”</i>.</li>
<li><b>Trzymaj LPM na przekładni</b> (K) pod stropem. Pełny skok klap — ok. <b>75 s</b> kręcenia. Pilot mówi, kiedy dość.</li>
</ol>
<h2>C. Oblodzenie (MECH, P1)</h2>
<p>Tylko wysoko — powyżej izotermy 0 °C (w tropiku ok. 14 000 ft) i w chmurze: szron na szybach. Lód na skrzydłach dodaje opór i masę,
na śmigłach zabiera do 18 % mocy (trzęsie).</p>
<ul>
<li><b>MECH</b>: odladzacze skrzydeł (płytka Ż) <span class="pl">ON</span> — lód schodzi w ok. minutę.</li>
<li><b>MECH</b>: odladzanie śmigieł <span class="pl">ON</span> i opornik (ilość alkoholu).</li>
<li><b>P1</b>: zejść niżej — poniżej +3 °C lód sam topnieje.</li>
</ul>
<h2>D. Olej autopilota · szyba</h2>
<p>Ciśnienie oleju autopilota spada przez ok. 3 min — <i>„autopilot szarpie”</i>, potem się rozłącza. Lot ręczny.
Pęknięta szyba w kabinie pilotów — meldunek i trochę więcej oporu; lecimy dalej.</p>
""")

add("""<div class="sec">SEKCJA VI</div><h1>Radio i radar</h1>
<h2>A. Lampa nadajnika (RADIO)</h2>
<p>Nadajnik daje zero prądu anteny, baza nie słyszy. Lampa pada losowo albo z przegrzania: <b>kluczowanie przy wysokim prądzie anody</b>
(rozstrojony stopień mocy) łącznie przez 25 s. Dlatego strój P.A. TUNING na spadek anody zawsze przed depeszą (Nr 3, IV-D).</p>
<h2>B. Odbiornik zamilkł (RADIO)</h2>
<p>Jeden z RAX (LOW, MEDIUM albo HIGH) przestaje grać. Słuchaj na innym albo wymień lampę.</p>
<h2>Wymiana lampy</h2>
<ol>
<li>Wyłącz uszkodzone urządzenie: GO-9 <span class="pl">FILAMENT OFF</span> albo wyłącznik tego RAX.</li>
<li><b>Trzymaj LPM na skrzynce lamp zapasowych</b> (L, na szafie nadajnika GO-9) ok. <b>12 s</b>.</li>
<li>Meldunek <i>„lampa wymieniona (zapas: 2)”</i>. Włącz i rozgrzej. Zapas na lot: <b>3 lampy</b>.</li>
</ol>
<h2>C. Radar zgasł (NAW)</h2>
<ol>
<li>Obraz zgasł, nadajnik nie pracuje — meldunek <i>„Radar: obraz zgasł…”</i>.</li>
<li><span class="pl">POWER</span> <b>OFF na co najmniej minutę</b>, potem ON i 60 s rozgrzewania, OPERATE.</li>
<li>Zwykle wraca sprawny. Czasem zostaje <b>słaby magnetron</b>: okręt widać o połowę bliżej — do końca lotu.
Leć bliżej środka sektora, pętle ciaśniej.</li>
</ol>
""")

add("""<h1>Objaw → co robić → kto</h1>
<table style="font-size:7.8pt">
<tr><th>Objaw</th><th>Co robić</th><th>Kto</th></tr>
<tr><td>Płomień i dym za silnikiem</td><td>chorągiewka, zapłon OFF; zawór paliwa OFF, osłony CLOSE</td><td>P1 + MECH</td></tr>
<tr><td>Ogień i dym w kadłubie</td><td>gaśnica z uchwytu, trzymać LPM na ogniu</td><td>KAŻDY</td></tr>
<tr><td>„Czuć spaleniznę od tablicy”</td><td>uszkodzona prądnica (LEFT / RIGHT GEN.) OFF</td><td>MECH</td></tr>
<tr><td>Woda tryska z dna</td><td>trzymać na przecieku; zawór zęzy + pompa zęzowa</td><td>2 × KAŻDY</td></tr>
<tr><td>Klapy nie jadą</td><td>przełącznik klap OFF, korba, kręcić 75 s</td><td>P2 / KAŻDY</td></tr>
<tr><td>„Klapy drgają, 108 kt”</td><td>zwolnić albo schować klapy — zaraz się zaklinują</td><td>P1/P2</td></tr>
<tr><td>Paliwo w kadłubie, skrzydła puste</td><td>CROSSOVER + ręczna pompa paliwa</td><td>MECH + KAŻDY</td></tr>
<tr><td>Samolot za ciężki</td><td>radio OFF, zrzut paliwa</td><td>RADIO, MECH</td></tr>
<tr><td>Wyciek paliwa w kadłubie</td><td>rączka CO₂</td><td>MECH</td></tr>
<tr><td>Silnik przerywa co kilka sekund</td><td>spust osadnika 25 s</td><td>MECH</td></tr>
<tr><td>Lód, szron, trzęsie</td><td>odladzacze, alkohol na śmigła, zejść niżej</td><td>MECH, P1</td></tr>
<tr><td>Baza nie słyszy, prąd anteny zero</td><td>GO-9 OFF, wymiana lampy 12 s</td><td>RADIO</td></tr>
<tr><td>Odbiornik milczy</td><td>inny RAX albo wymiana lampy</td><td>RADIO</td></tr>
<tr><td>Radar zgasł</td><td>POWER OFF ≥ 60 s, ON, rozgrzać</td><td>NAW</td></tr>
<tr><td>Przyrządy elektryczne stoją</td><td>INVERTER: OFF na 10 s, potem ON</td><td>MECH</td></tr>
<tr><td>Autopilot szarpie</td><td>lot ręczny</td><td>P1/P2</td></tr>
</table>
<p style="text-align:center;margin-top:4mm;font-size:7.5pt">Podręcznik opisuje wersję pre-alfa naszej gry. Gdy coś działa inaczej niż tutaj — zgłoś to (F12).</p>
""")

open('/tmp/pod/awarie.html', 'w').write(dokument('Podręcznik pokładowy Nr 5 — postępowanie awaryjne', S))
print(len(S), 'stron')
