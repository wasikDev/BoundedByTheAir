## Rachunki nawigatora (jak na kalkulatorze E-6B): trójkąt wiatru, prędkość
## rzeczywista z przyrządowej, kursy i odległości na płaskiej mapie świata.
## Jednostki z epoki: mile lądowe (statute), mph, stopy, galony USA.
## Kierunki geograficzne w stopniach (0 = północ, 90 = wschód).
## Układ świata: +X = wschód, -Z = północ; punkty mapy jako Vector2(wschód, północ) w milach.
class_name NavMath
extends RefCounted

const MI_TO_M: float = 1609.344
const M_TO_MI: float = 1.0 / MI_TO_M


## Punkt świata (m) -> punkt mapy (mile: wschód, północ).
static func world_to_map(world_x: float, world_z: float) -> Vector2:
	return Vector2(world_x * M_TO_MI, -world_z * M_TO_MI)


## Punkt mapy (mile) -> (x, z) świata w metrach.
static func map_to_world(p: Vector2) -> Vector2:
	return Vector2(p.x * MI_TO_M, -p.y * MI_TO_M)


## Kurs geograficzny z a do b [0, 360).
static func course_deg(a: Vector2, b: Vector2) -> float:
	var d: Vector2 = b - a
	return fposmod(rad_to_deg(atan2(d.x, d.y)), 360.0)


## Wektor jednostkowy na mapie w kierunku `deg`.
static func dir(deg: float) -> Vector2:
	var r: float = deg_to_rad(deg)
	return Vector2(sin(r), cos(r))


## Względna gęstość powietrza ISA (troposfera) na wysokości w stopach.
static func sigma(alt_ft: float) -> float:
	return pow(maxf(1.0 - 6.8756e-6 * alt_ft, 0.05), 4.2559)


## Prędkość rzeczywista z przyrządowej (bez błędu ściśliwości).
static func tas_mph(ias_mph: float, alt_ft: float) -> float:
	return ias_mph / sqrt(sigma(alt_ft))


## Trójkąt wiatru. Wiatr meteorologicznie: kierunek, Z KTÓREGO wieje.
## Zwraca {wca, heading, gs}; gs <= 0, gdy wiatr silniejszy od samolotu.
static func wind_triangle(course: float, tas: float, wind_from: float, wind_speed: float) -> Dictionary:
	var rel: float = deg_to_rad(wind_from - course)
	var s: float = clampf(wind_speed / maxf(tas, 1.0) * sin(rel), -1.0, 1.0)
	var wca: float = rad_to_deg(asin(s))
	var gs: float = tas * cos(deg_to_rad(wca)) - wind_speed * cos(rel)
	return {"wca": wca, "heading": fposmod(course + wca, 360.0), "gs": gs}


## Wiatr z obserwacji (jak na E-6B, odwrotnie): kurs samolotu i TAS,
## znos (kąt drogi względem kursu, + = w prawo) i prędkość względem ziemi.
## Zwraca Vector2(kierunek z którego wieje, mph).
static func wind_from_drift(heading: float, tas: float, drift: float, gs: float) -> Vector2:
	var air: Vector2 = dir(heading) * tas
	var ground: Vector2 = dir(heading + drift) * gs
	var to: Vector2 = ground - air
	if to.length() < 0.5:
		return Vector2(0.0, 0.0)
	return Vector2(fposmod(rad_to_deg(atan2(to.x, to.y)) + 180.0, 360.0), to.length())


## Wektor wiatru świata (m/s, kierunek DOKĄD wieje) dla Atmosphere.
static func wind_vector_world(wind_from: float, speed_mph: float) -> Vector3:
	var to: Vector2 = dir(wind_from + 180.0) * speed_mph * Units.MPH_TO_MS
	return Vector3(to.x, 0.0, -to.y)


## Odcinek mapy w kole (np. strefie flaku): długość części a-b wewnątrz.
static func segment_in_circle(a: Vector2, b: Vector2, center: Vector2, r: float) -> float:
	var d: Vector2 = b - a
	var len: float = d.length()
	if len < 1e-6:
		return 0.0
	var u: Vector2 = d / len
	var t_c: float = (center - a).dot(u)
	var h2: float = (a + u * t_c).distance_squared_to(center)
	if h2 >= r * r:
		return 0.0
	var half: float = sqrt(r * r - h2)
	return maxf(minf(t_c + half, len) - maxf(t_c - half, 0.0), 0.0)


## Odległość punktu od odcinka a-b.
static func point_segment_distance(p: Vector2, a: Vector2, b: Vector2) -> float:
	var d: Vector2 = b - a
	var l2: float = d.length_squared()
	if l2 < 1e-9:
		return p.distance_to(a)
	var t: float = clampf((p - a).dot(d) / l2, 0.0, 1.0)
	return p.distance_to(a + d * t)


## Czas w minutach jako "g:mm".
static func hm(minutes: float) -> String:
	var m: int = roundi(maxf(minutes, 0.0))
	return "%d:%02d" % [m / 60, m % 60]
