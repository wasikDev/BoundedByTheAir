## Samolot w scenie: wpina FlightModel w krok fizyki (120 Hz), ustawia
## transformację względem floating origin, buduje wnętrze (HullSpace)
## i grafikę z danych. Grafika tylko czyta stan symulacji.
class_name AircraftNode
extends Node3D

signal stepped

@export var aircraft_data: AircraftData
@export var start_altitude_m: float = 3000.0
@export var start_speed_ms: float = 75.0
@export var start_heading_deg: float = 0.0
@export var turbulence_sigma: float = 0.0
@export var turbulence_seed: int = 1
## Samolot graczy: przesuwa floating origin i ma pełne wnętrze.
@export var is_player_aircraft: bool = true
@export var build_visuals: bool = true

var fm: FlightModel
var autopilot: TestAutopilot = TestAutopilot.new()
var autopilot_engaged: bool = true
## Testy: zamraża symulację (stan ustawiany ręcznie).
var sim_frozen: bool = false
var hull: HullSpace
var world_origin: WorldOrigin
## Ręczne wejścia pilota (ustawia stanowisko pilota), gdy autopilot wyłączony.
var pilot_input: ControlInputs = null
## Węzły śmigieł modelu zewnętrznego (obracane wg przepustnicy).
var propellers: Array[Node3D] = []
var _interior_visual: Node3D

## Obroty śmigła [obr/min] na biegu jałowym i przy pełnej przepustnicy
## (wizualnie; prawdziwe obroty liczy model silnika od M2).
const PROP_RPM_IDLE: float = 500.0
const PROP_RPM_FULL: float = 1250.0


func _ready() -> void:
	process_physics_priority = -100  # przed załogą: g_eff z bieżącego kroku
	var atmo: Atmosphere = Atmosphere.new(turbulence_seed)
	atmo.turbulence_sigma = turbulence_sigma
	fm = FlightModel.new(aircraft_data, atmo)
	fm.reset_level(start_altitude_m, start_speed_ms, start_heading_deg)
	autopilot.target_altitude = start_altitude_m
	autopilot.target_airspeed = start_speed_ms
	autopilot.target_heading_deg = start_heading_deg
	world_origin = _find_origin()
	if world_origin != null and is_player_aircraft:
		world_origin.shift_to(fm.state.position)
	hull = HullSpace.new()
	hull.name = "HullSpace"
	add_child(hull)
	if aircraft_data.interior != null:
		InteriorBuilder.build_collision(aircraft_data.interior, hull)
	if build_visuals:
		var visual: Node3D = Node3D.new()
		visual.name = "Visual"
		add_child(visual)
		propellers = ExteriorBuilder.build(aircraft_data, visual)
		if aircraft_data.interior != null:
			InteriorBuilder.build_visual(aircraft_data.interior, visual)
			_interior_visual = visual.get_node("Interior") as Node3D
	_apply_transform()
	reset_physics_interpolation()


func _physics_process(dt: float) -> void:
	if sim_frozen:
		return
	if autopilot_engaged:
		autopilot.update(fm, dt)
	elif pilot_input != null:
		fm.controls.elevator = pilot_input.elevator
		fm.controls.aileron = pilot_input.aileron
		fm.controls.rudder = pilot_input.rudder
		fm.controls.throttle = pilot_input.throttle.duplicate()
	fm.step(dt)
	_apply_transform()
	if is_player_aircraft and world_origin != null:
		world_origin.update_focus(fm.state.position)
	stepped.emit()


func _process(dt: float) -> void:
	var throttle: PackedFloat32Array = fm.controls.throttle
	for i: int in propellers.size():
		var t: float = throttle[i] if i < throttle.size() else 0.0
		var rpm: float = lerpf(PROP_RPM_IDLE, PROP_RPM_FULL, clampf(t, 0.0, 1.0))
		# Patrząc od tyłu śmigła B-17 kręcą się w prawo (zgodnie z zegarem).
		propellers[i].rotate_object_local(Vector3.BACK, -rpm / 60.0 * TAU * dt)


## Wnętrze widać tylko od środka (w widoku zewnętrznym wystawałoby z modelu).
func set_interior_visible(on: bool) -> void:
	if _interior_visual != null:
		_interior_visual.visible = on


func engage_autopilot(on: bool) -> void:
	if on and not autopilot_engaged:
		# Przejmij bieżący lot jako cel.
		autopilot.target_altitude = fm.state.altitude()
		autopilot.target_airspeed = fm.airspeed_true
		var f: Vector3 = -fm.state.basis().z
		autopilot.target_heading_deg = rad_to_deg(atan2(f.x, -f.z))
		autopilot.bank_override_deg = NAN
		autopilot.pitch_override_deg = NAN
	autopilot_engaged = on


func _apply_transform() -> void:
	var pos: Vector3 = world_origin.to_scene(fm.state.position) if world_origin != null else fm.state.position.relative_to(DVec3.new())
	transform = Transform3D(fm.state.basis(), pos)


func _find_origin() -> WorldOrigin:
	var n: Node = get_parent()
	while n != null:
		if n is WorldOrigin:
			return n as WorldOrigin
		n = n.get_parent()
	return null
