import sys; sys.path.insert(0, '/tmp/pod')
from gen_common import *
import json

T = 'PILOT I DRUGI PILOT'
S = []
def add(tresc, klasa=''):
    S.append(strona(len(S) + 1, tresc, 'PODRĘCZNIK POKŁADOWY Nr 1', T, klasa))

# ---------- 1. okładka ----------
okl = f"""
<div style="text-align:center;margin-top:4mm">
 <div style="font-family:Oswald;letter-spacing:.35em;font-size:8pt">UNITED STATES NAVY · PATROL SQUADRON VP-202</div>
 <div style="border-top:.6mm solid #1d1a16;border-bottom:.6mm solid #1d1a16;margin:3mm 0;padding:2mm 0">
  <div style="font-family:Oswald;font-weight:700;font-size:21pt;letter-spacing:.08em;line-height:1.05">FLIGHT STATION<br>HANDBOOK</div>
  <div style="font-family:Oswald;font-size:10pt;letter-spacing:.25em;margin-top:1mm">No. 1 — PILOTS</div>
 </div>
 <div style="font-family:Oswald;font-size:12pt;letter-spacing:.1em">PODRĘCZNIK POKŁADOWY PILOTA</div>
 <div style="font-size:9pt;margin:1mm 0 3mm">stanowisko pierwszego i drugiego pilota</div>
 <div class="fig" style="margin:0 2mm"><svg viewBox="0 0 1600 900"><image href="{b64('/tmp/pod/okladka.png')}" width="1600" height="900"/></svg>
  <div class="cap">Widok ze stanowiska pierwszego pilota</div></div>
 <div style="font-family:Oswald;font-size:15pt;letter-spacing:.12em;margin-top:4mm">PBM-3D MARINER</div>
 <div style="font-size:8.5pt">łódź latająca patrolowa · Pacyfik, Wyspy Marshalla, 1944</div>
 <div style="margin-top:6mm"><span class="stamp">TYLKO DLA ZAŁOGI</span></div>
</div>
<div style="position:absolute;bottom:14mm;left:14mm;right:12mm;font-size:7.2pt;text-align:center;line-height:1.3">
 Niniejszy podręcznik opisuje stanowisko pilotów tak, jak działa ono w grze. Nazwy przełączników podano jak na tabliczkach w samolocie
 (po angielsku), numery na rysunkach są te same, które gra pokazuje w tabliczce nad kursorem („pulpit 26”, „tablica 6”).
</div>"""
add(okl, 'okladka')

# ---------- 2. spis + uwagi ----------
add("""
<h1>Uwagi wstępne<small>do pierwszego i drugiego pilota</small></h1>
<p>Mariner prowadzony jest przez dwóch pilotów. Wolanty i pedały obu foteli są sprzężone, dźwignie silników i wszystkie przełączniki są wspólne.
Rozruch silników, paliwo, osłony i temperatury prowadzi <b>mechanik pokładowy</b>. Gdy nikt nie siedzi przy jego tablicy, robi to mechanik komputerowy.
Kurs do sektora i z powrotem podaje <b>nawigator</b>, okręt nieprzyjaciela znajduje <b>operator radaru</b>, a meldunek do bazy wysyła <b>radiooperator</b>.
Pilot odpowiada za samolot i za to, żeby każdy z nich mógł zrobić swoje.</p>
<div class="note"><b class="t">ZASADA STANOWISKA</b>Nie ma „wchodzenia” w stanowisko. Każdy przełącznik można kliknąć, stojąc obok. Siadasz tylko po to, żeby
sterować: stery lotu działają wyłącznie u gracza siedzącego w fotelu pilota albo drugiego pilota.</div>
<h2>Spis treści</h2>
<table>
<tr><td class="n">I</td><td>Obsługa stanowiska w grze</td><td style="text-align:right">3</td></tr>
<tr><td class="n">II</td><td>Opis stanowiska: tablica przyrządów, pulpit, kwadrant, trymery (rys. 1–4)</td><td style="text-align:right">4</td></tr>
<tr><td class="n">III</td><td>Instalacje w skrócie</td><td style="text-align:right">11</td></tr>
<tr><td class="n">IV</td><td>Procedury normalne (listy kontrolne)</td><td style="text-align:right">12</td></tr>
<tr><td class="n">V</td><td>Autopilot</td><td style="text-align:right">15</td></tr>
<tr><td class="n">V-A</td><td>Łączność ATA, interkom, IFF, szyby, bombardowanie</td><td style="text-align:right">16</td></tr>
<tr><td class="n">VI</td><td>Procedury awaryjne</td><td style="text-align:right">18</td></tr>
<tr><td class="n">VII</td><td>Ograniczenia</td><td style="text-align:right">19</td></tr>
<tr><td class="n">VIII</td><td>Misja patrolowa: zadania pilotów</td><td style="text-align:right">19</td></tr>
<tr><td class="n">—</td><td>Karta skrótów (do wycięcia)</td><td style="text-align:right">20</td></tr>
</table>
<div class="note"><b class="t">OZNACZENIA</b>
<span class="pl">BOTH</span>, <span class="pl">FEATHER</span> — napis na tabliczce lub pozycja przełącznika.
<span class="key">U</span> — klawisz. <span class="ina">kursywą</span> — element jest w kabinie i daje się przełączyć, ale w tej wersji gry jeszcze nic nie robi
(w grze tabliczka ma dopisek „nieaktywny”).</div>
""")

# ---------- 3. obsługa ----------
add("""
<div class="sec">SEKCJA I</div><h1>Obsługa stanowiska w grze</h1>
<h2>Fotel</h2>
<p>Podejdź do fotela i naciśnij <span class="key">F</span>, żeby usiąść; drugie <span class="key">F</span> — wstajesz. Lewy fotel to pierwszy pilot, prawy drugi pilot.
Każdy fotel może zająć tylko jeden gracz (przydziela go host).</p>
<h2>Kursor i tabliczka</h2>
<p>W fotelu widzisz kursor myszy. Najedź nim na przełącznik, dźwignię albo przyrząd (do 1,25 m od oczu): nad kursorem pojawi się tabliczka
z nazwą, miejscem („pulpit 26”, „tablica 6”) i bieżącym stanem. Stojąc, celujesz środkiem ekranu.</p>
<table>
<tr><th>Mysz</th><th>Działanie</th></tr>
<tr><td><span class="key">LPM</span></td><td>przełącza / następna pozycja; przycisk chwilowy działa, póki trzymasz</td></tr>
<tr><td><span class="key">PPM</span></td><td>poprzednia pozycja</td></tr>
<tr><td>LPM + przeciągnij</td><td>dźwignie, pokrętła, koła trymerów; kółko w trakcie = dokładne ustawianie</td></tr>
<tr><td>kółko</td><td>przybliżenie widoku (pole widzenia 15–70°), środkowy przycisk = bez przybliżenia</td></tr>
<tr><td><span class="key">Alt</span> trzymany</td><td>rozglądanie się myszą</td></tr>
</table>
<p><b>Osłony.</b> Przełączniki chorągiewkowania (pulpit 17 i 21) są pod czerwoną klapką. Najpierw kliknij klapkę, żeby ją podnieść, potem przełącznik.
Zamknięcie klapki cofa przełącznik.</p>
<h2>Klawiatura w fotelu</h2>
<table>
<tr><td><span class="key">W</span>/<span class="key">S</span></td><td>wolant od siebie / do siebie</td><td><span class="key">A</span>/<span class="key">D</span></td><td>lotki</td></tr>
<tr><td><span class="key">Q</span>/<span class="key">E</span></td><td>pedały</td><td><span class="key">Shift</span>/<span class="key">Ctrl</span></td><td>przepustnice + / −</td></tr>
<tr><td><span class="key">1</span><span class="key">2</span><span class="key">3</span></td><td>dźwignie: lewy / prawy / oba</td><td><span class="key">Y</span>/<span class="key">H</span></td><td>obroty śmigieł + / −</td></tr>
<tr><td><span class="key">]</span>/<span class="key">[</span></td><td>klapy DOWN / UP, póki trzymasz</td><td><span class="key">T</span>/<span class="key">G</span></td><td>trymer wysokości: nos w górę / w dół</td></tr>
<tr><td><span class="key">Z</span>/<span class="key">X</span></td><td>trymer kierunku</td><td><span class="key">K</span></td><td>chorągiewka wybranego śmigła</td></tr>
<tr><td><span class="key">I</span></td><td>zapłon wybranego silnika OFF / BOTH</td><td><span class="key">U</span></td><td>„Mechanik, rozruch!” (wybrany silnik)</td></tr>
</table>
<p>Joystick: tylko osie drążka (lotki, ster wysokości). <span class="key">F1</span> pokazuje ściągawkę.</p>
<p style="font-size:8pt"><span class="key">`</span> albo <span class="key">8</span> — drążek myszą wł./wył. (<span class="key">Alt</span> = drążek stoi, rozglądasz się);
<span class="key">4</span> kotwica (na wodzie, &lt; 6 kt) · <span class="key">5</span> ponton · <span class="key">6</span> odcięcie liny · <span class="key">0</span> cała załoga do pontonu.</p>
<h2>Dwóch pilotów</h2>
<p>Obaj widzicie te same przyrządy; przy sprzecznych ruchach wygrywa ostatnia zmiana. Umówcie się głosem: <i>„Mam stery” — „Oddaję stery”</i>.</p>
""")

# ---------- 4. rys 1 (obrócony, cała strona) ----------
inst = [('INST_01',1),('INST_23',2),('INST_03',3),('INST_11',4),('INST_07',5),('INST_06',6),('INST_08',7),('X_8',8),('INST_35',9),('INST_36',10),
        ('INST_10',11),('INST_12',12),('INST_13',13),('INST_16',14),('INST_15',15),('INST_20',16),('INST_04',17),('X_18',18),('X_19',19),('INST_19',20),
        ('INST_21',21),('INST_22',22),('INST_02',23),('INST_24',24),('INST_05',25),('PIV_INST_26_knob',26),('INST_27',27),('INST_28',28),
        ('PIV_INST_29_knob',29),('INST_09',30),('INST_30',31),('INST_32',32),('INST_31',33),('INST_33',34),('X_35',35)]
zn = [(n, k, 0, 0) if n.startswith('X_') else (n, k, 0, -40) if k in (4, 22, 24, 11, 27, 26, 29) else (n, k, -46, -46) for n, k in inst]
figA = figura('/tmp/pod/figA.png', '/tmp/pod/figA.json', zn, 'Rys. 1 — Tablica przyrządów (widok z przodu). Lewa część: pierwszy pilot, prawa: drugi pilot', r=24, fs=27)
add(f"""<div style="position:absolute;left:3mm;top:13mm;width:184mm;height:122mm;transform-origin:0 0;transform:translate(122mm,0) rotate(90deg)">
<div class="sec" style="text-align:left">SEKCJA II — OPIS STANOWISKA</div>{figA}</div>""")

# ---------- 5. legenda rys 1 ----------
L1 = [
 (1,'Prędkościomierz pilota <span class="pl">AIR SPEED</span> (węzły)'),
 (2,'Zakrętomierz z kulką pilota <span class="pl">TURN &amp; BANK</span> (elektryczny)'),
 (3,'Wariometr pilota <span class="pl">RATE OF CLIMB</span> (×100 ft/min)'),
 (4,'Lampki wysokościomierza radiowego <span class="pl">BELOW / ON LIMIT / ABOVE</span>: czerwona — poniżej progu, bursztynowa — na progu (±10 ft), zielona — powyżej'),
 (5,'Ciśnienie ładowania L i P <span class="pl">MANIFOLD</span> (inHg)'),
 (6,'Żyrokompas autopilota <span class="pl">GYRO</span> z indeksem kursu; pokrętło = kurs AP'),
 ('7, 9','Obrotomierze lewego i prawego silnika <span class="pl">TACHOMETER</span> (×100 obr/min)'),
 (8,'<span class="ina">Gniazdo celownika torpedowego</span> (w grze bez funkcji)'),
 (10,'Synchroskop <span class="pl">SYNCHROSCOPE</span> — strzałka stoi, gdy obroty równe; obraca się w stronę <span class="pl">FAST</span>, gdy lewy kręci się szybciej'),
 (11,'Podciśnienie <span class="pl">SUCTION</span> (inHg) — poniżej ok. 3,2 żyroskopy dryfują'),
 (12,'Prędkościomierz 2. pilota'), (13,'Wysokościomierz 2. pilota z nastawą ciśnienia'),
 (14,'Zakrętomierz z kulką 2. pilota'), (15,'Wariometr 2. pilota'),
 (16,'Pokrętło progu wysokościomierza radiowego (0–500 ft)'),
 (17,'Wysokościomierz radiowy <span class="pl">RADIO ALT</span>; klik = zakres 0–400 / 0–4000 ft'),
 (18,'Blokada wyrzutników <span class="pl">RACK LOCK BOMB / TORP.</span> — dwie dźwignie: w górze <span class="pl">UNLOCK</span> (tak jest od startu), w dół trzyma ładunek. Gra pisze, dlaczego nic nie spadło'),
 ('19, 35','Lampy fluorescencyjne tablicy — włącza je <span class="pl">INSTRUMENT LIGHTS</span> (pulpit 6); w dzień nie ma efektu'),
 (20,'Wysokościomierz pilota <span class="pl">ALTIMETER</span>; pokrętło = nastawa ciśnienia (okienko inHg)'),
 (21,'Kompas zdalny pilota (elektryczny)'),
 (22,'<span class="ina">Ręczny przełącznik drzwi komór bombowych</span>'),
 (23,'Sztuczny horyzont pilota (z pompy podciśnienia)'),
 (24,'Gałka awaryjnego zrzutu bomb — wyrzuca salwę (przy blokadzie 18 w położeniu UNLOCK)'),
 (25,'Zegar <span class="pl">CLOCK</span>, pokrętło nastawy'),
 (26,'Blokada żyroskopu kursu autopilota <span class="pl">CAGED / UNCAGED</span>'),
 (27,'Zawory prędkości serw autopilota: lotki, ster wysokości, ster kierunku'),
 (28,'Horyzont autopilota'), (29,'Blokada horyzontu autopilota <span class="pl">CAGED / UNCAGED</span>'),
 (30,'Położenie klap <span class="pl">WING FLAPS</span> (0–40°)'),
 (31,'Termometr powietrza <span class="pl">AIR TEMP</span> (°C)'),
 (32,'Kompas zdalny 2. pilota'),
 (33,'Ciśnienie oleju autopilota <span class="pl">OIL PRESS</span> — jest, gdy pracuje silnik'),
 (34,'Kompas magnetyczny (zapasowy, bez prądu)'),
]
def tab(rows, fs=None):
    st = f' style="font-size:{fs}"' if fs else ''
    return f'<table{st}>' + ''.join(f'<tr><td class="n">{n}</td><td>{t}</td></tr>' for n, t in rows) + '</table>'
add(f"""<h2 style="margin-top:0">Rys. 1 — tablica przyrządów: objaśnienia</h2><div style="font-size:8.6pt">{tab(L1[:17]).replace('<table>','<table style="font-size:7.8pt">')}</div>""")
add(f"""<h2 style="margin-top:0">Rys. 1 — objaśnienia, ciąg dalszy</h2><div style="font-size:8.6pt">{tab(L1[17:]).replace('<table>','<table style="font-size:7.8pt">')}</div>
<div class="note"><b class="t">PRZYRZĄDY ELEKTRYCZNE</b>Zakrętomierze, wysokościomierz radiowy, termometr, kompasy zdalne i wskaźnik klap potrzebują prądu:
wyłącznik <span class="pl">pulpit 12</span> (przyrządy elektryczne pilotów) włączony, obwód U2 u mechanika i przetwornica <span class="pl">INVERTER</span> (30 u mechanika). Gdy przyrządy elektryczne zamarły — sprawdź wszystkie trzy; po awarii przetwornicy mechanik daje OFF na 10 s i znów ON.</div>""")


# ---------- 6. rys 2 pulpit ----------
ped = [1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18,19,20,21,22,23,24,25,26,27,28,29,30,31,32,33]
import re as _re
_pb = json.load(open('/tmp/pod/figB.json'))['pts']
def _ped(n):
    for pat in (rf'^PIV_PED_{n:02d}_(control|pull)(_1)?$', rf'^PIV_PED_{n:02d}_', rf'^PED_{n:02d}'):
        for kk in _pb:
            if _re.match(pat, kk): return kk
    raise SystemExit(f'brak PED_{n}')
znB = [(_ped(n), n, 0, 0) for n in ped]
figB = figura('/tmp/pod/figB.png', '/tmp/pod/figB.json', znB, 'Rys. 2 — Pulpit środkowy (widok z góry, od strony foteli)', r=21, fs=23)
add(f'<div style="margin:0 4mm">{figB}</div><p style="font-size:7.8pt;margin-top:2mm">Pulpit stoi między fotelami; obaj piloci sięgają do niego równie wygodnie. '
    'Koła trymerów (A, B, C — rys. 4) są u podstawy pulpitu. Dźwignie silników nie są na pulpicie: wiszą nad głowami pilotów (rys. 3).</p>')

L2 = [
 (1,'Zapłon <span class="pl">IGNITION</span> L i P: <span class="pl">OFF / L / R / BOTH</span>; środkowa gałka <span class="pl">PULL OFF</span> wyciągnięta odcina zapłon obu silników'),
 (2,'Nadajnik ATA: kanał 1–4, rodzaj emisji <span class="pl">TONE / CW / VOICE</span>, zasilanie <span class="pl">TRANS. POWER</span> (sekcja V-A)'),
 (3,'Lampki poziomu paliwa <span class="pl">FUEL LEVEL WARNING</span>: skrzydła L/P, komory L/P i trzy kadłubowe; zapalają się przy 10 % zbiornika. Lampki komór świecą tylko w próbie (24)'),
 (4,'Światła rozpoznawcze (4 kolory): <span class="pl">ON / OFF / SIGNAL</span> (SIGNAL świeci przy wciśniętym kluczu 16)'),
 (5,'Wycieraczki L, P'), (6,'<span class="pl">INSTRUMENT LIGHTS</span> — lampy fluorescencyjne tablicy (rys. 1: 19 i 35)'),
 (7,'Przełącznik śmigła L, dźwigienka w cztery strony: w górę <span class="pl">AUTOMATIC</span>, w dół <span class="pl">MANUAL</span> (stały skok), w bok <span class="pl">DEC / INC R.P.M.</span>'),
 (8,'Bezpiecznik termiczny śmigła L — wyskakuje po ok. 20 s ciągłego INC/DEC; wciśnij, żeby skasować'),
 (9,'<span class="pl">LOWER PANEL LIGHTS</span> — podświetlenie pulpitu (pokrętło)'),
 (10,'Gniazda <span class="pl">UTILITY</span> 1. i 2. pilota — kombinezony grzewcze, każdy osobno (15 A)'),
 (11,'<span class="pl">PILOT SPOTLIGHT</span> — jasność reflektorka 1. pilota'),
 (12,'Wyłączniki automatyczne: reflektory lądowania, światła zewnętrzne, <span class="pl">PANEL LIGHTS</span>, przyrządy elektryczne pilotów, <span class="pl">TORP. LEADS</span> (bez niego torpedy nie lecą)'),
 (13,'Klucz odpalania torped — w gnieździe widać go tylko wtedy, gdy włożony'), (14,'Zrzut torped L, P (pod osłonami)'),
 (15,'Interkom: suwak 1–4 (kto jest na radiostacji ATA, a kto na interkomie, domyślnie 3), <span class="pl">RECEIVER B</span> OUT/IN, <span class="pl">RADIOMAN RECALL</span>, dwie gałki głośności'),
 (16,'Klucz sygnałowy świateł rozpoznawczych'),
 (17,'Chorągiewkowanie śmigła L <span class="pl">FEATHER</span> — pod osłoną'),
 (18,'Światła zewnętrzne: reflektory lądowania L/P <span class="pl">UP / OFF / DOWN</span> (wysuwają się ok. 5 s), światła sekcji i szyku <span class="pl">BRT / OFF / DIM</span> ze wspólnym <span class="pl">ON / OFF / FLASH</span>, kotwiczne, pozycyjne skrzydeł i ogona'),
 (19,'Przelicznik torpedowy: jasność podziałki i wyłącznik <span class="pl">ALT / ON</span>'),
 (20,'<span class="pl">GYROPILOT</span> — uchwyt sprzęgła autopilota: wciśnięty OFF, wyciągnięty ON'),
 (21,'Chorągiewkowanie śmigła P <span class="pl">FEATHER</span> — pod osłoną'),
 (22,'Zrzut flar 1, 2 <span class="pl">SAFE / ZRZUT</span> — po 4 flary na spadochronie, świecą 3 min'), (23,'Filtr radia <span class="pl">VOICE / BOTH / RANGE</span>'),
 (24,'Próba lampek paliwa <span class="pl">TEST / NORMAL</span> (trzymaj)'),
 (25,'Wyłączniki automatyczne (guziki PUSH ON): zrzut flar, grzanie rurki Pitota L i P, przelicznik torpedowy, silnik klap. Wysunięty = obwód odcięty'),
 (26,'Klapy <span class="pl">WING FLAPS</span>: <span class="pl">UP / OFF / DOWN</span>'),
 (27,'Przełącznik śmigła P (jak 7)'), (28,'Bezpiecznik termiczny śmigła P (jak 8)'),
 (29,'Wyłącznik autopilota <span class="pl">OFF / ON</span>'),
 (30,'<span class="pl">UPPER PANEL LIGHTS</span> — podświetlenie góry pulpitu i tablicy'), (31,'<span class="pl">CO-PILOT SPOTLIGHT</span> — jasność reflektorka 2. pilota'),
 (32,'Klucz odpalania bomb (uzbraja bomby)'), (33,'Kamera torpedowa'),
 ('34, 35','Zaślepki (P.D.I. i celownik bombowy): piloci nic tu nie włączają, prąd daje bombardier'),
]
add(f'<h2 style="margin-top:0">Rys. 2 — pulpit środkowy: objaśnienia</h2>{tab(L2[:17], "7.8pt")}')
add(f'<h2 style="margin-top:0">Rys. 2 — objaśnienia, ciąg dalszy</h2>{tab(L2[17:], "7.8pt")}')

# ---------- 8. rys 3 i 4 ----------
znC = [('PIV_QUAD_throttle_L', 1, -150, 40), ('PIV_QUAD_throttle_R', 2, 150, 40), ('PIV_QUAD_prop_L', 3, -170, -40), ('PIV_QUAD_prop_R', 4, 170, -40),
       ('PIV_QUAD_friction', 5, 0, 150), ('QUAD_ARA_1', 6, -190, 0), ('QUAD_ARA_2', 6, 190, 0)]
figC = figura('/tmp/pod/figC.png', '/tmp/pod/figC.json', znC, 'Rys. 3 — Kwadrant sufitowy (widok z fotela, w górę)', r=24, fs=27)
znD = [('TRIM_elev_hub', 'A', 0, 0), ('TRIM_ail_hub', 'B', 0, 0), ('TRIM_rud_hub', 'C', 0, 0)]
figD = figura('/tmp/pod/figD.png', '/tmp/pod/figD.json', znD, 'Rys. 4 — Koła trymerów u podstawy pulpitu', r=34, fs=38)
add(f"""<div style="display:flex;gap:4mm;align-items:flex-start"><div style="flex:0 0 52mm">{figC}</div><div>
<h3 style="margin-top:0">Rys. 3 — kwadrant sufitowy</h3>
<table><tr><td class="n">1, 2</td><td>Przepustnice L i P (duże gałki). Do przodu = więcej mocy.</td></tr>
<tr><td class="n">3, 4</td><td>Regulatory obrotów śmigieł L i P (gałki „p”), 1200–2800 obr/min.</td></tr>
<tr><td class="n">5</td><td><span class="ina">Gałka i sprzęgło tarcia dźwigni</span></td></tr>
<tr><td class="n">6</td><td><span class="ina">Odbiorniki radiokompasu ARA 1 i 2</span></td></tr></table>
<p style="font-size:8pt">Dźwignie wiszą nad głowami pilotów, między fotelami. Radiokompas pilotów jeszcze nie działa — do bazy prowadzi radiooperator
(radionamiernik) albo operator radaru.</p></div></div>
{figD}
<table><tr><td class="n">A</td><td>Trymer steru wysokości — koło przy pilocie (<span class="key">T</span> nos w górę, <span class="key">G</span> w dół)</td></tr>
<tr><td class="n">B</td><td>Trymer lotek — koło przy pilocie (tylko myszą)</td></tr>
<tr><td class="n">C</td><td>Trymer steru kierunku — koło przy drugim pilocie (<span class="key">Z</span>/<span class="key">X</span>)</td></tr></table>
<p style="font-size:8pt">Koło kręcisz, przeciągając je myszą. Wartość trymera widać na tabliczce nad kursorem (np. „nos w górę 20%”).</p>""")

# ---------- 9. instalacje ----------
add("""
<div class="sec">SEKCJA III</div><h1>Instalacje w skrócie</h1>
<p>To, co pilot musi wiedzieć. Szczegóły ma podręcznik mechanika (Nr 2).</p>
<h3>Prąd 24 V</h3><p>Dwie prądnice ładują powyżej ok. 1300 obr/min silnika, do tego akumulator i agregat. Bez prądu nie działają: silnik klap, pompy przetłaczające,
autopilot, przyrządy elektryczne, interkom i rozrusznik (potrzebne co najmniej 20 V). Wyłączniki obwodów (U1–U11, L1–L11) ma mechanik.</p>
<h3>Podciśnienie</h3><p>Pompy na obu silnikach zasilają horyzonty, żyrokompas i autopilota. Spadek poniżej ok. 3,2 inHg (przyrząd 10) — żyroskopy zaczynają dryfować.</p>
<h3>Paliwo</h3><p>Każdy silnik ma pompę napędzaną; gdy padnie, mechanik przestawia zawór silnika na <span class="pl">HULL TANK</span> i karmi go pompa przetłaczająca.
Bez ciśnienia paliwa silnik dławi się na większym gazie. Ile paliwa zostało — pokazują lampki pulpitu 3 (próba: 24); dokładnie wie mechanik.</p>
<h3>Olej</h3><p>Przy wycieku ciśnienie spada, temperatura rośnie; ok. minuty pracy bez oleju zaciera silnik na zawsze.</p>
<h3>Śmigła Curtiss Electric</h3><p>Dźwigienka 7/27: w górę <span class="pl">AUTOMATIC</span> — regulator trzyma obroty z kwadrantu (normalna praca);
w dół <span class="pl">MANUAL</span> — skok stoi; w bok <span class="pl">INC R.P.M. / DEC R.P.M.</span> — ręczna zmiana skoku, póki trzymasz.
Po ok. 20 s ciągłej zmiany wyskakuje bezpiecznik 8/28. Chorągiewka (17/21) ustawia łopaty w linii lotu, śmigło staje.</p>
<h3>Klapy</h3><p>Elektryczne, 0–40°, pełny skok ok. 12 s. <span class="pl">DOWN</span>/<span class="pl">UP</span> ruszają klapy, <span class="pl">OFF</span> zatrzymuje je w miejscu.
Położenie odczytuj z przyrządu 9. Wyłącznik silnika klap: pulpit 25 (WING FLAP).</p>
<h3>Wysokościomierz radiowy</h3><p>Pokazuje wysokość nad wodą. Ustaw próg (16) np. na 50 ft: przy podejściu zielona lampka (4) gaśnie, a zapala się bursztynowa i czerwona.</p>
<div class="note"><b class="t">MECHANIK MELDUJE</b>Meldunki mechanika (także komputerowego) pojawiają się na dole ekranu, np. <i>„Mechanik: lewy — spada ciśnienie oleju, 18 psi”</i>.
Czytaj je zawsze — to pierwszy objaw awarii.</div>
""")

# ---------- 10–12. procedury ----------
add("""
<div class="sec">SEKCJA IV</div><h1>Procedury normalne</h1>
<p>Misja zaczyna się na wodzie przy tenderze z <b>zimnego samolotu</b>: wszystko wyłączone, szyna bez prądu, silniki stoją, żyroskopy leżą. Wiersz <b>TY</b> u góry ekranu prowadzi krok po kroku. <span class="key">F9</span> wraca do zimnego samolotu, <span class="key">F2</span> w trakcie lotu = szybki start z pracującymi silnikami (do prób).</p>
<h2>A. Przed rozruchem</h2>
<ol class="chk">
<li>Kto steruje: <i>„Mam stery”</i>. Drugi pilot czyta listę.</li>
<li>Chorągiewki 17 i 21 — <span class="pl">NORMAL</span>, klapki zamknięte.</li>
<li>Dźwigienki śmigieł 7 i 27 — w górę, <span class="pl">AUTOMATIC</span>; bezpieczniki 8 i 28 wciśnięte.</li>
<li>Wyłączniki pulpitu 12 i 25 — włączone / wciśnięte (tak są w zimnym samolocie).</li>
<li>Przepustnice — lekko otwarte (ok. 10%); obroty — 2800.</li>
<li>Zapłon <span class="pl">PULL OFF</span> — wciśnięty.</li>
<li>Czekaj na prąd: mechanik włącza akumulatory i <b>agregat</b> (linka rozrusznika za dźwigarem; z samych akumulatorów silnik się nie obróci).</li>
</ol>
<h2>B. Rozruch silników</h2>
<ol class="chk">
<li>Zapłon silnika L — <span class="pl">BOTH</span> (lub <span class="key">1</span> i <span class="key">I</span>).</li>
<li><b>Mechanik komputerowy:</b> wybierz silnik (<span class="key">1</span>) i naciśnij <span class="key">U</span>. Mechanik sam włącza akumulatory, szyny i paliwo, daje pompkę i rozrusznik, rozruch trwa kilka sekund.<br>
<b>Mechanik — gracz:</b> zawołaj głosem <i>„Rozruch lewego!”</i>. <span class="key">U</span> wtedy nie działa — rozrusznik i pompkę obsługuje mechanik.</li>
<li>Czekaj na meldunek <i>„lewy zaskoczył”</i>. Obroty (8) rosną, ciśnienie oleju i paliwa melduje mechanik.</li>
<li>To samo dla silnika P (<span class="key">2</span>, <span class="key">U</span>). Uruchamiaj po jednym silniku.</li>
<li>Przepustnice — wolne obroty; po chwili oba amperomierze u mechanika ładują.</li>
</ol>
<div class="note"><b class="t">GDY NIE ZASKOCZY</b>Mechanik powie dlaczego: <i>zapłon wyłączony</i> (1 albo <span class="pl">PULL OFF</span>), <i>brak paliwa</i> (zawór u mechanika: HULL TANK),
<i>zalany</i> (odczekać), <i>śmigło w chorągiewce</i> (17/21 na NORMAL), <i>za mało prądu</i>. Zatartego silnika nie da się uruchomić.</div>
<h2>C. Przed startem</h2>
<ul class="chk">
<li>Klapy — <span class="pl">DOWN</span> do 20° (ok. 6 s, przyrząd 9), potem <span class="pl">OFF</span>.</li>
<li>Trymer wysokości — lekko nos w górę (ok. 10–20%).</li>
<li>Wysokościomierze 13 i 19 — nastawa 29.92; próg wys. radiowego — 50 ft.</li>
<li>Załoga na stanowiskach, mechanik gotów (głosem).</li>
</ul>
""")
add("""
<h2 style="margin-top:0">D. Start z wody</h2>
<ol class="chk">
<li>Nos pod wiatr (wiatr 070°, 12 kt — pasat). Ster kierunku działa dopiero przy mocy.</li>
<li>Obie przepustnice płynnie do przodu do pełnej mocy: <b>49 inHg, 2800 obr/min</b> (przyrządy 7 i 8).</li>
<li>Wolant lekko do siebie. Nos wchodzi na falę — to <b>„garb”</b> oporu (ok. 10–15 s). Nie walcz z nim, pozwól łodzi wybrać trym.</li>
<li>Gdy łódź wejdzie na redan (ślizg), opór spada, prędkość rośnie. Trzymaj nos <b>4–5° nad horyzontem</b> (sztuczny horyzont);
przy ok. <b>8,5°</b> kadłub zaczyna galopować (instrukcja samolotu, rys. 36–37) — wtedy lekko oddaj.</li>
<li>Przy ok. 70–80 kt łagodnie ściągnij: oderwanie. Rozbieg trwa ok. <b>28 / 38 / 44 s</b> przy 44 / 50 / 56 tys. lb.</li>
<li>Nad wodą przyspiesz do 100 kt, klapy <span class="pl">UP</span> (zawsze poniżej 108 kt), potem <span class="pl">OFF</span>.</li>
</ol>
<div class="note warn"><b class="t">UWAGA</b>Zbyt mocne ściągnięcie na redanie albo przyziemienie z przechyleniem może urwać pływak.
Galopowanie gasisz, oddając wolant do 4–5°, nie ściągając mocniej.</div>
<h2>E. Wznoszenie i przelot</h2>
<ol class="chk">
<li>Moc wznoszenia: ok. <b>38,5 inHg, 2400 obr/min</b> (bez limitu czasu), prędkość 120 kt (ok. 700 ft/min przy 50 000 lb).</li>
<li>Na wysokości: przepustnice do mocy przelotowej, obroty niżej. Przykład z prób: <b>ok. 33,5 inHg, 2150 obr/min → ok. 140 kt</b> w locie poziomym na 1500 ft.</li>
<li>Wytrymuj samolot (A, B, C), aż leci sam.</li>
<li>Temperatury, osłony silników i paliwo prowadzi mechanik. Pytaj go o stan co kilkanaście minut.</li>
<li>Wysokość patrolu uzgodnij z operatorem radaru: wyżej = dalej sięga radar (horyzont radarowy), ale okręt trudniej wypatrzyć z okna.</li>
</ol>
<h2>F. Kurs od nawigatora</h2>
<p>Nawigator podaje kurs kompasowy. Leć według żyrokompasu (6) albo kompasu zdalnego (21/32); kompas magnetyczny (33) jest zapasowy i chwiejny.
Po każdej zmianie kursu potwierdź głosem: <i>„Kurs 245, przyjąłem”</i>.</p>
""")
add("""
<h2 style="margin-top:0">G. Podejście i wodowanie</h2>
<ol class="chk">
<li>Załoga na stanowiskach do wodowania (głosem). Mechanik: mieszanka <span class="pl">AUTO RICH</span>, sprężarka <span class="pl">LOW</span>, osłony zamknięte.</li>
<li>Śmigła <span class="pl">AUTOMATIC</span>, obroty ok. <b>2250</b>.</li>
<li>Podejście: <b>120 kt</b>, aż jesteś gotów do wypuszczenia klap.</li>
<li>Prędkość poniżej <b>108 kt</b> — klapy <span class="pl">DOWN</span> 20–30°.</li>
<li>Ślizg z klapami: <b>95–100 kt</b>, nigdy mniej niż 95 kt aż do wyrównania.</li>
<li>Wodowanie z mocą: opadanie najwyżej <b>200 ft/min</b> (wariometr 3/15). Samolot ma lecieć, nie „przepadać” — z ok. 20 ft spadnie na wodę.</li>
<li>Bursztynowa / czerwona lampka 11 — jesteś przy progu wysokościomierza radiowego. Wyrównaj.</li>
<li>Po przyziemieniu dalej „leć” samolotem; nie ściągaj wolantu, bo łódź znów się oderwie. Przepustnice — wolne obroty.</li>
<li>Klapy <span class="pl">UP</span>. Kołuj do bazy (tender). Misja kończy się, gdy stoisz bliżej niż 5 km od bazy, poniżej 10 kt.</li>
</ol>
<div class="note"><b class="t">NIEUDANE PODEJŚCIE</b>Zanim dasz pełną moc, przestaw trymer wysokości na nos w dół. Z trymerem na zero lub nos w górę samolot przy pełnej mocy
gwałtownie zadziera nos i może przeciągnąć.</div>
<h2>H. Zatrzymanie silników</h2>
<ol class="chk">
<li>Silniki na wolnych obrotach ok. 600–800 obr/min, aż mechanik zgłosi głowice poniżej 150 °C.</li>
<li>Mechanik: mieszanka <span class="pl">IDLE CUT-OFF</span> — silnik gaśnie.</li>
<li>Zapłon L i P — <span class="pl">OFF</span>.</li>
</ol>
""")

# ---------- 13. autopilot ----------
add("""
<div class="sec">SEKCJA V</div><h1>Autopilot<small>Sperry A-3 (uproszczony)</small></h1>
<p>Autopilot trzyma kurs nastawiony indeksem na żyrokompasie (6) i pochylenie z chwili włączenia, siłą najwyżej jednego pilota (od 115 kt mocniej pracuje sterem wysokości). Działa przez serwa hydrauliczne na lotkach, sterze wysokości i sterze kierunku.</p>
<h3>Warunki</h3>
<ul class="chk">
<li>Pracuje co najmniej jeden silnik — ciśnienie oleju autopilota (33) powyżej 100 psi.</li>
<li>Podciśnienie (11) w normie, prąd, obwód autopilota u mechanika.</li>
</ul>
<h3>Włączenie</h3>
<ol class="chk">
<li>Samolot w locie poziomym, wytrymowany, na żądanym kursie.</li>
<li>Pokrętło żyrokompasu (6) — indeks na obecny kurs.</li>
<li>Blokady żyroskopów 26 i 29 — <span class="pl">UNCAGED</span>.</li>
<li>Zawory prędkości serw (27, trzy pokrętła) — otwórz ok. <b>1,5 obrotu</b> każdy. Mniej = słabsza, wolniejsza reakcja; więcej nic nie zmienia.</li>
<li><span class="pl">GYROPILOT</span> (pulpit 20) — wyciągnij uchwyt (<span class="pl">ON</span>).</li>
<li>Wyłącznik autopilota (pulpit 29) — <span class="pl">ON</span>. Puść wolant.</li>
</ol>
<h3>W locie</h3>
<p>Zmiana kursu: obróć pokrętło na żyrokompasie — samolot sam przechyli się do zakrętu (najwyżej ok. 17°) i wyjdzie na nowy kurs.
Wysokości autopilot nie zmienia: trzyma pochylenie, więc po zmianie mocy samolot zacznie się wznosić albo opadać.</p>
<h3>Wyłączenie</h3>
<p>Wyłącznik 29 — <span class="pl">OFF</span>, potem przejmij stery. Autopilot wyłącza się sam, gdy zniknie prąd, ciśnienie oleju albo podciśnienie,
albo gdy zablokujesz (<span class="pl">CAGED</span>) któryś żyroskop.</p>
<div class="note warn"><b class="t">UWAGA</b>Przy awarii pompy podciśnienia (meldunek mechanika) nie ufaj autopilotowi ani horyzontom. Leć na kompasie zdalnym i zakrętomierzu.</div>
""")

# ---------- 13a. łączność, IFF, szyby, bombardowanie (2026-12-19) ----------
add("""
<div class="sec">SEKCJA V-A</div><h1>Łączność, IFF, szyby<small>i bombardowanie z celownikiem</small></h1>
<h3>Nadajnik ATA (pulpit 2)</h3>
<p>Głos między samolotami i z bazą, „na wzrok” (zasięg rośnie z wysokością). Warunki: <span class="pl">TRANS. POWER</span> <span class="pl">ON</span>, rodzaj emisji
<span class="pl">VOICE</span>, obwód L8 u mechanika i radio pilotów (MAIN BUS 10), głośność w górę, a suwak interkomu (15) stawia Cię na radiostacji.
Sami mówicie przez Discord; w grze słychać drugą stronę — tylko w fotelach pilotów.
Kanał <b>1</b> wieża: zgoda na start, <b>ciśnienie (QNH)</b>, zgoda na wodowanie z wiatrem i morzem · <b>2</b> patrol: wiadomości i ostrzeżenia ·
<b>3</b> tender: boja · <b>4</b> awaryjny.</p>
<div class="note"><b class="t">WYSOKOŚCIOMIERZE</b>Każdego dnia ciśnienie jest inne (29,72–30,12 inHg; w rozkazie i od wieży). Nastaw je pokrętłami 13 i 20 —
przy złej nastawie wysokościomierz kłamie o ok. 1000 ft na każdy 1 inHg.</div>
<h3>Interkom (pulpit 15 i skrzynki przy fotelach)</h3>
<p><b>Suwak 1–4</b> mówi, kto z pilotów jest na interkomie, a kto na radiostacji ATA: 1 — pierwszy pilot na ATA; 2 — drugi pilot na ATA;
3 (domyślnie) — obaj na interkomie i słychać też ATA; 4 — obaj tylko na interkomie. Pilot na ATA nie słyszy załogi i nie nadaje przyciskiem na wolancie.
<span class="pl">RADIOMAN RECALL</span> = brzęczyk tylko u radiooperatora; <span class="pl">RECEIVER B</span> (IN) daje w słuchawkach to, co słyszy radiooperator.
Przy każdym fotelu na burcie jest skrzynka interkomu: gałka głośności i wtyczki — bez wtyczki słuchawek nie słychać ARA ani brzęczyka,
bez mikrofonu przycisk na wolancie nie nadaje. Zasilanie: obwód L8 mechanika.</p>
""")
add("""
<div class="sec">SEKCJA V-A (ciąg dalszy)</div>
<h3 style="margin-top:0">IFF (prawa ściana)</h3>
<ol class="chk"><li>Osłony w górę, przełącznik 1 (zasilanie) i 2 (nadawanie) <span class="pl">ON</span>, obwód L9 u mechanika.</li>
<li>Tryb = <b>kod dnia z rozkazu</b>. Wracając, ok. 25 Mm od bazy baza sprawdza odpowiedź — bez niej alarm i tender w gotowości.</li>
<li>Przełącznik 3 <span class="pl">DESTRUCT</span> niszczy urządzenie (przed wodowaniem awaryjnym na wrogich wodach). Nie da się go odkręcić.</li></ol>
<h3>Szyby i rurka Pitota</h3>
<p>Przy rozbiegu szybę zalewa woda — wycieraczki (5). W chmurze poniżej 0 °C szron: zdejmuje go ciepłe powietrze z nagrzewnicy mechanika przez wywietrznik
na <b>prawej</b> burcie (otwarty — szybciej). Grzania szyb prądem w PBM-3D nie ma.
Tam też zamarza rurka Pitota — prędkościomierz opada do zera. Są dwie rurki: lewa dla pierwszego, prawa dla drugiego pilota, każda z własnym wyłącznikiem (pulpit 25).
Włącz je przed wejściem w chmurę. W zimnie kombinezony grzewcze do gniazd UTILITY (10).</p>
<h3>Bombardowanie z celownikiem</h3>
<p>Celownik włącza bombardier (<span class="pl">MASTER</span> na tablicy bomb; miejsca 34 i 35 na pulpicie to zaślepki). Wy wkładacie klucz bomb (32) i dbacie, żeby
blokada <span class="pl">RACK LOCK BOMB</span> (tablica 18) była w górze (UNLOCK). Bombardier w dziobie zaznacza cel. Na dole ekranu pilota
pojawia się zegar <b>P.D.I.</b>: wskazówka w prawo = skręć w prawo, aż stanie na środku. Leć prosto i równo; celownik sam otworzy drzwi komór
i zrzuci parę bomb (4 bomby = 2 podejścia). Minięcie celu o ponad 400 m w bok — bez zrzutu.</p>
""")

# ---------- 14. awarie ----------
add("""
<div class="sec">SEKCJA VI</div><h1>Procedury awaryjne</h1>
<p style="font-size:8pt">Awarie losowe (gdy prowadzący test je włączył): pierwsza po 4–10 min, potem co 7–15 min, najwyżej trzy naraz. Pożar w kadłubie, wodę w kadłubie i korbę klap opisuje podręcznik Nr 5.</p>
<table style="font-size:7.3pt;line-height:1.2">
<tr><th>Awaria</th><th>Objaw</th><th>Co zrobić</th></tr>
<tr><td>Wyciek oleju L/P</td><td>spada ciśnienie oleju, rośnie temperatura</td><td>zdjąć moc, zchorągiewkować, zapłon OFF — zanim się zatrze (ok. 1 min bez oleju)</td></tr>
<tr><td>Pompa paliwa L/P</td><td>ciśnienie paliwa spada, silnik się dławi</td><td>mechanik: zawór silnika na <span class="pl">HULL TANK</span></td></tr>
<tr><td>Prądnica L/P</td><td>jedna prądnica nie ładuje</td><td>nic, jeśli druga działa; obie — wyłączyć co zbędne</td></tr>
<tr><td>Pompa podciśnienia</td><td>podciśnienie &lt; 3,2 inHg, horyzonty dryfują</td><td>kompas zdalny i zakrętomierz; autopilotowi nie ufać</td></tr>
<tr><td>Regulator śmigła L/P</td><td>obroty uciekają ponad 2950 (powyżej 3100 silnik się zużywa)</td><td><span class="pl">DEC R.P.M.</span> kilka sekund, potem <span class="pl">MANUAL</span> albo chorągiewka</td></tr>
<tr><td>Silnik klap</td><td>wyskakuje wyłącznik silnika klap (pulpit 25) przy ruchu klap</td><td>wcisnąć go, klapy krokami albo wodować bez klap</td></tr>
<tr><td>Wyciek paliwa</td><td>jeden zbiornik kadłubowy traci ok. 80 gal/h</td><td>mechanik zużywa najpierw ten zbiornik; skrócić lot</td></tr>
<tr><td>Przetwornica</td><td>przyrządy elektryczne (kompas zdalny, ciśnienia) stoją</td><td>mechanik: <span class="pl">INVERTER</span> na OFF na 10 s i znów ON</td></tr>
<tr><td>Silnik zgasł</td><td>meldunek <i>„silnik … zgasł”</i>, obroty spadają</td><td>lot na jednym silniku (niżej); mechanik szuka przyczyny i uruchamia</td></tr>
<tr><td>Iskrownik L/P</td><td>silnik gorzej pracuje na BOTH, gaśnie na L</td><td>zapłon tego silnika na <span class="pl">R</span></td></tr>
<tr><td>Pożar silnika</td><td>płomień i dym za gondolą</td><td>chorągiewka, zapłon OFF; mechanik zawór OFF. Minuta pełnego ognia = skrzydło odpada (Nr 5)</td></tr>
<tr><td>Klapy &gt; 108 kt</td><td><i>„Klapy drgają!”</i></td><td>zwolnić / schować; powyżej 110 kt zaczynają się niszczyć (115 kt po ok. 6 s, 125 kt po ok. 2 s)</td></tr>
</table>
<h2>Lot na jednym silniku</h2>
<ol class="chk">
<li>Ustal, który silnik: obroty (8), ciśnienie ładowania (7), meldunek mechanika. <i>„Lewy stoi!”</i></li>
<li>Pedał w stronę pracującego silnika, utrzymaj kierunek, prędkość nie mniej niż 100 kt.</li>
<li>Przepustnica uszkodzonego — zamknięta.</li>
<li>Podnieś klapkę i włącz chorągiewkę (17 lub 21) — albo wybierz silnik i <span class="key">K</span>. Śmigło staje.</li>
<li>Zapłon uszkodzonego — <span class="pl">OFF</span>. Wytrymuj ster kierunku (C).</li>
<li>Pracujący silnik — moc wg potrzeby, mechanik pilnuje temperatur. Zawiadom bazę przez radiooperatora, wracaj.</li>
</ol>
<div class="note"><b class="t">POWRÓT Z CHORĄGIEWKI</b>Chorągiewka (17/21) — <span class="pl">NORMAL</span>, potem rozruch jak w IV-B. Ze śmigłem w chorągiewce mechanik nie uruchomi silnika.</div>
""")

# ---------- 15. ograniczenia + misja ----------
add("""
<div class="sec">SEKCJA VII</div><h1>Ograniczenia</h1>
<table>
<tr><td>Prędkość nieprzekraczalna</td><td><b>210 kt</b> — powyżej o ok. 25% flatter</td></tr>
<tr><td>Klapy wypuszczone</td><td>do <b>108 kt</b></td></tr>
<tr><td>Przeciągnięcie bez mocy, klapy wypuszczone</td><td>ok. 65 kt (38 000 lb) — 79 kt (56 000 lb)</td></tr>
<tr><td>Moc startowa</td><td>49 inHg, 2800 obr/min · <b>najwyżej 5 min</b> (meldunek po 4); dalej moc spada od razu o ok. 6 % na minutę, a po 5 min silnik się zaciera</td></tr>
<tr><td>Moc bojowa / ciągła</td><td>40,5 / 2600 najwyżej 5 min więcej, potem zatarcie po 10 min · <b>38,5 / 2400 bez limitu</b> (HIGH: 41,5 i 39,5)</td></tr>
<tr><td>Głowice cylindrów</td><td>218–235 °C najwyżej godzinę, powyżej 235 °C (248 °C na mocy startowej) silnik się zużywa</td></tr>
<tr><td>Przeciążenie</td><td>ok. 2,5 g przy 50 000 lb — powyżej skrzydło gnie się trwale, ok. 3,8 g pęka</td></tr>
<tr><td>Przechylenie do 60°</td><td>tylko przy masie do 48 000 lb</td></tr>
<tr><td>Wodowanie</td><td>opadanie ≤ 200 ft/min, skrzydła poziomo</td></tr>
</table>
<div class="sec" style="margin-top:3mm">SEKCJA VIII</div><h1>Misja patrolowa: zadania pilotów</h1>
<p>Na ekranie jest wiersz <span class="pl">MISJA</span> z bieżącym etapem. Rozkaz przychodzi na początku lotu, np.:
<i>„patrol w sektorze 240° od bazy, 90 km (±15 km)”</i>. Pod nim wiersz <span class="pl">TY</span> — zadanie dla Twojego stanowiska,
np. <i>„start pod wiatr (070°), kurs od nawigatora, 1000–2000 ft, przelot 33,5 inHg / 2150 obr/min”</i>.</p>
<table>
<tr><th>Etap</th><th>Pilot</th></tr>
<tr><td>Odprawa</td><td>w menu „Początek: odprawa w bazie” oficer w baraku omawia misję, motorówka wiezie do samolotu na kotwicy; rozruch, start pod wiatr; patrol po oderwaniu</td></tr>
<tr><td>Patrol</td><td>kurs od nawigatora, stała wysokość i prędkość — radar i nawigacja tego potrzebują</td></tr>
<tr><td>Kontakt</td><td>okręt na radarze albo w zasięgu wzroku (&lt; 9 km): prowadzić wg wskazań operatora radaru, nie tracić kontaktu</td></tr>
<tr><td>Zameldowano</td><td>gdy baza potwierdzi meldunek radiooperatora — kurs do bazy</td></tr>
<tr><td>Powrót</td><td>baza bliżej niż 30 km: na radiolatarnię lub echo bazy, podejście</td></tr>
<tr><td>Koniec</td><td>wodowanie do 5 km od bazy, prędkość &lt; 10 kt, zakotwiczenie. Motorówka wiezie na molo, oficer omawia lot (klawisz <span class="key">O</span> pokazuje raport w każdej chwili)</td></tr>
</table>
<p>Po omówieniu <span class="key">E</span> w baraku (w sieci tylko gospodarz) zaczyna następny lot; <span class="key">F2</span> z fotela pilota — nowy lot bez powrotu do bazy.</p>
<div class="note"><b class="t">DRUGI PILOT-BOT</b>Gdy drugi fotel jest wolny, siada w nim bot: czyta wysokość i prędkość, a po poleceniu z kartki pod <span class="key">Tab</span> (np. „Leć do bazy”, „±500 ft”, „30° w lewo/prawo”) prowadzi samolot, jeśli wstaniesz od sterów. Na ataku okręt prowadzi bot, a bombardier-bot zrzuca bomby z dziobu.</div>
""")

# ---------- 16. karta ----------
add("""
<div style="border:.5mm dashed #1d1a16;padding:3mm;margin-top:2mm">
<div style="font-family:Oswald;font-weight:700;letter-spacing:.2em;text-align:center;font-size:11pt">PILOT'S KNEEBOARD CARD</div>
<div style="text-align:center;font-size:8pt;margin-bottom:2mm">karta skrótów — wytnij i trzymaj przy klawiaturze</div>
<table style="font-size:7.8pt">
<tr><th colspan="2">W fotelu</th><th colspan="2">Lot testowy (tylko z fotela pilota)</th></tr>
<tr><td><span class="key">F</span></td><td>usiądź / wstań</td><td><span class="key">F2</span></td><td>na wodę / nowa misja</td></tr>
<tr><td><span class="key">W S A D</span></td><td>wolant</td><td><span class="key">F3</span></td><td>w powietrze (3000 ft)</td></tr>
<tr><td><span class="key">Q E</span></td><td>pedały</td><td><span class="key">F4</span></td><td>masa 46,5/48/56,5 tys. lb</td></tr>
<tr><td><span class="key">Shift Ctrl</span></td><td>przepustnice</td><td><span class="key">F5</span></td><td>stan morza</td></tr>
<tr><td><span class="key">1 2 3</span></td><td>lewy / prawy / oba</td><td><span class="key">F6</span></td><td>losowe awarie wł./wył.</td></tr>
<tr><td><span class="key">Y H</span></td><td>obroty</td><td><span class="key">F7</span> <span class="key">F8</span></td><td>awaria teraz / napraw</td></tr>
<tr><td><span class="key">] [</span></td><td>klapy DOWN / UP</td><td><span class="key">F9</span></td><td>zimny samolot</td></tr>
<tr><td><span class="key">T G</span></td><td>trymer wysokości</td><td><span class="key">F10</span></td><td>dane na ekranie</td></tr>
<tr><td><span class="key">Z X</span></td><td>trymer kierunku</td><td><span class="key">F11</span></td><td>lista awarii</td></tr>
<tr><td><span class="key">K</span></td><td>chorągiewka</td><td><span class="key">P</span></td><td>pauza</td></tr>
<tr><td><span class="key">I</span></td><td>zapłon OFF/BOTH</td><td><span class="key">C</span> <span class="key">V</span></td><td>kamera zewn. / za samolotem</td></tr>
<tr><td><span class="key">U</span></td><td>rozruch (mechanik)</td><td><span class="key">Alt</span></td><td>rozglądanie w fotelu</td></tr>
<tr><td></td><td></td><td><span class="key">F12</span></td><td>zgłoszenie błędu</td></tr>
</table>
<table style="font-size:7.8pt">
<tr><th>Liczby</th><th></th></tr>
<tr><td>Start</td><td>klapy 20°, 49 inHg / 2800, na redanie nos 4–5° (8,5° = galop), oderwanie 70–80 kt</td></tr>
<tr><td>Wznoszenie</td><td>38,5 inHg / 2400, 120 kt</td></tr>
<tr><td>Przelot (przykład)</td><td>33,5 inHg / 2150 → ok. 140 kt</td></tr>
<tr><td>Podejście</td><td>120 kt → klapy &lt; 108 kt → 95–100 kt, ≤ 200 ft/min, 2250 obr/min</td></tr>
<tr><td>Limity</td><td>Vne 210 kt · 2,5 g · 60° przechylenia tylko ≤ 48 000 lb</td></tr>
<tr><td>Radio bazy</td><td>meldunek 4235 kHz · radiolatarnia BZ 355 kHz</td></tr>
</table>
</div>
<p style="text-align:center;margin-top:5mm;font-size:7.5pt">Podręcznik opisuje wersję pre-alfa naszej gry. Gdy coś działa inaczej niż tutaj — zgłoś to (F12), poprawimy jedno albo drugie.</p>
""")

open('/tmp/pod/pilot.html', 'w').write(dokument('Podręcznik pokładowy Nr 1 — piloci', S))
print(len(S), 'stron')
