// Snop światła słonecznego przez dziurę w poszyciu (nodes/damage/damage_view.gd):
// addytywny, bez cieniowania; słabnie z odległością od otworu (UV.y) i na
// brzegach stożka (kąt patrzenia), drobinki kurzu migoczą.
shader_type spatial;
render_mode blend_add, unshaded, cull_disabled, depth_draw_never, shadows_disabled;

uniform float strength = 1.0;
uniform vec3 tint : source_color = vec3(1.0, 0.95, 0.82);

void fragment() {
	float along = clamp(UV.y, 0.0, 1.0);
	float fade = (1.0 - along) * (1.0 - along);
	float edge = pow(abs(dot(normalize(NORMAL), normalize(VIEW))), 1.5);
	float dust = 0.85 + 0.15 * sin(TIME * 1.3 + UV.y * 40.0 + UV.x * 25.0);
	ALBEDO = tint * strength * fade * edge * dust * 0.22;
}
