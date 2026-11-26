## Dźwięk jednego silnika R-1820 (czyta Powerplant, nic w nim nie zmienia).
##
## Warstwy nagrane (zsyntezowane) przy kilku obrotach odniesienia, każda
## w dwóch wersjach: pod obciążeniem (wysokie ciśnienie ładowania) i bez
## (mały gaz). Grają tylko dwie sąsiednie warstwy obrotów, przenikane ze
## stałą mocą, z wysokością = obroty / obroty warstwy (bez efektu
## "przyspieszonej taśmy", bo przesunięcie nie przekracza ~20%).
## Dodatkowo: obracanie rozrusznikiem, wiatrakowanie bez zapłonu, wycie
## turbosprężarki, rozrusznik inercyjny, zapalenie, strzały w kolektorze.
## Paczka GPT 2 (gpt_b17f_02), gdy jest: nierówna praca, przerywanie
## i dogasanie chorego silnika (pary zewn./kabina z tą samą pozycją
## odtwarzania, przenikanie ~0,3 s), kaszel przy wypadnięciu zapłonu
## i spadek obrotów przy zgaśnięciu w locie.
class_name EngineAudio
extends Node3D

## Obroty, poniżej których zostaje tylko obracanie (rozrusznik / wybieg).
const CRANK_RPM_MAX: float = 380.0
## Ciśnienie ładowania [inHg] bez obciążenia i z pełnym obciążeniem.
const MAP_COAST: float = 16.0
const MAP_LOAD: float = 40.0
const TURBO_REF_RPM: float = 20000.0
const SILENT_DB: float = -80.0

var index: int = 0
var engine: Powerplant
var bus: StringName = &"Exterior"
## Źródła poza magistralą silnika (turbo, rozrusznik) idą tutaj.
var aux_bus: StringName = &"Exterior"

## [rpm, gracz pod obciążeniem, gracz bez obciążenia]
var _layers: Array = []
var _crank: AudioStreamPlayer3D
var _windmill: AudioStreamPlayer3D
var _turbo: AudioStreamPlayer3D
var _starter: AudioStreamPlayer3D
var _oneshot: AudioStreamPlayer3D
var _combustion: float = 0.0
var _load: float = 0.0
var _was_running: bool = false
var _was_mesh: bool = false
var _misfire_t: float = 0.0
var _misfire_gate: float = 1.0
var _rng: RandomNumberGenerator = RandomNumberGenerator.new()
## Słuchacz w kadłubie (ustawia AircraftAudio): wybór perspektywy par.
var inside: bool = false
## Stany chorego silnika: [nazwa, odtwarzacz zewn., odtwarzacz kabina, waga 0..1].
var _sick: Array = []
var _rough: float = 0.0
var _has_cough: bool = false
var _has_stop: bool = false


func setup(p_engine: Powerplant, p_index: int, exhaust_local: Vector3, turbo_local: Vector3) -> void:
	engine = p_engine
	index = p_index
	name = "Engine%d" % (index + 1)
	_rng.seed = 7919 * (index + 1)
	for l: Array in AudioBank.engine_layers():
		var pl: AudioStreamPlayer3D = _player(l[1] as StringName, exhaust_local, bus)
		var pc: AudioStreamPlayer3D = _player(l[2] as StringName, exhaust_local, bus)
		_layers.append([float(l[0]), pl, pc])
	_crank = _player(&"engine_crank", exhaust_local, bus)
	_windmill = _player(&"engine_windmill", exhaust_local, bus)
	_turbo = _player(&"turbo_whine", turbo_local, aux_bus)
	_turbo.unit_size = 5.0
	_starter = _player(&"starter_whine", exhaust_local + Vector3(0.0, 0.0, 0.8), aux_bus)
	_starter.unit_size = 3.0
	_oneshot = _player(&"engine_catch_0", exhaust_local, bus)
	_oneshot.max_polyphony = 3
	_was_running = engine.running
	for st: String in ["rough", "cutting", "dying"]:
		var ide: StringName = StringName("ext_eng_%s_ext" % st)
		var idc: StringName = StringName("ext_eng_%s_cab" % st)
		if AudioManifest.SOUNDS.has(ide) and AudioManifest.SOUNDS.has(idc):
			var pe: AudioStreamPlayer3D = _player(ide, exhaust_local, bus)
			var pc: AudioStreamPlayer3D = _player(idc, exhaust_local, AudioBuses.CABIN)
			pc.unit_size = 10.0
			_sick.append([st, pe, pc, 0.0])
	_has_cough = AudioManifest.SOUNDS.has(&"ext_eng_cough_0")
	_has_stop = AudioManifest.SOUNDS.has(&"ext_eng_stop_0")


func _player(id: StringName, pos: Vector3, p_bus: StringName) -> AudioStreamPlayer3D:
	var p: AudioStreamPlayer3D = AudioBank.player3d(self, id, p_bus, 16.0, pos, 3.0)
	p.volume_db = SILENT_DB
	return p


func update(dt: float) -> void:
	if engine == null:
		return
	var e: Powerplant = engine
	var rpm: float = maxf(e.rpm, 0.0)
	# Spalanie: płynnie (zapłon łapie w ułamku sekundy), z przerwami przy
	# złym paliwie, uszkodzeniu albo wyłączonym zapłonie.
	var firing: float = 1.0 if e.running else 0.0
	_combustion = move_toward(_combustion, firing, dt * (12.0 if firing > _combustion else 4.0))
	_update_misfire(dt, e)
	var map_load: float = clampf((e.map_inhg - MAP_COAST) / (MAP_LOAD - MAP_COAST), 0.0, 1.0)
	_load = lerpf(_load, map_load, 1.0 - exp(-6.0 * dt))
	var comb: float = _combustion * _misfire_gate
	_update_sick(dt, rpm)
	# Ogólna głośność: rośnie z obrotami i mocą (jak poziom ciśnienia akustycznego).
	var level: float = pow(clampf(rpm / 2300.0, 0.0, 1.2), 0.8) * lerpf(0.6, 1.0, _load)
	_mix_layers(rpm, comb * level)
	# Bez zapłonu: rozrusznik obraca wał albo śmigło kręci silnik w locie.
	var dead: float = 1.0 - _combustion
	var crank_g: float = dead * clampf(1.0 - (rpm - CRANK_RPM_MAX) / 200.0, 0.0, 1.0) * clampf(rpm / 40.0, 0.0, 1.0)
	_drive(_crank, crank_g, clampf(rpm / float(AudioBank.info(&"engine_crank").get("rpm", 160.0)), 0.3, 2.6))
	var wm_g: float = dead * clampf((rpm - CRANK_RPM_MAX + 100.0) / 300.0, 0.0, 1.0) * clampf(rpm / 1200.0, 0.3, 1.2)
	_drive(_windmill, wm_g, clampf(rpm / float(AudioBank.info(&"engine_windmill").get("rpm", 1000.0)), 0.3, 2.6))
	# Turbo: ton łopatek z obrotami wirnika; słychać przy zamkniętym upuście.
	var tr: float = clampf(e.turbo_rpm / TURBO_REF_RPM, 0.0, 1.4)
	_drive(_turbo, tr * tr * (0.35 + 0.65 * e.wastegate) * 0.8, clampf(tr, 0.15, 1.4))
	# Rozrusznik inercyjny: koło zamachowe rozpędzane (energize), słychać wycie.
	var fw: float = e.starter_flywheel if e.starter_flywheel >= 0.0 else 0.0
	_drive(_starter, sqrt(clampf(fw, 0.0, 1.0)) * 0.8, lerpf(0.25, 1.15, clampf(fw, 0.0, 1.0)))
	if e.starter_mesh and not _was_mesh:
		_play_oneshot(&"starter_mesh", 0.0)
	_was_mesh = e.starter_mesh
	if e.running and not _was_running:
		_play_oneshot(StringName("engine_catch_%d" % _rng.randi_range(0, 2)), 0.0)
	elif not e.running and _was_running and rpm > 400.0:
		if _has_stop:
			_play_oneshot(StringName("ext_eng_stop_%d" % _rng.randi_range(0, AudioBank.variant_ids("ext_eng_stop").size() - 1)), -2.0)
		elif _rng.randf() < 0.6:
			_play_oneshot(StringName("backfire_%d" % _rng.randi_range(0, 3)), -2.0)
	_was_running = e.running
	# Spaliny przez turbinę (upust zamknięty) brzmią głucho; uszkodzony
	# silnik ma ostrzejszy, "rozbity" dźwięk (pełne pasmo).
	var muffle: float = e.wastegate * clampf(e.turbo_rpm / 8000.0, 0.0, 1.0)
	var cutoff: float = lerpf(15000.0, 3800.0, muffle)
	cutoff = lerpf(cutoff, 16000.0, clampf(1.0 - e.engine_health, 0.0, 1.0))
	if bus != &"Exterior" and bus != &"Interior":
		AudioBuses.set_engine_cutoff(index, cutoff)


func _mix_layers(rpm: float, gain: float) -> void:
	var n: int = _layers.size()
	if n == 0:
		return
	# Para sąsiednich warstw i udział górnej (przenikanie ze stałą mocą).
	var lo: int = 0
	var x: float = 0.0
	if rpm <= float(_layers[0][0]):
		lo = 0
		x = 0.0
	elif rpm >= float(_layers[n - 1][0]):
		lo = n - 1
		x = 0.0
	else:
		for i: int in n - 1:
			if rpm < float(_layers[i + 1][0]):
				lo = i
				x = (rpm - float(_layers[i][0])) / (float(_layers[i + 1][0]) - float(_layers[i][0]))
				break
	var g_load: float = sin(_load * PI * 0.5)
	var g_coast: float = cos(_load * PI * 0.5)
	# Bardzo niskie obroty pracującego silnika: najniższa warstwa ściszana.
	var low_fade: float = clampf((rpm - CRANK_RPM_MAX + 80.0) / 200.0, 0.0, 1.0)
	for i: int in n:
		var w: float = 0.0
		if i == lo:
			w = cos(x * PI * 0.5)
		elif i == lo + 1:
			w = sin(x * PI * 0.5)
		var pitch: float = clampf(rpm / float(_layers[i][0]), 0.4, 1.6)
		_drive(_layers[i][1] as AudioStreamPlayer3D, gain * w * g_load * low_fade, pitch)
		_drive(_layers[i][2] as AudioStreamPlayer3D, gain * w * g_coast * low_fade, pitch)


## Przerywanie zapłonu: zubożona mieszanka (brak paliwa), uszkodzony
## silnik. Krótkie zaniki spalania i strzały w kolektorze.
func _update_misfire(dt: float, e: Powerplant) -> void:
	var rough: float = 0.0
	if e.running:
		rough = maxf(clampf((0.9 - e.fuel_supply) * 2.0, 0.0, 1.0), clampf((0.7 - e.engine_health) * 1.6, 0.0, 1.0))
	_rough = rough
	_misfire_t -= dt
	if _misfire_t <= 0.0:
		_misfire_t = _rng.randf_range(0.08, 0.5)
		var miss: bool = rough > 0.0 and _rng.randf() < rough * 0.7
		_misfire_gate = _rng.randf_range(0.05, 0.45) if miss else 1.0
		if miss and _rng.randf() < 0.35:
			if _has_cough and _rng.randf() < 0.7:
				_play_oneshot(StringName("ext_eng_cough_%d" % _rng.randi_range(0, AudioBank.variant_ids("ext_eng_cough").size() - 1)), -4.0)
			else:
				_play_oneshot(StringName("backfire_%d" % _rng.randi_range(0, 3)), -6.0)
	elif _misfire_gate < 1.0:
		_misfire_gate = move_toward(_misfire_gate, 1.0, dt * 3.0)


## Chory silnik: wagi stanów z nasilenia przerw (nierówna praca -> przerywanie
## -> dogasanie), przenikane w ~0,3 s. Obie perspektywy grają razem od tej
## samej pozycji, słychać tę właściwą dla słuchacza.
func _update_sick(dt: float, rpm: float) -> void:
	if _sick.is_empty():
		return
	var want: Dictionary = {"rough": 0.0, "cutting": 0.0, "dying": 0.0}
	if _rough > 0.02:
		if _rough < 0.4:
			want["rough"] = 1.0
		elif _rough < 0.75:
			want["rough"] = clampf((0.55 - _rough) / 0.15, 0.0, 1.0)
			want["cutting"] = 1.0 - float(want["rough"])
		else:
			want["cutting"] = clampf((0.9 - _rough) / 0.15, 0.0, 1.0)
			want["dying"] = 1.0 - float(want["cutting"])
	var level: float = pow(clampf(rpm / 2300.0, 0.0, 1.2), 0.8) * clampf(rpm / 500.0, 0.0, 1.0) * clampf(_rough * 3.0, 0.0, 1.0)
	var pitch: float = clampf(rpm / 1900.0, 0.6, 1.3)
	for s: Array in _sick:
		s[3] = move_toward(float(s[3]), float(want[s[0]]), dt / 0.3)
		var g: float = float(s[3]) * level * 0.9
		var pe: AudioStreamPlayer3D = s[1] as AudioStreamPlayer3D
		var pc: AudioStreamPlayer3D = s[2] as AudioStreamPlayer3D
		if g < 0.003:
			if pe.playing:
				pe.stop()
				pc.stop()
			continue
		if not pe.playing:
			var at: float = _rng.randf() * pe.stream.get_length() * 0.9
			pe.play(at)
			pc.play(at)
		pe.volume_db = linear_to_db(maxf(g if not inside else g * 0.15, 1e-4))
		pc.volume_db = linear_to_db(maxf(g if inside else 0.0, 1e-4))
		pe.pitch_scale = pitch
		pc.pitch_scale = pitch


## Waga stanu chorego silnika ("rough", "cutting", "dying"), do testów.
func sick_weight(state: String) -> float:
	for s: Array in _sick:
		if s[0] == state:
			return float(s[3])
	return 0.0


func _play_oneshot(id: StringName, db: float) -> void:
	if not AudioBank.has(id):
		return
	_oneshot.stream = AudioBank.stream(id)
	_oneshot.volume_db = db
	_oneshot.play()


## Głośność liniowa 0..1 i wysokość; cichy odtwarzacz stoi (nie miesza).
func _drive(p: AudioStreamPlayer3D, gain: float, pitch: float) -> void:
	if gain < 0.003:
		if p.playing:
			p.stop()
		p.volume_db = SILENT_DB
		return
	p.volume_db = linear_to_db(gain)
	p.pitch_scale = maxf(pitch, 0.05)
	if not p.playing:
		# Losowy punkt startu: cztery silniki nie grają w fazie.
		var len_s: float = p.stream.get_length() if p.stream != null else 0.0
		p.play(_rng.randf() * len_s * 0.95)


## Odtwarzacze warstw obrotów, które teraz grają (testy, diagnostyka).
func active_layers() -> Array[AudioStreamPlayer3D]:
	var out: Array[AudioStreamPlayer3D] = []
	for l: Array in _layers:
		for k: int in [1, 2]:
			var p: AudioStreamPlayer3D = l[k] as AudioStreamPlayer3D
			if p.playing:
				out.append(p)
	return out


func turbo_player() -> AudioStreamPlayer3D:
	return _turbo


func crank_player() -> AudioStreamPlayer3D:
	return _crank


func starter_player() -> AudioStreamPlayer3D:
	return _starter
