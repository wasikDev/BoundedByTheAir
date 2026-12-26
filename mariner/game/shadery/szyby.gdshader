// Oszklenie Marinera (kabina, okna, wieżyczki): czyste szkło, sól i rysy, szron oraz woda. Jeden materiał na wszystko.
// Woda jest soczewką, nie farbą: kropla na szybie odwraca obraz (u góry widać w niej morze, u dołu niebo), a warstwa wody
// faluje i rozmywa to, co za nią. Świat w kropli pochodzi z panoramy nieba, którą Swiat liczy dla odbić w oceanie (niebo,
// chmury, zachmurzenie, noc), z morza i mgły — nie z obrazu ekranu, bo ten powstaje przed chmurami i deszczem.
// Woda porusza się w układzie szyby: na postoju w dół, w locie z pędem powietrza (przednie szyby i dach w górę i do tyłu,
// boczne do tyłu). Dane: SamolotWizual.UstawSzyby / UstawWnetrze, SwiatPogoda (otoczenie). Stan wody: Sim/SystemyPulpit.cs.
shader_type spatial;
render_mode blend_mix, cull_disabled, depth_draw_never;

uniform float mokro = 0.0;
uniform float szron = 0.0;
uniform float deszcz = 0.0;            // deszcz przy samolocie: częstsze uderzenia nowych kropel
uniform float pod = 0.0;               // pęd powietrza 0..1 (IAS)
// całki po czasie: przy zmianie prędkości woda płynie dalej, zamiast przeskakiwać
uniform float droga_pod = 0.0;         // strugi pchane pędem
uniform float droga_spad = 0.0;        // strugi ściekające w dół
uniform float zycie = 0.0;             // wymiana kropel
uniform float czas = 0.0;
uniform vec4 chlust[3];                // płat wody z bryzgu dziobu: wiek [s], siła 0..1, ziarno, strona -1..1 (Gra/GraWoda.cs)
// wycieraczki z modelu: oś obrotu, kierunek zaparkowanego pióra, kierunek ruchu (układ modelu)
uniform vec3 wyc_os[2];
uniform vec3 wyc_e1[2];
uniform vec3 wyc_e2[2];
uniform vec4 wyc_par[2];               // pracuje 0..1, długość pióra [m], zakres [rad], faza [rad]
uniform float wewnatrz = 0.0;          // kamera w kadłubie
uniform vec3 amb_kabiny = vec3(0.0);   // światło odbite w kokpicie (SwiatloKabiny)
uniform vec3 lampy = vec3(0.0);        // lampy kabiny przy szybach (kolor × energia)
uniform vec3 slonce_kier = vec3(0.0, 1.0, 0.0);
uniform vec3 slonce_kol = vec3(0.0);
uniform vec3 tyl_sw = vec3(0.0, 0.0, 1.0);   // ku ogonowi, w układzie świata (wieżyczki się obracają)
// otoczenie widziane przez wodę
uniform sampler2D niebo_pan : filter_linear_mipmap, repeat_enable;
uniform bool niebo_pan_jest = false;
uniform float niebo_energia = 1.0;
uniform vec3 kol_mgly : source_color = vec3(0.6);
uniform float gest_mgly = 0.0001;
uniform float w_chmurze = 0.0;
uniform float wys = 200.0;

varying vec3 lp;
varying vec3 ln;

float h3(vec3 p) { p = fract(p * 0.1031); p += dot(p, p.zyx + 31.32); return fract((p.x + p.y) * p.z); }
float h2(vec2 p) { return h3(vec3(p.x, p.y, p.x + 17.0)); }
vec2 h22(vec2 p) { return vec2(h2(p), h2(p + 37.7)); }
float sz2(vec2 p) {
	vec2 i = floor(p), f = fract(p); f = f * f * (3.0 - 2.0 * f);
	return mix(mix(h2(i), h2(i + vec2(1.0, 0.0)), f.x), mix(h2(i + vec2(0.0, 1.0)), h2(i + vec2(1.0, 1.0)), f.x), f.y);
}
float sz3(vec3 p) {
	vec3 i = floor(p), f = fract(p); f = f * f * (3.0 - 2.0 * f);
	return mix(mix(mix(h3(i), h3(i + vec3(1,0,0)), f.x), mix(h3(i + vec3(0,1,0)), h3(i + vec3(1,1,0)), f.x), f.y),
	           mix(mix(h3(i + vec3(0,0,1)), h3(i + vec3(1,0,1)), f.x), mix(h3(i + vec3(0,1,1)), h3(i + vec3(1,1,1)), f.x), f.y), f.z);
}

// świat w danym kierunku, rozmyty jak w kropli
vec3 otoczenie(vec3 d, float rozm) {
	vec3 g = kol_mgly;                          // mgła ma już w sobie światło spod pokrywy chmur
	if (niebo_pan_jest) g = niebo_energia * textureLod(niebo_pan, vec2(atan(d.x, -d.z) / TAU, sqrt(max(d.y, 0.002))), rozm).rgb;
	vec3 morze = g * vec3(0.30, 0.40, 0.46);
	morze = mix(morze, kol_mgly, 1.0 - exp(-wys / max(-d.y, 0.01) * gest_mgly));
	return mix(mix(g, morze, smoothstep(-0.03, 0.03, -d.y)), kol_mgly, w_chmurze);
}

// krople siedzące na szkle: spadają, chwilę trwają, znikają (zdmuchnięte albo zlane) i pojawiają się gdzie indziej
void krople(vec2 q, float px, float roz, float nr, float gest, float tempo, vec2 plyn, float wyd, inout float woda, inout vec2 socz) {
	float ob = nr * 1.1 + 0.4;                      // każda warstwa w obróconej siatce, żeby nie było widać rzędów
	mat2 R = mat2(vec2(cos(ob), sin(ob)), vec2(-sin(ob), cos(ob)));
	vec2 g = R * q / roz + nr * 13.7;
	vec2 c = floor(g);
	float faza = zycie * tempo * (0.6 + 0.8 * h2(c + 5.0)) + h2(c + 9.0);
	float u = fract(faza);
	vec2 los = c + floor(mod(faza, 512.0)) * vec2(7.13, 3.71);
	if (h2(los + 11.0) > gest) return;
	float w = h2(los + 3.0);
	float r = mix(0.10, 0.34, w * w) * smoothstep(0.0, 0.05, u) * (1.0 - smoothstep(0.80, 1.0, u));
	if (r < 0.02) return;
	vec2 d = transpose(R) * (fract(g) - 0.5 - (h22(los) - 0.5) * (1.0 - 2.4 * r));
	d -= plyn * dot(d, plyn) * (1.0 - 1.0 / wyd);   // pęd rozciąga kroplę wzdłuż opływu
	float a = atan(d.y, d.x);
	r *= 1.0 + 0.10 * sin(a * 2.0 + w * 40.0) + 0.07 * sin(a * 3.0 + w * 90.0);
	float l = length(d) / r, m = max(px / (roz * r), 0.06);
	float k = 1.0 - smoothstep(1.0 - m, 1.0 + m, l);
	if (k > woda) { woda = k; socz = d / r; }
}

// strugi: kropla ucieka wzdłuż opływu i zostawia za sobą zwężający się, falujący ślad
void strugi(vec2 q, float px, vec2 plyn, float szer, float dl, float droga, float nr, float gest, inout float woda, inout vec2 socz) {
	vec2 pop = vec2(-plyn.y, plyn.x);
	float s = dot(q, plyn), p = dot(q, pop);
	p += (sz2(vec2(s * 22.0, nr)) - 0.5) * 0.012 + (sz2(vec2(s * 70.0, p * 30.0 + nr)) - 0.5) * 0.004;
	float kol = floor(p / szer), los = h2(vec2(kol, nr));
	float g = s / dl - droga / dl * (0.55 + 0.9 * los) + los * 91.0;
	float rz = floor(g), u = g - rz;                // u rośnie z opływem: głowa przy 0,9, ślad za nią
	vec2 id = vec2(kol, mod(rz, 4096.0) + nr);
	if (h2(id + 2.0) > gest) return;
	float x = (p / szer - kol - 0.5 - (h2(id) - 0.5) * 0.5) * szer;
	float r = szer * mix(0.10, 0.21, h2(id + 4.0));
	float y = (u - 0.9) * dl;
	float slad = smoothstep(0.05, 0.9, u) * step(u, 0.9);
	float rs = r * mix(0.25, 0.75, slad) * (0.75 + 0.5 * sz2(vec2(s * 160.0, id.x)));
	vec2 e = y > -r ? vec2(x, max(y, 0.0) + min(y + r, 0.0)) / r : vec2(x / max(rs, 1e-5), 0.0);
	float l = length(e), m = max(px / r, 0.10);
	float k = (1.0 - smoothstep(1.0 - m, 1.0 + m, l)) * (y > -r ? 1.0 : smoothstep(0.05, 0.35, u));
	if (k > woda) { woda = k; socz = pop * e.x + plyn * e.y; }
}

// s od ostatniego przejścia pióra nad punktem; 99 = pióro tu nie sięga
float od_przejscia(int i, out float promien) {
	vec3 d = lp - wyc_os[i];
	vec2 v = vec2(dot(d, wyc_e1[i]), dot(d, wyc_e2[i]));
	float zak = wyc_par[i].z, fi = atan(v.y, v.x);
	promien = length(v);
	if (promien > wyc_par[i].y || promien < 0.035 || fi < -0.02 || fi > zak + 0.02) return 99.0;
	const float W = 3.2;                            // rytm piór: SamolotWizual.RuszWycieraczki
	float s = asin(clamp(2.0 * fi / zak - 1.0, -1.0, 1.0)), T = TAU / W, t = czas + wyc_par[i].w / W;
	return min(mod(t - s / W, T), mod(t - (PI - s) / W, T));
}

void vertex() { lp = VERTEX; ln = NORMAL; }

// miejsca po przesuwnej szybce bocznej (przednia połowa) i po włazach w dachu kabiny: ich szkło jest w WLAZY.glb (tools/models/wlazy.py)
bool w_szybce(vec3 p) {
	if (p.y < 3.3 || p.z < 3.14 || p.z > 3.90) return false;
	float gora = 3.768 - 0.148 * (p.z - 3.36);
	if (p.y > gora + 0.012) return p.z > 3.345 && p.z < 3.877;
	return abs(p.x) > 0.78 && p.z > 3.151 + (p.y - 3.366) * 0.49 && p.z < 3.68;
}

void fragment() {
	if (w_szybce(lp)) discard;
	mat3 M = mat3(MODEL_MATRIX);
	vec3 an = abs(ln);
	// współrzędne na szkle [m] i ich osie w układzie siatki: rzut na najbliższą płaszczyznę; przednie szyby pilotów wzdłuż spadku
	// od dolnej ramy (y 3,36 m, stacja 2,50 m)
	bool przod = lp.z < 3.45 && lp.y > 3.3 && an.z > 0.35;
	vec2 q; vec3 T = vec3(1.0, 0.0, 0.0), B = vec3(0.0, 1.0, 0.0);
	if (przod) { q = vec2(lp.x, length(vec2(lp.y - 3.36, lp.z - 2.50))); B = normalize(vec3(0.0, lp.y - 3.36, lp.z - 2.50)); }
	else if (an.z > max(an.x, an.y)) q = lp.xy;
	else if (an.x > an.y) { q = lp.zy; T = vec3(0.0, 0.0, 1.0); }
	else { q = lp.xz; B = vec3(0.0, 0.0, 1.0); }
	float px = max(length(dFdx(q)), length(dFdy(q)));   // rozmiar piksela na szkle [m]
	vec3 V = normalize((INV_VIEW_MATRIX * vec4(-VIEW, 0.0)).xyz);   // kierunek patrzenia w świecie

	float woda = 0.0, film = 0.0, tafla = 0.0, piana = 0.0, jas_t = 1.0; vec2 socz = vec2(0.0), fala = vec2(0.0), fala_t = vec2(0.0);
	bool chl = false;
	for (int i = 0; i < 3; i++) chl = chl || (chlust[i].y > 0.0 && chlust[i].x > 0.0 && chlust[i].x < 3.5);
	chl = chl && lp.z < 9.0;                        // dalej ku ogonowi woda z dziobu już nie dolatuje
	if (mokro > 0.005 || chl) {
		float sucho = 0.0;                          // 1 = tuż po piórze
		vec2 smuga_w = vec2(0.0);
		if (przod) for (int i = 0; i < 2; i++) {
			float r, t = od_przejscia(i, r);
			if (t > 90.0) continue;
			sucho = max(sucho, (1.0 - smoothstep(0.15, 1.7, t)) * wyc_par[i].x);
			// za piórem zostają cienkie łuki wody, które zaraz schodzą
			vec3 d = lp - wyc_os[i];
			smuga_w += normalize(vec2(dot(d, T), dot(d, B))) * (sz2(vec2(r * 420.0, float(i) * 9.0)) - 0.5) * exp(-t * 3.0) * wyc_par[i].x;
		}
		float ile = mokro * (1.0 - sucho);
		// opływ: rzut kierunku „do tyłu” na szybę; szyby ustawione czołowo — woda idzie w górę i lekko na boki
		vec3 tyl = transpose(M) * tyl_sw;
		vec2 opl = vec2(dot(tyl, T), dot(tyl, B));
		if (przod) opl = vec2(0.0, 1.0);
		else if (length(opl) < 0.35) opl = vec2(0.0, 1.0);
		opl = normalize(opl);
		vec2 dol = an.y > max(an.x, an.z) && !przod ? opl : vec2(0.0, -1.0);
		float wloc = smoothstep(0.30, 0.55, pod);   // poniżej ok. 45 kt woda ścieka, powyżej ucieka z pędem
		vec2 plyn = wloc > 0.5 ? opl : dol;
		float wyd = mix(1.15, 2.4, wloc);
		// drobne krople gasną, gdy są mniejsze od piksela (dalekie szyby) — zostaje po nich tylko lekkie rozmycie
		float w1 = 1.0 - smoothstep(0.0008, 0.0020, px), w2 = 1.0 - smoothstep(0.0020, 0.0050, px);
		if (w1 > 0.0) krople(q, px, 0.0045, 1.0, ile * 0.75 * w1, mix(0.5, 2.2, deszcz * wloc), plyn, wyd, woda, socz);
		if (w2 > 0.0) krople(q, px, 0.0100, 2.0, ile * 0.65 * w2, 0.9, plyn, wyd, woda, socz);
		krople(q, px, 0.0160, 3.0, ile * ile * 0.35, 0.6, plyn, mix(1.1, 1.7, wloc), woda, socz);
		float ws = abs(wloc - 0.5) * 2.0;           // zmiana kierunku strug: gasną i wracają
		float droga = wloc > 0.5 ? droga_pod : droga_spad;
		if (ws > 0.0 && ile > 0.15) {
			strugi(q, px, plyn, 0.012, 0.17, droga, 5.0, smoothstep(0.15, 1.0, ile) * 0.75 * ws, woda, socz);
			strugi(q + 0.37, px, plyn, 0.024, 0.32, droga * 1.3, 8.0, smoothstep(0.35, 1.0, ile) * 0.65 * ws, woda, socz);
		}
		// warstwa wody między kroplami: niczego nie barwi, faluje i rozmywa widok
		vec2 pop = vec2(-plyn.y, plyn.x);
		vec2 f = vec2(dot(q, pop) * 60.0, (dot(q, plyn) - droga * 0.8) * 9.0);
		float f1 = sz2(f) + 0.5 * sz2(f * vec2(2.3, 2.0) + 7.0) - 0.75;
		film = smoothstep(0.35, 1.0, ile);
		fala = pop * f1 * film + smuga_w * mokro;
		film = clamp(film * (0.30 + 0.35 * f1) + 0.12 * ile + length(smuga_w) * 0.5 * mokro, 0.0, 0.6);
		// chlust: płat spienionej wody wbiega na szybę od strony dziobu, zasłania widok, rozrywa się i ucieka smugami z opływem
		if (chl) for (int i = 0; i < 3; i++) {
			vec4 c = chlust[i];
			if (c.y <= 0.0 || c.x <= 0.0) continue;
			float sil = c.y * (1.0 + 0.45 * c.w * clamp(lp.x * 2.0, -1.0, 1.0)) * (1.0 - smoothstep(5.0, 9.0, lp.z));
			// woda wbiega od dolnej ramy w górę i od przednich szyb ku tylnym (wspólne dla wszystkich szyb, więc bez skoku na słupkach)
			float t = c.x - 0.12 * clamp((lp.y - 3.36) / 0.4, 0.0, 1.2) - 0.10 * max(lp.z - 2.5, 0.0);
			if (t <= 0.0) continue;
			float a1 = dot(q, pop), b1 = dot(q, plyn), dr = t * (0.12 + 0.5 * pod), z = c.z;
			// najpierw spieniony płat z postrzępionym brzegiem (n1), potem smugi rozciągnięte z opływem (n2)
			float n1 = 0.40 * sz2(vec2(a1 * 9.0 + z, b1 * 5.0 + z)) + 0.28 * sz2(vec2(a1 * 26.0 + z * 3.0, b1 * 11.0 - dr * 8.0))
				+ 0.18 * sz2(vec2(a1 * 70.0 + z, b1 * 30.0 - dr * 20.0)) + 0.14 * sz2(vec2(a1 * 190.0, b1 * 110.0 + z));
			float n2 = 0.45 * sz2(vec2(a1 * 22.0 + z, (b1 - dr) * 3.0)) + 0.33 * sz2(vec2(a1 * 63.0 + z, (b1 - dr * 1.3) * 7.0))
				+ 0.22 * sz2(vec2(a1 * 170.0 + z, (b1 - dr * 1.6) * 16.0));
			float grub = sil * exp(-t / (0.45 + 0.55 * c.y)) * smoothstep(0.0, 0.05, t);
			float pok = smoothstep(-0.10, 0.42, grub * 1.45 - mix(n1, n2, smoothstep(0.10, 0.55, t)));
			float dro = 0.6 * sz2(vec2(a1 * 150.0 + z, b1 * 120.0 + z * 2.0)) + 0.4 * sz2(vec2(a1 * 330.0, b1 * 260.0 + z));
			pok = clamp(pok * mix(0.35 + 1.3 * dro, 1.0, smoothstep(0.55, 1.0, pok)), 0.0, 1.0) * (1.0 - 0.9 * sucho);   // cienki brzeg to same krople
			if (pok > tafla) {
				tafla = pok; jas_t = 0.75 + 0.35 * n1;
				piana = clamp(c.y * exp(-t * 2.6) * (0.45 + 0.95 * n1 + 0.35 * (dro - 0.5)), 0.0, 1.0);
				fala_t = (vec2(n1, n2) - 0.5) * pok;
			}
		}
	}

	float fr = pow(1.0 - clamp(abs(dot(NORMAL, VIEW)), 0.0, 1.0), 5.0);
	float smuga = smoothstep(0.45, 0.85, sz3(lp * vec3(6.0, 14.0, 6.0)) * 0.7 + sz3(lp * 40.0) * 0.3);
	float lod = szron * (0.5 + 0.5 * sz3(lp * 90.0)) * smoothstep(0.0, 0.6, szron * 1.4 - 0.2 + 0.4 * sz3(lp * 7.0));
	// zaschnięta sól z rozbryzgów: okrągłe plamki 0,5–1,5 mm, gęściej u dołu przednich szyb; woda ją zmywa
	vec2 gs = q * 210.0, cs = floor(gs);
	float rs = 0.12 + 0.22 * h2(cs + 5.0), ps = px * 210.0;
	float sol = step(przod ? 0.955 - 0.05 * (1.0 - smoothstep(0.0, 0.30, q.y)) : 0.985, h2(cs)) * (0.4 + 0.6 * h2(cs + 8.0));
	sol *= (1.0 - smoothstep(rs - 0.5 * ps, rs + ps + 0.05, length(fract(gs) - 0.5 - (h22(cs + 2.0) - 0.5) * 0.3))) * (1.0 - smoothstep(0.4, 1.0, ps)) * (1.0 - mokro);
	// włoskowate rysy pleksi po czyszczeniu: we wszystkie strony, ale świecą tylko te ustawione w poprzek kierunku na słońce,
	// dlatego układają się wokół niego w koła
	vec3 kS = normalize((VIEW_MATRIX * vec4(slonce_kier, 0.0)).xyz);
	float ku = max(dot(-VIEW, kS), 0.0);
	float rysa = 0.0;
	if (ku > 0.3 && px < 0.0015) {
		vec3 ds = transpose(M) * (slonce_kier - V * dot(slonce_kier, V));
		vec2 s2 = vec2(dot(ds, T), dot(ds, B)); s2 /= max(length(s2), 1e-4);
		for (int k = 0; k < 2; k++) {
			vec2 g = q * (k == 0 ? 34.0 : 55.0) + float(k) * 5.3, c = floor(g);
			float a = h2(c + 4.0) * PI;
			vec2 kier = vec2(cos(a), sin(a)), f = fract(g) - 0.5 - (h22(c) - 0.5) * 0.4;
			float pp = px * (k == 0 ? 34.0 : 55.0);
			float l = 1.0 - smoothstep(0.0, max(pp, 0.012), abs(f.x * -kier.y + f.y * kier.x));
			rysa = max(rysa, l * smoothstep(0.42, 0.2, abs(dot(f, kier))) * pow(abs(dot(vec2(-kier.y, kier.x), s2)), 10.0));
		}
	}

	// czyste szkło nie ma koloru: krycie = odbicie Fresnela (z zewnątrz) + brud i szron; rozpraszają światło tylko one
	float brud = clamp(0.035 * smuga * (1.0 - 0.6 * mokro) + 0.16 * sol, 0.0, 0.3);
	float baza = wewnatrz > 0.5 ? 0.015 + 0.10 * fr : 0.04 + 0.50 * fr;   // od środka odbicie wnętrza jest słabe i ciemne
	float A = clamp(baza + brud + lod * 0.8, 0.0, 0.95);
	vec3 dif = vec3(0.55, 0.53, 0.48) * brud + vec3(0.9, 0.93, 0.96) * lod * 0.8;   // oświetlane światłami sceny
	// blask pod słońce: kurz, sól i rysy rozpraszają światło do przodu (patrząc w stronę słońca szyba „zapala się”)
	vec3 em = slonce_kol * (brud * 1.6 * pow(ku, 6.0) + rysa * (0.10 * pow(ku, 10.0) + 0.5 * pow(ku, 80.0)));
	if (wewnatrz > 0.5) em += amb_kabiny * (0.03 + 0.30 * fr) + lampy * (0.01 + 0.08 * fr);   // ciemne odbicie wnętrza i lamp

	// woda nad tym: najpierw warstwa, potem krople i strugi (kolor świeci sam, bo to załamany obraz tła, nie powierzchnia)
	vec3 Tw = normalize(M * T), Bw = normalize(M * B);
	float zaslon = wewnatrz > 0.5 ? 1.0 : 0.45;     // z zewnątrz za wodą jest ciemne wnętrze, nie niebo
	if (film > 0.0) {
		float a = film * zaslon * (1.0 - lod);
		vec3 k = otoczenie(normalize(V + (Tw * fala.x + Bw * fala.y) * 0.35), 1.0);
		em = em * (1.0 - a) + k * a; dif *= 1.0 - a; A = A * (1.0 - a) + a;
	}
	if (tafla > 0.0) {
		float a = tafla * zaslon * (0.55 + 0.42 * piana) * (1.0 - lod);
		vec3 k = otoczenie(normalize(V + (Tw * fala_t.x + Bw * fala_t.y) * 0.8), 2.0) * jas_t;
		k = mix(k, kol_mgly * 1.15 * jas_t, piana * 0.9);   // napowietrzona woda jest biała i rozprasza światło otoczenia
		em = em * (1.0 - a) + k * a; dif *= 1.0 - a; A = A * (1.0 - a) + a;
		woda *= 1.0 - 0.8 * tafla;                  // pod płatem nie widać osobnych kropel
	}
	if (woda > 0.0) {
		float l = min(length(socz), 1.0);
		vec3 W = normalize(V - (Tw * socz.x + Bw * socz.y) * (0.35 + 0.75 * l));   // odwrócony obraz
		vec3 k = mix(otoczenie(V, 1.0), otoczenie(W, 1.0), 0.45 + 0.4 * l) * (0.93 - 0.40 * smoothstep(0.70, 1.0, l));      // ciemna obwódka: tam światło nie przechodzi
		// w chmurze tło jest wszędzie jednakowo białe i krople ginęły: chmura jest jednak jaśniejsza u góry niż u dołu, a kropla
		// pokazuje ją odwróconą, więc ma ciemniejszą górę i mocniejszą obwódkę (siła zgadnięta)
		k *= mix(1.0, clamp(1.0 + 0.75 * (W.y - V.y), 0.50, 1.12) * (1.0 - 0.25 * smoothstep(0.60, 1.0, l)), w_chmurze);
		// ostry punkt światła: słońce od góry, w nocy lampy kabiny
		float b = 1.0 - smoothstep(0.10, 0.26, length(socz - vec2(0.25, 0.45)));
		k = mix(k, vec3(dot(k, vec3(0.3, 0.55, 0.15))), 0.4);   // panorama nie zna pojedynczych chmur: mniej błękitu, żeby krople nie odcinały się od bieli
		k += b * slonce_kol * 0.10 + (b * 0.12 + 0.02 * l * l) * lampy * wewnatrz;
		float a = woda * zaslon * mix(0.35, 0.88, l * l) * (1.0 - lod);
		em = em * (1.0 - a) + k * a; dif *= 1.0 - a; A = A * (1.0 - a) + a;
	}
	A = clamp(A, 0.0, 0.97);
	ALBEDO = min(dif / max(A, 0.001), vec3(1.0));
	EMISSION = em / max(A, 0.001);
	ROUGHNESS = max(mix(0.03 + 0.25 * smuga, 0.75, lod), 0.06);
	METALLIC = 0.0;
	SPECULAR = wewnatrz > 0.5 ? 0.0 : 0.6 * (1.0 - 0.5 * woda);   // od środka nieba w szybie nie widać (odbija się ciemne wnętrze)
	ALPHA = A;
}
