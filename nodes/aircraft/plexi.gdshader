// Przeszklenia płatowca R101 (nos, wiatrochron, okna kabiny): pleksi prawie
// przezroczyste na wprost (z kabiny i nosa nie zasłania widoku mlecznym
// welonem), coraz gęstsze i bardziej lustrzane pod kątem (Fresnel), żeby
// kopuła nosa i szyby kabiny były z zewnątrz widoczną bryłą, jak na
// renderach autora, a nie „ucięta rura”. Barwa szkła z materiału autora.
shader_type spatial;
render_mode blend_mix, cull_disabled, depth_draw_opaque, specular_schlick_ggx;

uniform vec4 tint : source_color = vec4(0.48, 0.73, 0.84, 1.0);
uniform float face_alpha = 0.05;
uniform float edge_alpha = 0.62;
uniform float fresnel_power = 3.0;
uniform float roughness = 0.04;

void fragment() {
	vec3 n = normalize(NORMAL);
	float c = clamp(abs(dot(n, VIEW)), 0.0, 1.0);
	float f = pow(1.0 - c, fresnel_power);
	ALBEDO = tint.rgb * mix(0.25, 0.6, f);
	ALPHA = mix(face_alpha, edge_alpha, f);
	METALLIC = 0.0;
	SPECULAR = 0.7;
	ROUGHNESS = roughness;
}
