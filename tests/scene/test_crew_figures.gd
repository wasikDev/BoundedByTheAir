## Postacie załogi R79 (CrewFigures): figura na każdym stanowisku z paczki,
## strzelcy stopami na podłodze, kula obraca figurę, a stanowisko zajęte
## przez gracza chowa swoją figurę.
extends GdUnitTestSuite

var _origin: WorldOrigin
var _aircraft: AircraftNode
var _crew: CrewMember


func before_test() -> void:
	_origin = auto_free(WorldOrigin.new())
	add_child(_origin)
	_aircraft = AircraftNode.new()
	_aircraft.aircraft_data = load("res://data/aircraft/testbox/aircraft.tres") as AircraftData
	_origin.add_child(_aircraft)
	_aircraft.sim_frozen = true
	_crew = CrewMember.new()
	_crew.aircraft = _aircraft
	_crew.position = Vector3(0.0, 0.4, 6.0)
	_aircraft.hull.add_child(_crew)


func test_figure_on_every_crew_station() -> void:
	var f: CrewFigures = _aircraft.crew_figures
	assert_object(f).is_not_null()
	assert_int(f.figures.size()).is_equal(CrewFigures.FIGURES.size())


func test_waist_gunners_stand_on_floor() -> void:
	for i: int in 3:
		await get_tree().physics_frame
	for st: StringName in [&"waist_left", &"waist_right"]:
		var fig: Node3D = _aircraft.crew_figures.figures[st]
		# Podłoga burt R75: y = -0.5.
		assert_float(fig.position.y).is_equal_approx(-0.5, 0.02)
		assert_float(fig.basis.get_scale().y).is_between(CrewFigures.MIN_FIT_SCALE - 0.001, 1.0)


func test_ball_figure_turns_with_ball() -> void:
	var fig: Node3D = _aircraft.crew_figures.figures[&"ball_turret"]
	var t: PoweredTurret = _aircraft.fuselage.find_child("BallTurret", true, false) as PoweredTurret
	var p0: Vector3 = fig.global_position
	t.aim_direction(Vector3(0.0, -1.0, -0.2))
	t.snap()
	assert_float(fig.global_position.distance_to(p0)).is_greater(0.05)


func test_seated_player_hides_own_station_figure() -> void:
	var f: CrewFigures = _aircraft.crew_figures
	f.observer = _crew
	var interior: InteriorData = _aircraft.aircraft_data.interior
	_crew.position = interior.station_positions[interior.station_index(&"copilot")]
	assert_bool(_crew.try_sit(0.3)).is_true()
	assert_str(_crew.station_name()).is_equal("copilot")
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool((f.figures[&"copilot"] as Node3D).visible).is_false()
	assert_bool((f.figures[&"pilot"] as Node3D).visible).is_true()
	_crew.stand_up()
	_crew.position = Vector3(0.0, 0.4, 6.0)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool((f.figures[&"copilot"] as Node3D).visible).is_true()
