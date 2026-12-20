// Ocean Pacyfiku.
//  - fale ≥ 3 m: Gerstner, te same co w fizyce (src/Sim/Srodowisko.cs) — obraz zgadza się z tym, co czuje kadłub;
//  - fale 6 cm … 3 m: widmo JONSWAP od wiatru, odwrotne FFT na GPU co klatkę (Gra/OceanFft.cs, shadery/ocean_fft/), dwie kaskady;
//  - nachylenia, których piksel już nie rozróżnia (daleko, z wysoka), przechodzą w chropowatość (Cox–Munk) — stąd szeroki
//    „szlak” słońca na wodzie i jasny, zamglony horyzont zamiast lustra;
//  - piana: łamiące się grzbiety (jakobian Gerstnera i FFT), białe grzywy wg wiatru (Monahan), smugi piany przy ≥ 7°B,
//    kilwater (ślad kadłuba z ostatnich ~40 s) i woda opływająca kadłub;
//  - rozproszenie światła w grzbietach fal pod słońce (turkus), odbicie nieba przez PBR Godota (F0 wody 0,02).
shader_type spatial;
render_mode cull_back, depth_draw_opaque, specular_schlick_ggx;

const int MAX_FAL = 16;
uniform vec4 fale_a[MAX_FAL];   // kier.x, kier.z, k, amplituda
uniform vec4 fale_b[MAX_FAL];   // omega, faza, przesunięcie poziome (S*A), 0
uniform int liczba_fal = 16;
uniform float czas = 0.0;
uniform vec2 przesuniecie = vec2(0.0);  // początek układu świata (pływający początek)
uniform vec3 kolor_glebi : source_color = vec3(0.03, 0.10, 0.19);
uniform vec3 kolor_rozproszenia : source_color = vec3(0.05, 0.42, 0.40);
uniform vec3 kolor_piany : source_color = vec3(0.90, 0.93, 0.94);
uniform sampler2D szum : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D szum_s : filter_linear_mipmap_anisotropic, repeat_enable;   // szum skalarny 0…1 (piana, plamy)
// krótkie fale z FFT (OceanFft.cs): warstwa = kaskada
uniform bool fft_jest = false;
uniform sampler2D fft_prz0 : filter_linear_mipmap_anisotropic, repeat_enable;    // kaskada 0 (24 m): dx, dy, dz, piana
uniform sampler2D fft_nach0 : filter_linear_mipmap_anisotropic, repeat_enable;   // dh/dx, dh/dz, jakobian
uniform sampler2D fft_nach1 : filter_linear_mipmap_anisotropic, repeat_enable;   // kaskada 1 (4 m)
uniform vec2 fft_kafel = vec2(24.0, 4.0);
uniform vec4 mss = vec4(0.008, 0.018, 0.002, 0.006);   // średni kwadrat nachylenia: kaskada 0, kaskada 1, fale fizyki, reszta < 6 cm
// pogoda i światło (SwiatPogoda.cs)
uniform float grzywy = 0.002;          // udział powierzchni z białymi grzywami (Monahan)
uniform float smugi = 0.0;             // smugi piany wzdłuż wiatru (≥ 7°B)
uniform vec2 wiatr_kier = vec2(-0.94, -0.34);   // kierunek, w którym biegną fale wiatrowe
uniform vec3 kier_slonca = vec3(0.0, 1.0, 0.0); // do słońca (w nocy do księżyca), świat
uniform vec3 kolor_slonca = vec3(1.0);          // kolor × energia światła kierunkowego
// maska kadłuba: woda nie jest rysowana w środku łodzi (świat -> układ modelu: X prawo, Y wysokość, Z stacja od nosa)
uniform bool kadlub_jest = false;
uniform mat4 kadlub_odwr = mat4(1.0);
uniform sampler2D kadlub_w : filter_linear, repeat_disable;   // R: półszerokość wnętrza [s, h]; G: to samo poszerzone o sąsiednie oczka
uniform bool kadlub_od_srodka = false;   // kamera w kadłubie: maska poszerzona (siatka 20 cm nie łapie obłych załamań dna)
uniform vec4 kadlub_zakres = vec4(0.0, 1.0, 0.0, 1.0);          // s0, s1, h0, h1 (środki skrajnych tekseli)
uniform vec2 kadlub_rozm = vec2(1.0);                            // liczba tekseli s, h
uniform float kadlub_v = 0.0;          // prędkość kadłuba względem wody [m/s] (piana na opływie)
// kilwater: punkty śladu (świat x, z, wiek [s], prędkość [m/s]) od najnowszego; prędkość 0 = przerwa (w powietrzu)
const int MAX_SLAD = 32;
uniform vec4 slad[MAX_SLAD];
uniform int slad_n = 0;
uniform vec3 slad_obszar = vec3(0.0, 0.0, -1.0);   // środek x, z i promień obszaru śladu (szybkie odrzucenie)
// cienie chmur (Sim/Pogoda.cs): pole chmur przesunięte wzdłuż promienia słońca do wysokości podstawy
uniform sampler2D pole_chmur : filter_linear, repeat_enable;
uniform float chmury_okres = 32000.0;
uniform vec2 chmury_dryf = vec2(0.0);
uniform float chmury_prog = 2.0;      // ≥ 1 = bez cieni
uniform float chmury_skala = 0.15;
uniform vec2 cien_przes = vec2(0.0);  // (kier. słońca xz / y) · wysokość podstawy
uniform float cien_sila = 0.0;        // 0 w nocy
uniform float wzburzenie = 0.0;       // 0 pasat 12 kt … 1 przy 28 kt
uniform float zachm = 0.0;            // pełna pokrywa: odbicie słońca i jasnego horyzontu przygaszone

varying vec2 p_sw;
varying float wys;
varying float odl;
varying float slonce_widac;   // 1 − cień chmury (dla bezpośredniego słońca w light())

void vertex() {
	vec3 w = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	vec2 p = w.xz + przesuniecie;
	odl = length(w.xz - CAMERA_POSITION_WORLD.xz);
	vec3 d = vec3(0.0);
	for (int i = 0; i < liczba_fal; i++) {
		vec4 a = fale_a[i]; vec4 b = fale_b[i];
		// krótkie fale wygaszane z odległością (brak aliasingu na rzadkiej siatce)
		float zanik = 1.0 - smoothstep(40.0 / a.z, 160.0 / a.z, odl);
		float th = a.z * dot(a.xy, p) - b.x * czas + b.y;
		d.x += b.z * a.x * cos(th) * zanik;
		d.z += b.z * a.y * cos(th) * zanik;
		d.y += a.w * sin(th) * zanik;
	}
	// FFT 1–3 m tylko blisko kamery (siatka ma tam oczka < 1 m); dalej same normalne
	if (fft_jest) d += textureLod(fft_prz0, p / fft_kafel.x, 0.0).xyz * (1.0 - smoothstep(15.0, 45.0, odl));
	VERTEX += d;
	p_sw = p;
	wys = d.y;
}

float hash12(vec2 p) {
	vec3 p3 = fract(vec3(p.xyx) * 0.1031);
	p3 += dot(p3, p3.yzx + 33.33);
	return fract((p3.x + p3.y) * p3.z);
}

// odległość punktu q od odcinka ab; u = parametr rzutu, lat = odległość ze znakiem (w lewo +)
float odcinek(vec2 q, vec2 a, vec2 b, out float u, out float lat) {
	vec2 ab = b - a;
	float l2 = max(dot(ab, ab), 1e-4);
	u = clamp(dot(q - a, ab) / l2, 0.0, 1.0);
	vec2 r = q - (a + ab * u);
	lat = (ab.x * (q - a).y - ab.y * (q - a).x) / sqrt(l2);
	return length(r);
}

void fragment() {
	vec3 sw = (INV_VIEW_MATRIX * vec4(VERTEX, 1.0)).xyz;
	float przyKadlubie = 0.0;
	if (kadlub_jest) {
		vec3 m = (kadlub_odwr * vec4(sw, 1.0)).xyz;
		vec2 t = (m.zy - kadlub_zakres.xz) / (kadlub_zakres.yw - kadlub_zakres.xz);
		if (t.x >= -0.02 && t.x <= 1.0 && t.y >= 0.0 && t.y <= 1.0) {
			vec2 uv = (clamp(t, 0.0, 1.0) * (kadlub_rozm - 1.0) + 0.5) / kadlub_rozm;
			vec2 ww = texture(kadlub_w, uv).rg;
			float w = kadlub_od_srodka ? ww.g : ww.r;
			if (t.x >= 0.0 && w > 0.05 && abs(m.x) < w + (kadlub_od_srodka ? 0.06 : 0.015)) discard;   // poszycie ~1–2 cm za wnętrzem; od środka zapas na obłość burt
			// woda przy burcie: piana opływu (pas ~0,3–1,5 m, szerszy z prędkością; przy dziobie i redanie najwięcej)
			if (w > 0.05) {
				float poza = abs(m.x) - w;
				float pas = 0.3 + 1.2 * clamp(kadlub_v / 25.0, 0.0, 1.0);
				przyKadlubie = (1.0 - smoothstep(0.0, pas, poza)) * clamp(0.12 + kadlub_v / 8.0, 0.0, 1.0);
			}
		}
	}
	vec2 p = p_sw;
	// --- fale fizyki: nachylenie i jakobian (łamanie grzbietów); nachylenia wygaszone z odległością idą w chropowatość ---
	float dx = 0.0, dz = 0.0, jakobian = 1.0, stracone = 0.0;
	float slad_px = length(fwidth(p));   // metry na piksel
	for (int i = 0; i < liczba_fal; i++) {
		vec4 a = fale_a[i]; vec4 b = fale_b[i];
		// nachylenie fali widać, dopóki piksel jest mniejszy od ~1/4 jej długości (z wysoka widać fale 10–40 m)
		float lam = 6.2832 / a.z;
		float zanik = 1.0 - smoothstep(lam * 0.12, lam * 0.3, slad_px);
		float th = a.z * dot(a.xy, p) - b.x * czas + b.y;
		float c = cos(th) * a.w * a.z * zanik;
		dx += a.x * c;
		dz += a.y * c;
		jakobian -= b.z * a.z * sin(th) * zanik;
		stracone += 0.5 * a.w * a.w * a.z * a.z * (1.0 - zanik);
	}
	// --- krótkie fale (FFT): mipmapy uśredniają to, czego piksel nie rozróżni; brakujące nachylenie → chropowatość ---
	vec2 slope = vec2(dx, dz);
	float pianaFft = 0.0;
	if (fft_jest) {
		vec3 n0 = texture(fft_nach0, p / fft_kafel.x).xyz;
		vec3 n1 = texture(fft_nach1, p / fft_kafel.y).xyz;
		// widoczna część pasma: kaskada znika, gdy piksel jest większy od ćwierci najdłuższej fali pasma
		float v0 = 1.0 - smoothstep(0.08, 0.75, slad_px);
		float v1 = 1.0 - smoothstep(0.015, 0.25, slad_px);
		slope += n0.xy * v0 + n1.xy * v1;
		stracone += mss.x * (1.0 - v0) + mss.y * (1.0 - v1);
		pianaFft = texture(fft_prz0, p / fft_kafel.x).w * v0;
	} else {
		// bez RenderingDevice (OpenGL): dawna faktura z szumu
		float bliz = 1.0 - smoothstep(200.0, 4000.0, odl);
		vec3 n1 = texture(szum, p * 0.035 + vec2(czas * 0.011, czas * 0.007)).xyz * 2.0 - 1.0;
		vec3 n2 = texture(szum, p * 0.0945 + vec2(-czas * 0.017, czas * 0.013)).xyz * 2.0 - 1.0;
		slope -= (n1.xy + n2.xy * 0.6) * 0.15 * bliz;
		stracone += (mss.x + mss.y) * (1.0 - bliz);
	}
	vec3 n = normalize(vec3(-slope.x, 1.0, -slope.y));
	NORMAL = normalize((VIEW_MATRIX * vec4(n, 0.0)).xyz);

	// --- piana ---
	float hs = 0.0;   // przybliżona wysokość znacząca z amplitud (do skali grzbietów)
	for (int i = 0; i < liczba_fal; i++) hs += fale_a[i].w * fale_a[i].w;
	hs = 4.0 * sqrt(hs * 0.5);
	float grzbiet = clamp(wys / max(hs * 0.5, 0.05), -1.0, 1.5);   // −1 dolina … 1 grzbiet
	// 1) grzbiety fal fizyki, które się zaginają
	float piana = smoothstep(0.80 + 0.22 * wzburzenie, 0.55, jakobian);
	// 2) białe grzywy: rzadkie, krótko żyjące plamy (2–6 m, wydłużone wzdłuż grzbietu), losowane w komórkach siatki,
	//    która dryfuje z falą; udział powierzchni = grzywy (Monahan), za grzywą blednący placek piany (~3× dłużej)
	float grzywa = 0.0;
	{
		vec2 wk0 = normalize(wiatr_kier);
		mat2 obr = mat2(wk0, vec2(-wk0.y, wk0.x));            // x: wzdłuż wiatru, y: w poprzek
		vec2 q = transpose(obr) * (p - wiatr_kier * czas * 5.0);
		// szumy poza rozgałęzieniem (pochodne do mipmap muszą być liczone w całej grupie pikseli)
		float br = texture(szum_s, p * 0.27).r;
		float koron = smoothstep(0.35, 0.7, texture(szum_s, p * 0.85).r * 0.7 + texture(szum_s, p * 2.6).r * 0.3);
		for (int s = 0; s < 2; s++) {
			float kom = s == 0 ? 14.0 : 9.0;
			vec2 qq = q / kom + (s == 0 ? vec2(0.0) : vec2(0.37, 0.61));
			vec2 c = floor(qq);
			vec2 f = fract(qq);
			float h1 = hash12(c + float(s) * 17.0);
			float okres = 9.0 + 6.0 * h1;
			float tt = czas / okres + h1 * 7.0;
			float cykl = floor(tt);
			float faza = fract(tt);
			float h2 = hash12(c + cykl * 3.1 + 5.0);
			// prawdopodobieństwo komórki tak, by średnio pokryć „grzywy” (plama + placek ok. 0,13 komórki przy pełnym rozmiarze)
			float pr = clamp(grzywy * (s == 0 ? 4.0 : 3.0) / 0.13, 0.0, 0.95);
			if (h2 < pr) {
				vec2 sr = vec2(0.25) + 0.5 * vec2(hash12(c + cykl + 11.0), hash12(c - cykl + 23.0));
				vec2 d = (f - sr) * kom;
				float roz = (0.8 + 1.6 * hash12(c + cykl * 1.7)) * (1.0 + 0.7 * wzburzenie);   // 1–4 m, przy 7°B do ~7 m
				// grzbiet: pas w poprzek wiatru (wydłużony 2:1), potem rozlewa się i blednie; brzeg rozmyty szumem
				float wiek = faza * okres;
				float aktywna = 1.0 - smoothstep(0.8, 3.0, wiek);
				float r2 = (d.x * d.x * 4.0 + d.y * d.y) / (roz * roz * (1.0 + wiek * 0.3)) * (0.55 + 0.9 * br);
				float rdzen = exp(-r2 * 2.5) * aktywna;                       // biały, gęsty rdzeń łamiącej się fali
				float placek = exp(-r2 * 1.2) * exp(-wiek / 3.5) * 0.55;       // rozlewająca się, blednąca piana
				float plam = (rdzen * (0.6 + 0.4 * koron) + placek * koron) * smoothstep(0.0, 0.3, wiek);
				grzywa = max(grzywa, plam);
			}
		}
	}
	// 3) smugi wzdłuż wiatru (od ~22 kt): szum rozciągnięty wzdłuż kierunku wiatru
	vec2 wk = normalize(wiatr_kier);
	float koronkaS = smoothstep(0.3, 0.65, texture(szum_s, p * 0.5).r);
	// smugi: wąskie (~1 m) pasma co kilka–kilkanaście metrów, długie na dziesiątki metrów; poszarpane drugą skalą szumu
	vec2 ps = vec2(dot(p, wk) * 0.0025, dot(p, vec2(-wk.y, wk.x)) * 0.02);
	float sg = texture(szum_s, ps).r;
	float smuga = (1.0 - smoothstep(0.008, 0.03, abs(sg - 0.5))) * smoothstep(0.3, 0.7, texture(szum_s, p * 0.06).r) * koronkaS * smugi * 0.6;
	// 4) kilwater i woda przy kadłubie
	float kil = 0.0;
	float koronka = texture(szum_s, p * 0.35).r * 0.6 + texture(szum_s, p * 1.3).r * 0.4;   // piana kilwateru to koronka
	if (slad_n > 1 && distance(p, slad_obszar.xy) < slad_obszar.z) {
		for (int i = 0; i < MAX_SLAD - 1; i++) {
			if (i >= slad_n - 1) break;
			vec4 a = slad[i], b = slad[i + 1];
			if (a.w <= 0.5 || b.w <= 0.5) continue;
			float u, lat;
			float dd = odcinek(p, a.xy, b.xy, u, lat);
			if (dd > 60.0) continue;
			float wiek = mix(a.z, b.z, u);
			float v = mix(a.w, b.w, u);
			// pas turbulentny za kadłubem: szerokość ~kadłub + rozpływ, zanika w ~40 s
			float szer = 2.0 + 0.08 * wiek * min(v, 12.0);
			float pas = exp(-dd * dd / (szer * szer)) * (0.2 + 0.6 * exp(-wiek / 5.0)) * exp(-wiek / 25.0) * clamp(v / 8.0, 0.25, 1.0);
			// ramiona fali Kelvina (19,5°) — tylko przy wolnym pływaniu i rozbiegu, przy ślizgu słabną
			float s = wiek * v;
			float ram = exp(-pow(abs(lat) - 0.354 * s, 2.0) / (1.0 + 0.3 * wiek)) * exp(-wiek / 12.0) * clamp(v / 4.0, 0.0, 1.0) * 0.6;
			kil = max(kil, max(pas, ram * step(dd, 0.36 * s + 3.0)));
		}
		kil = kil * smoothstep(0.42, 0.62, koronka + 0.25 * kil) * 1.2;
	}
	float drobna = texture(szum_s, p * 0.33 + czas * 0.01).r;
	piana = max(piana * smoothstep(0.35, 0.7, drobna), 0.0);
	float stat = max(grzywa * smoothstep(0.15, 0.5, drobna + 0.1 + 0.3 * grzywa), smuga * 0.6);
	// daleko piksel obejmuje wiele grzyw: zamiast progowania (białe kreski na horyzoncie) średnie pokrycie
	float daleko = smoothstep(1.2, 6.0, slad_px);
	stat = mix(stat, grzywy * 1.8 + smugi * 0.15, daleko);
	piana = mix(piana, 0.0, daleko);
	piana = max(piana, stat);
	piana = max(piana, pianaFft * 0.35 * clamp(wzburzenie * 2.0, 0.0, 1.0));
	piana = max(piana, kil);
	piana = max(piana, przyKadlubie * smoothstep(0.2, 0.55, drobna + 0.2));
	piana = clamp(piana, 0.0, 1.0);

	// --- kolor wody: ciemny granat głębi, turkus rozproszony w grzbietach pod słońce ---
	float duze = texture(szum_s, p * 0.0011).r;   // duże plamy (wiatr, prądy) — łamią powtarzalność z wysoka
	vec3 kol = kolor_glebi * (1.0 + (duze - 0.5) * 0.25);
	kol *= 1.0 - 0.30 * wzburzenie;   // pod burzą morze ciemniejsze, szarozielone
	kol = mix(kol, vec3(0.03, 0.06, 0.07), 0.35 * wzburzenie);
	ALBEDO = mix(kol, kolor_piany, piana);
	float cien = 0.0;
	if (cien_sila > 0.0 && chmury_prog < 1.0) {
		float v = texture(pole_chmur, (p + cien_przes - chmury_dryf * czas) / chmury_okres).r;
		cien = smoothstep(0.0, 0.3, clamp((v - chmury_prog) / max(chmury_skala, 0.03), 0.0, 1.0)) * cien_sila;
	}
	slonce_widac = 1.0 - cien;
	// rozproszenie pod powierzchnią: światło przechodzi przez cienki grzbiet fali na wprost patrzącego (pod słońce)
	vec3 V = normalize(CAMERA_POSITION_WORLD - sw);
	vec3 L = normalize(kier_slonca);
	vec2 lh = normalize(L.xz + vec2(1e-4));
	float podSlonce = pow(clamp(dot(-normalize(V.xz + vec2(1e-4)), lh), 0.0, 1.0), 4.0) * smoothstep(-0.05, 0.25, L.y);
	float rozp = (0.9 * clamp(grzbiet, 0.0, 1.0) * podSlonce * pow(clamp(0.5 - 0.5 * dot(L, n), 0.0, 1.0), 2.0)
				 + 0.10 * pow(clamp(dot(V, n), 0.0, 1.0), 2.0) * clamp(L.y, 0.0, 1.0)) * (1.0 - piana) * (1.0 - 0.8 * cien);
	EMISSION = kolor_rozproszenia * kolor_slonca * rozp * 0.35;
	// --- chropowatość: nachylenia nierozróżnione (Cox–Munk) → szerokość odbicia; α_GGX ≈ √mss, roughness = √α ---
	float m2 = stracone + mss.w + 0.0003;
	ROUGHNESS = clamp(sqrt(sqrt(m2)), 0.05, 0.75) + piana * 0.5 + 0.08 * zachm;
	METALLIC = 0.0;
	// F0 wody 0,02 (n = 1,33): w Godocie F0 = 0,16·specular² — to odbicie nieba; słońce liczy light() z cieniem chmur
	SPECULAR = 0.354 * (1.0 - piana);
}

// Bezpośrednie światło (słońce / księżyc): Lambert dla piany i toni, GGX z Fresnelem wody; w cieniu chmury bez słońca.
// Odbicie nieba (radiancja Sky) liczy Godot z SPECULAR i ROUGHNESS.
void light() {
	float nl = clamp(dot(NORMAL, LIGHT), 0.0, 1.0);
	float vis = ATTENUATION * slonce_widac;
	DIFFUSE_LIGHT += LIGHT_COLOR * nl * vis / PI;
	vec3 h = normalize(LIGHT + VIEW);
	float nh = clamp(dot(NORMAL, h), 0.0, 1.0), nv = clamp(dot(NORMAL, VIEW), 1e-3, 1.0), vh = clamp(dot(VIEW, h), 0.0, 1.0);
	float a = max(ROUGHNESS * ROUGHNESS, 0.002), a2 = a * a;
	float dd = nh * nh * (a2 - 1.0) + 1.0;
	float D = a2 / (dd * dd);                         // GGX bez 1/π (LIGHT_COLOR w Godocie zawiera π)
	float k = a * 0.5;
	float G = 0.25 / ((nl * (1.0 - k) + k) * (nv * (1.0 - k) + k));   // Smith-Schlick / (4 nl nv)
	float F = 0.02 + 0.98 * pow(1.0 - vh, 5.0);
	SPECULAR_LIGHT += LIGHT_COLOR * nl * vis * D * G * F * (1.0 - smoothstep(0.3, 0.9, ROUGHNESS - 0.4));
}
