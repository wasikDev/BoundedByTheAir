## Wybuchy w świecie (FxWorld.explosion): flak, bomby na ziemi, eksplozje
## samolotów. Dźwięk dochodzi z opóźnieniem odległość / prędkość dźwięku
## (z temperatury na wysokości samolotu gracza), wariant wg odległości:
## bliski (ostry trzask, świst odłamków), średni (głuche "łup"), daleki
## (dudnienie). Odłamki bliskiego flaku (~700 m/s) bębnią o poszycie
## PRZED hukiem, bo lecą szybciej niż dźwięk. W kadłubie bliski wybuch
## dodatkowo uderza w poszycie: dudnienie blach i podskakujące wyposażenie.
## Jeden na scenę, dziecko FxWorld (`WorldAudio.attach`).
## Paczka GPT 2 (assets/audio/gpt_b17f_02), gdy jest: flak bliski i daleki
## w parach zewn./kabina z tego samego przebiegu (numer losowany przy
## wybuchu, perspektywa wg słuchacza w chwili dojścia huku), odpryski
## (seria uderzeń) zamiast własnych odłamków, luźny przedmiot po wstrząsie.
class_name WorldAudio
extends Node3D

const POOL: int = 12
## Odległości graniczne wariantów [m] (dla skali 1; rosną z kalibrem).
const NEAR_M: float = 70.0
const MID_M: float = 450.0
## Odległość odniesienia głośności wariantów [m].
const REF_M: Dictionary = {&"near": 35.0, &"mid": 180.0, &"far": 900.0}
const FRAGMENT_SPEED_MS: float = 700.0
const FRAGMENT_RADIUS_M: float = 45.0
## Do tej odległości [m] (skala 1) wybuch wstrząsa poszyciem.
const HULL_SHOCK_M: float = 110.0

var aircraft: AircraftNode
var fx_world: FxWorld
## [czas do odtworzenia, pozycja lokalna, id prefiksu, głośność, magistrala]
var _pending: Array = []
var _pool: Array[AudioStreamPlayer3D] = []
var _next: int = 0
var _streams: Dictionary = {}
## Paczka 2: liczba par [bliski, daleki] (0 = brak, własna synteza).
var _ext_pairs: Dictionary = {}
var _rng: RandomNumberGenerator = RandomNumberGenerator.new()
## Amunicja myśliwców wroga (RoundType.name) -> rodzaj dźwięku.
const ENEMY_GUNS: Dictionary = {&"mg151_20": &"mg151", &"mg131": &"mg131", &"mg17": &"mg17"}
## Rodzaje bez własnych nagrań: [dźwięk zastępczy, wysokość, głośność].
## MG 17 (7,92 mm, Fw 190 A-6): 13 mm wyżej i ciszej.
const GUN_STANDIN: Dictionary = {&"mg17": [&"mg131", 1.3, 0.55]}
## Przelot słychać, gdy myśliwiec minie słuchacza bliżej niż tyle [m].
const FLYBY_M: float = 150.0
## [weakref myśliwca, czas do kolejnego przelotu]
var _fighters: Array = []
## Licznik przelotów (do testów).
var flybys_played: int = 0


static func attach(p_aircraft: AircraftNode) -> WorldAudio:
	var fw: FxWorld = FxWorld.of(p_aircraft)
	if fw == null:
		return null
	var wa: WorldAudio = fw.get_node_or_null(^"WorldAudio") as WorldAudio
	if wa == null:
		wa = WorldAudio.new()
		wa.name = "WorldAudio"
		fw.add_child(wa)
	wa.aircraft = p_aircraft
	wa.fx_world = fw
	if not fw.explosion.is_connected(wa.on_explosion):
		fw.explosion.connect(wa.on_explosion)
	return wa


func _ready() -> void:
	_rng.seed = 1947
	for k: String in ["near", "far"]:
		_ext_pairs[k] = mini(AudioBank.variant_ids("ext_flak_%s_ext" % k).size(), AudioBank.variant_ids("ext_flak_%s_cab" % k).size())
	# Paczka GPT 3: broń myśliwców (MG 131 13 mm, MG 151/20) i przelot.
	for k: String in ["mg131_near", "mg131_far", "mg151_near", "mg151_far", "flyby_bf109"]:
		if AudioManifest.SOUNDS.has(StringName("ext_%s_0" % k)):
			_streams[k] = AudioBank.randomizer("ext_" + k, 1.03, 1.0)
	if AudioManifest.SOUNDS.has(&"ext_dmg_spall_0"):
		_streams["spall"] = AudioBank.randomizer("ext_dmg_spall", 1.06, 1.5)
	if AudioManifest.SOUNDS.has(&"ext_dmg_loose_0"):
		_streams["loose"] = AudioBank.randomizer("ext_dmg_loose", 1.06, 2.0)
	for prefix: String in ["flak_near", "flak_mid", "flak_far", "bomb_far", "explosion_air", "shrapnel", "hull_shock"]:
		_streams[prefix] = AudioBank.randomizer(prefix, 1.07, 1.5)
	for i: int in POOL:
		var p: AudioStreamPlayer3D = AudioBank.player3d(self, _streams["flak_far"] as AudioStream, AudioBuses.EXTERIOR, 1.0)
		p.attenuation_model = AudioStreamPlayer3D.ATTENUATION_DISABLED
		p.max_db = 18.0
		_pool.append(p)


func _listener() -> Vector3:
	var cam: Camera3D = get_viewport().get_camera_3d() if is_inside_tree() else null
	if cam != null:
		return cam.global_position
	return aircraft.global_position if aircraft != null else Vector3.ZERO


func _listener_inside() -> bool:
	return aircraft != null and is_instance_valid(aircraft) and is_finite(aircraft.view_local.x)


func on_explosion(global_pos: Vector3, kind: StringName, scale: float) -> void:
	var d: float = _listener().distance_to(global_pos)
	var c: float = ISA.speed_of_sound(aircraft.fm.state.altitude()) if aircraft != null else 340.0
	var s: float = maxf(scale, 0.1)
	var prefix: String
	var ref: float
	match kind:
		&"bomb":
			prefix = "bomb_far"
			ref = 1500.0 * s
		&"air":
			prefix = "explosion_air" if d < MID_M * s else "flak_far"
			ref = 120.0 * s if d < MID_M * s else 1600.0 * s
		_:
			if d < NEAR_M * s:
				prefix = "flak_near"
				ref = REF_M[&"near"] * s
			elif d < MID_M * s:
				prefix = "flak_mid"
				ref = REF_M[&"mid"] * s
			else:
				prefix = "flak_far"
				ref = REF_M[&"far"] * s
	# Ciśnienie maleje ~1/r; powyżej odniesienia ograniczone (wariant już "bliski").
	var gain: float = clampf(ref / maxf(d, 1.0), 0.0, 1.6)
	if gain < 0.01:
		return
	var inside: bool = _listener_inside()
	var bus: StringName = AudioBuses.INTERIOR if inside else AudioBuses.EXTERIOR
	if kind != &"bomb" and prefix.begins_with("flak"):
		# Paczka 2: bliski = "near", średni i daleki = "far" (z dalekim poziomem niższym w pliku).
		var k: String = "near" if prefix == "flak_near" else "far"
		var n: int = int(_ext_pairs.get(k, 0))
		if n > 0:
			prefix = "ext:%s:%d" % [k, _rng.randi_range(0, n - 1)]
			if k == "far":
				gain = clampf(gain * 1.6, 0.0, 1.6)
	_pending.append([d / c, to_local(global_pos), prefix, gain, bus])
	# Fala uderza w poszycie: kadłub dudni razem z hukiem (słyszany wprost, Cabin).
	if inside and (kind == &"flak" or kind == &"air") and d < HULL_SHOCK_M * s:
		var shock: float = clampf(1.2 * (1.0 - d / (HULL_SHOCK_M * s)) + 0.2, 0.2, 1.4)
		_pending.append([d / c, to_local(_listener()), "hull_shock", shock, AudioBuses.CABIN])
		if _streams.has("loose") and _rng.randf() < 0.5:
			var off: Vector3 = Vector3(_rng.randf_range(-0.8, 0.8), _rng.randf_range(-0.6, 0.3), _rng.randf_range(-2.0, 2.0))
			_pending.append([d / c + 0.08, to_local(_listener()) + off, "loose", shock * 0.6, AudioBuses.CABIN])
	if kind == &"flak" and d < FRAGMENT_RADIUS_M * s and inside:
		var rattle: float = clampf(1.0 - d / (FRAGMENT_RADIUS_M * s), 0.2, 1.0)
		_pending.append([d / FRAGMENT_SPEED_MS, to_local(_listener().lerp(global_pos, 0.02)),
				"spall" if _streams.has("spall") else "shrapnel", rattle, AudioBuses.CABIN])


## Pojedynczy strzał broni myśliwca (wołany co pocisk, jak GunFx.shot):
## `kind` = &"mg131" albo &"mg151". Bliski wariant do 250 m, dalej daleki;
## dochodzi z opóźnieniem dźwięku. Na razie bez myśliwców w grze (wątek Fw 190).
func gunfire(global_pos: Vector3, kind: StringName) -> void:
	var d: float = _listener().distance_to(global_pos)
	var near: bool = d < 250.0
	var pitch: float = 1.0
	var vol: float = 1.0
	if GUN_STANDIN.has(kind):
		var st: Array = GUN_STANDIN[kind]
		kind = st[0]
		pitch = float(st[1])
		vol = float(st[2])
	var prefix: String = "%s_%s" % [kind, "near" if near else "far"]
	if not _streams.has(prefix):
		return
	var gain: float = clampf((60.0 if near else 400.0) / maxf(d, 1.0), 0.0, 1.4) * vol
	if gain < 0.01:
		return
	var c: float = ISA.speed_of_sound(aircraft.fm.state.altitude()) if aircraft != null else 340.0
	var inside: bool = _listener_inside()
	_pending.append([d / c, to_local(global_pos), prefix, gain, AudioBuses.INTERIOR if inside else AudioBuses.EXTERIOR, pitch])


## Myśliwce wroga (FighterNode z wątku Bf 109/Fw 190) bez zależności od ich
## klas: GunFx z amunicją mg151_20 / mg131 wpięte przez node_added, a węzły
## z polem "flight" (FighterFlight) śledzone do przelotów.
func _on_node_added(n: Node) -> void:
	var g: GunFx = n as GunFx
	if g != null and g.round_type != null:
		var kind: StringName = ENEMY_GUNS.get(g.round_type.name, &"")
		if kind != &"" and not g.shot.is_connected(_on_enemy_shot):
			g.shot.connect(_on_enemy_shot.bind(kind))
		return
	if n is Node3D and n.get("flight") != null and n.get("pilot") != null:
		_fighters.append([weakref(n), 0.0])


func _on_enemy_shot(global_pos: Vector3, _vel: Vector3, _tracer: bool, kind: StringName) -> void:
	gunfire(global_pos, kind)


## Przeloty: przewidywane największe zbliżenie za ~3,5 s (połowa nagrania)
## i bliżej niż FLYBY_M -> nagranie przelotu przypięte do myśliwca.
func _update_flybys(dt: float) -> void:
	if not _streams.has("flyby_bf109") or aircraft == null:
		return
	var lp: Vector3 = _listener()
	var own_v: Vector3 = aircraft.fm.state.velocity
	for i: int in range(_fighters.size() - 1, -1, -1):
		var e: Array = _fighters[i]
		var f: Node3D = (e[0] as WeakRef).get_ref() as Node3D
		if f == null or not f.is_inside_tree():
			_fighters.remove_at(i)
			continue
		e[1] = maxf(0.0, float(e[1]) - dt)
		if float(e[1]) > 0.0:
			continue
		var fl: Object = f.get("flight") as Object
		var fv: Vector3 = fl.get("velocity") as Vector3 if fl != null else Vector3.ZERO
		var rel_p: Vector3 = f.global_position - lp
		var rel_v: Vector3 = fv - own_v
		var vv: float = rel_v.length_squared()
		if vv < 100.0:
			continue
		var t: float = -rel_p.dot(rel_v) / vv
		var d_min: float = (rel_p + rel_v * t).length()
		if t > 3.0 and t < 4.0 and d_min < FLYBY_M:
			e[1] = 12.0
			var p: AudioStreamPlayer3D = f.get_node_or_null(^"FlybyAudio") as AudioStreamPlayer3D
			if p == null:
				p = AudioBank.player3d(f, _streams["flyby_bf109"] as AudioStream, AudioBuses.EXTERIOR, 1.0)
				p.name = "FlybyAudio"
				p.attenuation_model = AudioStreamPlayer3D.ATTENUATION_DISABLED
				p.max_db = 12.0
			var inside: bool = _listener_inside()
			p.bus = AudioBuses.INTERIOR if inside else AudioBuses.EXTERIOR
			p.volume_db = linear_to_db(clampf(60.0 / maxf(d_min, 1.0), 0.3, 1.2)) - (AudioBuses.INTERIOR_DB * 0.6 if inside else 0.0)
			p.play()
			flybys_played += 1


## Przelot myśliwca obok (nagranie z panoramą, ~7 s, najgłośniej w połowie):
## wołać ~3,5 s przed największym zbliżeniem.
func flyby(global_pos: Vector3, gain: float = 1.0) -> void:
	if not _streams.has("flyby_bf109"):
		return
	_play(to_local(global_pos), "flyby_bf109", gain, AudioBuses.INTERIOR if _listener_inside() else AudioBuses.EXTERIOR)


func _enter_tree() -> void:
	if not get_tree().node_added.is_connected(_on_node_added):
		get_tree().node_added.connect(_on_node_added)


func _process(dt: float) -> void:
	_update_flybys(dt)
	for i: int in range(_pending.size() - 1, -1, -1):
		var p: Array = _pending[i]
		p[0] = float(p[0]) - dt
		if float(p[0]) <= 0.0:
			_play(p[1] as Vector3, String(p[2]), float(p[3]), p[4] as StringName, float(p[5]) if p.size() > 5 else 1.0)
			_pending.remove_at(i)


func _play(local_pos: Vector3, prefix: String, gain: float, bus: StringName, pitch: float = 1.0) -> void:
	var pl: AudioStreamPlayer3D = _pool[_next]
	_next = (_next + 1) % _pool.size()
	if prefix.begins_with("ext:"):
		# Para z paczki: w kadłubie wersja "kabina" (już stłumiona przez poszycie,
		# więc bez magistrali Interior), na zewnątrz wersja "zewn".
		var part: PackedStringArray = prefix.split(":")
		var inside: bool = _listener_inside()
		pl.stream = AudioBank.stream(StringName("ext_flak_%s_%s_%s" % [part[1], "cab" if inside else "ext", part[2]]))
		pl.pitch_scale = 1.0
		pl.position = local_pos
		pl.bus = AudioBuses.CABIN if inside else AudioBuses.EXTERIOR
		pl.volume_db = linear_to_db(gain)
		pl.play()
		return
	pl.stream = _streams[prefix] as AudioStream
	pl.position = local_pos
	pl.bus = bus
	# Przez poszycie tłumione są tylko wysokie tony: wybuch zostaje głośny
	# (magistrala Interior jest ściszona dla stałego ryku silników).
	pl.volume_db = linear_to_db(gain) - (AudioBuses.INTERIOR_DB if bus == AudioBuses.INTERIOR else 0.0) * 0.8
	pl.pitch_scale = pitch
	pl.play()


func pending_count() -> int:
	return _pending.size()
