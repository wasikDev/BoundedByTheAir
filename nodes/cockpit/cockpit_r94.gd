## Panele kokpitu R94 (assets/models/b17g/cockpit/r94/, opis w Dla_Claude.md):
## tablica przyrządów, pulpit przed przepustnicami i panel radiowy w suficie.
## Modele w metrach, lico w +Z, początek w środku prostokąta lica.
##
## Tablica zastępuje lico tablicy z modelu kokpitu (CockpitModel.R94_PANEL_PARTS)
## i jego tarcze: wskazówki "<TARCZA>_Wskazowka_<n>" obraca update() wg odczytów
## FlightInstruments i skal nadrukowanych na tarczach (CAL). Sztuczny horyzont
## i żyrokompas nie mają w R94 ruchomych części: w ich miejscu zostają działające
## przyrządy z kompletu (Cockpit przesuwa je na ATT i GYRO, obręcze R94 ukryte).
## Przełączniki R94 (FEATHER, START, FUEL, BOOST, COWL, PANEL) są uchwytami
## elementów CockpitData o tym samym działaniu (CONTROL_NODES).
class_name CockpitR94
extends RefCounted

const DIR: String = "res://assets/models/b17g/cockpit/r94/"
const PANEL_PATH: String = DIR + "Tablica.glb"
const PEDESTAL_PATH: String = DIR + "Pulpit.glb"
const OVERHEAD_PATH: String = DIR + "Sufit.glb"
## Lico tablicy (układ kokpitu): tuż przed płytą tablicy kadłuba R87.
const PANEL_FACE_Z: float = -3.433
const PANEL_SIZE: Vector2 = Vector2(1.74, 0.565)
## Pulpit: na lewym boku kwadrantu przepustnic, licem do pilota (przed
## kwadrantem turbo zasłaniał go z fotela), pochylony licem w górę.
const PEDESTAL_CENTER: Vector3 = Vector3(-0.27, 0.25, -2.85)
const PEDESTAL_TILT_DEG: float = 30.0
## Pulpit podłogowy R95 między fotelami (assets/models/b17g/cockpit/r95):
## podstawa, sektory przepustnic, obrotów i mieszanki, na wierzchu płyta
## pulpitu R94 (węzeł "Pulpit" pod Gniazdo_Pulpit_R94). Początek na podłodze
## w środku stopy; miejsce wg autora (środek podstawy Center_Pedestal).
const FLOOR_PEDESTAL_PATH: String = "res://assets/models/b17g/cockpit/r95/B17F_R95_Pulpit_podlogowy.glb"
const FLOOR_PEDESTAL_ORIGIN: Vector3 = Vector3(0.0, -0.209, -2.960)
## Dźwignie R95: element CockpitData -> [węzeł osi, kąt przy min i max [°]
## wokół lokalnego X; + = rękojeść w tył, ku pilotom]. Pełny gaz, wysokie
## obroty i bogata mieszanka do przodu (jak nadruk sektorów, ok. ±30°).
const LEVERS: Dictionary = {
	"throttle_%d": ["Throttle_%d", 30.0, -30.0],
	"prop_%d": ["Prop_%d", 24.0, -24.0],
	"mixture_%d": ["Mixture_%d", 24.0, -24.0],
}
## Panel radiowy pod podsufitką kabiny przed głowami pilotów, licem w dół,
## górną krawędzią napisów w tył (czytelny, gdy pilot patrzy w górę).
const OVERHEAD_CENTER: Vector3 = Vector3(0.0, 1.615, -2.98)
const OVERHEAD_TILT_DEG: float = 13.0
## Złożony kokpit R96 (assets/models/b17g/cockpit/r96, Dla_Claude.md): tablica
## R94, pulpit podłogowy R95 i panel sufitowy R96 ustawione przez autora
## w układzie samolotu (= układ kokpitu). Zostają tylko te trzy węzły:
## poszycie R87, ramy i szyby ma kadłub, a wyposażenie Rev2 (wolanty,
## pedały, fotele, panele boczne) ten sam model kokpitu (CockpitModel,
## tryb r96: tylko części z listy R96_EQUIPMENT, w tych samych miejscach).
const R96_PATH: String = "res://assets/models/b17g/cockpit/r96/B17F_Kokpit_R96.glb"
const R96_KEEP: PackedStringArray = ["Tablica_glowna", "Pulpit_podlogowy", "Pulpit_nad_pilotami"]
## Trzy tarcze mostka nad kasetami radiowymi panelu sufitowego R96:
## [węzeł, nazwa przyrządu, odczyt, skala]. Skale: 7 cyfr na łuku ±125°.
const OVERHEAD_NEEDLES: Array = [
	["Wskazowka_VOLTS", &"volts", &"volts", "VOLTS96"],
	["Wskazowka_SUCTION", &"suction", &"suction_inhg", "SUCTION96"],
	["Wskazowka_AMPS", &"amps", &"amps/gen_1", "AMPS96"],
	# Skrzynki radiowe (PilotRadio): wskaźnik strojenia i miernik sygnału
	# radiokompasu, tarcze trzech odbiorników dowódczych.
	["TUNER_Wskazowka_1", &"adf", &"adf_tuner_frac", "FRAC96"],
	["LOOP_Wskazowka_1", &"adf", &"adf_signal", "FRAC96"],
	["RADIO_1_Wskazowka_1", &"", &"cmd_tune_1", "FRAC96"],
	["RADIO_2_Wskazowka_1", &"", &"cmd_tune_2", "FRAC96"],
	["RADIO_3_Wskazowka_1", &"", &"cmd_tune_3", "FRAC96"],
]
## Przyrządy z kompletu w miejscu tarcz R94 bez ruchomych części.
const KIT_SLOTS: Dictionary = {&"attitude": "ATT", &"heading": "GYRO"}

## Skale nadrukowane na tarczach R94: pary [wartość, kąt od godziny 12,
## stopnie zgodnie z zegarem], liniowo pomiędzy.
const CAL: Dictionary = {
	"IAS": [[0.0, 0.0], [60.0, 41.0], [80.0, 80.0], [100.0, 120.0], [150.0, 160.0], [200.0, 200.0],
			[300.0, 239.0], [400.0, 280.0], [500.0, 320.0]],
	"VSI": [[-4000.0, -144.0], [-2000.0, -103.0], [-1000.0, -62.0], [0.0, -20.0], [1000.0, 20.0],
			[2000.0, 62.0], [4000.0, 103.0], [6000.0, 144.0]],
	"TURN": [[-2.0, -40.0], [2.0, 40.0]],
	"PDI": [[-2.0, -60.0], [2.0, 60.0]],
	"COMP": [[-180.0, -180.0], [180.0, 180.0]],
	"FLAPS": [[0.0, 0.0], [100.0, 180.0]],
	"MAP": [[10.0, -135.0], [50.0, 135.0]],
	"RPM": [[0.0, -135.0], [3500.0, 135.0]],
	"FUEL": [[0.0, -135.0], [20.0, 135.0]],
	"OIL": [[0.0, -135.0], [200.0, 135.0]],
	"TEMP": [[-20.0, -135.0], [120.0, 135.0]],
	"CHT": [[0.0, -135.0], [300.0, 135.0]],
	"VOLT": [[0.0, -135.0], [30.0, 135.0]],
	"VAC": [[0.0, -135.0], [10.0, 135.0]],
	"HYD": [[0.0, -135.0], [2000.0, 135.0]],
	"DEICE": [[0.0, -135.0], [20.0, 135.0]],
	"VOLTS96": [[0.0, -125.0], [30.0, 125.0]],
	"SUCTION96": [[0.0, -125.0], [6.0, 125.0]],
	"AMPS96": [[0.0, -125.0], [300.0, 125.0]],
	"FRAC96": [[0.0, -120.0], [1.0, 120.0]],
}
## Wskazówki: [węzeł R94, nazwa przyrządu (usterki), odczyt, skala].
## Skala "ALT1"/"ALT2": wysokościomierz, obrót co 1000 / 10000 ft.
const NEEDLES: Array = [
	["IAS_Wskazowka_1", &"ias", &"ias_mph", "IAS"],
	["ALT_Wskazowka_1", &"altimeter", &"alt_ft", "ALT1"],
	["ALT_Wskazowka_2", &"altimeter", &"alt_ft", "ALT2"],
	["VSI_Wskazowka_1", &"vsi", &"vsi_fpm", "VSI"],
	["TURN_Wskazowka_1", &"turn", &"turn_rate", "TURN"],
	["PDI_Wskazowka_1", &"pdi", &"turn_rate", "PDI"],
	["COMP_Wskazowka_1", &"adf", &"adf_rel_deg", "COMP"],
	["FLAPS_Wskazowka_1", &"flaps", &"flaps_pct", "FLAPS"],
	["VOLT_Wskazowka_1", &"volts", &"volts", "VOLT"],
	["VAC_Wskazowka_1", &"suction", &"suction_inhg", "VAC"],
	["HYD_Wskazowka_1", &"hyd", &"hyd_psi", "HYD"],
	["DEICE_Wskazowka_1", &"deicer", &"deicer_psi", "DEICE"],
	["MAP_12_Wskazowka_1", &"map/0", &"map/0", "MAP"],
	["MAP_12_Wskazowka_2", &"map/1", &"map/1", "MAP"],
	["MAP_34_Wskazowka_1", &"map/2", &"map/2", "MAP"],
	["MAP_34_Wskazowka_2", &"map/3", &"map/3", "MAP"],
	["RPM_12_Wskazowka_1", &"rpm/0", &"rpm/0", "RPM"],
	["RPM_12_Wskazowka_2", &"rpm/1", &"rpm/1", "RPM"],
	["RPM_34_Wskazowka_1", &"rpm/2", &"rpm/2", "RPM"],
	["RPM_34_Wskazowka_2", &"rpm/3", &"rpm/3", "RPM"],
	["FUEL_12_Wskazowka_1", &"fuel_psi/0", &"fuel_psi/0", "FUEL"],
	["FUEL_12_Wskazowka_2", &"fuel_psi/1", &"fuel_psi/1", "FUEL"],
	["FUEL_34_Wskazowka_1", &"fuel_psi/2", &"fuel_psi/2", "FUEL"],
	["FUEL_34_Wskazowka_2", &"fuel_psi/3", &"fuel_psi/3", "FUEL"],
	["OIL_12_Wskazowka_1", &"oil_psi/0", &"oil_psi/0", "OIL"],
	["OIL_12_Wskazowka_2", &"oil_psi/1", &"oil_psi/1", "OIL"],
	["OIL_34_Wskazowka_1", &"oil_psi/2", &"oil_psi/2", "OIL"],
	["OIL_34_Wskazowka_2", &"oil_psi/3", &"oil_psi/3", "OIL"],
	["TEMP_12_Wskazowka_1", &"oil/0", &"oil/0", "TEMP"],
	["TEMP_12_Wskazowka_2", &"oil/1", &"oil/1", "TEMP"],
	["TEMP_34_Wskazowka_1", &"oil/2", &"oil/2", "TEMP"],
	["TEMP_34_Wskazowka_2", &"oil/3", &"oil/3", "TEMP"],
	["CHT12_Wskazowka_1", &"cht/0", &"cht/0", "CHT"],
	["CHT12_Wskazowka_2", &"cht/1", &"cht/1", "CHT"],
	["CHT34_Wskazowka_1", &"cht/2", &"cht/2", "CHT"],
	["CHT34_Wskazowka_2", &"cht/3", &"cht/3", "CHT"],
]
## Element CockpitData -> [panel, węzeł R94 będący jego uchwytem, ruch].
## Ruch: "push" (wciskany przycisk), "toggle" (dźwignia przełącznika).
const CONTROL_NODES: Dictionary = {
	"feather_0": ["panel", "FEATHER_1_Ruchomy", "push"], "feather_1": ["panel", "FEATHER_2_Ruchomy", "push"],
	"feather_2": ["panel", "FEATHER_3_Ruchomy", "push"], "feather_3": ["panel", "FEATHER_4_Ruchomy", "push"],
	"starter_0": ["panel", "START_1_Ruchomy", "toggle"], "starter_1": ["panel", "START_2_Ruchomy", "toggle"],
	"starter_2": ["panel", "START_3_Ruchomy", "toggle"], "starter_3": ["panel", "START_4_Ruchomy", "toggle"],
	"shutoff_0": ["pedestal", "FUEL_1_Ruchomy", "toggle"], "shutoff_1": ["pedestal", "FUEL_2_Ruchomy", "toggle"],
	"shutoff_2": ["pedestal", "FUEL_3_Ruchomy", "toggle"], "shutoff_3": ["pedestal", "FUEL_4_Ruchomy", "toggle"],
	"booster_0": ["pedestal", "BOOST_1_Ruchomy", "toggle"], "booster_1": ["pedestal", "BOOST_2_Ruchomy", "toggle"],
	"booster_2": ["pedestal", "BOOST_3_Ruchomy", "toggle"], "booster_3": ["pedestal", "BOOST_4_Ruchomy", "toggle"],
	"cowl_0": ["pedestal", "COWL_1_Ruchomy", "toggle"], "cowl_1": ["pedestal", "COWL_2_Ruchomy", "toggle"],
	"cowl_2": ["pedestal", "COWL_3_Ruchomy", "toggle"], "cowl_3": ["pedestal", "COWL_4_Ruchomy", "toggle"],
	"panel_lights": ["pedestal", "PANEL_Ruchomy", "toggle"],
	# Pulpit radiowy pod sufitem R96 (PilotRadio): same pokrętła.
	"adf_control": ["overhead", "CONTROL_Ruchomy", "knob"], "adf_band": ["overhead", "BAND_Ruchomy", "knob"],
	"adf_audio": ["overhead", "AUDIO_Ruchomy", "knob"], "cmd_tune_1": ["overhead", "TUNING_1_Ruchomy", "knob"],
	"cmd_tune_2": ["overhead", "TUNING_2_Ruchomy", "knob"], "cmd_tune_3": ["overhead", "TUNING_3_Ruchomy", "knob"],
	"cmd_cw": ["overhead", "CW_Ruchomy", "knob"], "cmd_mcw": ["overhead", "MCW_Ruchomy", "knob"],
	"cmd_receiver": ["overhead", "RECEIVER_Ruchomy", "knob"], "cmd_volume": ["overhead", "VOLUME_Ruchomy", "knob"],
	"cmd_tel": ["overhead", "TEL._Ruchomy", "knob"],
}
## Mnożnik koloru płyt z nadrukiem (tekstura R94 jest jasna jak na render).
const PLATE_DARKEN: float = 0.5
## Kontrolka podwozia (zielona) świeci, gdy podwozie wypuszczone.
const GEAR_LAMP_MATERIAL: String = "Lampka zielona"

var panel: Node3D
var pedestal: Node3D
var overhead: Node3D
## Pulpit podłogowy R95 (null = płyta R94 na boku kwadrantu modelu kokpitu).
var floor_pedestal: Node3D = null
## [węzeł, nazwa przyrządu, odczyt, skala]
var _needles: Array = []
var _glow_mats: Array = []  # [materiał, bazowa energia emisji]
var _gear_lamp: StandardMaterial3D = null
var _glass: StandardMaterial3D = null
## Węzeł, pod który trafiły modele (Cockpit).
var _host: Node3D = null


static func available() -> bool:
	return ResourceLoader.exists(PANEL_PATH) or r96_available()


static func r96_available() -> bool:
	return ResourceLoader.exists(R96_PATH)


## Środek lica tablicy (układ kokpitu) dla danej wysokości środka tablicy.
static func panel_origin(panel_center_y: float) -> Vector3:
	return Vector3(0.0, panel_center_y, PANEL_FACE_Z)


## Wstawia panele pod `parent` (Cockpit); tablica na wysokości `panel_center_y`.
func build(parent: Node3D, panel_center_y: float) -> void:
	if r96_available():
		_build_r96(parent)
		return
	panel = _place(parent, PANEL_PATH, "R94Panel", Transform3D(Basis.IDENTITY, panel_origin(panel_center_y)))
	if floor_available():
		floor_pedestal = _place(parent, FLOOR_PEDESTAL_PATH, "R95Pedestal", Transform3D(Basis.IDENTITY, FLOOR_PEDESTAL_ORIGIN))
		pedestal = floor_pedestal.find_child("Pulpit", true, false) as Node3D
	elif ResourceLoader.exists(PEDESTAL_PATH):
		# Lico (+Z) ku burcie pilota (-X), prawa krawędź (+X) w tył (+Z).
		var b: Basis = Basis(Vector3.BACK, Vector3.UP, Vector3.LEFT)
		b = Basis(Vector3.BACK, deg_to_rad(-PEDESTAL_TILT_DEG)) * b
		pedestal = _place(parent, PEDESTAL_PATH, "R94Pedestal", Transform3D(b, PEDESTAL_CENTER))
	if ResourceLoader.exists(OVERHEAD_PATH):
		# Lico (+Z) w dół, góra napisów (+Y) w tył, pochylone ku pilotom.
		var ob: Basis = Basis(Vector3.RIGHT, Vector3.BACK, Vector3.DOWN)
		ob = Basis(Vector3.RIGHT, deg_to_rad(-OVERHEAD_TILT_DEG)) * ob
		overhead = _place(parent, OVERHEAD_PATH, "R94Overhead", Transform3D(ob, OVERHEAD_CENTER))
	_collect_needles()


## Kokpit R96: jeden model z tablicą, pulpitem podłogowym i sufitem.
func _build_r96(parent: Node3D) -> void:
	var m: Node3D = (load(R96_PATH) as PackedScene).instantiate() as Node3D
	m.name = "R96Cockpit"
	# Korzeń importu ma pod sobą węzeł złożenia (B17F_R96_Zlozony_kokpit).
	var asm: Node = m.find_child("Tablica_glowna", true, false).get_parent()
	for c: Node in asm.get_children():
		if not String(c.name) in R96_KEEP:
			asm.remove_child(c)
			c.free()
	_prepare(parent, m, Transform3D.IDENTITY)
	panel = asm.get_node("Tablica_glowna") as Node3D
	floor_pedestal = asm.get_node("Pulpit_podlogowy") as Node3D
	pedestal = floor_pedestal.find_child("Pulpit", true, false) as Node3D
	overhead = asm.get_node("Pulpit_nad_pilotami") as Node3D
	_collect_needles()
	for n: Array in OVERHEAD_NEEDLES:
		var node: Node3D = overhead.find_child(n[0], true, false) as Node3D
		if node != null:
			_needles.append([node, n[1], n[2], n[3]])


func _collect_needles() -> void:
	for n: Array in NEEDLES:
		var node: Node3D = panel.find_child(n[0], true, false) as Node3D
		if node != null:
			_needles.append([node, n[1], n[2], n[3]])
	# Obręcze tarcz zastąpionych przyrządami z kompletu.
	for slot: String in KIT_SLOTS.values():
		for suffix: String in ["_Obrecz", "_Rant", "_Szklo"]:
			var hide: Node = panel.find_child(slot + suffix, true, false)
			if hide != null:
				hide.queue_free()


func _place(parent: Node3D, path: String, n: String, xf: Transform3D) -> Node3D:
	var m: Node3D = (load(path) as PackedScene).instantiate() as Node3D
	m.name = n
	return _prepare(parent, m, xf)


func _prepare(parent: Node3D, m: Node3D, xf: Transform3D) -> Node3D:
	_host = parent
	m.transform = xf
	parent.add_child(m)
	for g: Node in m.find_children("*", "MeshInstance3D", true, false):
		var mi: MeshInstance3D = g as MeshInstance3D
		mi.visibility_range_end = 8.0
		for si: int in mi.mesh.get_surface_count():
			var mat: StandardMaterial3D = mi.mesh.surface_get_material(si) as StandardMaterial3D
			if mat == null:
				continue
			if mat.transparency != BaseMaterial3D.TRANSPARENCY_DISABLED:
				# Szkło tarcz ciemne i słabo odbijające (jak Cockpit._tame_glass):
				# jasne szkło R94 odbijało niebo i szarzyło tarcze.
				if _glass == null:
					_glass = StandardMaterial3D.new()
					_glass.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
					_glass.albedo_color = Color(0.05, 0.06, 0.06, 0.04)
					_glass.roughness = 0.12
					_glass.metallic_specular = 0.05
				mi.set_surface_override_material(si, _glass)
			elif mat.resource_name == GEAR_LAMP_MATERIAL:
				if _gear_lamp == null:
					_gear_lamp = mat.duplicate() as StandardMaterial3D
					_gear_lamp.emission_enabled = true
					_gear_lamp.emission = Color(0.2, 1.0, 0.3)
				mi.set_surface_override_material(si, _gear_lamp)
			elif mat.emission_enabled and not _has_mat(mat):
				# Płyta z nadrukiem: ciemniej niż w teksturze (pod jasnym niebem
				# czerń krystaliczna wychodziła szara), napisy niosą emisję.
				mat.albedo_color = Color(PLATE_DARKEN, PLATE_DARKEN, PLATE_DARKEN)
				_glow_mats.append([mat, mat.emission_energy_multiplier])
	return m


func _has_mat(mat: Material) -> bool:
	for e: Array in _glow_mats:
		if e[0] == mat:
			return true
	return false


## Położenie tarczy R94 `slot` (np. "ATT") w układzie kokpitu.
func dial_position(slot: String) -> Vector3:
	var n: Node3D = panel.find_child(slot + "_Obrecz", true, false) as Node3D
	if n == null:
		n = panel.find_child(slot + "_Szklo", true, false) as Node3D
	return _to_cockpit(n).origin if n != null else _to_cockpit(panel).origin


## Środek lica tablicy w układzie kokpitu.
func panel_center() -> Vector3:
	return _to_cockpit(panel).origin


## Transformacja węzła modelu w układzie kokpitu (rodzica modelu).
func _to_cockpit(n: Node3D) -> Transform3D:
	var xf: Transform3D = n.transform
	var cur: Node = n.get_parent()
	while cur != null and cur != _host:
		xf = (cur as Node3D).transform * xf
		cur = cur.get_parent()
	return xf


## Promień tarczy R94 (skala węzła obręczy = promień w metrach).
func dial_radius(slot: String) -> float:
	var n: Node3D = panel.find_child(slot + "_Obrecz", true, false) as Node3D
	return n.scale.x if n != null else 0.047


## Węzeł uchwytu przełącznika R94 dla elementu CockpitData (null = brak).
func control_node(control_name: String) -> MeshInstance3D:
	if not CONTROL_NODES.has(control_name):
		return null
	var e: Array = CONTROL_NODES[control_name]
	var host: Node3D = panel if e[0] == "panel" else (overhead if e[0] == "overhead" else pedestal)
	if host == null:
		return null
	return _find_safe(host, e[1]) as MeshInstance3D


static func floor_available() -> bool:
	return ResourceLoader.exists(FLOOR_PEDESTAL_PATH)


## Oś dźwigni R95 dla elementu CockpitData (np. "throttle_0"), null = brak.
## Zwraca [oś (Node3D), rękojeść (MeshInstance3D), kąt min, kąt max].
func lever(control_name: String) -> Array:
	if floor_pedestal == null:
		return []
	for key: String in LEVERS:
		for i: int in 4:
			if key % i != control_name:
				continue
			var e: Array = LEVERS[key]
			var pivot: Node3D = floor_pedestal.find_child(String(e[0]) % (i + 1), true, false) as Node3D
			if pivot == null:
				return []
			var grip: MeshInstance3D = null
			for c: Node in pivot.get_children():
				if String(c.name).begins_with("Rekojesc") and c is MeshInstance3D:
					grip = c
			return [pivot, grip, e[1], e[2]] if grip != null else []
	return []


## Nazwy z kropką ("INSTR._Ruchomy") Godot zmienia przy imporcie; szukamy
## po nazwie z kropką zamienioną na podkreślnik.
static func _find_safe(host: Node, n: String) -> Node:
	var found: Node = host.find_child(n, true, false)
	if found == null:
		found = host.find_child(n.replace(".", "_"), true, false)
	return found


static func control_motion(control_name: String) -> String:
	return (CONTROL_NODES[control_name] as Array)[2] if CONTROL_NODES.has(control_name) else ""


## Kąt wskazówki [stopnie, zgodnie z zegarem od godziny 12].
static func angle(cal: String, v: float) -> float:
	if cal == "ALT1":
		return 360.0 * fposmod(v, 1000.0) / 1000.0
	if cal == "ALT2":
		return 360.0 * fposmod(v, 10000.0) / 10000.0
	var t: Array = CAL[cal]
	if v <= float(t[0][0]):
		return float(t[0][1])
	for i: int in range(1, t.size()):
		if v <= float(t[i][0]):
			var a: Array = t[i - 1]
			var b: Array = t[i]
			return lerpf(float(a[1]), float(b[1]), inverse_lerp(float(a[0]), float(b[0]), v))
	return float(t[-1][1])


func update(fi: FlightInstruments) -> void:
	for n: Array in _needles:
		var v: float = fi.dial_value(n[1], n[2])
		(n[0] as Node3D).rotation.z = -deg_to_rad(angle(n[3], v))
	if _gear_lamp != null:
		_gear_lamp.emission_energy_multiplier = 2.0 if fi.dial_value(&"gear_down", &"gear_down_lamp") > 0.5 else 0.0


## Farba fluorescencyjna tarcz R94 (mapa emisji): k = lampy UV 0..1.
func set_glow(k: float) -> void:
	for e: Array in _glow_mats:
		(e[0] as StandardMaterial3D).emission_energy_multiplier = float(e[1]) * (0.5 + 2.0 * clampf(k, 0.0, 1.0))

