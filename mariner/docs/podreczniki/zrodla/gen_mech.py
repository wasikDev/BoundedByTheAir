import sys; sys.path.insert(0, '/tmp/pod')
from gen_common import *
from zeg3d_rys3 import zeg_fig

T = 'MECHANIK POKŁADOWY'
S = []
def add(tresc, klasa=''):
    S.append(strona(len(S) + 1, tresc, 'PODRĘCZNIK POKŁADOWY Nr 2', T, klasa))
def tab(rows, fs=None):
    st = f' style="font-size:{fs}"' if fs else ''
    return f'<table{st}>' + ''.join(f'<tr><td class="n">{n}</td><td>{t}</td></tr>' for n, t in rows) + '</table>'

okladka(add, 'No. 2 — FLIGHT ENGINEER', 'PODRĘCZNIK POKŁADOWY MECHANIKA', 'stanowisko mechanika pokładowego',
        '/tmp/pod/m_okladka.png', 'Stanowisko mechanika: zawory paliwa, kwadrant silnikowy, tablica elektryczna, tablica zegarów')

add("""
<h1>Uwagi wstępne<small>do mechanika pokładowego</small></h1>
<p>Mechanik prowadzi silniki, paliwo i prąd. Piloci dają moc i obroty, ale to Ty dbasz, żeby silniki miały paliwo, olej, chłodzenie
i iskrę, a samolot prąd dla przyrządów, radia i radaru. Jesteś też pierwszym, który widzi awarię: meldujesz ją pilotom i usuwasz.</p>
<div class="note"><b class="t">MECHANIK KOMPUTEROWY</b>Gdy nikt nie siedzi w fotelu mechanika ani nie stoi przy jego tablicach (0,9 m), stanowisko prowadzi komputer:
rozruch na prośbę pilota, osłony silników, ciepłe powietrze przy oblodzeniu, sprężarka LOW nisko, kolejne zbiorniki kadłubowe,
zawór krzyżowy po awarii pompy. Gdy podejdziesz — przejmujesz wszystko. Komputer niczego nie cofa po Tobie, tylko kontynuuje, gdy odejdziesz.</div>
<h2>Spis treści</h2>
<table>
<tr><td class="n">I</td><td>Obsługa stanowiska w grze</td><td style="text-align:right">3</td></tr>
<tr><td class="n">II</td><td>Opis stanowiska (rys. 1–4)</td><td style="text-align:right">4</td></tr>
<tr><td class="n">III</td><td>Instalacje: paliwo, silniki, prąd</td><td style="text-align:right">10</td></tr>
<tr><td class="n">IV</td><td>Procedury normalne</td><td style="text-align:right">14</td></tr>
<tr><td class="n">V</td><td>Awarie i usterki</td><td style="text-align:right">16</td></tr>
<tr><td class="n">VI</td><td>Wartości graniczne · misja patrolowa</td><td style="text-align:right">18</td></tr>
<tr><td class="n">—</td><td>Karta mechanika (do wycięcia)</td><td style="text-align:right">19</td></tr>
</table>
<div class="note"><b class="t">OZNACZENIA</b>Numery jak w instrukcji samolotu i w tabliczce nad kursorem w grze: <span class="pl">26-…</span> zawory paliwa,
<span class="pl">24-…</span> kwadrant silnikowy; na tablicy elektrycznej (rys. 15 instrukcji PBM-3D) numer stoi sam, np. „STARTER (1)”; tak samo na tablicy zegarów (rys. 16 PBM-3D).
<span class="ina">Kursywą</span> — element jest, ale w tej wersji gry nic nie robi.</div>
""")

add("""
<div class="sec">SEKCJA I</div><h1>Obsługa stanowiska w grze</h1>
<h2>Gdzie siedzisz</h2>
<p>Stanowisko jest na końcu pokładu lotniczego, po prawej burcie, za nawigatorem i radiooperatorem. Fotel stoi <b>tyłem do kierunku lotu</b>.
Dlatego <b>silnik lewy jest po Twojej prawej ręce</b>: na kwadrancie i zaworach dźwignia L jest z prawej. Na tablicy przełączników
napisy <span class="pl">L</span> / <span class="pl">R</span> mówią, który silnik — ufaj napisom, nie stronie.</p>
<p><span class="key">F</span> przy fotelu — siadasz, drugi raz — wstajesz. Klikać możesz także na stojąco.</p>
<h2>Mysz</h2>
<table>
<tr><td><span class="key">LPM</span></td><td>przełącza / następna pozycja; przyciski chwilowe (rozrusznik, pompka, test lampek) działają, póki trzymasz</td></tr>
<tr><td><span class="key">PPM</span></td><td>poprzednia pozycja</td></tr>
<tr><td>LPM + przeciągnij</td><td>dźwignie kwadrantu, pokrętła; kółko w trakcie = dokładnie</td></tr>
<tr><td>kółko</td><td>przybliżenie widoku (przy przyrządach bardzo pomaga)</td></tr>
<tr><td><span class="key">Alt</span></td><td>rozglądanie się w fotelu</td></tr>
</table>
<p>Tabliczka nad kursorem pokazuje nazwę, numer z rysunku i stan, np. <i>„Wyłącznik szyny MAIN BUS 6 — ON”</i>.</p>
<h2>Klawisze</h2>
<table>
<tr><td><span class="key">F</span></td><td>usiądź / wstań</td><td><span class="key">F1</span></td><td>pomoc</td></tr>
<tr><td><span class="key">F10</span></td><td>dane na ekranie (silniki, olej, paliwo, prąd)</td><td><span class="key">F12</span></td><td>zgłoszenie błędu / notatka</td></tr>
</table>
<h2>Z kim rozmawiasz</h2>
<p>Głos idzie przez Discord. Meldunki mechanika pojawiają się też na dole ekranu u wszystkich — jeśli prowadzisz stanowisko sam,
mów je głosem: <i>„Mechanik do pilota: lewy — spada ciśnienie oleju, 18 psi”</i>. Od pilota dostajesz polecenia
(<i>„Rozruch lewego”</i>, <i>„Moc startowa”</i>, <i>„Przygotować do wodowania”</i>), od radiooperatora i radarzysty prośby o prąd.</p>
<div class="note warn"><b class="t">UWAGA</b>Gdy siedzisz przy tablicy, klawisz <span class="key">U</span> u pilota <b>nie</b> uruchamia silników. Rozruch robisz Ty (IV-C).</div>
""")

# --- rys 1 przegląd ---
zn1 = [('M_A', 'A', 0, 0), ('M_B', 'B', 0, 0), ('M_C', 'C', 0, 0), ('M_D', 'D', 0, 0)]
f1 = figura('/tmp/pod/m_fig1.png', '/tmp/pod/m_fig1.json', zn1, 'Rys. 1 — Stanowisko mechanika (widok od strony fotela)', r=26, fs=30)
add(f"""<div class="sec">SEKCJA II — OPIS STANOWISKA</div>{f1}
<table>
<tr><td class="n">A</td><td>Zawory paliwa (rys. 26) — z czego piją silniki, zbiorniki kadłubowe, zawór krzyżowy, agregat</td></tr>
<tr><td class="n">B</td><td>Kwadrant silnikowy (rys. 24) — powietrze gaźnika, mieszanka, bieg sprężarki</td></tr>
<tr><td class="n">C</td><td>Tablica elektryczna (rys. 15 PBM-3D) — rozruch, osłony, prądnice, akumulatory, wyłączniki szyny i obwodów, amperomierze</td></tr>
<tr><td class="n">D</td><td>Tablica zegarów (rys. 16 PBM-3D) — temperatury, ciśnienia, obroty, przepływ i poziom paliwa, lampki niskiego paliwa</td></tr>
</table>
<p style="font-size:8pt">Nad głową masz drugą parę przepustnic i dźwigni obrotów (rys. 25), połączonych z dźwigniami pilotów. Pod tablicą elektryczną jest rączka CO₂ i osłonki zrzutu paliwa. Agregat prądotwórczy
wisi pod sufitem przedziału oficerskiego (za dźwigarem) — jego linkę rozrusznika ciągniesz na miejscu (IV-B).</p>""")

# --- rys 2 przełączniki ---
zn2 = [('PIV_EL3D_01', 1, -34, -30), ('PIV_EL3D_07', 7, 34, -30), ('PIV_EL3D_02', 2, 0, -36), ('PIV_EL3D_06', 6, 0, -36),
       ('PIV_EL3D_03', 3, 6, 38), ('PIV_EL3D_05', 5, -6, 38), ('PIV_EL3D_04L', 4, -34, 0), ('PIV_EL3D_04P', 4, 34, 0),
       ('X_9', 9, 0, -64), ('X_8', 8, 0, -64), ('X_23', 23, 0, -64), ('X_25', 25, 0, -64), ('X_24', 24, 0, -64),
       ('PIV_EL3D_10', 10, -38, 0), ('PIV_EL3D_26', 26, 38, 0), ('X_11', 11, 0, -34),
       ('PIV_EL3D_12', 12, 0, -46), ('PIV_EL3D_13', 13, 0, -46), ('PIV_EL3D_14', 14, 0, 62), ('PIV_EL3D_27', 27, 0, -46), ('PIV_EL3D_28', 28, 0, -50),
       ('PIV_EL3D_29_12', 29, 0, 58), ('X_15', 15, 0, -34),
       ('PIV_EL3D_16S', 16, -42, 0), ('PIV_EL3D_17', 17, 0, -52), ('PIV_EL3D_18', 18, 0, -50), ('PIV_EL3D_33', 33, 0, -50), ('PIV_EL3D_34', 34, 52, 24),
       ('PIV_EL3D_30', 30, 0, -50), ('PIV_EL3D_31', 31, 0, 54), ('PIV_EL3D_32A', 32, 0, -52),
       ('PIV_EL3D_19', 19, 0, -78), ('PIV_EL3D_20', 20, 0, -78), ('PIV_EL3D_21', 21, 0, -84), ('PIV_EL3D_35', 35, 0, -78),
       ('PIV_EL3D_36A', 36, 0, -62), ('PIV_EL3D_22_U01', 22, 0, -50), ('PIV_EL3D_22_L01', 22, 0, 46)]
f2 = figura('/tmp/pod/m_fig2.png', '/tmp/pod/m_fig2.json', zn2, 'Rys. 2 — Tablica elektryczna (instrukcja PBM-3D, rys. 15)', r=17, fs=19)
add(f'<div style="width:82mm;margin:0 auto">{f2}</div>')
L2 = [
 ('1, 7', 'Rozruszniki L, P <span class="pl">STARTER – MESH</span> — trzymaj (kręcenie i sprzęgnięcie)'),
 ('2, 6', 'Cewka rozruchowa L, P <span class="pl">BOOSTER</span> — trzymana pomaga silnikowi zaskoczyć'),
 ('3, 5', 'Pompki rozruchowe L, P <span class="pl">PRIMER</span> — trzymaj 1–2 s; za długo = silnik zalany'),
 (4, 'Rozrzedzanie oleju paliwem L, P <span class="pl">OIL DILUTION</span> (pod osłonkami) — trzymaj krótko, obwód L2'),
 ('8, 9, 24, 25', 'Amperomierze: prądnica lewa (8), agregat (9), akumulatory (24, + ładowanie / − rozładowanie), prądnica prawa (25); prądnice 0–300 A'),
 (23, 'Woltomierz — co mierzy, wybierasz przełącznikiem 14'),
 ('10, 26', 'Klapy osłon silników L, P <span class="pl">COWL FLAP</span> (CLOSE / OFF / OPEN; ruch ok. 12 s, OFF zatrzymuje)'),
 (11, 'Lampka <span class="pl">POWER ON</span> — jest prąd na szynie'),
 ('12, 13, 27', 'Prądnice do szyny: agregat <span class="pl">AUX. GEN.</span> (12), <span class="pl">LEFT GEN.</span> (13), <span class="pl">RIGHT GEN.</span> (27)'),
 (14, 'Wybór woltomierza <span class="pl">VOLTMETER SELECTOR</span>: <span class="pl">OFF / LEFT GEN. / RIGHT GEN. / BATTERY / AUX. GEN. / MAIN BUS</span> (w dół = szyna główna)'),
 (15, 'Lampki <span class="pl">FUEL TRANSFER</span> — pompa przetłaczająca pracuje na pustym zbiorniku'),
 (16, 'Gniazdo <span class="pl">UTILITY</span> — kombinezony grzewcze i lampy (15 A)'),
 (17, 'Odladzacze gumowe skrzydeł <span class="pl">DE-ICER</span>'),
 ('18, 33', 'Zbiorniki skrzydeł L, P <span class="pl">WING TANK</span>: <span class="pl">MANUAL / OFF / AUTOMATIC</span> (MANUAL na sprężynie); AUTOMATIC rusza przy 175 gal i dolewa do pełna'),
 (19, 'Odladzanie śmigieł <span class="pl">ANTI-ICER</span> (alkohol); OFF = wyłączone'),
 (20, 'Oświetlenie przedziałów <span class="pl">FLOODLIGHT</span>: <span class="pl">FULL / DIM / RED / OFF</span> (pokrętło przełącza tryb)'),
 (21, 'Zapłon agregatu <span class="pl">AUX. IGNITION</span>'),
 (22, 'Wyłączniki obwodów: górny rząd U1–U11, dolny L1–L11 — patrz III, „Obwody”'),
 (28, 'Akumulatory <span class="pl">POWER BATTERY / AUX. BATTERY</span> — wspólna klamra'),
 (29, 'Wyłączniki szyny <span class="pl">MAIN BUS</span> 1–12 (od lewej) — patrz III'),
 (30, 'Przetwornica prądu zmiennego <span class="pl">INVERTER</span> — bez niej przyrządy elektryczne pilotów stoją; po awarii 10 s OFF i znów ON'),
 (31, 'Grzałka oleju agregatu <span class="pl">AUX. POWER OIL HEATER</span>'),
 (32, 'Zasilanie zmiany skoku śmigieł <span class="pl">PROPELLER POWER LEFT / RIGHT</span> — bez niego skok łopat stoi (obwód L10)'),
 (34, 'Ręczny start pompy dolewającej <span class="pl">TRANSFER PUMP STARTER</span> (wraca do środka)'),
 (35, 'Podświetlenie tablicy <span class="pl">PANEL LIGHT</span> — lampki pod daszkami'),
 (36, 'Zrzut paliwa <span class="pl">FUEL JETTISON CENTER / AFTER HULL</span> — dwa przełączniki pod białymi osłonkami: lewy zbiornik środkowy, prawy tylny'),
 ('A, B', 'Skrzynka <span class="pl">PANEL LIGHTS</span> nad stanowiskiem: dwie gałki zapalają i ściemniają świetlówki nad ENGINE CONTROLS i ELECTRICAL PANEL (obwód U3); tablica zegarów ma własne dwa pokrętła <span class="pl">PANEL LIGHT</span> (rys. 3); nocą włącz wszystkie przed rozruchem'),
]
add(f'<h2 style="margin-top:0">Rys. 2 — tablica elektryczna: objaśnienia</h2>{tab(L2, "7.6pt")}')

# --- rys 3 tablica zegarów (PBM-3D, rys. 16) ---
# rysunek: render TABLICA_ZEG3D.glb z przodu, markery ręczne (patrz README, zrodla/zeg3d_rys3.py)
f3 = zeg_fig()
add(f'<div class="sec">RYS. 3 — TABLICA ZEGARÓW</div><div style="height:176mm;text-align:center">{f3}</div>')
L3 = [
 (1, 'Temperatura głowic <span class="pl">CYL. HEAD TEMP.</span> L/P: trzy zegary w garbie (dwie osie każdy). <b>Ponad 235 °C (przy starcie 248) silnik się zużywa</b>'),
 ('2, 17', 'Obrotomierze lewy i prawy: długa wskazówka setki, krótka tysiące obr./min'),
 (3, 'Ciśnienie ładowania <span class="pl">MANIFOLD PRESSURE</span> L/P (inHg)'),
 ('4, 21', 'Wyłączniki termometrów oleju L i P <span class="pl">ON / OFF</span>'),
 ('5, 20', 'Temperatura oleju <span class="pl">OIL TEMP.</span> L i P (°C)'),
 (6, 'Średnie ciśnienie użyteczne <span class="pl">B.M.E.P.</span> (psi): tylko silnik lewy, prawa wskazówka stoi na zerze'),
 (7, 'Pochyłomierz (kulka)'),
 ('8, 10', 'Ilość oleju <span class="pl">OIL QUANTITY</span> (gal) i przełącznik silnika <span class="pl">R. ENG.</span> pod nim'),
 (9, 'Zegar'),
 ('11, 12', 'Siedem lampek niskiego poziomu paliwa <span class="pl">FUEL LOW LEVEL WARNING LIGHTS</span> (skrzydło L, P, kadłub przód, środek, tył; zbiorniki komór bombowych w grze nie świecą) i ich próba <span class="pl">TEST</span>'),
 ('13, 14', 'Temperatura powietrza <span class="pl">AIR °C</span> (−50…50) i jej wyłącznik'),
 (18, 'Synchroskop <span class="pl">SLOW / FAST</span>: FAST = silnik lewy szybszy'),
 (19, 'Ciśnienie paliwa <span class="pl">FUEL PRESS.</span> L/P (psi), normalnie ok. 17'),
 (22, 'Ciśnienie oleju <span class="pl">OIL PRESS.</span> L/P (psi)'),
 (23, 'Przepływ paliwa <span class="pl">FUEL FLOW</span> L/P (×100 lb/h)'),
 (24, 'Paliwomierz <span class="pl">FUEL GAL</span> z pokrętłem wyboru zbiornika (skrzydło L, P, kadłub)'),
 (25, 'Ciśnienie odladzaczy skrzydeł (psi, pulsuje)'),
 (26, 'Podświetlenie <span class="pl">PANEL LIGHT</span> (dolna połowa); drugie takie pokrętło, bez numeru, stoi między 3 a 19 (górna)'),
 ('15, 16', 'Temperatura oleju agregatu <span class="pl">OIL TEMP.</span> i jej wyłącznik'),
 (27, 'Ciśnienie oleju agregatu <span class="pl">AUXILIARY POWER PLANT OIL PRESS.</span> (psi)'),
 (28, 'Temperatura głowicy agregatu <span class="pl">CYL. HEAD TEMP.</span> (°C)'),
]
add(f'<h2 style="margin-top:0">Rys. 3 — tablica zegarów: objaśnienia</h2>{tab(L3, "7.6pt")}'
    '<p style="font-size:7.8pt">Zegary dwuwskazówkowe (3, 19, 22, 23) pokazują oba silniki naraz: L i P. Czerwonych i żółtych stref na tarczach nie czytaj z pamięci: wartości graniczne są w sekcji VI.</p>'
    '<div class="note"><b class="t">UWAGA</b>Termometru powietrza w gaźnikach (<span class="pl">CARB AIR</span>) w tej wersji nie ma. Oblodzenie gaźnika działa nadal — '
    'poznasz je po spadku ładowania przy niezmienionej przepustnicy i wilgotnym, chłodnym powietrzu (zegar 13).</div>')

# --- rys 4 paliwo i kwadrant ---
zn4 = [('PIV_FE_FUEL_HEATER', 1, -40, -40), ('PIV_FE_FUEL_AUX', 4, 40, -40), ('PIV_FE_FUEL_ENGINE_R', '5', -60, 0), ('PIV_FE_FUEL_ENGINE_L', '5', 60, 0),
       ('PIV_FE_FUEL_HULL', 2, 60, 0), ('PIV_FE_FUEL_DRAIN', 3, 60, 0), ('PIV_FE_FUEL_CROSSOVER', 6, 60, 0),
       ('PIV_FE_ENGINE_AIR_R', '24-1', -60, -60), ('PIV_FE_ENGINE_MIX_R', '24-2', -60, -60), ('PIV_FE_ENGINE_BLOWER_R', '24-3', -60, -60)]
f4 = figura('/tmp/pod/m_fig4.png', '/tmp/pod/m_fig4.json', zn4, 'Rys. 4 — Zawory paliwa (AN rys. 26) i kwadrant silnikowy (rys. 24)', r=24, fs=22)
add(f"""<div style="width:76mm;margin:0 auto">{f4}</div>
<h3>Zawory paliwa (rys. 26)</h3>
{tab([
 ('26-5', 'Zawory silników (dwa owalne, <b>L po prawej</b>): <span class="pl">OFF / SERVICE TANK / HULL TANK / BOMB BAY TANK / DRAIN WING TANK</span>'),
 ('26-2', 'Wybór zbiornika kadłubowego <span class="pl">OFF / FORWARD / CENTER / AFT</span>'),
 ('26-6', 'Zawór krzyżowy <span class="pl">OFF / CROSSOVER / DEFUEL HULL TANKS</span>'),
 ('26-3', 'Spust osadnika i odstojników skrzydeł <span class="pl">DRAIN</span> — w locie zawsze OFF'),
 ('26-4', 'Paliwo agregatu (z przedniego zbiornika kadłubowego)'), ('26-1', 'Paliwo nagrzewnicy dziobowej (ze skrzydła P)'),
], "7.6pt")}
<h3>Kwadrant silnikowy (rys. 24) — w każdym rzędzie dwie dźwignie, L po prawej</h3>
{tab([
 ('24-1', 'Powietrze gaźnika <span class="pl">DIRECT / ALTERNATE</span> (ciepłe, przy oblodzeniu)'),
 ('24-2', 'Mieszanka <span class="pl">AUTO RICH / AUTO LEAN / IDLE CUT-OFF</span> (CUT-OFF gasi silnik)'),
 ('24-3', 'Bieg sprężarki <span class="pl">LOW / HIGH</span> (HIGH tylko powyżej 11 500 ft)'),
], "7.6pt")}""")

# --- III instalacje ---
add("""
<div class="sec">SEKCJA III</div><h1>Instalacje</h1>
<h2>Paliwo</h2>
<table>
<tr><th>Zbiornik</th><th>US gal</th><th>Uwagi</th></tr>
<tr><td>skrzydło L / P</td><td>252 / 252</td><td>eksploatacyjne — z nich normalnie piją silniki</td></tr>
<tr><td>kadłub przedni</td><td>274</td><td>z niego pije też agregat</td></tr>
<tr><td>kadłub środkowy</td><td>553</td><td></td></tr>
<tr><td>kadłub tylny</td><td>572</td><td></td></tr>
<tr><td>komora bombowa</td><td>—</td><td>brak zbiornika: BOMB BAY TANK = silnik bez paliwa</td></tr>
</table>
<p>Paliwo tankowane jest najpierw do skrzydeł, potem do kadłuba od przodu. Zawór silnika (26-5) na <span class="pl">SERVICE TANK</span> — silnik pije ze swojego skrzydła.
Na <span class="pl">HULL TANK</span> — prosto z kadłubowego wybranego zaworem 26-2 (pompa przetłaczająca podaje ok. 17,5 psi).</p>
<p><b>Dolewanie skrzydeł:</b> przełączniki 18 i 33 (WING TANK) na <span class="pl">AUTOMATIC</span> — gdy w skrzydle spadnie poniżej 175 gal, pompa przetłaczająca dolewa
z wybranego zbiornika kadłubowego (ok. 20 gal/min) aż do pełna. <span class="pl">MANUAL</span> (trzymasz) dolewa od razu, tak samo 34. Pompy potrzebują obwodu L3.</p>
<div class="note warn"><b class="t">POMPA NA SUCHO</b>Gdy wybrany zbiornik kadłubowy jest pusty, a pompa przetłaczająca pracuje, zapalają się czerwone lampki 15.
Masz <b>5 minut</b> na przełączenie 26-2 na inny zbiornik — potem pompa się pali. Po awarii jednej pompy zawór krzyżowy (26-6 CROSSOVER) daje obu stronom drugą.</div>
<p><b>Ciśnienie paliwa</b> daje pompa napędzana przez silnik (ok. 17 psi). Gdy padnie, przestaw zawór silnika (26-5) na <span class="pl">HULL TANK</span>:
paliwo poda pompa przetłaczająca z wybranego zbiornika kadłubowego. Pomp „booster” w skrzydłach PBM-3D nie ma; <span class="pl">BOOSTER</span> (2, 6) to cewka rozruchowa.</p>
<p><b>Zbiorniki są samouszczelniające.</b> Przed walką możesz pociągnąć rączkę <span class="pl">CO₂</span> pod tablicą: zalewa przedziały zbiorników kadłubowych i zmniejsza ryzyko pożaru
(ognia nie gasi, w skrzydłach nie działa).</p>
""")
add("""
<h2 style="margin-top:0">Silnik R-2600 i chłodzenie</h2>
<ul style="padding-left:5mm;margin:.5mm 0 1.5mm">
<li>Mieszanka <span class="pl">AUTO LEAN</span>: o 15% mniej paliwa, o 12% goręcej w głowicach, 3% mniej mocy. Do startu, wodowania i dużej mocy — RICH.</li>
<li>Sprężarka <span class="pl">HIGH</span>: wyższe ładowanie na wysokości, ale zabiera moc. Nisko łatwo przekroczyć <b>52 inHg</b> — detonacja niszczy silnik.</li>
<li>Powietrze <span class="pl">ALTERNATE</span>: 5% mniej mocy, usuwa lód z gaźnika. Lód rośnie w wilgotnym, chłodnym powietrzu (gaźnik −8…+10 °C) i niepełnej przepustnicy; termometru gaźnika w tej wersji nie ma.</li>
<li>Osłony silników: otwarte chłodzą głowice, ale dodają opór. Trzymaj CHT ok. <b>175–215 °C</b>; na wodzie i przy rozbiegu otwarte.</li>
<li>Chłodnice oleju trzymają ok. 75 °C same, póki skrzydło ma prąd (MAIN BUS 8 i 9).</li>
<li><b>Limity czasu:</b> moc startowa (49 inHg / 2800) najwyżej 5 min — dalej moc spada, a po 5 min silnik się zaciera; 40,5 / 2600 kolejne 5 min; bez limitu dopiero 38,5 / 2400. Głowice 218–235 °C najwyżej godzinę.</li>
<li>Zimny olej (&lt; 45 °C) daje za wysokie ciśnienie oleju. Ponad 100 psi — rozgrzewaj na 1000–1200 obr/min albo krótko rozrzedź (4).
Rozrzedzony olej ma niższe ciśnienie; <b>poniżej 25 psi silnik się zużywa</b>. Paliwo odparowuje z oleju po rozgrzaniu (&gt; 50 °C).</li>
</ul>
""")
add("""
<h2 style="margin-top:0">Prąd 24 V</h2>
<p>Źródła: dwie prądnice po ok. 300 A (<span class="pl">LEFT</span> 13 i <span class="pl">RIGHT GEN.</span> 27, ładują powyżej 1300 obr/min silnika), agregat ok. 100 A
(12 <span class="pl">AUX. GEN.</span>) i akumulatory (28). Normalnie szyna ma 28 V. Gdy odbiorniki biorą więcej, niż dają prądnice,
akumulator dokłada, napięcie spada do ok. 25,5 V, a akumulator się rozładowuje. Bez źródeł i bez akumulatora szyna gaśnie.</p>
<table>
<tr><th>Napięcie</th><th>Co działa</th></tr>
<tr><td>28 V</td><td>wszystko, akumulator się ładuje</td></tr>
<tr><td>&lt; 20 V</td><td>rozrusznik nie obróci silnika</td></tr>
<tr><td>&lt; 18 V</td><td>przyrządy elektryczne, lampki, radio i radar gasną</td></tr>
</table>
<h3>Największe odbiorniki</h3>
<table style="font-size:7.6pt">
<tr><td>rozrusznik</td><td>300 A</td><td>silnik klap (pilot)</td><td>60 A</td></tr>
<tr><td>nadajnik GO-9 (przy kluczu)</td><td>do ok. 55 A</td><td>radar (z nadajnikiem i anteną)</td><td>ok. 50 A</td></tr>
<tr><td>kuchenka (na palnik)</td><td>do 22 A</td><td>reflektory lądowania</td><td>2 × 20 A</td></tr>
<tr><td>przetwornica</td><td>20 A</td><td>osłony silników w ruchu</td><td>15 A każda</td></tr>
</table>
<p>W PBM-3D rozruszniki wymagają agregatu: z samych akumulatorów silnik się nie obróci (IV-B).</p>
<h2>Przetwornica</h2>
<p>Prąd zmienny dla przyrządów elektrycznych pilotów (zakrętomierze, kompasy zdalne, wysokościomierz radiowy, termometr, wskaźnik klap)
daje przetwornica 30 <span class="pl">INVERTER</span> (obwód U11). Zapasowej nie ma: po awarii daj <span class="pl">OFF</span> na 10 s i znów <span class="pl">ON</span>.</p>
<h2>Agregat prądotwórczy</h2>
<p>Mały silnik benzynowy pod sufitem przedziału oficerskiego (za dźwigarem), pije z przedniego zbiornika kadłubowego. Na zimno zaskakuje mniej więcej co drugie
pociągnięcie linki, na ciepło prawie za każdym razem.</p>
<h2>Śmigła</h2>
<p>Skok łopat Curtiss Electric zmieniają silniczki elektryczne: bez 32 <span class="pl">PROPELLER POWER</span> L, P (obwód L10) skok zamarza, regulator obrotów pilotów nie działa,
chorągiewka też nie.</p>
""")

add("""
<h2 style="margin-top:0">Wyłączniki szyny i obwody</h2>
<p><b>MAIN BUS (29)</b>, od lewej: 1 <span class="pl">BOW TURRET</span>, 2 <span class="pl">DECK TURRET</span>, 3 <span class="pl">TAIL TURRET</span>, 4 <span class="pl">GALLEY</span> (kuchenka), 5 <span class="pl">RADAR</span>,
6 <span class="pl">POWER FWD HULL</span> (tablica bomb, nagrzewnica, wentylatory), 7 <span class="pl">POWER AFT HULL</span> (flary), 8 <span class="pl">POWER LEFT WING</span> i 9 <span class="pl">POWER RIGHT WING</span> (klapy osłon, chłodnice, odladzacze),
10 <span class="pl">RADIO POWER</span>, 11 <span class="pl">GO-9 POWER</span>, 12 <span class="pl">BATTERY BUS</span> (akumulatory do szyny).</p>
<p><b>Obwody (22).</b> Górny rząd: <b>U1</b> <span class="pl">FUEL LEVEL</span>, <b>U2</b> <span class="pl">INSTR. PANEL</span>, <b>U3</b> <span class="pl">PANEL &amp; FLOOD LTS</span>, <b>U4</b> <span class="pl">WING FLAP</span>, <b>U5, U6</b> <span class="pl">LANDING LIGHTS</span>,
<b>U7</b> <span class="pl">CABIN LIGHTS</span>, <b>U8</b> <span class="pl">EXTERIOR LIGHTS</span>, <b>U9</b> <span class="pl">FLARE RELEASE</span>, <b>U10</b> <span class="pl">P.D.I. &amp; BOMBSIGHT</span>, <b>U11</b> <span class="pl">INVERTER</span>.
Dolny rząd: <b>L1</b> <span class="pl">STARTER RELAY</span>, <b>L2</b> <span class="pl">OIL DILUTION</span>, <b>L3</b> <span class="pl">FUEL TRANSFER</span>, <b>L4, L5</b> <span class="pl">COWL FLAPS LEFT / RIGHT</span>, <b>L6</b> <span class="pl">AUX. GEN.</span>,
<b>L7</b> <span class="pl">NAVIGATOR'S INSTR.</span> (kompas zdalny), <b>L8</b> <span class="pl">INTERPHONE</span> (interkom i ATA), <b>L9</b> <span class="pl">ABA</span> (IFF), <b>L10</b> <span class="pl">PROPELLER POWER</span> (zmiana skoku śmigieł), <b>L11</b> <span class="pl">PITOT &amp; WIPERS</span>.</p>
<p>Wybity obwód stoi w dole (<span class="pl">OFF</span>) i odcina swoje urządzenia — przełączniki za nim nie działają, choć stoją na ON.
Wybija w locie (zwarcie, co kilkanaście–kilkadziesiąt minut) i gdy rozrusznik kręci ponad 40 s (L1). <b>Odczekaj ok. 20 s</b> i wciśnij — za wcześnie wyskoczy znowu.
Podpisy większości tabliczek nie są czytelne: funkcję podaje podpowiedź przy kursorze.</p>
<h2>Nagrzewnica, wentylacja, kabina</h2>
<p>Nagrzewnica dziobowa pali benzynę ze skrzydła P (ok. 1,5 gal/h): zawór 26-1 ON i <b>MAIN BUS 6</b> ON, po ok. 25 s meldunek <i>„nagrzewnica się zapaliła”</i>.
Gdy wymiennik się przegrzeje, wyłącznik termiczny ją gasi (kasowanie: MAIN BUS 6 OFF i ON); czasem zapala się kadłub przy radiu.
Poniżej 5 °C załoga marznie — nagrzewnica albo gniazdo UTILITY (16) dla kombinezonów grzewczych; bez wentylacji duszno.
Ciepłe powietrze zdejmuje też szron z szyb przez wywietrznik na prawej burcie pilotów. Kuchenka (MAIN BUS 4, do 22 A na palnik) — po 8 min gorący posiłek.</p>
<h3>Usterki tych instalacji</h3>
<table style="font-size:7.5pt">
<tr><th>Usterka</th><th>Dlaczego</th><th>Co robisz</th></tr>
<tr><td>Obwód wybity (meldunek z numerem)</td><td>zwarcie, za długi rozruch</td><td>odczekać 20 s, wcisnąć wyłącznik (22, U/L numer)</td></tr>
<tr><td>Nagrzewnica przegrzana</td><td>wymiennik się przegrzał</td><td>MAIN BUS 6 OFF i ON</td></tr>
<tr><td>Olej rozrzedzony</td><td>za długo trzymane 4</td><td>mała moc, aż olej się rozgrzeje i paliwo odparuje</td></tr>
</table>
""")

# --- IV procedury ---
add("""
<div class="sec">SEKCJA IV</div><h1>Procedury normalne</h1>
<p>Misja zaczyna się z <b>zimnego samolotu</b>: wszystko OFF, zawory zamknięte, mieszanki CUT-OFF. Wiersz <b>TY</b> prowadzi krok po kroku. <span class="key">F9</span> — znów zimny.</p>
<h2>A. Przed rozruchem</h2>
<ol class="chk">
<li>Akumulatory (28) — ON, <b>MAIN BUS 12</b> — ON: świeci <span class="pl">POWER ON</span> (11). Woltomierz (23, selektor 14 na BATTERY) — ok. 24–25 V.</li>
<li>Osłony (10/26) <span class="pl">OPEN</span>. Zawory silników (26-5) — <span class="pl">HULL TANK</span> (do rozruchu); 26-2 — <span class="pl">FORWARD</span>; krzyżowy — OFF; spust — OFF.</li>
<li><span class="pl">WING TANK</span> (18, 33) — <span class="pl">AUTOMATIC</span>; <span class="pl">PROPELLER POWER</span> (32), wyłączniki termometrów oleju (4, 21 na tablicy zegarów) — ON.</li>
<li>Powietrze (24-1) <span class="pl">DIRECT</span>, sprężarka (24-3) <span class="pl">LOW</span>.</li>
</ol>
<h2>B. Agregat (konieczny: z akumulatorów silnik nie ruszy; włącz go zaraz po A)</h2>
<ol class="chk">
<li><span class="pl">AUX. IGNITION</span> (21) — ON; paliwo agregatu 26-4 — ON.</li>
<li>Idź do przedziału oficerskiego za dźwigarem (agregat pod sufitem) i <b>pociągnij linkę</b> rozrusznika (50–85 % szans). Meldunek: <i>„Agregat zaskoczył”</i>. Jeśli nie — ciągnij jeszcze raz.</li>
<li>Wróć: <span class="pl">AUX. GEN.</span> (12) — ON, potem reszta <span class="pl">MAIN BUS</span> (29): 10 radio, 5 radar i pozostałe potrzebne. Amperomierz 9 pokazuje prąd agregatu.</li>
</ol>
<h2>C. Rozruch silnika (po kolei: L, potem P)</h2>
<ol class="chk">
<li>Pilot: zapłon <span class="pl">BOTH</span>, chorągiewka NORMAL, przepustnica lekko otwarta. Pilot woła: <i>„Rozruch lewego”</i>.</li>
<li>Mieszanka L (24-2) — <span class="pl">IDLE CUT-OFF</span>.</li>
<li><span class="pl">PRIMER</span> L (3) — trzymaj <b>1–2 s</b>. Za długo = zalany.</li>
<li><span class="pl">STARTER</span> L (1) — <b>trzymaj</b>, aż silnik zaskoczy (obroty 6 skaczą, meldunek <i>„lewy zaskoczył”</i>); <span class="pl">BOOSTER</span> (2) trzymany pomaga.</li>
<li>Od razu mieszanka L — <span class="pl">AUTO RICH</span>, zawór 26-5 — <span class="pl">SERVICE TANK</span>. Na IDLE CUT-OFF silnik pracuje tylko chwilę, na paliwie z pompki.</li>
<li>Ciśnienie oleju (2) rośnie w ciągu kilku sekund. Brak — zatrzymaj silnik.</li>
<li>Prądnica <span class="pl">LEFT GEN.</span> (13) — ON; amperomierz 8 ładuje powyżej 1300 obr/min. <span class="pl">INVERTER</span> (30) — ON.</li>
<li>To samo dla P: 24-2, 5, 7, 6, 26-5, potem 27 (RIGHT GEN.).</li>
</ol>
<div class="note"><b class="t">NIE ZASKOCZYŁ?</b>Sprawdź: zapłon u pilotów, zawór 26-5 (nie OFF, nie BOMB BAY), ciśnienie paliwa, napięcie i czy agregat (12) jest ON.
Zalany (za długa pompka) — odczekaj kilkanaście sekund i kręć bez pompki. Śmigło w chorągiewce — pilot musi dać NORMAL.</div>
""")
add("""
<h2 style="margin-top:0">D. Przed startem i start</h2>
<ul class="chk">
<li>Mieszanka <span class="pl">AUTO RICH</span>, sprężarka <span class="pl">LOW</span>, powietrze <span class="pl">DIRECT</span>.</li>
<li>Osłony <span class="pl">OPEN</span> (na wodzie silniki słabo się chłodzą).</li>
<li>Zawory <span class="pl">SERVICE TANK</span>, zbiorniki skrzydeł <span class="pl">AUTOMATIC</span>.</li>
<li>Agregat może zostać, gdy prądnice ładują — wyłącz go (12 OFF, 21 OFF, 26-4 OFF). Moc startowa najwyżej 5 min.</li>
<li>Do pilota: <i>„Mechanik gotów”</i>. W rozbiegu patrz na ładowanie (3): nie więcej niż <b>49 inHg</b>; CHT i olej.</li>
</ul>
<h2>E. Wznoszenie i przelot</h2>
<ol class="chk">
<li>Po starcie osłony stopniowo do zamknięcia (<span class="pl">CLOSE</span>, potem <span class="pl">OFF</span>), trzymaj CHT <b>175–215 °C</b>.</li>
<li>W przelocie można dać <span class="pl">AUTO LEAN</span> — mniej paliwa, ale pilnuj CHT (+12%).</li>
<li>Sprężarka <span class="pl">HIGH</span> tylko powyżej 11 500 ft; schodząc niżej — <span class="pl">LOW</span>.</li>
<li>Paliwo: kadłub zużywaj od przodu — <span class="pl">FORWARD</span>, potem <span class="pl">CENTER</span>, potem <span class="pl">AFT</span> (26-2). Patrz na paliwomierz (24 na tablicy zegarów, pokrętło na zbiornik) i na lampki 15 oraz 11.</li>
<li>Co kilkanaście minut meldunek do pilota: olej, CHT, paliwo (ile galonów zostało), prąd.</li>
<li>Prośby o prąd: radio — MAIN BUS 10 (<span class="pl">RADIO POWER</span>) i 11; radar — MAIN BUS 5.</li>
<li>Gdy powietrze jest zimne i wilgotne (zegar 13), moc jest niepełna, a ładowanie spada samo — lód: powietrze <span class="pl">ALTERNATE</span>. Termometru gaźnika nie ma.</li>
</ol>
<h2>F. Przed wodowaniem (wg instrukcji)</h2>
<ul class="chk">
<li>Osłony zamknięte.</li><li>Mieszanka <span class="pl">AUTO RICH</span>.</li><li>Sprężarka <span class="pl">LOW</span>.</li><li>Powietrze <span class="pl">DIRECT</span>.</li>
<li>Zawory silników <span class="pl">SERVICE TANK</span>.</li>
<li>Do pilota: <i>„Mechanik gotów do wodowania”</i>.</li>
</ul>
<h2>G. Zatrzymanie silników</h2>
<ol class="chk">
<li>Osłony <span class="pl">OPEN</span>, mieszanka RICH, 600–800 obr/min, aż CHT ≤ 150 °C.</li>
<li>Mieszanka <span class="pl">IDLE CUT-OFF</span> — silnik gaśnie. Pilot: zapłon OFF.</li>
<li>Prądnice OFF, MAIN BUS OFF, na koniec akumulatory (28) OFF.</li>
</ol>
""")

# --- V awarie ---
add("""
<div class="sec">SEKCJA V</div><h1>Awarie i usterki</h1>
<p>Losowe awarie (gdy prowadzący je włączy) przychodzą po 4–10 min lotu, potem co 7–15 min. Inne usterki robi załoga sama. Objaw zawsze jest
na przyrządach i w meldunku.</p>
<table style="font-size:7.5pt">
<tr><th>Awaria</th><th>Objaw</th><th>Co robisz</th></tr>
<tr><td>Wyciek oleju L/P</td><td>ciśnienie oleju spada, temperatura rośnie</td><td>od razu do pilota: zdjąć moc, chorągiewka, zapłon OFF. Ok. 1 min bez oleju = zatarcie</td></tr>
<tr><td>Pompa paliwa silnika L/P</td><td>ciśnienie paliwa &lt; 10 psi, silnik się dławi</td><td>zawór silnika (26-5) na <span class="pl">HULL TANK</span> — paliwo poda pompa przetłaczająca</td></tr>
<tr><td>Prądnica L/P</td><td>amperomierz 8 / 25 na zero</td><td>druga wystarcza; wyłącz zbędne; agregat. Obie — tylko akumulator</td></tr>
<tr><td>Pompa przetłaczająca L/P</td><td>skrzydło nie jest dolewane</td><td>zawór krzyżowy 26-6 <span class="pl">CROSSOVER</span></td></tr>
<tr><td>Wyciek paliwa</td><td>meldunek: <i>„cieknie zbiornik kadłubowy X”</i>, ok. 80 gal/h</td><td>pal z niego: 26-5 <span class="pl">HULL TANK</span> i 26-2 na ten zbiornik; meldunek do pilota o skróceniu lotu</td></tr>
<tr><td>Przetwornica główna</td><td>przyrządy elektryczne pilotów i kompasy stoją</td><td>30 <span class="pl">INVERTER</span> na OFF na 10 s, potem ON</td></tr>
<tr><td>Pompa podciśnienia</td><td>horyzonty pilotów dryfują</td><td>zawiadomić pilotów</td></tr>
<tr><td>Regulator / iskrownik / klapy</td><td>meldunek, obroty, zapłon</td><td>to sprawa pilotów (podręcznik Nr 1)</td></tr>
</table>
<h2>Usterki z winy załogi</h2>
<table style="font-size:7.5pt">
<tr><th>Usterka</th><th>Dlaczego</th><th>Co robisz</th></tr>
<tr><td>Przegrzanie głowic &gt; 235 °C</td><td>osłony zamknięte, LEAN, duża moc nisko</td><td>osłony OPEN, RICH, poprosić o mniej mocy. Każda minuta ponad 235 °C zużywa silnik</td></tr>
<tr><td>Detonacja &gt; 52 inHg</td><td>sprężarka HIGH nisko, pełna przepustnica</td><td>sprężarka LOW; meldunek <i>„stuka!”</i></td></tr>
<tr><td>Nadobroty &gt; 3100 obr/min</td><td>regulator, INC R.P.M.</td><td>pilot: DEC R.P.M. / MANUAL. Przy 3300 ok. 3 min do zatarcia</td></tr>
<tr><td>Lód w gaźniku</td><td>wilgoć, chłodne powietrze, częściowa moc</td><td>powietrze <span class="pl">ALTERNATE</span>, aż ładowanie wróci</td></tr>
<tr><td>Silnik zgasł</td><td>meldunek podaje przyczynę</td><td>zapłon (piloci), 26-5 / zbiornik, mieszanka nie CUT-OFF, ciśnienie paliwa; potem rozruch IV-C</td></tr>
<tr><td>Pompa na sucho (lampki 15)</td><td>pusty zbiornik kadłubowy</td><td>26-2 na następny zbiornik w ciągu 5 min</td></tr>
<tr><td>Spust zostawiony na DRAIN</td><td>ok. 1 gal/min ze skrzydeł</td><td>26-3 OFF</td></tr>
<tr><td>Śmigło bez prądu</td><td>32 OFF, skok stoi</td><td>PROPELLER POWER ON</td></tr>
<tr><td>Szyna martwa</td><td>akumulatory (28) OFF i prądnice nie dają</td><td>akumulatory ON, MAIN BUS 12, prądnice (13, 27) ON, agregat</td></tr>
<tr><td>Agregat gaśnie</td><td>pusty zbiornik przedni, zapłon OFF</td><td>26-2 / paliwo, ciągnąć linkę</td></tr>
</table>
<p style="font-size:7.8pt">Zatartego silnika nie da się uruchomić do końca lotu. <span class="key">F8</span> u prowadzącego test naprawia wszystko.</p>
""")

add("""<h2>Awarie wymagające mechanika (szczegóły: podręcznik Nr 5)</h2>
<table style="font-size:7.8pt">
<tr><th>Objaw</th><th>Co robisz</th></tr>
<tr><td>Pożar silnika — płomień i dym za gondolą</td><td>zawór paliwa tego silnika (rys. 26) <span class="pl">OFF</span>, osłony <span class="pl">CLOSE</span>; piloci: chorągiewka, zapłon OFF. Gaśnie ok. 45 s po odcięciu paliwa</td></tr>
<tr><td><i>„Czuć spaleniznę od tablicy”</i></td><td>uszkodzona prądnica jest włączona → <b>prądnica OFF</b> (13 lub 27), inaczej po 90 s pożar przy Tobie</td></tr>
<tr><td>Ogień w kadłubie</td><td>gaśnica 2 przy Twoim stanowisku (zdejmij, trzymaj LPM na ogniu)</td></tr>
<tr><td>Wyciek paliwa w kadłubie</td><td>także rączka <span class="pl">CO₂</span> pod tablicą elektryczną — opary się nie zapalą</td></tr>
<tr><td>Samolot za ciężki (jeden silnik)</td><td>radio: nadajnik OFF; potem zrzut paliwa — <span class="pl">FUEL JETTISON</span> (36) pod białymi osłonkami: lewy środkowy, prawy tylny, 40 gal/min każdy</td></tr>
<tr><td>Obie pompy przetłaczające padły</td><td>26-6 <span class="pl">CROSSOVER</span>, zbiornik kadłubowy; pomocnik trzyma ręczną pompę paliwa w przejściu (8 gal/min)</td></tr>
<tr><td>Silnik przerywa co kilka sekund</td><td>woda w paliwie: spust osadnika 26-3 <span class="pl">DRAIN</span> łącznie 25 s, potem OFF</td></tr>
<tr><td>Lód na skrzydłach (wysoko, w chmurze)</td><td><span class="pl">DE-ICER</span> (17) ON — ok. 1 min</td></tr>
<tr><td>Śmigła trzęsą (lód)</td><td><span class="pl">ANTI-ICER</span> (19) ON (alkohol)</td></tr>
<tr><td>Przyrządy stoją po pożarze przy Tobie</td><td>ogień spalił przetwornicę: 30 <span class="pl">INVERTER</span> OFF na 10 s i ON</td></tr>
</table>
<div class="note warn"><b class="t">ZRZUT A RADIO</b>Nadawanie w czasie zrzutu paliwa zapala kadłub tylny. Zanim podniesiesz osłonkę — <i>„Radio, nie nadawać, zrzucam paliwo”</i>.</div>
""")

# --- VI granice + misja ---
add("""
<div class="sec">SEKCJA VI</div><h1>Wartości graniczne</h1>
<table>
<tr><td>Temperatura głowic</td><td>przelot ok. 205 °C · ciągle do 218 · do 235 godzina · <b>start maks. 248 °C</b></td></tr>
<tr><td>Temperatura oleju</td><td>ok. 70–85 °C (AUTO ok. 75 °C), najwyżej 102 · <b>poniżej 30 °C bez gazu</b></td></tr>
<tr><td>Ciśnienie ładowania</td><td>49 inHg / 2800 i 40,5 / 2600 <b>najwyżej po 5 min</b> · 38,5 / 2400 bez limitu · ponad 52 detonacja</td></tr>
<tr><td>Obroty</td><td>start 2800 · <b>ponad 3100 zużycie</b></td></tr>
<tr><td>Ciśnienie paliwa</td><td>ok. 17 psi · <b>poniżej 10 psi meldunek</b></td></tr>
<tr><td>Napięcie szyny</td><td>28 V · na akumulatorze ok. 25,5 V</td></tr>
<tr><td>Sprężarka HIGH</td><td>tylko powyżej 11 500 ft · zmiana biegu najwyżej co 5 min</td></tr>
<tr><td>Pompa przetłaczająca na sucho</td><td>najwyżej 5 min</td></tr>
<tr><td>Zbiorniki</td><td>skrzydła 2 × 252 · kadłub 274 / 553 / 572 gal</td></tr>
</table>
<div class="sec" style="margin-top:3mm">SEKCJA VII</div><h1>Misja patrolowa: zadania mechanika</h1>
<table>
<tr><th>Etap</th><th>Mechanik</th></tr>
<tr><td>Odprawa</td><td>silniki, prąd, paliwo; radio i radar mają zasilanie (MAIN BUS 10, 11 i 5)</td></tr>
<tr><td>Patrol</td><td>CHT, olej, zbiorniki kadłubowe od przodu; meldunek o paliwie co kilkanaście minut</td></tr>
<tr><td>Kontakt</td><td>radio nadaje — prąd musi wytrzymać (nadajnik przy kluczu do ok. 55 A)</td></tr>
<tr><td>Powrót</td><td>ile paliwa na powrót; wyciek? — skrócić</td></tr>
<tr><td>Wodowanie</td><td>lista IV-F, potem IV-G</td></tr>
</table>
<p>Podsumowanie misji pokazuje zużyte paliwo — to także Twój wynik. Bieżące zadanie mechanika jest w wierszu <span class="pl">TY</span> pod wierszem MISJA.</p>
""")

add("""
<div style="border:.5mm dashed #1d1a16;padding:3mm;margin-top:2mm">
<div style="font-family:Oswald;font-weight:700;letter-spacing:.2em;text-align:center;font-size:11pt">FLIGHT ENGINEER'S CARD</div>
<div style="text-align:center;font-size:8pt;margin-bottom:2mm">karta mechanika — wytnij i trzymaj przy klawiaturze</div>
<table style="font-size:7.8pt">
<tr><th colspan="2">Rozruch (L: 3, 1, 2 · P: 5, 7, 6)</th></tr>
<tr><td>1</td><td>akumulatory 28 + MAIN BUS 12 · agregat (21, 26-4, linka) + AUX. GEN. 12 · MAIN BUS · 26-5 HULL</td></tr>
<tr><td>2</td><td>mieszanka IDLE CUT-OFF · PRIMER 1–2 s · STARTER trzymać (BOOSTER pomaga)</td></tr>
<tr><td>3</td><td>zaskoczył → AUTO RICH · 26-5 SERVICE · olej rośnie · GEN. 13 / 27 ON · INVERTER 30</td></tr>
<tr><th colspan="2">Liczby</th></tr>
<tr><td>CHT</td><td>205 °C, ciągle do 218, start 248</td></tr>
<tr><td>MP</td><td>start 49 (maks. 5 min) · detonacja &gt; 52 inHg</td></tr>
<tr><td>Obroty</td><td>maks. 3100</td></tr>
<tr><td>Paliwo</td><td>17 psi · skrzydła 252+252 · kadłub 274/553/572</td></tr>
<tr><td>Prąd</td><td>28 V · rozrusznik ≥ 20 V · przyrządy ≥ 18 V</td></tr>
<tr><th colspan="2">Szybkie reakcje</th></tr>
<tr><td>ciśn. paliwa ↓</td><td>26-5 HULL TANK</td></tr>
<tr><td>lampki 15</td><td>26-2 następny zbiornik (5 min)</td></tr>
<tr><td>cieknie zbiornik X</td><td>26-5 HULL TANK + 26-2 = X</td></tr>
<tr><td>przyrządy pilotów stoją</td><td>INVERTER 30: OFF 10 s, ON</td></tr>
<tr><td>CHT &gt; 235</td><td>osłony OPEN · RICH · mniej mocy</td></tr>
<tr><td>„stuka”</td><td>sprężarka LOW</td></tr>
<tr><td>lód w gaźniku</td><td>ALTERNATE</td></tr>
<tr><td>radio / radar bez prądu</td><td>MAIN BUS 10, 11, 5 · obwód L8</td></tr>
<tr><td>„wybiło obwód”</td><td>20 s, wcisnąć 22</td></tr>
<tr><td>zimno / duszno</td><td>26-1 + MAIN BUS 6 · UTILITY 16</td></tr>
<tr><th colspan="2">Klawisze</th></tr>
<tr><td colspan="2"><span class="key">F</span> fotel · <span class="key">Alt</span> rozglądanie · kółko zoom · <span class="key">F10</span> dane · <span class="key">F12</span> zgłoszenie błędu</td></tr>
</table></div>
<p style="text-align:center;margin-top:4mm;font-size:7.5pt">Podręcznik opisuje wersję pre-alfa naszej gry. Gdy coś działa inaczej niż tutaj — zgłoś to (F12).</p>
""")

open('/tmp/pod/mechanik.html', 'w').write(dokument('Podręcznik pokładowy Nr 2 — mechanik', S))
print(len(S), 'stron')
