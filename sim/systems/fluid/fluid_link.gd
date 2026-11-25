## Stan połączenia sieci płynowej (przewód, zawór, pompa, zawór zwrotny...).
class_name FluidLink
extends SystemElement

## Poniżej tej różnicy ciśnień przepływ liniowy (regularyzacja √Δp w zerze).
const LAMINAR_KPA: float = 0.5

var d: FluidLinkData
var from_i: int = -1
## -1 = otoczenie.
var to_i: int = -1
## Zawór/reduktor: otwarcie 0..1.
var open: float = 1.0
## Pompa: względne obroty (0..~1,2).
var speed: float = 0.0
## Przepływ w ostatnim kroku [L/s] (dodatni: from -> to).
var flow_l_s: float = 0.0
## Zawór zwrotny, nadmiarowy albo pompa (przepływ tylko w jedną stronę).
var one_way: bool = false
## Skróty z danych (bez sięgania do zasobu w pętli kroku).
var kind: int = 0
var min_fill: float = 0.0
## Różnica położeń do - od (hydrostatyka).
var dz: Vector3 = Vector3.ZERO
## Pompa pracuje bez płynu na ssaniu (grzanie, zużycie — S3).
var running_dry: bool = false
## Bieżące ciśnienie otwarcia CHECK/RELIEF i nastawa reduktora [kPa]
## (z `set_control`, inaczej jak w danych).
var crack_kpa: float = 0.0
var set_kpa: float = 0.0


func _init(p_data: FluidLinkData) -> void:
	d = p_data
	id = p_data.id
	position = p_data.position
	zone = p_data.zone
	open = 1.0 if p_data.normally_open else 0.0
	kind = p_data.kind
	min_fill = p_data.min_source_fill
	crack_kpa = p_data.cracking_kpa
	set_kpa = p_data.set_kpa
	one_way = p_data.kind == FluidLinkData.Kind.CHECK or p_data.kind == FluidLinkData.Kind.RELIEF \
		or p_data.kind == FluidLinkData.Kind.PUMP


func is_one_way() -> bool:
	return one_way


## Aktualizacja sterowania: położenie zaworu, obroty pompy.
func update_state(dt: float, env: SystemEnv, controls: SystemControls, p_to: float) -> void:
	match d.kind:
		FluidLinkData.Kind.VALVE:
			var target: float = 1.0 if d.normally_open else 0.0
			if d.control != &"":
				target = clampf(controls.get_value(d.control, 1.0 - target if d.invert_control else target), 0.0, 1.0)
				if d.invert_control:
					target = 1.0 - target
			var can_move: bool = d.drive == &"" or env.drive(d.drive) > 0.5
			if not faults.is_empty() and has_fault(SystemFault.Kind.STUCK):
				open = fault_value(SystemFault.Kind.STUCK, open)
			elif can_move:
				if d.travel_time_s <= 0.0:
					open = target
				else:
					open = move_toward(open, target, dt / d.travel_time_s)
		FluidLinkData.Kind.PUMP:
			var on: bool = controls.is_on(d.control, d.normally_open)
			var drv: float = env.drive(d.drive) if d.drive != &"" else d.drive_full
			speed = clampf(drv / d.drive_full, 0.0, 1.25) if on else 0.0
			if not faults.is_empty():
				if has_fault(SystemFault.Kind.SEIZED):
					speed = 0.0
				speed *= fault_value(SystemFault.Kind.DEGRADED, 1.0)
		FluidLinkData.Kind.RELIEF:
			if d.set_control != &"":
				crack_kpa = d.cracking_kpa + d.set_kpa * clampf(controls.get_value(d.set_control, 0.0), 0.0, 1.0)
		FluidLinkData.Kind.REGULATOR:
			if d.set_control != &"":
				set_kpa = d.set_kpa * clampf(controls.get_value(d.set_control, 0.0), 0.0, 1.0)
			if has_fault(SystemFault.Kind.STUCK):
				open = fault_value(SystemFault.Kind.STUCK, open)
			else:
				open = clampf((set_kpa - p_to) / maxf(d.band_kpa, 0.01), 0.0, 1.0)
				if not controls.is_on(d.control, d.normally_open):
					open = 0.0


## Przepływ i pochodna dQ/dΔp dla różnicy ciśnień dp (z hydrostatyką).
## Zwraca Vector2(q, dq). Połączenia jednokierunkowe (is_one_way) zwracają
## linearyzację stanu "otwarte" (q może wyjść ujemne poniżej progu otwarcia);
## o tym, czy są otwarte, decyduje sieć (zbiór aktywny), więc przejście
## zamknięte/otwarte jest ciągłe i nie drga.
func flow_law(dp: float) -> Vector2:
	var block: float = 1.0 if faults.is_empty() else fault_value(SystemFault.Kind.BLOCK, 1.0)
	var g: float = d.conductance * block
	match d.kind:
		FluidLinkData.Kind.PIPE:
			return sqrt_law(g, dp)
		FluidLinkData.Kind.VALVE, FluidLinkData.Kind.REGULATOR:
			return sqrt_law(g * open, dp)
		FluidLinkData.Kind.CHECK, FluidLinkData.Kind.RELIEF:
			return one_way_law(g, dp - crack_kpa)
		FluidLinkData.Kind.PUMP:
			var out: Vector2 = Vector2.ZERO
			var head: float = d.head_kpa * speed * speed
			if head > 0.0:
				out = Vector2(g * (dp + head), g)
			# Obejście (zawór zwrotny równoległy do pompy): tylko gdy ciśnienie
			# przed pompą wyższe niż za nią; bez pompy działa jak zawór zwrotny.
			var gb: float = d.bypass_conductance * block
			if gb > 0.0 and (dp > 0.0 or head <= 0.0):
				out += one_way_law(gb, dp)
			return out
	return Vector2.ZERO


## Reduktor: dodatkowa czułość przepływu na ciśnienie za nim
## (−∂Q/∂p_to z otwarcia), żeby krok niejawny nie wpadał w drgania.
func regulator_sensitivity(dp: float) -> float:
	if open <= 0.0 or open >= 1.0 or has_fault(SystemFault.Kind.STUCK):
		return 0.0
	var g: float = d.conductance * fault_value(SystemFault.Kind.BLOCK, 1.0)
	return maxf(sqrt_law(g, dp).x, 0.0) / maxf(d.band_kpa, 0.01)


## Jak sqrt_law, ale poniżej zera przedłużone liniowo (stan "otwarte").
static func one_way_law(g: float, x: float) -> Vector2:
	if x >= 0.0:
		return sqrt_law(g, x)
	var k: float = g / sqrt(LAMINAR_KPA)
	return Vector2(k * x, k)


## Q = G·√|Δp| ze znakiem; liniowo poniżej LAMINAR_KPA (ciągłe w progu).
## Pochodna to sieczna Q/Δp, nie styczna: przy sztywnych węzłach (ciecz
## w przewodach) krok niejawny z sieczną nie przestrzeliwuje wyrównania
## ciśnień (styczna √ niedoszacowuje spadku przepływu przy Δp -> 0).
static func sqrt_law(g: float, dp: float) -> Vector2:
	if g <= 0.0:
		return Vector2.ZERO
	var a: float = absf(dp)
	if a < LAMINAR_KPA:
		var k: float = g / sqrt(LAMINAR_KPA)
		return Vector2(k * dp, k)
	var s: float = sqrt(a)
	return Vector2(g * signf(dp) * s, g / s)


## Przewodność kryzy (otwór o polu area_mm2) dla cieczy o gęstości rho [kg/L]:
## Q[L/s] = Cd·A·√(2Δp/ρ) przy Δp w kPa.
static func orifice_conductance(area_mm2: float, rho: float, cd: float = 0.62) -> float:
	return cd * area_mm2 * 1e-3 * sqrt(2.0 / maxf(rho, 1e-6))
