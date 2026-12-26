// Baza na Darrit: tekstura × barwa wierzchołka; alfa wierzchołka = ile światła nieba tam dociera (policzone w tools/models/baza),
// idzie do AO, więc przygasza tylko światło rozproszone, a słońce i lampy działają normalnie.
shader_type spatial;

uniform sampler2D kolor : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D normalna : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform float sila_normalnej = 1.0;
uniform float szorstkosc = 0.85;
uniform float metal = 0.0;
uniform float przeswit = 0.0;      // płótno: światło z drugiej strony

void fragment() {
	ALBEDO = texture(kolor, UV).rgb * COLOR.rgb;
	NORMAL_MAP = texture(normalna, UV).rgb;
	NORMAL_MAP_DEPTH = sila_normalnej;
	ROUGHNESS = szorstkosc;
	METALLIC = metal;
	SPECULAR = 0.3;
	AO = COLOR.a;
	AO_LIGHT_AFFECT = 0.0;
	BACKLIGHT = ALBEDO * przeswit;
}
