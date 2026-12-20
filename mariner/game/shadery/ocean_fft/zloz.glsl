#[compute]
#version 450
// Ocean FFT, krok 3: z wyników odwrotnych FFT składa mapy dla shadera oceanu.
//   przesuniecie (rgba16f): dx, dy, dz, piana (zanikająca w czasie, z jakobianu)
//   nachylenie   (rgba16f): dh/dx, dh/dz (po przesunięciu poziomym), jakobian, 0
layout(local_size_x = 8, local_size_y = 8, local_size_z = 1) in;

layout(set = 0, binding = 0, rgba32f) uniform restrict readonly image2DArray dane_a;
layout(set = 0, binding = 1, rgba32f) uniform restrict readonly image2DArray dane_b;
layout(set = 0, binding = 2, rgba16f) uniform restrict image2D przesuniecie[2];   // kaskady (osobne tekstury z mipmapami)
layout(set = 0, binding = 3, rgba16f) uniform restrict writeonly image2D nachylenie[2];

layout(push_constant, std430) uniform Par {
	vec4 chop;       // współczynnik poziomego przesunięcia (λ) dla kaskad
	float dt;        // krok czasu od poprzedniej klatki [s]
	float zanik;     // czas zaniku piany [s]
	float prog;      // jakobian, poniżej którego fala się łamie
	float _a;
} par;

void main() {
	ivec3 id = ivec3(gl_GlobalInvocationID);
	float zn = ((id.x + id.y) & 1) == 1 ? -1.0 : 1.0;   // widmo indeksowane od -N/2: przesunięcie fazy (-1)^(x+y)
	vec4 a = imageLoad(dane_a, id) * zn;
	vec4 b = imageLoad(dane_b, id) * zn;
	float l = par.chop[id.z];
	vec3 d = vec3(a.x * l, a.z, a.y * l);
	float jxx = 1.0 + l * a.w, jzz = 1.0 + l * b.z, jxz = l * b.w;
	float jak = jxx * jzz - jxz * jxz;
	vec2 sl = b.xy / max(vec2(jxx, jzz), vec2(0.25));
	float stara = id.z == 0 ? imageLoad(przesuniecie[0], id.xy).w : imageLoad(przesuniecie[1], id.xy).w;
	float nowa = clamp((par.prog - jak) * 2.5, 0.0, 1.0);
	float piana = max(stara * exp(-par.dt / par.zanik), nowa);
	if (id.z == 0) { imageStore(przesuniecie[0], id.xy, vec4(d, piana)); imageStore(nachylenie[0], id.xy, vec4(sl, jak, 0.0)); }
	else { imageStore(przesuniecie[1], id.xy, vec4(d, piana)); imageStore(nachylenie[1], id.xy, vec4(sl, jak, 0.0)); }
}
