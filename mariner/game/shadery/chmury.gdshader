// Chmury objętościowe z pola pogody (Sim/Pogoda.cs → tekstura „pole”): te same miejsca, w których fizyka liczy chmurę,
// deszcz i prądy. Jeden prostokąt na cały ekran; dla każdego piksela promień od kamery przez warstwę chmur
// (podstawa … wierzchołki) w kilkudziesięciu krokach, aż do najbliższej bryły sceny (bufor głębi).
// Kształt: pole pogody mówi, gdzie jest chmura i jak gruba (grubsze = wyższa wieża, płaska podstawa jak u cumulusów
// pasatowych), szum 3D wygryza kłęby. Światło: słońce przez chmurę (prawo Beera + „puder” na brzegach, rozpraszanie
// do przodu — srebrne obwódki pod słońce), niebo z góry, ciemniejszy spód; nad deszczem prawie grafitowo.
// Daleko chmury toną w mgiełce (ten sam kolor co mgła sceny). W środku chmury kroki zaczynają się przy kamerze.
// Wydajność: puste kroki to jedno odczytanie pola 2D (długość kroku z odległości do brzegu chmury); pełny krok = 2 odczyty szumu
// + 1 próbka ku słońcu (dalej niż 15 km — bez); wejście w chmurę = 3 dodatkowe próbki (połowienie, żeby brzeg nie był ziarnisty).
shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, blend_premul_alpha, fog_disabled, shadows_disabled;

uniform sampler2D pole : filter_linear, repeat_enable;      // percentyl 0..1 (R)
uniform sampler3D szum3 : filter_linear, repeat_enable;
uniform sampler2D glebia : hint_depth_texture, filter_nearest;
uniform float okres = 32000.0;
uniform vec2 przesuniecie = vec2(0.0);
uniform float czas = 0.0;
uniform vec2 dryf = vec2(-5.0, 2.0);
#include "res://shadery/front.gdshaderinc"
uniform vec2 podstawa_ab = vec2(620.0);   // wysokość podstawy i wierzchołków nad morzem w układzie sceny (już z przesunięciem początku)
uniform vec2 wierzch_ab = vec2(1500.0);
uniform vec2 zachm_ab = vec2(0.0);
uniform vec2 jas_slonca = vec2(1.0);      // o ile słońce, niebo i odbicie od morza są jaśniejsze albo ciemniejsze niż przy kamerze
uniform vec2 jas_nieba = vec2(1.0);
uniform vec2 jas_dolu = vec2(1.0);
uniform vec3 kier_slonca = vec3(0.0, 0.7, -0.7);
uniform vec3 kolor_slonca : source_color = vec3(1.0, 0.98, 0.94);   // światło dochodzące do chmur (już przez atmosferę)
uniform vec3 kolor_nieba : source_color = vec3(0.35, 0.5, 0.75);    // światło nieba z góry
uniform vec3 kolor_dolu : source_color = vec3(0.12, 0.16, 0.2);     // odbite od morza (spody)
uniform vec3 kolor_mgly : source_color = vec3(0.70, 0.80, 0.92);
uniform float gestosc_mgly = 0.000045;
uniform float mgla_za_kabina = 0.0; // 1/m: część mgły sceny, której silnik nie rysuje w widoku z kabiny (SwiatPogoda.cs)
uniform float zasieg = 38000.0;
uniform float gestosc = 0.014;      // współczynnik wygaszania w pełnej chmurze [1/m] (C: dobrane do obrazu; cumulus realnie ~0,05, ale przy krokach 20–400 m daje twarde, ziarniste brzegi)
uniform int kroki = 40;
uniform float odstep = 0.1;         // m: prostokąt chmur stoi tak daleko od kamery; bliższe bryły (wnętrze własnego samolotu) zasłania test głębi

uniform vec3 blysk_poz = vec3(0.0); // wyładowanie: miejsce w układzie sceny i światło, które daje chmurze wokół siebie (Gra/Pioruny.cs)
uniform vec3 blysk_kol = vec3(0.0);
uniform float blysk_prom = 650.0;   // m

// największe nachylenie pola pogody [1/m] (policzone dla 40 ziaren: do 0,00166 pogodnie, 0,0012 w burzy)
const float NACHYLENIE = 0.0017;   // na froncie dochodzi nachylenie samego progu (fragment)
const float ZWIS = 60.0;   // m: o tyle strzępy spodu schodzą najniżej pod podstawę (średni poziom spodu zostaje przy podstawie, jak w fizyce)

// przesunięcie w pikselu: równomierny wzór (interleaved gradient noise), nie biały szum — sąsiednie piksele się uśredniają, nie sypią kropkami
float ign(vec2 p) { return fract(52.9829189 * fract(dot(p, vec2(0.06711056, 0.00583715)))); }

void vertex() {
	// głębia płaszczyzny „odstep”: ściana kabiny jest bliżej, więc chmura na niej się nie rysuje (także na krawędziach przy MSAA)
	vec4 pl = PROJECTION_MATRIX * vec4(0.0, 0.0, -odstep, 1.0);
	POSITION = vec4(VERTEX.xy * 2.0, pl.z / pl.w, 1.0);
}

// Daleka burza (cumulonimbus): wieże zwężające się ku górze, z kłębami we wszystkich trzech wymiarach („kalafior” 2,2, 1,1 i 0,5 km), a na szczycie
// kowadło rozpływające się na boki. Zwykły wzór z gest() daje pionowe ściany: jego obrys zależy tylko od pola 2D, więc z daleka burza była szarą kulisą.
float burza(vec3 q, float g, float hf) {
	float n = textureLod(szum3, vec3(q.x * 0.000035 + 0.21, 0.37 + q.y * 0.00004, q.z * 0.000035 + 0.63), 0.0).r;       // które wieże wyrosły, siodła między nimi (co ok. 7 km)
	float kleby = textureLod(szum3, q * vec3(0.00016, 0.00018, 0.00016), 0.0).r; kleby = 1.0 - 2.0 * abs(kleby - 0.5) * smoothstep(0.0, 0.12, abs(kleby - 0.5));   // zaokrąglone bąble z ostrymi bruzdami
	float ksztalt = mix(-0.05, 1.9, hf);
	ksztalt = mix(ksztalt, 1.35, smoothstep(0.68, 0.84, hf));                                             // kowadło: tylko nad najsilniejszymi wieżami
	float dol = smoothstep(0.0, 0.12, hf);
	float s = g - ksztalt + (n - 0.5) * 2.2 * dol + (kleby - 0.72) * 1.1 * dol * (1.0 - 0.8 * smoothstep(0.7, 0.85, hf));
	return smoothstep(0.0, 0.4, s) * smoothstep(0.0, 0.015, hf) * (1.0 - smoothstep(0.62 + 0.5 * (n - 0.3), 0.80 + 0.5 * (n - 0.3), hf)) * mix(1.0, 0.35, smoothstep(0.75, 0.9, hf)) * (1.0 - smoothstep(0.88, 1.0, hf + 0.25 * (0.7 - kleby)));
}

// gęstość 0..1 w punkcie (współrzędne sceny); g = pole na tej kolumnie, dd = udział drobnych kłębów (z bliska)
float gest(vec3 p, float g, float dd, float podstawa, float wierzch, float zachm) {
	float hf = clamp((p.y - podstawa) / max(wierzch - podstawa, 1.0), 0.0, 1.0);
	if (p.y <= podstawa - ZWIS || hf >= 1.0) return 0.0;
	vec3 q = vec3(p.x + przesuniecie.x - dryf.x * czas, p.y, p.z + przesuniecie.y - dryf.y * czas);
	float wb = smoothstep(0.12, 0.45, zachm) * (1.0 - dd), db = 0.0;
	if (wb > 0.0) { db = burza(q, g, hf) * wb; if (wb > 0.99) return db; }
	float n1 = textureLod(szum3, q * vec3(0.00045, 0.0008, 0.00045), 0.0).r;
	// wieża tym wyższa, im „grubsze” pole, z garbami z szumu; płaska podstawa, zaokrąglony wierzch
	float szczyt = clamp(0.08 + g * 0.75 + (n1 - 0.5) * 0.6 * g, 0.0, 1.0);
	// spód: ogólnie na poziomie kondensacji, ale pofalowany (garby ~500 m, strzępy ~100 m), cienkie brzegi chmury wyżej; amplitudy zgadnięte
	float h = p.y - podstawa - (n1 - 0.5) * 400.0 - 60.0 * (1.0 - smoothstep(0.0, 0.45, g)) + 12.0;
	if (h < -70.0) return db;
	float n2 = dd > 0.0 ? textureLod(szum3, q * 0.0024 + vec3(0.3, czas * 0.002, 0.7), 0.0).r : 0.5;
	h -= (mix(0.5, n2, dd) - 0.5) * 230.0;
	float profil = smoothstep(-10.0, 105.0, h) * (1.0 - smoothstep(szczyt * 0.5, szczyt, hf));
	float baza = clamp(g * 1.6, 0.0, 1.0) * profil;
	if (baza <= 0.001) return db;
	float n = n1 * 0.6 + mix(0.5, n2, dd) * 0.4;
	// wygryzanie kłębów: bardziej przy brzegach i na górze, środek wieży zostaje pełny
	float e = (1.0 - n) * mix(0.55, 0.95, hf);
	return db + (1.0 - wb) * clamp((baza - e) / max(1.0 - e, 0.05), 0.0, 1.0) * mix(1.0, 1.4, zachm);
}

float pole_w(vec3 p, float m) {
	vec2 xz = p.xz + przesuniecie - dryf * czas;
	float v = textureLod(pole, xz / okres, 0.0).r;
	return clamp((v - mix(prog_ab.x, prog_ab.y, m)) / max(mix(skala_ab.x, skala_ab.y, m), 0.03), 0.0, 1.0);
}

void fragment() {
	// promień w układzie sceny
	vec4 ndc = vec4(SCREEN_UV * 2.0 - 1.0, 1.0, 1.0);
	vec4 wv = INV_PROJECTION_MATRIX * ndc;
	vec3 kv = normalize(wv.xyz / wv.w);
	vec3 rd = normalize((INV_VIEW_MATRIX * vec4(kv, 0.0)).xyz);
	vec3 ro = CAMERA_POSITION_WORLD;
	// odległość do bryły sceny (samolot, woda) z bufora głębi
	float z = textureLod(glebia, SCREEN_UV, 0.0).r;
	vec4 pv = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, z, 1.0);
	float dsc = length(pv.xyz / pv.w);
	if (z <= 0.00001) dsc = 1e9;   // niebo (odwrócona głębia: 0 = daleko)
	// przecięcie z warstwą (obie strony frontu)
	float dno = min(podstawa_ab.x, podstawa_ab.y) - ZWIS, sufit = max(wierzch_ab.x, wierzch_ab.y);
	float nachylenie = NACHYLENIE + 1.5 * abs(prog_ab.y - prog_ab.x) * front.w;
	float t0, t1;
	if (abs(rd.y) < 1e-4) { t0 = (ro.y > dno && ro.y < sufit) ? 0.0 : 1e9; t1 = 1e9; }
	else {
		float ta = (dno - ro.y) / rd.y, tb = (sufit - ro.y) / rd.y;
		t0 = max(min(ta, tb), 0.0); t1 = max(ta, tb);
	}
	t1 = min(min(t1, dsc), min(t0 + 45000.0, zasieg));
	// gęsta mgła za własnym samolotem (nieba, jak mgła sceny, nie zasłania)
	float mgla = z > 0.00001 ? 1.0 - exp(-mgla_za_kabina * max(dsc - odstep, 0.0)) : 0.0;
	if (t1 <= t0 && mgla < 0.003) discard;
	t1 = max(t1, t0);   // sama mgła: pętla po chmurze kończy się od razu
	int n = kroki;
	int limit = front.z > -1e8 ? n * 5 : n * 3;   // przed frontem promień mija najpierw pogodne chmury, a dopiero potem ścianę burzy
	float j = ign(FRAGCOORD.xy);
	vec3 s = normalize(kier_slonca);
	float mu = dot(rd, s);
	// faza: rozpraszanie do przodu (srebrna obwódka pod słońce) + trochę wstecz
	float g1 = 0.55, g2 = -0.2;
	float hg1 = (1.0 - g1 * g1) / pow(1.0 + g1 * g1 - 2.0 * g1 * mu, 1.5);
	float hg2 = (1.0 - g2 * g2) / pow(1.0 + g2 * g2 - 2.0 * g2 * mu, 1.5);
	float faza = min(mix(hg2, hg1, 0.45), 4.0) / (4.0 * PI);   // ograniczona: pod niskie słońce spody nie świecą jak żarówka
	float T = 1.0;
	vec3 sw = vec3(0.0);
	float tWaz = 0.0, wWaz = 0.0, mWaz = 0.0, bWaz = 0.0;   // średnia odległość chmury i jej udział za frontem
	// Krok w chmurze rośnie z odległością (20 m przy kamerze, ~100 m na 10 km, najwyżej 160 m); „kroki” z ustawień skalują jego długość;
	// wydłuża się też, gdy pętla zużywa limit (daleki horyzont nie ucina się dziurą) i gdy chmura już prawie wszystko zasłania.
	// Poza chmurą pole 2D samo mówi, jak daleko jest najbliższy brzeg (brakuje do progu / największe nachylenie pola),
	// więc promień dochodzi do chmury bez przeskakiwania i sąsiednie piksele zaczynają ją w tym samym miejscu.
	float skK = sqrt(44.0 / float(max(n, 8)));
	float poziom = max(length(rd.xz), 0.05);
	float t = t0, tp = t0, dp = 0.0;       // tp, dp: poprzedni punkt odcinka i gęstość w nim
	bool start = true;                     // pierwszy punkt w tej chmurze: małe przesunięcie w pikselu zamiast losowego startu promienia
	for (int i = 0; i < limit; i++) {
		if (tp >= t1) break;
		t = min(t, t1);
		float dt = clamp(20.0 + 0.008 * t, 20.0, 160.0) * skK * (1.0 + 5.0 * max(float(i) - 0.55 * float(limit), 0.0) / float(n)) * (1.6 - 0.6 * T);
		vec3 p = ro + rd * t;
		float v = textureLod(pole, (p.xz + przesuniecie - dryf * czas) / okres, 0.0).r;
		float m = udzial_frontu(p.xz + przesuniecie);
		if (m <= 0.0 || m >= 1.0) {
			// po jednej stronie frontu warstwa chmur jest cieńsza niż przeszukiwana: skok wprost do niej albo do pasa frontu
			// (bez tego płaskie promienie zużywały cały limit kroków, zanim doszły do ściany burzy, i była dziurawa)
			float lo = (m <= 0.0 ? podstawa_ab.x : podstawa_ab.y) - ZWIS, hi = m <= 0.0 ? wierzch_ab.x : wierzch_ab.y;
			if (p.y < lo || p.y > hi) {
				float ts = ((p.y < lo ? lo : hi) - p.y) / (abs(rd.y) < 1e-5 ? 1e-5 : rd.y);
				float tf = (front.z + (m <= 0.0 ? -0.5 : 0.5) / front.w - dot(p.xz + przesuniecie, front.xy)) / dot(rd.xz, front.xy);
				t += min(ts > 0.0 ? ts : 1e9, tf > 0.0 ? tf : 1e9) + 1.0;
				tp = t; dp = 0.0; start = true;
				continue;
			}
		}
		float prog = mix(prog_ab.x, prog_ab.y, m);
		if (v <= prog) {
			tp = t; dp = 0.0; start = true;
			t += max((prog - v) / nachylenie / poziom, dt * 0.5);
			continue;
		}
		float podstawa = mix(podstawa_ab.x, podstawa_ab.y, m), wierzch = mix(wierzch_ab.x, wierzch_ab.y, m), zachm = mix(zachm_ab.x, zachm_ab.y, m);
		float g = clamp((v - prog) / max(mix(skala_ab.x, skala_ab.y, m), 0.03), 0.0, 1.0);
		float bl = 1.0 - smoothstep(3000.0, 12000.0, t);
		float d = gest(p, g, bl, podstawa, wierzch, zachm);
		if (d <= 0.0 && dp <= 0.0) {
			tp = t;
			// wysoko nad kłębem (jego najwyższy możliwy wierzchołek przy tym polu) albo pod spodem: dłuższy krok, brzeg i tak znajdzie połowienie
			float nad = max(p.y - podstawa - (zachm > 0.12 ? 1.0 : 0.08 + 1.05 * g) * (wierzch - podstawa), podstawa - ZWIS - p.y);
			t += max(dt, clamp(nad * 0.5, 0.0, 500.0));
			continue;
		}
		if (dp <= 0.0 && t - tp > 25.0) {
			// wejście w chmurę między tp a t: połowienie znajduje brzeg, od niego liczy się pierwszy odcinek
			float a0 = tp, b0 = t;
			for (int k = 0; k < 3; k++) {
				float c = 0.5 * (a0 + b0);
				vec3 pc = ro + rd * c;
				if (gest(pc, pole_w(pc, m), bl, podstawa, wierzch, zachm) > 0.0) b0 = c; else a0 = c;
			}
			tp = a0;
			if (start) { t = min(b0 + dt * (0.35 + 0.3 * j), t1); start = false; }
			else t = max(b0, tp + 1.0);
			p = ro + rd * t;
			g = pole_w(p, m);
			d = gest(p, g, bl, podstawa, wierzch, zachm);
		}
		// odcinek tp…t: gęstość średnia z obu końców (zamiast jednej próbki na cały krok — brzegi bez schodków)
		float sig = 0.5 * (d + dp) * gestosc;
		// droga światła w chmurze: do wierzchołka wzdłuż promienia słońca (przy niskim słońcu długa — chmury pod słońce
		// są ciemne z jasnym brzegiem, a nie świecące), gęstość z próbki 150 m ku słońcu albo (daleko) z samego punktu
		float droga = min((wierzch - p.y) / max(s.y, 0.08) * 0.5, 700.0) + 60.0;
		float dl_g = d;
		if (t < 15000.0) { vec3 p1 = p + s * 150.0; dl_g = gest(p1, pole_w(p1, m), 0.0, podstawa, wierzch, zachm); }
		float od = dl_g * droga * gestosc;
		float hf = clamp((p.y - podstawa) / max(wierzch - podstawa, 1.0), 0.0, 1.0);
		// światło na burzy: spód granatowoczarny, a szczyty nad niższymi chmurami w pełnym słońcu; cień wież na sobie z dwóch próbek ku słońcu
		float wd = smoothstep(0.12, 0.45, zachm) * (1.0 - bl);
		float slonecznie = 0.8 * wd * smoothstep(0.28, 0.85, hf);
		float mc = ciemno_frontu(m);
		if (wd > 0.0) {
			vec3 q1 = p + s * 450.0, q2 = p + s * 1500.0;
			float ob = gest(q1, pole_w(q1, m), 0.0, podstawa, wierzch, zachm) * 900.0 + gest(q2, pole_w(q2, m), 0.0, podstawa, wierzch, zachm) * 1500.0;
			od = mix(od, ob * gestosc * 0.6 + 0.1, wd);
		}
		float puder = mix(1.0 - exp(-sig * 120.0), 0.8, wd);
		float deszcz = clamp((textureLod(pole, (p.xz + przesuniecie - dryf * czas) / okres, 0.0).r - mix(prog_deszczu_ab.x, prog_deszczu_ab.y, m)) / 0.12, 0.0, 1.0);
		vec3 sl = kolor_slonca * mix(mix(jas_slonca.x, jas_slonca.y, mc), max(jas_slonca.x, jas_slonca.y), slonecznie) * (exp(-od) + 0.3 * exp(-od * 0.1)) * mix(0.5, 1.0, puder) * faza * 4.0 * PI;
		float cf = mix(cien_przed_frontem(p.xz + przesuniecie), 1.0, mc);   // za czołem światło ściemniają już jas_*
		sl *= mix(1.0, 0.3 + 0.7 * smoothstep(0.1, 0.5, hf), wd) * cf;   // na dolnej połowie burzy słońce nie robi jasnych plam
		vec3 amb = mix(kolor_dolu * mix(jas_dolu.x, jas_dolu.y, mc), kolor_nieba * mix(mix(jas_nieba.x, jas_nieba.y, mc), max(jas_nieba.x, jas_nieba.y), 0.6 * slonecznie), smoothstep(0.0, 0.9, hf)) * (1.0 - 0.55 * deszcz * (1.0 - hf));
		amb *= 1.0 - 0.30 * smoothstep(0.15, 0.7, g) * (1.0 - smoothstep(0.0, 0.22, hf));   // środek spodu ciemniejszy niż brzegi
		amb *= mix(1.0, cf, 0.7);
		vec3 L = (sl * (1.0 - 0.8 * mix(zachm_ab.x, zachm_ab.y, mc) * (1.0 - slonecznie)) + amb) * (1.0 - 0.45 * deszcz * (1.0 - hf));
		vec3 db = (p - blysk_poz) * vec3(1.0, 1.6, 1.0) / blysk_prom;   // kula światła spłaszczona: rozchodzi się wzdłuż warstwy (promień zgadnięty)
		L += blysk_kol / (1.0 + dot(db, db) * (1.0 + dot(db, db))) * (0.55 + 0.45 * puder) * (1.0 - 0.5 * smoothstep(0.2, 0.9, d));
		float a = exp(-sig * (t - tp));
		sw += T * L * (1.0 - a);
		tWaz += t * T * (1.0 - a); wWaz += T * (1.0 - a); bWaz += wd * T * (1.0 - a); mWaz += mc * (1.0 - slonecznie) * T * (1.0 - a);
		T *= a;
		tp = t; dp = d;
		t += dt;
		if (T < 0.02) break;
	}
	float alfa = 1.0 - T;
	if (alfa < 0.003 && mgla < 0.003) discard;
	// mgiełka w oddali: ta sama gęstość co mgła sceny, w średniej odległości chmury
	float tm = wWaz > 0.0 ? tWaz / wWaz : t0;
	float m = 1.0 - exp(-tm * gestosc_mgly);
	m *= 1.0 - 0.55 * bWaz / max(wWaz, 1e-4);   // burza przebija się przez dymkę mocniej niż zwykłe chmury (zgadnięte): bez tego kłęby są blade i płaskie
	m = max(m, smoothstep(zasieg * 0.6, zasieg, tm));
	sw = mix(sw, kolor_mgly * mgla_frontu(mWaz / max(wWaz, 1e-4), tm) * alfa, m);
	float zanik = 1.0 - smoothstep(zasieg * 0.85, zasieg, tm);
	float zaChmura = (1.0 - alfa * zanik) * mgla;   // mgła widoczna przez to, co przepuszcza chmura
	ALBEDO = sw * zanik + kolor_mgly * zaChmura;
	ALPHA = alfa * zanik + zaChmura;
}
