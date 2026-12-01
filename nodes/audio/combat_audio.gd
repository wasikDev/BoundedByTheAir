## Dźwięki walki i uszkodzeń samolotu gracza:
##  - strzały ze stanowisk (GunFx.shot): w kadłubie huk z dzwonieniem blach
##    i pogłosem, z zewnątrz suchy trzask podmuchu; .30 w radiu jaśniejszy,
##  - łuski na podłodze, napęd wieżyczek (wycie zależne od prędkości),
##  - taśma amunicyjna grzechocze w rynnach, pusty zamek klika,
##  - przeładowanie (rękojeść napinania) przy pierwszym zajęciu broni,
##  - trafienia w poszycie (AircraftFx.sound_event &"hit") wg siły: odłamek
##    odbity od blachy, przebicie z rozdarciem, pocisk 20 mm; czasem rykoszet
##    albo trzask przelatującego obok pocisku; trafienia w skrzydło słychać
##    z kadłuba przytłumione,
##  - gaśnica CO2, rakietnica, wyrzucanie folii Window,
##  - pętle w punktach efektów: pożar (ryk w strumieniu / trzask w kabinie),
##    syk tlenu, hydrauliki, paliwa, łuk elektryczny.
class_name CombatAudio
extends Node3D

const SILENT_DB: float = -80.0
## Kamera dalej niż to od lufy: wariant "z daleka".
const FAR_M: float = 150.0

var aircraft: AircraftNode
var owner_audio: AircraftAudio
## Kadłub ma ~1,2 m promienia: trafienie dalej od osi to skrzydło/usterzenie.
const FUSELAGE_HALF_WIDTH_M: float = 1.4

## Strzały .50 (assets/audio/m2, tools/slice_m2_pack.py): przy własnej broni
## i z zewnątrz z bliska nagranie M2HB (CC0), przez kadłub i z daleka paczka
## GPT. Klucz przestrzeni -> prefiks wariantów.
const GUN_EXT: Dictionary = {
	"m2_int": "ext_m2_cab_near", "m2_int_far": "ext_m2_cab_far",
	"m2_ext": "ext_m2_ext_near", "m2_far": "ext_m2_ext_far",
}
## W kadłubie: dalej od słuchacza niż tyle [m] = wersja "kabina daleko".
const CABIN_FAR_M: float = 5.0

var _ext_guns: bool = false
var _space_check: float = 0.0
## [broń, odtwarzacz strzałów, odtwarzacz łusek, taśma, poprzedni spust,
##  odtwarzacz ogona serii, czy strzelała, klucz bieżącej przestrzeni]
var _guns: Array = []
## [wieżyczka, pętla silnika, poprzedni yaw, poprzedni pitch,
##  odtwarzacz rozruchu/hamowania, id paczki ("" = własny turret_motor), czy pracuje, czas postoju]
var _turrets: Array = []
var _hits: Array[AudioStreamPlayer3D] = []
var _hit_next: int = 0
## "anchor|kind" -> odtwarzacz pętli efektu
var _loops: Dictionary = {}
var _space: int = -1
var _rng: RandomNumberGenerator = RandomNumberGenerator.new()
var _streams: Dictionary = {}
## Broń, przy której siedzi gracz, i bronie już przeładowane.
var _manned: CrewWeapon = null
var _charged: Dictionary = {}


func setup(p_aircraft: AircraftNode, p_owner: AircraftAudio) -> void:
	aircraft = p_aircraft
	owner_audio = p_owner
	name = "Combat"
	_rng.seed = 1944
	for prefix: String in ["m2_int", "m2_ext", "m2_far", "m1919_int"]:
		_streams[prefix] = AudioBank.randomizer(prefix, 1.04, 1.2)
	_streams["m2_int_far"] = _streams["m2_int"]
	_streams["brass"] = AudioBank.randomizer(AudioBank.pick("brass_m2", AudioBank.pick("brass_metal", "brass")), 1.1, 4.0)
	if AudioManifest.SOUNDS.has(&"ext_m2_charge_0"):
		_streams["charge"] = AudioBank.randomizer("ext_m2_charge", 1.03, 1.0)
	# Paczka GPT 3 (gpt_r83): pojedyncze strzały pocięte z serii .50
	# (tools/slice_bursts.py) w czterech perspektywach i ogony serii.
	_ext_guns = AudioManifest.SOUNDS.has(&"ext_m2_cab_near_0")
	if _ext_guns:
		for k: String in GUN_EXT:
			_streams[k] = AudioBank.randomizer(String(GUN_EXT[k]), 1.025, 1.0)
			_streams[k + "_tail"] = AudioBank.randomizer(String(GUN_EXT[k]) + "_tail", 1.02, 0.5)
	for prefix: String in ["hit_light", "hit", "hit_heavy", "ricochet", "bullet_crack", "dry_fire"]:
		_streams[prefix] = AudioBank.randomizer(prefix, 1.08, 2.0)
	# Paczka GPT 2: lekkie i ciężkie trafienie z paczki, do tego rozdarcie
	# blachy, puszczające nity i gięcie panelu przy ciężkich.
	_streams["hit_light"] = AudioBank.randomizer(AudioBank.pick("dmg_ping", "hit_light"), 1.08, 2.0)
	_streams["hit_heavy"] = AudioBank.randomizer(AudioBank.pick("dmg_heavy", "hit_heavy"), 1.06, 2.0)
	for k: String in ["tear", "rivets", "bend"]:
		if AudioManifest.SOUNDS.has(StringName("ext_dmg_%s_0" % k)):
			_streams[k] = AudioBank.randomizer("ext_dmg_" + k, 1.05, 2.0)
	for w: CrewWeapon in aircraft.guns:
		var muzzles: Array[Node3D] = w.muzzle_nodes()
		var at: Node3D = muzzles[0] if not muzzles.is_empty() else w as Node3D
		var shots: AudioStreamPlayer3D = AudioBank.player3d(at, _streams["m2_int"] as AudioStream, AudioBuses.CABIN, 6.0, Vector3.ZERO, 10.0)
		shots.name = "ShotAudio"
		shots.max_polyphony = 8 * maxi(1, muzzles.size())
		var brass: AudioStreamPlayer3D = AudioBank.player3d(at, _streams["brass"] as AudioStream, AudioBuses.CABIN, 1.5,
				Vector3(0.0, -0.6, 0.6), 0.0)
		brass.max_polyphony = 6
		var belt: AudioStreamPlayer3D = AudioBank.player3d(at, &"belt_rattle", AudioBuses.CABIN, 1.2, Vector3(0.0, -0.2, 0.7), 0.0)
		belt.volume_db = SILENT_DB
		var tail: AudioStreamPlayer3D = AudioBank.player3d(at, _streams["m2_int"] as AudioStream, AudioBuses.CABIN, 6.0, Vector3.ZERO, 10.0)
		tail.name = "BurstTail"
		_guns.append([w, shots, brass, belt, false, tail, false, "m2_int"])
		for g: GunFx in w.gun_fx:
			g.shot.connect(_on_shot.bind(_guns.size() - 1))
		var t: PoweredTurret = w as PoweredTurret
		if t != null:
			# Paczka GPT: rozruch -> pętla -> hamowanie, osobno górna i kulowa.
			var kind: String = "turret_ball" if t.station == &"ball_turret" else "turret_top"
			var ext: String = kind if AudioManifest.SOUNDS.has(StringName("ext_%s_loop" % kind)) else ""
			var loop_id: StringName = StringName("ext_%s_loop" % ext) if ext != "" else &"turret_motor"
			var m: AudioStreamPlayer3D = AudioBank.player3d(t, loop_id, AudioBuses.CABIN, 1.5)
			m.volume_db = SILENT_DB
			var edge: AudioStreamPlayer3D = null
			if ext != "":
				edge = AudioBank.player3d(t, StringName("ext_%s_start" % ext), AudioBuses.CABIN, 1.5)
			_turrets.append([t, m, t.yaw, t.pitch, edge, ext, false, 0.0])
	for i: int in 6:
		var h: AudioStreamPlayer3D = AudioBank.player3d(self, _streams["hit"] as AudioStream, AudioBuses.CABIN, 4.0)
		h.max_polyphony = 2
		_hits.append(h)
	if aircraft.fx != null:
		aircraft.fx.sound_event.connect(_on_fx_event)


func update(dt: float) -> void:
	var space: int = _listener_space()
	_space_check -= dt
	if space != _space:
		_space = space
		for e: Array in _guns:
			_apply_gun_space(e)
	elif space == 0 and _ext_guns and _space_check <= 0.0:
		# Zmiana strumienia zatrzymuje odtwarzanie: tylko gdy klucz się zmienił.
		_space_check = 0.25
		for e: Array in _guns:
			if _gun_key(e) != String(e[7]):
				_apply_gun_space(e)
	for t: Array in _turrets:
		_update_turret(t, dt)
	for e: Array in _guns:
		_update_feed(e)
	_update_charge()
	_update_loops()


## Gracz siada przy broni pierwszy raz: przeładowanie rękojeścią napinania
## (w B-17 strzelcy przeładowywali na stanowisku przed strzelaniem próbnym).
func _update_charge() -> void:
	var cm: CrewMember = owner_audio.foley.player_crew() if owner_audio.foley != null else null
	var w: CrewWeapon = aircraft.manned_gun(cm) if cm != null else null
	if w == _manned:
		return
	_manned = w
	if w == null or _charged.has(w) or not _streams.has("charge"):
		return
	_charged[w] = true
	if not owner_audio.inside:
		return
	var at: Vector3 = aircraft.to_local((_guns[_gun_index(w)][1] as Node3D).global_position)
	_play_at(_next_hit(), _streams["charge"] as AudioStream, at, -1.0 if not w.caliber_30 else -4.0)


func _gun_index(w: CrewWeapon) -> int:
	for i: int in _guns.size():
		if _guns[i][0] == w:
			return i
	return 0


## Czy broń `w` została już przeładowana (testy).
func charged(w: CrewWeapon) -> bool:
	return _charged.has(w)


## Taśma w rynnach podczas ognia; spust na pustej taśmie = suchy szczęk.
func _update_feed(e: Array) -> void:
	var w: CrewWeapon = e[0] as CrewWeapon
	var firing: bool = false
	var empty: bool = false
	for g: GunFx in w.gun_fx:
		if g.trigger and g.rounds_left != 0:
			firing = true
		elif g.trigger:
			empty = true
	# Koniec serii: wybrzmienie ostatniego strzału (echo, opadające ciśnienie).
	if _ext_guns and bool(e[6]) and not firing:
		(e[5] as AudioStreamPlayer3D).play()
	e[6] = firing
	var belt: AudioStreamPlayer3D = e[3] as AudioStreamPlayer3D
	if firing and _space == 0:
		belt.volume_db = -4.0
		if not belt.playing:
			belt.play(_rng.randf() * 1.8)
	elif belt.playing:
		belt.stop()
	var trig: bool = w.trigger
	if trig and not bool(e[4]) and empty and not firing:
		var at: Vector3 = aircraft.to_local((e[1] as Node3D).global_position)
		_play_at(_next_hit(), _streams["dry_fire"] as AudioStream, at, -2.0)
	e[4] = trig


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
	var key: String = _gun_key(e)
	e[7] = key
	if _ext_guns:
		# Paczka: perspektywa i odległość są w nagraniu; .30 (radio) jako
		# wyższa i cichsza .50.
		p.stream = _streams[key] as AudioStream
		p.bus = AudioBuses.CABIN if _space == 0 else AudioBuses.EXTERIOR
		p.unit_size = [8.0, 14.0, 40.0][_space]
		p.pitch_scale = 1.22 if w.caliber_30 else 1.0
		p.volume_db = [3.0, 0.0, 0.0][_space] - (5.0 if w.caliber_30 else 0.0)
		var t: AudioStreamPlayer3D = e[5] as AudioStreamPlayer3D
		t.stream = _streams[key + "_tail"] as AudioStream
		t.bus = p.bus
		t.unit_size = p.unit_size
		t.pitch_scale = p.pitch_scale
		t.volume_db = p.volume_db
		return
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


## Klucz strumienia strzałów dla przestrzeni słuchacza (i odległości w kadłubie).
func _gun_key(e: Array) -> String:
	match _space:
		0:
			var cam: Camera3D = get_viewport().get_camera_3d() if is_inside_tree() else null
			if cam != null and (e[1] as Node3D).is_inside_tree() and cam.global_position.distance_to((e[1] as Node3D).global_position) > CABIN_FAR_M:
				return "m2_int_far"
			return "m2_int"
		1:
			return "m2_ext"
	return "m2_far"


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
	var r: float = clampf(rate / 0.8, 0.0, 1.0)
	var gain: float = 0.0
	if tur.drive > 0.05 and owner_audio.inside:
		gain = r * 0.8 * tur.drive
	var ext: String = String(t[5])
	if ext == "":
		_drive_loop(p, gain, lerpf(0.6, 1.2, r) * lerpf(0.6, 1.0, tur.drive))
		return
	# Histereza: krótkie postoje przy celowaniu nie przerywają pracy silnika.
	var edge: AudioStreamPlayer3D = t[4] as AudioStreamPlayer3D
	var running: bool = bool(t[6])
	t[7] = 0.0 if gain > 0.05 else float(t[7]) + dt
	if not running and gain > 0.05:
		t[6] = true
		edge.stream = AudioBank.stream(StringName("ext_%s_start" % ext))
		edge.volume_db = linear_to_db(0.9 * tur.drive)
		edge.play()
		# Pętla wchodzi pod końcówkę rozruchu (~40 ms przenikania).
		p.volume_db = SILENT_DB
		p.play(_rng.randf() * p.stream.get_length() * 0.9)
	elif running and (float(t[7]) > 0.25 or not owner_audio.inside or tur.drive <= 0.05):
		t[6] = false
		p.stop()
		if owner_audio.inside:
			edge.stream = AudioBank.stream(StringName("ext_%s_stop" % ext))
			edge.volume_db = linear_to_db(0.9 * maxf(tur.drive, 0.3))
			edge.play()
	if bool(t[6]):
		var into: float = 1.0
		if edge.playing:
			var start_len: float = edge.stream.get_length()
			into = clampf((edge.get_playback_position() - (start_len - 0.04)) / 0.04, 0.0, 1.0)
		var g: float = maxf(gain, 0.35 * tur.drive) * into
		p.volume_db = linear_to_db(maxf(g, 1e-4))
		p.pitch_scale = lerpf(0.85, 1.1, r) * lerpf(0.7, 1.0, tur.drive)


func _drive_loop(p: AudioStreamPlayer3D, gain: float, pitch: float) -> void:
	if gain < 0.01:
		if p.playing:
			p.stop()
		return
	p.volume_db = linear_to_db(gain)
	p.pitch_scale = pitch
	if not p.playing:
		p.play()


## Czy silnik wieżyczki `i` pracuje (do testów).
func turret_running(i: int) -> bool:
	return (_turrets[i][1] as AudioStreamPlayer3D).playing


func _on_fx_event(kind: StringName, local_pos: Vector3, strength: float) -> void:
	match kind:
		&"hit":
			_play_hit(local_pos, strength)
		&"co2":
			var c: AudioStreamPlayer3D = _hits[_hit_next]
			_hit_next = (_hit_next + 1) % _hits.size()
			_play_at(c, AudioBank.stream(&"co2_burst"), local_pos, 0.0)
		&"flare":
			_play_at(_next_hit(), AudioBank.stream(&"flare_pistol"), local_pos, 0.0)
		&"chaff":
			_play_at(_next_hit(), AudioBank.stream(&"chaff_drop"), local_pos, -2.0)


func _next_hit() -> AudioStreamPlayer3D:
	var h: AudioStreamPlayer3D = _hits[_hit_next]
	_hit_next = (_hit_next + 1) % _hits.size()
	return h


func _play_at(p: AudioStreamPlayer3D, stream: AudioStream, local_pos: Vector3, db: float) -> void:
	p.stream = stream
	p.position = local_pos
	p.bus = AudioBuses.CABIN if owner_audio.inside else AudioBuses.EXTERIOR
	p.volume_db = db
	p.play()


## Trafienie: rodzaj z siły (severity .30 ~0,1, .50 ~0,2, odłamek 0,2-0,7,
## 20 mm ~0,8). W kadłubie trafienie w skrzydło/usterzenie słychać przez
## konstrukcję (magistrala Interior), w kadłubie wprost (Cabin).
func _play_hit(local_pos: Vector3, severity: float) -> void:
	var kind: String = "hit_light" if severity < 0.15 else ("hit" if severity <= 0.6 else "hit_heavy")
	var h: AudioStreamPlayer3D = _next_hit()
	var gain: float = clampf(0.45 + severity, 0.3, 1.4)
	_play_at(h, _streams[kind] as AudioStream, local_pos, linear_to_db(gain))
	var in_hull: bool = absf(local_pos.x) < FUSELAGE_HALF_WIDTH_M and absf(local_pos.y) < 2.0
	if owner_audio.inside and not in_hull:
		h.bus = AudioBuses.INTERIOR
		h.volume_db -= AudioBuses.INTERIOR_DB * 0.7
	# Pocisk/odłamek przelatujący przez kadłub obok słuchacza: trzask albo rykoszet.
	if owner_audio.inside and in_hull and kind != "hit_light" and _rng.randf() < 0.35:
		var extra: String = "ricochet" if _rng.randf() < 0.5 else "bullet_crack"
		var off: Vector3 = Vector3(_rng.randf_range(-0.6, 0.6), _rng.randf_range(-0.4, 0.6), _rng.randf_range(-1.5, 1.5))
		_play_at(_next_hit(), _streams[extra] as AudioStream, local_pos + off, -3.0)
	# Uszkodzenie poszycia: ciężkie trafienie rozdziera blachę (i zostawia
	# wyrwę ze świstem powietrza), średnie czasem gnie panel albo zrywa nity.
	var dmg: String = ""
	if severity > 0.6:
		dmg = "tear" if _rng.randf() < 0.6 else "rivets"
	elif severity > 0.3 and _rng.randf() < 0.35:
		dmg = "bend" if _rng.randf() < 0.5 else "rivets"
	if dmg != "" and _streams.has(dmg):
		var d: AudioStreamPlayer3D = _next_hit()
		_play_at(d, _streams[dmg] as AudioStream, local_pos, linear_to_db(clampf(0.4 + severity * 0.6, 0.3, 1.0)))
		d.bus = h.bus
		if h.bus == AudioBuses.INTERIOR:
			d.volume_db -= AudioBuses.INTERIOR_DB * 0.7
	if in_hull and severity > 0.3:
		owner_audio.add_breach(local_pos, severity)


## Pocisk przelatujący blisko (bez trafienia): trzask fali naddźwiękowej.
func on_near_miss(local_pos: Vector3) -> void:
	_play_at(_next_hit(), _streams["bullet_crack"] as AudioStream, local_pos, 0.0)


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
