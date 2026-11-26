// Materiał modelu zewnętrznego z wycięciem kabiny pilotów: gdy kamera jest
// w kabinie (widok z oczu załogi), fragmenty modelu wewnątrz bryły kabiny
// są odrzucane, bo siatka AI ma tam ściany i jest węższa niż wnętrze
// (CockpitCabin). Z zewnątrz model wygląda bez zmian.
shader_type spatial;
// Dwustronnie: model AI ma odwrócone ściany, a osłony silników i owiewki
// modelu użytkownika (R76) są cienkimi powłokami widocznymi też od środka.
render_mode cull_disabled;

uniform vec4 albedo : source_color = vec4(0.63, 0.64, 0.62, 1.0);
uniform float metallic = 0.7;
uniform float roughness = 0.45;
// Mnożnik farby (b17f_paint): listwy i pokrywy modelu użytkownika ciemniej.
uniform float paint_tone = 1.0;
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

// Uszkodzenia poszycia (nodes/damage/skin_damage_view.gd, docs/AIRFRAME.md §6):
// punkty w układzie TEJ siatki. holes: xyz środek, w promień [m];
// hole_n: xyz normalna, w rodzaj (0 pocisk, 1 HE/zapalający - osmalenie);
// hole_s: x ziarno, y wylot (płatki na zewnątrz).
const int MAX_HOLES = 48;
uniform int hole_count = 0;
uniform vec4 holes[MAX_HOLES];
uniform vec4 hole_n[MAX_HOLES];
uniform vec4 hole_s[MAX_HOLES];

#include "res://nodes/aircraft/b17f_paint.gdshaderinc"

varying vec3 local_pos;
varying vec3 local_n;

void vertex() {
	float k = 1.0 + nose_add / (nose_z0 - nose_z1);
	if (VERTEX.z < nose_z1) {
		VERTEX.z -= nose_add;
	} else if (VERTEX.z < nose_z0) {
		VERTEX.z = nose_z0 + (VERTEX.z - nose_z0) * k;
		NORMAL = normalize(vec3(NORMAL.x, NORMAL.y, NORMAL.z / k));
	}
	local_pos = VERTEX;
	local_n = NORMAL;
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
	vec3 col = albedo.rgb;
	float met = metallic;
	float rough = roughness;
	// Model AI ma część ścian odwróconych: normalna w stronę patrzącego.
	// Normalna z siatki, nie wbudowana: przy cull_disabled Godot odwraca
	// NORMAL tylnych ścian, a w siatkach bywają normalne niezgodne z kolejnością
	// wierzchołków (nakładki trymerów R76 wychodziły szare jak spód).
	vec3 pn = normalize(local_n);
	vec3 nv = normalize(mat3(VIEW_MATRIX) * mat3(MODEL_MATRIX) * pn);
	if (dot(nv, VIEW) < 0.0) {
		pn = -pn;
		nv = -nv;
	}
	NORMAL = nv;
	b17f_paint(local_pos, pn, col, met, rough);
	if (paint_scheme == 1) {
		col *= paint_tone;
	}
	for (int i = 0; i < hole_count; i++) {
		vec3 d = local_pos - holes[i].xyz;
		vec3 n = hole_n[i].xyz;
		float dn = dot(d, n);
		float r = holes[i].w;
		if (abs(dn) > max(r * 2.5, 0.06)) {
			continue;
		}
		vec3 dp = d - dn * n;
		float len = length(dp);
		if (len > r * 4.0) {
			continue;
		}
		vec3 t1 = normalize(cross(n, abs(n.y) < 0.9 ? vec3(0.0, 1.0, 0.0) : vec3(1.0, 0.0, 0.0)));
		vec3 t2 = cross(n, t1);
		float a = atan(dot(dp, t2), dot(dp, t1));
		float s = hole_s[i].x;
		float jag = 0.75 + 0.15 * sin(5.0 * a + s) + 0.1 * sin(11.0 * a + 2.3 * s) + 0.06 * sin(23.0 * a + 4.1 * s);
		float rj = r * jag;
		if (len < rj) {
			discard;
		}
		// Płatki (wylot) i goła krawędź blachy, dalej zdarta farba.
		float petal = hole_s[i].y > 0.5 ? max(0.0, sin(7.0 * a + s * 3.0)) * 0.6 : 0.0;
		if (len < rj * (1.4 + petal)) {
			col = mix(vec3(0.85, 0.85, 0.83), vec3(0.35, 0.35, 0.34), (len - rj) / (rj * (0.4 + petal)));
			met = 0.95;
			rough = 0.3;
		} else if (len < rj * 2.1) {
			col = mix(col, vec3(0.75, 0.76, 0.74), 0.6 * (1.0 - (len - rj * 1.4) / (rj * 0.7)));
		}
		// Osmalenie od wybuchu / pocisku zapalającego.
		if (hole_n[i].w > 0.5) {
			float k = 1.0 - smoothstep(rj, r * 4.0, len * (0.85 + 0.15 * sin(a * 6.0 + s)));
			col *= 1.0 - 0.85 * k;
			rough = mix(rough, 0.95, k);
		}
	}
	ALBEDO = col;
	METALLIC = met;
	ROUGHNESS = rough;
}
