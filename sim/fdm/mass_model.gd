## Masa, środek ciężkości i bezwładność liczone na bieżąco z płatowca,
## paliwa w zbiornikach, ładunku (bomby, amunicja, załoga AI) i ruchomych
## punktów (postacie graczy w kadłubie).
##
## Bezwładność: płatowiec ma własny tensor (wokół swojego CG), reszta to
## masy punktowe; całość przeniesiona do bieżącego CG twierdzeniem Steinera.
## Zbiorniki paliwa liczone jako masy punktowe (ich własna bezwładność
## pominięta: TODO). Iloczyny bezwładności pominięte (osie główne).
class_name MassModel
extends RefCounted

const FUEL_DENSITY_KG_L: float = 0.72  # benzyna lotnicza 100/130

var data: AircraftData
## Paliwo w zbiornikach [l] (podwójna precyzja: małe ubytki co krok).
var fuel_l: PackedFloat64Array = PackedFloat64Array()
var payload_fill: PackedFloat32Array = PackedFloat32Array()
## Ruchome punkty: klucz -> [pozycja, masa].
var points: Dictionary = {}

var mass: float = 0.0
var cg: Vector3 = Vector3.ZERO
var inertia: Vector3 = Vector3.ONE


func _init(p_data: AircraftData) -> void:
	data = p_data
	fuel_l.resize(p_data.tanks.size())
	for i: int in p_data.tanks.size():
		fuel_l[i] = p_data.tanks[i].capacity_l * p_data.tanks[i].default_fill
	payload_fill.resize(p_data.payload.size())
	for i: int in p_data.payload.size():
		payload_fill[i] = p_data.payload[i].default_fill
	recompute()


func fuel_kg() -> float:
	var total: float = 0.0
	for l: float in fuel_l:
		total += l * FUEL_DENSITY_KG_L
	return total


func set_point(key: Variant, position: Vector3, mass_kg: float) -> void:
	points[key] = [position, mass_kg]


func remove_point(key: Variant) -> void:
	points.erase(key)


## Pobiera paliwo dla silnika; zwraca false, gdy jego zbiornik jest pusty.
func draw_fuel(engine_index: int, kg: float) -> bool:
	for i: int in data.tanks.size():
		if data.tanks[i].feeds_engine == engine_index and fuel_l[i] > 0.0:
			fuel_l[i] = maxf(fuel_l[i] - kg / FUEL_DENSITY_KG_L, 0.0)
			return true
	return false


## Przelewanie z Tokyo tanks do zbiorników docelowych.
func step_transfers(dt: float) -> void:
	for i: int in data.tanks.size():
		var t: TankData = data.tanks[i]
		if t.transfer_to < 0 or fuel_l[i] <= 0.0:
			continue
		var target: TankData = data.tanks[t.transfer_to]
		var room: float = target.capacity_l - fuel_l[t.transfer_to]
		if room <= 0.02 * target.capacity_l:
			continue
		var amount: float = minf(minf(t.transfer_rate_l_s * dt, fuel_l[i]), room)
		fuel_l[i] -= amount
		fuel_l[t.transfer_to] += amount


func recompute() -> void:
	var m: float = data.empty_mass_kg
	var moment: Vector3 = data.empty_cg * data.empty_mass_kg
	# Lista mas punktowych (pozycja, masa) poza płatowcem.
	var pts: Array[Vector4] = []
	for i: int in data.tanks.size():
		pts.append(_v4(data.tanks[i].position, fuel_l[i] * FUEL_DENSITY_KG_L))
	for i: int in data.payload.size():
		pts.append(_v4(data.payload[i].position, data.payload[i].mass_kg * payload_fill[i]))
	for key: Variant in points:
		var p: Array = points[key]
		pts.append(_v4(p[0] as Vector3, float(p[1])))
	for p: Vector4 in pts:
		m += p.w
		moment += Vector3(p.x, p.y, p.z) * p.w
	mass = m
	cg = moment / m
	inertia = data.empty_inertia_kgm2 + _steiner(data.empty_cg - cg, data.empty_mass_kg)
	for p: Vector4 in pts:
		inertia += _steiner(Vector3(p.x, p.y, p.z) - cg, p.w)


static func _v4(v: Vector3, w: float) -> Vector4:
	return Vector4(v.x, v.y, v.z, w)


## Wkład masy punktowej do momentów głównych: X = pochylenie (y,z),
## Y = odchylenie (x,z), Z = przechylenie (x,y).
static func _steiner(d: Vector3, m: float) -> Vector3:
	return Vector3(d.y * d.y + d.z * d.z, d.x * d.x + d.z * d.z, d.x * d.x + d.y * d.y) * m
