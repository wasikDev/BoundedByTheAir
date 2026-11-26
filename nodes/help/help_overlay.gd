## Nakładka z kartą pomocy stanowiska (H albo klik podkładki przy stanowisku).
## Karta przewijana kółkiem, ← → przełączają karty, Esc / H zamykają.
class_name HelpOverlay
extends CanvasLayer

signal closed

var _panel: PanelContainer
var _title: Label
var _body: RichTextLabel
var _footer: Label
var _key: String = "general"


func _init() -> void:
	layer = 20
	visible = false


func _ready() -> void:
	var dim: ColorRect = ColorRect.new()
	dim.color = Color(0, 0, 0, 0.45)
	dim.set_anchors_preset(Control.PRESET_FULL_RECT)
	dim.mouse_filter = Control.MOUSE_FILTER_IGNORE
	add_child(dim)
	_panel = PanelContainer.new()
	_panel.set_anchors_preset(Control.PRESET_CENTER)
	_panel.anchor_left = 0.5
	_panel.anchor_right = 0.5
	_panel.anchor_top = 0.5
	_panel.anchor_bottom = 0.5
	_panel.offset_left = -430.0
	_panel.offset_right = 430.0
	_panel.offset_top = -330.0
	_panel.offset_bottom = 330.0
	var sb: StyleBoxFlat = StyleBoxFlat.new()
	sb.bg_color = Color(0.93, 0.89, 0.76, 0.97)
	sb.border_color = Color(0.25, 0.17, 0.08)
	sb.set_border_width_all(4)
	sb.set_corner_radius_all(6)
	sb.set_content_margin_all(18)
	_panel.add_theme_stylebox_override(&"panel", sb)
	add_child(_panel)
	var box: VBoxContainer = VBoxContainer.new()
	box.add_theme_constant_override(&"separation", 8)
	_panel.add_child(box)
	_title = Label.new()
	_title.add_theme_font_size_override(&"font_size", 24)
	_title.add_theme_color_override(&"font_color", Color(0.2, 0.12, 0.05))
	box.add_child(_title)
	_body = RichTextLabel.new()
	_body.bbcode_enabled = true
	_body.fit_content = false
	_body.scroll_active = true
	_body.size_flags_vertical = Control.SIZE_EXPAND_FILL
	_body.add_theme_color_override(&"default_color", Color(0.1, 0.09, 0.07))
	_body.add_theme_font_size_override(&"normal_font_size", 15)
	_body.add_theme_font_size_override(&"bold_font_size", 15)
	box.add_child(_body)
	_footer = Label.new()
	_footer.add_theme_font_size_override(&"font_size", 13)
	_footer.add_theme_color_override(&"font_color", Color(0.35, 0.25, 0.15))
	box.add_child(_footer)


func is_open() -> bool:
	return visible


func open(key: String) -> void:
	if not StationHelp.has_card(key):
		key = "general"
	_key = key
	_render()
	visible = true


func close() -> void:
	if visible:
		visible = false
		closed.emit()


## Następna / poprzednia karta w kolejności StationHelp.ORDER.
func step(dir: int) -> void:
	var i: int = StationHelp.ORDER.find(_key)
	i = posmod(i + dir, StationHelp.ORDER.size())
	open(StationHelp.ORDER[i])


func current_key() -> String:
	return _key


func _render() -> void:
	var c: Dictionary = StationHelp.card(_key)
	_title.text = c["title"]
	var t: String = ""
	for blk: Array in c["blocks"]:
		t += "[color=#6a3a10][b]%s[/b][/color]\n" % blk[0]
		for row: String in blk[1]:
			var p: int = row.find(" | ")
			if p >= 0:
				t += "  [b]%s[/b]  %s\n" % [row.substr(0, p), row.substr(p + 3)]
			else:
				t += "  %s\n" % row
		t += "\n"
	_body.text = t
	_body.scroll_to_line(0)
	var idx: int = StationHelp.ORDER.find(_key)
	_footer.text = "H / Esc: zamknij    ← →: inne karty (%d/%d)    kółko myszy: przewijanie" % [idx + 1, StationHelp.ORDER.size()]

