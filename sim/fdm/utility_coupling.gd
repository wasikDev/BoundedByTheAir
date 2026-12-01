## Sprzężenie instalacji hydraulicznej, podciśnienia i odladzania (S5)
## z modelem lotu: wyłącznik ciśnieniowy pompy, pedały -> zawory hamulców,
## ciśnienie w cylindrach -> hamowanie kół, dźwignie osłon -> siłowniki,
## rozdzielacz odladzaczy, oblodzenie krawędzi natarcia i opór.
## Elementy znajdowane po rolach (SystemsData.roles); brak roli = brak
## tej części (samolot bez hydrauliki hamuje wprost z pedałów).
class_name UtilityCoupling
extends RefCounted

## Wyłącznik ciśnieniowy pompy hydraulicznej [kPa] (600 / 800 psi, HIST-TODO).
const PUMP_ON_KPA: float = 600.0 * 6.894757
const PUMP_OFF_KPA: float = 800.0 * 6.894757
## Ciśnienie w cylindrze hamulca: początek hamowania i pełne hamowanie [kPa].
const BRAKE_START_KPA: float = 400.0
const BRAKE_FULL_KPA: float = 4600.0
## Skok siłownika osłon silnika [L] (= COWL_STROKE_L w generatorze danych).
const COWL_STROKE_L: float = 0.3
## Rozdzielacz odladzaczy: cykl i czas pompowania jednej grupy [s] (HIST-TODO).
const DEICE_CYCLE_S: float = 40.0
const DEICE_INFLATE_S: float = 8.0
## Odladzacz napompowany od tego ciśnienia [kPa]; zrzuca lód grubszy niż ICE_SHED_MM.
const BOOT_INFLATED_KPA: float = 25.0
const ICE_SHED_MM: float = 1.5
const ICE_RESIDUAL_MM: float = 0.3
const ICE_MAX_MM: float = 40.0
## Opór: lód [m² na mm] i napompowany odladzacz [m²] na grupę (HIST-TODO).
const ICE_DRAG_M2_PER_MM: Array[float] = [0.04, 0.04, 0.02]
const BOOT_DRAG_M2: Array[float] = [0.15, 0.15, 0.06]
const BOOT_GROUPS: Array[StringName] = [&"wing_L", &"wing_R", &"tail"]
const BOOT_KEYS: Array[StringName] = [&"deice/boot_wing_L", &"deice/boot_wing_R", &"deice/boot_tail"]
## Przełączniki grup odladzaczy w kokpicie (rozdzielacz pomija wyłączone).
const GROUP_KEYS: Array[StringName] = [&"deice/group_wing_L", &"deice/group_wing_R", &"deice/group_tail"]
const COWL_KEYS: Array[StringName] = [&"hyd/cowl_move_1", &"hyd/cowl_move_2", &"hyd/cowl_move_3", &"hyd/cowl_move_4"]

var fm: FlightModel
var systems: AircraftSystems
var hyd: FluidNetwork
var vac: FluidNetwork
var accumulator: FluidNode
var brake_cyl: Array[FluidNode] = []
var cowl_valves: Array[FluidLink] = []
var boots: Array[FluidNode] = []
var _pump_load: DcLoad
var _pump_run: bool = false
## Położenie osłon silników 0..1 (faktyczne, siłowniki).
var cowl_position: PackedFloat64Array = PackedFloat64Array()
## Oblodzenie [mm/min] (pogoda; 0 = brak) i grubość lodu na grupach [mm].
var icing_rate_mm_min: float = 0.0
var ice_mm: PackedFloat64Array = PackedFloat64Array([0.0, 0.0, 0.0])
## Napompowanie odladzaczy 0..1.
var boot_inflation: PackedFloat64Array = PackedFloat64Array([0.0, 0.0, 0.0])
var deice_timer_s: float = 0.0
var _air_ready: bool = false


func _init(p_fm: FlightModel, p_systems: AircraftSystems) -> void:
	fm = p_fm
	systems = p_systems
	accumulator = systems.role("hyd_accumulator") as FluidNode
	if accumulator != null:
		hyd = systems.fluid(_net_of("hyd_accumulator"))
		for side: int in 2:
			brake_cyl.append(systems.role("brake/%d" % side) as FluidNode)
		for i: int in fm.engines.size():
			cowl_valves.append(hyd.link(StringName("cowl_%d" % (i + 1))) if i < COWL_KEYS.size() else null)
	_pump_load = systems.role("hyd_pump") as DcLoad
	cowl_position.resize(fm.engines.size())
	for i: int in fm.engines.size():
		cowl_position[i] = fm.controls.engines[i].cowl_flaps
	if systems.role("vac_manifold") != null:
		vac = systems.fluid(_net_of("vac_manifold"))
		for g: StringName in BOOT_GROUPS:
			boots.append(systems.role("boots/%s" % g) as FluidNode)


func _net_of(role: String) -> StringName:
	return StringName(str(systems.data.roles[role]).split("/")[0])


## Przed krokiem instalacji: sterowania wynikające z dźwigni i automatów.
func pre_step(dt: float) -> void:
	var sc: SystemControls = systems.controls
	var c: ControlInputs = fm.controls
	if accumulator != null:
		# Wyłącznik ciśnieniowy z histerezą; przełącznik pompy = automat/wyłączona.
		var p: float = accumulator.pressure_kpa
		if p < PUMP_ON_KPA:
			_pump_run = true
		elif p > PUMP_OFF_KPA:
			_pump_run = false
		sc.set_value(&"hyd/pump_run", 1.0 if _pump_run and sc.is_on(&"hyd/pump", true) else 0.0)
		var park: float = 1.0 if c.parking_brake else 0.0
		sc.set_value(&"hyd/brake_L", maxf(c.brake_left, park))
		sc.set_value(&"hyd/brake_R", maxf(c.brake_right, park))
		for i: int in cowl_valves.size():
			if cowl_valves[i] != null:
				var want: float = c.engines[i].cowl_flaps
				sc.set_value(COWL_KEYS[i], 1.0 if absf(want - cowl_position[i]) > 0.005 else 0.0)
	if vac != null:
		if not _air_ready:
			# Przewody powietrza startują pod ciśnieniem otoczenia.
			for nd: FluidNode in vac.nodes:
				nd.fluid_l = nd.d.volume_l * systems.env.ambient_kpa / SystemEnv.P_STD_KPA
			_air_ready = true
		# Rozdzielacz: grupy pompowane po kolei, potem przerwa do końca cyklu.
		var on: bool = sc.is_on(&"deice/on", false)
		deice_timer_s = fposmod(deice_timer_s + dt, DEICE_CYCLE_S) if on else 0.0
		for gi: int in BOOT_KEYS.size():
			var t0: float = gi * DEICE_INFLATE_S
			var group_on: bool = sc.is_on(GROUP_KEYS[gi], true)
			sc.set_value(BOOT_KEYS[gi], 1.0 if on and group_on and deice_timer_s >= t0 and deice_timer_s < t0 + DEICE_INFLATE_S else 0.0)


## Po kroku instalacji: hamulce, osłony, odladzacze i lód.
func post_step(dt: float) -> void:
	if accumulator != null:
		var b: Vector2 = Vector2.ZERO
		for side: int in brake_cyl.size():
			var cyl: FluidNode = brake_cyl[side]
			var f: float = 0.0
			if cyl != null:
				f = clampf((cyl.pressure_kpa - BRAKE_START_KPA) / (BRAKE_FULL_KPA - BRAKE_START_KPA), 0.0, 1.0)
			b[side] = f
		fm.gear.brake_from_systems = b
		for i: int in cowl_valves.size():
			var v: FluidLink = cowl_valves[i]
			if v == null:
				continue
			var want: float = fm.controls.engines[i].cowl_flaps
			var step: float = absf(v.flow_l_s) * dt / COWL_STROKE_L
			cowl_position[i] = move_toward(cowl_position[i], want, step)
			fm.engines[i].cowl_position = cowl_position[i]
	if vac != null:
		var rate: float = icing_rate_mm_min / 60.0 * dt
		for gi: int in boots.size():
			var bn: FluidNode = boots[gi]
			boot_inflation[gi] = clampf(bn.pressure_kpa / BOOT_INFLATED_KPA, 0.0, 1.0) if bn != null else 0.0
			ice_mm[gi] = minf(ice_mm[gi] + rate, ICE_MAX_MM)
			# Napompowany odladzacz kruszy lód, o ile ten jest dość gruby.
			if boot_inflation[gi] >= 1.0 and ice_mm[gi] > ICE_SHED_MM:
				ice_mm[gi] = ICE_RESIDUAL_MM


## Dodatkowy opór lodu i napompowanych odladzaczy (siła w układzie samolotu).
func drag_body(v_air_body: Vector3, rho: float) -> Vector3:
	if vac == null:
		return Vector3.ZERO
	var area: float = 0.0
	for gi: int in ice_mm.size():
		area += ICE_DRAG_M2_PER_MM[gi] * ice_mm[gi] + BOOT_DRAG_M2[gi] * boot_inflation[gi]
	var speed: float = v_air_body.length()
	if speed < 0.5 or area <= 0.0:
		return Vector3.ZERO
	return -v_air_body / speed * (0.5 * rho * speed * speed * area)
