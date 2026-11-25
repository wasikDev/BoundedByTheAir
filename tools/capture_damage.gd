## Narzędzie deweloperskie: zrzuty uszkodzeń (docs/AIRFRAME.md) do
## reports/screens/damage/. Scenariusz: seria trafień w kokpit, kadłub
## i skrzydło, potem widoki z wnętrza i z zewnątrz.
##   VK_ICD_FILENAMES=/opt/lavapipe/lvp_icd.json xvfb-run -s "-screen 0 1280x720x24" godot --path . -s res://tools/capture_damage.gd
extends SceneTree

var _scene: Node
var _frame: int = 0
var _shots: Array = []
var _spec: Camera3D
var _spec_pos: Vector3
var _spec_at: Vector3


func _initialize() -> void:
	DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path("res://reports/screens/damage"))
	_scene = (load("res://scenes/flight_test/flight_test.tscn") as PackedScene).instantiate()
	root.add_child(_scene)
	_shots = [
		[60, "", func() -> void:
			(_scene.get("overlay") as Label).visible = false
			_damage()],
		[110, "d1_cockpit_panel_damaged", func() -> void:
			_crew(Vector3(-0.53, 0.6, -4.2), 0.0, -0.3, true)],
		[130, "d2_cockpit_dials_close", func() -> void:
			_crew(Vector3(-0.53, 0.6, -4.2), 0.05, -0.42, true)
			Input.action_press(&"zoom_view")],
		[150, "d3_windshield_cracked", func() -> void:
			Input.action_release(&"zoom_view")
			_crew(Vector3(-0.53, 0.6, -4.2), 0.0, 0.05, true)],
		[175, "d4_waist_light_through_holes", func() -> void:
			_crew(Vector3(-0.2, -0.1, 8.8), 0.0, 0.05, false)],
		[195, "d5_radio_roof_holes", func() -> void:
			_crew(Vector3(0.0, -0.1, 4.6), 0.0, 0.45, false)],
		[215, "d6_exterior_waist", func() -> void:
			var p: PlayerCrewController = _scene.get("player")
			p.exterior_view = true
			(_scene.get("aircraft") as AircraftNode).set_interior_visible(false)
			_spectate(Vector3(5.5, 1.2, 9.5), Vector3(0.9, 0.0, 7.0))],
		[235, "d7_exterior_wing_top", func() -> void:
			_spectate(Vector3(-4.0, 5.0, 3.0), Vector3(-6.0, 0.5, -0.5))],
		[255, "d8_exterior_overview", func() -> void:
			_spectate(Vector3(12.0, 7.0, 14.0), Vector3(0.0, 0.0, 3.0))],
	]


## Uszkodzenia jak po ataku myśliwca z prawej z góry i trafieniu flak w lewe skrzydło.
func _damage() -> void:
	if OS.get_environment("NO_DAMAGE") != "":
		return
	var a: AircraftNode = _scene.get("aircraft")
	var af: AirframeDamage = a.fm.airframe
	var av: Avionics = a.fm.avionics
	# Seria 13 mm w prawą burtę stanowisk burtowych i radia (z góry z prawej).
	for k: int in 9:
		var z: float = 6.2 + k * 0.45
		af.apply_hit(HitEvent.mg131(Vector3(5.0, 1.8 - k * 0.1, z), Vector3(-1.0, -0.25, 0.05), 100 + k))
	for k: int in 6:
		af.apply_hit(HitEvent.mg131(Vector3(0.6 - k * 0.2, 5.0, 3.0 + k * 0.35), Vector3(-0.1, -1.0, 0.1), 200 + k))
	# 20 mm HE w burtę przy oknie i w lewe skrzydło.
	af.apply_hit(HitEvent.mg151_he(Vector3(5.0, 0.4, 7.6), Vector3.LEFT, 301))
	af.apply_hit(HitEvent.mg151_he(Vector3(-6.0, 5.0, 0.0), Vector3.DOWN, 302))
	af.apply_hit(HitEvent.mg131(Vector3(-5.2, 5.0, -0.6), Vector3.DOWN, 303))
	af.apply_hit(HitEvent.mg131(Vector3(-6.8, 5.0, -0.3), Vector3.DOWN, 304))
	# Kokpit: pocisk przez wiatrochron i tablicę, odłamki w tarczach.
	af.apply_hit(HitEvent.mg17(Vector3(-0.4, 1.7, -8.0), Vector3(0.0, -0.33, 1.0), 401))
	for nm: StringName in [&"altimeter", &"vsi", &"rpm/1", &"oil_psi/1"]:
		var u: InstrumentUnit = av.unit(nm)
		var rng: RandomNumberGenerator = RandomNumberGenerator.new()
		rng.seed = hash(nm)
		u.take_hit(60.0 if nm == &"altimeter" else 20.0, Vector2(0.3, -0.2), rng)
	av.unit(&"oil_psi/1").obscured = 0.55
	av.unit(&"map/1").obscured = 0.4
	av.vacuum_leak = 1.0
	av.attitude_gyro.spin = 0.35
	av.attitude_gyro.tumbled = true


func _spectate(pos: Vector3, at: Vector3) -> void:
	if _spec == null:
		_spec = Camera3D.new()
		_spec.fov = 60.0
		root.add_child(_spec)
	_spec.current = true
	_spec_pos = pos
	_spec_at = at


func _crew(pos: Vector3, yaw: float, pitch: float, sit: bool) -> void:
	var c: CrewMember = _scene.get("crew")
	c.stand_up()
	c.position = pos
	if sit:
		c.try_sit()
	c.look_yaw = yaw
	c.look_pitch = pitch


func _process(_dt: float) -> bool:
	_frame += 1
	if _spec != null:
		var a: AircraftNode = _scene.get("aircraft")
		var xf: Transform3D = a.global_transform
		_spec.global_transform = Transform3D(Basis(), xf * _spec_pos).looking_at(xf * _spec_at, xf.basis.y)
	for s: Array in _shots:
		if _frame == int(s[0]) - 6:
			(s[2] as Callable).call()
		if _frame == int(s[0]) and String(s[1]) != "":
			var img: Image = root.get_viewport().get_texture().get_image()
			img.save_png("res://reports/screens/damage/%s%s.png" % [s[1], OS.get_environment("SHOT_SUFFIX")])
			print("saved ", s[1])
	return _frame > 265
