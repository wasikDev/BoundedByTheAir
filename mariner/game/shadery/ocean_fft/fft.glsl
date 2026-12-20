#[compute]
#version 450
// Ocean FFT, krok 2: odwrotne FFT 128 punktów w pamięci wspólnej, jeden wiersz (albo kolumna) na grupę.
// Dwa obrazy, w każdym dwie liczby zespolone na teksel (rg, ba) — cztery transformaty naraz.
#define N 128
#define LOGN 7
layout(local_size_x = N, local_size_y = 1, local_size_z = 1) in;

layout(set = 0, binding = 0, rgba32f) uniform restrict image2DArray dane_a;
layout(set = 0, binding = 1, rgba32f) uniform restrict image2DArray dane_b;

layout(push_constant, std430) uniform Par {
	float kolumny;   // 0 = wiersze, 1 = kolumny
	float _a, _b, _c;
} par;

shared vec4 buf[2][2][N];   // [ping-pong][obraz][indeks]

vec2 mul(vec2 a, vec2 b) { return vec2(a.x * b.x - a.y * b.y, a.x * b.y + a.y * b.x); }

uint odwroc(uint i) { return bitfieldReverse(i) >> (32 - LOGN); }

void main() {
	uint i = gl_LocalInvocationID.x;
	uint linia = gl_WorkGroupID.y;
	int warstwa = int(gl_WorkGroupID.z);
	bool kol = par.kolumny > 0.5;
	ivec3 zrodlo = kol ? ivec3(linia, odwroc(i), warstwa) : ivec3(odwroc(i), linia, warstwa);
	buf[0][0][i] = imageLoad(dane_a, zrodlo);
	buf[0][1][i] = imageLoad(dane_b, zrodlo);
	barrier();
	uint p = 0;
	for (uint s = 1; s <= LOGN; s++) {
		uint pol = 1u << (s - 1);
		uint j = i & (2u * pol - 1u);
		uint baza = i - j;
		uint m = j & (pol - 1u);
		float kat = 3.14159265359 * float(m) / float(pol);   // odwrotne: e^{+i 2π m / 2pol}
		vec2 tw = vec2(cos(kat), sin(kat));
		uint g = baza + m, d = baza + m + pol;
		float zn = j < pol ? 1.0 : -1.0;
		for (int o = 0; o < 2; o++) {
			vec4 a = buf[p][o][g], b = buf[p][o][d];
			vec4 bw = vec4(mul(b.xy, tw), mul(b.zw, tw));
			buf[1 - p][o][i] = a + zn * bw;
		}
		p = 1 - p;
		barrier();
	}
	ivec3 cel = kol ? ivec3(linia, i, warstwa) : ivec3(i, linia, warstwa);
	imageStore(dane_a, cel, buf[p][0][i]);
	imageStore(dane_b, cel, buf[p][1][i]);
}
