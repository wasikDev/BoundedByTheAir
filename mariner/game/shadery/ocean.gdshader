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
	vec2 det = (n1.xy + n2.xy * 0.6) * sila_szumu * bliz;
	n = normalize(n + vec3(det.x, 0.0, det.y));
	NORMAL = normalize((VIEW_MATRIX * vec4(n, 0.0)).xyz);

	// kolor: głęboki błękit + rozproszenie w grzbietach fal (widoczne pod światło)
	float grzbiet = clamp(wys * 1.2 + 0.4, 0.0, 1.0) * bliz;
	float duze = texture(szum, p * 0.0011).z;   // duże plamy (wiatr, prądy) — łamią powtarzalność z wysoka
	vec3 kol = mix(kolor_glebi, kolor_rozproszenia, grzbiet * 0.40 + (duze - 0.5) * 0.10);
	// piana tam, gdzie fala się "zagina" (jakobian < próg)
	float piana = smoothstep(0.80, 0.55, jakobian) * bliz;
	float wzor = texture(szum, p * 0.21 + czas * 0.02).z;
	piana *= smoothstep(0.35, 0.75, wzor);
	ALBEDO = mix(kol, kolor_piany, piana);
	ROUGHNESS = mix(0.04, 0.22, smoothstep(300.0, 15000.0, odl)) + piana * 0.6;
	METALLIC = 0.0;
	SPECULAR = 0.5;
}
