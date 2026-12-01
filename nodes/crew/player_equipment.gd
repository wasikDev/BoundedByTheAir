## Wyposażenie w rękach gracza (CabinEquipment) i jego własny oddech:
##  - gaśnica CO2: F na uchwycie zdejmuje / odkłada (na każdy wolny uchwyt
##    gaśnicy), LPM trzymany gasi strefę ognia, w którą celuje wylot
##    (FireZones.extinguish porcjami, CO2 ubywa); z gaśnicą w ręce się nie siada,
##  - butla tlenu A-4: F zdejmuje / odkłada; przypięta do uprzęży, maska na
##    butli (CrewOxygen.on_portable) — można z nią chodzić po samolocie. Na
##    stanowisku z gniazdem tlenu maska wraca do instalacji, a butla się
##    dopełnia z przewodu (jak „oxy/<st>/refill”).
## Gracz oddycha osobnym CrewOxygen: siedząc na stanowisku z gniazdem — z
## przewodu stanowiska; na stojąco bez butli — powietrzem kabiny. Niedotlenienie
## ściemnia brzegi obrazu, utrata przytomności zatrzymuje ruch.
class_name PlayerEquipment
extends Node

## Wyładowanie gaśnicy [kg/s] i jak daleko sięga strumień [m].
const CO2_RATE_KG_S: float = 0.16
const SPRAY_REACH_M: float = 2.5
## Co ile sekund porcja CO2 trafia do strefy (i nowy kłąb efektu).
const SPRAY_TICK_S: float = 0.25
## Strefa ognia łapie strumień, gdy jej środek jest bliżej niż tyle od osi [m].
const ZONE_REACH_M: float = 3.0
## Ruch gracza -> wysiłek (CrewOxygen.exertion).
const WALK_EXERTION: float = 0.45
const CLIMB_EXERTION: float = 0.8
## Gniazda tlenu (stanowiska OxygenCoupling) dla stanowisk wnętrza.
const OXY_STATION: Dictionary = {
	"pilot": &"pilot", "copilot": &"copilot", "engineer": &"engineer", "top_turret": &"engineer",
	"bombardier": &"bombardier", "nose_gun": &"bombardier", "navigator": &"navigator", "cheek_gun": &"navigator",
	"radio": &"radio", "radio_gun": &"radio", "ball_turret": &"ball", "waist_left": &"waist_L",
	"waist_right": &"waist_R", "tail": &"tail",
}
## Gaśnica w ręce: położenie w układzie kamery (prawa ręka, przed sobą) i wylot.
const HELD_EXT_POS: Vector3 = Vector3(0.3, -0.43, -0.6)
const HELD_EXT_NOZZLE: Vector3 = Vector3(0.16, -0.2, -0.85)
## Nazwy stref ognia wnętrza w podpowiedziach.
const ZONE_TITLES: Dictionary = {
	&"nose": "nos", &"cockpit": "kabina pilotów", &"top_turret": "wieżyczka górna", &"bomb_bay": "komora bombowa",
	&"radio_room": "radio", &"ball_turret": "wieżyczka kulowa", &"waist": "część burtowa", &"tail": "ogon",
}

var aircraft: AircraftNode
var crew: CrewMember
var equipment: CabinEquipment
var camera: Camera3D
## Trzymane przedmioty (indeksy CabinEquipment.items) albo -1.
var extinguisher: int = -1
var bottle: int = -1
## Wskazany uchwyt (przedmiot albo wolne miejsce) albo -1.
var hovered: int = -1
var spraying: bool = false
## Oddech gracza.
var me: CrewOxygen = CrewOxygen.new()
## Strefa ostatnio gaszona (dla podpowiedzi) i czas od ostatniej porcji.
var spray_zone: StringName = &""
var _spray_accum: float = 0.0
var _spray_kg: float = 0.0
var _co2_sound_s: float = 0.0
var _cam_local: Transform3D = Transform3D.IDENTITY
var _vignette: ColorRect
var _vignette_mat: ShaderMaterial
var _status: Label
var _prev_pos: Vector3 = Vector3.INF

## Niedotlenienie: widzenie tunelowe (ciemne brzegi), szarość, rozmycie
## i powolne „falowanie” jasności; amount 1 = prawie czarno (utrata przytomności).
const VIGNETTE_SHADER: String = """
shader_type canvas_item;
uniform float amount = 0.0;
uniform sampler2D screen_tex : hint_screen_texture, filter_linear_mipmap;
void fragment() {
	float a = clamp(amount, 0.0, 1.0);
	float r = length((SCREEN_UV - 0.5) * vec2(1.6, 1.2));
	vec3 c = textureLod(screen_tex, SCREEN_UV, a * 3.0).rgb;
	float g = dot(c, vec3(0.299, 0.587, 0.114));
	c = mix(c, vec3(g), a * 0.85);
	float pulse = 1.0 - 0.15 * a * (0.5 + 0.5 * sin(TIME * 1.7));
	float edge = smoothstep(0.95 - 0.75 * a, 1.25 - 0.85 * a, r);
	c *= (1.0 - edge) * pulse * (1.0 - 0.6 * a * a);
	COLOR = vec4(c, 1.0);
}
"""


func setup(p_aircraft: AircraftNode, p_crew: CrewMember, p_camera: Camera3D, ui: CanvasLayer) -> void:
	aircraft = p_aircraft
	crew = p_crew
	camera = p_camera
	equipment = aircraft.equipment
	# Trafienie w stanowisko, na którym siedzi gracz: rana gracza (ta sama
	# ciężkość i krwotok co dla postaci AI na tym stanowisku).
	if aircraft.fm != null and aircraft.fm.airframe != null:
		aircraft.fm.airframe.damage_event.connect(_on_damage_event)
	_vignette = ColorRect.new()
	_vignette.set_anchors_preset(Control.PRESET_FULL_RECT)
	_vignette.mouse_filter = Control.MOUSE_FILTER_IGNORE
	var sh: Shader = Shader.new()
	sh.code = VIGNETTE_SHADER
	_vignette_mat = ShaderMaterial.new()
	_vignette_mat.shader = sh
	_vignette.material = _vignette_mat
	_vignette.visible = false
	ui.add_child(_vignette)
	ui.move_child(_vignette, 0)
	_status = Label.new()
	_status.anchor_top = 1.0
	_status.anchor_bottom = 1.0
	_status.offset_left = 16.0
	_status.offset_top = -64.0
	_status.offset_bottom = -12.0
	_status.vertical_alignment = VERTICAL_ALIGNMENT_BOTTOM
	_status.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_status.add_theme_color_override(&"font_shadow_color", Color(0, 0, 0, 0.9))
	ui.add_child(_status)


func holding_extinguisher() -> bool:
	return extinguisher >= 0


func extinguisher_empty() -> bool:
	return extinguisher >= 0 and equipment.items[extinguisher].co2_kg <= 0.0


func conscious() -> bool:
	return me.conscious


## Wskazywanie (stojąc): przedmiot na uchwycie albo wolny uchwyt dla
## trzymanego przedmiotu. Zwraca tekst podpowiedzi albo "".
func hover(origin: Vector3, dir: Vector3) -> String:
	hovered = -1
	if equipment == null or crew.state == CrewMember.State.SEATED:
		return ""
	var empty: Array = []
	if extinguisher >= 0:
		empty.append(CabinEquipment.Kind.EXTINGUISHER)
	if bottle >= 0:
		empty.append(CabinEquipment.Kind.OXYGEN)
	hovered = equipment.pick(origin, dir, empty)
	if hovered < 0:
		return ""
	var m: CabinEquipment.Mount = equipment.mounts[hovered]
	if m.item < 0:
		var held: int = extinguisher if m.kind == CabinEquipment.Kind.EXTINGUISHER else bottle
		return "F: odłóż %s (%s)" % [CabinEquipment.kind_title(m.kind), equipment.item_text(held)]
	var have: bool = (extinguisher >= 0) if m.kind == CabinEquipment.Kind.EXTINGUISHER else (bottle >= 0)
	if have:
		var title: String = CabinEquipment.kind_title(m.kind)
		return "%s%s (%s): masz już jedną" % [title.left(1).to_upper(), title.substr(1), equipment.item_text(m.item)]
	return "F: weź %s (%s)" % [CabinEquipment.kind_title(m.kind), equipment.item_text(m.item)]


## F na wskazanym uchwycie: zdejmij albo odłóż. True, gdy zużyte.
func interact() -> bool:
	if equipment == null or hovered < 0 or not me.conscious:
		return false
	var m: CabinEquipment.Mount = equipment.mounts[hovered]
	if m.item < 0:
		var held: int = extinguisher if m.kind == CabinEquipment.Kind.EXTINGUISHER else bottle
		if held < 0 or not equipment.put_back(held, hovered):
			return false
		if m.kind == CabinEquipment.Kind.EXTINGUISHER:
			extinguisher = -1
			_stop_spray()
		else:
			bottle = -1
		return true
	if m.kind == CabinEquipment.Kind.EXTINGUISHER:
		if extinguisher >= 0:
			return true
		extinguisher = equipment.take(hovered)
		var mi: MeshInstance3D = equipment.items[extinguisher].mesh
		var s: Vector3 = mi.transform.basis.get_scale()
		mi.reparent(camera, false)
		# Pionowo, wylotem do przodu, lekko pochylona od siebie.
		mi.transform = Transform3D(Basis(Vector3.RIGHT, -0.25).scaled(s), HELD_EXT_POS)
	else:
		if bottle >= 0:
			return true
		bottle = equipment.take(hovered)
		# Przypięta do uprzęży na piersi: poza polem widzenia.
		equipment.items[bottle].mesh.visible = false
	hovered = -1
	return true


## LPM z gaśnicą w ręce (stojąc): trzymany gasi. True, gdy zużyte.
func spray_input(event: InputEvent) -> bool:
	if extinguisher < 0 or not (event is InputEventMouseButton):
		return false
	var mb: InputEventMouseButton = event as InputEventMouseButton
	if mb.button_index != MOUSE_BUTTON_LEFT or Input.mouse_mode != Input.MOUSE_MODE_CAPTURED:
		return false
	if mb.pressed:
		spraying = me.conscious
	else:
		_stop_spray()
	return true


func _stop_spray() -> void:
	spraying = false
	_spray_accum = 0.0
	_spray_kg = 0.0


## Krok fizyki: gaszenie i oddech gracza.
func physics(dt: float) -> void:
	_step_spray(dt)
	_step_oxygen(dt)


## Kamera ustawiona (układ samolotu): pozycja wylotu i nakładki.
func update_view(cam_local: Transform3D, exterior: bool) -> void:
	_cam_local = cam_local
	if extinguisher >= 0:
		equipment.items[extinguisher].mesh.visible = not exterior
	var amount: float = 0.0 if me.conscious else 1.0
	amount = maxf(amount, me.impairment)
	_vignette.visible = amount > 0.01 and not exterior
	_vignette_mat.set_shader_parameter(&"amount", amount)
	_status.text = status_text()


func status_text() -> String:
	var lines: PackedStringArray = []
	if extinguisher >= 0:
		var t: String = "Gaśnica CO2: %s" % equipment.item_text(extinguisher)
		if spraying and spray_zone != &"":
			var inten: float = aircraft.fm.systems.fire.intensity(spray_zone)
			t += "   gaszę: %s (ogień %.0f%%)" % [ZONE_TITLES.get(spray_zone, String(spray_zone)), inten * 100.0]
		lines.append(t)
	if bottle >= 0:
		var it: CabinEquipment.Item = equipment.items[bottle]
		var t2: String = "Butla A-4: %s" % equipment.item_text(bottle)
		if me.on_portable and me.o2_l_s > 1e-4:
			t2 += "  (ok. %.0f min)" % (it.o2_l / me.o2_l_s / 60.0)
		elif crew.state == CrewMember.State.SEATED and _station_line() != null:
			t2 += "  na stanowisku: maska w instalacji, butla się dopełnia"
		lines.append(t2)
	if not me.conscious:
		lines.append("NIEPRZYTOMNY — brak tlenu")
	elif me.impairment > 0.05:
		lines.append("Niedotlenienie: SpO2 %.0f%%" % (me.spo2 * 100.0))
	return "\n".join(lines)


func _step_spray(dt: float) -> void:
	if extinguisher < 0 or not spraying:
		spray_zone = &""
		return
	var it: CabinEquipment.Item = equipment.items[extinguisher]
	if it.co2_kg <= 0.0 or not me.conscious or crew.state == CrewMember.State.SEATED:
		_stop_spray()
		return
	var kg: float = minf(CO2_RATE_KG_S * dt, it.co2_kg)
	it.co2_kg -= kg
	_spray_kg += kg
	_spray_accum += dt
	_co2_sound_s -= dt
	if _spray_accum < SPRAY_TICK_S:
		return
	_spray_accum = 0.0
	var nozzle: Vector3 = _cam_local * HELD_EXT_NOZZLE
	var dir: Vector3 = -_cam_local.basis.z
	spray_zone = aimed_zone(nozzle, dir)
	if spray_zone != &"":
		aircraft.fm.systems.fire.extinguish(spray_zone, _spray_kg, false)
	_spray_kg = 0.0
	_puff(nozzle, dir)


## Strefa ognia wnętrza, w którą idzie strumień z wylotu `p` w kierunku `dir`
## (układ samolotu): najpierw płonące, potem najbliższe osi strumienia.
func aimed_zone(p: Vector3, dir: Vector3) -> StringName:
	var fire: FireZones = aircraft.fm.systems.fire
	var best: StringName = &""
	var best_d: float = INF
	for z: FireZones.Zone in fire.zones:
		if not z.interior:
			continue
		var to: Vector3 = z.position - p
		var t: float = clampf(to.dot(dir), 0.0, SPRAY_REACH_M)
		var d: float = (to - dir * t).length()
		if d > ZONE_REACH_M:
			continue
		if z.intensity <= 0.0:
			d += ZONE_REACH_M
		if d < best_d:
			best_d = d
			best = z.id
	return best


## Kłąb CO2 z wylotu (efekt w układzie samolotu, zostaje w kabinie).
func _puff(p: Vector3, dir: Vector3) -> void:
	var parent: Node3D = equipment
	var pr: FxPreset = FxPreset.co2_burst()
	pr.world_space = false
	pr.inherit_velocity = 0.0
	pr.emit_speed = 7.0
	pr.lifetime = 1.6
	var em: FxEmitter = FxEmitter.create(pr, 0.6)
	parent.add_child(em)
	em.transform = Transform3D(Basis.looking_at(dir, Vector3.UP if absf(dir.y) < 0.98 else Vector3.BACK), p)
	em.burst()
	get_tree().create_timer(pr.lifetime + 0.5).timeout.connect(em.queue_free)
	if _co2_sound_s <= 0.0 and aircraft.fx != null:
		aircraft.fx.sound_event.emit(&"co2", p, 0.7)
		_co2_sound_s = 2.3


func _on_damage_event(e: Dictionary) -> void:
	if e.get("type", "") != "crew_hit" or crew == null or crew.state != CrewMember.State.SEATED:
		return
	if OXY_STATION.get(crew.station_name(), &"") != e.get("station", &""):
		return
	me.take_wound(float(e.get("severity", 0.0)), float(e.get("bleed", 0.0)))


## Gniazdo tlenu stanowiska, na którym siedzi gracz, albo null.
func _station_line() -> FluidNode:
	var ox: OxygenCoupling = aircraft.fm.oxygen
	if ox == null or crew.state != CrewMember.State.SEATED:
		return null
	var st: StringName = OXY_STATION.get(crew.station_name(), &"")
	var i: int = ox.index_of(st)
	return ox.lines[i] if i >= 0 else null


func _step_oxygen(dt: float) -> void:
	var sys: AircraftSystems = aircraft.fm.systems
	if sys == null:
		return
	var env: SystemEnv = sys.env
	var seated: bool = crew.state == CrewMember.State.SEATED
	# Wysiłek z ruchu (chodzenie, wspinanie).
	var moved: float = 0.0
	if _prev_pos != Vector3.INF and dt > 0.0:
		moved = crew.position.distance_to(_prev_pos) / dt
	_prev_pos = crew.position
	me.exertion = 0.0 if seated else (CLIMB_EXERTION if crew.climbing else WALK_EXERTION * clampf(moved / CrewMember.WALK_SPEED, 0.0, 1.0))
	var line: FluidNode = _station_line()
	var psi: float = maxf(line.pressure_kpa, 0.0) / OxygenCoupling.PSI_KPA if line != null else 0.0
	var it: CabinEquipment.Item = equipment.items[bottle] if bottle >= 0 else null
	var mask: bool = true
	# Regulator stanowiska (StationPanels): AUTO-MIX i AWARYJNY z instalacji.
	var automix: bool = true
	var emergency: bool = false
	if line != null:
		var st: String = String(OXY_STATION.get(crew.station_name(), &""))
		automix = sys.controls.is_on(StringName("oxy/%s/automix" % st), true)
		emergency = sys.controls.is_on(StringName("oxy/%s/emergency" % st), false)
	if line != null:
		me.on_portable = false
		if it != null:
			var r: float = 1.0 if psi >= CrewOxygen.REG_MIN_PSI else 0.0
			it.o2_l = minf(it.o2_l + r * dt, CrewOxygen.PORTABLE_L)
	elif it != null:
		me.on_portable = true
		me.portable_l = it.o2_l
	else:
		me.on_portable = false
		mask = false
	me.step(dt, env.ambient_kpa, env.ambient_c, psi, mask, automix, emergency)
	if it != null and me.on_portable:
		it.o2_l = me.portable_l
	if not me.conscious:
		_stop_spray()
