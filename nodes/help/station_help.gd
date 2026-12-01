## Karty pomocy przy stanowiskach: co robi każdy klawisz i przycisk w grze,
## co pokazują zegary i krótkie listy kontrolne. Tylko to, co jest w kodzie
## (docs/SYSTEMS.md, docs/AUDYT.md, InputSetup, stanowiska). Czyste dane,
## bez sceny: wyświetla je HelpOverlay, wywołują H albo podkładka przy stanowisku.
## Karta = {title, blocks: Array[[nagłówek, Array[wiersz]]]}; w wierszu
## "klawisz | opis" lewa część jest wyróżniona.
class_name StationHelp
extends RefCounted

## Kolejność kart przy przeglądaniu strzałkami.
const ORDER: PackedStringArray = ["general", "pilot", "copilot", "engineer", "navigator", "bombardier",
		"radio", "bomb_bay", "top_turret", "ball_turret", "waist_left", "waist_right", "tail",
		"nose_gun", "cheek_gun", "radio_gun"]

## Stanowiska, które dzielą kartę z innym.
const ALIAS: Dictionary = {"copilot": "pilot"}


static func has_card(station: String) -> bool:
	return card(station).size() > 0


static func card(station: String) -> Dictionary:
	var key: String = station
	match key:
		"general":
			return _general()
		"pilot", "copilot":
			return _pilot(station)
		"engineer":
			return _engineer()
		"navigator":
			return _navigator()
		"bombardier":
			return _bombardier()
		"radio":
			return _radio()
		"bomb_bay":
			return _bomb_bay()
		"top_turret":
			return _turret("Wieżyczka górna", "obraca się o 360°, lufy unoszą się w górę; ruch jest wolniejszy niż mysz",
					"elec/top_turret")
		"ball_turret":
			return _turret("Wieżyczka kulowa", "obraca się o 360°, lufy celują w dół i na boki; kula jest pod podłogą, wchodzi się z góry",
					"elec/ball_turret")
		"waist_left", "waist_right":
			return _gun("Strzelec burtowy (%s)" % ("lewy" if station == "waist_left" else "prawy"),
					"dwa okna burtowe naprzeciw siebie; ruchomy karabin .50 na czopie przy oknie")
		"tail":
			return _gun("Strzelec ogonowy", "dwa karabiny .50 w kołysce na końcu ogona; wejście na czworakach przez tył kadłuba")
		"nose_gun":
			return _gun("Karabin nosowy", "karabin .50 w gnieździe kulowym w przedniej szybie nosa")
		"cheek_gun":
			return _gun("Karabin policzkowy", "karabin .50 w gnieździe w lewym oknie nosa")
		"radio_gun":
			return _gun("Karabin .30 radiooperatora", "lżejszy karabin .30 we włazie w dachu radia (kaliber .30, nie .50)")
	return {}


static func _general() -> Dictionary:
	return {"title": "Ogólne: poruszanie się i obsługa", "blocks": [
		["Chodzenie i patrzenie", [
			"W A S D | chodzenie po kadłubie (w locie podłoga się rusza: trzymaj się)",
			"Mysz | rozglądanie; klik lewym łapie kursor, Esc go puszcza",
			"Shift | trzymaj uchwyt lub linę, gdy jesteś blisko (przy turbulencji nie przewraca)",
			"C (trzymany) | przybliżenie widoku do czytania zegarów",
			"F2 | widok z zewnątrz (wnętrze znika); F2 ponownie wraca",
			"F3 | przełącza nakładkę debug (dane lotu i silników)",
		]],
		["Obsługa celownikiem", [
			"Celownik | krzyżyk na środku ekranu; gdy się żółci, wskazujesz element",
			"LPM | przełącznik: zmień położenie; przycisk: trzymaj; dźwignia i pokrętło: przeciągaj w pionie",
			"PPM / LPM | kołyska (klapy) i wielopozycyjne gałki radia: w prawo / w lewo",
			"Kółko myszy | kręci gałką radiostacji pod celownikiem",
			"Skrzynka przy stanowisku | regulator tlenu A-12: AUTO-MIX (wył. = czysty tlen), AWAR. (ciągły wypływ); KOMB. kombinezon grzewczy",
		]],
		["Siadanie", [
			"F | usiądź przy stanowisku (podpowiedź pod celownikiem) albo wstań",
			"Zasada | przełączniki i dźwignie działają na stojąco; siadanie nic nie odblokowuje",
			"Fotel pilota | siedząc wiążesz stery lotu: W/S, A/D, Q/E, gaz",
			"Stanowisko strzeleckie | siedząc wiążesz broń: mysz celuje, LPM strzela",
		]],
		["Ta pomoc", [
			"H | karta pomocy najbliższego stanowiska (albo ogólna, gdy nie ma żadnego w pobliżu)",
			"Podkładka z notatnikiem | stoi przy każdym stanowisku; LPM na niej otwiera tę kartę",
			"← → | przełączanie kart, Esc / H | zamknięcie",
		]],
		["Klawisze lotu (pilot)", [
			"Z | autopilot wł./wył. (na starcie samolot leci na autopilocie)",
			"1 / 2 / 3 / 4 / 5 | debug: zakręt 60° w lewo / w prawo, nurkowanie, poziom, start z pasa",
			"T | debug: silna turbulencja",
		]],
	]}


static func _pilot(station: String) -> Dictionary:
	var seat: String = "Fotel pilota (lewy)" if station == "pilot" else "Fotel drugiego pilota (prawy)"
	return {"title": seat, "blocks": [
		["Stery z klawiatury (tylko siedząc w fotelu pilota lub drugiego pilota)", [
			"W / S | drążek: od siebie / do siebie (S unosi nos)",
			"A / D | lotki: przechył w lewo / w prawo (strzałki też działają)",
			"Q / E | pedały: ster kierunku w lewo / w prawo",
			"PgUp / PgDn (lub = / -) | gaz wszystkich silników",
			"Home / End | trymer wysokości: nos w dół / w górę",
			"B | hamulce (trzymany); P hamulec postojowy; L blokada kółka ogonowego",
			"G | podwozie; ] / [ klapy w dół / w górę (co 25%)",
			"Z | autopilot wł./wył.; ruch drążkiem lub pedałami (W/S, A/D, Q/E) sam go wyłącza",
		]],
		["Od nawigatora", [
			"Napis u góry ekranu | kurs, wysokość i następny punkt podane z mapy nawigatora (świeże na żółto)",
			"Przy włączonym autopilocie kurs i wysokość przejmuje on sam; ręcznie trzymaj podany kurs na FLUXGATE",
		]],
		["Dźwignie i przełączniki (celownikiem, także na stojąco)", [
			"Pulpit środkowy | GAZ, TURBO, OBR (obroty), MIESZ (mieszanka) osobno dla silników 1-4",
			"ISKR, START | zapłon; rozrusznik (START trzymaj); OSŁ osłony chłodzące; CHOR chorągiewka",
			"Panel boczny pilota | BOOST (pompy paliwa), PRĄDN (prądnice), GRZ. PITOTA, REFLEKTORY, KOMBINEZON",
			"Panel boczny drugiego pilota | PRZETW. i PRZETW. ZAP., RADIO, OŚW. TABLICY, KOMBINEZON",
			"Tablica | AKU L/P, ZAW. PAL 1-4, ROZCIEŃCZ i INTERC. 1-4, POMPA HYD, POMPA RĘCZ., ODLADZ., PODCIŚN. 2/3",
			"ODL. L SKRZ., ODL. P SKRZ., ODL. OGON | grupy odladzaczy: rozdzielacz (ODLADZ.) pompuje tylko włączone",
			"ZBIORNIK | pokrętło: który zbiornik pokazuje wskaźnik ilości paliwa",
		]],
		["Zegary", [
			"RPM, IN HG, OIL, CHT | stan każdego z 4 silników",
			"FUEL PSI, FUEL QTY | ciśnienie i ilość paliwa; HYD PSI hydraulika; SUCTION podciśnienie",
			"GEN LOAD, VOLTS | prądnice i napięcie sieci; OXYGEN PSI i FLOW tlen tego fotela",
			"MPH, ALT, FLUXGATE, TURN, PDI | prędkość, wysokość, kurs i skręt",
		]],
		["Lista: start silnika (silnik N = 1-4)", [
			"1 | AKU L i AKU P włączone, ZAW. PAL N włączony, BOOST N włączony",
			"2 | MIESZ N na AUTO-RICH, OBR N do przodu, GAZ N lekko otwarty",
			"3 | ISKR N włączone, potem trzymaj START N, aż RPM N wzrośnie",
			"4 | PRĄDN N włączona, obserwuj OIL PSI N, CHT N i FUEL PSI N",
			"5 | OSŁ N otwarte na ziemi; po zgaszeniu silnika CHOR N ustawia łopaty w chorągiewkę",
		]],
		["Lista: lot na ręcznym sterowaniu", [
			"1 | usiądź (F) i ruszaj drążkiem lub pedałami: autopilot wyłącza się sam (albo wciśnij Z)",
			"2 | na pasie: zwolnij P, gaz PgUp; po starcie G schowa podwozie",
			"3 | zakręty: A/D z lekkim Q/E; Home/End odciąża drążek",
			"4 | Z włącza autopilot, który przejmuje bieżący kurs, wysokość i prędkość",
		]],
	]}


static func _engineer() -> Dictionary:
	return {"title": "Stanowisko mechanika pokładowego (panel w stylu B-29)", "blocks": [
		["Co to jest", [
			"Dodatek do gry: B-17F nie miał osobnego panelu mechanika. Panel na prawej burcie za drugim pilotem",
			"pokazuje te same dane z instalacji co tablica pilotów, zebrane w jednym miejscu.",
			"Siadanie na stołku (F) nie daje broni ani sterów; zegary czyta się też na stojąco (C przybliża).",
		]],
		["Zegary (tylko odczyt)", [
			"ENGINES 1-2, 3-4 | OIL PSI, OIL °C, CHT: olej i temperatura głowic",
			"FUEL | FUEL PSI 1-4 ciśnienie paliwa, CARB AIR temperatura do gaźnika",
			"SYSTEMS | OXYGEN, HYD PSI, SUCTION, FUEL QTY, CLOCK, AC VOLTS",
			"GENERATOR LOAD | GEN 1-4 LOAD obciążenie prądnic, VOLTS napięcie sieci",
		]],
		["Na co patrzeć", [
			"Spadek OIL PSI lub FUEL PSI | wyciek albo zamknięty zawór (ZAW. PAL, BOOST na tablicy pilotów)",
			"GEN LOAD = 0 przy pracującym silniku | prądnica wyłączona lub uszkodzona",
			"Wysoki CHT | za mało chłodzenia (OSŁ na tablicy pilotów)",
			"HYD PSI w dół | pompa wyłączona albo przeciek (POMPA HYD, POMPA RĘCZ.)",
		]],
	]}


static func _navigator() -> Dictionary:
	return {"title": "Nawigator (nos, lewa burta)", "blocks": [
		["Zadanie", [
			"Poprowadzić samolot trasą z odprawy nad cel w wyznaczonym czasie i z powrotem, tak żeby paliwa starczyło z rezerwą",
			"Mapa na stole jest żywa: trasa, strefy flaku, dziennik paliwa i pozycja zliczeniowa liczą się na bieżąco",
			"Wszystko celownikiem, na stojąco albo siedząc (F siada / wstaje)",
		]],
		["Mapa: trasa", [
			"LPM na punkcie zwrotnym | chwyć i przesuń (puść LPM); punkty z odprawy są stałe",
			"PPM na odcinku | nowy punkt zwrotny (nie na odcinku IP → cel)",
			"PPM na punkcie zwrotnym | usuń punkt",
			"Kółko na punkcie | wysokość ±1000 ft (5000–30 000 ft)",
			"Kółko na zbiórce | krążenie ±5 min: tym ustawiasz czas nad celem",
		]],
		["Dziennik i paliwo", [
			"Wiersz odcinka | kurs geogr., wiatr, poprawka, kurs do utrzymania, GS, czas, galony, ile zostaje",
			"Werdykt na dole | PALIWO OK / NA STYK / ZA MAŁO wobec rezerwy",
			"Kółko na nagłówku dziennika | zamów paliwo ±50 gal (tylko na ziemi, przed startem)",
			"Nad celem (ramka w lewym górnym rogu) | wyznaczony czas i plan; na czerwono poza oknem ±5 min",
		]],
		["Wiatr: dryfomierz B-3 (z prawej, przy fotelu)", [
			"LPM na okularze | widok w dół; Esc lub F odchodzi",
			"Mysz w poziomie / kółko | obróć siatkę, aż ziemia płynie wzdłuż linii: kąt = znos",
			"LPM, LPM | punkt ziemi na przednim, potem na tylnym drucie: prędkość względem ziemi",
			"PPM | wpisz zmierzony wiatr do dziennika (gwiazdka *)",
			"Prognoza z odprawy bywa zła: bez pomiaru samolot zjeżdża z trasy",
		]],
		["Pozycja i prowadzenie", [
			"Niebieski krzyżyk DR | pozycja zliczeniowa z kursu, prędkości i wiatru z dziennika",
			"PPM na pustej mapie | namiar: rozpoznałeś wybrzeże, miasto, rzekę, więc samolot jest tu",
			"PODAJ KURS PILOTOWI | kurs i wysokość do aktywnego punktu; autopilot je przejmuje",
			"CIĄGLE | prowadzenie ciągłe, kurs podawany co 30 s",
			"Po zrzucie mapa pisze, jak daleko od celu spadły bomby; po powrocie pokazuje prawdziwy ślad",
		]],
		["Zegary (odczyt)", [
			"MPH, ALT | prędkość przyrządowa; wysokość [ft]",
			"FLUXGATE, RADIO COMP | kurs z kompasu; namiar względny radiokompasu",
			"CLOCK, O2 PSI, O2 FLOW | zegar; tlen na tym stanowisku",
			"C (trzymany) | przybliża tarcze",
		]],
		["Obok", [
			"Karabin policzkowy w lewym oknie nosa to osobne stanowisko (F przy nim)",
			"Nos jest oddzielony od kokpitu wąskim tunelem pod pokładem pilotów",
		]],
	]}


static func _bombardier() -> Dictionary:
	return {"title": "Bombardier (nos)", "blocks": [
		["Stan w grze", [
			"Przed fotelem stoi model celownika Norden, na razie tylko rekwizyt: nie celuje i nie zrzuca",
			"Zrzut bomb obsługuje się z kładki komory bombowej (karta: Komora bombowa)",
		]],
		["Obok", [
			"Karabin nosowy .50 w przedniej szybie: osobne stanowisko, siadasz F przy karabinie",
			"Karabin policzkowy w lewym oknie: osobne stanowisko",
			"Z nosa wraca się tunelem pod pokładem pilotów; po drabince w górę do kokpitu",
		]],
		["Wspinanie", [
			"W / S | przy drabince: w górę / w dół (patrząc w dół, W schodzi)",
			"Shift | trzymaj uchwyt przy turbulencji",
		]],
	]}


static func _radio() -> Dictionary:
	return {"title": "Radiooperator", "blocks": [
		["Obsługa", [
			"LPM | przełącznik; LPM / PPM na gałce wielopozycyjnej: w prawo / w lewo",
			"Kółko myszy lub przeciąganie w pionie | kręci gałkami strojenia i głośności",
			"Klucz telegraficzny | trzymaj LPM: nadajesz, dopóki trzymasz",
			"Radiostacją można kręcić na stojąco obok; F tylko sadza przy stoliku",
		]],
		["Elementy", [
			"Odbiornik | głośność, strojenie, zakres (6 zakresów), BFO, AVC",
			"Nadajnik | zespół strojenia TU-5..TU-9 (każdy ma swój zakres), rodzaj emisji CW / TONE / VOICE, moc",
			"Antena | strojenie anteny, wybór: stała lub wypuszczana",
			"Pulpit przełączników | interkom, nadajnik łącznikowy, odbiornik, przetwornica, radio dowódcze, IFF, radiokompas, oświetlenie paneli",
			"INTERKOM | wyłączony: cała załoga traci interkom; głośność interkomu na skrzynce po prawej",
			"COMPASS | zasila radiokompas: bez niego wskazówka RADIO COMP u nawigatora i pilota stoi",
			"COMMAND, IFF | nadajniki radiostacji dowódczej (działają z RADIO w kokpicie) i IFF: pobierają prąd z instalacji",
			"Sprzężenie anteny TU | przełącznik 1-4 przy zespołach TU-5..TU-8: najlepsze położenie rośnie z częstotliwością",
			"Mierniki | prąd anteny i prąd anodowy nadajnika",
		]],
		["Lista: nadawanie", [
			"1 | włącz przetwornicę (zasilanie) i nadajnik łącznikowy; bez napięcia na szynie radio milknie",
			"2 | wybierz zespół strojenia nadajnika (TU) i rodzaj emisji",
			"3 | zwolnij blokadę TU i dostrój nadajnik; potem zablokuj blokadą",
			"4 | dostrój antenę tak, żeby prąd anteny osiągnął maksimum, a prąd anodowy wyraźnie spadł (rezonans)",
			"5 | moc w górę i trzymaj klucz",
		]],
		["Lista: odbiór", [
			"1 | włącz odbiornik, ustaw zakres i głośność (słychać na słuchawkach, siedząc przy stoliku)",
			"2 | strojenie odbiornika: przy stacji podpowiedź pokazuje jej nazwę",
			"3 | telegrafię (CW) słychać dopiero z BFO; fonię słuchaj z BFO wyłączonym",
			"4 | AVC wyrównuje głośność stacji i ścisza szum; bez AVC słabe stacje giną w szumie",
			"Stacje | radiolatarnia 330 kc, baza 4595 kc (CW), stacja meteo 2790 kc (CW), fonia 6440 kc",
		]],
		["Obok", [
			"Karabin .30 we włazie w dachu radia: osobne stanowisko (karta: Karabin .30)",
		]],
	]}


static func _bomb_bay() -> Dictionary:
	return {"title": "Komora bombowa (kładka)", "blocks": [
		["Dźwignie na grodzi (celownikiem, LPM)", [
			"Dźwignia drzwi | otwiera i zamyka drzwi; pełny ruch trwa ok. 7 s i wymaga prądu",
			"Zrzut bomb | uruchamia zrzut kolejno (co ok. 0,35 s, od dołu, przód przed tyłem)",
			"Salwa awaryjna | otwiera drzwi, jeśli zamknięte, i zrzuca wszystko naraz",
			"Lampki | ZAMKNIĘTE, OTWARTE, GOTOWE: zrzut jest możliwy tylko przy całkowicie otwartych drzwiach",
		]],
		["Bomby", [
			"Zawleczka na każdej bombie | LPM wyjmuje (bomba UZBROJONA) albo wkłada (zabezpieczona)",
			"Bomba zrzucona z zawleczką spada nieuzbrojona i nie wybucha",
		]],
		["Lista: zrzut", [
			"1 | idź kładką do komory (W, wąsko; Shift przy turbulencji)",
			"2 | wyjmij zawleczki z bomb, które mają być uzbrojone",
			"3 | dźwignia drzwi: otwórz i poczekaj, aż zapali się GOTOWE",
			"4 | Zrzut bomb; po wszystkim zamknij drzwi",
			"Awaryjnie | Salwa zrzuca wszystko od razu, także bomby z wyjętą zawleczką",
		]],
	]}


static func _turret(name: String, desc: String, power: String) -> Dictionary:
	return {"title": name, "blocks": [
		["Obsługa (po usiadaniu F przy stanowisku)", [
			"Mysz | celowanie: wieżyczka podąża za wzrokiem z opóźnieniem napędu (%s)" % desc,
			"LPM | ogień z dwóch .50, dopóki trzymasz",
			"F | wstań i opuść wieżyczkę",
			"C | przybliżenie widoku",
		]],
		["Zasilanie", [
			"Napęd obrotu to silnik elektryczny z instalacji 24 V (%s)" % power,
			"Bez prądu (wyłączone prądnice, uszkodzony przewód) wieżyczka stoi nieruchomo",
		]],
		["Wskazówki", [
			"Kropka na środku ekranu to miejsce, w które lecą pociski",
			"Pociski mają balistykę: przy ruchu własnym samolotu celuj z wyprzedzeniem",
			"Efekty strzału: błysk, łuski i smugi świetlne widać z zewnątrz",
		]],
	]}


static func _gun(name: String, desc: String) -> Dictionary:
	return {"title": name, "blocks": [
		["Obsługa (po usiadaniu F przy stanowisku)", [
			"Mysz | celowanie ruchomym karabinem w granicach okna (%s)" % desc,
			"LPM | ogień, dopóki trzymasz",
			"F | wstań",
			"C | przybliżenie widoku",
		]],
		["Wskazówki", [
			"Kropka na środku ekranu to miejsce, w które lecą pociski",
			"Karabin ma ograniczenia ruchu: przy skrajnym wychyleniu przestaje podążać za myszą",
			"Strzelcy burtowi stoją plecami do siebie; każdy ma swoje okno",
		]],
	]}
