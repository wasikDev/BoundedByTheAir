## Model kokpitu użytkownika (assets/models/b17g/cockpit/b17g_cockpit.glb,
## wariant "Rev2"): wstawia go w układzie samolotu (skala SCALE, przesunięcie
## OFFSET), podmienia materiały na czyste kolory (zostają tekstury tarcz
## i tabliczek), ukrywa zdublowane bryły i przygotowuje ruchome części:
## wolanty (kolumna + koło), pedały i dźwignie pulpitu. Ruch tych części
## obsługuje Cockpit. Siatki modelu są w jednym układzie (bez transformacji
## węzłów), nazwy "Część__materiał".
class_name CockpitModel
extends RefCounted

const MODEL_PATH: String = "res://assets/models/b17g/cockpit/b17g_cockpit.glb"
## Model -> samolot: lico tablicy na płycie tablicy kadłuba R75 (z = -3.455,
## FuselageModel), podłoga modelu (y=0) ~4 cm nad pokładem pilotów kadłuba
## (R87: pokład 0.11 m wyżej niż w R75/R83).
## Rozpiętość tablicy 2.68 -> 1.74 m.
const SCALE: float = 0.65
const OFFSET: Vector3 = Vector3(0.0, -0.235, -2.4525)
## Fotele w modelu stoją za nisko i za daleko od tablicy (jednostki modelu).
const SEAT_SHIFT: Vector3 = Vector3(0.0, 0.16, -0.55)
## Fotel z Rodin Gen-2.5-Max (tools/prep_rodin_max.py fotel, wersja robocza):
## kubełek z poduszką zamiast poduszek, oparcia i pasów modelu; rama zostaje.
const RODIN_SEAT_PATH: String = "res://assets/models/b17g/details/fotel_rodin.glb"
const RODIN_SEAT_REPLACES: PackedStringArray = ["Seat_Cushions", "Seat_Back_Ribs", "Seat_Belts", "Seat_Belt_Buckles",
		"Seat_Back_Frame_Screws", "Seat_Piping"]
## Zdublowane zestawy dźwigni (pojedyncze dźwignie są osobno i się ruszają)
## i nakładki "zużycia" z błędnymi UV.
const HIDDEN_PARTS: PackedStringArray = ["Throttle_Levers", "Mixture_Control_Grips", "Mixture_Control_Shafts",
		"Propeller_Control_Grips", "Propeller_Control_Shafts", "Throttle_Link_Bars",
		# Radiostacja w środku tablicy (współczesny wygląd) -> CockpitClosure._center_panel.
		"Radio_Dials", "Radio_Frequency_Graticule", "Radio_Punched_Grille", "Radio_Rack_Screws",
		"Radio_Stack", "Radio_Tuning_Knobs",
		# Martwe tarcze na bocznych panelach -> przyrządy z gen_cockpit.py.
		"Port_Starboard_Side_Gauge_Faces",
		# Martwe przełączniki, bezpieczniki i dźwignie paneli bocznych: w ich
		# miejscu działające przełączniki z gen_cockpit.py (SIDE_*).
		"Side_Switches", "Side_Circuit_Breakers", "Side_Bank_Toggle_Switches",
		"Side_Engine_Control_Box", "Side_Engine_Switches"]
## Pulpit między pilotami (przepustnice, turbo, obroty, mieszanka, autopilot)
## przesunięty do przodu, pod tablicę jak w B-17F: w modelu stał za daleko
## w tyle, za fotelami (przesuniętymi SEAT_SHIFT). Jednostki modelu
## (-0.4 = 0.26 m). Ta sama wartość w tools/gen_cockpit.py (PED_DZ).
const PEDESTAL_SHIFT_Z: float = -0.4
const PEDESTAL_PREFIXES: PackedStringArray = ["Center_Pedestal", "Center_Throttle_Console", "Console_Pillars",
		"Engine_Secondary_Controls", "Four_Throttle_Gates", "Mixture_", "Pedestal_", "Prop_Shifter_",
		"Propeller_", "Quadrant_", "Throttle_", "Turbo_"]

## Pionowa płyta panelu bocznego (przy burcie, obok fotela): fotele są
## przesunięte do przodu (SEAT_SHIFT), więc płyta też, żeby oparcie nie
## zasłaniało jej tylnej części (jednostki modelu; -0.3 = 0.195 m).
const SIDE_PANEL_SHIFT: Vector3 = Vector3(0.0, 0.0, -0.3)
const SIDE_PANEL_PARTS: PackedStringArray = ["Side_Control_Boards", "Side_Aux_Instruments_Plate",
		"Side_Gauge_Metal_Bezels", "Side_Control_Screws"]
## Konstrukcja kabiny modelu (ściany, dach, ramy okien, podłoga): w kadłubie
## użytkownika (FuselageModel, R75) kabinę ma kadłub, z modelu kokpitu
## zostaje wyposażenie (tablica, pulpit, wolanty, pedały, fotele, konsole).
const SHELL_PARTS: PackedStringArray = ["Center_Windshield_Post", "Floor", "Windshield_Frame", "Windshield_Gaskets",
		"Window_Sill_Edge_Chips", "Windshield_Rivets", "Windscreen_Wipers", "Roof_Upper_Ribs", "Window_Rivets",
		"Cabin_Window_Reinforcements", "Cabin_Window_Outer_Ribs", "Side_Walls", "Roof_Bent_Formers",
		"Corner_Reinforcement", "Cabin_Longitudinal_Stringers", "Sidewall_Formers", "Sidewall_Rivets",
		"Cabin_Window_Sills", "Windshield_Wear", "Roof_Header", "Floor_Tracks", "Roof_Front_Beam", "Roof_Rivet_Rows",
		"Roof_Paint_Wear", "Floor_Corrugations", "Floor_Metal_Scuffs", "Central_Floor_Runners",
		"Floor_Track_Edge_Chips", "Sliding_Window_Rails", "Window_Latches", "Side_Footwell_Stiffeners",
		"Footwell_Rivets"]
## Panel nad wiatrochronem (bezpieczniki, tarcze FAT/SUCTION) obniżony
## o OVERHEAD_DROP_M [m samolotu] pod dach kadłuba (R75: dach 1.26 m, panel
## modelu sięgał 1.51 m; R87: dach 1.62 m, panel z OFFSET 1.62 m). Wierzchołki powyżej OVERHEAD_MIN_Y (model) we
## wspólnych siatkach należą do panelu (tablica główna kończy się niżej).
const OVERHEAD_DROP_M: float = 0.04
const OVERHEAD_MIN_Y: float = 2.38
const OVERHEAD_SHARED_PARTS: PackedStringArray = ["Instruments_Rims", "Instruments_Fasteners", "Placards",
		"Instrument_Glass_and_Dials", "Detailed_Panel_Lettering"]
## Obszar środka tablicy (jednostki modelu) czyszczony z tabliczek i tarcz modelu.
const CENTER_CLEAR: AABB = AABB(Vector3(-0.27, 1.19, -1.515), Vector3(0.54, 0.33, 0.4))
## Tabliczki radiostacji modelu (wysunięte przed tablicę, wisiałyby w powietrzu).
const CENTER_LETTERING: AABB = AABB(Vector3(-0.27, 1.15, -1.45), Vector3(0.54, 0.45, 0.1))
## Dźwignie pulpitu: nazwa elementu CockpitData -> części modelu (%d = 1..4).
const LEVER_PARTS: Dictionary = {
	"throttle_%d": ["Throttle_Engine_%d"],
	"prop_%d": ["Prop_Shifter_%d", "Propeller_Grip_%d"],
	"mixture_%d": ["Mixture_Lever_%d"],
	"turbo_%d": ["Turbo_Lever_%d"],
}
## Wolanty: oś kolumny u podstawy i piasta koła (jednostki modelu, x pilota).
const YOKE_PARTS: PackedStringArray = ["Pilot_Yoke", "Pilot_Yoke_CloseUp", "Copilot_Yoke", "Copilot_Yoke_CloseUp"]
const YOKE_X: float = 0.82
const YOKE_BASE: Vector3 = Vector3(0.0, 0.14, -0.19)
const YOKE_HUB: Vector3 = Vector3(0.0, 1.27, -0.72)
## Trójkąty powyżej tej wysokości (model) należą do koła.
const WHEEL_MIN_Y: float = 1.08
const PEDAL_PARTS: PackedStringArray = ["Rudder_Pedals", "Rudder_Pedal_Grip_Ribs", "Rudder_Pedal_Connections"]
## Środki pedałów w x (model): pilot (-0.97 lewy, -0.63 prawy), drugi pilot.
const PEDAL_X: Array[float] = [-0.97, -0.63, 0.63, 0.97]

## Lico tablicy z tarczami i przełącznikami zastępuje tablica R94 (CockpitR94):
## te części znikają w całości, a wspólne siatki (obręcze, szkła, tabliczki,
## opisy) tracą trójkąty leżące na płaszczyźnie tablicy (R94_CLEAR, układ
## samolotu przed podniesieniem). Osłona tablicy i jej skórzana krawędź zostają.
const R94_PANEL_PARTS: PackedStringArray = ["Main_Instruments_Panel", "Engine_Gauge_Black_Panel",
		"Engine_Gauge_Group_Trim", "Instrument_Mounting_Squares", "Instrument_Screw_Slots", "Panel_Chrome_Trim",
		"Panel_Fine_Scratches", "Panel_Micro_Fasteners", "Panel_Plate_Screws", "Panel_Seams",
		"Aircraft_System_Control_Panel", "Annunciator_Grommets", "Red_Annunciator_Lamps", "Switch_Panels",
		"System_Toggle_Holders", "System_Toggle_Shafts", "Side_Indicator_Boxes", "Gear_Control_Backing",
		"Gear_Control_Handle", "Engine_Secondary_Controls"]
const R94_SHARED_PARTS: PackedStringArray = ["Instrument_Glass_and_Dials", "Instruments_Rims", "Instruments_Fasteners",
		"Placards", "Detailed_Panel_Lettering"]
## Lewy policzek kwadrantu przepustnic zastępuje pulpit R94.
const R94_LEFT_CHEEK_PARTS: PackedStringArray = ["Quadrant_Cheek_Plates", "Quadrant_Cheek_Fasteners"]
const R94_CLEAR: AABB = AABB(Vector3(-0.9, 0.24, -3.50), Vector3(1.8, 0.62, 0.17))

## Kokpit R96 (CockpitR94._build_r96): z modelu zostaje tylko wyposażenie,
## które R96 zawiera w węźle Wyposazenie_Rev2 (te same siatki w tych samych
## miejscach: SCALE, OFFSET, SEAT_SHIFT, SIDE_PANEL_SHIFT). Tablica, pulpit,
## panel sufitowy i osłony są w R96, kabina w kadłubie.
const R96_EQUIPMENT: PackedStringArray = ["Pilot_Yoke", "Copilot_Yoke", "Rudder_Pedal", "Seat_", "Side_"]
## Z płatowcem R101 (FuselageModel.R101_PATH) fotele pilotów ma kabina R97
## autora: fotele Rev2 znikają.
const R101_SEATS: PackedStringArray = ["Seat_"]

## Tablica przyrządów podniesiona do kadłuba R87 (2026-11-29): w R87 tablica
## (R58) sięga 1.04 m, a tablica modelu kończyła się na 0.83 m, więc nad nią
## było widać ok. 20 cm grodzi R54 pod wiatrochronem, a tablica wyglądała na
## „rozjechaną” względem kabiny. Podnoszona jest tylko tablica z osłoną,
## tarczami, przełącznikami i opisami (układ samolotu, płynnie na brzegach);
## pulpit, wolanty, pedały, fotele i panel sufitowy zostają.
const PANEL_LIFT_M: float = 0.21
## Części, których podniesienie nie dotyczy (stoją na podłodze albo w suficie).
const NO_LIFT_PREFIXES: PackedStringArray = ["Seat_", "Overhead_", "Rudder_Pedal", "Pilot_Yoke", "Copilot_Yoke"]


## Podniesienie [m] punktu (układ samolotu): pełne na płaszczyźnie tablicy,
## zero przy podłodze, w kabinie za tablicą i przy burtach.
static func panel_lift(p: Vector3) -> float:
	var w: float = smoothstep(0.12, 0.26, p.y) * (1.0 - smoothstep(1.12, 1.22, p.y))
	w *= smoothstep(-3.62, -3.56, p.z) * (1.0 - smoothstep(-3.36, -3.30, p.z))
	w *= 1.0 - smoothstep(0.90, 0.98, absf(p.x))
	return PANEL_LIFT_M * w


## Kopia siatki z wierzchołkami podniesionymi wg panel_lift (położenie siatki
## w modelu `pos`, jednostki modelu); null, gdy nic się nie zmienia.
static func _lift_mesh(mesh: Mesh, pos: Vector3) -> ArrayMesh:
	var out: ArrayMesh = ArrayMesh.new()
	var moved: bool = false
	for si: int in mesh.get_surface_count():
		var arrays: Array = mesh.surface_get_arrays(si)
		var verts: PackedVector3Array = arrays[Mesh.ARRAY_VERTEX]
		for k: int in verts.size():
			var dy: float = panel_lift(to_aircraft(verts[k] + pos))
			if dy > 0.0005:
				verts[k].y += dy / SCALE
				moved = true
		arrays[Mesh.ARRAY_VERTEX] = verts
		out.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, arrays)
		out.surface_set_material(si, mesh.surface_get_material(si))
	return out if moved else null


const COLORS: Dictionary = {
	# Kabina pilotów B-17F: Dull Dark Green (ciemna, szarozielona z nutą
	# błękitu), nie oliwkowy khaki; ramy jeszcze ciemniejsze.
	"olive": Color(0.16, 0.19, 0.175), "olive_dark": Color(0.105, 0.125, 0.115), "olive_light": Color(0.19, 0.22, 0.205),
	"frame_blue": Color(0.095, 0.11, 0.105), "edge_blue": Color(0.085, 0.095, 0.09), "frame_shadow": Color(0.06, 0.065, 0.062),
	"panel": Color(0.09, 0.09, 0.085), "panel_dark": Color(0.07, 0.07, 0.065), "dash": Color(0.08, 0.08, 0.075),
	"black": Color(0.04, 0.04, 0.04), "rubber": Color(0.03, 0.03, 0.03), "red": Color(0.75, 0.07, 0.05),
	"steel": Color(0.6, 0.6, 0.58), "steel_dark": Color(0.22, 0.22, 0.21), "aluminium": Color(0.7, 0.71, 0.7),
	"brass": Color(0.7, 0.55, 0.25), "cream": Color(0.85, 0.82, 0.7), "white": Color(0.9, 0.9, 0.88),
	"worn": Color(0.42, 0.42, 0.37),
}
const METALLIC: Dictionary = {"steel": 0.8, "steel_dark": 0.6, "aluminium": 0.8, "brass": 0.7}

var root: Node3D
## Części dźwigni po nazwie elementu (np. "throttle_0"): lista MeshInstance3D.
var levers: Dictionary = {}
## Wolanty: [kolumna (Node3D), koło (Node3D)] dla pilota i drugiego pilota.
var yokes: Array = []
## Pedały: 4 węzły w kolejności PEDAL_X.
var pedals: Array[Node3D] = []


static func to_aircraft(p: Vector3) -> Vector3:
	return p * SCALE + OFFSET


static func available() -> bool:
	return ResourceLoader.exists(MODEL_PATH)


## `in_fuselage`: kokpit w kadłubie użytkownika (bez konstrukcji kabiny modelu).
## `r94`: lico tablicy zastępują panele R94 (CockpitR94).
## `r95`: pulpit między fotelami zastępuje pulpit podłogowy R95 (części
## PEDESTAL_PREFIXES z dźwigniami znikają, dźwignie są w R95).
## `r96`: tablicę, pulpit i sufit ma kokpit R96, zostaje R96_EQUIPMENT.
func build(parent: Node3D, in_fuselage: bool = false, r94: bool = false, r95: bool = false, r96: bool = false) -> void:
	var scene: Node3D = (load(MODEL_PATH) as PackedScene).instantiate() as Node3D
	scene.name = "CockpitModel"
	scene.transform = Transform3D(Basis.from_scale(Vector3.ONE * SCALE), OFFSET)
	parent.add_child(scene)
	root = scene
	var mats: Dictionary = {}
	var meshes: Array[Node] = scene.find_children("*", "MeshInstance3D", true, false)
	var yoke_meshes: Array[MeshInstance3D] = []
	var pedal_meshes: Array[MeshInstance3D] = []
	var by_part: Dictionary = {}
	var r101_seats: bool = in_fuselage and FuselageModel.r101_available()
	for n: Node in meshes:
		var mi: MeshInstance3D = n as MeshInstance3D
		var parts: PackedStringArray = String(mi.name).split("__")
		var part: String = parts[0]
		var mat: String = parts[1] if parts.size() > 1 else ""
		if part in HIDDEN_PARTS or mat == "worn" or (r96 and not _starts_with_any(part, R96_EQUIPMENT)) or (in_fuselage and part in SHELL_PARTS) \
				or (r101_seats and _starts_with_any(part, R101_SEATS)) \
				or (r94 and part in R94_PANEL_PARTS) or (r95 and _starts_with_any(part, PEDESTAL_PREFIXES)):
			mi.queue_free()
			continue
		if r94 and part in R94_LEFT_CHEEK_PARTS:
			mi.mesh = filter_mesh(mi, func(c: Vector3) -> bool: return c.x > 0.0)
		if r94 and part in R94_SHARED_PARTS:
			var at: Vector3 = mi.position
			mi.mesh = filter_mesh(mi, func(c: Vector3) -> bool: return not R94_CLEAR.has_point(to_aircraft(c + at)))
		# Środek tablicy oczyszczony pod płytę CockpitClosure._center_panel.
		var clear: AABB = CENTER_LETTERING if part.begins_with("Detailed_Panel_Lettering") or part == "Placards" else CENTER_CLEAR
		if mi.get_aabb().intersects(clear):
			mi.mesh = filter_mesh(mi, func(c: Vector3) -> bool: return not clear.has_point(c))
		# Nity i śruby w ciemnym metalu (jasne kropki zaśmiecały ramy).
		if mat == "steel" and (part.ends_with("Rivets") or part.ends_with("Screws") or part.ends_with("Fasteners")):
			mat = "steel_dark"
		if COLORS.has(mat):
			if not mats.has(mat):
				mats[mat] = _material(mat)
			mi.material_override = mats[mat]
		if part.begins_with("Seat_"):
			mi.position += SEAT_SHIFT
		if part in SIDE_PANEL_PARTS:
			mi.position += SIDE_PANEL_SHIFT
		if _starts_with_any(part, PEDESTAL_PREFIXES):
			mi.position.z += PEDESTAL_SHIFT_Z
		# Panel nad wiatrochronem: w kadłubie R75 dach jest niżej niż w modelu
		# kokpitu (panel sterczał nad dachem); całe bryły "Overhead_" i część
		# wspólnych siatek (ramy, tabliczki, szkła tarcz) nad OVERHEAD_MIN_Y.
		if in_fuselage:
			if part.begins_with("Overhead_"):
				mi.position.y -= OVERHEAD_DROP_M / SCALE
			elif part in OVERHEAD_SHARED_PARTS and mi.get_aabb().end.y > OVERHEAD_MIN_Y:
				mi.mesh = _drop_above(mi.mesh, OVERHEAD_MIN_Y, OVERHEAD_DROP_M / SCALE)
		if in_fuselage and not _starts_with_any(part, NO_LIFT_PREFIXES) and not _starts_with_any(part, PEDESTAL_PREFIXES) \
				and not part in PEDAL_PARTS:
			var lifted: ArrayMesh = _lift_mesh(mi.mesh, mi.position)
			if lifted != null:
				mi.mesh = lifted
		if part in YOKE_PARTS:
			yoke_meshes.append(mi)
		elif part in PEDAL_PARTS:
			pedal_meshes.append(mi)
		else:
			if not by_part.has(part):
				by_part[part] = []
			(by_part[part] as Array).append(mi)
	for key: String in LEVER_PARTS:
		for i: int in 4:
			var list: Array = []
			for pattern: String in LEVER_PARTS[key]:
				list.append_array(by_part.get(pattern % (i + 1), []))
			levers[key % i] = list
	_build_yokes(parent, yoke_meshes)
	_build_pedals(parent, pedal_meshes)
	_rodin_seats(scene, by_part)


## Dwa fotele z Rodin w obrysie zastępowanych części (osobno lewy i prawy:
## siatki modelu mają oba fotele naraz). Przód fotela Rodin (+Z) do przodu (-Z).
static func _rodin_seats(scene: Node3D, by_part: Dictionary) -> void:
	if not ResourceLoader.exists(RODIN_SEAT_PATH):
		return
	var boxes: Array = [null, null]  # x < 0, x > 0
	var old: Array[MeshInstance3D] = []
	for part: String in by_part:
		if not _starts_with_any(part, RODIN_SEAT_REPLACES):
			continue
		for mi: MeshInstance3D in by_part[part]:
			old.append(mi)
			var xf: Transform3D = _in_cockpit(mi, scene)
			for v: Vector3 in mi.mesh.get_faces():
				var p: Vector3 = xf * v
				var k: int = 0 if p.x < 0.0 else 1
				if boxes[k] == null:
					boxes[k] = AABB(p, Vector3.ZERO)
				else:
					boxes[k] = (boxes[k] as AABB).expand(p)
	if boxes[0] == null or boxes[1] == null:
		return
	var scene_seat: PackedScene = load(RODIN_SEAT_PATH) as PackedScene
	for k: int in 2:
		var box: AABB = boxes[k]
		var seat: Node3D = scene_seat.instantiate() as Node3D
		seat.name = "Seat_Rodin_%s" % ("L" if k == 0 else "R")
		# Fotel Rodin: 1.063 wysokości, początek w środku spodu.
		var s: float = box.size.y / 1.063
		seat.transform = Transform3D(Basis(Vector3.UP, PI).scaled(Vector3.ONE * s),
				Vector3(box.get_center().x, box.position.y, box.get_center().z))
		scene.add_child(seat)
	for mi: MeshInstance3D in old:
		mi.visible = false


static func _starts_with_any(s: String, prefixes: PackedStringArray) -> bool:
	for p: String in prefixes:
		if s.begins_with(p):
			return true
	return false


## Kopia siatki z wierzchołkami powyżej `min_y` obniżonymi o `dy`.
static func _drop_above(mesh: Mesh, min_y: float, dy: float) -> ArrayMesh:
	var out: ArrayMesh = ArrayMesh.new()
	for si: int in mesh.get_surface_count():
		var arrays: Array = mesh.surface_get_arrays(si)
		var verts: PackedVector3Array = arrays[Mesh.ARRAY_VERTEX]
		for k: int in verts.size():
			if verts[k].y > min_y:
				verts[k].y -= dy
		arrays[Mesh.ARRAY_VERTEX] = verts
		# Bez LOD/wiązań: zwykła siatka trójkątów z tymi samymi danymi.
		out.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, arrays)
		out.surface_set_material(si, mesh.surface_get_material(si))
	return out


## Przenosi siatkę pod nowego rodzica, zachowując jej położenie w kokpicie.
static func reparent_keep(mi: Node3D, cockpit: Node3D, new_parent: Node3D) -> void:
	var xf: Transform3D = _in_cockpit(mi, cockpit)
	mi.owner = null
	mi.get_parent().remove_child(mi)
	new_parent.add_child(mi)
	mi.transform = _in_cockpit(new_parent, cockpit).affine_inverse() * xf


static func _in_cockpit(n: Node3D, cockpit: Node3D) -> Transform3D:
	var xf: Transform3D = Transform3D.IDENTITY
	var cur: Node = n
	while cur != null and cur != cockpit:
		xf = (cur as Node3D).transform * xf
		cur = cur.get_parent()
	return xf


func _build_yokes(cockpit: Node3D, list: Array[MeshInstance3D]) -> void:
	for side: float in [-1.0, 1.0]:
		var column: Node3D = Node3D.new()
		column.name = "YokeColumn%s" % ("L" if side < 0 else "R")
		column.position = to_aircraft(Vector3(side * YOKE_X, YOKE_BASE.y, YOKE_BASE.z))
		cockpit.add_child(column)
		var wheel: Node3D = Node3D.new()
		wheel.name = "Wheel"
		wheel.position = to_aircraft(Vector3(side * YOKE_X, YOKE_HUB.y, YOKE_HUB.z)) - column.position
		column.add_child(wheel)
		for mi: MeshInstance3D in list:
			if signf(mi.get_aabb().get_center().x) != side:
				continue
			var xf: Transform3D = _in_cockpit(mi, cockpit)
			var wheel_mesh: ArrayMesh = filter_mesh(mi, func(c: Vector3) -> bool: return c.y > WHEEL_MIN_Y)
			var col_mesh: ArrayMesh = filter_mesh(mi, func(c: Vector3) -> bool: return c.y <= WHEEL_MIN_Y)
			for pair: Array in [[col_mesh, column], [wheel_mesh, wheel]]:
				if (pair[0] as ArrayMesh).get_surface_count() == 0:
					continue
				var part: MeshInstance3D = MeshInstance3D.new()
				part.mesh = pair[0]
				part.material_override = mi.material_override
				part.name = String(mi.name)
				(pair[1] as Node3D).add_child(part)
				part.transform = _in_cockpit(pair[1], cockpit).affine_inverse() * xf
			mi.queue_free()
		yokes.append([column, wheel])


func _build_pedals(cockpit: Node3D, list: Array[MeshInstance3D]) -> void:
	for k: int in PEDAL_X.size():
		var pedal: Node3D = Node3D.new()
		pedal.name = "Pedal%d" % k
		cockpit.add_child(pedal)
		pedals.append(pedal)
		for mi: MeshInstance3D in list:
			var x0: float = PEDAL_X[k]
			var m: ArrayMesh = filter_mesh(mi, func(c: Vector3) -> bool: return absf(c.x - x0) < 0.17)
			if m.get_surface_count() == 0:
				continue
			var part: MeshInstance3D = MeshInstance3D.new()
			part.mesh = m
			part.material_override = mi.material_override
			pedal.add_child(part)
			part.transform = _in_cockpit(mi, cockpit)
	for mi: MeshInstance3D in list:
		mi.queue_free()


## Nowa siatka z trójkątów, których środek (układ siatki) spełnia `keep`.
static func filter_mesh(mi: MeshInstance3D, keep: Callable) -> ArrayMesh:
	var out: ArrayMesh = ArrayMesh.new()
	for s: int in mi.mesh.get_surface_count():
		var arr: Array = mi.mesh.surface_get_arrays(s)
		var verts: PackedVector3Array = arr[Mesh.ARRAY_VERTEX]
		var normals: PackedVector3Array = arr[Mesh.ARRAY_NORMAL] if arr[Mesh.ARRAY_NORMAL] != null else PackedVector3Array()
		var uvs: PackedVector2Array = arr[Mesh.ARRAY_TEX_UV] if arr[Mesh.ARRAY_TEX_UV] != null else PackedVector2Array()
		var idx: PackedInt32Array = arr[Mesh.ARRAY_INDEX] if arr[Mesh.ARRAY_INDEX] != null else PackedInt32Array()
		if idx.is_empty():
			idx.resize(verts.size())
			for i: int in verts.size():
				idx[i] = i
		var kept: PackedInt32Array = PackedInt32Array()
		for t: int in idx.size() / 3:
			var a: int = idx[3 * t]
			var b: int = idx[3 * t + 1]
			var c: int = idx[3 * t + 2]
			if keep.call((verts[a] + verts[b] + verts[c]) / 3.0):
				kept.append_array([a, b, c])
		if kept.is_empty():
			continue
		var na: Array = []
		na.resize(Mesh.ARRAY_MAX)
		na[Mesh.ARRAY_VERTEX] = verts
		if not normals.is_empty():
			na[Mesh.ARRAY_NORMAL] = normals
		if not uvs.is_empty():
			na[Mesh.ARRAY_TEX_UV] = uvs
		na[Mesh.ARRAY_INDEX] = kept
		out.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, na)
		out.surface_set_material(out.get_surface_count() - 1, mi.get_active_material(s))
	return out


static func _material(name: String) -> StandardMaterial3D:
	var m: StandardMaterial3D = StandardMaterial3D.new()
	m.albedo_color = COLORS[name]
	m.metallic = METALLIC.get(name, 0.1)
	m.roughness = 0.4 if METALLIC.has(name) else 0.75
	if name == "red":
		m.roughness = 0.5
	return m
