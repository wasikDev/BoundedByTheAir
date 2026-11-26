## Wynik misji (N5): gdzie naprawdę spadły bomby, czy w wyznaczonym czasie,
## prawdziwy ślad lotu (odsłaniany na mapie po powrocie) i paliwo na końcu.
class_name MissionResult
extends RefCounted

## Bomby w celu: punkt trafienia bliżej niż [mi]; „blisko” do NEAR_MI.
const HIT_MI: float = 0.5
const NEAR_MI: float = 1.5
## Powrót: prawdziwa pozycja tak blisko bazy po zrzucie [mi].
const HOME_MI: float = 5.0
const TRACK_STEP_S: float = 30.0
const MPS_TO_MPH: float = 2.236936

var plan: FlightPlan
## Prawdziwy ślad (mapa, mile), punkt co TRACK_STEP_S.
var truth_track: PackedVector2Array = PackedVector2Array()
var bombed: bool = false
var bomb_time_s: float = 0.0
var release_true: Vector2 = Vector2.ZERO
var release_dr: Vector2 = Vector2.ZERO
var impact: Vector2 = Vector2.ZERO
var miss_mi: float = 0.0
var tot_delta_min: float = 0.0
var returned: bool = false
var return_time_s: float = 0.0
var fuel_left_gal: float = 0.0
var _since_mark: float = TRACK_STEP_S


func _init(p_plan: FlightPlan = null) -> void:
	plan = p_plan


## Prawdziwa pozycja co krok; zwraca true, gdy właśnie wrócił nad bazę.
func track(dt: float, true_pos: Vector2, t_s: float, fuel_gal: float) -> bool:
	_since_mark += dt
	if _since_mark >= TRACK_STEP_S:
		_since_mark = 0.0
		truth_track.append(true_pos)
	if bombed and not returned and plan != null and plan.waypoints.size() > 0:
		if true_pos.distance_to(plan.waypoints[-1].position) < HOME_MI:
			returned = true
			return_time_s = t_s
			fuel_left_gal = fuel_gal
			truth_track.append(true_pos)
			return true
	return false


## Odrzut bomby [mi, wektor mapy]: czas spadania z wysokości (z oporem ~8%
## dłużej niż w próżni) razy prędkość względem ziemi, opór skraca o ~8%.
static func bomb_throw_mi(alt_agl_ft: float, ground_mph: Vector2) -> Vector2:
	var t: float = sqrt(2.0 * maxf(alt_agl_ft, 0.0) * 0.3048 / 9.81) * 1.08
	return ground_mph * 0.92 * t / 3600.0


## Pierwsza bomba poszła: zapis punktu zrzutu i trafienia.
func record_release(true_pos: Vector2, dr_pos: Vector2, ground_mph: Vector2, alt_agl_ft: float, t_s: float) -> void:
	if bombed:
		return
	bombed = true
	bomb_time_s = t_s
	release_true = true_pos
	release_dr = dr_pos
	impact = true_pos + bomb_throw_mi(alt_agl_ft, ground_mph)
	var ti: int = plan.target_index() if plan != null else -1
	miss_mi = impact.distance_to(plan.waypoints[ti].position) if ti >= 0 else INF
	tot_delta_min = t_s / 60.0 - plan.mission.target_time_min if plan != null else 0.0


func verdict() -> String:
	if not bombed:
		return ""
	if miss_mi <= HIT_MI:
		return "BOMBY W CELU"
	if miss_mi <= NEAR_MI:
		return "BOMBY BLISKO CELU"
	return "BOMBY CHYBIONE"


## Linie raportu po zrzucie (i po powrocie).
func lines() -> PackedStringArray:
	var out: PackedStringArray = PackedStringArray()
	if not bombed:
		return out
	out.append("%s: %.1f mi od punktu celowania" % [verdict(), miss_mi])
	var w: float = plan.mission.target_window_min
	var d: float = tot_delta_min
	out.append("zrzut %s (wyznaczony %s): %s" % [plan.clock(bomb_time_s / 60.0), plan.clock(plan.mission.target_time_min),
		"w oknie" if absf(d) <= w else "%.0f min %s" % [absf(d), "po czasie" if d > 0.0 else "przed czasem"]])
	out.append("błąd pozycji zliczeniowej przy zrzucie: %.1f mi" % release_dr.distance_to(release_true))
	if returned:
		out.append("powrót nad bazę %s, zostało %.0f gal" % [plan.clock(return_time_s / 60.0), fuel_left_gal])
	return out
