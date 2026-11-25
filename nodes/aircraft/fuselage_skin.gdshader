// Poszycie kadłuba użytkownika (FuselageModel, R75): jedna dwustronna
// siatka. Od środka farba wnętrza z modelu (zielony podkład), z zewnątrz
// farba jak na modelu zewnętrznym (skrzydła, usterzenie). Strona liczona
// względem osi kadłuba, nie z normalnych (siatka nie ma spójnego nawinięcia).
shader_type spatial;
render_mode cull_disabled;

uniform vec4 inside_albedo : source_color = vec4(0.36, 0.42, 0.33, 1.0);
uniform float inside_roughness = 0.85;
// Liniowo, jak baseColorFactor materiału modelu zewnętrznego (glTF).
uniform vec4 outside_albedo = vec4(0.627, 0.639, 0.62, 1.0);
uniform float outside_metallic = 0.7;
uniform float outside_roughness = 0.45;
// Model -> układ samolotu (przesunięcie węzła "Fuselage") i wysokość osi.
uniform vec3 offset = vec3(0.0, -1.0, -4.95);
uniform float axis_y = 0.0;

// Komora bombowa (BombBay): przy otwartych drzwiach spód między zawiasami
// jest wycinany (drzwi rysuje BombBay). Układ samolotu.
instance uniform float bay_open = 0.0;
uniform float bay_half_x = 0.8;
uniform float bay_y_max = -1.0;
uniform float bay_z_front = -1.05;
uniform float bay_z_rear = 1.72;

varying vec3 hull_pos;
varying vec3 radial_view;

void vertex() {
	hull_pos = VERTEX + offset;
	vec3 radial = vec3(hull_pos.x, hull_pos.y - axis_y, 0.0);
	radial_view = (MODELVIEW_MATRIX * vec4(radial, 0.0)).xyz;
}

void fragment() {
	if (bay_open > 0.5 && abs(hull_pos.x) < bay_half_x && hull_pos.y < bay_y_max
			&& hull_pos.z > bay_z_front && hull_pos.z < bay_z_rear) {
		discard;
	}
	// VIEW: od fragmentu do kamery. Kamera po stronie zewnętrznej = widok z zewnątrz.
	bool outside = dot(radial_view, VIEW) > 0.0;
	vec3 n = normalize(NORMAL);
	// Normalna zawsze w stronę patrzącego (siatka dwustronna).
	if (dot(n, VIEW) < 0.0) {
		n = -n;
	}
	NORMAL = n;
	if (outside) {
		ALBEDO = outside_albedo.rgb;
		METALLIC = outside_metallic;
		ROUGHNESS = outside_roughness;
	} else {
		ALBEDO = inside_albedo.rgb;
		METALLIC = 0.0;
		ROUGHNESS = inside_roughness;
	}
}
