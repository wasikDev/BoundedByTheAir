## Gracz sterujący załogantem: wejście chodzenia i patrzenia, przyciski,
## przełączniki i dźwignie (celownikiem, także na stojąco obok stanowiska).
## Jedyną czynnością stanowiska jest siadanie (F): fotel pilota wiąże stery
## (drążek, pedały, gaz), stanowisko bojowe — swoją broń i jej mechanizmy.
## Kamera pierwszoosobowa jest w układzie kadłuba (bez drgań od
## floating origin), plus drgania od silników i efekty przeciążeń.
class_name PlayerCrewController
extends Node

const MOUSE_SENS: float = 0.0025
## Szybkość ruchu sterów z klawiatury [pełne wychylenie / s].
const CONTROL_RATE: float = 1.5
const THROTTLE_RATE: float = 0.4

@export var mouse_look: bool = true

var crew: CrewMember
var aircraft: AircraftNode
var camera: Camera3D
var exterior_view: bool = false
## Odległość kamery widoku z zewnątrz od samolotu [m].
var orbit_distance: float = 32.0
## Punkt, wokół którego krąży kamera z zewnątrz (układ samolotu).
var orbit_target: Vector3 = Vector3.ZERO
var pilot_controls: ControlInputs = ControlInputs.new()
var _orbit_yaw: float = 0.6
var _orbit_pitch: float = -0.25
var _shake_time: float = 0.0
## Wstrząs od wybuchów (FxWorld.shake): amplituda [m], wygasa.
var _blast: float = 0.0
## Kokpit: kamera w układzie samolotu, wskazany element, przeciągany element.
var _cam_local: Transform3D = Transform3D.IDENTITY
var _active: int = -1
var _rocker_dir: float = 0.0
var _hint: Label
## Polecenie nawigatora w kabinie pilota (N4), u góry ekranu.
var _nav_label: Label
var _nav_fresh_s: float = 0.0
## Celownik dokładnie na środku ekranu (tam celuje wskazywanie elementów
## i broń); podpowiedź pod nim.
var _crosshair: Crosshair
## Broń obsadzona przez gracza (spust, widok przez celownik).
var _weapon: CrewWeapon
## Radiostacja: przeciągany element (indeks w RadioSet.controls).
var _radio_active: int = -1
const DRAG_SENS: float = 0.004
## Przybliżenie (trzymany C): zawężone pole widzenia do czytania zegarów.
const ZOOM_FOV: float = 32.0
## Odstęp oka od poszycia (płaszczyzna bliska kamery i grubość poszycia).
const EYE_SKIN_MARGIN: float = 0.08
var _base_fov: float = 75.0
## Pomoc: karta stanowiska (H albo klik podkładki) i wskazana podkładka.
var help: HelpOverlay
var _board_hover: HelpBoard
## Stanowisko, w którego pole siadania celuje gracz (F siada tylko tam), albo -1.
var _seat_hover: int = -1
## Podświetlenie wskazanego pola siadania (jak świecący przycisk): pierścień
## wielkości pola, zwrócony do oka, widoczny przez fotel.
var _seat_marker: MeshInstance3D
var _mouse_before_help: Input.MouseMode = Input.MOUSE_MODE_VISIBLE
## Swobodne rozglądanie (trzymany Alt / środkowy przycisk myszy): mysz obraca
## samą głowę, a kierunek ciała, broń i stery zostają tam, gdzie były. Po
## puszczeniu wzrok płynnie wraca na wprost (na celownik broni).
const FREE_LOOK_YAW_MAX: float = deg_to_rad(150.0)
const FREE_LOOK_PITCH_MIN: float = deg_to_rad(-80.0)
const FREE_LOOK_PITCH_MAX: float = deg_to_rad(75.0)
## Szybkość powrotu głowy na wprost [1/s] (ok. 0.3 s do środka).
const FREE_LOOK_RETURN: float = 10.0
## Przechylenie głowy przy patrzeniu w bok [m]: wychyla się w stronę wzroku
## (jak przy śledzeniu głowy), żeby zajrzeć za ramę / słupek okna.
const FREE_LOOK_LEAN_M: float = 0.07
var free_look_yaw: float = 0.0
var free_look_pitch: float = 0.0
## Gaśnice i butle A-4 w rękach gracza i jego oddech (PlayerEquipment).
var equip: PlayerEquipment


func setup(p_aircraft: AircraftNode, p_crew: CrewMember, p_camera: Camera3D) -> void:
	aircraft = p_aircraft
	crew = p_crew
	camera = p_camera
	var fw: FxWorld = FxWorld.of(p_aircraft)
	if fw != null:
		fw.shake.connect(_on_blast)
	camera.top_level = true
	camera.physics_interpolation_mode = Node.PHYSICS_INTERPOLATION_MODE_OFF
	_base_fov = camera.fov
	if aircraft.crew_figures != null:
		aircraft.crew_figures.observer = crew
	pilot_controls.copy_from(aircraft.fm.controls)
	var ui: CanvasLayer = CanvasLayer.new()
	add_child(ui)
	_crosshair = Crosshair.new()
	_crosshair.set_anchors_preset(Control.PRESET_FULL_RECT)
	_crosshair.mouse_filter = Control.MOUSE_FILTER_IGNORE
	ui.add_child(_crosshair)
	_hint = Label.new()
	_hint.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_hint.vertical_alignment = VERTICAL_ALIGNMENT_TOP
	# Pełna szerokość, od 22 px pod środkiem ekranu: tekst nie przesuwa celownika.
	_hint.anchor_left = 0.0
	_hint.anchor_right = 1.0
	_hint.anchor_top = 0.5
	_hint.anchor_bottom = 0.5
	_hint.offset_top = 22.0
	_hint.offset_bottom = 120.0
	_hint.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_hint.add_theme_color_override(&"font_shadow_color", Color(0, 0, 0, 0.9))
	ui.add_child(_hint)
	help = HelpOverlay.new()
	help.name = "HelpOverlay"
	add_child(help)
	_nav_label = Label.new()
	_nav_label.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_nav_label.anchor_left = 0.0
	_nav_label.anchor_right = 1.0
	_nav_label.offset_top = 14.0
	_nav_label.offset_bottom = 70.0
	_nav_label.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_nav_label.add_theme_color_override(&"font_shadow_color", Color(0, 0, 0, 0.9))
	_nav_label.visible = false
	ui.add_child(_nav_label)
	aircraft.nav_order_changed.connect(func(_o: Dictionary) -> void: _nav_fresh_s = 6.0)
	equip = PlayerEquipment.new()
	equip.name = "PlayerEquipment"
	add_child(equip)
	equip.setup(aircraft, crew, camera, ui)


## Celownik: krzyżyk z przerwą w środku (wskazywanie), przy broni kropka
## (celuje się przez celownik karabinu / wieżyczki).
class Crosshair:
	extends Control
	## 0 = brak, 1 = krzyżyk, 2 = kropka (przy broni), 3 = krzyżyk podświetlony.
	var mode: int = 1:
		set(v):
			if v != mode:
				mode = v
				queue_redraw()

	func _draw() -> void:
		if mode == 0:
			return
		var c: Vector2 = size * 0.5
		var col: Color = Color(1.0, 0.85, 0.3, 0.95) if mode == 3 else Color(1, 1, 1, 0.85)
		var sh: Color = Color(0, 0, 0, 0.6)
		if mode == 2:
			draw_circle(c, 2.5, sh)
			draw_circle(c, 1.5, col)
			return
		for d: Vector2 in [Vector2.RIGHT, Vector2.LEFT, Vector2.UP, Vector2.DOWN]:
			draw_line(c + d * 3.0, c + d * 9.0, sh, 3.0)
			draw_line(c + d * 3.0, c + d * 9.0, col, 1.5)


func _unhandled_input(event: InputEvent) -> void:
	if _help_input(event):
		return
	if _drift_input(event):
		return
	if _chart_input(event) or _cockpit_input(event) or _radio_input(event) or _bay_input(event) \
			or _panels_input(event) or _weapon_input(event):
		return
	if not exterior_view and equip.spray_input(event):
		return
	if event is InputEventMouseMotion and Input.mouse_mode == Input.MOUSE_MODE_CAPTURED:
		look((event as InputEventMouseMotion).relative)
	elif event is InputEventMouseButton and (event as InputEventMouseButton).pressed and mouse_look:
		Input.mouse_mode = Input.MOUSE_MODE_CAPTURED
	elif event.is_action_pressed(&"release_mouse"):
		Input.mouse_mode = Input.MOUSE_MODE_VISIBLE
	elif event.is_action_pressed(&"view_exterior"):
		exterior_view = not exterior_view
		aircraft.set_interior_visible(not exterior_view)
	elif event.is_action_pressed(&"interact"):
		if not equip.conscious():
			pass
		elif crew.state == CrewMember.State.SEATED:
			if _at_controls():
				aircraft.pilot_input = null
			crew.stand_up()
		elif equip.interact():
			pass
		elif _seat_hover >= 0 and equip.holding_extinguisher():
			pass  # z gaśnicą w ręce się nie siada (podpowiedź w _update_hover)
		elif crew.sit_at(_seat_hover) and _at_controls():
			_sync_controls_from_aircraft()
			aircraft.pilot_input = pilot_controls
		_update_weapon()
	elif _at_controls() and _pilot_toggle(event):
		pass
	elif event.is_action_pressed(&"autopilot_toggle") and _at_controls():
		_sync_controls_from_aircraft()
		aircraft.engage_autopilot(not aircraft.autopilot_engaged)


func _physics_process(dt: float) -> void:
	if crew == null:
		return
	var seated: bool = crew.state == CrewMember.State.SEATED
	_update_rocker(dt)
	equip.physics(dt)
	if not equip.conscious():
		# Bez przytomności: bez ruchu (stoi / siedzi tam, gdzie był).
		crew.move_input = Vector2.ZERO
		crew.grab_input = false
		return
	if help != null and help.is_open():
		crew.move_input = Vector2.ZERO
		crew.grab_input = false
		return
	if seated:
		crew.move_input = Vector2.ZERO
		crew.grab_input = false
		if _at_controls():
			_update_pilot_controls(dt)
	else:
		crew.move_input = Vector2(
				Input.get_axis(&"move_left", &"move_right"),
				Input.get_axis(&"move_back", &"move_forward"))
		crew.grab_input = Input.is_action_pressed(&"crew_grab")


## Trymer steru wysokości: kółko kręci się powoli (pełny zakres ok. 10 s),
## dopóki trzymasz przycisk (także na stojąco).
func _update_rocker(dt: float) -> void:
	if _active >= 0 and _rocker_dir != 0.0 and aircraft.cockpit != null:
		var rc: CockpitControlData = aircraft.cockpit.data.controls[_active]
		var pc: ControlInputs = _panel_controls()
		pc.set_value(rc.binding, pc.get_value(rc.binding) + _rocker_dir * rc.rate * dt)


## Wejścia, na które działają przełączniki i dźwignie kokpitu: kopia pilota,
## gdy ktoś siedzi za sterami gracza, inaczej wprost stery samolotu.
func _panel_controls() -> ControlInputs:
	return pilot_controls if aircraft.pilot_input == pilot_controls else aircraft.fm.controls


## Przyciski i dźwignie obsługuje się celownikiem: na stojąco obok
## stanowiska albo siedząc, ale nie przy broni (tam mysz celuje).
func _can_use_controls() -> bool:
	return not exterior_view and _weapon == null


func _update_pilot_controls(dt: float) -> void:
	var pc: ControlInputs = pilot_controls
	var e_target: float = Input.get_axis(&"pitch_down", &"pitch_up")
	var a_target: float = Input.get_axis(&"roll_left", &"roll_right")
	var r_target: float = Input.get_axis(&"yaw_left", &"yaw_right")
	# Ruch drążkiem albo pedałami przejmuje stery od autopilota (scena
	# testowa startuje w locie na autopilocie; bez tego gracz w fotelu
	# pilota nie mógł sterować, dopóki nie wcisnął Z).
	if aircraft.autopilot_engaged and absf(e_target) + absf(a_target) + absf(r_target) > 0.3:
		_sync_controls_from_aircraft()
		aircraft.engage_autopilot(false)
	pc.elevator = move_toward(pc.elevator, e_target, CONTROL_RATE * dt)
	pc.aileron = move_toward(pc.aileron, a_target, CONTROL_RATE * dt)
	pc.rudder = move_toward(pc.rudder, r_target, CONTROL_RATE * dt)
	var thr: float = Input.get_axis(&"throttle_down", &"throttle_up")
	for e: EngineControls in pc.engines:
		e.throttle = clampf(e.throttle + thr * THROTTLE_RATE * dt, 0.0, 1.0)
	var brake: float = 1.0 if Input.is_action_pressed(&"brakes") else 0.0
	pc.brake_left = brake
	pc.brake_right = brake
	var trim: float = Input.get_axis(&"trim_nose_down", &"trim_nose_up")
	pc.elevator_trim = clampf(pc.elevator_trim + trim * 0.1 * dt, -1.0, 1.0)



## Naciśnięcie elementu kokpitu `idx` (przełącznik: przestaw, przycisk:
## wciśnij, przełącznik chwilowy: kierunek z przycisku myszy).
func _press_control(idx: int, button: MouseButton) -> void:
	var pc: ControlInputs = _panel_controls()
	_active = idx
	var c: CockpitControlData = aircraft.cockpit.data.controls[idx]
	var v: float = pc.get_value(c.binding)
	match c.kind:
		CockpitControlData.Kind.TOGGLE:
			pc.set_value(c.binding, c.max_value if v < 0.5 * (c.min_value + c.max_value) else c.min_value)
		CockpitControlData.Kind.BUTTON:
			pc.set_value(c.binding, c.max_value)
		CockpitControlData.Kind.ROCKER:
			_rocker_dir = 1.0 if button == MOUSE_BUTTON_LEFT else -1.0

## Mysz w kokpicie (kursor złapany, na stojąco albo siedząc): klik przełącza, trzymanie
## wciska przycisk, przeciąganie przesuwa dźwignię/pokrętło, LPM/PPM na
## przełączniku chwilowym (klapy) = w górę/w dół. Zwraca true, gdy zużyte.
func _cockpit_input(event: InputEvent) -> bool:
	var cockpit: Cockpit = aircraft.cockpit
	if cockpit == null or not _can_use_controls() \
			or Input.mouse_mode != Input.MOUSE_MODE_CAPTURED:
		return false
	var pc: ControlInputs = _panel_controls()
	if event is InputEventMouseButton:
		var mb: InputEventMouseButton = event as InputEventMouseButton
		if mb.button_index != MOUSE_BUTTON_LEFT and mb.button_index != MOUSE_BUTTON_RIGHT:
			return false
		if mb.pressed:
			if cockpit.hovered < 0:
				return false
			_press_control(cockpit.hovered, mb.button_index)
			return true
		if _active >= 0:
			var c2: CockpitControlData = cockpit.data.controls[_active]
			if c2.kind == CockpitControlData.Kind.BUTTON:
				pc.set_value(c2.binding, c2.min_value)
			_active = -1
			_rocker_dir = 0.0
			return true
		return false
	if event is InputEventMouseMotion and _active >= 0:
		var c3: CockpitControlData = cockpit.data.controls[_active]
		if c3.kind == CockpitControlData.Kind.LEVER or c3.kind == CockpitControlData.Kind.KNOB:
			var mm: InputEventMouseMotion = event as InputEventMouseMotion
			var span: float = c3.max_value - c3.min_value
			var nv: float = pc.get_value(c3.binding) - mm.relative.y * DRAG_SENS * span
			if c3.steps > 1:
				nv = c3.min_value + roundf((nv - c3.min_value) / span * (c3.steps - 1)) / (c3.steps - 1) * span \
						if absf(mm.relative.y) > 6.0 else pc.get_value(c3.binding)
			pc.set_value(c3.binding, clampf(nv, c3.min_value, c3.max_value))
			return true
	return false


## Przełączniki pilota (zdarzenia, nie ciągłe wejście).
func _pilot_toggle(event: InputEvent) -> bool:
	var pc: ControlInputs = pilot_controls
	if event.is_action_pressed(&"parking_brake"):
		pc.parking_brake = not pc.parking_brake
	elif event.is_action_pressed(&"tailwheel_lock"):
		pc.tailwheel_lock = not pc.tailwheel_lock
	elif event.is_action_pressed(&"gear_toggle"):
		pc.gear_down = not pc.gear_down
	elif event.is_action_pressed(&"flaps_down"):
		pc.flaps = minf(pc.flaps + 0.25, 1.0)
	elif event.is_action_pressed(&"flaps_up"):
		pc.flaps = maxf(pc.flaps - 0.25, 0.0)
	else:
		return false
	return true


## Spust broni stanowiska: LPM strzela, dopóki trzymasz (kursor złapany).
func _weapon_input(event: InputEvent) -> bool:
	if _weapon == null or exterior_view or not (event is InputEventMouseButton):
		return false
	var mb: InputEventMouseButton = event as InputEventMouseButton
	if mb.button_index != MOUSE_BUTTON_LEFT:
		return false
	if Input.mouse_mode != Input.MOUSE_MODE_CAPTURED:
		return false
	_weapon.trigger = mb.pressed
	return true


## Po zajęciu / opuszczeniu stanowiska: broń gracza (spust puszczony przy
## wstawaniu, wieżyczka kulowa chowa kulę zasłaniającą widok od środka).
func _update_weapon() -> void:
	var w: CrewWeapon = aircraft.manned_gun(crew)
	if w == _weapon:
		return
	if _weapon != null:
		_weapon.trigger = false
		_weapon.set_manned_by_local(false)
	_weapon = w
	if _weapon != null:
		_weapon.set_manned_by_local(true)


## Siedzi w fotelu pilota albo drugiego pilota (tylko tam działają stery).
func _at_controls() -> bool:
	if crew.state != CrewMember.State.SEATED:
		return false
	var n: String = crew.station_name()
	return n == "pilot" or n == "copilot"


## Siada w fotelu pilota i przejmuje stery (wołane np. przy starcie z pasa).
func sit_at_controls() -> void:
	if crew.try_sit(2.0):
		_sync_controls_from_aircraft()
		aircraft.pilot_input = pilot_controls


## Ruch myszy [px]: orbita z zewnątrz, głowa przy swobodnym rozglądaniu,
## inaczej wzrok (i za nim kierunek ciała / broń stanowiska).
func look(rel: Vector2) -> void:
	if exterior_view:
		_orbit_yaw -= rel.x * MOUSE_SENS
		_orbit_pitch = clampf(_orbit_pitch - rel.y * MOUSE_SENS, -1.4, 1.4)
	elif free_looking():
		free_look_yaw = clampf(free_look_yaw - rel.x * MOUSE_SENS,
				-FREE_LOOK_YAW_MAX, FREE_LOOK_YAW_MAX)
		free_look_pitch = clampf(free_look_pitch - rel.y * MOUSE_SENS,
				FREE_LOOK_PITCH_MIN, FREE_LOOK_PITCH_MAX)
	else:
		crew.look_yaw -= rel.x * MOUSE_SENS
		crew.look_pitch = clampf(crew.look_pitch - rel.y * MOUSE_SENS, -1.45, 1.45)


## Trzymany klawisz swobodnego rozglądania (we wnętrzu, nie w widoku z zewnątrz).
func free_looking() -> bool:
	return not exterior_view and InputMap.has_action(&"free_look") \
			and Input.is_action_pressed(&"free_look")


## Głowa obrócona względem kierunku ciała / broni o przesunięcie swobodnego
## rozglądania: odchylenie wokół pionu kadłuba, pochylenie wokół osi głowy.
## Pochylenie razem z bazowym nie przekracza pionu (bez przewrotki).
static func free_look_basis(base: Basis, d_yaw: float, d_pitch: float) -> Basis:
	if absf(d_yaw) < 1e-5 and absf(d_pitch) < 1e-5:
		return base
	var f: Vector3 = -base.z.normalized()
	var yaw: float = atan2(-f.x, -f.z)
	var pitch: float = asin(clampf(f.y, -1.0, 1.0))
	pitch = clampf(pitch + d_pitch, -1.5, 1.5)
	return Basis(Vector3.UP, yaw + d_yaw) * Basis(Vector3.RIGHT, pitch)


func _update_free_look(dt: float) -> void:
	if free_looking():
		return
	var k: float = exp(-FREE_LOOK_RETURN * dt)
	free_look_yaw *= k
	free_look_pitch *= k
	if absf(free_look_yaw) < 1e-4 and absf(free_look_pitch) < 1e-4:
		free_look_yaw = 0.0
		free_look_pitch = 0.0


func _sync_controls_from_aircraft() -> void:
	var c: ControlInputs = aircraft.fm.controls
	pilot_controls.copy_from(c)


## Oko przy zwężającej się burcie: zostaje w kadłubie (siatka szerokości
## poszycia z danych wnętrza), nawet gdy kapsuła dosięga ściany kolizji.
func _keep_in_hull(p: Vector3) -> Vector3:
	var interior: InteriorData = aircraft.aircraft_data.interior if aircraft != null else null
	if interior == null:
		return p
	var hw: float = interior.skin_half_width(p.z, p.y + 0.06)
	if hw > 0.0:
		var lim: float = maxf(hw - EYE_SKIN_MARGIN, 0.0)
		p.x = clampf(p.x, -lim, lim)
	return p


func _process(dt: float) -> void:
	if crew == null or camera == null:
		return
	var plane: Transform3D = aircraft.get_global_transform_interpolated()
	if aircraft.crew_figures != null:
		aircraft.crew_figures.observer_outside = exterior_view
	if exterior_view:
		var orbit: Basis = plane.basis * Basis(Vector3.UP, _orbit_yaw) * Basis(Vector3.RIGHT, _orbit_pitch)
		camera.global_transform = Transform3D(orbit, plane * orbit_target + orbit * Vector3(0.0, 0.0, orbit_distance))
		aircraft.view_local = Vector3(NAN, NAN, NAN)
		_nav_label.visible = false
		return
	var zoom: bool = InputMap.has_action(&"zoom_view") and Input.is_action_pressed(&"zoom_view")
	camera.fov = lerpf(camera.fov, ZOOM_FOV if zoom else _base_fov, minf(1.0, 12.0 * dt))
	var eye: Transform3D = crew.get_global_transform_interpolated()
	var local: Transform3D = crew.eye_transform()
	local.origin = _keep_in_hull(eye.origin + Vector3(0.0, crew.eye_height(), 0.0))
	# Przy broni oko jest za celownikiem (linia celowania), a kamera patrzy
	# wzdłuż luf: środek ekranu = gdzie lecą pociski (wieżyczka z napędem
	# nadąża za myszą z opóźnieniem, widok razem z nią).
	_update_weapon()
	if _weapon != null:
		local.origin = _weapon.sight_eye_point()
		local.basis = _weapon.sight_basis()
	_update_free_look(dt)
	if free_look_yaw != 0.0 or free_look_pitch != 0.0:
		var body: Basis = local.basis
		local.basis = free_look_basis(body, free_look_yaw, free_look_pitch)
		# W wieżyczce z napędem oko siedzi w ciasnej kopule / kuli: bez wychylania.
		if not (_weapon is PoweredTurret):
			var f: Vector3 = -body.z
			var left: Vector3 = Vector3(f.z, 0.0, -f.x).normalized() if absf(f.y) < 0.98 else Vector3.RIGHT
			var lean: Vector3 = left * (sin(free_look_yaw) * FREE_LOOK_LEAN_M)
			local.origin = _keep_in_hull(local.origin + lean)
	# Bez stałych drgań od silników: przy niskim fps każda klatka trafiała
	# w inną fazę i obraz skakał (trzęsienie). Zostaje tylko wstrząs od
	# wybuchu, gładki w czasie (sinusy, nie losowanie na klatkę).
	_shake_time += dt
	if _blast > 0.0005:
		var st: float = _shake_time
		local.origin += Vector3(sin(st * 23.0), sin(st * 29.0 + 1.3), 0.5 * sin(st * 19.0 + 2.1)) * _blast
		local.basis = local.basis * Basis.from_euler(Vector3(sin(st * 21.0 + 0.7), sin(st * 17.0 + 2.9), 0.0) * _blast * 0.4)
	_blast *= exp(-6.0 * dt)
	camera.global_transform = plane * local
	_cam_local = local
	aircraft.view_local = local.origin
	_update_hover()
	equip.update_view(_cam_local, exterior_view)
	_update_seat_marker()
	_update_nav_label(dt)


## Pilot w fotelu widzi ostatnie polecenie nawigatora (interkom); świeże
## przez kilka sekund na żółto.
func _update_nav_label(dt: float) -> void:
	_nav_fresh_s = maxf(0.0, _nav_fresh_s - dt)
	var o: Dictionary = aircraft.nav_order
	_nav_label.visible = _at_controls() and not exterior_view and not o.is_empty()
	if not _nav_label.visible:
		return
	_nav_label.text = "Nawigator: kurs %03.0f°, %s ft — do: %s, %.0f mi, %s%s" % [
		o["heading"], NavChart._ft(o["alt_ft"]), o["to_title"], o["dist_mi"], NavMath.hm(o["ete_min"]),
		"   (autopilot prowadzi)" if aircraft.autopilot_engaged else ""]
	_nav_label.modulate = Color(1.0, 0.9, 0.35) if _nav_fresh_s > 0.0 else Color(1, 1, 1, 0.9)


func _update_hover() -> void:
	_seat_hover = -1
	equip.hovered = -1
	_crosshair.mode = 0 if exterior_view else (2 if _weapon != null else 1)
	if _weapon != null and not exterior_view:
		# Rozglądając się, strzelec nie patrzy przez celownik: bez kropki.
		if free_look_yaw != 0.0 or free_look_pitch != 0.0:
			_crosshair.mode = 0
		_hint.text = "LPM: ogień   F: wstań   Alt: rozglądaj się" if not _weapon.trigger else ""
		if aircraft.cockpit != null:
			aircraft.cockpit.hovered = -1
		return
	if _update_drift_hover():
		return
	if _update_chart_hover():
		if aircraft.cockpit != null:
			aircraft.cockpit.hovered = -1
		return
	if _update_radio_hover() or _update_bay_hover() or _update_panels_hover():
		var rr: RadioRoom = aircraft.radio_room
		var bb: BombBay = aircraft.bomb_bay
		var sp: StationPanels = aircraft.station_panels
		if (rr != null and rr.hovered >= 0) or (bb != null and bb.hovered >= 0) or (sp != null and sp.hovered >= 0):
			_crosshair.mode = 3
		return
	var cockpit: Cockpit = aircraft.cockpit
	var seated: bool = crew.state == CrewMember.State.SEATED and not exterior_view
	if cockpit != null:
		cockpit.hovered = cockpit.pick(_cam_local.origin, -_cam_local.basis.z) if _can_use_controls() else -1
	var shown: int = -1
	if cockpit != null:
		shown = _active if _active >= 0 else cockpit.hovered
	_board_hover = _pick_board() if shown < 0 and _can_use_controls() else null
	if _board_hover != null:
		_hint.text = "Notatnik stanowiska  [LPM: pomoc]"
		_crosshair.mode = 3
	elif shown >= 0:
		var c: CockpitControlData = cockpit.data.controls[shown]
		var v: float = _panel_controls().get_value(c.binding)
		_hint.text = "%s  %s" % [c.title, _value_text(c, v)]
		_crosshair.mode = 3
	elif seated and _at_controls() and aircraft.autopilot_engaged:
		_hint.text = "Autopilot WŁ: drążek (WSAD) albo Z przejmuje stery"
	elif seated or exterior_view:
		_hint.text = ""
	else:
		# Gaśnice i butle tlenu na uchwytach (zdjąć / odłożyć).
		var eq_text: String = equip.hover(_cam_local.origin, -_cam_local.basis.z)
		if eq_text != "":
			_hint.text = eq_text
			_crosshair.mode = 3
			return
		# Siada się tylko celując w małe pole na siedzisku (przyciski i stery
		# obok mają pierwszeństwo, bo są sprawdzane wyżej).
		_seat_hover = crew.aimed_station(_cam_local.origin, -_cam_local.basis.z)
		_hint.text = "F: usiądź: %s   H: pomoc" % aircraft.aircraft_data.interior.station_title(_seat_hover) if _seat_hover >= 0 else ""
		if _seat_hover >= 0:
			_crosshair.mode = 3
			if equip.holding_extinguisher():
				_hint.text = "Odłóż gaśnicę na uchwyt, zanim usiądziesz"
		elif equip.holding_extinguisher():
			if equip.extinguisher_empty():
				_hint.text = "Gaśnica pusta: odłóż ją na uchwyt (F)"
			else:
				_hint.text = "LPM: gaś (trzymaj)" if not equip.spraying else ""
		if crew.climbing:
			_hint.text = "W/S: w górę / w dół (patrząc w dół W schodzi)"


func _update_seat_marker() -> void:
	if _seat_hover < 0 or camera == null:
		if _seat_marker != null:
			_seat_marker.visible = false
		return
	if _seat_marker == null:
		var ring: TorusMesh = TorusMesh.new()
		var r: float = InteriorData.SEAT_PICK_RADIUS_M
		ring.inner_radius = r - 0.025
		ring.outer_radius = r
		ring.rings = 32
		ring.ring_segments = 6
		var m: StandardMaterial3D = StandardMaterial3D.new()
		m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
		m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
		m.no_depth_test = true
		m.albedo_color = Color(1.0, 0.82, 0.35, 0.55)
		ring.material = m
		_seat_marker = MeshInstance3D.new()
		_seat_marker.name = "SeatPickMarker"
		_seat_marker.mesh = ring
		_seat_marker.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		# W węźle wnętrza (układ kadłuba, jak przyciski kokpitu): leci razem
		# z samolotem, więc nie zostaje w tyle między klatkami fizyki.
		var host: Node = aircraft.interior_visual_node()
		(host if host != null else aircraft).add_child(_seat_marker)
	var p: Vector3 = aircraft.aircraft_data.interior.pick_point(_seat_hover)
	var y: Vector3 = (_cam_local.origin - p).normalized()
	var x: Vector3 = y.cross(Vector3.UP)
	if x.length() < 0.1:
		x = y.cross(Vector3.FORWARD)
	x = x.normalized()
	_seat_marker.transform = Transform3D(Basis(x, y, x.cross(y)), p)
	_seat_marker.visible = true


static func _value_text(c: CockpitControlData, v: float) -> String:
	if c.binding.begins_with("mixture"):
		return ["ODCIĘTA", "AUTO-LEAN", "AUTO-RICH"][clampi(roundi(v), 0, 2)]
	if c.kind == CockpitControlData.Kind.TOGGLE or c.kind == CockpitControlData.Kind.BUTTON:
		return "WŁ" if v > 0.5 else "WYŁ"
	if c.binding.begins_with("boost"):
		return "%.1f" % v
	return "%.0f%%" % (v * 100.0) if c.min_value >= 0.0 else "%+.2f" % v


## Radiostacją kręci się celownikiem z zasięgu ręki (RadioRoom.pick),
## siedząc przy niej albo stojąc obok.
func _at_radio() -> bool:
	return aircraft.radio_room != null and _can_use_controls()


## Mysz przy radiostacji: klik przełącza (LPM/PPM: przełącznik
## wielopozycyjny o położenie w prawo/w lewo), klucz nadaje, dopóki
## trzymasz, przeciąganie w pionie i kółko kręcą pokrętłami.
func _radio_input(event: InputEvent) -> bool:
	if not _at_radio() or Input.mouse_mode != Input.MOUSE_MODE_CAPTURED:
		return false
	var radio: RadioRoom = aircraft.radio_room
	if event is InputEventMouseButton:
		var mb: InputEventMouseButton = event as InputEventMouseButton
		if mb.button_index == MOUSE_BUTTON_WHEEL_UP or mb.button_index == MOUSE_BUTTON_WHEEL_DOWN:
			if radio.hovered < 0 or not mb.pressed:
				return radio.hovered >= 0
			var c: RadioSet.Knob = radio.radio.controls[radio.hovered]
			radio.radio.nudge(c.id, 1 if mb.button_index == MOUSE_BUTTON_WHEEL_UP else -1)
			return true
		if mb.button_index != MOUSE_BUTTON_LEFT and mb.button_index != MOUSE_BUTTON_RIGHT:
			return false
		if mb.pressed:
			if radio.hovered < 0:
				return false
			_radio_active = radio.hovered
			radio.press(_radio_active, mb.button_index == MOUSE_BUTTON_LEFT)
			return true
		if _radio_active >= 0:
			radio.release(_radio_active)
			_radio_active = -1
			return true
		return false
	if event is InputEventMouseMotion and _radio_active >= 0:
		radio.drag(_radio_active, -(event as InputEventMouseMotion).relative.y * DRAG_SENS * 0.5)
		return true
	return false


## Celownik i podpowiedź przy radiostacji; false = nic nie wskazane.
func _update_radio_hover() -> bool:
	var radio: RadioRoom = aircraft.radio_room
	if radio == null:
		return false
	if not _at_radio():
		radio.hovered = -1
		return false
	radio.hovered = radio.pick(_cam_local.origin, -_cam_local.basis.z)
	var shown: int = _radio_active if _radio_active >= 0 else radio.hovered
	if shown < 0:
		return false
	var c: RadioSet.Knob = radio.radio.controls[shown]
	_hint.text = "%s  %s" % [c.title, radio.radio.value_text(c)]
	return true


## Komora bombowa: z kładki albo z drzwi grodzi celownikiem
## na dźwignię, rączkę albo bombę; LPM obsługuje (drzwi, zrzut, salwa,
## zawleczka bomby). Zwraca true, gdy zużyte.
func _bay_input(event: InputEvent) -> bool:
	var bay: BombBay = aircraft.bomb_bay
	if bay == null or not _can_use_controls() \
			or Input.mouse_mode != Input.MOUSE_MODE_CAPTURED or bay.hovered < 0:
		return false
	if event is InputEventMouseButton:
		var mb: InputEventMouseButton = event as InputEventMouseButton
		if mb.button_index == MOUSE_BUTTON_LEFT and mb.pressed:
			bay.activate(bay.hovered)
			return true
	return false


## Celownik i podpowiedź w komorze bombowej; false = nic nie wskazane.
func _update_bay_hover() -> bool:
	var bay: BombBay = aircraft.bomb_bay
	if bay == null:
		return false
	if not _can_use_controls():
		bay.hovered = -1
		return false
	bay.hovered = bay.pick(_cam_local.origin, -_cam_local.basis.z)
	if bay.hovered < 0:
		return false
	_hint.text = bay.control_text(bay.hovered)
	return true


## Skrzynki przy stanowiskach (regulator tlenu, kombinezon): LPM przełącza.
func _panels_input(event: InputEvent) -> bool:
	var sp: StationPanels = aircraft.station_panels
	if sp == null or not _can_use_controls() \
			or Input.mouse_mode != Input.MOUSE_MODE_CAPTURED or sp.hovered < 0:
		return false
	if event is InputEventMouseButton:
		var mb: InputEventMouseButton = event as InputEventMouseButton
		if mb.button_index == MOUSE_BUTTON_LEFT and mb.pressed:
			sp.activate(sp.hovered)
			return true
	return false


func _update_panels_hover() -> bool:
	var sp: StationPanels = aircraft.station_panels
	if sp == null:
		return false
	if not _can_use_controls():
		sp.hovered = -1
		return false
	sp.hovered = sp.pick(_cam_local.origin, -_cam_local.basis.z)
	if sp.hovered < 0:
		return false
	_hint.text = sp.control_text(sp.hovered)
	return true


## Dryfomierz: LPM na okularze otwiera widok; przy otwartym całe wejście
## idzie do przyrządu (DriftMeter.handle_input), Esc / F zamyka.
func _drift_input(event: InputEvent) -> bool:
	var dm: DriftMeter = aircraft.drift_meter
	if dm == null:
		return false
	if dm.is_open():
		return dm.handle_input(event)
	if _drift_hovered and event is InputEventMouseButton and Input.mouse_mode == Input.MOUSE_MODE_CAPTURED:
		var mb: InputEventMouseButton = event as InputEventMouseButton
		if mb.button_index == MOUSE_BUTTON_LEFT and mb.pressed:
			dm.open()
			return true
	return false


var _drift_hovered: bool = false


func _update_drift_hover() -> bool:
	var dm: DriftMeter = aircraft.drift_meter
	_drift_hovered = false
	if dm == null:
		return false
	if dm.is_open():
		_crosshair.mode = 0
		_hint.text = ""
		return true
	if not _can_use_controls() or dm.pick_distance(_cam_local.origin, -_cam_local.basis.z) < 0.0:
		return false
	_drift_hovered = true
	_hint.text = "Dryfomierz B-3  [LPM: patrz przez okular]"
	_crosshair.mode = 3
	if aircraft.cockpit != null:
		aircraft.cockpit.hovered = -1
	return true


## Mapa nawigatora (NavChart): celownikiem na stole, na stojąco albo
## siedząc. LPM chwyta punkt zwrotny (przesuwa się wzrokiem), PPM dodaje
## punkt na odcinku lub usuwa punkt, kółko zmienia wysokość punktu.
func _chart_input(event: InputEvent) -> bool:
	var ch: NavChart = aircraft.nav_chart
	if ch == null or not _can_use_controls() or Input.mouse_mode != Input.MOUSE_MODE_CAPTURED:
		return false
	if not (event is InputEventMouseButton):
		return false
	var mb: InputEventMouseButton = event as InputEventMouseButton
	match mb.button_index:
		MOUSE_BUTTON_LEFT:
			return ch.press_primary() if mb.pressed else ch.release_primary()
		MOUSE_BUTTON_RIGHT:
			return ch.press_secondary() if mb.pressed else ch.hit != NavChart.Hit.NONE
		MOUSE_BUTTON_WHEEL_UP, MOUSE_BUTTON_WHEEL_DOWN:
			if not mb.pressed:
				return ch.hit != NavChart.Hit.NONE
			return ch.wheel(1 if mb.button_index == MOUSE_BUTTON_WHEEL_UP else -1)
	return false


## Celownik i podpowiedź nad mapą nawigatora; false = celownik poza mapą.
func _update_chart_hover() -> bool:
	var ch: NavChart = aircraft.nav_chart
	if ch == null:
		return false
	if not _can_use_controls():
		ch.release_primary()
		ch.set_hover(Vector2(-1.0, -1.0))
		return false
	ch.set_hover(ch.pick(_cam_local.origin, -_cam_local.basis.z))
	if ch.hit == NavChart.Hit.NONE:
		return false
	_hint.text = ch.hint_text()
	_crosshair.mode = 3 if ch.is_interactive() else 1
	return true


## Wstrząs od wybuchu: amplituda maleje z odległością (flak ~150 m, bomba ~1 km).
func _on_blast(global_pos: Vector3, strength: float) -> void:
	if camera == null:
		return
	var d: float = camera.global_position.distance_to(global_pos)
	var reach: float = 150.0 * strength
	var k: float = clampf(1.0 - d / reach, 0.0, 1.0)
	_blast = maxf(_blast, 0.05 * strength * k * k)


## Karta pomocy: H otwiera kartę stanowiska (siedzącego albo najbliższego),
## przy otwartej: ← → przełączają karty, H / Esc zamykają. Przy otwartej
## karcie reszta wejścia (chodzenie, klik) jest zablokowana.
func _help_input(event: InputEvent) -> bool:
	if help == null:
		return false
	if help.is_open():
		if event.is_action_pressed(&"help_toggle") or event.is_action_pressed(&"release_mouse"):
			_close_help()
		elif event is InputEventKey and (event as InputEventKey).pressed:
			var k: Key = (event as InputEventKey).physical_keycode
			if k == KEY_LEFT:
				help.step(-1)
			elif k == KEY_RIGHT:
				help.step(1)
		return true
	if event.is_action_pressed(&"help_toggle"):
		_open_help(_help_key())
		return true
	if event is InputEventMouseButton and (event as InputEventMouseButton).pressed \
			and (event as InputEventMouseButton).button_index == MOUSE_BUTTON_LEFT \
			and _board_hover != null and Input.mouse_mode == Input.MOUSE_MODE_CAPTURED:
		_open_help(_board_hover.card_key)
		return true
	return false


func _open_help(key: String) -> void:
	_mouse_before_help = Input.mouse_mode
	Input.mouse_mode = Input.MOUSE_MODE_VISIBLE
	if _weapon != null:
		_weapon.trigger = false
	help.open(key)


func _close_help() -> void:
	help.close()
	if _mouse_before_help == Input.MOUSE_MODE_CAPTURED:
		Input.mouse_mode = Input.MOUSE_MODE_CAPTURED


## Klucz karty dla bieżącego miejsca: stanowisko, przy którym siedzisz,
## najbliższe w zasięgu 2,5 m albo karta ogólna.
func _help_key() -> String:
	var interior: InteriorData = aircraft.aircraft_data.interior
	if crew.state == CrewMember.State.SEATED:
		return crew.station_name()
	var st: int = crew.nearest_station(2.5)
	if st >= 0 and interior != null:
		return interior.station_names[st]
	return "general"


func _pick_board() -> HelpBoard:
	var best: HelpBoard = null
	var best_t: float = INF
	var dir: Vector3 = -_cam_local.basis.z
	for b: HelpBoard in aircraft.help_boards:
		var t: float = b.pick_distance(_cam_local.origin, dir)
		if t >= 0.0 and t < best_t:
			best_t = t
			best = b
	return best
