# Podręcznik pokładowy Nr 0 — instrukcja ogólna gry (stan: main po PR 337, 2026-12-28).
import sys; sys.path.insert(0, '/tmp/pod')
from gen_common import *

T = 'INSTRUKCJA OGÓLNA'
S = []
def add(tresc, klasa=''):
    S.append(strona(len(S) + 1, tresc, 'PODRĘCZNIK POKŁADOWY Nr 0', T, klasa))
def k(x): return f'<span class="key">{x}</span>'

# ---- okładka ----
add("""
<div style="text-align:center;margin-top:4mm">
 <div style="font-family:Oswald;letter-spacing:.35em;font-size:8pt">UNITED STATES NAVY · PATROL SQUADRON VP-202</div>
 <div style="border-top:.6mm solid #1d1a16;border-bottom:.6mm solid #1d1a16;margin:3mm 0;padding:2mm 0">
  <div style="font-family:Oswald;font-weight:700;font-size:21pt;letter-spacing:.08em;line-height:1.05">FLIGHT STATION<br>HANDBOOK</div>
  <div style="font-family:Oswald;font-size:10pt;letter-spacing:.25em;margin-top:1mm">No. 0 — GENERAL INSTRUCTIONS</div>
 </div>
 <div style="font-family:Oswald;font-size:14pt;letter-spacing:.1em;margin-top:10mm">INSTRUKCJA OGÓLNA</div>
 <div style="font-size:9.5pt;margin:2mm 0 0">dla całej załogi · sterowanie, przebieg misji, życie na pokładzie</div>
 <div style="font-family:Oswald;font-size:15pt;letter-spacing:.12em;margin-top:22mm">PBM-3D MARINER</div>
 <div style="font-size:8.5pt">łódź latająca patrolowa · Pacyfik, Wyspy Marshalla, 1944</div>
 <div style="margin-top:12mm"><span class="stamp">TYLKO DLA ZAŁOGI</span></div>
</div>
<div style="position:absolute;bottom:14mm;left:14mm;right:12mm;font-size:7.2pt;text-align:center;line-height:1.3">
 Instrukcja opisuje grę tak, jak działa ona w wersji z 28 grudnia 2026 (main po PR 337). Przeczytaj ją przed pierwszym lotem,
 potem weź podręcznik swojego stanowiska (Nr 1–4) i podręcznik awaryjny (Nr 5). Klawisze można zmienić w menu: Ustawienia → Klawisze.
</div>""", 'okladka')

# ---- 2: uwagi wstępne, spis ----
add(f"""
<h1>Uwagi wstępne<small>przeczytać przed pierwszym lotem</small></h1>
<p>PBM-3D to symulator łodzi latającej Martin PBM-3 Mariner na patrolu przeciwokrętowym nad Wyspami Marshalla w 1944 roku.
Lata <b>pięć osób naraz</b>: dwóch pilotów, mechanik, radiooperator i nawigator z radarem. Bombardier i strzelcy są dodatkowymi
stanowiskami, które obsadza ten, kto akurat nie ma nic do roboty. Wolne stanowiska zajmują <b>boty</b>, więc da się latać we dwoje lub troje.</p>
<p>Wszystko, co jest w kabinie, działa naprawdę: przełączniki klika się myszą, silniki trzeba rozruszyć z zimnego, radio nastroić,
a po ostrzale naprawić przewody. Nie ma tu ekranu „Misja zaliczona” bez wykonania pracy — samolot trzeba przywieźć z powrotem.</p>
<div class="note"><b class="t">ZASADA ZŁOTA</b>
Nie ma „wchodzenia na stanowisko”. Przełączniki klikasz, stojąc przy nich. Fotel (klawisz {k('F')}) daje tylko pas, widok od oczu
i przypisanie sterów: piloci dostają stery, strzelcy broń.</div>
<h2>Spis treści</h2>
<table>
<tr><td class="n">I</td><td>Załoga i stanowiska</td><td style="text-align:right">3</td></tr>
<tr><td class="n">II</td><td>Menu, połączenie, ustawienia</td><td style="text-align:right">4</td></tr>
<tr><td class="n">III</td><td>Poruszanie się i obsługa kabiny</td><td style="text-align:right">5</td></tr>
<tr><td class="n">IV</td><td>Narzędzia: lornetka, latarka, interkom, kartka rozkazów</td><td style="text-align:right">6</td></tr>
<tr><td class="n">V</td><td>Przebieg misji</td><td style="text-align:right">7</td></tr>
<tr><td class="n">VI</td><td>Przeciążenia i ruch w samolocie</td><td style="text-align:right">8</td></tr>
<tr><td class="n">VII</td><td>Walka, naprawy, rany</td><td style="text-align:right">9</td></tr>
<tr><td class="n">VII-A</td><td>Wieżyczki, pancerz, tonięcie</td><td style="text-align:right">10</td></tr>
<tr><td class="n">VIII</td><td>Wyjście z samolotu, woda, tratwa, spadochron</td><td style="text-align:right">11</td></tr>
<tr><td class="n">IX</td><td>Boty i rozkazy</td><td style="text-align:right">12</td></tr>
<tr><td class="n">X</td><td>Pogoda i pora dnia</td><td style="text-align:right">13</td></tr>
<tr><td class="n">XI</td><td>Karta skrótów do wycięcia · zgłaszanie błędów</td><td style="text-align:right">14</td></tr>
</table>
<p style="margin-top:3mm">Elementy w grze oznaczone jako „nieaktywne” w podręcznikach stanowisk są pisane kursywą — gra ich jeszcze nie obsługuje.
Wiele wartości (progi obrażeń, czasy napraw, zasięgi) jest roboczych i może się zmienić po testach.</p>
""")

# ---- 3: załoga ----
add(f"""
<h1>I. Załoga i stanowiska</h1>
<table>
<tr><th>Stanowisko</th><th>Zadanie</th><th>Podręcznik</th></tr>
<tr><td><b>Pilot</b> (lewy fotel)</td><td>start z wody, lot, wodowanie; decyduje o kursie; <b>zrzuca torpedy</b></td><td>Nr 1</td></tr>
<tr><td><b>Drugi pilot</b> (prawy fotel)</td><td>pulpit, wysokościomierze, klapy, wywołania prędkości; w razie potrzeby przejmuje stery</td><td>Nr 1</td></tr>
<tr><td><b>Mechanik</b></td><td>prąd, paliwo, rozruch silników, pilnowanie temperatur, bezpieczniki, pompy; naprawy</td><td>Nr 2</td></tr>
<tr><td><b>Radiooperator</b></td><td>łączność z bazą (Morse), nasłuch i namiar radiowy na okręt i radiolatarnię</td><td>Nr 3</td></tr>
<tr><td><b>Nawigator</b></td><td>kurs, wiatr, zliczenie drogi, arkusz mapy (fix z radaru)</td><td>Nr 4</td></tr>
<tr><td><b>Radarzysta</b></td><td>wyszukanie okrętu, namiar i odległość bazy (BEACON)</td><td>Nr 4</td></tr>
<tr><td><b>Bombardier</b> (dziób)</td><td>celownik, <b>zrzut bomb</b></td><td>ściągawka</td></tr>
<tr><td><b>Strzelcy burtowi</b> L/P</td><td>km .50 w oknach; odpieranie myśliwców Zero</td><td>ściągawka</td></tr>
<tr><td><b>Wieżyczki</b> dziób / grzbiet / ogon</td><td>po dwa km .50, napęd elektryczny z pompą, skrzynka przełączników (strona VII-A)</td><td>ściągawka</td></tr>
</table>
<p>Osoby bez stałego stanowiska (np. przy pięciu graczach: bombardier, strzelcy) chodzą po kadłubie — donoszą amunicję, naprawiają
instalacje, opatrują rannych, obsługują włazy. Awaria nie wybiera, kto stoi najbliżej.</p>
<div class="note"><b class="t">KTO CO ZRZUCA</b>
<b>Bomby</b> zrzuca bombardier (gdy fotel w dziobie jest wolny — bot), <b>torpedy</b> piloci (albo 2. pilot-bot). Rozkaz ataku przychodzi dopiero wtedy, gdy baza potwierdzi depeszę CONTACT.</div>
<h2>Kolejność pracy w kabinie</h2>
<p>Samolot startuje <b>zimny i ciemny</b>: akumulatory wyłączone, silniki stoją. Wiersz <span class="pl">TY</span> u góry ekranu mówi, co masz teraz
zrobić na swoim stanowisku (np. „ROZRUCH 3/12: …”) i sam przechodzi dalej, gdy to wykonasz. Ogólna kolejność:</p>
<ol class="chk">
<li>mechanik: akumulatory i MAIN BUS 12 → agregat (linka za dźwigarem) → reszta szyn → zawór paliwa HULL TANK</li>
<li>piloci: dźwigienki śmigieł AUTOMATIC, przepustnice lekko, zapłon L i P <b>BOTH</b></li>
<li>mechanik: rozruch lewego i prawego silnika → prądnice (LEFT / RIGHT GEN.) → przetwornica → agregat OFF</li>
<li>radio i radar ruszają dopiero, gdy mechanik da im prąd</li>
<li>piloci: kotwica w górę, start pod wiatr</li>
</ol>
""")

# ---- 4: menu, połączenie, ustawienia ----
add(f"""
<h1>II. Menu, połączenie, ustawienia</h1>
<h2>Menu główne</h2>
<p><b>Nowa misja</b> → <b>Lot solo</b> albo <b>Hostuj grę</b> (port UDP; wybiera pora dnia, pogodę i sektor). <b>Dołącz do gry</b> — adres IPv4 hosta.
<b>Ustawienia</b> i <b>Ściągawka</b> ({k('F1')}) są też w menu pod {k('Esc')}. W trakcie lotu <b>Wróć do lotu</b> wznawia, <b>Wyjdź do menu głównego</b> kończy lot.</p>
<h2>Połączenie (Hamachi) i głos</h2>
<ol class="chk">
<li>Wszyscy w jednej sieci Hamachi. Host: <b>Hostuj grę</b>. Reszta: <b>Dołącz</b>, adres 25.x.x.x hosta.</li>
<li>Przy pierwszym uruchomieniu Windows pyta o zaporę: zezwolić (sieci prywatne i publiczne).</li>
<li>Wszyscy muszą mieć <b>ten sam plik gry</b>; host nie wpuści innej wersji i mówi o tym.</li>
<li>Głos: Discord (jeden kanał) albo gra: klawisz {k('\\')} trzymany = mówisz przez interkom do załogi.</li>
</ol>
<p><b>Host liczy fizykę.</b> Wyjście hosta kończy grę u wszystkich. Zerwane połączenie: gra łączy się sama przez 2 minuty; można też
zamknąć grę i dołączyć z tym samym imieniem. Stanowisko czeka 3 minuty, rana zostaje. Dwóch graczy z tym samym imieniem
dostaje numery („Pilot”, „Pilot 2”).</p>
<h2>Ustawienia</h2>
<table>
<tr><td><b>Jakość grafiki</b></td><td>presety; na słabszym komputerze <b>Niskie</b> (pozostałe opcje szczegółowo w menu)</td></tr>
<tr><td><b>Sterowanie</b></td><td>czułość myszy, odwrócenie osi, <b>tryb nauki</b> (włączony domyślnie), boty na wolnych stanowiskach (tylko host)</td></tr>
<tr><td><b>Klawisze</b></td><td>przypisanie wszystkich akcji; osobny klawisz lornetki i inne</td></tr>
<tr><td><b>Dźwięk</b></td><td>głośność: silniki, efekty, radio</td></tr>
<tr><td><b>Komfort i napisy</b></td><td>zawieszki i kontrolki przy zegarach; <b>Komfort kamery</b> (przechył i drżenie przy upadkach i przeciążeniu)</td></tr>
</table>
<p>Ustawienia zapisują się między uruchomieniami (<span class="pl">%APPDATA%\\Godot\\app_userdata\\Mariner PBM-3D\\ustawienia.cfg</span>).</p>
<div class="note"><b class="t">JOYSTICK</b>
Gra czyta osie drążka (np. Logitech Extreme 3D Pro). Gaz i przyciski joysticka nie są jeszcze podpięte — gazem steruje się klawiaturą.
Drążek można też zastąpić myszą ({k('`')} albo {k('8')}, patrz podręcznik Nr 1).</div>
""")

# ---- 5: poruszanie ----
add(f"""
<h1>III. Poruszanie się i obsługa kabiny</h1>
<table>
<tr><th style="width:30mm">Klawisz</th><th>Działanie</th></tr>
<tr><td>{k('W')}{k('A')}{k('S')}{k('D')}</td><td>chodzenie; <b>mysz</b> = rozglądanie</td></tr>
<tr><td>{k('Ctrl')}</td><td><b>kucanie</b> (płynnie ok. 0,35 s); pod belkami i pod oszkleniem postać schyla się sama</td></tr>
<tr><td>{k('F')}</td><td>usiądź / wstań; <b>trzymaj F</b> przy nieprzytomnym w fotelu — ściągniesz go</td></tr>
<tr><td>{k('Alt')}</td><td>trzymaj: rozglądanie bez poruszania sterami (w fotelu); <b>kółko myszy</b> = zoom</td></tr>
<tr><td>{k('Num 8')}{k('Num 2')}{k('Num 4')}{k('Num 6')}</td><td>przesuw głowy (góra/dół/lewo/prawo, trzymaj); {k('Num 5')} = środek</td></tr>
<tr><td>{k('C')} / {k('V')}</td><td>zmiana kamery / widok z zewnątrz</td></tr>
<tr><td>{k('Shift')}</td><td>trzymaj: <b>trzymaj się powierzchni</b> (nie upadasz i nie odlatujesz); w fotelu pilota gaz +</td></tr>
<tr><td>{k('E')}</td><td>włazy: wyjdź / wejdź; w fotelu pilota pedał prawy</td></tr>
<tr><td>{k('J')}</td><td><b>trzymaj</b>: napraw instalację przy uszkodzeniu albo załóż rannemu (lub sobie) opatrunek osobisty; z apteczką: otwórz ją</td></tr>
<tr><td>{k('R')}</td><td>amunicja: weź/oddaj skrzynkę; strzelec: rączka zamka; nad wodą: linka wędki</td></tr>
<tr><td>{k('M')}</td><td>arkusz nawigatora przy stole; kartka depesz przy radiu</td></tr>
<tr><td>{k('O')}</td><td>omówienie lotu (raport dla całej załogi)</td></tr>
<tr><td>{k('P')} / {k('Esc')}</td><td>pauza / menu</td></tr>
</table>
<h2>Klikanie</h2>
<p>Kursor myszy jest w kabinie zawsze „gorący”: <b>LPM</b> przełącza lub przesuwa element, kółko przy wciśniętym LPM obraca pokrętła
(przy radiu ok. 1 kHz na ząbek). Tabliczka z nazwą i stanem elementu pojawia się nad kursorem — napisy są po angielsku, jak na prawdziwych
tabliczkach, a numery te same, co w podręcznikach. Kliknąć można w całą bryłę przełącznika, nie tylko w dźwignię.
Elementy martwe tabliczka oznacza jako „nieaktywny”.</p>
<h2>Fotele i stanowiska</h2>
<p>W fotelu masz zapięty pas. Pilot i drugi pilot dostają stery ({k('W')}{k('S')}{k('A')}{k('D')} / {k('Q')}{k('E')}), strzelcy broń ({k('LPM')} ogień),
wieżyczki idą za wzrokiem. Radio, radar i bombardier mają specjalne widoki (np. {k('B')} u bombardiera = celownik). Stojąc przy pulpicie dłużej
niż 2 sekundy, wypierasz z niego bota; siedzący człowiek zawsze wygrywa z botem.</p>
""")

# ---- 6: narzędzia ----
add(f"""
<h1>IV. Narzędzia pokładowe</h1>
<h2>Lornetka 7×50 — {k('B')}</h2>
<p>Każdy, siedząc i stojąc: mysz patrzy, kółko zbliża, {k('B')} chowa. Przełączniki i spust nie działają, stery z klawiatury i joysticka tak.
<b>Wyjątek:</b> w fotelu radia, radaru i bombardiera {k('B')} robi to, co na tym stanowisku (namiar, kontakt, celownik); osobny klawisz lornetki
ustawisz w Ustawienia → Klawisze.</p>
<h2>Latarka — {k('L')}</h2>
<p>Wyłączona → czerwony filtr → białe światło → wyłączona. Inni widzą snop i soczewkę w twojej ręce. Czerwone światło nie psuje
adaptacji oczu do ciemności. Przy arkuszu nawigatora {k('L')} czyści namiary.</p>
<h2>Interkom — {k('\\')} (trzymaj)</h2>
<p>Mówisz do całej załogi przez mikrofon. Przycisk wywołania na pulpicie pilotów (15) = brzęczyk u wszystkich.</p>
<h2>Kartka pytań i rozkazów — {k('Tab')} albo {k('Num +')}</h2>
<p>Trzy kolumny: stanowisko, pytania, rozkazy (58 pozycji). Najedź na stanowisko, potem na pozycję. <b>Trzymany</b> Tab: puść go nad pozycją.
<b>Stuknięty</b> Tab: kartka zostaje i klikasz. Prawy przycisk, drugi Tab albo puszczenie obok zamyka. Bot odpowiada od razu (odpowiedź pytającemu
pokazuje się dużą kartką); człowiek przy stanowisku dostaje prośbę na kartce — zwykle odpowiada głosem.</p>
<p>Pozycje m.in.: kurs do bazy / sektora / okrętu, wiatr i znos, „leć do bazy”, pytanie do bazy przez radio (odpowiedź ok. minuty), „Wracamy do bazy”.</p>
<h2>Ekran i komunikaty</h2>
<table>
<tr><td>{k('F10')}</td><td>dane lotu (domyślnie schowane)</td></tr>
<tr><td>{k('N')}</td><td><b>czysty ekran</b>: chowa napisy, celownik, tabliczki i podpisy nad postaciami; klikanie działa dalej</td></tr>
<tr><td>{k('F1')}</td><td>ściągawka w grze</td></tr>
<tr><td colspan="2"><b>Kartka po lewej</b> = komunikaty do twojego stanowiska; z czerwoną kreską = alarm całej załogi; wąski pasek = sprawa innych.
<b>Zawieszki</b> pod wierszem misji: duże z podpisem = twoje, małe = u innych; żółta obrączka = uwaga, czerwona = alarm, niebieska = informacja.
<b>Kontrolka przy wskaźniku</b> miga, gdy wskazanie wyszło poza zakres. U mechanika tarcze mają strefy: żółta = uważaj, czerwona = uszkodzenie.</td></tr>
</table>
<h2>Kropka = podkładka</h2>
<p>Klawisz {k('.')} (kropka) przewraca kartkę <b>checklisty</b> na podkładce. Strona „Rozkaz i zadania” podaje sektor, IFF, QNH i kto co zrzuca;
druga to instrukcja twojego stanowiska.</p>
""")

# ---- 7: misja ----
add(f"""
<h1>V. Przebieg misji</h1>
<ol class="chk">
<li><b>Odprawa</b> — w menu „Początek” wybierasz odprawę w bazie na Darrit (atol Majuro) albo start od razu w samolocie. W bazie oficer w baraku
mówi po angielsku (napisy po polsku; {k('E')} = następne zdanie), mapa i tablica pokazują prawdziwe dane misji, a w biurze, baraku załogi, mesie, baraku meteo i spadochroniarni
stoją tablice z danymi gry. Potem {k('E')} przy motorówce: ok. 3–4 min rejsu do samolotu na kotwicy w lagunie (przytrzymane {k('E')} pomija). Rozkaz w prawym górnym rogu: sektor, pasmo okrętu, IFF (kod dnia), QNH. Ciśnienie wpisują piloci
na wysokościomierzach; wieża podaje je też na ATA kanał 1.</li>
<li><b>Rozruch z zimnego</b> — tak jak w rozdz. I; wiersz TY prowadzi krok po kroku.</li>
<li><b>Start</b> — zawsze dziobem pod wiatr; kotwica (lot zaczyna się na niej, gaz sam ją podnosi); klapy 20°; oderwanie ok. 70–80 kt.
Przed startem zamknąć włazy — przez dziób chlapie woda.</li>
<li><b>Patrol w sektorze</b> — wiersz MISJA podaje, gdzie jest sektor względem dziobu („30° w lewo, 25 Mm”). Nawigator liczy kurs,
radar szuka okrętu (SEARCH), radio nasłuchuje bazy i radiolatarni BZ.</li>
<li><b>Kontakt</b> — radar łapie okręt; radio melduje bazie depeszą <b>CONTACT</b> (Morse). Dopiero to zalicza etap.
Opcjonalnie radio namierza okręt po jego własnej telegrafii (rama DZ, {k('B')}).</li>
<li><b>Atak</b> — po potwierdzeniu bazy: bombardier zrzuca bomby, piloci torpedy. Okręt ma obronę przeciwlotniczą i strzela celnie.
W połowie patrolu przychodzi para <b>Zero</b>.</li>
<li><b>Powrót</b> — radiolatarnia BZ, IFF ON (inaczej baza ogłasza alarm), antena wleczona zwinięta.</li>
<li><b>Wodowanie ≤ 5 km od bazy</b>, poniżej 10 kt, zakotwiczenie → motorówka przy lewym włazie wiezie na molo, oficer w baraku omawia lot ({k('O')} pokazuje raport w każdej chwili). {k('E')} w baraku = następny lot (w sieci tylko host); {k('F2')} z fotela pilota = nowy lot bez powrotu do bazy.</li>
</ol>
<div class="note"><b class="t">TRYB NAUKI</b>
Domyślnie włączony: wiersz TY dopisuje „BRAK: …”, a przełącznik, który trzeba ruszyć, ma pulsujący złoty pierścień. Przy radiu i radarze
w prawym dolnym rogu są paski <b>LAMPY</b> (grzanie), <b>SYGNAŁ</b> i <b>STROJENIE</b>. Wyłączysz go w Ustawieniach, gdy znasz stanowisko.</div>
<h2>Pogoda w locie</h2>
<p>W chmurze niczego nie widać, rzuca i oblodzenie powyżej ok. 4 km (grzanie rurek Pitota — pulpit 25; szron z szyb zdejmuje ciepłe powietrze z nagrzewnicy mechanika). W ulewie prąd w dół
do 6 m/s — omijać szare kurtyny deszczu nisko nad wodą. Burza rzuca także stojących.</p>
<p>Zasięg radiowy z anteną wleczoną ok. 3000 km, ale <b>zwiń ją przed wodowaniem</b>.</p>
""")

# ---- 8: przeciążenia ----
add(f"""
<h1>VI. Przeciążenia i ruch w samolocie</h1>
<p>Stojąca załoga czuje to, co robi samolot. Gra liczy to osobno dla każdego gracza.</p>
<table>
<tr><th style="width:36mm">Sytuacja</th><th>Efekt</th></tr>
<tr><td>duże g</td><td>idziesz wolniej i przykucasz; powyżej ok. 4 g zamraczanie</td></tr>
<tr><td>mocny rzut w bok</td><td>zataczasz się, możesz upaść</td></tr>
<tr><td>prawie zero g</td><td>lecisz po kadłubie; uderzenie od ok. 4,5 m/s może zranić</td></tr>
<tr><td>przechył ≥ 30° / 45° / 50°</td><td>ciągnie w bok, kamera się przechyla / zataczasz się na niższą burtę / przewracasz się i zjeżdżasz</td></tr>
<tr><td>manewry i turbulencja</td><td>chód buja, wolniejszy krok</td></tr>
<tr><td>burza, szkwał</td><td>nagły podmuch wybija z równowagi (najmocniej w ogonie, w kabinie prawie wcale)</td></tr>
<tr><td>woda w kadłubie</td><td>po pas — chód ok. 2,5× wolniejszy</td></tr>
</table>
<div class="note warn"><b class="t">TRZYMAJ SIĘ</b>
{k('Shift')} trzymany: postać dociąga się do powierzchni, w którą ciągnie g (burta, sufit, gródź), staje na niej, a <b>W/S/A/D chodzi jak po podłodze</b>.
Przy ponad ok. 3 g wyrywa z rąk (ranny 2 g, ciężko ranny 1 g). Puścisz — odpadasz. Najbezpieczniej usiąść.</div>
<p>Kto upadnie na koję, stół albo w zęzę, sam zsuwa się na wolne miejsce. Do drzwi grodzi wystarczy iść mniej więcej prosto.
Na stromych schodkach idzie się wolniej.</p>
<p>Leżący, lecący i wiszący gracze wyglądają u innych jak bezwładne ciało.</p>
<p>Strzelec burtowy ma pas: rzuty wychylają go i zbijają celowanie, a przy prawie zerowym g wisi i nie strzela.
Kamerę można uspokoić w Ustawienia → Komfort kamery.</p>
""")

# ---- 9: walka ----
add(f"""
<h1>VII. Walka, naprawy, rany</h1>
<h2>Myśliwce Zero</h2>
<p>Para A6M atakuje nalotami z różnych stron, strzela krótko z 400–150 m i omija nasz samolot. Celuj w silnik i nasady skrzydeł.
Trafione Zero dymi albo się pali i spada. Załoga melduje je „na godzinie”.
Próbny atak na życzenie: {k('7')} lub {k('Home')} (4 km, losowa strona; przy kilku graczach tylko piloci).</p>
<h2>Strzelcy i amunicja</h2>
<ul class="chk">
<li>burtowy: podejdź do km, {k('F')}; {k('LPM')} ogień, krótkie serie (lufa się grzeje, zacięcie), {k('R')} rączka zamka lub nowa skrzynka</li>
<li>wieżyczki: {k('F')} w fotelu; po dwa km, 800 naboi, uzupełnienie 25 s</li>
<li>donoszenie: stojak z 8 skrzynkami przy prawej burcie; {k('R')} = weź / oddaj / odłóż; jedna skrzynka naraz</li>
<li>celuj <b>przed</b> cel: pocisk leci z prędkością samolotu</li>
</ul>
<h2>Naprawy instalacji — {k('J')}</h2>
<p>Po meldunku „Przerwana / Uszkodzona …” podejdź do miejsca trafienia i <b>trzymaj {k('J')}</b>. Każdy może pomóc; naprawa jest prowizoryczna.
Linki sterów i przewody paliwa — 35–40 s, wiązki prądu 25–30 s, kable wieżyczek 20 s. Przewód oleju w gondoli — nie do naprawy w locie (chorągiewka).
Bot-mechanik idzie naprawiać pieszo, 2× wolniej.</p>
<h2>Rany</h2>
<ul class="chk">
<li>trafienie rani jedną część ciała (głowa, klatka, brzuch, ręce, nogi); ranna ręka = słabsze stery, noga = wolny chód</li>
<li>rana od pocisku <b>krwawi</b>; nieopatrzona ciężka: omdlenie po ok. 3 min, śmierć po ok. 5</li>
<li>każdy ma jeden opatrunek osobisty: {k('J')} trzymany przy krwawiącym koledze 4 s; sam siebie 8 s, także w fotelu</li>
<li>trzy apteczki (przy mechaniku, u strzelców, w kuchni): {k('R')} bierze i odwiesza, {k('J')} otwiera; klikasz środek, a on trafia na pasującą ranę</li>
<li>mokry na wietrze (wybita szyba, deszcz) stygnie: dreszcze, słabe ręce, poniżej 31 °C omdlenie; koc leży na kojach, {k('R')} bierze go i okrywa zmarzniętego</li>
<li>nieprzytomny nie steruje i nie strzela; ściągnij go z fotela trzymając {k('F')} ok. 2,5 s</li>
<li>ranią też odpryski blachy, odłamki obok (do 2–3 m), upadek z nóg i twarde wodowanie</li>
</ul>
<p>Lista graczy pokazuje stan: ranny / KRWAWI / NIEPRZYTOMNY. {k('F8')} leczy wszystkich (do prób). Boty nie odnoszą ran.</p>
""")

# ---- 9a: wieżyczki, pancerz, tonięcie ----
add(f"""
<h1>VII-A. Wieżyczki, pancerz, tonięcie</h1>
<h2>Wieżyczki (dziób, grzbiet, ogon)</h2>
<p>Każda ma skrzynkę przełączników i działa jak prawdziwe urządzenie: napęd ma <b>rozbieg</b> i brzęczy pompa hydrauliczna, ciśnienie spada, gdy pompa stoi.</p>
<table>
<tr><td style="width:30mm"><span class="pl">LANDING LOCK</span></td><td>blokada luf do lądowania i startu; wchodzi tylko przy lufach złożonych i poziomych (±7°)</td></tr>
<tr><td><span class="pl">MAIN POWER, PUMP</span></td><td>zasilanie i pompa; bez nich wieżyczka dobiega i staje</td></tr>
<tr><td><span class="pl">GUN SIGHT, GUNS</span></td><td>siatka celownika i spust (OFF = wyłączone)</td></tr>
<tr><td><span class="pl">GUN CHARGER</span></td><td><b>SAFE / FIRE</b>; czarna gałka napina oba km ciśnieniem z instalacji (jedno napięcie bierze 13 % ciśnienia, poniżej 55 % gałka nie działa)</td></tr>
<tr><td>okna <span class="pl">LEFT / RIGHT GUN</span></td><td>kliknięcie wyjmuje utkwioną łuskę (tylko przy zamku z tyłu)</td></tr>
</table>
<p><b>Zacięcia.</b> Każda lufa zacina się osobno, druga strzela dalej. <i>Niewypał</i> usuwa samo napięcie ({k('R')} albo gałka). <i>Urwana łuska</i>: ustaw SAFE, naciśnij gałkę,
wyjmij łuskę ręką w oknie, ustaw FIRE, napnij gałką. Taśma założona po opróżnieniu też czeka na napięcie.
Trzymany {k('Alt')} = puszczony czuwak rękojeści: pompa i lufy stają, a {k('LPM')} klika środkiem ekranu. Wieżyczkę dziobową odcina też przełącznik na skrzynce bombardiera.
Bot siadający do wyłączonej wieżyczki sam ją załącza.</p>
<h2>Pancerz i trafienia</h2>
<p>Płyty pancerne zatrzymują pociski i odłamki; trafione radio, radar i tablica mechanika psują się. Pociski karabinowe 7,7 mm nie odrywają dużych części kadłuba.
Szyby pękają od pocisków, a odłamki szkła ranią załogę. Pożar silnika maleje do płomyka przy źródle, gdy dogasa. Pożary zbiorników opisuje podręcznik Nr 5.</p>
<h2>Tonięcie samolotu</h2>
<p>Rozbity kadłub osiada w ok. 90 s i opiera się na skrzydłach. Po 240 s albo po meldunku „zatonął” samolot idzie pod wodę dziobem lub ogonem w dół i zatrzymuje się
60 m pod powierzchnią; kto został w środku, ma przed oczami ciemniejącą wodę. Kotwica ma widoczną linę. Dlatego: wsiadaj do tratwy (rozdz. VIII), zanim będzie za późno.
Rozbicie bliżej niż 5 km od bazy nie włącza jeszcze trybu awaryjnego — nikt po tratwę nie przypływa.</p>
""")

# ---- 10: poza samolotem ----
add(f"""
<h1>VIII. Wyjście z samolotu</h1>
<p>Wyjść można <b>zawsze</b>: na wodzie i w locie, silniki i kotwica nie mają znaczenia. Wszystkie włazy otwiera klik w uchwyt;
pokrywa po otwarciu zostaje otwarta (zamknij przed startem).</p>
<table>
<tr><td style="width:36mm"><b>Na wodzie</b></td><td>{k('E')} przy włazie: wyjście na skrzydło, grzbiet kadłuba lub prosto do wody (właz burtowy przy strzelcach, wejściowy w dziobie). {k('E')} z zewnątrz = wejście.
Spacja = skok; gdy samolot rozpędzi się powyżej ok. 15 kt, pęd powietrza cię zrywa.</td></tr>
<tr><td><b>W wodzie</b></td><td>{k('W')}{k('A')}{k('S')}{k('D')}, {k('Shift')} szybciej. Powrót włazem burtowym za skrzydłem ({k('E')}). Dalej niż 200 m {k('E')} wzywa ratowników.</td></tr>
<tr><td><b>W locie</b></td><td>{k('E')} przy włazie — skok. {k('Spacja')} — spadochron (czasza po minięciu ogona; skacz powyżej ok. 100 m). WASD ściąga linki. Po lądowaniu z dala od samolotu {k('E')} — ratownicy odwożą na pokład.</td></tr>
<tr><td><b>Tratwa / kotwica</b></td><td>{k('4')} (albo Insert) kotwica, {k('5')} (End) wyrzuca tratwę przez prawy właz burtowy (może też każdy, kto przy nim stoi), {k('6')} (Delete) odcina linę, {k('0')} sadza całą załogę, także boty.
Kotwica tylko na wodzie, poniżej 6 kt. {k('E')} przy prawym włazie albo z wody obok tratwy wsiada, {k('E')} w tratwie wraca na pokład. Tratwa z ludźmi nie da się zwinąć ani stracić; odpływają na 40 m i trzymają się blisko. Ruszenie z tratwą na holu powyżej 8 kt zrywa linę.</td></tr>
<tr><td><b>Wędka</b></td><td>{k('R')} — linka; trzymaj {k('LPM')} i puść: rzut; gdy bierze, kliknij: zacięcie; trzymaj, aby ciągnąć, puść, gdy ryba odjeżdża. Najlepiej o świcie i o zmierzchu. Ciguatera: trujące do wody.</td></tr>
</table>
<div class="note"><b class="t">UWAGA</b>
Do kuchni i na rufę schodzi się drzwiami po lewej burcie, za stołem nawigatora, tuż przed mechanikiem.
Kliknij drzwi, żeby je otworzyć; schodki prowadzą do lewego przejścia.</div>
""")

# ---- 11: boty ----
add(f"""
<h1>IX. Boty i rozkazy</h1>
<p>Stanowiska bez gracza obsadzają boty (lista „boty:” pod graczami, postać z podpisem „bot”). Usiądź ({k('F')}) albo stój przy pulpicie dłużej niż 2 s —
bot ustępuje; gdy odejdziesz, wraca po ok. 10 s. Wyłącza je host (Ustawienia → Sterowanie).
<b>Startuje i ląduje zawsze człowiek.</b></p>
<table>
<tr><th style="width:23mm">Bot</th><th>Co robi</th></tr>
<tr><td>Mechanik</td><td>rozruch wg wiersza TY, pilnuje temperatur, paliwa i bezpieczników; stosuje obejścia (przerwa INVERTER, zawór HULL TANK po awarii pompy, iskrowniki); idzie naprawiać i melduje na miejscu</td></tr>
<tr><td>Radio</td><td>rozruch, nasłuch, GO-9; po kontakcie nadaje CONTACT (ponawia); w drodze powrotnej DZ na BZ i zwija antenę; SOS po awaryjnym wodowaniu</td></tr>
<tr><td>Radar</td><td>rozruch, SEARCH; co minutę melduje echo okrętu; w drodze powrotnej BEACON</td></tr>
<tr><td>Nawigator</td><td>kurs z poprawką na wiatr: do sektora, kwadrat poszukiwań, do okrętu, do bazy</td></tr>
<tr><td>2. pilot</td><td>przygotowanie pulpitu, wywołania prędkości; <b>gdy pilot wstanie, prowadzi sam</b> (kurs, wysokość ≥ 500 ft, 115–150 kt, chowa klapy; na jednym silniku 118 kt, bez obu szybuje 112 kt; radzi sobie z postrzelanym skrzydłem i przerwaną linką); nie startuje, nie ląduje, nie robi uników</td></tr>
<tr><td>Bombardier</td><td>w dziobie: po kontakcie przygotowuje tablicę, po rozkazie ataku zaznacza okręt i podaje poprawki; zrzuca serię 4 bomb, jeśli tor mija cel o mniej niż 120 m i przechył &lt; 15°; sam blokady wyrzutników nie zdejmuje. Kartka {k('Tab')}: „Zrzucaj bomby”, „Nie zrzucaj”, „Raport bombardiera”</td></tr>
<tr><td>Strzelcy</td><td>celują z wyprzedzeniem, ogień od ok. 700 m krótkimi seriami, sami usuwają zacięcia</td></tr>
</table>
<p>Siadasz w fotelu pilota ({k('F')}) — stery od razu są twoje. Rozkazy i pytania do botów: <b>kartka pod {k('Tab')}</b> (rozdz. IV). Dla 2. pilota m.in.
<b>Trzymaj kurs</b>, <b>Kurs nawigatora</b>, <b>Krąż w miejscu</b>, <b>Leć do bazy</b>. Gdy bombardier ma cel w celowniku, a P.D.I. jest ON, bot prowadzi na cel.</p>

""")

# ---- 12: pogoda ----
add(f"""
<h1>X. Pogoda i pora dnia</h1>
<p>Host wybiera w menu <b>porę dnia</b>: świt, rano, południe, popołudnie, zmierzch, noc, przed świtem lub losowo — oraz <b>pogodę</b>:
pogodnie, zachmurzenie, szkwały, burza, losowo. Klienci dostają ustawienia od hosta.</p>
<ul class="chk">
<li>start zawsze dziobem <b>pod wiatr</b> (kierunek w telemetrii i w depeszy WEATHER)</li>
<li>nocą i w deszczu okręt widać z bliska — szukać radarem</li>
<li>w nocy mechanik przełącza oświetlenie przedziałów na <b>RED</b> (pokrętło 37); {k('L')} czerwona latarka</li>
<li>burza: pioruny, grzmoty, podmuchy osobno na każde skrzydło; stojących rzuca — usiądź albo trzymaj {k('Shift')}</li>
<li>deszcz: krople na szybach, wycieraczki (pulpit 5) przy rozbiegu; w ulewie prądy w dół</li>
<li>lód powyżej ok. 4 km w chmurze: grzanie szyb i Pitota ON</li>
</ul>
<p>Wiatr, stan morza i fale wpływają na rozbieg i wodowanie: ciężkie morze zmniejsza bezpieczne przyziemienie i uderza w kadłub.
Baza podaje wiatr i stan morza depeszą <b>WEATHER</b>.</p>
<h2>Liczby do zapamiętania (zgodnie z AN 01-35ED-1)</h2>
<table>
<tr><td>start</td><td>klapy 20°, trymer lekko nos w górę, 49 inHg i 2800 obr/min, oderwanie 70–80 kt, nos ok. 4–5° na redanie</td></tr>
<tr><td>przelot</td><td>ok. 33,5 inHg, 2150 obr/min, 140 kt</td></tr>
<tr><td>klapy</td><td>wysuwać poniżej 108 kt; powyżej 110 kt niszczą się (115 kt po ok. 6 s)</td></tr>
<tr><td>Vne</td><td>210 kt; obroty powyżej 3100 niszczą silnik</td></tr>
<tr><td>wodowanie</td><td>pod wiatr, klapy poniżej 108 kt, podejście 95–100 kt, opadanie najwyżej 200 ft/min, dotyk ok. 80 kt</td></tr>
<tr><td>głowice</td><td>temperatura do 218 °C (start 248); ciśnienie paliwa ok. 17 psi; napięcie 28 V</td></tr>
</table>
""")

# ---- 13: karta skrótów + błędy ----
add(f"""
<h1>XI. Karta skrótów</h1>
<p style="text-align:center;font-size:7.5pt;margin-bottom:1mm">— wyciąć i trzymać przy monitorze —</p>
<div class="cols" style="font-size:7.8pt">
<table>
<tr><th colspan="2">Wszyscy</th></tr>
<tr><td>{k('WASD')}</td><td>chód / ster</td></tr>
<tr><td>{k('Ctrl')}</td><td>kucanie</td></tr>
<tr><td>{k('Shift')}</td><td>trzymaj się</td></tr>
<tr><td>{k('F')}</td><td>fotel</td></tr>
<tr><td>{k('E')}</td><td>właz</td></tr>
<tr><td>{k('J')}</td><td>napraw / opatrz / otwórz apteczkę</td></tr>
<tr><td>{k('R')}</td><td>amunicja / zamek</td></tr>
<tr><td>{k('B')}</td><td>lornetka</td></tr>
<tr><td>{k('L')}</td><td>latarka</td></tr>
<tr><td>{k('M')}</td><td>mapa / kartka</td></tr>
<tr><td>{k('\\')}</td><td>interkom</td></tr>
<tr><td>{k('Tab')}</td><td>kartka rozkazów</td></tr>
<tr><td>{k('.')}</td><td>checklista</td></tr>
<tr><td>{k('Alt')}</td><td>rozglądanie</td></tr>
<tr><td>{k('N')}</td><td>czysty ekran</td></tr>
<tr><td>{k('O')}</td><td>omówienie lotu</td></tr>
<tr><td>{k('F1')}</td><td>ściągawka</td></tr>
<tr><td>{k('F12')}</td><td>zgłoś błąd</td></tr>
</table>
<table>
<tr><th colspan="2">Piloci</th></tr>
<tr><td>{k('WASD')}</td><td>stery</td></tr>
<tr><td>{k('Q')}{k('E')}</td><td>pedały</td></tr>
<tr><td>{k('Shift')}{k('Ctrl')}</td><td>gaz + / −</td></tr>
<tr><td>{k('1')}{k('2')}{k('3')}</td><td>L / P / oba</td></tr>
<tr><td>{k('Y')}{k('H')}</td><td>obroty</td></tr>
<tr><td>{k(']')}{k('[')}</td><td>klapy w dół / w górę</td></tr>
<tr><td>{k('T')}{k('G')}</td><td>trymer wys.</td></tr>
<tr><td>{k('Z')}{k('X')}</td><td>trymer kier.</td></tr>
<tr><td>{k('K')}</td><td>chorągiewka</td></tr>
<tr><td>{k('I')}</td><td>zapłon</td></tr>
<tr><td>{k('`')}{k('8')}</td><td>drążek myszą</td></tr>
<tr><td>{k('4')}{k('5')}{k('6')}{k('0')}</td><td>kotwica, ponton, lina, załoga</td></tr>
<tr><th colspan="2">Mechanik</th></tr>
<tr><td>{k('U')}</td><td>rozruch wybranego silnika</td></tr>
<tr><th colspan="2">Radio</th></tr>
<tr><td>{k('Spacja')}</td><td>klucz</td></tr>
<tr><td>{k('PgUp')}{k('PgDn')}</td><td>lista depesz</td></tr>
<tr><td>{k('Enter')}</td><td>NADAJ</td></tr>
<tr><td>{k('Backsp')}</td><td>przerwij</td></tr>
<tr><td>{k('B')}</td><td>namiar z ramy DZ</td></tr>
</table>
</div>
<h2>Zgłaszanie błędów — {k('F12')}</h2>
<p>Opisz problem, Enter. Zapis z zrzutem ekranu ląduje w katalogu <span class="pl">zgloszenia</span> obok exe — po teście prześlijcie ten katalog.
Do prób: {k('F2')} szybki start z pracującymi silnikami / nowy lot, {k('F3')} reset w powietrzu, {k('F9')} znów zimny samolot, {k('F6')}/{k('F7')} awarie losowe i natychmiastowa,
{k('F8')} naprawa i leczenie, {k('F11')} lista awarii.</p>
""")

import subprocess
html = dokument('Podręcznik pokładowy Nr 0 — Instrukcja ogólna', S)
open('/tmp/pod/ogolna.html', 'w').write(html)
