## Scena demonstracyjna efektów walki i uszkodzeń: ta sama co lot testowy
## (samolot na 25 000 ft, autopilot), plus ogień przeciwlotniczy, strzelanie
## ze wszystkich stanowisk i ręczne wywoływanie pożarów i wycieków.
## Klawisze w nakładce (F3).
extends "res://scenes/flight_test/flight_test.gd"

var flak: FlakField
var _fire_engine: int = 0
var _oil_engine: int = 0
var _tank_index: int = 0
var _guns_held: bool = false


func _ready() -> void:
	super._ready()
	# Poświata jasnych (HDR) płomieni, błysków i smugaczy.
	for c: Node in get_children():
		if c is WorldEnvironment:
			var env: Environment = (c as WorldEnvironment).environment
			env.glow_enabled = true
			env.glow_intensity = 0.6
			env.glow_bloom = 0.05
			env.glow_hdr_threshold = 1.2
	flak = FlakField.new()
	flak.name = "Flak"
	flak.target = aircraft
	flak.enabled = false
	flak.demo_damage = true
	add_child(flak)


func _unhandled_input(event: InputEvent) -> void:
	var k: InputEventKey = event as InputEventKey
	if k != null and k.pressed and not k.echo and _fx_key(k.keycode):
		get_viewport().set_input_as_handled()
		return
	super._unhandled_input(event)


func _fx_key(code: Key) -> bool:
	var fx: AircraftFx = aircraft.fx
	var fm: FlightModel = aircraft.fm
	match code:
		KEY_J:
			flak.enabled = not flak.enabled
		KEY_N:
			fm.engines[_fire_engine].turbo_fire = true
			_fire_engine = (_fire_engine + 1) % fm.engines.size()
		KEY_M:
			fm.engines[_oil_engine].oil_leak_l_s = 0.25
			_oil_engine = (_oil_engine + 1) % fm.engines.size()
		KEY_O:
			var t: TankData = aircraft.aircraft_data.tanks[_tank_index % aircraft.aircraft_data.tanks.size()]
			fx.on_leak(StringName("tank_" + String(t.name)), &"fuel", 1.0, Vector3.ZERO, StringName("tank_" + String(t.name)))
			_tank_index += 1
		KEY_U:
			fx.on_leak(&"hyd_line", &"hydraulic", 0.3, Vector3.ZERO, &"hydraulic")
		KEY_I:
			fx.on_leak(&"oxy_radio", &"oxygen", 2.0, Vector3.ZERO, &"oxygen_radio")
		KEY_H:
			fx.on_fire_zone(&"wing_left", 1.0, Vector3.ZERO, &"tank_tokyo_L" if fx.has_anchor(&"tank_tokyo_L") else &"wing_tip_left")
		KEY_Y:
			_bomb_below()
		KEY_6:
			# Seria odłamków w prawe skrzydło i kadłub (dziury, iskry, blachy).
			for i: int in 6:
				fx.on_hit(Vector3(randf_range(1.5, 9.0), 0.35, randf_range(-1.0, 2.5)), Vector3.UP, randf_range(0.2, 0.9))
			fx.on_hit(Vector3(1.2, 0.3, 6.5), Vector3.RIGHT, 0.5)
		KEY_7:
			fx.on_arc(&"wire_radio", 1.0, Vector3.ZERO, &"cabin_radio")
		KEY_8:
			fx.extinguisher_burst(&"cabin_radio")
			fx.extinguisher_burst(&"engine_2_cowl")
		KEY_9:
			fx.drop_chaff()
		KEY_0:
			fx.fire_flare(Color(1.0, 0.15, 0.1) if randf() < 0.5 else Color(0.2, 1.0, 0.3))
		KEY_R:
			fx.drop_sky_marker(Color(0.95, 0.75, 0.1))
		KEY_V:
			if aircraft.audio != null:
				aircraft.audio.cabin.alarm_bell = not aircraft.audio.cabin.alarm_bell
		KEY_X:
			_clear()
		_:
			return false
	return true


## Wybuch bomby na ziemi przed samolotem (widać go z wysokości).
func _bomb_below() -> void:
	var fw: FxWorld = FxWorld.of(aircraft)
	var f: Vector3 = -aircraft.global_basis.z
	f.y = 0.0
	var p: Vector3 = aircraft.global_position + f.normalized() * 900.0
	p.y = -world_origin.origin.y
	fw.bomb_explosion(p, 1.0)


func _clear() -> void:
	var fx: AircraftFx = aircraft.fx
	fx.clear_sources()
	fx.on_arc_stopped(&"wire_radio")
	for e: Powerplant in aircraft.fm.engines:
		e.turbo_fire = false
		e.oil_leak_l_s = 0.0


func _process(dt: float) -> void:
	var held: bool = Input.is_physical_key_pressed(KEY_K)
	if held != _guns_held:
		_guns_held = held
		aircraft.fx.set_all_triggers(held)
	super._process(dt)
	if overlay != null and overlay.visible:
		overlay.text += "\n".join(PackedStringArray([
			"",
			"EFEKTY: J flak %s   K (trzymaj) strzelanie ze wszystkich stanowisk   N pożar turbo kolejnego silnika   M wyciek oleju" % ["WŁ" if flak.enabled else "wył"],
			"O wyciek paliwa (kolejny zbiornik)   U płyn hydrauliczny   I tlen (radio)   H pożar skrzydła   Y wybuch bomby na ziemi   X wyczyść",
			"6 trafienia odłamków (dziury, blachy)   7 iskrzenie instalacji   8 gaśnice CO2   9 folia Window   0 rakieta sygnałowa   R bomba dymna   V dzwonek alarmowy   1/2 zakręt 60° (wiry na końcówkach)",
			"aktywne efekty samolotu: %d   pociski w powietrzu: %d (smugacze %d)   wybuchy: %d" % [aircraft.fx.active_effects(), FxWorld.of(aircraft).tracers.count(), FxWorld.of(aircraft).tracers.visible_tracers(), FxWorld.of(aircraft).active_oneshots()],
		]))
