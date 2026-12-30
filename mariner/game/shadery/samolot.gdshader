// Materiał płatowca: kolor i PBR z materiału modelu + ugięcie skrzydeł z fizyki + destrukcja bez zmian w modelu:
// urwana część skrzydła i oderwany pływak są ukrywane maską z położenia (ta sama siatka rysuje potem odlatujący kawałek),
// złom ma postrzępioną krawędź z ciemnym, rozdartym brzegiem, a trwale pogięte skrzydło dostaje zmarszczki poszycia.
// Współrzędne siatki = układ modelu (X w prawo, Y od stępki, Z od nosa do tyłu), bo statyka jest scalona w jedną siatkę.
shader_type spatial;
// od M05.23 (puste przedziały): rysujemy obie strony poszycia; strona wewnętrzna ma kolor wnętrza
// (Interior Green, ANA 611), więc z kabiny i z przedziałów widać ściany zamiast „przezroczystej” skorupy
render_mode cull_disabled;

uniform vec4 kolor : source_color = vec4(0.6, 0.62, 0.64, 1.0);
uniform float metal = 0.3;
uniform float szorstkosc = 0.55;
// od RC5A (2026-12-21): mapy PBR z modelu (glTF): kolor (sRGB), ORM (R = okluzja, G = chropowatość, B = metaliczność,
// mnożone przez współczynniki materiału) i normalne w przestrzeni stycznej; materiały bez map działają jak dawniej
uniform sampler2D tex_kolor : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D tex_orm : hint_default_white, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D tex_normal : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform float ma_kolor = 0.0;
uniform float ma_orm = 0.0;
uniform float ma_ao = 0.0;
uniform float ma_normal = 0.0;
uniform float sila_normal = 1.0;
uniform float napisy = 0.0;         // 1 = napisy eksploatacyjne z RC5C: cienkie siatki nad poszyciem, tło atlasu przezroczyste
uniform float kolor_wierzch = 0.0;   // kolory wierzchołków (napęd R-2600 w RC5A)
uniform vec3 kolor_wnetrza : source_color = vec3(0.435, 0.498, 0.385);   // Interior Green #687552 rozjaśniony o odbicia, które ma sprzęt z sond; jak wykładzina burt (KokpitMechanik.UjednolicWnetrze)
uniform float x_nasady = 1.25;
uniform float z_skrzydla_max = 16.0;
uniform float x_zlomu = 9.6;
// pływak z zastrzałami (obrys z PBM3D_geometria.json, z zapasem na zastrzały)
uniform vec3 plywak_min = vec3(11.55, 1.4, 5.9);
uniform vec3 plywak_max = vec3(13.15, 4.45, 11.3);
// linia ugięcia z fizyki (13 węzłów na stronę, m): wspólna dla całego samolotu, więc to uniformy materiału
uniform float x_wezla[13];
uniform float profil_l[13];
uniform float profil_r[13];
instance uniform float szkielet = 0.0;   // 1 = siatka na szkielecie (kości już ją wygięły)
instance uniform float pogiecie_l = 0.0;
instance uniform float pogiecie_r = 0.0;
instance uniform float urwane_l = 0.0;   // 1 = bez zewnętrznej połówki, 2 = bez całego skrzydła
instance uniform float urwane_r = 0.0;
instance uniform float plywak_l = 0.0;   // 1 = oderwany
instance uniform float plywak_r = 0.0;
instance uniform vec3 poczatek = vec3(0.0);   // początek węzła części w układzie modelu (lotki, klapy, stery)
instance uniform float tryb = 0.0;   // 0 = samolot, 1/2 = oderwana połówka skrzydła lewa/prawa, 3/4 = pływak, 5/6 = całe skrzydło, 7/8 = statecznik pionowy, 9/10 = poziomy, 11/12 = silnik, 13/14 = gondola
instance uniform float braki = 0.0;  // maska Samolot.Braki: 1/2 statecznik pionowy L/P, 4/8 poziomy, 16/32 silnik, 64/128 gondola
// dziury po pociskach (Gra/Uszkodzenia.cs): środek w układzie modelu (siatka w spoczynku), w = promień. Wyrwa jest przezroczysta
// (discard, także w cieniu — przez dziury wpada światło). dziury_k: kierunek lotu pocisku, w = rodzaj (0 wlot 7,7 mm: czysty otwór,
// 1 wylot albo odłamek: rozdarty, 2 wlot 20 mm: wyrwa z pęknięciami i przebiciami od odłamków). Skośne trafienie daje lekko podłużny otwór.
uniform vec4 dziury[64];
uniform vec4 dziury_k[64];
uniform vec4 dziury_n[64];     // prostopadła do blachy w miejscu dziury, w = wydłużenie skośnego trafienia (SamolotWizual.UstawDziury)
uniform float platki = 0.0;   // 1 = siatka odgiętych płatków blachy wokół dziur (SamolotWizual.UstawDziury)
uniform int ile_dziur = 0;
// plamy oleju na gondolach (Gra/EfektyWyciekow.cs): xyz = spód osłony silnika (układ modelu), w = 0..1 (rośnie, gdy cieknie)
uniform vec4 olej_plamy[2];
// osłony silników (SamolotWizual.UstawOslony, 0 = lewa, 1 = prawa): x = osmolenie po pożarze 0..1 (zostaje po ugaszeniu),
// y, z = kąt środka i połowa szerokości panelu zerwanego ostrzałem (rad, z = 0: panel jest na miejscu)
uniform vec4 oslony[2];
uniform float naped = 0.0;    // 1 = silnik i rury wydechu (MAT_R2600…)
uniform float oslona = 0.0;   // 1 = blacha osłon i gondoli (MAT_Cowl): tylko ona się przepala i traci panel, silnik pod nią zostaje
const vec3 OS_SILNIKA = vec3(3.594, 4.34, 0.0);
// klapki chłodzenia (18 na silnik, osobne blachy w siatce RC5A, co 20° od góry, zawias z = 6,80): 0 = cała, 0..1 = wygięta
// na zewnątrz, 2 = urwana. Pierwsze 18 = lewy silnik (SamolotWizual.UszkodzoneKlapki)
uniform float klapki[36];
varying float klapka;
// światło odbite w przedziałach (Gra/SwiatloKabiny.cs): granice przedziałów wzdłuż z i ich kolor otoczenia; wewnętrzna
// strona poszycia dostaje to samo światło co sprzęt w przedziale (sondy odbić), zamiast pełnego nieba
uniform float amb_z[6];
uniform vec3 amb_kol[5];
uniform float amb_jest = 0.0;

instance uniform float drzwi_komory = 0.0;   // 1 = skrzydło drzwi komory bombowej (KOMORY_BOMBOWE.glb) albo włazu burtowego (BURTY_LICO.glb): węzeł już ugięty, bez wycinania
uniform float rama_h02 = 0.0;   // 1 = materiał ram i śrub iluminatora H02
instance uniform float dziob_stary = 0.0;   // 1 = siatka WNETRZE: zastępcze bryły w dziobie ukryte (jest STATION_BOMBARDIER.glb)

varying vec3 poz_m;
varying float n_y;

float hash(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
float szum(vec2 p) {
	vec2 i = floor(p); vec2 f = fract(p);
	vec2 u = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash(i), hash(i + vec2(1, 0)), u.x), mix(hash(i + vec2(0, 1)), hash(i + vec2(1, 1)), u.x), u.y);
}
uniform bool modele_zlomu = false;   // miejsca urwania z modelu BRK_ (Gra/ZlomWizual.cs): poszycie kończy się tuż przy płaszczyźnie, a brzeg nie jest czerniony
float strzep(float a, float b) { return 0.07 * szum(vec2(a * 3.0, b * 4.0)) + 0.03 * szum(vec2(a * 14.0, b * 11.0)) - 0.05; }   // ±5 cm
// linia złomu: poszarpana wzdłuż cięciwy i grubości (0–0,55 m), taka sama dla samolotu i kawałka, więc brzegi pasują
float zlom(vec3 p) {
	// tylko na zewnątrz od stacji złomu: zaślepka BRK_ z modelu leży dokładnie na x_zlomu i zamyka przekrój
	if (modele_zlomu) return x_zlomu + strzep(p.z, p.y);
	return x_zlomu + 0.40 * szum(vec2(p.z * 1.3, p.y * 2.0)) + 0.15 * szum(vec2(p.z * 5.0, p.y * 7.0));
}
// części odpadające w całości (numery jak Samolot.Czesc…; płaszczyzny jak ZlomWizual.ciecia): d > 0 w środku części, m od poszarpanego brzegu
// połowa szerokości otworu w spodzie skrzydła po gondoli (od osi silnika, co 0,47 m od z 7,2; styk z obrysów modelu BRK_)
const float POL_ZEWN[11] = float[](0.737, 0.781, 0.784, 0.780, 0.766, 0.742, 0.709, 0.664, 0.600, 0.498, 0.100);
const float POL_WEWN[11] = float[](0.801, 0.778, 0.778, 0.780, 0.787, 0.795, 0.799, 0.789, 0.759, 0.695, 0.597);
float pol_gondoli(float z, bool zewn) {
	float t = clamp((z - 7.2) / 0.47, 0.0, 9.999); int i = int(t);
	return zewn ? mix(POL_ZEWN[i], POL_ZEWN[i + 1], fract(t)) : mix(POL_WEWN[i], POL_WEWN[i + 1], fract(t));
}
float czesc(vec3 p, int r) {
	float ax = abs(p.x);
	if (modele_zlomu && r == 2 && p.z < 12.5) {
		if (szkielet < 0.5 && ax < 1.70 && p.y < 3.65) return -1.0;
		float n = strzep(p.z, p.y) + 0.05;
		float dol = p.y < 3.9 && p.z < 10.0 ? 0.11 : 0.0;   // od spodu przy krawędzi natarcia blacha zasłania ubytek w modelu
		return tryb < 0.5 ? ax - 1.45 - dol + n : ax - 1.45 - n;
	}
	if (r == 2) {
		if (p.z > 13.7 || p.z > 12.5 && ax < 2.6) return -1.0;
		return ax - 1.45 - 0.34 * szum(vec2(p.z * 1.7, p.y * 2.3)) - 0.12 * szum(vec2(p.z * 6.0, p.y * 8.0));
	}
	if (modele_zlomu && r == 3 && p.z > 20.2 && p.y > 3.9 && p.y < 5.45) return ax - 3.70 - strzep(p.z, 1.0);
	if (modele_zlomu && r == 4 && p.z > 20.2 && p.y > 3.9) return ax - 0.95 - strzep(p.z, 1.0);
	if (r == 3) {
		if (p.z < 20.2 || p.y < 3.9) return -1.0;
		return p.y > 5.45 ? (ax > 3.2 ? 1.0 : -1.0) : ax - 3.70 - 0.10 * szum(vec2(p.z * 5.0, p.y * 7.0)) - 0.04 * szum(vec2(p.z * 17.0, 2.0));
	}
	if (r == 4) return p.z < 20.2 || p.y < 3.9 ? -1.0 : ax - 0.95 - 0.10 * szum(vec2(p.z * 4.0, p.y * 6.0)) - 0.04 * szum(vec2(p.z * 15.0, 5.0));
	if (szkielet > 0.5 || abs(ax - 3.594) > 0.85 || p.y < 2.9 || p.y > 5.6 || p.z > 13.7) return -1.0;
	if (r == 6) return 1.0;
	if (modele_zlomu && !(naped > 0.5 && p.z < 8.0)) return 7.05 + strzep(atan(p.y - OS_SILNIKA.y, ax - OS_SILNIKA.x), 1.0) - p.z;
	return naped > 0.5 && p.z < 8.0 ? 1.0 : 7.05 + 0.10 * szum(vec2(atan(p.y - OS_SILNIKA.y, ax - OS_SILNIKA.x) * 6.0, 1.0)) - p.z;
}
bool brak(int bit) { return (int(braki + 0.5) & bit) != 0; }
bool w_plywaku(vec3 p) {
	float ax = abs(p.x);
	return ax > plywak_min.x && ax < plywak_max.x && p.y > plywak_min.y && p.y < plywak_max.y && p.z > plywak_min.z && p.z < plywak_max.z;
}

// otwór komory bombowej w gondoli (te same liczby co tools/models/komory_bombowe.py): dno gondoli pod linią zawiasów
// i spód skrzydła wewnątrz komory; w tym miejscu są ruchome drzwi i wnętrze z KOMORY_BOMBOWE.glb
uniform float komory = 0.0;
bool w_komorze(vec3 p, bool skora) {
	float t = (p.z - 9.14) / 2.52;
	float dx = abs(abs(p.x) - 3.594);
	if (t < 0.0 || t > 1.0 || dx > 0.9 || p.y < 2.9) return false;
	float zawias = 3.57 + 0.29 * t;
	return skora ? (dx < 0.72 && p.y > zawias && p.y < 4.46 - 0.26 * t) : p.y < zawias;
}

float ugiecie(float ax, bool lewe) {
	if (ax <= x_wezla[0]) return 0.0;
	for (int i = 0; i < 12; i++) {
		if (ax <= x_wezla[i + 1]) {
			float t = (ax - x_wezla[i]) / max(x_wezla[i + 1] - x_wezla[i], 0.01);
			return lewe ? mix(profil_l[i], profil_l[i + 1], t) : mix(profil_r[i], profil_r[i + 1], t);
		}
	}
	float k = (ax - x_wezla[12]) / max(x_wezla[12] - x_wezla[11], 0.01);
	return lewe ? profil_l[12] + k * (profil_l[12] - profil_l[11]) : profil_r[12] + k * (profil_r[12] - profil_r[11]);
}

void vertex() {
	// rama lewego iluminatora H02 stoi w modelu na osi kadłuba (x −0,01) zamiast na lewej burcie: niebieski pierścień w powietrzu
	vec3 p0 = VERTEX + poczatek;
	if (rama_h02 > 0.5 && abs(p0.x) < 0.03 && p0.z > 7.5 && p0.z < 7.9 && p0.y > 1.85 && p0.y < 2.25) VERTEX.x -= 1.219;
	poz_m = VERTEX + poczatek;
	n_y = NORMAL.y;
	klapka = 0.0;
	if ((oslona > 0.5 && platki < 0.5 || naped > 0.5) && poz_m.z > 6.7975 && poz_m.z < 7.0585 && tryb < 0.5 && szkielet < 0.5) {
		vec3 os = vec3(poz_m.x < 0.0 ? -OS_SILNIKA.x : OS_SILNIKA.x, OS_SILNIKA.y, 0.0);
		vec2 d = poz_m.xy - os.xy;
		float rk = length(d);
		// ten sam pas z ma też brzeg osłony pod klapkami (promień do 0,806) i krawędź gondoli (z 7,05, promień do 0,81)
		if (rk > 0.8005 && rk < 0.88 && !(poz_m.z < 6.812 && rk < 0.8065) && !(poz_m.z > 7.0 && rk < 0.83)) {
			int nr = int(round(atan(d.x, d.y) / TAU * 18.0) + 18.0) % 18;
			klapka = klapki[nr + (poz_m.x < 0.0 ? 0 : 18)];
			if (klapka > 0.01 && klapka < 1.5) {
				float ak = float(nr) / 18.0 * TAU;
				vec3 er = vec3(sin(ak), cos(ak), 0.0);
				vec3 et = vec3(er.y, -er.x, 0.0);
				float skos = 0.5 * (hash(vec2(float(nr), 3.0)) - 0.5);        // przekrzywiona: jeden róg wyżej
				float zg = klapka * 1.15 * (1.0 + skos * dot(vec3(d, 0.0), et) / 0.14) + 0.05 * klapka * sin(TIME * 47.0 + float(nr) * 2.3);
				float c = cos(zg); float sn = sin(zg);
				float h = dot(d, er.xy) - 0.805; float zz = poz_m.z - 6.80;
				VERTEX += er * (zz * sn + h * c - h) + vec3(0.0, 0.0, zz * c - h * sn - zz);
				float nh = dot(NORMAL, er); float nz = NORMAL.z;
				NORMAL += er * (nz * sn + nh * c - nh) + vec3(0.0, 0.0, nz * c - nh * sn - nz);
				float th = dot(TANGENT, er); float tz = TANGENT.z;
				TANGENT += er * (tz * sn + th * c - th) + vec3(0.0, 0.0, tz * c - th * sn - tz);
				BINORMAL = cross(NORMAL, TANGENT) * sign(dot(cross(NORMAL, TANGENT), BINORMAL) + 1e-6);
			}
		}
	}
	if (poz_m.z < z_skrzydla_max && tryb < 0.5 && szkielet < 0.5 && drzwi_komory < 0.5) {
		VERTEX.y += ugiecie(abs(poz_m.x), poz_m.x < 0.0);
	}
}

// otwory w poszyciu dziobu (model: tools/models/bombardier_gpt.py): górne szyby okna celownika i okrągłe
// szyby w burtach; w modelu kadłuba poszycie jest tu ciągłe, więc szkło nic nie pokazywało
bool otwor_dziobu(vec3 p) {
	if (p.z > 0.62) return false;
	if (abs(p.x) < 0.236 && p.y > 1.735 && p.y < 2.105) return true;
	if (abs(p.x) < 0.30) return false;
	// walec wzdłuż osi szyby (tafla 95 mm, z tuleją i uszczelką musi być ponad 100 mm; pierścień modelu zakrywa do 130 mm)
	vec3 d = vec3(abs(p.x), p.yz) - vec3(0.484, 1.760, 0.470);
	return length(cross(d, normalize(vec3(0.778, -0.149, -0.611)))) < 0.102;
}

// otwory włazów w dziobie (tools/models/wlazy.py; pas szwu MAT_HATCH_SEAM w modelu): zaokrąglony prostokąt s × h, dół lekko skośny.
// Skrzydła włazów i ościeżnice są w assets/samolot/WLAZY.glb (Gra/KokpitWlazy.cs)
bool w_wlazie(vec3 p) {
	if (abs(p.x) < 0.8 || p.z < 1.40 || p.z > 2.04 || p.y > 2.528 || p.y < 1.383 + (p.z - 1.49) * 0.06) return false;
	vec2 q = abs(vec2(p.z - 1.72, p.y - 1.957)) - vec2(0.23, 0.481);
	return length(max(q, vec2(0.0))) < 0.09;
}

// włazy strzelców burtowych (tools/models/burty_gpt.py): 1,05 × 1,05 m, narożniki r 0,12; blacha skrzydeł w BURTY_LICO.glb
bool w_burcie(vec3 p) {
	if (abs(p.x) < 0.8) return false;
	vec2 q = abs(vec2(p.z - 14.33, p.y - 2.405)) - vec2(0.405);
	return length(max(q, vec2(0.0))) < 0.12;
}

// panel osłony między pierścieniem przednim a klapkami: > 0 na zewnątrz ubytku, w metrach od poszarpanego brzegu
float brzeg_panelu(vec3 d, vec4 o) {
	float kat = abs(mod(atan(d.x, d.y) - o.y + PI, TAU) - PI);
	float strzep = 0.09 * szum(vec2(d.z * 9.0, d.x * 9.0 + d.y * 7.0)) + 0.03 * szum(vec2(d.z * 31.0, d.x * 29.0 + d.y * 27.0));
	return max((kat - o.z) * length(d.xy), abs(d.z - 6.66) - 0.30) + strzep;
}

// kamera odbicia w wodzie (Gra/OdbicieSamolotu.cs) widzi tylko tę warstwę; część pod wodą nie może się odbijać
uniform float lustro_wody = -1000.0;
const uint WARSTWA_ODBICIA = 1u << 17u;

void fragment() {
	if (CAMERA_VISIBLE_LAYERS == WARSTWA_ODBICIA && (INV_VIEW_MATRIX * vec4(VERTEX, 1.0)).y < lustro_wody) discard;
	if (klapka > 1.5) discard;
	if (komory > 0.5 && drzwi_komory < 0.5 && tryb < 0.5 && w_komorze(poz_m, szkielet > 0.5)) discard;
	if (tryb < 0.5) {
		if (dziob_stary > 0.5) {
			if (poz_m.z > 0.85 && poz_m.z < 2.05 && poz_m.y > (n_y < -0.5 ? 0.88 : 0.905) && poz_m.y < 2.0 && abs(poz_m.x) < 0.70) discard;
			// bryła zastępcza z tyłu (jest SZKIELET_TYL.glb): półka wisząca w przejściu strzelców
			if (poz_m.z > 14.69 && poz_m.z < 15.23 && poz_m.y > 1.78 && poz_m.y < 1.87 && abs(poz_m.x) < 0.47) discard;
			// drabinka 85 stała na środku przejścia między kojami (KokpitAwarie.PrzedzialyDrobne: złożona na grodzi)
			if (poz_m.z > 9.39 && poz_m.z < 9.51 && poz_m.y > 1.07 && poz_m.y < 3.095 && abs(poz_m.x) < 0.23) discard;
			// siedzisko i podnóżek wieżyczki grzbietowej: obracają się z nią (SamolotWizual.SiedziskoGrzbietowe)
			if (poz_m.z > 13.88 && poz_m.z < 14.70 && poz_m.y > 3.33 && poz_m.y < 4.35 && abs(poz_m.x) < 0.27) discard;
			// schodki 53 (z policzkami wystającymi pod pokład): jest ZEJSCIE.glb
			if (poz_m.z > 5.661 && poz_m.z < 6.39 && poz_m.y > 0.752 && poz_m.y < 2.2195 && poz_m.x > 0.179 && poz_m.x < 0.721) discard;
			if (poz_m.z > 5.7205 && poz_m.z < 6.3195 && poz_m.y > 2.2 && poz_m.y < 2.26 && poz_m.x > 0.1802 && poz_m.x < 0.7198) discard;
			// lewy tylny róg pokładu lotniczego nad przejściem ze schodkami 53 (zejscie.py: XK, S0)
			if (poz_m.z > 6.10 && poz_m.z < 7.09 && poz_m.y > 2.17 && poz_m.y < 2.26 && poz_m.x < -0.265) discard;
		} else if (otwor_dziobu(poz_m) || w_wlazie(poz_m) || drzwi_komory < 0.5 && w_burcie(poz_m)) discard;
	}
	bool lewe = poz_m.x < 0.0;
	float ax = abs(poz_m.x);
	bool w_obszarze_skrzydla = poz_m.z < z_skrzydla_max;
	float xz = zlom(poz_m);
	bool za_zlomem = w_obszarze_skrzydla && ax > xz;
	bool plyw = w_plywaku(poz_m);
	vec3 alb = kolor.rgb;
	float rough = szorstkosc;
	float met = metal;
	vec3 orm = vec3(1.0);
	if (ma_kolor > 0.5) {
		vec4 tk = texture(tex_kolor, UV);
		if (napisy > 0.5 && (tk.a < 0.45 || !FRONT_FACING)) discard;
		alb *= tk.rgb;
	}
	if (kolor_wierzch > 0.5) alb *= COLOR.rgb;
	if (ma_orm > 0.5) { orm = texture(tex_orm, UV).rgb; rough *= orm.g; met *= orm.b; }
	if (tryb < 0.5) {
		bool urw = lewe ? urwane_l > 0.5 : urwane_r > 0.5;
		bool urw_pl = lewe ? plywak_l > 0.5 : plywak_r > 0.5;
		if (urw && za_zlomem) discard;
		int bok = lewe ? 1 : 2;
		float bz = 1.0;   // odległość do najbliższego urwania
		if ((lewe ? urwane_l : urwane_r) > 1.5) { float d = czesc(poz_m, 2); if (d > 0.0) discard; if (poz_m.z < 12.5) bz = -d; }
		if (braki > 0.5) {
			if (brak(bok * 4)) { float d = czesc(poz_m, 4); if (d > 0.0) discard; if (poz_m.z > 20.2 && poz_m.y > 3.9) bz = min(bz, -d * 2.0); }
			if (brak(bok)) {
				float d = czesc(poz_m, 3); if (d > 0.0) discard;
				if (poz_m.z > 20.2 && poz_m.y > 3.9) bz = min(bz, -d * 2.0);
				// drut anteny od masztu do urwanego statecznika
				if (ax > 0.06 && poz_m.z > 7.7 && poz_m.z < 20.5 && abs(poz_m.y - 6.1 - (poz_m.z - 7.5) * 0.118) < 0.25) discard;
			}
			if (brak(bok * 16) && szkielet < 0.5) { float d = czesc(poz_m, 5); if (d > 0.0) discard; if (abs(ax - 3.594) < 0.9 && poz_m.z < 7.6) bz = min(bz, -d); }
			if (brak(bok * 64)) {
				if (czesc(poz_m, 6) > 0.0) discard;
				if (modele_zlomu) { if (szkielet > 0.5 && n_y < 0.3 && poz_m.z > 7.2 && poz_m.z < 11.9 && abs(ax - 3.594) < pol_gondoli(poz_m.z, ax > 3.594) + 0.5 * strzep(poz_m.z, 3.0) - 0.03) discard; }
				else if (szkielet > 0.5 && abs(ax - 3.594) < 0.95) {   // skrzydło w miejscu gondoli: rozdarte, okopcone poszycie
					float n = 0.6 * szum(vec2(poz_m.x * 4.0, poz_m.z * 2.2)) + 0.4 * szum(vec2(poz_m.x * 13.0, poz_m.z * 9.0));
					float w = 1.0 - smoothstep(0.62, 0.90, abs(ax - 3.594));
					if (n_y < 0.3 && n * w > 0.60) discard;
					alb *= mix(1.0, 0.30, w * smoothstep(0.25, 0.55, n + 0.15)); rough = 0.9;
				}
			}
		}
		if (bz < 0.16 && !modele_zlomu) { alb *= mix(0.25, 1.0, smoothstep(0.03, 0.16, bz)); rough = 0.9; }
		if (urw_pl && plyw) discard;
		// rozdarty brzeg przy złomie
		if (urw && !modele_zlomu && w_obszarze_skrzydla && ax > xz - 0.22) { alb *= 0.25; rough = 0.9; }
		// zmarszczki poszycia na trwale pogiętym skrzydle (między nasadą a połową rozpiętości)
		float pog = abs(lewe ? pogiecie_l : pogiecie_r);
		if (pog > 0.005 && w_obszarze_skrzydla && ax > x_nasady + 0.5 && ax < 11.0 && !plyw) {
			float obw = smoothstep(x_nasady + 0.5, 3.0, ax) * (1.0 - smoothstep(7.0, 11.0, ax));
			float a = min(pog * 3.0, 1.0) * obw;
			float fala = sin(poz_m.x * 9.0 + 2.5 * szum(poz_m.zy * 2.0)) * sin(poz_m.z * 3.0);
			NORMAL = normalize(NORMAL + a * 0.22 * vec3(fala, 0.0, cos(poz_m.x * 9.0)));
			alb *= 1.0 - 0.15 * a * (0.5 + 0.5 * fala);
		}
	} else if (tryb < 2.5) {
		bool moje = tryb < 1.5 ? lewe : !lewe;
		if (!(za_zlomem && moje)) discard;
		if (plyw && (lewe ? plywak_l : plywak_r) > 0.5) discard;   // pływak odpadł wcześniej
		if (ax < xz + 0.22 && !modele_zlomu) { alb *= 0.25; rough = 0.9; }
	} else if (tryb > 4.5) {
		int t = int(tryb + 0.5) - 1;
		int r = t / 2;
		bool moje = t % 2 == 0 ? lewe : !lewe;
		float d = czesc(poz_m, r);
		if (!moje || d < 0.0) discard;
		int bok = lewe ? 1 : 2;
		// czego nie było już przed tym urwaniem
		if (r == 2) {
			if ((lewe ? urwane_l : urwane_r) > 0.5 && za_zlomem) discard;
			if (plyw && (lewe ? plywak_l : plywak_r) > 0.5) discard;
			if (brak(bok * 64) && czesc(poz_m, 6) > 0.0) discard;
		}
		if ((r == 2 || r == 6) && brak(bok * 16) && czesc(poz_m, 5) > 0.0) discard;
		if (r == 4 && brak(bok) && czesc(poz_m, 3) > 0.0) discard;
		if (d < 0.16 && !modele_zlomu) { alb *= 0.25; rough = 0.9; }
	} else {
		bool moje = tryb < 3.5 ? lewe : !lewe;
		if (!(plyw && moje)) discard;
		if (poz_m.y > plywak_max.y - 0.25) { alb *= 0.25; rough = 0.9; }
	}
	float brzeg = 0.0;
	float sadza = 0.0;
	float podklad = 0.0;
	float spalone = 0.0;
	vec3 pr = poz_m;
	if (szkielet > 0.5 && w_obszarze_skrzydla) pr.y -= ugiecie(ax, lewe);   // skóra już wygięta kośćmi
	if (platki > 0.5) {
		// przód = malowana strona poszycia (barwa w COLOR), tył = goła blacha okopcona wybuchem
		float sz = szum(poz_m.yz * 60.0 + poz_m.x * 47.0);
		float sd = 0.6 * szum(poz_m.zy * 9.0 + poz_m.x * 7.0) + 0.4 * szum(poz_m.zx * 31.0 + poz_m.y * 23.0);
		if (FRONT_FACING) { alb = COLOR.rgb; brzeg = 0.8 * smoothstep(0.80, 0.86, sz); sadza = 0.6 * sd; }
		else { brzeg = 1.0; sadza = 0.30 + 0.55 * sd; }
	} else if (ile_dziur > 0 && tryb < 0.5) {
		vec3 wg = vec3(0.0);
		for (int i = 0; i < 64; i++) {
			if (i >= ile_dziur) break;
			vec4 d = dziury[i];
			vec3 o = pr - d.xyz;
			float r = d.w;
			vec4 k = dziury_k[i];
			bool duza = k.w > 1.5;
			vec3 oz = o;
			if (oz.z > 0.0) oz.z *= 0.4;                                  // sadza i zadrapania ciągną się z opływem do tyłu
			if (dot(oz, oz) > r * r * (duza ? 64.0 : 20.0)) continue;
			float z0 = float(i) * 7.3;
			// dziura leży w płaszczyźnie blachy; wydłużenie wzdłuż toru pocisku jest ograniczone, bo przy trafieniu prawie wzdłuż blachy
			// pełny przekrój pocisku robił z otworów i odłamków długie, równe szczeliny
			vec3 nb = dziury_n[i].xyz;
			float dn = dot(o, nb);
			vec3 p = o - nb * dn;
			vec3 kt = k.xyz - nb * dot(k.xyz, nb);
			float lk = length(kt);
			if (lk > 0.01) p -= kt / lk * dot(p, kt / lk) * (1.0 - 1.0 / dziury_n[i].w);
			vec3 u = normalize(cross(nb, abs(nb.y) < 0.9 ? vec3(0.0, 1.0, 0.0) : vec3(1.0, 0.0, 0.0)));
			vec2 pl = vec2(dot(p, u), dot(p, cross(nb, u)));
			// dziura nie przechodzi na sąsiednią blachę ani za krawędź, ale wyrwa przebija też wewnętrzną ściankę osłony (kilka cm głębiej)
			float q = length(vec2(length(pl), max(abs(dn) - (duza ? 0.07 : 0.01), 0.0)));
			vec2 kn = pl / max(length(pl), 1e-4);
			float n = szum(kn * 1.3 + z0);                                // nierówny, niekolisty obrys
			float n2 = szum(kn * 5.0 + z0 * 1.7);
			float ile_pl = duza ? 6.0 + floor(hash(vec2(z0, 1.0)) * 4.0) : 5.0;
			float wycinek = atan(kn.y, kn.x) / TAU * ile_pl + n * 0.8 + hash(vec2(z0, 2.0));
			float fala = abs(fract(wycinek) - 0.5) * 2.0;
			// szew atan przy ±π: fala jest okresowa, bo ile_pl jest całkowite, a n liczone z kierunku
			float los_r = hash(vec2(mod(floor(wycinek + 0.5), ile_pl), z0 + 4.0));   // każde rozdarcie innej długości, część prawie żadna
			float rozdarcie = pow(fala, duza ? 4.0 : 2.5) * los_r;
			float s3 = szum(pl / r * 8.0 + z0);                           // drobne odpryski farby
			float rj = r * (duza ? 0.50 + 0.50 * n + 0.16 * n2 + 0.10 * s3 + 0.60 * rozdarcie : k.w > 0.5 ? 0.6 + 0.4 * n + 0.6 * rozdarcie : 0.80 + 0.2 * n2 + 0.15 * s3);
			float dl = length(o);
			if (q < rj) discard;
			float x = (q - rj) / r;
			float s2 = szum(pl / r * 3.0 + z0);
			if (dl < r * (duza ? 6.0 : 5.0)) {
				// goła blacha tam, gdzie odprysła farba, dalej wąski pas podkładu (chromian cynku)
				// (postrzępiony i przerywany: równa jasna obwódka wyglądała jak naklejka)
				float sz = (duza ? 0.02 + 0.40 * s2 * s3 : 0.55 * max(s2 * 1.3 + s3 * 0.7 - 0.75, 0.0)) * (0.5 + 0.6 * n);
				brzeg = max(brzeg, (1.0 - smoothstep(sz * 0.8, sz + 0.01, x)) * 0.85);
				if (duza) podklad = max(podklad, (1.0 - smoothstep(sz * 1.2, sz * 1.3 + 0.01, x)) * step(0.5, s3) * 0.8);
				// pęknięcia biegną dalej od końców rozdarć
				if (k.w > 0.5) sadza = max(sadza, smoothstep(0.93, 0.98, fala) * step(0.45, los_r) * (1.0 - smoothstep(0.05, 0.15 + 0.4 * los_r, x)) * 0.9);
				// wgniecenie: blacha wciągnięta (wlot) albo wypchnięta (wylot, 20 mm wybucha za poszyciem), z promienistymi fałdami
				float zn = k.w < 0.8 ? 1.0 : -1.0;
				float faldy = duza ? 0.6 * (fala - 0.5) * exp(-1.1 * x) : 0.0;
				wg += zn * (p / max(q, 1e-4)) * (duza ? 1.0 : 0.6) * exp(-(duza ? 1.0 : 1.6) * x) + cross(nb, p / max(q, 1e-4)) * faldy;
			}
			if (duza) {
				// przebicia od odłamków wokół wyrwy, wydłużone od środka
				vec2 wsp = vec2(atan(kn.y, kn.x) / TAU * 22.0, log(max(q / r, 0.2)) * 4.0);
				vec2 kom = vec2(mod(floor(wsp.x), 22.0), floor(wsp.y));
				float los = hash(kom + z0);
				if (q > r * 1.15 && abs(dn) < 0.03 + 0.35 * q && los < 0.42 * exp(-0.42 * (q / r - 1.0))) {
					vec2 sr = 0.3 + 0.4 * vec2(hash(kom + z0 + 3.1), hash(kom + z0 + 5.7));
					vec2 od = (fract(wsp) - sr) * vec2(q * TAU / 22.0, q / 4.0);      // metry: w poprzek, od środka
					float ro = 0.0025 + 0.0065 * hash(kom + z0 + 9.2);
					float e = length(od * vec2(1.0, 0.7)) * (0.7 + 0.6 * s3);
					if (e < ro) discard;
					brzeg = max(brzeg, (1.0 - smoothstep(ro * 1.1, ro * 1.35, e)) * step(0.4, s2) * 0.8);
				}
			}
			// okopcenie: przy brzegu i smuga do tyłu
			float bok = length(o.xy);
			float smuga = o.z > 0.0 ? exp(-o.z / (r * (duza ? 5.0 : 4.0))) * (1.0 - smoothstep(r * 0.35, r * 1.1 + o.z * 0.10, bok)) * (0.45 + 0.55 * szum(vec2(o.y * 9.0 + o.x * 9.0, o.z * 1.2) / r * 0.2 + z0)) : 0.0;
			float wokol = exp(-max(x, 0.0) * (duza ? 1.1 : 2.4)) * (0.35 + 0.65 * s2);
			sadza = max(sadza, duza ? max(wokol * 0.95, smuga * 0.75) : max(wokol * 0.35, smuga * 0.25));
		}
		if (dot(wg, wg) > 1e-6)   // wg w układzie modelu, NORMAL w układzie kamery; od środka to samo wgniecenie jest wypukłością
			NORMAL = normalize(NORMAL - (FRONT_FACING ? 1.0 : -1.0) * mat3(VIEW_MATRIX) * mat3(MODEL_MATRIX) * wg);
	}
	// osłony silników: zerwany panel i ślady pożaru. Ogień wychodzi klapkami osłony (z ok. 7,4) i idzie z opływem po gondoli i skrzydle
	vec4 osl = oslony[lewe ? 0 : 1];
	vec3 ds = pr - vec3(lewe ? -OS_SILNIKA.x : OS_SILNIKA.x, OS_SILNIKA.y, 0.0);
	if (tryb < 0.5 && (osl.x > 0.001 || osl.z > 0.0) && abs(ds.x) < 1.7 && abs(ds.y) < 1.5 && ds.z > 5.8 && ds.z < 14.0) {
		if (osl.z > 0.0 && oslona > 0.5 && (platki < 0.5 || COLOR.a < 0.5)) {
			float b = brzeg_panelu(ds, osl);
			if (b < 0.0) discard;
			brzeg = max(brzeg, 1.0 - smoothstep(0.012, 0.03, b));
			sadza = max(sadza, 0.55 * (1.0 - smoothstep(0.02, 0.22, b)) * szum(ds.xy * 11.0 + ds.z * 3.0));
		}
		if (osl.x > 0.001) {
			float og = osl.x;
			float smugi = 0.6 * szum(ds.xy * 5.0 + ds.z * 0.25) + 0.4 * szum(ds.xy * 17.0 + ds.z * 0.6);   // pasma wzdłuż opływu
			float plamy = 0.5 * szum(vec2(ds.z * 3.0, ds.x * 4.0 + ds.y * 3.0)) + 0.3 * szum(vec2(ds.z * 11.0, ds.x * 13.0 + ds.y * 9.0)) + 0.2 * szum(vec2(ds.z * 37.0, ds.x * 41.0 + ds.y * 31.0));
			float przod = mix(7.25, 5.9, smoothstep(0.25, 1.0, og)) + 0.7 * (plamy - 0.5);
			float tyl = 8.2 + 5.0 * og;
			float a = smoothstep(przod - 0.15, przod + 0.35, ds.z) * (1.0 - smoothstep(mix(7.6, tyl, 0.35), tyl, ds.z + 1.6 * (smugi - 0.5)))
				* (1.0 - smoothstep(0.75, 1.0 + 0.35 * og, abs(ds.x) + 0.5 * (smugi - 0.5)));
			a *= mix(smoothstep(0.2, 0.8, smugi) * 0.85, 1.0, clamp(1.35 * og - max(ds.z - 7.3, 0.0) / (1.0 + 3.5 * og), 0.0, 0.92)) * min(1.0, 0.5 + og);   // przy klapkach czarno, dalej pasma
			// najgoręcej tuż za klapkami: farba spęczniała na popiół, w środku goła, przebarwiona blacha, przy pełnym pożarze przepalona na wylot
			float zar = og * exp(-abs(ds.z - 7.55) * (ds.z < 7.55 ? 1.1 : 0.75)) * (1.0 - smoothstep(0.9, 1.3, abs(ds.x))) - 0.45 * plamy;
			if (oslona > 0.5 && zar > 0.60) discard;
			float popiol = smoothstep(0.20, 0.23, zar) * (1.0 - smoothstep(0.24, 0.27, zar)) * smoothstep(0.35, 0.6, szum(ds.xy * 23.0 + ds.z * 19.0));
			spalone = smoothstep(0.24, 0.28, zar);
			alb = mix(alb, vec3(0.38, 0.36, 0.33), popiol * 0.8);
			alb = mix(alb, mix(vec3(0.33, 0.29, 0.25), vec3(0.20, 0.20, 0.24), szum(ds.zx * 6.0)), spalone);
			a *= 1.0 - (0.25 + 0.45 * plamy) * max(spalone, popiol) * (1.0 - smoothstep(0.50, 0.60, zar));
			sadza = max(sadza, min(a, 0.93));
			rough = mix(rough, 0.75, spalone);
			if (!FRONT_FACING) sadza = max(sadza, 0.9 * min(1.0, og * 2.0) * smoothstep(6.9, 7.4, ds.z));
		}
	}
	// olej: ciemne, błyszczące zacieki z osłony silnika do tyłu po gondoli i spodzie skrzydła, smugi wzdłuż opływu
	for (int i = 0; i < 2; i++) {
		vec4 o = olej_plamy[i];
		if (o.w <= 0.001 || tryb > 0.5) continue;
		vec3 d = poz_m - o.xyz;
		float dl = 1.5 + 5.0 * o.w;                       // długość zacieku za osłoną (m)
		if (d.z < -0.2 || d.z > dl || abs(d.x) > 0.9 || d.y > 0.9 || d.y < -0.6) continue;
		float smugi = szum(vec2(d.x * 9.0, d.z * 0.6)) * 0.6 + szum(vec2(d.x * 23.0, d.z * 1.5)) * 0.4;
		float szer = 0.45 + 0.35 * o.w;
		float a = (1.0 - smoothstep(szer * 0.5, szer, abs(d.x))) * (1.0 - smoothstep(dl * 0.5, dl, d.z)) * smoothstep(-0.2, 0.15, d.z)
			* (1.0 - smoothstep(0.3, 0.9, d.y)) * smoothstep(0.35, 0.65, smugi) * min(1.0, o.w * 1.6);
		alb = mix(alb, vec3(0.05, 0.035, 0.02), a * 0.85);
		rough = mix(rough, 0.18, a);
	}
	if (!FRONT_FACING && platki < 0.5) { alb = kolor_wnetrza; rough = 0.8; }   // wewnętrzna strona poszycia
	// wnętrze osłony silnika i rury wydechu (w modelu ścianki rur są odwrócone, wychodziły w zieleni kabiny): przypalony metal
	if (!FRONT_FACING && (naped > 0.5 || oslona > 0.5 && platki < 0.5 && poz_m.z < 8.6)) alb = mix(vec3(0.022, 0.019, 0.017), vec3(0.045, 0.036, 0.029), szum(poz_m.xz * 9.0 + poz_m.y * 7.0));
	if (!FRONT_FACING && oslona > 0.5 && platki < 0.5 && poz_m.z < 8.6) alb *= 0.4;   // widać ją tylko przez dziury
	alb = mix(alb, vec3(0.36, 0.38, 0.17), podklad * (1.0 - brzeg));
	alb = mix(alb, vec3(0.30, 0.31, 0.32), brzeg);   // goła blacha
	alb = mix(alb, vec3(0.012, 0.011, 0.010), sadza * (FRONT_FACING ? 1.0 : 0.7));
	ALBEDO = alb;
	if (!FRONT_FACING && amb_jest > 0.5) {
		vec3 a = vec3(0.0); float ws = 0.0;
		for (int i = 0; i < 5; i++) {
			float w = smoothstep(amb_z[i] - 0.25, amb_z[i] + 0.25, poz_m.z) * (1.0 - smoothstep(amb_z[i + 1] - 0.25, amb_z[i + 1] + 0.25, poz_m.z));
			a += amb_kol[i] * w; ws += w;
		}
		a = ws > 0.001 ? a / ws : amb_kol[4];
		if (abs(poz_m.x) > 1.6 && platki < 0.5 && (oslona > 0.5 || naped > 0.5)) a *= 0.2;   // pod osłoną silnika jest ciemno, granice przedziałów dotyczą kadłuba
		// zamiast nieba: światło przedziału. Jako otoczenie (dawniej EMISSION), więc SSAO kładzie cienie kontaktowe także na ścianach
		IRRADIANCE = vec4(a, 1.0);
		RADIANCE = vec4(a * 0.5, 1.0);
		// punkt do cieni 7 cm w głąb kabiny: przy samej blasze zapas cienia (normal bias) wychodził na zewnątrz i słońce
		// przeświecało smugami przez ściany bez okien
		LIGHT_VERTEX = VERTEX + NORMAL * 0.07;
	}
	if (FRONT_FACING) {
		if (ma_normal > 0.5) { NORMAL_MAP = texture(tex_normal, UV).rgb; NORMAL_MAP_DEPTH = sila_normal; }
		if (ma_ao > 0.5) AO = orm.r;
	}
	METALLIC = mix(mix(FRONT_FACING ? mix(met, 0.6, spalone) : 0.05, 0.75, brzeg), 0.0, sadza);
	ROUGHNESS = mix(mix(rough, 0.55, brzeg), 0.95, sadza);
}
