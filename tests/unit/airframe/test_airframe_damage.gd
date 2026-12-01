## Uszkodzenia płatowca (docs/AIRFRAME.md §3–5): tor pocisku przez cele,
## dziury w poszyciu -> CL/CD, linki sterów, klapki trymu, klapy L/P,
## dźwigary i odpadanie części, adapter do instalacji pokładowych.
extends GdUnitTestSuite

const TESTBOX: String = "res://data/aircraft/testbox/aircraft.tres"
const DT: float = 1.0 / 120.0


func _fm(speed: float = 75.0) -> FlightModel:
	var fm: FlightModel = FlightModel.new(load(TESTBOX) as AircraftData)
	fm.reset_level(3000.0, speed, 0.0)
	return fm


func _panel(fm: FlightModel, n: StringName) -> AeroPanel:
	for p: AeroPanel in fm.panels:
		if p.data.name == n:
			return p
	return null


func _panel_i(fm: FlightModel, n: StringName) -> int:
	for i: int in fm.panels.size():
		if fm.panels[i].data.name == n:
			return i
	return -1


func _steps(fm: FlightModel, seconds: float) -> void:
	for i: int in int(seconds / DT):
		fm.step(DT)


func test_airframe_data_is_valid_and_built() -> void:
	var data: AircraftData = load(TESTBOX) as AircraftData
	assert_array(data.airframe.validate()).is_empty()
	var fm: FlightModel = _fm()
	assert_object(fm.airframe).is_not_null()
	assert_int(fm.airframe.skin.size()).is_greater(60)
	assert_int(fm.airframe.members.size()).is_greater(15)
	assert_object(fm.airframe.channel(&"elevator")).is_not_null()
	assert_int(fm.airframe.targets.size()).is_greater(150)


func test_bullet_through_wing_makes_entry_and_exit_and_hurts_lift() -> void:
	var fm: FlightModel = _fm()
	var af: AirframeDamage = fm.airframe
	var hit: HitEvent = HitEvent.mg131(Vector3(-6.0, 5.0, -0.2), Vector3.DOWN, 3)
	var touched: PackedStringArray = af.apply_hit(hit)
	assert_bool(touched.has("skin/wing_L2_up_front")).is_true()
	assert_bool(touched.has("skin/wing_L2_lo_front")).is_true()
	var up: SkinPanel = af.skin_panel(&"wing_L2_up_front")
	var lo: SkinPanel = af.skin_panel(&"wing_L2_lo_front")
	assert_int(up.holes.size()).is_equal(1)
	assert_bool(up.holes[0]["exit"]).is_false()
	assert_bool(lo.holes[0]["exit"]).is_true()
	assert_float(float(lo.holes[0]["d"])).is_greater(float(up.holes[0]["d"]))
	af.pre_step(DT, 0.0)
	var p: AeroPanel = _panel(fm, &"wing_L2")
	assert_float(p.cd_extra).is_greater(0.0)
	assert_float(p.cl_factor).is_less(1.0)
	assert_float(_panel(fm, &"wing_R2").cd_extra).is_equal(0.0)


func test_cannon_shell_explodes_with_large_hole_and_fragments() -> void:
	var fm: FlightModel = _fm()
	var af: AirframeDamage = fm.airframe
	var hit: HitEvent = HitEvent.mg151_he(Vector3(-5.0, 0.0, 7.5), Vector3.RIGHT, 11)
	var touched: PackedStringArray = af.apply_hit(hit)
	var ev: Array[Dictionary] = af.take_events()
	var explosions: int = 0
	var holes: int = 0
	var big: float = 0.0
	for e: Dictionary in ev:
		if e["type"] == "explosion":
			explosions += 1
		elif e["type"] == "hole":
			holes += 1
			big = maxf(big, float(e["d"]))
	assert_int(explosions).is_equal(1)
	assert_float(big).is_greater(0.2)
	# Kilka drobnych odłamków dziurawi poszycie przy wybuchu (zasięg
	# ~1,5 m, nie przez cały kadłub — AirframeDamage.FRAGMENT_RANGE_M).
	assert_int(holes).is_greater(2)
	assert_bool(touched.size() > 3).is_true()


func test_hits_are_deterministic_for_same_seed() -> void:
	var a: FlightModel = _fm()
	var b: FlightModel = _fm()
	var h1: PackedStringArray = a.airframe.apply_hit(HitEvent.mg151_he(Vector3(-5.0, 0.3, 3.5), Vector3(1.0, -0.1, 0.2), 42))
	var h2: PackedStringArray = b.airframe.apply_hit(HitEvent.mg151_he(Vector3(-5.0, 0.3, 3.5), Vector3(1.0, -0.1, 0.2), 42))
	assert_array(h1).is_equal(h2)


func test_tank_hit_injects_leak_into_fuel_system() -> void:
	var fm: FlightModel = _fm()
	var tank: FluidNode = fm.systems.role("tank/1") as FluidNode
	assert_object(tank).is_not_null()
	var touched: PackedStringArray = fm.airframe.apply_hit(HitEvent.mg131(tank.position + Vector3(0.0, 4.0, 0.0), Vector3.DOWN, 5))
	assert_bool(tank.has_fault(SystemFault.Kind.LEAK)).is_true()
	assert_float(tank.fault_value(SystemFault.Kind.LEAK, 0.0)).is_greater(50.0)
	assert_bool(touched.size() >= 3).is_true()


func test_instrument_panel_hit_breaks_dials() -> void:
	var fm: FlightModel = _fm()
	var alt: InstrumentUnit = fm.avionics.unit(&"altimeter")
	var o: Vector3 = alt.inst.position + Vector3(0.0, 0.0, -2.0)
	fm.airframe.apply_hit(HitEvent.mg17(o, Vector3.BACK, 2))
	assert_bool(alt.is_damaged()).is_true()
	assert_int(alt.glass).is_not_equal(InstrumentUnit.Glass.INTACT)


func test_intact_controls_follow_command_exactly() -> void:
	var fm: FlightModel = _fm()
	fm.controls.elevator = 0.4
	_steps(fm, 0.2)
	var ch: ControlChannel = fm.airframe.channel(&"elevator")
	var i: int = _panel_i(fm, &"htail_L")
	assert_float(fm.airframe.actual_deflection(i, -7.0)).is_equal(-7.0)
	assert_bool(ch.is_intact()).is_true()


func test_cut_elevator_cables_float_and_trim_tab_still_flies_it() -> void:
	var fm: FlightModel = _fm()
	var ch: ControlChannel = fm.airframe.channel(&"elevator")
	ch.run_pos.cut = true
	ch.run_neg.cut = true
	fm.controls.elevator = 1.0  # pełny drążek: nic się nie dzieje
	_steps(fm, 1.0)
	var neutral: float = ch.deflection[0]
	assert_float(absf(neutral)).is_less(8.0)
	# Klapka trymu w dół (trym „nos w górę”) podnosi ster pływający.
	fm.controls.elevator_trim = 1.0
	_steps(fm, 1.0)
	var trimmed_up: float = ch.deflection[0]
	fm.controls.elevator_trim = -1.0
	_steps(fm, 1.5)
	var trimmed_down: float = ch.deflection[0]
	assert_float(trimmed_up - trimmed_down).is_less(-4.0)
	assert_bool(ch.floating).is_true()


func test_one_cut_run_gives_one_way_control() -> void:
	var fm: FlightModel = _fm()
	var ch: ControlChannel = fm.airframe.channel(&"rudder")
	ch.run_neg.cut = true
	var i: int = _panel_i(fm, &"vtail")
	var max_deg: float = fm.panels[i].data.control_max_deg
	# Kierunek gałęzi „+” działa, „−” nie (ster wraca do położenia swobodnego).
	fm.controls.rudder = 1.0
	_steps(fm, 0.5)
	var pos_defl: float = ch.deflection[0]
	fm.controls.rudder = -1.0
	_steps(fm, 1.0)
	var neg_defl: float = ch.deflection[0]
	assert_float(absf(pos_defl)).is_greater(0.8 * max_deg)
	assert_float(absf(neg_defl)).is_less(0.4 * max_deg)


func test_cut_flap_torque_tube_gives_asymmetric_flaps_and_roll() -> void:
	var fm: FlightModel = _fm(55.0)
	fm.airframe.flaps.tube_cut[0] = true
	fm.controls.flaps = 1.0
	_steps(fm, 20.0)
	var fl: FlapSystem = fm.airframe.flaps
	assert_float(fl.position[1]).is_greater(0.9)
	assert_float(fl.position[0]).is_less(0.05)
	# Prawa klapa wysunięta: więcej siły nośnej z prawej -> przechył w lewo.
	var bank: float = rad_to_deg(atan2(fm.state.basis().x.y, fm.state.basis().y.y)) * -1.0
	assert_float(bank).is_less(-10.0)


func test_jammed_flap_jack_stalls_motor() -> void:
	var fm: FlightModel = _fm(55.0)
	fm.airframe.flaps.jack_jammed[1] = true
	fm.controls.flaps = 1.0
	_steps(fm, 3.0)
	assert_bool(fm.airframe.flaps.motor_stalled).is_true()
	assert_float(fm.airframe.flaps.position[0]).is_less(0.01)


func test_weakened_spars_fail_under_load_and_wing_tip_departs() -> void:
	var fm: FlightModel = _fm(90.0)
	var af: AirframeDamage = fm.airframe
	for id: StringName in [&"spar_front_L3", &"spar_rear_L3"]:
		var m: StructureMember = af.member(id)
		m.health = 0.08
	fm.controls.elevator = 0.6  # podciągnięcie: przeciążenie
	_steps(fm, 3.0)
	var lost: bool = false
	for e: Dictionary in af.take_events():
		if e["type"] == "section_lost":
			lost = true
	assert_bool(lost).is_true()
	assert_bool(_panel(fm, &"wing_L3").detached).is_true()
	assert_bool(_panel(fm, &"wing_L4").detached).is_true()
	assert_bool(_panel(fm, &"wing_L2").detached).is_false()
	# Kawałek skrzydła z lotką odpadł: linki lotek przecięte.
	assert_bool(af.channel(&"aileron").run_pos.cut).is_true()


func test_intact_wing_survives_normal_maneuver() -> void:
	var fm: FlightModel = _fm(90.0)
	fm.controls.elevator = 0.3
	_steps(fm, 3.0)
	for m: StructureMember in fm.airframe.members:
		assert_bool(m.failed).override_failure_message(String(m.id)).is_false()
	assert_float(fm.airframe.member(&"spar_front_L1").load_ratio).is_between(0.01, 0.6)


func test_large_hole_tears_in_slipstream() -> void:
	var fm: FlightModel = _fm(110.0)
	var sp: SkinPanel = fm.airframe.skin_panel(&"wing_R3_up_rear")
	var rng: RandomNumberGenerator = RandomNumberGenerator.new()
	sp.add_hole(sp.d.center, 0.6, false, HitEvent.Kind.HE, rng)
	var a0: float = sp.open_area_m2
	_steps(fm, 5.0)
	assert_float(sp.open_area_m2).is_greater(a0)


func test_cable_hit_cuts_elevator_run() -> void:
	var fm: FlightModel = _fm()
	var ch: ControlChannel = fm.airframe.channel(&"elevator")
	# Odcinek pod podłogą kadłuba między z=2 a z=8 (gałąź +: x = 0.05).
	var touched: PackedStringArray = fm.airframe.apply_hit(HitEvent.mg131(Vector3(5.0, -0.88, 5.0), Vector3.LEFT, 8))
	assert_bool(touched.has("cable/elevator/run_pos") or touched.has("cable/elevator/run_neg")).is_true()
	assert_bool(ch.run_pos.cut or ch.run_neg.cut or ch.run_pos.health < 1.0 or ch.run_neg.health < 1.0).is_true()
