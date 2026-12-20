// Niebo nad Pacyfikiem o każdej porze: gradient zenit–horyzont (kolory liczy Swiat.cs z wysokości słońca i pogody),
// łuna wokół słońca przy wschodzie i zachodzie, tarcza słońca, księżyc z fazą, gwiazdy w nocy, szarzenie przy zachmurzeniu.
// Parametry zmieniają się rzadko (co ~2 s czasu gry), więc mapa odbić nieba nie jest przeliczana co klatkę.
shader_type sky;

uniform vec3 zenit : source_color = vec3(0.10, 0.30, 0.68);
uniform vec3 horyzont : source_color = vec3(0.62, 0.75, 0.88);
uniform vec3 dol : source_color = vec3(0.02, 0.08, 0.14);
uniform vec3 luna : source_color = vec3(1.0, 0.55, 0.30);   // kolor łuny przy słońcu nisko
uniform float luna_sila = 0.0;
uniform vec3 slonce_kier = vec3(0.0, 0.7, -0.7);             // ku słońcu
uniform vec3 slonce_kol : source_color = vec3(1.0, 0.97, 0.92);
uniform float slonce_sila = 1.0;                             // 0 = za chmurami / pod horyzontem
uniform vec3 ksiezyc_kier = vec3(0.0, 0.5, 0.86);
uniform float ksiezyc_sila = 0.0;
uniform float faza = 0.62;
uniform float gwiazdy = 0.0;
uniform float zachm = 0.0;                                   // 0..1 szarość pokrywy

float hash3(vec3 p) {
	p = fract(p * 0.3183099 + 0.1);
	p *= 17.0;
	return fract(p.x * p.y * p.z * (p.x + p.y + p.z));
}

void sky() {
	vec3 d = EYEDIR;
	float h = d.y;
	float t = pow(clamp(h, 0.0, 1.0), 0.45);
	vec3 kol = mix(horyzont, zenit, t);
	// łuna: przy horyzoncie od strony słońca (zachód/wschód), także chwilę po zachodzie
	vec2 dh = normalize(d.xz + vec2(1e-5));
	vec2 sh = normalize(slonce_kier.xz + vec2(1e-5));
	float ku = max(dot(dh, sh), 0.0);
	float pas = exp(-max(h, 0.0) * 7.0);
	kol += luna * luna_sila * pas * (0.25 + 0.75 * pow(ku, 3.0));
	// pod horyzontem: ciemny ocean w oddali (zakrywa go i tak woda)
	kol = h < 0.0 ? mix(horyzont * 0.85, dol, clamp(-h * 6.0, 0.0, 1.0)) : kol;
	// zachmurzenie: szare, płaskie niebo
	float lum = dot(kol, vec3(0.3, 0.55, 0.15));
	kol = mix(kol, vec3(lum) * vec3(0.92, 0.95, 1.0) * (0.85 - 0.3 * zachm * zachm), zachm);   // burza: ciemnoszaro
	float cos_s = dot(d, normalize(slonce_kier));
	if (!AT_CUBEMAP_PASS) {
		// tarcza słońca i halo (halo zostaje też przy chmurach, słabsze)
		float tarcza = smoothstep(0.99985, 0.99993, cos_s);
		kol += slonce_kol * (tarcza * 40.0 * slonce_sila * (1.0 - zachm * 0.9));
		// gwiazdy: stała siatka kierunków, różna jasność
		if (gwiazdy > 0.001 && h > 0.0) {
			vec3 c = floor(d * 300.0);
			float r = hash3(c);
			if (r > 0.9965) {
				vec3 srodek = (c + 0.5) / 300.0;
				float b = smoothstep(0.0028, 0.0, length(d - normalize(srodek)));
				float mig = 0.6 + 0.4 * fract(r * 7919.0);   // bez TIME: mapa odbić nie liczy się co klatkę
				kol += vec3(0.85, 0.9, 1.0) * b * (r - 0.9965) * 900.0 * gwiazdy * mig * smoothstep(0.0, 0.15, h) * (1.0 - zachm);
			}
		}
		// księżyc: tarcza z fazą (cień od strony przeciwnej do słońca)
		vec3 mk = normalize(ksiezyc_kier);
		float cm = dot(d, mk);
		if (ksiezyc_sila > 0.0 && cm > 0.9995) {
			vec3 os_x = normalize(cross(mk, vec3(0.0, 1.0, 0.0)) + vec3(1e-4));
			vec3 os_y = cross(os_x, mk);
			vec2 q = vec2(dot(d, os_x), dot(d, os_y)) / 0.0105;   // promień ~0,6°… powiększony dla czytelności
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
	// halo słoneczne (rozproszenie Mie) — też w mapie odbić
	kol += slonce_kol * slonce_sila * (pow(max(cos_s, 0.0), 300.0) * 0.6 + pow(max(cos_s, 0.0), 12.0) * 0.12) * (1.0 - zachm * 0.7);
	COLOR = kol;
}
