#[compute]
#version 450
// Ocean FFT, krok 4: kolejny poziom mipmapy (średnia 2×2, kafel się powtarza).
layout(local_size_x = 8, local_size_y = 8, local_size_z = 1) in;
layout(set = 0, binding = 0, rgba16f) uniform restrict readonly image2D zrodlo;
layout(set = 0, binding = 1, rgba16f) uniform restrict writeonly image2D cel;
layout(push_constant, std430) uniform Par { float waga; float _a, _b, _c; } par;   // (Godot wymaga stałych, gdy poprzedni krok je miał)
void main() {
	ivec2 id = ivec2(gl_GlobalInvocationID.xy);
	ivec2 r = imageSize(cel);
	if (id.x >= r.x || id.y >= r.y) return;
	ivec2 s = id * 2;
	vec4 v = imageLoad(zrodlo, s) + imageLoad(zrodlo, s + ivec2(1, 0)) + imageLoad(zrodlo, s + ivec2(0, 1)) + imageLoad(zrodlo, s + ivec2(1, 1));
	imageStore(cel, id, v * par.waga);
}
