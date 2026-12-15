// Lakier kokpitu (panel v2.0): równy lakier z drobnym ziarnem, przetarcia do gołego aluminium TYLKO na
// krawędziach wypukłych (maska wypalona w Blenderze, kanał R, drugie UV) i brud we wnękach (kanał G = AO).
// Szum liczony w układzie modelu (metry), więc nie zależy od UV z modelu GPT.
shader_type spatial;
render_mode blend_mix, cull_back, diffuse_burley, specular_schlick_ggx;

uniform vec4 kolor : source_color = vec4(0.045, 0.047, 0.046, 1.0);
uniform float metal : hint_range(0.0, 1.0) = 0.0;
uniform float szorstkosc : hint_range(0.0, 1.0) = 0.6;
uniform sampler2D maska : hint_default_black, filter_linear_mipmap, repeat_disable;
uniform bool z_maska = true;
uniform float prog_przetarc : hint_range(0.0, 1.0) = 0.55;   // wyżej = mniej przetarć
uniform vec4 goly_metal : source_color = vec4(0.56, 0.57, 0.58, 1.0);
uniform float brud : hint_range(0.0, 1.0) = 0.45;
uniform float ziarno : hint_range(0.0, 0.2) = 0.05;

varying vec3 lp;

void vertex() {
	lp = VERTEX;
}

float hash(vec3 p) {
	p = fract(p * 0.3183099 + 0.1);
	p *= 17.0;
	return fract(p.x * p.y * p.z * (p.x + p.y + p.z));
}

float szum(vec3 x) {
	vec3 i = floor(x);
	vec3 f = fract(x);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(mix(hash(i), hash(i + vec3(1, 0, 0)), f.x), mix(hash(i + vec3(0, 1, 0)), hash(i + vec3(1, 1, 0)), f.x), f.y),
		mix(mix(hash(i + vec3(0, 0, 1)), hash(i + vec3(1, 0, 1)), f.x), mix(hash(i + vec3(0, 1, 1)), hash(i + vec3(1, 1, 1)), f.x), f.y), f.z);
}

void fragment() {
	float n_drobny = szum(lp * 140.0);   // ~7 mm: poszarpany brzeg przetarcia
	float n_sredni = szum(lp * 45.0);    // ~2 cm: delikatna nierówność lakieru (bez dużych plam)
	vec2 m = z_maska ? texture(maska, UV2).rg : vec2(0.0, 1.0);
	float krawedz = m.r;
	float ao = m.g;
	float w = smoothstep(prog_przetarc, prog_przetarc + 0.15, krawedz * (0.45 + 0.75 * n_drobny));
	vec3 lak = kolor.rgb * (1.0 + ziarno * (n_sredni - 0.5) * 2.0 + 0.5 * ziarno * (n_drobny - 0.5));
	lak *= mix(1.0, 0.72, (1.0 - ao) * brud);
	// pas „wyślizganego” lakieru tuż przy przetarciu: ciemniejszy i gładszy
	float okolica = smoothstep(prog_przetarc - 0.25, prog_przetarc, krawedz * (0.45 + 0.75 * n_drobny)) * (1.0 - w);
	ALBEDO = mix(lak, goly_metal.rgb, w);
	METALLIC = mix(metal, 1.0, w);
	ROUGHNESS = clamp(mix(szorstkosc + 0.06 * (n_sredni - 0.5) + 0.12 * (1.0 - ao) - 0.18 * okolica, 0.30, w), 0.05, 1.0);
	AO = ao;
	AO_LIGHT_AFFECT = 0.25;
}
