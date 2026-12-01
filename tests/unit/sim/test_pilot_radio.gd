## Pulpit radiowy pilotów (PilotRadio): radiokompas CONTROL/BAND, odbiorniki
## dowódcze, poziomy w słuchawkach i wskazówka radiokompasu.
extends GdUnitTestSuite


func _sc() -> SystemControls:
	var sc: SystemControls = SystemControls.new()
	for k: String in PilotRadio.DEFAULTS:
		sc.set_value(StringName(k), float(PilotRadio.DEFAULTS[k]))
	return sc


func test_adf_signal_needs_power_mode_and_band() -> void:
	assert_float(PilotRadio.adf_signal(PilotRadio.AdfMode.COMP, 1, true, 10000.0)).is_greater(0.5)
	assert_float(PilotRadio.adf_signal(PilotRadio.AdfMode.OFF, 1, true, 10000.0)).is_equal(0.0)
	assert_float(PilotRadio.adf_signal(PilotRadio.AdfMode.COMP, 1, false, 10000.0)).is_equal(0.0)
	assert_float(PilotRadio.adf_signal(PilotRadio.AdfMode.COMP, 0, true, 10000.0)).is_equal(0.0)
	assert_float(PilotRadio.adf_signal(PilotRadio.AdfMode.COMP, 1, true, 500000.0)).is_equal(0.0)
	assert_bool(PilotRadio.adf_points(PilotRadio.AdfMode.COMP, 0.6)).is_true()
	assert_bool(PilotRadio.adf_points(PilotRadio.AdfMode.ANT, 0.6)).is_false()
	assert_float(PilotRadio.adf_tuner_kc(1)).is_equal(PilotRadio.beacon_kc())


func test_default_command_receivers_are_tuned_to_stations() -> void:
	var sc: SystemControls = _sc()
	var best: Array = PilotRadio.cmd_best(sc)
	assert_int(int(best[1])).is_greater_equal(0)
	assert_float(float(best[0])).is_greater(0.3)
	for u: int in 3:
		sc.set_value(StringName("radio/cmd_tune_%d" % (u + 1)), 0.99)
	assert_int(int(PilotRadio.cmd_best(sc)[1])).is_equal(-1)


func test_headset_levels_follow_switches() -> void:
	var sc: SystemControls = _sc()
	var on: Dictionary = PilotRadio.headset(sc, 0.0, true)
	assert_float(float(on.noise) + float(on.tone) + float(on.voice)).is_greater(0.0)
	# Bez prądu radiostacji i bez radiokompasu: cisza.
	var off: Dictionary = PilotRadio.headset(sc, 0.0, false)
	assert_float(float(off.tone) + float(off.voice) + float(off.noise)).is_equal(0.0)
	# Radiokompas słychać przez AUDIO, TEL. wyłącza wszystko.
	var adf: Dictionary = PilotRadio.headset(sc, 0.7, false)
	assert_float(float(adf.tone)).is_greater(0.1)
	sc.set_value(&"radio/adf_audio", 0.0)
	assert_float(float(PilotRadio.headset(sc, 0.7, false).tone)).is_equal(0.0)
	sc.set_value(&"radio/cmd_tel", 0.0)
	var mute: Dictionary = PilotRadio.headset(sc, 0.7, true)
	assert_float(float(mute.tone) + float(mute.voice) + float(mute.noise)).is_equal(0.0)


func test_adf_needle_holds_outside_comp_and_nav_repeater_needs_power() -> void:
	var data: AircraftData = load("res://data/aircraft/testbox/aircraft.tres") as AircraftData
	var fm: FlightModel = FlightModel.new(data, Atmosphere.new())
	fm.reset_level(1000.0, 70.0, 0.0)
	# Instalacja 24 V w ruchu (radiokompas pobiera prąd).
	for i: int in 60:
		fm.step(1.0 / 60.0)
	var fi: FlightInstruments = FlightInstruments.new()
	fi.beacon_x = 5000.0
	fi.beacon_z = -5000.0
	fi.step(0.1, fm)
	var sc: SystemControls = fm.controls.systems
	var start: float = fi.values[&"adf_rel_deg"]
	assert_float(absf(start)).is_greater(1.0)
	assert_float(fi.values[&"nav_adf_rel_deg"]).is_equal(start)
	# ANT: wskazówka stoi mimo zmiany namiaru.
	sc.set_value(&"radio/adf_mode", PilotRadio.AdfMode.ANT)
	fi.beacon_x = -5000.0
	fi.step(0.1, fm)
	assert_float(fi.values[&"adf_rel_deg"]).is_equal(start)
	# COMP: wraca do radiolatarni; powtarzacz nawigatora bez prądu stoi.
	sc.set_value(&"radio/adf_mode", PilotRadio.AdfMode.COMP)
	sc.set_value(&"nav/power", 0.0)
	fi.step(0.1, fm)
	assert_float(fi.values[&"adf_rel_deg"]).is_not_equal(start)
	assert_float(fi.values[&"nav_adf_rel_deg"]).is_equal(start)
