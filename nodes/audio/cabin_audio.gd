## Dźwięki kabiny zależne od stanu lotu i instalacji (tylko z wnętrza):
##  - oddech gracza w masce tlenowej A-14 powyżej 10 000 ft (szybszy
##    w ruchu), regulator na żądanie syczy przy wdechu,
##  - klakson podwozia: w powietrzu, podwozie nie wypuszczone, któraś
##    przepustnica cofnięta (jak w B-17: ostrzega przed lądowaniem bez kół),
##  - dzwonek alarmowy (`alarm_bell`, przełącznik pilota w B-17: skok),
##  - drżenie przy przeciągnięciu (kąt natarcia blisko krytycznego),
##  - grzechot luźnego wyposażenia w turbulencji i przy szarpnięciach,
##  - interkom (paczka GPT): styk przy zajęciu/opuszczeniu stanowiska
##    (podpięcie laryngofonu), cichy szum toru, gdy gracz siedzi,
##  - silniki instalacji 24 V z symulacji (DcLoad.speed): pompy paliwa,
##    pompa hydrauliczna, pompy chorągiewkowania, przetwornice 400 Hz.
class_name CabinAudio
extends Node3D

const SILENT_DB: float = -80.0
## Wysokość, od której załoga oddycha tlenem (10 000 ft).
const OXYGEN_ALT_M: float = 3048.0
## Kąt natarcia: początek drżenia i pełne drżenie [°].
const BUFFET_ONSET_DEG: float = 12.5
const BUFFET_FULL_DEG: float = 16.5
## Silniki instalacji: przedrostek id odbiornika w sieci "elec" -> [dźwięk, głośność, unit_size].
const SYSTEM_MOTORS: Dictionary = {
	"booster_": [&"pump_boost", 0.35, 1.5],
	"fuel_transfer_pump": [&"pump_boost", 0.5, 1.5],
	"hyd_pump": [&"pump_hydraulic", 0.6, 1.5],
	"feather_pump_": [&"pump_feather", 0.45, 2.0],
	"inverter_": [&"inverter", 0.35, 1.2],
}

var aircraft: AircraftNode
var owner_audio: AircraftAudio
## Dzwonek alarmowy (ustawia pilot / misja / scena).
var alarm_bell: bool = false
var _breath: AudioStreamPlayer
var _horn: AudioStreamPlayer3D
var _bell: AudioStreamPlayer3D
var _buffet: AudioStreamPlayer
var _rattle: AudioStreamPlayer
var _ic_click: AudioStreamPlayer
var _ic_hiss: AudioStreamPlayer
var _was_seated: bool = false
## [DcLoad, odtwarzacz, głośność]
var _motors: Array = []
var _shake: float = 0.0
var _prev_n: float = 1.0
var _rng: RandomNumberGenerator = RandomNumberGenerator.new()


func setup(p_aircraft: AircraftNode, p_owner: AircraftAudio) -> void:
	aircraft = p_aircraft
	owner_audio = p_owner
	name = "Cabin"
	_rng.seed = 1946
	_breath = _flat(&"oxygen_breath", AudioBuses.MASTER)
	_buffet = _flat(&"buffet", AudioBuses.CABIN)
	_rattle = _flat(&"rattle", AudioBuses.CABIN)
	var panel: Vector3 = aircraft.aircraft_data.cockpit.panel_center if aircraft.aircraft_data.cockpit != null else Vector3(0.0, 0.6, -5.0)
	_horn = AudioBank.player3d(self, &"gear_horn", AudioBuses.CABIN, 1.2, panel + Vector3(0.3, 0.2, 0.2), 0.0)
	_horn.volume_db = SILENT_DB
	_bell = AudioBank.player3d(self, &"alarm_bell", AudioBuses.CABIN, 3.0, Vector3(0.0, 0.8, 1.5), 3.0)
	_bell.volume_db = SILENT_DB
	if AudioManifest.SOUNDS.has(&"ext_intercom_click_0"):
		_ic_click = AudioStreamPlayer.new()
		_ic_click.stream = AudioBank.randomizer("ext_intercom_click", 1.03, 1.0)
		_ic_click.bus = AudioBuses.MASTER
		_ic_click.volume_db = -8.0
		add_child(_ic_click)
	if AudioManifest.SOUNDS.has(&"ext_intercom_hiss"):
		_ic_hiss = _flat(&"ext_intercom_hiss", AudioBuses.MASTER)
	_build_motors()


func _flat(id: StringName, bus: StringName) -> AudioStreamPlayer:
	var p: AudioStreamPlayer = AudioStreamPlayer.new()
	p.stream = AudioBank.stream(id)
	p.bus = bus
	p.volume_db = SILENT_DB
	add_child(p)
	return p


func _build_motors() -> void:
	var sys: AircraftSystems = aircraft.fm.systems
	if sys == null or sys.data == null:
		return
	for net: DcNetworkData in sys.data.dc_networks:
		for ld: DcLoadData in net.loads:
			var lid: String = String(ld.id)
			for prefix: String in SYSTEM_MOTORS:
				if not lid.begins_with(prefix):
					continue
				var el: DcLoad = sys.element(StringName("%s/%s" % [net.id, lid])) as DcLoad
				if el == null:
					break
				var spec: Array = SYSTEM_MOTORS[prefix]
				var p: AudioStreamPlayer3D = AudioBank.player3d(self, spec[0] as StringName, AudioBuses.CABIN, float(spec[2]), ld.position, 0.0)
				p.volume_db = SILENT_DB
				_motors.append([el, p, float(spec[1])])
				break


func update(dt: float) -> void:
	var inside: bool = owner_audio.inside
	var fm: FlightModel = aircraft.fm
	# Oddech w masce: tylko gracz, na wysokości; w ruchu szybciej.
	var crew: CrewMember = owner_audio.foley.player_crew() if owner_audio.foley != null else null
	var moving: float = 0.0
	if crew != null:
		moving = clampf(Vector2(crew.velocity.x, crew.velocity.z).length() / CrewMember.WALK_SPEED, 0.0, 1.0)
	var breathe: bool = inside and fm.state.altitude() > OXYGEN_ALT_M
	_drive(_breath, 0.5 if breathe else 0.0, lerpf(1.0, 1.35, moving))
	# Interkom: słuchawki podpięte tylko na stanowisku.
	var seated: bool = inside and crew != null and crew.state == CrewMember.State.SEATED
	# Interkom: bez prądu albo wyłączony w radiu milknie (AircraftNode.intercom_level).
	var ic: float = aircraft.intercom_level()
	if seated != _was_seated and _ic_click != null and inside and ic > 0.0:
		_ic_click.play()
	_was_seated = seated
	if _ic_hiss != null:
		_drive(_ic_hiss, 0.12 * ic if seated else 0.0, 1.0)
	# Klakson podwozia.
	var airborne: bool = fm.gear == null or not fm.gear.weight_on_wheels
	var gear_up: bool = fm.gear != null and fm.gear.extension < 0.99
	var min_thr: float = 1.0
	for i: int in fm.engines.size():
		min_thr = minf(min_thr, fm.controls.throttle(i))
	var horn: bool = inside and airborne and gear_up and min_thr < 0.12
	_drive3d(_horn, 0.7 if horn else 0.0, 1.0)
	_drive3d(_bell, 1.0 if alarm_bell and inside else 0.0, 1.0)
	# Drżenie przy przeciągnięciu.
	var buf: float = clampf((absf(fm.alpha_deg) - BUFFET_ONSET_DEG) / (BUFFET_FULL_DEG - BUFFET_ONSET_DEG), 0.0, 1.0)
	if fm.gear != null and fm.gear.weight_on_wheels:
		buf = 0.0
	buf *= clampf(fm.indicated_airspeed() / 40.0, 0.0, 1.0)
	_drive(_buffet, buf * 0.9 if inside else 0.0, 1.0)
	# Grzechot: szarpnięcia przeciążenia (turbulencja, manewry) i drżenie.
	var n: float = fm.load_factor_body().y
	var jerk: float = absf(n - _prev_n) / maxf(dt, 1e-4)
	_prev_n = n
	_shake = lerpf(_shake, clampf(jerk / 4.0, 0.0, 1.0), 1.0 - exp(-3.0 * dt))
	var rattle: float = clampf(maxf(_shake, buf) + 0.08 * clampf(fm.indicated_airspeed() / 90.0, 0.0, 1.0), 0.0, 1.0)
	_drive(_rattle, rattle * 0.6 if inside else 0.0, 1.0)
	# Silniki instalacji.
	for m: Array in _motors:
		var ld: DcLoad = m[0] as DcLoad
		var sp: float = clampf(ld.speed, 0.0, 1.0) if ld.connected else 0.0
		_drive3d(m[1] as AudioStreamPlayer3D, sp * float(m[2]) if inside else 0.0, lerpf(0.4, 1.0, sp))


func motor_count() -> int:
	return _motors.size()


func breath_playing() -> bool:
	return _breath.playing


func intercom_hiss_playing() -> bool:
	return _ic_hiss != null and _ic_hiss.playing


func horn_playing() -> bool:
	return _horn.playing


func _drive(p: AudioStreamPlayer, gain: float, pitch: float) -> void:
	if gain < 0.005:
		if p.playing:
			p.stop()
		return
	p.volume_db = linear_to_db(gain)
	p.pitch_scale = pitch
	if not p.playing:
		p.play(_rng.randf() * p.stream.get_length() * 0.9)


func _drive3d(p: AudioStreamPlayer3D, gain: float, pitch: float) -> void:
	if gain < 0.005:
		if p.playing:
			p.stop()
		return
	p.volume_db = linear_to_db(gain)
	p.pitch_scale = pitch
	if not p.playing:
		p.play(_rng.randf() * p.stream.get_length() * 0.9)
