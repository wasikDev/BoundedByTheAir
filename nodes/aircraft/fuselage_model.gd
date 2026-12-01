## Kadłub użytkownika ze stanowiskami (paczka R75, po tools/import_fuselage.py:
## już w układzie samolotu). Zastępuje proceduralne poszycie, grodzie
## i bryły-detale wnętrza (InteriorBuilder) oraz kadłub modelu zewnętrznego
## (skrzydła, silniki i usterzenie zostają z modelu zewnętrznego).
##
## Tu: stonowane materiały (jak w RadioRoom/BombBay), dwustronna farba
## poszycia (fuselage_skin.gdshader: wnętrze zielone, z zewnątrz jak skrzydła),
## ukrycie części, które dają moduły stanowisk z logiką (kokpit: tablica,
## pulpit, wolanty i pedały z CockpitModel; radio: radiostacja z RadioRoom),
## i przełączanie detali wnętrza (w widoku z zewnątrz zostaje bryła).
class_name FuselageModel
extends Node3D

const MODEL_PATH: String = "res://assets/models/b17g/fuselage/b17f_fuselage.glb"
const SKIN_SHADER: Shader = preload("res://nodes/aircraft/fuselage_skin.gdshader")
## Przesunięcie modelu w imporcie (tools/import_fuselage.py, OFFSET).
const MODEL_OFFSET: Vector3 = Vector3(0.0, -1.0, -4.95)
## Detale wnętrza (tools/build_interior_details.py), układ samolotu.
const DETAILS_PATH: String = "res://assets/models/b17g/details/interior_details.glb"
## Kokpit: tablica R58, wolanty R59/Wolant, pedały R64, pulpit R62/R63/R65,
## resztki tablicy i panel sufitowy R32 oraz fotele pilotów zastępuje model
## kokpitu z ruchomymi częściami i przyrządami (Cockpit/CockpitModel).
const COCKPIT_PARTS: PackedStringArray = ["R58_", "R59_", "Wolant_", "R64_", "R62_", "R63_", "R65_", "R32_",
		"Fotel_pilota_"]
## Radiostacja R33 = zespoły modelu pomieszczenia radia (te same nazwy części,
## skala 0.8); żywe gałki i wskazówki ma RadioRoom.
const RADIO_PARTS: PackedStringArray = ["R33_Radio_"]
## Bryła widoczna z zewnątrz: poszycie, szyby z ramami, wieżyczki, karabiny.
const EXTERIOR_PARTS: PackedStringArray = ["Skin", "Windshield_", "Side_front_", "Side_rear_", "Roof_", "Nose_",
		"R69_", "R70_", "R71_Gorna", "R71_Dolna", "R71_Ogon", "R72_Gorna", "R72_Dolna", "R72_Ogon", "R73_Rekwizyt",
		"Prop_", "R73_Rama", "R73_Uszczelka", "SperryTop_", "SperryBall_", "Stinger_ext_", "Norden_"]
## Wieżyczka górna Sperry A-1 (paczka użytkownika, wbudowana w b17f_fuselage.glb
## jako węzeł SPERRY_TOP_NODE) i kulowa Sperry (osobny model, środek kuli
## w BALL_CENTER). Części dostają nazwy "<prefiks><grupa>_<część>", np.
## "SperryTop_az_02_Oszklenie_Szyba_01_1__Plexi": "az" obraca się w poziomie
## z wieżyczką, "el" (kula) także w pionie, "fix" stoi (kołnierz górnej).
## Atrapy luf z paczek są usuwane: strzelają karabiny AN/M2 (mg50_detail).
const SPERRY_TOP_NODE: String = "Sperry_A1_Gorna_R75"
const SPERRY_TOP_GROUPS: Dictionary = {"01_Kolnierz": "fix", "02_Oszklenie": "az", "03_Ramy_kopuly": "az",
		"05_Kosz": "az", "06_Podesty": "az", "07_Pas_i_kabina": "az", "08_Instalacja_wizualna": "az"}
## Stanowisko tylnego strzelca (komora z blachy z paczki B17F_R80_Ogon, węzeł
## w b17f_fuselage.glb; 02 to burty, dach, okna i fartuch): widoczne z zewnątrz
## ("ext"), siodło, klęczniki, pomost i osprzęt tylko wewnątrz ("int").
## Statyczne atrapy luf usuwane: strzela TailGuns (AN/M2 z danych).
const STINGER_NODE: String = "B17F_Stinger_R75"
const STINGER_GROUPS: Dictionary = {"01_Oslenie": "ext", "02_Ramy_i_fartuch": "ext", "03_Koncowka_ogona": "ext",
		"04_Siodlo": "int", "05_Kleczniki": "int", "06_Pomost": "int", "07_Wyposazenie": "int"}
const STINGER_DROP: PackedStringArray = ["Atrapy_pelne"]
## Celownik Norden przed fotelem bombardiera (paczka B17F_R75_Norden, węzeł
## w b17f_fuselage.glb, stopa na podłodze nosa): statyczny przyrząd ze
## stojakiem; widać go też z zewnątrz przez oszklenie nosa.
const NORDEN_NODE: String = "Norden_R75"
const NORDEN_GROUPS: Dictionary = {"01_Podstawa": "fix", "02_Glowica": "fix", "03_Okular": "fix",
		"04_Boczne_detale": "fix", "05_Stojak_R75": "fix"}
## Komora bombowa R81: osiem atrap bomb 500 lb (AN-M64, 1.502 m) na stojakach
## przy burtach; BombBay zabiera je jako bomby do zrzutu (take_bombs).
const BOMB_PREFIX: String = "Atrapa500_"
## Norden z Rodin Gen-2.5-Max ze zdjęć (tools/prep_rodin_max.py norden) zamiast
## głowicy i stabilizatora R75 (stojak R75 zostaje); dopasowany do ich obrysu.
const NORDEN_RODIN_PATH: String = "res://assets/models/b17g/details/norden_rodin.glb"
const NORDEN_RODIN_REPLACES: PackedStringArray = ["Norden_fix_01_", "Norden_fix_02_", "Norden_fix_03_", "Norden_fix_04_"]
## Płatowiec R101 użytkownika (tools/import_r101.py): jedno poszycie "Skin"
## od nosa do ogona z dopracowanym nosem, kabina pilotów R97 (wewnętrzne
## poszycie kabiny i nosa, żebra, fotele, gródź S4) i 14 przeszkleń nosa
## i kabiny z ramami. Stoi tak, jak ustawił go autor (układ samolotu, bez
## przesunięć). Części R87 o tych samych nazwach (poszycie, szyby, żebra
## kabiny, podest) i stary szkielet nosa R87 (R101_DROP_R87) znikają.
const R101_PATH: String = "res://assets/models/b17g/r101/b17f_r101.glb"
## R87: żebra, podłużnice i pierścień nosa (R36_Nose_), listwy okna nosa
## (R72_Nos_), okładziny ram okien kabiny (R56_) i osłona przeciwodblaskowa
## z grodzią pod szybą (R54_, „trójkąt”): pod stary, wyższy nos i stare szyby.
## W R101 zastępuje je wewnętrzne poszycie, uszczelki i osłona tablicy.
const R101_DROP_R87: PackedStringArray = ["R36_Nose_", "R72_Nos_", "R56_", "R54_", "R69_Obrys_przedniej_szyby"]
## Części R101 widoczne z zewnątrz (oprócz EXTERIOR_PARTS).
const R101_EXTERIOR: PackedStringArray = ["Zakladka_dolnej_ramy", "Hull_"]
## Nowa skorupa kadłuba (tools/build_hull_shell.py): poszycie "Skin" z
## otworami i szyby "Hull_Glass" w linii poszycia (zakrzywione z kadłubem,
## pochylony wiatrochron, kopuła nosa jako stożek). Zastępuje poszycie R101
## i jego szyby z ramami (płaskie, pionowe płyty w zagłębieniach).
const HULL_PATH: String = "res://assets/models/b17g/hull/b17f_hull.glb"
const HULL_REPLACES: PackedStringArray = ["Skin", "Nose_", "Windshield_", "Side_front_", "Side_rear_", "Roof_",
		"Uszczelka_", "Leb_wkretu_ramy", "Zakladka_dolnej_ramy",
		# Wewnętrzne poszycie R97 ma otwory pod stare pionowe szyby; skorupa
		# ma własną stronę wewnętrzną.
		"Wewnetrzne_poszycie"]
## Części kabiny R97 przesuwane z kokpitem o Cockpit.SHIFT: fotele pilotów
## i osłona tablicy pod szybą (żebra, pikowanie i szyby zostają na kadłubie).
const R97_COCKPIT_PARTS: PackedStringArray = ["Zawiniety_rant", "Zamek_pasa", "Wspornik", "Tloczone_oparcie",
		"Przetloczenie_oparcia", "Prowadnica", "Poduszka_siedziska", "Poduszka_ledzwiowa", "Pas_tylnego_mocowania",
		"Pas_biodrowy", "Miska_siedziska", "Lamowka_siedziska", "Klamra_pasow", "Wkret_wneki", "Wkret_oslony",
		"Przetloczenie_wneki", "Oslona_tablicy_do_podszybia", "Obszycie_oslony", "Dolny_rant_tablicy",
		"Blacha_wneki_pedalow"]
## Z nich części fotela: wyżej o Cockpit.SEAT_LIFT (oczy pilota ok. 15 cm nad
## osłoną tablicy, jak na zdjęciach kabiny B-17).
const R97_SEAT_PARTS: PackedStringArray = ["Zawiniety_rant", "Zamek_pasa", "Wspornik", "Tloczone_oparcie",
		"Przetloczenie_oparcia", "Prowadnica", "Poduszka_siedziska", "Poduszka_ledzwiowa", "Pas_tylnego_mocowania",
		"Pas_biodrowy", "Miska_siedziska", "Lamowka_siedziska", "Klamra_pasow"]
## Szyby R101 (materiały przezroczyste autora): pleksi z efektem Fresnela.
const PLEXI_SHADER: Shader = preload("res://nodes/aircraft/plexi.gdshader")
const SPERRY_BALL_PATH: String = "res://assets/models/b17g/turrets/sperry_ball_r75.glb"
const SPERRY_BALL_CENTER: Vector3 = Vector3(0.0, -1.19, 4.58)
const SPERRY_BALL_GROUPS: Dictionary = {"01_Poszycie": "el", "02_Wlaz": "el", "03_Kopula": "el", "04_Pierscien": "az",
		"05_Zawieszenie": "az", "06_Osprzet": "az", "08_Wnetrze": "el"}
## Stara kula R75 (zastąpiona Sperry): części wg instrukcji paczki; karabiny
## R71_Dolna_L / R71_Dolna_P zostają (detail_turret_guns).
const OLD_BALL_PARTS: PackedStringArray = ["R72_Dolna_", "R71_Dolna_tarcze", "R71_Dolna_piasty", "R71_Dolna_podzialy",
		"R71_Dolna_obwody", "R71_Dolna_powloka", "R75_Dolna_oslona_", "R75_Kolumna_oslona_", "R75_Kolumna_pasy_",
		"R75_Boczne_puszki_", "R75_Pokrywy_", "R75_Pasy_pokryw_"]

var model: Node3D
var skin: MeshInstance3D
## Płatowiec R101 (pod `model`, układ samolotu) albo null.
var r101: Node3D = null
## Siatki tylko do wnętrza (chowane w widoku z zewnątrz).
var _interior_meshes: Array[MeshInstance3D] = []


static func available(path: String = MODEL_PATH) -> bool:
	return path != "" and ResourceLoader.exists(path)


static func r101_available() -> bool:
	return ResourceLoader.exists(R101_PATH)


## `hide_cockpit` / `hide_radio`: części zastępowane przez moduły stanowisk.
func build(path: String = MODEL_PATH, hide_cockpit: bool = true, hide_radio: bool = true) -> void:
	name = "Fuselage"
	model = (load(path) as PackedScene).instantiate() as Node3D
	model.name = "Model"
	add_child(model)
	var hidden: PackedStringArray = PackedStringArray()
	if hide_cockpit:
		hidden.append_array(COCKPIT_PARTS)
	if hide_radio:
		hidden.append_array(RADIO_PARTS)
	var top: Node = model.find_child(SPERRY_TOP_NODE, true, false)
	if top != null:
		_name_sperry_parts(top, "SperryTop_", SPERRY_TOP_GROUPS)
	var norden: Node = model.find_child(NORDEN_NODE, true, false)
	if norden != null:
		_name_sperry_parts(norden, "Norden_", NORDEN_GROUPS)
		_rodin_norden(norden as Node3D)
	var stinger: Node = model.find_child(STINGER_NODE, true, false)
	if stinger != null:
		_name_sperry_parts(stinger, "Stinger_", STINGER_GROUPS)
		for n: Node in stinger.find_children("*", "MeshInstance3D", true, false):
			for d: String in STINGER_DROP:
				if String(n.name).contains(d):
					n.get_parent().remove_child(n)
					n.free()
					break
	var replaced: Dictionary = {}
	if r101_available():
		r101 = (load(R101_PATH) as PackedScene).instantiate() as Node3D
		r101.name = "R101"
		for n: Node in r101.find_children("*", "MeshInstance3D", true, false):
			replaced[String(n.name)] = true
		# Części R87 zastąpione przez R101 znikają od razu (find_child w
		# cut_flight_deck i innych ma znaleźć wersję R101).
		for n: Node in model.find_children("*", "MeshInstance3D", true, false):
			var nm: String = String(n.name)
			if replaced.has(nm) or _matches(nm, R101_DROP_R87):
				n.get_parent().remove_child(n)
				n.free()
		# Po usunięciu części R87 o nazwach z R101 (szyby nosa i kabiny).
		if ResourceLoader.exists(HULL_PATH):
			_use_hull_shell()
		# Fotele i osłona tablicy R97 razem z kokpitem (Cockpit.SHIFT).
		for n: Node in r101.find_children("*", "MeshInstance3D", true, false):
			if _matches(String(n.name), R97_COCKPIT_PARTS):
				(n as Node3D).position += Cockpit.SHIFT
				if _matches(String(n.name), R97_SEAT_PARTS):
					(n as Node3D).position.y += Cockpit.SEAT_LIFT
		model.add_child(r101)
	var cache: Dictionary = {}
	for n: Node in model.find_children("*", "MeshInstance3D", true, false):
		var mi: MeshInstance3D = n as MeshInstance3D
		var nm: String = String(mi.name)
		var from_r101: bool = r101 != null and r101.is_ancestor_of(mi)
		if not from_r101 and _matches(nm, hidden):
			mi.queue_free()
			continue
		if nm == "Skin":
			skin = mi
			_skin_material(mi, Vector3.ZERO if from_r101 else MODEL_OFFSET)
		elif _is_stinger_skin(mi):
			_skin_material(mi, _offset_in_model(mi))
		elif from_r101:
			_r101_materials(mi, cache)
		else:
			_tame_materials(mi, cache)
		if not _matches(nm, EXTERIOR_PARTS) and not (from_r101 and _matches(nm, R101_EXTERIOR)):
			_interior_meshes.append(mi)
	# Kamery i inne puste węzły podglądu z Blendera nie są potrzebne.
	for c: Node in model.find_children("*", "Camera3D", true, false):
		c.queue_free()
	if r101 != null and skin != null:
		_fit_r87_to_r101()
	if r101 != null:
		_taper_nose_cone()


## Części R87 w nosie dopasowane do węższego nosa R101 (R87 miał wyższy
## i szerszy nos): podłoga nosa wystawała bokami i czubkiem pod szyby, gródź
## S3 między kabiną a nosem schodkami nad nos przed wiatrochronem.
## Wierzchołki poza przekrojem poszycia R101 (minus R101_WALL_INSET)
## przesuwa się promieniowo do środka (cienkie płyty: kształt zostaje).
const R101_FIT_MESHES: PackedStringArray = ["R31_Nose_Wood_Floor", "R31_Bulkhead_S3"]
## Wyposażenie nosa R87 przy ścianach (zegary, butle tlenu, skrzynka):
## cała grupa przesuwana do środka o tyle, o ile wystawała.
const R101_PUSH_GROUPS: PackedStringArray = ["R35_Nose_27_Port_Wall_Gauge", "R35_Nose_R26_",
		"Skrzynka_kabiny__Nose_20"]
## Odstęp od zewnętrznej powierzchni poszycia [m].
const R101_WALL_INSET: float = 0.04

var _sections: Dictionary = {}
## Czy poszycie to skorupa z build_hull_shell.py (_use_hull_shell).
var _hull_used: bool = false


func _fit_r87_to_r101() -> void:
	for nm: String in R101_FIT_MESHES:
		var f: MeshInstance3D = _find_mesh(nm)
		if f != null:
			_remap_vertices(f, _xf_to_self(f), func(p: Vector3) -> Vector3: return _clamp_into_skin(p, R101_WALL_INSET))
	for g: String in R101_PUSH_GROUPS:
		var parts: Array[MeshInstance3D] = []
		var worst: float = 0.0
		var dir: Vector2 = Vector2.ZERO
		for n: Node in model.find_children(g + "*", "MeshInstance3D", true, false):
			var mi: MeshInstance3D = n as MeshInstance3D
			parts.append(mi)
			var xf: Transform3D = _xf_to_self(mi)
			for v: Vector3 in mi.mesh.get_faces():
				var p: Vector3 = xf * v
				var q: Vector3 = _clamp_into_skin(p, R101_WALL_INSET)
				if p.distance_to(q) > worst:
					worst = p.distance_to(q)
					dir = Vector2(q.x - p.x, q.y - p.y).normalized()
		if worst > 0.0:
			for mi: MeshInstance3D in parts:
				var pb: Basis = _xf_to_self(mi.get_parent()).basis
				mi.position += pb.inverse() * Vector3(dir.x, dir.y, 0.0) * worst


## Kopuła nosa R101 (Nose_bubble) była prawie walcem zakończonym półkulą
## (z boku i z góry „bańka”, górą wyżej niż rama). Rzut trzech widoków B-17F
## (nałożony przez tools/capture_ortho.gd) ma stożek zwężający się od ramy
## do zaokrąglonego czubka. Wierzchołki przed ramą (z < R101_NOSE_FRAME_Z)
## przeskalowane w przekroju (długość i czubek z gniazdem karabinu bez zmian)
## do profilu z rysunku, oś schodzi do R101_NOSE_TIP_Y (środek gniazda):
## R101_NOSE_PROFILE[i] = połowa szerokości/wysokości przy u = i / (n-1)
## (u = 0 rama, 1 czubek) jako ułamek przekroju ramy.
const R101_NOSE_CONE: String = "Nose_bubble"
const R101_NOSE_FRAME_Z: float = -5.95
const R101_NOSE_TIP_Y: float = 0.05
const R101_NOSE_PROFILE: PackedFloat32Array = [1.0, 1.0, 0.99, 0.98, 0.96, 0.94, 0.9, 0.85, 0.8, 0.75, 0.69,
		0.64, 0.59, 0.53, 0.48, 0.43, 0.38, 0.33, 0.28, 0.22, 0.0]


func _taper_nose_cone() -> void:
	var mi: MeshInstance3D = _find_mesh(R101_NOSE_CONE)
	if mi == null:
		return
	var xf: Transform3D = _xf_to_self(mi)
	# Obrys oryginału co 2 cm: max |x|, min/max y.
	var bins: int = 64
	var z0: float = R101_NOSE_FRAME_Z
	var ztip: float = z0
	var faces: PackedVector3Array = mi.mesh.get_faces()
	for v: Vector3 in faces:
		ztip = minf(ztip, (xf * v).z)
	var len0: float = z0 - ztip
	if len0 < 0.2:
		return
	var hx: PackedFloat32Array = PackedFloat32Array()
	var y0: PackedFloat32Array = PackedFloat32Array()
	var y1: PackedFloat32Array = PackedFloat32Array()
	hx.resize(bins + 1)
	y0.resize(bins + 1)
	y1.resize(bins + 1)
	hx.fill(0.0)
	y0.fill(INF)
	y1.fill(-INF)
	for v: Vector3 in faces:
		var p: Vector3 = xf * v
		var k: int = clampi(int(roundf((z0 - p.z) / len0 * bins)), 0, bins)
		hx[k] = maxf(hx[k], absf(p.x))
		y0[k] = minf(y0[k], p.y)
		y1[k] = maxf(y1[k], p.y)
	for k: int in range(1, bins + 1):
		if y0[k] == INF:
			hx[k] = hx[k - 1]
			y0[k] = y0[k - 1]
			y1[k] = y1[k - 1]
	var hx_f: float = hx[0]
	var hy_f: float = 0.5 * (y1[0] - y0[0])
	var yc_f: float = 0.5 * (y1[0] + y0[0])
	var fn: Callable = func(p: Vector3) -> Vector3:
		if p.z >= z0:
			return p
		var u: float = clampf((z0 - p.z) / len0, 0.0, 1.0)
		var k: int = clampi(int(roundf(u * bins)), 0, bins)
		var f: float = _profile_at(u)
		var yc_o: float = 0.5 * (y0[k] + y1[k])
		var hy_o: float = maxf(0.5 * (y1[k] - y0[k]), 0.05)
		var yc_t: float = lerpf(yc_f, R101_NOSE_TIP_Y, u)
		return Vector3(p.x * hx_f * f / maxf(hx[k], 0.05),
				yc_t + (p.y - yc_o) * hy_f * f / hy_o, p.z)
	_remap_vertices(mi, xf, fn)
	# Normalne od nowa (Fresnel szyby zależy od nich).
	var src: ArrayMesh = mi.mesh as ArrayMesh
	var out: ArrayMesh = ArrayMesh.new()
	for s: int in src.get_surface_count():
		var st: SurfaceTool = SurfaceTool.new()
		st.create_from(src, s)
		st.generate_normals()
		st.commit(out)
		out.surface_set_material(s, src.surface_get_material(s))
	var overrides: Array[Material] = []
	for s: int in src.get_surface_count():
		overrides.append(mi.get_surface_override_material(s))
	mi.mesh = out
	for s: int in overrides.size():
		mi.set_surface_override_material(s, overrides[s])


static func _profile_at(u: float) -> float:
	var n: int = R101_NOSE_PROFILE.size() - 1
	var x: float = clampf(u, 0.0, 1.0) * n
	var i: int = mini(int(x), n - 1)
	return lerpf(R101_NOSE_PROFILE[i], R101_NOSE_PROFILE[i + 1], x - i)


## Skorupa z tools/build_hull_shell.py zamiast poszycia i szyb R101 (pod
## węzłem R101: te same materiały i układ).
func _use_hull_shell() -> void:
	_hull_used = true
	for n: Node in r101.find_children("*", "MeshInstance3D", true, false):
		if _matches(String(n.name), HULL_REPLACES):
			n.get_parent().remove_child(n)
			n.free()
	var hull: Node3D = (load(HULL_PATH) as PackedScene).instantiate() as Node3D
	for n: Node in hull.find_children("*", "MeshInstance3D", true, false):
		var mi: MeshInstance3D = n as MeshInstance3D
		var xf: Transform3D = mi.global_transform if mi.is_inside_tree() else _chain_xf(mi, hull)
		mi.get_parent().remove_child(mi)
		mi.transform = xf
		r101.add_child(mi)
	hull.free()


static func _chain_xf(n: Node, top: Node) -> Transform3D:
	var xf: Transform3D = Transform3D.IDENTITY
	var cur: Node = n
	while cur != null and cur != top:
		if cur is Node3D:
			xf = (cur as Node3D).transform * xf
		cur = cur.get_parent()
	return xf


## Punkt `p` (układ samolotu) wciągnięty promieniowo do przekroju poszycia
## na jego z, z odstępem `inset` od powierzchni.
func _clamp_into_skin(p: Vector3, inset: float) -> Vector3:
	var zk: float = snappedf(p.z, 0.05)
	if not _sections.has(zk):
		_sections[zk] = _skin_section_at(zk)
	var sec: Dictionary = _sections[zk]
	var r: PackedFloat32Array = sec["r"]
	var c: Vector2 = Vector2(0.0, float(sec["yc"]))
	var d: Vector2 = Vector2(p.x, p.y) - c
	var k: int = int(floorf((d.angle() + PI) / TAU * r.size())) % r.size()
	var lim: float = maxf(0.0, r[k] - inset)
	if d.length() <= lim:
		return p
	d = d.normalized() * lim
	return Vector3(c.x + d.x, c.y + d.y, p.z)


## Przekształcenie węzła `n` do układu tego węzła (działa też przed
## dodaniem do drzewa sceny).
func _xf_to_self(n: Node) -> Transform3D:
	var xf: Transform3D = Transform3D.IDENTITY
	var cur: Node = n
	while cur != null and cur != self:
		if cur is Node3D:
			xf = (cur as Node3D).transform * xf
		cur = cur.get_parent()
	return xf


## Przekrój poszycia płaszczyzną z = `z`: promień obrysu wokół (0, yc) w
## przedziałach kąta (co 360/`bins` stopni).
func _skin_section_at(z: float, bins: int = 180) -> Dictionary:
	var xf: Transform3D = _xf_to_self(skin)
	var f: PackedVector3Array = skin.mesh.get_faces()
	var pts: PackedVector2Array = PackedVector2Array()
	for i: int in range(0, f.size(), 3):
		var a: Vector3 = xf * f[i]
		var b: Vector3 = xf * f[i + 1]
		var c: Vector3 = xf * f[i + 2]
		for e: Array in [[a, b], [b, c], [c, a]]:
			var p: Vector3 = e[0]
			var q: Vector3 = e[1]
			if (p.z - z) * (q.z - z) <= 0.0 and absf(p.z - q.z) > 1e-6:
				var x: Vector3 = p.lerp(q, (z - p.z) / (q.z - p.z))
				pts.append(Vector2(x.x, x.y))
	var y0: float = INF
	var y1: float = -INF
	for v: Vector2 in pts:
		y0 = minf(y0, v.y)
		y1 = maxf(y1, v.y)
	var yc: float = 0.5 * (y0 + y1)
	var r: PackedFloat32Array = PackedFloat32Array()
	r.resize(bins)
	r.fill(-1.0)
	for v: Vector2 in pts:
		var d: Vector2 = v - Vector2(0.0, yc)
		var k: int = int(floorf((d.angle() + PI) / TAU * bins)) % bins
		r[k] = maxf(r[k], d.length())
	# Puste przedziały (okna, rzadkie krawędzie): z sąsiadów.
	for k: int in bins:
		if r[k] < 0.0:
			for d: int in range(1, bins / 2):
				var m: float = maxf(r[(k + d) % bins], r[(k - d + bins) % bins])
				if m >= 0.0:
					r[k] = m
					break
	return {"yc": yc, "r": r}


## Siatka z wierzchołkami przekształconymi przez `fn` (układ tego węzła;
## `xf`: siatka -> ten węzeł); materiały i nadpisania zostają.
func _remap_vertices(mi: MeshInstance3D, xf: Transform3D, fn: Callable) -> void:
	var src: Mesh = mi.mesh
	var out: ArrayMesh = ArrayMesh.new()
	var inv: Transform3D = xf.affine_inverse()
	for s: int in src.get_surface_count():
		var arr: Array = src.surface_get_arrays(s)
		var v: PackedVector3Array = arr[Mesh.ARRAY_VERTEX]
		for i: int in v.size():
			v[i] = inv * (fn.call(xf * v[i]) as Vector3)
		arr[Mesh.ARRAY_VERTEX] = v
		out.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, arr)
		out.surface_set_material(s, src.surface_get_material(s))
	var overrides: Array[Material] = []
	for s: int in src.get_surface_count():
		overrides.append(mi.get_surface_override_material(s))
	mi.mesh = out
	for s: int in overrides.size():
		mi.set_surface_override_material(s, overrides[s])


static func _matches(nm: String, prefixes: PackedStringArray) -> bool:
	for p: String in prefixes:
		if nm.begins_with(p):
			return true
	return false


## Detale wnętrza: w widoku z zewnątrz chowane (bryła kadłuba zostaje).
func set_detail_visible(on: bool) -> void:
	for mi: MeshInstance3D in _interior_meshes:
		if is_instance_valid(mi):
			mi.visible = on


## Chowa rekwizyty (siatki o nazwach zaczynających się od prefiksów), np.
## karabiny zastąpione ruchomymi FlexibleGun.
func hide_props(prefixes: PackedStringArray) -> void:
	for n: Node in model.find_children("*", "Node3D", true, false):
		if _matches(String(n.name), prefixes):
			(n as Node3D).visible = false


## Detale wnętrza spoza modelu R75 (tools/build_interior_details.py:
## wyposażenie, kable, panel mechanika, wnętrze wieżyczki górnej) pod
## modelem, żeby wieżyczki mogły przepiąć swoje części po prefiksach.
func add_details(path: String = DETAILS_PATH) -> void:
	if model == null or not ResourceLoader.exists(path):
		return
	var det: Node3D = (load(path) as PackedScene).instantiate() as Node3D
	det.name = "Details"
	model.add_child(det)
	for n: Node in det.find_children("*", "MeshInstance3D", true, false):
		var mi: MeshInstance3D = n as MeshInstance3D
		mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		_interior_meshes.append(mi)
		if r101 != null and skin != null:
			_fit_nose_partition(mi)


## Przegroda nosa ze szczegółów (build_interior_details.py, z = -3.965,
## schodki z pasków pod stary obrys) przycięta do przekroju poszycia R101:
## wystawała schodkami nad nos przed wiatrochronem.
const NOSE_PARTITION_Z: Vector2 = Vector2(-3.985, -3.945)


func _fit_nose_partition(mi: MeshInstance3D) -> void:
	var xf: Transform3D = _xf_to_self(mi)
	var bb: AABB = xf * mi.get_aabb()
	if bb.position.z > NOSE_PARTITION_Z.y or bb.end.z < NOSE_PARTITION_Z.x:
		return
	_remap_vertices(mi, xf, func(p: Vector3) -> Vector3:
		if p.z < NOSE_PARTITION_Z.x or p.z > NOSE_PARTITION_Z.y:
			return p
		# Skorupa (build_hull_shell.py): nad przegrodą jest już pochylony
		# wiatrochron, paski stałyby schodkami za szybą: zwinięte w punkt.
		if _hull_used and p.y > 0.54:
			return Vector3(0.0, 0.55, NOSE_PARTITION_Z.x)
		return _clamp_into_skin(p, 0.01))


## Karabiny-rekwizyty wieżyczek (węzły `prop_nodes` z częściami
## "<węzeł>_Prop_<materiał>") zastępuje szczegółowy AN/M2 (mg50_detail.glb,
## te same wymiary i układ co rekwizyt): nazwy części zostają, więc
## PoweredTurret przepina je i bierze wylot z "_jacket" jak wcześniej.
func detail_turret_guns(prop_nodes: PackedStringArray, gun_path: String = FlexibleGun.MODEL_PATH) -> void:
	if model == null or not ResourceLoader.exists(gun_path):
		return
	var src: PackedScene = load(gun_path) as PackedScene
	for pn: String in prop_nodes:
		var holder: Node3D = model.find_child(pn, true, false) as Node3D
		if holder == null:
			continue
		# Stare części rekwizytu (w R75 z wieżyczką Sperry węzły bez siatek).
		var old: Array[Node] = []
		for c: Node in holder.get_children():
			if String(c.name).begins_with(pn + "_Prop_"):
				old.append(c)
		for c: Node in old:
			c.name = String(c.name) + "_old"
			if c is MeshInstance3D:
				_interior_meshes.erase(c as MeshInstance3D)
			holder.remove_child(c)
			c.free()
		var gun: Node3D = src.instantiate() as Node3D
		holder.add_child(gun)
		for n: Node in gun.find_children("*", "MeshInstance3D", true, false):
			var mi: MeshInstance3D = n as MeshInstance3D
			var part: String = String(mi.name).trim_prefix("Prop_")
			mi.reparent(holder, true)
			mi.name = "%s_Prop_%s" % [pn, part]
		gun.queue_free()


## Kula Sperry z paczki użytkownika w miejsce kuli R75 (stare części
## usuwane, karabiny zostają). Wywołać przed budową wieżyczki kulowej.
func add_ball_turret(path: String = SPERRY_BALL_PATH, center: Vector3 = SPERRY_BALL_CENTER) -> void:
	if model == null or not ResourceLoader.exists(path):
		return
	for n: Node in model.find_children("*", "MeshInstance3D", true, false):
		if _matches(String(n.name), OLD_BALL_PARTS):
			_interior_meshes.erase(n as MeshInstance3D)
			n.get_parent().remove_child(n)
			n.free()
	var ball: Node3D = (load(path) as PackedScene).instantiate() as Node3D
	ball.name = "SperryBall"
	ball.position = center
	model.add_child(ball)
	# Plik ma węzeł-opakowanie (Sperry_R75) nad grupami 01..08.
	var groups_root: Node = ball.get_child(0) if ball.get_child_count() == 1 else ball
	_name_sperry_parts(groups_root, "SperryBall_", SPERRY_BALL_GROUPS)
	var cache: Dictionary = {}
	for n: Node in ball.find_children("*", "MeshInstance3D", true, false):
		_tame_materials(n as MeshInstance3D, cache)


## Celownik z Rodin w miejscu głowicy i stabilizatora R75: ta sama długość
## (oś Z samolotu), środek i spód; części R75 usuwane.
func _rodin_norden(norden: Node3D) -> void:
	if norden == null or not ResourceLoader.exists(NORDEN_RODIN_PATH):
		return
	var box: AABB = AABB()
	var first: bool = true
	var old: Array[MeshInstance3D] = []
	for n: Node in norden.find_children("*", "MeshInstance3D", true, false):
		var mi: MeshInstance3D = n as MeshInstance3D
		if not _matches(String(mi.name), NORDEN_RODIN_REPLACES):
			continue
		var b: AABB = _relative(mi, norden) * mi.get_aabb()
		box = b if first else box.merge(b)
		first = false
		old.append(mi)
	if first:
		return
	var src: Node3D = (load(NORDEN_RODIN_PATH) as PackedScene).instantiate() as Node3D
	var own: AABB = AABB()
	var f2: bool = true
	for n: Node in src.find_children("*", "MeshInstance3D", true, false):
		var b2: AABB = _relative(n as Node3D, src) * (n as MeshInstance3D).get_aabb()
		own = b2 if f2 else own.merge(b2)
		f2 = false
	var s: float = box.size.z / own.size.z
	src.name = "Norden_fix_rodin"
	src.scale = Vector3.ONE * s
	src.position = Vector3(box.get_center().x, box.position.y, box.get_center().z) - Vector3(own.get_center().x, own.position.y, own.get_center().z) * s
	norden.add_child(src)
	for mi: MeshInstance3D in old:
		mi.get_parent().remove_child(mi)
		mi.free()


## Przekształcenie węzła względem przodka (bez drzewa sceny).
static func _relative(n: Node3D, ancestor: Node) -> Transform3D:
	var t: Transform3D = Transform3D.IDENTITY
	var c: Node = n
	while c != null and c != ancestor:
		if c is Node3D:
			t = (c as Node3D).transform * t
		c = c.get_parent()
	return t


## Nazwy części wieżyczki Sperry wg grup paczki; grupy spoza `groups`
## (atrapy luf) są usuwane.
static func _name_sperry_parts(root: Node, prefix: String, groups: Dictionary) -> void:
	for g: Node in root.get_children():
		var gn: String = String(g.name)
		if not groups.has(gn):
			g.get_parent().remove_child(g)
			g.free()
			continue
		for n: Node in g.find_children("*", "MeshInstance3D", true, false):
			n.name = "%s%s_%s_%s" % [prefix, groups[gn], gn, String(n.name)]


## Łączy nieruchome siatki modelu (po zbudowaniu wszystkiego: przepięte
## wieżyczki, schowane rekwizyty, zabrane bomby) w kilkadziesiąt siatek na
## materiał i odcinek kadłuba (StaticBatcher). Skóra z shaderem uszkodzeń,
## siatki komory bombowej i `extra_exclude` zostają osobno. Wnętrze i
## zewnętrze łączą się osobno (widok z zewnątrz chowa wnętrze).
func batch_static(extra_exclude: Array = []) -> int:
	if model == null:
		return 0
	var interior: Dictionary = {}
	for mi: MeshInstance3D in _interior_meshes:
		if is_instance_valid(mi):
			interior[mi] = true
	var exclude: Array = extra_exclude.duplicate()
	exclude.append_array(bay_cut_meshes())
	if skin != null:
		exclude.append(skin)
	var before: int = _interior_meshes.size()
	var merged: Array[MeshInstance3D] = StaticBatcher.merge(model, exclude,
			func(mi: MeshInstance3D) -> String: return "int" if interior.has(mi) else "ext")
	for mi: MeshInstance3D in merged:
		if String(mi.get_meta(&"batch_group", "")) == "int":
			_interior_meshes.append(mi)
	_interior_meshes = _interior_meshes.filter(func(m: MeshInstance3D) -> bool:
		return is_instance_valid(m) and not m.is_queued_for_deletion())
	return before - _interior_meshes.size()


## Atrapy bomb z komory (BOMB_PREFIX) odpięte od modelu, z transformacją
## w układzie rodzica kadłuba (samolotu): BombBay wiesza je na zaczepach
## i zrzuca. Znikają z listy siatek wnętrza (spadająca bomba ma być widoczna
## także z zewnątrz).
func take_bombs() -> Array[MeshInstance3D]:
	var out: Array[MeshInstance3D] = []
	for n: Node in model.find_children(BOMB_PREFIX + "*", "MeshInstance3D", true, false):
		var mi: MeshInstance3D = n as MeshInstance3D
		var xf: Transform3D = Transform3D.IDENTITY
		var cur: Node = mi
		while cur != null and cur != self:
			if cur is Node3D:
				xf = (cur as Node3D).transform * xf
			cur = cur.get_parent()
		_interior_meshes.erase(mi)
		mi.get_parent().remove_child(mi)
		mi.transform = transform * xf
		out.append(mi)
	return out


## Wyposażenie do wzięcia do ręki (gaśnice, butle A-4: węzły detali
## `Det_Rodin_<nazwa>_<i>`) odpięte od modelu przed łączeniem siatek, z
## transformacją w układzie rodzica kadłuba (samolotu). Klucz: nazwa modelu.
func take_equipment(names: PackedStringArray) -> Dictionary:
	var out: Dictionary = {}
	if model == null:
		return out
	for nm: String in names:
		var list: Array[MeshInstance3D] = []
		var found: Array[Node] = model.find_children("Det_Rodin_%s_*" % nm, "MeshInstance3D", true, false)
		found.sort_custom(func(a: Node, b: Node) -> bool: return String(a.name).naturalnocasecmp_to(String(b.name)) < 0)
		for n: Node in found:
			var mi: MeshInstance3D = n as MeshInstance3D
			var xf: Transform3D = Transform3D.IDENTITY
			var cur: Node = mi
			while cur != null and cur != self:
				if cur is Node3D:
					xf = (cur as Node3D).transform * xf
				cur = cur.get_parent()
			_interior_meshes.erase(mi)
			mi.get_parent().remove_child(mi)
			mi.transform = transform * xf
			list.append(mi)
		out[nm] = list
	return out


## Siatki poszycia, w których BombBay wycina spód przy otwartych drzwiach.
func bay_cut_meshes() -> Array[GeometryInstance3D]:
	var out: Array[GeometryInstance3D] = []
	if skin != null:
		out.append(skin)
	return out


## Blacha komory ogonowej R80 (burty, dach, tylna ściana): farba jak poszycie
## kadłuba (z zewnątrz OD/NG, w środku podkład), nie jednolita oliwka.
const STINGER_SKIN_MATERIAL: String = "Poszycie_komory"


func _is_stinger_skin(mi: MeshInstance3D) -> bool:
	var m: Material = mi.mesh.surface_get_material(0) if mi.mesh.get_surface_count() > 0 else null
	return m != null and String(m.resource_name) == STINGER_SKIN_MATERIAL


## Przesunięcie siatki względem węzła "Fuselage" modelu (węzły paczek mają
## same przesunięcia, np. B17F_Stinger_R75 (0, 1, 19)) + MODEL_OFFSET.
func _offset_in_model(n: Node3D) -> Vector3:
	var o: Vector3 = Vector3.ZERO
	var cur: Node = n
	while cur != null and cur != model:
		if cur is Node3D and String(cur.name) != "Fuselage":
			o += (cur as Node3D).position
		cur = cur.get_parent()
	return o + MODEL_OFFSET


func _skin_material(mi: MeshInstance3D, offset: Vector3 = MODEL_OFFSET) -> void:
	var sm: ShaderMaterial = ShaderMaterial.new()
	sm.shader = SKIN_SHADER
	var src: StandardMaterial3D = mi.get_active_material(0) as StandardMaterial3D
	if src != null:
		sm.set_shader_parameter("inside_albedo", _paint(src.albedo_color.srgb_to_linear()))
	sm.set_shader_parameter("offset", offset)
	for s: int in mi.mesh.get_surface_count():
		mi.set_surface_override_material(s, sm)


## Farba wnętrza ciemniejsza i matowa (jak w RadioRoom: w jasnej scenie
## kolory autora wychodziły blado).
static func _paint(c: Color) -> Color:
	return c.darkened(0.15)


static func _weathered_wood(c: Color) -> Color:
	var grey: float = 0.3 * c.r + 0.59 * c.g + 0.11 * c.b
	return Color(lerpf(c.r, grey, 0.45), lerpf(c.g, grey, 0.45), lerpf(c.b, grey, 0.45)) * 0.6


## Kolory bez tekstur autor dobierał jako sRGB, a glTF/Godot traktuje je
## jako liniowe (wychodziły blade): przeliczenie, mniej metalu, matowiej.
static func _tame_materials(mi: MeshInstance3D, cache: Dictionary) -> void:
	for s: int in mi.mesh.get_surface_count():
		var src: StandardMaterial3D = mi.mesh.surface_get_material(s) as StandardMaterial3D
		if src == null:
			continue
		if not cache.has(src):
			var m: StandardMaterial3D = src.duplicate() as StandardMaterial3D
			if m.albedo_texture == null:
				# Ramy kopuły wieżyczki górnej autor dał już ciemne: po przeliczeniu
				# wychodziły czarno-granatowe na tle nieba (zostaje oliwka jak farba).
				# Komorę R81 (bomby, stojaki) autor dał już w kolorach liniowych.
				if String(src.resource_name) != "R71_Oliwka" and not String(src.resource_name).begins_with("R81_"):
					m.albedo_color = m.albedo_color.srgb_to_linear()
				if String(src.resource_name).contains("Drewno"):
					# Drewno (skrzynie amunicji, pomosty) wychodziło jaskrawo
					# pomarańczowe: ciemniejszy, mniej nasycony orzech jak na zdjęciach.
					m.albedo_color = _weathered_wood(m.albedo_color)
			if m.transparency == BaseMaterial3D.TRANSPARENCY_DISABLED:
				m.metallic = minf(m.metallic, 0.5) * 0.7
				m.roughness = maxf(m.roughness, 0.5)
			else:
				# Szyby: prawie przezroczyste, bez cieni na wnętrzu.
				# Ciemniejsze i rzadsze niż w pliku: jasne, mleczne szkło
				# zasłaniało niebo białym welonem (zrzuty referencyjne 2026-11-28).
				m.albedo_color = Color(m.albedo_color.r * 0.5, m.albedo_color.g * 0.55, m.albedo_color.b * 0.55,
						minf(m.albedo_color.a, 0.07))
				m.roughness = 0.05
				m.metallic_specular = 0.3
			m.cull_mode = BaseMaterial3D.CULL_DISABLED
			m.texture_filter = BaseMaterial3D.TEXTURE_FILTER_LINEAR_WITH_MIPMAPS_ANISOTROPIC
			cache[src] = m
		mi.set_surface_override_material(s, cache[src])
		if (cache[src] as StandardMaterial3D).transparency != BaseMaterial3D.TRANSPARENCY_DISABLED:
			mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF


## Materiały R101: jak _tame_materials, ale strony jak u autora (wewnętrzne
## poszycie kabiny i nosa jest jednostronne: dwustronne wychodziło schodkami
## przez poszycie przed wiatrochronem), a szyby z shaderem pleksi.
static func _r101_materials(mi: MeshInstance3D, cache: Dictionary) -> void:
	_tame_materials(mi, cache)
	for s: int in mi.mesh.get_surface_count():
		var src: StandardMaterial3D = mi.mesh.surface_get_material(s) as StandardMaterial3D
		if src == null:
			continue
		var key: String = "r101:%d" % src.get_instance_id()
		if not cache.has(key):
			if src.transparency != BaseMaterial3D.TRANSPARENCY_DISABLED:
				var sm: ShaderMaterial = ShaderMaterial.new()
				sm.shader = PLEXI_SHADER
				sm.set_shader_parameter("tint", Color(src.albedo_color.r, src.albedo_color.g, src.albedo_color.b, 1.0))
				cache[key] = sm
			else:
				var m: StandardMaterial3D = (cache[src] as StandardMaterial3D).duplicate() as StandardMaterial3D
				m.cull_mode = src.cull_mode
				cache[key] = m
		mi.set_surface_override_material(s, cache[key])


# --- przejścia i włazy (R75 ich nie ma albo ma zamknięte inaczej) ----------

## Pokład pilotów z otworem między fotelami do tunelu nosa (B-17F: wejście do
## tunelu za fotelami pilotów). Płyta R75 jest jedną siatką bez otworu:
## zastępują ją płyty w tym samym materiale, obramowanie otworu i drabinka.
## `hole` = (półszerokość, z przód, z tył) w układzie samolotu.
const TUNNEL_FLOOR_Y: float = -1.05
## Spód szybu (ścianki od pokładu w dół do stropu tunelu).
const TUNNEL_TOP_Y: float = -1.01
var _deck_top: float = NAN
var _deck_mat: Material = null


func cut_flight_deck(hole: Vector3) -> void:
	var deck: MeshInstance3D = _find_mesh("R41_Raised_Flight_Deck")
	if deck == null:
		return
	var mat: Material = deck.get_active_material(0)
	# Wysokość płyty z modelu (R75: -0.39..-0.36, R87: -0.31..-0.25): płyty
	# zastępcze muszą leżeć tam, gdzie pokład i jego kolizja (DECK_Y).
	var bb: AABB = global_transform.affine_inverse() * deck.global_transform * deck.get_aabb()
	_drop_mesh(deck)
	var y1: float = bb.end.y
	var y0: float = maxf(bb.position.y, y1 - 0.03)
	_deck_top = y1
	_deck_mat = mat
	var hx: float = hole.x
	var plates: Array = [
		[-1.08, -0.34, -3.83, -3.55], [0.34, 1.08, -3.83, -3.55], [-1.08, 1.08, -3.55, hole.y],
		[-1.08, -hx, hole.y, -1.99], [hx, 1.08, hole.y, -1.99]]
	for p: Array in plates:
		_add_box("FlightDeckPlate", Vector3(0.5 * (p[0] + p[1]), 0.5 * (y0 + y1), 0.5 * (p[2] + p[3])),
				Vector3(p[1] - p[0], y1 - y0, p[3] - p[2]), mat)
	var steel: StandardMaterial3D = _plain_material(Color(0.32, 0.33, 0.3), 0.6, 0.45)
	var olive: StandardMaterial3D = _plain_material(Color(0.2, 0.22, 0.15), 0.1, 0.8)
	# Obramowanie otworu (kątownik) i ścianki szybu do tunelu.
	var zc: float = 0.5 * (hole.y + hole.z)
	var lz: float = hole.z - hole.y
	for sx: float in [-1.0, 1.0]:
		_add_box("HoleCoaming", Vector3(sx * (hx + 0.015), y1 + 0.012, zc), Vector3(0.03, 0.024, lz + 0.06), steel)
		_add_box("HoleShaft", Vector3(sx * (hx + 0.005), 0.5 * (y0 + TUNNEL_TOP_Y), zc), Vector3(0.01, y0 - TUNNEL_TOP_Y, lz), olive)
	for z: float in [hole.y - 0.015, hole.z + 0.015]:
		_add_box("HoleCoaming", Vector3(0.0, y1 + 0.012, z), Vector3(2.0 * hx + 0.06, 0.024, 0.03), steel)
	# Drabinka na tylnej krawędzi (2 szczeble), po niej schodzi się do tunelu.
	var lz0: float = hole.z - 0.05
	var rail_h: float = y1 - TUNNEL_FLOOR_Y
	for sx: float in [-1.0, 1.0]:
		_add_box("LadderRail", Vector3(sx * 0.17, TUNNEL_FLOOR_Y + 0.5 * rail_h, lz0), Vector3(0.025, rail_h, 0.025), steel)
	# Szczeble co ok. 25 cm od podłogi tunelu do pokładu.
	var rungs: int = maxi(2, int(round(rail_h / 0.25)) - 1)
	for k: int in rungs:
		var y: float = TUNNEL_FLOOR_Y + rail_h * float(k + 1) / float(rungs + 1)
		_add_box("LadderRung", Vector3(0.0, y, lz0), Vector3(0.36, 0.022, 0.03), steel)


## Pokład pilotów w górę o `dy` (Cockpit.SHIFT.y; skorupa: dolna krawędź
## wiatrochronu na ok. 1.3 m według planu 1:72). Wierzchołki wnętrza
## kadłuba w kabinie przesunięte w górę: pełne od grodzi nosa do końca
## pokładu (LIFT_Z.y..z), przed grodzią tylko osłona tablicy (nad
## LIFT_GLARE_Y), za pokładem malejąco do zejścia do komory bomb (LIFT_Z.w).
## W pionie pełne od stropu tunelu (LIFT_Y.y) do LIFT_Y.z: ścianki tunelu
## pod pokładem się wydłużają, sufit i wręgi przy poszyciu zostają (punkt
## nie wychodzi poza skorupę, _lift_point). Fotele i osłona tablicy R97
## przesunięte w całości (R97_COCKPIT_PARTS), wieżyczki, karabiny i załoga
## mają własne położenia. Za pokładem rampa do komory bomb (jak kolizja
## flight_deck_ramp w interior.tres).
const LIFT_Z: Vector4 = Vector4(-4.12, -3.97, -1.99, -1.05)
const LIFT_Y: Vector4 = Vector4(-0.95, -0.32, 1.15, 1.70)
const LIFT_GLARE_Y: float = 0.45
## Siatki nosa (środek przed LIFT_NOSE_Z, koniec najwyżej LIFT_NOSE_REACH
## za LIFT_Z.y) zostają: to wyposażenie nosa, nie kabiny.
const LIFT_NOSE_Z: float = -4.0
const LIFT_NOSE_REACH: float = 0.2
const LIFT_INSET: float = 0.025
## Koniec rampy za pokładem: (z, y góry) podestu przed komorą bomb.
const RAMP_END: Vector2 = Vector2(-1.05, -0.555)
## Panel mechanika i jego stołek (build_interior_details.py, eng_panel_layout:
## tablica przy prawej burcie z -2.29..-1.55, stołek x 0.4 z -1.92) leżą na
## granicy pokładu i rampy (LIFT_Z.z): podnoszone malejąco rozjeżdżały się
## (przód tablicy +0.30, tył +0.16, żywe tarcze z kokpitem). W tym prostopadłościanie
## (min x, y, z | max x, y, z) wierzchołki idą w górę sztywno o pełne `dy`,
## jak pokład pilotów i stanowisko "engineer" w interior.tres. Tylko siatki
## szczegółów (Details), ściany i wręgi kadłuba zostają płynne.
const ENGINEER_BOX: AABB = AABB(Vector3(0.15, -0.40, -2.36), Vector3(1.0, 1.25, 0.86))


func lift_cockpit(dy: float) -> int:
	if not _hull_used or is_zero_approx(dy) or skin == null:
		return 0
	var count: int = 0
	for n: Node in find_children("*", "MeshInstance3D", true, false):
		var mi: MeshInstance3D = n as MeshInstance3D
		if mi == skin or mi.mesh == null or String(mi.name) == "Hull_Glass" or _lift_skipped(mi):
			continue
		if r101 != null and r101.is_ancestor_of(mi) and _matches(String(mi.name), R97_COCKPIT_PARTS):
			continue
		var xf: Transform3D = _xf_to_self(mi)
		var bb: AABB = xf * mi.get_aabb()
		if bb.end.z < LIFT_Z.x or bb.position.z > LIFT_Z.w or bb.end.y < LIFT_Y.x or bb.position.y > LIFT_Y.w:
			continue
		# Wyposażenie nosa sięgające końcem za gródź (stół nawigatora,
		# skrzynki na ścianie, podłoga nosa): wyginało się końcówką w górę.
		if bb.get_center().z < LIFT_NOSE_Z and bb.end.z < LIFT_Z.y + LIFT_NOSE_REACH:
			continue
		var det: Node = model.get_node_or_null("Details") if model != null else null
		var rigid: bool = det != null and det.is_ancestor_of(mi) and bb.intersects(ENGINEER_BOX)
		_remap_vertices(mi, xf, _lift_point.bind(dy, rigid))
		count += 1
	if not is_nan(_deck_top):
		# Rampa od tylnej krawędzi pokładu w dół do podestu przed komorą.
		var a: Vector3 = Vector3(0.0, _deck_top + dy, LIFT_Z.z)
		var b: Vector3 = Vector3(0.0, RAMP_END.y, RAMP_END.x)
		var d: Vector3 = b - a
		var ramp: MeshInstance3D = _add_box("FlightDeckRamp", 0.5 * (a + b) + Vector3(0.0, -0.015, 0.0),
				Vector3(1.6, 0.03, d.length()), _deck_mat)
		ramp.rotation.x = atan2(-d.y, d.z)
	return count


func _lift_skipped(mi: Node) -> bool:
	var cur: Node = mi.get_parent()
	while cur != null and cur != self:
		if cur is PoweredTurret or cur is FlexibleGun or cur is CrewFigures:
			return true
		cur = cur.get_parent()
	return false


static func lift_factor(p: Vector3) -> float:
	var fz: float = 0.0
	if p.z >= LIFT_Z.y and p.z <= LIFT_Z.z:
		fz = 1.0
	elif p.z >= LIFT_Z.x and p.z < LIFT_Z.y:
		fz = 1.0 if p.y > LIFT_GLARE_Y else 0.0
	elif p.z > LIFT_Z.z and p.z < LIFT_Z.w:
		fz = 1.0 - (p.z - LIFT_Z.z) / (LIFT_Z.w - LIFT_Z.z)
	if fz <= 0.0:
		return 0.0
	var fy: float = 1.0
	if p.y < LIFT_Y.y:
		fy = smoothstep(LIFT_Y.x, LIFT_Y.y, p.y)
	elif p.y > LIFT_Y.z:
		fy = 1.0 - smoothstep(LIFT_Y.z, LIFT_Y.w, p.y)
	return fz * fy


func _lift_point(p: Vector3, dy: float, engineer: bool = false) -> Vector3:
	if engineer and ENGINEER_BOX.has_point(p):
		return p + Vector3(0.0, dy, 0.0)
	var h: float = dy * lift_factor(p)
	if h <= 0.0:
		return p
	if _inside_skin(p + Vector3(0.0, h, 0.0)):
		return p + Vector3(0.0, h, 0.0)
	if not _inside_skin(p):
		return p
	var lo: float = 0.0
	for i: int in 6:
		var mid: float = 0.5 * (lo + h)
		if _inside_skin(p + Vector3(0.0, mid, 0.0)):
			lo = mid
		else:
			h = mid
	return p + Vector3(0.0, lo, 0.0)


func _inside_skin(p: Vector3) -> bool:
	return _clamp_into_skin(p, LIFT_INSET).is_equal_approx(p)


## Właz wejściowy pod tunelem (R42/R45: otwarty, z klapą w dół) zamknięty
## płytą podłogi: w locie się po nim przechodzi do nosa.
func close_belly_hatch() -> void:
	var floor_mi: MeshInstance3D = _find_mesh("R42_Passage_Floor")
	var mat: Material = floor_mi.get_active_material(0) if floor_mi != null else null
	var any: bool = false
	for n: Node in model.find_children("*", "MeshInstance3D", true, false):
		var nm: String = String(n.name)
		if nm.begins_with("R42_Open_Hatch") or nm.begins_with("R45_Lid_") or nm.begins_with("R45_Hinge_Leaf") \
				or nm.begins_with("R45_Hatch_Reveal"):
			(n as Node3D).visible = false
			_interior_meshes.erase(n)
			any = true
	if any:
		_add_box("BellyHatchClosed", Vector3(0.0, -1.06, -2.87), Vector3(0.7, 0.025, 0.82), mat)
		var steel: StandardMaterial3D = _plain_material(Color(0.32, 0.33, 0.3), 0.6, 0.45)
		_add_box("BellyHatchHandle", Vector3(0.0, -1.04, -2.6), Vector3(0.14, 0.02, 0.025), steel)


## Właz w dachu radia (B-17F: otwarty, karabin .30 na wsporniku): wycięcie
## poszycia w shaderze, rama, odchylona klapa jako owiewka i poprzeczka,
## na której wisi karabin (czop `pivot`). Wręga R36 nad włazem schowana
## (zasłaniała celownik). `hatch` = (półszerokość, z przód, z tył).
func open_roof_hatch(hatch: Vector3, pivot: Vector3) -> void:
	if skin != null:
		var sm: ShaderMaterial = skin.get_surface_override_material(0) as ShaderMaterial
		if sm != null:
			sm.set_shader_parameter("hatch_cut", Vector4(hatch.x, hatch.y, hatch.z, 0.85))
	# Wręgi radia R36_Radio_Ring_* (nazwy z liczbą: kropka w imporcie
	# zmienia się w "_"): po położeniu, ta nad otworem włazu.
	# Wysokość dachu nad włazem z wierzchołków tych wręg (R75 ok. 1.1 m,
	# R87 ok. 1.35 m): rama i klapa muszą leżeć w poszyciu, nie pod nim.
	var zc: float = 0.5 * (hatch.y + hatch.z)
	var ring_z: Array[float] = []
	var ring_top: Array[float] = []
	for n: Node in model.find_children("R36_Radio_Ring*", "MeshInstance3D", true, false):
		var mi: MeshInstance3D = n as MeshInstance3D
		var bb: AABB = global_transform.affine_inverse() * mi.global_transform * mi.get_aabb()
		var zc_ring: float = bb.get_center().z
		ring_z.append(zc_ring)
		ring_top.append(bb.end.y)
		if zc_ring > hatch.y and zc_ring < hatch.z:
			_drop_mesh(mi)
	var roof: float = _interp_at(ring_z, ring_top, zc, ROOF_Y_R75)
	var olive: StandardMaterial3D = _plain_material(Color(0.24, 0.26, 0.18), 0.2, 0.75)
	var steel: StandardMaterial3D = _plain_material(Color(0.32, 0.33, 0.3), 0.6, 0.45)
	var lz: float = hatch.z - hatch.y
	var y: float = roof - 0.02
	for sx: float in [-1.0, 1.0]:
		_add_box("RoofHatchFrame", Vector3(sx * (hatch.x + 0.025), y, zc), Vector3(0.05, 0.2, lz + 0.1), olive, true)
	for z: float in [hatch.y - 0.025, hatch.z + 0.025]:
		_add_box("RoofHatchFrame", Vector3(0.0, y, z), Vector3(2.0 * hatch.x + 0.1, 0.2, 0.05), olive, true)
	# Klapa odchylona do góry na przedniej krawędzi (owiewka przed strzelcem).
	var flap: MeshInstance3D = _add_box("RoofHatchFlap", Vector3.ZERO, Vector3(2.0 * hatch.x, 0.02, 0.45), olive, true)
	flap.transform = Transform3D(Basis(Vector3.RIGHT, deg_to_rad(55.0)), Vector3(0.0, y + 0.11, hatch.y - 0.02)) \
			* Transform3D(Basis.IDENTITY, Vector3(0.0, 0.0, -0.225))
	# Poprzeczka z gniazdem czopa karabinu.
	_add_box("RoofGunBar", Vector3(0.0, pivot.y - 0.14, pivot.z), Vector3(2.0 * hatch.x + 0.05, 0.025, 0.03), steel)
	_add_box("RoofGunSocket", Vector3(0.0, pivot.y - 0.115, pivot.z), Vector3(0.06, 0.03, 0.06), steel)


## Dach radia w R75 (gdy w modelu brak wręg R36_Radio_Ring*).
const ROOF_Y_R75: float = 1.12


## Liniowo między najbliższymi punktami (xs nieposortowane); poza zakresem
## najbliższy punkt, bez punktów `fallback`.
static func _interp_at(xs: Array[float], ys: Array[float], x: float, fallback: float) -> float:
	var lo: int = -1
	var hi: int = -1
	for i: int in xs.size():
		if xs[i] <= x and (lo < 0 or xs[i] > xs[lo]):
			lo = i
		if xs[i] >= x and (hi < 0 or xs[i] < xs[hi]):
			hi = i
	if lo < 0 and hi < 0:
		return fallback
	if lo < 0:
		return ys[hi]
	if hi < 0 or xs[hi] == xs[lo]:
		return ys[lo]
	return lerpf(ys[lo], ys[hi], (x - xs[lo]) / (xs[hi] - xs[lo]))


func _find_mesh(nm: String) -> MeshInstance3D:
	return model.find_child(nm, true, false) as MeshInstance3D


func _drop_mesh(mi: MeshInstance3D) -> void:
	_interior_meshes.erase(mi)
	mi.queue_free()


static func _plain_material(c: Color, metal: float, rough: float) -> StandardMaterial3D:
	var m: StandardMaterial3D = StandardMaterial3D.new()
	m.albedo_color = c
	m.metallic = metal
	m.roughness = rough
	return m


## Bryła dodana do kadłuba (układ samolotu). `exterior`: widoczna też
## z zewnątrz (rama włazu), inaczej chowana z detalami wnętrza.
func _add_box(nm: String, center: Vector3, size: Vector3, mat: Material, exterior: bool = false) -> MeshInstance3D:
	var mi: MeshInstance3D = MeshInstance3D.new()
	var bm: BoxMesh = BoxMesh.new()
	bm.size = size
	mi.mesh = bm
	mi.name = nm
	mi.position = center
	if mat != null:
		mi.material_override = mat
	add_child(mi)
	if not exterior:
		_interior_meshes.append(mi)
	return mi


## Gródź nosa za plecami nawigatora (B-17F: ściana między przedziałem
## nawigatora i bombardiera a kabiną pilotów, przejście tylko tunelem pod
## pokładem pilotów). Z nosa widać było czołową blachę wnęki pedałów kabiny
## R97 (Blacha_wneki_pedalow, po Cockpit.SHIFT z ok. -4.03, czarny prostokąt
## ok. 1.6 × 0.85 m), nad nią tył tablicy przyrządów, z boków poszycie
## i szczeliny na zewnątrz. Blacha na całym przekroju poszycia tuż przed
## wnęką (NOSE_BULKHEAD_Z), u dołu otwór tunelu (|x| < 0.34 jak kolizja
## bulkhead_s3_* w interior.tres), od strony nosa wzmocnienia (ceowniki
## pionowe, poprzeczka) i obramowanie otworu. Góra otworu (-0.15) niżej niż
## kolizja (-0.01): przy -0.01 było przez otwór widać kabinę pilotów, a niższa
## kolizja nie przepuszcza postaci z rampy tunelu na podłogę nosa (podłoga
## -0.76 + MIN_HEIGHT 0.6). Na czworakach głowa i tak zostaje pod -0.16.
## Kolizja grodzi: lico z -3.94, kapsuła trzyma kamerę dalej niż ta blacha.
const NOSE_BULKHEAD_Z: float = -4.045
const NOSE_BULKHEAD_THICK: float = 0.015
## Otwór tunelu: połowa szerokości, góra, promień zaokrąglenia narożników.
const NOSE_BULKHEAD_OPENING: Vector3 = Vector3(0.34, -0.15, 0.07)
## Góra grodzi: pod osłoną tablicy i wiatrochronem (sekcja poszycia w oknach
## jest dopełniana z sąsiadów, więc wyżej zasłaniałaby szyby kabiny).
const NOSE_BULKHEAD_TOP_Y: float = 1.3
## Wzmocnienia od strony nosa: x ceowników pionowych, y poprzeczki.
const NOSE_BULKHEAD_STIFF_X: PackedFloat32Array = [-0.72, -0.5, 0.5, 0.72]
const NOSE_BULKHEAD_STIFF_Y: float = 0.55
## Stare płyty w tym miejscu (zasłonięte nową grodzią albo z niej wystające).
const NOSE_BULKHEAD_REPLACES: PackedStringArray = ["R31_Bulkhead_S3"]
const NOSE_BULKHEAD_COLOR: Color = Color(0.36, 0.42, 0.33)
## Promień mediany promieni przekroju (przedziały po 1,5°).
const NOSE_BULKHEAD_SMOOTH: int = 4


## Przekroje przed grodzią (od strony nosa) [m], z których najniższy sufit
## wyznacza górny brzeg lica.
const NOSE_BULKHEAD_FRONT_DZ: PackedFloat32Array = [0.04, 0.08, 0.12]
## Wręga przed grodzią: szerokość do wnętrza od poszycia, odstęp od
## poszycia, odległość przed licem grodzi [m].
const NOSE_BULKHEAD_RING: Vector3 = Vector3(0.06, 0.002, 0.08)


## Obrys grodzi z promieni przekroju: mediana (pojedyncze krawędzie ram okien
## i szczeliny dawały ząbki), odstęp `inset` od poszycia, góra przycięta prosto
## na NOSE_BULKHEAD_TOP_Y (przycięcie wielokąta, bez schodków przy brzegu).
static func _bulkhead_outline(r: PackedFloat32Array, yc: float, inset: float) -> PackedVector2Array:
	var rs: PackedFloat32Array = _smooth_radii(r, NOSE_BULKHEAD_SMOOTH)
	var outline: PackedVector2Array = PackedVector2Array()
	for k: int in r.size():
		var a: float = -PI + (k + 0.5) / r.size() * TAU
		outline.append(Vector2(0.0, yc) + Vector2.from_angle(a) * maxf(0.0, rs[k] - inset))
	var cut: PackedVector2Array = PackedVector2Array([Vector2(-5.0, yc - 5.0), Vector2(5.0, yc - 5.0),
			Vector2(5.0, NOSE_BULKHEAD_TOP_Y), Vector2(-5.0, NOSE_BULKHEAD_TOP_Y)])
	var clipped: Array[PackedVector2Array] = Geometry2D.intersect_polygons(outline, cut)
	if clipped.size() == 1:
		outline = clipped[0]
		if Geometry2D.is_polygon_clockwise(outline):
			outline.reverse()
	return outline


## Mediana kołowa promieni przekroju w oknie ±`half` przedziałów.
static func _smooth_radii(r: PackedFloat32Array, half: int) -> PackedFloat32Array:
	var out: PackedFloat32Array = PackedFloat32Array()
	out.resize(r.size())
	for k: int in r.size():
		var w: Array[float] = []
		for d: int in range(-half, half + 1):
			w.append(r[(k + d + r.size()) % r.size()])
		w.sort()
		out[k] = w[half]
	return out


func add_nose_bulkhead() -> MeshInstance3D:
	if model == null or skin == null:
		return null
	for nm: String in NOSE_BULKHEAD_REPLACES:
		var old: MeshInstance3D = _find_mesh(nm)
		if old != null:
			old.get_parent().remove_child(old)
			_interior_meshes.erase(old)
			old.free()
	var z0: float = NOSE_BULKHEAD_Z
	var sec: Dictionary = _skin_section_at(z0, 240)
	var r: PackedFloat32Array = sec["r"]
	var yc: float = float(sec["yc"])
	# Górny brzeg: sufit skorupy tuż przed grodzią (od strony nosa) leży niżej
	# niż w samym przekroju i ma nierówne trójkąty; gródź sięgająca wyżej
	# chowała się za nim, a widoczny brzeg był postrzępionym obrysem sufitu.
	# Lico grodzi kończy się pod najniższym z przekrojów przed nią (gładko,
	# mediana); styk z sufitem zakrywa wręga przed grodzią.
	var r_front: PackedFloat32Array = r.duplicate()
	for dz: float in NOSE_BULKHEAD_FRONT_DZ:
		var s2: Dictionary = _skin_section_at(z0 - dz, r.size())
		var r2: PackedFloat32Array = s2["r"]
		for k: int in r.size():
			var a: float = -PI + (k + 0.5) / r.size() * TAU
			if sin(a) > 0.3:
				r_front[k] = minf(r_front[k], r2[k] + (float(s2["yc"]) - yc) * sin(a))
	var outline: PackedVector2Array = _bulkhead_outline(r_front, yc, 0.016)
	var hole: PackedVector2Array = _rounded_opening(NOSE_BULKHEAD_OPENING, yc - 3.0)
	var parts: Array[PackedVector2Array] = Geometry2D.clip_polygons(outline, hole)
	var st: SurfaceTool = SurfaceTool.new()
	st.begin(Mesh.PRIMITIVE_TRIANGLES)
	var zf: float = z0
	var zb: float = z0 + NOSE_BULKHEAD_THICK
	for poly: PackedVector2Array in parts:
		if Geometry2D.is_polygon_clockwise(poly):
			continue  # dziura (przy otworze sięgającym spodu nie powstaje)
		var tri: PackedInt32Array = Geometry2D.triangulate_polygon(poly)
		for t: int in range(0, tri.size(), 3):
			var a: Vector2 = poly[tri[t]]
			var b: Vector2 = poly[tri[t + 1]]
			var c: Vector2 = poly[tri[t + 2]]
			# Lico od strony nosa (normalna -Z) i od kabiny (+Z).
			_bh_tri(st, Vector3(a.x, a.y, zf), Vector3(b.x, b.y, zf), Vector3(c.x, c.y, zf), Vector3.FORWARD)
			_bh_tri(st, Vector3(a.x, a.y, zb), Vector3(c.x, c.y, zb), Vector3(b.x, b.y, zb), Vector3.BACK)
	# Wręga przed grodzią pod sufitem: postrzępiony brzeg skorupy przy
	# grodzi (nierówne trójkąty sufitu na styku z kabiną) zakrywa pierścień
	# NOSE_BULKHEAD_RING przed nim, od wnętrza do poszycia; widać
	# gładki wewnętrzny brzeg wręgi i jej przekrój z gładkim sufitem.
	var zr: float = z0 - NOSE_BULKHEAD_RING.z
	var sr: Dictionary = _skin_section_at(zr, r.size())
	var rr: PackedFloat32Array = _smooth_radii(sr["r"], NOSE_BULKHEAD_SMOOTH)
	var ycr: float = float(sr["yc"])
	var inner: PackedVector2Array = PackedVector2Array()
	var outer: PackedVector2Array = PackedVector2Array()
	for k: int in rr.size():
		var a: float = -PI + (k + 0.5) / rr.size() * TAU
		if sin(a) < 0.15:
			continue
		var d: Vector2 = Vector2.from_angle(a)
		inner.append(Vector2(0.0, ycr) + d * (rr[k] - NOSE_BULKHEAD_RING.x))
		# Do poszycia (bez wystawania na zewnątrz w miejscach niższych niż mediana).
		outer.append(Vector2(0.0, ycr) + d * (minf(rr[k], (sr["r"] as PackedFloat32Array)[k]) - NOSE_BULKHEAD_RING.y))
	for i: int in inner.size() - 1:
		var a: Vector2 = inner[i]
		var b: Vector2 = inner[i + 1]
		var c: Vector2 = outer[i + 1]
		var d2: Vector2 = outer[i]
		_bh_quad(st, Vector3(a.x, a.y, zr), Vector3(b.x, b.y, zr), Vector3(c.x, c.y, zr), Vector3(d2.x, d2.y, zr), Vector3.FORWARD)
		# Wewnętrzny brzeg (grubość wręgi do lica grodzi).
		var n: Vector3 = Vector3(-(a.x + b.x), -(a.y + b.y) + 2.0 * ycr, 0.0).normalized()
		_bh_quad(st, Vector3(a.x, a.y, zr), Vector3(b.x, b.y, zr), Vector3(b.x, b.y, zf), Vector3(a.x, a.y, zf), n)
	# Krawędź otworu (grubość blachy) i obramowanie z obu stron.
	# Od spodu poszycia przy brzegu obramowania (niżej wystawałoby na zewnątrz).
	var rim_x: float = NOSE_BULKHEAD_OPENING.x + 0.035
	var rim_bottom: float = maxf(_outline_bottom(outline, rim_x), _outline_bottom(outline, -rim_x)) + 0.01
	var rim: PackedVector2Array = _rounded_opening(NOSE_BULKHEAD_OPENING, rim_bottom)
	var rim_out: PackedVector2Array = _rounded_opening(NOSE_BULKHEAD_OPENING + Vector3(0.035, 0.035, 0.035), rim_bottom)
	for i: int in rim.size() - 1:
		var a: Vector2 = rim[i]
		var b: Vector2 = rim[i + 1]
		var n: Vector3 = Vector3(b.y - a.y, a.x - b.x, 0.0).normalized() * -1.0
		_bh_quad(st, Vector3(a.x, a.y, zf - 0.008), Vector3(b.x, b.y, zf - 0.008),
				Vector3(b.x, b.y, zb + 0.008), Vector3(a.x, a.y, zb + 0.008), n)
		for side: float in [-1.0, 1.0]:
			var zz: float = (zf - 0.008) if side < 0.0 else (zb + 0.008)
			var c: Vector2 = rim_out[i]
			var d: Vector2 = rim_out[i + 1]
			var nn: Vector3 = Vector3(0.0, 0.0, side)
			if side < 0.0:
				_bh_quad(st, Vector3(a.x, a.y, zz), Vector3(c.x, c.y, zz), Vector3(d.x, d.y, zz), Vector3(b.x, b.y, zz), nn)
			else:
				_bh_quad(st, Vector3(a.x, a.y, zz), Vector3(b.x, b.y, zz), Vector3(d.x, d.y, zz), Vector3(c.x, c.y, zz), nn)
			# Zewnętrzny brzeg obramowania do blachy.
			var zp: float = zf if side < 0.0 else zb
			var no: Vector3 = Vector3(d.y - c.y, c.x - d.x, 0.0).normalized()
			if side < 0.0:
				_bh_quad(st, Vector3(c.x, c.y, zz), Vector3(c.x, c.y, zp), Vector3(d.x, d.y, zp), Vector3(d.x, d.y, zz), no)
			else:
				_bh_quad(st, Vector3(c.x, c.y, zp), Vector3(c.x, c.y, zz), Vector3(d.x, d.y, zz), Vector3(d.x, d.y, zp), no)
	# Ceowniki pionowe od podłogi nosa do poszycia i poprzeczka (od strony nosa).
	var floor_y: float = -0.78
	for x: float in NOSE_BULKHEAD_STIFF_X:
		var top: float = _outline_top(outline, x) - 0.01
		if top > floor_y + 0.2:
			_bh_box(st, Vector3(x, 0.5 * (top + floor_y), zf - 0.0125), Vector3(0.045, top - floor_y, 0.025))
	var half: float = _outline_half_width(outline, NOSE_BULKHEAD_STIFF_Y) - 0.01
	if half > 0.1:
		_bh_box(st, Vector3(0.0, NOSE_BULKHEAD_STIFF_Y, zf - 0.035), Vector3(2.0 * half, 0.04, 0.02))
	st.generate_tangents()
	var mi: MeshInstance3D = MeshInstance3D.new()
	mi.name = "NoseBulkhead"
	mi.mesh = st.commit()
	mi.material_override = _nose_bulkhead_material()
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_ON
	model.add_child(mi)
	mi.transform = _xf_to_self(model).affine_inverse()
	_interior_meshes.append(mi)
	return mi


## Farba wnętrza jak strona wewnętrzna poszycia (fuselage_skin.gdshader,
## inside_albedo). Lakier R97 z tekstury wychodził prawie czarny.
func _nose_bulkhead_material() -> Material:
	var p: StandardMaterial3D = _plain_material(NOSE_BULKHEAD_COLOR, 0.1, 0.8)
	p.cull_mode = BaseMaterial3D.CULL_DISABLED
	return p


## Obrys otworu tunelu (połowa szerokości x, góra y, promień narożników z),
## od `bottom` w górę, przeciwnie do wskazówek zegara.
static func _rounded_opening(o: Vector3, bottom: float) -> PackedVector2Array:
	var pts: PackedVector2Array = PackedVector2Array()
	pts.append(Vector2(o.x, bottom))
	for i: int in 9:
		var a: float = i / 8.0 * PI * 0.5
		pts.append(Vector2(o.x - o.z, o.y - o.z) + Vector2(cos(a), sin(a)) * o.z)
	for i: int in 9:
		var a: float = PI * 0.5 + i / 8.0 * PI * 0.5
		pts.append(Vector2(-o.x + o.z, o.y - o.z) + Vector2(cos(a), sin(a)) * o.z)
	pts.append(Vector2(-o.x, bottom))
	return pts


static func _outline_top(outline: PackedVector2Array, x: float) -> float:
	var best: float = -INF
	for i: int in outline.size():
		var a: Vector2 = outline[i]
		var b: Vector2 = outline[(i + 1) % outline.size()]
		if (a.x - x) * (b.x - x) <= 0.0 and absf(a.x - b.x) > 1e-6:
			best = maxf(best, lerpf(a.y, b.y, (x - a.x) / (b.x - a.x)))
	return best


static func _outline_bottom(outline: PackedVector2Array, x: float) -> float:
	var best: float = INF
	for i: int in outline.size():
		var a: Vector2 = outline[i]
		var b: Vector2 = outline[(i + 1) % outline.size()]
		if (a.x - x) * (b.x - x) <= 0.0 and absf(a.x - b.x) > 1e-6:
			best = minf(best, lerpf(a.y, b.y, (x - a.x) / (b.x - a.x)))
	return best


static func _outline_half_width(outline: PackedVector2Array, y: float) -> float:
	var best: float = 0.0
	for i: int in outline.size():
		var a: Vector2 = outline[i]
		var b: Vector2 = outline[(i + 1) % outline.size()]
		if (a.y - y) * (b.y - y) <= 0.0 and absf(a.y - b.y) > 1e-6:
			best = maxf(best, absf(lerpf(a.x, b.x, (y - a.y) / (b.y - a.y))))
	return best


static func _bh_tri(st: SurfaceTool, a: Vector3, b: Vector3, c: Vector3, n: Vector3) -> void:
	for p: Vector3 in [a, b, c]:
		st.set_normal(n)
		st.set_uv(Vector2(p.x, -p.y) * 0.6)
		st.add_vertex(p)


static func _bh_quad(st: SurfaceTool, a: Vector3, b: Vector3, c: Vector3, d: Vector3, n: Vector3) -> void:
	_bh_tri(st, a, b, c, n)
	_bh_tri(st, a, c, d, n)


static func _bh_box(st: SurfaceTool, c: Vector3, s: Vector3) -> void:
	var h: Vector3 = 0.5 * s
	for ax: int in 3:
		for sgn: float in [-1.0, 1.0]:
			var n: Vector3 = Vector3.ZERO
			n[ax] = sgn
			var u: Vector3 = Vector3.ZERO
			var v: Vector3 = Vector3.ZERO
			u[(ax + 1) % 3] = h[(ax + 1) % 3]
			v[(ax + 2) % 3] = h[(ax + 2) % 3]
			var o: Vector3 = c + n * h[ax]
			if sgn > 0.0:
				_bh_quad(st, o - u - v, o + u - v, o + u + v, o - u + v, n)
			else:
				_bh_quad(st, o - u - v, o - u + v, o + u + v, o + u - v, n)
