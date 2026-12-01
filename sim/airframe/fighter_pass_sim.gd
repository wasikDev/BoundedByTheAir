## Symulacja serii przelotów myśliwca nad B-17 bez sceny (testy, strojenie
## wytrzymałości): przelot = seria pocisków Fw 190 A-6 z kierunku ataku
## (czołowy / od ogona / z boku, jak FighterPilot), z błędem celowania pilota
## (stały w podejściu + chwianie O-U) i rozrzutem luf jak w FighterNode.
## Pocisk, który trafia w cel płatowca, idzie do `AirframeDamage.apply_hit`
## jak w CombatHits; potem samolot leci 20 s na autopilocie testowym
## (załoga: mechanik gasi pożar gondoli butlą CO2), a `BomberSurvival`
## rozstrzyga, czy jest zestrzelony.
##
## Wynik: liczba przelotów do zestrzelenia i przyczyna. Deterministyczne
## dla danego `seed`.
class_name FighterPassSim
extends RefCounted

const TESTBOX: String = "res://data/aircraft/testbox/aircraft.tres"
const DT: float = 1.0 / 120.0
## Lufy Fw 190 A-6 w układzie myśliwca: [x, y, typ, szybkostrzelność 1/s].
const GUNS: Array = [
	[-0.12, 0.83, &"mg17", 18.3], [0.12, 0.83, &"mg17", 18.3],
	[-0.8, -0.27, &"mg151_20", 11.7], [0.8, -0.27, &"mg151_20", 11.7],
	[-2.3, -0.09, &"mg151_20", 11.7], [2.3, -0.09, &"mg151_20", 11.7],
]

var seed: int = 1
var max_passes: int = 30
## Czas między przelotami [s] (lot, skutki wycieków, pożarów, ubytku oleju).
var gap_s: float = 20.0
## Błąd celowania jak FighterPilot / rozrzut jak FighterNode.
var aim_bias_rad: float = FighterPilot.AIM_BIAS_RAD
var aim_wobble_rad: float = FighterPilot.AIM_WOBBLE_RAD
var aim_wobble_tau_s: float = FighterPilot.AIM_WOBBLE_TAU_S
var disp_20mm_rad: float = FighterNode.DISP_20MM_RAD
var disp_mg_rad: float = FighterNode.DISP_MG_RAD

var fm: FlightModel
var survival: BomberSurvival
var ap: TestAutopilot
var rng: RandomNumberGenerator = RandomNumberGenerator.new()
## Statystyka.
var rounds_fired: int = 0
var rounds_hit: int = 0
var hits_20mm: int = 0
var passes_done: int = 0
var _co2_warn_s: PackedFloat32Array = PackedFloat32Array([0.0, 0.0, 0.0, 0.0])


func _init(p_seed: int = 1) -> void:
	seed = p_seed
	rng.seed = p_seed
	fm = FlightModel.new(load(TESTBOX) as AircraftData)
	fm.reset_level(6000.0, 72.0, 0.0)
	ap = TestAutopilot.new()
	ap.target_altitude = 6000.0
	ap.target_airspeed = 72.0
	survival = BomberSurvival.new(fm)


## Przeloty aż do zestrzelenia (albo `max_passes`); zwraca liczbę przelotów
## (max_passes + 1, gdy przetrwał wszystkie).
func run() -> int:
	_fly(5.0)
	for i: int in max_passes:
		one_pass()
		passes_done = i + 1
		_fly(gap_s)
		if survival.downed_reason() != "":
			return passes_done
	return max_passes + 1


## Jeden przelot: rodzaj ataku jak FighterPilot._next_attack.
func one_pass() -> void:
	var r: float = rng.randf()
	var side: float = -1.0 if rng.randf() < 0.5 else 1.0
	# Kierunek DO myśliwca w układzie B-17 (przód = -Z), zakres ognia
	# i czas serii (podejście czołowe: duża prędkość zbliżania).
	var u: Vector3
	var r0: float
	var r1: float
	var v_close: float
	if r < 0.5:
		u = Vector3(0.08 * side, 0.12, -1.0)
		r0 = FighterPilot.HEAD_ON_FIRE_RANGE_M
		r1 = 500.0
		v_close = 72.0 + 165.0
	elif r < 0.8:
		u = Vector3(0.14 * side, 0.18, 1.0)
		r0 = FighterPilot.FIRE_RANGE_M
		r1 = 180.0
		v_close = 55.0
	else:
		u = Vector3(side, 0.3, -0.35)
		r0 = FighterPilot.FIRE_RANGE_M
		r1 = 250.0
		v_close = 140.0
	u = u.normalized()
	# Ogień od zasięgu otwarcia, seria do MAX_BURST_S albo do odejścia.
	var t_burst: float = minf((r0 - r1) / v_close, FighterPilot.MAX_BURST_S)
	var start_range: float = r0
	var right: Vector3 = Vector3.UP.cross(u).normalized()
	var up: Vector3 = u.cross(right).normalized()
	var bias: Vector2 = Vector2(rng.randfn(0.0, aim_bias_rad), rng.randfn(0.0, aim_bias_rad))
	var wob: Vector2 = Vector2(rng.randfn(0.0, aim_wobble_rad), rng.randfn(0.0, aim_wobble_rad))
	var step: float = 1.0 / 60.0
	var a: float = exp(-step / aim_wobble_tau_s)
	var k: float = aim_wobble_rad * sqrt(1.0 - a * a)
	var acc: PackedFloat32Array = PackedFloat32Array()
	acc.resize(GUNS.size())
	var t: float = 0.0
	while t < t_burst:
		wob = wob * a + Vector2(rng.randfn(0.0, k), rng.randfn(0.0, k))
		var rng_m: float = start_range - v_close * t
		for gi: int in GUNS.size():
			var g: Array = GUNS[gi]
			acc[gi] += float(g[3]) * step
			while acc[gi] >= 1.0:
				acc[gi] -= 1.0
				_fire_round(u, right, up, rng_m, bias + wob, g, v_close)
		t += step


func _fire_round(u: Vector3, right: Vector3, up: Vector3, rng_m: float, aim_err: Vector2, g: Array, v_close: float) -> void:
	var rt: StringName = g[2]
	var disp: float = disp_20mm_rad if rt == &"mg151_20" else disp_mg_rad
	var err: Vector2 = aim_err + Vector2(rng.randfn(0.0, disp), rng.randfn(0.0, disp))
	# Punkt celowania: środek B-17 (jak FighterPilot.aim_point), lufy
	# równoległe (bez zbieżności), przesunięte o położenie w skrzydle.
	var lateral: Vector3 = right * (float(g[0]) + err.x * rng_m) + up * (float(g[1]) + err.y * rng_m)
	var dir: Vector3 = -u
	var origin: Vector3 = lateral + u * 40.0
	rounds_fired += 1
	var af: AirframeDamage = fm.airframe
	var first: float = -1.0
	for tg: DamageTarget in af.targets:
		var iv: Vector2 = tg.intersect(origin, dir, 80.0, 0.006)
		if iv.x >= 0.0:
			first = iv.x
			break
	if first < 0.0:
		return
	rounds_hit += 1
	var h: HitEvent
	var rtype: RoundBallistics.RoundType
	match rt:
		&"mg151_20":
			h = HitEvent.mg151_he(origin, dir, rng.randi())
			rtype = RoundBallistics.mg151_20()
			hits_20mm += 1
		_:
			h = HitEvent.mg17(origin, dir, rng.randi())
			rtype = RoundBallistics.mg17()
	# Energia z prędkości względnej (jak CombatHits): wylot − opór + zbliżanie.
	var v: float = rtype.muzzle_velocity_ms * 0.8 + v_close
	h.energy_j = 0.5 * rtype.mass_kg * v * v
	af.apply_hit(h)


func _fly(seconds: float) -> void:
	for i: int in int(seconds / DT):
		if BomberSurvival.pilots_able(fm):
			ap.update(fm, DT)
		fm.step(DT)
		survival.step(DT)
		_engineer(DT)


## Mechanik: lampka pożaru gondoli świeci 4 s -> butla CO2 tego silnika.
func _engineer(dt: float) -> void:
	if fm.systems == null:
		return
	for n: int in 4:
		var key: StringName = StringName("fire/co2_%d" % (n + 1))
		var lit: bool = fm.systems.get_value(StringName("fire_warn/%d" % (n + 1))) > 0.5
		_co2_warn_s[n] = _co2_warn_s[n] + dt if lit else 0.0
		fm.systems.controls.set_value(key, 1.0 if _co2_warn_s[n] > 4.0 and _co2_warn_s[n] < 4.5 else 0.0)


## Załoga po walce: [ranni żywi, zabici].
func crew_casualties() -> Vector2i:
	var r: Vector2i = Vector2i.ZERO
	if fm.oxygen == null:
		return r
	for c: CrewOxygen in fm.oxygen.crew:
		if c.dead:
			r.y += 1
		elif c.wound > 0.0:
			r.x += 1
	return r
