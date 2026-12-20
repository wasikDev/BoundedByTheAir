#[compute]
#version 450
// Ocean FFT, krok 1: widmo w chwili t (Tessendorf). h~(k,t) = h0(k) e^{iωt} + conj(h0(-k)) e^{-iωt}.
// Z widma powstają 4 pary pól rzeczywistych upakowane jako A + iB (oba pola rzeczywiste => jedno odwrotne FFT na parę):
//   widmo_a.xy = (Dx, Dz)  widmo_a.zw = (h, dDx/dx)  widmo_b.xy = (dh/dx, dh/dz)  widmo_b.zw = (dDz/dz, dDx/dz)
layout(local_size_x = 8, local_size_y = 8, local_size_z = 1) in;

layout(set = 0, binding = 0, rgba32f) uniform restrict readonly image2DArray h0;
layout(set = 0, binding = 1, rgba32f) uniform restrict writeonly image2DArray widmo_a;
layout(set = 0, binding = 2, rgba32f) uniform restrict writeonly image2DArray widmo_b;

layout(push_constant, std430) uniform Par {
	vec4 dlugosc;   // długość kafla kaskad [m]
	float czas;
	float n;
	float _a, _b;
} par;

vec2 mul(vec2 a, vec2 b) { return vec2(a.x * b.x - a.y * b.y, a.x * b.y + a.y * b.x); }
vec2 razyI(vec2 a) { return vec2(-a.y, a.x); }

void main() {
	ivec3 id = ivec3(gl_GlobalInvocationID);
	int N = int(par.n);
	float L = par.dlugosc[id.z];
	vec2 k = (vec2(id.xy) - float(N / 2)) * (6.28318530718 / L);
	float kl = max(length(k), 1e-6);
	float w = sqrt(9.81 * kl + 7.2e-5 * kl * kl * kl);   // grawitacja + napięcie powierzchniowe (σ/ρ)
	vec4 h = imageLoad(h0, id);
	float th = w * par.czas;
	vec2 e = vec2(cos(th), sin(th));
	vec2 ht = mul(h.xy, e) + mul(h.zw, vec2(e.x, -e.y));
	vec2 ik_x = razyI(ht) * k.x, ik_z = razyI(ht) * k.y;      // i kx h, i kz h
	vec2 dx = ik_x / kl, dz = ik_z / kl;                       // przesunięcia poziome: i k/|k| h (grzbiet się zaostrza, jak u Gerstnera)
	vec2 dxdx = -ht * (k.x * k.x / kl), dzdz = -ht * (k.y * k.y / kl), dxdz = -ht * (k.x * k.y / kl);
	// pary A + iB
	imageStore(widmo_a, id, vec4(dx + razyI(dz), ht + razyI(dxdx)));
	imageStore(widmo_b, id, vec4(ik_x + razyI(ik_z), dzdz + razyI(dxdz)));
}
