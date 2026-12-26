// Kurtyny deszczu widziane z daleka (Gra/SwiatPogoda.cs): pierścień wokół kamery od wody do podstawy chmur.
// W każdym punkcie pierścienia deszcz z tego samego pola co chmury i fizyka (Sim/Pogoda.cs) — pod chmurą deszczową
// szara, pionowo prążkowana ściana opadu, gęstsza przy wodzie, rozmyta pod podstawą. Mgła sceny ją dalej przygasza.
shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, blend_mix, shadows_disabled, fog_disabled;   // mgłę liczy sam: przed frontem jest ciemniejsza (front.gdshaderinc)

uniform sampler2D pole : filter_linear, repeat_enable;
uniform float okres = 32000.0;
uniform vec2 dryf = vec2(0.0);
uniform vec2 przesuniecie = vec2(0.0);
uniform float czas = 0.0;
#include "res://shadery/front.gdshaderinc"
uniform vec3 kolor_mgly : source_color = vec3(0.70, 0.80, 0.92);
uniform float gestosc_mgly = 0.000045;
uniform vec3 kolor : source_color = vec3(0.4, 0.42, 0.45);
uniform vec2 podstawa_ab = vec2(400.0);
uniform vec2 jas_dolu = vec2(1.0);   // za frontem ciemniej niż przy kamerze
uniform float wys0 = 0.0;          // wysokość poziomu morza w układzie sceny (pływający początek)

varying vec3 w_sw;

void vertex() {
	w_sw = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	vec2 p = w_sw.xz + przesuniecie - dryf * czas;
	float v = texture(pole, p / okres).r;
	float m = udzial_frontu(w_sw.xz + przesuniecie);
	float d = clamp((v - mix(prog_deszczu_ab.x, prog_deszczu_ab.y, m)) / 0.05, 0.0, 1.0);
	if (d <= 0.001) discard;
	float h = clamp((w_sw.y - wys0) / mix(podstawa_ab.x, podstawa_ab.y, m), 0.0, 1.0);
	// prążki: pionowe pasma w kierunku obwodu, powoli opadające
	float kat = atan(w_sw.x - CAMERA_POSITION_WORLD.x, w_sw.z - CAMERA_POSITION_WORLD.z);
	// miękkie, szerokie pasma (gęste prążki dawały zygzak przez aliasing)
	float smuga = 0.88 + 0.12 * sin(kat * 60.0 + sin(kat * 37.0) * 3.0 + czas * 0.05);
	float a = d * (0.6 - 0.3 * h) * smoothstep(1.0, 0.75, h) * smoothstep(0.0, 0.35, h + 0.03) * smuga;
	float odl = distance(w_sw, CAMERA_POSITION_WORLD);
	ALBEDO = mix(kolor * mix(jas_dolu.x, jas_dolu.y, ciemno_frontu(m)), kolor_mgly * mgla_frontu(ciemno_frontu(m), odl), 1.0 - exp(-odl * gestosc_mgly));
	ALPHA = clamp(a, 0.0, 0.6);
}
