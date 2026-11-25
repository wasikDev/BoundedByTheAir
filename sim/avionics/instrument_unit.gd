## Mechanizm jednej tarczy (docs/AIRFRAME.md §2.3): wskazówka z
## bezwładnością, usterki mechaniczne, szybka i czytelność. Dostaje to, co
## „chce” pokazać źródło (Pitot, żyroskop, czujnik), a oddaje to, co
## naprawdę pokazuje wskazówka.
class_name InstrumentUnit
extends SystemElement

enum Feed { NONE, ASI, ALTIMETER, VSI, ATTITUDE, HEADING, TURN, TACH, MAP_LINE, THERMOCOUPLE, ELECTRIC }
enum Glass { INTACT, CRACKED, SHATTERED }

## Rodzaj zasilania z klucza odczytu (HIST-TODO: AN 01-20EF-1, rozdz. przyrządy).
const FEED_BY_KEY: Dictionary = {
	&"ias_mph": Feed.ASI, &"alt_ft": Feed.ALTIMETER, &"vsi_fpm": Feed.VSI,
	&"pitch_deg": Feed.ATTITUDE, &"heading_deg": Feed.HEADING, &"turn_rate": Feed.TURN,
	&"fat_c": Feed.ELECTRIC, &"carb_air_c": Feed.ELECTRIC,
}
const FEED_BY_PREFIX: Dictionary = {
	"rpm": Feed.TACH, "map": Feed.MAP_LINE, "cht": Feed.THERMOCOUPLE, "oil": Feed.ELECTRIC,
}

var inst: InstrumentData
var feed: Feed = Feed.NONE
var glass: Glass = Glass.INTACT
## Olej, sadza, szron na szybce: 0 = czysta, 1 = nic nie widać.
var obscured: float = 0.0
## Ziarno wzoru pęknięć (grafika) i punkt uderzenia na tarczy (-1..1).
var crack_seed: int = 0
var impact_uv: Vector2 = Vector2.ZERO
## Wskazówka zerwana z osi: kąt i prędkość kątowa [rad] (oś tarczy).
var loose: bool = false
var loose_angle: float = 0.0
var loose_w: float = 0.0
## Przewód sygnału (kapilara, przewód elektryczny, przewód ciśnieniowy)
## przerwany: wyjście jak bez zasilania danego typu.
var feed_cut: bool = false
## Wartości pokazywane, po kluczu (ATTITUDE ma dwa: pitch i bank).
var shown: Dictionary = {}
var _rng: RandomNumberGenerator = RandomNumberGenerator.new()


func _init(p_inst: InstrumentData, p_seed: int) -> void:
	inst = p_inst
	id = p_inst.name
	position = p_inst.position
	zone = &"cockpit"
	feed = feed_for(p_inst.reading)
	_rng.seed = p_seed
	crack_seed = p_seed


static func feed_for(key: StringName) -> Feed:
	if FEED_BY_KEY.has(key):
		return FEED_BY_KEY[key]
	var s: String = String(key)
	var slash: int = s.find("/")
	if slash > 0 and FEED_BY_PREFIX.has(s.substr(0, slash)):
		return FEED_BY_PREFIX[s.substr(0, slash)]
	return Feed.NONE


## Obudowa wentylowana do kabiny (szybka pęknięta) — dla przyrządów ciśnieniowych.
func case_vented() -> bool:
	return glass != Glass.INTACT


func is_damaged() -> bool:
	return glass != Glass.INTACT or loose or feed_cut or obscured > 0.0 or not faults.is_empty()


## `target`: co chce pokazać źródło; `g_local`: siła właściwa w układzie
## samolotu [m/s²] (opadanie luźnej wskazówki); `vibration` 0..1.
func filter(dt: float, key: StringName, target: float, tau: float, g_local: Vector3, vibration: float) -> float:
	var v: float = shown.get(key, target)
	if not shown.has(key):
		shown[key] = target
		return target
	if has_fault(SystemFault.Kind.STUCK):
		return v
	if loose and inst.style == InstrumentData.Style.SWEEP:
		v = _step_loose(dt, g_local, vibration)
		shown[key] = v
		return v
	var k: float = fault_value(SystemFault.Kind.DEGRADED, 1.0) if has_fault(SystemFault.Kind.DEGRADED) else 1.0
	var eff_tau: float = tau / clampf(k, 0.05, 1.0)
	# Uszkodzony mechanizm: tarcie (martwa strefa) i błąd skali.
	var t: float = target
	if k < 1.0:
		t = target * (0.85 + 0.15 * k)
		var span: float = absf(inst.max_value - inst.min_value)
		if absf(t - v) < span * 0.03 * (1.0 - k):
			t = v
	if eff_tau > 0.0:
		v += (t - v) * clampf(dt / eff_tau, 0.0, 1.0)
	else:
		v = t
	# Drgania płatowca: drżenie wskazówki (amplituda ułamka skali).
	if vibration > 0.0:
		v += _rng.randfn(0.0, 1.0) * vibration * 0.01 * absf(inst.max_value - inst.min_value) * (1.5 if k < 1.0 else 1.0)
	shown[key] = v
	return v


## Wskazówka luźna na osi: wahadło w polu g_eff + szarpnięcia drgań.
## Zwraca wartość odpowiadającą kątowi (w zakresie tarczy).
func _step_loose(dt: float, g_local: Vector3, vibration: float) -> float:
	# Kierunek „w dół” w płaszczyźnie tarczy (0 = góra, + w prawo).
	var b: Basis = dial_basis(inst.facing)
	var gx: float = g_local.dot(b.x)
	var gy: float = g_local.dot(b.y)
	var g2: float = sqrt(gx * gx + gy * gy)
	var down: float = atan2(gx, gy)  # kąt kierunku siły (0 = góra)
	var a: float = -g2 * 3.0 * sin(loose_angle - down) - 1.5 * loose_w + _rng.randfn(0.0, 1.0) * (vibration * 60.0 + 0.5)
	loose_w += a * dt
	loose_angle = wrapf(loose_angle + loose_w * dt, -PI, PI)
	var deg: float = rad_to_deg(loose_angle)
	var t: float = inverse_lerp(inst.angle_min_deg, inst.angle_max_deg, clampf(deg, minf(inst.angle_min_deg, inst.angle_max_deg), maxf(inst.angle_min_deg, inst.angle_max_deg)))
	return lerpf(inst.min_value, inst.max_value, t)


## Trafienie odłamkiem/pociskiem: energia [J] i losowanie skutków.
## Zwraca energię pochłoniętą przez przyrząd.
func take_hit(energy_j: float, uv: Vector2, rng: RandomNumberGenerator) -> float:
	impact_uv = uv
	crack_seed = rng.randi()
	if energy_j > 30.0 or glass == Glass.CRACKED and energy_j > 5.0:
		glass = Glass.SHATTERED
	elif glass == Glass.INTACT:
		glass = Glass.CRACKED
	var r: float = rng.randf()
	if energy_j > 200.0:
		# Przestrzelony na wylot: mechanizm zniszczony.
		add_fault(SystemFault.make(SystemFault.Kind.STUCK))
		feed_cut = rng.randf() < 0.5
	elif r < 0.35:
		add_fault(SystemFault.make(SystemFault.Kind.STUCK))
	elif r < 0.6 and inst.style == InstrumentData.Style.SWEEP:
		loose = true
		loose_angle = deg_to_rad(lerpf(inst.angle_min_deg, inst.angle_max_deg, 0.5))
	elif r < 0.85:
		add_fault(SystemFault.make(SystemFault.Kind.DEGRADED, rng.randf_range(0.2, 0.7)))
	health = maxf(health - clampf(energy_j / 400.0, 0.1, 1.0), 0.0)
	return minf(energy_j, 60.0)


## Stan dla grafiki (CockpitDamageView).
func visual() -> Dictionary:
	return {"glass": glass, "obscured": obscured, "seed": crack_seed, "uv": impact_uv,
		"stuck": has_fault(SystemFault.Kind.STUCK), "loose": loose}


## Osie tarczy (jak Cockpit.dial_basis): X w prawo, Y w górę tarczy.
static func dial_basis(facing: Vector3) -> Basis:
	var z: Vector3 = facing.normalized()
	var x: Vector3 = Vector3.UP.cross(z).normalized()
	return Basis(x, z.cross(x), z)
