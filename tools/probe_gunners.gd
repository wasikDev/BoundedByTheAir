## Sonda: strzelcy AI B-17 kontra NF=<n> Fw 190 w flight_test (TMAX=<s>):
## strzały B-17, trafienia w myśliwce (celność), trafienia w B-17.
##   godot --headless --path . --fixed-fps 60 -s res://tools/probe_gunners.gd
extends SceneTree
var _scene: Node
var _a: AircraftNode
var _g: FighterGroup
var _t: float = 0.0
var _next: float = 0.0
var _fired0: int = -1
func _initialize() -> void:
	_scene = (load("res://scenes/flight_test/flight_test.tscn") as PackedScene).instantiate()
	_scene.set("start_altitude_m", 6000.0)
	root.add_child(_scene)
func _fired() -> int:
	var n: int = 0
	for k: Variant in _a.fx.guns:
		n += (_a.fx.guns[k] as GunFx).rounds_fired
	return n
func _physics_process(dt: float) -> bool:
	_t += dt
	if _a == null and _t > 0.5:
		_a = _scene.get("aircraft")
		_g = _scene.call("launch_fighters", int(OS.get_environment("NF")) if OS.get_environment("NF") != "" else 1, FighterData.fw190a6())
		print("observer: ", _a.crew_figures.observer != null)
	if _a == null:
		return false
	if _t >= _next:
		_next += 10.0
		var ch: CombatHits = CombatHits.of(_a)
		var alive: int = _g.alive()
		var dmg: String = ""
		for f: FighterNode in _g.fighters:
			if is_instance_valid(f):
				dmg += "%s " % ("X" if f.is_dead() else ("o" if f.out_of_fight else "+"))
		print("t=%5.1f strzały B-17=%d trafienia w myśliwce=%d (%.1f%%) trafienia w B-17=%d myśliwce=%s" % [_t, _fired(), ch.hits_on_fighters, 100.0 * ch.hits_on_fighters / maxf(_fired(), 1), ch.hits_on_bombers, dmg])
	return _t > float(OS.get_environment("TMAX") if OS.get_environment("TMAX") != "" else "240")
