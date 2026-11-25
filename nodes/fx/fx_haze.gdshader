// Falowanie gorącego powietrza (nad ogniem, za wydechem turbosprężarki):
// billboard cząstki przesuwa obraz ekranu wg przewijanego szumu.
// Siła z COLOR.a cząstki (zanik w czasie życia), kształt: miękkie koło.
shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;

uniform sampler2D noise : repeat_enable, filter_linear;
uniform sampler2D screen_tex : hint_screen_texture, filter_linear_mipmap, repeat_disable;
uniform float strength = 0.012;

void vertex() {
	mat4 mw = mat4(normalize(INV_VIEW_MATRIX[0]), normalize(INV_VIEW_MATRIX[1]), normalize(INV_VIEW_MATRIX[2]), MODEL_MATRIX[3]);
	float sc = length(MODEL_MATRIX[0].xyz);
	MODELVIEW_MATRIX = VIEW_MATRIX * mw * mat4(vec4(sc, 0.0, 0.0, 0.0), vec4(0.0, sc, 0.0, 0.0), vec4(0.0, 0.0, sc, 0.0), vec4(0.0, 0.0, 0.0, 1.0));
	MODELVIEW_NORMAL_MATRIX = mat3(MODELVIEW_MATRIX);
}

void fragment() {
	vec2 c = UV * 2.0 - 1.0;
	float mask = clamp(1.0 - dot(c, c), 0.0, 1.0);
	mask *= mask;
	vec2 n = texture(noise, UV * 0.7 + vec2(0.0, TIME * 0.9)).rg - 0.5;
	n += (texture(noise, UV * 1.6 - vec2(TIME * 0.3, TIME * 1.4)).rg - 0.5) * 0.5;
	float k = strength * mask * COLOR.a;
	ALBEDO = texture(screen_tex, SCREEN_UV + n * k).rgb;
	ALPHA = clamp(mask * COLOR.a * 4.0, 0.0, 1.0);
}
