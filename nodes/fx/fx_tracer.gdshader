// Smuga pocisku smugowego (MultiMesh w TracerPool): kwadrat rozciągnięty
// wzdłuż prędkości (INSTANCE_CUSTOM.xyz = kierunek, .w = długość smugi),
// obrócony do kamery wokół tej osi. Minimalna szerokość rośnie z
// odległością, żeby daleki smugacz miał co najmniej ~1.5 piksela.
shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, shadows_disabled, skip_vertex_transform, fog_disabled;

uniform vec4 core_color : source_color = vec4(1.0, 0.9, 0.75, 1.0);
uniform vec4 glow_color : source_color = vec4(1.0, 0.25, 0.08, 1.0);
uniform float energy = 9.0;
uniform float width = 0.07;
uniform float pixel_angle = 0.0032;

varying vec2 v_uv;

void vertex() {
	vec3 center = (MODEL_MATRIX * vec4(0.0, 0.0, 0.0, 1.0)).xyz;
	vec3 axis = INSTANCE_CUSTOM.xyz * INSTANCE_CUSTOM.w;
	vec3 cam = INV_VIEW_MATRIX[3].xyz;
	vec3 to_cam = cam - center;
	float dist = length(to_cam);
	vec3 side = cross(axis, to_cam);
	float sl = length(side);
	side = sl > 1e-5 ? side / sl : vec3(0.0, 1.0, 0.0);
	float w = max(width, dist * pixel_angle);
	// y = 0.5: głowica (pozycja pocisku), y = -0.5: koniec smugi.
	vec3 wp = center - axis * (0.5 - VERTEX.y) + side * VERTEX.x * w * 2.0;
	VERTEX = (VIEW_MATRIX * vec4(wp, 1.0)).xyz;
	v_uv = UV;
}

void fragment() {
	float across = abs(v_uv.x - 0.5) * 2.0;
	float along = 1.0 - v_uv.y;  // 1 przy głowicy (UV.y = 0 u góry kwadratu)
	float core = exp(-across * across * 18.0);
	float glow = exp(-across * across * 3.0);
	float tail = pow(clamp(along, 0.0, 1.0), 1.5);
	vec3 c = (core_color.rgb * core + glow_color.rgb * glow * 0.6) * energy * tail;
	ALBEDO = c * COLOR.rgb;
	ALPHA = clamp(glow * tail * COLOR.a, 0.0, 1.0);
}
