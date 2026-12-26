// Wysepki atoli (Gra/Wyspy.cs): piasek koralowy plaży, runo pod palmami i bryła lasu widziana z daleka.
// UV = (odległość od linii brzegu [m], gęstość lasu 0…1); UV2.x = 1: bryła lasu — znika z rozproszeniem pikseli bliżej niż
// ok. 2,3 km od kamery, tam stoją pojedyncze palmy i krzewy. Granice piasku i zieleni liczone na piksel, z nierównością z szumu.
shader_type spatial;
render_mode cull_disabled, diffuse_burley;

#include "res://shadery/grunt.gdshaderinc"
uniform float korony_od = 2100.0;        // m: tu bryła lasu zaczyna się pojawiać
uniform float korony_do = 2500.0;        // m: od tej odległości bryła pełna (palmy już niewidoczne)
// kolory (zgadnięte, dopasowane do zdjęć lotniczych Kwajalein, USGS): suchy i mokry piasek koralowy, las, polany
uniform vec3 piasek : source_color = vec3(0.86, 0.81, 0.71);
uniform vec3 piasek_mokry : source_color = vec3(0.62, 0.55, 0.44);
uniform vec3 las_ciemny : source_color = vec3(0.10, 0.16, 0.07);
uniform vec3 las_jasny : source_color = vec3(0.31, 0.40, 0.18);
uniform vec3 polana : source_color = vec3(0.31, 0.38, 0.18);

varying vec3 pw;

void vertex() {
	pw = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

float bayer4(vec2 f) {
	ivec2 q = ivec2(mod(f, 4.0));
	int i = q.x + q.y * 4;
	float m[16] = float[](0.0, 8.0, 2.0, 10.0, 12.0, 4.0, 14.0, 6.0, 3.0, 11.0, 1.0, 9.0, 15.0, 7.0, 13.0, 5.0);
	return (m[i] + 0.5) / 16.0;
}

void fragment() {
	bool las = UV2.x > 0.5;
	float bryla = smoothstep(korony_od, korony_do, length(pw - CAMERA_POSITION_WORLD));
	vec2 p = pw.xz + przesuniecie;
	float nd = texture(szum_s, p * 0.0016).r;    // plamy ~50 m
	float ns = texture(szum_s, p * 0.0071).r;    // ~10 m
	float nm = texture(szum_s, p * 0.043).r;     // ~2 m
	float odl = length(pw - CAMERA_POSITION_WORLD);
	float blisko = 1.0 - smoothstep(30.0, 140.0, odl);   // z bliska dochodzi drobny rysunek: źdźbła, okruchy koralu
	float nf = texture(szum_s, p * 0.31).r;      // ~30 cm
	float ng = texture(szum_s, p * 1.37).r;      // ~6 cm
	if (las && bryla < bayer4(FRAGCOORD.xy)) discard;
	float d = UV.x, g = UV.y;
	vec3 ziel = mix(las_ciemny, las_jasny, clamp((ns - 0.5) * 1.6 + (nm - 0.5) * 1.3 + (nd - 0.5) * 0.8 + 0.42, 0.0, 1.0));
	ziel = mix(polana * (0.75 + 0.5 * nm), ziel, g);
	if (las) {
		// korony: ciemne prześwity między drzewami; przy brzegu bryła niska i jaśniejsza (krzewy)
		ziel *= 0.62 + 0.70 * smoothstep(0.30, 0.70, ns * 0.45 + nm * 0.55);
		ALBEDO = ziel;
	} else {
		vec3 pia = mix(piasek_mokry, piasek, smoothstep(1.0, 4.5, d + (ns - 0.5) * 4.0));
		pia *= 0.90 + 0.20 * nm;
		pia = mix(pia, piasek_mokry * 0.75, 0.35 * (1.0 - smoothstep(0.0, 0.8, abs(d - 6.5 + (ns - 0.5) * 5.0))) * step(0.42, nm));   // wał wodorostów i muszli
		// ściółka: ciemna pod zwartym lasem, blisko kamery z piaskiem w prześwitach
		float pr = piach_w_runie(nm, nf);
		vec3 trawa = ziel * mix(vec3(0.85), vec3(1.30, 1.10, 1.05), blisko);
		trawa *= mix(1.0, 0.52 + 0.56 * nf + 0.42 * ng, blisko);
		vec3 zwir = piasek * mix(vec3(0.55), mix(vec3(0.58, 0.55, 0.49), vec3(0.72, 0.70, 0.65), smoothstep(0.40, 0.70, ng)) * (0.72 + 0.5 * nf), blisko);
		vec3 ziemia = mix(trawa, zwir, mix(0.30, 0.62, blisko) * pr);
		pia *= mix(1.0, 0.84 + 0.18 * ng + 0.14 * nf, blisko);
		// drobna nierówność z szumu (pochodne ekranowe), tylko z bliska
		float hb = (ng * 0.012 + nf * 0.03) * (1.0 - smoothstep(12.0, 45.0, odl));
		vec3 sx = dFdx(VERTEX), sy = dFdy(VERTEX), r1 = cross(sy, NORMAL), r2 = cross(NORMAL, sx);
		float wyz = dot(sx, r1);
		NORMAL = normalize(abs(wyz) * NORMAL - sign(wyz) * (dFdx(hb) * r1 + dFdy(hb) * r2));
		ALBEDO = mix(pia, ziemia, smoothstep(9.5, 13.0, d + (ns - 0.5) * 12.0 + (nm - 0.5) * 4.0));
	}
	ROUGHNESS = 0.95;
	SPECULAR = 0.15;
}
