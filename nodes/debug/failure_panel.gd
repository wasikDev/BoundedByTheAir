## Panel symulacji losowych awarii (F9): włącznik losowania, częstość
## (awarie na godzinę lotu) i przyciski „teraz” dla każdego rodzaju.
## Korzysta z istniejących haków: Powerplant.inject_failure,
## AircraftSystems.inject_fault/role, FireZones.ignite.
class_name FailurePanel
extends CanvasLayer

const ACTION: StringName = &"failure_panel"
## Rodzaje awarii: [id, opis]. Losowanie wybiera równomiernie.
const KINDS: Array = [
	["engine", "Silnik staje"],
	["turbo", "Awaria turbosprężarki"],
	["engine_fire", "Pożar silnika"],
	["fuel_leak", "Wyciek paliwa"],
	["oil_leak", "Wyciek oleju"],
	["generator", "Awaria prądnicy"],
	["hyd_leak", "Wyciek hydrauliki"],
	["hyd_pump", "Zatarcie pompy hydraulicznej"],
	["oxygen_leak", "Wyciek tlenu"],
	["cabin_fire", "Pożar we wnętrzu"],
]

var aircraft: AircraftNode
## Model lotu bez węzła samolotu (testy); inaczej aircraft.fm.
var flight_model: FlightModel
var random_enabled: bool = false
## Średnia liczba losowych awarii na godzinę.
var per_hour: float = 6.0
var rng: RandomNumberGenerator = RandomNumberGenerator.new()

var _log: Label
var _lines: PackedStringArray = PackedStringArray()
var _mouse_before: Input.MouseMode = Input.MOUSE_MODE_VISIBLE


func _init() -> void:
	layer = 21
	visible = false
	rng.randomize()


func _ready() -> void:
	if not InputMap.has_action(ACTION):
		InputMap.add_action(ACTION)
		var ev: InputEventKey = InputEventKey.new()
		ev.physical_keycode = KEY_F9
		InputMap.action_add_event(ACTION, ev)
	_build()


func toggle() -> void:
	if visible:
		visible = false
		if _mouse_before == Input.MOUSE_MODE_CAPTURED:
			Input.mouse_mode = Input.MOUSE_MODE_CAPTURED
	else:
		_mouse_before = Input.mouse_mode
		Input.mouse_mode = Input.MOUSE_MODE_VISIBLE
		visible = true


func _input(event: InputEvent) -> void:
	if event.is_action_pressed(ACTION):
		toggle()
		get_viewport().set_input_as_handled()
	elif visible and event.is_action_pressed(&"release_mouse"):
		toggle()
		get_viewport().set_input_as_handled()


func _process(delta: float) -> void:
	if random_enabled and per_hour > 0.0 and rng.randf() < per_hour / 3600.0 * delta:
		trigger(KINDS[rng.randi() % KINDS.size()][0])


## Wywołuje awarię `kind` na losowym silniku/elemencie. Zwraca opis albo "".
func trigger(kind: String) -> String:
	var fm: FlightModel = flight_model
	if fm == null and aircraft != null:
		fm = aircraft.fm
	if fm == null:
		return ""
	var sys: AircraftSystems = fm.systems
	var n: int = maxi(fm.engines.size(), 1)
	var e: int = rng.randi() % n
	var what: String = ""
	match kind:
		"engine":
			if e < fm.engines.size():
				fm.engines[e].inject_failure(Powerplant.Failure.ENGINE)
				what = "silnik %d staje" % (e + 1)
		"turbo":
			if e < fm.engines.size():
				fm.engines[e].inject_failure(Powerplant.Failure.TURBO)
				what = "turbo silnika %d" % (e + 1)
		"engine_fire":
			if sys != null and sys.fire != null and sys.fire.zone(StringName("nacelle_%d" % (e + 1))) != null:
				sys.fire.ignite(StringName("nacelle_%d" % (e + 1)), 1.0)
				what = "pożar silnika %d" % (e + 1)
		"fuel_leak":
			what = _fault(sys, "tank/%d" % e, SystemFault.make(SystemFault.Kind.LEAK, 30.0, 0.2), "wyciek paliwa, zbiornik %d" % (e + 1))
		"oil_leak":
			what = _fault_path(sys, "oil_%d/tank" % (e + 1), SystemFault.make(SystemFault.Kind.LEAK, 10.0, 0.1), "wyciek oleju, silnik %d" % (e + 1))
		"generator":
			what = _fault_path(sys, "elec/gen_%d" % (e + 1), SystemFault.make(SystemFault.Kind.OPEN), "prądnica %d" % (e + 1))
		"hyd_leak":
			what = _fault_path(sys, "hyd/reservoir", SystemFault.make(SystemFault.Kind.LEAK, 8.0, 0.1), "wyciek hydrauliki")
		"hyd_pump":
			what = _fault_path(sys, "hyd/electric_pump", SystemFault.make(SystemFault.Kind.SEIZED), "pompa hydrauliczna")
		"oxygen_leak":
			what = _oxygen_leak(sys)
		"cabin_fire":
			what = _cabin_fire(sys)
	if what != "":
		_note(what)
	return what


func _fault(sys: AircraftSystems, role_name: String, f: SystemFault, what: String) -> String:
	if sys == null:
		return ""
	var el: SystemElement = sys.role(role_name)
	if el == null:
		return ""
	el.add_fault(f)
	return what


func _fault_path(sys: AircraftSystems, path: String, f: SystemFault, what: String) -> String:
	if sys == null or not sys.inject_fault(StringName(path), f):
		return ""
	return what


func _oxygen_leak(sys: AircraftSystems) -> String:
	if sys == null:
		return ""
	var keys: Array = []
	for k: Variant in sys.data.roles:
		if String(k).begins_with("oxy_station/"):
			keys.append(String(k))
	if keys.is_empty():
		return ""
	var k: String = keys[rng.randi() % keys.size()]
	return _fault(sys, k, SystemFault.make(SystemFault.Kind.LEAK, 3.0), "wyciek tlenu: " + k.get_slice("/", 1))


func _cabin_fire(sys: AircraftSystems) -> String:
	if sys == null or sys.fire == null:
		return ""
	var ids: Array[StringName] = []
	for z: FireZones.Zone in sys.fire.zones:
		if z.interior:
			ids.append(z.id)
	if ids.is_empty():
		return ""
	var id: StringName = ids[rng.randi() % ids.size()]
	sys.fire.ignite(id, 1.0)
	return "pożar: " + String(id)


func _note(what: String) -> void:
	_lines.insert(0, what)
	if _lines.size() > 6:
		_lines.resize(6)
	if _log != null:
		_log.text = "\n".join(_lines)


func _build() -> void:
	var root: Control = Control.new()
	root.set_anchors_preset(Control.PRESET_FULL_RECT)
	root.mouse_filter = Control.MOUSE_FILTER_STOP
	add_child(root)
	var pc: PanelContainer = PanelContainer.new()
	var sb: StyleBoxFlat = StyleBoxFlat.new()
	sb.bg_color = Color(0.09, 0.1, 0.09, 0.94)
	sb.set_content_margin_all(14)
	pc.add_theme_stylebox_override(&"panel", sb)
	pc.set_anchors_preset(Control.PRESET_CENTER)
	pc.grow_horizontal = Control.GROW_DIRECTION_BOTH
	pc.grow_vertical = Control.GROW_DIRECTION_BOTH
	pc.custom_minimum_size = Vector2(420, 0)
	root.add_child(pc)
	var box: VBoxContainer = VBoxContainer.new()
	pc.add_child(box)
	var title: Label = Label.new()
	title.text = "Losowe awarie"
	title.add_theme_font_size_override(&"font_size", 20)
	box.add_child(title)
	var cb: CheckBox = CheckBox.new()
	cb.text = "Włącz losowe awarie"
	cb.toggled.connect(func(on: bool) -> void: random_enabled = on)
	box.add_child(cb)
	var row: HBoxContainer = HBoxContainer.new()
	var lab: Label = Label.new()
	lab.text = "Częstość (na godzinę)"
	lab.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	row.add_child(lab)
	var sl: HSlider = HSlider.new()
	sl.min_value = 0.5
	sl.max_value = 60.0
	sl.step = 0.5
	sl.value = per_hour
	sl.custom_minimum_size = Vector2(160, 0)
	sl.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	var val: Label = Label.new()
	val.custom_minimum_size = Vector2(40, 0)
	val.text = "%.1f" % per_hour
	sl.value_changed.connect(func(v: float) -> void:
		per_hour = v
		val.text = "%.1f" % v)
	row.add_child(sl)
	row.add_child(val)
	box.add_child(row)
	var grid: GridContainer = GridContainer.new()
	grid.columns = 2
	for k: Array in KINDS:
		var b: Button = Button.new()
		b.text = k[1]
		b.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		var id: String = k[0]
		b.pressed.connect(func() -> void: trigger(id))
		grid.add_child(b)
	box.add_child(grid)
	_log = Label.new()
	_log.modulate = Color(1.0, 0.75, 0.55)
	box.add_child(_log)
	var close: Button = Button.new()
	close.text = "Zamknij (F9)"
	close.pressed.connect(toggle)
	box.add_child(close)
