## Dźwięki walki i uszkodzeń samolotu gracza:
##  - strzały ze stanowisk (GunFx.shot): w kadłubie huk z dzwonieniem blach
##    i pogłosem, z zewnątrz suchy trzask podmuchu; .30 w radiu jaśniejszy,
##  - łuski na podłodze, napęd wieżyczek (wycie zależne od prędkości),
##  - trafienia w poszycie (AircraftFx.sound_event &"hit"), gaśnica CO2,
##  - pętle w punktach efektów: pożar (ryk w strumieniu / trzask w kabinie),
##    syk tlenu, hydrauliki, paliwa, łuk elektryczny.
class_name CombatAudio
extends Node3D

const SILENT_DB: float = -80.0
## Kamera dalej niż to od lufy: wariant "z daleka".
const FAR_M: float = 150.0

var aircraft: AircraftNode
var owner_audio: AircraftAudio
## [broń, odtwarzacz strzałów, odtwarzacz łusek]
var _guns: Array = []
## [wieżyczka, odtwarzacz silnika, poprzedni yaw, poprzedni pitch]
var _turrets: Array = []
var _hits: Array[AudioStreamPlayer3D] = []
var _hit_next: int = 0
## "anchor|kind" -> odtwarzacz pętli efektu
var _loops: Dictionary = {}
var _space: int = -1
var _rng: RandomNumberGenerator = RandomNumberGenerator.new()
var _streams: Dictionary = {}


func setup(p_aircraft: AircraftNode, p_owner: AircraftAudio) -> void:
	aircraft = p_aircraft
	owner_audio = p_owner
	name = "Combat"
	_rng.seed = 1944
	for prefix: String in ["m2_int", "m2_ext", "m2_far", "m1919_int"]:
		_streams[prefix] = AudioBank.randomizer(prefix, 1.04, 1.2)
	_streams["brass"] = AudioBank.randomizer("brass", 1.1, 4.0)
	_streams["hit"] = AudioBank.randomizer("hit", 1.08, 2.0)
	_streams["hit_heavy"] = AudioBank.randomizer("hit_heavy", 1.08, 2.0)
	for w: CrewWeapon in aircraft.guns:
		var muzzles: Array[Node3D] = w.muzzle_nodes()
		var at: Node3D = muzzles[0] if not muzzles.is_empty() else w as Node3D
		var shots: AudioStreamPlayer3D = AudioBank.player3d(at, _streams["m2_int"] as AudioStream, AudioBuses.CABIN, 6.0, Vector3.ZERO, 10.0)
		shots.name = "ShotAudio"
		shots.max_polyphony = 8 * maxi(1, muzzles.size())
		var brass: AudioStreamPlayer3D = AudioBank.player3d(at, _streams["brass"] as AudioStream, AudioBuses.CABIN, 1.5,
				Vector3(0.0, -0.6, 0.6), 0.0)
		brass.max_polyphony = 6
		_guns.append([w, shots, brass])
		for g: GunFx in w.gun_fx:
			g.shot.connect(_on_shot.bind(_guns.size() - 1))
		var t: PoweredTurret = w as PoweredTurret
		if t != null:
			var m: AudioStreamPlayer3D = AudioBank.player3d(t, &"turret_motor", AudioBuses.CABIN, 1.5)
			m.volume_db = SILENT_DB
			_turrets.append([t, m, t.yaw, t.pitch])
	for i: int in 4:
		var h: AudioStreamPlayer3D = AudioBank.player3d(self, _streams["hit"] as AudioStream, AudioBuses.CABIN, 4.0)
		h.max_polyphony = 2
		_hits.append(h)
	if aircraft.fx != null:
		aircraft.fx.sound_event.connect(_on_fx_event)


func update(dt: float) -> void:
	var space: int = _listener_space()
	if space != _space:
		_space = space
		for e: Array in _guns:
			_apply_gun_space(e)
	for t: Array in _turrets:
		_update_turret(t, dt)
	_update_loops()


## 0 = w kadłubie, 1 = na zewnątrz blisko, 2 = daleko.
func _listener_space() -> int:
	if owner_audio.inside:
		return 0
	var cam: Camera3D = get_viewport().get_camera_3d() if is_inside_tree() else null
	if cam != null and cam.global_position.distance_to(aircraft.global_position) > FAR_M:
		return 2
	return 1


func _apply_gun_space(e: Array) -> void:
	var w: CrewWeapon = e[0] as CrewWeapon
	var p: AudioStreamPlayer3D = e[1] as AudioStreamPlayer3D
	p.pitch_scale = 1.0
	p.volume_db = 0.0
	match _space:
		0:
			p.stream = _streams["m1919_int" if w.caliber_30 else "m2_int"] as AudioStream
			p.bus = AudioBuses.CABIN
			p.unit_size = 6.0
			p.volume_db = 4.0 if not w.caliber_30 else 1.0
		1:
			p.stream = _streams["m2_ext"] as AudioStream
			p.bus = AudioBuses.EXTERIOR
			p.unit_size = 14.0
			if w.caliber_30:
				p.pitch_scale = 1.25
				p.volume_db = -5.0
		_:
			p.stream = _streams["m2_far"] as AudioStream
			p.bus = AudioBuses.EXTERIOR
			p.unit_size = 40.0


func _on_shot(_pos: Vector3, _vel: Vector3, _tracer: bool, gun_index: int) -> void:
	var e: Array = _guns[gun_index]
	(e[1] as AudioStreamPlayer3D).play()
	if _space == 0 and _rng.randf() < 0.35:
		(e[2] as AudioStreamPlayer3D).play()


func _update_turret(t: Array, dt: float) -> void:
	var tur: PoweredTurret = t[0] as PoweredTurret
	var p: AudioStreamPlayer3D = t[1] as AudioStreamPlayer3D
	var rate: float = (absf(angle_difference(float(t[2]), tur.yaw)) + absf(tur.pitch - float(t[3]))) / maxf(dt, 1e-4)
	t[2] = tur.yaw
	t[3] = tur.pitch
	var gain: float = 0.0
	if tur.drive > 0.05 and owner_audio.inside:
		gain = clampf(rate / 0.8, 0.0, 1.0) * 0.8 * tur.drive
	if gain < 0.01:
		if p.playing:
			p.stop()
		return
	p.volume_db = linear_to_db(gain)
	p.pitch_scale = lerpf(0.6, 1.2, clampf(rate / 0.8, 0.0, 1.0)) * lerpf(0.6, 1.0, tur.drive)
	if not p.playing:
		p.play()


func _on_fx_event(kind: StringName, local_pos: Vector3, strength: float) -> void:
	match kind:
		&"hit":
			var h: AudioStreamPlayer3D = _hits[_hit_next]
			_hit_next = (_hit_next + 1) % _hits.size()
			var heavy: bool = strength > 0.6
			h.stream = _streams["hit_heavy" if heavy else "hit"] as AudioStream
			h.position = local_pos
			h.bus = AudioBuses.CABIN if owner_audio.inside else AudioBuses.EXTERIOR
			h.volume_db = linear_to_db(clampf(0.35 + strength, 0.2, 1.4))
			h.play()
		&"co2":
			var c: AudioStreamPlayer3D = _hits[_hit_next]
			_hit_next = (_hit_next + 1) % _hits.size()
			c.stream = AudioBank.stream(&"co2_burst")
			c.position = local_pos
			c.bus = AudioBuses.CABIN if owner_audio.inside else AudioBuses.EXTERIOR
			c.volume_db = 0.0
			c.play()


## Pętle w punktach efektów (pożar, wycieki, łuk): dźwięk rośnie i gaśnie
## razem z efektem; w kabinie inny charakter niż w strumieniu powietrza.
func _update_loops() -> void:
	var fx: AircraftFx = aircraft.fx
	if fx == null:
		return
	var seen: Dictionary = {}
	for lv: Array in fx.active_levels():
		var anchor: StringName = lv[0] as StringName
		var kind: int = int(lv[1])
		var level: float = float(lv[2])
		var cabin: bool = FxAnchors.is_cabin(anchor)
		var id: StringName = _loop_id(kind, cabin)
		if id == &"":
			continue
		var key: String = "%s|%d" % [anchor, kind]
		seen[key] = true
		var p: AudioStreamPlayer3D = _loops.get(key) as AudioStreamPlayer3D
		if p == null:
			var at: Node3D = fx.anchor_node(anchor)
			if at == null:
				continue
			p = AudioBank.player3d(at, id, AudioBuses.CABIN, 3.0 if cabin else 6.0)
			p.name = "LoopAudio_%d" % kind
			_loops[key] = p
		p.bus = AudioBuses.CABIN if cabin and owner_audio.inside \
				else (AudioBuses.INTERIOR if owner_audio.inside else AudioBuses.EXTERIOR)
		var gain: float = clampf(level, 0.0, 1.0) * _loop_gain(kind)
		if gain < 0.01:
			if p.playing:
				p.stop()
			continue
		p.volume_db = linear_to_db(gain)
		if not p.playing:
			p.play(_rng.randf() * p.stream.get_length() * 0.9)
	for key: String in _loops.keys():
		if not seen.has(key):
			var p2: AudioStreamPlayer3D = _loops[key] as AudioStreamPlayer3D
			if is_instance_valid(p2):
				p2.queue_free()
			_loops.erase(key)


static func _loop_id(kind: int, cabin: bool) -> StringName:
	match kind:
		AircraftFx.Kind.FIRE:
			return &"fire_crackle" if cabin else &"fire_roar"
		AircraftFx.Kind.LEAK_OXYGEN:
			return &"hiss_oxygen"
		AircraftFx.Kind.LEAK_HYDRAULIC:
			return &"hiss_hydraulic"
		AircraftFx.Kind.LEAK_FUEL:
			return &"hiss_fuel"
		AircraftFx.Kind.ARC:
			return &"arc_buzz"
	return &""


static func _loop_gain(kind: int) -> float:
	match kind:
		AircraftFx.Kind.FIRE:
			return 1.0
		AircraftFx.Kind.LEAK_FUEL:
			return 0.35
		AircraftFx.Kind.ARC:
			return 0.7
	return 0.6


## Pętle efektów, które teraz grają (testy).
func active_loops() -> int:
	var n: int = 0
	for p: AudioStreamPlayer3D in _loops.values():
		if p.playing:
			n += 1
	return n


func gun_player(i: int) -> AudioStreamPlayer3D:
	return _guns[i][1] as AudioStreamPlayer3D
