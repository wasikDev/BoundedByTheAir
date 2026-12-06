// Cumulusy pasatowe: warstwa na wysokości podstawy chmur (ok. 600 m), jedna płaszczyzna podążająca za kamerą.
shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, blend_mix, fog_disabled;

uniform sampler2D szum : filter_linear_mipmap, repeat_enable;
uniform vec2 przesuniecie = vec2(0.0);
uniform float czas = 0.0;
uniform vec2 wiatr = vec2(-5.0, 2.0);
uniform float pokrycie = 0.58;
uniform vec3 kolor_slonca : source_color = vec3(1.0, 0.98, 0.94);
uniform vec3 kolor_cienia : source_color = vec3(0.62, 0.68, 0.78);
uniform vec3 kolor_mgly : source_color = vec3(0.70, 0.80, 0.92);
uniform float zasieg = 38000.0;

varying vec3 w_sw;

void vertex() {
	w_sw = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	vec2 p_sw = w_sw.xz + przesuniecie;
	float odl = length(w_sw - CAMERA_POSITION_WORLD);
	vec2 p = p_sw - wiatr * czas;
	float g = texture(szum, p * 0.00018).r * 0.6 + texture(szum, p * 0.0007).r * 0.3 + texture(szum, p * 0.0025).r * 0.1;
	float a = smoothstep(pokrycie, pokrycie + 0.16, g);
	float gest = smoothstep(pokrycie, pokrycie + 0.35, g);
	vec3 kol = mix(kolor_cienia, kolor_slonca, clamp(gest * 1.3 - 0.1, 0.0, 1.0));
	float mgla = smoothstep(zasieg * 0.25, zasieg, odl);
	ALBEDO = mix(kol, kolor_mgly, mgla);
	ALPHA = a * 0.92 * (1.0 - smoothstep(zasieg * 0.7, zasieg, odl));
}
