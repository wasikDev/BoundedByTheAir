## Balistyka zewnętrzna pocisków karabinowych (punkt materialny):
## grawitacja + opór kwadratowy zależny od gęstości powietrza.
##   dv/dt = g - k * (rho / rho0) * |v_rel| * v_rel,   v_rel = v - wiatr
## k = 0.5 * rho0 * Cd * A / m (opór przy gęstości na poziomie morza).
## Czysta symulacja: używa jej pula smugaczy (grafika) i w przyszłości
## trafienia (M4). Pocisk dziedziczy prędkość samolotu.
class_name RoundBallistics
extends RefCounted

const G: float = 9.80665
const RHO0: float = 1.225


## Typ amunicji (dane jednego naboju).
class RoundType:
	extends RefCounted
	var name: StringName
	var muzzle_velocity_ms: float
	var mass_kg: float
	var drag_k: float
	## Jak długo świeci smugacz [s] (po tym pocisk leci dalej niewidoczny).
	var tracer_burn_s: float
	## Co który nabój w taśmie jest smugaczem (1 = każdy).
	var tracer_every: int
	## Szybkostrzelność teoretyczna [strz/min].
	var cyclic_rpm: float

	func _init(p_name: StringName, v0: float, mass: float, cd: float, caliber_m: float,
			burn_s: float, every: int, rpm: float) -> void:
		name = p_name
		muzzle_velocity_ms = v0
		mass_kg = mass
		var area: float = PI * 0.25 * caliber_m * caliber_m
		drag_k = 0.5 * RHO0 * cd * area / mass
		tracer_burn_s = burn_s
		tracer_every = every
		cyclic_rpm = rpm


## .50 Browning AN/M2: M2 ball/M8 API ok. 46 g, 2 900 ft/s (884 m/s) z lufy 36";
## smugacz M1 świeci do ok. 1 700 m (~2.6 s). Szybkostrzelność 750–850/min.
## Cd ~0.25 (naddźwiękowo, średnio na pierwszych 1000 m; ok. G1 BC 0.6). HIST-TODO: TM 9-1990.
static func cal50() -> RoundType:
	return RoundType.new(&"cal50", 884.0, 0.0459, 0.25, 0.0127, 2.6, 5, 800.0)


## .30 Browning AN/M2 (radio B-17F): 9.7 g, 2 700 ft/s (823 m/s),
## smugacz M1 ok. 900 m (~1.5 s), ~1 200 strz/min.
static func cal30() -> RoundType:
	return RoundType.new(&"cal30", 823.0, 0.0097, 0.30, 0.00782, 1.5, 5, 1200.0)


## 20 mm MG 151/20 (Fw 190, Bf 109): pocisk minowy ~92 g, ~800 m/s, ok. 700/min.
static func mg151_20() -> RoundType:
	return RoundType.new(&"mg151_20", 800.0, 0.092, 0.35, 0.020, 2.0, 3, 700.0)


## 13 mm MG 131 (Bf 109 G-6, nad silnikiem): pocisk ~34 g, ~750 m/s,
## ok. 900 strz/min (synchronizowany przez śmigło: mniej, HIST-TODO).
static func mg131() -> RoundType:
	return RoundType.new(&"mg131", 750.0, 0.034, 0.30, 0.013, 1.8, 3, 900.0)


## 7,92 mm MG 17 (Fw 190 A-6, nad silnikiem): pocisk ok. 11,5 g, ~760 m/s,
## ok. 1 100 strz/min (synchronizowany, HIST-TODO).
static func mg17() -> RoundType:
	return RoundType.new(&"mg17", 760.0, 0.0115, 0.30, 0.0079, 1.5, 3, 1100.0)


## Jeden krok całkowania prędkości (Euler półniejawny: potem p += v * dt).
static func step_velocity(v: Vector3, wind: Vector3, rho: float, k: float, dt: float) -> Vector3:
	var rel: Vector3 = v - wind
	var a: Vector3 = Vector3(0.0, -G, 0.0) - rel * (rel.length() * k * rho / RHO0)
	return v + a * dt


## Prędkość wylotowa w świecie: lufa w kierunku `dir`, plus samolot.
static func launch_velocity(t: RoundType, dir: Vector3, carrier_velocity: Vector3) -> Vector3:
	return dir.normalized() * t.muzzle_velocity_ms + carrier_velocity


## Symulacja lotu bez wiatru do czasu `t_end` (testy, tabele): zwraca
## [pozycja, prędkość] względem punktu wylotu.
static func fly(t: RoundType, v0: Vector3, rho: float, t_end: float, dt: float = 1.0 / 240.0) -> Array:
	var p: Vector3 = Vector3.ZERO
	var v: Vector3 = v0
	var time: float = 0.0
	while time < t_end:
		var h: float = minf(dt, t_end - time)
		v = step_velocity(v, Vector3.ZERO, rho, t.drag_k, h)
		p += v * h
		time += h
	return [p, v]
