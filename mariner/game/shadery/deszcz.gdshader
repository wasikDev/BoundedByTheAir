// Deszcz wokół kamery (SwiatPogoda.cs): jedna siatka kresek, bez cząstek na procesorze. Każda kreska ma stałe miejsce
// w powtarzającym się pudełku (3 rozmiary: krople bliskie, średnie i dalekie pasma), a pudełko jest przywiązane do świata
// i niesione wiatrem, więc deszcz mija kamerę tak, jak ona naprawdę leci lub idzie — bez skoków przy zmianie prędkości.
// Kreska = droga kropli w czasie „naświetlania” oka; nigdy cieńsza niż ~1 piksel, za to bledsza. Jak ocean: nie rysuje się
// w środku łodzi (ta sama maska kadłuba), więc z kabiny deszcz widać tylko za szybami i w otwartych lukach.
shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, blend_mix, shadows_disabled;

uniform vec3 kolor : source_color = vec3(0.7, 0.75, 0.8);
uniform float alfa = 0.3;
uniform float ilosc = 1.0;             // 0..1: jaka część kresek pada
uniform vec3 przes = vec3(0.0);        // dryf deszczu względem kamery (modulo najmniejsza wspólna wielokrotność pudełek)
uniform vec3 pred = vec3(0.0, -9.0, 0.0);   // prędkość kropli względem kamery [m/s]
uniform bool kadlub_jest = false;
uniform mat4 kadlub_odwr = mat4(1.0);
uniform sampler2D kadlub_w : filter_linear, repeat_disable;
uniform vec4 kadlub_zakres = vec4(0.0, 1.0, 0.0, 1.0);
uniform vec2 kadlub_rozm = vec2(1.0);

const float BOK[3] = { 10.0, 30.0, 90.0 };
const float SZER[3] = { 0.0022, 0.0035, 0.012 };
const float KRYCIE[3] = { 1.0, 0.9, 0.55 };

varying float kr;

void vertex() {
	// VERTEX = miejsce w pudełku 0..1, UV = (−1..1 w poprzek, −1..1 wzdłuż), UV2 = (rozmiar 0..2, los)
	int w = int(UV2.x + 0.5);
	float L = BOK[w];
	vec3 c = (fract(VERTEX + przes / L) - 0.5) * L;
	float v = max(length(pred), 0.1);
	vec3 os = pred / v;
	float dl = clamp(v * 0.014, 0.10, 1.3) * (w == 2 ? 1.6 : 1.0) * (0.7 + 0.6 * fract(UV2.y * 7.0));
	vec3 p = c + os * UV.y * dl * 0.5;
	float odl = length(p);
	vec3 bok = cross(os, normalize(p + vec3(1e-4)));
	float sk = length(bok);                 // kreska lecąca wprost w oko skraca się do punktu
	bok = sk > 1e-3 ? bok / sk : vec3(1.0, 0.0, 0.0);
	float piks = odl * 1.4 / (VIEWPORT_SIZE.y * abs(PROJECTION_MATRIX[1][1]));
	float szer = max(SZER[w], piks);
	p += bok * UV.x * szer;
	// gaśnie przy samej kamerze (nie przecina oka) i przy ściankach pudełka
	float r = length(c) / (L * 0.5);
	kr = KRYCIE[w] * min(SZER[w] / szer * 2.0, 1.0) * smoothstep(0.5, 1.4, length(c)) * (1.0 - smoothstep(0.75, 1.0, r));
	if (w > 0) kr *= smoothstep(0.25, 0.45, r);   // bliżej padają kreski z mniejszego pudełka
	if (UV2.y > ilosc || kr < 0.004) { p = vec3(0.0, 0.0, 1e6); kr = 0.0; }
	VERTEX = p;
}

void fragment() {
	if (kadlub_jest) {
		vec3 sw = (INV_VIEW_MATRIX * vec4(VERTEX, 1.0)).xyz;
		vec3 m = (kadlub_odwr * vec4(sw, 1.0)).xyz;
		vec2 t = (m.zy - kadlub_zakres.xz) / (kadlub_zakres.yw - kadlub_zakres.xz);
		if (all(greaterThanEqual(t, vec2(0.0))) && all(lessThanEqual(t, vec2(1.0)))) {
			vec2 uv = (t * (kadlub_rozm - 1.0) + 0.5) / kadlub_rozm;
			float w = texture(kadlub_w, uv).g;
			if (w > 0.05 && abs(m.x) < w + 0.08) discard;
		}
	}
	ALBEDO = kolor;
	ALPHA = alfa * kr * (1.0 - UV.x * UV.x) * (1.0 - UV.y * UV.y);
}
