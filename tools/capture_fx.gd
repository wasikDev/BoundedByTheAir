## Narzędzie deweloperskie: zrzuty efektów (scena fx_test) do reports/screens/fx/.
##   VK_ICD_FILENAMES=/opt/lavapipe/lvp_icd.json xvfb-run -s "-screen 0 1280x720x24" \
##     godot --path . --fixed-fps 60 -s res://tools/capture_fx.gd
## (--fixed-fps: każda klatka = 1/60 s, smugi mają czas się rozwinąć.)
extends SceneTree

const OUT: String = "res://reports/screens/fx"

var _scene: Node
var _frame: int = 0
var _shots: Array = []
var _spec: Camera3D
## Kamera w układzie samolotu (pozycja, cel) albo w świecie (_world_cam).
var _spec_pos: Vector3
var _spec_at: Vector3
var _world_cam: bool = false


func _initialize() -> void:
	DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path(OUT))
	_scene = (load("res://scenes/fx_test/fx_test.tscn") as PackedScene).instantiate()
	root.add_child(_scene)
	# [klatka zrzutu, nazwa, akcja (wykonywana 1 klatkę wcześniej albo w klatce "at")]
	_shots = [
		[12, "", func() -> void:
			(_scene.get("overlay") as Label).visible = false
			var p: PlayerCrewController = _scene.get("player")
			p.exterior_view = true
			_ac().set_interior_visible(false)
			_ac().fm.engines[1].turbo_fire = true
			_ac().fm.engines[2].oil_leak_l_s = 0.3
			_spectate(Vector3(-26, 7, 32), Vector3(-4, 0, 2))],
		[420, "fx1_engine_fire_oil_leak", Callable()],
		[422, "", func() -> void: _spectate(Vector3(-13, 2.5, 11), Vector3(-4.5, -0.3, 1.5))],
		[440, "fx1b_fire_close", Callable()],
		[442, "", func() -> void:
			var fx: AircraftFx = _ac().fx
			fx.on_leak(&"tank_3", &"fuel", 1.2, Vector3.ZERO, &"tank_main_3")
			fx.on_leak(&"tank_tokyo_R", &"fuel", 0.6, Vector3.ZERO, &"tank_tokyo_R")
			fx.on_leak(&"hyd", &"hydraulic", 0.3, Vector3.ZERO, &"hydraulic")
			fx.on_leak(&"oxy", &"oxygen", 2.0, Vector3.ZERO, &"oxygen_radio")
			_spectate(Vector3(24, -7, 26), Vector3(5, -0.5, 3))],
		[640, "fx2_fuel_hydraulic_leaks", Callable()],
		[642, "", func() -> void:
			_ac().fx.clear_sources()
			for e: Powerplant in _ac().fm.engines:
				e.turbo_fire = false
				e.oil_leak_l_s = 0.0
			var flak: FlakField = _scene.get("flak")
			flak.battery_error_m = 45.0
			flak.lead_time_s = 2.5
			flak.salvo()
			_spectate(Vector3(6, 9, 55), Vector3(0, 0, -160))],
		[672, "", func() -> void: (_scene.get("flak") as FlakField).salvo()],
		[702, "", func() -> void: (_scene.get("flak") as FlakField).salvo()],
		[740, "fx3_flak_bursts", Callable()],
		[742, "", func() -> void:
			(_scene.get("flak") as FlakField).salvo()
			_spectate(Vector3(45, 14, 70), Vector3(0, 0, -60))],
		[900, "fx3b_flak_field", Callable()],
		[902, "", func() -> void:
			_ac().fx.set_all_triggers(true)
			_spectate(Vector3(70, 30, 50), Vector3(0, 0, -30))],
		[990, "fx4_all_guns_tracers", Callable()],
		[992, "", func() -> void: _spectate(Vector3(4.5, 1.4, 11.5), Vector3(1.6, 0.25, 7.6))],
		[1010, "fx4b_waist_muzzle_flash", func() -> void: _ac().fx.gun(&"gun_waist_right").fire_round(_ac().point_velocity(_ac().global_position))],
		[1012, "", func() -> void: _spectate(Vector3(-2.5, 1.0, 21), Vector3(0, 0.05, 17.3))],
		[1030, "fx4c_tail_guns", func() -> void:
			_ac().fx.gun(&"gun_tail_left").fire_round(_ac().point_velocity(_ac().global_position))
			_ac().fx.gun(&"gun_tail_right").fire_round(_ac().point_velocity(_ac().global_position))],
		[1032, "", func() -> void:
			_ac().fx.set_all_triggers(false)
			var fw: FxWorld = FxWorld.of(_ac())
			fw.air_explosion(_ac().to_global(Vector3(140, 10, -260)), _ac().fm.state.velocity * 0.8)
			_spectate(Vector3(-10, 6, 40), Vector3(140, 10, -260))],
		[1065, "fx5_air_explosion", Callable()],
		[1067, "", func() -> void: _spectate(Vector3(35, 22, 110), Vector3(0, 0, 40))],
		[1300, "fx6_contrails", func() -> void:
			print("contrail: ", _ac().fx.intensity(&"engine_1_turbo", AircraftFx.Kind.CONTRAIL), " alt ", _ac().fm.state.altitude())],
		[1302, "", func() -> void:
			var fw: FxWorld = FxWorld.of(_ac())
			var p: Vector3 = _ac().global_position + Vector3(0, 0, -2000)
			p.y = -(_scene.get("world_origin") as WorldOrigin).origin.y
			fw.bomb_explosion(p)
			fw.bomb_explosion(p + Vector3(60, 0, 90))
			fw.bomb_explosion(p + Vector3(-50, 0, 170))
			_world(p + Vector3(420, 140, 330), p + Vector3(0, 45, 60))],
		[1322, "fx7a_bomb_fireball", Callable()],
		[1400, "fx7_bomb_explosions_ground", Callable()],
		[1402, "", func() -> void: _world(_spec_pos, _spec_at)],
		[1700, "fx7b_bomb_smoke_later", Callable()],
		[1702, "", func() -> void:
			_ac().fx.on_fire_zone(&"radio_fire", 0.8, Vector3.ZERO, &"cabin_radio")
			var p: PlayerCrewController = _scene.get("player")
			p.exterior_view = false
			_ac().set_interior_visible(true)
			if _spec != null:
				_spec.current = false
			var c: CrewMember = _scene.get("crew")
			c.stand_up()
			c.position = Vector3(0.0, -0.1, 1.6)
			c.look_yaw = PI
			c.look_pitch = -0.2
			p.camera.make_current()],
		[1880, "fx8_cabin_fire_radio", Callable()],
		[1882, "", func() -> void:
			_ac().fx.clear_sources()
			var p: PlayerCrewController = _scene.get("player")
			p.exterior_view = true
			_ac().set_interior_visible(false)
			var fx: AircraftFx = _ac().fx
			for i: int in 8:
				fx.on_hit(Vector3(randf_range(2.0, 8.0), 0.4, randf_range(-1.0, 2.0)), Vector3.UP, randf_range(0.3, 0.9))
			_spectate(Vector3(7, 5, 6), Vector3(4.5, 0.2, 0.5))],
		[1892, "fx9_flak_hits_debris", Callable()],
		[1960, "fx9b_holes_in_wing", Callable()],
		[1962, "", func() -> void:
			_ac().fx.on_fire_zone(&"wing_l", 1.0, Vector3.ZERO, &"tank_tokyo_L")
			_spectate(Vector3(-16, -5, 9), Vector3(-9, 0, 1))],
		[2220, "fx10_wing_fire_drips_haze", Callable()],
		[2222, "", func() -> void:
			_ac().fx.clear_sources()
			_ac().fx.drop_chaff()
			_ac().fx.fire_flare(Color(1.0, 0.15, 0.1))
			_ac().fx.drop_sky_marker(Color(0.95, 0.75, 0.1))
			_spectate(Vector3(18, 8, 55), Vector3(0, -8, 15))],
		[2330, "fx11_chaff_flare_marker", Callable()],
		[2332, "", func() -> void:
			_ac().fx.fire_flare(Color(0.2, 1.0, 0.3))
			var ap: TestAutopilot = _ac().autopilot
			ap.bank_override_deg = 60.0
			_spectate(Vector3(-22, 4, 28), Vector3(-14, 1, 2))],
		[2600, "fx12_turn_wingtip_vortices", Callable()],
		[2602, "", func() -> void:
			_ac().autopilot.bank_override_deg = NAN
			var fx: AircraftFx = _ac().fx
			fx.on_arc(&"wire", 1.0, Vector3.ZERO, &"cabin_radio")
			var p: PlayerCrewController = _scene.get("player")
			p.exterior_view = false
			_ac().set_interior_visible(true)
			_spec.current = false
			var c: CrewMember = _scene.get("crew")
			c.position = Vector3(0.0, -0.1, 1.9)
			c.look_yaw = PI
			c.look_pitch = -0.25
			p.camera.make_current()],
		[2700, "fx13_cabin_arcing", Callable()],
		[2702, "", func() -> void: _ac().fx.extinguisher_burst(&"cabin_radio")],
		[2740, "fx13b_cabin_co2", Callable()],
		[2742, "", func() -> void:
			_ac().fx.on_arc_stopped(&"wire")
			_scene.call("start_on_runway")
			var p: PlayerCrewController = _scene.get("player")
			p.pilot_controls.set_all_throttles(1.0)
			p.pilot_controls.parking_brake = true
			p.exterior_view = true
			_ac().set_interior_visible(false)
			_spectate(Vector3(-30, 6, 32), Vector3(-5, -1, 4))],
		[3000, "fx14_runup_prop_dust", Callable()],
	]


func _ac() -> AircraftNode:
	return _scene.get("aircraft") as AircraftNode


func _ensure_cam() -> void:
	if _spec == null:
		_spec = Camera3D.new()
		_spec.fov = 55.0
		_spec.near = 0.1
		_spec.far = 60000.0
		root.add_child(_spec)
	_spec.current = true


func _spectate(pos: Vector3, at: Vector3) -> void:
	_ensure_cam()
	_world_cam = false
	_spec_pos = pos
	_spec_at = at


func _world(pos: Vector3, at: Vector3) -> void:
	_ensure_cam()
	_world_cam = true
	_spec_pos = pos
	_spec_at = at


func _process(_dt: float) -> bool:
	_frame += 1
	if _spec != null and _spec.current:
		if _world_cam:
			_spec.global_transform = Transform3D(Basis(), _spec_pos).looking_at(_spec_at, Vector3.UP)
		else:
			var xf: Transform3D = _ac().get_global_transform_interpolated()
			_spec.global_transform = Transform3D(Basis(), xf * _spec_pos).looking_at(xf * _spec_at, xf.basis.y)
	var last: int = 0
	for s: Array in _shots:
		last = maxi(last, int(s[0]))
		var shot_name: String = s[1]
		var act: Callable = s[2]
		if shot_name == "" and _frame == int(s[0]) and act.is_valid():
			act.call()
		elif shot_name != "" and _frame == int(s[0]) - 1 and act.is_valid():
			act.call()
		if shot_name != "" and _frame == int(s[0]):
			var img: Image = root.get_viewport().get_texture().get_image()
			img.save_png("%s/%s.png" % [OUT, shot_name])
			print("saved ", shot_name)
	return _frame > last + 2
