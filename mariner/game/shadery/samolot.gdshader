// Materiał płatowca: kolor i PBR z materiału modelu + ugięcie skrzydeł z fizyki + ukrycie urwanej części.
// Współrzędne siatki = układ modelu (X w prawo, Y od stępki, Z od nosa do tyłu), bo statyka jest scalona w jedną siatkę.
shader_type spatial;
// cull_back: dopóki model nie ma wnętrza kabiny, z fotela pilota widać na zewnątrz przez "przezroczystą" od środka skorupę
render_mode cull_back;

uniform vec4 kolor : source_color = vec4(0.6, 0.62, 0.64, 1.0);
uniform float metal = 0.3;
uniform float szorstkosc = 0.55;
uniform float x_nasady = 1.25;
uniform float x_konca = 17.98;
uniform float z_skrzydla_max = 16.0;
uniform float x_zlomu = 9.6;
instance uniform float ugiecie_l = 0.0;
instance uniform float ugiecie_r = 0.0;
instance uniform float urwane_l = 0.0;
instance uniform float urwane_r = 0.0;
instance uniform float tryb = 0.0;   // 0 = samolot, 1 = oderwany kawałek lewy, 2 = prawy

varying vec3 poz_m;

void vertex() {
	poz_m = VERTEX;
	if (VERTEX.z < z_skrzydla_max) {
		float ax = abs(VERTEX.x);
		float t = clamp((ax - x_nasady) / (x_konca - x_nasady), 0.0, 1.0);
		// kształt ugięcia belki wspornikowej pod obciążeniem ciągłym, 1 na końcówce
		float ks = (6.0 * t * t - 4.0 * t * t * t + t * t * t * t) / 3.0;
		float u = VERTEX.x < 0.0 ? ugiecie_l : ugiecie_r;
		if (tryb > 0.5) u = 0.0;
		VERTEX.y += u * ks;
	}
}

void fragment() {
	bool skrzydlo = poz_m.z < z_skrzydla_max && abs(poz_m.x) > x_zlomu;
	bool lewe = poz_m.x < 0.0;
	if (tryb < 0.5) {
		if (skrzydlo && ((lewe && urwane_l > 0.5) || (!lewe && urwane_r > 0.5))) discard;
	} else {
		bool moje = tryb < 1.5 ? lewe : !lewe;
		if (!(skrzydlo && moje)) discard;
	}
	ALBEDO = kolor.rgb;
	METALLIC = metal;
	ROUGHNESS = szorstkosc;
}
