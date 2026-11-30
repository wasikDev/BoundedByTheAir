## Narzędzie deweloperskie: zrzuty gaśnicy CO2 i butli A-4 w rękach gracza
## (oczy postaci, z podpowiedziami i stanem w rogu) do reports/screens/equipment/.
##   VK_ICD_FILENAMES=/opt/lavapipe/lvp_icd.json xvfb-run -s "-screen 0 1280x720x24" \
##     godot --path . --fixed-fps 60 -s res://tools/capture_equipment.gd
extends SceneTree

const OUT: String = "res://reports/screens/equipment"
const RADIO_FLOOR: float = -0.58

var _scene: Node
var _frame: int = 0
var _steps: Array = []
var _done: int = 0


func _ac() -> AircraftNode:
	return _scene.get("aircraft") as AircraftNode


func _crew() -> CrewMember:
	return _scene.get("crew") as CrewMember


func _pl() -> PlayerCrewController:
	return _scene.get("player") as PlayerCrewController


## Stań w punkcie (x, z) na podłodze radia i patrz na punkt `at` (układ kadłuba).
func _stand_look(x: float, z: float, at: Vector3) -> void:
	var c: CrewMember = _crew()
	if c.state == CrewMember.State.SEATED:
		c.stand_up()
	c.position = Vector3(x, RADIO_FLOOR + 0.5 * CrewMember.HEIGHT + 0.02, z)
	c.velocity = Vector3.ZERO
	_look(at)


func _look(at: Vector3) -> void:
	var c: CrewMember = _crew()
	var eye: Vector3 = c.position + Vector3(0.0, c.eye_height(), 0.0)
	var d: Vector3 = (at - eye).normalized()
	c.look_yaw = atan2(-d.x, -d.z)
	c.look_pitch = asin(d.y)


func _mount_center(kind: CabinEquipment.Kind, near: Vector3) -> Vector3:
	var best: Vector3 = Vector3.INF
	for m: CabinEquipment.Mount in _ac().equipment.mounts:
		if m.kind == kind and m.center.distance_to(near) < best.distance_to(near):
			best = m.center
	return best


func _initialize() -> void:
	DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path(OUT))
	_scene = (load("res://scenes/flight_test/flight_test.tscn") as PackedScene).instantiate()
	root.add_child(_scene)
	var ext_at: Vector3 = Vector3(0.65, 0.55, 2.35)
	var fire_at: Vector3 = Vector3(-0.7, -0.2, 3.6)
	var a4_at: Vector3 = Vector3(-0.97, 0.84, 3.75)
	if OS.get_cmdline_user_args().has("niedotlenienie"):
		_hypoxia_steps()
		return
	# [klatka, nazwa zrzutu albo "", akcja przed zrzutem]
	_steps = [
		[40, "", func() -> void:
			var ov: Label = _scene.get("overlay") as Label
			if ov != null:
				ov.visible = false
			ext_at = _mount_center(CabinEquipment.Kind.EXTINGUISHER, ext_at)
			a4_at = _mount_center(CabinEquipment.Kind.OXYGEN, a4_at)
			_stand_look(0.35, 3.05, ext_at)],
		[100, "01_gasnica_na_grodzi", func() -> void: _look(ext_at)],
		[102, "", func() -> void:
			_pl().equip.interact()
			_ac().fm.systems.fire.ignite(&"radio_room", 2.0)
			var z: FireZones.Zone = _ac().fm.systems.fire.zone(&"radio_room")
			z.intensity = 0.8
			z.fuel_l = 3.0
			_look(fire_at)],
		[180, "02_pozar_z_gasnica_w_rece", func() -> void: _look(fire_at)],
		[182, "", func() -> void: _pl().equip.spraying = true],
		[230, "03_gaszenie", func() -> void: _look(fire_at)],
		[232, "", func() -> void:
			# Dalsze gaszenie przewinięte (render programowy jest wolny).
			var eq: PlayerEquipment = _pl().equip
			var z: FireZones.Zone = _ac().fm.systems.fire.zone(&"radio_room")
			var n: int = 0
			while z.intensity > 0.0 and n < 900:
				eq.physics(1.0 / 60.0)
				_ac().fm.systems.fire.step(1.0 / 60.0)
				n += 1
			eq.spraying = false],
		[300, "04_ugaszone", func() -> void: _look(fire_at)],
		[302, "", func() -> void: _stand_look(-0.2, 3.3, a4_at)],
		[330, "05_butla_a4_na_burcie", func() -> void: _look(a4_at)],
		[332, "", func() -> void:
			_pl().equip.interact()
			# Wysokość bojowa (25 000 ft) w otoczeniu kabiny: butla w użyciu.
			_ac().sim_frozen = true
			_look(Vector3(0.0, 0.2, 6.0))],
		[380, "06_z_butla_a4", func() -> void: pass],
		[382, "", func() -> void: _look(a4_at)],
		[400, "", func() -> void:
			_pl().equip.interact()
			_pl().equip.me.spo2 = 0.8
			_look(Vector3(0.0, 0.2, 6.0))],
		[430, "07_bez_butli_niedotlenienie", func() -> void: pass],
	]


## Tylko zrzuty niedotlenienia (argument "-- niedotlenienie"): szybko.
func _hypoxia_steps() -> void:
	var look: Vector3 = Vector3(0.0, 0.2, 6.0)
	_steps = [
		[40, "", func() -> void:
			var ov: Label = _scene.get("overlay") as Label
			if ov != null:
				ov.visible = false
			_stand_look(0.0, 3.3, look)
			_ac().sim_frozen = true],
		[80, "", func() -> void: _pl().equip.me.spo2 = 0.84],
		[90, "07a_niedotlenienie_lekkie", func() -> void: _pl().equip.me.spo2 = 0.84],
		[92, "", func() -> void: _pl().equip.me.spo2 = 0.78],
		[102, "07b_niedotlenienie_mocne", func() -> void: _pl().equip.me.spo2 = 0.78],
		[104, "", func() -> void: _pl().equip.me.spo2 = 0.73],
		[114, "07c_na_granicy_przytomnosci", func() -> void: _pl().equip.me.spo2 = 0.73],
	]


func _physics_process(_dt: float) -> bool:
	# Wysokość bojowa po zatrzymaniu modelu lotu (env nie jest wtedy liczone).
	if _ac() != null and _ac().sim_frozen:
		_ac().fm.systems.env.ambient_kpa = 37.6
		_ac().fm.systems.env.ambient_c = -35.0
	return false


func _process(_dt: float) -> bool:
	_frame += 1
	for s: Array in _steps:
		if _frame == int(s[0]):
			(s[2] as Callable).call()
			if String(s[1]) != "":
				var img: Image = root.get_viewport().get_texture().get_image()
				img.save_png("%s/%s.png" % [OUT, s[1]])
				print("saved ", s[1], "  hint: ", _hint_text(), "  status: ", _pl().equip.status_text().replace("\n", " | "))
	return _frame > int(_steps[-1][0]) + 2


func _hint_text() -> String:
	var h: Label = _pl().get("_hint") as Label
	return h.text if h != null else ""
