## Misja bojowa z odprawy: trasa (punkty stałe i proponowane), prognoza
## wiatru, obiekty na mapie (flak, miasta, radiolatarnie), rezerwa paliwa
## i godzina startu. Nawigator planuje na tej podstawie (FlightPlan).
## Mapa jest płaska, w milach: (wschód, północ) od środka świata.
class_name MissionData
extends Resource

@export var title: String = ""
@export_multiline var briefing: String = ""
@export var waypoints: Array[WaypointData] = []
@export var features: Array[MapFeatureData] = []
## Prognoza wiatru z odprawy: wysokości [ft], kierunek Z KTÓREGO wieje [°], prędkość [mph].
@export var wind_alt_ft: PackedFloat32Array = PackedFloat32Array([0.0])
@export var wind_from_deg: PackedFloat32Array = PackedFloat32Array([0.0])
@export var wind_mph: PackedFloat32Array = PackedFloat32Array([0.0])
## Wiatr prawdziwy (jak wieje w symulacji): te same wysokości co prognoza.
## Puste = prognoza się sprawdza. Nawigator poznaje go dryfomierzem.
@export var true_wind_from_deg: PackedFloat32Array = PackedFloat32Array()
@export var true_wind_mph: PackedFloat32Array = PackedFloat32Array()
## Prędkość przyrządowa szyku w przelocie i na kursie bombowym [mph].
@export var cruise_ias_mph: float = 155.0
## Rezerwa paliwa po wylądowaniu [gal] (minimum z odprawy).
@export var reserve_gal: float = 150.0
## Godzina startu (zegar pokładowy, godziny od północy).
@export var takeoff_h: float = 7.5
## Wyznaczony czas nad celem [min od startu] i tolerancja (szyk dywizji).
@export var target_time_min: float = 150.0
@export var target_window_min: float = 5.0
## Mapa: zakres w milach (lewy dolny i prawy górny róg) i ziarno terenu.
@export var map_min: Vector2 = Vector2(-80.0, -155.0)
@export var map_max: Vector2 = Vector2(460.0, 155.0)
@export var terrain_seed: int = 1943
## Linie brzegowe (średnia odległość na wschód [mi]): własny brzeg i brzeg wroga.
@export var home_coast_mi: float = 95.0
@export var enemy_coast_mi: float = 168.0
@export var fuel_chart: FuelChart


## Prognoza wiatru na wysokości: Vector2(kierunek z którego wieje, mph).
func wind_at(alt_ft: float) -> Vector2:
	return _layer_wind(alt_ft, wind_from_deg, wind_mph)


## Wiatr prawdziwy na wysokości (bez prawdziwego: prognoza).
func true_wind_at(alt_ft: float) -> Vector2:
	if true_wind_mph.size() != wind_alt_ft.size():
		return wind_at(alt_ft)
	return _layer_wind(alt_ft, true_wind_from_deg, true_wind_mph)


## Ustawia wiatr prawdziwy w atmosferze symulacji (warstwy jak prognoza).
func apply_true_wind(atmo: Atmosphere) -> void:
	if wind_alt_ft.is_empty():
		return
	var alts: PackedFloat32Array = PackedFloat32Array()
	var vecs: PackedVector3Array = PackedVector3Array()
	for i: int in wind_alt_ft.size():
		var w: Vector2 = true_wind_at(wind_alt_ft[i])
		alts.append(Units.ft_to_m(wind_alt_ft[i]))
		vecs.append(NavMath.wind_vector_world(w.x, w.y))
	atmo.set_wind_layers(alts, vecs)


func _layer_wind(alt_ft: float, from_deg: PackedFloat32Array, mph: PackedFloat32Array) -> Vector2:
	var wind_from_deg: PackedFloat32Array = from_deg
	var wind_mph: PackedFloat32Array = mph
	var n: int = wind_alt_ft.size()
	if n == 0:
		return Vector2.ZERO
	if alt_ft <= wind_alt_ft[0] or n == 1:
		return Vector2(wind_from_deg[0], wind_mph[0])
	for i: int in range(1, n):
		if alt_ft <= wind_alt_ft[i]:
			var t: float = (alt_ft - wind_alt_ft[i - 1]) / (wind_alt_ft[i] - wind_alt_ft[i - 1])
			var d: float = wind_from_deg[i - 1] + wrapf(wind_from_deg[i] - wind_from_deg[i - 1], -180.0, 180.0) * t
			return Vector2(fposmod(d, 360.0), lerpf(wind_mph[i - 1], wind_mph[i], t))
	return Vector2(wind_from_deg[n - 1], wind_mph[n - 1])


func chart() -> FuelChart:
	if fuel_chart == null:
		fuel_chart = FuelChart.new()
	return fuel_chart


func feature_count(kind: MapFeatureData.Kind) -> int:
	var c: int = 0
	for f: MapFeatureData in features:
		if f.kind == kind:
			c += 1
	return c
