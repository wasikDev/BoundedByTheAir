## Kokpit w grafice wnętrza: tarcze przyrządów ze wskazówkami sterowanymi
## przez FlightInstruments i elementy sterujące (dźwignie, przełączniki,
## przyciski, pokrętła) pokazujące stan ControlInputs. Wybór elementu
## celownikiem: `pick()` liczy przecięcie promienia ze sferami elementów
## (bez fizyki, w układzie samolotu).
class_name Cockpit
extends Node3D

const FACE_COLOR: Color = Color(0.06, 0.06, 0.06)
const MARK_COLOR: Color = Color(0.97, 0.96, 0.9)
const NEEDLE_COLOR: Color = Color(1.0, 1.0, 0.95)
## Modele przyrządów z kompletu R75: promień tarczy i płaszczyzna płyty
## obudowy (przód emaliowanej płyty) w jednostkach modelu; zasięg widoczności.
const MODEL_DIAL_R: float = 0.0367
const MODEL_PANEL_Z: float = 0.004
const MODEL_VISIBLE_M: float = 8.0

var data: CockpitData
## Dla każdego przyrządu: lista węzłów obracanych (wskazówki) itd.
var _needles: Array = []
var _control_nodes: Array[Node3D] = []
var _lamp_mats: Array[StandardMaterial3D] = []
var _model_glass: StandardMaterial3D = null
## Tarcze z kompletu: matowa czerń i farba fluorescencyjna (podziałki, cyfry,
## wskazówki) świecąca zielonkawo w świetle lamp UV nad tablicą (B-17F:
## „black light”). Wspólne dla wszystkich przyrządów, jasność w set_panel_glow.
var _dial_mats: Dictionary = {}
## Świecenie farby bez lamp (dzienne światło na białej farbie) i z lampami.
var _glow: float = -1.0
const LUME_BASE: float = 0.35
const LUME_UV: float = 1.6
const LUME_COLOR: Color = Color(0.62, 1.0, 0.68)
## Szkło przyrządów z kompletu: false = materiał z pliku (decyzja użytkownika
## 2026-11-26: przygaszone szkło lepsze niż z pliku), true = przygaszone szkło.
const TAME_MODEL_GLASS: bool = true
var hovered: int = -1
## Wolanty (kolumna wychyla się sterem wysokości, koło obraca lotkami)
## i pedały steru kierunku: [kolumna, koło, pedał L, pedał P] na pilota.
var _yokes: Array = []
## Model kokpitu użytkownika (CockpitData.model_path), jeśli jest.
var model: CockpitModel
## Panele R94 (tablica, pulpit, sufit), gdy kokpit stoi w kadłubie użytkownika.
var r94: CockpitR94 = null

## Kolumny wolantów (podstawa na podeście pilota) i pedałów, układ samolotu.
## Piasta wolantu ~0.48 m pod okiem pilota i ~0.5 m przed nim.
## HIST-TODO: wymiary wolantu i skoki sterów wg instrukcji B-17F.
const YOKE_X: Array[float] = [-0.45, 0.45]
const YOKE_BASE: Vector3 = Vector3(0.0, CockpitCabin.DECK_Y, -5.25)
## Cały kokpit (tablica, pulpit, wolanty, pedały, panele, przyrządy)
## przesunięty do przodu pod wiatrochron skorupy (tools/build_hull_shell.py:
## dolna krawędź szyby przy z -4.06, osłona tablicy kończyła się 0.37 m za
## nią). Dane (cockpit.tres) zostają w starym układzie; stanowiska pilotów,
## kolizje kabiny (interior.tres) i fotele R97 (FuselageModel) przesunięte
## o to samo. W górę o 0.30 m: dolna krawędź wiatrochronu według planu 1:72
## i rysunku Boeinga leży na ok. 1.3 m (skorupa), pokład pilotów, fotele,
## tablica i stery razem z nią (FuselageModel.lift_cockpit). Przyrządy
## nawigatora z danych kokpitu (w nosie, przed NOSE_DATA_Z) zostają na miejscu.
const SHIFT: Vector3 = Vector3(0.0, 0.30, -0.30)
const NOSE_DATA_Z: float = -3.95
## Fotele pilotów (R97) i stanowiska pilot/copilot w interior.tres wyżej
## od pokładu o tyle: oczy ok. 15 cm nad osłoną tablicy.
const SEAT_LIFT: float = 0.15
const YOKE_HEIGHT: float = 0.80
const PEDAL_Z: float = -5.30
const COLUMN_TRAVEL_RAD: float = 0.17
const WHEEL_TRAVEL_RAD: float = 1.2
const PEDAL_TRAVEL_M: float = 0.07


func build(p_data: CockpitData, interior: InteriorData = null) -> void:
	data = p_data
	name = "Cockpit"
	position = SHIFT
	var in_fuselage_model: bool = interior != null and interior.fuselage_model_path != "" \
			and data.model_path != "" and ResourceLoader.exists(data.model_path)
	data = _engineer_data(data)
	if in_fuselage_model:
		# Tablica podniesiona do kadłuba R87 (CockpitModel.panel_lift): tarcze,
		# przełączniki i ramki razem z nią. Na kopii danych (zasób jest wspólny).
		data = _lifted_data(p_data)
	if data.model_path != "" and ResourceLoader.exists(data.model_path):
		# Model użytkownika: kabina, tablica, pulpit i wolanty z modelu,
		# szyby i dach domyka CockpitClosure; ruchome części z modelu.
		# W kadłubie użytkownika (InteriorData.fuselage_model_path) kabinę,
		# szyby i dach ma kadłub: z modelu i domknięcia tylko wyposażenie.
		var in_fuselage: bool = interior != null and interior.fuselage_model_path != ""
		var use_r94: bool = in_fuselage and CockpitR94.available()
		var use_r96: bool = in_fuselage and CockpitR94.r96_available()
		var use_r95: bool = use_r94 and (use_r96 or CockpitR94.floor_available())
		model = CockpitModel.new()
		model.build(self, in_fuselage, use_r94, use_r95, use_r96)
		CockpitClosure.build(self, interior, in_fuselage, use_r94, use_r95)
		if use_r94:
			r94 = CockpitR94.new()
			r94.build(self, data.panel_center.y)
			_r94_data()
		for k: int in model.yokes.size():
			_yokes.append([model.yokes[k][0], model.yokes[k][1], model.pedals[2 * k], model.pedals[2 * k + 1], 0.0])
	else:
		CockpitCabin.build(self, interior)
		_build_pedestal()
		for x: float in YOKE_X:
			_yokes.append(_build_yoke(x))
	# Ramki grup przyrządów (np. obroty i doładowanie 2 x 4).
	for f: int in data.frames.size():
		var fr: Vector4 = data.frames[f]
		var fm: StandardMaterial3D = StandardMaterial3D.new()
		fm.albedo_color = data.frame_colors[f] if f < data.frame_colors.size() else Color(0.85, 0.85, 0.8)
		var z: float = data.panel_center.z + 0.5 * data.panel_size.z + 0.002
		var w: float = 0.006
		_add_box(self, Vector3(fr.x, fr.y + 0.5 * fr.w, z), Vector3(fr.z, w, 0.004), fm, "FrameT%d" % f)
		_add_box(self, Vector3(fr.x, fr.y - 0.5 * fr.w, z), Vector3(fr.z, w, 0.004), fm, "FrameB%d" % f)
		_add_box(self, Vector3(fr.x - 0.5 * fr.z, fr.y, z), Vector3(w, fr.w, 0.004), fm, "FrameL%d" % f)
		_add_box(self, Vector3(fr.x + 0.5 * fr.z, fr.y, z), Vector3(w, fr.w, 0.004), fm, "FrameR%d" % f)
	for inst: InstrumentData in data.instruments:
		_needles.append(_build_instrument(inst))
	for c: CockpitControlData in data.controls:
		_control_nodes.append(_build_control(c))
	_keep_under_roof()


## Części kokpitu przy dachu kabiny (panel sufitowy R96) nie idą w górę z
## SHIFT.y: dach skorupy został na miejscu.
const ROOF_PARTS: PackedStringArray = ["Pulpit_nad_pilotami"]
const ROOF_DATA_Y: float = 1.4
## Panel sufitowy dosunięty do dachu (między okna dachowe, jak na zdjęciach).
const ROOF_RAISE: float = 0.05


func _keep_under_roof() -> void:
	for nm: String in ROOF_PARTS:
		var n: Node3D = find_child(nm, true, false) as Node3D
		if n == null:
			continue
		var up: Transform3D = Transform3D.IDENTITY
		var cur: Node = n.get_parent()
		while cur != null and cur != self:
			if cur is Node3D:
				up = (cur as Node3D).transform * up
			cur = cur.get_parent()
		var own: Transform3D = up * n.transform
		own.origin.y += ROOF_RAISE - SHIFT.y
		n.transform = up.affine_inverse() * own


## Dane kokpitu pod tablicę R94 (na kopii z _lifted_data): tarcze lica tablicy
## mają wskazówki w modelu R94 (CockpitR94.update), więc ich przyrządy znikają;
## horyzont i żyrokompas z kompletu przechodzą na tarcze ATT i GYRO. Przełączniki
## z uchwytem w R94 stają w jego miejscu; pozostałe z lica tablicy (iskrowniki,
## akumulatory, chłodnice, podwozie, klapy...) przechodzą na listwy pod tablicą,
## po obu stronach pulpitu, w kolejności jak na starej tablicy.
func _r94_data() -> void:
	if CockpitR94.r96_available():
		# Tablica R96 stoi tam, gdzie ustawił ją autor (o ~1 cm wyżej).
		data.panel_center.y = r94.panel_center().y
	var keep: Array[InstrumentData] = []
	for inst: InstrumentData in data.instruments:
		if CockpitR94.r96_available() and inst.position.y > R96_OVERHEAD_MIN_Y:
			# Panel nad wiatrochronem (FAT, SUCTION) zastępuje sufit R96
			# z mostkiem VOLTS / SUCTION / AMPS (CockpitR94.OVERHEAD_NEEDLES).
			continue
		if CockpitR94.KIT_SLOTS.has(inst.name):
			var slot: String = CockpitR94.KIT_SLOTS[inst.name]
			inst.position = r94.dial_position(slot) + Vector3(0.0, 0.0, 0.002)
			inst.radius_m = r94.dial_radius(slot) * 0.97
			keep.append(inst)
		elif not _on_main_panel(inst.position):
			keep.append(inst)
	data.instruments = keep
	var sides: Array = [[], []]
	for c: CockpitControlData in data.controls:
		var h: MeshInstance3D = r94.control_node(String(c.name))
		var lv: Array = r94.lever(String(c.name))
		if not lv.is_empty():
			c.position = _r95_grip_position(lv, 0.5)
		elif String(c.name).begins_with("turbo_") and r94.floor_pedestal != null:
			# Dźwignie turbo (R95 ich nie ma): rząd przed przednią krawędzią
			# płyty pulpitu, pod tablicą.
			c.position = Vector3(c.position.x, R95_TURBO_Y, R95_TURBO_Z)
		elif c.name == &"elevator_trim" and r94.floor_pedestal != null:
			# Koło trymera przy lewym boku pulpitu R95 (szerszego niż model).
			c.position.x = -R95_TRIM_X
		elif h != null:
			c.position = CockpitModel._in_cockpit(h, self).origin
		elif _on_main_panel(c.position):
			(sides[0 if c.position.x < 0.0 else 1] as Array).append(c)
	var y: float = data.panel_center.y - 0.5 * CockpitR94.PANEL_SIZE.y - R94_STRIP_DROP_M
	var strip: StandardMaterial3D = StandardMaterial3D.new()
	strip.albedo_color = Color(0.03, 0.03, 0.028)
	strip.roughness = 0.6
	for k: int in 2:
		var list: Array = sides[k]
		list.sort_custom(func(a: CockpitControlData, b: CockpitControlData) -> bool: return a.position.x < b.position.x)
		var sgn: float = -1.0 if k == 0 else 1.0
		var pitch: float = minf(R94_STRIP_PITCH_M, (R94_STRIP_X.y - R94_STRIP_X.x) / maxf(list.size() - 1, 1))
		# Od pulpitu na zewnątrz: lewa listwa od prawej, prawa od lewej.
		for i: int in list.size():
			var c: CockpitControlData = list[i]
			var j: int = list.size() - 1 - i if k == 0 else i
			c.position = Vector3(sgn * (R94_STRIP_X.x + j * pitch), y, CockpitR94.PANEL_FACE_Z + 0.008)
		if not list.is_empty():
			var x1: float = R94_STRIP_X.x + (list.size() - 1) * pitch
			_add_box(self, Vector3(sgn * 0.5 * (R94_STRIP_X.x + x1), y - 0.012, CockpitR94.PANEL_FACE_Z - 0.002),
					Vector3(x1 - R94_STRIP_X.x + 0.04, 0.07, 0.008), strip, "R94SwitchStrip%d" % k)


## Przyrządy powyżej tej wysokości (panel nad wiatrochronem) znikają w R96.
const R96_OVERHEAD_MIN_Y: float = 1.3
## Koło trymera steru wysokości: odległość od osi przy pulpicie R95.
const R95_TRIM_X: float = 0.23
## Rząd dźwigni turbo przed pulpitem R95 (wysokość gałki, z).
const R95_TURBO_Y: float = 0.41
const R95_TURBO_Z: float = -3.37


## Rękojeść dźwigni R95 (układ kokpitu) przy położeniu t = 0..1.
func _r95_grip_position(lv: Array, t: float) -> Vector3:
	var pivot: Node3D = lv[0]
	var grip: Node3D = lv[1]
	var a: float = deg_to_rad(lerpf(float(lv[2]), float(lv[3]), t))
	var px: Transform3D = CockpitModel._in_cockpit(pivot.get_parent(), self) * Transform3D(Basis(Vector3.RIGHT, a), pivot.position)
	return px * grip.position


## Listwy przełączników pod tablicą R94: odległość pod dolną krawędzią
## tablicy, zakres |x| (od pulpitu do burty) i największy odstęp.
const R94_STRIP_DROP_M: float = 0.03
const R94_STRIP_X: Vector2 = Vector2(0.24, 0.84)
const R94_STRIP_PITCH_M: float = 0.034


func _on_main_panel(p: Vector3) -> bool:
	return absf(p.z - CockpitR94.PANEL_FACE_Z) < 0.03 and absf(p.x) < 0.88 \
			and absf(p.y - data.panel_center.y) < 0.5 * CockpitR94.PANEL_SIZE.y + 0.12


## Panel mechanika (przyrządy i przełączniki "eng_" w danych, tablica
## w szczegółach wnętrza) stoi za pokładem pilotów: idzie w górę razem
## z pokładem (FuselageModel.ENGINEER_BOX), ale nie do przodu z kokpitem.
## Bez tego żywe tarcze wisiały 0.30 m przed tablicą.
const ENGINEER_PREFIX: String = "eng_"


static func _engineer_data(src: CockpitData) -> CockpitData:
	var d: CockpitData = src.duplicate(true) as CockpitData
	var back: Vector3 = Vector3(0.0, 0.0, -SHIFT.z)
	for inst: InstrumentData in d.instruments:
		if String(inst.name).begins_with(ENGINEER_PREFIX):
			inst.position += back
	for c: CockpitControlData in d.controls:
		if String(c.name).begins_with(ENGINEER_PREFIX):
			c.position += back
	return d


static func _lifted_data(src: CockpitData) -> CockpitData:
	var d: CockpitData = src.duplicate(true) as CockpitData
	for inst: InstrumentData in d.instruments:
		inst.position.y += CockpitModel.panel_lift(inst.position)
	for c: CockpitControlData in d.controls:
		c.position.y += CockpitModel.panel_lift(c.position)
	for f: int in d.frames.size():
		var fr: Vector4 = d.frames[f]
		fr.y += CockpitModel.panel_lift(Vector3(fr.x, fr.y, d.panel_center.z))
		d.frames[f] = fr
	d.panel_center.y += CockpitModel.panel_lift(d.panel_center)
	return d


## Łączy nieruchome siatki kokpitu (obudowy i tarcze przyrządów, tablica,
## pulpit) w paczki na materiał (StaticBatcher, te same farby z różnych
## plików przyrządów jako jeden materiał). Zostają osobno: wskazówki
## i ich osie, elementy sterujące, wolanty, pedały, lampki.
func batch_static() -> int:
	var exclude: Array = []
	for list: Array in _needles:
		for v: Variant in list:
			if v is Node3D or v is Material:
				exclude.append(v)
	for n: Node3D in _control_nodes:
		exclude.append(n)
	for y: Array in _yokes:
		for v: Variant in y:
			if v is Node3D:
				exclude.append(v)
	for m: StandardMaterial3D in _lamp_mats:
		exclude.append(m)
	if r94 != null:
		# Tablica, pulpity i sufit R94–R96 mają ruchome wskazówki, dźwignie,
		# przełączniki i podświetlenie (CockpitR94.update / set_glow): całe
		# zostają osobno.
		for part: Node3D in [r94.panel, r94.pedestal, r94.overhead, r94.floor_pedestal]:
			if part != null:
				exclude.append(part)
		var r96: Node = get_node_or_null(^"R96Cockpit")
		if r96 != null:
			exclude.append(r96)
	if model != null:
		for y: Array in model.yokes:
			exclude.append_array(y)
		for p: Node3D in model.pedals:
			exclude.append(p)
		for parts: Array in model.levers.values():
			exclude.append_array(parts)
	return StaticBatcher.merge(self, exclude, Callable(), true, true).size()


## Pulpit B-17F między pilotami: wyższy stopień (przepustnice) przy tablicy,
## niższy (obroty, mieszanka, pokrętło turbo) bliżej pilotów, korpus do podłogi
## przejścia. Wymiary górnego stopnia z CockpitData.pedestal_*.
func _build_pedestal() -> void:
	var body: StandardMaterial3D = StandardMaterial3D.new()
	body.albedo_color = Color(0.07, 0.07, 0.065)
	body.roughness = 0.55
	body.metallic = 0.3
	var plate: StandardMaterial3D = StandardMaterial3D.new()
	plate.albedo_color = Color(0.16, 0.16, 0.15)
	plate.metallic = 0.6
	plate.roughness = 0.35
	var c: Vector3 = data.pedestal_center
	var sz: Vector3 = data.pedestal_size
	var top: float = c.y + 0.5 * sz.y
	var front: float = c.z - 0.5 * sz.z
	var back: float = c.z + 0.5 * sz.z
	# Górny stopień (przepustnice).
	_add_box(self, c, sz, body, "Pedestal")
	# Dolny stopień: szerszy, 0.1 m niżej, od tyłu górnego do 0.22 m za nim.
	var low_top: float = top - 0.10
	var low: Vector3 = Vector3(c.x, low_top - 0.06, back + 0.11)
	_add_box(self, low, Vector3(sz.x + 0.1, 0.12, 0.22), body, "PedestalLow")
	# Korpus do podłogi przejścia (między podestami).
	var stand_top: float = minf(c.y - 0.5 * sz.y, low_top - 0.12)
	_add_box(self, Vector3(c.x, 0.5 * (stand_top + CockpitCabin.FLOOR_Y), 0.5 * (front + back + 0.2)),
			Vector3(sz.x + 0.06, stand_top - CockpitCabin.FLOOR_Y, back + 0.2 - front), body, "PedestalStand")
	# Prowadnice dźwigni (szczeliny) na obu stopniach.
	for k: int in 5:
		_add_box(self, Vector3(-0.1 + 0.05 * k, top + 0.003, c.z), Vector3(0.012, 0.006, sz.z * 0.85), plate, "Gate%d" % k)
	for k: int in 4:
		for side: float in [-1.0, 1.0]:
			var x: float = side * (0.045 + 0.04 * k)
			_add_box(self, Vector3(x, low_top + 0.003, low.z - 0.01), Vector3(0.008, 0.006, 0.16), plate, "LowGate")
	# Tabliczki jak na zdjęciu kokpitu: THROTTLE na tylnej ścianie górnego
	# stopnia, PROP / MIXTURE na dolnym.
	var placard: StandardMaterial3D = StandardMaterial3D.new()
	placard.albedo_color = Color(0.22, 0.33, 0.58)
	_add_box(self, Vector3(c.x, top - 0.035, back + 0.003), Vector3(0.22, 0.045, 0.004), placard, "ThrottlePlacard")
	_label(self, "CLOSED  THROTTLE  OPEN", Vector3(c.x, top - 0.035, back + 0.006), 0.0075)
	var lp: Vector3 = Vector3(c.x, low_top - 0.04, low.z + 0.111)
	_add_box(self, lp, Vector3(0.36, 0.035, 0.004), plate, "LowPlacard")
	_label(self, "HIGH RPM  PROP     MIXTURE  RICH", lp + Vector3(0, 0, 0.003), 0.0062)


func update_view(instruments: FlightInstruments, controls: ControlInputs) -> void:
	if r94 != null:
		r94.update(instruments)
	for i: int in data.instruments.size():
		_update_instrument(data.instruments[i], _needles[i], instruments)
	for i: int in data.controls.size():
		_update_control(data.controls[i], _control_nodes[i], controls.get_value(data.controls[i].binding), i == hovered)
	for y: Array in _yokes:
		(y[0] as Node3D).rotation.x = clampf(controls.elevator, -1.0, 1.0) * COLUMN_TRAVEL_RAD
		(y[1] as Node3D).rotation.z = -clampf(controls.aileron, -1.0, 1.0) * WHEEL_TRAVEL_RAD
		var r: float = clampf(controls.rudder, -1.0, 1.0) * PEDAL_TRAVEL_M
		(y[2] as Node3D).position.z = y[4] + r
		(y[3] as Node3D).position.z = y[4] - r


func _build_yoke(x: float) -> Array:
	var od: StandardMaterial3D = StandardMaterial3D.new()
	od.albedo_color = Color(0.27, 0.29, 0.17)
	od.roughness = 0.6
	var black: StandardMaterial3D = StandardMaterial3D.new()
	black.albedo_color = Color(0.05, 0.05, 0.05)
	black.metallic = 0.3
	black.roughness = 0.35
	var metal: StandardMaterial3D = StandardMaterial3D.new()
	metal.albedo_color = Color(0.1, 0.1, 0.1)
	metal.metallic = 0.5
	metal.roughness = 0.45
	var column: Node3D = Node3D.new()
	column.name = "Yoke%+d" % signi(int(x * 10))
	column.position = Vector3(x, YOKE_BASE.y, YOKE_BASE.z)
	add_child(column)
	# Kolumna: oliwkowa rura z osłoną u dołu (jak na zdjęciu).
	var col_mesh: CylinderMesh = CylinderMesh.new()
	col_mesh.top_radius = 0.038
	col_mesh.bottom_radius = 0.045
	col_mesh.height = YOKE_HEIGHT
	_add_mesh(column, col_mesh, Vector3(0, 0.5 * YOKE_HEIGHT, 0), Vector3.ZERO, od, "Column")
	var boot: CylinderMesh = CylinderMesh.new()
	boot.top_radius = 0.05
	boot.bottom_radius = 0.07
	boot.height = 0.18
	_add_mesh(column, boot, Vector3(0, 0.09, 0), Vector3.ZERO, od, "Boot")
	var wheel: Node3D = Node3D.new()
	wheel.name = "Wheel"
	wheel.position = Vector3(0.0, YOKE_HEIGHT, 0.04)
	column.add_child(wheel)
	# Wolant: okrągła piasta, poprzeczka i dolny łuk (pół koła) z uchwytami.
	var hub: SphereMesh = SphereMesh.new()
	hub.radius = 0.055
	hub.height = 0.09
	_add_mesh(wheel, hub, Vector3(0, 0, 0.02), Vector3.ZERO, black, "Hub")
	var bar: CylinderMesh = CylinderMesh.new()
	bar.top_radius = 0.012
	bar.bottom_radius = 0.012
	bar.height = 0.44
	_add_mesh(wheel, bar, Vector3(0, 0, 0.01), Vector3(0, 0, PI * 0.5), metal, "Bar")
	var rim_r: float = 0.21
	var segs: int = 14
	for k: int in segs:
		var a0: float = PI * float(k) / segs
		var a1: float = PI * float(k + 1) / segs
		var p0: Vector3 = Vector3(cos(a0) * rim_r, -sin(a0) * rim_r, 0.01)
		var p1: Vector3 = Vector3(cos(a1) * rim_r, -sin(a1) * rim_r, 0.01)
		var seg: CylinderMesh = CylinderMesh.new()
		seg.top_radius = 0.014
		seg.bottom_radius = 0.014
		seg.height = p0.distance_to(p1) + 0.004
		var mid: Vector3 = 0.5 * (p0 + p1)
		var ang: float = atan2(p1.y - p0.y, p1.x - p0.x) - PI * 0.5
		_add_mesh(wheel, seg, mid, Vector3(0, 0, ang), black, "Rim%d" % k)
	for sx: float in [-1.0, 1.0]:
		var grip: CylinderMesh = CylinderMesh.new()
		grip.top_radius = 0.019
		grip.bottom_radius = 0.019
		grip.height = 0.09
		_add_mesh(wheel, grip, Vector3(sx * rim_r, -0.045, 0.01), Vector3.ZERO, black, "Grip")
		# Ramiona od piasty do uchwytów (jak na zdjęciu).
		var spoke: CylinderMesh = CylinderMesh.new()
		spoke.top_radius = 0.01
		spoke.bottom_radius = 0.01
		spoke.height = rim_r * 1.05
		_add_mesh(wheel, spoke, Vector3(sx * rim_r * 0.5, -0.05, 0.012), Vector3(0, 0, sx * (PI * 0.5 - 0.45)), metal, "Spoke")
	var pedals: Array[Node3D] = []
	for sx: float in [-1.0, 1.0]:
		var pedal: Node3D = Node3D.new()
		pedal.position = Vector3(x + sx * 0.13, YOKE_BASE.y + 0.12, PEDAL_Z)
		pedal.rotation.x = -0.5
		add_child(pedal)
		_add_box(pedal, Vector3.ZERO, Vector3(0.1, 0.22, 0.02), metal, "Pedal")
		pedals.append(pedal)
	return [column, wheel, pedals[0], pedals[1], PEDAL_Z]


## Indeks elementu trafionego promieniem (układ samolotu) albo -1.
## Zasięg ręki z oka (także na stojąco za fotelami) i stożek tolerancji
## celownika (małe gałki i dźwignie łapie się bez celowania co do piksela).
const PICK_REACH_M: float = 1.9
const PICK_CONE: float = 0.012


func pick(origin: Vector3, dir: Vector3, max_distance: float = PICK_REACH_M) -> int:
	# Promień w układzie kokpitu (węzeł przesunięty o SHIFT).
	origin = transform.affine_inverse() * origin
	dir = transform.basis.inverse() * dir
	# Z trafionych (sfera uchwytu + stożek) ten najbliżej osi celownika
	# (kąt), nie najbliższy oku: z wysokiego fotela sfery sąsiadów na
	# panelach bocznych leżą na linii wzroku przed celem.
	var best: int = -1
	var best_a: float = INF
	for i: int in data.controls.size():
		var c: CockpitControlData = data.controls[i]
		# Aktualne położenie uchwytu (dźwignie przesuwają się z wartością).
		var pos: Vector3 = _control_nodes[i].position if i < _control_nodes.size() else c.position
		var to: Vector3 = pos - origin
		var t: float = to.dot(dir)
		if t <= 0.0 or t > max_distance:
			continue
		var off: float = (to - dir * t).length()
		if off <= c.pick_radius_m + PICK_CONE * t and off / t < best_a:
			best = i
			best_a = off / t
	return best


# --- przyrządy -------------------------------------------------------------

static func dial_basis(facing: Vector3) -> Basis:
	var z: Vector3 = facing.normalized()
	var x: Vector3 = Vector3.UP.cross(z).normalized()
	return Basis(x, z.cross(x), z)


func _build_instrument(inst: InstrumentData) -> Array:
	var root: Node3D = Node3D.new()
	root.name = String(inst.name)
	root.transform = Transform3D(dial_basis(inst.facing), inst.position)
	if inst.position.z < NOSE_DATA_Z:
		root.position -= SHIFT
	elif inst.position.y > ROOF_DATA_Y:
		# Na panelu sufitowym (_keep_under_roof).
		root.position.y += ROOF_RAISE - SHIFT.y
	add_child(root)
	var r: float = inst.radius_m
	if inst.style == InstrumentData.Style.LAMP:
		var lamp: MeshInstance3D = MeshInstance3D.new()
		var sm: SphereMesh = SphereMesh.new()
		sm.radius = r
		sm.height = 2.0 * r
		lamp.mesh = sm
		var lm: StandardMaterial3D = StandardMaterial3D.new()
		lm.albedo_color = inst.color.darkened(0.7)
		lm.emission = inst.color
		lamp.material_override = lm
		root.add_child(lamp)
		_lamp_mats.append(lm)
		_label(root, inst.title, Vector3(0.0, -r - 0.012, 0.002), 0.012)
		return [lm]
	if inst.model_path != "" and ResourceLoader.exists(inst.model_path):
		return _build_model_instrument(root, inst)
	var face: MeshInstance3D = MeshInstance3D.new()
	var cyl: CylinderMesh = CylinderMesh.new()
	cyl.top_radius = r
	cyl.bottom_radius = r
	cyl.height = 0.004
	cyl.radial_segments = 32
	face.mesh = cyl
	face.rotation = Vector3(PI * 0.5, 0.0, 0.0)
	var fm: StandardMaterial3D = StandardMaterial3D.new()
	fm.albedo_color = FACE_COLOR
	face.material_override = fm
	root.add_child(face)
	root.add_child(_marks_mesh(inst))
	if inst.bezel:
		_bezel(root, r)
	# Czytelność: cyfry i wskazówki skalowane do tarczy. Duże wartości
	# (obroty, wznoszenie) skrócone do setek, jak na oryginalnych tarczach.
	var div: float = 1.0
	for v: float in inst.labels:
		if absf(v) >= 1000.0:
			div = 100.0
	var title: String = inst.title + (" x100" if div > 1.0 else "")
	_label(root, title, Vector3(0.0, -0.27 * r, 0.004), 0.13 * r)
	var nodes: Array = []
	match inst.style:
		InstrumentData.Style.SWEEP:
			var step: int = 2 if inst.labels.size() > 5 else 1
			for i: int in range(0, inst.labels.size(), step):
				var v: float = inst.labels[i]
				var a: float = deg_to_rad(_angle(inst, v))
				_label(root, _num(v / div), Vector3(sin(a), cos(a), 0.0) * 0.6 * r + Vector3(0, 0, 0.004), 0.27 * r)
			nodes.append(_needle(root, r * 0.85, 0.09 * r, NEEDLE_COLOR))
		InstrumentData.Style.WRAP:
			var texts: PackedStringArray = inst.dial_texts
			if texts.is_empty():
				var n: int = 12 if is_equal_approx(inst.per_rev[0], 12.0) else 10
				for k: int in n:
					texts.append(str(12 if n == 12 and k == 0 else k))
			for k: int in texts.size():
				var a2: float = TAU * k / texts.size()
				_label(root, texts[k], Vector3(sin(a2), cos(a2), 0.0) * 0.62 * r + Vector3(0, 0, 0.004), 0.27 * r)
			for j: int in inst.per_rev.size():
				nodes.append(_needle(root, r * (0.85 - 0.3 * j), (0.08 + 0.05 * j) * r, NEEDLE_COLOR))
		InstrumentData.Style.ATTITUDE:
			var horizon: Node3D = Node3D.new()
			root.add_child(horizon)
			var sky: MeshInstance3D = _quad(horizon, Vector2(1.4 * r, 0.6 * r), Vector3(0, 0.3 * r, 0.003), Color(0.2, 0.4, 0.75))
			var ground: MeshInstance3D = _quad(horizon, Vector2(1.4 * r, 0.6 * r), Vector3(0, -0.3 * r, 0.003), Color(0.35, 0.22, 0.1))
			_quad(horizon, Vector2(1.5 * r, 0.004), Vector3(0, 0, 0.0035), Color(1, 1, 1))
			_quad(root, Vector2(0.7 * r, 0.006), Vector3(0, 0, 0.006), Color(1.0, 0.55, 0.1))
			nodes.append(horizon)
			var _u: Array = [sky, ground]
		InstrumentData.Style.TURN:
			nodes.append(_needle(root, r * 0.8, 0.004, Color(0.95, 0.95, 0.9)))
			var ball: MeshInstance3D = MeshInstance3D.new()
			var bs: SphereMesh = SphereMesh.new()
			bs.radius = 0.09 * r
			bs.height = 0.18 * r
			ball.mesh = bs
			var bm: StandardMaterial3D = StandardMaterial3D.new()
			bm.albedo_color = Color(0.05, 0.05, 0.05)
			bm.emission_enabled = true
			bm.emission = Color(0.6, 0.6, 0.6)
			ball.material_override = bm
			ball.position = Vector3(0, -0.6 * r, 0.006)
			root.add_child(ball)
			nodes.append(ball)
	return nodes


func _update_instrument(inst: InstrumentData, nodes: Array, fi: FlightInstruments) -> void:
	var v: float = fi.dial_value(inst.name, inst.reading)
	match inst.style:
		InstrumentData.Style.SWEEP:
			(nodes[0] as Node3D).rotation.z = -deg_to_rad(_angle(inst, v))
		InstrumentData.Style.WRAP:
			for j: int in mini(inst.per_rev.size(), nodes.size()):
				var turn: float = TAU * fposmod(v, inst.per_rev[j]) / inst.per_rev[j]
				# Róża kompasu obraca się w drugą stronę niż wskazówka.
				(nodes[j] as Node3D).rotation.z = turn if (nodes[j] as Node3D).has_meta(&"card") else -turn
		InstrumentData.Style.ATTITUDE:
			var h: Node3D = nodes[0]
			var bank: float = fi.dial_value(inst.name, &"bank_deg")
			var pitch: float = fi.dial_value(inst.name, &"pitch_deg")
			h.rotation.z = deg_to_rad(bank)
			if h.has_meta(&"base"):
				# Karta modelu: przesunięcie w jednostkach modelu (przed skalą).
				var off: Vector3 = Vector3(0.0, -clampf(pitch / 30.0, -0.6, 0.6) * 0.5 * MODEL_DIAL_R, 0.0)
				h.position = (h.get_meta(&"base") as Vector3) + off.rotated(Vector3.BACK, deg_to_rad(bank))
			else:
				h.position = Vector3(0.0, -clampf(pitch / 30.0, -0.6, 0.6) * inst.radius_m, 0.0).rotated(Vector3.BACK, deg_to_rad(bank))
		InstrumentData.Style.TURN:
			(nodes[0] as Node3D).rotation.z = -deg_to_rad(clampf(fi.dial_value(inst.name, &"turn_rate") * 20.0, -40.0, 40.0))
			(nodes[1] as Node3D).position.x = clampf(fi.dial_value(inst.name, &"slip"), -1.0, 1.0) * 0.55 * inst.radius_m
		InstrumentData.Style.LAMP:
			(nodes[0] as StandardMaterial3D).emission_enabled = v > 0.5


## Przyrząd z modelu GLB: skala tak, by tarcza modelu (promień MODEL_DIAL_R)
## miała promień przyrządu; płyta obudowy na płaszczyźnie tablicy. Ruchome
## węzły dostają uchwyt (Node3D w osi obrotu), który obraca _update_instrument
## tak jak wskazówki rysowane; wskazówka w uchwycie jest cofnięta do pionu
## (w modelu jest wymodelowana pod przykładowym wskazaniem).
func _build_model_instrument(root: Node3D, inst: InstrumentData) -> Array:
	var m: Node3D = (load(inst.model_path) as PackedScene).instantiate()
	var s: float = inst.radius_m / MODEL_DIAL_R
	m.scale = Vector3.ONE * s
	m.position = Vector3(0.0, 0.0, -MODEL_PANEL_Z * s)
	m.name = "Model"
	root.add_child(m)
	for g: Node in m.find_children("*", "GeometryInstance3D", true, false):
		(g as GeometryInstance3D).visibility_range_end = MODEL_VISIBLE_M
		if g is MeshInstance3D and TAME_MODEL_GLASS:
			_tame_glass(g)
		if g is MeshInstance3D:
			_dial_paint(g)
	var nodes: Array = []
	match inst.style:
		InstrumentData.Style.SWEEP:
			nodes.append(_model_hand(m, ["main_hand", "bearing_pointer"], true))
		InstrumentData.Style.WRAP:
			var card: Node3D = _model_hand(m, ["compass_card"], false)
			if card != null:
				card.set_meta(&"card", true)
				nodes.append(card)
			else:
				nodes.append(_model_hand(m, ["main_hand"], true))
				if inst.per_rev.size() > 1:
					nodes.append(_model_hand(m, ["short_hand"], true))
		InstrumentData.Style.ATTITUDE:
			var h: Node3D = _model_hand(m, ["horizon_card"], false)
			h.set_meta(&"base", h.position)
			nodes.append(h)
		InstrumentData.Style.TURN:
			nodes.append(_model_hand(m, ["pointer"], true))
			var ball: Node3D = Node3D.new()  # kulka jest w nieruchomej części modelu
			ball.name = "BallStub"
			root.add_child(ball)
			nodes.append(ball)
	for k: int in nodes.size():
		if nodes[k] == null:
			push_warning("%s: model bez ruchomego węzła" % inst.name)
			var stub: Node3D = Node3D.new()
			root.add_child(stub)
			nodes[k] = stub
	return nodes


## Szkło przyrządu: model ma mocno odbijające szkło, które pod jasnym niebem
## zasłania tarczę; tu ledwie widoczne, z delikatnym połyskiem.
func _tame_glass(mi: MeshInstance3D) -> void:
	for si: int in mi.mesh.get_surface_count():
		var mat: Material = mi.mesh.surface_get_material(si)
		if mat != null and mat.resource_name == "glass":
			if _model_glass == null:
				_model_glass = StandardMaterial3D.new()
				_model_glass.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
				# Ciemne i słabo odbijające: jasne szkło dawało szarobłękitne
				# tarcze zamiast czarnych (zrzuty referencyjne 2026-11-28).
				_model_glass.albedo_color = Color(0.05, 0.06, 0.06, 0.04)
				_model_glass.roughness = 0.12
				_model_glass.metallic_specular = 0.05
			mi.set_surface_override_material(si, _model_glass)


## Tarcza matowa i czarna (bez odbić nieba, które dawały szarobłękitne
## tarcze), podziałki i wskazówki fluorescencyjne.
func _dial_paint(mi: MeshInstance3D) -> void:
	for si: int in mi.mesh.get_surface_count():
		var mat: Material = mi.mesh.surface_get_material(si)
		if mat == null:
			continue
		var key: String = mat.resource_name
		if not key in ["dial", "lume", "ivory", "enamel"]:
			continue
		if not _dial_mats.has(key):
			var m: StandardMaterial3D = StandardMaterial3D.new()
			m.resource_name = "dial_" + key
			match key:
				"dial":
					m.albedo_color = Color(0.012, 0.013, 0.012)
					m.roughness = 0.92
					m.metallic_specular = 0.2
				"enamel":
					m.albedo_color = Color(0.035, 0.038, 0.036)
					m.roughness = 0.7
					m.metallic_specular = 0.3
				_:
					m.albedo_color = Color(0.78, 0.84, 0.72) if key == "lume" else Color(0.8, 0.82, 0.74)
					m.roughness = 0.6
					m.emission_enabled = true
					m.emission = LUME_COLOR
					m.emission_energy_multiplier = LUME_BASE
			_dial_mats[key] = m
		mi.set_surface_override_material(si, _dial_mats[key])


## Jasność farby fluorescencyjnej: k = zasilenie lamp UV tablicy 0..1.
func set_panel_glow(k: float) -> void:
	var e: float = LUME_BASE + LUME_UV * clampf(k, 0.0, 1.0)
	if absf(e - _glow) < 0.01:
		return
	_glow = e
	if r94 != null:
		r94.set_glow(k)
	for key: String in ["lume", "ivory"]:
		if _dial_mats.has(key):
			(_dial_mats[key] as StandardMaterial3D).emission_energy_multiplier = e


## Uchwyt ruchomego węzła "<id>__<nazwa>" w jego osi obrotu.
func _model_hand(m: Node3D, names: Array, upright: bool) -> Node3D:
	var hand: Node3D = null
	for n: String in names:
		hand = m.find_child("*__" + n, true, false) as Node3D
		if hand != null:
			break
	if hand == null:
		return null
	var holder: Node3D = Node3D.new()
	holder.name = String(hand.name) + "_pivot"
	hand.get_parent().add_child(holder)
	holder.transform = hand.transform
	hand.owner = null
	hand.get_parent().remove_child(hand)
	holder.add_child(hand)
	hand.transform = Transform3D.IDENTITY
	if upright:
		hand.rotation.z = _hand_angle(hand)
	return holder


## Kąt, pod którym wymodelowano wskazówkę (od pionu, + zgodnie z zegarem):
## kierunek najdalszego wierzchołka od osi.
static func _hand_angle(hand: Node3D) -> float:
	var best: Vector2 = Vector2.ZERO
	for g: Node in hand.find_children("*", "MeshInstance3D", true, false):
		var mi: MeshInstance3D = g
		var xf: Transform3D = Transform3D.IDENTITY
		var n: Node = mi
		while n != hand:
			xf = (n as Node3D).transform * xf
			n = n.get_parent()
		for si: int in mi.mesh.get_surface_count():
			var verts: PackedVector3Array = mi.mesh.surface_get_arrays(si)[Mesh.ARRAY_VERTEX]
			for v: Vector3 in verts:
				var p: Vector3 = xf * v
				if Vector2(p.x, p.y).length_squared() > best.length_squared():
					best = Vector2(p.x, p.y)
	return atan2(best.x, best.y)


static func _angle(inst: InstrumentData, v: float) -> float:
	var t: float = clampf(inverse_lerp(inst.min_value, inst.max_value, v), 0.0, 1.0)
	return lerpf(inst.angle_min_deg, inst.angle_max_deg, t)


## Podziałka (białe kreski co 10% zakresu) i czerwona strefa ograniczenia.
func _marks_mesh(inst: InstrumentData) -> MeshInstance3D:
	var st: SurfaceTool = SurfaceTool.new()
	st.begin(Mesh.PRIMITIVE_TRIANGLES)
	var r: float = inst.radius_m
	var n: int = 10 if inst.style != InstrumentData.Style.WRAP else (5 * inst.dial_texts.size() if not inst.dial_texts.is_empty() else 50)
	for k: int in n + 1:
		var a: float
		if inst.style == InstrumentData.Style.WRAP:
			if k == n:
				break
			a = TAU * k / n
		else:
			a = deg_to_rad(lerpf(inst.angle_min_deg, inst.angle_max_deg, float(k) / n))
		var long: bool = inst.style != InstrumentData.Style.WRAP or k % 5 == 0
		_tick(st, a, r * (0.78 if long else 0.87), r * 0.96, r * (0.075 if long else 0.04), MARK_COLOR)
	if not is_nan(inst.red_from) and inst.style == InstrumentData.Style.SWEEP:
		var a0: float = _angle(inst, inst.red_from)
		var a1: float = inst.angle_max_deg
		var steps: int = maxi(int(absf(a1 - a0) / 4.0), 1)
		for k: int in steps:
			_tick(st, deg_to_rad(lerpf(a0, a1, (k + 0.5) / steps)), r * 0.9, r * 0.98, 0.0045, Color(0.9, 0.1, 0.1))
	var mi: MeshInstance3D = MeshInstance3D.new()
	mi.mesh = st.commit()
	var m: StandardMaterial3D = StandardMaterial3D.new()
	m.vertex_color_use_as_albedo = true
	m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	mi.material_override = m
	mi.position.z = 0.0025
	return mi


static func _tick(st: SurfaceTool, a: float, r0: float, r1: float, w: float, col: Color) -> void:
	var d: Vector3 = Vector3(sin(a), cos(a), 0.0)
	var p: Vector3 = Vector3(cos(a), -sin(a), 0.0) * 0.5 * w
	var v0: Vector3 = d * r0 - p
	var v1: Vector3 = d * r0 + p
	var v2: Vector3 = d * r1 + p
	var v3: Vector3 = d * r1 - p
	for v: Vector3 in [v0, v2, v1, v0, v3, v2]:
		st.set_color(col)
		st.add_vertex(v)


## Obudowa przyrządu: czarny pierścień i cztery śruby mocujące.
func _bezel(parent: Node3D, r: float) -> void:
	var ring: MeshInstance3D = MeshInstance3D.new()
	var tm: TorusMesh = TorusMesh.new()
	tm.inner_radius = r * 0.98
	tm.outer_radius = r * 1.16
	tm.rings = 32
	ring.mesh = tm
	ring.rotation = Vector3(PI * 0.5, 0.0, 0.0)
	ring.position.z = 0.002
	var m: StandardMaterial3D = StandardMaterial3D.new()
	m.albedo_color = Color(0.07, 0.07, 0.07)
	m.roughness = 0.35
	m.metallic = 0.4
	ring.material_override = m
	parent.add_child(ring)
	var sm: StandardMaterial3D = StandardMaterial3D.new()
	sm.albedo_color = Color(0.25, 0.25, 0.24)
	sm.metallic = 0.7
	sm.roughness = 0.4
	for k: int in 4:
		var a: float = PI * 0.25 + PI * 0.5 * k
		var s: MeshInstance3D = MeshInstance3D.new()
		var cm: CylinderMesh = CylinderMesh.new()
		cm.top_radius = r * 0.07
		cm.bottom_radius = r * 0.07
		cm.height = 0.003
		cm.radial_segments = 8
		s.mesh = cm
		s.rotation = Vector3(PI * 0.5, 0.0, 0.0)
		s.position = Vector3(cos(a), sin(a), 0.0) * r * 1.3
		s.material_override = sm
		parent.add_child(s)


func _needle(parent: Node3D, length: float, width: float, col: Color) -> Node3D:
	var pivot: Node3D = Node3D.new()
	parent.add_child(pivot)
	_quad(pivot, Vector2(width, length), Vector3(0.0, 0.5 * length - 0.1 * length, 0.005), col)
	# Piasta wskazówki.
	_quad(pivot, Vector2(width * 2.2, width * 2.2), Vector3(0.0, 0.0, 0.0055), Color(0.15, 0.15, 0.15))
	return pivot


func _quad(parent: Node3D, size: Vector2, pos: Vector3, col: Color) -> MeshInstance3D:
	var mi: MeshInstance3D = MeshInstance3D.new()
	var q: QuadMesh = QuadMesh.new()
	q.size = size
	mi.mesh = q
	var m: StandardMaterial3D = StandardMaterial3D.new()
	m.albedo_color = col
	m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	mi.material_override = m
	mi.position = pos
	parent.add_child(mi)
	return mi


func _label(parent: Node3D, text: String, pos: Vector3, size: float) -> Label3D:
	var l: Label3D = Label3D.new()
	l.text = text
	l.pixel_size = size / 64.0
	l.font_size = 64
	l.modulate = MARK_COLOR
	l.outline_size = 10
	l.outline_modulate = Color(0, 0, 0)
	l.texture_filter = BaseMaterial3D.TEXTURE_FILTER_LINEAR_WITH_MIPMAPS_ANISOTROPIC
	l.position = pos
	parent.add_child(l)
	return l


static func _num(v: float) -> String:
	return str(int(v)) if absf(v - roundf(v)) < 0.01 else "%.1f" % v


# --- elementy sterujące -----------------------------------------------------

func _build_control(c: CockpitControlData) -> Node3D:
	var root: Node3D = Node3D.new()
	root.name = String(c.name)
	add_child(root)
	if model != null and model.levers.has(String(c.name)) and not (model.levers[String(c.name)] as Array).is_empty():
		return _attach_model_lever(c, root, model.levers[String(c.name)])
	if r94 != null and not r94.lever(String(c.name)).is_empty():
		return _attach_r95_lever(c, root, r94.lever(String(c.name)))
	if r94 != null and r94.control_node(String(c.name)) != null:
		return _attach_r94_handle(c, root, r94.control_node(String(c.name)))
	var m: StandardMaterial3D = StandardMaterial3D.new()
	m.albedo_color = c.color
	m.roughness = 0.5
	m.emission = Color(0.9, 0.8, 0.3)
	var mi: MeshInstance3D = MeshInstance3D.new()
	match c.kind:
		CockpitControlData.Kind.KNOB when c.binding == "elevator_trim":
			# Koło trymera steru wysokości z boku pulpitu (oś poprzeczna).
			var wheel: CylinderMesh = CylinderMesh.new()
			wheel.top_radius = 0.06
			wheel.bottom_radius = 0.06
			wheel.height = 0.016
			wheel.radial_segments = 24
			mi.mesh = wheel
			mi.rotation = Vector3(0.0, 0.0, PI * 0.5)
			mi.position.x = -0.012
			for k: int in 12:
				var rib: MeshInstance3D = MeshInstance3D.new()
				var rb: BoxMesh = BoxMesh.new()
				rb.size = Vector3(0.006, 0.02, 0.006)
				rib.mesh = rb
				var a: float = TAU * k / 12.0
				rib.position = Vector3(sin(a) * 0.061, 0.0, cos(a) * 0.061)
				rib.rotation.y = a
				rib.material_override = m
				mi.add_child(rib)
		CockpitControlData.Kind.BUTTON, CockpitControlData.Kind.KNOB:
			var cy: CylinderMesh = CylinderMesh.new()
			cy.top_radius = 0.012
			cy.bottom_radius = 0.012
			cy.height = 0.012
			mi.mesh = cy
			mi.rotation = Vector3(PI * 0.5, 0.0, 0.0)
		CockpitControlData.Kind.TOGGLE, CockpitControlData.Kind.ROCKER:
			var bx: BoxMesh = BoxMesh.new()
			bx.size = Vector3(0.008, 0.025, 0.008)
			mi.mesh = bx
		_:
			# Dźwignia: kulka na trzonku wystającym z prowadnicy.
			if c.binding.begins_with("throttle"):
				# Przepustnica: poziomy uchwyt jak na pulpicie B-17.
				var grip: CylinderMesh = CylinderMesh.new()
				grip.top_radius = 0.013
				grip.bottom_radius = 0.013
				grip.height = 0.046
				mi.mesh = grip
				mi.rotation = Vector3(0.0, 0.0, PI * 0.5)
			else:
				var knob: SphereMesh = SphereMesh.new()
				knob.radius = 0.012
				knob.height = 0.024
				mi.mesh = knob
			if c.travel_axis.y == 0.0:
				var stalk: MeshInstance3D = MeshInstance3D.new()
				var sm: BoxMesh = BoxMesh.new()
				sm.size = Vector3(0.007, 0.075, 0.007)
				stalk.mesh = sm
				var stm: StandardMaterial3D = StandardMaterial3D.new()
				stm.albedo_color = Color(0.65, 0.65, 0.62)
				stm.metallic = 0.8
				stm.roughness = 0.3
				stalk.material_override = stm
				stalk.position = Vector3(0, -0.04, 0)
				stalk.name = "Stalk"
				root.add_child(stalk)
	mi.material_override = m
	mi.name = "Handle"
	root.add_child(mi)
	root.position = c.position
	var lbl: Label3D = _label(root, c.title, Vector3(0.0, -0.028, 0.0), 0.008)
	lbl.billboard = BaseMaterial3D.BILLBOARD_ENABLED
	return root


## Dźwignia z modelu: jej siatki przenoszone pod węzeł elementu (pozycja
## środka skoku = c.position), pierwsza siatka jest uchwytem podświetlanym
## przy celowaniu (własna kopia materiału).
func _attach_model_lever(c: CockpitControlData, root: Node3D, parts: Array) -> Node3D:
	root.position = c.position
	for i: int in parts.size():
		var mi: MeshInstance3D = parts[i]
		CockpitModel.reparent_keep(mi, self, root)
		var mat: Material = mi.material_override if mi.material_override != null else mi.get_active_material(0)
		if mat is StandardMaterial3D:
			var own: StandardMaterial3D = (mat as StandardMaterial3D).duplicate() as StandardMaterial3D
			own.emission = Color(0.9, 0.8, 0.3)
			mi.material_override = own
		if i == 0:
			mi.name = "Handle"
	return root


## Uchwyt z panelu R94 (przycisk albo dźwignia przełącznika) jako element
## CockpitData; ruch wg CockpitR94.CONTROL_NODES.
func _attach_r94_handle(c: CockpitControlData, root: Node3D, h: MeshInstance3D) -> Node3D:
	root.position = c.position
	CockpitModel.reparent_keep(h, self, root)
	var mat: Material = h.get_active_material(0)
	var own: StandardMaterial3D = (mat as StandardMaterial3D).duplicate() as StandardMaterial3D if mat is StandardMaterial3D else StandardMaterial3D.new()
	own.emission = Color(0.9, 0.8, 0.3)
	h.material_override = own
	h.name = "Handle"
	root.set_meta(&"r94_motion", CockpitR94.control_motion(String(c.name)))
	root.set_meta(&"r94_base", h.transform)
	return root


## Dźwignia pulpitu R95: oś zostaje w modelu (obrót wokół lokalnego X), węzeł
## elementu stoi w rękojeści (celownik), rękojeść podświetlana własnym materiałem.
func _attach_r95_lever(c: CockpitControlData, root: Node3D, lv: Array) -> Node3D:
	root.position = c.position
	var grip: MeshInstance3D = lv[1]
	var mat: Material = grip.get_active_material(0)
	var own: StandardMaterial3D = (mat as StandardMaterial3D).duplicate() as StandardMaterial3D if mat is StandardMaterial3D else StandardMaterial3D.new()
	own.emission = Color(0.9, 0.8, 0.3)
	grip.material_override = own
	root.set_meta(&"r95_lever", lv)
	return root


func _update_control(c: CockpitControlData, node: Node3D, v: float, is_hovered: bool) -> void:
	if node.has_meta(&"r95_lever"):
		var lv: Array = node.get_meta(&"r95_lever")
		var k: float = clampf(inverse_lerp(c.min_value, c.max_value, v), 0.0, 1.0) if c.max_value != c.min_value else 0.0
		(lv[0] as Node3D).rotation = Vector3(deg_to_rad(lerpf(float(lv[2]), float(lv[3]), k)), 0.0, 0.0)
		((lv[1] as MeshInstance3D).material_override as StandardMaterial3D).emission_enabled = is_hovered
		node.position = _r95_grip_position(lv, k)
		return
	var handle: MeshInstance3D = node.get_node("Handle") as MeshInstance3D
	(handle.material_override as StandardMaterial3D).emission_enabled = is_hovered or (c.kind == CockpitControlData.Kind.BUTTON and v > 0.5)
	var t: float = inverse_lerp(c.min_value, c.max_value, v) if c.max_value != c.min_value else 0.0
	if node.has_meta(&"r94_motion"):
		var base: Transform3D = node.get_meta(&"r94_base")
		var k: float = clampf(t, 0.0, 1.0)
		if node.get_meta(&"r94_motion") == "push":
			handle.transform = base.translated_local(Vector3(0.0, 0.0, -0.25 * k))
		elif node.get_meta(&"r94_motion") == "knob":
			# Gałka pulpitu radiowego R96: obrót wokół osi lica (lokalne Z).
			handle.transform = base * Transform3D(Basis(Vector3.BACK, lerpf(2.4, -2.4, k)), Vector3.ZERO)
		else:
			handle.transform = base * Transform3D(Basis(Vector3.RIGHT, lerpf(0.45, -0.45, k)), Vector3.ZERO)
		return
	match c.kind:
		CockpitControlData.Kind.LEVER:
			node.position = c.position + c.travel_axis.normalized() * (t - 0.5) * c.travel_m
		CockpitControlData.Kind.TOGGLE, CockpitControlData.Kind.ROCKER:
			handle.rotation.x = lerpf(0.5, -0.5, clampf(t, 0.0, 1.0))
		CockpitControlData.Kind.KNOB when c.binding == "elevator_trim":
			handle.rotation = Vector3(lerpf(-6.0, 6.0, clampf(t, 0.0, 1.0)), 0.0, PI * 0.5)
		CockpitControlData.Kind.KNOB:
			handle.rotation = Vector3(PI * 0.5, lerpf(-2.4, 2.4, clampf(t, 0.0, 1.0)), 0.0)


func _add_mesh(parent: Node3D, mesh: Mesh, pos: Vector3, rot: Vector3, mat: Material, n: String) -> MeshInstance3D:
	var mi: MeshInstance3D = MeshInstance3D.new()
	mi.mesh = mesh
	mi.material_override = mat
	mi.position = pos
	mi.rotation = rot
	mi.name = n
	parent.add_child(mi)
	return mi


func _add_box(parent: Node3D, center: Vector3, size: Vector3, mat: Material, n: String) -> void:
	var mi: MeshInstance3D = MeshInstance3D.new()
	var b: BoxMesh = BoxMesh.new()
	b.size = size
	mi.mesh = b
	mi.material_override = mat
	mi.position = center
	mi.name = n
	parent.add_child(mi)
