// Cząstki w strumieniu powietrza (dym, ogień, wycieki płynów, smugi
// kondensacyjne, pióropusze wybuchów). Jeden shader dla wszystkich
// efektów; różnią się parametrami (FxPreset).
//
// Model ruchu w układzie świata (local_coords = false): cząstka startuje
// z prędkością punktu emisji (samolot 80 m/s) plus wyrzut z otworu
// i zwalnia do prędkości powietrza (wiatr) z czasem relaksacji 1/drag,
// więc za samolotem sama układa się smuga. Ciecz (gravity) opada, gorący
// dym (buoyancy) unosi się, turbulence to losowe przyspieszenia.
//
// Floating origin: przy przesunięciu originu węzły sceny skaczą o wektor
// przesunięcia, a cząstki w świecie nie. Globalne fx_origin_epoch/
// fx_origin_shift (FxWorld) mówią, o ile przesunąć cząstki, które
// pamiętają poprzednią epokę w CUSTOM.w.
shader_type particles;

global uniform vec3 fx_wind;
global uniform vec3 fx_origin_shift;
global uniform float fx_origin_epoch;

// --- emisja (układ emitera: -Z = kierunek wyrzutu) ---
uniform vec3 emit_dir = vec3(0.0, 0.0, -1.0);
uniform float emit_speed = 1.0;
uniform float emit_speed_random = 0.3;
uniform float emit_spread = 0.3;
uniform float emit_radius = 0.1;
// Prędkość punktu emisji w świecie [m/s] (ustawia FxEmitter co klatkę).
uniform vec3 emitter_velocity = vec3(0.0);
uniform float inherit_velocity = 1.0;
// 1 = cząstki w świecie (strumień powietrza), 0 = lokalnie (wnętrze kadłuba).
uniform float world_space = 1.0;

// --- ruch ---
uniform float drag = 1.0;
uniform float gravity = 0.0;
uniform float buoyancy = 0.0;
uniform float turbulence = 0.0;
uniform float spin = 0.5;
// > 0: cząstka-bryła (odłamek blachy, łuska, folia Window) koziołkuje
// wokół losowej osi z prędkością kątową do `tumble` [rad/s].
uniform float tumble = 0.0;
// Wiotkie paski (folia Window, papier): losowe poziome "żeglowanie".
uniform float flutter = 0.0;

// --- wygląd w czasie życia ---
uniform float size_start = 0.3;
uniform float size_end = 2.0;
uniform float size_random = 0.3;
// Wykładnik krzywej rozmiaru (0.5: szybki przyrost na początku).
uniform float size_curve = 0.6;
uniform float life_random = 0.3;
uniform sampler2D color_ramp : repeat_disable, filter_linear;
// Mnożnik koloru/przezroczystości (intensywność efektu ustawiana skryptem).
uniform vec4 tint = vec4(1.0);

uint hash_u(uint x) {
	x = ((x >> 16u) ^ x) * 0x45d9f3bu;
	x = ((x >> 16u) ^ x) * 0x45d9f3bu;
	x = (x >> 16u) ^ x;
	return x;
}

float rnd(inout uint s) {
	s = hash_u(s + 0x9e3779b9u);
	return float(s & 0xffffffu) / 16777216.0;
}

vec3 rnd_dir(inout uint s) {
	float z = rnd(s) * 2.0 - 1.0;
	float a = rnd(s) * 6.2831853;
	float r = sqrt(max(0.0, 1.0 - z * z));
	return vec3(r * cos(a), r * sin(a), z);
}

void start() {
	uint s = hash_u(NUMBER * 747796405u + RANDOM_SEED * 2891336453u + INDEX);
	vec3 local_pos = rnd_dir(s) * emit_radius * pow(rnd(s), 0.333);
	vec3 d = normalize(normalize(emit_dir) + rnd_dir(s) * emit_spread);
	float speed = emit_speed * (1.0 - emit_speed_random + 2.0 * emit_speed_random * rnd(s));
	mat3 eb = mat3(normalize(EMISSION_TRANSFORM[0].xyz), normalize(EMISSION_TRANSFORM[1].xyz), normalize(EMISSION_TRANSFORM[2].xyz));
	vec3 v_emit = eb * d * speed;
	vec3 v_base = emitter_velocity * inherit_velocity * world_space;
	VELOCITY = v_base + v_emit;
	vec3 p = EMISSION_TRANSFORM[3].xyz + eb * local_pos;
	// Rozłożenie cząstek emitowanych w jednej klatce wzdłuż drogi, jaką
	// emiter przebył w tej klatce (bez "koralików" przy 80 m/s).
	float back = rnd(s) * DELTA;
	p += (VELOCITY - emitter_velocity * world_space) * back;
	float sz = size_start * (1.0 + size_random * (rnd(s) * 2.0 - 1.0));
	TRANSFORM = mat4(vec4(sz, 0.0, 0.0, 0.0), vec4(0.0, sz, 0.0, 0.0), vec4(0.0, 0.0, sz, 0.0), vec4(p, 1.0));
	// x: kąt obrotu billboardu, y: wiek [s], z: czynnik życia/rozmiaru, w: epoka originu.
	CUSTOM = vec4(rnd(s) * 6.2831853, 0.0, rnd(s), fx_origin_epoch);
	COLOR = texture(color_ramp, vec2(0.0, 0.5)) * tint;
}

void process() {
	if (world_space > 0.5 && CUSTOM.w != fx_origin_epoch) {
		TRANSFORM[3].xyz -= fx_origin_shift;
		CUSTOM.w = fx_origin_epoch;
	}
	CUSTOM.y += DELTA;
	float life = LIFETIME * (1.0 - life_random * CUSTOM.z);
	float t = clamp(CUSTOM.y / max(life, 0.001), 0.0, 1.0);
	if (CUSTOM.y >= life) {
		ACTIVE = false;
	}
	uint s = hash_u(NUMBER * 1664525u + uint(CUSTOM.y * 60.0) * 22695477u + INDEX);
	vec3 air = fx_wind * world_space;
	VELOCITY += (air - VELOCITY) * (1.0 - exp(-drag * DELTA));
	VELOCITY.y += (buoyancy - gravity) * DELTA;
	VELOCITY += rnd_dir(s) * turbulence * DELTA;
	float sz_k = 1.0 + size_random * (CUSTOM.z * 2.0 - 1.0);
	float sz = mix(size_start, size_end, pow(t, size_curve)) * sz_k;
	if (tumble > 0.0) {
		uint ts = hash_u(NUMBER * 2654435761u + 17u);
		vec3 axis = rnd_dir(ts);
		float ang = CUSTOM.y * tumble * (0.3 + 0.7 * rnd(ts)) + rnd(ts) * 6.2831853;
		float c = cos(ang);
		float sn = sin(ang);
		float ic = 1.0 - c;
		mat3 r = mat3(
			vec3(c + axis.x * axis.x * ic, axis.y * axis.x * ic + axis.z * sn, axis.z * axis.x * ic - axis.y * sn),
			vec3(axis.x * axis.y * ic - axis.z * sn, c + axis.y * axis.y * ic, axis.z * axis.y * ic + axis.x * sn),
			vec3(axis.x * axis.z * ic + axis.y * sn, axis.y * axis.z * ic - axis.x * sn, c + axis.z * axis.z * ic));
		TRANSFORM[0].xyz = r[0] * sz;
		TRANSFORM[1].xyz = r[1] * sz;
		TRANSFORM[2].xyz = r[2] * sz;
	} else {
		TRANSFORM[0].xyz = vec3(sz, 0.0, 0.0);
		TRANSFORM[1].xyz = vec3(0.0, sz, 0.0);
		TRANSFORM[2].xyz = vec3(0.0, 0.0, sz);
	}
	if (flutter > 0.0) {
		float ph = CUSTOM.y * (2.0 + 3.0 * CUSTOM.z) + CUSTOM.x;
		VELOCITY.xz += vec2(sin(ph), cos(ph * 1.3)) * flutter * DELTA;
	}
	CUSTOM.x += spin * (CUSTOM.z - 0.5) * DELTA;
	COLOR = texture(color_ramp, vec2(t, 0.5)) * tint;
}
