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
instance uniform float urwane_l = 0.0;
instance uniform float urwane_r = 0.0;
instance uniform float plywak_l = 0.0;   // 1 = oderwany
instance uniform float plywak_r = 0.0;
instance uniform vec3 poczatek = vec3(0.0);   // początek węzła części w układzie modelu (lotki, klapy, stery)
instance uniform float tryb = 0.0;   // 0 = samolot, 1/2 = oderwane skrzydło lewe/prawe, 3/4 = oderwany pływak lewy/prawy
// dziury po pociskach (Gra/Uszkodzenia.cs): środek w układzie modelu (siatka w spoczynku), w = promień (7,7 mm ~1,4 cm,
// 20 mm ~7,5 cm). Wyrwa jest przezroczysta (discard, także w cieniu — przez dziury wpada światło), wokół goły,
// postrzępiony brzeg, wgniecenie i okopcenie (po 20 mm szersze).
uniform vec4 dziury[64];
uniform int ile_dziur = 0;
// plamy oleju na gondolach (Gra/EfektyWyciekow.cs): xyz = spód osłony silnika (układ modelu), w = 0..1 (rośnie, gdy cieknie)
uniform vec4 olej_plamy[2];
// światło odbite w przedziałach (Gra/SwiatloKabiny.cs): granice przedziałów wzdłuż z i ich kolor otoczenia; wewnętrzna
// strona poszycia dostaje to samo światło co sprzęt w przedziale (sondy odbić), zamiast pełnego nieba
uniform float amb_z[6];
uniform vec3 amb_kol[5];
uniform float amb_jest = 0.0;

instance uniform float drzwi_komory = 0.0;   // 1 = skrzydło drzwi komory bombowej (KOMORY_BOMBOWE.glb): węzeł już ugięty, bez wycinania
uniform float ramy_wlazow = 0.0;   // 1 = materiał ram iluminatorów: ramy przy włazach H03 rysuje SamolotWizual na włazie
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
// linia złomu: poszarpana wzdłuż cięciwy i grubości (0–0,55 m), taka sama dla samolotu i kawałka, więc brzegi pasują
float zlom(vec3 p) {
	// tylko na zewnątrz od stacji złomu: zaślepka BRK_ z modelu leży dokładnie na x_zlomu i zamyka przekrój
	return x_zlomu + 0.40 * szum(vec2(p.z * 1.3, p.y * 2.0)) + 0.15 * szum(vec2(p.z * 5.0, p.y * 7.0));
}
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
	if (poz_m.z < z_skrzydla_max && tryb < 0.5 && szkielet < 0.5 && drzwi_komory < 0.5) {
		VERTEX.y += ugiecie(abs(poz_m.x), poz_m.x < 0.0);
	}
}

// otwory w poszyciu dziobu (tools/models/dziob_bombardiera.py: OK_X, OK_H0/1, PO_*): górne szyby okna celownika i okrągłe
// szyby w burtach; w modelu kadłuba poszycie jest tu ciągłe, więc szkło nic nie pokazywało
bool otwor_dziobu(vec3 p) {
	if (p.z > 0.62) return false;
	if (abs(p.x) < 0.236 && p.y > 1.735 && p.y < 2.105) return true;
	return abs(p.x) > 0.30 && distance(p.yz, vec2(1.760, 0.470)) < 0.095;
}

// otwory włazów w dziobie (tools/models/wlazy.py; pas szwu MAT_HATCH_SEAM w modelu): zaokrąglony prostokąt s × h, dół lekko skośny.
// Skrzydła włazów i ościeżnice są w assets/samolot/WLAZY.glb (Gra/KokpitWlazy.cs)
bool w_wlazie(vec3 p) {
	if (abs(p.x) < 0.8 || p.z < 1.40 || p.z > 2.04 || p.y > 2.528 || p.y < 1.383 + (p.z - 1.49) * 0.06) return false;
	vec2 q = abs(vec2(p.z - 1.72, p.y - 1.957)) - vec2(0.23, 0.481);
	return length(max(q, vec2(0.0))) < 0.09;
}

void fragment() {
	if (komory > 0.5 && drzwi_komory < 0.5 && tryb < 0.5 && w_komorze(poz_m, szkielet > 0.5)) discard;
	if (ramy_wlazow > 0.5 && abs(poz_m.x) > 1.12 && poz_m.z > 13.80 && poz_m.z < 14.50 && poz_m.y > 2.15 && poz_m.y < 2.42) discard;
	if (tryb < 0.5) {
		if (dziob_stary > 0.5) {
			if (poz_m.z > 0.85 && poz_m.z < 2.05 && poz_m.y > (n_y < -0.5 ? 0.88 : 0.905) && poz_m.y < 2.0 && abs(poz_m.x) < 0.70) discard;
			// bryły zastępcze z tyłu (jest SZKIELET_TYL.glb): pomost i pudełka w tunelu, półka wisząca w przejściu strzelców
			if (poz_m.z > 16.18 && poz_m.z < 22.95 && !(poz_m.y > 2.05 && poz_m.x < -0.10 && poz_m.z > 18.05 && poz_m.z < 18.50)) discard;
			if (poz_m.z > 14.69 && poz_m.z < 15.23 && poz_m.y > 1.78 && poz_m.y < 1.87 && abs(poz_m.x) < 0.47) discard;
			// drabinka 85 stała na środku przejścia między kojami (KokpitAwarie.PrzedzialyDrobne: złożona na grodzi)
			if (poz_m.z > 9.39 && poz_m.z < 9.51 && poz_m.y > 1.07 && poz_m.y < 3.095 && abs(poz_m.x) < 0.23) discard;
			// siedzisko i podnóżek wieżyczki grzbietowej: obracają się z nią (SamolotWizual.SiedziskoGrzbietowe)
			if (poz_m.z > 13.88 && poz_m.z < 14.70 && poz_m.y > 3.33 && poz_m.y < 4.35 && abs(poz_m.x) < 0.27) discard;
		} else if (otwor_dziobu(poz_m) || w_wlazie(poz_m)) discard;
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
	if (ma_kolor > 0.5) alb *= texture(tex_kolor, UV).rgb;
	if (kolor_wierzch > 0.5) alb *= COLOR.rgb;
	if (ma_orm > 0.5) { orm = texture(tex_orm, UV).rgb; rough *= orm.g; met *= orm.b; }
	if (tryb < 0.5) {
		bool urw = lewe ? urwane_l > 0.5 : urwane_r > 0.5;
		bool urw_pl = lewe ? plywak_l > 0.5 : plywak_r > 0.5;
		if (urw && za_zlomem) discard;
		if (urw_pl && plyw) discard;
		// rozdarty brzeg przy złomie
		if (urw && w_obszarze_skrzydla && ax > xz - 0.22) { alb *= 0.25; rough = 0.9; }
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
		if (ax < xz + 0.22) { alb *= 0.25; rough = 0.9; }
	} else {
		bool moje = tryb < 3.5 ? lewe : !lewe;
		if (!(plyw && moje)) discard;
		if (poz_m.y > plywak_max.y - 0.25) { alb *= 0.25; rough = 0.9; }
	}
	float brzeg = 0.0;
	float sadza = 0.0;
	if (ile_dziur > 0 && tryb < 0.5) {
		vec3 pr = poz_m;
		if (szkielet > 0.5 && w_obszarze_skrzydla) pr.y -= ugiecie(ax, lewe);   // skóra już wygięta kośćmi
		vec3 wg = vec3(0.0);
		for (int i = 0; i < 64; i++) {
			if (i >= ile_dziur) break;
			vec4 d = dziury[i];
			vec3 o = pr - d.xyz;
			float dl = length(o);
			float r = d.w;
			bool duza = r > 0.03;
			if (dl > r * (duza ? 6.0 : 3.5)) continue;
			vec3 kn = o / max(dl, 1e-4);
			// postrzępiony obrys: szum zależny od kierunku od środka (płatki rozerwanej blachy po 20 mm)
			float n = szum(vec2(dot(kn, vec3(5.1, 3.7, 4.3)) * (duza ? 2.2 : 1.4) + float(i) * 7.3, dot(kn, vec3(-3.3, 4.9, 2.1)) * (duza ? 2.2 : 1.4)));
			float rj = r * (duza ? 0.55 + 0.9 * n : 0.75 + 0.5 * n);
			if (dl < rj) discard;
			brzeg = max(brzeg, 1.0 - smoothstep(rj, rj + r * (duza ? 0.35 : 0.5), dl));
			float plama = 0.55 + 0.45 * szum(vec2(dot(o, vec3(31.0, 17.0, 23.0)), dot(o, vec3(-19.0, 29.0, 11.0))));
			sadza = max(sadza, (1.0 - smoothstep(rj, r * (duza ? 3.6 : 2.6) * (0.7 + 0.6 * plama), dl)) * (duza ? 0.85 : 0.5) * plama);
			wg += kn * (1.0 - smoothstep(rj, r * 2.2, dl));
		}
		NORMAL = normalize(NORMAL - 0.55 * wg);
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
	alb = mix(alb, vec3(0.035, 0.03, 0.028), sadza);
	rough = mix(rough, 0.95, sadza);
	if (!FRONT_FACING) { alb = mix(kolor_wnetrza, vec3(0.035, 0.03, 0.028), sadza * 0.7); rough = 0.8; }   // wewnętrzna strona poszycia
	alb = mix(alb, vec3(0.72, 0.72, 0.7), brzeg);   // goła blacha na brzegu
	ALBEDO = alb;
	if (!FRONT_FACING && amb_jest > 0.5) {
		vec3 a = vec3(0.0); float ws = 0.0;
		for (int i = 0; i < 5; i++) {
			float w = smoothstep(amb_z[i] - 0.25, amb_z[i] + 0.25, poz_m.z) * (1.0 - smoothstep(amb_z[i + 1] - 0.25, amb_z[i + 1] + 0.25, poz_m.z));
			a += amb_kol[i] * w; ws += w;
		}
		a = ws > 0.001 ? a / ws : amb_kol[4];
		AO = 0.0;              // bez otoczenia i odbić nieba od środka
		AO_LIGHT_AFFECT = 0.0; // światło słońca przez okna i lampy działają normalnie
		EMISSION = alb * a;
	}
	if (FRONT_FACING) {
		if (ma_normal > 0.5) { NORMAL_MAP = texture(tex_normal, UV).rgb; NORMAL_MAP_DEPTH = sila_normal; }
		if (ma_ao > 0.5) AO = orm.r;
	}
	METALLIC = mix(mix(FRONT_FACING ? met : 0.05, 0.0, sadza), 0.85, brzeg);
	ROUGHNESS = mix(rough, 0.35, brzeg);
}
