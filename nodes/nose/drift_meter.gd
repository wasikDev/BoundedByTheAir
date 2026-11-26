## Dryfomierz B-3 przy nawigatorze: patrzy się przez okular w dół na ziemię.
## Siatkę (linie równoległe) obraca się kółkiem albo myszą w poziomie, aż
## ziemia przesuwa się wzdłuż linii: kąt siatki to znos (kąt drogi względem
## kursu). Pomiar prędkości: LPM, gdy punkt ziemi przechodzi przez przedni
## drut poprzeczny, i LPM, gdy dojdzie do tylnego; z wysokości i czasu
## wychodzi prędkość względem ziemi. Z kursu, TAS, znosu i GS przyrząd liczy
## wiatr (jak E-6B); PPM wpisuje go do dziennika (plan lotu).
## Okular wskazuje się celownikiem (LPM otwiera), Esc albo F zamyka.
## HIST-TODO: wymiary i położenie B-3 w nosie B-17F; tu przy fotelu nawigatora.
class_name DriftMeter
extends Node3D

## Okular i podstawa w układzie samolotu (prawa strona fotela nawigatora).
const EYEPIECE: Vector3 = Vector3(-0.02, -0.2, -4.6)
const FLOOR_Y: float = -0.76
const PICK_REACH_M: float = 1.9
const PICK_RADIUS_M: float = 0.07
## Obiektyw pod nosem (kamera widoku) w układzie samolotu.
const LENS: Vector3 = Vector3(0.0, -1.35, -5.6)
## Pole widzenia okularu i kąt drutów poprzecznych od środka.
const FOV_DEG: float = 40.0
const WIRE_DEG: float = 8.0
const DRIFT_LIMIT_DEG: float = 40.0
const VIEW_PX: int = 512

var aircraft: AircraftNode
## Ustawienie siatki = odczyt znosu [°], + w prawo.
var drift_setting: float = 0.0
## Pomiar czasu: 0 = brak, 1 = trwa, 2 = gotowy.
var timing_state: int = 0
var timing_s: float = 0.0
var groundspeed_mph: float = NAN
## Ostatnio wyliczony wiatr: Vector2(z kierunku, mph), wysokość pomiaru.
var wind: Vector2 = Vector2(NAN, NAN)
var wind_alt_ft: float = 0.0
var logged: bool = false
var view: DriftView
var _pin_world: DVec3
var _cam: Camera3D
var _vp: SubViewport


static func build(parent: Node3D, p_aircraft: AircraftNode) -> DriftMeter:
	var d: DriftMeter = DriftMeter.new()
	d.name = "DriftMeter"
	d.aircraft = p_aircraft
	parent.add_child(d)
	d._build_prop()
	return d


func _build_prop() -> void:
	var dark: StandardMaterial3D = StandardMaterial3D.new()
	dark.albedo_color = Color(0.08, 0.08, 0.075)
	dark.roughness = 0.85
	var brass: StandardMaterial3D = StandardMaterial3D.new()
	brass.albedo_color = Color(0.7, 0.55, 0.25)
	brass.metallic = 0.9
	brass.roughness = 0.35
	var leather: StandardMaterial3D = StandardMaterial3D.new()
	leather.albedo_color = Color(0.3, 0.17, 0.08)
	var base: Vector3 = Vector3(EYEPIECE.x + 0.08, FLOOR_Y, EYEPIECE.z - 0.06)
	_cyl(base + Vector3(0.0, 0.015, 0.0), 0.08, 0.03, dark)
	var top: float = EYEPIECE.y - 0.03
	_cyl(Vector3(base.x, 0.5 * (FLOOR_Y + top), base.z), 0.04, top - FLOOR_Y, dark)
	_cyl(Vector3(base.x, top - 0.05, base.z), 0.065, 0.025, brass)
	var head: MeshInstance3D = _box(Vector3(base.x - 0.03, top + 0.01, base.z + 0.02), Vector3(0.1, 0.07, 0.09), dark)
	head.rotation.z = deg_to_rad(15.0)
	_cyl(EYEPIECE, 0.017, 0.05, leather).rotation.x = deg_to_rad(60.0)
	var l: Label3D = Label3D.new()
	l.text = "B-3 DRIFT"
	l.pixel_size = 0.00025
	l.font_size = 32
	l.position = Vector3(base.x, top + 0.06, base.z + 0.07)
	add_child(l)


func _cyl(c: Vector3, r: float, h: float, m: Material) -> MeshInstance3D:
	var mi: MeshInstance3D = MeshInstance3D.new()
	var cm: CylinderMesh = CylinderMesh.new()
	cm.top_radius = r
	cm.bottom_radius = r
	cm.height = h
	mi.mesh = cm
	mi.material_override = m
	mi.position = c
	add_child(mi)
	return mi


func _box(c: Vector3, s: Vector3, m: Material) -> MeshInstance3D:
	var mi: MeshInstance3D = MeshInstance3D.new()
	var bm: BoxMesh = BoxMesh.new()
	bm.size = s
	mi.mesh = bm
	mi.material_override = m
	mi.position = c
	add_child(mi)
	return mi


## Odległość promienia od okularu (do wskazania), -1 = pudło.
func pick_distance(origin: Vector3, dir: Vector3) -> float:
	var to: Vector3 = EYEPIECE - origin
	var t: float = to.dot(dir)
	if t < 0.05 or t > PICK_REACH_M:
		return -1.0
	if (to - dir * t).length() > PICK_RADIUS_M + t * 0.02:
		return -1.0
	return t


# --- widok przez okular --------------------------------------------------------

func is_open() -> bool:
	return view != null and view.visible


func open() -> void:
	if _vp == null:
		_vp = SubViewport.new()
		_vp.size = Vector2i(VIEW_PX, VIEW_PX)
		_vp.render_target_update_mode = SubViewport.UPDATE_WHEN_VISIBLE
		add_child(_vp)
		_cam = Camera3D.new()
		_cam.fov = FOV_DEG
		_cam.near = 1.0
		_cam.far = 30000.0
		_vp.add_child(_cam)
		view = DriftView.new()
		view.meter = self
		view.texture = _vp.get_texture()
		add_child(view)
	_vp.render_target_update_mode = SubViewport.UPDATE_ALWAYS
	view.visible = true
	_update_camera()


func close() -> void:
	if view != null:
		view.visible = false
	if _vp != null:
		_vp.render_target_update_mode = SubViewport.UPDATE_DISABLED


## Obsługa wejścia przy otwartym okularze; true = zużyte.
func handle_input(event: InputEvent) -> bool:
	if event.is_action_pressed(&"release_mouse") or event.is_action_pressed(&"interact"):
		close()
		return true
	if event is InputEventMouseMotion:
		rotate_grid((event as InputEventMouseMotion).relative.x * 0.05)
		return true
	if event is InputEventMouseButton and (event as InputEventMouseButton).pressed:
		var mb: InputEventMouseButton = event as InputEventMouseButton
		match mb.button_index:
			MOUSE_BUTTON_WHEEL_UP:
				rotate_grid(0.5)
			MOUSE_BUTTON_WHEEL_DOWN:
				rotate_grid(-0.5)
			MOUSE_BUTTON_LEFT:
				timing_mark()
			MOUSE_BUTTON_RIGHT:
				log_wind()
	return true


func rotate_grid(deg: float) -> void:
	drift_setting = clampf(drift_setting + deg, -DRIFT_LIMIT_DEG, DRIFT_LIMIT_DEG)
	_update_wind()


## LPM: start pomiaru (przypina punkt ziemi na przednim drucie) albo stop.
func timing_mark() -> void:
	if timing_state == 1:
		timing_state = 2
		groundspeed_mph = groundspeed_from_timing(altitude_ft(), timing_s)
		_update_wind()
		return
	timing_state = 1
	timing_s = 0.0
	groundspeed_mph = NAN
	logged = false
	_pin_world = null
	var p: Vector3 = _ground_point(WIRE_DEG)
	if not is_nan(p.x) and aircraft.world_origin != null:
		_pin_world = aircraft.world_origin.to_world(p)


## PPM: wiatr do dziennika (plan lotu), na wysokości pomiaru.
func log_wind() -> bool:
	if is_nan(wind.x) or aircraft.flight_plan == null:
		return false
	aircraft.flight_plan.add_measured_wind(wind_alt_ft, wind.x, wind.y)
	logged = true
	return true


## Prędkość względem ziemi z czasu przejścia między drutami poprzecznymi.
static func groundspeed_from_timing(alt_ft: float, seconds: float) -> float:
	if seconds < 0.5:
		return NAN
	var dist_m: float = 2.0 * Units.ft_to_m(alt_ft) * tan(deg_to_rad(WIRE_DEG))
	return Units.ms_to_mph(dist_m / seconds)


func altitude_ft() -> float:
	return aircraft.instruments.get_value(&"alt_ft")


## Znos prawdziwy (kąt drogi względem osi samolotu) — do testów i zrzutów.
func true_drift_deg() -> float:
	var v: Vector3 = aircraft.fm.state.velocity
	var fwd: Vector3 = -aircraft.fm.state.basis().z
	var track: float = rad_to_deg(atan2(v.x, -v.z))
	var hdg: float = rad_to_deg(atan2(fwd.x, -fwd.z))
	return wrapf(track - hdg, -180.0, 180.0)


func _update_wind() -> void:
	if is_nan(groundspeed_mph):
		wind = Vector2(NAN, NAN)
		return
	var ins: FlightInstruments = aircraft.instruments
	var alt: float = altitude_ft()
	var tas: float = NavMath.tas_mph(ins.get_value(&"ias_mph"), alt)
	wind = NavMath.wind_from_drift(ins.get_value(&"heading_deg"), tas, drift_setting, groundspeed_mph)
	wind_alt_ft = snappedf(alt, 500.0)


func _process(dt: float) -> void:
	if not is_open():
		return
	if timing_state == 1:
		timing_s += dt
		if timing_s > 120.0:
			timing_state = 0
	_update_camera()


## Kamera obiektywu: przyrząd jest przykręcony do kadłuba (nie stabilizowany),
## patrzy w dół, góra obrazu = przód samolotu.
func _update_camera() -> void:
	if _cam == null:
		return
	var plane: Transform3D = aircraft.get_global_transform_interpolated()
	var local: Basis = Basis.looking_at(Vector3.DOWN, Vector3.FORWARD)
	_cam.global_transform = Transform3D(plane.basis * local, plane * LENS)


## Punkt ziemi widziany pod kątem `ahead_deg` przed środkiem wzdłuż osi siatki.
func _ground_point(ahead_deg: float) -> Vector3:
	if _cam == null:
		return Vector3(NAN, NAN, NAN)
	var a: float = deg_to_rad(drift_setting)
	# Oś siatki w widoku: góra obrazu obrócona o znos (w prawo = +).
	var t: float = tan(deg_to_rad(ahead_deg))
	var local_dir: Vector3 = Vector3(sin(a) * t, cos(a) * t, -1.0).normalized()
	var dir: Vector3 = _cam.global_basis * local_dir
	var ground_y: float = aircraft.world_origin.to_scene(DVec3.new()).y if aircraft.world_origin != null else 0.0
	if dir.y > -1e-3:
		return Vector3(NAN, NAN, NAN)
	var k: float = (ground_y - _cam.global_position.y) / dir.y
	return _cam.global_position + dir * k


## Przypięty punkt ziemi w pikselach widoku (albo (-1, -1)).
func pin_view_px() -> Vector2:
	if _pin_world == null or _cam == null or aircraft.world_origin == null:
		return Vector2(-1.0, -1.0)
	var p: Vector3 = aircraft.world_origin.to_scene(_pin_world)
	if _cam.is_position_behind(p):
		return Vector2(-1.0, -1.0)
	return _cam.unproject_position(p)


## Odległość drutu poprzecznego od środka widoku [px widoku].
static func wire_px() -> float:
	return 0.5 * VIEW_PX * tan(deg_to_rad(WIRE_DEG)) / tan(deg_to_rad(0.5 * FOV_DEG))


## Nakładka: okrągłe pole widzenia z siatką i odczytami.
class DriftView:
	extends CanvasLayer

	var meter: DriftMeter
	var texture: Texture2D
	var _draw: Control

	func _init() -> void:
		layer = 15
		visible = false

	func _ready() -> void:
		_draw = Control.new()
		_draw.set_anchors_preset(Control.PRESET_FULL_RECT)
		_draw.mouse_filter = Control.MOUSE_FILTER_IGNORE
		_draw.draw.connect(_on_draw)
		add_child(_draw)

	func _process(_dt: float) -> void:
		if visible:
			_draw.queue_redraw()

	func _on_draw() -> void:
		var c: Control = _draw
		var sz: Vector2 = c.size
		c.draw_rect(Rect2(Vector2.ZERO, sz), Color(0, 0, 0, 1))
		var r: float = minf(sz.x, sz.y) * 0.34
		var center: Vector2 = Vector2(sz.x * 0.5, sz.y * 0.41)
		var k: float = 2.0 * r / VIEW_PX
		c.draw_texture_rect(texture, Rect2(center - Vector2(r, r), Vector2(2 * r, 2 * r)), false)
		# Maska okrągłego pola (czarne rogi).
		var ring: PackedVector2Array = PackedVector2Array()
		for i: int in 65:
			ring.append(center + Vector2(cos(TAU * i / 64.0), sin(TAU * i / 64.0)) * r)
		for i: int in 64:
			var a: Vector2 = ring[i]
			var b: Vector2 = ring[i + 1]
			var oa: Vector2 = center + (a - center) * 3.0
			var ob: Vector2 = center + (b - center) * 3.0
			c.draw_colored_polygon(PackedVector2Array([a, b, ob, oa]), Color.BLACK)
		c.draw_arc(center, r, 0.0, TAU, 96, Color(0.25, 0.22, 0.18), 6.0)
		# Siatka obrócona o znos: linie równoległe i dwa druty poprzeczne.
		var ang: float = deg_to_rad(meter.drift_setting)
		var along: Vector2 = Vector2(sin(ang), -cos(ang))
		var across: Vector2 = Vector2(along.y * -1.0, along.x)
		var col: Color = Color(0.95, 0.85, 0.35, 0.9)
		for off: float in [-0.5, -0.25, 0.0, 0.25, 0.5]:
			var o: Vector2 = center + across * off * r
			var half: float = r * sqrt(1.0 - off * off) - 3.0
			c.draw_line(o - along * half, o + along * half, col, 2.0 if off == 0.0 else 1.0)
		var wp: float = DriftMeter.wire_px() * k
		for s: float in [-1.0, 1.0]:
			var o2: Vector2 = center + along * wp * s
			c.draw_line(o2 - across * r * 0.6, o2 + across * r * 0.6, col, 2.0)
		var pin: Vector2 = meter.pin_view_px()
		if pin.x >= 0.0 and meter.timing_state == 1:
			var pp: Vector2 = center - Vector2(r, r) + pin * k
			c.draw_arc(pp, 9.0, 0.0, TAU, 16, Color(1.0, 0.3, 0.2), 2.5)
		# Skala znosu na obwodzie.
		for d: int in range(-40, 41, 5):
			var a2: float = deg_to_rad(float(d)) - PI * 0.5
			var p0: Vector2 = center + Vector2(cos(a2), sin(a2)) * (r + 4.0)
			var p1: Vector2 = center + Vector2(cos(a2), sin(a2)) * (r + (16.0 if d % 10 == 0 else 9.0))
			c.draw_line(p0, p1, Color(0.85, 0.8, 0.7), 2.0)
		var font: Font = ThemeDB.fallback_font
		var txt: Color = Color(0.95, 0.92, 0.82)
		var lines: PackedStringArray = PackedStringArray()
		var dr: float = meter.drift_setting
		lines.append("ZNOS %.1f° %s" % [absf(dr), "P" if dr > 0.05 else ("L" if dr < -0.05 else "")])
		match meter.timing_state:
			1:
				lines.append("pomiar czasu: %.1f s (LPM, gdy punkt dojdzie do tylnego drutu)" % meter.timing_s)
			2:
				lines.append("czas %.1f s → prędkość względem ziemi %.0f mph" % [meter.timing_s, meter.groundspeed_mph])
			_:
				lines.append("LPM: start pomiaru, gdy punkt ziemi jest na przednim drucie")
		if not is_nan(meter.wind.x):
			lines.append("WIATR %03.0f° / %.0f mph na %s ft%s" % [meter.wind.x, meter.wind.y, NavChart._ft(meter.wind_alt_ft),
					"  — wpisany do dziennika" if meter.logged else "  — PPM: wpisz do dziennika"])
		lines.append("kółko / mysz w poziomie: obrót siatki    Esc lub F: odejdź od okularu")
		var y: float = center.y + r + 30.0
		for l: String in lines:
			c.draw_string(font, Vector2(0.0, y), l, HORIZONTAL_ALIGNMENT_CENTER, sz.x, 18, txt)
			y += 24.0
		c.draw_string(font, Vector2(0.0, center.y - r - 18.0), "DRYFOMIERZ B-3", HORIZONTAL_ALIGNMENT_CENTER, sz.x, 20, txt)
