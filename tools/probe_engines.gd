## Sonda: obroty i stan silników po starcie sceny głównej (diagnostyka).
## godot --headless --path . -s tools/probe_engines.gd
extends SceneTree

var _scene: Node
var _t: float = 0.0
var _next: float = 0.0

func _initialize() -> void:
	_scene = (load("res://scenes/flight_test/flight_test.tscn") as PackedScene).instantiate()
	root.add_child(_scene)

func _process(dt: float) -> bool:
	_t += dt
	if _t >= _next:
		_next += 2.0
		var ac: AircraftNode = _scene.get("aircraft")
		var fm: FlightModel = ac.fm
		var s: String = "t=%.1f ap=%s IAS=%.0f alt=%.0f" % [_t, ac.autopilot_engaged, fm.indicated_airspeed(), fm.state.altitude()]
		for i: int in fm.engines.size():
			var e: Powerplant = fm.engines[i]
			var c: EngineControls = fm.controls.engines[i]
			s += " | E%d run=%s rpm=%.0f thr=%.2f ign=%s mix=%s fuel=%s" % [i + 1, e.running, e.rpm, c.throttle, c.get("ignition"), c.get("mixture"), e.get("fuel_available")]
		print(s)
	return _t > 20.0
