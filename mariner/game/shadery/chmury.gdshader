// Chmury z pola pogody (Sim/Pogoda.cs → tekstura „pole”): te same miejsca, w których fizyka liczy chmurę, deszcz
// i prądy. Dwie płaszczyzny podążające za kamerą: podstawa (widok od dołu, ciemniejsza, nad deszczem prawie grafitowa)
// i wierzchołki (widok z góry, oświetlone). Drobny szum tylko łamie brzegi, nie zmienia, gdzie jest chmura.
shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, blend_mix, fog_disabled;

uniform sampler2D pole : filter_linear, repeat_enable;     // percentyl 0..1 (R)
uniform sampler2D szum : filter_linear_mipmap, repeat_enable;
uniform float okres = 32000.0;
uniform vec2 przesuniecie = vec2(0.0);
uniform float czas = 0.0;
uniform vec2 dryf = vec2(-5.0, 2.0);
uniform float prog = 0.76;          // 1 − pokrycie
uniform float skala = 0.15;         // pokrycie · 0,6
uniform float prog_deszczu = 2.0;   // 1 − udział deszczu (≥ 1 = bez deszczu)
uniform bool gora = false;
uniform vec3 kolor_slonca : source_color = vec3(1.0, 0.98, 0.94);
uniform vec3 kolor_cienia : source_color = vec3(0.62, 0.68, 0.78);
uniform vec3 kolor_mgly : source_color = vec3(0.70, 0.80, 0.92);
uniform float zasieg = 38000.0;
uniform float zachm = 0.0;        // 0..1: pod pełną pokrywą spody chmur ciemne i jednolite

varying vec3 w_sw;

void vertex() {
	w_sw = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	vec2 p = w_sw.xz + przesuniecie - dryf * czas;
	float odl = length(w_sw - CAMERA_POSITION_WORLD);
	float v = texture(pole, p / okres).r;
	float det = texture(szum, p * 0.0016).r * 0.65 + texture(szum, p * 0.0052).r * 0.35;
	float bliz = 1.0 - smoothstep(4000.0, 20000.0, odl);
	v += (det - 0.5) * mix(0.03, 0.07, bliz);
	float g = clamp((v - prog) / max(skala, 0.03), 0.0, 1.0);
	float a = smoothstep(0.0, 0.22, g);
	float d = clamp((v - prog_deszczu) / 0.12, 0.0, 1.0);
	vec3 kol;
	// z góry (kamera nad płaszczyzną) — oświetlone wierzchołki; z dołu — spód, także gdy lecimy między podstawą a wierzchołkami
	if (CAMERA_POSITION_WORLD.y > w_sw.y) {
		kol = mix(kolor_cienia, kolor_slonca, clamp(0.55 + g * 0.6 + (det - 0.5) * 0.5, 0.0, 1.0));
		// pod pełną pokrywą (lecimy nad niską warstwą, nad nami kolejna) wierzch jest szary, nie słoneczny
		kol = mix(kol, kolor_cienia * vec3(0.8, 0.82, 0.88), zachm * 0.85);
	} else {
		// od dołu: brzegi jaśniejsze (prześwit), środek ciemniejszy, nad deszczem ciemnoszary
		kol = mix(kolor_slonca * 0.95 * (1.0 - 0.75 * zachm), kolor_cienia, clamp(g * 1.3 + zachm * 0.5, 0.0, 1.0));
		kol *= 1.0 - 0.45 * d;
	}
	float mgla = smoothstep(zasieg * 0.25, zasieg, odl);
	ALBEDO = mix(kol, kolor_mgly, mgla);
	ALPHA = a * (1.0 - smoothstep(zasieg * 0.7, zasieg, odl));
}
