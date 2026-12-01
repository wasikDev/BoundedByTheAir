## Panel losowych awarii (F9): każdy przycisk trafia w istniejący hak.
extends GdUnitTestSuite

const TESTBOX: String = "res://data/aircraft/testbox/aircraft.tres"


func test_every_kind_triggers() -> void:
	var fm: FlightModel = FlightModel.new(load(TESTBOX) as AircraftData)
	fm.reset_level(3000.0, 75.0)
	var p: FailurePanel = auto_free(FailurePanel.new())
	p.flight_model = fm
	p.rng.seed = 7
	for k: Array in FailurePanel.KINDS:
		assert_str(p.trigger(k[0])).override_failure_message("brak haka: " + str(k[0])).is_not_empty()
	for i: int in 120:
		fm.step(1.0 / 120.0)
