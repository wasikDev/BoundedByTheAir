## Pozycja zliczeniowa nawigatora (DR): od ostatniego namiaru dodaje drogę z
## tego, co nawigator wie — kurs z kompasu, TAS z prędkościomierza i
## wysokościomierza, wiatr z planu (prognoza albo zmierzony dryfomierzem).
## Błąd wiatru daje błąd pozycji, rosnący z czasem; namiar (rozpoznany punkt
## na ziemi) ustawia pozycję od nowa. Pozycje na mapie w milach.
class_name DeadReckoning
extends RefCounted

## Co ile sekund zapisywać punkt śladu.
const TRACK_STEP_S: float = 30.0
const TRACK_MAX: int = 1200

var position: Vector2 = Vector2.ZERO
var elapsed_s: float = 0.0
var fix_position: Vector2 = Vector2.ZERO
var fix_time_s: float = 0.0
## Ślad DR (punkty co TRACK_STEP_S) i namiary: Vector3(wschód, północ, czas s).
var track: PackedVector2Array = PackedVector2Array()
var fixes: Array[Vector3] = []
## Ostatnie składowe: droga (kurs drogi [°], GS [mph]).
var track_deg: float = 0.0
var groundspeed_mph: float = 0.0
var _since_mark: float = 0.0


func start(pos: Vector2) -> void:
	position = pos
	elapsed_s = 0.0
	track.clear()
	track.append(pos)
	fixes.clear()
	_set_fix(pos)


## Krok: kurs [°], TAS [mph], wiatr Vector2(z kierunku, mph).
func step(dt: float, heading_deg: float, tas_mph: float, wind: Vector2) -> void:
	var ground: Vector2 = NavMath.dir(heading_deg) * tas_mph + NavMath.dir(wind.x + 180.0) * wind.y
	position += ground * dt / 3600.0
	elapsed_s += dt
	groundspeed_mph = ground.length()
	if groundspeed_mph > 1.0:
		track_deg = NavMath.course_deg(Vector2.ZERO, ground)
	_since_mark += dt
	if _since_mark >= TRACK_STEP_S:
		_since_mark = 0.0
		track.append(position)
		if track.size() > TRACK_MAX:
			track.remove_at(0)


## Namiar: nawigator ustala, gdzie jest samolot (np. nad rozpoznanym miastem).
func fix(pos: Vector2) -> void:
	position = pos
	track.append(pos)
	_set_fix(pos)


func _set_fix(pos: Vector2) -> void:
	fix_position = pos
	fix_time_s = elapsed_s
	fixes.append(Vector3(pos.x, pos.y, elapsed_s))
