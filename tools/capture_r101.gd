## Narzędzie deweloperskie: zrzuty płatowca R101 (FuselageModel.R101_PATH):
## nos i kabina ze stanowisk w środku oraz z zewnątrz (bok, 3/4 przód, spód,
## przód, góra, całość) do reports/screens/r101/<prefiks>_*.png.
##   VK_ICD_FILENAMES=/opt/lavapipe/lvp_icd.json xvfb-run -s "-screen 0 1600x900x24" \
##     godot --path . --resolution 1600x900 --fixed-fps 60 -s res://tools/capture_r101.gd [-- prefiks [i|e]]
## "i" / "e": tylko zrzuty ze środka / z zewnątrz.
extends "res://tools/capture_crew.gd"


func _initialize() -> void:
	super._initialize()
	var args: PackedStringArray = OS.get_cmdline_user_args()
	var prefix: String = args[0] if args.size() > 0 else "r101"
	OUT_DIR = "res://reports/screens/r101"
	DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path(OUT_DIR))
	var inside: Array = [
		["i1_pilot", func() -> void:
			(_scene.get("overlay") as Label).visible = false
			_sit(&"pilot", -0.25, -0.12)],
		["i2_pilot_window", func() -> void:
			_sit(&"pilot", 1.1, -0.05)],
		["i3_copilot_from_pilot", func() -> void:
			_sit(&"pilot", -1.1, -0.2)],
		["i4_bombardier", func() -> void:
			_sit(&"bombardier", 0.0, -0.2)],
		["i5_bombardier_down", func() -> void:
			_sit(&"bombardier", 0.5, -0.9)],
		["i6_navigator_fwd", func() -> void:
			_stand(Vector3(-0.3, 0.0, -4.3), -0.78, 0.0, -0.25)],
		["i7_nose_aft", func() -> void:
			_stand(Vector3(0.1, 0.0, -5.7), -0.78, PI - 0.3, -0.3)],
		["i8_nose_from_tunnel", func() -> void:
			_stand(Vector3(0.0, 0.0, -3.4), -0.78, 0.0, -0.2)],
		["ib1_bulkhead_from_nav", func() -> void:
			_stand(Vector3(0.15, 0.0, -5.2), -0.78, PI + 0.12, -0.08)],
		["ib2_bulkhead_tunnel", func() -> void:
			_stand(Vector3(0.0, 0.0, -4.9), -0.78, PI, -0.45)],
		["ib3_bulkhead_from_tunnel", func() -> void:
			_stand(Vector3(0.0, 0.0, -3.1), -1.05, 0.0, -0.1, 0.9)],
		["ib4_opening_low", func() -> void:
			_stand(Vector3(0.0, 0.0, -4.7), -0.78, PI, -0.15, 1.1)],
		["ib5_opening_crouch", func() -> void:
			_stand(Vector3(0.0, 0.0, -4.5), -0.78, PI, 0.0, 0.8)],
		["ic1_radio_ceiling", func() -> void:
			_sit(&"pilot", 0.0, 0.0)
			_look_at_ceiling_radio()],
		["ic2_radio_ceiling_copilot", func() -> void:
			_sit(&"copilot", 0.0, 0.0)
			_look_at_ceiling_radio()],
		["in1_nav_electrical", func() -> void:
			var box: Node3D = _scene.find_child("Panel_nav_electrical", true, false) as Node3D
			var at: Vector3 = box.position if box != null else Vector3(-0.8, -0.2, -5.0)
			_stand(Vector3(at.x + 0.75, 0.0, at.z), -0.78, 0.0, 0.0)
			var c: CrewMember = _crew()
			var d: Vector3 = (at - (c.position + Vector3(0.0, c.eye_height(), 0.0))).normalized()
			c.look_yaw = atan2(-d.x, -d.z)
			c.look_pitch = asin(d.y)],
		["i9_cockpit_from_engineer", func() -> void:
			_stand(Vector3(0.0, 0.0, -1.7), -0.6, 0.0, -0.15)],
	]
	var outside: Array = [
		["e1_nose_side", func() -> void:
			_ext(-1.57, -0.32, 6.0, Vector3(0.0, 0.1, -4.2))],
		["e2_nose_34_front", func() -> void:
			_ext(PI - 0.75, -0.18, 6.5, Vector3(0.0, 0.1, -4.6))],
		["e3_nose_below", func() -> void:
			_ext(PI - 1.0, 0.45, 6.0, Vector3(0.0, -0.3, -4.4))],
		["e4_nose_front", func() -> void:
			_ext(PI, -0.08, 6.0, Vector3(0.0, 0.1, -5.0))],
		["e5_nose_top", func() -> void:
			_ext(PI - 0.5, -0.75, 7.5, Vector3(0.0, 0.2, -3.8))],
		["e6_nose_34_rear", func() -> void:
			_ext(-0.9, -0.35, 7.0, Vector3(0.0, 0.3, -4.0))],
		["e7_full_34", func() -> void:
			_ext(PI - 0.8, -0.2, 30.0)],
		["e8_full_side", func() -> void:
			_ext(-1.57, -0.04, 30.0)],
	]
	var list: Array = []
	if not args.has("e"):
		list.append_array(inside)
	if not args.has("i"):
		list.append_array(outside)
	# CAPTURE_ONLY=i1,i8: tylko te zrzuty; CAPTURE_HIDE=Skin,Det_: schowane
	# siatki (szukanie, co widać); CAPTURE_NOSHADOW=1: światła bez cieni.
	var only: PackedStringArray = OS.get_environment("CAPTURE_ONLY").split(",", false)
	_shots = []
	var frame: int = 90
	for s: Array in list:
		if not only.is_empty() and not Array(only).any(func(o: String) -> bool: return String(s[0]).begins_with(o)):
			continue
		var cb: Callable = s[1]
		_shots.append([frame, "%s_%s" % [prefix, s[0]], func() -> void:
			cb.call()
			_debug_hide()])
		frame += 20


## Patrz na pulpit radiowy pod sufitem kokpitu (gałka CONTROL radiokompasu).
func _look_at_ceiling_radio() -> void:
	var ck: Cockpit = (_scene.get("aircraft") as AircraftNode).cockpit
	for c: CockpitControlData in ck.data.controls:
		if c.name == &"cmd_cw":
			var at: Vector3 = ck.transform * c.position
			var cm: CrewMember = _crew()
			var d: Vector3 = (at - (cm.position + Vector3(0.0, cm.eye_height(), 0.0))).normalized()
			cm.look_yaw = atan2(-d.x, -d.z)
			cm.look_pitch = asin(d.y)


func _debug_hide() -> void:
	for nm: String in OS.get_environment("CAPTURE_HIDE").split(",", false):
		for n: Node in _scene.find_children(nm, "Node3D", true, false):
			(n as Node3D).visible = false
	if OS.get_environment("CAPTURE_NOSHADOW") == "1":
		for n: Node in root.find_children("*", "Light3D", true, false):
			(n as Light3D).shadow_enabled = false
