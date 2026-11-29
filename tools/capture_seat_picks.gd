## Narzędzie deweloperskie: przy każdym stanowisku postać wstaje z fotela
## (tam, gdzie się stoi przy stanowisku) i patrzy na pole siadania: zrzut
## z podświetlonym pierścieniem i podpowiedzią do reports/screens/seat_picks/.
##   VK_ICD_FILENAMES=/opt/lavapipe/lvp_icd.json xvfb-run -s "-screen 0 1280x720x24" \
##     godot --path . --fixed-fps 60 -s res://tools/capture_seat_picks.gd
extends SceneTree

const OUT: String = "res://reports/screens/seat_picks"
const STEP: int = 40

var _scene: Node
var _frame: int = 0
var _n: int = 0


func _crew() -> CrewMember:
	return _scene.get("crew")


func _interior() -> InteriorData:
	return (_scene.get("aircraft") as AircraftNode).aircraft_data.interior


func _initialize() -> void:
	DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path(OUT))
	_scene = (load("res://scenes/flight_test/flight_test.tscn") as PackedScene).instantiate()
	root.add_child(_scene)


func _process(_dt: float) -> bool:
	_frame += 1
	if _frame == 2:
		(_scene.get("overlay") as Label).visible = false
		_n = _interior().station_names.size()
	if _frame < 60 or _n == 0:
		return false
	var k: int = (_frame - 60) / STEP
	var ph: int = (_frame - 60) % STEP
	if k >= _n:
		return true
	var c: CrewMember = _crew()
	var it: InteriorData = _interior()
	if ph == 0:
		if c.state == CrewMember.State.SEATED:
			c.stand_up()
		c.position = it.access_point(k)
		c.velocity = Vector3.ZERO
		c.try_sit(0.5)
		(_scene.get("player") as PlayerCrewController)._update_weapon()
	elif ph == 2:
		c.stand_up()
		(_scene.get("player") as PlayerCrewController)._update_weapon()
	elif ph >= 20 and ph < STEP - 1:
		var eye: Vector3 = c.eye_transform().origin
		var d: Vector3 = (it.pick_point(k) - eye).normalized()
		c.look_yaw = atan2(-d.x, -d.z)
		c.look_pitch = asin(d.y)
	elif ph == STEP - 1:
		var eye: Vector3 = c.eye_transform().origin
		var hit: int = c.aimed_station(eye, -c.eye_transform().basis.z)
		print("%s: celuje w %s (oko %s, pole %s, odl. %.2f)" % [it.station_names[k],
				it.station_names[hit] if hit >= 0 else "-", eye, it.pick_point(k), eye.distance_to(it.pick_point(k))])
		var img: Image = root.get_viewport().get_texture().get_image()
		img.save_png("%s/%02d_%s.png" % [OUT, k, it.station_names[k]])
	return false
