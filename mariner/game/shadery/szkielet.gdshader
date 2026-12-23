// Wręgi, podłużnice i nity od środka kadłuba (SZKIELET_TYL.glb): zwykły metal/farba, ale cień słońca liczony 7 cm bliżej osi
// kadłuba. Podłużnice wystają z blachy mniej niż zapas cienia (normal bias), więc słońce świeciło na nie przez poszycie.
// Siatka jest w układzie modelu (X w prawo, Y od stępki, Z od nosa).
shader_type spatial;
render_mode cull_disabled;

uniform vec4 kolor : source_color = vec4(0.4, 0.45, 0.32, 1.0);
uniform float metal = 0.0;
uniform float szorstkosc = 0.6;

varying vec3 do_osi;

void vertex() {
	float os = 2.6 + 1.7 * smoothstep(16.0, 23.0, VERTEX.z);   // oś kadłuba idzie w ogonie w górę
	vec3 k = vec3(-VERTEX.x, os - VERTEX.y, 0.0);
	do_osi = (MODELVIEW_MATRIX * vec4(k / max(length(k), 0.01), 0.0)).xyz;
}

void fragment() {
	ALBEDO = kolor.rgb;
	METALLIC = metal;
	ROUGHNESS = szorstkosc;
	LIGHT_VERTEX = VERTEX + do_osi * 0.07;
}
