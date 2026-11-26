## Plan lotu nawigatora: kopia trasy z odprawy, którą nawigator zmienia
## na mapie (przesuwa i dodaje punkty zwrotne, ustawia wysokości), oraz
## rachunek odcinków jak w dzienniku nawigatora: kurs geograficzny,
## poprawka na wiatr, kurs do utrzymania, prędkość względem ziemi, czas,
## paliwo i to, co zostaje w zbiornikach po każdym odcinku.
## Ślady na przyszłe etapy (docs/NAVIGATION.md): active_leg (prowadzenie,
## kurs dla pilota i autopilota). Wiatr: prognoza albo measured_winds (dryfomierz).
class_name FlightPlan
extends RefCounted

signal changed

enum Verdict { OK, TIGHT, SHORT }

const MIN_ALT_FT: float = 5000.0
const MAX_ALT_FT: float = 30000.0
const ALT_STEP_FT: float = 1000.0
const MAX_WAYPOINTS: int = 20


## Odcinek dziennika (od punktu i do i+1).
class Leg:
	var from: int
	var to: int
	var course: float
	var distance_mi: float
	var alt_ft: float
	var tas_mph: float
	var wind_from: float
	var wind_mph: float
	var wca: float
	var heading: float
	var gs_mph: float
	## Czas odcinka z krążeniem nad punktem docelowym [min].
	var minutes: float
	var hold_min: float
	var climb_min: float
	var fuel_gal: float
	## Od startu: czas [min] i paliwo pozostałe [gal] nad punktem docelowym.
	var eta_min: float
	var fuel_left_gal: float
	## Mile odcinka w strefach flaku (ważone siłą ognia).
	var flak_mi: float
	var notes: PackedStringArray = PackedStringArray()


var mission: MissionData
var waypoints: Array[WaypointData] = []
var legs: Array[Leg] = []
## Paliwo na pokładzie przed startem [gal] (z instalacji samolotu).
var fuel_on_board_gal: float = 1700.0
var total_min: float = 0.0
var total_fuel_gal: float = 0.0
var landing_fuel_gal: float = 0.0
var flak_mi: float = 0.0
var verdict: Verdict = Verdict.OK
## Prowadzenie po trasie (etap 4): indeks odcinka, którym lecimy.
var active_leg: int = 0
## Wiatry zmierzone w locie (dryfomierz): Vector3(wysokość ft, z kierunku, mph).
## Na odcinkach w pobliżu tej wysokości zastępują prognozę.
var measured_winds: Array[Vector3] = []
## Do jakiej odległości w pionie [ft] pomiar zastępuje prognozę.
const MEASURED_RANGE_FT: float = 3000.0


func _init(p_mission: MissionData = null) -> void:
	if p_mission != null:
		load_mission(p_mission)


func load_mission(m: MissionData) -> void:
	mission = m
	waypoints.clear()
	for w: WaypointData in m.waypoints:
		waypoints.append(w.copy())
	recompute()


# --- edycja -------------------------------------------------------------------

func can_move(i: int) -> bool:
	return i >= 0 and i < waypoints.size() and not waypoints[i].fixed


func can_remove(i: int) -> bool:
	return can_move(i) and waypoints[i].kind == WaypointData.Kind.ROUTE


func move(i: int, pos: Vector2) -> bool:
	if not can_move(i):
		return false
	waypoints[i].position = pos.clamp(mission.map_min, mission.map_max)
	recompute()
	return true


## Nowy punkt zwrotny na odcinku `leg` (między punktami leg i leg+1).
func insert(leg: int, pos: Vector2) -> int:
	if leg < 0 or leg >= waypoints.size() - 1 or waypoints.size() >= MAX_WAYPOINTS:
		return -1
	var a: WaypointData = waypoints[leg]
	var b: WaypointData = waypoints[leg + 1]
	# Odcinek bombowy (IP -> cel) jest z odprawy: bez zwrotów.
	if a.kind == WaypointData.Kind.IP:
		return -1
	var alt: float = clampf(maxf(a.altitude_ft, b.altitude_ft), MIN_ALT_FT, MAX_ALT_FT)
	var w: WaypointData = WaypointData.make(_new_id(), WaypointData.Kind.ROUTE, "", pos.clamp(mission.map_min, mission.map_max), alt, false)
	waypoints.insert(leg + 1, w)
	recompute()
	return leg + 1


func remove(i: int) -> bool:
	if not can_remove(i):
		return false
	waypoints.remove_at(i)
	recompute()
	return true


func change_altitude(i: int, steps: int) -> bool:
	if not can_move(i):
		return false
	var w: WaypointData = waypoints[i]
	w.altitude_ft = clampf(snappedf(w.altitude_ft, ALT_STEP_FT) + steps * ALT_STEP_FT, MIN_ALT_FT, MAX_ALT_FT)
	recompute()
	return true


## Krążenie nad zbiórką [min] (kółko na punkcie zbiórki): nim się
## ustawia czas nad celem.
const HOLD_STEP_MIN: float = 5.0
const MIN_HOLD_MIN: float = 15.0
const MAX_HOLD_MIN: float = 90.0


func change_hold(i: int, steps: int) -> bool:
	if i < 0 or i >= waypoints.size() or waypoints[i].kind != WaypointData.Kind.ASSEMBLY:
		return false
	var w: WaypointData = waypoints[i]
	w.hold_min = clampf(w.hold_min + steps * HOLD_STEP_MIN, MIN_HOLD_MIN, MAX_HOLD_MIN)
	recompute()
	return true


func target_index() -> int:
	for i: int in waypoints.size():
		if waypoints[i].kind == WaypointData.Kind.TARGET:
			return i
	return -1


## Planowany czas nad celem [min od startu] (ETA odcinka kończącego się na celu).
func target_eta_min() -> float:
	var t: int = target_index()
	return legs[t - 1].eta_min if t > 0 and t - 1 < legs.size() else NAN


## Plan minus wyznaczony czas nad celem [min]; + = spóźnienie.
func tot_delta_min() -> float:
	return target_eta_min() - mission.target_time_min


func tot_text() -> String:
	var d: float = tot_delta_min()
	if is_nan(d):
		return ""
	var s: String = "Nad celem: wyznaczony %s, plan %s" % [clock(mission.target_time_min), clock(target_eta_min())]
	if absf(d) <= mission.target_window_min:
		return s + " (w oknie)"
	return s + " (%.0f min %s)" % [absf(d), "za późno" if d > 0.0 else "za wcześnie"]


func set_fuel_on_board(gal: float) -> void:
	if absf(gal - fuel_on_board_gal) < 0.5:
		return
	fuel_on_board_gal = gal
	recompute()


## Nazwa punktu na mapie i w dzienniku.
func label(i: int) -> String:
	var w: WaypointData = waypoints[i]
	if w.title != "":
		return w.title
	var n: int = 0
	for k: int in i + 1:
		if waypoints[k].kind == WaypointData.Kind.ROUTE:
			n += 1
	return "Zwrot %d" % n


func _new_id() -> StringName:
	var k: int = waypoints.size()
	while true:
		var id: StringName = StringName("wp_%d" % k)
		var used: bool = false
		for w: WaypointData in waypoints:
			if w.id == id:
				used = true
		if not used:
			return id
		k += 1
	return &""


# --- rachunek -----------------------------------------------------------------

func wind_at(alt_ft: float) -> Vector2:
	var best: float = MEASURED_RANGE_FT
	var out: Vector2 = mission.wind_at(alt_ft)
	for m: Vector3 in measured_winds:
		var d: float = absf(m.x - alt_ft)
		if d <= best:
			best = d
			out = Vector2(m.y, m.z)
	return out


## Wpis wiatru zmierzonego: zastępuje wcześniejszy pomiar z bliskiej wysokości.
func add_measured_wind(alt_ft: float, wind_from: float, mph: float) -> void:
	for i: int in range(measured_winds.size() - 1, -1, -1):
		if absf(measured_winds[i].x - alt_ft) < 1000.0:
			measured_winds.remove_at(i)
	measured_winds.append(Vector3(alt_ft, fposmod(wind_from, 360.0), mph))
	recompute()


func is_measured(alt_ft: float) -> bool:
	for m: Vector3 in measured_winds:
		if absf(m.x - alt_ft) <= MEASURED_RANGE_FT:
			return true
	return false


func recompute() -> void:
	legs.clear()
	var fc: FuelChart = mission.chart()
	var ias: float = mission.cruise_ias_mph
	var t: float = 0.0
	var fuel: float = fuel_on_board_gal - fc.start_taxi_gal
	flak_mi = 0.0
	for i: int in waypoints.size() - 1:
		var a: WaypointData = waypoints[i]
		var b: WaypointData = waypoints[i + 1]
		var l: Leg = Leg.new()
		l.from = i
		l.to = i + 1
		l.course = NavMath.course_deg(a.position, b.position)
		l.distance_mi = a.position.distance_to(b.position)
		l.alt_ft = b.altitude_ft
		var h0: float = a.altitude_ft
		var h1: float = b.altitude_ft
		# Wiatr i TAS na wysokości przelotu odcinka (przy zmianie wysokości:
		# średnia, bo samolot przez większość odcinka zmienia wysokość).
		var h_mid: float = h1 if absf(h1 - h0) < 1.0 else 0.5 * (h0 + h1)
		var leg_ias: float = fc.climb_ias_mph if h1 > h0 + 1.0 else ias
		l.tas_mph = NavMath.tas_mph(leg_ias, h_mid)
		var wind: Vector2 = wind_at(h_mid)
		l.wind_from = wind.x
		l.wind_mph = wind.y
		var tri: Dictionary = NavMath.wind_triangle(l.course, l.tas_mph, wind.x, wind.y)
		l.wca = tri["wca"]
		l.heading = tri["heading"]
		l.gs_mph = tri["gs"]
		var fly_min: float = 60.0 * l.distance_mi / maxf(l.gs_mph, 30.0)
		if l.gs_mph < 30.0:
			l.notes.append("wiatr silniejszy od samolotu")
		var gal: float = 0.0
		if h1 > h0 + 1.0:
			# Wznoszenie: jeśli nie zdąży na odcinku, reszta w krążeniu nad punktem.
			l.climb_min = fc.climb_minutes(h0, h1)
			var climb_on_leg: float = minf(l.climb_min, fly_min)
			gal += climb_on_leg / 60.0 * fc.climb_gph
			gal += (fly_min - climb_on_leg) / 60.0 * fc.cruise_gph_at(h1, ias)
			# Reszta wznoszenia w krążeniu nad punktem (wlicza się w krążenie z odprawy).
			var extra: float = l.climb_min - climb_on_leg
			l.hold_min = maxf(b.hold_min, extra)
			if extra > b.hold_min + 0.5:
				l.notes.append("wznoszenie w krążeniu %.0f min" % (extra - b.hold_min))
			gal += extra / 60.0 * fc.climb_gph
			gal += (l.hold_min - extra) / 60.0 * fc.cruise_gph_at(h1, ias)
		elif h1 < h0 - 1.0:
			var desc_min: float = minf((h0 - h1) / fc.descent_fpm, fly_min)
			gal += desc_min / 60.0 * fc.descent_gph
			gal += (fly_min - desc_min) / 60.0 * fc.cruise_gph_at(h_mid, ias)
			l.hold_min = b.hold_min
			gal += l.hold_min / 60.0 * fc.cruise_gph_at(h1, ias)
		else:
			gal += fly_min / 60.0 * fc.cruise_gph_at(h1, ias)
			l.hold_min = b.hold_min
			gal += l.hold_min / 60.0 * fc.cruise_gph_at(h1, ias)
		l.minutes = fly_min + l.hold_min
		l.fuel_gal = gal
		t += l.minutes
		fuel -= gal
		l.eta_min = t
		l.fuel_left_gal = fuel
		for f: MapFeatureData in mission.features:
			if f.kind == MapFeatureData.Kind.FLAK:
				l.flak_mi += NavMath.segment_in_circle(a.position, b.position, f.position, f.radius_mi) * f.strength
		flak_mi += l.flak_mi
		legs.append(l)
	total_min = t
	total_fuel_gal = fuel_on_board_gal - fuel
	landing_fuel_gal = fuel
	if landing_fuel_gal < mission.reserve_gal:
		verdict = Verdict.SHORT
	elif landing_fuel_gal < mission.reserve_gal + 100.0:
		verdict = Verdict.TIGHT
	else:
		verdict = Verdict.OK
	changed.emit()


# --- prowadzenie (z pozycji zliczeniowej) ----------------------------------------

## Odległość od punktu docelowego, przy której odcinek uznaje się za przeleciany.
const ARRIVE_MI: float = 3.0


## Przesuwa aktywny odcinek, gdy pozycja doszła do jego końca (albo go minęła).
func update_progress(pos: Vector2) -> void:
	while active_leg < waypoints.size() - 2:
		var a: Vector2 = waypoints[active_leg].position
		var b: Vector2 = waypoints[active_leg + 1].position
		var d: Vector2 = b - a
		var past: bool = d.length_squared() > 1e-6 and (pos - a).dot(d) / d.length_squared() > 1.0
		if pos.distance_to(b) < ARRIVE_MI or past:
			active_leg += 1
		else:
			break


## Wskazówki na aktywny odcinek z pozycji `pos`: odejście od trasy [mi, + w
## prawo], odległość i czas do punktu, kurs drogi i kurs do utrzymania (z wiatrem).
func guidance(pos: Vector2, alt_ft: float, ias_mph: float) -> Dictionary:
	var i: int = clampi(active_leg, 0, maxi(waypoints.size() - 2, 0))
	var a: Vector2 = waypoints[i].position
	var b: Vector2 = waypoints[i + 1].position
	var d: Vector2 = (b - a).normalized() if a.distance_to(b) > 1e-6 else Vector2.UP
	var rel: Vector2 = pos - a
	var course: float = NavMath.course_deg(pos, b)
	var tas: float = NavMath.tas_mph(maxf(ias_mph, 80.0), alt_ft)
	var w: Vector2 = wind_at(alt_ft)
	var tri: Dictionary = NavMath.wind_triangle(course, tas, w.x, w.y)
	var dist: float = pos.distance_to(b)
	return {"leg": i, "from": i, "to": i + 1, "xtk_mi": d.y * rel.x - d.x * rel.y, "dist_mi": dist,
			"course": course, "heading": tri["heading"], "gs": tri["gs"],
			"ete_min": 60.0 * dist / maxf(tri["gs"], 30.0)}


## Godzina zegarowa po `minutes` od startu, "hh:mm".
func clock(minutes: float) -> String:
	var m: int = roundi(mission.takeoff_h * 60.0 + minutes)
	return "%02d:%02d" % [(m / 60) % 24, m % 60]


func verdict_text() -> String:
	match verdict:
		Verdict.SHORT:
			return "ZA MAŁO PALIWA: brakuje %.0f gal do rezerwy" % (mission.reserve_gal - landing_fuel_gal)
		Verdict.TIGHT:
			return "PALIWO NA STYK: %.0f gal ponad rezerwę" % (landing_fuel_gal - mission.reserve_gal)
	return "PALIWO OK: %.0f gal ponad rezerwę" % (landing_fuel_gal - mission.reserve_gal)
