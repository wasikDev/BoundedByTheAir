## Czy uszkodzony bombowiec jest jeszcze w powietrzu jako samolot bojowy,
## czy już zestrzelony (dla testów wytrzymałości i statystyk walki).
## Zestrzelony, gdy zachodzi któreś z:
##   - oderwane skrzydło (końcówka lub więcej), statecznik albo ster wysokości,
##   - stoją co najmniej 3 silniki (zatarte, bez paliwa, uszkodzone),
##   - ster wysokości bez linek i bez klapki trymu (nie da się utrzymać),
##   - pożar skrzydła/gondoli o dużej intensywności przez `WING_FIRE_S`
##     (ogień przepalający dźwigar — A5 — jeszcze nie jest modelowany,
##     a historycznie taki pożar kończył lot),
##   - obaj piloci nieprzytomni albo zabici (nikt nie prowadzi samolotu),
##   - utrata panowania: przechylenie > 80° albo spadek > 1500 m od startu.
class_name BomberSurvival
extends RefCounted

const WING_FIRE_S: float = 45.0
const WING_FIRE_INTENSITY: float = 0.6
const MAX_BANK_DEG: float = 80.0
const MAX_ALT_LOSS_M: float = 1500.0

var fm: FlightModel
var start_alt_m: float
var _fire_s: Dictionary = {}


func _init(p_fm: FlightModel) -> void:
	fm = p_fm
	start_alt_m = fm.state.altitude()


func step(dt: float) -> void:
	if fm.systems == null or fm.systems.fire == null:
		return
	for z: FireZones.Zone in fm.systems.fire.zones:
		if z.interior:
			continue
		if z.intensity >= WING_FIRE_INTENSITY:
			_fire_s[z.id] = float(_fire_s.get(z.id, 0.0)) + dt
		else:
			_fire_s[z.id] = maxf(float(_fire_s.get(z.id, 0.0)) - dt * 0.5, 0.0)


## Przyczyna zestrzelenia ("" — leci dalej).
func downed_reason() -> String:
	for p: AeroPanel in fm.panels:
		if p.detached:
			var n: String = String(p.data.name)
			if n.begins_with("wing") or n.begins_with("htail") or n.begins_with("vtail"):
				return "oderwane: %s" % n
	if not pilots_able(fm):
		return "piloci niezdolni"
	var dead: int = 0
	for e: Powerplant in fm.engines:
		if e.engine_health <= 0.0 or not e.running:
			dead += 1
	if dead >= 3:
		return "stoją %d silniki" % dead
	if fm.airframe != null:
		var el: ControlChannel = fm.airframe.channel(&"elevator")
		if el != null and el.run_pos.cut and el.run_neg.cut:
			var tab: ControlChannel = el.tab
			if tab == null or tab.run_pos.cut or tab.run_neg.cut:
				return "brak steru wysokości"
	for zid: Variant in _fire_s:
		if float(_fire_s[zid]) >= WING_FIRE_S:
			return "pożar: %s" % zid
	var b: Basis = fm.state.basis()
	var bank: float = rad_to_deg(atan2(-b.x.y, b.y.y))
	if absf(bank) > MAX_BANK_DEG:
		return "utrata panowania (przechylenie)"
	if fm.state.altitude() < start_alt_m - MAX_ALT_LOSS_M:
		return "utrata wysokości"
	return ""


## Czy któryś z pilotów jest przytomny (bez modelu załogi: tak).
static func pilots_able(p_fm: FlightModel) -> bool:
	if p_fm.oxygen == null:
		return true
	for st: StringName in [&"pilot", &"copilot"]:
		var c: CrewOxygen = p_fm.oxygen.member(st)
		if c == null or c.conscious:
			return true
	return false
