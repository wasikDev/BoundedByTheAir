// Błysk (wylot lufy, wybuch pocisku przeciwlotniczego, eksplozja):
// samoświecący kwadrat z teksturą kształtu, jasność HDR i zanik.
shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, shadows_disabled;

uniform sampler2D shape : source_color, filter_linear_mipmap, repeat_disable;
uniform vec4 color : source_color = vec4(1.0, 0.7, 0.35, 1.0);
uniform float energy = 8.0;
uniform float alpha = 1.0;
// 1 = kwadrat zawsze zwrócony do kamery.
uniform float billboard = 0.0;

void vertex() {
	if (billboard > 0.5) {
		MODELVIEW_MATRIX = VIEW_MATRIX * mat4(INV_VIEW_MATRIX[0], INV_VIEW_MATRIX[1], INV_VIEW_MATRIX[2], MODEL_MATRIX[3]);
		MODELVIEW_MATRIX = MODELVIEW_MATRIX * mat4(vec4(length(MODEL_MATRIX[0].xyz), 0.0, 0.0, 0.0), vec4(0.0, length(MODEL_MATRIX[1].xyz), 0.0, 0.0), vec4(0.0, 0.0, length(MODEL_MATRIX[2].xyz), 0.0), vec4(0.0, 0.0, 0.0, 1.0));
	}
}

void fragment() {
	float a = texture(shape, UV).a * alpha;
	ALBEDO = color.rgb * energy * a;
	ALPHA = clamp(a, 0.0, 1.0);
}
