## Źródło DC: prądnica (regulator + przekaźnik zwrotny), akumulator albo
## źródło zewnętrzne/APU. W układzie: SEM w szeregu z rezystancją wewnętrzną.
class_name DcSource
extends SystemElement

var d: DcSourceData
var bus_i: int = -1
var emf: float = 0.0
## Czy źródło jest wpięte w szynę w tym kroku (przełącznik, przekaźnik).
var connected: bool = false
## Przekaźnik zwrotny prądnicy.
var relay_closed: bool = false
## Prąd oddawany do szyny [A] (ujemny = ładowanie akumulatora / prąd wsteczny).
var current: float = 0.0
## Akumulator: stan naładowania 0..1.
var charge: float = 1.0
## Przeciążenie prądnicy: ciepło (degradacja przy przekroczeniu — S2).
var overload: float = 0.0
## Regulator napięcia prądnicy: SEM zadana (całkuje błąd napięcia szyny).
var regulator_emf: float = 0.0
## Największa SEM przy bieżących obrotach (pełne wzbudzenie).
var emf_max: float = 0.0
## Rezystancja wewnętrzna użyta w bieżącym kroku.
var r_used: float = 0.01

## Stała czasowa regulatora napięcia [s].
const REGULATOR_TAU_S: float = 0.02
## Zapas wzbudzenia ponad napięcie regulowane.
const FIELD_MARGIN: float = 1.3


func _init(p_data: DcSourceData) -> void:
	d = p_data
	id = p_data.id
	position = p_data.position
	zone = p_data.zone
	charge = p_data.initial_charge
	regulator_emf = p_data.nominal_v


func r_internal(env: SystemEnv) -> float:
	var r: float = d.r_internal_ohm
	if d.kind == DcSourceData.Kind.BATTERY:
		if env.ambient_c < 0.0:
			r *= 1.0 + (-env.ambient_c) / 20.0  # zimny elektrolit
		if current < 0.0:
			r *= 1.0 + 8.0 * charge * charge  # przyjmowanie ładunku maleje przy pełnym
	return r


## Wyznacza SEM i to, czy źródło jest wpięte (przed rozwiązaniem sieci).
func update_state(env: SystemEnv, controls: SystemControls) -> void:
	r_used = r_internal(env)
	var on: bool = controls.is_on(d.control, true) and not has_fault(SystemFault.Kind.OPEN)
	var k: float = fault_value(SystemFault.Kind.DEGRADED, 1.0)
	match d.kind:
		DcSourceData.Kind.GENERATOR:
			# Regulator napięcia: przy otwartym przekaźniku trzyma napięcie
			# znamionowe na zaciskach, po załączeniu całkuje błąd napięcia
			# szyny. Pełne wzbudzenie ograniczone obrotami.
			var rpm: float = env.drive(d.drive)
			emf_max = d.nominal_v * FIELD_MARGIN * clampf(rpm / d.drive_full, 0.0, 1.15) * k
			if has_fault(SystemFault.Kind.SEIZED):
				emf_max = 0.0
			if not relay_closed:
				regulator_emf = d.nominal_v * k
			emf = minf(regulator_emf, emf_max)
			if not on:
				relay_closed = false
			if has_fault(SystemFault.Kind.STUCK):
				relay_closed = fault_value(SystemFault.Kind.STUCK, 1.0) >= 0.5
			connected = relay_closed
		DcSourceData.Kind.BATTERY:
			emf = (d.empty_v + (d.nominal_v - d.empty_v) * charge) * k
			connected = on and charge > 0.0
		DcSourceData.Kind.EXTERNAL:
			var running: bool = d.drive == &"" or env.drive(d.drive) > 0.5
			emf = d.nominal_v * k
			connected = on and running


## Po rozwiązaniu: prąd, przekaźnik, ładunek akumulatora.
func after_solve(v_bus: float, dt: float, env: SystemEnv, controls: SystemControls) -> void:
	current = (emf - v_bus) / r_used if connected else 0.0
	match d.kind:
		DcSourceData.Kind.GENERATOR:
			if relay_closed:
				regulator_emf = clampf(regulator_emf + (d.nominal_v - v_bus) * dt / maxf(REGULATOR_TAU_S, 1.2 * dt), 0.0, maxf(emf_max, 0.0))
			if not has_fault(SystemFault.Kind.STUCK):
				var on: bool = controls.is_on(d.control, true) and not has_fault(SystemFault.Kind.OPEN)
				if relay_closed and current < -d.relay_reverse_a:
					relay_closed = false
				elif not relay_closed and on and emf > v_bus + d.relay_close_v:
					relay_closed = true
			if current > d.rated_a:
				overload += (current / d.rated_a - 1.0) * dt
			else:
				overload = maxf(overload - 0.01 * dt, 0.0)
		DcSourceData.Kind.BATTERY:
			var cap: float = d.capacity_ah
			if env.ambient_c < 0.0:
				cap *= maxf(1.0 + env.ambient_c / 60.0, 0.3)
			charge = clampf(charge - current * dt / 3600.0 / cap, 0.0, 1.0)
