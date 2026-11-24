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


func _init(p_data: FluidNodeData) -> void:
	d = p_data
	id = p_data.id
	position = p_data.position
	zone = p_data.zone
	fluid_l = p_data.volume_l * p_data.initial_fill


func fill() -> float:
	return fluid_l / d.volume_l


## g_down: składowa siły właściwej w dół samolotu [m/s²] (lot poziomy 9,81).
func update_pressure(rho: float, g: Vector3, ambient_kpa: float) -> void:
	var v: float = d.volume_l
	match d.kind:
		FluidNodeData.Kind.TANK:
			var down: float = maxf(-g.y, 0.0)
			pressure_kpa = rho * down * d.height_m * fill()
			stiffness = maxf(rho * down * d.height_m / v, STIFFNESS_MIN)
			port = _port_factor(g)
		FluidNodeData.Kind.LINE:
			if fluid_l <= v:
				pressure_kpa = 0.0
				stiffness = STIFFNESS_MIN
			else:
				pressure_kpa = d.bulk_kpa * (fluid_l / v - 1.0)
				stiffness = d.bulk_kpa / v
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
