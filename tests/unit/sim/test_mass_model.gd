## Masa i środek ciężkości na bieżąco: paliwo, Tokyo tanks, bomby,
## ruch załogi, zasilanie silników z ich zbiorników, trymery.
extends GdUnitTestSuite

const TESTBOX: String = "res://data/aircraft/testbox/aircraft.tres"
const DT: float = 1.0 / 120.0


func _data() -> AircraftData:
	return load(TESTBOX) as AircraftData


func test_default_load_matches_mission_weight() -> void:
	var mm: MassModel = MassModel.new(_data())
	print("mass=%.0f cg=%s inertia=%s fuel=%.0f kg" % [mm.mass, mm.cg, mm.inertia, mm.fuel_kg()])
	assert_float(mm.mass).is_between(24000.0, 27000.0)
	assert_float(mm.cg.length()).is_less(0.02)
	# Bez Tokyo tanks: 1700 gal = 4633 kg benzyny.
	assert_float(mm.fuel_kg()).is_equal_approx(1700.0 * Units.USGAL_TO_L * MassModel.FUEL_DENSITY_KG_L, 1.0)


func test_tokyo_tanks_add_mass_and_roll_inertia() -> void:
	var mm: MassModel = MassModel.new(_data())
	var m0: float = mm.mass
	var roll0: float = mm.inertia.z
	for i: int in mm.data.tanks.size():
		mm.fuel_l[i] = mm.data.tanks[i].capacity_l
	mm.recompute()
	assert_float(mm.mass - m0).is_equal_approx(1080.0 * Units.USGAL_TO_L * MassModel.FUEL_DENSITY_KG_L, 1.0)
	# 2,9 t paliwa 11 m od osi: przechylenie wyraźnie cięższe.
	assert_float(mm.inertia.z / roll0).is_greater(1.5)


func test_dropping_bombs_and_crew_walking_aft_move_cg() -> void:
	var mm: MassModel = MassModel.new(_data())
	var cg0: Vector3 = mm.cg
	mm.set_point(&"walker", Vector3(0.0, -0.1, -4.0), 100.0)
	mm.recompute()
	var cg_fwd: float = mm.cg.z
	mm.set_point(&"walker", Vector3(0.0, -0.1, 14.0), 100.0)
	mm.recompute()
	# 100 kg przechodzi 18 m na 25 t: CG o ok. 7 cm do tyłu.
	assert_float(mm.cg.z - cg_fwd).is_between(0.05, 0.09)
	mm.remove_point(&"walker")
	mm.recompute()
	var m_loaded: float = mm.mass
	for i: int in mm.data.payload.size():
		if mm.data.payload[i].kind == PointMassData.Kind.BOMBS:
			mm.payload_fill[i] = 0.0
	mm.recompute()
	# Komora R81: 8 bomb 500 lb.
	assert_float(m_loaded - mm.mass).is_equal_approx(4000.0 * Units.LB_TO_KG, 0.5)
	assert_float(mm.cg.y).is_greater(cg0.y)  # bomby wisiały poniżej CG


func test_tokyo_tanks_transfer_into_outboard_mains() -> void:
	var mm: MassModel = MassModel.new(_data())
	mm.fuel_l[0] = 1000.0
	mm.fuel_l[4] = 500.0
	var total: float = mm.fuel_l[0] + mm.fuel_l[4]
	for i: int in 120 * 60:
		mm.step_transfers(DT)
	assert_float(mm.fuel_l[4]).is_less(500.0 - 25.0)
	assert_float(mm.fuel_l[0] + mm.fuel_l[4]).is_equal_approx(total, 0.01)


func test_engines_burn_fuel_and_stop_when_their_tank_is_empty() -> void:
	var fm: FlightModel = FlightModel.new(_data())
	fm.reset_level(3000.0, 75.0)
	fm.controls.set_all_throttles(0.8)
	var m0: float = fm.mass
	for i: int in 120 * 60:
		fm.step(DT)
	var burned: float = m0 - fm.mass
	print("burned in 60 s: %.1f kg" % burned)
	# 4 silniki po ok. 150-300 kg/h przez minutę.
	assert_float(burned).is_between(8.0, 25.0)
	# Z instalacją paliwową zbiornik to węzeł sieci, a silnik dopala jeszcze
	# paliwo z przewodów, więc czeka dłużej.
	var wait_s: int = 5
	var tank: SystemElement = fm.systems.role("tank/1") if fm.systems != null else null
	if tank != null:
		(tank as FluidNode).fluid_l = 0.1
		wait_s = 90
	else:
		fm.mass_model.fuel_l[1] = 0.1
	for i: int in 120 * wait_s:
		fm.step(DT)
	assert_bool(fm.engines[1].running).is_false()
	assert_bool(fm.engines[0].running).is_true()


func test_elevator_trim_acts_like_held_elevator() -> void:
	var fm: FlightModel = FlightModel.new(_data())
	var elev: SurfaceData = null
	for s: SurfaceData in fm.data.surfaces:
		if s.control == SurfaceData.ControlSurface.ELEVATOR:
			elev = s
	fm.controls.elevator_trim = 0.5
	var trimmed: float = fm._deflection_for(elev)
	fm.controls.elevator_trim = 0.0
	fm.controls.elevator = 0.5 * fm.data.trim_authority
	assert_float(trimmed).is_equal_approx(fm._deflection_for(elev), 1e-5)
	# Trymer i drążek razem nie przekraczają pełnego wychylenia.
	fm.controls.elevator = 1.0
	fm.controls.elevator_trim = 1.0
	assert_float(absf(fm._deflection_for(elev))).is_equal_approx(elev.control_max_deg, 1e-5)
