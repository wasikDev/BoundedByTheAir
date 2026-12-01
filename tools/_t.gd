extends SceneTree
func _initialize() -> void:
	var d: AircraftData = load("res://data/aircraft/testbox/aircraft.tres") as AircraftData
	var it: InteriorData = d.interior
	for i: int in it.station_names.size():
		print(it.station_names[i], " ", it.station_positions[i], " yaw ", it.station_yaw_deg[i])
	var fm: FlightModel = FlightModel.new(d)
	print(fm.oxygen.stations)
	quit()
