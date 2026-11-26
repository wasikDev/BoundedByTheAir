## Budżet CPU instalacji pokładowych (docs/SYSTEMS.md §14): < 0,3 ms na
## samolot L0 na krok 120 Hz, ponad koszt samego modelu lotu. Mierzone
## naprzemiennie z tym samym samolotem bez instalacji (odporne na szum CPU).
extends GdUnitTestSuite

const BUDGET_MS: float = 0.3


func _fm(data: AircraftData) -> FlightModel:
	var fm: FlightModel = FlightModel.new(data, Atmosphere.new(1))
	fm.atmosphere.turbulence_sigma = 1.0
	fm.reset_level(3000.0, 75.0)
	fm.controls.set_all_throttles(0.6)
	return fm


func test_aircraft_systems_fit_budget() -> void:
	var data: AircraftData = load("res://data/aircraft/testbox/aircraft.tres") as AircraftData
	var bare: AircraftData = data.duplicate() as AircraftData
	bare.systems = null
	var with_sys: FlightModel = _fm(data)
	var without: FlightModel = _fm(bare)
	# Najkrótszy z powtórzonych przebiegów (szum maszyny wirtualnej tylko wydłuża czas).
	var t_with: int = 1 << 62
	var t_without: int = 1 << 62
	for rep: int in 20:
		var t0: int = Time.get_ticks_usec()
		for k: int in 240:
			with_sys.step(1.0 / 120.0)
		t_with = mini(t_with, Time.get_ticks_usec() - t0)
		t0 = Time.get_ticks_usec()
		for k: int in 240:
			without.step(1.0 / 120.0)
		t_without = mini(t_without, Time.get_ticks_usec() - t0)
	var per_step_ms: float = float(t_with - t_without) / 1000.0 / 240.0
	print("PERF: instalacje %.3f ms na samolot na krok (FDM bez instalacji %.3f ms)" % [per_step_ms, float(t_without) / 1000.0 / 240.0])
	assert_float(per_step_ms).is_less(BUDGET_MS)
