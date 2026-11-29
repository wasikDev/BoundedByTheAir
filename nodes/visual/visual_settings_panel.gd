## Panel ustawień wyglądu (F10): przełączniki i suwaki VisualSettings,
## zapis od razu do user://grafika.cfg. Zasłania cały ekran (kliknięcia nie
## łapią kursora do rozglądania), Esc albo F10 zamyka.
class_name VisualSettingsPanel
extends CanvasLayer

const ACTION: StringName = &"visual_settings"

var settings: VisualSettings
var _root: Control
var _rows: Dictionary = {}
var _mouse_before: Input.MouseMode = Input.MOUSE_MODE_VISIBLE


func _init() -> void:
	layer = 20
	visible = false


func _ready() -> void:
	settings = VisualSettings.current()
	if not InputMap.has_action(ACTION):
		InputMap.add_action(ACTION)
		var ev: InputEventKey = InputEventKey.new()
		ev.physical_keycode = KEY_F10
		InputMap.action_add_event(ACTION, ev)
	_build()
	settings.changed_setting.connect(_refresh)


func is_open() -> bool:
	return visible


func toggle() -> void:
	if visible:
		visible = false
		if _mouse_before == Input.MOUSE_MODE_CAPTURED:
			Input.mouse_mode = Input.MOUSE_MODE_CAPTURED
		settings.save_file()
	else:
		_mouse_before = Input.mouse_mode
		Input.mouse_mode = Input.MOUSE_MODE_VISIBLE
		_refresh()
		visible = true


func _input(event: InputEvent) -> void:
	if event.is_action_pressed(ACTION):
		toggle()
		get_viewport().set_input_as_handled()
	elif visible and event.is_action_pressed(&"release_mouse"):
		toggle()
		get_viewport().set_input_as_handled()


func _build() -> void:
	_root = Control.new()
	_root.set_anchors_preset(Control.PRESET_FULL_RECT)
	_root.mouse_filter = Control.MOUSE_FILTER_STOP
	add_child(_root)
	var dim: ColorRect = ColorRect.new()
	dim.color = Color(0, 0, 0, 0.35)
	dim.set_anchors_preset(Control.PRESET_FULL_RECT)
	dim.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_root.add_child(dim)
	var pc: PanelContainer = PanelContainer.new()
	var sb: StyleBoxFlat = StyleBoxFlat.new()
	sb.bg_color = Color(0.09, 0.1, 0.09, 0.94)
	sb.border_color = Color(0.45, 0.43, 0.36)
	sb.set_border_width_all(1)
	sb.set_content_margin_all(16)
	pc.add_theme_stylebox_override(&"panel", sb)
	pc.set_anchors_preset(Control.PRESET_CENTER)
	pc.grow_horizontal = Control.GROW_DIRECTION_BOTH
	pc.grow_vertical = Control.GROW_DIRECTION_BOTH
	pc.custom_minimum_size = Vector2(460, 0)
	_root.add_child(pc)
	var box: VBoxContainer = VBoxContainer.new()
	box.add_theme_constant_override(&"separation", 6)
	pc.add_child(box)
	var title: Label = Label.new()
	title.text = "Wygląd, efekty kamery, wydajność i dźwięk"
	title.add_theme_font_size_override(&"font_size", 20)
	box.add_child(title)
	for f: Array in VisualSettings.FIELDS:
		var key: String = f[0]
		var row: HBoxContainer = HBoxContainer.new()
		var lab: Label = Label.new()
		lab.text = f[1]
		lab.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		row.add_child(lab)
		if f[2] is String:
			var cb: CheckBox = CheckBox.new()
			cb.toggled.connect(func(on: bool) -> void: settings.set_value(key, on))
			row.add_child(cb)
			_rows[key] = cb
		else:
			var sl: HSlider = HSlider.new()
			sl.min_value = 0.0
			sl.max_value = float(f[2])
			sl.step = 0.05
			sl.custom_minimum_size = Vector2(170, 0)
			sl.size_flags_vertical = Control.SIZE_SHRINK_CENTER
			var val: Label = Label.new()
			val.custom_minimum_size = Vector2(44, 0)
			val.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
			sl.value_changed.connect(func(v: float) -> void:
				val.text = "%.0f%%" % (v * 100.0)
				settings.set_value(key, v))
			row.add_child(sl)
			row.add_child(val)
			_rows[key] = sl
		box.add_child(row)
	var btns: HBoxContainer = HBoxContainer.new()
	btns.alignment = BoxContainer.ALIGNMENT_END
	var reset: Button = Button.new()
	reset.text = "Domyślne"
	reset.pressed.connect(func() -> void: settings.reset_defaults())
	btns.add_child(reset)
	var close: Button = Button.new()
	close.text = "Zamknij (F10)"
	close.pressed.connect(toggle)
	btns.add_child(close)
	box.add_child(btns)


func _refresh() -> void:
	for key: String in _rows:
		var c: Control = _rows[key]
		if c is CheckBox:
			(c as CheckBox).set_pressed_no_signal(bool(settings.get(key)))
		elif c is HSlider:
			var sl: HSlider = c
			sl.set_value_no_signal(float(settings.get(key)))
			var val: Label = sl.get_parent().get_child(2) as Label
			val.text = "%.0f%%" % (sl.value * 100.0)
