## Ruchomy karabin .50 (Browning AN/M2) na mocowaniu obrotowym: model
## szczegółowy (tools/build_mg50.py, na bazie modelu użytkownika mg50.glb)
## przeskalowany do długości AN/M2, widełki obrotu w poziomie, kołyska podniesienia, celownik
## pierścieniowy i taśma z amunicją. Pojedynczy (burty, policzki) albo
## podwójny (ogon). Celuje w kierunku w układzie kadłuba z ograniczeniami
## kątów; obsadzony przez załoganta na stanowisku `station` idzie za jego
## wzrokiem (AircraftNode._update_guns).
## Lokalnie: -Z = kierunek strzału w położeniu spoczynkowym, +Y w górę,
## punkt obrotu (czop kołyski) w początku układu.
## Źródła: AN 01-20EG-1, FM 23-65 (wymiary AN/M2: 1.45 m, lufa 0.91 m).
class_name FlexibleGun
extends CrewWeapon

## Model z Rodin Gen-2.5-Max ze zdjęć (tools/prep_rodin_max.py m2), w układzie
## i wymiarach mg50_detail.glb (poprzedni model, zostaje jako zapas).
const MODEL_PATH: String = "res://assets/models/b17g/guns/mg50_rodin.glb"
## Długość modelu od tłumika płomieni do rękojeści [m] (z pliku GLB).
const MODEL_LENGTH: float = 1.487
## Wylot lufy, góra pokrywy i bok komory w układzie modelu.
const MUZZLE_Z: float = -0.88
const COVER_TOP: float = 0.088
const RECEIVER_HALF_W: float = 0.0625
## Długość AN/M2 .50 (wersja lotnicza, cienka perforowana osłona lufy).
## Karabin .30 (AN/M2 7.62 mm, radio B-17F) to ten sam model w skali 1.0 m.
const REAL_LENGTH: float = 1.45
## Czop mocowania w układzie modelu: pod przodem komory zamka.
const PIVOT_IN_MODEL: Vector3 = Vector3(0.0, -0.085, 0.0)
## Kąt obrotu na sekundę: ręczne prowadzenie przez strzelca.
const SLEW_RATE: float = 8.0
## Oko strzelca za celownikiem pierścieniowym (wzdłuż osi luf) [m].
const EYE_BEHIND_RING: float = 0.3
## Mocowania: czop z widełkami (burty, radio; opcjonalnie słupek), gniazdo
## kulowe w oszkleniu (nos i policzki B-17F: lufa przechodzi przez kulę
## osadzoną w pleksi, karabin obraca się wokół niej), poprzeczka od burty do
## burty z czopem (ogon: kołyska na belce w otworze strzelnicy).
const MOUNT_PINTLE: int = 0
const MOUNT_SOCKET: int = 1
const MOUNT_CROSSBAR: int = 2
## Ile głowa strzelca przesuwa się za celownikiem (x: bok, y: pion, z: wzdłuż).
const HEAD_SHIFT: Vector3 = Vector3(0.06, 0.1, 0.08)

## Ograniczenia: x = min, y = max [rad] (yaw + w lewo, pitch + w górę).
var yaw_limits: Vector2 = Vector2(-0.8, 0.8)
var pitch_limits: Vector2 = Vector2(-0.6, 0.6)
var yaw: float = 0.0
var pitch: float = 0.0
var target_yaw: float = 0.0
var target_pitch: float = 0.0
## Odstęp luf podwójnego karabinu (0 = pojedynczy).
var twin_spacing: float = 0.0
## Modele karabinów (1 albo 2) w kołysce.
var guns: Array[Node3D] = []
## Skąd idzie taśma (skrzynka amunicji, układ rodzica); NAN.x = bez rynny.
## Podwójny: punkt dla prawego karabinu, lewy dostaje lustrzany w x.
var feed_anchor: Vector3 = Vector3(NAN, 0.0, 0.0)
## Długość karabinu [m]: 1.45 (.50) albo ok. 1.0 (.30).
var length_m: float = REAL_LENGTH
## Rodzaj mocowania (MOUNT_*) i jego wymiar: dla gniazda odległość czopu
## (gniazda w szybie) od komory zamka wzdłuż lufy, dla poprzeczki połowa
## jej szerokości (od burty do burty).
var mount_kind: int = MOUNT_PINTLE
var mount_size: float = 0.0

var _swivel: Node3D
var _cradle: Node3D
var _mats: Dictionary = {}
## Rynny taśmy: [MeshInstance3D, początek w kołysce, koniec w układzie rodzica].
var _chutes: Array = []
var _ring_pos: Vector3 = Vector3.ZERO
## Oko strzelca w spoczynku (układ rodzica); NAN.x = za pierścieniem.
var eye_point: Vector3 = Vector3(NAN, 0.0, 0.0)
var _muzzles: Array[Node3D] = []
## Odrzut przy strzelaniu: drgania kołyski [rad] i cofnięcie [m].
const RECOIL_JITTER_RAD: float = 0.006
const RECOIL_KICK_M: float = 0.012
var _recoil: float = 0.0
var _recoil_rng: RandomNumberGenerator = RandomNumberGenerator.new()

static var _scene: PackedScene


static func model_scale_for(len_m: float) -> float:
	return len_m / MODEL_LENGTH


static func model_scale() -> float:
	return model_scale_for(REAL_LENGTH)


## Buduje karabin w `pivot` (układ rodzica), skierowany w `rest_dir`.
## limits_deg = (yaw min, yaw max, pitch min, pitch max) w stopniach.
## post_len > 0: słupek mocowania w dół od czopa (np. do parapetu okna).
static func create(gun_name: String, pivot: Vector3, rest_dir: Vector3, limits_deg: Vector4,
		spacing: float = 0.0, post_len: float = 0.0, feed: Vector3 = Vector3(NAN, 0.0, 0.0),
		length_m: float = REAL_LENGTH, mount: Vector2 = Vector2.ZERO) -> FlexibleGun:
	var g: FlexibleGun = FlexibleGun.new()
	g.name = gun_name
	g.transform = Transform3D(Basis.looking_at(rest_dir.normalized(), Vector3.UP), pivot)
	g.yaw_limits = Vector2(deg_to_rad(limits_deg.x), deg_to_rad(limits_deg.y))
	g.pitch_limits = Vector2(deg_to_rad(limits_deg.z), deg_to_rad(limits_deg.w))
	g.twin_spacing = spacing
	g.feed_anchor = feed
	g.length_m = length_m
	g.mount_kind = int(mount.x)
	g.mount_size = mount.y
	g._build(post_len)
	g._apply()
	return g


## Wszystkie karabiny z danych wnętrza (gun_* w InteriorData).
static func build_all(interior: InteriorData, parent: Node3D) -> Array[FlexibleGun]:
	var out: Array[FlexibleGun] = []
	for i: int in interior.gun_names.size():
		var g: FlexibleGun = create(interior.gun_names[i], interior.gun_pivots[i], interior.gun_rest_dirs[i],
				interior.gun_limits_deg[i], interior.gun_twin_spacing[i], interior.gun_post_len[i],
				interior.gun_feed(i), interior.gun_length(i), interior.gun_mount(i))
		g.station = StringName(interior.gun_stations[i])
		g.eye_point = interior.gun_eye(i)
		g.caliber_30 = interior.gun_length(i) < 1.2
		parent.add_child(g)
		out.append(g)
	return out


## Zastępuje karabiny-rekwizyty w modelu użytkownika (grupy węzłów
## "<prefiks>_steel", "_jacket", ... z modelu mg50.glb) ruchomymi
## karabinami w tym samym miejscu i kierunku. `parent` musi być w drzewie.
## `names`: nazwy karabinów (domyślnie z prefiksu, np. "MG50_Port_Prop" -> "PortGun").
static func replace_props(model_root: Node3D, parent: Node3D, prefixes: PackedStringArray,
		limits_deg: Vector4 = Vector4(-30, 30, -25, 25), names: PackedStringArray = PackedStringArray()) -> Array[FlexibleGun]:
	var out: Array[FlexibleGun] = []
	var to_parent: Transform3D = parent.global_transform.affine_inverse()
	for k: int in prefixes.size():
		var pre: String = prefixes[k]
		var ref: Node3D = model_root.find_child(pre + "_steel", true, false) as Node3D
		if ref == null:
			continue
		var t: Transform3D = to_parent * ref.global_transform
		var dir: Vector3 = (t.basis * Vector3.FORWARD).normalized()
		var gun_name: String = names[k] if k < names.size() else pre.replace("MG50_", "").replace("_Prop", "") + "Gun"
		var g: FlexibleGun = create(gun_name, t * PIVOT_IN_MODEL, dir, limits_deg)
		parent.add_child(g)
		out.append(g)
		for mi: Node in model_root.find_children(pre + "_*", "MeshInstance3D", true, false):
			(mi as Node3D).visible = false
	return out


## Celuj w kierunku `dir` (układ rodzica, np. kadłuba); kąty przycięte do
## ograniczeń mocowania.
func aim_direction(dir: Vector3) -> void:
	var l: Vector3 = transform.basis.inverse() * dir.normalized()
	target_yaw = clampf(atan2(-l.x, -l.z), yaw_limits.x, yaw_limits.y)
	target_pitch = clampf(atan2(l.y, Vector2(l.x, l.z).length()), pitch_limits.x, pitch_limits.y)


## Natychmiast ustawia kąty (bez prowadzenia).
func snap() -> void:
	yaw = target_yaw
	pitch = target_pitch
	_apply()


func update(dt: float) -> void:
	yaw = move_toward(yaw, target_yaw, SLEW_RATE * dt)
	pitch = move_toward(pitch, target_pitch, SLEW_RATE * dt)
	var firing: bool = false
	for f: GunFx in gun_fx:
		firing = firing or f.trigger
	# Odrzut: przy ogniu ciągłym kołyska drży i cofa się na amortyzatorach.
	_recoil = move_toward(_recoil, 1.0 if firing else 0.0, dt * 20.0)
	_apply()


func is_firing() -> bool:
	return _recoil > 0.0


## Kierunek luf w układzie rodzica.
func barrel_direction() -> Vector3:
	return transform.basis * (Basis(Vector3.UP, yaw) * Basis(Vector3.RIGHT, pitch) * Vector3.FORWARD)


func target_direction() -> Vector3:
	return transform.basis * (Basis(Vector3.UP, target_yaw) * Basis(Vector3.RIGHT, target_pitch) * Vector3.FORWARD)


func muzzle_nodes() -> Array[Node3D]:
	return _muzzles


## Wyloty luf w układzie rodzica.
func muzzle_positions() -> PackedVector3Array:
	var out: PackedVector3Array = PackedVector3Array()
	var s: float = model_scale_for(length_m)
	for gm: Node3D in guns:
		var local: Vector3 = gm.position + Vector3(0.0, 0.0, MUZZLE_Z) * s
		out.append(transform * (Basis(Vector3.UP, yaw) * (Basis(Vector3.RIGHT, pitch) * local)))
	return out


## Gdzie jest oko strzelca, który celuje przez pierścień (układ rodzica):
## kamera obsadzonego stanowiska patrzy wzdłuż linii celownika.
## Głowa strzelca nie jeździ z karabinem po całym łuku (przy ogonie i nosie
## wychodziłaby przez oszklenie): oko idzie za celownikiem najwyżej o
## HEAD_SHIFT (w bok, w pionie, wzdłuż) od położenia przy karabinie w spoczynku.
func sight_eye_point() -> Vector3:
	var rest: Vector3 = _ring_pos + Vector3(0.0, 0.0, EYE_BEHIND_RING)
	if not is_nan(eye_point.x):
		rest = transform.affine_inverse() * eye_point
	var on_line: Vector3 = Basis(Vector3.UP, yaw) * (Basis(Vector3.RIGHT, pitch) * rest)
	var d: Vector3 = (on_line - rest).clamp(-HEAD_SHIFT, HEAD_SHIFT)
	return transform * (rest + d)


func _to_parent(cradle_local: Vector3) -> Vector3:
	return transform * (Basis(Vector3.UP, yaw) * (Basis(Vector3.RIGHT, pitch) * cradle_local))


func _apply() -> void:
	_swivel.basis = Basis(Vector3.UP, yaw)
	_cradle.basis = Basis(Vector3.RIGHT, pitch)
	_cradle.position = Vector3.ZERO
	if _recoil > 0.0:
		var j: float = RECOIL_JITTER_RAD * _recoil
		_cradle.basis = _cradle.basis * Basis.from_euler(Vector3(_recoil_rng.randf_range(-j, j), _recoil_rng.randf_range(-j, j), 0.0))
		_cradle.position = _cradle.basis * Vector3(0.0, 0.0, RECOIL_KICK_M * _recoil * _recoil_rng.randf())
	# Rynny taśmy są wiotkie: rozciągnięte między podajnikiem a skrzynką.
	var inv: Transform3D = transform.affine_inverse()
	for c: Array in _chutes:
		var mi: MeshInstance3D = c[0]
		var a: Vector3 = inv * _to_parent(c[1])
		var b: Vector3 = inv * (c[2] as Vector3)
		var d: Vector3 = b - a
		var z: Vector3 = d.normalized()
		var ref: Vector3 = Vector3.UP if absf(z.dot(Vector3.UP)) < 0.9 else Vector3.RIGHT
		var x: Vector3 = ref.cross(z).normalized()
		mi.transform = Transform3D(Basis(x, z.cross(x), z), 0.5 * (a + b))
		(mi.mesh as BoxMesh).size = Vector3(0.1, 0.035, d.length())


# --- budowa ---------------------------------------------------------------------

func _build(post_len: float) -> void:
	_swivel = Node3D.new()
	_swivel.name = "Swivel"
	add_child(_swivel)
	_cradle = Node3D.new()
	_cradle.name = "Cradle"
	_swivel.add_child(_cradle)
	var s: float = model_scale_for(length_m)
	# Położenie modelu w kołysce: zwykle czop pod komorą zamka; w gnieździe
	# czop (początek układu) leży na osi lufy, a karabin jest cofnięty o tyle,
	# ile jest od komory zamka do kuli.
	var base: Vector3 = -PIVOT_IN_MODEL * s
	if mount_kind == MOUNT_SOCKET:
		base = Vector3(0.0, 0.0, mount_size)
	var xs: Array[float] = [0.0]
	if twin_spacing > 0.0:
		xs = [-0.5 * twin_spacing, 0.5 * twin_spacing]
	for k: int in xs.size():
		var gm: Node3D = _instance_model()
		gm.name = "MG50" + ("" if xs.size() == 1 else ("L" if k == 0 else "R"))
		gm.scale = Vector3.ONE * s
		gm.position = Vector3(xs[k], 0.0, 0.0) + base
		_cradle.add_child(gm)
		guns.append(gm)
		var mz: Node3D = Node3D.new()
		mz.name = "Muzzle" + ("" if xs.size() == 1 else ("L" if k == 0 else "R"))
		mz.position = gm.position + Vector3(0.0, 0.0, MUZZLE_Z) * s
		_cradle.add_child(mz)
		_muzzles.append(mz)
		# Taśma wchodzi z boku komory: pojedynczy z lewej, podwójny z zewnątrz.
		var feed_side: float = -1.0 if xs.size() == 1 else signf(xs[k])
		if xs.size() == 1 and not is_nan(feed_anchor.x):
			# Pojedynczy: taśma z tej strony, po której stoi skrzynka.
			feed_side = signf((transform.affine_inverse() * feed_anchor).x)
		var anchor: Vector3 = feed_anchor
		if not is_nan(anchor.x) and xs.size() > 1:
			# Każdy z pary karabinów bierze taśmę ze swojej strony kadłuba.
			anchor.x = absf(anchor.x) * signf((transform.basis * Vector3(xs[k], 0.0, 0.0)).x)
		_build_belt(gm.position, feed_side, s, anchor)
	_build_cradle(xs, s)
	_build_sight(s, base)
	if mount_kind == MOUNT_SOCKET:
		_build_socket()
	else:
		_build_yoke(post_len)
	if mount_kind == MOUNT_CROSSBAR:
		_build_crossbar()



func _instance_model() -> Node3D:
	if _scene == null and ResourceLoader.exists(MODEL_PATH):
		_scene = load(MODEL_PATH) as PackedScene
	if _scene != null:
		return _scene.instantiate() as Node3D
	# Bez modelu (np. brak importu): uproszczona bryła o tych samych wymiarach.
	var n: Node3D = Node3D.new()
	_box(Vector3(0.0, 0.0, 0.22), Vector3(0.15, 0.17, 0.78), "gunmetal", "Receiver", n)
	_cyl(Vector3(0.0, 0.0, -0.5), Vector3.FORWARD, 0.029, 0.7, "gunmetal", "Jacket", n)
	return n


## Kołyska pod komorą zamka (podwójny: wspólna rama z uchwytami).
func _build_cradle(xs: Array[float], s: float) -> void:
	var w: float = 0.12 if xs.size() == 1 else twin_spacing + 0.14
	if mount_kind == MOUNT_SOCKET:
		return  # karabin niesie kula gniazda (_build_socket)
	_box(Vector3(0.0, -0.012, 0.03), Vector3(w, 0.024, 0.16), "olive", "CradlePlate", _cradle)
	_box(Vector3(0.0, -0.035, 0.03), Vector3(0.05, 0.03, 0.05), "steel", "Trunnion", _cradle)
	if xs.size() > 1:
		# Ogon: rama łącząca karabiny i rękojeści sterowe pośrodku.
		var rear_z: float = 0.64 * s
		_box(Vector3(0.0, 0.02, rear_z - 0.08), Vector3(w, 0.03, 0.03), "olive", "RearBar", _cradle)
		for sx: float in [-1.0, 1.0]:
			_cyl(Vector3(sx * 0.05, -0.04, rear_z - 0.04), Vector3.UP, 0.015, 0.12, "leather", "Handle", _cradle)


## Celownik pierścieniowy z muszką (Mk 9 ring and post).
## `base`: położenie modelu karabinu w kołysce (oś lufy na wysokości base.y).
func _build_sight(s: float, base: Vector3) -> void:
	var top: float = COVER_TOP * s + base.y
	var ring_z: float = 0.32 * s + base.z
	var post_z: float = -0.62 * s + base.z
	var ring_h: float = top + 0.09
	_box(Vector3(0.0, top + 0.035, ring_z), Vector3(0.012, 0.07, 0.012), "steel", "RingStem", _cradle)
	var ring: MeshInstance3D = MeshInstance3D.new()
	var t: TorusMesh = TorusMesh.new()
	t.inner_radius = 0.052
	t.outer_radius = 0.058
	t.rings = 24
	t.ring_segments = 6
	ring.mesh = t
	ring.material_override = _mat("steel")
	ring.transform = Transform3D(Basis(Vector3.RIGHT, PI * 0.5), Vector3(0.0, ring_h, ring_z))
	ring.name = "RingSight"
	_ring_pos = Vector3(0.0, ring_h, ring_z)
	_cradle.add_child(ring)
	for a: float in [0.0, PI * 0.5]:
		_box(Vector3(0.0, ring_h, ring_z), Vector3(0.11, 0.004, 0.004), "steel", "RingCross", _cradle).rotate_object_local(Vector3.FORWARD, a)
	# Muszka na osłonie lufy (na tej samej wysokości co środek pierścienia).
	var jacket_top: float = 0.029 * s + base.y
	_box(Vector3(0.0, 0.5 * (jacket_top + ring_h), post_z), Vector3(0.006, ring_h - jacket_top, 0.006), "steel", "FrontPost", _cradle)
	_cyl(Vector3(0.0, ring_h, post_z), Vector3.UP, 0.008, 0.012, "brass", "Bead", _cradle)
	_cyl(Vector3(0.0, jacket_top - 0.01, post_z), Vector3.FORWARD, 0.034, 0.03, "steel", "PostClamp", _cradle)


## Taśma z nabojami: z okna podajnika w bok i w dół (ogniwa M2, mosiądz).
## Z rynną (anchor) taśma jest krótka, dalej idzie rynna do skrzynki.
func _build_belt(gun_pos: Vector3, side: float, s: float, anchor: Vector3) -> void:
	var start: Vector3 = gun_pos + Vector3(side * (RECEIVER_HALF_W + 0.01) * s, 0.035 * s, 0.02 * s)
	var chute: bool = not is_nan(anchor.x)
	var n: int = 6 if chute else 12
	var drop: float = 0.1 if chute else 0.3
	var end: Vector3 = start
	for k: int in n:
		var t: float = float(k) / float(n - 1)
		var p: Vector3 = start + Vector3(side * (0.03 + 0.06 * sin(t * 1.4)), -drop * t * t - 0.02 * t, 0.03 * t)
		end = p
		_cyl(p, Vector3(0.0, 0.0, 1.0), 0.0105, 0.09, "brass", "Round%d" % k, _cradle)
		_box(p + Vector3(0.0, 0.0, -0.05), Vector3(0.016, 0.016, 0.012), "gunmetal", "Tip%d" % k, _cradle)
		_box(p + Vector3(side * 0.003, 0.0, 0.0), Vector3(0.006, 0.026, 0.05), "gunmetal", "Link%d" % k, _cradle)
	if chute:
		var mi: MeshInstance3D = MeshInstance3D.new()
		mi.mesh = BoxMesh.new()
		mi.material_override = _mat("chute")
		mi.name = "FeedChute"
		add_child(mi)
		_chutes.append([mi, end + Vector3(0.0, -0.01, 0.0), anchor])


## Gniazdo kulowe w oszkleniu: nieruchomy kołnierz z pierścieniem
## dociskowym (oś wzdłuż kierunku spoczynkowego) i kula obracająca się
## z karabinem, przez którą przechodzi osłona lufy.
func _build_socket() -> void:
	var c: Vector3 = Vector3.ZERO
	_cyl(c, Vector3.FORWARD, 0.085, 0.012, "olive", "SocketFlange", self)
	_cyl(c + Vector3(0.0, 0.0, 0.012), Vector3.FORWARD, 0.068, 0.014, "steel", "SocketRetainer", self)
	for k: int in 6:
		var a: float = TAU * float(k) / 6.0
		_cyl(c + Vector3(cos(a) * 0.076, sin(a) * 0.076, -0.008), Vector3.FORWARD, 0.006, 0.01, "steel", "SocketBolt%d" % k, self)
	var ball: MeshInstance3D = MeshInstance3D.new()
	var sm: SphereMesh = SphereMesh.new()
	sm.radius = 0.055
	sm.height = 0.11
	sm.radial_segments = 16
	sm.rings = 8
	ball.mesh = sm
	ball.material_override = _mat("steel")
	ball.position = c
	ball.name = "SocketBall"
	_cradle.add_child(ball)
	# Obejma osłony lufy za kulą.
	_cyl(c + Vector3(0.0, 0.0, 0.07), Vector3.FORWARD, 0.036, 0.04, "gunmetal", "SocketCollar", _cradle)


## Poprzeczka od burty do burty pod czopem (ogon): czop stoi na belce.
func _build_crossbar() -> void:
	var y: float = -0.05 - 0.07 - 0.012
	_box(Vector3(0.0, y, 0.03), Vector3(2.0 * mount_size, 0.024, 0.06), "olive", "Crossbar", self)
	_box(Vector3(0.0, y + 0.004, 0.03), Vector3(0.12, 0.03, 0.09), "steel", "CrossbarPad", self)
	for sx: float in [-1.0, 1.0]:
		_box(Vector3(sx * (mount_size - 0.02), y, 0.03), Vector3(0.04, 0.08, 0.08), "olive", "CrossbarFoot", self)


## Widełki obrotu (obracają się z karabinem w poziomie) i słupek mocowania.
func _build_yoke(post_len: float) -> void:
	var y0: float = -0.05
	for sx: float in [-1.0, 1.0]:
		_box(Vector3(sx * 0.045, y0 + 0.015, 0.03), Vector3(0.014, 0.05, 0.05), "olive", "YokeArm", _swivel)
	_box(Vector3(0.0, y0 - 0.012, 0.03), Vector3(0.104, 0.024, 0.06), "olive", "YokeBridge", _swivel)
	_cyl(Vector3(0.0, y0 - 0.045, 0.03), Vector3.UP, 0.022, 0.05, "steel", "Pintle", _swivel)
	if post_len > 0.0:
		var top: float = y0 - 0.07
		_cyl(Vector3(0.0, top - 0.5 * post_len, 0.03), Vector3.UP, 0.028, post_len, "olive", "Post", self)
		_box(Vector3(0.0, top - post_len, 0.03), Vector3(0.14, 0.02, 0.14), "olive", "BasePlate", self)


# --- pomocnicze -------------------------------------------------------------------

func _mat(key: String) -> StandardMaterial3D:
	if _mats.has(key):
		return _mats[key]
	var m: StandardMaterial3D = StandardMaterial3D.new()
	match key:
		"olive":
			m.albedo_color = Color(0.24, 0.25, 0.17)
			m.roughness = 0.75
		"steel":
			m.albedo_color = Color(0.42, 0.43, 0.42)
			m.metallic = 0.75
			m.roughness = 0.45
		"gunmetal":
			m.albedo_color = Color(0.14, 0.145, 0.14)
			m.metallic = 0.6
			m.roughness = 0.55
		"brass":
			m.albedo_color = Color(0.72, 0.55, 0.26)
			m.metallic = 0.85
			m.roughness = 0.35
		"chute":
			m.albedo_color = Color(0.3, 0.31, 0.28)
			m.metallic = 0.5
			m.roughness = 0.6
		"leather":
			m.albedo_color = Color(0.2, 0.15, 0.1)
			m.roughness = 0.85
	_mats[key] = m
	return m


func _box(center: Vector3, size: Vector3, mat: String, n: String, parent: Node3D) -> MeshInstance3D:
	var mi: MeshInstance3D = MeshInstance3D.new()
	var bm: BoxMesh = BoxMesh.new()
	bm.size = size
	mi.mesh = bm
	mi.material_override = _mat(mat)
	mi.position = center
	mi.name = n
	parent.add_child(mi)
	return mi


func _cyl(center: Vector3, axis: Vector3, r: float, h: float, mat: String, n: String, parent: Node3D) -> MeshInstance3D:
	var mi: MeshInstance3D = MeshInstance3D.new()
	var cm: CylinderMesh = CylinderMesh.new()
	cm.bottom_radius = r
	cm.top_radius = r
	cm.height = h
	cm.radial_segments = 12
	cm.rings = 1
	mi.mesh = cm
	mi.material_override = _mat(mat)
	var y: Vector3 = axis.normalized()
	var ref: Vector3 = Vector3.FORWARD if absf(y.dot(Vector3.FORWARD)) < 0.9 else Vector3.RIGHT
	var x: Vector3 = ref.cross(y).normalized()
	mi.transform = Transform3D(Basis(x, y, x.cross(y)), center)
	mi.name = n
	parent.add_child(mi)
	return mi
