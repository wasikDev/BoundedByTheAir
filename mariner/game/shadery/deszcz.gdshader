// Krople deszczu wokół kamery (CPUParticles3D, SwiatPogoda.cs). Jak ocean: nie rysują się w środku łodzi
// (ta sama maska kadłuba), więc z kabiny deszcz widać tylko za szybami i w otwartych lukach.
shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, blend_mix, shadows_disabled;

uniform vec3 kolor : source_color = vec3(0.7, 0.75, 0.8);
uniform float alfa = 0.3;
uniform bool kadlub_jest = false;
uniform mat4 kadlub_odwr = mat4(1.0);
uniform sampler2D kadlub_w : filter_linear, repeat_disable;
uniform vec4 kadlub_zakres = vec4(0.0, 1.0, 0.0, 1.0);
uniform vec2 kadlub_rozm = vec2(1.0);

void fragment() {
	if (kadlub_jest) {
		vec3 sw = (INV_VIEW_MATRIX * vec4(VERTEX, 1.0)).xyz;
		vec3 m = (kadlub_odwr * vec4(sw, 1.0)).xyz;
		vec2 t = (m.zy - kadlub_zakres.xz) / (kadlub_zakres.yw - kadlub_zakres.xz);
		if (all(greaterThanEqual(t, vec2(0.0))) && all(lessThanEqual(t, vec2(1.0)))) {
			vec2 uv = (t * (kadlub_rozm - 1.0) + 0.5) / kadlub_rozm;
			float w = texture(kadlub_w, uv).g;
			if (w > 0.05 && abs(m.x) < w + 0.08) discard;
		}
	}
	ALBEDO = kolor;
	ALPHA = alfa * COLOR.a;
}
