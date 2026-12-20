// Ocean Pacyfiku: fale Gerstnera (te same co w fizyce: src/Sim/Srodowisko.cs), normalne liczone na piksel,
// drobna faktura z tekstury szumu, piana na grzbietach, odbicie nieba przez PBR Godota.
shader_type spatial;
render_mode cull_back, depth_draw_opaque, specular_schlick_ggx;

const int MAX_FAL = 16;
uniform vec4 fale_a[MAX_FAL];   // kier.x, kier.z, k, amplituda
uniform vec4 fale_b[MAX_FAL];   // omega, faza, przesunięcie poziome (S*A), 0
uniform int liczba_fal = 16;
uniform float czas = 0.0;
uniform vec2 przesuniecie = vec2(0.0);  // początek układu świata (pływający początek)
uniform vec3 kolor_glebi : source_color = vec3(0.018, 0.13, 0.25);
uniform vec3 kolor_rozproszenia : source_color = vec3(0.03, 0.42, 0.46);
uniform vec3 kolor_piany : source_color = vec3(0.92, 0.95, 0.96);
uniform sampler2D szum : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform float skala_szumu = 0.035;
uniform float sila_szumu = 0.55;
// maska kadłuba: woda nie jest rysowana w środku łodzi (świat -> układ modelu: X prawo, Y wysokość, Z stacja od nosa)
uniform bool kadlub_jest = false;
uniform mat4 kadlub_odwr = mat4(1.0);
uniform sampler2D kadlub_w : filter_linear, repeat_disable;   // R: półszerokość wnętrza [s, h]; G: to samo poszerzone o sąsiednie oczka
uniform bool kadlub_od_srodka = false;   // kamera w kadłubie: maska poszerzona (siatka 20 cm nie łapie obłych załamań dna)
uniform vec4 kadlub_zakres = vec4(0.0, 1.0, 0.0, 1.0);          // s0, s1, h0, h1 (środki skrajnych tekseli)
uniform vec2 kadlub_rozm = vec2(1.0);                            // liczba tekseli s, h
// cienie chmur (Sim/Pogoda.cs): pole chmur przesunięte wzdłuż promienia słońca do wysokości podstawy
uniform sampler2D pole_chmur : filter_linear, repeat_enable;
uniform float chmury_okres = 32000.0;
uniform vec2 chmury_dryf = vec2(0.0);
uniform float chmury_prog = 2.0;      // ≥ 1 = bez cieni
uniform float chmury_skala = 0.15;
uniform vec2 cien_przes = vec2(0.0);  // (kier. słońca xz / y) · wysokość podstawy
uniform float cien_sila = 0.0;        // 0 w nocy
uniform float wzburzenie = 0.0;
uniform float zachm = 0.0;           // pełna pokrywa: odbicie słońca i jasnego horyzontu przygaszone       // 0 pasat 12 kt … 1 przy 28 kt: więcej piany i zmarszczek, ciemniejsza woda

varying vec2 p_sw;
varying float wys;
varying float odl;

void vertex() {
	vec3 w = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	vec2 p = w.xz + przesuniecie;
	odl = length(w.xz - CAMERA_POSITION_WORLD.xz);
	vec3 d = vec3(0.0);
	for (int i = 0; i < liczba_fal; i++) {
		vec4 a = fale_a[i]; vec4 b = fale_b[i];
		// krótkie fale wygaszane z odległością (brak aliasingu na rzadkiej siatce)
		float zanik = 1.0 - smoothstep(40.0 / a.z, 160.0 / a.z, odl);
		float th = a.z * dot(a.xy, p) - b.x * czas + b.y;
		d.x += b.z * a.x * cos(th) * zanik;
		d.z += b.z * a.y * cos(th) * zanik;
		d.y += a.w * sin(th) * zanik;
	}
	VERTEX += d;
	p_sw = p;
	wys = d.y;
}

void fragment() {
	if (kadlub_jest) {
		vec3 sw = (INV_VIEW_MATRIX * vec4(VERTEX, 1.0)).xyz;
		vec3 m = (kadlub_odwr * vec4(sw, 1.0)).xyz;
		vec2 t = (m.zy - kadlub_zakres.xz) / (kadlub_zakres.yw - kadlub_zakres.xz);
		if (all(greaterThanEqual(t, vec2(0.0))) && all(lessThanEqual(t, vec2(1.0)))) {
			vec2 uv = (t * (kadlub_rozm - 1.0) + 0.5) / kadlub_rozm;
			vec2 ww = texture(kadlub_w, uv).rg;
			float w = kadlub_od_srodka ? ww.g : ww.r;
			if (w > 0.05 && abs(m.x) < w + (kadlub_od_srodka ? 0.06 : 0.015)) discard;   // poszycie ~1–2 cm za wnętrzem; od środka zapas na obłość burt
		}
	}
	vec2 p = p_sw;
	float dx = 0.0, dz = 0.0, jakobian = 1.0;
	for (int i = 0; i < liczba_fal; i++) {
		vec4 a = fale_a[i]; vec4 b = fale_b[i];
		float zanik = 1.0 - smoothstep(60.0 / a.z, 260.0 / a.z, odl);
		float th = a.z * dot(a.xy, p) - b.x * czas + b.y;
		float c = cos(th) * a.w * a.z * zanik;
		dx += a.x * c;
		dz += a.y * c;
		jakobian -= b.z * a.z * sin(th) * zanik;
	}
	vec3 n = normalize(vec3(-dx, 1.0, -dz));
	// drobna faktura: dwie przesuwane warstwy szumu
	float bliz = 1.0 - smoothstep(200.0, 4000.0, odl);
	vec2 uv1 = p * skala_szumu + vec2(czas * 0.011, czas * 0.007);
	vec2 uv2 = p * skala_szumu * 2.7 + vec2(-czas * 0.017, czas * 0.013);
	vec3 n1 = texture(szum, uv1).xyz * 2.0 - 1.0;
	vec3 n2 = texture(szum, uv2).xyz * 2.0 - 1.0;
	vec2 det = (n1.xy + n2.xy * 0.6) * sila_szumu * (1.0 + 0.9 * wzburzenie) * bliz;
	n = normalize(n + vec3(det.x, 0.0, det.y));
	NORMAL = normalize((VIEW_MATRIX * vec4(n, 0.0)).xyz);

	// kolor: głęboki błękit + rozproszenie w grzbietach fal (widoczne pod światło)
	float grzbiet = clamp(wys * 1.2 + 0.4, 0.0, 1.0) * bliz;
	float duze = texture(szum, p * 0.0011).z;   // duże plamy (wiatr, prądy) — łamią powtarzalność z wysoka
	vec3 kol = mix(kolor_glebi, kolor_rozproszenia, grzbiet * 0.40 + (duze - 0.5) * 0.10);
	// piana tam, gdzie fala się "zagina" (jakobian < próg)
	float piana = smoothstep(0.80 + 0.22 * wzburzenie, 0.55, jakobian) * mix(bliz, 1.0, 0.6 * wzburzenie);
	float wzor = texture(szum, p * 0.21 + czas * 0.02).z;
	piana *= smoothstep(0.35 - 0.2 * wzburzenie, 0.75 - 0.15 * wzburzenie, wzor);
	kol *= 1.0 - 0.35 * wzburzenie;   // pod burzą morze ciemne, szarozielone
	kol = mix(kol, vec3(0.05, 0.09, 0.10), 0.4 * wzburzenie);
	ALBEDO = mix(kol, kolor_piany, piana);
	float cien = 0.0;
	if (cien_sila > 0.0 && chmury_prog < 1.0) {
		float v = texture(pole_chmur, (p + cien_przes - chmury_dryf * czas) / chmury_okres).r;
		cien = smoothstep(0.0, 0.3, clamp((v - chmury_prog) / max(chmury_skala, 0.03), 0.0, 1.0)) * cien_sila;
	}
	ALBEDO *= 1.0 - 0.55 * cien;
	ROUGHNESS = mix(0.04, 0.22, smoothstep(300.0, 15000.0, odl)) + piana * 0.6 + 0.15 * wzburzenie;
	METALLIC = 0.0;
	SPECULAR = 0.5 * (1.0 - 0.85 * cien) * (1.0 - 0.75 * zachm);   // w cieniu chmury słońce nie odbija się w wodzie
}
