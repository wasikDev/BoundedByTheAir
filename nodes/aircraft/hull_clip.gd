## Przycinanie modelu zewnętrznego (skrzydła, usterzenie R76) do obrysu
## kadłuba: nasady statecznika pionowego, stateczników poziomych i przejścia
## skrzydło–kadłub sięgają w modelu w głąb kadłuba i od środka wisiały
## w suficie burt i w tunelu ogonowym. Z zewnątrz tę część i tak zasłania
## poszycie kadłuba, więc trójkąty wewnątrz obrysu są usuwane (te na
## granicy przycinane), a reszta siatki zostaje bez zmian.
##
## Obrys: dla odcinków wzdłuż osi Z (co STEP_M) góra i dół poszycia przy osi
## samolotu i największa półszerokość, przybliżone elipsą. Elipsa jest
## wpisana w kadłub o zaokrąglonych bokach, więc tnie raczej za mało niż za
## dużo; dodatkowo tnie się tylko wyraźnie wewnątrz (INSIDE = 1: dokładnie do elipsy).
class_name HullClip
extends RefCounted

const STEP_M: float = 0.25
## Punkt jest „wewnątrz”, gdy (x/a)² + ((y-cy)/b)² < INSIDE.
const INSIDE: float = 1.0
## Pas wokół osi samolotu, z którego bierze się górę poszycia [m].
const TOP_BAND_M: float = 0.15


## Obrys kadłuba z siatki poszycia `skin` w układzie węzła `frame`:
## {"z0": float, "top": PackedFloat32Array, "bot": ..., "hw": ...}.
static func profile(skin: MeshInstance3D, frame: Node3D) -> Dictionary:
	var xf: Transform3D = frame.global_transform.affine_inverse() * skin.global_transform
	var pts: PackedVector3Array = PackedVector3Array()
	var zmin: float = INF
	var zmax: float = -INF
	for v: Vector3 in skin.mesh.get_faces():
		var p: Vector3 = xf * v
		pts.append(p)
		zmin = minf(zmin, p.z)
		zmax = maxf(zmax, p.z)
	var n: int = int(ceilf((zmax - zmin) / STEP_M)) + 1
	var top: PackedFloat32Array = PackedFloat32Array()
	var bot: PackedFloat32Array = PackedFloat32Array()
	var hw: PackedFloat32Array = PackedFloat32Array()
	top.resize(n)
	bot.resize(n)
	hw.resize(n)
	top.fill(-INF)
	bot.fill(INF)
	hw.fill(0.0)
	for p: Vector3 in pts:
		var k: int = clampi(int((p.z - zmin) / STEP_M), 0, n - 1)
		bot[k] = minf(bot[k], p.y)
		hw[k] = maxf(hw[k], absf(p.x))
		if absf(p.x) < TOP_BAND_M:
			top[k] = maxf(top[k], p.y)
	# Odcinki bez wierzchołków przy osi (rzadka siatka, otwór wieżyczki):
	# liniowo między sąsiednimi pełnymi odcinkami.
	var valid: Array[int] = []
	for k: int in n:
		if top[k] - bot[k] > 0.3 and hw[k] > 0.1:
			valid.append(k)
	for j: int in valid.size() - 1:
		var k0: int = valid[j]
		var k1: int = valid[j + 1]
		for k: int in range(k0 + 1, k1):
			var t: float = float(k - k0) / float(k1 - k0)
			top[k] = lerpf(top[k0], top[k1], t)
			bot[k] = lerpf(bot[k0], bot[k1], t)
			hw[k] = lerpf(hw[k0], hw[k1], t)
	var box: AABB = AABB(Vector3(-0.0, 0.0, zmin), Vector3.ZERO)
	for k: int in n:
		if top[k] > bot[k]:
			box = box.expand(Vector3(hw[k], top[k], zmin + k * STEP_M)).expand(Vector3(-hw[k], bot[k], zmin + k * STEP_M))
	return {"z0": zmin, "top": top, "bot": bot, "hw": hw, "box": box}


## Miara położenia względem obrysu: < 1 wewnątrz elipsy przekroju, INF poza
## kadłubem wzdłuż osi albo tam, gdzie przekrój jest nieznany (np. otwór
## wieżyczki w poszyciu).
static func measure(prof: Dictionary, p: Vector3) -> float:
	var top: PackedFloat32Array = prof["top"]
	var bot: PackedFloat32Array = prof["bot"]
	var hw: PackedFloat32Array = prof["hw"]
	var k: int = int(floorf((p.z - float(prof["z0"])) / STEP_M))
	if k < 0 or k >= top.size():
		return INF
	var t: float = top[k]
	var b: float = bot[k]
	var w: float = hw[k]
	if t - b < 0.3 or w < 0.1:
		return INF
	var cy: float = 0.5 * (t + b)
	var hh: float = 0.5 * (t - b)
	return (p.x / w) * (p.x / w) + ((p.y - cy) / hh) * ((p.y - cy) / hh)


## Przycina siatki pod `root` (układ `frame`, ten sam co w `profile`).
## Zwraca liczbę zmienionych siatek.
static func clip(root: Node, frame: Node3D, prof: Dictionary) -> int:
	var changed: int = 0
	var inv: Transform3D = frame.global_transform.affine_inverse()
	for n: Node in root.find_children("*", "MeshInstance3D", true, false):
		var mi: MeshInstance3D = n
		if mi.mesh == null or mi.skin != null:
			continue
		var xf: Transform3D = inv * mi.global_transform
		if not (xf * mi.get_aabb()).intersects(prof["box"] as AABB):
			continue
		var mesh: Mesh = _clipped(mi.mesh, xf, prof)
		if mesh == null:
			continue
		var overrides: Array[Material] = []
		for s: int in mi.get_surface_override_material_count():
			overrides.append(mi.get_surface_override_material(s))
		mi.mesh = mesh
		for s: int in overrides.size():
			mi.set_surface_override_material(s, overrides[s])
		changed += 1
	return changed


## Nowa siatka bez części wewnątrz obrysu albo null, gdy nic nie wchodzi
## do środka (albo siatki nie da się bezpiecznie przebudować).
static func _clipped(mesh: Mesh, xf: Transform3D, prof: Dictionary) -> Mesh:
	var any: bool = false
	for v: Vector3 in mesh.get_faces():
		if measure(prof, xf * v) < INSIDE:
			any = true
			break
	if not any:
		return null
	var out: ArrayMesh = ArrayMesh.new()
	for s: int in mesh.get_surface_count():
		var a: Array = mesh.surface_get_arrays(s)
		var prim: int = (mesh as ArrayMesh).surface_get_primitive_type(s) if mesh is ArrayMesh else Mesh.PRIMITIVE_TRIANGLES
		if prim != Mesh.PRIMITIVE_TRIANGLES or a[Mesh.ARRAY_BONES] != null or a[Mesh.ARRAY_CUSTOM0] != null \
				or a[Mesh.ARRAY_CUSTOM1] != null or a[Mesh.ARRAY_CUSTOM2] != null or a[Mesh.ARRAY_CUSTOM3] != null \
				or (mesh is ArrayMesh and (mesh as ArrayMesh).get_blend_shape_count() > 0):
			return null
		var res: Array = _clip_arrays(a, xf, prof)
		if (res[Mesh.ARRAY_VERTEX] as PackedVector3Array).is_empty():
			# Cała powierzchnia w środku: zostaje jeden zdegenerowany trójkąt,
			# żeby numeracja powierzchni (i materiały) się nie przesunęła.
			var p0: Vector3 = (a[Mesh.ARRAY_VERTEX] as PackedVector3Array)[0]
			res = _clip_arrays(a, xf, prof, true)
			res[Mesh.ARRAY_VERTEX] = PackedVector3Array([p0, p0, p0])
		out.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, res)
		out.surface_set_material(s, mesh.surface_get_material(s))
		if mesh is ArrayMesh:
			out.surface_set_name(s, (mesh as ArrayMesh).surface_get_name(s))
	return out


## Trójkąty po przycięciu (bez indeksów). `empty_shape`: tylko układ
## tablic z trzema wierzchołkami (do zdegenerowanej powierzchni).
static func _clip_arrays(a: Array, xf: Transform3D, prof: Dictionary, empty_shape: bool = false) -> Array:
	var vtx: PackedVector3Array = a[Mesh.ARRAY_VERTEX]
	var nrm: Variant = a[Mesh.ARRAY_NORMAL]
	var tan: Variant = a[Mesh.ARRAY_TANGENT]
	var col: Variant = a[Mesh.ARRAY_COLOR]
	var uv: Variant = a[Mesh.ARRAY_TEX_UV]
	var uv2: Variant = a[Mesh.ARRAY_TEX_UV2]
	var idx: PackedInt32Array = a[Mesh.ARRAY_INDEX] if a[Mesh.ARRAY_INDEX] != null else PackedInt32Array()
	if idx.is_empty():
		for i: int in vtx.size():
			idx.append(i)
	# Wierzchołki wyjściowe: [indeks a, indeks b, t] (interpolacja a→b).
	var out_e: Array = []
	if empty_shape:
		for i: int in 3:
			out_e.append([0, 0, 0.0])
	else:
		var m: PackedFloat32Array = PackedFloat32Array()
		m.resize(vtx.size())
		for i: int in vtx.size():
			m[i] = minf(measure(prof, xf * vtx[i]), 100.0) - INSIDE
		for f: int in range(0, idx.size() - 2, 3):
			var tri: Array[int] = [idx[f], idx[f + 1], idx[f + 2]]
			var poly: Array = []
			for j: int in 3:
				var ia: int = tri[j]
				var ib: int = tri[(j + 1) % 3]
				var sa: float = m[ia]
				var sb: float = m[ib]
				if sa >= 0.0:
					poly.append([ia, ia, 0.0])
				if (sa >= 0.0) != (sb >= 0.0):
					poly.append([ia, ib, _crossing(prof, xf * vtx[ia], xf * vtx[ib], sa >= 0.0)])
			for j: int in range(1, poly.size() - 1):
				out_e.append(poly[0])
				out_e.append(poly[j])
				out_e.append(poly[j + 1])
	var o_v: PackedVector3Array = PackedVector3Array()
	var o_n: PackedVector3Array = PackedVector3Array()
	var o_t: PackedFloat32Array = PackedFloat32Array()
	var o_c: PackedColorArray = PackedColorArray()
	var o_uv: PackedVector2Array = PackedVector2Array()
	var o_uv2: PackedVector2Array = PackedVector2Array()
	for e: Array in out_e:
		var i0: int = e[0]
		var i1: int = e[1]
		var t: float = e[2]
		o_v.append(vtx[i0].lerp(vtx[i1], t))
		if nrm != null:
			o_n.append((nrm as PackedVector3Array)[i0].lerp((nrm as PackedVector3Array)[i1], t).normalized())
		if tan != null:
			var ta: PackedFloat32Array = tan
			for c: int in 3:
				o_t.append(lerpf(ta[i0 * 4 + c], ta[i1 * 4 + c], t))
			o_t.append(ta[i0 * 4 + 3])
		if col != null:
			o_c.append((col as PackedColorArray)[i0].lerp((col as PackedColorArray)[i1], t))
		if uv != null:
			o_uv.append((uv as PackedVector2Array)[i0].lerp((uv as PackedVector2Array)[i1], t))
		if uv2 != null:
			o_uv2.append((uv2 as PackedVector2Array)[i0].lerp((uv2 as PackedVector2Array)[i1], t))
	var r: Array = []
	r.resize(Mesh.ARRAY_MAX)
	r[Mesh.ARRAY_VERTEX] = o_v
	if nrm != null:
		r[Mesh.ARRAY_NORMAL] = o_n
	if tan != null:
		r[Mesh.ARRAY_TANGENT] = o_t
	if col != null:
		r[Mesh.ARRAY_COLOR] = o_c
	if uv != null:
		r[Mesh.ARRAY_TEX_UV] = o_uv
	if uv2 != null:
		r[Mesh.ARRAY_TEX_UV2] = o_uv2
	return r


## Punkt krawędzi a→b na granicy obrysu (bisekcja: miara nie jest liniowa).
static func _crossing(prof: Dictionary, a: Vector3, b: Vector3, a_out: bool) -> float:
	var lo: float = 0.0
	var hi: float = 1.0
	for i: int in 16:
		var mid: float = 0.5 * (lo + hi)
		var out: bool = measure(prof, a.lerp(b, mid)) >= INSIDE
		if out == a_out:
			lo = mid
		else:
			hi = mid
	return 0.5 * (lo + hi)
