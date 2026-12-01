## Narzędzie deweloperskie: zrzuty Bf 109 G-6 (model w locie, uszkodzenia,
## atak czołowy i od ogona z ogniem obu stron, trafienia w B-17) i lotniska
## polowego do reports/screens/fighters/*.png:
##   VK_ICD_FILENAMES=/opt/lavapipe/lvp_icd.json xvfb-run -s "-screen 0 1600x900x24" \
##     godot --path . --resolution 1600x900 --fixed-fps 60 -s res://tools/capture_fighters.gd
## --fixed-fps: każda klatka = 1/60 s symulacji (powtarzalne ujęcia walki).
## FIGHTER_TYPE=fw190a6 w środowisku: tylko ujęcia modelu w locie (01–04)
## dla Fw 190 A-6, z przedrostkiem „fw190_”.
extends SceneTree

const OUT: String = "res://reports/screens/fighters"

var _scene: Node
var _frame: int = 0
var _p: PlayerCrewController
var _a: AircraftNode
var _f: FighterNode
var _group: FighterGroup
## Lot w szyku przy bombowcu (ujęcia modelu i dymów): offset w układzie B-17.
var _formation: Vector3 = Vector3.INF
var _phase: int = 0
var _phase_frame: int = 0
var _cam_eye: Callable
var _shots: Array = []
var _done: bool = false


func _initialize() -> void:
	DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path(OUT))
	_scene = (load("res://scenes/flight_test/flight_test.tscn") as PackedScene).instantiate()
	_scene.set("start_altitude_m", 4500.0)
	root.add_child(_scene)


func _fw190() -> bool:
	return OS.get_environment("FIGHTER_TYPE") == "fw190a6"


func _shot(n: String) -> void:
	if _fw190():
		n = n.replace("bf109", "fw190")
	root.get_viewport().get_texture().get_image().save_png("%s/%s.png" % [OUT, n])
	print("zrzut ", n)
	_shots.append(n)


## Kamera: oko i cel w układzie B-17 (lub w świecie, gdy `world`).
func _look(eye: Vector3, target: Vector3, fov: float, world: bool = false) -> void:
	var plane: Transform3D = _a.get_global_transform_interpolated() if not world else Transform3D.IDENTITY
	var e: Vector3 = plane * eye
	var t: Vector3 = plane * target
	var up: Vector3 = plane.basis.y if not world else Vector3.UP
	if absf((t - e).normalized().dot(up.normalized())) > 0.97:
		up = -plane.basis.z
	_p.camera.global_transform = Transform3D(Basis.looking_at(t - e, up), e)
	_p.camera.fov = fov


func _spawn_formation(offset: Vector3) -> FighterNode:
	var d: FighterData = FighterData.fw190a6() if _fw190() else FighterData.bf109g6()
	var f: FighterNode = FighterNode.spawn(_a.get_parent() as Node3D, _a, _a.to_global(offset), _a.fm.state.velocity, 900 + _phase, d)
	f.set_physics_process(false)
	_formation = offset
	return f


func _hold_formation() -> void:
	if _f == null or not is_instance_valid(_f) or _formation == Vector3.INF:
		return
	var fl: FighterFlight = _f.flight
	fl.position = _a.position + _a.basis * _formation
	fl.velocity = _a.fm.state.velocity
	fl.up = _a.basis.y
	fl.alpha_rad = 0.04
	_f.damage.step(1.0 / 60.0)
	_f._apply_damage_state()
	_f._apply_transform()


func _next(phase: int) -> void:
	_phase = phase
	_phase_frame = 0


func _process(_dt: float) -> bool:
	_frame += 1
	_phase_frame += 1
	if _frame == 20:
		_p = _scene.get("player")
		_a = _p.aircraft
		for c: Node in _scene.find_children("*", "Control", true, false):
			(c as Control).visible = false
		_p.exterior_view = true
		_a.set_interior_visible(false)
		_p.set_process(false)
		_p.set_process_input(false)
		_p.set_process_unhandled_input(false)
		print("bronie B-17: ", _a.guns.map(func(g: CrewWeapon) -> String: return String(g.name)))
		_next(1)
	if _frame < 20:
		return false
	_hold_formation()
	match _phase:
		1:
			# Model w locie: obok skrzydła B-17, w szyku.
			if _phase_frame == 1:
				_f = _spawn_formation(Vector3(-30.0, 2.0, 0.0))
			var fp: Vector3 = _formation
			if _phase_frame >= 8 and _phase_frame <= 12:
				_look(fp + Vector3(-9.0, 1.5, -2.0), fp, 45.0)
			if _phase_frame == 12:
				_shot("01_bf109_flight_side")
			if _phase_frame >= 13 and _phase_frame <= 17:
				_look(fp + Vector3(-5.5, 1.2, -8.0), fp + Vector3(0, 0.2, -0.5), 50.0)
			if _phase_frame == 17:
				_shot("02_bf109_front_quarter")
			if _phase_frame >= 18 and _phase_frame <= 22:
				_look(fp + Vector3(-4.0, 5.0, 9.0), fp, 50.0)
			if _phase_frame == 22:
				_shot("03_bf109_rear_above")
			if _phase_frame >= 23 and _phase_frame <= 27:
				_look(Vector3(-0.53, 1.0, -2.6), fp, 55.0)
			if _phase_frame == 27:
				_shot("04_bf109_from_cockpit_window")
				if _fw190():
					quit()
					return true
			if _phase_frame == 28:
				# Uszkodzenia: chłodnica i silnik (biała smuga glikolu, dym).
				_f.damage.coolant_leak = 0.8
				_f.damage.oil_leak = 0.6
				_f.damage.engine_power = 0.45
			if _phase_frame >= 150 and _phase_frame <= 155:
				_look(fp + Vector3(-12.0, 3.0, 14.0), fp + Vector3(0, 0, 6.0), 50.0)
			if _phase_frame == 155:
				_shot("05_bf109_damaged_coolant_smoke")
			if _phase_frame == 156:
				_f.damage.fuel_fire = true
				_f.damage.engine_fire = true
				_f.damage.coolant_leak = 0.0
				_f.damage.fuel_leak = 0.0
			if _phase_frame >= 280 and _phase_frame <= 285:
				_look(fp + Vector3(-11.0, 3.0, 12.0), fp + Vector3(0, 0, 5.0), 50.0)
			if _phase_frame == 285:
				_shot("06_bf109_on_fire")
			if _phase_frame == 286:
				_formation = Vector3.INF
				var fw: FxWorld = FxWorld.of(_f)
				fw.air_explosion(_f.global_position, _a.fm.state.velocity, 0.45)
				_f.queue_free()
				_f = null
			if _phase_frame >= 300 and _phase_frame <= 305:
				_look(Vector3(-15.0, 4.0, 22.0), Vector3(-30.0, 2.0, -8.0), 55.0)
			if _phase_frame == 305:
				_shot("07_bf109_explosion")
				_next(2)
		2:
			# Atak czołowy: 109 z przodu, wyżej, strzela; widok z fotela pilota.
			if _phase_frame == 1:
				_group = FighterGroup.create(_a, 7)
				var fwd: Vector3 = -_a.basis.z
				var right: Vector3 = _a.basis.x
				var pos: Vector3 = _a.position + fwd * 1500.0 + right * 30.0 + Vector3.UP * 120.0
				_f = FighterNode.spawn(_a.get_parent() as Node3D, _a, pos, -fwd * 150.0, 77)
				_f.pilot.choose_attack(FighterPilot.Attack.HEAD_ON)
				_f.pilot.state = FighterPilot.State.ATTACK
				_f.pilot.aim_error_m = 2.0
				_f.pilot.aim_bias_rad = 0.0
				_f.pilot.aim_wobble_rad = 0.0
				_group.fighters.append(_f)
			if _f != null and is_instance_valid(_f):
				var d: float = _f.position.distance_to(_a.position)
				var firing: bool = _f.guns[0].rounds_fired > 4
				if _phase_frame % 20 == 0:
					print("czołowy: r=%.0f strzały=%d stan=%s trafienia w B-17=%d" % [d, _f.guns[0].rounds_fired, FighterPilot.State.keys()[_f.pilot.state], CombatHits.of(_a).hits_on_bombers])
				var fl: Vector3 = _a.to_local(_f.global_position)
				if firing and d < 620.0 and not _shots.has("08_head_on_from_pilot_seat"):
					_look(Vector3(-0.53, 0.95, -2.5), fl, 60.0)
					if _phase_frame % 2 == 0:
						_shot("08_head_on_from_pilot_seat")
				elif firing and d < 520.0 and not _shots.has("09_head_on_exterior"):
					_look(Vector3(9.0, 2.5, -14.0), fl, 45.0)
					if _phase_frame % 2 == 0:
						_shot("09_head_on_exterior")
				else:
					_look(Vector3(-0.53, 0.95, -2.5), fl, 60.0)
			if _shots.has("09_head_on_exterior") or _phase_frame > 900:
				if _f != null and is_instance_valid(_f):
					_f.queue_free()
				_f = null
				_next(3)
		3:
			# Atak od ogona; strzelec ogonowy odpowiada ogniem.
			if _phase_frame == 1:
				var fwd: Vector3 = -_a.basis.z
				var pos: Vector3 = _a.position - fwd * 900.0 + _a.basis.x * 40.0 + Vector3.UP * 60.0
				_f = FighterNode.spawn(_a.get_parent() as Node3D, _a, pos, fwd * 140.0, 78)
				_f.pilot.choose_attack(FighterPilot.Attack.TAIL)
				_f.pilot.state = FighterPilot.State.ATTACK
				_group.fighters.append(_f)
			if _f != null and is_instance_valid(_f):
				var tail: CrewWeapon = _a._find_gun(&"TailGun")
				if tail == null and not _a.guns.is_empty():
					for g: CrewWeapon in _a.guns:
						if String(g.name).to_lower().contains("tail"):
							tail = g
				var d: float = _f.position.distance_to(_a.position)
				if tail != null:
					var dir_local: Vector3 = (tail.get_parent() as Node3D).global_transform.affine_inverse().basis * (_f.global_position - tail.global_position)
					tail.aim_direction(dir_local.normalized())
					tail.update(1.0 / 60.0)
					tail.trigger = d < 800.0
				if _phase_frame % 20 == 0:
					print("ogon: r=%.0f trafienia 109=%d B-17=%d stan=%s" % [d, CombatHits.of(_a).hits_on_fighters, CombatHits.of(_a).hits_on_bombers, FighterPilot.State.keys()[_f.pilot.state]])
				var fl2: Vector3 = _a.to_local(_f.global_position)
				if d < 520.0 and _f.guns[0].rounds_fired > 4 and not _shots.has("10_tail_attack_exchange"):
					_look(Vector3(-16.0, 5.0, 26.0), (fl2 + Vector3(0, 0, 14.0)) * 0.5, 55.0)
					if _phase_frame % 2 == 0:
						_shot("10_tail_attack_exchange")
				elif _shots.has("10_tail_attack_exchange") and not _shots.has("11_tail_gunner_view"):
					_look(Vector3(1.5, 2.6, 20.0), fl2, 40.0)
					if _phase_frame % 2 == 0:
						_shot("11_tail_gunner_view")
				else:
					_look(Vector3(-16.0, 5.0, 26.0), (fl2 + Vector3(0, 0, 14.0)) * 0.5, 55.0)
			if _shots.has("11_tail_gunner_view") or _phase_frame > 900 or _f == null or not is_instance_valid(_f):
				for g: CrewWeapon in _a.guns:
					g.trigger = false
				if _f != null and is_instance_valid(_f):
					_f.queue_free()
				_f = null
				_next(4)
		4:
			# Trafienia w B-17 (20 mm i 13 mm): seria w burtę i skrzydło.
			if _phase_frame == 1:
				var ch: CombatHits = CombatHits.of(_a)
				var xf: Transform3D = _a.global_transform
				for k: int in 6:
					var from: Vector3 = xf * Vector3(-12.0, 1.0 + k * 0.1, 3.0 + k * 0.6)
					var to: Vector3 = xf * Vector3(-0.2, 0.6 + k * 0.1, 3.0 + k * 0.6)
					var rt: RoundBallistics.RoundType = RoundBallistics.mg151_20() if k % 2 == 0 else RoundBallistics.mg131()
					ch._hit_bomber(_a, from, to, rt, 1, (to - from).length() / 700.0)
				for k: int in 5:
					var from2: Vector3 = xf * Vector3(-7.0 - k * 0.8, 8.0, 1.0)
					var to2: Vector3 = xf * Vector3(-7.0 - k * 0.8, -2.0, 1.0)
					ch._hit_bomber(_a, from2, to2, RoundBallistics.mg131(), 1, 0.02)
				print("trafienia w B-17: ", ch.hits_on_bombers)
			if _phase_frame >= 30 and _phase_frame <= 35:
				_look(Vector3(-14.0, 4.0, 1.0), Vector3(0, 0.5, 3.0), 50.0)
			if _phase_frame == 35:
				_shot("12_b17_hits_20mm")
				_next(5)
		5:
			# Lotnisko polowe: B-17 zamrożony daleko, kamera nad lotniskiem.
			var fields: Array = _scene.get("airfields")
			if fields.is_empty():
				_next(6)
				return false
			var af: FieldAirfield = fields[0]
			if _phase_frame == 1:
				_a.sim_frozen = true
				_a.visible = false
				var wo: WorldOrigin = _scene.get("world_origin")
				wo.shift_to(wo.to_world(af.position))
				print("lotniska: ", fields.map(func(x: FieldAirfield) -> String: return x.title))
			var b: Transform3D = af.global_transform
			if _phase_frame >= 20 and _phase_frame <= 25:
				_look(b * Vector3(110.0, 70.0, 120.0), b * Vector3(0, 0, 0), 50.0, true)
			if _phase_frame == 25:
				_shot("13_airfield_overview")
			if _phase_frame >= 26 and _phase_frame <= 31:
				_look(b * Vector3(-6.0, 2.0, 18.0), b * Vector3(20.0, 1.5, -12.0), 60.0, true)
			if _phase_frame == 31:
				_shot("14_airfield_apron_ground")
			if _phase_frame >= 32 and _phase_frame <= 37:
				_look(b * Vector3(-30.0, 3.0, 20.0), b * Vector3(8.0, 1.0, 55.0), 55.0, true)
			if _phase_frame == 37:
				_shot("15_airfield_parked_row")
			if _phase_frame >= 38 and _phase_frame <= 43:
				_look(b * Vector3(-400.0, 300.0, -500.0), b * Vector3(0, 0, 0), 40.0, true)
			if _phase_frame == 43:
				_shot("16_airfield_from_300m")
				_next(6)
		6:
			_done = true
	if _done:
		print("ZROBIONE: ", _shots)
	return _done
