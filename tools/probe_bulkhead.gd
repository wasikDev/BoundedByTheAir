## Narzędzie deweloperskie: co widać za plecami nawigatora (gródź nosa).
## Promienie z nosa (z = Z_FROM) w stronę ogona (+Z) na siatce x/y; dla
## każdego punktu: z pierwszego trafienia, siatka i materiał.
##   VK_ICD_FILENAMES=/opt/lavapipe/lvp_icd.json xvfb-run -a -s "-screen 0 640x360x24" \
##     godot --path . -s res://tools/probe_bulkhead.gd
## Wynik: reports/bulkhead_probe.txt.
extends SceneTree

const OUT: String = "res://reports/bulkhead_probe.txt"
const Z_FROM: float = -4.6
const Z_TO: float = -1.5

var _scene: Node
var _frame: int = 0


func _initialize() -> void:
	_scene = (load("res://scenes/flight_test/flight_test.tscn") as PackedScene).instantiate()
	root.add_child(_scene)


func _process(_dt: float) -> bool:
	_frame += 1
	if _frame < 30:
		return false
	var ac: AircraftNode = _scene.get("aircraft") as AircraftNode
	var inv: Transform3D = ac.global_transform.affine_inverse()
	# Trójkąty siatek w pudle wokół grodzi (układ samolotu).
	var box: AABB = AABB(Vector3(-1.3, -1.4, Z_FROM), Vector3(2.6, 3.0, Z_TO - Z_FROM))
	var tris: Array = []  # [a, b, c, nazwa]
	for n: Node in ac.find_children("*", "MeshInstance3D", true, false):
		var mi: MeshInstance3D = n
		if not mi.is_visible_in_tree() or mi.mesh == null:
			continue
		var xf: Transform3D = inv * mi.global_transform
		if not (xf * mi.get_aabb()).intersects(box):
			continue
		var path: String = String(ac.get_path_to(mi))
		for s: int in mi.mesh.get_surface_count():
			var mat: Material = mi.get_active_material(s)
			var mname: String = mat.resource_name if mat != null else "?"
			var arr: Array = mi.mesh.surface_get_arrays(s)
			var v: PackedVector3Array = arr[Mesh.ARRAY_VERTEX]
			var idx: PackedInt32Array = arr[Mesh.ARRAY_INDEX] if arr[Mesh.ARRAY_INDEX] != null else PackedInt32Array()
			var cnt: int = idx.size() if idx.size() > 0 else v.size()
			for t: int in range(0, cnt, 3):
				var a: Vector3 = xf * v[idx[t] if idx.size() > 0 else t]
				var b: Vector3 = xf * v[idx[t + 1] if idx.size() > 0 else t + 1]
				var c: Vector3 = xf * v[idx[t + 2] if idx.size() > 0 else t + 2]
				var lo: Vector3 = a.min(b).min(c)
				var hi: Vector3 = a.max(b).max(c)
				if AABB(lo, hi - lo).grow(0.001).intersects(box):
					tris.append([a, b, c, "%s [%s]" % [path, mname]])
	var lines: PackedStringArray = ["trójkątów: %d" % tris.size()]
	var names: Dictionary = {}
	# Tryb "-- ox oy oz": promienie z oka (ox, oy, oz) przez otwór tunelu
	# (płaszczyzna z = -4.0); dla trafień: (y, z) punktu i siatka.
	var args: PackedStringArray = OS.get_cmdline_user_args()
	if args.size() >= 3:
		var eye: Vector3 = Vector3(args[0].to_float(), args[1].to_float(), args[2].to_float())
		var ty: float = 0.0
		while ty >= -0.8:
			var row: String = "%5.2f " % ty
			var tx: float = -0.3
			while tx <= 0.301:
				var dir: Vector3 = (Vector3(tx, ty, -4.0) - eye).normalized()
				var best: float = INF
				var who: String = ""
				var hp: Vector3 = Vector3.ZERO
				for tr: Array in tris:
					var h: Variant = Geometry3D.ray_intersects_triangle(eye, dir, tr[0], tr[1], tr[2])
					if h != null and eye.distance_to(h) < best and (h as Vector3).z > -4.0:
						best = eye.distance_to(h)
						who = tr[3]
						hp = h
				if who == "":
					row += "   .        "
				else:
					if not names.has(who):
						names[who] = names.size()
					row += "%+.2f/%+.2f%s " % [hp.y, hp.z, char(65 + int(names[who]) % 26)]
				tx += 0.15
			lines.append(row)
			ty -= 0.1
		for k: String in names:
			lines.append("%s  %s" % [char(65 + int(names[k]) % 26), k])
		print("\n".join(lines))
		return true
	var y: float = 1.4
	while y >= -1.25:
		var row: String = "%5.2f " % y
		var x: float = -1.0
		while x <= 1.001:
			var o: Vector3 = Vector3(x, y, Z_FROM)
			var best: float = INF
			var who: String = ""
			for tr: Array in tris:
				var h: Variant = Geometry3D.ray_intersects_triangle(o, Vector3.BACK, tr[0], tr[1], tr[2])
				if h != null and (h as Vector3).z < best:
					best = (h as Vector3).z
					who = tr[3]
			if who == "":
				row += "  .  "
			else:
				if not names.has(who):
					names[who] = names.size()
				row += "%+.2f%s" % [best + 4.0, char(65 + int(names[who]) % 26)]
			x += 0.1
		lines.append(row)
		y -= 0.1
	lines.append("x od -1.0 co 0.1; liczba = z + 4.0; litera = siatka:")
	for k: String in names:
		lines.append("%s  %s" % [char(65 + int(names[k]) % 26), k])
	var f: FileAccess = FileAccess.open(OUT, FileAccess.WRITE)
	f.store_string("\n".join(lines) + "\n")
	f.close()
	print("\n".join(lines))
	return true
