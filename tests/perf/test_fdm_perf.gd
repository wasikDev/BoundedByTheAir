## Budżet CPU modelu lotu: 4 samoloty w pełnym FDM (L0) przy 120 Hz.
## Cel: < 25% ramki 60 FPS (4.2 ms na 2 kroki fizyki na klatkę).
## Instalacje pokładowe mają osobny budżet (test_systems_perf.gd, SYSTEMS.md §14).
extends GdUnitTestSuite


func test_four_full_fdm_aircraft_fit_budget() -> void:
	var data: AircraftData = (load("res://data/aircraft/testbox/aircraft.tres") as AircraftData).duplicate() as AircraftData
	data.systems = null
	var fms: Array[FlightModel] = []
	for i: int in 4:
		var fm: FlightModel = FlightModel.new(data, Atmosphere.new(i + 1))
		fm.atmosphere.turbulence_sigma = 1.0
		fm.reset_level(3000.0, 75.0)
		fm.controls.set_all_throttles(0.6)
		fms.append(fm)
	var steps: int = 1200
	var t0: int = Time.get_ticks_usec()
	for k: int in steps:
		for fm: FlightModel in fms:
			fm.step(1.0 / 120.0)
	var per_step_ms: float = float(Time.get_ticks_usec() - t0) / 1000.0 / steps
	var per_frame_ms: float = per_step_ms * 2.0
	print("PERF: 4x FDM krok %.3f ms, na klatkę 60 FPS %.3f ms (%d paneli/samolot)" % [per_step_ms, per_frame_ms, fms[0].panels.size()])
	var report: FileAccess = FileAccess.open("res://reports/perf_fdm.txt", FileAccess.WRITE)
	if report != null:
		report.store_line("4x FDM: %.3f ms/krok, %.3f ms/klatka 60 FPS" % [per_step_ms, per_frame_ms])
	assert_float(per_frame_ms).is_less(4.2)
