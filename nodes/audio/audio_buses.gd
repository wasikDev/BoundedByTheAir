## Magistrale dźwięku tworzone w kodzie (bez default_bus_layout.tres):
##
##   Master (ogranicznik)
##   ├─ Exterior    słuchacz na zewnątrz (wolne pole)
##   ├─ Interior    źródła zewnętrzne słyszane w kadłubie: poszycie tłumi
##   │              wysokie tony, dudni dół (filtr dolnoprzepustowy, EQ)
##   ├─ Cabin       źródła wewnątrz kadłuba: krótki metaliczny pogłos
##   └─ Engine1..4  silniki samolotu gracza; wysyłka do Interior/Exterior,
##                  filtr zmieniany z zaworu upustowego turbo (spaliny
##                  przez turbinę brzmią głucho) i uszkodzeń
class_name AudioBuses
extends RefCounted

const MASTER: StringName = &"Master"
const EXTERIOR: StringName = &"Exterior"
const INTERIOR: StringName = &"Interior"
const CABIN: StringName = &"Cabin"
const INTERIOR_CUTOFF_HZ: float = 1100.0
## Poziom silników i opływu przez poszycie względem źródeł w kabinie: huk
## karabinu i wybuchu musi wybijać się ponad stały ryk (ogranicznik na
## Master nie może go "pompować").
const INTERIOR_DB: float = -14.0


static func ensure(engine_count: int = 4) -> void:
	var m: int = AudioServer.get_bus_index(MASTER)
	if AudioServer.get_bus_effect_count(m) == 0:
		var lim: AudioEffectHardLimiter = AudioEffectHardLimiter.new()
		lim.ceiling_db = -0.5
		lim.pre_gain_db = 0.0
		AudioServer.add_bus_effect(m, lim)
	_bus(EXTERIOR, MASTER, [])
	var lp: AudioEffectLowPassFilter = AudioEffectLowPassFilter.new()
	lp.cutoff_hz = INTERIOR_CUTOFF_HZ
	lp.resonance = 0.6
	lp.db = AudioEffectFilter.FILTER_12DB
	var eq: AudioEffectEQ6 = AudioEffectEQ6.new()
	eq.set_band_gain_db(0, 3.0)  # 32 Hz
	eq.set_band_gain_db(1, 4.0)  # 100 Hz: dudnienie kadłuba
	eq.set_band_gain_db(2, 1.0)
	var ib: int = _bus(INTERIOR, MASTER, [eq, lp])
	AudioServer.set_bus_volume_db(ib, INTERIOR_DB)
	var rv: AudioEffectReverb = AudioEffectReverb.new()
	rv.room_size = 0.22
	rv.damping = 0.55
	rv.spread = 0.7
	rv.hipass = 0.15
	rv.dry = 1.0
	rv.wet = 0.16
	rv.predelay_msec = 7.0
	rv.predelay_feedback = 0.3
	_bus(CABIN, MASTER, [rv])
	for i: int in engine_count:
		var elp: AudioEffectLowPassFilter = AudioEffectLowPassFilter.new()
		elp.cutoff_hz = 16000.0
		elp.resonance = 0.5
		_bus(engine_bus(i), EXTERIOR, [elp])


## Głośność całej gry: 0..1 liniowo (0 = wyciszenie).
static func set_master_gain(gain: float) -> void:
	var m: int = AudioServer.get_bus_index(MASTER)
	AudioServer.set_bus_mute(m, gain <= 0.001)
	AudioServer.set_bus_volume_db(m, linear_to_db(maxf(gain, 0.001)))


static func engine_bus(i: int) -> StringName:
	return StringName("Engine%d" % (i + 1))


## Słuchacz w kadłubie samolotu gracza: silniki przez poszycie.
static func set_listener_inside(inside: bool, engine_count: int = 4) -> void:
	for i: int in engine_count:
		var b: int = AudioServer.get_bus_index(engine_bus(i))
		if b >= 0:
			AudioServer.set_bus_send(b, INTERIOR if inside else EXTERIOR)


static func set_engine_cutoff(i: int, hz: float) -> void:
	var b: int = AudioServer.get_bus_index(engine_bus(i))
	if b < 0 or AudioServer.get_bus_effect_count(b) == 0:
		return
	var f: AudioEffectLowPassFilter = AudioServer.get_bus_effect(b, 0) as AudioEffectLowPassFilter
	if f != null:
		f.cutoff_hz = hz


static func _bus(bus_name: StringName, send: StringName, effects: Array) -> int:
	var i: int = AudioServer.get_bus_index(bus_name)
	if i >= 0:
		return i
	AudioServer.add_bus()
	i = AudioServer.bus_count - 1
	AudioServer.set_bus_name(i, bus_name)
	AudioServer.set_bus_send(i, send)
	for e: AudioEffect in effects:
		AudioServer.add_bus_effect(i, e)
	return i
