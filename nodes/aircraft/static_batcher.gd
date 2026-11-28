## Łączenie nieruchomych siatek w większe (mniej wywołań rysowania i mniej
## węzłów przesuwanych z samolotem co klatkę). Bierze tylko liście bez
## skryptu i dzieci, widoczne, z nieprzezroczystymi materiałami
## StandardMaterial3D, i łączy je w jedną siatkę na (materiał, format
## wierzchołków, cień, grupa, komórka przestrzeni wzdłuż osi Z). Komórki
## zostawiają działanie odrzucania poza kadrem (to, co za plecami, dalej
## się nie rysuje), a LOD-y połączonych siatek liczy się na nowo.
##
## Siatki, które ktoś później przesuwa, chowa albo podmienia (skóra z
## shaderem, drzwi komory, rekwizyty), podaje się w `exclude`; wszystko
## pod węzłem z wykluczeń też zostaje nietknięte.
class_name StaticBatcher
extends RefCounted

## Długość komórki wzdłuż osi samolotu [m].
const CELL_M: float = 2.5
## Mniej niż tyle powierzchni o tym samym kluczu: nie warto łączyć.
const MIN_GROUP: int = 2
## Przekątna [m], poniżej której siatka liczy się jako drobny detal (bez
## cienia słońca, jak w PerformanceTuning.SMALL_SHADOW_M).
const SMALL_M: float = 0.15
## Drobiazg gęstszy niż DENSE_MIN_TRIS trójkątów przy przekątnej poniżej
## DENSE_MAX_DIAG_M nie jest łączony (zostaje z własnymi LOD-ami).
const DENSE_MAX_DIAG_M: float = 0.4
const DENSE_MIN_TRIS: int = 800
## Kąt scalania normalnych przy liczeniu LOD (jak domyślnie przy imporcie).
const LOD_NORMAL_MERGE_DEG: float = 60.0
const FORMAT_MASK: int = Mesh.ARRAY_FORMAT_NORMAL | Mesh.ARRAY_FORMAT_TANGENT | Mesh.ARRAY_FORMAT_COLOR \
		| Mesh.ARRAY_FORMAT_TEX_UV | Mesh.ARRAY_FORMAT_TEX_UV2 | Mesh.ARRAY_FORMAT_BONES | Mesh.ARRAY_FORMAT_WEIGHTS


## Łączy siatki pod `root`. `group_of(mi) -> String` dzieli je dodatkowo
## (np. wnętrze / zewnętrze, chowane osobno). Zwraca nowe siatki (dzieci
## `root`, z meta "batch_group"); oryginały są usuwane.
## `exclude`: węzły (z całym poddrzewem) i materiały (siatki z nimi zostają),
## które ktoś zmienia w trakcie gry. `dedupe`: materiały o identycznych
## właściwościach (np. te same farby z różnych plików) traktowane jak jeden.
static func merge(root: Node3D, exclude: Array, group_of: Callable = Callable(), lods: bool = true,
		dedupe: bool = false) -> Array[MeshInstance3D]:
	var excluded: Dictionary = {}
	var excluded_mats: Dictionary = {}
	for n: Variant in exclude:
		if n is Node and is_instance_valid(n):
			excluded[n] = true
		elif n is Material:
			excluded_mats[n] = true
	var canon: Dictionary = {}
	var inv: Transform3D = root.global_transform.affine_inverse()
	# Kandydaci: [węzeł, przekształcenie w układzie root, klucze powierzchni].
	var cands: Array = []
	var counts: Dictionary = {}
	var stack: Array[Node] = [root]
	while not stack.is_empty():
		var n: Node = stack.pop_back()
		if excluded.has(n) or n.is_queued_for_deletion():
			continue
		for c: Node in n.get_children():
			stack.append(c)
		if n == root or not (n is MeshInstance3D):
			continue
		var mi: MeshInstance3D = n
		if not _mergeable(mi) or _uses_any(mi, excluded_mats):
			continue
		# Gęste drobiazgi (tarcze przyrządów: tysiące trójkątów na kilku cm)
		# zostają osobno: ich własne LOD-y upraszczają je z odległości, a po
		# połączeniu w dużą paczkę rysowałyby się zawsze w pełnej gęstości.
		var diag: float = (mi.global_transform * mi.get_aabb()).size.length()
		if diag < DENSE_MAX_DIAG_M and _triangles(mi.mesh) > DENSE_MIN_TRIS:
			continue
		var small: bool = diag < SMALL_M
		var xf: Transform3D = inv * mi.global_transform
		var cell: int = floori((xf * mi.get_aabb().get_center()).z / CELL_M)
		var group: String = String(group_of.call(mi)) if group_of.is_valid() else ""
		var keys: PackedStringArray = PackedStringArray()
		for s: int in mi.mesh.get_surface_count():
			var mat: Material = _material(mi, s)
			if dedupe:
				mat = _canonical(mat, canon)
			var fmt: int = _format(mi.mesh, s)
			var key: String = "%d|%d|%d|%s|%d|%d|%.2f|%s" % [mat.get_instance_id(), fmt, mi.cast_shadow, group, cell, mi.layers,
					mi.visibility_range_end, small]
			keys.append(key)
			counts[key] = int(counts.get(key, 0)) + 1
		cands.append([mi, xf, keys, small])
	# klucz -> [materiał, cień, grupa, warstwy, [[siatka, powierzchnia, xf]]]
	var buckets: Dictionary = {}
	var merged_nodes: Array[MeshInstance3D] = []
	for c: Array in cands:
		var mi: MeshInstance3D = c[0]
		var keys: PackedStringArray = c[2]
		# Węzeł łączy się w całości albo wcale (nic nie rysuje się dwa razy).
		var worth: bool = false
		for k: String in keys:
			if int(counts[k]) >= MIN_GROUP:
				worth = true
		if not worth:
			continue
		merged_nodes.append(mi)
		for s: int in keys.size():
			var k: String = keys[s]
			if not buckets.has(k):
				var m0: Material = _canonical(_material(mi, s), canon) if dedupe else _material(mi, s)
				buckets[k] = [m0, mi.cast_shadow, String(group_of.call(mi)) if group_of.is_valid() else "", mi.layers, [],
						mi.visibility_range_end, c[3]]
			(buckets[k][4] as Array).append([mi.mesh, s, c[1]])
	var out: Array[MeshInstance3D] = []
	var i: int = 0
	for k: String in buckets:
		var b: Array = buckets[k]
		var st: SurfaceTool = SurfaceTool.new()
		for p: Array in b[4]:
			st.append_from(p[0] as Mesh, int(p[1]), p[2] as Transform3D)
		var arrays: Array = st.commit_to_arrays()
		var mesh: ArrayMesh
		if lods:
			var im: ImporterMesh = ImporterMesh.new()
			im.add_surface(Mesh.PRIMITIVE_TRIANGLES, arrays, [], {}, b[0] as Material)
			im.generate_lods(LOD_NORMAL_MERGE_DEG, 25.0, [])
			mesh = im.get_mesh()
		else:
			mesh = ArrayMesh.new()
			mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, arrays)
			mesh.surface_set_material(0, b[0] as Material)
		var out_mi: MeshInstance3D = MeshInstance3D.new()
		out_mi.name = "Batch_%d" % i
		i += 1
		out_mi.mesh = mesh
		out_mi.cast_shadow = b[1]
		if b[6]:
			# Paczka drobiazgów: cień jak u pojedynczych drobiazgów
			# (PerformanceTuning, F10 „cienie drobnych detali”).
			out_mi.set_meta(&"small_cast", b[1])
			out_mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		out_mi.layers = b[3]
		out_mi.visibility_range_end = b[5]
		out_mi.set_meta(&"batch_group", b[2])
		root.add_child(out_mi)
		out.append(out_mi)
	for mi: MeshInstance3D in merged_nodes:
		mi.get_parent().remove_child(mi)
		mi.queue_free()
	return out


static func _triangles(mesh: Mesh) -> int:
	var n: int = 0
	if mesh is ArrayMesh:
		var am: ArrayMesh = mesh
		for s: int in am.get_surface_count():
			var idx: int = am.surface_get_array_index_len(s)
			n += (idx if idx > 0 else am.surface_get_array_len(s)) / 3
	return n


static func _format(mesh: Mesh, s: int) -> int:
	if mesh is ArrayMesh:
		return (mesh as ArrayMesh).surface_get_format(s) & FORMAT_MASK
	var a: Array = mesh.surface_get_arrays(s)
	var f: int = 0
	for pair: Array in [[Mesh.ARRAY_NORMAL, Mesh.ARRAY_FORMAT_NORMAL], [Mesh.ARRAY_TANGENT, Mesh.ARRAY_FORMAT_TANGENT],
			[Mesh.ARRAY_COLOR, Mesh.ARRAY_FORMAT_COLOR], [Mesh.ARRAY_TEX_UV, Mesh.ARRAY_FORMAT_TEX_UV],
			[Mesh.ARRAY_TEX_UV2, Mesh.ARRAY_FORMAT_TEX_UV2]]:
		if a[pair[0]] != null:
			f |= int(pair[1])
	return f


static func _uses_any(mi: MeshInstance3D, mats: Dictionary) -> bool:
	if mats.is_empty():
		return false
	for s: int in mi.mesh.get_surface_count():
		if mats.has(_material(mi, s)):
			return true
	return false


## Pierwszy materiał o tych samych właściwościach (podpis z zapisywanych
## właściwości; tekstury po tożsamości zasobu).
static func _canonical(m: Material, canon: Dictionary) -> Material:
	var sig: String = _signature(m)
	if not canon.has(sig):
		canon[sig] = m
	return canon[sig]


static func _signature(m: Material) -> String:
	var parts: PackedStringArray = PackedStringArray([m.get_class()])
	for p: Dictionary in m.get_property_list():
		if not (int(p["usage"]) & PROPERTY_USAGE_STORAGE):
			continue
		var nm: String = p["name"]
		if nm.begins_with("resource_") or nm == "script":
			continue
		var v: Variant = m.get(nm)
		if v is Object:
			parts.append("%s=#%d" % [nm, (v as Object).get_instance_id()])
		else:
			parts.append("%s=%s" % [nm, v])
	return "|".join(parts)


static func _material(mi: MeshInstance3D, s: int) -> Material:
	return mi.material_override if mi.material_override != null else mi.get_active_material(s)


static func _mergeable(mi: MeshInstance3D) -> bool:
	# Usunięte w tej samej klatce (queue_free) są jeszcze w drzewie.
	if mi.is_queued_for_deletion():
		return false
	if mi.mesh == null or mi.get_script() != null or mi.get_child_count() > 0:
		return false
	if not mi.is_visible_in_tree() or mi.transparency > 0.0 or mi.material_overlay != null:
		return false
	if mi.skin != null or (mi.mesh is ArrayMesh and (mi.mesh as ArrayMesh).get_blend_shape_count() > 0):
		return false
	if mi.visibility_range_begin > 0.0 or mi.visibility_range_end_margin > 0.0:
		return false
	for s: int in mi.mesh.get_surface_count():
		if mi.mesh is ArrayMesh and (mi.mesh as ArrayMesh).surface_get_primitive_type(s) != Mesh.PRIMITIVE_TRIANGLES:
			return false
		var mat: Material = _material(mi, s)
		if not (mat is StandardMaterial3D) or mat.next_pass != null:
			return false
		var sm: StandardMaterial3D = mat
		if sm.transparency != BaseMaterial3D.TRANSPARENCY_DISABLED or sm.billboard_mode != BaseMaterial3D.BILLBOARD_DISABLED \
				or sm.uv1_triplanar or sm.uv2_triplanar or sm.use_point_size or sm.grow:
			return false
	return true
