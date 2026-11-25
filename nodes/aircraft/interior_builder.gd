## Buduje kolizje wnętrza (w HullSpace) i grafikę wnętrza (pod samolotem)
## z tych samych prostopadłościanów InteriorData, a do tego poszycie
## kadłuba (skóra, wręgi, podłużnice, okna, obicia) i grodzie z drzwiami.
## Kolory wg zdjęć muzealnego B-17 (reference/b17_interior).
class_name InteriorBuilder
extends RefCounted

const K := InteriorData.BoxKind
const COLORS: Dictionary = {
	K.STRUCTURE: Color(0.24, 0.25, 0.24),
	K.CATWALK: Color(0.2, 0.21, 0.21),
	K.HANDHOLD: Color(0.85, 0.78, 0.55),
	K.SEAT: Color(0.5, 0.52, 0.38),
	K.GLASS: Color(0.7, 0.85, 1.0, 0.12),
	K.PADDING: Color(0.16, 0.21, 0.17),
	K.WOOD: Color(0.42, 0.26, 0.13),
	K.METAL: Color(0.5, 0.52, 0.52),
	K.EQUIPMENT: Color(0.1, 0.1, 0.1),
	K.OXYGEN: Color(0.95, 0.78, 0.1),
	K.BOMB: Color(0.3, 0.32, 0.22),
	K.DETAIL: Color(0.14, 0.14, 0.14),
}
## Farba podkładowa wnętrza (zielony chromian cynku, jak na zdjęciach).
const PAINT: Color = Color(0.36, 0.42, 0.33)
## Oliwkowa farba kokpitu i nosa (Dark Olive Drab 41).
const OLIVE_DRAB: Color = Color(0.25, 0.26, 0.16)
const FRAME_STEP_M: float = 0.5
const STRINGER_STEP_DEG: float = 12.0
const QUILTED: Shader = preload("res://nodes/aircraft/quilted.gdshader")


static func has_collision(kind: int) -> bool:
	return kind in [K.STRUCTURE, K.CATWALK, K.HIDDEN, K.WOOD, K.METAL, K.EQUIPMENT, K.OXYGEN, K.BOMB]


static func build_collision(data: InteriorData, hull: HullSpace) -> void:
	var body: StaticBody3D = StaticBody3D.new()
	body.name = "InteriorCollision"
	for i: int in data.box_centers.size():
		if not has_collision(data.box_kinds[i]):
			continue
		var cs: CollisionShape3D = CollisionShape3D.new()
		var box: BoxShape3D = BoxShape3D.new()
		box.size = data.box_sizes[i]
		cs.shape = box
		cs.position = data.box_centers[i]
		cs.rotation_degrees = data.box_rotation(i)
		cs.name = data.box_names[i]
		body.add_child(cs)
	hull.add_child(body)


static func build_visual(data: InteriorData, parent: Node3D) -> void:
	var root: Node3D = Node3D.new()
	root.name = "Interior"
	parent.add_child(root)
	var materials: Dictionary = {}
	for kind: int in COLORS:
		materials[kind] = _material(kind)
	for i: int in data.box_centers.size():
		var kind: int = data.box_kinds[i]
		# Liny komory bombowej rysuje model (BombBay); tu tylko uchwyty.
		# Z kadłubem z modelu (FuselageModel) wszystko jest w modelu.
		if kind == K.HIDDEN or (kind == K.HANDHOLD and data.box_names[i].begins_with("bombbay_")) \
				or data.fuselage_model_path != "":
			continue
		var mi: MeshInstance3D = MeshInstance3D.new()
		var size: Vector3 = data.box_sizes[i]
		if kind == K.BOMB:
			var cap: CapsuleMesh = CapsuleMesh.new()
			cap.radius = 0.5 * minf(size.x, size.y)
			cap.height = size.z
			mi.mesh = cap
		elif kind == K.OXYGEN:
			var cap2: CapsuleMesh = CapsuleMesh.new()
			cap2.radius = 0.5 * minf(size.x, size.z)
			cap2.height = size.y
			mi.mesh = cap2
		else:
			var mesh: BoxMesh = BoxMesh.new()
			mesh.size = size
			mi.mesh = mesh
		var col: Color = data.box_color(i)
		if col.a > 0.0:
			var key: String = "c" + col.to_html()
			if not materials.has(key):
				var cm: Material = _material(kind)
				if cm is StandardMaterial3D:
					(cm as StandardMaterial3D).albedo_color = col
				materials[key] = cm
			mi.material_override = materials[key]
		else:
			mi.material_override = materials[kind]
		mi.position = data.box_centers[i]
		if kind == K.BOMB:
			mi.rotation_degrees = data.box_rotation(i) + Vector3(90, 0, 0)
		else:
			mi.rotation_degrees = data.box_rotation(i)
		mi.name = data.box_names[i]
		root.add_child(mi)
	# Kadłub z modelu (FuselageModel) ma własne poszycie i grodzie.
	if data.fuselage_model_path == "":
		if data.shell_z.size() >= 2:
			root.add_child(build_shell(data))
		for b: int in data.bulkheads.size():
			root.add_child(_build_bulkhead(data, data.bulkheads[b], data.bulkhead_padded[b] == 1, b))
	# Oświetlenie wnętrza: kadłub zasłania słońce poza oknami.
	for z: float in data.light_z:
		var light: OmniLight3D = OmniLight3D.new()
		light.position = Vector3(0.0, 0.7, z)
		light.omni_range = 5.0
		light.light_energy = 0.4
		light.light_color = Color(1.0, 0.92, 0.8)
		root.add_child(light)


static func _material(kind: int) -> Material:
	if kind == K.PADDING:
		var q: ShaderMaterial = ShaderMaterial.new()
		q.shader = QUILTED
		return q
	var m: StandardMaterial3D = StandardMaterial3D.new()
	m.albedo_color = COLORS[kind]
	m.roughness = 0.8
	match kind:
		K.GLASS:
			m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
			m.roughness = 0.05
			m.cull_mode = BaseMaterial3D.CULL_DISABLED
		K.METAL, K.CATWALK:
			m.metallic = 0.6
			m.roughness = 0.45
		K.DETAIL, K.EQUIPMENT:
			m.metallic = 0.4
			m.roughness = 0.5
		K.WOOD:
			m.roughness = 0.4
		K.OXYGEN:
			m.roughness = 0.35
	return m


static func _in_regions(regions: PackedVector4Array, z: float, deg: float) -> bool:
	for r: Vector4 in regions:
		if z >= r.x and z <= r.y and deg >= r.z and deg <= r.w:
			return true
	return false


## Poszycie od środka: skóra z siatki (z co 0.1 m, kąt co 4°) z pominięciem
## okien (tam szkło), wręgi co 0.5 m i podłużnice, obicie w obszarach padding.
static func build_shell(data: InteriorData) -> Node3D:
	var node: Node3D = Node3D.new()
	node.name = "Shell"
	var z0: float = data.shell_z[0]
	var z1: float = data.shell_z[data.shell_z.size() - 1]
	var nz: int = maxi(int(ceil((z1 - z0) / 0.1)), 1)
	var na: int = 90
	var skin: SurfaceTool = SurfaceTool.new()
	var pad: SurfaceTool = SurfaceTool.new()
	var glass: SurfaceTool = SurfaceTool.new()
	var olive: SurfaceTool = SurfaceTool.new()
	for st: SurfaceTool in [skin, pad, glass, olive]:
		st.begin(Mesh.PRIMITIVE_TRIANGLES)
	for iz: int in nz:
		var za: float = lerpf(z0, z1, float(iz) / nz)
		var zb: float = lerpf(z0, z1, float(iz + 1) / nz)
		for ia: int in na:
			var a0: float = -PI + TAU * ia / na
			var a1: float = -PI + TAU * (ia + 1) / na
			var zc: float = 0.5 * (za + zb)
			var dc: float = rad_to_deg(0.5 * (a0 + a1))
			if _in_regions(data.shell_hidden, zc, dc):
				continue
			var target: SurfaceTool = skin
			if _in_regions(data.shell_windows, zc, dc):
				target = glass
			elif _in_regions(data.shell_padding, zc, dc):
				target = pad
			elif _in_regions(data.shell_olive, zc, dc):
				target = olive
			var p00: Vector3 = data.shell_point(za, a0)
			var p01: Vector3 = data.shell_point(za, a1)
			var p10: Vector3 = data.shell_point(zb, a0)
			var p11: Vector3 = data.shell_point(zb, a1)
			var u0: float = a0 * 1.15
			var u1: float = a1 * 1.15
			_quad(target, [p00, p10, p11, p01], [Vector2(u0, za), Vector2(u0, zb), Vector2(u1, zb), Vector2(u1, za)])
	var od: StandardMaterial3D = _paint_material(1.0)
	od.albedo_color = OLIVE_DRAB
	var mats: Array[Material] = [_paint_material(0.85), _material(K.PADDING), _material(K.GLASS), od]
	var names: PackedStringArray = ["Skin", "Padding", "Windows", "OliveDrab"]
	var tools: Array[SurfaceTool] = [skin, pad, glass, olive]
	for i: int in 4:
		tools[i].generate_normals()
		var mi: MeshInstance3D = MeshInstance3D.new()
		mi.mesh = tools[i].commit()
		mi.material_override = mats[i]
		mi.name = names[i]
		node.add_child(mi)
	node.add_child(_build_ribs(data, z0, z1))
	node.add_child(_build_window_frames(data))
	return node


## Ramy okien: listwy wzdłuż krawędzi każdego okna, wystające do środka.
static func _build_window_frames(data: InteriorData) -> MeshInstance3D:
	var st: SurfaceTool = SurfaceTool.new()
	st.begin(Mesh.PRIMITIVE_TRIANGLES)
	var zero: Array = [Vector2.ZERO, Vector2.ZERO, Vector2.ZERO, Vector2.ZERO]
	for w: Vector4 in data.shell_windows:
		var a0: float = deg_to_rad(w.z)
		var a1: float = deg_to_rad(w.w)
		var n: int = maxi(int(absf(w.w - w.z) / 4.0), 1)
		# Krawędzie przednia i tylna (wzdłuż kąta).
		for z: float in [w.x, w.y]:
			for k: int in n:
				var p0: Vector3 = data.shell_point(z, lerpf(a0, a1, float(k) / n))
				var p1: Vector3 = data.shell_point(z, lerpf(a0, a1, float(k + 1) / n))
				var sec: Vector3 = data.shell_section(z)
				_quad(st, [p0, _inward(p0, sec, 0.035), _inward(p1, sec, 0.035), p1], zero)
		# Krawędzie boczne (wzdłuż z).
		var nzz: int = maxi(int((w.y - w.x) / 0.1), 1)
		for a: float in [a0, a1]:
			for k: int in nzz:
				var za: float = lerpf(w.x, w.y, float(k) / nzz)
				var zb: float = lerpf(w.x, w.y, float(k + 1) / nzz)
				var pa: Vector3 = data.shell_point(za, a)
				var pb: Vector3 = data.shell_point(zb, a)
				_quad(st, [pa, pb, _inward(pb, data.shell_section(zb), 0.035), _inward(pa, data.shell_section(za), 0.035)], zero)
	st.generate_normals()
	var mi: MeshInstance3D = MeshInstance3D.new()
	mi.mesh = st.commit()
	var m: StandardMaterial3D = _paint_material(1.0)
	m.albedo_color = Color(0.13, 0.14, 0.11)
	m.metallic = 0.4
	mi.material_override = m
	mi.name = "WindowFrames"
	return mi


## Wręgi (pierścienie co FRAME_STEP_M) i podłużnice wystające do środka.
static func _build_ribs(data: InteriorData, z0: float, z1: float) -> MeshInstance3D:
	var st: SurfaceTool = SurfaceTool.new()
	st.begin(Mesh.PRIMITIVE_TRIANGLES)
	var na: int = 72
	var z: float = ceilf(z0 / FRAME_STEP_M) * FRAME_STEP_M
	while z <= z1:
		for ia: int in na:
			var a0: float = -PI + TAU * ia / na
			var a1: float = -PI + TAU * (ia + 1) / na
			var dc: float = rad_to_deg(0.5 * (a0 + a1))
			if _in_regions(data.shell_windows, z, dc) or _in_regions(data.shell_padding, z, dc) \
					or _in_regions(data.shell_olive, z, dc) or _in_regions(data.shell_hidden, z, dc):
				continue
			var o0: Vector3 = data.shell_point(z, a0)
			var o1: Vector3 = data.shell_point(z, a1)
			var i0: Vector3 = _inward(o0, data.shell_section(z), 0.07)
			var i1: Vector3 = _inward(o1, data.shell_section(z), 0.07)
			_quad(st, [o0, i0, i1, o1], [Vector2.ZERO, Vector2.ZERO, Vector2.ZERO, Vector2.ZERO])
			var dz: Vector3 = Vector3(0, 0, 0.025)
			_quad(st, [i0 - dz, i0 + dz, i1 + dz, i1 - dz], [Vector2.ZERO, Vector2.ZERO, Vector2.ZERO, Vector2.ZERO])
		z += FRAME_STEP_M
	var deg: float = -180.0 + STRINGER_STEP_DEG * 0.5
	while deg < 180.0:
		var a: float = deg_to_rad(deg)
		var nzs: int = int(ceil((z1 - z0) / 0.25))
		for iz: int in nzs:
			var za: float = lerpf(z0, z1, float(iz) / nzs)
			var zb: float = lerpf(z0, z1, float(iz + 1) / nzs)
			var zc: float = 0.5 * (za + zb)
			if _in_regions(data.shell_windows, zc, deg) or _in_regions(data.shell_padding, zc, deg) \
					or _in_regions(data.shell_olive, zc, deg) or _in_regions(data.shell_hidden, zc, deg):
				continue
			var pa: Vector3 = data.shell_point(za, a)
			var pb: Vector3 = data.shell_point(zb, a)
			_quad(st, [pa, pb, _inward(pb, data.shell_section(zb), 0.03), _inward(pa, data.shell_section(za), 0.03)],
					[Vector2.ZERO, Vector2.ZERO, Vector2.ZERO, Vector2.ZERO])
		deg += STRINGER_STEP_DEG
	st.generate_normals()
	var mi: MeshInstance3D = MeshInstance3D.new()
	mi.mesh = st.commit()
	mi.material_override = _paint_material(0.92)
	mi.name = "Frames"
	return mi


static func _inward(p: Vector3, sec: Vector3, d: float) -> Vector3:
	var c: Vector3 = Vector3(0.0, sec.x, p.z)
	return p + (c - p).normalized() * d


static func _paint_material(shade: float) -> StandardMaterial3D:
	var m: StandardMaterial3D = StandardMaterial3D.new()
	m.albedo_color = PAINT * shade
	m.albedo_color.a = 1.0
	m.roughness = 0.7
	m.metallic = 0.15
	m.cull_mode = BaseMaterial3D.CULL_DISABLED
	return m


static func _quad(st: SurfaceTool, p: Array, uv: Array) -> void:
	for idx: int in [0, 1, 2, 0, 2, 3]:
		st.set_uv(uv[idx])
		st.add_vertex(p[idx])


## Gródź: przekrój poszycia w danym z minus prostokąt drzwi (od dołu do door_top),
## przycięta od góry do max_y.
static func _build_bulkhead(data: InteriorData, b: Vector4, padded: bool, index: int) -> MeshInstance3D:
	var outline: PackedVector2Array = PackedVector2Array()
	for i: int in 64:
		var p: Vector3 = data.shell_point(b.x, -PI + TAU * i / 64.0)
		outline.append(Vector2(p.x, minf(p.y, b.w)))
	var polys: Array[PackedVector2Array] = [outline]
	if b.y > 0.0:
		var door: PackedVector2Array = PackedVector2Array([Vector2(-0.5 * b.y, -5.0), Vector2(0.5 * b.y, -5.0),
				Vector2(0.5 * b.y, b.z), Vector2(-0.5 * b.y, b.z)])
		polys = Geometry2D.clip_polygons(outline, door)
	var st: SurfaceTool = SurfaceTool.new()
	st.begin(Mesh.PRIMITIVE_TRIANGLES)
	for poly: PackedVector2Array in polys:
		# Bez dziur: drzwi sięgają poniżej przekroju, więc wynik to wielokąty proste.
		var tri: PackedInt32Array = Geometry2D.triangulate_polygon(poly)
		for k: int in tri:
			st.set_uv(poly[k])
			st.add_vertex(Vector3(poly[k].x, poly[k].y, b.x))
	st.generate_normals()
	var mi: MeshInstance3D = MeshInstance3D.new()
	mi.mesh = st.commit()
	mi.material_override = _material(K.PADDING) if padded else _paint_material(0.9)
	mi.name = "Bulkhead%d" % index
	return mi


## Najbliższy uchwyt w odległości `reach` od punktu (układ kadłuba).
static func near_handhold(data: InteriorData, point: Vector3, reach: float) -> bool:
	for i: int in data.box_centers.size():
		if data.box_kinds[i] != K.HANDHOLD:
			continue
		var half: Vector3 = data.box_sizes[i] * 0.5
		var c: Vector3 = data.box_centers[i]
		var closest: Vector3 = point.clamp(c - half, c + half)
		if closest.distance_to(point) <= reach:
			return true
	return false
