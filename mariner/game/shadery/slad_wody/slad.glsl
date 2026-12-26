#[compute]
#version 450
// Mapa śladu na wodzie (Gra/SladWody.cs): okno wokół samolotu, które zapamiętuje wodę wzburzoną przez kadłub i pływaki.
// Tylko obraz: fizyka i sieć jej nie znają. Tekstura jest „zawinięta” (teksel = komórka świata mod N), więc okno jedzie
// za samolotem bez przepisywania danych, a komórki, które właśnie do niego weszły, zaczynają od zera.
//   R świeża, gęsta piana   G stara piana (koronka)   B wysokość fali [m]   A prędkość pionowa [m/s]
layout(local_size_x = 8, local_size_y = 8, local_size_z = 1) in;

layout(set = 0, binding = 0, rgba16f) uniform restrict readonly image2D zrodlo;
layout(set = 0, binding = 1, rgba16f) uniform restrict writeonly image2D cel;

struct Cialo {          // zanurzona część kadłuba albo pływaka jako odcinek w układzie okna [m]
	vec4 odc;           // przód x, z; tył x, z (na końcu kroku klatki)
	vec4 par;           // połowa szerokości, wysokość wypieranej fali [m], siła piany 0…1, zasięg bryzgu na boki [m]
};
layout(set = 0, binding = 2, std430) restrict readonly buffer Dane {
	ivec4 okno;         // komórka świata w rogu okna x, z; róg okna w poprzedniej klatce x, z
	vec4 ruch;          // przesunięcie samolotu w tej klatce x, z [m]; metry na teksel; ile ciał
	vec4 czasy;         // czas [s] (do szumu), 0, 0, 0
	Cialo ciala[3];
} d;

layout(push_constant, std430) uniform Par {
	float dt;           // podkrok [s]
	float reszta;       // jaka część ruchu klatki zostaje po tym podkroku (1…0)
	float pierwszy;     // 1 = pierwszy podkrok po przesunięciu okna
	float _a;
} par;

const float C_FALI = 2.6;     // [m/s] prędkość fal śladu (dobrana: kąt ramion przy 10 kt ok. 30°, na redanie wąski)

float los(ivec2 g) {
	uvec2 q = uvec2(g) * uvec2(1597334673u, 3812015801u);
	return float((q.x ^ q.y) * 1597334673u >> 8) / 16777215.0;
}
float szum(vec2 p) {
	ivec2 i = ivec2(floor(p)); vec2 f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(los(i), los(i + ivec2(1, 0)), f.x), mix(los(i + ivec2(0, 1)), los(i + ivec2(1, 1)), f.x), f.y);
}

ivec2 zawin(ivec2 g, int n) { return ((g % n) + n) % n; }

// komórka świata g; poza oknem albo świeżo w oknie = spokojna woda
vec4 czytaj(ivec2 g, int n) {
	ivec2 r = g - d.okno.xy;
	if (any(lessThan(r, ivec2(0))) || any(greaterThanEqual(r, ivec2(n)))) return vec4(0.0);
	if (par.pierwszy > 0.5) {
		r = g - d.okno.zw;
		if (any(lessThan(r, ivec2(0))) || any(greaterThanEqual(r, ivec2(n)))) return vec4(0.0);
	}
	return imageLoad(zrodlo, zawin(g, n));
}

void main() {
	int n = imageSize(cel).x;
	ivec2 id = ivec2(gl_GlobalInvocationID.xy);
	ivec2 g = d.okno.xy + zawin(id - d.okno.xy, n);
	vec2 p = (vec2(g - d.okno.xy) + 0.5) * d.ruch.z;      // położenie w oknie [m]
	float dx = d.ruch.z;

	vec4 c = czytaj(g, n);
	vec4 l = czytaj(g + ivec2(-1, 0), n), r = czytaj(g + ivec2(1, 0), n);
	vec4 u = czytaj(g + ivec2(0, -1), n), o = czytaj(g + ivec2(0, 1), n);
	int ileCial = int(d.ruch.w);
	if (dot(abs(c) + abs(l) + abs(r) + abs(u) + abs(o), vec4(1.0)) < 0.002) {      // spokojna woda z dala od samolotu: nic do liczenia
		bool blisko = false;
		for (int i = 0; i < ileCial; i++) blisko = blisko || distance(p, d.ciala[i].odc.xy) < 35.0;
		if (!blisko) { imageStore(cel, id, vec4(0.0)); return; }
	}
	vec4 roz = l + r + u + o - 4.0 * c;

	// --- fala: równanie falowe z tłumieniem i lekką lepkością (gasi drgania siatki) ---
	float v = c.a + par.dt * (C_FALI * C_FALI * roz.b / (dx * dx)) + par.dt * 0.35 * roz.a / (dx * dx);
	v *= exp(-par.dt * 0.22);
	float h = (c.b + v * par.dt) * exp(-par.dt * 0.10);

	// --- piana: rozpływa się, niosą ją wiry, świeża przechodzi w starą i gaśnie ---
	vec2 f = c.rg + par.dt * vec2(0.45, 0.16) * roz.rg / (dx * dx);
	float ile = c.r + c.g + l.r + l.g + r.r + r.g + u.r + u.g + o.r + o.g;
	if (ile > 0.002) {
		vec2 s = vec2(g) * dx;
		float t = d.czasy.x * 0.12, e = 0.35;
		float a0 = szum(s * 0.22 + t) + 0.5 * szum(s * 0.55 - t);
		float ax = szum((s + vec2(e, 0.0)) * 0.22 + t) + 0.5 * szum((s + vec2(e, 0.0)) * 0.55 - t);
		float az = szum((s + vec2(0.0, e)) * 0.22 + t) + 0.5 * szum((s + vec2(0.0, e)) * 0.55 - t);
		vec2 w = vec2(az - a0, a0 - ax) / e * (0.5 + 2.2 * c.r);     // wir bez źródeł [m/s]
		w = clamp(w, vec2(-1.5), vec2(1.5));
		vec2 gx = w.x > 0.0 ? c.rg - l.rg : r.rg - c.rg;            // pod prąd
		vec2 gz = w.y > 0.0 ? c.rg - u.rg : o.rg - c.rg;
		f -= par.dt / dx * (w.x * gx + w.y * gz);
	}
	float zn = f.r * (1.0 - exp(-par.dt / 3.2));
	f.r -= zn;
	// pas nie gaśnie równo: miejscami po kilkunastu sekundach, miejscami po ponad pół minuty, więc rozpada się na płaty
	float trwa = mix(9.0, 36.0, smoothstep(0.25, 0.75, szum(vec2(g) * dx * 0.13 + 5.0) * 0.65 + szum(vec2(g) * dx * 0.41) * 0.35));
	f.g = (f.g + 0.75 * zn * (1.0 - 0.5 * f.g)) * exp(-par.dt / trwa);

	// --- ciała w wodzie: dołek pod dnem, wał wody przy burtach, piana za ciałem i tam, gdzie spada bryzg ---
	for (int i = 0; i < ileCial; i++) {
		vec4 od = d.ciala[i].odc, pr = d.ciala[i].par;
		vec2 cof = d.ruch.xy * par.reszta;
		vec2 a = od.xy - cof, b = od.zw - cof, ab = b - a;
		float dl = max(length(ab), 0.01);
		vec2 k = ab / dl;                                        // od dziobu do tyłu
		float wzdl = dot(p - a, k);
		vec2 q = p - (a + k * clamp(wzdl, 0.0, dl));
		float zostaw = d.ciala[i].par.w + pr.x + 3.0;
		if (dot(q, q) > zostaw * zostaw) continue;
		float ods = length(q) - pr.x;                            // odległość od burty (− = pod kadłubem)
		float w0 = clamp(1.0 - exp(-par.dt * 11.0), 0.0, 1.0);
		if (pr.y > 0.001) {
			float wal = exp(-pow((ods - 0.55) / 0.75, 2.0));
			float pod = 1.0 - smoothstep(-0.5, 0.15, ods);
			float ob = max(wal * (1.0 - pod), pod);
			h = mix(h, pr.y * (wal * (1.0 - pod) - 0.8 * pod), ob * w0);
			v = mix(v, 0.0, ob * w0);
		}
		if (pr.z > 0.001) {
			vec2 s = vec2(g) * dx;
			float rw = szum(s * 0.9 + 17.0) * 0.6 + szum(s * 0.33 + d.czasy.x * 0.7) * 0.4;     // kępy
			float slad = (1.0 - smoothstep(0.0, 0.7, ods)) * smoothstep(0.15, 0.6, wzdl / dl) * smoothstep(0.22, 0.62, rw + 0.22 * pr.z);
			float bryzg = pr.w > 0.1 ? smoothstep(0.50, 0.72, rw) * (1.0 - smoothstep(0.35 * pr.w, pr.w, ods)) * step(0.0, wzdl) * 0.75 : 0.0;
			float em = pr.z * max(slad, bryzg);
			f.r = mix(f.r, max(f.r, em), w0);
		}
	}
	// stroma fala śladu łamie się i bieleje
	vec2 nach = vec2(r.b - l.b, o.b - u.b) / (2.0 * dx);
	f.r = max(f.r, 0.8 * smoothstep(0.20, 0.42, length(nach)) * smoothstep(0.0, 0.10, c.b));

	// przy brzegu okna fala i piana gasną (brak odbić od krawędzi)
	vec2 br = min(p, vec2(float(n) * dx) - p);
	float brzeg = smoothstep(0.0, 12.0, min(br.x, br.y));
	h *= mix(0.9, 1.0, brzeg); v *= mix(0.9, 1.0, brzeg);
	imageStore(cel, id, vec4(clamp(f, 0.0, 1.0), clamp(h, -1.5, 1.5), clamp(v, -8.0, 8.0)));
}
