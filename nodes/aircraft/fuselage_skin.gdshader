// Poszycie kadłuba użytkownika (FuselageModel, R75): jedna dwustronna
// siatka. Od środka farba wnętrza z modelu (zielony podkład), z zewnątrz
// farba jak na modelu zewnętrznym (skrzydła, usterzenie). Strona liczona
// względem osi kadłuba, nie z normalnych (siatka nie ma spójnego nawinięcia).
shader_type spatial;
render_mode cull_disabled;

uniform vec4 inside_albedo : source_color = vec4(0.36, 0.42, 0.33, 1.0);
uniform float inside_roughness = 0.85;
// Kabina pilotów (od tablicy do przedniej grodzi komory bombowej): Dull Dark
// Green jak w B-17F, reszta wnętrza w kolorze podkładu.
uniform vec4 cockpit_albedo : source_color = vec4(0.16, 0.19, 0.175, 1.0);
uniform vec2 cockpit_z = vec2(-3.9, -1.05);
// Nity wnętrza: rzędy na wręgach (co frame_pitch) i podłużnicach.
uniform float rivet_strength = 1.0;
uniform float frame_pitch = 0.5;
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
uniform float bay_z_rear = 2.22;

// Właz w dachu (radio B-17F, karabin .30): (półszerokość, z przód, z tył,
// y od którego wycinać); x <= 0 = brak.
uniform vec4 hatch_cut = vec4(0.0);

// Uszkodzenia poszycia (DamageView, docs/AIRFRAME.md §6), jak w
// exterior_cutaway.gdshader: punkty w układzie TEJ siatki (VERTEX).
const int MAX_HOLES = 48;
uniform int hole_count = 0;
uniform vec4 holes[MAX_HOLES];
uniform vec4 hole_n[MAX_HOLES];
uniform vec4 hole_s[MAX_HOLES];

#include "res://nodes/aircraft/b17f_paint.gdshaderinc"

varying vec3 hull_pos;
varying vec3 hull_n;
varying vec3 local_pos;
varying vec3 radial_view;

// Nit: 1 na łebku, 0 poza nim; zanika z odległością (bez migotania).
float b17_rivets(vec3 hp, float ay) {
	vec2 rad = vec2(hp.x, hp.y - ay);
	float rr = max(length(rad), 0.3);
	float arc = atan(rad.y, rad.x) * rr;
	float dz = abs(fract(hp.z / frame_pitch + 0.5) - 0.5) * frame_pitch;
	float da = abs(fract(arc / 0.032) - 0.5) * 0.032;
	float ds = abs(fract(arc / 0.2) - 0.5) * 0.2;
	float dzz = abs(fract(hp.z / 0.04) - 0.5) * 0.04;
	float d = min(length(vec2(dz, da)), length(vec2(ds, dzz)));
	float w = length(fwidth(hp));
	float fade = 1.0 - smoothstep(0.0015, 0.005, w);
	return (1.0 - smoothstep(0.0022, 0.0034 + w, d)) * fade;
}

void vertex() {
	local_pos = VERTEX;
	hull_pos = VERTEX + offset;
	hull_n = NORMAL;
	vec3 radial = vec3(hull_pos.x, hull_pos.y - axis_y, 0.0);
	radial_view = (MODELVIEW_MATRIX * vec4(radial, 0.0)).xyz;
}

void fragment() {
	if (bay_open > 0.5 && abs(hull_pos.x) < bay_half_x && hull_pos.y < bay_y_max
			&& hull_pos.z > bay_z_front && hull_pos.z < bay_z_rear) {
		discard;
	}
	if (hatch_cut.x > 0.0 && abs(hull_pos.x) < hatch_cut.x && hull_pos.z > hatch_cut.y
			&& hull_pos.z < hatch_cut.z && hull_pos.y > hatch_cut.w) {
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
	vec3 col = outside ? outside_albedo.rgb : inside_albedo.rgb;
	float met = outside ? outside_metallic : 0.0;
	float rough = outside ? outside_roughness : inside_roughness;
	if (outside) {
		// Normalna od osi kadłuba (siatka nie ma spójnego nawinięcia).
		vec3 rad = vec3(hull_pos.x, hull_pos.y - axis_y, 0.0);
		vec3 hn = normalize(hull_n);
		b17f_paint(hull_pos, dot(hn, rad) < 0.0 ? -hn : hn, col, met, rough);
	} else {
		// Wnętrze: farba podkładowa nierówna (plamy, przetarcia), niżej
		// brudniejsza (buty, olej); bez UV, z położenia w kadłubie.
		float g = b17p_fbm(hull_pos * 1.7 + 3.0);
		float ck = smoothstep(cockpit_z.x - 0.05, cockpit_z.x + 0.05, hull_pos.z)
				* (1.0 - smoothstep(cockpit_z.y - 0.05, cockpit_z.y + 0.05, hull_pos.z));
		col = mix(col, cockpit_albedo.rgb, ck);
		col *= 0.86 + 0.24 * g;
		// Łebki nitów: farba starta do metalu, jaśniejsze i gładsze.
		float rv = b17_rivets(hull_pos, axis_y) * rivet_strength;
		col = mix(col, col * 1.6 + vec3(0.02), rv * 0.7);
		rough = mix(rough, 0.45, rv);
		col *= mix(0.8, 1.0, smoothstep(-0.9, -0.2, hull_pos.y - axis_y));
		rough = clamp(rough + 0.1 * (g - 0.5), 0.0, 1.0);
	}
	for (int i = 0; i < hole_count; i++) {
		vec3 d = local_pos - holes[i].xyz;
		vec3 hn = hole_n[i].xyz;
		float dn = dot(d, hn);
		float r = holes[i].w;
		if (abs(dn) > max(r * 2.5, 0.06)) {
			continue;
		}
		vec3 dp = d - dn * hn;
		float len = length(dp);
		if (len > r * 4.0) {
			continue;
		}
		vec3 t1 = normalize(cross(hn, abs(hn.y) < 0.9 ? vec3(0.0, 1.0, 0.0) : vec3(1.0, 0.0, 0.0)));
		vec3 t2 = cross(hn, t1);
		float a = atan(dot(dp, t2), dot(dp, t1));
		float sd = hole_s[i].x;
		float jag = 0.75 + 0.15 * sin(5.0 * a + sd) + 0.1 * sin(11.0 * a + 2.3 * sd) + 0.06 * sin(23.0 * a + 4.1 * sd);
		float rj = r * jag;
		if (len < rj) {
			discard;
		}
		// Goła krawędź blachy (z obu stron), na zewnątrz płatki i zdarta farba.
		float petal = hole_s[i].y > 0.5 ? max(0.0, sin(7.0 * a + sd * 3.0)) * 0.6 : 0.0;
		if (len < rj * (1.4 + petal)) {
			col = mix(vec3(0.85, 0.85, 0.83), vec3(0.35, 0.35, 0.34), (len - rj) / (rj * (0.4 + petal)));
			met = 0.95;
			rough = 0.3;
		} else if (outside && len < rj * 2.1) {
			col = mix(col, vec3(0.75, 0.76, 0.74), 0.6 * (1.0 - (len - rj * 1.4) / (rj * 0.7)));
		}
		if (hole_n[i].w > 0.5) {
			float k = 1.0 - smoothstep(rj, r * 4.0, len * (0.85 + 0.15 * sin(a * 6.0 + sd)));
			col *= 1.0 - 0.85 * k;
			rough = mix(rough, 0.95, k);
		}
	}
	ALBEDO = col;
	METALLIC = met;
	ROUGHNESS = rough;
}
