## Wytrzymałość B-17 na ostrzał myśliwców: odłamki 20 mm krótkie, blok
## silnika i płyn w zbiorniku zatrzymują pociski, a seria przelotów Fw 190
## (FighterPassSim: celność i serie jak AI) zestrzeliwuje bombowiec średnio
## po ok. 6 przelotach (przy ~10 cel wydawał się zbyt odporny), prawie nigdy po pierwszym.
extends GdUnitTestSuite

const TESTBOX: String = "res://data/aircraft/testbox/aircraft.tres"


func _fm() -> FlightModel:
	var fm: FlightModel = FlightModel.new(load(TESTBOX) as AircraftData)
	fm.reset_level(6000.0, 72.0, 0.0)
	return fm


func test_cannon_shell_fragments_stay_local() -> void:
	var fm: FlightModel = _fm()
	var touched: PackedStringArray = fm.airframe.apply_hit(HitEvent.mg151_he(Vector3(-9.0, 3.0, 0.3), Vector3(0.0, -1.0, 0.05), 11))
	var skins: Dictionary = {}
	var far: int = 0
	for id: String in touched:
		if id.begins_with("skin/"):
			skins[id] = true
	# Dawniej 24 odłamki po 40 m: ~20 paneli z jednego pocisku.
	assert_int(skins.size()).is_between(1, 4)
	for e: Dictionary in fm.airframe.take_events():
		if e["type"] == "hole" and (e["pos"] as Vector3).distance_to(Vector3(-9.0, 0.6, 0.3)) > 2.5:
			far += 1
	assert_int(far).is_equal(0)


func test_engine_block_stops_bullet_and_loses_health() -> void:
	var fm: FlightModel = _fm()
	var e: Powerplant = fm.engines[0]
	var p: Vector3 = e.install.position + Vector3(0.0, 0.0, AirframeDamage.ENGINE_AFT_M)
	var touched: PackedStringArray = fm.airframe.apply_hit(HitEvent.mg131(p + Vector3(-5.0, 0.0, 0.0), Vector3.RIGHT, 3))
	assert_bool(touched.has("engine/1")).is_true()
	assert_float(e.engine_health).is_less(1.0)
	assert_float(e.engine_health).is_greater(0.8)
	# Pocisk zatrzymany w bloku: nie dolatuje do kadłuba.
	for id: String in touched:
		assert_bool(id.begins_with("skin/fus")).is_false()
	# Pocisk minowy na bloku: duży ubytek, ale silnik jeszcze pracuje.
	fm.airframe.apply_hit(HitEvent.mg151_he(p + Vector3(0.0, 0.0, -4.0), Vector3.BACK, 4))
	assert_float(e.engine_health).is_less(0.95)
	assert_float(e.engine_health).is_greater(0.0)


func test_full_tank_absorbs_round() -> void:
	var fm: FlightModel = _fm()
	var tank: FluidNode = fm.systems.fluid(&"fuel").node(&"main_2")
	tank.fluid_l = tank.d.volume_l
	var touched: PackedStringArray = fm.airframe.apply_hit(HitEvent.mg17(tank.position + Vector3(0.0, 3.0, 0.0), Vector3.DOWN, 9))
	assert_bool(touched.has("fuel/main_2")).is_true()
	# 7,92 mm traci energię w paliwie: nie wychodzi dolnym poszyciem daleko.
	var after_tank: int = touched.size() - touched.find("fuel/main_2") - 1
	assert_int(after_tank).is_less_equal(2)


func test_single_pass_rarely_downs_bomber() -> void:
	var downed: int = 0
	for i: int in 6:
		var s: FighterPassSim = FighterPassSim.new(500 + i * 131)
		s.max_passes = 1
		if s.run() == 1:
			downed += 1
	assert_int(downed).is_less_equal(1)


func test_about_six_passes_to_down_bomber() -> void:
	var total: int = 0
	var runs: int = 5
	var hits20: int = 0
	for i: int in runs:
		var s: FighterPassSim = FighterPassSim.new(1000 + i * 7919)
		s.max_passes = 25
		total += s.run()
		hits20 += s.hits_20mm
	var mean: float = float(total) / runs
	assert_float(mean).is_between(4.0, 10.0)
	# Historycznie ~20 trafień 20 mm na zestrzelenie B-17 (średnio).
	assert_float(float(hits20) / runs).is_between(10.0, 50.0)
