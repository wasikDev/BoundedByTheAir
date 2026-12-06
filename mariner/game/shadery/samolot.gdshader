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
uniform vec3 kolor_wnetrza : source_color = vec3(0.435, 0.478, 0.29);   // #6f7a4a Interior Green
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

varying vec3 poz_m;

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
	poz_m = VERTEX + poczatek;
	if (poz_m.z < z_skrzydla_max && tryb < 0.5 && szkielet < 0.5) {
		VERTEX.y += ugiecie(abs(poz_m.x), poz_m.x < 0.0);
	}
}

void fragment() {
	bool lewe = poz_m.x < 0.0;
	float ax = abs(poz_m.x);
	bool w_obszarze_skrzydla = poz_m.z < z_skrzydla_max;
	float xz = zlom(poz_m);
	bool za_zlomem = w_obszarze_skrzydla && ax > xz;
	bool plyw = w_plywaku(poz_m);
	vec3 alb = kolor.rgb;
	float rough = szorstkosc;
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
	if (!FRONT_FACING) { alb = kolor_wnetrza; rough = 0.8; }   // wewnętrzna strona poszycia
	ALBEDO = alb;
	METALLIC = FRONT_FACING ? metal : 0.05;
	ROUGHNESS = rough;
}
