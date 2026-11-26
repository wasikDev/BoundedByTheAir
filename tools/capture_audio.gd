## Narzędzie deweloperskie: nagranie dźwięku z gry (scena fx_test) przez
## Movie Maker Godota, do odsłuchu bez uruchamiania gry:
##   xvfb-run -s "-screen 0 640x360x24" godot --path . --rendering-driver opengl3 \
##     --resolution 640x360 --fixed-fps 30 --write-movie /tmp/audio.avi -s res://tools/capture_audio.gd
##   ffmpeg -i /tmp/audio.avi -vn audio.wav
## Odcinki (s): 0–8 kokpit w przelocie, 8–16 z zewnątrz, 16–23 strzelec
## burtowy, 23–34 flak, trafienia, rakietnica i Window z radia, 34–50 wyłączenie
## i rozruch silnika 3 z kokpitu (w środku dzwonek alarmowy, oddech w masce cały czas).
## Rozruch jest odgrywany ręcznie (symulacja zamrożona), żeby był powtarzalny.
extends SceneTree

const FPS: float = 30.0

var _scene: Node
var _frame: int = 0
var _events: Array = []


func _ac() -> AircraftNode:
	return _scene.get("aircraft")


func _crew() -> CrewMember:
	return _scene.get("crew")


func _player() -> PlayerCrewController:
	return _scene.get("player")


func _sit(station: StringName, yaw: float, pitch: float) -> void:
	var c: CrewMember = _crew()
	if c.state == CrewMember.State.SEATED:
		c.stand_up()
	var interior: InteriorData = _ac().aircraft_data.interior
	c.position = interior.access_point(interior.station_index(station))
	c.try_sit(0.5)
	c.look_yaw = yaw
	c.look_pitch = pitch
	_player()._update_weapon()


func _initialize() -> void:
	_scene = (load("res://scenes/fx_test/fx_test.tscn") as PackedScene).instantiate()
	root.add_child(_scene)
	_events = [
		[2, func() -> void:
			(_scene.get("overlay") as Label).visible = false
			_sit(&"pilot", 0.0, -0.1)],
		[240, func() -> void:
			_player().exterior_view = true
			_ac().set_interior_visible(false)],
		[480, func() -> void:
			_player().exterior_view = false
			_ac().set_interior_visible(true)
			_sit(&"waist_right", -1.4, 0.0)],
		[690, func() -> void:
			_sit(&"radio", 0.0, 0.0)
			var flak: FlakField = _scene.get("flak")
			flak.battery_error_m = 30.0
			flak.shell_spread_m = 25.0
			flak.lead_time_s = 0.0
			flak.salvo()],
		[760, func() -> void:
			_ac().fx.on_hit(Vector3(0.9, 0.4, 3.0), Vector3.RIGHT, 0.3)
			_ac().fx.on_hit(Vector3(-0.8, 0.9, 4.2), Vector3.LEFT, 0.1)],
		[775, func() -> void: _ac().fx.on_hit(Vector3(6.0, 0.4, 0.0), Vector3.UP, 0.5)],
		[800, func() -> void: (_scene.get("flak") as FlakField).salvo()],
		[850, func() -> void: _ac().fx.on_hit(Vector3(1.0, 0.2, 2.6), Vector3.RIGHT, 0.85)],
		[960, func() -> void: _ac().fx.fire_flare()],
		[990, func() -> void: _ac().fx.drop_chaff()],
		[1300, func() -> void: _ac().audio.cabin.alarm_bell = true],
		[1360, func() -> void: _ac().audio.cabin.alarm_bell = false],
		[900, func() -> void: (_scene.get("flak") as FlakField).salvo()],
		[1020, func() -> void:
			_sit(&"pilot", 0.4, -0.05)
			_ac().sim_frozen = true],
	]
	# Gaśnięcie, rozkręcanie koła zamachowego, sprzęgnięcie, zapalenie.
	for f: int in range(1020, 1500):
		_events.append([f, _puppet_engine.bind(f)])
	# Seria strzałów: 1 s ogień, 0,5 s przerwa.
	for f: int in range(500, 690, 45):
		_events.append([f, func() -> void: _trigger(true)])
		_events.append([f + 30, func() -> void: _trigger(false)])


func _trigger(on: bool) -> void:
	var w: CrewWeapon = _player()._weapon
	if w != null:
		w.trigger = on


func _puppet_engine(f: int) -> void:
	var e: Powerplant = _ac().fm.engines[2]
	var t: float = (f - 1020) / FPS
	if t < 3.0:
		e.running = false
		e.rpm = lerpf(2200.0, 0.0, t / 3.0)
		e.map_inhg = 10.0
		e.turbo_rpm = maxf(0.0, e.turbo_rpm - 300.0)
	elif t < 4.0:
		e.rpm = 0.0
	elif t < 8.5:
		e.starter_flywheel = clampf((t - 4.0) / 4.5, 0.0, 1.0)
	elif t < 11.0:
		e.starter_mesh = true
		e.starter_flywheel = lerpf(1.0, 0.2, (t - 8.5) / 2.5)
		e.rpm = 150.0 * clampf((t - 8.5) * 4.0, 0.0, 1.0)
	else:
		e.starter_mesh = false
		e.starter_flywheel = maxf(0.0, e.starter_flywheel - 0.02)
		e.running = true
		e.rpm = lerpf(300.0, 900.0, clampf((t - 11.0) / 1.5, 0.0, 1.0))
		e.map_inhg = 20.0


func _process(_dt: float) -> bool:
	_frame += 1
	for ev: Array in _events:
		if int(ev[0]) == _frame:
			(ev[1] as Callable).call()
	return _frame >= 1500
