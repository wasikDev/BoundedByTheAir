## Wieżyczka z napędem elektrycznym (Sperry: górna A-1, kulowa A-2): obrót
## w poziomie bez ograniczeń (cała kopuła / cała kula) i podniesienie
## podwójnych .50. Strzelec prowadzi ją wzrokiem jak karabin ruchomy, ale
## wieżyczka nadąża z prędkością napędu, a nie od razu.
##
## Bryła to części modelu kadłuba (R75: R71/R72_Gorna, R71/R72_Dolna):
## `from_model` przepina je pod węzły obrotu (azymut, podniesienie) bez
## zmiany położenia, więc ruchomy jest dokładnie model użytkownika.
## Lokalnie: -Z = kierunek luf w spoczynku, +Y w górę, środek obrotu w (0,0,0).
## Źródła: AN 01-20EF-1 (B-17F), Sperry A-1/A-2 (HIST-TODO: prędkości napędu).
class_name PoweredTurret
extends CrewWeapon

## Prędkości napędu [rad/s]: azymut ok. 40°/s, podniesienie ok. 30°/s.
const AZIMUTH_RATE: float = 0.7
const ELEVATION_RATE: float = 0.52

var pitch_limits: Vector2 = Vector2(-0.1, 1.5)
## Napęd elektryczny 0..1 (obroty silnika napędu z instalacji 24 V,
## AircraftNode._couple_stations): bez prądu wieżyczka stoi.
var drive: float = 1.0
var yaw: float = 0.0
var pitch: float = 0.0
var target_yaw: float = 0.0
var target_pitch: float = 0.0
## Oko strzelca w układzie kołyski (podniesienia).
var eye_local: Vector3 = Vector3(0.0, 0.05, 0.3)

var _az: Node3D
var _el: Node3D
var _muzzles: Array[Node3D] = []
## Części chowane, gdy przez wieżyczkę patrzy gracz (kula zasłania widok).
var _hide_manned: Array[Node3D] = []


## Wieżyczka z części modelu: `center` i `rest_dir` w układzie `parent`
## (musi być w drzewie). `az_prefixes`: części obracane w poziomie,
## `el_prefixes`: części podnoszone (karabiny, a w kuli cała kula),
## `gun_prefixes`: karabiny (wylot z części "_jacket"), `hide_prefixes`:
## części chowane przy widoku gracza ze środka.
static func from_model(turret_name: String, model_root: Node3D, parent: Node3D, center: Vector3,
		rest_dir: Vector3, pitch_limits_deg: Vector2, az_prefixes: PackedStringArray,
		el_prefixes: PackedStringArray, gun_prefixes: PackedStringArray,
		hide_prefixes: PackedStringArray = PackedStringArray()) -> PoweredTurret:
	var t: PoweredTurret = PoweredTurret.new()
	t.name = turret_name
	t.transform = Transform3D(Basis.looking_at(rest_dir.normalized(), Vector3.UP), center)
	t.pitch_limits = Vector2(deg_to_rad(pitch_limits_deg.x), deg_to_rad(pitch_limits_deg.y))
	t._az = Node3D.new()
	t._az.name = "Azimuth"
	t.add_child(t._az)
	t._el = Node3D.new()
	t._el.name = "Elevation"
	t._az.add_child(t._el)
	parent.add_child(t)
	if model_root == null:
		return t
	var meshes: Array[Node] = model_root.find_children("*", "MeshInstance3D", true, false)
	for n: Node in meshes:
		var mi: MeshInstance3D = n as MeshInstance3D
		var nm: String = String(mi.name)
		var target: Node3D = null
		if FuselageModel._matches(nm, el_prefixes):
			target = t._el
		elif FuselageModel._matches(nm, az_prefixes):
			target = t._az
		if target != null:
			mi.reparent(target, true)
		if FuselageModel._matches(nm, hide_prefixes):
			t._hide_manned.append(mi)
	for k: int in gun_prefixes.size():
		var jacket: MeshInstance3D = t._el.find_child(gun_prefixes[k] + "jacket", true, false) as MeshInstance3D
		if jacket == null:
			continue
		var box: AABB = (t._el.global_transform.affine_inverse() * jacket.global_transform) * jacket.get_aabb()
		var mz: Node3D = Node3D.new()
		mz.name = "Muzzle%d" % k
		mz.position = Vector3(box.get_center().x, box.get_center().y, box.position.z)
		t._el.add_child(mz)
		t._muzzles.append(mz)
	return t


func aim_direction(dir: Vector3) -> void:
	var l: Vector3 = transform.basis.inverse() * dir.normalized()
	target_yaw = atan2(-l.x, -l.z)
	target_pitch = clampf(atan2(l.y, Vector2(l.x, l.z).length()), pitch_limits.x, pitch_limits.y)


func target_direction() -> Vector3:
	return transform.basis * (Basis(Vector3.UP, target_yaw) * Basis(Vector3.RIGHT, target_pitch) * Vector3.FORWARD)


func snap() -> void:
	yaw = target_yaw
	pitch = target_pitch
	_apply()


func update(dt: float) -> void:
	var dy: float = angle_difference(yaw, target_yaw)
	var az: float = AZIMUTH_RATE * drive * dt
	yaw = wrapf(yaw + clampf(dy, -az, az), -PI, PI)
	pitch = move_toward(pitch, target_pitch, ELEVATION_RATE * drive * dt)
	_apply()


func barrel_direction() -> Vector3:
	return transform.basis * (Basis(Vector3.UP, yaw) * Basis(Vector3.RIGHT, pitch) * Vector3.FORWARD)


func muzzle_positions() -> PackedVector3Array:
	var out: PackedVector3Array = PackedVector3Array()
	for m: Node3D in _muzzles:
		out.append(_to_parent(m.position))
	return out


func muzzle_nodes() -> Array[Node3D]:
	return _muzzles


## Węzeł dla figury strzelca (CrewFigures): kula obraca się z nim w obu
## osiach (`with_elevation`), górna tylko w azymucie (strzelec stoi na
## podeście kosza). Układ jak eye_local.
func figure_mount(with_elevation: bool) -> Node3D:
	return _el if with_elevation else _az


func sight_eye_point() -> Vector3:
	return _to_parent(eye_local)


func set_manned_by_local(on: bool) -> void:
	for n: Node3D in _hide_manned:
		if is_instance_valid(n):
			n.visible = not on


func _to_parent(el_local: Vector3) -> Vector3:
	return transform * (Basis(Vector3.UP, yaw) * (Basis(Vector3.RIGHT, pitch) * el_local))


func _apply() -> void:
	_az.basis = Basis(Vector3.UP, yaw)
	_el.basis = Basis(Vector3.RIGHT, pitch)
