// Obróbka obrazu po scenie 3D (pod interfejsem): korekcja barwna w stylu
// taśmy z epoki, winieta, ziarno, aberracja chromatyczna, rozmycie ruchu
// głowy, szron na brzegach widoku i opcjonalny filtr kroniki filmowej.
// Każdy efekt ma własną siłę (0 = wyłączony), ustawia ją CinematicLook.
shader_type canvas_item;
render_mode unshaded;

uniform sampler2D screen_tex : hint_screen_texture, filter_linear_mipmap, repeat_disable;

uniform float grade = 1.0;          // korekcja barwna (split toning, krzywa)
uniform float vignette = 0.6;
uniform float grain = 0.35;
uniform float aberration = 0.3;
uniform vec2 blur_dir = vec2(0.0);  // rozmycie ruchu [UV na klatkę]
uniform float frost = 0.0;          // szron 0..1
uniform float newsreel = 0.0;       // kronika 0..1
uniform float shock = 0.0;          // chwilowy wstrząs po trafieniu 0..1
uniform float time_s = 0.0;

float hash12(vec2 p) {
	vec3 p3 = fract(vec3(p.xyx) * 0.1031);
	p3 += dot(p3, p3.yzx + 33.33);
	return fract((p3.x + p3.y) * p3.z);
}

float vnoise(vec2 p) {
	vec2 i = floor(p);
	vec2 f = fract(p);
	vec2 u = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash12(i), hash12(i + vec2(1.0, 0.0)), u.x),
			mix(hash12(i + vec2(0.0, 1.0)), hash12(i + vec2(1.0, 1.0)), u.x), u.y);
}

float fbm(vec2 p) {
	float a = 0.5;
	float s = 0.0;
	for (int i = 0; i < 5; i++) {
		s += a * vnoise(p);
		p = p * 2.03 + vec2(17.1, 9.2);
		a *= 0.5;
	}
	return s;
}

// Szron: drobne, pierzaste kryształki (szum wysokiej częstotliwości
// z progiem), gęstsze w rogach.
float frost_pattern(vec2 uv, float aspect) {
	vec2 p = vec2(uv.x * aspect, uv.y);
	float big = fbm(p * 4.0);
	float fine = fbm(p * 38.0 + big * 2.0);
	float feather = smoothstep(0.45, 0.75, fine);
	return clamp(feather * 0.75 + big * 0.35, 0.0, 1.0);
}

vec3 sample_ca(vec2 uv, vec2 c, float amt) {
	vec2 d = (uv - c) * amt;
	float r = textureLod(screen_tex, uv + d, 0.0).r;
	float g = textureLod(screen_tex, uv, 0.0).g;
	float b = textureLod(screen_tex, uv - d, 0.0).b;
	return vec3(r, g, b);
}

void fragment() {
	vec2 uv = SCREEN_UV;
	vec2 c = vec2(0.5);
	float aspect = SCREEN_PIXEL_SIZE.y / SCREEN_PIXEL_SIZE.x;
	vec2 dc = (uv - c) * vec2(aspect, 1.0);
	float r2 = dot(dc, dc);

	// Szron: tylko przy brzegach i w rogach (szkło gogli / okna), lekko
	// rozmywa obraz pod lodem.
	float edge = smoothstep(0.52, 0.9, length(dc * vec2(0.78, 1.0)));
	float fpat = frost_pattern(uv, aspect);
	float fmask = clamp(frost * edge * (0.35 + 1.1 * fpat), 0.0, 1.0);
	vec2 warp = (vec2(vnoise(uv * 60.0), vnoise(uv * 60.0 + 7.0)) - 0.5) * 0.006 * fmask;

	// Aberracja rośnie ku brzegom (soczewka gogli / szkło okna).
	float ca = aberration * 0.006 * r2 * 4.0 + shock * 0.004;
	vec3 col;
	float blen = length(blur_dir);
	if (blen > 0.0005) {
		col = vec3(0.0);
		for (int i = 0; i < 8; i++) {
			float t = float(i) / 7.0 - 0.5;
			col += sample_ca(uv + warp + blur_dir * t, c, ca);
		}
		col /= 8.0;
	} else {
		col = sample_ca(uv + warp, c, ca);
	}
	if (fmask > 0.01) {
		vec3 soft = textureLod(screen_tex, uv + warp, 2.5 * fmask).rgb;
		col = mix(col, soft, smoothstep(0.0, 0.6, fmask));
	}

	// Korekcja barwna: chłodne cienie, ciepłe światła, lekko uniesiona czerń
	// (negatyw z epoki nie daje czystej czerni), przytłumiona nasycenie.
	float lum = dot(col, vec3(0.2126, 0.7152, 0.0722));
	vec3 graded = col;
	// Jak R88: cienie w stronę szarozielonej / turkusowej, światła brzoskwiniowe.
	vec3 shadow_tint = vec3(0.94, 1.0, 0.99);
	vec3 high_tint = vec3(1.04, 0.99, 0.92);
	graded *= mix(shadow_tint, high_tint, smoothstep(0.05, 0.6, lum));
	graded = mix(vec3(lum), graded, 0.94);
	// Czerń prawie czysta (ciemna kabina jak na zrzutach referencyjnych).
	graded = graded * 0.99 + 0.004;
	graded = mix(graded, graded * graded * (3.0 - 2.0 * graded), 0.3);  // łagodna krzywa S
	col = mix(col, graded, grade);

	// Szron nad obrazem: mleczna biel z niebieskawym połyskiem żyłek.
	vec3 ice = mix(vec3(0.86, 0.9, 0.93), vec3(0.97, 0.98, 1.0), fpat);
	col = mix(col, ice, fmask * 0.5);

	// Kronika: czerń-biel w ciepłym tonie, migotanie, rysy, mocne ziarno.
	if (newsreel > 0.0) {
		float l = dot(col, vec3(0.3, 0.59, 0.11));
		float flick = 1.0 + (hash12(vec2(floor(time_s * 24.0), 3.0)) - 0.5) * 0.08;
		vec3 mono = vec3(l) * vec3(1.04, 0.98, 0.88) * flick;
		mono = (mono - 0.5) * 1.15 + 0.5;
		float fr = floor(time_s * 24.0);
		float sx = hash12(vec2(fr, 1.0));
		float scratch = smoothstep(0.0012, 0.0, abs(uv.x - sx)) * step(0.6, hash12(vec2(fr, 2.0)));
		float dust = step(0.9985, hash12(floor(uv * vec2(320.0, 180.0)) + fr));
		mono = mix(mono, vec3(0.85), scratch * 0.5);
		mono = mix(mono, vec3(0.05), dust * 0.7);
		col = mix(col, mono, newsreel);
	}

	// Ziarno: najmocniejsze w półcieniach, zmienne co klatkę (24 kl./s jak taśma).
	float fr_g = floor(time_s * 24.0);
	float g = hash12(FRAGCOORD.xy * 0.71 + fr_g * 13.7) + hash12(FRAGCOORD.xy * 1.37 - fr_g * 7.1) - 1.0;
	float lum2 = dot(col, vec3(0.2126, 0.7152, 0.0722));
	float gw = 0.06 * (grain + newsreel * 0.6) * (1.0 - abs(lum2 - 0.45) * 1.3);
	col += g * max(gw, 0.0);

	// Winieta: naturalne przyciemnienie obiektywu / gogli.
	float v = smoothstep(0.95, 0.25, sqrt(r2) * (1.0 + 0.25 * newsreel));
	col *= mix(1.0, v, vignette * 0.75 + newsreel * 0.3);

	// Wstrząs: chwilowe pociemnienie i odbarwienie.
	col = mix(col, vec3(dot(col, vec3(0.33))) * 0.8, shock * 0.35);
	COLOR = vec4(max(col, vec3(0.0)), 1.0);
}
