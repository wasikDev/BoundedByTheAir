// Materiał modelu zewnętrznego z wycięciem kabiny pilotów: gdy kamera jest
// w kabinie (widok z oczu załogi), fragmenty modelu wewnątrz bryły kabiny
// są odrzucane, bo siatka AI ma tam ściany i jest węższa niż wnętrze
// (CockpitCabin). Z zewnątrz model wygląda bez zmian.
shader_type spatial;

uniform vec4 albedo : source_color = vec4(0.63, 0.64, 0.62, 1.0);
uniform float metallic = 0.7;
uniform float roughness = 0.45;
// Bryła kabiny w układzie modelu: |x| < half_x, y od y_min do y_max,
// z od z_front do z_rear; przed tablicą (z < z_panel) tylko nad linią
// parapetu wiatrochronu: y > sill_y + (z - z_panel) * sill_slope.
uniform float half_x = 0.95;
uniform float y_min = -0.35;
uniform float y_max = 1.4;
uniform float z_front = -6.05;
uniform float z_panel = -5.44;
uniform float z_rear = -4.05;
uniform float sill_y = 0.55;
uniform float sill_slope = -0.45;

// Wydłużenie nosa: model AI ma za krótki nos względem wnętrza nosa
// (NoseModel, model użytkownika). Przed z = nose_z0 współrzędna z jest
// rozciągana nose_stretch razy (czubek z -7.05 na ok. -8.45).
uniform float nose_z0 = -5.65;
uniform float nose_stretch = 2.0;

varying vec3 local_pos;

void vertex() {
	if (VERTEX.z < nose_z0) {
		VERTEX.z = nose_z0 + (VERTEX.z - nose_z0) * nose_stretch;
		NORMAL = normalize(vec3(NORMAL.x, NORMAL.y, NORMAL.z / nose_stretch));
	}
	local_pos = VERTEX;
}

bool in_cabin(vec3 p) {
	if (abs(p.x) > half_x || p.y < y_min || p.y > y_max || p.z < z_front || p.z > z_rear) {
		return false;
	}
	return p.z > z_panel || p.y > sill_y + (p.z - z_panel) * sill_slope;
}

void fragment() {
	vec3 cam = (inverse(MODEL_MATRIX) * vec4(CAMERA_POSITION_WORLD, 1.0)).xyz;
	bool cam_inside = abs(cam.x) < 1.05 && cam.y > -1.3 && cam.y < 1.4 && cam.z > -8.6 && cam.z < -3.0;
	// Kamera w nosie (NoseModel.camera_in_nose): wnętrze rysuje model nosa
	// użytkownika, większy niż nos modelu zewnętrznego, więc ten znika.
	bool cam_nose = cam.z < -5.6 && cam.y < 0.4 && abs(cam.x) < 1.2;
	bool in_nose = local_pos.z < -5.5 && local_pos.y < 0.75;
	if (cam_inside && (in_cabin(local_pos) || (cam_nose && in_nose))) {
		discard;
	}
	ALBEDO = albedo.rgb;
	METALLIC = metallic;
	ROUGHNESS = roughness;
}
