## Mechanizmy i załoga w kadłubie (słychać tylko z wnętrza):
##  - kokpit: przełączniki, wciśnięcie i zwolnienie przycisków, zapadki
##    pokręteł, przesuw dźwigni (każda zmiana wartości wiązania, z myszy,
##    klawiatury czy sieci); próbki z paczki GPT (assets/audio/gpt_b17f),
##    gdy ją mamy, inaczej własna synteza,
##  - radiostacja: przełączniki, przetwornica (dynamotor), szum w słuchawkach,
##  - komora bombowa: silnik drzwi, uderzenie w ogranicznik, zwolnienie bomby,
##  - komora: zatrzask drzwi przy ruszeniu z położenia krańcowego,
##  - załoga: kroki po podłodze i kładce, czołganie, upadek, fotel.
class_name FoleyAudio
extends Node3D

const SILENT_DB: float = -80.0
## Długość kroku [m] (połowa cyklu chodu).
const STRIDE_M: float = 0.68

var aircraft: AircraftNode
var owner_audio: AircraftAudio
var _clicks: Array[AudioStreamPlayer3D] = []
var _click_next: int = 0
var _lever: AudioStreamPlayer3D
var _lever_gain: float = 0.0
## Dźwignie bez zapadek: jednorazowy "klak" przy ruszeniu (z paczki GPT)
## zamiast pętli tarcia; czas do kolejnego.
var _lever_oneshot: bool = false
var _lever_cooldown: float = 0.0
var _lever_was_moving: bool = false
var _prev_ctrl: PackedFloat32Array = PackedFloat32Array()
var _prev_radio: PackedFloat32Array = PackedFloat32Array()
var _dynamotor: AudioStreamPlayer3D
var _static: AudioStreamPlayer
var _radio_pos: Vector3 = Vector3.ZERO
## Dźwięk odbiornika BC-348 w słuchawkach (ton telegrafii przez BFO, fonia)
## syntezowany na bieżąco; szum to nagranie `radio_static`.
const RX_MIX_HZ: float = 22050.0
var _rx_gen: AudioStreamPlayer
var _rx_play: AudioStreamGeneratorPlayback
var _rx_phase: float = 0.0
var _rx_t: float = 0.0
var _rx_env: float = 0.0
var _rx_levels: Dictionary = {}
var _rx_noise: float = 0.0
var _door_motor: AudioStreamPlayer3D
var _bay_oneshot: AudioStreamPlayer3D
var _bay_pos: Vector3 = Vector3.ZERO
var _prev_doors: float = 0.0
var _door_moving: bool = false
## instance_id -> [krok, czołganie, poprzednia pozycja, przebyta droga, stan]
var _crew: Dictionary = {}
var _streams: Dictionary = {}
var _player_ctrl: PlayerCrewController
var _next_lookup_ms: int = 0
var _rng: RandomNumberGenerator = RandomNumberGenerator.new()


func setup(p_aircraft: AircraftNode, p_owner: AircraftAudio) -> void:
	aircraft = p_aircraft
	owner_audio = p_owner
	name = "Foley"
	_rng.seed = 1945
	# Paczka GPT (assets/audio/gpt_b17f) ma pierwszeństwo, gdy ma dany dźwięk.
	var src: Dictionary = {
		"switch": AudioBank.pick("switch", "switch"),
		"button": AudioBank.pick("button_press", "button"),
		"button_up": AudioBank.pick("button_release", "button"),
		"detent": "detent",
		"knob": AudioBank.pick("knob", "detent"),
		"lever": AudioBank.pick("lever", "detent"),
		"latch": AudioBank.pick("latch", "door_stop"),
		"seat": AudioBank.pick("seat", "body_fall"),
		"bomb_release": "bomb_release",
		"step": AudioBank.pick("step", "step"),
		"step_catwalk": "step_catwalk",
		"body_fall": "body_fall",
	}
	for k: String in src:
		_streams[k] = AudioBank.randomizer(String(src[k]), 1.06, 1.5)
	for i: int in 3:
		var c: AudioStreamPlayer3D = AudioBank.player3d(self, _streams["switch"] as AudioStream, AudioBuses.CABIN, 0.6, Vector3.ZERO, 0.0)
		c.max_polyphony = 2
		_clicks.append(c)
	_lever_oneshot = AudioManifest.SOUNDS.has(&"ext_lever_0")
	_lever = AudioBank.player3d(self, &"lever_friction", AudioBuses.CABIN, 0.5)
	_lever.volume_db = SILENT_DB
	if aircraft.cockpit != null:
		_prev_ctrl.resize(aircraft.cockpit.data.controls.size())
		_prev_ctrl.fill(NAN)
	if aircraft.radio_room != null:
		_radio_pos = aircraft.to_local(aircraft.radio_room.global_position)
		_dynamotor = AudioBank.player3d(self, &"dynamotor", AudioBuses.CABIN, 1.2, _radio_pos + Vector3(0.0, -0.6, 0.0))
		_dynamotor.volume_db = SILENT_DB
		_static = AudioStreamPlayer.new()
		_static.stream = AudioBank.stream(&"radio_static")
		_static.bus = AudioBuses.MASTER
		_static.volume_db = SILENT_DB
		add_child(_static)
		var gen: AudioStreamGenerator = AudioStreamGenerator.new()
		gen.mix_rate = RX_MIX_HZ
		gen.buffer_length = 0.15
		_rx_gen = AudioStreamPlayer.new()
		_rx_gen.stream = gen
		_rx_gen.bus = AudioBuses.MASTER
		_rx_gen.volume_db = -10.0
		add_child(_rx_gen)
		_prev_radio.resize(aircraft.radio_room.radio.controls.size())
		_prev_radio.fill(NAN)
	if aircraft.bomb_bay != null:
		var bb: BombBay = aircraft.bomb_bay
		_bay_pos = Vector3(0.0, bb.catwalk_y, 0.5 * (bb.z_front + bb.z_rear))
		_door_motor = AudioBank.player3d(self, &"door_motor", AudioBuses.CABIN, 1.5, _bay_pos + Vector3(0.0, 0.4, bb.z_front - _bay_pos.z))
		_door_motor.volume_db = SILENT_DB
		_bay_oneshot = AudioBank.player3d(self, _streams["bomb_release"] as AudioStream, AudioBuses.CABIN, 2.0, _bay_pos)
		_bay_oneshot.max_polyphony = 6
		_prev_doors = bb.state.doors
		bb.state.bomb_released.connect(_on_bomb_released)


func update(dt: float) -> void:
	var inside: bool = owner_audio.inside
	_update_cockpit(dt, inside)
	_update_radio(inside)
	_update_bay(inside)
	_update_crew(dt, inside)


# ------------------------------------------------------------------ kokpit

func _update_cockpit(dt: float, inside: bool) -> void:
	var ck: Cockpit = aircraft.cockpit
	if ck == null:
		return
	var ci: ControlInputs = aircraft.pilot_input if aircraft.pilot_input != null else aircraft.fm.controls
	var friction: float = 0.0
	for i: int in ck.data.controls.size():
		var c: CockpitControlData = ck.data.controls[i]
		var v: float = ci.get_value(c.binding)
		var prev: float = _prev_ctrl[i]
		_prev_ctrl[i] = v
		if is_nan(v) or is_nan(prev) or is_equal_approx(v, prev) or not inside:
			continue
		var span: float = maxf(absf(c.max_value - c.min_value), 1e-6)
		match c.kind:
			CockpitControlData.Kind.TOGGLE, CockpitControlData.Kind.ROCKER:
				_click(&"switch", c.position, 0.0)
			CockpitControlData.Kind.BUTTON:
				_click(&"button", c.position, 0.0 if v > prev else -4.0)
			CockpitControlData.Kind.KNOB, CockpitControlData.Kind.LEVER:
				if c.steps > 1:
					var a: int = roundi((prev - c.min_value) / span * (c.steps - 1))
					var b: int = roundi((v - c.min_value) / span * (c.steps - 1))
					if a != b:
						_click(&"detent", c.position, 0.0)
				else:
					var rate: float = absf(v - prev) / span / maxf(dt, 1e-4)
					if rate > friction:
						friction = rate
						_lever.position = c.position
	if _lever_oneshot:
		_lever_cooldown = maxf(0.0, _lever_cooldown - dt)
		var moving: bool = friction > 0.05
		if moving and not _lever_was_moving and _lever_cooldown <= 0.0 and inside:
			_click(&"lever", _lever.position, linear_to_db(clampf(0.5 + friction * 0.3, 0.5, 1.0)))
			_lever_cooldown = 0.35
		_lever_was_moving = moving
		return
	_lever_gain = move_toward(_lever_gain, clampf(friction * 0.8, 0.0, 1.0), dt * 8.0)
	_drive3d(_lever, _lever_gain if inside else 0.0, lerpf(0.8, 1.2, _lever_gain))


func _click(prefix: StringName, local_pos: Vector3, db: float) -> void:
	var p: AudioStreamPlayer3D = _clicks[_click_next]
	_click_next = (_click_next + 1) % _clicks.size()
	p.stream = _streams[String(prefix)] as AudioStream
	p.position = local_pos
	p.volume_db = db
	p.play()


# ------------------------------------------------------------------ radio

func _update_radio(inside: bool) -> void:
	var rr: RadioRoom = aircraft.radio_room
	if rr == null:
		return
	var r: RadioSet = rr.radio
	for i: int in r.controls.size():
		var k: RadioSet.Knob = r.controls[i]
		var prev: float = _prev_radio[i]
		_prev_radio[i] = k.value
		if is_nan(prev) or is_equal_approx(prev, k.value) or not inside:
			continue
		match k.kind:
			RadioSet.Kind.TOGGLE:
				_click(&"switch", _radio_pos, 0.0)
			RadioSet.Kind.BUTTON:
				_click(&"button", _radio_pos, 0.0)
			RadioSet.Kind.SELECTOR:
				_click(&"detent", _radio_pos, 2.0)
	var dyn: bool = r.powered()
	_drive3d(_dynamotor, 0.6 if dyn and inside else 0.0, 1.0)
	# Szum w słuchawkach tylko radiooperatora (siedzi przy radiostacji).
	# Poziomy z odbiornika: głośność, AVC i BFO (RadioSet.rx_audio).
	var listening: bool = inside and r.receiver_on() and _player_station() == "radio"
	_rx_levels = r.rx_audio() if listening else {}
	# Piloci: radiokompas i odbiorniki dowódcze z pulpitu pod sufitem (PilotRadio).
	if inside and _player_station() in ["pilot", "copilot"]:
		var v: Dictionary = aircraft.instruments.values
		_rx_levels = {}
		for k: String in ["noise", "tone", "voice", "tone_hz"]:
			_rx_levels[k] = float(v.get(StringName("pilot_rx_" + k), 0.0))
		_rx_levels["station"] = int(v.get(&"pilot_rx_station", -1.0))
		listening = float(_rx_levels.get("noise", 0.0)) + float(_rx_levels.get("tone", 0.0)) + float(_rx_levels.get("voice", 0.0)) > 0.0
	var noise: float = float(_rx_levels.get("noise", 0.0))
	if listening and noise > 0.005:
		_static.volume_db = linear_to_db(noise) - 6.0
		if not _static.playing:
			_static.play()
	elif _static.playing:
		_static.stop()
	_fill_receiver(r, listening)


## Synteza: ton BFO kluczowany znakiem stacji (Morse) i „fonia” (szum
## pasmowy modulowany sylabami), w kolejce generatora.
func _fill_receiver(r: RadioSet, listening: bool) -> void:
	if _rx_gen == null:
		return
	var tone: float = float(_rx_levels.get("tone", 0.0))
	var voice: float = float(_rx_levels.get("voice", 0.0))
	if not listening or (tone < 0.005 and voice < 0.005):
		if _rx_gen.playing:
			_rx_gen.stop()
			_rx_play = null
		return
	if not _rx_gen.playing:
		_rx_gen.play()
		_rx_play = _rx_gen.get_stream_playback() as AudioStreamGeneratorPlayback
	if _rx_play == null:
		return
	var st: int = int(_rx_levels.get("station", -1))
	var text: String = String(RadioSet.RX_STATIONS[st][4]) if st >= 0 else ""
	var hz: float = float(_rx_levels.get("tone_hz", RadioSet.BFO_TONE_HZ))
	var n: int = _rx_play.get_frames_available()
	var dt: float = 1.0 / RX_MIX_HZ
	for i: int in n:
		_rx_t += dt
		var keyed: bool = text != "" and RadioSet.morse_keyed(text, _rx_t)
		# Miękkie zbocza klucza (bez trzasków), ok. 5 ms.
		_rx_env = move_toward(_rx_env, 1.0 if keyed else 0.0, dt / 0.005)
		_rx_phase = fmod(_rx_phase + TAU * hz * dt, TAU)
		var v: float = tone * _rx_env * sin(_rx_phase)
		if voice > 0.0:
			# Sylaby 3-5 Hz, szum ograniczony do „pasma mowy” przez wygładzenie.
			var syl: float = maxf(0.0, sin(TAU * 4.2 * _rx_t) * sin(TAU * 0.37 * _rx_t + 1.0))
			_rx_noise = lerpf(_rx_noise, _rng.randf_range(-1.0, 1.0), 0.35)
			v += voice * syl * _rx_noise * 1.6
		v = clampf(v, -1.0, 1.0)
		_rx_play.push_frame(Vector2(v, v))


func _player_station() -> String:
	var cm: CrewMember = player_crew()
	return cm.station_name() if cm != null else ""


## Załogant gracza (z PlayerCrewController w scenie), szukany raz.
func player_crew() -> CrewMember:
	if _player_ctrl == null or not is_instance_valid(_player_ctrl):
		_player_ctrl = null
		if not is_inside_tree() or Time.get_ticks_msec() < _next_lookup_ms:
			return null
		_next_lookup_ms = Time.get_ticks_msec() + 2000
		var root: Node = get_tree().current_scene if get_tree().current_scene != null else get_tree().root
		var found: Array[Node] = root.find_children("*", "PlayerCrewController", true, false)
		if found.is_empty():
			return null
		_player_ctrl = found[0] as PlayerCrewController
	return _player_ctrl.crew


# ------------------------------------------------------------- komora bombowa

func _update_bay(inside: bool) -> void:
	var bb: BombBay = aircraft.bomb_bay
	if bb == null:
		return
	var d: float = bb.state.doors
	var moving: bool = absf(d - _prev_doors) > 1e-6
	_drive3d(_door_motor, 0.8 if moving and inside else 0.0, lerpf(0.5, 1.0, clampf(bb.state.door_drive, 0.0, 1.0)))
	# Zwolnienie zatrzasku drzwi, gdy ruszają z położenia krańcowego.
	if moving and not _door_moving and inside and (_prev_doors <= 0.001 or _prev_doors >= 0.999):
		_click(&"latch", _bay_pos + Vector3(0.0, -0.3, 0.0), 0.0)
	if _door_moving and not moving and (d <= 0.001 or d >= 0.999):
		_bay_oneshot.stream = AudioBank.stream(&"door_stop")
		_bay_oneshot.bus = AudioBuses.CABIN if inside else AudioBuses.EXTERIOR
		_bay_oneshot.play()
	_door_moving = moving
	_prev_doors = d


func _on_bomb_released(_index: int, _armed: bool) -> void:
	if _bay_oneshot == null:
		return
	_bay_oneshot.stream = _streams["bomb_release"] as AudioStream
	_bay_oneshot.bus = AudioBuses.CABIN if owner_audio.inside else AudioBuses.EXTERIOR
	_bay_oneshot.position = _bay_pos + Vector3(_rng.randf_range(-0.5, 0.5), 0.3, _rng.randf_range(-1.0, 1.0))
	_bay_oneshot.play()


# ------------------------------------------------------------------ załoga

func _update_crew(dt: float, inside: bool) -> void:
	if aircraft.hull == null:
		return
	for c: Node in aircraft.hull.get_children():
		var cm: CrewMember = c as CrewMember
		if cm == null:
			continue
		var id: int = cm.get_instance_id()
		var e: Array = _crew.get(id, [])
		if e.is_empty():
			var sp: AudioStreamPlayer3D = AudioBank.player3d(self, _streams["step"] as AudioStream, AudioBuses.CABIN, 1.0, cm.position, 0.0)
			sp.max_polyphony = 2
			var cr: AudioStreamPlayer3D = AudioBank.player3d(self, &"crawl", AudioBuses.CABIN, 0.8, cm.position, 0.0)
			e = [sp, cr, cm.position, 0.0, cm.state]
			_crew[id] = e
		var step: AudioStreamPlayer3D = e[0] as AudioStreamPlayer3D
		var crawl: AudioStreamPlayer3D = e[1] as AudioStreamPlayer3D
		var prev: Vector3 = e[2] as Vector3
		var moved: Vector3 = cm.position - prev
		e[2] = cm.position
		var speed: float = Vector2(moved.x, moved.z).length() / maxf(dt, 1e-4)
		if moved.length() > 2.0:
			speed = 0.0  # teleport (zajęcie stanowiska)
		var feet: Vector3 = cm.position + Vector3(0.0, -0.5 * cm.height, 0.0)
		var crawling: bool = cm.is_crawling() and cm.state == CrewMember.State.STANDING
		_drive3d(crawl, clampf(speed / CrewMember.CRAWL_SPEED, 0.0, 1.0) * 0.7 if crawling and inside else 0.0, 1.0)
		crawl.position = feet
		var walking: bool = cm.state == CrewMember.State.STANDING and not crawling and (cm.is_on_floor() or cm.climbing)
		if walking and speed > 0.2:
			e[3] = float(e[3]) + speed * dt
			if float(e[3]) >= STRIDE_M and inside:
				e[3] = 0.0
				step.position = feet
				var bb: BombBay = aircraft.bomb_bay
				var on_catwalk: bool = cm.climbing or (bb != null and cm.position.z > bb.z_front and cm.position.z < bb.z_rear)
				step.stream = _streams["step_catwalk" if on_catwalk else "step"] as AudioStream
				step.volume_db = linear_to_db(clampf(0.4 + speed / CrewMember.WALK_SPEED * 0.6, 0.3, 1.0))
				step.play()
		else:
			e[3] = STRIDE_M * 0.6  # pierwszy krok szybko po ruszeniu
		if cm.state != e[4]:
			if cm.state == CrewMember.State.FALLEN and inside:
				step.stream = _streams["body_fall"] as AudioStream
				step.position = feet
				step.volume_db = 0.0
				step.play()
			elif inside and (cm.state == CrewMember.State.SEATED or e[4] == CrewMember.State.SEATED):
				# Siadanie i wstawanie: skrzypnięcie fotela.
				step.stream = _streams["seat"] as AudioStream
				step.position = cm.position + Vector3(0.0, -0.2, 0.0)
				step.volume_db = -2.0
				step.play()
			e[4] = cm.state


func _drive3d(p: AudioStreamPlayer3D, gain: float, pitch: float) -> void:
	if p == null:
		return
	if gain < 0.005:
		if p.playing:
			p.stop()
		return
	p.volume_db = linear_to_db(gain)
	p.pitch_scale = pitch
	if not p.playing:
		p.play(_rng.randf() * p.stream.get_length() * 0.9)
