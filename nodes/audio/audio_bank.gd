## Biblioteka dźwięków z manifestu (tools/gen_audio.py): wczytanie z
## pamięcią podręczną, pętle, warianty losowe (AudioStreamRandomizer)
## i fabryka odtwarzaczy. Wszystkie dźwięki są syntezowane w projekcie
## (docs/AUDIO.md); paczka WAV "ext_*" (assets/audio/gpt_b17f) jest od
## użytkownika i ma pierwszeństwo tam, gdzie się pokrywa (`pick`).
class_name AudioBank
extends RefCounted

static var _cache: Dictionary = {}


static func has(id: StringName) -> bool:
	return AudioManifest.SOUNDS.has(id)


static func stream(id: StringName) -> AudioStream:
	if _cache.has(id):
		return _cache[id] as AudioStream
	var e: Dictionary = AudioManifest.SOUNDS.get(id, {})
	if e.is_empty():
		push_warning("AudioBank: brak dźwięku %s" % id)
		return null
	var s: AudioStream = load(String(e["path"])) as AudioStream
	var ogg: AudioStreamOggVorbis = s as AudioStreamOggVorbis
	if ogg != null:
		ogg.loop = bool(e["loop"])
	var wav: AudioStreamWAV = s as AudioStreamWAV
	if wav != null and bool(e["loop"]) and wav.loop_mode == AudioStreamWAV.LOOP_DISABLED:
		# Pętla na całym pliku (znacznik smpl), także gdy import go pominął.
		wav.loop_mode = AudioStreamWAV.LOOP_FORWARD
		wav.loop_begin = 0
		wav.loop_end = int(wav.get_length() * wav.mix_rate)
	_cache[id] = s
	return s


static func info(id: StringName) -> Dictionary:
	return AudioManifest.SOUNDS.get(id, {})


## Identyfikatory wariantów `<prefix>_0`, `<prefix>_1`, ... (po kolei).
static func variant_ids(prefix: String) -> Array[StringName]:
	var out: Array[StringName] = []
	var i: int = 0
	while AudioManifest.SOUNDS.has(StringName("%s_%d" % [prefix, i])):
		out.append(StringName("%s_%d" % [prefix, i]))
		i += 1
	if out.is_empty() and AudioManifest.SOUNDS.has(StringName(prefix)):
		out.append(StringName(prefix))
	return out


## Losowy wariant przy każdym odtworzeniu (bez powtórzeń z rzędu), z
## rozrzutem wysokości (mnożnik) i głośności [dB] jak w realnych seriach.
static func randomizer(prefix: String, pitch_rand: float = 1.05, volume_rand_db: float = 1.5) -> AudioStreamRandomizer:
	var r: AudioStreamRandomizer = AudioStreamRandomizer.new()
	r.playback_mode = AudioStreamRandomizer.PLAYBACK_RANDOM_NO_REPEATS
	r.random_pitch = pitch_rand
	r.random_volume_offset_db = volume_rand_db
	for id: StringName in variant_ids(prefix):
		r.add_stream(-1, stream(id))
	return r


## Prefiks wariantów: paczka zewnętrzna "ext_<nazwa>", gdy jest, inaczej własny.
static func pick(ext_name: String, own_prefix: String) -> String:
	return "ext_" + ext_name if AudioManifest.SOUNDS.has(StringName("ext_%s_0" % ext_name)) else own_prefix


## Pojedynczy dźwięk: zewnętrzny, gdy jest, inaczej własny.
static func pick_one(ext_id: StringName, own_id: StringName) -> StringName:
	return ext_id if AudioManifest.SOUNDS.has(ext_id) else own_id


## Warstwy silnika: [[obroty odniesienia, id pod obciążeniem, id bez obciążenia], ...] rosnąco.
static func engine_layers() -> Array:
	var out: Array = []
	for k: StringName in AudioManifest.SOUNDS:
		var s: String = String(k)
		if s.begins_with("engine_") and s.ends_with("_load"):
			var coast: StringName = StringName(s.trim_suffix("_load") + "_coast")
			if AudioManifest.SOUNDS.has(coast):
				out.append([float(AudioManifest.SOUNDS[k]["rpm"]), k, coast])
	out.sort_custom(func(a: Array, b: Array) -> bool: return float(a[0]) < float(b[0]))
	return out


## Odtwarzacz 3D w punkcie `local_pos` rodzica. `unit_size` = odległość [m],
## do której dźwięk ma pełną głośność (głośne źródła: duża wartość).
static func player3d(parent: Node, id_or_stream: Variant, bus: StringName, unit_size: float,
		local_pos: Vector3 = Vector3.ZERO, max_db: float = 6.0) -> AudioStreamPlayer3D:
	var p: AudioStreamPlayer3D = AudioStreamPlayer3D.new()
	p.stream = id_or_stream as AudioStream if id_or_stream is AudioStream else stream(id_or_stream as StringName)
	p.bus = bus
	p.unit_size = unit_size
	p.max_db = max_db
	p.attenuation_model = AudioStreamPlayer3D.ATTENUATION_INVERSE_DISTANCE
	p.doppler_tracking = AudioStreamPlayer3D.DOPPLER_TRACKING_DISABLED
	p.attenuation_filter_cutoff_hz = 20500.0
	p.position = local_pos
	parent.add_child(p)
	return p
