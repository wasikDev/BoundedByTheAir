## Gracz sterujący załogantem: wejście chodzenia i patrzenia, interakcja
## ze stanowiskiem, a na stanowisku pilota — drążek, pedały, gaz.
## Kamera pierwszoosobowa jest w układzie kadłuba (bez drgań od
## floating origin), plus drgania od silników i efekty przeciążeń.
class_name PlayerCrewController
extends Node

const MOUSE_SENS: float = 0.0025
## Szybkość ruchu sterów z klawiatury [pełne wychylenie / s].
const CONTROL_RATE: float = 1.5
const THROTTLE_RATE: float = 0.4

@export var mouse_look: bool = true

var crew: CrewMember
var aircraft: AircraftNode
var camera: Camera3D
var exterior_view: bool = false
var pilot_controls: ControlInputs = ControlInputs.new()
var _orbit_yaw: float = 0.6
var _orbit_pitch: float = -0.25
var _shake_time: float = 0.0


func setup(p_aircraft: AircraftNode, p_crew: CrewMember, p_camera: Camera3D) -> void:
	aircraft = p_aircraft
	crew = p_crew
	camera = p_camera
	camera.top_level = true
	camera.physics_interpolation_mode = Node.PHYSICS_INTERPOLATION_MODE_OFF
	pilot_controls.copy_from(aircraft.fm.controls)


func _unhandled_input(event: InputEvent) -> void:
	if event is InputEventMouseMotion and Input.mouse_mode == Input.MOUSE_MODE_CAPTURED:
		var mm: InputEventMouseMotion = event as InputEventMouseMotion
		if exterior_view:
			_orbit_yaw -= mm.relative.x * MOUSE_SENS
			_orbit_pitch = clampf(_orbit_pitch - mm.relative.y * MOUSE_SENS, -1.4, 1.4)
		else:
			crew.look_yaw -= mm.relative.x * MOUSE_SENS
			crew.look_pitch = clampf(crew.look_pitch - mm.relative.y * MOUSE_SENS, -1.45, 1.45)
	elif event is InputEventMouseButton and (event as InputEventMouseButton).pressed and mouse_look:
		Input.mouse_mode = Input.MOUSE_MODE_CAPTURED
	elif event.is_action_pressed(&"release_mouse"):
		Input.mouse_mode = Input.MOUSE_MODE_VISIBLE
	elif event.is_action_pressed(&"view_exterior"):
		exterior_view = not exterior_view
		aircraft.set_interior_visible(not exterior_view)
	elif event.is_action_pressed(&"interact"):
		if crew.state == CrewMember.State.SEATED:
			crew.stand_up()
			aircraft.pilot_input = null
		elif crew.try_sit():
			_sync_controls_from_aircraft()
			aircraft.pilot_input = pilot_controls
	elif crew.state == CrewMember.State.SEATED and _pilot_toggle(event):
		pass
	elif event.is_action_pressed(&"autopilot_toggle") and crew.state == CrewMember.State.SEATED:
		_sync_controls_from_aircraft()
		aircraft.engage_autopilot(not aircraft.autopilot_engaged)


func _physics_process(dt: float) -> void:
	if crew == null:
		return
	var seated: bool = crew.state == CrewMember.State.SEATED
	if seated:
		crew.move_input = Vector2.ZERO
		crew.grab_input = false
		_update_pilot_controls(dt)
	else:
		crew.move_input = Vector2(
				Input.get_axis(&"move_left", &"move_right"),
				Input.get_axis(&"move_back", &"move_forward"))
		crew.grab_input = Input.is_action_pressed(&"crew_grab")


func _update_pilot_controls(dt: float) -> void:
	var pc: ControlInputs = pilot_controls
	var e_target: float = Input.get_axis(&"pitch_down", &"pitch_up")
	var a_target: float = Input.get_axis(&"roll_left", &"roll_right")
	var r_target: float = Input.get_axis(&"yaw_left", &"yaw_right")
	pc.elevator = move_toward(pc.elevator, e_target, CONTROL_RATE * dt)
	pc.aileron = move_toward(pc.aileron, a_target, CONTROL_RATE * dt)
	pc.rudder = move_toward(pc.rudder, r_target, CONTROL_RATE * dt)
	var thr: float = Input.get_axis(&"throttle_down", &"throttle_up")
	for e: EngineControls in pc.engines:
		e.throttle = clampf(e.throttle + thr * THROTTLE_RATE * dt, 0.0, 1.0)
	# Trymer steru wysokości: kółko kręci się powoli (pełny zakres ok. 10 s).
	var brake: float = 1.0 if Input.is_action_pressed(&"brakes") else 0.0
	pc.brake_left = brake
	pc.brake_right = brake
	var trim: float = Input.get_axis(&"trim_nose_down", &"trim_nose_up")
	pc.elevator_trim = clampf(pc.elevator_trim + trim * 0.1 * dt, -1.0, 1.0)


## Przełączniki pilota (zdarzenia, nie ciągłe wejście).
func _pilot_toggle(event: InputEvent) -> bool:
	var pc: ControlInputs = pilot_controls
	if event.is_action_pressed(&"parking_brake"):
		pc.parking_brake = not pc.parking_brake
	elif event.is_action_pressed(&"tailwheel_lock"):
		pc.tailwheel_lock = not pc.tailwheel_lock
	elif event.is_action_pressed(&"gear_toggle"):
		pc.gear_down = not pc.gear_down
	elif event.is_action_pressed(&"flaps_down"):
		pc.flaps = minf(pc.flaps + 0.25, 1.0)
	elif event.is_action_pressed(&"flaps_up"):
		pc.flaps = maxf(pc.flaps - 0.25, 0.0)
	else:
		return false
	return true


## Siada w fotelu pilota i przejmuje stery (wołane np. przy starcie z pasa).
func sit_at_controls() -> void:
	if crew.try_sit(2.0):
		_sync_controls_from_aircraft()
		aircraft.pilot_input = pilot_controls


func _sync_controls_from_aircraft() -> void:
	var c: ControlInputs = aircraft.fm.controls
	pilot_controls.copy_from(c)


func _process(dt: float) -> void:
	if crew == null or camera == null:
		return
	var plane: Transform3D = aircraft.get_global_transform_interpolated()
	if exterior_view:
		var orbit: Basis = plane.basis * Basis(Vector3.UP, _orbit_yaw) * Basis(Vector3.RIGHT, _orbit_pitch)
		camera.global_transform = Transform3D(orbit, plane.origin + orbit * Vector3(0.0, 0.0, 32.0))
		return
	var eye: Transform3D = crew.get_global_transform_interpolated()
	var local: Transform3D = crew.eye_transform()
	local.origin = eye.origin + Vector3(0.0, CrewMember.EYE_HEIGHT, 0.0)
	_shake_time += dt
	# Drgania od silników: małe, szybkie, proporcjonalne do gazu.
	var thr: float = aircraft.fm.controls.throttle(0)
	var amp: float = 0.0015 * (0.3 + thr)
	local.origin += Vector3(sin(_shake_time * 61.0), sin(_shake_time * 47.0 + 1.0), 0.0) * amp
	camera.global_transform = plane * local
