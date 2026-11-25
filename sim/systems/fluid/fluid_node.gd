## Stan węzła sieci płynowej. Ciśnienie [kPa] nadciśnieniowe względem
## otoczenia; `stiffness` = dp/d(ilość) [kPa/L] do kroku niejawnego.
class_name FluidNode
extends SystemElement

## Najmniejsza sztywność: częściowo pusty przewód trzyma 0 kPa.
const STIFFNESS_MIN: float = 1e-4
## Akumulator: objętość martwa (tłok na ograniczniku) jako ułamek objętości.
const ACC_DEAD_FRACTION: float = 0.02

var d: FluidNodeData
var fluid_l: float = 0.0
var pressure_kpa: float = 0.0
var stiffness: float = STIFFNESS_MIN
## Zbiornik: ułamek wylotu zanurzony w płynie (przechyły, ujemne g) 0..1.
var port: float = 1.0
## Wyciek do otoczenia w ostatnim kroku [L/s].
var leak_l_s: float = 0.0
var temperature_c: float = 15.0
## Zbiornik samouszczelniający: zużycie gumy od zamkniętych przestrzelin
## (0 = nowa; każde trafienie zmniejsza skuteczność następnych).
var seal_wear: float = 0.0
## Najniższe ciśnienie cieczy (prężność par − otoczenie) z ostatniego kroku.
var floor_kpa: float = -101.325
## Węzeł typu LINE (przewód) i mnożnik lepkości z bieżącego kroku sieci.
var is_line: bool = false
var visc: float = 1.0


func _init(p_data: FluidNodeData) -> void:
	d = p_data
	id = p_data.id
	position = p_data.position
	zone = p_data.zone
	fluid_l = p_data.volume_l * p_data.initial_fill
	temperature_c = p_data.initial_temp_c
	is_line = p_data.kind == FluidNodeData.Kind.LINE


func fill() -> float:
	return fluid_l / d.volume_l


## Prężność par cieczy w temperaturze węzła [kPa] (podwaja się co ok. 23 °C).
static func vapor_pressure(vapor_kpa_38c: float, temp_c: float) -> float:
	return vapor_kpa_38c * exp(0.03 * (temp_c - 38.0))


## g: siła właściwa w układzie samolotu [m/s²] (lot poziomy (0, -9,81, 0)).
## vapor_kpa_38c: prężność par cieczy (0 = brak).
func update_pressure(rho: float, g: Vector3, ambient_kpa: float, vapor_kpa_38c: float = 0.0) -> void:
	var v: float = d.volume_l
	match d.kind:
		FluidNodeData.Kind.TANK:
			var down: float = maxf(-g.y, 0.0)
			pressure_kpa = rho * down * d.height_m * fill()
			stiffness = maxf(rho * down * d.height_m / v, STIFFNESS_MIN)
			if fluid_l > v:
				# Pełny zbiornik (zawór pływakowy odpowietrzenia): sztywny.
				pressure_kpa += d.bulk_kpa * (fluid_l / v - 1.0)
				stiffness = d.bulk_kpa / v
			port = _port_factor(g)
		FluidNodeData.Kind.LINE:
			# Ciecz w zamkniętym przewodzie może być pod podciśnieniem (ssanie
			# pompy), ale nie niższym niż prężność par: wtedy powstaje pęcherz
			# pary (kawitacja / korek parowy) i ciśnienie stoi na tej granicy.
			floor_kpa = vapor_pressure(vapor_kpa_38c, temperature_c) - ambient_kpa
			var p: float = d.bulk_kpa * (fluid_l / v - 1.0)
			if p > floor_kpa:
				pressure_kpa = p
				stiffness = d.bulk_kpa / v
			else:
				pressure_kpa = floor_kpa
				stiffness = STIFFNESS_MIN
		FluidNodeData.Kind.ACCUMULATOR:
			var dead: float = ACC_DEAD_FRACTION * v
			var pre: float = maxf(d.precharge_kpa, 1.0)
			if fluid_l < dead:
				pressure_kpa = pre * fluid_l / dead
				stiffness = pre / dead
			else:
				var p_abs: float = pre + ambient_kpa
				var v_gas: float = maxf(v - (fluid_l - dead), 0.05 * v)
				pressure_kpa = p_abs * v / v_gas - ambient_kpa
				stiffness = p_abs * v / (v_gas * v_gas)
		FluidNodeData.Kind.GAS:
			pressure_kpa = SystemEnv.P_STD_KPA * fluid_l / v - ambient_kpa
			stiffness = SystemEnv.P_STD_KPA / v


## Temperatura płynu dąży do otoczenia (zbiorniki w skrzydłach, przewody).
func step_thermal(dt: float, ambient_c: float) -> void:
	if d.thermal_tau_s > 0.0:
		temperature_c += (ambient_c - temperature_c) * clampf(dt / d.thermal_tau_s, 0.0, 1.0)


## Samouszczelnianie: guma pęcznieje od paliwa i zamyka przestrzelinę do
## sączenia, o ile otwór nie jest za duży, ma kontakt z paliwem (poniżej
## lustra) i guma nie jest zużyta; zimno spowalnia pęcznienie.
func step_sealing(dt: float) -> void:
	if not d.self_sealing:
		return
	var f: SystemFault = faults.get(SystemFault.Kind.LEAK) as SystemFault
	if f == null or f.value <= 0.0:
		return
	if f.value > d.seal_max_mm2 * (1.0 - seal_wear) or fill() <= f.where:
		return
	var residual: float = f.value * d.seal_residual if f.value > d.seal_max_mm2 * 0.25 else 0.0
	var cold: float = clampf(1.0 + temperature_c / 40.0, 0.25, 1.0)
	var before: float = f.value
	f.value = maxf(f.value - (f.value - residual) * clampf(dt * cold / d.seal_time_s, 0.0, 1.0) * 3.0, residual)
	seal_wear = minf(seal_wear + (before - f.value) / maxf(d.seal_max_mm2, 1.0) * 0.5, 0.95)


## Odsłonięcie wylotu zbiornika: przy ujemnym/zerowym g wylot jest nad
## lustrem; przy małej ilości paliwa wystarczy duże przyspieszenie boczne
## (ślizg, gwałtowny zakręt). Przybliżenie bez geometrii zbiornika.
func _port_factor(g: Vector3) -> float:
	var f: float = fill()
	if f >= 0.98:
		return 1.0
	var down: float = -g.y
	if down < 1.0:
		return clampf(down, 0.0, 1.0) * clampf(f * 4.0, 0.0, 1.0)
	var lateral: float = Vector2(g.x, g.z).length() / down
	return clampf((f * 4.0 + 0.05 - lateral) * 10.0, 0.0, 1.0)


## Ciśnienie przy otworze wycieku (zbiornik: słup nad otworem, otwór nad
## lustrem nie wypuszcza cieczy).
func leak_pressure(rho: float, g: Vector3) -> float:
	if d.kind != FluidNodeData.Kind.TANK:
		return pressure_kpa
	var f: SystemFault = faults.get(SystemFault.Kind.LEAK) as SystemFault
	var where: float = f.where if f != null else 0.0
	var level: float = fill() - where
	if level <= 0.0:
		return 0.0
	return rho * maxf(-g.y, 0.0) * d.height_m * level
