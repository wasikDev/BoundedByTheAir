## Grafika uszkodzeń płatowca (docs/AIRFRAME.md §6) — tylko czyta stan
## symulacji (AirframeDamage.damage_event, Avionics) i jest niezależna od
## siatki modelu:
##  - dziury w modelu zewnętrznym: punkt z symulacji rzutowany wzdłuż toru
##    pocisku na rzeczywistą siatkę (TriangleMesh w układzie siatki), potem
##    shader `exterior_cutaway` wycina otwór z poszarpanym brzegiem, gołym
##    aluminium i osmaleniem — działa dla każdego modelu;
##  - od środka: decal przestrzeliny ze świecącym niebem w otworze i snop
##    światła słońca przez dziurę;
##  - szyby: pajęczyna pęknięć w miejscu trafienia;
##  - tarcze kokpitu: pęknięte/rozbite szybki, przestrzelina tarczy,
##    zabrudzenie (CockpitDamageView).
class_name DamageView
extends Node3D

const CUTAWAY: Shader = preload("res://nodes/cockpit/exterior_cutaway.gdshader")
const BEAM_SHADER: Shader = preload("res://nodes/damage/light_beam.gdshader")
const MAX_HOLES: int = 48
## Najmniejszy promień otworu na modelu [m] (przestrzelina 7,9 mm byłaby niewidoczna).
const MIN_VISUAL_R: float = 0.014
const MAX_BEAMS: int = 24
## Wydajność pod ostrzałem: trafienie 20 mm to do ~25 otworów (odłamki),
## seria kilkadziesiąt. Otwory czekają w kolejce i są dokładane po kilka na
## klatkę; przestrzelin od środka i pęknięć szyb jest najwyżej tyle (starsze
## znikają), a dziury w poszyciu i tak mają limit MAX_HOLES na siatkę.
const HOLES_PER_FRAME: int = 6
const MAX_QUEUE: int = 256
const MAX_INTERIOR_DECALS: int = 96
const MAX_CRACKS: int = 32

var aircraft: AircraftNode
var _visual: Node3D
var _interior: Node3D
var _cockpit_view: CockpitDamageView
## Siatki modelu zewnętrznego: [{mi, to_mesh: Transform3D, tri: TriangleMesh, holes: Array}]
var _meshes: Array[Dictionary] = []
var _beams: Array[Dictionary] = []
var _sun: DirectionalLight3D
var _queue: Array[Dictionary] = []
var _decals: Array[Decal] = []
var _cracks: Array[MeshInstance3D] = []


func setup(p_aircraft: AircraftNode, visual: Node3D, interior: Node3D) -> void:
	aircraft = p_aircraft
	_visual = visual
	_interior = interior
	var model: Node = visual.get_node_or_null("Exterior/Model")
	if model != null:
		for n: Node in model.find_children("*", "MeshInstance3D", true, false):
			var mi: MeshInstance3D = n as MeshInstance3D
			if mi.mesh == null or not _uses_cutaway(mi):
				continue
			_meshes.append(_entry(mi))
	# Kadłub użytkownika (R75): poszycie ma własny shader z otworami.
	if aircraft.fuselage != null and aircraft.fuselage.skin != null:
		var sk: MeshInstance3D = aircraft.fuselage.skin
		_meshes.append(_entry(sk))
	if aircraft.cockpit != null and aircraft.fm.avionics != null:
		_cockpit_view = CockpitDamageView.new()
		_cockpit_view.name = "CockpitDamage"
		aircraft.cockpit.add_child(_cockpit_view)
		_cockpit_view.setup(aircraft.fm.avionics)
	if aircraft.fm.airframe != null:
		aircraft.fm.airframe.damage_event.connect(_on_event)


## Siatka z obrysem w układzie samolotu (z zapasem na wychylenie sterów),
## żeby rzut otworu sprawdzał tylko siatki w pobliżu toru.
func _entry(mi: MeshInstance3D) -> Dictionary:
	var rel: Transform3D = _relative(mi, aircraft)
	return {"mi": mi, "to_mesh": rel.affine_inverse(), "tri": null, "holes": [], "box": (rel * mi.get_aabb()).grow(0.5)}


func _process(_dt: float) -> void:
	var n: int = mini(_queue.size(), HOLES_PER_FRAME)
	for i: int in n:
		_add_hole(_queue[i])
	if n > 0:
		_queue = _queue.slice(n)
	if _beams.is_empty():
		return
	if _sun == null or not is_instance_valid(_sun):
		_sun = _find_sun()
	if _sun == null:
		return
	# Kierunek światła w układzie samolotu (samolot się obraca, słońce nie).
	var light_dir: Vector3 = (aircraft.global_transform.basis.inverse() * -_sun.global_transform.basis.z).normalized()
	for b: Dictionary in _beams:
		var mi: MeshInstance3D = b["node"]
		var inward: Vector3 = -(b["normal"] as Vector3)
		var lit: float = light_dir.dot(inward)
		mi.visible = lit > 0.05
		if mi.visible:
			mi.transform = Transform3D(_beam_basis(light_dir), (b["pos"] as Vector3) + light_dir * 1.3)
			(mi.material_override as ShaderMaterial).set_shader_parameter("strength", clampf(lit * 1.5, 0.0, 1.0) * float(b["k"]))


func _on_event(e: Dictionary) -> void:
	if e.get("type", "") == "hole":
		if _queue.size() >= MAX_QUEUE:
			_queue.pop_front()
		_queue.append(e)


func _add_hole(h: Dictionary) -> void:
	var pos: Vector3 = h["pos"]
	var normal: Vector3 = (h["normal"] as Vector3).normalized()
	var dir: Vector3 = h.get("dir", -normal)
	var r: float = maxf(0.5 * float(h["d"]), MIN_VISUAL_R)
	var seed_f: float = float(int(h["seed"]) % 1000) * 0.37
	var scorch: bool = float(h.get("scorch", 0.0)) > 0.5
	if bool(h.get("glass", false)):
		_add_crack(pos, normal, float(h["d"]), int(h["seed"]))
		return
	# Rzut na prawdziwą siatkę wzdłuż toru pocisku (najbliższe przecięcie).
	var best_i: int = -1
	var best: Vector3 = Vector3.ZERO
	var best_n: Vector3 = Vector3.ZERO
	var best_d: float = 1e9
	var seg_a: Vector3 = pos - dir * 1.2
	var seg_b: Vector3 = pos + dir * 1.2
	for i: int in _meshes.size():
		var m: Dictionary = _meshes[i]
		var box: AABB = m["box"]
		if not box.has_point(seg_a) and not box.has_point(seg_b) and box.intersects_segment(seg_a, seg_b) == null:
			continue
		# Bieżące położenie siatki: stery i klapy się ruszają (ExteriorControls).
		m["to_mesh"] = _relative(m["mi"], aircraft).affine_inverse()
		var to_mesh: Transform3D = m["to_mesh"]
		var tri: TriangleMesh = _tri(m)
		if tri == null:
			continue
		var a: Vector3 = to_mesh * (pos - dir * 1.2)
		var b: Vector3 = to_mesh * (pos + dir * 1.2)
		var res: Dictionary = tri.intersect_segment(a, b)
		if res.is_empty():
			continue
		var p_local: Vector3 = res["position"]
		var dist: float = (to_mesh.affine_inverse() * p_local).distance_to(pos)
		if dist < best_d:
			best_d = dist
			best_i = i
			best = p_local
			best_n = (res["normal"] as Vector3).normalized()
	if best_i >= 0 and best_d < 1.0:
		var m2: Dictionary = _meshes[best_i]
		var holes: Array = m2["holes"]
		holes.append([best, r, best_n, scorch, seed_f, bool(h.get("exit", false))])
		if holes.size() > MAX_HOLES:
			holes.sort_custom(func(x: Array, y: Array) -> bool: return float(x[1]) > float(y[1]))
			holes.resize(MAX_HOLES)
		_apply_holes(m2)
		pos = (m2["to_mesh"] as Transform3D).affine_inverse() * best
	_add_interior(pos, normal, r, int(h["seed"]), scorch)


func _apply_holes(m: Dictionary) -> void:
	var holes: Array = m["holes"]
	var hp: PackedVector4Array = PackedVector4Array()
	var hn: PackedVector4Array = PackedVector4Array()
	var hs: PackedVector4Array = PackedVector4Array()
	for h: Array in holes:
		var p: Vector3 = h[0]
		var n: Vector3 = h[2]
		hp.append(Vector4(p.x, p.y, p.z, float(h[1])))
		hn.append(Vector4(n.x, n.y, n.z, 1.0 if bool(h[3]) else 0.0))
		hs.append(Vector4(float(h[4]), 1.0 if bool(h[5]) else 0.0, 0.0, 0.0))
	hp.resize(MAX_HOLES)
	hn.resize(MAX_HOLES)
	hs.resize(MAX_HOLES)
	var mi: MeshInstance3D = m["mi"]
	for s: int in mi.mesh.get_surface_count():
		var mat: ShaderMaterial = mi.get_surface_override_material(s) as ShaderMaterial
		if mat == null:
			continue
		mat.set_shader_parameter("hole_count", holes.size())
		mat.set_shader_parameter("holes", hp)
		mat.set_shader_parameter("hole_n", hn)
		mat.set_shader_parameter("hole_s", hs)


## Od środka: przestrzelina (decal na dowolnej siatce wnętrza) ze światłem
## nieba w otworze i snop słońca.
func _add_interior(pos: Vector3, normal: Vector3, r: float, seed: int, scorch: bool) -> void:
	if _interior == null:
		return
	var dec: Decal = Decal.new()
	dec.name = "HoleDecal"
	var side: float = maxf(r * 4.4, 0.06)
	dec.size = Vector3(side, 0.5, side)
	dec.texture_albedo = DamageTextures.hole_albedo(seed)
	dec.texture_emission = DamageTextures.hole_emission(seed)
	dec.emission_energy = 1.6
	dec.normal_fade = 0.2
	# Decal rzutuje wzdłuż -Y: z wnętrza na ścianę (oś Y do środka kadłuba).
	dec.transform = Transform3D(_basis_y(-normal), pos)
	_interior.add_child(dec)
	_keep_decal(dec)
	if scorch:
		var sc: Decal = Decal.new()
		sc.size = Vector3(side * 2.2, 0.5, side * 2.2)
		sc.texture_albedo = DamageTextures.scorch(seed)
		sc.transform = dec.transform
		_interior.add_child(sc)
		_keep_decal(sc)
	# Snop światła: stożek z addytywnym shaderem (widoczny, gdy słońce świeci
	# w otwór); najwyżej MAX_BEAMS (największe otwory), drobne odłamki bez snopa.
	if _beams.size() >= MAX_BEAMS:
		return
	var mi: MeshInstance3D = MeshInstance3D.new()
	mi.name = "LightBeam"
	var cyl: CylinderMesh = CylinderMesh.new()
	cyl.top_radius = r * 0.7
	cyl.bottom_radius = r * 1.3
	cyl.height = 2.6
	cyl.radial_segments = 12
	cyl.cap_top = false
	cyl.cap_bottom = false
	mi.mesh = cyl
	var mat: ShaderMaterial = ShaderMaterial.new()
	mat.shader = BEAM_SHADER
	mi.material_override = mat
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	mi.visible = false
	_interior.add_child(mi)
	_beams.append({"node": mi, "pos": pos, "normal": normal, "k": clampf(r / 0.03, 0.4, 1.0)})


## Pęknięta szyba / pleksi: pajęczyna w miejscu trafienia, widoczna z obu stron.
func _add_crack(pos: Vector3, normal: Vector3, d: float, seed: int) -> void:
	var q: MeshInstance3D = MeshInstance3D.new()
	q.name = "GlassCrack"
	var qm: QuadMesh = QuadMesh.new()
	var size: float = clampf(d * 16.0, 0.3, 0.7)
	qm.size = Vector2(size, size)
	q.mesh = qm
	var mat: StandardMaterial3D = StandardMaterial3D.new()
	mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	mat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	mat.cull_mode = BaseMaterial3D.CULL_DISABLED
	mat.albedo_texture = DamageTextures.cracks(seed, d > 0.03)
	mat.albedo_color = Color(1, 1, 1, 0.9)
	q.material_override = mat
	q.transform = Transform3D(_basis_z(normal), pos + normal * 0.004)
	_visual.add_child(q)
	_cracks.append(q)
	if _cracks.size() > MAX_CRACKS:
		_cracks.pop_front().queue_free()


func _keep_decal(d: Decal) -> void:
	_decals.append(d)
	if _decals.size() > MAX_INTERIOR_DECALS:
		_decals.pop_front().queue_free()


## Dokłada od razu wszystkie czekające otwory (testy, zrzuty).
func flush() -> void:
	while not _queue.is_empty():
		_add_hole(_queue.pop_front())


## Otwory czekające na dołożenie (kolejka, HOLES_PER_FRAME na klatkę).
func pending_holes() -> int:
	return _queue.size()


func _tri(m: Dictionary) -> TriangleMesh:
	if m["tri"] == null:
		var mi: MeshInstance3D = m["mi"]
		m["tri"] = mi.mesh.generate_triangle_mesh()
	return m["tri"] as TriangleMesh


static func _uses_cutaway(mi: MeshInstance3D) -> bool:
	for s: int in mi.mesh.get_surface_count():
		var mat: ShaderMaterial = mi.get_surface_override_material(s) as ShaderMaterial
		if mat != null and mat.shader == CUTAWAY:
			return true
	return false


## Transformacja węzła względem przodka (bez globalnych transformacji —
## działa przed wejściem do drzewa i niezależnie od ruchu samolotu).
static func _relative(n: Node3D, ancestor: Node) -> Transform3D:
	var t: Transform3D = Transform3D.IDENTITY
	var cur: Node = n
	while cur != null and cur != ancestor:
		if cur is Node3D:
			t = (cur as Node3D).transform * t
		cur = cur.get_parent()
	return t


func _find_sun() -> DirectionalLight3D:
	var lights: Array[Node] = get_tree().root.find_children("*", "DirectionalLight3D", true, false)
	return lights[0] as DirectionalLight3D if not lights.is_empty() else null


static func _basis_y(y: Vector3) -> Basis:
	var yy: Vector3 = y.normalized()
	var ref: Vector3 = Vector3.FORWARD if absf(yy.z) < 0.9 else Vector3.RIGHT
	var x: Vector3 = ref.cross(yy).normalized()
	return Basis(x, yy, x.cross(yy))


static func _basis_z(z: Vector3) -> Basis:
	var zz: Vector3 = z.normalized()
	var ref: Vector3 = Vector3.UP if absf(zz.y) < 0.9 else Vector3.RIGHT
	var x: Vector3 = ref.cross(zz).normalized()
	return Basis(x, zz.cross(x), zz)


## Cylinder (oś Y) od otworu w kierunku światła: środek przesunięty o pół długości.
static func _beam_basis(light_dir: Vector3) -> Basis:
	return _basis_y(-light_dir)
