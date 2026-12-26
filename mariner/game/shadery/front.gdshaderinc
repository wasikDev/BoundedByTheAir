// Front pogody (Sim/Pogoda.cs, Udzial): linia w świecie, za którą jest już nowy układ. Ten sam wzór co w fizyce.
// Wartości „_ab”: x = stara strona frontu, y = nowa. Bez zmiany pogody udział wszędzie wynosi 1. Uniformy: Swiat.UstawFront.
uniform vec4 front = vec4(1.0, 0.0, -1e9, 0.0001);   // kierunek, z którego idzie (x, z), linia [m], 1 / szerokość
uniform vec2 prog_ab = vec2(0.76);          // 1 − pokrycie
uniform vec2 skala_ab = vec2(0.15);         // pokrycie · 0,6
uniform vec2 prog_deszczu_ab = vec2(1.0);   // 1 − udział deszczu (1 = bez deszczu)

uniform float cien_mgly = 1.0;              // ile światła ma powietrze pod nadchodzącą burzą w porównaniu z miejscem kamery (1 = tyle samo)

// Światło gaśnie już na czole frontu (nad nim jest kowadło burzy), zanim pokrycie i deszcz są pełne: bez tego czoło było białym klifem.
// Gdy front rozjaśnia niebo (jas < 1 po starej stronie), ten sam próg działa odwrotnie: czoło jaśnieje od razu.
float ciemno_frontu(float m) {
	return smoothstep(0.0, 0.18, m);
}

// Dymka przed ciemną ścianą chmur: powietrze pod burzą samo jest w cieniu, więc rozjaśnia ją dużo słabiej niż pogodne niebo.
// Bez tego front z 10–20 km był blady jak zwykła mgiełka. W oddali (15–34 km) cień wygasa i ściana wyłania się z horyzontu stopniowo (zgadnięte).
float mgla_frontu(float m, float odl) {
	return mix(mix(1.0, cien_mgly, m), 1.0, smoothstep(15000.0, 34000.0, odl));
}

// Cień wysokich wierzchołków burzy: sięga ok. 9 km przed czoło (zgadnięte), więc woda i pogodne chmury tuż przed frontem szarzeją.
// Zwraca, ile światła zostaje; przy kamerze już pod burzą cien_mgly = 1 i nic się nie zmienia.
float cien_przed_frontem(vec2 swiat) {
	float d = dot(swiat, front.xy) - front.z + 0.5 / front.w;   // m za czołem (ujemne = przed)
	return mix(1.0, cien_mgly, smoothstep(-9000.0, 1500.0, d));
}

float udzial_frontu(vec2 swiat) {
	return smoothstep(0.0, 1.0, (dot(swiat, front.xy) - front.z) * front.w + 0.5);
}
