## Postacie załogi (paczka użytkownika B17F_R79_Zaloga): dziesięć figur
## w ustalonych pozach (bez szkieletu i animacji) na stanowiskach
## obsadzonych przez załogę AI. Figura stoi na stanowisku, dopóki nie
## zajmie go gracz: kiedy gracz siada (F), figura znika, a stanowisko
## wiąże stery albo broń jak dotąd. Po wstaniu figura wraca.
##
## Ustawienie: oko figury (z siatki "Nos" modelu) w punkcie oka gracza
## siedzącego na stanowisku (pozycja stanowiska + CrewMember.EYE_HEIGHT),
## twarz w kierunku stanowiska (station_yaw_deg). Karabiny ruchome (burty,
## ogon): oko przy celowniku karabinu w spoczynku, twarz wzdłuż lufy. Wieżyczki: figura w
## węźle obrotu (górna: azymut, kula: cała kula), więc obraca się z nią.
## Pliki GLB: +Y w górę, twarz ku +Z, początek na podłodze pod postacią
## (CZYTAJ.txt paczki), skala 1:1.
##
## Strzelcy burtowi i bombardier (on_floor) stają stopami na podłodze
## pod sobą (promień w przestrzeni kadłuba HullSpace w pierwszym kroku
## fizyki): oko przy celowniku jest niżej niż oko stojącej postaci,
## więc bez tego nogi wystawałyby przez poszycie. "fit": gdy strop nad
## postacią (promień w górę) jest niżej niż jej czubek, figura jest
## zmniejszana do MIN_FIT_SCALE (burty R75: ok. 1.43 m od podłogi do
## stropu przy oknach, postać ma 1.70 m; HIST-TODO, do decyzji użytkownika).
##
## Figury nie mają kolizji (gracz przechodzi przez nie): figura chowa się,
## gdy gracz stanie w jej obrysie, żeby kamera nie była w środku postaci.
class_name CrewFigures
extends Node3D

const DIR: String = "res://assets/models/b17g/crew/"
## Stanowisko -> plik i poprawka położenia oka [m, układ stanowiska:
## x w prawo, y w górę, z do tyłu] oraz pochylenia [°, wokół osi x].
## Stanowiska bez figury (nos, policzek, .30 radia) obsadzają w tej
## samej chwili bombardier, nawigator i radiooperator.
const FIGURES: Dictionary = {
	&"pilot": {"file": "r79_pilot.glb"},
	&"copilot": {"file": "r79_drugi_pilot.glb"},
	&"navigator": {"file": "r79_nawigator.glb"},
	&"bombardier": {"file": "r79_bombardier.glb", "on_floor": true, "fit": true},
	&"radio": {"file": "r79_radiotelegrafista.glb"},
	&"top_turret": {"file": "r79_mechanik.glb", "turret": &"TopTurret"},
	# Kula: zwinięta postać odchylona o 20° do tyłu i wpisana w kulę
	# (fit_center: środek najmniejszej kuli obejmującej figurę po odchyleniu,
	# w jej układzie; promień 0.59 m). Wnętrze kuli Sperry ma ok. 0.49 m
	# promienia, więc figura jest tu w skali 0.82 (HIST-TODO: strzelcy kuli
	# byli najniżsi w załodze, ale 1:1 postać wystaje przez poszycie).
	# Obraca się z kulą w obu osiach.
	&"ball_turret": {"file": "r79_strzelec_dolny.glb", "turret": &"BallTurret", "tilt_deg": -20.0,
			"fit_center": Vector3(0.0, 0.794, 0.063), "scale": 0.82},
	&"waist_left": {"file": "r79_strzelec_lewa_burta.glb", "on_floor": true, "fit": true},
	&"waist_right": {"file": "r79_strzelec_prawa_burta.glb", "on_floor": true, "fit": true},
	# Ogon (komora R80): oko przy celowniku (gun_eyes, 0.5 m nad
	# klęcznikami), a klęcząca postać ma 1.17 m od kolan do oka, więc nie
	# klęczy na poduszkach: kolana i stopy schodzą pod pomost, w stożku
	# ogona (z zewnątrz ich nie widać). Na klęcznikach głowa przebija dach
	# kabiny ogonowej.
	&"tail": {"file": "r79_strzelec_ogonowy.glb"},
}
## Gracz bliżej niż to (w poziomie) od oka figury: figura schowana.
const HIDE_RADIUS: float = 0.42
## Najmniejsza skala figury dopasowanej do stropu ("fit").
const MIN_FIT_SCALE: float = 0.8
## Odstęp czubka głowy od stropu [m].
const HEAD_ROOM: float = 0.03

## Gracz (ustawia PlayerCrewController.setup); null = figury zawsze widoczne.
var observer: CrewMember
## Widok z zewnątrz: figura stanowiska gracza zostaje (ktoś tam siedzi).
var observer_outside: bool = false
## Stanowisko -> korzeń figury.
var figures: Dictionary = {}
var _hull: HullSpace
var _to_floor: Array[Node3D] = []


static func available() -> bool:
	return ResourceLoader.exists(DIR + String(FIGURES[&"pilot"]["file"]))


## Figury na stanowiskach z `interior`; `weapons`: broń stanowisk (wieżyczki
## i karabiny ruchome w układzie tego węzła). Węzeł w układzie samolotu.
func build(interior: InteriorData, weapons: Array[CrewWeapon], hull: HullSpace = null) -> void:
	_hull = hull
	var turrets: Dictionary = {}
	var by_station: Dictionary = {}
	for w: CrewWeapon in weapons:
		if w is PoweredTurret:
			turrets[StringName(w.name)] = w
		elif w is FlexibleGun and w.station != &"":
			by_station[w.station] = w
	name = "CrewFigures"
	var cache: Dictionary = {}
	for st: StringName in FIGURES:
		var i: int = interior.station_index(st)
		var spec: Dictionary = FIGURES[st]
		var path: String = DIR + String(spec["file"])
		if i < 0 or not ResourceLoader.exists(path):
			continue
		var fig: Node3D = (load(path) as PackedScene).instantiate() as Node3D
		fig.name = "Figure_" + String(st)
		_tame(fig, cache)
		var eye: Vector3 = figure_eye(fig)
		fig.set_meta(&"eye", eye)
		fig.set_meta(&"fit", spec.get("fit", false))
		fig.set_meta(&"top", _figure_top(fig))
		var tilt: float = deg_to_rad(float(spec.get("tilt_deg", 0.0)))
		var fix: Vector3 = spec.get("eye_fix", Vector3.ZERO)
		var turret: PoweredTurret = turrets.get(spec.get("turret", &""), null) as PoweredTurret
		var parent: Node3D = self
		var place: Transform3D
		if turret != null:
			# Układ wieżyczki: -Z = lufy, figura (twarz +Z) obrócona o 180°.
			parent = turret.figure_mount(st == &"ball_turret")
			var b: Basis = Basis(Vector3.UP, PI) * Basis(Vector3.RIGHT, tilt)
			if spec.has("fit_center"):
				var k: float = float(spec.get("scale", 1.0))
				var ctr: Vector3 = spec["fit_center"]
				place = Transform3D(Basis(Vector3.UP, PI).scaled(Vector3.ONE * k) * Basis(Vector3.RIGHT, tilt),
						fix - Basis(Vector3.UP, PI) * (ctr * k))
			else:
				place = Transform3D(b, turret.eye_local + fix - b * eye)
		else:
			var yaw: float = deg_to_rad(interior.station_yaw_deg[i])
			var eye_at: Vector3 = interior.station_positions[i] + Vector3(0.0, CrewMember.EYE_HEIGHT, 0.0)
			var gun: FlexibleGun = by_station.get(st, null) as FlexibleGun
			if gun != null:
				var d: Vector3 = gun.barrel_direction()
				yaw = atan2(-d.x, -d.z)
				eye_at = gun.sight_eye_point()
			# Gracz patrzy w -Z przy look_yaw; figura patrzy w +Z: +180°.
			var b: Basis = Basis(Vector3.UP, yaw + PI) * Basis(Vector3.RIGHT, tilt)
			place = Transform3D(b, eye_at + Basis(Vector3.UP, yaw) * fix - b * eye)
		fig.transform = place
		parent.add_child(fig)
		figures[st] = fig
		if spec.get("on_floor", false) and parent == self:
			_to_floor.append(fig)


func _physics_process(_dt: float) -> void:
	if _to_floor.is_empty() or _hull == null or not _hull.space.is_valid():
		set_physics_process(false)
		return
	var ds: PhysicsDirectSpaceState3D = PhysicsServer3D.space_get_direct_state(_hull.space)
	if ds == null:
		return
	for fig: Node3D in _to_floor:
		var eye: Vector3 = fig.transform * (fig.get_meta(&"eye") as Vector3)
		var from: Vector3 = Vector3(fig.position.x, eye.y, fig.position.z)
		var hit: Dictionary = ds.intersect_ray(PhysicsRayQueryParameters3D.create(from, from + Vector3.DOWN * 2.5))
		if hit.is_empty():
			continue
		var floor_y: float = (hit.position as Vector3).y
		fig.position.y = floor_y
		if not fig.get_meta(&"fit", false):
			continue
		var head: Vector3 = fig.transform * (fig.get_meta(&"eye") as Vector3)
		var up_from: Vector3 = Vector3(head.x, floor_y + 0.05, head.z)
		var roof: Dictionary = ds.intersect_ray(PhysicsRayQueryParameters3D.create(up_from, up_from + Vector3.UP * 2.5))
		if roof.is_empty():
			continue
		var room: float = (roof.position as Vector3).y - floor_y - HEAD_ROOM
		var k: float = clampf(room / float(fig.get_meta(&"top")), MIN_FIT_SCALE, 1.0)
		if k < 1.0:
			fig.basis = fig.basis.orthonormalized().scaled_local(Vector3.ONE * k)
	_to_floor.clear()
	set_physics_process(false)


## Oko figury w jej układzie: nad nasadą nosa, ok. 7 cm za jego czubkiem.
static func figure_eye(fig: Node3D) -> Vector3:
	var nose: MeshInstance3D = fig.find_child("Nos", true, false) as MeshInstance3D
	if nose == null:
		return Vector3(0.0, 1.2, 0.05)
	var box: AABB = _local_box(fig, nose)
	var c: Vector3 = box.get_center()
	return Vector3(c.x, c.y + 0.035, box.end.z - 0.075)


## Wysokość czubka figury nad jej początkiem (podłogą).
static func _figure_top(fig: Node3D) -> float:
	var top: float = 0.0
	for n: Node in fig.find_children("*", "MeshInstance3D", true, false):
		top = maxf(top, _local_box(fig, n as MeshInstance3D).end.y)
	return top


static func _local_box(root: Node3D, mi: MeshInstance3D) -> AABB:
	var t: Transform3D = Transform3D.IDENTITY
	var n: Node = mi
	while n != null and n != root:
		t = (n as Node3D).transform * t
		n = n.get_parent()
	return t * mi.get_aabb()


func _process(_dt: float) -> void:
	if observer == null:
		return
	var seated: StringName = &""
	if observer.state == CrewMember.State.SEATED and not observer_outside:
		seated = observer.station_name()
	var eye: Vector3 = observer.position
	for st: StringName in figures:
		var fig: Node3D = figures[st]
		var show: bool = st != seated
		if show and not observer_outside and observer.state != CrewMember.State.SEATED:
			var head: Vector3 = _in_aircraft(fig) * (fig.get_meta(&"eye") as Vector3)
			show = Vector2(head.x - eye.x, head.z - eye.z).length() > HIDE_RADIUS \
					or absf(head.y - (eye.y + observer.eye_height())) > 0.9
		fig.visible = show


## Położenie figury w układzie samolotu (figury wieżyczek są w węzłach obrotu).
func _in_aircraft(fig: Node3D) -> Transform3D:
	var t: Transform3D = fig.transform
	var n: Node = fig.get_parent()
	while n != null and n != get_parent():
		if n is Node3D:
			t = (n as Node3D).transform * t
		n = n.get_parent()
	return t


## Materiały paczki: jednolite kolory PBR bez tekstur. Lekko matowe
## i bez połysku metalu (tkanina, skóra), wspólne między figurami.
static func _tame(fig: Node3D, cache: Dictionary) -> void:
	for n: Node in fig.find_children("*", "MeshInstance3D", true, false):
		var mi: MeshInstance3D = n as MeshInstance3D
		if mi.mesh == null:
			continue
		for s: int in mi.mesh.get_surface_count():
			var m: StandardMaterial3D = mi.mesh.surface_get_material(s) as StandardMaterial3D
			if m == null:
				continue
			var key: String = m.resource_name
			if not cache.has(key):
				var c: StandardMaterial3D = m.duplicate() as StandardMaterial3D
				if key != "Soczewka" and key != "Okucie":
					c.metallic = 0.0
					c.roughness = maxf(c.roughness, 0.75)
				cache[key] = c
			mi.set_surface_override_material(s, cache[key])
