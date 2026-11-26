## Mechanik pokładowy AI (S8): pilnuje przyrządów i wykonuje procedury
## z SystemsData.procedures (checklisty) tymi samymi przełącznikami, co
## gracz (SystemControls), w tempie człowieka: każdy krok ma swój czas.
## Bez losowania (host i klienci liczą to samo).
##
## Co obserwuje (docs/systems/MECHANIK.md):
## - lampki pożaru gondoli -> "engine_fire" (najwyższy priorytet),
## - wysokość -> pompy paliwa (boostery) powyżej 10 000 ft, wyłącza poniżej 9 000,
## - prądnice: pracujący silnik, a prądnica nie ładuje -> "generator_reset",
## - co kilka minut obchód wskaźnika paliwa ("fuel_scan") i przelew
##   z najpełniejszego do najuboższego zbiornika ("fuel_transfer"),
## - powyżej 10 000 ft co 10 min kontrola tlenu przez interkom.
## Meldunki idą jako zdarzenia `crew_report` (interkom, napisy).
## Nieprzytomny (tlen) albo martwy mechanik nic nie robi.
class_name FlightEngineer
extends RefCounted

const RATE_HZ: float = 4.0
const FT: float = 0.3048
const BOOSTERS_ON_FT: float = 10000.0
const BOOSTERS_OFF_FT: float = 9000.0
const OXY_CHECK_FT: float = 10000.0
const OXY_CHECK_S: float = 600.0
const FUEL_SCAN_S: float = 300.0
## Przelew, gdy zbiorniki różnią się o tyle [gal]; koniec przy połowie.
const XFER_START_GAL: float = 80.0
const XFER_STOP_GAL: float = 30.0
## Prądnica nie ładuje: prąd < GEN_MIN_A przez GEN_FAIL_S przy obrotach > GEN_RPM.
const GEN_MIN_A: float = 1.0
const GEN_FAIL_S: float = 10.0
const GEN_RPM: float = 1500.0
## Nieprzytomny członek załogi w meldunku z kontroli tlenu: SpO2 poniżej.
const OXY_REPORT_SPO2: float = 0.8
const PRIORITY: Dictionary = {&"engine_fire": 10, &"generator_reset": 5, &"boosters_on": 4,
	&"boosters_off": 3, &"fuel_transfer": 2, &"fuel_transfer_stop": 2, &"fuel_scan": 1, &"oxygen_check": 1}

## Wyłączony, gdy mechanika gra człowiek.
var enabled: bool = false
## Czy mechanik sam rusza dźwigniami silników (gaz, chorągiewka, mieszanka,
## zapłon). Gdy za sterami siedzi człowiek: false, wtedy mechanik melduje
## pilotowi, co ma zrobić ("Pilot: ...").
var hands_on_engine_controls: bool = true
var fm: FlightModel
var systems: AircraftSystems
## Bieżąca procedura: nazwa, kroki, podstawienia, numer kroku, czas kroku.
var current: StringName = &""
var _steps: Array = []
var _subs: Dictionary = {}
var _index: int = 0
var _step_left: float = 0.0
var _press_key: StringName = &""
var _accum: float = 0.0
var _time: float = 0.0
## Odczyty z obchodu (tank_1..4 [gal]) i stan obserwacji.
var memo: Dictionary = {}
var fire_handled: PackedByteArray = PackedByteArray([0, 0, 0, 0])
var gen_low_s: PackedFloat32Array = PackedFloat32Array([0.0, 0.0, 0.0, 0.0])
var gen_tried: PackedByteArray = PackedByteArray([0, 0, 0, 0])
var boosters_on: bool = false
var transfer: Vector2i = Vector2i.ZERO
var _next_scan: float = 60.0
var _next_oxy: float = 120.0
## Historia wykonanych procedur (dla testów i dziennika).
var history: Array[String] = []


func _init(p_fm: FlightModel) -> void:
	fm = p_fm
	systems = fm.systems


func procedures() -> Dictionary:
	return systems.data.procedures


func step(dt: float) -> void:
	if not enabled or systems == null:
		return
	_accum += dt
	if _accum + 1e-9 < 1.0 / RATE_HZ:
		return
	var sdt: float = _accum
	_accum = 0.0
	_time += sdt
	var me: CrewOxygen = fm.oxygen.member(&"engineer") if fm.oxygen != null else null
	if me != null and not me.conscious:
		return
	_watch(sdt)
	_run(sdt)


## Uruchamia procedurę, jeśli ważniejsza niż bieżąca (bieżąca przepada).
func start(name: StringName, subs: Dictionary = {}) -> bool:
	if not procedures().has(String(name)):
		return false
	if current != &"" and int(PRIORITY.get(name, 0)) <= int(PRIORITY.get(current, 0)):
		return false
	_release_press()
	current = name
	_steps = procedures()[String(name)]
	_subs = subs
	_index = 0
	_step_left = _step_time(0)
	history.append(_fmt(String(name) + " {n}{a}{b}"))
	return true


func busy() -> bool:
	return current != &""


func _watch(sdt: float) -> void:
	var v: Dictionary = systems.values
	var sc: SystemControls = systems.controls
	# Pożar gondoli: lampka zapalona i jeszcze nie obsłużona.
	for i: int in 4:
		var warn: bool = float(v.get(StringName("fire_warn/%d" % (i + 1)), 0.0)) >= 0.5
		if warn and fire_handled[i] == 0:
			if start(&"engine_fire", {"n": str(i + 1)}):
				fire_handled[i] = 1
				return
	if busy():
		return
	var alt_ft: float = fm.state.altitude() / FT
	if not boosters_on and alt_ft > BOOSTERS_ON_FT:
		boosters_on = true
		start(&"boosters_on")
		return
	if boosters_on and alt_ft < BOOSTERS_OFF_FT:
		boosters_on = false
		start(&"boosters_off")
		return
	# Prądnice.
	for i: int in mini(4, fm.engines.size()):
		var e: Powerplant = fm.engines[i]
		var amps: float = float(v.get(StringName("amps/gen_%d" % (i + 1)), 0.0))
		var gen_on: bool = sc.is_on(StringName("elec/gen_%d" % (i + 1)), true)
		if gen_on and e.running and e.rpm > GEN_RPM and amps < GEN_MIN_A:
			gen_low_s[i] += sdt
		else:
			gen_low_s[i] = 0.0
		if gen_low_s[i] > GEN_FAIL_S and gen_tried[i] == 0:
			gen_tried[i] = 1
			start(&"generator_reset", {"n": str(i + 1)})
			return
	# Przelew: koniec, gdy wyrównane (szacunek z ostatniego obchodu + przepływ).
	if transfer != Vector2i.ZERO:
		if _time >= _next_scan:
			_next_scan = _time + 30.0
			start(&"fuel_scan")
			return
		var qa: float = float(memo.get("tank_%d" % transfer.x, 0.0))
		var qb: float = float(memo.get("tank_%d" % transfer.y, 0.0))
		if qa - qb < XFER_STOP_GAL or qa < 30.0:
			start(&"fuel_transfer_stop", {"a": str(transfer.x), "b": str(transfer.y)})
			transfer = Vector2i.ZERO
			return
	if _time >= _next_scan:
		_next_scan = _time + FUEL_SCAN_S
		start(&"fuel_scan")
		return
	if transfer == Vector2i.ZERO and memo.has("tank_1") and memo.get("scan_new", false):
		memo["scan_new"] = false
		var hi: int = 1
		var lo: int = 1
		for t: int in range(1, 5):
			if float(memo["tank_%d" % t]) > float(memo["tank_%d" % hi]):
				hi = t
			if float(memo["tank_%d" % t]) < float(memo["tank_%d" % lo]):
				lo = t
		if float(memo["tank_%d" % hi]) - float(memo["tank_%d" % lo]) > XFER_START_GAL:
			transfer = Vector2i(hi, lo)
			_next_scan = _time + 30.0
			start(&"fuel_transfer", {"a": str(hi), "b": str(lo)})
			return
	if alt_ft > OXY_CHECK_FT and _time >= _next_oxy:
		_next_oxy = _time + OXY_CHECK_S
		start(&"oxygen_check")


func _run(sdt: float) -> void:
	while busy():
		_step_left -= sdt
		sdt = 0.0
		if _step_left > 0.0:
			return
		var s: Dictionary = _steps[_index]
		var stop: bool = _do(s)
		if stop:
			_finish()
			return
		_index += 1
		if _index >= _steps.size():
			_finish()
			return
		_step_left += _step_time(_index)


func _finish() -> void:
	current = &""
	_steps = []


func _step_time(i: int) -> float:
	return float((_steps[i] as Dictionary).get("t", 1.0))


## Wykonuje krok; true = koniec procedury (stop_if spełniony).
func _do(s: Dictionary) -> bool:
	var sc: SystemControls = systems.controls
	_release_press()
	var kind: String = String(s.get("do", ""))
	match kind:
		"say":
			_say(_fmt(String(s.get("text", ""))))
		"set":
			sc.set_value(StringName(_fmt(String(s["key"]))), float(s["value"]))
			if s.has("text"):
				_say(_fmt(String(s["text"])))
		"press":
			_press_key = StringName(_fmt(String(s["key"])))
			sc.set_value(_press_key, 1.0)
			if s.has("text"):
				_say(_fmt(String(s["text"])))
		"engine":
			_engine(s)
		"stop_if":
			if _check(s):
				if s.has("text"):
					_say(_fmt(String(s["text"])))
				return true
		"read":
			memo[String(s["into"])] = float(systems.values.get(StringName(_fmt(String(s["key"]))), 0.0))
			if String(s["into"]) == "tank_4":
				memo["scan_new"] = true
		"oxy_check":
			_oxy_check()
	return false


func _release_press() -> void:
	if _press_key != &"":
		systems.controls.set_value(_press_key, 0.0)
		_press_key = &""


func _engine(s: Dictionary) -> void:
	var i: int = int(_subs.get("n", "1")) - 1
	if i < 0 or i >= fm.controls.engines.size():
		return
	var field: String = String(s["field"])
	var value: float = float(s["value"])
	if not hands_on_engine_controls:
		var what: Dictionary = {"throttle": "gaz %d zamknąć", "feather": "chorągiewkować %d",
			"mixture": "mieszanka %d odcięta", "ignition": "zapłon %d wyłączyć"}
		_say("Pilot: " + (String(what.get(field, field + " %d")) % (i + 1)))
		return
	var c: EngineControls = fm.controls.engines[i]
	match field:
		"throttle":
			c.throttle = value
		"feather":
			c.feather = value >= 0.5
		"mixture":
			c.mixture = EngineControls.Mixture.CUTOFF if value < 0.5 else EngineControls.Mixture.AUTO_RICH
		"ignition":
			c.ignition = value >= 0.5
	if s.has("text"):
		_say(_fmt(String(s["text"])))


func _check(s: Dictionary) -> bool:
	var key: StringName = StringName(_fmt(String(s["key"])))
	var x: float = float(systems.values.get(key, systems.controls.get_value(key)))
	var y: float = float(s["value"])
	match String(s.get("op", "<")):
		"<":
			return x < y
		">":
			return x > y
	return false


func _oxy_check() -> void:
	if fm.oxygen == null:
		return
	var silent: PackedStringArray = PackedStringArray()
	for k: int in fm.oxygen.stations.size():
		if fm.oxygen.occupied[k] == 0:
			continue
		var c: CrewOxygen = fm.oxygen.crew[k]
		if c.spo2 < OXY_REPORT_SPO2 or not c.conscious:
			silent.append(String(fm.oxygen.stations[k]))
	if silent.is_empty():
		_say("Tlen: wszyscy się zgłosili")
	else:
		_say("Tlen: nie odpowiada " + ", ".join(silent))
	systems.events.append({"type": &"oxygen_check", "silent": silent})


func _say(text: String) -> void:
	if text == "":
		return
	systems.events.append({"type": &"crew_report", "station": &"engineer", "text": text, "time": _time})


func _fmt(t: String) -> String:
	for k: Variant in _subs:
		t = t.replace("{%s}" % k, String(_subs[k]))
	return t.replace("{n}", "").replace("{a}", "").replace("{b}", "").strip_edges()
