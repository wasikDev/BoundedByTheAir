// Ocean Pacyfiku.
//  - fale ≥ 3 m: Gerstner, te same co w fizyce (src/Sim/Srodowisko.cs) — obraz zgadza się z tym, co czuje kadłub;
//  - fale 6 cm … 3 m: widmo JONSWAP od wiatru, odwrotne FFT na GPU co klatkę (Gra/OceanFft.cs, shadery/ocean_fft/), dwie kaskady;
//  - nachylenia, których piksel już nie rozróżnia (daleko, z wysoka), przechodzą w chropowatość (Cox–Munk) — stąd szeroki
//    „szlak” słońca na wodzie i jasny, zamglony horyzont zamiast lustra;
//  - piana: łamiące się grzbiety (jakobian Gerstnera i FFT), białe grzywy wg wiatru (Monahan), smugi piany przy ≥ 7°B,
//    kilwater z mapy śladu (Gra/SladWody.cs: fala od burt i piana, która rwie się i gaśnie) i woda opływająca kadłub;
//  - odbicie samolotu z drugiej kamery (Gra/OdbicieSamolotu.cs), rozbite na nachyleniach fal;
//  - rozproszenie światła w grzbietach fal pod słońce (turkus);
//  - odbicie nieba z panoramy liczonej tymi samymi wzorami co niebo (SwiatPogoda.OdswiezPanorame), z odbiciem wody
//    wzburzonej wg Mobleya (1999) — zmierzch i jasne niebo nocy zostają w wodzie; bez panoramy (start) PBR Godota;
//  - iskrzenie słońca i księżyca: odbicie liczone jak suma pojedynczych drobnych ścianek fal (los Poissona na piksel),
//    średnio tyle samo światła co gładki szlak, ale w błyskach; przy gwiazdach rzadkie słabe iskry.
shader_type spatial;
render_mode cull_back, depth_draw_opaque, specular_schlick_ggx;

const int MAX_FAL = 16;
uniform vec4 fale_a[MAX_FAL];   // kier.x, kier.z, k, amplituda
uniform vec4 fale_b[MAX_FAL];   // omega, faza, przesunięcie poziome (S*A), 0
uniform int liczba_fal = 16;
// atole (Gra/Wyspy.cs, Sim/Atole.cs): R odległość od krawędzi rafy i lądu, G laguna, B odległość od brzegu lądu
// (0…1 = ±zasięg, + w środku); okno = (x0, z0, rozmiar) w świecie, rozmiar < 0 = brak
uniform sampler2D atol_mapa0 : filter_linear_mipmap, repeat_disable;
uniform sampler2D atol_mapa1 : filter_linear_mipmap, repeat_disable;
uniform vec3 atol_okno0 = vec3(0.0, 0.0, -1.0);
uniform vec3 atol_okno1 = vec3(0.0, 0.0, -1.0);
uniform vec2 fale_tl[MAX_FAL];   // tłumienie fali: x w lagunie, y na rafie (Atole.Tlumienie — te same liczby co fizyka)
const float ATOL_ZAS0 = 256.0, ATOL_ZAS1 = 2048.0;   // m (Wyspy.ZasiegMapy)
uniform vec3 kolor_laguny : source_color = vec3(0.035, 0.20, 0.33);
// dno i pochłanianie w płytkiej wodzie: kolory i współczynniki zgadnięte, dopasowane do zdjęć lotniczych Kwajalein (USGS)
uniform vec3 dno_piasek : source_color = vec3(0.62, 0.61, 0.48);
uniform vec3 dno_rafa : source_color = vec3(0.44, 0.37, 0.23);      // płaskowyż: glony i martwy koral
uniform vec3 dno_koral : source_color = vec3(0.26, 0.25, 0.19);     // głowy koralowe, skała plażowa
uniform vec3 kolor_plycizny : source_color = vec3(0.16, 0.56, 0.55);   // zgadnięte
uniform vec3 pochlanianie = vec3(0.60, 0.075, 0.060);               // 1/m, droga światła w dół i w górę razem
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
// mapa śladu (SladWody.cs): R świeża piana, G stara piana, B wysokość fali [m]; tekstura zawinięta co slad_okno.z metrów
uniform bool slad_mapa_jest = false;
uniform sampler2D slad_mapa : filter_linear_mipmap, repeat_enable;
uniform vec3 slad_okno = vec3(0.0, 0.0, 614.4);   // środek okna x, z (świat), bok [m]
// odbicie samolotu (OdbicieSamolotu.cs): obraz z kamery pod lustrem wody, przezroczysty poza samolotem
uniform bool odbicie_jest = false;
uniform sampler2D odbicie : filter_linear, repeat_disable;
uniform mat4 odbicie_vp = mat4(1.0);              // świat → obraz odbicia (−1…1)
uniform float odbicie_sila = 1.0;                 // zanik z odległością i wysokością
// bez RenderingDevice — kilwater: punkty śladu (świat x, z, wiek [s], prędkość [m/s]) od najnowszego; prędkość 0 = przerwa (w powietrzu)
const int MAX_SLAD = 32;
uniform vec4 slad[MAX_SLAD];
uniform int slad_n = 0;
uniform vec3 slad_obszar = vec3(0.0, 0.0, -1.0);   // środek x, z i promień obszaru śladu (szybkie odrzucenie)
// cienie chmur (Sim/Pogoda.cs): pole chmur przesunięte wzdłuż promienia słońca do wysokości podstawy
const int MAX_WYB = 8;
uniform vec4 wybuchy[MAX_WYB];     // x, z, promień końcowy [m], wiek [s]: plamy piany po wybuchach (Swiat.DodajPianeWybuchu)
uniform int wybuchy_n = 0;

uniform sampler2D pole_chmur : filter_linear, repeat_enable;
uniform float chmury_okres = 32000.0;
uniform vec2 chmury_dryf = vec2(0.0);
#include "res://shadery/front.gdshaderinc"
uniform vec2 cien_przes = vec2(0.0);  // (kier. słońca xz / y) · wysokość podstawy
uniform float cien_sila = 0.0;        // 0 w nocy
uniform float wzburzenie = 0.0;       // 0 pasat 12 kt … 1 przy 28 kt
uniform float zachm = 0.0;            // pełna pokrywa: odbicie słońca i jasnego horyzontu przygaszone
// odbicie nieba: panorama górnej półkuli (u = azymut / 2π, v = √(sin wysokości)), HDR liniowe
uniform bool niebo_pan_jest = false;
uniform sampler2D niebo_pan : filter_linear_mipmap, repeat_enable;
uniform float niebo_energia = 1.0;    // jak Environment.BackgroundEnergyMultiplier (błyskawice)
uniform float gwiazdy = 0.0;          // 0 dzień … 1 pełna noc bez chmur
// iskrzenie: gęstość drobnych ścianek (zmarszczek kapilarnych), które mogą odbić tarczę [1/m²] — wartość zgadnięta;
// kąt bryłowy tarczy słońca / księżyca (0,53°) [sr]
uniform float iskry_gestosc = 2000.0;
uniform float tarcza_sr = 6.8e-5;

varying vec2 p_sw;
varying float wys;
varying vec3 atol_w;   // atol() w wierzchołku (tłumienie fal)
varying float odl;
varying float slonce_widac;   // 1 − cień chmury (dla bezpośredniego słońca w light())
varying float iskra_u;        // los komórki (0…1) w bieżącym takcie migotania
varying float iskra_w;        // obwiednia błysku w takcie (średnio 1)
varying float iskra_pole;     // pole piksela na wodzie [m²]

// x: odległość od krawędzi twardego terenu [m], y: laguna 0…1, z: odległość od brzegu lądu [m] (+ w środku)
vec3 atol(vec2 p, float lod) {
	vec3 m = vec3(-ATOL_ZAS1, 0.0, -ATOL_ZAS1);
	if (atol_okno1.z > 0.0) {
		vec2 uv = (p - atol_okno1.xy) / atol_okno1.z;
		if (all(greaterThan(uv, vec2(0.0))) && all(lessThan(uv, vec2(1.0)))) {
			m = textureLod(atol_mapa1, uv, max(lod - 3.0, 0.0)).rgb;
			m.xz = (m.xz * 2.0 - 1.0) * ATOL_ZAS1;
		}
	}
	if (atol_okno0.z > 0.0) {
		vec2 uv = (p - atol_okno0.xy) / atol_okno0.z;
		vec2 q = abs(uv - 0.5);
		float w = 1.0 - smoothstep(0.42, 0.5, max(q.x, q.y));
		if (w > 0.0) {
			vec3 d = textureLod(atol_mapa0, uv, lod).rgb;
			d.xz = (d.xz * 2.0 - 1.0) * ATOL_ZAS0;
			// dokładna (16 m) przechodzi w zgrubną przy brzegu okna; dalej niż jej zasięg od brzegu liczy się tylko zgrubna
			m.y = mix(m.y, d.y, w);
			if (abs(d.x) < ATOL_ZAS0 * 0.98) m.x = mix(m.x, d.x, w);
			if (abs(d.z) < ATOL_ZAS0 * 0.98) m.z = mix(m.z, d.z, w);
		}
	}
	return m;
}

float tlumienie(int i, vec3 m) {
	float twarde = smoothstep(-8.0, 8.0, m.x);
	return mix(1.0 + m.y * (fale_tl[i].x - 1.0), fale_tl[i].y, twarde) * (1.0 - smoothstep(-6.0, 4.0, m.z));
}

// ile z mapy śladu widać w punkcie p (0 poza oknem)
float w_oknie_sladu(vec2 p) {
	vec2 q = abs(p - slad_okno.xy) / (slad_okno.z * 0.5);
	return 1.0 - smoothstep(0.86, 0.98, max(q.x, q.y));
}

void vertex() {
	vec3 w = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	vec2 p = w.xz + przesuniecie;
	odl = length(w.xz - CAMERA_POSITION_WORLD.xz);
	atol_w = atol(p, 0.0);
	vec3 d = vec3(0.0);
	for (int i = 0; i < liczba_fal; i++) {
		vec4 a = fale_a[i]; vec4 b = fale_b[i];
		// krótkie fale wygaszane z odległością (brak aliasingu na rzadkiej siatce)
		float zanik = (1.0 - smoothstep(40.0 / a.z, 160.0 / a.z, odl)) * tlumienie(i, atol_w);
		float th = a.z * dot(a.xy, p) - b.x * czas + b.y;
		d.x += b.z * a.x * cos(th) * zanik;
		d.z += b.z * a.y * cos(th) * zanik;
		d.y += a.w * sin(th) * zanik;
	}
	// FFT 1–3 m tylko blisko kamery (siatka ma tam oczka < 1 m); dalej same normalne
	if (fft_jest) d += textureLod(fft_prz0, p / fft_kafel.x, 0.0).xyz * (1.0 - smoothstep(15.0, 45.0, odl));
	if (slad_mapa_jest) {
		// siatka jest rzadsza niż mapa: poziom mipmapy wg odległości oczek (2 m przy kamerze, dalej 4,5 % odległości)
		float krok = 2.0 + 0.045 * odl;
		if (krok < 14.0) d.y += textureLod(slad_mapa, p / slad_okno.z, log2(krok / 0.6)).b * w_oknie_sladu(p);
	}
	VERTEX += d;
	p_sw = p;
	wys = d.y;
}

// odbicie samolotu widziane z punktu sw po odbiciu kierunku −V od normalnej n; a = zasłonięcie nieba
vec4 lustro(vec3 sw, vec3 V, vec3 n) {
	vec3 R = reflect(-V, n);
	R.y = abs(R.y) + 0.002;
	// jak daleko leci promień: do burty, jeśli w nią trafia, inaczej do wysokości skrzydła
	vec3 o = (kadlub_odwr * vec4(sw, 1.0)).xyz;
	vec3 r = (kadlub_odwr * vec4(R, 0.0)).xyz;
	float t = clamp((4.5 - o.y) / max(r.y, 0.05), 0.5, 60.0);
	if (o.x * r.x < 0.0 && abs(o.x) > 1.2) {
		float tb = (abs(o.x) - 1.2) / max(abs(r.x), 1e-3);
		vec3 b = o + r * tb;
		if (b.y < 4.5 && b.z > 0.0 && b.z < 24.0) t = tb;
	}
	vec4 c = odbicie_vp * vec4(sw + R * t, 1.0);
	if (c.w < 0.05) return vec4(0.0);
	vec2 uv = c.xy / c.w * 0.5 + 0.5;
	if (any(lessThan(uv, vec2(0.0))) || any(greaterThan(uv, vec2(1.0)))) return vec4(0.0);
	return textureLod(odbicie, vec2(uv.x, 1.0 - uv.y), 0.0);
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
				przyKadlubie = (1.0 - smoothstep(0.0, pas, poza)) * clamp(0.30 + kadlub_v / 8.0, 0.0, 1.0);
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
		float zanik = (1.0 - smoothstep(lam * 0.12, lam * 0.3, slad_px)) * tlumienie(i, atol_w);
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
	vec4 slad_w = vec4(0.0);
	if (slad_mapa_jest) {
		float wo = w_oknie_sladu(p);
		vec2 uvs = p / slad_okno.z;
		vec2 e = vec2(max(0.6, 0.5 * slad_px) / slad_okno.z, 0.0);
		slad_w = texture(slad_mapa, uvs) * wo;
		slope += vec2(texture(slad_mapa, uvs + e.xy).b - texture(slad_mapa, uvs - e.xy).b,
			texture(slad_mapa, uvs + e.yx).b - texture(slad_mapa, uvs - e.yx).b) / (2.0 * e.x * slad_okno.z) * wo;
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
	float babelki = 0.0;   // napowietrzona woda pod pianą: jaśniejsza, turkusowa
	if (slad_mapa_jest) {
		// świeża piana: prawie pełna, z ciemnymi rozdarciami; stara: koronka z żyłek, które cieńczeją i pękają
		// trzy skale obrócone względem siebie: kafel szumu nie powtarza się wzdłuż śladu
		float n1 = texture(szum_s, mat2(vec2(0.0878, 0.0663), vec2(-0.0663, 0.0878)) * p).r;
		float n2 = texture(szum_s, p * 0.37 + n1 * 0.12).r;
		float kepy = texture(szum_s, mat2(vec2(0.0117, 0.0291), vec2(-0.0291, 0.0117)) * p + 0.31 * texture(szum_s, p * 0.0071).r).r;
		float wz = clamp((0.36 * n1 + 0.20 * n2 + 0.44 * kepy - 0.5) * 2.2 + 0.5, 0.0, 1.0);
		float swieza = smoothstep(1.0 - slad_w.r - 0.35, 1.0 - slad_w.r + 0.40, wz) * smoothstep(0.02, 0.15, slad_w.r);
		float st = slad_w.g;
		float zylka = 1.0 - smoothstep(0.02 + 0.05 * st, 0.05 + 0.16 * st, min(abs(n1 - 0.5), abs(n2 - 0.5) * 0.9 + 0.015));
		float stara = zylka * smoothstep(0.62 - 0.55 * st, 0.80 - 0.40 * st, wz + 0.10) * smoothstep(0.03, 0.40, st) * 0.7;
		float zbl = 1.0 - smoothstep(0.5, 2.5, slad_px);   // z daleka średnie pokrycie zamiast wzoru
		kil = max(mix(slad_w.r * 0.75, swieza, zbl), mix(st * 0.30, stara, zbl));
		babelki = clamp(slad_w.r * 0.8 + st * 0.6, 0.0, 1.0);
	} else if (slad_n > 1 && distance(p, slad_obszar.xy) < slad_obszar.z) {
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
	// 5) wybuchy w wodzie: pierścień rozchodzący się po powierzchni, potem spieniona plama, która rwie się na płaty i blednie
	for (int i = 0; i < MAX_WYB; i++) {
		if (i >= wybuchy_n) break;
		vec4 w = wybuchy[i];
		float dw = distance(p, w.xy);
		if (dw > w.z * 3.5) continue;
		float nierowny = dw * (0.35 + 0.9 * texture(szum_s, p * 0.35 / w.z).r + 0.5 * texture(szum_s, p * 0.05).r);   // brzeg poszarpany
		float rw = w.z * (0.35 + 0.65 * (1.0 - exp(-w.w / 2.5))) + 0.05 * w.w;
		float plama = (1.0 - smoothstep(rw * 0.25, rw, nierowny)) * exp(-w.w / 32.0);
		float rp = 14.0 * w.w + 0.3 * w.z;
		float pier = exp(-pow((nierowny - rp) / (1.0 + 1.6 * w.w), 2.0)) * exp(-w.w / 1.1) * 0.7;
		float ob = 1.0 - smoothstep(1.5, 6.0, slad_px);
		kil = max(kil, max(plama * mix(0.75, smoothstep(0.30, 0.62, koronka + 0.55 * plama), ob), pier));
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
	// --- atole: mniej grzyw w lagunie i na rafie, przybój na krawędzi rafy od strony oceanu ---
	vec3 at = atol(p, log2(max(slad_px / 16.0, 1.0)));
	float przyAtolu = step(-450.0, at.x);
	float twarde = 0.0, plytko = 0.0, brzegLadu = -at.z, laguna = at.y;
	vec3 dno = vec3(0.0);
	float glebia = 1000.0;
	piana *= 1.0 - 0.6 * laguna;
	float nD = texture(szum_s, p * 0.00075).r, nS = texture(szum_s, p * 0.0031).r, nM = texture(szum_s, p * 0.013).r;
	if (przyAtolu > 0.5) {
		// krawędź rafy poszarpana (ostrogi i rowki ±20 m), rozmyta tam, gdzie mapa jest zgrubna albo piksel duży
		float e = at.x + (nS - 0.5) * 55.0 + (nD - 0.5) * 45.0 + (nM - 0.5) * 14.0;
		float mieksz = max(6.0, slad_px);
		twarde = smoothstep(-mieksz, mieksz, e);
		float poza = max(-e, 0.0);
		// głębokość [m]: laguna schodzi łagodnym piaszczystym stokiem (3 m po 60 m, 20 m po 200 m), ocean stromo
		float gLag = 0.9 + poza * 0.028 + poza * poza * 0.00035;
		float gOc = 1.2 + poza * 0.33;
		float gRafa = 0.6 + 1.3 * nD * smoothstep(-0.1, 0.9, laguna + 0.35);
		glebia = mix(mix(gOc, gLag, laguna), gRafa, twarde);
		// brzeg wysepki: głębokość schodzi do zera (plaża)
		glebia = min(glebia, max(brzegLadu, 0.0) * 0.10 + 0.05);
		glebia = max(glebia, 0.02);
		// dno: od laguny i przy wysepkach piasek, od oceanu brunatny płaskowyż z glonami; plamy koralowe na stoku
		float piach = clamp(laguna * 1.0 - max(at.x, 0.0) * 0.0032 + (nD - 0.5) * 2.0 + (nS - 0.5) * 1.0 + 0.05, 0.0, 1.0);
		piach = max(piach, 0.75 * (1.0 - smoothstep(10.0, 90.0, brzegLadu)) * smoothstep(0.35, 0.6, nS));
		dno = mix(dno_rafa * (0.7 + 0.6 * nM), dno_piasek, piach);
		float glowy = smoothstep(0.54, 0.70, nS * 0.45 + nM * 0.35 + texture(szum_s, p * 0.052).r * 0.20) * smoothstep(-260.0, -30.0, e) * (1.0 - smoothstep(40.0, 160.0, e));
		dno = mix(dno, dno_koral, glowy * 0.75);
		// skała plażowa: ciemne łaty tuż przy piasku, głównie od strony oceanu
		float skala_pl = smoothstep(0.50, 0.60, nS) * smoothstep(1.0, 7.0, brzegLadu) * (1.0 - smoothstep(14.0, 34.0, brzegLadu)) * twarde * (1.0 - 0.8 * laguna);
		dno = mix(dno, dno_koral * 0.8, skala_pl * 0.8);
		piana *= 1.0 - 0.7 * twarde;
		// przybój: fala łamie się na krawędzi rafy od oceanu, najmocniej od nawietrznej; za krawędzią cienkie, gasnące bory
		float krL = 24.0;
		vec2 gr = vec2(atol(p + vec2(krL, 0.0), 0.0).x - at.x, atol(p + vec2(0.0, krL), 0.0).x - at.x);
		float nawietrzna = dot(normalize(gr + vec2(1e-4)), normalize(wiatr_kier));      // 1: fala biegnie prosto na rafę
		float sila = mix(0.35, 1.0, smoothstep(-0.5, 0.5, nawietrzna)) * (1.0 - smoothstep(0.35, 0.75, laguna));
		float eg = at.x + (nS - 0.5) * 34.0;
		float faza = eg * 0.10 - czas * 0.55 + nD * 14.0;
		float grzb = 0.5 + 0.5 * sin(faza);
		float pasP = smoothstep(-34.0, -14.0, eg) * (1.0 - smoothstep(4.0, 46.0, eg));
		float bory = smoothstep(20.0, 40.0, eg) * (1.0 - smoothstep(60.0, 170.0, eg)) * smoothstep(0.93, 0.99, grzb) * smoothstep(0.5, 0.62, nS + 0.2 * (nM - 0.5));
		float koronkaP = texture(szum_s, p * 0.045 + czas * vec2(0.012, 0.008)).r;
		float lamie = pasP * smoothstep(0.30, 0.62, koronkaP * 0.55 + grzb * 0.45);
		float przyboj = max(mix(lamie, pasP * 0.62, daleko * 0.7), bory * 0.7) * sila;
		// pas fali na plaży: wąski, przerywany
		float lap = (1.0 - smoothstep(0.6, 2.6, abs(brzegLadu - 1.6 - 1.2 * sin(czas * 0.8 + nS * 30.0)))) * smoothstep(0.40, 0.60, koronkaP) * (0.35 + 0.4 * (1.0 - laguna)) * (1.0 - smoothstep(1.5, 6.0, slad_px));
		piana = max(piana, max(przyboj, lap));
	}
	piana = max(piana, kil);
	float chlup = texture(szum_s, p * 0.21 + vec2(czas * 0.03, -czas * 0.022)).r;   // na postoju piana przy burcie jest przerywana
	piana = max(piana, przyKadlubie * smoothstep(0.2, 0.55, drobna + 0.2) * mix(smoothstep(0.48, 0.62, chlup), 1.0, clamp(kadlub_v / 6.0, 0.0, 1.0)));
	piana = clamp(piana, 0.0, 1.0);

	// --- kolor wody: ciemny granat głębi, turkus rozproszony w grzbietach pod słońce ---
	float duze = texture(szum_s, p * 0.0011).r;   // duże plamy (wiatr, prądy) — łamią powtarzalność z wysoka
	vec3 kol = kolor_glebi * (1.0 + (duze - 0.5) * 0.25);
	kol *= 1.0 - 0.30 * wzburzenie;   // pod burzą morze ciemniejsze, szarozielone
	kol = mix(kol, vec3(0.03, 0.06, 0.07), 0.35 * wzburzenie);
	// laguna: jaśniejsza, zielononiebieska (40–60 m, czysta woda)
	kol = mix(kol, kolor_laguny * (1.0 + (duze - 0.5) * 0.3), laguna);
	// płycizny: jasne dno widziane przez warstwę wody (Beer–Lambert) — czerwień ginie pierwsza, stąd piasek → turkus → granat
	if (glebia < 100.0) {
		vec3 tr = exp(-pochlanianie * glebia * (1.0 + 0.5 * wzburzenie));
		// płytka woda nad jasnym dnem świeci turkusem (światło rozproszone między dnem a powierzchnią)
		vec3 kolP = mix(kol, kolor_plycizny, exp(-glebia * 0.16) * 0.8);
		kol = mix(kolP, dno, tr);
	}
	kol = mix(kol, kolor_plycizny * 0.6, babelki * 0.6);
	ALBEDO = mix(kol, kolor_piany, piana);
	float cien = 0.0;
	if (cien_sila > 0.0) {
		float v = texture(pole_chmur, (p + cien_przes - chmury_dryf * czas) / chmury_okres).r;
		float mf = udzial_frontu(p + cien_przes);
		cien = smoothstep(0.0, 0.3, clamp((v - mix(prog_ab.x, prog_ab.y, mf)) / max(mix(skala_ab.x, skala_ab.y, mf), 0.03), 0.0, 1.0)) * cien_sila;
	}
	float cien_burzy = max(cien_przed_frontem(p), 0.35);   // pod nadchodzącą burzą i tuż przed nią woda ciemnieje (dno 0,35 zgadnięte)
	ALBEDO *= cien_burzy;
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
	float zaslona = 0.0;   // ile nieba (i gwiazd) zakrywa w odbiciu samolot
	// F0 wody 0,02 (n = 1,33): w Godocie F0 = 0,16·specular² — to odbicie nieba; słońce liczy light() z cieniem chmur
	SPECULAR = 0.354 * (1.0 - piana);
	if (niebo_pan_jest) {
		// --- odbicie nieba z panoramy (zamiast mapy odbić Godota) ---
		// promień odbity w dół trafia w sąsiednią falę i widzi niebo nisko nad horyzontem — nie czerń „pod horyzontem”
		vec3 R = reflect(-V, n);
		R.y = max(R.y, 0.02);
		R = normalize(R);
		float alfa = sqrt(m2);   // α_GGX nierozróżnionych nachyleń; szerokość odbitego płata ~2α, teksel panoramy 11°
		float lod = log2(max(alfa * 10.2, 1.0));
		float hl = 12.0 / exp2(floor(lod));
		float v = clamp(sqrt(R.y), 0.5 / hl, 1.0 - 0.5 / hl);   // pionowo bez zawijania horyzontu w zenit
		vec3 niebo = textureLod(niebo_pan, vec2(atan(R.x, -R.z) / 6.2831853, v), lod).rgb * niebo_energia;
		// odbicie wody: Fresnel (Schlick, F0 0,02) przy normalnej piksela, pod kątem ścięte przez zmarszczki, których
		// piksel nie widzi (cień i zasłanianie ścianek) — dopasowane do tablic Mobleya 1999: ~0,06 przy 60°, ~0,25 przy 80°,
		// ~0,4 przy 85° od pionu przy wietrze 5–10 m/s
		float nv = clamp(dot(n, V), 0.0, 1.0);
		float F = 0.02 + 0.98 * pow(1.0 - nv, 5.0);
		F *= 1.0 - 0.55 * clamp(alfa / 0.18, 0.0, 1.4) * pow(1.0 - nv, 4.0);
		if (odbicie_jest) {
			// samolot zasłania niebo w odbiciu; kilka nachyleń z rozrzutu fal, których piksel nie widzi, rozmywa obraz głównie wzdłuż wzroku
			vec2 kv = normalize(V.xz + vec2(1e-4)) * alfa;
			vec4 od = lustro(sw, V, n) * 0.36;
			od += lustro(sw, V, normalize(n + vec3(kv.x, 0.0, kv.y) * 0.45)) * 0.22;
			od += lustro(sw, V, normalize(n - vec3(kv.x, 0.0, kv.y) * 0.45)) * 0.22;
			od += lustro(sw, V, normalize(n + vec3(kv.x - kv.y * 0.4, 0.0, kv.y + kv.x * 0.4) * 0.95)) * 0.10;
			od += lustro(sw, V, normalize(n - vec3(kv.x - kv.y * 0.4, 0.0, kv.y + kv.x * 0.4) * 0.95)) * 0.10;
			zaslona = od.a * odbicie_sila;
			niebo = mix(niebo, od.rgb / max(od.a, 1e-3), zaslona);
		}
		EMISSION += niebo * F * (1.0 - piana) * cien_burzy;
		SPECULAR = 0.0;
	}
	// --- iskrzenie: komórka w świecie ≈ piksel (potęga 2, by nie pływała z kamerą), los zmienia się ~5 razy na sekundę ---
	vec2 dpx = dFdx(p), dpy = dFdy(p);
	iskra_pole = max(abs(dpx.x * dpy.y - dpx.y * dpy.x), 1e-6);
	float kom = exp2(round(log2(sqrt(iskra_pole))));
	vec2 ck = floor(p / kom);
	float tk = czas * 5.0 + hash12(ck * 0.731 + kom);
	iskra_u = hash12(ck + vec2(floor(tk) * 7.13, kom * 3.7 + 1.3));
	float sfaza = sin(3.14159 * fract(tk));
	iskra_w = 2.0 * sfaza * sfaza;
	// odbite gwiazdy: rzadkie, słabe iskry tam, gdzie woda odbija dużo (pod kątem); na wzburzonym morzu tylko tyle
	if (gwiazdy > 0.01) {
		float nvg = clamp(dot(n, V), 0.0, 1.0);
		float Fg = 0.02 + 0.98 * pow(1.0 - nvg, 5.0);
		float ug = hash12(ck * 1.37 + vec2(floor(tk * 0.6) * 3.3, 9.1));
		float gw = step(1.0 - 0.0025 * gwiazdy, ug) * (ug - (1.0 - 0.0025 * gwiazdy)) / (0.0025 * gwiazdy + 1e-6);
		EMISSION += vec3(0.85, 0.9, 1.0) * gw * 2.5 * Fg * iskra_w * (1.0 - piana) * (1.0 - zachm) * gwiazdy * (1.0 - zaslona);
	}
}

// Bezpośrednie światło (słońce / księżyc): Lambert dla piany i toni, odbicie tarczy jako iskry (Beckmann + Poisson) z Fresnelem
// wody; w cieniu chmury bez słońca. Odbicie nieba liczy fragment() z panoramy (przed jej pierwszym wyliczeniem — Godot z SPECULAR).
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
	// iskrzenie: ile ścianek w pikselu odbija tarczę — N = pole · gęstość · P(normalna ścianki w stożku tarczy);
	// P = D/π · (n·h) · Ω/(4 v·h), D z rozkładu Beckmanna (gaussowskie nachylenia jak u Coxa i Munka — ostry brzeg szlaku;
	// ogony GGX dawały iskry po całym morzu). Liczba trafień ~ Poisson(N), każde trafienie to pełne odbicie tarczy.
	// W środku szlaku przy bardzo małym pikselu (z kabiny tuż przy wodzie) błyski byłyby rzadsze niż ~5 % pikseli — wtedy
	// częstsze i słabsze (energia zostaje); poza szlakiem próg maleje z płatem odbicia, więc tam błyski zostają rzadkie.
	float c2 = nh * nh;
	float Db = exp(-(1.0 - c2) / max(c2 * a2, 1e-6)) / max(a2 * c2 * c2, 1e-6);   // Beckmann bez 1/π, α² = a2
	float plat = Db * a2;   // 1 w środku szlaku
	float N = max(iskra_pole * iskry_gestosc * Db / PI * nh * tarcza_sr / (4.0 * max(vh, 0.05)), 0.05 * plat);
	N = max(N, 1e-7);
	float kk = 0.0;
	if (N > 10.0) {
		float u = clamp(iskra_u, 0.001, 0.999);
		kk = max(N + sqrt(N) * 0.5513 * log(u / (1.0 - u)), 0.0);   // przybliżenie normalne (logistyczne)
	} else {
		float pp = exp(-N), cc = pp;
		for (int i = 1; i < 24; i++) {
			if (iskra_u < cc) break;
			kk += 1.0;
			pp *= N / float(i);
			cc += pp;
		}
	}
	float iskra = min(kk / N * iskra_w, 60.0);
	SPECULAR_LIGHT += LIGHT_COLOR * nl * vis * Db * G * F * (1.0 - smoothstep(0.3, 0.9, ROUGHNESS - 0.4)) * iskra;
}
