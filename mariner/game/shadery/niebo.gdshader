// Niebo nad Pacyfikiem o każdej porze: fizyczne rozpraszanie w atmosferze (Rayleigh + Mie, pojedyncze rozpraszanie,
// cień Ziemi), więc błękit zenitu, jasne i zamglone pasmo nad horyzontem, łuna przy zachodzie i zmierzch wychodzą
// same z położenia słońca i wysokości kamery. Do tego tarcza słońca, księżyc z fazą, gwiazdy i noc (stałe kolory),
// szarzenie przy zachmurzeniu. Te same wzory liczy Swiat (RozpraszanieNieba.cs) dla koloru mgły, światła i chmur.
// Wydajność: atmosfera w ćwierci rozdzielczości (gładka), słońce/księżyc/gwiazdy w pełnej. Mapa odbić (cubemap)
// przeliczana tylko przy zmianie parametrów (Sky.ProcessMode = Incremental, bez TIME).
shader_type sky;
render_mode use_quarter_res_pass;

uniform vec3 slonce_kier = vec3(0.0, 0.7, -0.7);             // ku słońcu
uniform vec3 slonce_kol : source_color = vec3(1.0, 0.97, 0.92);
uniform float slonce_sila = 1.0;                             // 0 = za chmurami / pod horyzontem
uniform float sila = 20.0;                                   // natężenie słońca w atmosferze
uniform float mie = 2.6e-5;                                  // współczynnik Mie przy wodzie (wilgotne, słone powietrze tropiku)
uniform float wys = 450.0;                                   // wysokość kamery nad morzem [m]
uniform vec3 noc_zenit : source_color = vec3(0.0);           // dno nocnego nieba (poświata, światło gwiazd)
uniform vec3 noc_horyzont : source_color = vec3(0.0);
uniform vec3 dol : source_color = vec3(0.02, 0.06, 0.09);    // pod horyzontem (morze w oddali — i tak zakrywa je woda)
uniform vec3 ksiezyc_kier = vec3(0.0, 0.5, 0.86);
uniform float ksiezyc_sila = 0.0;
uniform float faza = 0.62;
uniform float gwiazdy = 0.0;
uniform vec3 mgla : source_color = vec3(0.6);               // kolor mgły (przy horyzoncie pod pełną pokrywą)
uniform float zachm = 0.0;                                   // 0..1 szarość pokrywy

const float RZ = 6371e3;
const float RA = 6471e3;
const vec3 BR = vec3(5.8e-6, 13.5e-6, 33.1e-6);
const vec3 BO = vec3(1.3e-6, 3.76e-6, 0.17e-6);   // ozon (pochłanianie, ~2× rozkład Rayleigha) — bez niego horyzont zielonkawy
const float HR = 8000.0;
const float HM = 1200.0;

vec2 kula(vec3 o, vec3 d, float r) {
	float b = dot(o, d), c = dot(o, o) - r * r, del = b * b - c;
	if (del < 0.0) return vec2(1e9, -1e9);
	del = sqrt(del);
	return vec2(-b - del, -b + del);
}

// pojedyncze rozpraszanie wzdłuż promienia (12 kroków gęstniejących przy kamerze, 4 kroki ku słońcu)
vec3 atmosfera(vec3 d, vec3 s, float h, out vec3 przep) {
	vec3 o = vec3(0.0, RZ + h, 0.0);
	float tmax = kula(o, d, RA).y;
	vec2 g = kula(o, d, RZ);
	bool grunt = g.x > 0.0 && g.x < 1e8;
	if (grunt) tmax = min(tmax, g.x);
	float mu = dot(d, s);
	float pR = 3.0 / (16.0 * PI) * (1.0 + mu * mu);
	const float GM = 0.76;
	float pM = 3.0 / (8.0 * PI) * ((1.0 - GM * GM) * (1.0 + mu * mu)) / ((2.0 + GM * GM) * pow(1.0 + GM * GM - 2.0 * GM * mu, 1.5));
	vec3 sR = vec3(0.0), sM = vec3(0.0);
	float odR = 0.0, odM = 0.0;
	const int N = 12;
	float t0 = 0.0;
	for (int i = 0; i < N; i++) {
		float u1 = float(i + 1) / float(N);
		float t1 = tmax * u1 * u1;
		float ds = t1 - t0;
		vec3 p = o + d * (t0 + ds * 0.5);
		t0 = t1;
		float hh = length(p) - RZ;
		float hr = exp(-hh / HR) * ds, hm = exp(-hh / HM) * ds;
		odR += hr; odM += hm;
		float tl = kula(p, s, RA).y;
		float cz = kula(p, s, RZ).x;
		if (cz > 0.0 && cz < 1e8) continue;   // cień Ziemi
		float lR = 0.0, lM = 0.0, l0 = 0.0;
		for (int j = 0; j < 4; j++) {
			float v1 = float(j + 1) / 4.0;
			float l1 = tl * v1 * v1;
			vec3 q = p + s * ((l0 + l1) * 0.5);
			float hq = max(length(q) - RZ, 0.0);
			lR += exp(-hq / HR) * (l1 - l0); lM += exp(-hq / HM) * (l1 - l0);
			l0 = l1;
		}
		vec3 tau = (BR + BO) * (odR + lR) + mie * 1.1 * (odM + lM);
		vec3 a = exp(-tau);
		sR += a * hr; sM += a * hm;
	}
	przep = exp(-((BR + BO) * odR + mie * 1.1 * odM));
	vec3 kol = sila * (sR * BR * pR + sM * mie * pM);
	if (grunt) kol += dol * przep;
	return kol;
}

float hash3(vec3 p) {
	p = fract(p * 0.3183099 + 0.1);
	p *= 17.0;
	return fract(p.x * p.y * p.z * (p.x + p.y + p.z));
}

vec3 tlo(vec3 d) {
	vec3 przep;
	vec3 s = normalize(slonce_kier);
	vec3 kol = atmosfera(d, s, max(wys, 2.0), przep);
	float t = pow(clamp(d.y, 0.0, 1.0), 0.45);
	kol += mix(noc_horyzont, noc_zenit, t) * (d.y < 0.0 ? 0.5 : 1.0);
	// zachmurzenie: szare, płaskie niebo (burza: ciemnoszaro)
	float lum = dot(kol, vec3(0.3, 0.55, 0.15));
	kol = mix(kol, vec3(lum) * vec3(0.92, 0.95, 1.0) * (0.85 - 0.3 * zachm * zachm), zachm);
	return kol;
}

void sky() {
	vec3 d = EYEDIR;
	if (AT_QUARTER_RES_PASS) {
		COLOR = tlo(d);
		ALPHA = 1.0;
	} else {
		vec3 kol = AT_CUBEMAP_PASS ? tlo(d) : QUARTER_RES_COLOR.rgb;
		// pod pełną pokrywą światła jest mniej, tak samo jak w kolorze mgły (Swiat: ciemno) — inaczej w burzy między chmurami
		// a morzem świecił jasny pas; mapa odbić (oświetlenie sceny) zostaje bez zmian
		if (!AT_CUBEMAP_PASS) kol = mix(kol * (1.0 - 0.75 * zachm * zachm * zachm), mgla, zachm * (1.0 - smoothstep(0.03, 0.15, d.y)));
		float h = d.y;
		float cos_s = dot(d, normalize(slonce_kier));
		if (!AT_CUBEMAP_PASS) {
			// tarcza słońca (kolor już przepuszczony przez atmosferę — o zachodzie pomarańczowa)
			float tarcza = smoothstep(0.99985, 0.99993, cos_s);
			kol += slonce_kol * (tarcza * 40.0 * slonce_sila * (1.0 - zachm * 0.9));
			// gwiazdy: stała siatka kierunków, różna jasność
			if (gwiazdy > 0.001 && h > 0.0) {
				vec3 c = floor(d * 300.0);
				float r = hash3(c);
				if (r > 0.9965) {
					vec3 srodek = (c + 0.5) / 300.0;
					float b = smoothstep(0.0028, 0.0, length(d - normalize(srodek)));
					float mig = 0.6 + 0.4 * fract(r * 7919.0);
					kol += vec3(0.85, 0.9, 1.0) * b * (r - 0.9965) * 900.0 * gwiazdy * mig * smoothstep(0.0, 0.15, h) * (1.0 - zachm);
				}
			}
			// księżyc: tarcza z fazą (cień od strony przeciwnej do słońca)
			vec3 mk = normalize(ksiezyc_kier);
			float cm = dot(d, mk);
			if (ksiezyc_sila > 0.0 && cm > 0.9995) {
				vec3 os_x = normalize(cross(mk, vec3(0.0, 1.0, 0.0)) + vec3(1e-4));
				vec3 os_y = cross(os_x, mk);
				vec2 q = vec2(dot(d, os_x), dot(d, os_y)) / 0.0105;
				float r2 = dot(q, q);
				if (r2 < 1.0) {
					float z = sqrt(1.0 - r2);
					vec3 n = vec3(q, z);
					float kat = faza * 6.2831853;
					vec3 sw = vec3(sin(kat), 0.0, -cos(kat));
					float o = smoothstep(-0.05, 0.1, dot(n, sw));
					kol = mix(kol, vec3(0.9, 0.92, 0.95) * (0.04 + 1.6 * o), ksiezyc_sila * (1.0 - zachm * 0.85));
				}
			}
			kol += vec3(0.8, 0.85, 1.0) * ksiezyc_sila * 0.06 * exp((cm - 1.0) * 60.0) * (1.0 - zachm);
		}
		// jasne halo tuż przy tarczy (oślepienie) — też w mapie odbić, słabsze pod chmurami
		kol += slonce_kol * slonce_sila * pow(max(cos_s, 0.0), 900.0) * 0.8 * (1.0 - zachm * 0.7);
		COLOR = kol;
	}
}
