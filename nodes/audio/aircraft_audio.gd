## Dźwięk samolotu gracza (dziecko AircraftNode). Tylko czyta stan
## symulacji i grafiki, niczego nie zmienia; bez niego gra działa tak samo.
##
##  - silniki (EngineAudio ×4) na własnych magistralach,
##  - opływ: z zewnątrz, w kadłubie, otwarte okna burtowe / właz radia /
##    komora bombowa (źródła 3D w otworach), gwizd przestrzelin,
##  - ziemia: toczenie kół, przyziemienie, pisk hamulców,
##  - konstrukcja: trzeszczenie pod przeciążeniem, silniki podwozia i klap,
##  - walka i uszkodzenia (CombatAudio), mechanizmy i załoga (FoleyAudio),
##    oddech, ostrzeżenia, drżenie, instalacje (CabinAudio),
##    wybuchy w świecie z opóźnieniem dźwięku (WorldAudio).
##
## Słuchacz = bieżąca kamera. W kadłubie (widok z wnętrza) źródła
## zewnętrzne idą przez magistralę Interior (poszycie tłumi wysokie tony).
class_name AircraftAudio
extends Node3D

const SILENT_DB: float = -80.0
## Prędkość [m/s IAS], przy której opływ ma poziom odniesienia (0 dB).
const WIND_REF_MS: float = 90.0
## Obroty, przy których pomruk z paczki GPT gra z wysokością 1 (przelot).
const BED_RPM: float = 2100.0
## Wyrwy w poszyciu z własnym przepływem (paczka GPT 2): najwyżej tyle naraz.
const MAX_BREACHES: int = 3

var aircraft: AircraftNode
var engines: Array[EngineAudio] = []
var combat: CombatAudio
var foley: FoleyAudio
var cabin: CabinAudio
var world: WorldAudio
var inside: bool = false

var _wind_ext: AudioStreamPlayer
var _wind_cabin: AudioStreamPlayer
var _holes: AudioStreamPlayer
## [odtwarzacz, rodzaj otworu]
var _openings: Array = []
var _tires: AudioStreamPlayer3D
var _brakes: AudioStreamPlayer3D
var _touch: AudioStreamPlayer3D
var _gear_motor: AudioStreamPlayer3D
var _flap_motor: AudioStreamPlayer3D
var _clunk: AudioStreamPlayer3D
var _creak: AudioStreamPlayer3D
## Paczka GPT: krótki rezonans blachy (na zmianę z trzeszczeniem).
var _panel: AudioStream
## Paczka GPT: drżenie paneli kadłuba i pomruk silników nagrany "we wnętrzu".
var _hull_vib: AudioStreamPlayer
var _engine_bed: AudioStreamPlayer
var _vib_shake: float = 0.0
var _creak_stream: AudioStream
## Paczka GPT 2: wichura na zewnątrz przy dużej prędkości, podmuchy w otworach.
var _wind_gale: AudioStreamPlayer
var _gust: AudioStreamPlayer3D
var _gust_cd: float = 4.0
## [przepływ przez wyrwę, trzepot blachy, wielkość 0..1, narastanie 0..1]
var _breaches: Array = []
var _was_on_ground: bool = false
var _prev_gear: float = -1.0
var _prev_flaps: float = -1.0
var _gear_moving: float = 0.0
var _flap_moving: float = 0.0
var _creak_cd: float = 0.0
var _prev_n: float = 1.0
var _inside_set: int = -1
var _rng: RandomNumberGenerator = RandomNumberGenerator.new()
## Płynne narastanie dźwięku po starcie gry (s); 0 = od razu pełna głośność.
var fade_in_s: float = 4.0
var _fade_t: float = 0.0
var _settings: VisualSettings


func setup(p_aircraft: AircraftNode) -> void:
	aircraft = p_aircraft
	name = "Audio"
	_rng.seed = 1943
	var fm: FlightModel = aircraft.fm
	AudioBuses.ensure(fm.engines.size())
	_settings = VisualSettings.current()
	if aircraft.is_player_aircraft:
		AudioBuses.set_master_gain(0.0 if fade_in_s > 0.0 else _settings.volume)
	var fx: AircraftFx = aircraft.fx
	for i: int in fm.engines.size():
		var ea: EngineAudio = EngineAudio.new()
		ea.bus = AudioBuses.engine_bus(i)
		add_child(ea)
		var hub: Vector3 = aircraft.aircraft_data.engines[i].position
		var cowl: Vector3 = _anchor(fx, "engine_%d_cowl" % (i + 1), hub + Vector3(0.0, 0.0, 1.2))
		var turbo: Vector3 = _anchor(fx, "engine_%d_turbo" % (i + 1), hub + Vector3(0.0, -0.6, 3.0))
		ea.setup(fm.engines[i], i, cowl, turbo)
		engines.append(ea)
	_wind_ext = _flat(AudioBank.pick_one(&"ext_wind_calm", &"wind_ext"), AudioBuses.EXTERIOR)
	if AudioManifest.SOUNDS.has(&"ext_wind_gale"):
		_wind_gale = _flat(&"ext_wind_gale", AudioBuses.EXTERIOR)
		_wind_gale.volume_db = SILENT_DB
	if AudioManifest.SOUNDS.has(&"ext_wind_gust_0"):
		_gust = AudioBank.player3d(self, AudioBank.randomizer("ext_wind_gust", 1.08, 3.0), AudioBuses.CABIN, 2.0)
	_wind_cabin = _flat(AudioBank.pick_one(&"ext_cabin_airflow", &"wind_cabin"), AudioBuses.CABIN)
	if AudioManifest.SOUNDS.has(&"ext_hull_vibration"):
		_hull_vib = _flat(&"ext_hull_vibration", AudioBuses.CABIN)
	if AudioManifest.SOUNDS.has(&"ext_cabin_engines"):
		_engine_bed = _flat(&"ext_cabin_engines", AudioBuses.CABIN)
	if AudioManifest.SOUNDS.has(&"ext_panel_0"):
		_panel = AudioBank.randomizer("ext_panel", 1.1, 3.0)
	_holes = _flat(AudioBank.pick_one(&"ext_wind_whistle", &"hole_whistle"), AudioBuses.CABIN)
	_build_openings()
	var gear_pos: Vector3 = Vector3(0.0, -2.0, -1.0)
	if fm.gear != null and fm.gear.gears.size() > 0:
		gear_pos = fm.gear.gears[0].position * Vector3(0.0, 1.0, 1.0)
	_tires = AudioBank.player3d(self, &"tire_roll", AudioBuses.EXTERIOR, 8.0, gear_pos)
	_brakes = AudioBank.player3d(self, &"brake_squeal", AudioBuses.EXTERIOR, 4.0, gear_pos)
	_touch = AudioBank.player3d(self, AudioBank.randomizer("touchdown", 1.06, 2.0), AudioBuses.EXTERIOR, 10.0, gear_pos)
	_gear_motor = AudioBank.player3d(self, &"gear_motor", AudioBuses.CABIN, 2.0, Vector3(0.0, -0.3, -1.4))
	_flap_motor = AudioBank.player3d(self, &"flap_motor", AudioBuses.CABIN, 2.0, Vector3(0.0, -0.6, 1.0))
	_clunk = AudioBank.player3d(self, &"gear_lock", AudioBuses.CABIN, 3.0, gear_pos)
	_creak_stream = AudioBank.randomizer("creak", 1.15, 3.0)
	_creak = AudioBank.player3d(self, _creak_stream, AudioBuses.CABIN, 2.5)
	for p: Node in [_wind_ext, _wind_cabin, _holes, _tires, _brakes, _gear_motor, _flap_motor, _hull_vib, _engine_bed]:
		if p != null:
			p.set(&"volume_db", SILENT_DB)
	combat = CombatAudio.new()
	add_child(combat)
	combat.setup(aircraft, self)
	foley = FoleyAudio.new()
	add_child(foley)
	foley.setup(aircraft, self)
	cabin = CabinAudio.new()
	add_child(cabin)
	cabin.setup(aircraft, self)
	world = WorldAudio.attach(aircraft)
	_was_on_ground = fm.gear != null and fm.gear.weight_on_wheels
	if fm.gear != null:
		_prev_gear = fm.gear.extension
	_prev_flaps = fm.flap_position


static func _anchor(fx: AircraftFx, id: String, fallback: Vector3) -> Vector3:
	if fx != null and fx.anchors.has(StringName(id)):
		return (fx.anchors[StringName(id)] as Transform3D).origin
	return fallback


func _flat(id: StringName, bus: StringName) -> AudioStreamPlayer:
	var p: AudioStreamPlayer = AudioStreamPlayer.new()
	p.stream = AudioBank.stream(id)
	p.bus = bus
	p.volume_db = SILENT_DB
	add_child(p)
	return p


## Otwory w kadłubie B-17F: okna burtowe (bez szyb), właz radia z .30,
## komora bombowa (z drzwiami), stanowisko ogonowe (szczeliny).
func _build_openings() -> void:
	for g: CrewWeapon in aircraft.guns:
		var st: String = String(g.station)
		var kind: StringName = &""
		if st.begins_with("waist"):
			kind = &"waist"
		elif st == "radio_gun":
			kind = &"hatch"
		elif st == "tail":
			kind = &"tail"
		if kind == &"":
			continue
		var pos: Vector3 = aircraft.to_local((g as Node3D).global_position)
		var p: AudioStreamPlayer3D = AudioBank.player3d(self, &"wind_opening", AudioBuses.CABIN, 1.6, pos, 4.0)
		p.volume_db = SILENT_DB
		_openings.append([p, kind])
	if aircraft.bomb_bay != null:
		var bb: BombBay = aircraft.bomb_bay
		var pos2: Vector3 = Vector3(0.0, bb.catwalk_y - 0.3, 0.5 * (bb.z_front + bb.z_rear))
		var p2: AudioStreamPlayer3D = AudioBank.player3d(self, &"wind_opening", AudioBuses.CABIN, 2.5, pos2, 6.0)
		p2.volume_db = SILENT_DB
		_openings.append([p2, &"bay"])


func _process(dt: float) -> void:
	if aircraft == null:
		return
	if aircraft.is_player_aircraft:
		_step_master(dt)
	var now_inside: bool = aircraft.is_player_aircraft and is_finite(aircraft.view_local.x)
	inside = now_inside
	if _inside_set != int(now_inside):
		_inside_set = int(now_inside)
		AudioBuses.set_listener_inside(now_inside, engines.size())
		for e: EngineAudio in engines:
			e.aux_bus = AudioBuses.INTERIOR if now_inside else AudioBuses.EXTERIOR
			e.inside = now_inside
			e.turbo_player().bus = e.aux_bus
			e.starter_player().bus = e.aux_bus
		var ext_bus: StringName = AudioBuses.INTERIOR if now_inside else AudioBuses.EXTERIOR
		_tires.bus = ext_bus
		_touch.bus = ext_bus
		_brakes.bus = ext_bus
	for e: EngineAudio in engines:
		e.update(dt)
	_update_airflow(dt)
	_update_ground()
	_update_structure(dt)
	combat.update(dt)
	foley.update(dt)
	cabin.update(dt)


func _update_airflow(dt: float) -> void:
	var fm: FlightModel = aircraft.fm
	var v: float = fm.indicated_airspeed()
	var r: float = maxf(v, 0.0) / WIND_REF_MS
	# Szum aerodynamiczny: moc ~ v^5..6 (50 dB na dekadę), wyżej się jaśniej.
	var lvl: float = clampf(pow(r, 2.5), 0.0, 2.0)
	_drive_flat(_wind_ext, 0.0 if inside else lvl * 0.7, lerpf(0.75, 1.15, clampf(r, 0.0, 1.5)))
	if _wind_gale != null:
		# Wichura dochodzi przy prędkości przelotowej i wyżej oraz w turbulencji.
		var gale: float = clampf((r - 0.8) / 0.6, 0.0, 1.0) * lvl + _vib_shake * 0.5
		_drive_flat(_wind_gale, 0.0 if inside else gale * 0.5, lerpf(0.9, 1.1, clampf(r, 0.0, 1.5)))
	_update_breaches(dt, lvl, r)
	_update_gusts(dt, lvl)
	_drive_flat(_wind_cabin, lvl * 0.55 if inside else 0.0, lerpf(0.8, 1.1, clampf(r, 0.0, 1.5)))
	# Drżenie poszycia: opływ plus szarpnięcia (turbulencja, bliskie wybuchy).
	if _hull_vib != null:
		var vib: float = clampf(0.35 * clampf(r, 0.0, 1.4) + _vib_shake, 0.0, 1.2)
		_drive_flat(_hull_vib, vib * 0.6 if inside else 0.0, lerpf(0.9, 1.08, clampf(r, 0.0, 1.5)))
	# Stały pomruk czterech silników we wnętrzu pod warstwami dynamicznymi:
	# głośność z liczby pracujących silników, wysokość ze średnich obrotów.
	if _engine_bed != null:
		var sum_rpm: float = 0.0
		var lit: int = 0
		for e: Powerplant in fm.engines:
			if e.running:
				sum_rpm += e.rpm
				lit += 1
		var share: float = float(lit) / maxf(1.0, float(fm.engines.size()))
		var avg: float = sum_rpm / maxf(1.0, float(lit))
		_drive_flat(_engine_bed, share * 0.45 * clampf(avg / 1200.0, 0.0, 1.0) if inside else 0.0,
				clampf(avg / BED_RPM, 0.5, 1.25))
	var holes: int = aircraft.fx.hull.count() if aircraft.fx != null and aircraft.fx.hull != null else 0
	_drive_flat(_holes, (clampf(holes / 25.0, 0.0, 1.0) * lvl * 0.6) if inside else 0.0, lerpf(0.85, 1.15, clampf(r, 0.0, 1.5)))
	for o: Array in _openings:
		var p: AudioStreamPlayer3D = o[0] as AudioStreamPlayer3D
		var g: float = 0.0
		match o[1] as StringName:
			&"waist":
				g = 0.9
			&"hatch":
				g = 0.6
			&"tail":
				g = 0.25
			&"bay":
				g = 1.3 * aircraft.bomb_bay.state.doors
		_drive3d(p, g * lvl if inside else 0.0, lerpf(0.8, 1.15, clampf(r, 0.0, 1.5)))


func _update_ground() -> void:
	var fm: FlightModel = aircraft.fm
	if fm.gear == null:
		return
	var on: bool = fm.gear.weight_on_wheels
	var gs: float = Vector2(fm.state.velocity.x, fm.state.velocity.z).length()
	_drive3d(_tires, clampf(gs / 40.0, 0.0, 1.2) if on else 0.0, lerpf(0.6, 1.3, clampf(gs / 60.0, 0.0, 1.0)))
	var brake: float = maxf(fm.controls.brake_left, fm.controls.brake_right)
	if fm.controls.parking_brake:
		brake = 1.0
	_drive3d(_brakes, (brake * clampf(gs / 8.0, 0.0, 1.0) * 0.6) if on and gs > 1.5 else 0.0, 1.0)
	if on and not _was_on_ground:
		var sink: float = maxf(-fm.state.velocity.y, 0.0)
		_touch.volume_db = linear_to_db(clampf(0.25 + sink / 3.0, 0.2, 1.4))
		_touch.play()
	_was_on_ground = on


func _update_structure(dt: float) -> void:
	var fm: FlightModel = aircraft.fm
	# Silniki podwozia i klap (elektryczne, 24 V): słychać w kadłubie.
	if fm.gear != null:
		var ge: float = fm.gear.extension
		var moving: bool = absf(ge - _prev_gear) > 1e-5
		_gear_moving = move_toward(_gear_moving, 1.0 if moving else 0.0, dt * 6.0)
		if not moving and absf(ge - _prev_gear) < 1e-9 and _gear_moving > 0.5 and (ge <= 0.0 or ge >= 1.0):
			_clunk.stream = AudioBank.stream(&"gear_lock")
			_clunk.play()
			_gear_moving = 0.0
		_prev_gear = ge
	_drive3d(_gear_motor, _gear_moving * 0.8 if inside else _gear_moving * 0.25, 1.0)
	var fl: float = fm.flap_position
	_flap_moving = move_toward(_flap_moving, 1.0 if absf(fl - _prev_flaps) > 1e-5 else 0.0, dt * 6.0)
	_prev_flaps = fl
	_drive3d(_flap_motor, _flap_moving * 0.7 if inside else _flap_moving * 0.2, 1.0)
	# Trzeszczenie konstrukcji: szybka zmiana przeciążenia albo duże g.
	var n: float = fm.load_factor_body().y
	var dn: float = absf(n - _prev_n) / maxf(dt, 1e-4)
	_prev_n = n
	_creak_cd -= dt
	_vib_shake = lerpf(_vib_shake, clampf((dn - 0.5) / 5.0, 0.0, 0.8), 1.0 - exp(-4.0 * dt))
	var stress: float = clampf((absf(n - 1.0) - 0.4) / 1.5, 0.0, 1.0) + clampf((dn - 1.5) / 6.0, 0.0, 1.0)
	if inside and _creak_cd <= 0.0 and stress > 0.0 and _rng.randf() < stress * dt * 4.0:
		_creak_cd = _rng.randf_range(0.5, 2.0)
		_creak.position = Vector3(_rng.randf_range(-0.9, 0.9), _rng.randf_range(-0.5, 1.0), _rng.randf_range(-4.0, 8.0))
		_creak.volume_db = linear_to_db(clampf(0.3 + stress * 0.7, 0.0, 1.0))
		if _panel != null:
			_creak.stream = _panel if _rng.randf() < 0.5 else _creak_stream
		_creak.play()


## Wyrwa w poszyciu po ciężkim trafieniu (CombatAudio): przepływ powietrza
## w miejscu uszkodzenia narasta w ~1,5 s, przy dużej wyrwie trzepocze blacha.
## Trafienie obok istniejącej wyrwy powiększa ją.
func add_breach(local_pos: Vector3, severity: float) -> void:
	if not AudioManifest.SOUNDS.has(&"ext_wind_breach"):
		return
	var size: float = clampf((severity - 0.3) * 1.4, 0.15, 1.0)
	for b: Array in _breaches:
		if (b[0] as AudioStreamPlayer3D).position.distance_to(local_pos) < 1.0:
			b[2] = minf(1.0, float(b[2]) + size * 0.5)
			return
	if _breaches.size() >= MAX_BREACHES:
		var smallest: int = 0
		for i: int in _breaches.size():
			if float(_breaches[i][2]) < float(_breaches[smallest][2]):
				smallest = i
		if float(_breaches[smallest][2]) >= size:
			return
		var old: Array = _breaches[smallest]
		(old[0] as Node).queue_free()
		if old[1] != null:
			(old[1] as Node).queue_free()
		_breaches.remove_at(smallest)
	var flow: AudioStreamPlayer3D = AudioBank.player3d(self, &"ext_wind_breach", AudioBuses.CABIN, 2.5, local_pos, 0.0)
	flow.volume_db = SILENT_DB
	var flutter: AudioStreamPlayer3D = null
	if AudioManifest.SOUNDS.has(&"ext_wind_flutter"):
		flutter = AudioBank.player3d(self, &"ext_wind_flutter", AudioBuses.CABIN, 1.5, local_pos, 0.0)
		flutter.volume_db = SILENT_DB
	_breaches.append([flow, flutter, size, 0.0])


func breach_count() -> int:
	return _breaches.size()


func _update_breaches(dt: float, lvl: float, r: float) -> void:
	for b: Array in _breaches:
		b[3] = minf(1.0, float(b[3]) + dt / 1.5)
		var g: float = float(b[2]) * float(b[3]) * clampf(lvl, 0.0, 1.4)
		var pitch: float = lerpf(0.85, 1.12, clampf(r, 0.0, 1.5))
		_drive3d(b[0] as AudioStreamPlayer3D, g * 0.9 if inside else 0.0, pitch)
		if b[1] != null:
			var fl: float = clampf((float(b[2]) - 0.4) / 0.4, 0.0, 1.0) * g
			_drive3d(b[1] as AudioStreamPlayer3D, fl * 0.7 if inside else 0.0, pitch)


## Pojedyncze podmuchy w otworach (okna strzelców, właz): co kilka do
## kilkunastu sekund przy dużej prędkości i od razu przy szarpnięciu.
func _update_gusts(dt: float, lvl: float) -> void:
	if _gust == null or _openings.is_empty():
		return
	_gust_cd -= dt
	if not inside or lvl < 0.25:
		return
	if _gust_cd <= 0.0 or (_vib_shake > 0.45 and _gust_cd < 3.0):
		_gust_cd = _rng.randf_range(6.0, 18.0)
		var o: Array = _openings[_rng.randi_range(0, _openings.size() - 1)]
		if o[1] == &"bay" and aircraft.bomb_bay.state.doors < 0.3:
			return
		_gust.position = (o[0] as AudioStreamPlayer3D).position
		_gust.volume_db = linear_to_db(clampf(0.25 + lvl * 0.25, 0.2, 0.7))
		_gust.play()


func _drive_flat(p: AudioStreamPlayer, gain: float, pitch: float) -> void:
	if gain < 0.003:
		if p.playing:
			p.stop()
		return
	p.volume_db = linear_to_db(gain)
	p.pitch_scale = pitch
	if not p.playing:
		p.play(_rng.randf() * p.stream.get_length() * 0.9)


func _drive3d(p: AudioStreamPlayer3D, gain: float, pitch: float) -> void:
	if gain < 0.003:
		if p.playing:
			p.stop()
		return
	p.volume_db = linear_to_db(gain)
	p.pitch_scale = pitch
	if not p.playing:
		p.play(_rng.randf() * p.stream.get_length() * 0.9)


## Głośność z ustawień (F10 „Głośność gry”), narastająca od ciszy przez
## `fade_in_s` po starcie (krzywa kwadratowa: ucho słyszy w decybelach).
func _step_master(dt: float) -> void:
	var k: float = 1.0
	if fade_in_s > 0.0 and _fade_t < fade_in_s:
		_fade_t = minf(_fade_t + dt, fade_in_s)
		k = _fade_t / fade_in_s
		k *= k
	AudioBuses.set_master_gain(_settings.volume * k)
