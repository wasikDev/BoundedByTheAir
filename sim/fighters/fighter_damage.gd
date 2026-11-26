## Uszkodzenia myśliwca: strefy trafień (DamageTarget) w układzie samolotu
## i ich skutki. Pocisk przechodzi przez strefy wzdłuż toru i traci energię
## (pancerz za pilotem zatrzymuje pociski z tyłu).
##
## Skutki (zdarzenia w `events` / sygnale `damage_event`):
##   silnik      — spadek mocy, dym; przy dużej energii pożar silnika,
##   chłodnice   — wyciek glikolu (biała smuga), przegrzanie, zatarcie po ~40–90 s,
##   chłodnica oleju — dym olejowy, zatarcie,
##   zbiornik    — wyciek paliwa, zapalające: pożar → wybuch po kilku–kilkunastu s,
##   pilot       — ranny (ucieka) albo zabity (samolot bez kontroli),
##   skrzydła / usterzenie — wytrzymałość; po zniszczeniu korkociąg.
## Deterministyczne: rng z ziarnem od wywołującego.
class_name FighterDamage
extends RefCounted

signal damage_event(event: Dictionary)

enum Fate { OK, DAMAGED, DOOMED, EXPLODED }

var targets: Array[DamageTarget] = []
## Wytrzymałość stref [J] (pozostała).
var hp: Dictionary = {}
var fate: Fate = Fate.OK
var engine_power: float = 1.0
var coolant_leak: float = 0.0
var oil_leak: float = 0.0
var fuel_leak: float = 0.0
var engine_fire: bool = false
var fuel_fire: bool = false
var pilot_wounded: bool = false
var pilot_dead: bool = false
var wing_lost: int = 0  # -1 lewe, +1 prawe
var tail_lost: bool = false
## Temperatura silnika 0..1 (1 = zatarcie), od wycieku glikolu/oleju.
var engine_heat: float = 0.0
var engine_seized: bool = false
var hits_taken: int = 0
## Czas do wybuchu zbiornika w pożarze [s].
var _fuel_fire_t: float = -1.0
var events: Array[Dictionary] = []


func _init() -> void:
	_build()


## Strefy w układzie modelu lotu Bf 109 (Bf109Model: CG w (0,0,0),
## -Z do przodu, oś kadłuba pozioma, więc strefy bez obrotu).
func _build() -> void:
	_box(&"engine", Vector3(0.0, 0.24, -1.47), Vector3(0.33, 0.4, 0.9), 9000.0)
	_sphere(&"oil_cooler", Vector3(0.0, -0.31, -1.67), 0.22, 600.0)
	_box(&"radiator_l", Vector3(-1.45, -0.19, 0.54), Vector3(0.32, 0.09, 0.32), 900.0)
	_box(&"radiator_r", Vector3(1.45, -0.19, 0.54), Vector3(0.32, 0.09, 0.32), 900.0)
	_box(&"armor", Vector3(0.0, 0.69, 1.52), Vector3(0.3, 0.33, 0.006), 999999.0, DamageTarget.Kind.ARMOR)
	_sphere(&"pilot", Vector3(0.0, 0.6, 1.1), 0.32, 2500.0)
	_box(&"fuel_tank", Vector3(0.0, 0.1, 1.66), Vector3(0.36, 0.3, 0.36), 3500.0)
	_box(&"wing_l", Vector3(-2.7, 0.01, 0.6), Vector3(2.2, 0.12, 0.95), 45000.0)
	_box(&"wing_r", Vector3(2.7, 0.01, 0.6), Vector3(2.2, 0.12, 0.95), 45000.0)
	_box(&"fuselage", Vector3(0.0, 0.22, 3.1), Vector3(0.38, 0.4, 1.3), 40000.0)
	_box(&"tail", Vector3(0.0, 0.59, 4.6), Vector3(1.5, 0.65, 0.6), 22000.0)


func _box(id: StringName, c: Vector3, half: Vector3, hp_j: float, kind: DamageTarget.Kind = DamageTarget.Kind.STRUCTURE) -> void:
	targets.append(DamageTarget.box(id, c, Basis.IDENTITY, half, kind, 300.0, null, id))
	hp[id] = hp_j


func _sphere(id: StringName, c: Vector3, r: float, hp_j: float) -> void:
	targets.append(DamageTarget.sphere(id, c, r, DamageTarget.Kind.SYSTEM, 300.0, null, id))
	hp[id] = hp_j


## Promień kuli obejmującej wszystkie strefy (szybkie odrzucanie toru).
func bounding_radius() -> float:
	return 5.6


## Pierwsze wejście toru w samolot w odległości ≤ max_t (lub -1).
func first_contact(o: Vector3, dir: Vector3, max_t: float, extra_r: float = 0.0) -> float:
	var best: float = -1.0
	for t: DamageTarget in targets:
		var iv: Vector2 = t.intersect(o, dir, max_t, extra_r)
		if iv.x >= 0.0 and (best < 0.0 or iv.x < best):
			best = iv.x
	return best


## Trafienie pociskiem: `o`, `dir` w układzie samolotu, energia [J],
## `he_kg` > 0 = pocisk odłamkowo-burzący (wybuch na pierwszej przeszkodzie),
## `incendiary` = zapalający. Zwraca trafione strefy w kolejności toru.
func apply_round(o: Vector3, dir: Vector3, energy_j: float, caliber_m: float, he_kg: float, incendiary: bool, rng: RandomNumberGenerator) -> PackedStringArray:
	var hits: Array = []
	for t: DamageTarget in targets:
		var iv: Vector2 = t.intersect(o, dir, 20.0, caliber_m * 0.5)
		if iv.x >= 0.0:
			hits.append([iv.x, iv.y, t])
	hits.sort_custom(func(a: Array, b: Array) -> bool: return float(a[0]) < float(b[0]))
	var touched: PackedStringArray = PackedStringArray()
	var e: float = energy_j
	for h: Array in hits:
		if e <= 50.0:
			break
		var t: DamageTarget = h[2]
		var p: Vector3 = o + dir * float(h[0])
		touched.append(String(t.id))
		if he_kg > 0.0:
			# Pocisk minowy: wybuch w pierwszej strefie, podmuch na sąsiednie.
			var blast: float = 9000.0 * pow(he_kg / 0.0186, 0.66)
			_hit(t.id, p, blast, true, rng)
			for t2: DamageTarget in targets:
				if t2 != t and t2.center.distance_to(p) - t2.radius < 0.8:
					_hit(t2.id, p, blast * 0.35, true, rng)
			break
		if t.kind == DamageTarget.Kind.ARMOR:
			# Pancerz 8 mm: .50 z bliska przebija (HIST-TODO), dalej nie.
			if e < 12000.0:
				_event({"type": "armor_stop", "pos": p})
				return touched
			e *= 0.4
			continue
		var path_m: float = maxf(float(h[1]) - float(h[0]), 0.0)
		var absorbed: float = minf(e, 300.0 + path_m * t.hardness_j_per_m + e * 0.25)
		_hit(t.id, p, absorbed, incendiary, rng)
		e -= absorbed
	hits_taken += 1 if not touched.is_empty() else 0
	return touched


func _hit(id: StringName, p: Vector3, e: float, incendiary: bool, rng: RandomNumberGenerator) -> void:
	hp[id] = float(hp[id]) - e
	var dead: bool = float(hp[id]) <= 0.0
	_event({"type": "hit", "zone": id, "pos": p, "energy": e})
	match id:
		&"engine":
			engine_power = maxf(0.0, engine_power - e / 30000.0)
			oil_leak = minf(1.0, oil_leak + e / 15000.0)
			if (incendiary and rng.randf() < 0.12) or dead and rng.randf() < 0.5:
				_set_engine_fire()
			if dead:
				engine_power = 0.0
		&"oil_cooler":
			oil_leak = minf(1.0, oil_leak + 0.4 + e / 3000.0)
		&"radiator_l", &"radiator_r":
			coolant_leak = minf(1.0, coolant_leak + 0.35 + e / 3000.0)
		&"fuel_tank":
			fuel_leak = minf(1.0, fuel_leak + 0.3 + e / 5000.0)
			if incendiary and rng.randf() < 0.35 or dead and rng.randf() < 0.6:
				_set_fuel_fire(rng)
		&"pilot":
			if e > 900.0 and rng.randf() < clampf(e / 6000.0, 0.15, 0.8):
				_kill_pilot()
			elif not pilot_wounded:
				pilot_wounded = true
				_event({"type": "pilot_wounded"})
		&"wing_l", &"wing_r":
			if dead and wing_lost == 0:
				wing_lost = -1 if id == &"wing_l" else 1
				_event({"type": "wing_lost", "side": wing_lost, "pos": p})
				_doom()
		&"tail":
			if dead and not tail_lost:
				tail_lost = true
				_event({"type": "tail_lost", "pos": p})
				_doom()
		&"fuselage":
			if dead:
				_event({"type": "fuselage_broken", "pos": p})
				_doom()
	if fate == Fate.OK and (oil_leak > 0.0 or coolant_leak > 0.0 or engine_power < 0.7 or fuel_leak > 0.0 or pilot_wounded):
		fate = Fate.DAMAGED


func _set_engine_fire() -> void:
	if not engine_fire:
		engine_fire = true
		_event({"type": "engine_fire"})


func _set_fuel_fire(rng: RandomNumberGenerator) -> void:
	if not fuel_fire:
		fuel_fire = true
		_fuel_fire_t = rng.randf_range(4.0, 14.0)
		_event({"type": "fuel_fire"})
		_doom()


func _kill_pilot() -> void:
	if not pilot_dead:
		pilot_dead = true
		_event({"type": "pilot_killed"})
		_doom()


func _doom() -> void:
	if fate != Fate.EXPLODED:
		fate = Fate.DOOMED


## Przebieg uszkodzeń w czasie (przegrzanie, pożar zbiornika).
func step(dt: float) -> void:
	if fate == Fate.EXPLODED:
		return
	var heat_rate: float = coolant_leak * 0.02 + oil_leak * 0.012
	if engine_fire:
		heat_rate += 0.05
	engine_heat = minf(1.0, engine_heat + heat_rate * dt)
	if engine_heat >= 1.0 and not engine_seized:
		engine_seized = true
		engine_power = 0.0
		_event({"type": "engine_seized"})
	elif engine_heat > 0.6:
		engine_power = minf(engine_power, 1.6 - engine_heat * 1.5)
	if fuel_fire and _fuel_fire_t > 0.0:
		_fuel_fire_t -= dt
		if _fuel_fire_t <= 0.0:
			fate = Fate.EXPLODED
			_event({"type": "exploded"})


func take_events() -> Array[Dictionary]:
	var out: Array[Dictionary] = events
	events = []
	return out


func _event(e: Dictionary) -> void:
	events.append(e)
	damage_event.emit(e)
