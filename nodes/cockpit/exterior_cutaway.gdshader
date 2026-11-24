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
// (NoseModel, model użytkownika, wysunięty o SHIFT). Odcinek kadłuba między
// nose_z1 a nose_z0 (przed kokpitem) jest rozciągany o nose_add metrów,
// a oszklenie przed nose_z1 przesuwane do przodu bez zmiany kształtu.
uniform float nose_z0 = -5.65;
uniform float nose_z1 = -6.4;
uniform float nose_add = 2.6;

// Komora bombowa (BombBay): przy otwartych drzwiach spód kadłuba między
// zawiasami drzwi jest wycinany (drzwi rysuje BombBay).
instance uniform float bay_open = 0.0;
uniform float bay_half_x = 0.8;
uniform float bay_y_max = -1.1;
uniform float bay_z_front = -1.46;
uniform float bay_z_rear = 2.45;

varying vec3 local_pos;

void vertex() {
	float k = 1.0 + nose_add / (nose_z0 - nose_z1);
	if (VERTEX.z < nose_z1) {
		VERTEX.z -= nose_add;
	} else if (VERTEX.z < nose_z0) {
		VERTEX.z = nose_z0 + (VERTEX.z - nose_z0) * k;
		NORMAL = normalize(vec3(NORMAL.x, NORMAL.y, NORMAL.z / k));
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
	bool cam_inside = abs(cam.x) < 1.05 && cam.y > -1.3 && cam.y < 1.4 && cam.z > -10.0 && cam.z < -3.0;
	// Kamera w nosie (NoseModel.camera_in_nose): wnętrze rysuje model nosa
	// użytkownika, większy niż nos modelu zewnętrznego, więc ten znika.
	bool cam_nose = cam.z < -5.6 && cam.y < 0.4 && abs(cam.x) < 1.2;
	bool in_nose = local_pos.z < -5.5 && local_pos.y < 0.75;
	if (cam_inside && (in_cabin(local_pos) || (cam_nose && in_nose))) {
		discard;
	}
	if (bay_open > 0.5 && abs(local_pos.x) < bay_half_x && local_pos.y < bay_y_max
			&& local_pos.z > bay_z_front && local_pos.z < bay_z_rear) {
		discard;
	}
	ALBEDO = albedo.rgb;
	METALLIC = metallic;
	ROUGHNESS = roughness;
}
